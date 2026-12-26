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
    Stalking,
    // On an errand of the night (WerewolfAI.Raid.cs)
    Prowling,
    Leaping,
    Recoiling,
    Fetching,
    Seizing,
    Carrying
}

[RequireComponent(typeof(NavMeshAgent))]
public partial class WerewolfAI : NetworkBehaviour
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
    private WolfMotion limbs; // ground under the paws, lean, tail. Every machine has its own.
    private float struck = -9f;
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
        ducking = DebtHunt.World.CampaignState.Active != null ? DebtHunt.World.CampaignState.Active.DuckReach : 1.6f;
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
        DawnTakes();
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
        DawnTakes();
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
        Still();
    }

    public void ConfigurePatrol(Vector3 lair, Transform[] points, DebtHunt.World.HuntRoutes navigation = null)
    {
        routes = navigation;
        if (routes != null)
            routes.Free = (from, to) => IsRayUnobstructed(from, to, targetPlayerHealth != null ? targetPlayerHealth.transform : null);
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
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            limbs = new WolfMotion(transform, animator);
            if (!limbs.Ready) limbs = null; // Another model.
        }
        agent.baseOffset = -MeshLift;
        agent.updatePosition = false; // Stand() puts him where he has come to.
        pace = agent.speed;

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
        if (IsAuthoritative)
            Stand();
        UpdateAnimatorAndShadowTrail();
        UpdateProceduralVisualMotion();

        if (!IsAuthoritative)
            return;

        LetGo();
        if (isDead)
            Tumble();
        if (isDead || currentState == WerewolfState.Inactive)
            return;

        if (exposedTimer > 0f)
            exposedTimer = Mathf.Max(0f, exposedTimer - Time.deltaTime);

        SyncNetworkVariables();
        UpdateAmbientAudio();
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
            case WerewolfState.Prowling:
                UpdateProwling();
                break;
            case WerewolfState.Leaping:
                UpdateLeaping();
                break;
            case WerewolfState.Recoiling:
                UpdateRecoiling();
                break;
            case WerewolfState.Fetching:
                UpdateFetching();
                break;
            case WerewolfState.Seizing:
                UpdateSeizing();
                break;
            case WerewolfState.Carrying:
                UpdateCarrying();
                break;
        }

        if (den != null)
            TouchFence();
        Steer();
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
            transform.position = safeOutside;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        else
        {
            transform.position = safeOutside;
        }
        Still();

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
        }
        // Blind he slides on for a metre and a half. An iron on his leg holds him at once.
        skid = stunSeconds == DebtHunt.World.CampaignRules.TrapWolf && exposedSeconds == stunSeconds ? 48f : 24f;

        // The rest of another state's time, 20 s at a door, is not part of the stun.
        fetches = false;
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
            TriggerHitAnimation(hitPoint);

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
            currentState == WerewolfState.RetreatAfterHit ||
            (Directed && (currentState != WerewolfState.Prowling || sourceTag != "Thrown")))
            return;

        // His own spark at the fence tells him nothing. Otherwise he returns to the same spot of the wire for minutes.
        // Nor does the other one at a door or a ladder: he would only stand in his way.
        if (sourceTag == "ElectricFenceRepel" || (sourceTag == "DoorBreak" && currentState != WerewolfState.Asleep))
            return;

        // Gone for tonight: only what is loud calls him back, and the campaign says so.
        if (den != null && !resting && !mortal && den.Unheard(sourceTag, radius))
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
        fetches = false;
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
        Still();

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

        fetches = false;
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
            pace = PatrolSpeed;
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
        fetches = false;
        currentState = WerewolfState.GoingHome;
        arrivedAtDestination = false;
        SyncNetworkVariables();
        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            pace = beaten ? ChaseSpeed : InvestigateSpeed;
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

    internal bool Shakes => currentState == WerewolfState.Breaking && shaking;
    private bool shaking; // Not a door but the ladder of the tower, with somebody on top.
    private Vector3 rungs;

    // The door holds for a while. Scrap iron under the handle takes the first attack.
    private bool TryBreakIn()
    {
        if (den == null || resting || routes == null)
            return false;

        DebtHunt.World.WorldDevice shut = null;
        shaking = den.Treed(this, out Vector3 step, out rungs);
        if (!shaking)
        {
            if (!routes.Blocked)
                return false;
            shut = den.DoorBetween(transform.position, lastKnownPlayerPos, out step);
            if (shut == null)
                return false;
        }

        door = shut;
        doorstep = step;
        currentState = WerewolfState.Breaking;
        arrivedAtDestination = false;
        stateTimer = shaking ? DebtHunt.World.CampaignRules.TowerHold : den.DoorHold(shut);
        bangTimer = 1.2f; // He has to stand still before the claws can swing.
        bangSwung = false;
        SyncNetworkVariables();
        agent.isStopped = false;
        pace = InvestigateSpeed;
        SetDestinationSafe(step);
        return true;
    }

    private void UpdateBreaking()
    {
        if (shaking ? !den.Treed(this, out _, out _) : door == null || door.opened)
        {
            if (!Onward())
                EnterSearch(shaking ? doorstep : lastKnownPlayerPos);
            return;
        }

        if (!arrivedAtDestination)
        {
            if ((transform.position - doorstep).sqrMagnitude > 0.6f * 0.6f && !ReachedGoal(0.6f))
                return;
            arrivedAtDestination = true;
            agent.isStopped = true;
        }

        // He stops a little short. The last step brings him to the doorstep, 1.5 m from the wood: his claws reach 1.55 m.
        Vector3 rest = doorstep - transform.position;
        rest.y = 0f;
        if (rest.sqrMagnitude > 0.0025f)
            agent.Move(Vector3.ClampMagnitude(rest, 1.8f * Time.deltaTime));

        RotateTowardsPosition(shaking ? rungs : door.TryGetComponent(out Collider wood) ? wood.bounds.center : door.transform.position, 6f);
        stateTimer -= Time.deltaTime * (shaking ? 1f : den.Wear(door));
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
            if (shaking) den.Shake(rungs);
            else den.Bang(door);
        }

        if (stateTimer > 0f)
            return;

        agent.isStopped = false;
        if (shaking)
        {
            den.ShakeDown(rungs);
            EnterSearch(doorstep);
        }
        else
        {
            den.Break(door);
            if (!Onward())
                EnterSearch(lastKnownPlayerPos);
        }
    }

    private Vector3 lure; // Where the find lies. He may only be able to stand beside it.

    internal void Lure(Vector3 at, float stay = 14f)
    {
        if (!IsAuthoritative || isDead || beaten || currentState == WerewolfState.Inactive ||
            currentState == WerewolfState.Stunned || currentState == WerewolfState.Asleep ||
            currentState == WerewolfState.Chase || currentState == WerewolfState.Alert)
            return;

        fetches = false;
        lure = at;
        investigateTarget = SampleNavMeshPoint(at, 8f, at);
        currentState = WerewolfState.Lured;
        arrivedAtDestination = false;
        stateTimer = stay;
        SyncNetworkVariables();
        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            pace = InvestigateSpeed;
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

    // --- stalking: close to the ground, from trunk to trunk, where nobody looks. Who looks at him sees a statue. He waits for a back or for a runner ---

    private const float Running = 5.3f, Leap = 7f;
    private float patience, patient, unseen, nextStalk, nextStep, stare, aside, waits, warned;
    private bool heldByLight, yielding, hides;
    private Vector3 cover, coverFrom;        // the place behind something, and where the man stood when he chose it

    private void EnterStalking(PlayerHealth who, string reason)
    {
        fetches = false;
        targetPlayerHealth = who;
        targetFlashlight = who.GetComponent<PlayerFlashlight>();
        targetPlayerController = who.GetComponent<PlayerController>();
        currentState = WerewolfState.Stalking;
        arrivedAtDestination = false;
        patience = patient = Random.Range(16f, 26f);
        unseen = nextStep = stare = waits = loseTargetTimer = 0f;
        yielding = hides = false;
        warned = -9f;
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

    // Whoever carries one of the old things out of the swamp draws him more than anybody else.
    private static bool Bears(PlayerHealth who) => DebtHunt.World.CampaignState.Active != null && DebtHunt.World.CampaignState.Active.Carries(who, "Loot_SwampArtifact");

    private void UpdateStalking()
    {
        PlayerHealth prey = targetPlayerHealth;
        if (prey == null || prey.IsDead || resting)
        {
            EnterPatrol();
            return;
        }

        // Somebody else has come closer than the one he follows, or carries what he wants. From now on he watches that one.
        float dt = Time.deltaTime, far = Vector3.Distance(prey.transform.position, transform.position);
        bool drawn = Bears(prey);
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p == prey || p.IsDead)
                continue;
            float reach = Vector3.Distance(p.transform.position, transform.position);
            if (reach > 4.5f && (drawn || (reach + 3f > far && (reach > 30f || !Bears(p)))) || den.Barred(p.transform.position) || !HasLineOfSightToPlayer(p.transform))
                continue;
            targetPlayerHealth = prey = p;
            targetFlashlight = p.GetComponent<PlayerFlashlight>();
            targetPlayerController = p.GetComponent<PlayerController>();
            unseen = loseTargetTimer = 0f;
            hides = false;
            break;
        }

        Vector3 at = prey.transform.position;
        Vector3 to = transform.position - at;
        to.y = 0f;
        float distance = to.magnitude, goes = PaceOf(prey), looks = Vector3.Dot(prey.transform.forward, to / Mathf.Max(0.1f, distance)); // 1: straight at him
        bool lamp = targetFlashlight != null && targetFlashlight.IsOn, crouches = targetPlayerController != null && targetPlayerController.IsCrouching;
        bool ducks = crouches && distance > 11f && !lamp, barred = den.Barred(at);
        bool hidden = ducks || !HasLineOfSightToPlayer(prey.transform);
        if (hidden || barred)
        {
            // Behind the trunk that he has chosen himself he still knows where the man is, as long as that one stands upright. His steps he hears.
            bool hears = hides && !crouches && !barred && distance < 16f && goes > 0.8f && goes < 9f;
            if (hears)
                lastKnownPlayerPos = at;
            loseTargetTimer += dt * (hears || (hides && !crouches && !barred && (at - lastKnownPlayerPos).sqrMagnitude < 9f) ? 0.2f : 1f);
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
        // From far off nobody can tell that he is being circled, so running provokes only a wolf that is near.
        if (goes > Running && !hidden && distance < 30f)
        {
            Pounce("побіг");
            return;
        }
        if (distance < 4.5f)
        {
            Pounce("підійшов упритул");
            return;
        }

        // A back that stays turned is an invitation. But something always gives him away before he comes: a twig under his paw.
        // One who stands he takes after a second and a half. One who walks on he follows, until he is so near that one leap is enough.
        bool back = !faced && looks < 0f && distance < 19f && !ducks && (!hidden || hides);
        unseen = back ? unseen + dt : 0f;
        if (unseen > 0.25f && Time.time - warned > 4f)
        {
            warned = Time.time;
            if (!DebtHunt.World.CampaignState.Silent) DebtHunt.World.CampaignState.Active.Sound("branch", transform.position + Vector3.up * 0.1f, 0.85f, 45f);
        }
        if (unseen > 0.35f && !hidden && distance < Leap && Time.time - warned > 0.9f)
        {
            // No growl any more. He is there.
            nextStalk = Time.time + 25f;
            attackWindup = 0f;
            currentState = WerewolfState.Chase;
            EnterChase(prey, "стрибнув у спину");
            return;
        }
        if (unseen > (goes > 1.2f ? 8f : distance < Leap + 2f ? 2.1f : 1.6f) && !hidden)
        {
            Pounce("відвернувся");
            return;
        }

        patience -= dt * (lit ? 0.7f : 1f);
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

        if (faced)
        {
            // Looked at he does not stir. Under a lamp from close by he gives ground, and after five seconds he draws back until nobody sees him.
            // But for somebody who walks up to him in the dark he waits.
            stare += dt;
            yielding = lit && distance < 10f ? stare > 0.35f : stare > 5f && (distance > 12f || goes < 0.8f);
            agent.isStopped = !yielding;
            if (!yielding)
                return;
            RotateTowardsPosition(at, 5f);
            if (Time.time > nextStep)
            {
                nextStep = Time.time + 0.6f;
                pace = lit && distance < 10f ? 3f : 2f;
                hides = !(lit && distance < 10f) && Cover(at, to, 0f, distance + 4f, out cover);
                coverFrom = at;
                waits = Random.Range(1f, 2.6f);
                SetDestinationSafe(hides ? cover : SampleNavMeshPoint(at + to.normalized * (distance + 4f), 4f, transform.position), true);
            }
            return;
        }
        yielding = false;
        stare = Mathf.Max(0f, stare - dt * 2f);

        // Where he could be seen from the corner of an eye he creeps. Elsewhere he makes haste, and behind a walking man he gains on him.
        bool open = !hidden && looks > 0.45f && distance < 30f;
        pace = (open ? 1.3f : Mathf.Clamp(goes + 1.7f, 4.5f, 5.8f)) * senses.speed;

        Vector3 off = transform.position - cover;
        off.y = 0f;
        if (hides && !back && off.sqrMagnitude < 0.6f)
        {
            // Behind the trunk he waits, longer if the man looks this way.
            waits -= dt * (looks > 0.74f ? 0.35f : 1f);
            agent.isStopped = true;
            RotateTowardsPosition(at, 3f);
            if (waits > 0f)
                return;
        }
        agent.isStopped = false;
        if (Time.time < nextStep)
            return;
        nextStep = Time.time + 0.45f;
        if (back)
        {
            hides = false;
            SetDestinationSafe(at, true);
            return;
        }
        if (hides && waits > 0f && (at - coverFrom).sqrMagnitude < 9f)
        {
            SetDestinationSafe(cover, true);
            return;
        }
        // From cover to cover around him, always toward the side he does not look at, and closer with every one.
        float side = Vector3.SignedAngle(prey.transform.forward, to, Vector3.up) >= 0f ? 1f : -1f, near = Mathf.Lerp(8f, 15f, patience / patient);
        hides = Cover(at, to, side, near, out Vector3 place);
        if (hides)
        {
            cover = place;
            coverFrom = at;
            waits = Random.Range(0.8f, 2.2f);
            SetDestinationSafe(cover, true);
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 goal = at + Quaternion.Euler(0f, side * (30f - i * 22f), 0f) * to.normalized * near;
            if (den.Barred(goal) || !NavMesh.SamplePosition(goal, out NavMeshHit hit, 4f, NavMesh.AllAreas) || den.Barred(hit.position))
                continue;
            SetDestinationSafe(hit.position, true);
            return;
        }
        agent.isStopped = true;
        RotateTowardsPosition(at, 5f);
    }

    // A place behind something that stands between the man and him: a trunk, a rock, a wall. Six looks, on the side to which he goes round him.
    private bool Cover(Vector3 at, Vector3 to, float side, float near, out Vector3 place)
    {
        place = default;
        float best = float.MaxValue, far = to.magnitude;
        Vector3 eye = at + Vector3.up * 1.2f, way = to / Mathf.Max(0.1f, far), slope = Vector3.up * Mathf.Clamp((transform.position.y - at.y) / Mathf.Max(4f, far), -0.5f, 0.5f);
        for (int i = 0; i < 6; i++)
        {
            float angle = side == 0f ? (i - 2.5f) * 9f + Random.Range(-4f, 4f) : side * (i * 11f - 10f + Random.Range(-5f, 5f));
            Vector3 look = Quaternion.Euler(0f, angle, 0f) * way;
            if (!Physics.Raycast(eye, (look + slope).normalized, out RaycastHit hit, near + 5f, visionObstructionMask, QueryTriggerInteraction.Ignore) ||
                hit.distance < Mathf.Max(5.5f, near - 4f) || Mathf.Abs(hit.normal.y) > 0.45f || hit.collider is CharacterController || hit.collider.GetComponentInParent<WerewolfAI>() != null)
                continue;
            if (!NavMesh.SamplePosition(hit.point + look * 1.2f + Vector3.down, out NavMeshHit spot, 2f, NavMesh.AllAreas) || den.Barred(spot.position))
                continue;
            // In its shadow, not beside it.
            Vector3 behind = spot.position - hit.point, from = spot.position - transform.position;
            behind.y = from.y = 0f;
            float deep = Vector3.Dot(behind, look), beside = Mathf.Abs(look.x * behind.z - look.z * behind.x);
            if (deep < 0.5f || beside > 0.45f || from.sqrMagnitude < 2.2f)
                continue;
            float cost = from.magnitude + Mathf.Abs(hit.distance + deep - near) * 0.7f;
            if (cost >= best)
                continue;
            best = cost;
            place = spot.position;
        }
        return best < float.MaxValue;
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
            currentState == WerewolfState.GoingHome || Directed || currentState == WerewolfState.Recoiling || !den.OnWire(transform.position))
            return;

        fenceCooldown = 9f;
        den.Spark(transform.position);
        ApplyFlareBlindAuthoritative(2.6f, 0.8f); // Time for one spear, not for three.
        Vector3 off = den.Perimeter(transform.position) - transform.position;
        off.y = 0f;
        motion = off.normalized * 3.4f;
        skid = 7f;
    }

    #endregion

    private void EnterInvestigate(Vector3 worldPos, string reason)
    {
        if (reason != "relic")
            scent = 0f;
        // Soon after an act the yard and the cabin have their peace, torn wire or not. What he hears in there he listens to from outside.
        if (den != null && !resting && !mortal && den.KeepsOut(this, worldPos))
            worldPos = den.Perimeter(transform.position);
        heardAt = worldPos;
        seeks = den != null;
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
            pace = Time.time < scent ? ScentSpeed(target) : InvestigateSpeed;
            SetDestinationSafe(investigateTarget);
        }

        Debug.Log($"[WerewolfAI] Investigate ({reason}) → прямую до {investigateTarget}.", this);
    }

    private void EnterChase(PlayerHealth target, string reason)
    {
        if (target == null)
            return;

        fetches = false;
        targetPlayerHealth = target;
        targetFlashlight = target.GetComponent<PlayerFlashlight>();
        targetPlayerController = target.GetComponent<PlayerController>();

        if (currentState != WerewolfState.Chase)
        {
            attackWindup = 0f;
            BroadcastSound(SoundRoar, 0.95f);
            Warn();
            Debug.LogWarning($"[WerewolfAI] ПОГОНЯ за {target.name}! Виявлено ({reason})!", this);
        }

        currentState = WerewolfState.Chase;
        arrivedAtDestination = false;
        lastKnownPlayerPos = target.transform.position;
        loseTargetTimer = blind = 0f;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            pace = ChaseSpeed;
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
        if (InDoorway)
        {
            EnterChase(target, reason);
            return;
        }

        fetches = false;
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
        }

        BroadcastSound(SoundRoar, 0.92f);
        Warn();
        Debug.LogWarning($"[WerewolfAI] ТРИВОГА / ТЕЛЕГРАФ ({reason}) — завмираю з риком на {stateTimer:F2} с перед ривком!", this);
    }

    private void EnterSearch(Vector3 searchPos)
    {
        scentless = Time.time + 20f; // Whom he has just lost he does not smell again at once.
        currentState = WerewolfState.Search;
        lastKnownPlayerPos = SampleNavMeshPoint(searchPos, 8f, searchPos);
        arrivedAtDestination = false;
        searchElapsed = 0f;
        stateTimer = searchLookAroundDuration;
        SyncNetworkVariables();

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            pace = InvestigateSpeed;
            SetDestinationSafe(lastKnownPlayerPos);
        }

        BroadcastSound(SoundGrowl, 0.55f);
        Debug.Log($"[WerewolfAI] Search — перевіряю останню позицію гравця ({lastKnownPlayerPos}) і озираюся {searchLookAroundDuration:F1} с.", this);
    }

    /// <summary>This retreat follows a bite, not a fire.</summary>
    internal bool HasBitten { get; private set; }

    private void EnterRetreatAfterHit(Vector3 playerPos, bool bitten = false)
    {
        HasBitten = bitten;
        fetches = false;
        currentState = WerewolfState.RetreatAfterHit;
        stateTimer = Random.Range(minRetreatDuration, maxRetreatDuration);
        loseTargetTimer = 0f;
        SyncNetworkVariables();

        Vector3 safeRetreat = FindValidatedRetreatPoint(playerPos);

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            pace = retreatSpeed;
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

    private float scent, scentless; // until then he follows the smell of an old thing, and until then he has lost it

    // Far away the slowest gallop. Near the end of the trail a trot, nose to the ground, so that he gets there when the next breath of it
    // reaches him. Between the two no gait is his own.
    private float ScentSpeed(Vector3 to)
    {
        float goes = Vector3.Distance(transform.position, to) / 4.2f;
        return (goes > 6.2f ? 7.3f : Mathf.Max(3.4f, goes)) * senses.speed;
    }

    // An old thing out of the swamp goes through the forest in somebody's pocket, and he has got wind of it. He comes fast, with eyes and ears open,
    // and drops it for whomever he notices on the way. The call comes again and again. Then it only moves the place to which he runs.
    internal void Scent(Vector3 at, float radius)
    {
        if (!IsAuthoritative || isDead || beaten || resting || Time.time < aside || Time.time < Mathf.Max(scentless, nextStalk) ||
            (currentState != WerewolfState.Patrol && currentState != WerewolfState.Investigate) ||
            Vector3.Distance(transform.position, at) > radius * Mathf.Max(1f, senses.hearing))
            return;

        // Whoever ducks without a light holds it close to the ground. Then it reaches nobody, and he comes only to where it was last.
        PlayerHealth bearer = FindNearestAlivePlayer(at);
        if (bearer != null && Ducks(bearer))
            return;

        bool follows = currentState == WerewolfState.Investigate && Time.time < scent;
        scent = Time.time + 6f;
        if (!follows)
        {
            EnterInvestigate(at, "relic");
            return;
        }
        if (arrivedAtDestination && (at - transform.position).sqrMagnitude < 25f)
            return;
        arrivedAtDestination = false;
        investigateTarget = lastKnownPlayerPos = SampleNavMeshPoint(at, 8f, at);
        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            pace = ScentSpeed(investigateTarget);
            SetDestinationSafe(investigateTarget);
        }
    }

    private float ducking = 1.6f; // So near he finds whoever ducks without a light, as he has learned it until tonight.
    // In a room he goes from corner to corner.
    private float DuckReach => fetches ? Mathf.Max(2f, ducking) : ducking;

    private static bool Ducks(PlayerHealth who) =>
        who.TryGetComponent(out PlayerController legs) && legs.IsCrouching && !(who.TryGetComponent(out PlayerFlashlight lamp) && lamp.IsOn);

    // On that scent he makes out the one who carries it from farther away than anybody else, as soon as nothing stands between them.
    private bool Winds(out PlayerHealth who)
    {
        who = null;
        if (Time.time > scent || den == null)
            return false;
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p.IsDead || Vector3.Distance(p.transform.position, transform.position) > 24f || !Bears(p) || Ducks(p) ||
                ((Time.time < nextStalk || senses.sight <= 0f) && PaceOf(p) < Running) || den.Barred(p.transform.position) || !HasLineOfSightToPlayer(p.transform))
                continue;
            who = p;
            return true;
        }
        return false;
    }

    private void UpdateInvestigate()
    {
        if (Time.time > aside && Winds(out PlayerHealth bearer))
        {
            Notice(bearer, "relic");
            return;
        }

        // What crashed down there has all of its attention for some seconds, even with a lamp on it. Nobody should stand in its way.
        if (TryDetectAnyPlayer(out PlayerHealth detected, out string detectReason) &&
            (Time.time > aside || Vector3.Distance(detected.transform.position, transform.position) < closeDetectionRadius))
        {
            Notice(detected, detectReason);
            return;
        }

        if (Corners())
            return;

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination && ReachedGoal(patrolArriveDistance))
        {
            arrivedAtDestination = true;
            stateTimer = investigateWaitDuration;
            looked = -1f;
        }

        if (arrivedAtDestination)
        {
            LookAround();
            stateTimer -= Time.deltaTime;

            // Steps behind a shut door bring him to the door.
            if (stateTimer <= 0f && !TryBreakIn())
            {
                // The trail ends here. Whoever has let him pass gets a while before he picks it up again.
                if (scent > 0f)
                {
                    scent = 0f;
                    scentless = Time.time + 25f;
                }
                EnterPatrol();
            }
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

        if (Corners())
            return;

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
        Face(searchBaseYaw + Mathf.Sin(searchElapsed * 2.1f) * sweep, 150f);

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            agent.isStopped = false;
            Debug.Log("[WerewolfAI] Огляд завершено — нікого не знайдено, повертаюся до патрулювання.", this);
            EnterPatrol();
        }
    }

    private float blind; // how long something has stood between them since he had him clearly last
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

        // He has had his bite in there. Now he goes for the things.
        if (den != null && den.Spares(targetPlayerHealth))
        {
            attackWindup = 0f;
            EnterPatrol();
            return;
        }

        Transform playerTr = targetPlayerHealth.transform;
        Vector3 playerPos = playerTr.position;
        float distToPlayer = Vector3.Distance(transform.position, playerPos);

        if (holds)
        {
            holds = false;
            agent.isStopped = false;
        }
        // Out of his way again. The thing he has come for is worth more to him.
        if (thief && attackWindup <= 0f && distToPlayer > Aside + 1f)
        {
            EnterPatrol();
            return;
        }

        bool hasDirectLOS = HasLineOfSightToPlayer(playerTr);
        if (hasDirectLOS)
            seesFrame = Time.frameCount;
        else
            blind += Time.deltaTime;

        // Whoever ducks without a light once something has come between them is a stone among stones. He runs past, unless he almost steps on him.
        bool flashlightOn = targetFlashlight != null && targetFlashlight.IsOn;
        bool isCrouching = targetPlayerController != null && targetPlayerController.IsCrouching;
        float touch = blind > 0.25f && isCrouching && !flashlightOn ? DuckReach : closeDetectionRadius;
        if (attackWindup > 0f)
        {
            // The swing is already on its way. Only a tree or a sharp turn saves the runner.
            attackWindup -= Time.deltaTime;
            RotateTowardsPosition(playerPos, 11f);
            SetDestinationSafe(playerPos, true);
            if (attackWindup > 0f)
                return;
            bool lands = distToPlayer <= attackRange + (gap ? 1.2f : 0.9f) && (hasDirectLOS || gap) && !targetPlayerHealth.IsInvulnerable;
            gap = false;
            if (lands)
                PerformAttack();
            return;
        }

        if (distToPlayer <= Mathf.Min(attackRange, touch) && hasDirectLOS && !targetPlayerHealth.IsInvulnerable)
        {
            if (TooSoon(playerPos)) // He stands before him and growls. One step back is still a way out.
            {
                holds = true;
                agent.isStopped = true;
                growlTimer = Mathf.Min(growlTimer, 0.5f);
                RotateTowardsPosition(playerPos, 9f);
                return;
            }
            if (den == null)
            {
                PerformAttack();
                return;
            }
            gap = false;
            attackWindup = 0.26f;
            BroadcastSound(SoundSnarl, 1.0f);
            TriggerAttackAnimation();
            return;
        }

        if (Corners())
            return;

        if (den != null && routes.Blocked && agent.velocity.sqrMagnitude < 0.4f && TryBreakIn())
            return;

        // Who runs upright he keeps in sight, or in his ears, from much farther away than one who walks. Running alone saves nobody, hiding does.
        float runnerSeen = Mathf.Lerp(chaseMaintainSightRange, 36f, Mathf.Max(senses.sight, senses.hearing - 1f));
        bool clearlyTracked =
            (distToPlayer <= touch && hasDirectLOS) ||
            (flashlightOn && senses.sight > 0f && IsFlashlightDetectable(targetFlashlight, playerTr, senses.sight)) ||
            (hasDirectLOS && !isCrouching && distToPlayer <= (PaceOf(targetPlayerHealth) > Running ? runnerSeen : chaseMaintainSightRange));

        if (clearlyTracked)
        {
            lastKnownPlayerPos = playerPos;
            loseTargetTimer = blind = 0f;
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

    private float cornered; // how long he has stood before somebody whom he does not quite get at
    private bool gap;       // this bite goes through a gap, or up a rock

    // Somebody stands on a rock, has squeezed himself between posts, or sits behind a machine where no wolf fits. After a moment it rears up,
    // finds the gap for its muzzle or reaches round the corner. Never through a wall: behind one there is room for a wolf as well, and the
    // way there leads through the door. The cabin is left alone, and so is a yard behind the live wire.
    private bool Corners()
    {
        PlayerHealth near = null;
        float least = 99f;
        for (int i = 0; den != null && i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p.IsDead || p.IsInvulnerable)
                continue;
            Vector3 way = p.transform.position - transform.position;
            float up = way.y;
            way.y = 0f;
            float far = way.magnitude;
            if (far >= least || far > (Ducks(p) ? Mathf.Min(DuckReach, 2.6f) : 2.6f) || up > 2.4f || up < -1.6f || den.Housed(p.transform.position) || den.Barred(p.transform.position))
                continue;
            near = p;
            least = far;
        }
        if (near == null)
        {
            cornered = Mathf.Max(0f, cornered - Time.deltaTime * 0.5f);
            return false;
        }

        // So near he has him in his nose. He does not lose him.
        if (near == targetPlayerHealth)
            loseTargetTimer = 0f;
        cornered = Mathf.Min(cornered + Time.deltaTime, 4.5f);
        if (motion.sqrMagnitude < 0.2f)
            RotateTowardsPosition(near.transform.position, 6f);
        if (cornered < 1.5f)
            return false;
        Vector3 at = near.transform.position;
        bool open = false;
        for (int k = 0; k < 12 && !open; k++)
            open = IsRayUnobstructed(transform.position + Vector3.up * (0.6f + 0.7f * (k / 4)), at + Vector3.up * (0.25f + 0.45f * (k % 4)), near.transform);
        // Where no line at all is free, there is a wall between them. Farther than his claws reach he needs longer, he has to lean over.
        if (!open || TooSoon(at) || den.Shut(at) || cornered < (least <= attackRange ? 1.5f : 3f))
            return false;

        cornered = 0f;
        if (currentState != WerewolfState.Chase || near != targetPlayerHealth)
            EnterChase(near, "дістає через щілину");
        gap = true;
        attackWindup = 0.26f;
        BroadcastSound(SoundSnarl, 1.0f);
        TriggerAttackAnimation();
        return true;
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
        cornered = 0f;
        if (den != null && Ducks(targetPlayerHealth) && DebtHunt.World.CampaignState.Active != null)
            DebtHunt.World.CampaignState.Active.CaughtDucking();
        targetPlayerHealth.TakeDamage(1);
        if (den != null)
            den.Bitten(targetPlayerHealth);

        if (!targetPlayerHealth.IsDead)
            EnterRetreatAfterHit(targetPlayerHealth.transform.position, true);
        else if (den != null)
            EnterHowl();
        else
            EnterPatrol();
    }

    private void TriggerHitAnimation(Vector3 hitPoint)
    {
        Vector3 from = hitPoint - transform.position;
        PlayHit(from);
        if (IsNetworkActive && isServer)
            RpcTriggerHitAnimation(from);
    }

    private void PlayHit(Vector3 from)
    {
        if (knowsHit)
            animator.SetTrigger(AnimHitTriggerHash);
        limbs?.Flinch(from, 1f);
    }

    [ClientRpc]
    private void RpcTriggerHitAnimation(Vector3 from)
    {
        if (!isServer)
            PlayHit(from);
    }

    private void TriggerAttackAnimation()
    {
        Strike();
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetTrigger(AnimAttackTriggerHash);

        if (IsNetworkActive && isServer)
            RpcTriggerAttackAnimation();
    }

    // Leap or blow: that is decided by his true speed, not by the gait he shows.
    private void Strike()
    {
        struck = Time.time;
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetFloat(AnimSpeedHash, Mathf.Max(smoothedSpeed, rush));
    }

    [ClientRpc]
    private void RpcTriggerAttackAnimation()
    {
        if (isServer)
            return;

        Strike();
        if (animator != null && animator.runtimeAnimatorController != null)
            animator.SetTrigger(AnimAttackTriggerHash);
    }

    private void UpdateAnimatorAndShadowTrail()
    {
        WerewolfState state = CurrentState;
        bool activeInWorld = !IsDead && state != WerewolfState.Inactive;

        if (limbs != null && visualRoot.activeInHierarchy)
        {
            // The way since the last frame. So the paws keep step with the ground, here and on every other machine.
            limbs.Before(Time.deltaTime, state, activeInWorld, IsAuthoritative, Time.time - struck < 0.12f);
            smoothedSpeed = limbs.Speed;
            forwardSpeed = limbs.Ahead;
        }
        else if (Time.deltaTime > 0.0001f)
        {
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, (transform.position - lastFramePos).magnitude / Time.deltaTime, Time.deltaTime * 8f);
            forwardSpeed = Mathf.Lerp(forwardSpeed, Mathf.Clamp(Vector3.Dot(transform.position - lastFramePos, transform.forward) / Time.deltaTime, -12f, 12f), Time.deltaTime * 8f);
        }
        lastFramePos = transform.position;

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            SetMood(state);
            if (limbs == null)
                animator.SetFloat(AnimSpeedHash, activeInWorld ? smoothedSpeed : 0f);
            animator.SetBool(AnimIsChasingHash, state is WerewolfState.Chase or WerewolfState.RetreatAfterHit or WerewolfState.Leaping or WerewolfState.Carrying);
            animator.SetBool(AnimIsStunnedHash, state is WerewolfState.Stunned or WerewolfState.Recoiling && smoothedSpeed < 4.4f && !squints);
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
        // He cannot rear up and roar before he has come to a stop.
        if (knowsMood.Value)
            animator.SetInteger(AnimMoodHash, state switch
            {
                WerewolfState.Alert or WerewolfState.Howling when smoothedSpeed > 1.6f => 0,
                WerewolfState.Alert => 1,
                WerewolfState.Search => 2,
                WerewolfState.Asleep => 3,
                WerewolfState.Breaking => 4,
                WerewolfState.Lured or WerewolfState.Seizing => 5,
                WerewolfState.RetreatAfterHit or WerewolfState.Carrying => 6,
                WerewolfState.Howling => 7,
                WerewolfState.Recoiling when squints => forwardSpeed < -0.6f ? 9 : 0,
                WerewolfState.Prowling when Sniffs() => 2,
                WerewolfState.Stalking => forwardSpeed < -0.6f ? 9 : 8,
                _ => 0
            });
    }

    // While he circles or stares, his head stays on the nearest player, whatever the clip does with it.
    private static readonly string[] NeckBones = { "Neck_01", "Neck_02", "Head", "Eye_L", "Eye_R" };
    private static readonly float[] NeckShare = { 0.3f, 0.3f, 0.4f };
    private Transform[] neck;
    private float gaze, gazeYaw, held; // the angle of the head, counted from the body
    private float nod;                 // ... and up to somebody on a rock

    private void LateUpdate()
    {
        Limbs();
        HoldInJaws();
    }

    private void Limbs()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        PlayerHealth prey = !IsDead && CurrentState is WerewolfState.Stalking or WerewolfState.Alert or WerewolfState.Chase or WerewolfState.Prowling && !squints ? FindNearestAlivePlayer(transform.position) : null;
        float blow = Time.time - struck;
        PlayerHealth before = prey != null || IsDead || blow > 0.5f ? prey : FindNearestAlivePlayer(transform.position); // The blow goes on after the bite.
        Vector3 way = before != null ? before.transform.position - transform.position : Vector3.zero;
        float rise = way.y;
        way.y = 0f;
        if (limbs != null)
        {
            // Up a rock he rears, over a bench he leans with the blow. Not in the run, up a slope.
            bool near = before != null && way.sqrMagnitude < 3.2f * 3.2f && limbs.Speed < 2f;
            Surroundings();
            limbs.Above = near ? Mathf.InverseLerp(0.9f, 1.9f, rise) : 0f;
            limbs.Claws = blow < 0.6f ? limbs.Above : 0f;
            limbs.Waits = near && CurrentState == WerewolfState.Chase && limbs.Speed < 0.4f && blow > 0.6f;
            limbs.Beyond = near && limbs.Speed < 1.2f && rise < 0.9f && blow < 0.5f ? Mathf.Clamp(way.magnitude - Reach, 0f, 0.55f) : 0f;
            limbs.Shade = squints && !IsDead;
            limbs.Table = CurrentState == WerewolfState.Seizing || CurrentState == WerewolfState.Carrying && Time.time - heldSince < 1.4f ? jawsFrom.y : null;
            limbs.After(Time.deltaTime, IsDead || CurrentState is WerewolfState.Stunned or WerewolfState.Asleep || CurrentState == WerewolfState.Recoiling && !squints, IsDead || CurrentState == WerewolfState.Asleep);
        }

        if (neck == null)
        {
            neck = new Transform[NeckBones.Length];
            foreach (Transform bone in animator.GetComponentsInChildren<Transform>(true))
                for (int i = 0; i < neck.Length; i++)
                    if (bone.name == NeckBones[i]) neck[i] = bone;
        }
        foreach (Transform bone in neck)
            if (bone == null) return; // Another model.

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
            float aside = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            // Whom he has behind him he looks for over the shoulder that he has turned already.
            want = Mathf.Abs(aside) > 135f && Mathf.Abs(gaze) > 20f ? Mathf.Sign(gaze) * 75f : Mathf.Clamp(aside, -75f, 75f);
        }
        // When the body turns, the head stays behind as far as the neck lets it. From one shoulder to the other it goes past his front, never through his back.
        gaze = fresh ? own : Mathf.Clamp(gaze - Mathf.DeltaAngle(gazeYaw, body), -90f, 90f);
        gazeYaw = body;
        gaze = Mathf.MoveTowards(gaze, Mathf.Lerp(gaze, want, 1f - Mathf.Exp(-6f * Time.deltaTime)), 540f * Time.deltaTime);

        // Only the difference is added. So it does not matter if the Animator wrote no bones because nobody sees him.
        float turn = Mathf.Clamp(gaze - own, -80f, 80f) * held;
        for (int i = 0; i < NeckShare.Length; i++)
            neck[i].rotation = Quaternion.AngleAxis(turn * NeckShare[i], Vector3.up) * neck[i].rotation;

        // Up to somebody on a rock, down to somebody in a hollow.
        Vector3 face = neck[2].rotation * Vector3.up;
        float looks = Mathf.Asin(Mathf.Clamp(face.y, -1f, 1f)) * Mathf.Rad2Deg, steep = Mathf.Atan2(transform.position.y + rise + 1.4f - neck[2].position.y, way.magnitude) * Mathf.Rad2Deg;
        float much = prey == null ? 0f : Mathf.InverseLerp(0.6f, 1.4f, Mathf.Abs(rise)) * Mathf.InverseLerp(9f, 5f, way.magnitude) * Mathf.InverseLerp(5f, 2f, smoothedSpeed) * held;
        nod = Mathf.MoveTowards(fresh ? 0f : nod, Mathf.Clamp(steep - looks, -30f, 50f) * much, 260f * Time.deltaTime);
        for (int i = 0; i < NeckShare.Length && Mathf.Abs(nod) > 0.05f; i++)
            neck[i].rotation = Quaternion.AngleAxis(-nod * NeckShare[i], Vector3.Cross(Vector3.up, face).normalized) * neck[i].rotation;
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

    private void RotateTowardsPosition(Vector3 worldPos, float turnSpeed)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
            Face(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, turnSpeed * 32f);
    }

    // The states only say what he wants to face in this frame. Steer() turns him.
    private void Face(float yaw, float degreesPerSecond)
    {
        faceYaw = yaw;
        faceRate = degreesPerSecond;
        faceFrame = Time.frameCount;
    }

    private float looked, lookFrom;

    // Two turns with a pause between them.
    private void LookAround()
    {
        if (motion.sqrMagnitude > 0.5f && looked < 0f)
            return;
        if (looked < 0f)
        {
            looked = 0f;
            lookFrom = transform.eulerAngles.y;
        }
        looked += Time.deltaTime;
        Face(lookFrom + (looked < 0.35f ? 0f : looked < 1.7f ? 74f : 147f), 165f);
    }

    // --- weight ---------------------------------------------------------------------------------------------------------------
    // The agent knows the way, "pace" how fast he wants to go on it, the state what he wants to face. Here it becomes the motion of
    // four hundredweight: whatever changes his speed or his direction has to come out of the ground.

    private const float OnTheSpot = 125f;    // degrees/s
    private const float Grip = 11f;          // m/s2 sideways: a curve of 6 m at full speed
    // So near he comes to the man he strikes at. From here his claws and his muzzle reach him. Nearer, and he would stand inside the man.
    private const float Reach = 2.05f;
    private static float Room(float height) => Mathf.Max(0.85f, Mathf.Sqrt(Mathf.Max(0f, Reach * Reach - height * height))); // Someone above him on a rock is no safer than before.
    private int seesFrame = -9;              // of the last frame in which he saw him in the chase
    private float rush;                      // m/s, his speed a moment ago
    private const float MeshLift = 0.083f;   // The navigation mesh hovers one voxel over the ground.
    private Vector3 motion, steeredFrom;     // m/s over the ground
    private float pace, spin, effort, skid;  // m/s, degrees/s, 0..1 how hard he pushes, m/s2 of a stop that is not his own will
    private float pinned;                    // s
    private float faceYaw, faceRate;
    private int faceFrame = -1;

    private void Still()
    {
        motion = Vector3.zero;
        spin = effort = skid = 0f;
        steeredFrom = transform.position;
    }

    // 0: he strolls. 1: he runs for his life or for yours.
    private float Drive => currentState switch
    {
        WerewolfState.Chase or WerewolfState.Alert or WerewolfState.Stunned or WerewolfState.Leaping or WerewolfState.Recoiling => 1f,
        WerewolfState.RetreatAfterHit or WerewolfState.Carrying => 0.85f,
        WerewolfState.GoingHome => beaten ? 1f : 0.4f,
        WerewolfState.Investigate or WerewolfState.Search or WerewolfState.Breaking or WerewolfState.Howling or WerewolfState.Prowling or WerewolfState.Fetching => 0.5f,
        WerewolfState.Stalking or WerewolfState.Lured => 0.25f,
        _ => 0f
    };

    // The agent finds the way. But its mesh hovers over hollows and cuts through steps and slopes, and he stands on what is really there.
    private void Stand()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;
        Vector3 at = agent.nextPosition;
        if (currentState != WerewolfState.Inactive && WolfMotion.Under(at + Vector3.down * agent.baseOffset, out float ground))
            at.y = ground;
        transform.position = at;
    }

    private void Steer()
    {
        float dt = Time.deltaTime;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
        {
            Still();
            return;
        }
        if (dt < 1e-5f)
            return;
        agent.updateRotation = false;
        Vector3 at = agent.nextPosition;
        at.y -= agent.baseOffset;
        float drive = Drive, v = motion.magnitude;

        Vector3 made = at - steeredFrom;
        steeredFrom = at;
        made.y = 0f;
        if (made.sqrMagnitude > 4f) // Somebody has put him elsewhere.
        {
            Still();
            v = 0f;
        }
        else if (v > 1f && made.magnitude < v * dt * 0.4f) // Something has held him. What he has not made good is gone.
        {
            motion *= Mathf.Exp(-dt / 0.08f);
            v = motion.magnitude;
        }

        if (currentState == WerewolfState.Chase && targetPlayerHealth != null)
        {
            Vector3 prey = targetPlayerHealth.transform.position;
            if (Time.frameCount - preyFrame < 3)
                preyGoes += (Vector3.ClampMagnitude((prey - preyAt) / dt, 9f) - preyGoes) * (1f - Mathf.Exp(-dt / 0.12f));
            else
                preyGoes = Vector3.zero;
            preyAt = prey;
            preyFrame = Time.frameCount;
        }

        bool backs = yielding && currentState == WerewolfState.Stalking; // Giving ground to a lamp he walks backwards.
        Vector3 aim = Vector3.zero;
        float near = 0f, want = 0f;
        if (!agent.isStopped && agent.hasPath)
            want = Way(at, v, drive, out aim, out near);

        // What lies close by and not before him he does not run around in a circle. He stops, turns to it and goes there.
        Vector3 straight = aim;
        bool turns = !backs && want > 0f && near < 5f && currentState is WerewolfState.Prowling or WerewolfState.Fetching or WerewolfState.Patrol or WerewolfState.Investigate or WerewolfState.Carrying &&
            Vector3.Angle(transform.forward, straight) > (v < 1.2f ? 40f : 65f);

        // He wants to go and does not get away from an edge. The agent itself always knows how.
        Vector3 free = agent.desiredVelocity, end = agent.pathEndPosition - at;
        free.y = end.y = 0f;
        bool held = !backs && !agent.isStopped && agent.hasPath && v < 1f && made.magnitude < 0.15f * dt && free.sqrMagnitude > 0.04f && end.sqrMagnitude > 1.5f &&
            (want < 0.5f || Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg)) < 60f);
        pinned = Mathf.MoveTowards(pinned, held ? 0.7f : 0f, dt);
        bool frees = pinned > 0.25f;
        if (turns)
        {
            want = Mathf.Min(want, 0.7f);
            lineLeft = 0f;
        }
        else if (!frees && !backs && want > 0.5f)
            Foresee(at, v, dt, ref aim, ref want);
        else
            lineLeft = 0f;
        if (want > 0.05f && !backs)
            House(at, dt, ref aim, ref want);
        if (frees)
            aim = free;

        // He turns.
        float off = 0f;
        {
            float yaw = transform.eulerAngles.y, to = yaw, rate = Mathf.Lerp(165f, 330f, drive);
            if (faceFrame == Time.frameCount)
            {
                to = faceYaw;
                rate = faceRate;
            }
            else if (want > 0f)
                to = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
            // Four hundredweight do not spin on the spot. His feet have to come along. Quicker than that only in the arc of a run.
            rate = Mathf.Min(rate, Mathf.Lerp(OnTheSpot, 330f, Mathf.InverseLerp(1.5f, 4.5f, v)));
            off = Mathf.DeltaAngle(yaw, to);
            if (currentState == WerewolfState.RetreatAfterHit) // First he lands with all his weight, then he turns away from the man.
                rate *= Mathf.Lerp(0.4f, 1f, Mathf.InverseLerp(0.45f, 0.8f, Time.time - struck));
            float push = rate * 5f;
            if (v > 1f)
                rate = Mathf.Min(rate, Grip / v * Mathf.Rad2Deg * (want > 0f ? 1.15f : 1.7f));
            rate = Mathf.Min(rate, Mathf.Sqrt(1.6f * push * Mathf.Abs(off)));
            spin = Mathf.MoveTowards(spin, Mathf.Clamp(off * 10f, -rate, rate), push * dt);
            transform.rotation = Quaternion.Euler(0f, yaw + spin * dt, 0f);
        }

        // He pushes, slides and brakes.
        Vector3 ahead = transform.forward;
        if (backs)
            motion = Vector3.MoveTowards(motion, aim.normalized * want, 6f * dt);
        else if (want <= 0.01f)
        {
            effort = 0f;
            // Out of a walk he comes to a stand over his last step. Else the foot in the air snaps to the ground.
            float eases = currentState == WerewolfState.Chase ? 1f : Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(1.2f, 3f, v));
            motion = Vector3.MoveTowards(motion, Vector3.zero, (skid > 0f && currentState is WerewolfState.Stunned or WerewolfState.Recoiling ? skid : Mathf.Lerp(6.5f, 15f, drive) * eases) * dt);
        }
        else
        {
            // Slowly he goes where his body points. Fast he throws his weight into the curve at once, as hard as the ground allows.
            // It costs no speed, unless he slides across his own heading.
            if (v > 0.2f)
            {
                float fast = Mathf.InverseLerp(2f, 5f, v), body = Vector3.SignedAngle(motion, ahead, Vector3.up), goal = Vector3.SignedAngle(motion, aim, Vector3.up);
                float across = Mathf.Lerp(body, Mathf.Clamp(goal, -70f, 70f), fast), most = Grip * Mathf.Lerp(1.4f, 1f, fast) / v * Mathf.Rad2Deg * dt;
                motion = Quaternion.AngleAxis(Mathf.Clamp(across * (1f - Mathf.Exp(-dt / Mathf.Lerp(0.09f, 0.05f, fast))), -most, most), Vector3.up) * motion;
                if (Mathf.Abs(body) > 45f)
                    motion = Vector3.MoveTowards(motion, Vector3.zero, 12f * dt);
            }
            float go = Vector3.Dot(motion, ahead);
            float bend = Mathf.Abs(off), target = want * Slower(bend);
            if (v < 2f) // From a stand he turns first and pushes off then.
                target = Mathf.Min(target, Mathf.Max(v, Mathf.Lerp(9f, 0.7f, Mathf.InverseLerp(28f, 60f, bend))));
            if (near < 8f && bend > 5f) // The curve has to end at him, not go around him.
                target = Mathf.Min(target, Mathf.Sqrt(Grip * near * 0.5f / Mathf.Sin(Mathf.Min(bend, 90f) * Mathf.Deg2Rad)));
            if (target > go)
            {
                effort = Mathf.MoveTowards(effort, 1f, dt / 0.1f);
                float push = go < 0f ? 18f : Mathf.Lerp(Mathf.Lerp(6f, 17.5f, drive), Mathf.Lerp(3.5f, 9f, drive), go / 8.3f);
                motion = Vector3.ClampMagnitude(motion + ahead * Mathf.Min(target - go, push * Mathf.Lerp(0.4f, 1f, effort) * dt), Mathf.Max(v, pace));
            }
            else
            {
                effort = Mathf.MoveTowards(effort, 0f, dt / 0.2f);
                motion = Vector3.MoveTowards(motion, Vector3.zero, Mathf.Min(go - target, Mathf.Lerp(6.5f, 15f, drive) * dt));
            }
        }
        Spare(at);
        if (frees)
            motion = Vector3.MoveTowards(motion, free.normalized * 1.5f, 12f * dt);
        else
            Brush(at, backs || want <= 0f ? motion : aim, dt);
        Walls(at);
        motion.y = 0f;
        rush = Mathf.Max(motion.magnitude, rush - 12f * dt);
        agent.speed = Mathf.Max(pace, motion.magnitude) + 0.1f;
        agent.velocity = motion;
    }

    // How fast he may be on his way now, and the point he runs for: a little ahead on it, past the next corner if nothing stands between.
    private float Way(Vector3 at, float v, float drive, out Vector3 aim, out float near)
    {
        Vector3 corner = agent.steeringTarget;
        aim = corner - at;
        aim.y = 0f;
        near = aim.magnitude;
        // The path leads to where the man was a moment ago. The wolf runs at the man himself.
        if (currentState == WerewolfState.Chase && preyFrame == Time.frameCount && (lastKnownPlayerPos - preyAt).sqrMagnitude < 0.04f &&
            (agent.pathEndPosition - corner).sqrMagnitude < 0.09f && (corner - preyAt).sqrMagnitude < 9f)
        {
            Vector3 to = preyAt - at;
            to.y = 0f;
            float far = to.magnitude;
            if (far > 0.05f && (!agent.Raycast(preyAt, out NavMeshHit stop) || stop.distance > far - 1f))
            {
                aim = to;
                near = far;
                return Mathf.Min(pace, Mathf.Max(0.05f, Vector3.Dot(preyGoes, to) / far) + Mathf.Sqrt(64f * Mathf.Max(0f, far - (seesFrame == Time.frameCount ? Room(preyAt.y - at.y) : 0.85f))));
            }
        }
        float want = pace, brake = Mathf.Lerp(5.5f, 14f, drive), look = Mathf.Clamp(0.7f + v * 0.35f, 0.9f, 3.6f);
        if (near > 7f)
            return want;
        // What comes behind the corner. While he brushes along an edge the path cannot be asked, then he goes by what he has seen before.
        bool last = (agent.pathEndPosition - corner).sqrMagnitude < 0.09f, same = (corner - onFor).sqrMagnitude < 0.01f;
        Vector3 on = Vector3.zero, then = Vector3.zero;
        if (!last && OnTheWay(near + 1f, out Vector3 next))
        {
            on = next - corner;
            on.y = 0f;
            if (OnTheWay(near + 2.6f, out next)) // and the corner behind the corner
                then = next - corner - on;
            then.y = 0f;
            onFor = corner;
            onSeen = on;
            thenSeen = then;
        }
        else if (!last && same)
        {
            on = onSeen;
            then = thenSeen;
        }
        else if (!last)
        {
            if (Metres(corner, agent.pathEndPosition, out _) < 500f) // The map can.
            {
                on = Along(1f) - corner;
                on.y = 0f;
                then = Along(2.6f) - corner - on;
                then.y = 0f;
            }
            onFor = corner;
            onSeen = on;
            thenSeen = then;
        }
        Vector3 way = near > 0.4f ? aim / near : v > 1f ? motion / v : transform.forward;
        if (on.sqrMagnitude > 0.04f)
        {
            if (near < 0.15f) // He stands on the corner. From here it goes on behind it.
                aim = on;
            float bend = Vector3.Angle(way, on);
            if ((corner - cornerSeen).sqrMagnitude > 0.0025f || Time.frameCount - cornerFrame > 8)
                Corner(corner, way, on.normalized);
            // The curve has to fit into the room behind the corner. If it does not, he brakes before it.
            float sharp = Mathf.Sin(Mathf.Clamp(bend, 1f, 90f) * Mathf.Deg2Rad), slow = Mathf.Min(pace * Slower(bend), Mathf.Sqrt(Grip * Mathf.Max(0.5f, cornerRoom) / sharp));
            want = Mathf.Min(want, Mathf.Sqrt(slow * slow + 2f * brake * Mathf.Max(0f, near - 0.4f)));
            if (then.sqrMagnitude > 0.1f) // Two small corners one after the other are one big one.
            {
                slow = pace * Slower(Mathf.Max(Vector3.Angle(on, then), Mathf.Abs(Vector3.SignedAngle(way, on, Vector3.up) + Vector3.SignedAngle(on, then, Vector3.up))));
                want = Mathf.Min(want, Mathf.Sqrt(slow * slow + 2f * brake * (near + 0.5f)));
            }
            if (near > 1f) // a little wide, so that he passes the trunk where the curve is tightest
                aim += cornerOut * Mathf.Min(cornerSide, v * v / Grip * (1f - Mathf.Cos(bend * 0.5f * Mathf.Deg2Rad)));
            if (near < look)
                for (float far = look - near; far > 0.25f; far *= 0.5f)
                {
                    if (!OnTheWay(near + far, out Vector3 p))
                        p = corner + on.normalized * far;
                    // The trunk itself may stand a little in the way. He brushes along it. So he turns early enough and loses no speed.
                    // But if he stands right before it, he has to go around it first.
                    if (agent.Raycast(p, out NavMeshHit edge) && (edge.distance < 0.6f - 0.3f * v || (edge.position - corner).sqrMagnitude > 2f || Beside(corner - at, p - at) > 0.45f))
                        continue;
                    aim = p - at;
                    aim.y = 0f;
                    near = look;
                    break;
                }
        }
        else if (last && (routes == null || routes.FinalLeg))
        {
            // Before somebody in a corner or on a rock he goes as near as his claws need it.
            Vector3 left = preyAt - agent.pathEndPosition;
            left.y = 0f;
            float stop = preyFrame == Time.frameCount && left.sqrMagnitude > 0.64f ? Mathf.Clamp(2.1f - left.magnitude, 0.1f, 0.6f) : 0.6f;
            want = Mathf.Min(want, currentState == WerewolfState.Chase ? Mathf.Sqrt(44f * Mathf.Max(0f, near - stop)) : Mathf.Sqrt(2f * brake * Mathf.Max(0f, near - 0.35f)));
        }
        return aim.sqrMagnitude < 0.0025f ? 0f : want;
    }

    // How far a point lies beside a line, seen from above.
    private static float Beside(Vector3 point, Vector3 line) =>
        Mathf.Abs(point.x * line.z - point.z * line.x) / Mathf.Max(0.01f, Mathf.Sqrt(line.x * line.x + line.z * line.z));

    // At an edge the agent looks no further than to its own paws, and sometimes it gives a point that is infinitely far.
    private bool OnTheWay(float metres, out Vector3 point)
    {
        bool cut = agent.SamplePathPosition(agent.areaMask, metres, out NavMeshHit hit);
        point = hit.position;
        return Mathf.Abs(point.x) + Mathf.Abs(point.z) < 1e5f && (!cut || (point - agent.pathEndPosition).sqrMagnitude < 0.1f);
    }

    // The part of his speed that he takes into a turn by so many degrees.
    private static float Slower(float degrees) =>
        degrees < 45f ? 1f :
        degrees < 75f ? Mathf.Lerp(1f, 0.85f, (degrees - 45f) / 30f) :
        degrees < 105f ? Mathf.Lerp(0.85f, 0.6f, (degrees - 75f) / 30f) : Mathf.Lerp(0.6f, 0.12f, (degrees - 105f) / 50f);

    private Vector3 preyAt, preyGoes;        // whom he chases, m/s
    private int preyFrame = -9;
    private Vector3 cornerSeen, cornerOut; // out: away from the trunk he runs around
    private Vector3 onFor, onSeen, thenSeen; // the way behind that corner, 1 m and 1.6 m more
    private Vector3 lineAt;                  // the end of the line that he runs along
    private float lineLeft, lineNext, lineBend, lineSpeed;
    private float cornerRoom, cornerSide;
    private int cornerFrame;

    // He looks along nine lines, from hard left to hard right, each as tight as the ground allows at this speed, the outermost on the brakes, and takes
    // the one that brings him to his goal first. So he knows early on which side of a trunk his weight carries him past.
    private void Foresee(Vector3 at, float v, float dt, ref Vector3 aim, ref float want)
    {
        lineLeft = v < 3.5f ? 0f : Mathf.Max(0f, lineLeft - dt);
        if (v < 3.5f)
            return;
        if (Time.time >= lineNext)
        {
            if (Vector3.Angle(motion, aim) > 25f || agent.Raycast(at + motion * 0.45f, out _))
            {
                Line(at, v);
                lineNext = Time.time + 0.08f;
                lineLeft = 0.16f;
            }
            else
                lineLeft = 0f;
        }
        Vector3 to = lineAt - at;
        to.y = 0f;
        if (lineLeft <= 0f || Vector3.Dot(to, motion) < 0.2f)
            return;
        aim = to;
        want = Mathf.Min(want, lineSpeed);
    }

    private void Line(Vector3 at, float v)
    {
        const float Step = 0.14f;
        Vector3 goal = agent.pathEndPosition;
        float best = float.MaxValue, was = lineLeft > 0f ? lineBend : 9f;
        for (int i = -4; i <= 4; i++)
        {
            bool brakes = Mathf.Abs(i) == 4;
            if (brakes && v < 5.5f)
                continue;
            float bend = i / 3f, seconds = 0f, blow = 0f, now = v;
            Vector3 p = at, dir = motion / v;
            for (int k = 0; k < 3; k++)
            {
                Quaternion half = Quaternion.AngleAxis(Mathf.Clamp(bend, -1f, 1f) * Grip / now * Mathf.Rad2Deg * Step * 0.5f, Vector3.up);
                dir = half * dir;
                bool stops = NavMesh.Raycast(p, p + dir * (now * Step), out NavMeshHit hit, agent.areaMask);
                if (stops)
                {
                    Vector3 off = hit.normal;
                    off.y = 0f;
                    off = Vector3.Dot(dir, off) > 0f ? -off.normalized : off.normalized;
                    blow = Mathf.Max(0.1f, -Vector3.Dot(dir, off));
                    seconds += hit.distance / now;
                    p = hit.position + off * 0.1f;
                    break;
                }
                p = hit.position;
                seconds += Step;
                dir = half * dir;
                if (brakes)
                    now = Mathf.Max(4f, now - 13f * Step);
            }
            float time = seconds + Metres(p, goal, out Vector3 then) / Mathf.Max(1f, pace) + 0.02f * Mathf.Abs(bend) + Mathf.Max(0f, pace - now) / 25f;
            float rest = Vector3.Angle(dir, then) * Mathf.Deg2Rad;
            time += blow > 0f
                ? 0.15f + 0.9f * blow                                      // He would have to brake there and to push off again.
                : now / Grip * (rest - Mathf.Sin(rest));                   // What is left of the turn, the wider the faster he is.
            if (Mathf.Abs(bend - was) < 0.1f)
                time -= 0.05f;
            if (time >= best)
                continue;
            best = time;
            lineAt = p;
            lineBend = bend;
            lineSpeed = brakes ? 4.5f : blow > 0f ? Mathf.Lerp(99f, 4.5f, blow * 2f) : 99f;
        }
    }

    private static NavMeshPath probe;
    private static readonly Vector3[] probed = new Vector3[48];
    private static int corners;

    // The point of the way that Metres() has just measured, so many metres on.
    private static Vector3 Along(float metres)
    {
        for (int i = 1; i < corners; i++)
        {
            float part = Vector3.Distance(probed[i - 1], probed[i]);
            if (metres <= part)
                return Vector3.Lerp(probed[i - 1], probed[i], metres / Mathf.Max(0.001f, part));
            metres -= part;
        }
        return probed[Mathf.Max(0, corners - 1)];
    }

    // The way from there to the goal.
    private float Metres(Vector3 from, Vector3 goal, out Vector3 first)
    {
        first = Vector3.zero;
        probe ??= new NavMeshPath();
        if (!NavMesh.CalculatePath(from, goal, agent.areaMask, probe) || probe.status == NavMeshPathStatus.PathInvalid)
            return 900f;
        int n = corners = probe.GetCornersNonAlloc(probed);
        if (n > 1)
            first = new Vector3(probed[1].x - probed[0].x, 0f, probed[1].z - probed[0].z);
        float all = probe.status == NavMeshPathStatus.PathComplete ? 0f : 40f;
        for (int i = 1; i < n; i++)
            all += Vector3.Distance(probed[i - 1], probed[i]);
        return all;
    }

    // How much room there is behind a corner, if he comes to it like this, and beside it.
    private void Corner(Vector3 corner, Vector3 way, Vector3 on)
    {
        cornerSeen = corner;
        cornerFrame = Time.frameCount;
        cornerRoom = 6f;
        cornerSide = 0f;
        cornerOut = way - on;
        if (cornerOut.sqrMagnitude < 0.01f)
            return;
        cornerOut.Normalize();
        Vector3 beside = corner + cornerOut * 0.25f;
        cornerSide = NavMesh.Raycast(beside, corner + cornerOut * 1.8f, out NavMeshHit hit, agent.areaMask) ? Mathf.Max(0f, hit.distance - 0.1f) : 1.4f;
        if (NavMesh.Raycast(beside, beside + way * 6f, out hit, agent.areaMask))
            cornerRoom = hit.distance;
    }

    // Where he may not go he does not run into the edge. He bends along it, and that costs him little speed.
    private void Brush(Vector3 at, Vector3 aim, float dt)
    {
        float v = motion.magnitude;
        if (v < 0.3f || !agent.Raycast(at + motion * (0.25f + 0.35f / v), out NavMeshHit hit))
            return;
        Vector3 off = hit.normal;
        off.y = 0f;
        if (off.sqrMagnitude < 0.01f)
            return;
        off = Vector3.Dot(motion, off) > 0f ? -off.normalized : off.normalized;
        float closes = -Vector3.Dot(motion, off), far = Vector3.Dot(at - hit.position, off), may = Mathf.Sqrt(44f * Mathf.Max(0f, far - 0.04f));
        if (closes <= may)
            return;
        motion += off * (closes - may);
        // Around the trunk on the side where his way goes on, not where he happens to slide.
        Vector3 along = new Vector3(off.z, 0f, -off.x);
        motion += along * (Mathf.Sign(Vector3.Dot(aim, along)) * Grip * dt);
        float left = motion.magnitude;
        if (left > 0.3f && left < v)
            motion *= Mathf.Lerp(left, v, 0.75f * Mathf.Clamp01(left / v * 1.4f - 0.4f)) / left;
    }

    // His weight carries him no further than to the breast of a man, and not into another wolf.
    private void Spare(Vector3 at)
    {
        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth p = PlayerHealth.AllPlayers[i];
            if (p == null || p.IsDead)
                continue;
            bool prey = preyFrame == Time.frameCount && p == targetPlayerHealth;
            Vector3 to = p.transform.position - at, goes = prey ? preyGoes : Vector3.zero;
            Clear(to, currentState == WerewolfState.Alert ? 1.2f : 0.85f, 22f, goes, 999f);
            if ((prey && seesFrame == Time.frameCount) || Time.time - struck < 1.2f)
                Clear(to, Room(to.y), 32f, goes, 70f * Time.deltaTime);
        }
        for (int i = 0; i < All.Count; i++)
        {
            WerewolfAI w = All[i];
            if (w != null && w != this && w.IsActiveInWorld)
                Clear(w.transform.position - at, 1.3f, 10f, Vector3.zero, 999f);
        }
    }

    // most: so much of his speed it may take in this frame
    private void Clear(Vector3 to, float room, float brake, Vector3 goes, float most)
    {
        to.y = 0f;
        float far = to.magnitude;
        if (far > 6f || far < 0.01f)
            return;
        to /= far;
        float closes = Vector3.Dot(motion, to), may = Mathf.Max(0f, Vector3.Dot(goes, to)) + Mathf.Sqrt(2f * brake * Mathf.Max(0f, far - room));
        if (closes > may)
            motion -= to * Mathf.Min(closes - may, most);
    }

    // Shot in full run he does not stop where the ball has met him.
    private void Tumble()
    {
        if (motion.sqrMagnitude < 0.01f || (agent != null && agent.enabled))
            return;
        Vector3 at = transform.position;
        if ((at - steeredFrom).sqrMagnitude > 1e-6f) // The step of this frame was made before he fell.
        {
            steeredFrom = at;
            return;
        }
        motion = Vector3.MoveTowards(motion, Vector3.zero, 11f * Time.deltaTime);
        Vector3 next = at + motion * Time.deltaTime;
        if (NavMesh.Raycast(at, next, out _, NavMesh.AllAreas) || !NavMesh.SamplePosition(next, out NavMeshHit hit, 0.8f, NavMesh.AllAreas))
            motion = Vector3.zero;
        else
        {
            next = hit.position;
            next.y = WolfMotion.Under(next, out float ground) ? Mathf.Lerp(at.y, ground, 0.3f) : next.y - MeshLift;
            transform.position = steeredFrom = next;
        }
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
             (currentState == WerewolfState.Chase && attackWindup <= 0f && (cornered <= 0f || cornered > 4f)) ||
             (routes != null && currentState == WerewolfState.Search) ||
             currentState == WerewolfState.GoingHome ||
             currentState == WerewolfState.Breaking ||
             currentState == WerewolfState.Lured ||
             currentState == WerewolfState.Prowling ||
             (currentState == WerewolfState.Fetching && !routes.Blocked) ||
             currentState == WerewolfState.Carrying ||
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
            else if (currentState == WerewolfState.Prowling)
            {
                arrivedAtDestination = true; // Nearer he does not get.
                agent.isStopped = true;
            }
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
        if (Halted)
            return false;

        float closestDist = float.MaxValue;

        for (int i = 0; i < PlayerHealth.AllPlayers.Count; i++)
        {
            PlayerHealth candidate = PlayerHealth.AllPlayers[i];
            if (candidate == null || candidate.IsDead)
                continue;

            if (thief && !resting && !mortal && !InHisWay(candidate.transform.position))
                continue;
            // The yard has its peace until an act has opened it, and then only for the one that has torn its gate, not for the one that was driven off.
            if (den != null && !resting && !mortal && (den.Barred(candidate.transform.position) || den.KeepsOut(this, candidate.transform.position) || den.Spares(candidate)))
                continue;

            Transform playerTr = candidate.transform;
            float dist = Vector3.Distance(transform.position, playerTr.position);
            if (dist >= closestDist)
                continue;

            DebtHunt.World.Perk perk = den != null ? den.PerkOf(candidate) : DebtHunt.World.Perk.None;
            float touch = (den != null && Ducks(candidate) ? DuckReach : closeDetectionRadius) * (perk == DebtHunt.World.Perk.WolfFur ? 0.5f : 1f);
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
            worldPos = Roomy(worldPos);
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
        // On his way he is silent. A growl always means somebody.
        if (currentState == WerewolfState.Chase)
        {
            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                growlTimer = Random.Range(2.5f, 4.5f);
                BroadcastSound(SoundGrowl, 0.65f);
            }
        }

        float speed = motion.magnitude;
        if (speed > 0.6f)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                footstepTimer = speed >= 7f ? 0.267f * 8.3f / speed : 0.367f * 4.6f / Mathf.Max(speed, 3f);
                BroadcastSound(SoundStep, speed >= 7f ? 0.45f : currentState != WerewolfState.Stalking ? 0.26f : speed > 3f ? 0.18f : 0.07f);
            }
        }
    }

    private void BroadcastSound(int soundType, float volume)
    {
        // Some nights it makes no sound. A blow it still feels.
        if (den != null && soundType != SoundStun && DebtHunt.World.CampaignState.Silent)
            return;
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
