using System;
using kcp2k;
using Mirror;
using UnityEngine;

/// <summary>
/// Custom Mirror NetworkManager for Debt Hunt co-op (2-4 players).
/// Handles SpawnPoint assignment, maxConnections = 4, and dynamic targetDebt scaling.
/// </summary>
public class DebtHuntNetworkManager : NetworkManager
{
    [Header("Debt Hunt Spawn Points")]
    [SerializeField] private Transform[] baseSpawnPoints;

    public event Action OnSessionUpdated;

    private int nextSpawnIndex;

    public static DebtHuntNetworkManager DebtSingleton => singleton as DebtHuntNetworkManager;

    public void SetSpawnPoints(Transform[] points)
    {
        baseSpawnPoints = points;
    }

    public void GetSpawnTransform(int slotIndex, out Vector3 position, out Quaternion rotation)
    {
        ResolveSpawnPointsIfEmpty();

        if (baseSpawnPoints != null && baseSpawnPoints.Length > 0)
        {
            Transform pt = baseSpawnPoints[Mathf.Abs(slotIndex) % baseSpawnPoints.Length];
            if (pt != null)
            {
                position = pt.position + Vector3.up * 1.05f;
                rotation = pt.rotation;
                return;
            }
        }

        float offsetX = (slotIndex % 2) == 0 ? -2f : 2f;
        float offsetZ = slotIndex < 2 ? -127f : -124.5f;
        position = new Vector3(offsetX, 6.05f, offsetZ);
        rotation = Quaternion.identity;
    }

    public void ConfigurePort(ushort port)
    {
        KcpTransport kcp = GetComponent<KcpTransport>();
        if (kcp != null && port > 0)
            kcp.port = port;
    }

    public override void OnStartHost()
    {
        base.OnStartHost();
        nextSpawnIndex = 0;
        OnSessionUpdated?.Invoke();
    }

    public override void OnStopHost()
    {
        base.OnStopHost();
        OnSessionUpdated?.Invoke();
    }

    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        GetSpawnTransform(nextSpawnIndex, out Vector3 spawnPos, out Quaternion spawnRot);
        nextSpawnIndex++;

        GameObject player = Instantiate(playerPrefab, spawnPos, spawnRot);
        player.name = $"Player_{conn.connectionId + 1}";
        NetworkServer.AddPlayerForConnection(conn, player);

        int count = Mathf.Max(1, numPlayers);
        if (GameManager.Instance != null)
            GameManager.Instance.UpdateDebtForPlayerCount(count);
        if (WerewolfAI.ActiveInstance != null)
            WerewolfAI.ActiveInstance.UpdateHealthForPlayerCount(count);

        Debug.Log($"[DebtHuntNetworkManager] Гравець підключився (connId={conn.connectionId}). Усього гравців: {count}/{maxConnections}.", this);
        OnSessionUpdated?.Invoke();
    }

    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        base.OnServerDisconnect(conn);

        int count = Mathf.Max(1, numPlayers);
        if (GameManager.Instance != null)
            GameManager.Instance.UpdateDebtForPlayerCount(count);
        if (WerewolfAI.ActiveInstance != null)
            WerewolfAI.ActiveInstance.UpdateHealthForPlayerCount(count);

        Debug.Log($"[DebtHuntNetworkManager] Гравець відключився (connId={conn.connectionId}). Залишилось: {count}/{maxConnections}.", this);
        OnSessionUpdated?.Invoke();
    }

    public override void OnClientConnect()
    {
        base.OnClientConnect();
        OnSessionUpdated?.Invoke();
    }

    public override void OnClientDisconnect()
    {
        base.OnClientDisconnect();
        OnSessionUpdated?.Invoke();
    }

    private void ResolveSpawnPointsIfEmpty()
    {
        if (baseSpawnPoints != null && baseSpawnPoints.Length > 0)
            return;

        GameObject container = GameObject.Find("SpawnPoints");
        if (container == null || container.transform.childCount == 0)
            return;

        baseSpawnPoints = new Transform[container.transform.childCount];
        for (int i = 0; i < container.transform.childCount; i++)
            baseSpawnPoints[i] = container.transform.GetChild(i);
    }
}
