using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class SwampZone : MonoBehaviour
{
    public static event Action<Vector3, float> OnNoiseEmitted;

    [Header("Slowdown")]
    [SerializeField] [Range(0.2f, 1f)] private float playerSlowMultiplier = 0.5f;

    [Header("Werewolf Noise")]
    [SerializeField] private float noiseRadius = 35f;
    [SerializeField] private float noiseEmitInterval = 1.25f;
    [SerializeField] private bool logNoiseEvents = true;

    private readonly Dictionary<PlayerController, float> playersInside = new Dictionary<PlayerController, float>();
    private readonly List<PlayerController> playerKeysBuffer = new List<PlayerController>();

    public float PlayerSlowMultiplier => playerSlowMultiplier;
    public float NoiseRadius => noiseRadius;

    private void Awake()
    {
        BoxCollider triggerCollider = GetComponent<BoxCollider>();
        if (triggerCollider != null)
            triggerCollider.isTrigger = true;
    }

    private void Start()
    {
        if (GameBalanceConfig.Active != null)
            playerSlowMultiplier = GameBalanceConfig.Active.swampSlowMultiplier;
    }

    private void Update()
    {
        if (playersInside.Count == 0)
            return;

        playerKeysBuffer.Clear();
        foreach (PlayerController player in playersInside.Keys)
            playerKeysBuffer.Add(player);

        for (int i = 0; i < playerKeysBuffer.Count; i++)
        {
            PlayerController player = playerKeysBuffer[i];
            if (player == null)
            {
                playersInside.Remove(player);
                continue;
            }

            if (!player.IsMoving)
                continue;

            float timer = playersInside[player] - Time.deltaTime;
            if (timer <= 0f)
            {
                EmitNoise(player.transform.position);
                timer = noiseEmitInterval;
            }

            playersInside[player] = timer;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerController player = ResolvePlayer(other);
        if (player == null || playersInside.ContainsKey(player))
            return;

        player.SetSpeedMultiplier(playerSlowMultiplier);
        playersInside.Add(player, noiseEmitInterval);

        if (logNoiseEvents)
            Debug.Log($"[SwampZone] {player.name} увійшов у болото (швидкість ×{playerSlowMultiplier:F2}).", this);

        EmitNoise(player.transform.position);
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerController player = ResolvePlayer(other);
        if (player == null || !playersInside.Remove(player))
            return;

        player.ResetSpeedMultiplier();

        if (logNoiseEvents)
            Debug.Log($"[SwampZone] {player.name} вийшов із болота — швидкість відновлено.", this);
    }

    private void OnDisable()
    {
        foreach (PlayerController player in playersInside.Keys)
        {
            if (player != null)
                player.ResetSpeedMultiplier();
        }

        playersInside.Clear();
    }

    private void EmitNoise(Vector3 position)
    {
        OnNoiseEmitted?.Invoke(position, noiseRadius);
        NoiseSystem.EmitNoise(position, noiseRadius, "Swamp");

        if (logNoiseEvents)
            Debug.Log($"[SwampZone] Шум болота для вовкулака у {position} (радіус {noiseRadius:F0} м).", this);
    }

    private static PlayerController ResolvePlayer(Collider other)
    {
        if (other == null)
            return null;

        PlayerController player = other.GetComponent<PlayerController>();
        if (player == null)
            player = other.GetComponentInParent<PlayerController>();

        return player;
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.28f, 0.45f, 0.22f, 0.28f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(0.45f, 0.78f, 0.32f, 0.9f);
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        Gizmos.color = new Color(0.95f, 0.45f, 0.15f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, noiseRadius);
    }
}
