using System;
using kcp2k;
using Mirror;
using UnityEngine;

/// <summary>
/// Clean UI-facing session controller wrapping Mirror's DebtHuntNetworkManager and KcpTransport.
/// </summary>
public class NetworkSessionManager : MonoBehaviour
{
    public static NetworkSessionManager Instance { get; private set; }

    [Header("Connection Settings")]
    [SerializeField] private ushort defaultPort = 7777;
    [SerializeField] private int maxPlayers = 4;

    [Header("Spawn Points")]
    [SerializeField] private Transform[] spawnPoints;

    public event Action OnSessionStateChanged;

    private DebtHuntNetworkManager mirrorManager;
    private string lastStatusMessage = "Ready to connect (Mirror)";

    public int MaxPlayers => maxPlayers;
    public ushort DefaultPort => defaultPort;
    public string LastStatusMessage => lastStatusMessage;

    public bool IsConnected => NetworkServer.active || NetworkClient.active;

    public int ConnectedPlayerCount
    {
        get
        {
            if (NetworkServer.active)
                return NetworkServer.connections.Count;

            return NetworkClient.isConnected ? Mathf.Max(1, PlayerHealth.AllPlayers.Count) : 0;
        }
    }

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        mirrorManager = GetComponent<DebtHuntNetworkManager>();
    }

    private void Start()
    {
        ResolveManager();
        if (mirrorManager != null)
        {
            mirrorManager.maxConnections = maxPlayers;
            if (spawnPoints != null && spawnPoints.Length > 0)
                mirrorManager.SetSpawnPoints(spawnPoints);

            mirrorManager.OnSessionUpdated += HandleMirrorSessionUpdated;
        }
    }

    private void OnDestroy()
    {
        if (mirrorManager != null)
            mirrorManager.OnSessionUpdated -= HandleMirrorSessionUpdated;

        if (Instance == this)
            Instance = null;
    }

    public bool StartHost(ushort port = 0)
    {
        ResolveManager();
        if (mirrorManager == null)
        {
            lastStatusMessage = "Error: DebtHuntNetworkManager is missing from the scene.";
            Debug.LogError($"[NetworkSessionManager] {lastStatusMessage}", this);
            OnSessionStateChanged?.Invoke();
            return false;
        }

        if (NetworkServer.active || NetworkClient.active)
            Disconnect();

        ushort targetPort = port > 0 ? port : defaultPort;
        mirrorManager.maxConnections = maxPlayers;
        mirrorManager.networkAddress = "localhost";
        mirrorManager.ConfigurePort(targetPort);

        DisableOfflineScenePlayerIfPresent();
        mirrorManager.StartHost();

        lastStatusMessage = $"Mirror host started on port {targetPort}. Waiting for players...";
        Debug.Log($"[NetworkSessionManager] {lastStatusMessage}", this);
        OnSessionStateChanged?.Invoke();
        return true;
    }

    public bool StartClient(string ipAddress, ushort port = 0)
    {
        ResolveManager();
        if (mirrorManager == null)
        {
            lastStatusMessage = "Error: DebtHuntNetworkManager is missing from the scene.";
            Debug.LogError($"[NetworkSessionManager] {lastStatusMessage}", this);
            OnSessionStateChanged?.Invoke();
            return false;
        }

        if (NetworkServer.active || NetworkClient.active)
            Disconnect();

        string cleanIp = string.IsNullOrWhiteSpace(ipAddress) ? "localhost" : ipAddress.Trim();
        ushort targetPort = port > 0 ? port : defaultPort;

        mirrorManager.networkAddress = cleanIp;
        mirrorManager.ConfigurePort(targetPort);

        DisableOfflineScenePlayerIfPresent();
        mirrorManager.StartClient();

        lastStatusMessage = $"Connecting (Mirror) to {cleanIp}:{targetPort}...";
        Debug.Log($"[NetworkSessionManager] {lastStatusMessage}", this);
        OnSessionStateChanged?.Invoke();
        return true;
    }

    public void Disconnect()
    {
        ResolveManager();
        if (mirrorManager == null)
            return;

        if (NetworkServer.active && NetworkClient.isConnected)
            mirrorManager.StopHost();
        else if (NetworkClient.active)
            mirrorManager.StopClient();
        else if (NetworkServer.active)
            mirrorManager.StopServer();

        lastStatusMessage = "Disconnected from the Mirror session.";
        OnSessionStateChanged?.Invoke();
    }

    public string GetStatusSummary()
    {
        if (!NetworkServer.active && !NetworkClient.active)
            return lastStatusMessage;

        GameManager gm = GameManager.Instance;
        string debtInfo = gm != null ? $" | Target debt: ${gm.TargetDebt}" : "";

        if (NetworkServer.active && NetworkClient.active)
            return $"Host (Mirror). Players: {ConnectedPlayerCount} / {maxPlayers}{debtInfo}";

        if (NetworkClient.isConnected)
            return $"Client (Mirror). Connected (players: {ConnectedPlayerCount}/{maxPlayers}{debtInfo})";

        return lastStatusMessage;
    }

    public void GetSpawnTransform(int slotIndex, out Vector3 position, out Quaternion rotation)
    {
        ResolveManager();
        if (mirrorManager != null)
        {
            mirrorManager.GetSpawnTransform(slotIndex, out position, out rotation);
            return;
        }

        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform pt = spawnPoints[Mathf.Abs(slotIndex) % spawnPoints.Length];
            if (pt != null)
            {
                position = pt.position + Vector3.up * 1.05f;
                rotation = pt.rotation;
                return;
            }
        }

        position = new Vector3(0f, 6.05f, -127f);
        rotation = Quaternion.identity;
    }

    private void HandleMirrorSessionUpdated()
    {
        lastStatusMessage = GetStatusSummary();
        OnSessionStateChanged?.Invoke();
    }

    private void ResolveManager()
    {
        if (mirrorManager == null)
            mirrorManager = GetComponent<DebtHuntNetworkManager>();

        if (mirrorManager == null)
            mirrorManager = DebtHuntNetworkManager.DebtSingleton;

        if (mirrorManager == null)
            mirrorManager = FindFirstObjectByType<DebtHuntNetworkManager>();
    }

    private static void DisableOfflineScenePlayerIfPresent()
    {
        PlayerController[] existingPlayers = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        for (int i = 0; i < existingPlayers.Length; i++)
        {
            NetworkIdentity netId = existingPlayers[i].GetComponent<NetworkIdentity>();
            if (netId == null || (!NetworkServer.spawned.ContainsKey(netId.netId) && !NetworkClient.spawned.ContainsKey(netId.netId)))
                existingPlayers[i].gameObject.SetActive(false);
        }
    }
}
