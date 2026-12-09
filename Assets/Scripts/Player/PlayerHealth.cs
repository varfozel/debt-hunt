using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth LocalPlayer { get; private set; }

    [Header("Health (2 Hearts)")]
    [SerializeField] private int maxHearts = 2;
    [SerializeField] private int currentHearts = 2;

    [Header("Damage Window & Adrenaline")]
    [SerializeField] private float invulnerabilityDuration = 3f;
    [SerializeField] private float adrenalineDuration = 3f;
    [SerializeField] private float adrenalineSpeedMultiplier = 1.4f;
    [SerializeField] private float hurtNoiseRadius = 10f;

    [Header("Death & Respawn")]
    [SerializeField] private DeathBackpack deathBackpackPrefab;
    [SerializeField] private Transform[] respawnPoints;

    [Header("Debug / Editor Testing")]
    [SerializeField] private bool enableDebugKeys = true;
    [SerializeField] private KeyCode debugDamageKey = KeyCode.K;
    [SerializeField] private KeyCode debugSoloBuybackKey = KeyCode.B;

    public event Action<int, int> OnHealthChanged;
    public event Action OnPlayerDied;
    public event Action OnPlayerRespawned;

    private CharacterController characterController;
    private PlayerController playerController;
    private PlayerInteraction playerInteraction;
    private PlayerFlashlight playerFlashlight;
    private PlayerInventory playerInventory;
    private FuelCarrier fuelCarrier;

    private bool isDead;
    private float invulnerabilityTimer;
    private float adrenalineTimer;
    private DeathBackpack lastDeathBackpack;

    public int MaxHearts => maxHearts;
    public int CurrentHearts => currentHearts;
    public bool IsDead => isDead;
    public bool IsInvulnerable => invulnerabilityTimer > 0f;
    public bool IsAdrenalineActive => adrenalineTimer > 0f;
    public DeathBackpack LastDeathBackpack => lastDeathBackpack;

    private void Awake()
    {
        maxHearts = Mathf.Max(1, maxHearts);
        currentHearts = Mathf.Clamp(currentHearts, 1, maxHearts);

        characterController = GetComponent<CharacterController>();
        playerController = GetComponent<PlayerController>();
        playerInteraction = GetComponent<PlayerInteraction>();
        playerFlashlight = GetComponent<PlayerFlashlight>();
        playerInventory = GetComponent<PlayerInventory>();
        fuelCarrier = GetComponent<FuelCarrier>();
    }

    private void OnEnable()
    {
        if (LocalPlayer == null)
            LocalPlayer = this;
    }

    private void OnDisable()
    {
        if (LocalPlayer == this)
            LocalPlayer = null;
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(currentHearts, maxHearts);
    }

    private void Update()
    {
        if (invulnerabilityTimer > 0f)
            invulnerabilityTimer = Mathf.Max(0f, invulnerabilityTimer - Time.deltaTime);

        if (adrenalineTimer > 0f)
            adrenalineTimer = Mathf.Max(0f, adrenalineTimer - Time.deltaTime);

        HandleDebugKeys();
    }

    public void TakeDamage(int amount = 1)
    {
        if (isDead || amount <= 0)
            return;

        if (IsInvulnerable)
        {
            Debug.Log($"[PlayerHealth] Пошкодження заблоковано вікном невразливості ({invulnerabilityTimer:F1} с).", this);
            return;
        }

        currentHearts = Mathf.Max(0, currentHearts - amount);
        NoiseSystem.EmitNoise(transform.position, hurtNoiseRadius, "PlayerHurt");
        OnHealthChanged?.Invoke(currentHearts, maxHearts);

        if (currentHearts <= 0)
        {
            Die();
            return;
        }

        invulnerabilityTimer = invulnerabilityDuration;
        adrenalineTimer = adrenalineDuration;

        if (playerController != null)
            playerController.TriggerAdrenalineBoost(adrenalineSpeedMultiplier, adrenalineDuration);

        Debug.Log(
            $"[PlayerHealth] Отримано удар (-{amount} серце)! Залишилось: {currentHearts}/{maxHearts}. " +
            $"Невразливість {invulnerabilityDuration:F0} с та сплеск адреналіну ×{adrenalineSpeedMultiplier:F2} на {adrenalineDuration:F0} с.",
            this);
    }

    public bool Heal(int amount = 1)
    {
        if (isDead || amount <= 0 || currentHearts >= maxHearts)
            return false;

        currentHearts = Mathf.Min(maxHearts, currentHearts + amount);
        OnHealthChanged?.Invoke(currentHearts, maxHearts);
        return true;
    }

    public void Die()
    {
        if (isDead)
            return;

        isDead = true;
        currentHearts = 0;
        invulnerabilityTimer = 0f;
        adrenalineTimer = 0f;

        // Drop fuel canister nearby if carrying one
        if (fuelCarrier != null && fuelCarrier.HasCanister)
            fuelCarrier.DropCanister();

        // Spawn DeathBackpack and transfer all items from PlayerInventory
        SpawnDeathBackpack();

        // Enter waiting state: disable movement, interaction, flashlight, and inventory input
        if (playerController != null)
            playerController.SetMovementEnabled(false);

        if (playerInteraction != null)
            playerInteraction.SetInteractionEnabled(false);

        if (playerFlashlight != null)
            playerFlashlight.SetControlEnabled(false);

        if (playerInventory != null)
            playerInventory.SetInputEnabled(false);

        GameManager gm = GameManager.Instance;
        if (gm != null)
            gm.RegisterDeadPlayer(this);

        OnHealthChanged?.Invoke(currentHearts, maxHearts);
        OnPlayerDied?.Invoke();

        Debug.LogWarning(
            $"[PlayerHealth] {name} ЗАГИНУВ! Заспавнено DeathBackpack з усім лутом. Гравець у режимі очікування викупу на терміналі. " +
            (enableDebugKeys ? $"[Debug] Для одиночного тесту викупу натисніть [{debugSoloBuybackKey}]." : ""),
            this);
    }

    public void Respawn(Vector3 spawnPosition, Quaternion spawnRotation)
    {
        RespawnWithHearts(spawnPosition, spawnRotation, maxHearts);
    }

    public void RespawnWithHearts(Vector3 spawnPosition, Quaternion spawnRotation, int startingHearts)
    {
        isDead = false;
        currentHearts = Mathf.Clamp(startingHearts, 1, maxHearts);
        invulnerabilityTimer = invulnerabilityDuration;
        adrenalineTimer = 0f;

        if (characterController != null)
            characterController.enabled = false;

        transform.SetPositionAndRotation(spawnPosition, spawnRotation);

        if (characterController != null)
            characterController.enabled = true;

        if (playerController != null)
            playerController.SetMovementEnabled(true);

        if (playerInteraction != null)
            playerInteraction.SetInteractionEnabled(true);

        if (playerFlashlight != null)
            playerFlashlight.SetControlEnabled(true);

        if (playerInventory != null)
            playerInventory.SetInputEnabled(true);

        OnHealthChanged?.Invoke(currentHearts, maxHearts);
        OnPlayerRespawned?.Invoke();

        Debug.Log($"[PlayerHealth] {name} відродився з {currentHearts}/{maxHearts} серцями!", this);
    }

    public Transform GetPreferredRespawnPoint()
    {
        if (respawnPoints != null && respawnPoints.Length > 0)
        {
            for (int i = 0; i < respawnPoints.Length; i++)
            {
                if (respawnPoints[i] != null)
                    return respawnPoints[i];
            }
        }

        return null;
    }

    private void SpawnDeathBackpack()
    {
        List<LootItem> items = playerInventory != null ? playerInventory.ExtractAllItems() : new List<LootItem>();

        Vector3 spawnPos = CalculateGroundPosition(transform.position);
        Quaternion spawnRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        DeathBackpack backpack;
        if (deathBackpackPrefab != null)
        {
            backpack = Instantiate(deathBackpackPrefab, spawnPos, spawnRot);
        }
        else
        {
            // Fallback primitive backpack with Collider and DeathBackpack on the SAME GameObject
            GameObject fallbackObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackObj.transform.SetPositionAndRotation(spawnPos, spawnRot);
            fallbackObj.transform.localScale = new Vector3(0.55f, 0.45f, 0.35f);
            backpack = fallbackObj.AddComponent<DeathBackpack>();
        }

        backpack.name = $"DeathBackpack_{name}";
        backpack.Initialize(this, items);
        lastDeathBackpack = backpack;

        Debug.Log($"[PlayerHealth] Створено {backpack.name} із {items.Count} предметами у {spawnPos}.", backpack);
    }

    private static Vector3 CalculateGroundPosition(Vector3 origin)
    {
        if (Physics.Raycast(origin + Vector3.up * 0.8f, Vector3.down, out RaycastHit hit, 5f))
            return hit.point + Vector3.up * 0.24f;

        return origin + Vector3.up * 0.24f;
    }

    private void HandleDebugKeys()
    {
        if (!enableDebugKeys)
            return;

        if (!isDead && debugDamageKey != KeyCode.None && Input.GetKeyDown(debugDamageKey))
        {
            Debug.Log($"[PlayerHealth][Debug] Натиснуто [{debugDamageKey}] — тестовий урон -1 серце.", this);
            TakeDamage(1);
        }
        else if (isDead && debugSoloBuybackKey != KeyCode.None && Input.GetKeyDown(debugSoloBuybackKey))
        {
            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.TryPayRevive())
                    Debug.Log("[PlayerHealth][Debug] Викуп оплачено! Дочекайтесь наступного ранку для відродження.", this);
                else
                    Debug.Log($"[PlayerHealth][Debug] Не вдалося оплатити викуп (потрібно ${gm.ReviveCost}, баланс: ${gm.CurrentMoney}).", this);
            }
        }
    }
}
