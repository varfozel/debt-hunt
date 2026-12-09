using System;
using UnityEngine;

public class FinalHuntManager : MonoBehaviour
{
    public static FinalHuntManager Instance { get; private set; }

    [Header("References (Auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private WerewolfAI werewolf;
    [SerializeField] private DebtOutcomeUI outcomeUI;

    public event Action OnFinalHuntStarted;
    public event Action OnFinalHuntCompleted;

    private bool isFinalHuntActive;
    private bool isHuntCompleted;

    public bool IsFinalHuntActive => isFinalHuntActive;
    public bool IsHuntCompleted => isHuntCompleted;
    public WerewolfAI TrackedWerewolf => ResolveWerewolf();

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void OnEnable()
    {
        WerewolfAI target = ResolveWerewolf();
        if (target != null)
            target.OnWerewolfKilled += HandleWerewolfKilled;
    }

    private void OnDisable()
    {
        if (werewolf != null)
            werewolf.OnWerewolfKilled -= HandleWerewolfKilled;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void BeginFinalHunt()
    {
        if (isFinalHuntActive || isHuntCompleted)
            return;

        ResolveReferences();

        isFinalHuntActive = true;

        // Lock into permanent night with no timer defeat
        if (dayNightCycle != null)
            dayNightCycle.EnterPermanentNight();

        // Ensure Werewolf is subscribed and active on the map
        if (werewolf != null)
        {
            werewolf.OnWerewolfKilled -= HandleWerewolfKilled;
            werewolf.OnWerewolfKilled += HandleWerewolfKilled;
            werewolf.ActivateForFinalHunt();
        }

        Debug.LogWarning(
            "[FinalHuntManager] РЕЖИМ ФІНАЛЬНОГО ПОЛЮВАННЯ АКТИВОВАНО! " +
            "Постійна ніч без таймера поразки. Осліпіть Вовкулаку фаєром або розрядом електропаркана та знищіть мисливською зброєю!",
            this);

        OnFinalHuntStarted?.Invoke();
    }

    private void HandleWerewolfKilled()
    {
        if (isHuntCompleted)
            return;

        ResolveReferences();
        isFinalHuntActive = false;
        isHuntCompleted = true;

        if (gameManager != null)
            gameManager.CompleteFinalHuntVictory();

        if (outcomeUI != null)
            outcomeUI.ShowCompleteVictoryBanner();

        OnFinalHuntCompleted?.Invoke();
    }

    private void ResolveReferences()
    {
        if (gameManager == null)
            gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

        if (dayNightCycle == null)
            dayNightCycle = DayNightCycle.Active != null ? DayNightCycle.Active : FindFirstObjectByType<DayNightCycle>();

        ResolveWerewolf();

        if (outcomeUI == null)
            outcomeUI = DebtOutcomeUI.Instance != null ? DebtOutcomeUI.Instance : FindFirstObjectByType<DebtOutcomeUI>();
    }

    private WerewolfAI ResolveWerewolf()
    {
        if (werewolf == null)
            werewolf = WerewolfAI.ActiveInstance != null ? WerewolfAI.ActiveInstance : FindFirstObjectByType<WerewolfAI>();

        return werewolf;
    }
}
