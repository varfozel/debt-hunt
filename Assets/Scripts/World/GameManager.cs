using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central reference holder and Stage 2/3 run, economy & revival coordinator.
/// Manages shared team balance (currentMoney), target debt (targetDebt),
/// 6-day win/loss state, and dead teammate buyback / next-morning revival.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum RunState
    {
        Playing,
        DebtPaidDecision,
        Extracted,
        EndlessHunt,
        CompleteVictory,
        Defeated
    }

    public static GameManager Instance { get; private set; }

    [Header("Player")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Inventory playerInventory;
    [SerializeField] private PlayerInventory slotInventory;

    [Header("Stage 2 — Economy & Debt")]
    [SerializeField] private int currentMoney = 0;
    [SerializeField] private int targetDebt = 1000;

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

    private readonly List<PlayerHealth> deadPlayers = new List<PlayerHealth>();
    private readonly List<PlayerHealth> paidReviveQueue = new List<PlayerHealth>();

    private bool isDebtPaid;
    private RunState runState = RunState.Playing;

    public PlayerController PlayerController => playerController;
    public Inventory PlayerInventory => playerInventory;
    public PlayerInventory SlotInventory => slotInventory != null ? slotInventory : global::PlayerInventory.LocalInventory;
    public DayNightCycle DayNightCycle => dayNightCycle != null ? dayNightCycle : global::DayNightCycle.Active;
    public MoneyManager MoneyManager => moneyManager;
    public DebtManager DebtManager => debtManager;

    public int CurrentMoney => currentMoney;
    public int TargetDebt => targetDebt;
    public int ReviveCost => reviveCost;
    public bool IsDebtPaid => isDebtPaid;
    public bool CanPayDebt => !isDebtPaid && currentMoney >= targetDebt;
    public RunState CurrentRunState => runState;

    public bool HasUnpaidDeadPlayer => GetFirstUnpaidDeadPlayer() != null;
    public bool HasPendingRevive => paidReviveQueue.Count > 0;
    public bool CanPayRevive => HasUnpaidDeadPlayer && currentMoney >= reviveCost;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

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

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        OnEconomyChanged?.Invoke(currentMoney, targetDebt);
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0)
            return;

        currentMoney += amount;

        if (moneyManager != null)
            moneyManager.AddMoney(amount);

        Debug.Log($"[GameManager] +${amount} до балансу команди. Поточний баланс: ${currentMoney} / ${targetDebt}.", this);
        OnEconomyChanged?.Invoke(currentMoney, targetDebt);
    }

    public bool SpendMoney(int amount)
    {
        if (amount <= 0)
            return true;

        if (currentMoney < amount)
            return false;

        currentMoney -= amount;

        if (moneyManager != null)
            moneyManager.SpendMoney(amount);

        OnEconomyChanged?.Invoke(currentMoney, targetDebt);
        return true;
    }

    public void NotifyPlayerRevivedInField(PlayerHealth player)
    {
        if (player == null)
            return;

        deadPlayers.Remove(player);
        paidReviveQueue.Remove(player);
    }

    public bool TryPayFullDebt()
    {
        if (isDebtPaid)
        {
            Debug.Log("[GameManager] Борг вже сплачено!", this);
            return false;
        }

        if (currentMoney < targetDebt)
        {
            Debug.Log($"[GameManager] Недостатньо коштів для сплати боргу: ${currentMoney} / ${targetDebt}.", this);
            return false;
        }

        currentMoney -= targetDebt;
        isDebtPaid = true;

        if (moneyManager != null)
            moneyManager.SpendMoney(targetDebt);

        if (debtManager != null)
            debtManager.PayDebt(targetDebt);

        SetRunState(RunState.DebtPaidDecision);

        Debug.Log(
            $"[GameManager] БОРГ ${targetDebt} СПЛАЧЕНО ОДНИМ ПЛАТЕЖЕМ! Залишок на балансі: ${currentMoney}. " +
            "Оберіть дію: «Евакуюватися» або «Залишитися на полювання».",
            this);

        OnEconomyChanged?.Invoke(currentMoney, targetDebt);
        OnDebtPaid?.Invoke();
        return true;
    }

    public void RegisterDeadPlayer(PlayerHealth player)
    {
        if (player == null)
            return;

        CleanupPlayerLists();
        if (!deadPlayers.Contains(player))
            deadPlayers.Add(player);
    }

    public bool TryPayRevive()
    {
        CleanupPlayerLists();
        PlayerHealth target = GetFirstUnpaidDeadPlayer();
        if (target == null)
        {
            Debug.Log("[GameManager] Немає загиблого гравця, який потребує викупу.", this);
            return false;
        }

        if (currentMoney < reviveCost)
        {
            Debug.Log($"[GameManager] Недостатньо коштів для викупу напарника: ${currentMoney} / ${reviveCost}.", this);
            return false;
        }

        currentMoney -= reviveCost;
        if (moneyManager != null)
            moneyManager.SpendMoney(reviveCost);

        paidReviveQueue.Add(target);

        Debug.Log(
            $"[GameManager] Викуп гравця '{target.name}' оплачено за ${reviveCost}! Залишок: ${currentMoney}. " +
            "Гравець відродиться наступного ранку на базі з повними 2 серцями.",
            this);

        OnEconomyChanged?.Invoke(currentMoney, targetDebt);
        OnRevivePaid?.Invoke(target);
        return true;
    }

    public void ChooseEvacuate()
    {
        if (!isDebtPaid)
            return;

        DayNightCycle cycle = DayNightCycle;
        if (cycle != null)
            cycle.SetPaused(true);

        SetRunState(RunState.Extracted);
        Debug.Log($"[GameManager] ЕВАКУАЦІЯ УСПІШНА! Ви виплатили борг і покинули ліс із залишком ${currentMoney}.", this);
    }

    public void ChooseStayForHunt()
    {
        if (!isDebtPaid)
            return;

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

    public void CompleteFinalHuntVictory()
    {
        DayNightCycle cycle = DayNightCycle;
        if (cycle != null)
            cycle.SetPaused(true);

        SetRunState(RunState.CompleteVictory);
        Debug.LogWarning($"[GameManager] ПОВНА ПЕРЕМОГА! Борг сплачено, Вовкулаку знищено! Залишок команди: ${currentMoney}.", this);
    }

    private void HandleDayStarted(int dayNumber)
    {
        CleanupPlayerLists();
        if (paidReviveQueue.Count == 0)
            return;

        for (int i = 0; i < paidReviveQueue.Count; i++)
        {
            PlayerHealth player = paidReviveQueue[i];
            if (player == null)
                continue;

            Vector3 spawnPos;
            Quaternion spawnRot;
            ResolveSpawnTransform(player, i, out spawnPos, out spawnRot);

            player.Respawn(spawnPos, spawnRot);
            deadPlayers.Remove(player);
        }

        paidReviveQueue.Clear();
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

        Transform preferred = player != null ? player.GetPreferredRespawnPoint() : null;
        if (preferred != null)
        {
            position = preferred.position + Vector3.up * 1.0f;
            rotation = preferred.rotation;
            return;
        }

        GameObject namedSpawn = GameObject.Find("SpawnPoint_01");
        if (namedSpawn != null)
        {
            position = namedSpawn.transform.position + Vector3.up * 1.0f;
            rotation = namedSpawn.transform.rotation;
            return;
        }

        position = new Vector3(0f, 1.1f, -5f);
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

    private void HandleFinalNightEnded()
    {
        if (isDebtPaid)
        {
            Debug.Log("[GameManager] 6-ту ніч успішно пережито — борг вже сплачено!", this);
            return;
        }

        SetRunState(RunState.Defeated);
        Debug.LogError(
            $"[GameManager] ПОРАЗКА! 6-та ніч закінчилася, а борг (${targetDebt}) не сплачено. " +
            $"Поточний баланс команди: ${currentMoney}.",
            this);
    }

    private void SetRunState(RunState newState)
    {
        if (runState == newState)
            return;

        runState = newState;
        OnRunStateChanged?.Invoke(runState);
    }
}
