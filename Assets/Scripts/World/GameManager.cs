using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

/// <summary>
/// Server-authoritative Mirror co-op economy, debt scaling (1-4 players), and revival coordinator.
/// Synchronizes shared balance, scaled targetDebt ($1000/$1500/$2000/$2500), debt state, and dead players via [SyncVar].
/// </summary>
public class GameManager : NetworkBehaviour
{
    public enum RunState
    {
        Playing,
        DebtPaidDecision,
        Extracted,
        EndlessHunt,
        CompleteVictory,
        Defeated,
        Escaped
    }

    public static GameManager Instance { get; private set; }

    [Header("Balance Config (Optional — auto-used if assigned)")]
    [SerializeField] private GameBalanceConfig balanceConfig;

    [Header("Player")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Inventory playerInventory;
    [SerializeField] private PlayerInventory slotInventory;

    [Header("Stage 2/6 — Economy & Scaled Debt")]
    [SerializeField] private int currentMoney = 0;
    [SerializeField] private int targetDebt = 1000;
    [SerializeField] private int baseSinglePlayerDebt = 1000;
    [SerializeField] private int debtPerAdditionalPlayer = 500;

    [Header("Stage 3 — Revive / Buyback")]
    [SerializeField] private int reviveCost = 150;
    [SerializeField] private Transform[] playerSpawnPoints;

    [Header("Cycle & Legacy Economy (Optional)")]
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private DebtManager debtManager;

    public event Action<int, int> OnEconomyChanged;
    public event Action OnDebtPaid;
    public event Action<RunState> OnRunStateChanged;
    public event Action<PlayerHealth> OnRevivePaid;

    [SyncVar(hook = nameof(OnSyncedMoneyChanged))]
    private int syncedCurrentMoney;

    [SyncVar(hook = nameof(OnSyncedDebtChanged))]
    private int syncedTargetDebt = 1000;

    [SyncVar(hook = nameof(OnSyncedDebtPaidChanged))]
    private bool syncedIsDebtPaid;

    [SyncVar(hook = nameof(OnSyncedRunStateChanged))]
    private int syncedRunState = (int)RunState.Playing;

    [SyncVar(hook = nameof(OnSyncedDeadCountChanged))]
    private int syncedUnpaidDeadCount;

    [SyncVar(hook = nameof(OnSyncedDeadCountChanged))]
    private int syncedPendingReviveCount;

    private readonly List<PlayerHealth> deadPlayers = new List<PlayerHealth>();
    private readonly List<PlayerHealth> paidReviveQueue = new List<PlayerHealth>();

    private bool localIsDebtPaid;
    private RunState localRunState = RunState.Playing;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;

    public PlayerController PlayerController => playerController;
    public Inventory PlayerInventory => playerInventory;
    public PlayerInventory SlotInventory => slotInventory != null ? slotInventory : global::PlayerInventory.LocalInventory;
    public DayNightCycle DayNightCycle => dayNightCycle != null ? dayNightCycle : global::DayNightCycle.Active;
    public MoneyManager MoneyManager => moneyManager;
    public DebtManager DebtManager => debtManager;

    public GameBalanceConfig BalanceConfig => balanceConfig != null ? balanceConfig : GameBalanceConfig.Active;
    public int CurrentMoney => IsNetworkActive ? syncedCurrentMoney : currentMoney;
    public int TargetDebt => IsNetworkActive ? syncedTargetDebt : targetDebt;
    public int ReviveCost => reviveCost;
    public bool IsDebtPaid => IsNetworkActive ? syncedIsDebtPaid : localIsDebtPaid;
    public bool CanPayDebt => !IsDebtPaid && CurrentMoney >= TargetDebt;
    public RunState CurrentRunState => IsNetworkActive ? (RunState)syncedRunState : localRunState;

    public bool HasUnpaidDeadPlayer => IsNetworkActive ? syncedUnpaidDeadCount > 0 : GetFirstUnpaidDeadPlayer() != null;
    public bool HasPendingRevive => IsNetworkActive ? syncedPendingReviveCount > 0 : paidReviveQueue.Count > 0;
    public bool CanPayRevive => HasUnpaidDeadPlayer && CurrentMoney >= reviveCost;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        ApplyBalanceConfig();

        if (dayNightCycle == null)
            dayNightCycle = GetComponent<DayNightCycle>();

        if (dayNightCycle == null)
            dayNightCycle = FindFirstObjectByType<DayNightCycle>();

        if (slotInventory == null)
            slotInventory = FindFirstObjectByType<PlayerInventory>();

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();

        currentMoney = Mathf.Max(0, currentMoney);
        targetDebt = Mathf.Max(1, targetDebt);
        reviveCost = Mathf.Max(0, reviveCost);
    }

    private void OnEnable()
    {
        DayNightCycle cycle = DayNightCycle;
        if (cycle != null)
        {
            cycle.OnDayStarted += HandleDayStarted;
            cycle.OnFinalNightEnded += HandleFinalNightEnded;
        }
    }

    private void OnDisable()
    {
        DayNightCycle cycle = DayNightCycle;
        if (cycle != null)
        {
            cycle.OnDayStarted -= HandleDayStarted;
            cycle.OnFinalNightEnded -= HandleFinalNightEnded;
        }
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        int connected = Mathf.Max(1, NetworkServer.connections.Count);
        syncedCurrentMoney = currentMoney;
        syncedTargetDebt = CalculateDebtForPlayerCount(connected);
        syncedIsDebtPaid = localIsDebtPaid;
        syncedRunState = (int)localRunState;
        SyncDeadCountsToNetwork();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (!IsNetworkActive)
            OnEconomyChanged?.Invoke(currentMoney, targetDebt);
    }

    internal void RestoreCampaign(DebtHunt.World.WorldCampaign save)
    {
        if (IsNetworkActive && !isServer) return;
        currentMoney = Mathf.Max(0,save.balance);
        targetDebt = save.debt>0 ? save.debt : CalculateDebtForPlayerCount(1);
        localIsDebtPaid = save.paid;
        localRunState = save.state;
        if (isServer)
        {
            syncedCurrentMoney=currentMoney;
            syncedTargetDebt=targetDebt;
            syncedIsDebtPaid=localIsDebtPaid;
            syncedRunState=(int)localRunState;
        }
        OnEconomyChanged?.Invoke(CurrentMoney,TargetDebt);
    }

    private void ApplyBalanceConfig()
    {
        if (balanceConfig != null)
            GameBalanceConfig.Active = balanceConfig;

        GameBalanceConfig cfg = BalanceConfig;
        if (cfg == null)
            return;

        baseSinglePlayerDebt = cfg.baseSinglePlayerDebt;
        debtPerAdditionalPlayer = cfg.debtPerAdditionalPlayer;
        reviveCost = cfg.reviveCost;
        targetDebt = cfg.CalculateDebtForPlayerCount(1);
    }

    public int CalculateDebtForPlayerCount(int playerCount)
    {
        GameBalanceConfig cfg = BalanceConfig;
        if (cfg != null)
            return cfg.CalculateDebtForPlayerCount(playerCount);

        int clamped = Mathf.Clamp(playerCount, 1, 4);
        return baseSinglePlayerDebt + (clamped - 1) * debtPerAdditionalPlayer;
    }

    /// <summary>
    /// Scales targetDebt by connected player count: 1 -> $1000, 2 -> $1500, 3 -> $2000, 4 -> $2500.
    /// </summary>
    public void UpdateDebtForPlayerCount(int playerCount)
    {
        if (IsNetworkActive && !isServer)
            return;

        if (IsDebtPaid || fixedDebt)
            return;

        int scaledDebt = CalculateDebtForPlayerCount(playerCount);
        targetDebt = scaledDebt;
        if (IsNetworkActive)
            syncedTargetDebt = scaledDebt;

        Debug.Log($"[GameManager] Масштабування боргу для {Mathf.Clamp(playerCount, 1, 4)} гравців → цільовий борг: ${scaledDebt}.", this);
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    // --- campaign: the debt is settled in parts and changes only at dawn ---

    internal bool fixedDebt;

    internal void SetDebt(int total)
    {
        if (IsNetworkActive && !isServer) return;
        targetDebt = Mathf.Max(1, total);
        if (IsNetworkActive) syncedTargetDebt = targetDebt;
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    internal void SettleDebt()
    {
        if ((IsNetworkActive && !isServer) || IsDebtPaid) return;
        localIsDebtPaid = true;
        if (IsNetworkActive) syncedIsDebtPaid = true;
        SetRunState(RunState.DebtPaidDecision);
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
        OnDebtPaid?.Invoke();
    }

    // Whoever stays after paying goes on with his days. On the last morning he is asked again.
    internal void Ask(bool open)
    {
        if (!IsNetworkActive || isServer) SetRunState(open ? RunState.DebtPaidDecision : RunState.Playing);
    }

    internal void BeginLastHunt()
    {
        if (!IsNetworkActive || isServer) SetRunState(RunState.EndlessHunt);
    }

    internal void Finish(RunState end)
    {
        if (!IsNetworkActive || isServer) SetRunState(end);
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0)
            return;

        if (IsNetworkActive && !isServer)
        {
            CmdAddMoney(amount);
            return;
        }

        ApplyAddMoneyAuthoritative(amount);
    }

    [Command(requiresAuthority = false)]
    public void CmdAddMoney(int amount)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyAddMoneyAuthoritative(amount);
    }

    private void ApplyAddMoneyAuthoritative(int amount)
    {
        if (amount <= 0)
            return;

        currentMoney = CurrentMoney + amount;
        if (IsNetworkActive)
            syncedCurrentMoney = currentMoney;

        if (moneyManager != null)
            moneyManager.AddMoney(amount);

        Debug.Log($"[GameManager] +${amount} до балансу команди. Поточний баланс: ${CurrentMoney} / ${TargetDebt}.", this);
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    public bool SpendMoney(int amount)
    {
        if (amount <= 0)
            return true;

        if (CurrentMoney < amount)
            return false;

        if (IsNetworkActive && !isServer)
        {
            CmdSpendMoney(amount);
            return true;
        }

        return ApplySpendMoneyAuthoritative(amount);
    }

    [Command(requiresAuthority = false)]
    public void CmdSpendMoney(int amount)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplySpendMoneyAuthoritative(amount);
    }

    private bool ApplySpendMoneyAuthoritative(int amount)
    {
        if (amount <= 0)
            return true;

        if (CurrentMoney < amount)
            return false;

        currentMoney = CurrentMoney - amount;
        if (IsNetworkActive)
            syncedCurrentMoney = currentMoney;

        if (moneyManager != null)
            moneyManager.SpendMoney(amount);

        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
        return true;
    }

    public bool TryPayFullDebt()
    {
        if (IsDebtPaid || CurrentMoney < TargetDebt)
            return false;

        if (IsNetworkActive && !isServer)
        {
            CmdPayFullDebt();
            return true;
        }

        return ApplyPayFullDebtAuthoritative();
    }

    [Command(requiresAuthority = false)]
    public void CmdPayFullDebt()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyPayFullDebtAuthoritative();
    }

    private bool ApplyPayFullDebtAuthoritative()
    {
        if (IsDebtPaid)
            return false;

        int debt = TargetDebt;
        if (CurrentMoney < debt)
            return false;

        currentMoney = CurrentMoney - debt;
        localIsDebtPaid = true;

        if (IsNetworkActive)
        {
            syncedCurrentMoney = currentMoney;
            syncedIsDebtPaid = true;
        }

        if (moneyManager != null)
            moneyManager.SpendMoney(debt);

        if (debtManager != null)
            debtManager.PayDebt(debt);

        SetRunState(RunState.DebtPaidDecision);

        Debug.Log(
            $"[GameManager] БОРГ ${debt} СПЛАЧЕНО ОДНИМ ПЛАТЕЖЕМ! Залишок на балансі: ${CurrentMoney}. " +
            "Оберіть дію: «Евакуюватися» або «Залишитися на полювання».",
            this);

        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
        OnDebtPaid?.Invoke();
        return true;
    }

    public void RegisterDeadPlayer(PlayerHealth player)
    {
        if (player == null)
            return;

        if (IsNetworkActive && !isServer)
            return;

        CleanupPlayerLists();
        if (!deadPlayers.Contains(player))
            deadPlayers.Add(player);

        SyncDeadCountsToNetwork();
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    public void NotifyPlayerRevivedInField(PlayerHealth player)
    {
        if (player == null)
            return;

        deadPlayers.Remove(player);
        paidReviveQueue.Remove(player);
        SyncDeadCountsToNetwork();
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    public bool TryPayRevive()
    {
        if (!HasUnpaidDeadPlayer || CurrentMoney < reviveCost)
            return false;

        if (IsNetworkActive && !isServer)
        {
            CmdPayRevive();
            return true;
        }

        return ApplyPayReviveAuthoritative();
    }

    [Command(requiresAuthority = false)]
    public void CmdPayRevive()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyPayReviveAuthoritative();
    }

    private bool ApplyPayReviveAuthoritative()
    {
        CleanupPlayerLists();
        PlayerHealth target = GetFirstUnpaidDeadPlayer();
        if (target == null || CurrentMoney < reviveCost)
            return false;

        currentMoney = CurrentMoney - reviveCost;
        if (IsNetworkActive)
            syncedCurrentMoney = currentMoney;

        if (moneyManager != null)
            moneyManager.SpendMoney(reviveCost);

        paidReviveQueue.Add(target);
        SyncDeadCountsToNetwork();

        Debug.Log(
            $"[GameManager] Викуп гравця '{target.name}' оплачено за ${reviveCost}! Залишок: ${CurrentMoney}. " +
            "Гравець відродиться наступного ранку на базі з повними 2 серцями.",
            this);

        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
        OnRevivePaid?.Invoke(target);
        return true;
    }

    public void ChooseEvacuate()
    {
        if (!IsDebtPaid)
            return;

        if (IsNetworkActive && !isServer)
        {
            CmdChooseEvacuate();
            return;
        }

        DayNightCycle cycle = DayNightCycle;
        if (cycle != null)
            cycle.SetPaused(true);

        SetRunState(RunState.Extracted);
        Debug.Log($"[GameManager] ЕВАКУАЦІЯ УСПІШНА! Ви виплатили борг і покинули ліс із залишком ${CurrentMoney}.", this);
    }

    [Command(requiresAuthority = false)]
    public void CmdChooseEvacuate()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ChooseEvacuate();
    }

    public void ChooseStayForHunt()
    {
        if (!IsDebtPaid)
            return;

        if (IsNetworkActive && !isServer)
        {
            CmdChooseStayForHunt();
            return;
        }

        SetRunState(RunState.EndlessHunt);

        FinalHuntManager finalHunt = FinalHuntManager.Instance != null
            ? FinalHuntManager.Instance
            : FindFirstObjectByType<FinalHuntManager>();

        if (finalHunt != null)
        {
            finalHunt.BeginFinalHunt();
        }
        else
        {
            DayNightCycle cycle = DayNightCycle;
            if (cycle != null)
                cycle.EnterPermanentNight();
        }

        Debug.LogWarning("[GameManager] ВИ ЗАЛИШИЛИСЯ НА ФІНАЛЬНЕ ПОЛЮВАННЯ! Постійна ніч, знищіть Вовкулаку для повної перемоги!", this);
    }

    [Command(requiresAuthority = false)]
    public void CmdChooseStayForHunt()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ChooseStayForHunt();
    }

    public void CompleteFinalHuntVictory()
    {
        if (IsNetworkActive && !isServer)
            return;

        DayNightCycle cycle = DayNightCycle;
        if (cycle != null)
            cycle.SetPaused(true);

        SetRunState(RunState.CompleteVictory);
        Debug.LogWarning($"[GameManager] ПОВНА ПЕРЕМОГА! Борг сплачено, Вовкулаку знищено! Залишок команди: ${CurrentMoney}.", this);
    }

    private void HandleDayStarted(int dayNumber)
    {
        if (IsNetworkActive && !isServer)
            return;

        CleanupPlayerLists();
        if (paidReviveQueue.Count == 0)
            return;

        for (int i = 0; i < paidReviveQueue.Count; i++)
        {
            PlayerHealth player = paidReviveQueue[i];
            if (player == null)
                continue;

            ResolveSpawnTransform(player, i, out Vector3 spawnPos, out Quaternion spawnRot);
            player.Respawn(spawnPos, spawnRot);
            deadPlayers.Remove(player);
        }

        paidReviveQueue.Clear();
        SyncDeadCountsToNetwork();
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    private void ResolveSpawnTransform(PlayerHealth player, int index, out Vector3 position, out Quaternion rotation)
    {
        if (playerSpawnPoints != null && playerSpawnPoints.Length > 0)
        {
            Transform point = playerSpawnPoints[index % playerSpawnPoints.Length];
            if (point != null)
            {
                position = point.position + Vector3.up * 1.0f;
                rotation = point.rotation;
                return;
            }
        }

        if (NetworkSessionManager.Instance != null)
        {
            NetworkSessionManager.Instance.GetSpawnTransform(index, out position, out rotation);
            return;
        }

        Transform preferred = player != null ? player.GetPreferredRespawnPoint() : null;
        if (preferred != null)
        {
            position = preferred.position + Vector3.up * 1.0f;
            rotation = preferred.rotation;
            return;
        }

        position = new Vector3(0f, 6.1f, -127f);
        rotation = Quaternion.identity;
    }

    private PlayerHealth GetFirstUnpaidDeadPlayer()
    {
        for (int i = 0; i < deadPlayers.Count; i++)
        {
            PlayerHealth p = deadPlayers[i];
            if (p != null && p.IsDead && !paidReviveQueue.Contains(p))
                return p;
        }

        return null;
    }

    private void CleanupPlayerLists()
    {
        for (int i = deadPlayers.Count - 1; i >= 0; i--)
        {
            if (deadPlayers[i] == null || !deadPlayers[i].IsDead)
                deadPlayers.RemoveAt(i);
        }

        for (int i = paidReviveQueue.Count - 1; i >= 0; i--)
        {
            if (paidReviveQueue[i] == null || !paidReviveQueue[i].IsDead)
                paidReviveQueue.RemoveAt(i);
        }
    }

    private void SyncDeadCountsToNetwork()
    {
        if (!IsNetworkActive || !isServer)
            return;

        int unpaid = 0;
        for (int i = 0; i < deadPlayers.Count; i++)
        {
            if (deadPlayers[i] != null && deadPlayers[i].IsDead && !paidReviveQueue.Contains(deadPlayers[i]))
                unpaid++;
        }

        syncedUnpaidDeadCount = unpaid;
        syncedPendingReviveCount = paidReviveQueue.Count;
    }

    private void HandleFinalNightEnded()
    {
        if (IsNetworkActive && !isServer)
            return;

        if (IsDebtPaid)
        {
            Debug.Log("[GameManager] 6-ту ніч успішно пережито — борг вже сплачено!", this);
            return;
        }

        SetRunState(RunState.Defeated);
        Debug.LogError(
            $"[GameManager] ПОРАЗКА! 6-та ніч закінчилася, а борг (${TargetDebt}) не сплачено. " +
            $"Поточний баланс команди: ${CurrentMoney}.",
            this);
    }

    private void SetRunState(RunState newState)
    {
        if (CurrentRunState == newState)
            return;

        localRunState = newState;
        if (IsNetworkActive && isServer)
            syncedRunState = (int)newState;

        OnRunStateChanged?.Invoke(newState);
    }

    private void OnSyncedMoneyChanged(int oldVal, int newVal)
    {
        currentMoney = newVal;
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    private void OnSyncedDebtChanged(int oldVal, int newVal)
    {
        targetDebt = newVal;
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    private void OnSyncedDebtPaidChanged(bool oldVal, bool newVal)
    {
        if (isServer) return; // The server tells its own listeners itself.
        localIsDebtPaid = newVal;
        if (newVal)
            OnDebtPaid?.Invoke();
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }

    private void OnSyncedRunStateChanged(int oldVal, int newVal)
    {
        if (isServer) return; // The server tells its own listeners itself.
        localRunState = (RunState)newVal;
        OnRunStateChanged?.Invoke(localRunState);
    }

    private void OnSyncedDeadCountChanged(int oldVal, int newVal)
    {
        OnEconomyChanged?.Invoke(CurrentMoney, TargetDebt);
    }
}
