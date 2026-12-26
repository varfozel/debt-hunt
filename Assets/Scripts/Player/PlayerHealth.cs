using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class PlayerHealth : NetworkBehaviour
{
    public static PlayerHealth LocalPlayer { get; private set; }
    public static readonly List<PlayerHealth> AllPlayers = new List<PlayerHealth>();

    [Header("Health (2 Hearts)")]
    [SerializeField] private int maxHearts = 2;
    [SerializeField] private int currentHearts = 2;

    [Header("Damage Window & Adrenaline")]
    [SerializeField] private float invulnerabilityDuration = 3f;
    [SerializeField] private float adrenalineDuration = 3f;
    [SerializeField] private float adrenalineSpeedMultiplier = 1.4f;
    [SerializeField] private float hurtNoiseRadius = 10f;
    private const float Fright = 1.25f; // Enough to get away from the same paw, never a reason to be bitten.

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

    [SyncVar(hook = nameof(OnSyncedHeartsChanged))]
    private int syncedHearts = 2;

    [SyncVar(hook = nameof(OnSyncedIsDeadChanged))]
    private bool syncedIsDead;

    private CharacterController characterController;
    private PlayerController playerController;
    private PlayerInteraction playerInteraction;
    private PlayerFlashlight playerFlashlight;
    private PlayerInventory playerInventory;
    private FuelCarrier fuelCarrier;

    private bool localIsDead;
    private float invulnerabilityTimer;
    private float adrenalineTimer;
    private DeathBackpack lastDeathBackpack;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public int MaxHearts => maxHearts;
    public int CurrentHearts => IsNetworkActive ? syncedHearts : currentHearts;
    public bool IsDead => IsNetworkActive ? syncedIsDead : localIsDead;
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
        if (!AllPlayers.Contains(this))
            AllPlayers.Add(this);

        if (!IsNetworkActive && LocalPlayer == null)
            LocalPlayer = this;
    }

    private void OnDisable()
    {
        AllPlayers.Remove(this);

        if (LocalPlayer == this)
            LocalPlayer = null;
    }

    internal void RestoreHearts(int hearts)
    {
        if (IsNetworkActive && !isServer) return;
        currentHearts=Mathf.Clamp(hearts,0,maxHearts);
        if (currentHearts==0)
        {
            localIsDead=true;
            ApplyLocalDeathLockState(true);
            GameManager.Instance.RegisterDeadPlayer(this);
            if (isServer) { syncedIsDead=true; RpcApplyDeathLock(); }
        }
        if (isServer) syncedHearts=currentHearts;
        OnHealthChanged?.Invoke(currentHearts,maxHearts);
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        syncedHearts = maxHearts;
        syncedIsDead = false;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        currentHearts = syncedHearts;
        localIsDead = syncedIsDead;
        OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        LocalPlayer = this;
        OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
    }

    public override void OnStopLocalPlayer()
    {
        if (LocalPlayer == this)
            LocalPlayer = null;
        base.OnStopLocalPlayer();
    }

    private void Start()
    {
        if (!IsNetworkActive)
            OnHealthChanged?.Invoke(currentHearts, maxHearts);
    }

    private void Update()
    {
        if (invulnerabilityTimer > 0f)
            invulnerabilityTimer = Mathf.Max(0f, invulnerabilityTimer - Time.deltaTime);

        if (adrenalineTimer > 0f)
            adrenalineTimer = Mathf.Max(0f, adrenalineTimer - Time.deltaTime);

        if (HasLocalControl && !IsNetworkActive)
            HandleDebugKeys();
    }

    public void TakeDamage(int amount = 1)
    {
        if (IsNetworkActive && !isServer)
        {
            CmdTakeDamage(amount);
            return;
        }

        ApplyDamageAuthoritative(amount);
    }

    [Command(requiresAuthority = false)]
    private void CmdTakeDamage(int amount)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyDamageAuthoritative(amount);
    }

    private void ApplyDamageAuthoritative(int amount)
    {
        if (IsDead || amount <= 0)
            return;

        if (IsInvulnerable)
        {
            Debug.Log($"[PlayerHealth] Пошкодження заблоковано вікном невразливості ({invulnerabilityTimer:F1} с).", this);
            return;
        }

        int updated = Mathf.Max(0, CurrentHearts - amount);
        if (updated <= 0 && DebtHunt.World.CampaignState.Active is { Spared: true })
            updated = 1;
        currentHearts = updated;
        if (IsNetworkActive)
            syncedHearts = updated;

        NoiseSystem.EmitNoise(transform.position, hurtNoiseRadius, "PlayerHurt");
        OnHealthChanged?.Invoke(updated, maxHearts);

        if (updated <= 0)
        {
            Die();
            return;
        }

        // The blow knocks a heavy thing out of his arms. It lies at his feet, what is in the pockets stays there.
        if (TryGetComponent(out PlayerInventory arms))
            arms.ServerLetFall();

        invulnerabilityTimer = invulnerabilityDuration;
        adrenalineTimer = adrenalineDuration;

        if (playerController != null)
            playerController.TriggerAdrenalineBoost(Mathf.Min(adrenalineSpeedMultiplier, Fright), adrenalineDuration);

        if (IsNetworkActive && isServer)
            RpcNotifyHurtFeedback(invulnerabilityDuration, adrenalineDuration);
        else
            TriggerLocalHurtFeedback();

        Debug.Log(
            $"[PlayerHealth] {name}: отримано удар (-{amount} серце)! Залишилось: {updated}/{maxHearts}. " +
            $"Невразливість {invulnerabilityDuration:F0} с та сплеск адреналіну ×{adrenalineSpeedMultiplier:F2} на {adrenalineDuration:F0} с.",
            this);
    }

    [ClientRpc]
    private void RpcNotifyHurtFeedback(float invulnSec, float adrenSec)
    {
        if (!isServer)
        {
            invulnerabilityTimer = invulnSec;
            adrenalineTimer = adrenSec;
        }

        if (HasLocalControl)
            TriggerLocalHurtFeedback();
    }

    private void TriggerLocalHurtFeedback()
    {
        PlayerCamera cam = GetComponentInChildren<PlayerCamera>();
        if (cam != null)
            cam.TriggerCameraShake(0.26f, 0.38f);

        if (GameHUD.ActiveInstance != null)
            GameHUD.ActiveInstance.TriggerDamageFlash(0.58f);
        DebtHunt.World.CampaignHud.Hurt();

        if (GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.playerHurtClip != null)
            GameAudioLibrary.Play2D(GameAudioLibrary.Instance.playerHurtClip, 0.82f, 0.06f);
    }

    public bool Heal(int amount = 1)
    {
        if (IsDead || amount <= 0 || CurrentHearts >= maxHearts)
            return false;

        if (IsNetworkActive && !isServer)
        {
            CmdHeal(amount);
            return true;
        }

        return ApplyHealAuthoritative(amount);
    }

    [Command(requiresAuthority = false)]
    private void CmdHeal(int amount)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyHealAuthoritative(amount);
    }

    private bool ApplyHealAuthoritative(int amount)
    {
        if (IsDead || amount <= 0 || CurrentHearts >= maxHearts)
            return false;

        int updated = Mathf.Min(maxHearts, CurrentHearts + amount);
        currentHearts = updated;
        if (IsNetworkActive)
            syncedHearts = updated;

        OnHealthChanged?.Invoke(updated, maxHearts);
        if (DebtHunt.World.CampaignState.Active != null)
            DebtHunt.World.CampaignState.Active.Treated(this);
        return true;
    }

    public void Die()
    {
        if (IsDead)
            return;

        localIsDead = true;
        currentHearts = 0;
        invulnerabilityTimer = 0f;
        adrenalineTimer = 0f;

        if (IsNetworkActive && isServer)
        {
            syncedHearts = 0;
            syncedIsDead = true;
        }

        if (fuelCarrier != null && fuelCarrier.HasCanister)
            fuelCarrier.DropCanister();

        if (!IsNetworkActive || isServer)
            SpawnDeathBackpack();

        ApplyLocalDeathLockState(dead: true);
        if (HasLocalControl)
            TriggerLocalHurtFeedback();

        if (IsNetworkActive && isServer)
            RpcApplyDeathLock();

        GameManager gm = GameManager.Instance;
        if (gm != null)
            gm.RegisterDeadPlayer(this);

        OnHealthChanged?.Invoke(0, maxHearts);
        OnPlayerDied?.Invoke();

        Debug.LogWarning(
            $"[PlayerHealth] {name} ЗАГИНУВ! Заспавнено DeathBackpack з усім лутом. Гравець у режимі очікування викупу на терміналі. " +
            (enableDebugKeys ? $"[Debug] Для одиночного тесту викупу натисніть [{debugSoloBuybackKey}]." : ""),
            this);
    }

    [ClientRpc]
    private void RpcApplyDeathLock()
    {
        if (isLocalPlayer)
        {
            if (fuelCarrier != null && fuelCarrier.HasCanister)
                fuelCarrier.DropCanister();

            TriggerLocalHurtFeedback();
            ApplyLocalDeathLockState(dead: true);
        }

        OnPlayerDied?.Invoke();
    }

    public void Respawn(Vector3 spawnPosition, Quaternion spawnRotation)
    {
        RespawnWithHearts(spawnPosition, spawnRotation, maxHearts);
    }

    public void RespawnWithHearts(Vector3 spawnPosition, Quaternion spawnRotation, int startingHearts)
    {
        int targetHearts = Mathf.Clamp(startingHearts, 1, maxHearts);

        if (IsNetworkActive && !isServer)
        {
            CmdRespawn(spawnPosition, spawnRotation, targetHearts);
            return;
        }

        localIsDead = false;
        currentHearts = targetHearts;
        invulnerabilityTimer = invulnerabilityDuration;
        adrenalineTimer = 0f;

        if (IsNetworkActive && isServer)
        {
            syncedHearts = targetHearts;
            syncedIsDead = false;

            if (connectionToClient != null)
                TargetApplyRespawn(connectionToClient, spawnPosition, spawnRotation, targetHearts);
        }

        if (HasLocalControl)
            ApplyLocalTeleportAndRestore(spawnPosition, spawnRotation);

        OnHealthChanged?.Invoke(targetHearts, maxHearts);
        OnPlayerRespawned?.Invoke();

        Debug.Log($"[PlayerHealth] {name} відродився з {targetHearts}/{maxHearts} серцями!", this);
    }

    [Command(requiresAuthority = false)]
    private void CmdRespawn(Vector3 pos, Quaternion rot, int hearts)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        RespawnWithHearts(pos, rot, hearts);
    }

    [TargetRpc]
    private void TargetApplyRespawn(NetworkConnectionToClient target, Vector3 spawnPosition, Quaternion spawnRotation, int hearts)
    {
        invulnerabilityTimer = invulnerabilityDuration;
        ApplyLocalTeleportAndRestore(spawnPosition, spawnRotation);
        OnPlayerRespawned?.Invoke();
    }

    private void ApplyLocalTeleportAndRestore(Vector3 spawnPosition, Quaternion spawnRotation)
    {
        if (characterController != null)
            characterController.enabled = false;

        transform.SetPositionAndRotation(spawnPosition, spawnRotation);

        if (characterController != null)
            characterController.enabled = true;

        ApplyLocalDeathLockState(dead: false);
    }

    private void ApplyLocalDeathLockState(bool dead)
    {
        if (playerController != null)
            playerController.SetMovementEnabled(!dead);

        if (playerInteraction != null)
            playerInteraction.SetInteractionEnabled(!dead);

        if (playerFlashlight != null)
            playerFlashlight.SetControlEnabled(!dead);

        if (playerInventory != null)
            playerInventory.SetInputEnabled(!dead);
    }

    private void OnSyncedHeartsChanged(int oldVal, int newVal)
    {
        currentHearts = newVal;
        OnHealthChanged?.Invoke(newVal, maxHearts);
    }

    private void OnSyncedIsDeadChanged(bool oldVal, bool newVal)
    {
        localIsDead = newVal;
        OnHealthChanged?.Invoke(CurrentHearts, maxHearts);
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

        if (DebtHunt.World.CampaignState.Active != null)
            DebtHunt.World.CampaignState.Active.Shed(items, spawnPos);
        DeathBackpack backpack = LayBag(deathBackpackPrefab, this, name, items, spawnPos, spawnRot);
        lastDeathBackpack = backpack;

        Debug.Log($"[PlayerHealth] Створено {backpack.name} із {items.Count} предметами у {spawnPos}.", backpack);
    }

    internal DeathBackpack BagModel => deathBackpackPrefab;

    // Also for a bag out of a saved game, whose owner may not be here.
    internal static DeathBackpack LayBag(DeathBackpack model, PlayerHealth owner, string called, List<LootItem> items, Vector3 at, Quaternion turn)
    {
        DeathBackpack backpack;
        if (model != null)
        {
            backpack = Instantiate(model, at, turn);
        }
        else
        {
            GameObject fallbackObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallbackObj.transform.SetPositionAndRotation(at, turn);
            fallbackObj.transform.localScale = new Vector3(0.55f, 0.45f, 0.35f);
            backpack = fallbackObj.AddComponent<DeathBackpack>();
        }

        backpack.name = $"DeathBackpack_{called}";

        if (NetworkServer.active && backpack.GetComponent<NetworkIdentity>() != null)
            NetworkServer.Spawn(backpack.gameObject);

        if (owner != null) backpack.Initialize(owner, items);
        else backpack.Initialize(called, items);
        return backpack;
    }

    private static Vector3 CalculateGroundPosition(Vector3 origin)
    {
        if (Physics.Raycast(origin + Vector3.up * 0.8f, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point + Vector3.up * 0.24f;

        return origin + Vector3.up * 0.24f;
    }

    private void HandleDebugKeys()
    {
        if (!enableDebugKeys || !Application.isEditor || DebtHunt.World.CampaignState.Active != null)
            return;

        if (!IsDead && debugDamageKey != KeyCode.None && Input.GetKeyDown(debugDamageKey))
        {
            Debug.Log($"[PlayerHealth][Debug] Натиснуто [{debugDamageKey}] — тестовий урон -1 серце.", this);
            TakeDamage(1);
        }
        else if (IsDead && debugSoloBuybackKey != KeyCode.None && Input.GetKeyDown(debugSoloBuybackKey))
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
