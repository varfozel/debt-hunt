using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public enum WerewolfState
{
    Inactive,
    Patrol,
    Investigate,
    Alert,
    Chase,
    Search,
    RetreatAfterHit,
    Stunned,
    // Campaign only
    Asleep,
    GoingHome,
    Breaking,
    Lured,
    Howling,
    Stalking
}

[RequireComponent(typeof(NavMeshAgent))]
public class WerewolfAI : NetworkBehaviour
{
    public static WerewolfAI ActiveInstance { get; private set; }
    public static readonly System.Collections.Generic.List<WerewolfAI> All = new System.Collections.Generic.List<WerewolfAI>();

    private const int SoundGrowl = 0;
    private const int SoundStep = 1;
    private const int SoundRoar = 2;
    private const int SoundStun = 3;
    private const int SoundBreath = 4;
    private const int SoundSnarl = 5;

    [Header("References (Auto-resolved if empty)")]
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private BaseGenerator baseGenerator;
    [SerializeField] private PlayerHealth targetPlayerHealth;
    [SerializeField] private PlayerFlashlight targetFlashlight;
    [SerializeField] private PlayerController targetPlayerController;
    [SerializeField] private GameObject visualRoot;
    internal GameObject Body => visualRoot;

    [Header("Animation & VFX")]
    [SerializeField] private Animator animator;
    [SerializeField] private ParticleSystem shadowTrailParticles;

    [Header("Lair & Patrol Points")]
    [SerializeField] private Vector3 lairPosition = new Vector3(25f, 10f, 128f);
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private Transform[] basePerimeterPoints;
    [SerializeField] private float patrolArriveDistance = 2.2f;
    [SerializeField] private float patrolPauseDuration = 2.0f;
    [SerializeField] [Range(0f, 1f)] private float generatorPatrolLureChance = 0.55f;

    [Header("Movement Speeds")]
    [SerializeField] private float patrolSpeed = 4.2f;
    [SerializeField] private float investigateSpeed = 5.4f;
    [SerializeField] private float chaseSpeed = 8.3f;
    [SerializeField] private float retreatSpeed = 6.0f;

    [Header("Detection, Alert & Search")]
    [SerializeField] private float closeDetectionRadius = 3.5f;
    [SerializeField] private float flashlightDirectNoticeRadius = 26f;
    [SerializeField] private float flashlightBeamSpotNoticeRadius = 12f;
    [SerializeField] private float chaseMaintainSightRange = 18f;
    [SerializeField] private float loseTargetDuration = 4.5f;
    [SerializeField] private float investigateWaitDuration = 3.5f;
    [SerializeField] private float alertTelegraphMinDuration = 0.65f;
    [SerializeField] private float alertTelegraphMaxDuration = 0.85f;
    [SerializeField] private float searchLookAroundDuration = 4.5f;
    [SerializeField] private LayerMask visionObstructionMask = ~0;

    [Header("Combat & 2-Heart Rule")]
    [SerializeField] private float attackRange = 2.3f;
    [SerializeField] private float minRetreatDuration = 10f;
    [SerializeField] private float maxRetreatDuration = 12f;
    [SerializeField] private float minRetreatDistance = 25f;
    [SerializeField] private float maxRetreatDistance = 35f;

    [Header("Stun & Electric Fence Repel")]
    [SerializeField] private float repelStunDuration = 4f;
    [SerializeField] private float fenceExposedDuration = 6f;

    [Header("Stage 5 — Final Hunt Health & Exposure")]
    [SerializeField] private float baseSinglePlayerHealth = 100f;
    [SerializeField] private float healthPerAdditionalPlayer = 40f;
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;

    [Header("Audio (Optional — synthesized if empty)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip growlClip;
    [SerializeField] private AudioClip footstepClip;
    [SerializeField] private AudioClip roarClip;
    [SerializeField] private AudioClip stunClip;

    public event Action<float, float> OnHealthChanged;
    public event Action OnWerewolfKilled;

    [SyncVar]
    private int syncedState = (int)WerewolfState.Inactive;

    [SyncVar(hook = nameof(OnSyncedMaxHealthChanged))]
    private float syncedMaxHealth = 100f;

    [SyncVar(hook = nameof(OnSyncedHealthChanged))]
    private float syncedCurrentHealth = 100f;

    [SyncVar]
    private bool syncedIsExposed;

    [SyncVar(hook = nameof(OnSyncedDeadChanged))]
    private bool syncedIsDead;

    [SyncVar(hook = nameof(OnSyncedVisibleChanged))]
    private bool syncedIsVisible;

    private NavMeshAgent agent;
    private Collider rootCollider;

    private WerewolfState currentState = WerewolfState.Inactive;
    private int lastPatrolIndex = -1;
    private float stateTimer;
    private float loseTargetTimer;
    private Vector3 investigateTarget;
    private Vector3 lastKnownPlayerPos;
    private Vector3 alertLookTarget;
    private float searchBaseYaw;
    private float searchElapsed;
    private bool arrivedAtDestination;
    private float exposedTimer;
    private bool isDead;

    // Anti-stuck navigation recovery & procedural visual locomotion
    private Vector3 stuckCheckAnchor;
    private float stuckCheckTimer;
    private int failedMoves;
    private float stridePhase;
    private float smoothedSpeed, forwardSpeed;
    private float smoothedLeanAngle;

    private float growlTimer;
    private float footstepTimer;
    private AudioClip synthGrowl;
    private AudioClip synthStep;
    private AudioClip synthRoar;
    private AudioClip synthStun;
    private Vector3 lastFramePos;

    private static readonly int AnimSpeedHash = Animator.StringToHash("Speed");
    private static readonly int AnimIsChasingHash = Animator.StringToHash("IsChasing");
    private static readonly int AnimIsStunnedHash = Animator.StringToHash("IsStunned");
    private static readonly int AnimIsDeadHash = Animator.StringToHash("IsDead");
    private static readonly int AnimAttackTriggerHash = Animator.StringToHash("AttackTrigger");

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool IsAuthoritative => !IsNetworkActive || isServer;

    public WerewolfState CurrentState => IsNetworkActive ? (WerewolfState)syncedState : currentState;
    public bool IsActiveInWorld => !IsDead && CurrentState != WerewolfState.Inactive;
    public bool IsChasingPlayer => !IsDead && (CurrentState == WerewolfState.Chase || CurrentState == WerewolfState.Alert);
    public bool IsDead => IsNetworkActive ? syncedIsDead : isDead;
    public float MaxHealth => IsNetworkActive ? syncedMaxHealth : maxHealth;
    public float CurrentHealth => IsNetworkActive ? syncedCurrentHealth : currentHealth;
    public float HealthNormalized => MaxHealth > 0f ? Mathf.Clamp01(CurrentHealth / MaxHealth) : 0f;
    public bool IsExposed => IsNetworkActive ? syncedIsExposed : !isDead && exposedTimer > 0f; // Dazed is not open: the live wire dazes him for longer.

    private DebtHunt.World.HuntRoutes routes;

    // The campaign decides when he sleeps, what he hears tonight and whether he can die.
    private DebtHunt.World.CampaignHunt den;
    private DebtHunt.World.CampaignRules.Senses senses = new DebtHunt.World.CampaignRules.Senses { sight = 1f, hearing = 1f, speed = 1f };
    private DebtHunt.World.NightRule rule;
    private DebtHunt.World.WorldDevice door;
    private Vector3 doorstep;
    private float attackWindup;
    private float bangTimer;
    private bool bangSwung;
    private float fenceCooldown;
    private float moodTimer;
    private bool resting;
    private bool mortal;
    private bool beaten;
    private int crowd = 1;

    private float PatrolSpeed => (den != null ? 5f : patrolSpeed) * senses.speed;
    private float InvestigateSpeed => investigateSpeed * senses.speed;
    private float ChaseSpeed => chaseSpeed * senses.speed;
    public bool IsAsleep => CurrentState == WerewolfState.Asleep;
    internal bool Beaten => beaten;
    internal bool Mortal => mortal;

    internal void Join(DebtHunt.World.CampaignHunt hunt, int players)
    {
        den = hunt;
        crowd = players;
        ApplyBalanceConfig();
        maxHealth = CalculateScaledHealth(players);
        currentHealth = maxHealth;
        isDead = false;
        SyncNetworkVariables();
        EnterInactive();
    }

    internal void BeginHunt(DebtHunt.World.CampaignRules.Senses tonight, DebtHunt.World.NightRule nightRule, bool final)
    {
        senses = tonight;
        rule = nightRule;
        resting = false;
        mortal = final;
        beaten = dawn = false;
        maxHealth = CalculateScaledHealth(crowd);
        currentHealth = maxHealth;
        if (currentState == WerewolfState.Inactive || (currentState == WerewolfState.Asleep && !SomebodyWithin(60f)))
            ActivateForNight();
        else if (currentState == WerewolfState.Asleep || currentState == WerewolfState.GoingHome)
        {
            BroadcastSound(SoundRoar, 0.7f);
            EnterPatrol();
        }
        else
            SyncNetworkVariables();
    }

    private bool SomebodyWithin(float metres)
    {
        PlayerHealth near = FindNearestAlivePlayer(transform.position);
        return near != null && Vector3.Distance(near.transform.position, transform.position) < metres;
    }

    private bool SomebodyAtLair()
    {
        PlayerHealth near = FindNearestAlivePlayer(lairPosition);
        return near != null && Vector3.Distance(near.transform.position, lairPosition) < 60f;
    }

    /// <summary>Daylight. He can be seen asleep in his lair.</summary>
    internal void BeginRest(bool inLair)
    {
        resting = true;
        mortal = false;
        beaten = false;
        senses = new DebtHunt.World.CampaignRules.Senses { sight = 1f, hearing = 1f, speed = 1f };
        bedtime = inLair;
        // Nobody may see him dissolve in the first light or appear in his bed: he runs until no one is near.
        dawn = currentState != WerewolfState.Inactive && currentState != WerewolfState.Asleep && (SomebodyWithin(90f) || SomebodyAtLair());
        if (dawn)
        {
            beaten = true;
            EnterGoingHome();
            return;
        }
        Rest();
    }

    private bool dawn, bedtime;

    private void Rest()
    {
        dawn = beaten = false;
        EnterInactive();
        if (bedtime)
            FallAsleep();
    }

    internal void Withdraw()
    {
        if (isDead) return;
        resting = true;
        EnterInactive();
    }

    private void FallAsleep()
    {
        ShowBody(lairPosition);
        currentState = WerewolfState.Asleep;
        moodTimer = 0f;
        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
        }
        SyncNetworkVariables();
    }

    private void ShowBody(Vector3 where)
    {
        Vector3 at = SampleNavMeshPoint(where, 18f, where);
        transform.position = at;
        if (visualRoot != null)
        {
            visualRoot.SetActive(true);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
        }
        if (rootCollider != null)
            rootCollider.enabled = true;
        if (agent != null)
        {
            agent.enabled = true;
            agent.Warp(at);
            agent.isStopped = false;
        }
    }

    public void ConfigurePatrol(Vector3 lair, Transform[] points, DebtHunt.World.HuntRoutes navigation = null)
    {
        routes = navigation;
        lairPosition = lair;
        patrolPoints = points;
    }

    private void Awake()
    {
        if (ActiveInstance == null)
            ActiveInstance = this;
        All.Add(this);

        agent = GetComponent<NavMeshAgent>();
        rootCollider = GetComponent<Collider>();

        if (visualRoot == null)
        {
            Transform visualChild = transform.Find("Visual");
            if (visualChild == null)
                visualChild = transform.Find("VisualRoot");
            if (visualChild != null)
                visualRoot = visualChild.gameObject;
        }

        if (animator == null && visualRoot != null)
            animator = visualRoot.GetComponentInChildren<Animator>(true);

        if (shadowTrailParticles == null)
            shadowTrailParticles = GetComponentInChildren<ParticleSystem>(true);

        lastFramePos = transform.position;
        EnsureAudio();
    }

    private void OnEnable()
    {
        ResolveReferences();

        NoiseSystem.OnNoiseEmitted += HandleNoiseEmitted;

        if (dayNightCycle != null)
        {
            dayNightCycle.OnDayStarted += HandleDayStarted;
            dayNightCycle.OnNightStarted += HandleNightStarted;
        }
    }

    private void OnDisable()
    {
        NoiseSystem.OnNoiseEmitted -= HandleNoiseEmitted;

        if (dayNightCycle != null)
        {
            dayNightCycle.OnDayStarted -= HandleDayStarted;
            dayNightCycle.OnNightStarted -= HandleNightStarted;
        }
    }

    public override void OnStartServer()
    {
        base.OnStartServer();

        ApplyBalanceConfig();
        int players = Mathf.Max(1, NetworkServer.connections.Count);
        crowd = players;
        maxHealth = CalculateScaledHealth(players);
        currentHealth = maxHealth;
        isDead = false;
        SyncNetworkVariables();

        if (routes != null)
            return;

        if (dayNightCycle != null && dayNightCycle.IsNight)
            ActivateForNight();
        else
            EnterInactive();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (!isServer)
        {
            if (agent != null)
                agent.enabled = false;

            ApplyClientVisibility(syncedIsVisible, syncedIsDead);
        }
    }

    private void OnDestroy()
    {
        All.Remove(this);
        if (ActiveInstance == this)
            ActiveInstance = null;
    }

    private void Start()
    {
        ResolveReferences();

        if (IsNetworkActive || routes != null)
            return;

        ApplyBalanceConfig();
        maxHealth = Mathf.Max(1f, baseSinglePlayerHealth);
        currentHealth = maxHealth;
        isDead = false;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (dayNightCycle != null && dayNightCycle.IsNight)
            ActivateForNight();
        else
            EnterInactive();
    }

    private void Update()
    {
        UpdateAnimatorAndShadowTrail();
        UpdateProceduralVisualMotion();

        if (!IsAuthoritative)
            return;

        if (isDead || currentState == WerewolfState.Inactive)
            return;

        if (exposedTimer > 0f)
            exposedTimer = Mathf.Max(0f, exposedTimer - Time.deltaTime);

        SyncNetworkVariables();
        UpdateAmbientAudio();
        UpdateSmoothFacing();
        if (routes != null && agent.enabled && agent.isOnNavMesh && !agent.pathPending)
        {
            // A previously sealed room may become reachable during the search pause.
            if (currentState != WerewolfState.Asleep && currentState != WerewolfState.Stunned &&
                routes.DoorChanged && routes.Blocked && arrivedAtDestination &&
                (currentState == WerewolfState.Search || currentState == WerewolfState.Investigate))
            {
                arrivedAtDestination = false;
                agent.isStopped = false;
            }
            if (!agent.isStopped && !arrivedAtDestination)
                routes.Advance(agent);
        }
        CheckAntiStuckRecovery();

        switch (currentState)
        {
            case WerewolfState.Patrol:
                UpdatePatrol();
                break;
            case WerewolfState.Investigate:
                UpdateInvestigate();
                break;
            case WerewolfState.Alert:
                UpdateAlert();
                break;
            case WerewolfState.Chase:
                UpdateChase();
                break;
            case WerewolfState.Search:
                UpdateSearch();
                break;
            case WerewolfState.RetreatAfterHit:
                UpdateRetreatAfterHit();
                break;
            case WerewolfState.Stunned:
                UpdateStunned();
                break;
            case WerewolfState.Asleep:
                UpdateAsleep();
                break;
            case WerewolfState.GoingHome:
                UpdateGoingHome();
                break;
            case WerewolfState.Breaking:
                UpdateBreaking();
                break;
            case WerewolfState.Lured:
                UpdateLured();
                break;
            case WerewolfState.Howling:
                UpdateHowling();
                break;
            case WerewolfState.Stalking:
                UpdateStalking();
                break;
        }

        if (den != null)
            TouchFence();
    }

    private void ApplyBalanceConfig()
    {
        GameBalanceConfig cfg = GameBalanceConfig.Active;
        if (cfg == null)
            return;

        baseSinglePlayerHealth = cfg.werewolfBaseHealth;
        healthPerAdditionalPlayer = cfg.werewolfHealthPerExtraPlayer;
        alertTelegraphMinDuration = Mathf.Max(0.4f, cfg.werewolfAlertDuration - 0.1f);
        alertTelegraphMaxDuration = cfg.werewolfAlertDuration + 0.1f;
        searchLookAroundDuration = cfg.werewolfSearchDuration;
        minRetreatDistance = cfg.werewolfRetreatMinDistance;
        maxRetreatDistance = cfg.werewolfRetreatMaxDistance;
    }

    public float CalculateScaledHealth(int playerCount)
    {
        // The last hunt is a fight, not three lucky shots.
        if (mortal)
            return DebtHunt.World.CampaignRules.LastHealth * Mathf.Clamp(playerCount, 1, 4);

        if (GameBalanceConfig.Active != null)
            return GameBalanceConfig.Active.CalculateWerewolfHealthForPlayerCount(playerCount);

        int clamped = Mathf.Clamp(playerCount, 1, 4);
        return Mathf.Max(1f, baseSinglePlayerHealth + (clamped - 1) * healthPerAdditionalPlayer);
    }

    public void UpdateHealthForPlayerCount(int playerCount)
    {
        crowd = playerCount;
        if (!IsAuthoritative || isDead)
            return;

        ApplyBalanceConfig();
        float newMax = CalculateScaledHealth(playerCount);
        if (Mathf.Approximately(newMax, maxHealth))
            return;

        float ratio = maxHealth > 0.01f ? Mathf.Clamp01(currentHealth / maxHealth) : 1f;
        maxHealth = newMax;
        currentHealth = Mathf.Clamp(Mathf.Round(newMax * ratio), 1f, newMax);
        SyncNetworkVariables();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        Debug.Log($"[WerewolfAI] Масштабування HP монстра для {Mathf.Clamp(playerCount, 1, 4)} гравців: {currentHealth:F0}/{maxHealth:F0}.", this);
    }

    #region Public API & Mirror Commands

    public void RepelFromBase(Vector3 outsidePosition)
    {
        if (!IsAuthoritative || isDead || currentState == WerewolfState.Inactive)
            return;

        Vector3 safeOutside = SampleNavMeshPoint(outsidePosition, 10f, outsidePosition);

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.Warp(safeOutside);
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        else
        {
            transform.position = safeOutside;
        }

        // The switch of the generator drives him off. It is no free shot at a wolf that lies there.
        if (den != null)
        {
            if (agent != null && agent.enabled)
                agent.isStopped = false;
            BroadcastSound(SoundStun, 0.9f);
            EnterRetreatAfterHit(den.Home);
            return;
        }

        currentState = WerewolfState.Stunned;
        stateTimer = repelStunDuration;
        exposedTimer = Mathf.Max(exposedTimer, fenceExposedDuration);
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        BroadcastSound(SoundStun, 0.9f);
        Debug.LogWarning(
            $"[WerewolfAI] Електропаркан відкинув Вовкулаку за базу ({safeOutside})! " +
            $"Оглушення {repelStunDuration:F1} с, вразливість {fenceExposedDuration:F1} с!",
            this);
    }

    public void ApplyFlareBlind(float stunSeconds, float exposedSeconds)
    {
        if (IsNetworkActive && !isServer)
        {
            CmdApplyFlareBlind(stunSeconds, exposedSeconds);
            return;
        }

        ApplyFlareBlindAuthoritative(stunSeconds, exposedSeconds);
    }

    [Command(requiresAuthority = false)]
    private void CmdApplyFlareBlind(float stunSeconds, float exposedSeconds)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyFlareBlindAuthoritative(stunSeconds, exposedSeconds);
    }

    private void ApplyFlareBlindAuthoritative(float stunSeconds, float exposedSeconds)
    {
        if (isDead || currentState == WerewolfState.Inactive)
            return;

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        // The rest of another state's time, 20 s at a door, is not part of the stun.
        stateTimer = currentState == WerewolfState.Stunned ? Mathf.Max(stateTimer, stunSeconds) : stunSeconds;
        currentState = WerewolfState.Stunned;
        exposedTimer = Mathf.Max(exposedTimer, exposedSeconds);
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        BroadcastSound(SoundStun, 0.95f);
        Debug.LogWarning(
            $"[WerewolfAI] ОСЛІПЛЕНИЙ СИГНАЛЬНИМ ФАЄРОМ! Оглушення {stunSeconds:F1} с, вразливий до критичної шкоди ({exposedSeconds:F1} с)!",
            this);
    }

    public float TakeWeaponDamage(float normalDamage, float exposedCriticalDamage, Vector3 hitPoint)
    {
        if (IsNetworkActive && !isServer)
        {
            CmdTakeWeaponDamage(normalDamage, exposedCriticalDamage, hitPoint);
            return IsExposed ? exposedCriticalDamage : normalDamage;
        }

        return ApplyWeaponDamageAuthoritative(normalDamage, exposedCriticalDamage, hitPoint);
    }

    [Command(requiresAuthority = false)]
    private void CmdTakeWeaponDamage(float normalDamage, float exposedCriticalDamage, Vector3 hitPoint)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ApplyWeaponDamageAuthoritative(normalDamage, exposedCriticalDamage, hitPoint);
    }

    private float ApplyWeaponDamageAuthoritative(float normalDamage, float exposedCriticalDamage, Vector3 hitPoint)
    {
        if (isDead || currentState == WerewolfState.Inactive)
            return 0f;

        bool isCritical = IsExposed;
        float damage = isCritical ? exposedCriticalDamage : normalDamage;
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        SyncNetworkVariables();
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        if (currentHealth > 0f)
            TriggerHitAnimation();

        if (isCritical)
        {
            BroadcastSound(SoundStun, 0.85f);
            Debug.LogWarning(
                $"[WerewolfAI] КРИТИЧНЕ ВЛУЧАННЯ ({damage:F0} шкоди)! HP: {currentHealth:F0}/{maxHealth:F0}.",
                this);
        }
        else
        {
            Debug.Log(
                $"[WerewolfAI] Слабке влучання ({damage:F0} шкоди — монстр у тіні!). " +
                $"Осліпіть фаєром або розрядом електропаркана для критичної шкоди! HP: {currentHealth:F0}/{maxHealth:F0}.",
                this);
        }

        if (currentHealth <= 0f)
        {
            if (den != null && !mortal)
                Flee();
            else
                KillWerewolf();
            return damage;
        }

        if (!beaten && currentState != WerewolfState.Stunned && currentState != WerewolfState.RetreatAfterHit)
        {
            PlayerHealth nearest = FindNearestAlivePlayer(hitPoint);
            if (nearest != null)
                EnterChase(nearest, "постріл мисливської зброї");
            else
                EnterInvestigate(hitPoint, "постріл");
        }

        return damage;
    }

    public void ActivateForFinalHunt()
    {
        if (!IsAuthoritative || isDead)
            return;

        if (currentState == WerewolfState.Inactive)
            ActivateForNight();

        Debug.LogWarning("[WerewolfAI] ФІНАЛЬНЕ ПОЛЮВАННЯ РОЗПОЧАТО! Вовкулака вийшов на бій!", this);
    }

    private void KillWerewolf()
    {
        if (isDead)
            return;

        isDead = true;
        currentHealth = 0f;
        exposedTimer = 0f;
        currentState = WerewolfState.Inactive;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.enabled = false;
        }

        ApplyDeathVisuals();
        BroadcastSound(SoundRoar, 1.0f);
        Debug.LogWarning("[WerewolfAI] ВОВКУЛАКУ ЗНИЩЕНО!", this);

        OnHealthChanged?.Invoke(0f, maxHealth);
        OnWerewolfKilled?.Invoke();
    }

    private void ApplyDeathVisuals()
    {
        if (rootCollider != null)
            rootCollider.enabled = false;

        if (visualRoot != null)
        {
            visualRoot.SetActive(true);
            // A body with a death of its own lies down by itself.
            bool acts = animator != null && animator.runtimeAnimatorController != null;
            visualRoot.transform.localPosition = acts ? Vector3.zero : new Vector3(0f, 0.35f, 0f);
            visualRoot.transform.localRotation = acts ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);
        }
    }

    private void HandleDayStarted(int dayNumber)
    {
        if (IsAuthoritative && !isDead && routes == null)
            EnterInactive();
    }

    private void HandleNightStarted(int dayNumber)
    {
        if (IsAuthoritative && !isDead && routes == null)
            ActivateForNight();
    }

    private void HandleNoiseEmitted(Vector3 noisePos, float radius, string sourceTag)
    {
        // The shot that beat him is a noise, too. Until dawn he hears nothing any more.
        if (!IsAuthoritative || beaten ||
            currentState == WerewolfState.Inactive ||
            currentState == WerewolfState.Stunned ||
            currentState == WerewolfState.Breaking ||
            currentState == WerewolfState.Howling ||
            currentState == WerewolfState.RetreatAfterHit)
            return;

        // His own spark at the fence tells him nothing. Otherwise he returns to the same spot of the wire for minutes.
        if (sourceTag == "ElectricFenceRepel")
            return;

        radius *= senses.hearing;
        float distToNoise = Vector3.Distance(transform.position, noisePos);
        if (distToNoise > radius)
            return;

        if (currentState == WerewolfState.Asleep)
        {
            // Machines and birds do not wake him. Steps, doors and iron do.
            if (sourceTag != "GeneratorHum" && sourceTag != "Sawmill" && sourceTag != "Crows")
                WakeUp(noisePos);
            return;
        }

        if (currentState == WerewolfState.Lured && sourceTag != "Artifact")
            return;

        // While he stalks somebody, only something that crashes down elsewhere turns his head.
        if (currentState == WerewolfState.Stalking && sourceTag != "Thrown")
            return;

        if (currentState == WerewolfState.Chase || currentState == WerewolfState.Alert)
        {
            // A distant saw or a lure never tells him where the runner went.
            if (sourceTag != "GeneratorHum" && sourceTag != "ElectricFenceRepel" && (den == null || radius <= 60f))
                lastKnownPlayerPos = noisePos;
            return;
        }

        if (sourceTag == "GeneratorHum")
        {
            if (currentState == WerewolfState.Patrol)
            {
                Vector3 perimeterPos = PickBasePerimeterPosition();
                EnterInvestigate(perimeterPos, "гул генератора");
            }
            return;
        }

        // Loud sudden sounds close enough trigger an Alert telegraph toward the sound source
        if (radius >= 20f && distToNoise <= 22f &&
            (sourceTag == "Defibrillator" || sourceTag == "HuntingWeapon" || sourceTag == "SignalFlare" || sourceTag == "Swamp" || sourceTag == "Bite"))
        {
            PlayerHealth near = FindNearestAlivePlayer(noisePos);
            if (near != null && Vector3.Distance(near.transform.position, noisePos) < 12f)
            {
                EnterAlert(near, noisePos, $"гучний звук ({sourceTag})");
                return;
            }
        }

        if (sourceTag == "Thrown")
            aside = Time.time + 4f;
        EnterInvestigate(noisePos, $"{sourceTag} ({radius:F0} м)");
    }

    #endregion

    #region SyncVar Hooks

    private void SyncNetworkVariables()
    {
        if (!IsNetworkActive || !isServer)
            return;

        syncedState = (int)currentState;
        syncedMaxHealth = maxHealth;
        syncedCurrentHealth = currentHealth;
        syncedIsExposed = !isDead && exposedTimer > 0f;
        syncedIsDead = isDead;
        syncedIsVisible = isDead || currentState != WerewolfState.Inactive;
    }

    private void OnSyncedMaxHealthChanged(float oldVal, float newVal)
    {
        maxHealth = newVal;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    private void OnSyncedVisibleChanged(bool oldVal, bool newVal)
    {
        if (!isServer)
            ApplyClientVisibility(newVal, syncedIsDead);
    }

    private void OnSyncedHealthChanged(float oldVal, float newVal)
    {
        currentHealth = newVal;
        OnHealthChanged?.Invoke(newVal, maxHealth);
    }

    private void OnSyncedDeadChanged(bool oldVal, bool newVal)
    {
        isDead = newVal;
        if (newVal)
        {
            ApplyDeathVisuals();
            OnWerewolfKilled?.Invoke();
        }
    }

    private void ApplyClientVisibility(bool visible, bool dead)
    {
        if (dead)
        {
            ApplyDeathVisuals();
            return;
        }

        if (visualRoot != null)
        {
            visualRoot.SetActive(visible);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
        }

        if (rootCollider != null)
            rootCollider.enabled = visible;
    }

    #endregion

    #region State Transitions

    private void EnterInactive()
    {
        currentState = WerewolfState.Inactive;
        loseTargetTimer = 0f;

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.enabled = false;
        }

        transform.position = lairPosition;

        if (visualRoot != null)
            visualRoot.SetActive(false);

        if (rootCollider != null)
            rootCollider.enabled = false;

        SyncNetworkVariables();
        Debug.Log("[WerewolfAI] День настав — Вовкулака сховався у лігві на краю карти (Inactive).", this);
    }

    private void ActivateForNight()
    {
        Vector3 origin = den != null ? den.SetOut(rule, patrolPoints, this) : lairPosition;
        Vector3 spawnPos = SampleNavMeshPoint(origin, 18f, origin);
        transform.position = spawnPos;

        if (visualRoot != null)
        {
            visualRoot.SetActive(true);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
        }

        if (rootCollider != null)
            rootCollider.enabled = true;

        if (agent != null)
        {
            agent.enabled = true;
            agent.Warp(spawnPos);
            agent.isStopped = false;
        }

        growlTimer = Random.Range(2f, 5f);
        Debug.LogWarning($"[WerewolfAI] Ніч настала — Вовкулака вийшов на полювання з лігва ({spawnPos})!", this);
        if (den != null)
        {
            EnterHowl();
            return;
        }
        BroadcastSound(SoundRoar, 0.7f);
        EnterPatrol();
    }

    private void EnterPatrol()
    {
        if (den != null && resting)
        {
            EnterGoingHome();
            return;
        }

        currentState = WerewolfState.Patrol;
        // An artifact that was thrown while he was busy with somebody still whispers.
        if (den != null && den.Baited(transform.position, out Vector3 bait))
        {
            Lure(bait, DebtHunt.World.CampaignHunt.Feast);
            return;
        }
        arrivedAtDestination = false;
        stateTimer = 0f;
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = PatrolSpeed;
            SetDestinationSafe(PickNextPatrolPosition());
        }
    }

    #region Campaign States

    // Beaten off for tonight. He comes back healed with the next darkness.
    private void Flee()
    {
        bool known = beaten; // Nobody is told twice, and not in the morning.
        beaten = true;
        resting = true;
        currentHealth = Mathf.Max(1f, maxHealth * 0.2f);
        BroadcastSound(SoundStun, 1f);
        exposedTimer = 0f;
        EnterGoingHome();
        if (!known) den.Beaten(this);
    }

    private void EnterGoingHome()
    {
        currentState = WerewolfState.GoingHome;
        arrivedAtDestination = false;
        SyncNetworkVariables();
        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = beaten ? ChaseSpeed : InvestigateSpeed;
            SetDestinationSafe(lairPosition);
        }
    }

    private void UpdateGoingHome()
    {
        if (!beaten && TryDetectAnyPlayer(out PlayerHealth detected, out string reason))
        {
            EnterAlert(detected, detected.transform.position, reason);
            return;
        }

        bool there = Vector3.Distance(transform.position, lairPosition) < 4f;
        if (dawn && (there || (!SomebodyWithin(90f) && !SomebodyAtLair())))
            Rest();
        else if (there)
            FallAsleep();
    }

    private void UpdateAsleep()
    {
        moodTimer -= Time.deltaTime;
        if (moodTimer <= 0f)
        {
            moodTimer = 3.6f;
            BroadcastSound(SoundBreath, 0.55f);
        }

        if (beaten)
            return;

        // Touching distance wakes him even without a sound.
        if (TouchedBySomeone())
            WakeUp(transform.position);
        else
            Stir();
    }

    private float stir = 9f, listening;
    private bool growled;
    private readonly Dictionary<PlayerHealth, Vector3> frozen = new();

    // Now and then he growls in his sleep. A moment later he listens, and whoever moves close by has woken him.
    private void Stir()
    {
        stir -= Time.deltaTime;
        if (listening > 0f)
        {
            listening -= Time.deltaTime;
            foreach (var pair in frozen)
            {
                if (pair.Key == null || pair.Key.IsDead || (pair.Key.transform.position - pair.Value).sqrMagnitude < 0.35f * 0.35f)
                    continue;
                listening = 0f;
                WakeUp(pair.Key.transform.position);
                return;
            }
            return;
        }

        if (stir > 0f)
            return;
        if (!growled)
        {
            growled = true;
            BroadcastSound(SoundGrowl, 0.6f);
            den.Stirs(this);
        }
        if (stir > -1.2f)
            return;

        growled = false;
        stir = Random.Range(14f, 26f);
        listening = 2f;
        frozen.Clear();
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p != null && !p.IsDead && Vector3.Distance(p.transform.position, transform.position) < 11f)
                frozen[p] = p.transform.position;
        }
    }

    private bool TouchedBySomeone()
    {
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p != null && !p.IsDead && Vector3.Distance(p.transform.position, transform.position) < 1.7f)
                return true;
        }
        return false;
    }

    private void WakeUp(Vector3 noise)
    {
        if (beaten)
            return;

        PlayerHealth near = FindNearestAlivePlayer(noise);
        den.Woken(this);
        if (near != null && Vector3.Distance(near.transform.position, transform.position) < 30f)
        {
            EnterAlert(near, near.transform.position, "розбудили");
            stateTimer = 1.6f;
        }
        else
            EnterInvestigate(noise, "розбудили");
    }

    // Before he leaves the lair, and over someone who will not get up tonight.
    private void EnterHowl()
    {
        currentState = WerewolfState.Howling;
        arrivedAtDestination = false;
        stateTimer = 5.2f;
        howled = false;
        SyncNetworkVariables();
        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    private bool howled;

    private void UpdateHowling()
    {
        stateTimer -= Time.deltaTime;
        if (!howled && stateTimer < 4.4f)
        {
            howled = true;
            den.Howl(transform.position);
        }

        if (stateTimer < 2.4f && TryDetectAnyPlayer(out PlayerHealth detected, out string reason))
        {
            agent.isStopped = false;
            EnterAlert(detected, detected.transform.position, reason);
            return;
        }

        if (stateTimer > 0f)
            return;

        agent.isStopped = false;
        EnterPatrol();
    }

    internal bool Breaks(DebtHunt.World.WorldDevice d) => currentState == WerewolfState.Breaking && door == d;

    // The door holds for a while. Scrap iron under the handle takes the first attack.
    private bool TryBreakIn()
    {
        if (den == null || resting || routes == null || !routes.Blocked)
            return false;

        DebtHunt.World.WorldDevice shut = den.DoorBetween(transform.position, lastKnownPlayerPos, out Vector3 step);
        if (shut == null)
            return false;

        door = shut;
        doorstep = step;
        currentState = WerewolfState.Breaking;
        arrivedAtDestination = false;
        stateTimer = den.DoorHold(shut);
        bangTimer = 1.2f; // He has to stand still before the claws can swing.
        bangSwung = false;
        SyncNetworkVariables();
        agent.isStopped = false;
        agent.speed = InvestigateSpeed;
        SetDestinationSafe(step);
        return true;
    }

    private void UpdateBreaking()
    {
        if (door == null || door.opened)
        {
            EnterSearch(lastKnownPlayerPos);
            return;
        }

        if (!arrivedAtDestination)
        {
            if ((transform.position - doorstep).sqrMagnitude > 0.6f * 0.6f && !ReachedGoal(0.6f))
                return;
            arrivedAtDestination = true;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        // The agent stops 0.4 m short. The last step brings him to the doorstep, 1.5 m from the wood: his claws reach 1.55 m.
        Vector3 rest = doorstep - transform.position;
        rest.y = 0f;
        if (rest.sqrMagnitude > 0.0025f)
            agent.Move(Vector3.ClampMagnitude(rest, 1.8f * Time.deltaTime));

        RotateTowardsPosition(door.TryGetComponent(out Collider wood) ? wood.bounds.center : door.transform.position, 6f);
        stateTimer -= Time.deltaTime;
        bangTimer -= Time.deltaTime;
        if (bangTimer <= 0.5f && !bangSwung)
        {
            bangSwung = true;
            TriggerAttackAnimation(); // the claws need half a second to the wood
        }
        if (bangTimer <= 0f)
        {
            bangTimer = Random.Range(1.7f, 2.9f);
            bangSwung = false;
            den.Bang(door);
        }

        if (stateTimer > 0f)
            return;

        agent.isStopped = false;
        if (den.Break(door))
            EnterSearch(lastKnownPlayerPos);
        else
            EnterPatrol(); // Propped. He gives up until something draws him back.
    }

    private Vector3 lure; // Where the find lies. He may only be able to stand beside it.

    internal void Lure(Vector3 at, float stay = 14f)
    {
        if (!IsAuthoritative || isDead || beaten || currentState == WerewolfState.Inactive ||
            currentState == WerewolfState.Stunned || currentState == WerewolfState.Asleep ||
            currentState == WerewolfState.Chase || currentState == WerewolfState.Alert)
            return;

        lure = at;
        investigateTarget = SampleNavMeshPoint(at, 8f, at);
        currentState = WerewolfState.Lured;
        arrivedAtDestination = false;
        stateTimer = stay;
        SyncNetworkVariables();
        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = InvestigateSpeed;
            SetDestinationSafe(investigateTarget);
        }
    }

    private void UpdateLured()
    {
        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination && ReachedGoal(patrolArriveDistance))
        {
            arrivedAtDestination = true;
            agent.isStopped = true;
            BroadcastSound(SoundGrowl, 0.6f);
        }

        if (!arrivedAtDestination)
            return;

        // Busy with the find, he notices only what touches him.
        if (TouchedBySomeone())
        {
            agent.isStopped = false;
            PlayerHealth near = FindNearestAlivePlayer(transform.position);
            EnterAlert(near, near.transform.position, "потурбували");
            return;
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer > 0f)
            return;

        agent.isStopped = false;
        den.Fed(lure);
        EnterPatrol();
    }

    // --- stalking: he keeps to the edge of the light and waits for a back or for a runner ---

    private const float Running = 5.3f;
    private float patience, patient, unseen, nextStalk, nextStep, stare, aside;
    private bool heldByLight, yielding;

    private void EnterStalking(PlayerHealth who, string reason)
    {
        targetPlayerHealth = who;
        targetFlashlight = who.GetComponent<PlayerFlashlight>();
        targetPlayerController = who.GetComponent<PlayerController>();
        currentState = WerewolfState.Stalking;
        arrivedAtDestination = false;
        patience = patient = Random.Range(16f, 26f);
        unseen = nextStep = stare = loseTargetTimer = 0f;
        yielding = false;
        turnStart = -9f;
        lastKnownPlayerPos = who.transform.position;
        SyncNetworkVariables();
        growlTimer = Random.Range(3f, 5f);
        den.Stalks(this);
        if (agent != null && agent.enabled)
            agent.isStopped = false;
        Debug.Log($"[WerewolfAI] Stalking {who.name} ({reason}).", this);
    }

    // Whoever holds a lamp on him or looks him in the face keeps him off for a while.
    private bool Watched(out bool lit)
    {
        lit = false;
        bool faced = false;
        Vector3 chest = transform.position + Vector3.up * 1.4f;
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p.IsDead)
                continue;
            Vector3 to = transform.position - p.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 26f * 26f || Vector3.Dot(p.transform.forward, to.normalized) < 0.74f || !HasLineOfSightToPlayer(p.transform))
                continue;
            faced = true;
            PlayerFlashlight lamp = p.GetComponent<PlayerFlashlight>();
            lit |= lamp != null && lamp.IsOn && lamp.IsPointInLightCone(chest);
        }
        return faced;
    }

    private void Pounce(string reason)
    {
        nextStalk = Time.time + 25f;
        PlayerHealth prey = targetPlayerHealth;
        EnterAlert(prey, prey.transform.position, reason);
        stateTimer = 0.4f;
    }

    private void UpdateStalking()
    {
        PlayerHealth prey = targetPlayerHealth;
        if (prey == null || prey.IsDead || resting)
        {
            EnterPatrol();
            return;
        }

        // Somebody else has come closer than the one he follows. From now on he watches him.
        PlayerHealth closer = FindNearestAlivePlayer(transform.position);
        float reach = closer != null ? Vector3.Distance(closer.transform.position, transform.position) : float.MaxValue;
        if (closer != null && closer != prey && (reach < 4.5f || reach + 3f < Vector3.Distance(prey.transform.position, transform.position)) &&
            !den.Barred(closer.transform.position) && HasLineOfSightToPlayer(closer.transform))
        {
            targetPlayerHealth = prey = closer;
            targetFlashlight = closer.GetComponent<PlayerFlashlight>();
            targetPlayerController = closer.GetComponent<PlayerController>();
            unseen = loseTargetTimer = 0f;
        }

        Vector3 at = prey.transform.position;
        Vector3 to = transform.position - at;
        to.y = 0f;
        float distance = to.magnitude;
        bool hidden = !HasLineOfSightToPlayer(prey.transform) ||
            (targetPlayerController != null && targetPlayerController.IsCrouching && distance > 11f && !(targetFlashlight != null && targetFlashlight.IsOn));
        if (hidden || den.Barred(at))
        {
            loseTargetTimer += Time.deltaTime;
            if (loseTargetTimer > 4f)
            {
                nextStalk = Time.time + 8f;
                EnterSearch(lastKnownPlayerPos);
                return;
            }
        }
        else
        {
            loseTargetTimer = 0f;
            lastKnownPlayerPos = at;
        }

        bool faced = Watched(out bool lit);
        heldByLight = lit;
        if (PaceOf(prey) > Running && !hidden)
        {
            Pounce("побіг");
            return;
        }
        if (distance < 4.5f)
        {
            Pounce("підійшов упритул");
            return;
        }

        // A back that stays turned is an invitation.
        bool back = !faced && !hidden && distance < 19f && Vector3.Dot(prey.transform.forward, to / Mathf.Max(0.1f, distance)) < 0f;
        unseen = back ? unseen + Time.deltaTime : 0f;
        if (unseen > 1.6f)
        {
            Pounce("відвернувся");
            return;
        }

        patience -= Time.deltaTime * (lit ? 0.7f : 1f);
        if (patience <= 0f)
        {
            // In the end he either comes or thinks better of it. A lamp in his eyes helps to decide.
            if (Random.value < (lit ? 0.3f : 0.65f) && !hidden)
            {
                Pounce("терпець урвався");
                return;
            }
            nextStalk = Time.time + 6f;
            BroadcastSound(SoundSnarl, 0.7f);
            EnterRetreatAfterHit(at);
            stateTimer = Random.Range(6f, 9f);
            return;
        }

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        float near = Mathf.Lerp(8f, 15f, patience / patient);
        if ((faced && distance < 20f) || Time.time - turnStart < TurnSeconds)
        {
            // He stands and stares. Under a lamp from close by he gives a little ground, but first he turns to it.
            bool canStep = animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, TurnLeftHash);
            bool steps = canStep && StepsAround(at);
            stare += Time.deltaTime;
            bool yields = yielding = lit && distance < 10f && !steps;
            if (yields || !canStep)
                RotateTowardsPosition(at, 7f);
            agent.isStopped = !yields;
            if (yields && Time.time > nextStep)
            {
                nextStep = Time.time + 0.6f;
                agent.speed = 3f;
                SetDestinationSafe(SampleNavMeshPoint(at + to.normalized * (distance + 4f), 4f, transform.position), true);
            }
            return;
        }

        yielding = false;
        agent.isStopped = false;
        if (Time.time < nextStep)
            return;
        nextStep = Time.time + 0.45f;
        // Around him, always toward the side he does not look at.
        float side = Vector3.SignedAngle(prey.transform.forward, to, Vector3.up) >= 0f ? 1f : -1f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 goal = at + Quaternion.Euler(0f, side * (30f - i * 22f), 0f) * to.normalized * near;
            if (den.Barred(goal) || !NavMesh.SamplePosition(goal, out NavMeshHit hit, 4f, NavMesh.AllAreas) || den.Barred(hit.position))
                continue;
            agent.speed = distance > near + 7f ? InvestigateSpeed : 3.3f * senses.speed;
            SetDestinationSafe(hit.position, true);
            return;
        }
        agent.isStopped = true;
        RotateTowardsPosition(at, 5f);
    }

    private static readonly int TurnLeftHash = Animator.StringToHash("TurnLeft90"), TurnRightHash = Animator.StringToHash("TurnRight90");
    private const float TurnSeconds = 0.7f;
    private float turnStart = -9f, turnFrom, turnBy;

    // Standing he follows the player with the head alone. Past 60 degrees he steps around, a quarter turn at a time.
    // The paws of the turn clips keep their place on the ground only if the body turns exactly like this: 90 degrees between 0.03 and 0.64 s.
    private bool StepsAround(Vector3 at)
    {
        float t = Time.time - turnStart;
        if (t > TurnSeconds + 0.25f)
        {
            Vector3 to = at - transform.position;
            to.y = 0f;
            float off = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            if (Mathf.Abs(off) < 60f)
                return false;
            if (smoothedSpeed > 0.5f)
                return true; // First he comes to a stop.
            t = 0f;
            turnStart = Time.time;
            turnFrom = transform.eulerAngles.y;
            turnBy = off > 0f ? 90f : -90f;
            PlayTurn(off > 0f);
            if (IsNetworkActive && isServer)
                RpcPlayTurn(off > 0f);
        }
        if (t >= TurnSeconds)
            return false;

        float k = Mathf.Clamp01((t - 0.03f) / 0.61f);
        transform.rotation = Quaternion.Euler(0f, turnFrom + turnBy * k * k * k * (k * (6f * k - 15f) + 10f), 0f);
        return true;
    }

    private void PlayTurn(bool right)
    {
        int clip = right ? TurnRightHash : TurnLeftHash;
        if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, clip))
            animator.CrossFadeInFixedTime(clip, 0.1f, 0);
    }

    [ClientRpc]
    private void RpcPlayTurn(bool right)
    {
        if (!isServer)
            PlayTurn(right);
    }

    // A fire flares up right before him.
    internal void Startle(Vector3 from)
    {
        if (IsAuthoritative && !isDead && !beaten && currentState != WerewolfState.Inactive &&
            currentState != WerewolfState.Asleep && currentState != WerewolfState.Stunned)
            EnterRetreatAfterHit(from);
    }

    // The wire throws him back, dazes him for a moment and costs fuel.
    private void TouchFence()
    {
        if (fenceCooldown > 0f)
        {
            fenceCooldown -= Time.deltaTime;
            return;
        }

        if (currentState == WerewolfState.Asleep || currentState == WerewolfState.Stunned ||
            currentState == WerewolfState.Alert || currentState == WerewolfState.RetreatAfterHit ||
            currentState == WerewolfState.GoingHome || !den.OnWire(transform.position))
            return;

        fenceCooldown = 9f;
        den.Spark(transform.position);
        ApplyFlareBlindAuthoritative(2.6f, 0.8f); // Time for one spear, not for three.
    }

    #endregion

    private void EnterInvestigate(Vector3 worldPos, string reason)
    {
        Vector3 target = SampleNavMeshPoint(worldPos, 8f, worldPos);
        investigateTarget = target;
        lastKnownPlayerPos = target; // For the door in between.
        currentState = WerewolfState.Investigate;
        arrivedAtDestination = false;
        stateTimer = investigateWaitDuration;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = InvestigateSpeed;
            SetDestinationSafe(investigateTarget);
        }

        Debug.Log($"[WerewolfAI] Investigate ({reason}) → прямую до {investigateTarget}.", this);
    }

    private void EnterChase(PlayerHealth target, string reason)
    {
        if (target == null)
            return;

        targetPlayerHealth = target;
        targetFlashlight = target.GetComponent<PlayerFlashlight>();
        targetPlayerController = target.GetComponent<PlayerController>();

        if (currentState != WerewolfState.Chase)
        {
            attackWindup = 0f;
            BroadcastSound(SoundRoar, 0.95f);
            Debug.LogWarning($"[WerewolfAI] ПОГОНЯ за {target.name}! Виявлено ({reason})!", this);
        }

        currentState = WerewolfState.Chase;
        arrivedAtDestination = false;
        lastKnownPlayerPos = target.transform.position;
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = ChaseSpeed;
            SetDestinationSafe(lastKnownPlayerPos);
        }
    }

    private void EnterAlert(PlayerHealth target, Vector3 lookPos, string reason)
    {
        if (target == null)
        {
            EnterInvestigate(lookPos, reason);
            return;
        }

        targetPlayerHealth = target;
        targetFlashlight = target.GetComponent<PlayerFlashlight>();
        targetPlayerController = target.GetComponent<PlayerController>();

        currentState = WerewolfState.Alert;
        alertLookTarget = lookPos;
        lastKnownPlayerPos = target.transform.position;
        stateTimer = Random.Range(alertTelegraphMinDuration, alertTelegraphMaxDuration);
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        BroadcastSound(SoundRoar, 0.92f);
        Debug.LogWarning($"[WerewolfAI] ТРИВОГА / ТЕЛЕГРАФ ({reason}) — завмираю з риком на {stateTimer:F2} с перед ривком!", this);
    }

    private void EnterSearch(Vector3 searchPos)
    {
        currentState = WerewolfState.Search;
        lastKnownPlayerPos = SampleNavMeshPoint(searchPos, 8f, searchPos);
        arrivedAtDestination = false;
        searchElapsed = 0f;
        stateTimer = searchLookAroundDuration;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = InvestigateSpeed;
            SetDestinationSafe(lastKnownPlayerPos);
        }

        BroadcastSound(SoundGrowl, 0.55f);
        Debug.Log($"[WerewolfAI] Search — перевіряю останню позицію гравця ({lastKnownPlayerPos}) і озираюся {searchLookAroundDuration:F1} с.", this);
    }

    private void EnterRetreatAfterHit(Vector3 playerPos)
    {
        currentState = WerewolfState.RetreatAfterHit;
        stateTimer = Random.Range(minRetreatDuration, maxRetreatDuration);
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        Vector3 safeRetreat = FindValidatedRetreatPoint(playerPos);

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = retreatSpeed;
            SetDestinationSafe(safeRetreat);
        }

        Debug.Log($"[WerewolfAI] Правило 2 сердець: гравець вижив — відступаю в тінь на {Vector3.Distance(transform.position, safeRetreat):F0} м ({stateTimer:F1} с)!", this);
    }

    private Vector3 FindValidatedRetreatPoint(Vector3 threatPos)
    {
        Vector3 awayDir = transform.position - threatPos;
        awayDir.y = 0f;
        if (awayDir.sqrMagnitude < 0.01f)
            awayDir = -transform.forward;
        awayDir.Normalize();

        float[] angleOffsets = { 0f, 30f, -30f, 65f, -65f, 110f, -110f };
        NavMeshPath testPath = new NavMeshPath();

        for (int i = 0; i < angleOffsets.Length; i++)
        {
            float dist = Random.Range(minRetreatDistance, maxRetreatDistance);
            Vector3 dir = Quaternion.Euler(0f, angleOffsets[i], 0f) * awayDir;
            Vector3 raw = transform.position + dir * dist;
            // The procedural campaign has its own world bounds and a seed-dependent origin.
            if (routes == null)
            {
                raw.x = Mathf.Clamp(raw.x, -148f, 148f);
                raw.z = Mathf.Clamp(raw.z, -148f, 148f);
            }

            if (NavMesh.SamplePosition(raw, out NavMeshHit hit, 12f, NavMesh.AllAreas))
            {
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    if (agent.CalculatePath(hit.position, testPath) && testPath.status == NavMeshPathStatus.PathComplete)
                        return hit.position;
                }
                else
                {
                    return hit.position;
                }
            }
        }

        return PickNextPatrolPosition();
    }

    #endregion

    #region State Updates

    // From a distance he does not come running at once. He would rather have a back in front of him.
    private void Notice(PlayerHealth who, string reason)
    {
        if (den != null && !resting && !mortal && senses.sight > 0f && Time.time > nextStalk && PaceOf(who) < Running &&
            Vector3.Distance(who.transform.position, transform.position) > 6.5f && !den.Barred(who.transform.position))
            EnterStalking(who, reason);
        else
            EnterAlert(who, who.transform.position, reason);
    }

    private void UpdatePatrol()
    {
        if (TryDetectAnyPlayer(out PlayerHealth detected, out string detectReason))
        {
            Notice(detected, detectReason);
            return;
        }

        // If prowling near base and generator just went offline, breach inside immediately!
        BaseGenerator gen = baseGenerator != null ? baseGenerator : BaseGenerator.ActiveGenerator;
        if (gen != null && !gen.IsRunning && Vector3.Distance(transform.position, gen.transform.position) < 28f)
        {
            PlayerHealth insidePlayer = FindNearestAlivePlayer(gen.transform.position);
            if (insidePlayer != null && Vector3.Distance(insidePlayer.transform.position, gen.transform.position) < 20f)
            {
                EnterAlert(insidePlayer, insidePlayer.transform.position, "генератор бази заглух — прорив!");
                return;
            }
        }

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination && ReachedGoal(patrolArriveDistance))
        {
            if (den != null && den.Cornered(rule, senses.roam, out Vector3 prey))
            {
                EnterInvestigate(prey, "запах");
                return;
            }
            arrivedAtDestination = true;
            stateTimer = patrolPauseDuration;
        }

        if (arrivedAtDestination)
        {
            stateTimer -= Time.deltaTime;
            if (stateTimer <= 0f)
            {
                arrivedAtDestination = false;
                SetDestinationSafe(PickNextPatrolPosition());
            }
        }
    }

    private void UpdateInvestigate()
    {
        // What crashed down there has all of its attention for some seconds, even with a lamp on it. Nobody should stand in its way.
        if (TryDetectAnyPlayer(out PlayerHealth detected, out string detectReason) &&
            (Time.time > aside || Vector3.Distance(detected.transform.position, transform.position) < closeDetectionRadius))
        {
            Notice(detected, detectReason);
            return;
        }

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination && ReachedGoal(patrolArriveDistance))
        {
            arrivedAtDestination = true;
            stateTimer = investigateWaitDuration;
        }

        if (arrivedAtDestination)
        {
            transform.Rotate(Vector3.up, 42f * Time.deltaTime);
            stateTimer -= Time.deltaTime;

            // Steps behind a shut door bring him to the door.
            if (stateTimer <= 0f && !TryBreakIn())
                EnterPatrol();
        }
    }

    private void UpdateAlert()
    {
        if (targetPlayerHealth != null && !targetPlayerHealth.IsDead)
            alertLookTarget = targetPlayerHealth.transform.position;

        RotateTowardsPosition(alertLookTarget, 10f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (targetPlayerHealth != null && !targetPlayerHealth.IsDead)
                EnterChase(targetPlayerHealth, "телеграф завершено");
            else
                EnterSearch(alertLookTarget);
        }
    }

    private void UpdateSearch()
    {
        if (TryDetectAnyPlayer(out PlayerHealth detected, out string detectReason))
        {
            Notice(detected, detectReason);
            return;
        }

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination)
        {
            if (ReachedGoal(patrolArriveDistance + 0.4f))
            {
                if (TryBreakIn())
                    return;
                arrivedAtDestination = true;
                agent.isStopped = true;
                searchBaseYaw = transform.eulerAngles.y;
                searchElapsed = 0f;
            }
            return;
        }

        // Sweep head/body side to side looking for crouched players in the dark
        searchElapsed += Time.deltaTime;
        float sweep = animator != null && animator.runtimeAnimatorController != null ? 18f : 62f; // the clip turns the head itself
        float sweepYaw = searchBaseYaw + Mathf.Sin(searchElapsed * 2.1f) * sweep;
        Quaternion targetRot = Quaternion.Euler(0f, sweepYaw, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 4.5f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            agent.isStopped = false;
            Debug.Log("[WerewolfAI] Огляд завершено — нікого не знайдено, повертаюся до патрулювання.", this);
            EnterPatrol();
        }
    }

    private void UpdateChase()
    {
        if (targetPlayerHealth == null || targetPlayerHealth.IsDead)
        {
            if (TryDetectAnyPlayer(out PlayerHealth nextTarget, out string reason))
            {
                EnterChase(nextTarget, reason);
                return;
            }

            EnterPatrol();
            return;
        }

        Transform playerTr = targetPlayerHealth.transform;
        Vector3 playerPos = playerTr.position;
        float distToPlayer = Vector3.Distance(transform.position, playerPos);

        bool hasDirectLOS = HasLineOfSightToPlayer(playerTr);
        if (attackWindup > 0f)
        {
            // The swing is already on its way. Only a tree or a sharp turn saves the runner.
            attackWindup -= Time.deltaTime;
            RotateTowardsPosition(playerPos, 11f);
            SetDestinationSafe(playerPos, true);
            if (attackWindup <= 0f && distToPlayer <= attackRange + 0.9f && hasDirectLOS && !targetPlayerHealth.IsInvulnerable)
                PerformAttack();
            return;
        }

        if (distToPlayer <= attackRange && hasDirectLOS && !targetPlayerHealth.IsInvulnerable)
        {
            if (den == null)
            {
                PerformAttack();
                return;
            }
            attackWindup = 0.26f;
            BroadcastSound(SoundSnarl, 1.0f);
            TriggerAttackAnimation();
            return;
        }

        if (den != null && routes.Blocked && agent.velocity.sqrMagnitude < 0.4f && TryBreakIn())
            return;

        bool flashlightOn = targetFlashlight != null && targetFlashlight.IsOn;
        bool isCrouching = targetPlayerController != null && targetPlayerController.IsCrouching;

        bool clearlyTracked =
            (distToPlayer <= closeDetectionRadius && hasDirectLOS) ||
            (flashlightOn && senses.sight > 0f && IsFlashlightDetectable(targetFlashlight, playerTr, senses.sight)) ||
            (hasDirectLOS && !isCrouching && distToPlayer <= chaseMaintainSightRange);

        if (clearlyTracked)
        {
            lastKnownPlayerPos = playerPos;
            loseTargetTimer = 0f;
            SetDestinationSafe(playerPos, true);
        }
        else
        {
            float loseRate = (!flashlightOn && isCrouching && !hasDirectLOS) ? 1.15f : 1.0f;
            loseTargetTimer += Time.deltaTime * loseRate;

            SetDestinationSafe(lastKnownPlayerPos, true);

            if (loseTargetTimer >= loseTargetDuration)
            {
                Debug.Log("[WerewolfAI] Втратив гравця у темряві — переходжу в Search (огляд останньої позиції).", this);
                EnterSearch(lastKnownPlayerPos);
            }
        }
    }

    private void UpdateRetreatAfterHit()
    {
        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
            EnterPatrol();
    }

    private void UpdateStunned()
    {
        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (agent != null && agent.enabled)
                agent.isStopped = false;

            Debug.Log("[WerewolfAI] Оглушення минуло — повертаюся до патрулювання.", this);
            EnterPatrol();
        }
    }

    private void PerformAttack()
    {
        if (targetPlayerHealth == null || targetPlayerHealth.IsDead)
            return;

        attackWindup = 0f;
        if (den == null)
        {
            BroadcastSound(SoundRoar, 1.0f);
            TriggerAttackAnimation();
        }
        targetPlayerHealth.TakeDamage(1);
        if (den != null)
            den.Bitten(targetPlayerHealth);

        if (!targetPlayerHealth.IsDead)
            EnterRetreatAfterHit(targetPlayerHealth.transform.position);
        else if (den != null)
            EnterHowl();
        else
            EnterPatrol();
    }

    private void TriggerHitAnimation()
    {
        if (knowsHit)
            animator.SetTrigger(AnimHitTriggerHash);
        if (IsNetworkActive && isServer)
            RpcTriggerHitAnimation();
    }

    [ClientRpc]
    private void RpcTriggerHitAnimation()
    {
        if (!isServer && knowsHit)
            animator.SetTrigger(AnimHitTriggerHash);
    }

    private void TriggerAttackAnimation()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetTrigger(AnimAttackTriggerHash);

        if (IsNetworkActive && isServer)
            RpcTriggerAttackAnimation();
    }

    [ClientRpc]
    private void RpcTriggerAttackAnimation()
    {
        if (isServer)
            return;

        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetTrigger(AnimAttackTriggerHash);
    }

    private void UpdateAnimatorAndShadowTrail()
    {
        float speed = 0f;
        if (agent != null && agent.enabled)
        {
            speed = agent.velocity.magnitude;
        }
        else if (Time.deltaTime > 0.0001f)
        {
            speed = (transform.position - lastFramePos).magnitude / Time.deltaTime;
        }

        if (Time.deltaTime > 0.0001f) // below zero: he walks backwards
            forwardSpeed = Mathf.Lerp(forwardSpeed, Mathf.Clamp(Vector3.Dot(transform.position - lastFramePos, transform.forward) / Time.deltaTime, -12f, 12f), Time.deltaTime * 8f);
        lastFramePos = transform.position;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, Time.deltaTime * 8f);

        WerewolfState state = CurrentState;
        bool activeInWorld = !IsDead && state != WerewolfState.Inactive;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            SetMood(state);
            animator.SetFloat(AnimSpeedHash, activeInWorld ? smoothedSpeed : 0f);
            animator.SetBool(AnimIsChasingHash, state == WerewolfState.Chase || state == WerewolfState.RetreatAfterHit);
            animator.SetBool(AnimIsStunnedHash, state == WerewolfState.Stunned);
            animator.SetBool(AnimIsDeadHash, IsDead);
        }

        if (shadowTrailParticles != null)
        {
            var emission = shadowTrailParticles.emission;
            emission.enabled = activeInWorld;

            if (activeInWorld)
            {
                if (!shadowTrailParticles.isPlaying)
                    shadowTrailParticles.Play();
            }
            else if (shadowTrailParticles.isPlaying)
            {
                shadowTrailParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    // Older controllers do not know these moods. Asking for a missing parameter would log every frame.
    private static readonly int AnimMoodHash = Animator.StringToHash("Mood");
    private bool? knowsMood;
    private bool knowsHit;
    private static readonly int AnimHitTriggerHash = Animator.StringToHash("HitTrigger");

    private void SetMood(WerewolfState state)
    {
        if (!knowsMood.HasValue)
        {
            knowsMood = false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.nameHash == AnimMoodHash) knowsMood = true;
                else if (p.nameHash == AnimHitTriggerHash) knowsHit = true;
        }
        if (knowsMood.Value)
            animator.SetInteger(AnimMoodHash, state switch
            {
                WerewolfState.Alert => 1,
                WerewolfState.Search => 2,
                WerewolfState.Asleep => 3,
                WerewolfState.Breaking => 4,
                WerewolfState.Lured => 5,
                WerewolfState.RetreatAfterHit => 6,
                WerewolfState.Howling => 7,
                WerewolfState.Stalking => forwardSpeed < -0.6f ? 9 : 8,
                _ => 0
            });
    }

    // While he circles or stares, his head stays on the nearest player, whatever the clip does with it.
    private static readonly string[] NeckBones = { "Neck_01", "Neck_02", "Head", "Eye_L", "Eye_R" };
    private static readonly float[] NeckShare = { 0.3f, 0.3f, 0.4f };
    private Transform[] neck;
    private float gaze, held;

    private void LateUpdate()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        if (neck == null)
        {
            neck = new Transform[NeckBones.Length];
            foreach (Transform bone in animator.GetComponentsInChildren<Transform>(true))
                for (int i = 0; i < neck.Length; i++)
                    if (bone.name == NeckBones[i]) neck[i] = bone;
        }
        foreach (Transform bone in neck)
            if (bone == null) return; // Another model.

        PlayerHealth prey = CurrentState == WerewolfState.Stalking ? FindNearestAlivePlayer(transform.position) : null;
        bool fresh = held <= 0f;
        held = Mathf.MoveTowards(held, prey != null ? 1f : 0f, Time.deltaTime * 2.5f);
        if (held <= 0f)
            return;

        // Where the clip points the head, seen from above: at a right angle to the line from the left eye to the right one.
        float body = transform.eulerAngles.y;
        float own = Vector3.SignedAngle(transform.forward, Vector3.Cross(neck[4].position - neck[3].position, Vector3.up), Vector3.up);
        float want = own;
        if (prey != null)
        {
            Vector3 to = prey.transform.position - transform.position;
            to.y = 0f;
            want = Mathf.Clamp(Vector3.SignedAngle(transform.forward, to, Vector3.up), -75f, 75f);
        }
        if (fresh)
            gaze = body + own;
        gaze = Mathf.LerpAngle(gaze, body + want, 1f - Mathf.Exp(-6f * Time.deltaTime));

        // Only the difference is added. So it does not matter if the Animator wrote no bones because nobody sees him.
        float turn = Mathf.Clamp(Mathf.DeltaAngle(body + own, gaze), -80f, 80f) * held;
        for (int i = 0; i < NeckShare.Length; i++)
            neck[i].rotation = Quaternion.AngleAxis(turn * NeckShare[i], Vector3.up) * neck[i].rotation;
    }

    private void UpdateProceduralVisualMotion()
    {
        if (visualRoot == null || IsDead || (animator != null && animator.runtimeAnimatorController != null))
            return;

        if (CurrentState == WerewolfState.Asleep)
        {
            float breath = Mathf.Sin(Time.time * 1.7f) * 0.012f;
            visualRoot.transform.localPosition = new Vector3(0f, 0.28f + breath, 0f);
            visualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 84f);
            return;
        }

        WerewolfState state = CurrentState;
        if (state == WerewolfState.Inactive)
            return;

        if (state == WerewolfState.Stunned)
        {
            visualRoot.transform.localPosition = new Vector3(Random.Range(-0.045f, 0.045f), 0f, Random.Range(-0.045f, 0.045f));
            visualRoot.transform.localRotation = Quaternion.Euler(-8f, 0f, Random.Range(-4f, 4f));
            return;
        }

        if (state == WerewolfState.Alert)
        {
            // Rear back slightly with aggressive tremble during roar telegraph
            float shake = Mathf.Sin(Time.time * 42f) * 2.5f;
            visualRoot.transform.localPosition = Vector3.Lerp(visualRoot.transform.localPosition, new Vector3(0f, 0.06f, 0f), Time.deltaTime * 10f);
            visualRoot.transform.localRotation = Quaternion.Slerp(visualRoot.transform.localRotation, Quaternion.Euler(-10f, 0f, shake), Time.deltaTime * 10f);
            return;
        }

        // Procedural bipedal predator stride bob, roll sway, and forward sprint lean
        float moveRatio = Mathf.Clamp01(smoothedSpeed / Mathf.Max(0.1f, chaseSpeed));
        float strideFreq = Mathf.Lerp(2.2f, 9.5f, moveRatio);
        if (smoothedSpeed > 0.25f)
            stridePhase += Time.deltaTime * strideFreq;

        float bobY = smoothedSpeed > 0.25f ? Mathf.Abs(Mathf.Sin(stridePhase)) * Mathf.Lerp(0.03f, 0.14f, moveRatio) : Mathf.Sin(Time.time * 1.8f) * 0.015f;
        float swayRoll = smoothedSpeed > 0.25f ? Mathf.Sin(stridePhase) * Mathf.Lerp(1.8f, 6.0f, moveRatio) : 0f;
        float targetLean = (state == WerewolfState.Chase || state == WerewolfState.RetreatAfterHit) ? 13f * moveRatio : 5f * moveRatio;
        smoothedLeanAngle = Mathf.Lerp(smoothedLeanAngle, targetLean, Time.deltaTime * 7f);

        visualRoot.transform.localPosition = Vector3.Lerp(visualRoot.transform.localPosition, new Vector3(0f, bobY, 0f), Time.deltaTime * 12f);
        visualRoot.transform.localRotation = Quaternion.Slerp(visualRoot.transform.localRotation, Quaternion.Euler(smoothedLeanAngle, 0f, swayRoll), Time.deltaTime * 10f);
    }

    private void UpdateSmoothFacing()
    {
        if (agent == null || !agent.enabled)
            return;
        // Giving ground to a lamp he walks backwards. Nothing may turn him away from it.
        bool backs = yielding && currentState == WerewolfState.Stalking;
        agent.updateRotation = !backs;
        if (agent.isStopped || backs)
            return;

        Vector3 vel = agent.desiredVelocity;
        vel.y = 0f;
        if (vel.sqrMagnitude > 0.25f)
        {
            Quaternion targetRot = Quaternion.LookRotation(vel.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 7.5f);
        }
    }

    private void RotateTowardsPosition(Vector3 worldPos, float turnSpeed)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
            return;

        Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
    }

    private void CheckAntiStuckRecovery()
    {
        bool shouldBeMoving =
            agent != null &&
            agent.enabled &&
            agent.isOnNavMesh &&
            !agent.isStopped &&
            !agent.pathPending &&
            !arrivedAtDestination &&
            (currentState == WerewolfState.Patrol ||
             currentState == WerewolfState.Investigate ||
             currentState == WerewolfState.Chase ||
             (routes != null && currentState == WerewolfState.Search) ||
             currentState == WerewolfState.GoingHome ||
             currentState == WerewolfState.Breaking ||
             currentState == WerewolfState.Lured ||
             currentState == WerewolfState.RetreatAfterHit);

        if (!shouldBeMoving)
        {
            failedMoves = 0;
            stuckCheckTimer = 0f;
            stuckCheckAnchor = transform.position;
            return;
        }

        stuckCheckTimer += Time.deltaTime;
        if (stuckCheckTimer < 1.45f)
            return;

        float moved = Vector3.Distance(transform.position, stuckCheckAnchor);
        stuckCheckTimer = 0f;
        stuckCheckAnchor = transform.position;

        if (moved >= 0.40f)
        {
            failedMoves = 0;
            return;
        }

        if (routes != null)
        {
            if (!routes.Blocked && ++failedMoves < 3)
            {
                routes.Retry(agent);
                return; // The count goes on.
            }
            if (currentState == WerewolfState.Chase)
                EnterSearch(lastKnownPlayerPos);
            else if (currentState == WerewolfState.GoingHome)
            {
                PlayerHealth near = FindNearestAlivePlayer(transform.position);
                if (near == null || Vector3.Distance(near.transform.position, transform.position) > 40f)
                    FallAsleep();
                else
                    routes.Retry(agent);
            }
            else if (currentState == WerewolfState.Lured)
                arrivedAtDestination = true;
            else
                EnterPatrol();
            failedMoves = 0;
            return;
        }

        // Recover cleanly from terrain slope / fence corner / bunker ramp snag
        if (currentState == WerewolfState.Chase && agent.pathStatus == NavMeshPathStatus.PathPartial)
        {
            // Target likely safe inside powered electric fence — prowl along outer base perimeter
            EnterInvestigate(PickBasePerimeterPosition(), "бар'єр електропаркана");
            return;
        }

        if (currentState == WerewolfState.RetreatAfterHit)
        {
            Vector3 threat = targetPlayerHealth != null ? targetPlayerHealth.transform.position : transform.position + transform.forward * 4f;
            SetDestinationSafe(FindValidatedRetreatPoint(threat));
            return;
        }

        if (currentState == WerewolfState.Chase)
        {
            Vector3 nudged = lastKnownPlayerPos + new Vector3(Random.Range(-2.5f, 2.5f), 0f, Random.Range(-2.5f, 2.5f));
            SetDestinationSafe(nudged);
            return;
        }

        SetDestinationSafe(PickNextPatrolPosition());
    }

    #endregion

    #region Multi-Player Sensors

    private struct Pace { public Vector3 at; public float when, speed; }
    private static readonly Dictionary<PlayerHealth, Pace> paces = new Dictionary<PlayerHealth, Pace>();

    // The legs of the others are counted on their own machines. Here only their way is known.
    private static float PaceOf(PlayerHealth who)
    {
        Vector3 at = who.transform.position;
        if (!paces.TryGetValue(who, out Pace pace))
        {
            paces[who] = new Pace { at = at, when = Time.time };
            return 0f;
        }
        float time = Time.time - pace.when;
        if (time < 0.3f)
            return pace.speed;
        pace.speed = time > 2f ? 0f : Vector3.Distance(at, pace.at) / time;
        pace.at = at;
        pace.when = Time.time;
        paces[who] = pace;
        return pace.speed;
    }

    private bool TryDetectAnyPlayer(out PlayerHealth detectedPlayer, out string reason)
    {
        detectedPlayer = null;
        reason = null;

        float closestDist = float.MaxValue;

        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth candidate = PlayerHealth.AllPlayers[i];
            if (candidate == null || candidate.IsDead)
                continue;

            Transform playerTr = candidate.transform;
            float dist = Vector3.Distance(transform.position, playerTr.position);
            if (dist >= closestDist)
                continue;

            DebtHunt.World.Perk perk = den != null ? den.PerkOf(candidate) : DebtHunt.World.Perk.None;
            float touch = closeDetectionRadius * (perk == DebtHunt.World.Perk.WolfFur ? 0.5f : 1f);
            PlayerController mover = candidate.GetComponent<PlayerController>();
            bool upright = mover == null || !mover.IsCrouching;
            if (den != null && resting)
            {
                touch = upright ? 16f : 5f; // Broad daylight
            }
            else if (den != null && upright && senses.sight > 0f && dist < 12f &&
                     Vector3.Dot(transform.forward, (playerTr.position - transform.position).normalized) > 0.25f)
            {
                // Without a light he still makes out whoever stands upright in the open before him, and sooner if he moves.
                float far = (PaceOf(candidate) > 0.8f ? 9f : 5.5f) * Mathf.Clamp(senses.sight, 0.5f, 1.25f);
                touch = Mathf.Max(touch, far * (perk == DebtHunt.World.Perk.WolfFur ? 0.7f : 1f));
            }

            if (dist < touch && HasLineOfSightToPlayer(playerTr))
            {
                closestDist = dist;
                detectedPlayer = candidate;
                reason = $"близька дистанція ({dist:F1} м)";
                continue;
            }

            PlayerFlashlight candidateFlashlight = candidate.GetComponent<PlayerFlashlight>();
            float sight = senses.sight * (perk == DebtHunt.World.Perk.RedFilter ? 0.5f : 1f);
            if (sight > 0f && candidateFlashlight != null && candidateFlashlight.IsOn && IsFlashlightDetectable(candidateFlashlight, playerTr, sight))
            {
                closestDist = dist;
                detectedPlayer = candidate;
                reason = "світло ліхтарика";
            }
        }

        return detectedPlayer != null;
    }

    private PlayerHealth FindNearestAlivePlayer(Vector3 referencePoint)
    {
        PlayerHealth nearest = null;
        float bestSq = float.MaxValue;

        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p.IsDead)
                continue;

            float dSq = (p.transform.position - referencePoint).sqrMagnitude;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                nearest = p;
            }
        }

        return nearest;
    }

    private bool IsFlashlightDetectable(PlayerFlashlight flashlight, Transform playerTr, float sight = 1f)
    {
        if (flashlight == null || !flashlight.IsOn)
            return false;

        Vector3 origin = flashlight.LightOrigin;
        Vector3 werewolfChest = transform.position + Vector3.up * 1.4f;

        if (flashlight.IsPointInLightCone(werewolfChest) &&
            (sight >= 1f || Vector3.Distance(origin, werewolfChest) < flashlight.LightRange * sight))
        {
            if (IsRayUnobstructed(origin, werewolfChest, playerTr))
                return true;
        }

        Vector3 beamEnd = origin + flashlight.LightDirection * flashlight.LightRange;
        if (Physics.Raycast(origin, flashlight.LightDirection, out RaycastHit beamHit, flashlight.LightRange, visionObstructionMask, QueryTriggerInteraction.Ignore))
            beamEnd = beamHit.point;

        float distToBeamSpot = Vector3.Distance(transform.position, beamEnd);
        if (distToBeamSpot <= flashlightBeamSpotNoticeRadius * sight && HasLineOfSightToPlayer(playerTr))
            return true;

        float distToOrigin = Vector3.Distance(transform.position, origin);
        if (distToOrigin <= flashlightDirectNoticeRadius * sight && HasLineOfSightToPlayer(playerTr))
            return true;

        return false;
    }

    private bool HasLineOfSightToPlayer(Transform playerTr)
    {
        Vector3 eyePos = transform.position + Vector3.up * 2.0f;
        // Whoever crouches is as low as a fallen trunk and disappears behind it. From close by nothing hides him.
        PlayerController body = playerTr.GetComponent<PlayerController>();
        bool low = body != null && body.IsCrouching && (playerTr.position - transform.position).sqrMagnitude > 3.5f * 3.5f;
        Vector3 targetPos = playerTr.position + Vector3.up * (low ? 0.6f : 1.1f);
        return IsRayUnobstructed(eyePos, targetPos, playerTr);
    }

    private bool IsRayUnobstructed(Vector3 from, Vector3 to, Transform allowedTargetRoot)
    {
        Vector3 dir = to - from;
        float dist = dir.magnitude;
        if (dist < 0.05f)
            return true;

        RaycastHit[] hits = Physics.RaycastAll(from, dir / dist, dist, visionObstructionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTr = hits[i].transform;
            if (hitTr == null)
                continue;

            if (hitTr == transform || hitTr.IsChildOf(transform))
                continue;

            if (allowedTargetRoot != null && (hitTr == allowedTargetRoot || hitTr.IsChildOf(allowedTargetRoot)))
                continue;

            return false;
        }

        return true;
    }

    #endregion

    #region Navigation & Patrol Helpers

    private Vector3 PickNextPatrolPosition()
    {
        if (den != null)
            return den.NextTarget(transform.position, rule, senses.roam, mortal, patrolPoints, ref lastPatrolIndex);

        BaseGenerator gen = baseGenerator != null ? baseGenerator : BaseGenerator.ActiveGenerator;
        if (gen != null && gen.IsRunning && Random.value < generatorPatrolLureChance)
            return PickBasePerimeterPosition();

        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            int nextIndex = Random.Range(0, patrolPoints.Length);
            if (patrolPoints.Length > 1 && nextIndex == lastPatrolIndex)
                nextIndex = (nextIndex + 1) % patrolPoints.Length;

            lastPatrolIndex = nextIndex;
            Transform pt = patrolPoints[nextIndex];
            if (pt != null)
            {
                if (routes != null) return pt.position;
                Vector3 jitter = new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                return SampleNavMeshPoint(pt.position + jitter, 10f, pt.position);
            }
        }

        Vector2 randomDir = Random.insideUnitCircle.normalized;
        float randomDist = Random.Range(28f, 115f);
        Vector3 fallback = new Vector3(randomDir.x * randomDist, 0f, randomDir.y * randomDist);
        return SampleNavMeshPoint(fallback, 15f, transform.position);
    }

    private Vector3 PickBasePerimeterPosition()
    {
        if (den != null)
            return den.Perimeter(transform.position);

        if (basePerimeterPoints != null && basePerimeterPoints.Length > 0)
        {
            Transform pt = basePerimeterPoints[Random.Range(0, basePerimeterPoints.Length)];
            if (pt != null)
                return SampleNavMeshPoint(pt.position, 8f, pt.position);
        }

        Vector3[] defaults =
        {
            new Vector3(0f, 0f, -17.5f),
            new Vector3(0f, 0f, 17.5f),
            new Vector3(-17.5f, 0f, 0f),
            new Vector3(17.5f, 0f, 0f)
        };

        Vector3 chosen = defaults[Random.Range(0, defaults.Length)];
        return SampleNavMeshPoint(chosen, 8f, chosen);
    }

    private bool ReachedGoal(float tolerance)
    {
        if (routes == null) return agent.remainingDistance <= tolerance;
        return routes.FinalLeg && (!agent.hasPath || agent.remainingDistance <= tolerance);
    }

    private void SetDestinationSafe(Vector3 worldPos, bool tracking = false)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;

        if (routes != null)
        {
            if (!tracking) failedMoves = 0;
            routes.Move(agent, worldPos, tracking);
            return;
        }
        Vector3 validPos = SampleNavMeshPoint(worldPos, 8f, worldPos);
        agent.SetDestination(validPos);
    }

    private static Vector3 SampleNavMeshPoint(Vector3 pos, float maxDistance, Vector3 fallback)
    {
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, maxDistance, NavMesh.AllAreas))
            return hit.position;

        return fallback;
    }

    private void ResolveReferences()
    {
        if (dayNightCycle == null)
            dayNightCycle = DayNightCycle.Active != null ? DayNightCycle.Active : FindFirstObjectByType<DayNightCycle>();

        if (baseGenerator == null)
            baseGenerator = BaseGenerator.ActiveGenerator != null ? BaseGenerator.ActiveGenerator : FindFirstObjectByType<BaseGenerator>();
    }

    #endregion

    #region Procedural Audio + ClientRpc Broadcast

    private void EnsureAudio()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 4f;
        audioSource.maxDistance = 46f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;

        GameAudioLibrary library = GameAudioLibrary.Instance;
        if (library != null)
        {
            if (growlClip == null) growlClip = library.werewolfGrowlClip;
            if (footstepClip == null) footstepClip = library.werewolfStepClip;
            if (roarClip == null) roarClip = library.werewolfRoarClip;
            if (stunClip == null) stunClip = library.werewolfStunClip;
        }

        if (growlClip == null) synthGrowl = CreateGrowlClip(0.85f, 75f, 110f);
        if (footstepClip == null) synthStep = CreateStepClip();
        if (roarClip == null) synthRoar = CreateGrowlClip(0.65f, 130f, 240f);
        if (stunClip == null) synthStun = CreateStunClip();
    }

    private void UpdateAmbientAudio()
    {
        if (currentState == WerewolfState.Patrol || currentState == WerewolfState.Investigate || currentState == WerewolfState.Chase)
        {
            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                growlTimer = currentState == WerewolfState.Chase ? Random.Range(2.5f, 4.5f) : Random.Range(6f, 11f);
                BroadcastSound(SoundGrowl, currentState == WerewolfState.Chase ? 0.65f : 0.38f);
            }
        }

        if (agent != null && agent.enabled && agent.velocity.magnitude > 0.6f)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                footstepTimer = agent.speed >= 7f ? 0.267f * 8.3f / agent.speed : 0.367f * 4.6f / Mathf.Max(agent.speed, 3f);
                BroadcastSound(SoundStep, agent.speed >= 7f ? 0.45f : 0.26f);
            }
        }
    }

    private void BroadcastSound(int soundType, float volume)
    {
        if (IsNetworkActive && isServer)
            RpcPlayWerewolfAudio(soundType, volume);
        else
            PlaySoundLocal(soundType, volume);
    }

    [ClientRpc]
    private void RpcPlayWerewolfAudio(int soundType, float volume)
    {
        PlaySoundLocal(soundType, volume);
    }

    private void PlaySoundLocal(int soundType, float volume)
    {
        // The campaign plays another take every time, with walls and distance.
        if (DebtHunt.World.CampaignSound.Say(this, soundType, volume))
            return;

        if (audioSource == null)
            return;

        AudioClip clip = null;
        switch (soundType)
        {
            case SoundGrowl: clip = growlClip != null ? growlClip : synthGrowl; break;
            case SoundStep: clip = footstepClip != null ? footstepClip : synthStep; break;
            case SoundRoar: clip = roarClip != null ? roarClip : synthRoar; break;
            case SoundStun: clip = stunClip != null ? stunClip : synthStun; break;
            case SoundBreath: clip = DebtHunt.World.CampaignKit.Clip("wolf_breath"); break;
        }

        if (clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    private static AudioClip CreateGrowlClip(float duration, float baseFreq, float modFreq)
    {
        const int sampleRate = 22050;
        int samples = Mathf.RoundToInt(sampleRate * duration);
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float norm = i / (float)samples;
            float env = Mathf.Sin(norm * Mathf.PI);
            float rasp = Mathf.Sin(2f * Mathf.PI * 24f * t) * 0.5f + 0.5f;
            float tone = Mathf.Sin(2f * Mathf.PI * (baseFreq + Mathf.Sin(t * 9f) * 14f) * t) * 0.6f
                       + Mathf.Sin(2f * Mathf.PI * modFreq * t) * 0.25f * rasp;
            data[i] = tone * env * 0.42f;
        }

        AudioClip clip = AudioClip.Create("WerewolfGrowl_Synth", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateStepClip()
    {
        const int sampleRate = 22050;
        const int samples = 2400;
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float norm = i / (float)samples;
            float env = Mathf.Pow(1f - norm, 3.2f);
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 38f, norm) * t);
            data[i] = thud * env * 0.5f;
        }

        AudioClip clip = AudioClip.Create("WerewolfStep_Synth", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateStunClip()
    {
        const int sampleRate = 22050;
        const int samples = 9000;
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float norm = i / (float)samples;
            float env = (1f - norm) * (0.6f + 0.4f * Mathf.Sin(t * 140f));
            float zap = Mathf.Sin(2f * Mathf.PI * (420f + 260f * Mathf.Sin(t * 90f)) * t);
            data[i] = zap * env * 0.45f;
        }

        AudioClip clip = AudioClip.Create("WerewolfStun_Synth", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    #endregion

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, closeDetectionRadius);

        Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.25f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
