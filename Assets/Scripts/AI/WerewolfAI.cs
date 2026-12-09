using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

public enum WerewolfState
{
    Inactive,
    Patrol,
    Investigate,
    Chase,
    RetreatAfterHit,
    Stunned
}

[RequireComponent(typeof(NavMeshAgent))]
public class WerewolfAI : MonoBehaviour
{
    public static WerewolfAI ActiveInstance { get; private set; }

    [Header("References (Auto-resolved if empty)")]
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private BaseGenerator baseGenerator;
    [SerializeField] private PlayerHealth targetPlayerHealth;
    [SerializeField] private PlayerFlashlight targetFlashlight;
    [SerializeField] private PlayerController targetPlayerController;
    [SerializeField] private GameObject visualRoot;

    [Header("Lair & Patrol Points")]
    [SerializeField] private Vector3 lairPosition = new Vector3(-142f, 0f, 142f);
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private Transform[] basePerimeterPoints;
    [SerializeField] private float patrolArriveDistance = 2.2f;
    [SerializeField] private float patrolPauseDuration = 2.0f;
    [SerializeField] [Range(0f, 1f)] private float generatorPatrolLureChance = 0.55f;

    [Header("Movement Speeds")]
    [SerializeField] private float patrolSpeed = 4.2f;
    [SerializeField] private float investigateSpeed = 5.4f;
    [SerializeField] private float chaseSpeed = 8.3f;
    [SerializeField] private float retreatSpeed = 8.0f;

    [Header("Detection & Chase")]
    [SerializeField] private float closeDetectionRadius = 3.5f;
    [SerializeField] private float flashlightDirectNoticeRadius = 26f;
    [SerializeField] private float flashlightBeamSpotNoticeRadius = 12f;
    [SerializeField] private float chaseMaintainSightRange = 18f;
    [SerializeField] private float loseTargetDuration = 4.5f;
    [SerializeField] private float investigateWaitDuration = 3.5f;
    [SerializeField] private LayerMask visionObstructionMask = ~0;

    [Header("Combat & 2-Heart Rule")]
    [SerializeField] private float attackRange = 2.3f;
    [SerializeField] private float minRetreatDuration = 10f;
    [SerializeField] private float maxRetreatDuration = 12f;
    [SerializeField] private float retreatDistance = 28f;

    [Header("Stun & Electric Fence Repel")]
    [SerializeField] private float repelStunDuration = 4f;
    [SerializeField] private float fenceExposedDuration = 6f;

    [Header("Stage 5 — Final Hunt Health & Exposure")]
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private float currentHealth = 100f;

    [Header("Audio (Optional — synthesized if empty)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip growlClip;
    [SerializeField] private AudioClip footstepClip;
    [SerializeField] private AudioClip roarClip;
    [SerializeField] private AudioClip stunClip;

    private NavMeshAgent agent;
    private Collider rootCollider;

    private WerewolfState currentState = WerewolfState.Inactive;
    private int lastPatrolIndex = -1;
    private float stateTimer;
    private float loseTargetTimer;
    private Vector3 investigateTarget;
    private Vector3 lastKnownPlayerPos;
    private bool arrivedAtDestination;
    private float exposedTimer;
    private bool isDead;

    public event Action<float, float> OnHealthChanged;
    public event Action OnWerewolfKilled;

    private float growlTimer;
    private float footstepTimer;
    private AudioClip synthGrowl;
    private AudioClip synthStep;
    private AudioClip synthRoar;
    private AudioClip synthStun;

    public WerewolfState CurrentState => currentState;
    public bool IsActiveInWorld => !isDead && currentState != WerewolfState.Inactive;
    public bool IsDead => isDead;
    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
    public bool IsExposed => !isDead && (exposedTimer > 0f || currentState == WerewolfState.Stunned);

    private void Awake()
    {
        if (ActiveInstance == null)
            ActiveInstance = this;

        agent = GetComponent<NavMeshAgent>();
        rootCollider = GetComponent<Collider>();

        if (visualRoot == null)
        {
            Transform visualChild = transform.Find("VisualRoot");
            if (visualChild != null)
                visualRoot = visualChild.gameObject;
        }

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

    private void OnDestroy()
    {
        if (ActiveInstance == this)
            ActiveInstance = null;
    }

    private void Start()
    {
        ResolveReferences();

        maxHealth = Mathf.Max(1f, maxHealth);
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
        if (isDead || currentState == WerewolfState.Inactive)
            return;

        if (exposedTimer > 0f)
            exposedTimer = Mathf.Max(0f, exposedTimer - Time.deltaTime);

        ResolvePlayerReferencesIfMissing();
        UpdateAmbientAudio();

        switch (currentState)
        {
            case WerewolfState.Patrol:
                UpdatePatrol();
                break;
            case WerewolfState.Investigate:
                UpdateInvestigate();
                break;
            case WerewolfState.Chase:
                UpdateChase();
                break;
            case WerewolfState.RetreatAfterHit:
                UpdateRetreatAfterHit();
                break;
            case WerewolfState.Stunned:
                UpdateStunned();
                break;
        }
    }

    #region Public API & Events

    /// <summary>
    /// Called by BaseGenerator when power turns ON while the Werewolf is inside the base perimeter.
    /// Pushes the Werewolf outside the fence and stuns it for 4 seconds.
    /// </summary>
    public void RepelFromBase(Vector3 outsidePosition)
    {
        if (isDead || currentState == WerewolfState.Inactive)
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

        currentState = WerewolfState.Stunned;
        stateTimer = repelStunDuration;
        exposedTimer = Mathf.Max(exposedTimer, fenceExposedDuration);
        loseTargetTimer = 0f;

        PlayOneShot(stunClip != null ? stunClip : synthStun, 0.9f);
        Debug.LogWarning(
            $"[WerewolfAI] Електропаркан відкинув Вовкулаку за базу ({safeOutside})! " +
            $"Оглушення {repelStunDuration:F1} с, вразливість {fenceExposedDuration:F1} с!",
            this);
    }

    public void ApplyFlareBlind(float stunSeconds, float exposedSeconds)
    {
        if (isDead || currentState == WerewolfState.Inactive)
            return;

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        currentState = WerewolfState.Stunned;
        stateTimer = Mathf.Max(stateTimer, stunSeconds);
        exposedTimer = Mathf.Max(exposedTimer, exposedSeconds);
        loseTargetTimer = 0f;

        PlayOneShot(stunClip != null ? stunClip : synthStun, 0.95f);
        Debug.LogWarning(
            $"[WerewolfAI] ОСЛІПЛЕНИЙ СИГНАЛЬНИМ ФАЄРОМ! Оглушення {stunSeconds:F1} с, вразливий до критичної шкоди ({exposedSeconds:F1} с)!",
            this);
    }

    public float TakeWeaponDamage(float normalDamage, float exposedCriticalDamage, Vector3 hitPoint)
    {
        if (isDead || currentState == WerewolfState.Inactive)
            return 0f;

        bool isCritical = IsExposed;
        float damage = isCritical ? exposedCriticalDamage : normalDamage;
        currentHealth = Mathf.Max(0f, currentHealth - damage);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);

        if (isCritical)
        {
            PlayOneShot(stunClip != null ? stunClip : synthStun, 0.85f);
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
            KillWerewolf();
            return damage;
        }

        // Aggro toward attacker if not currently stunned or retreating
        if (currentState != WerewolfState.Stunned && currentState != WerewolfState.RetreatAfterHit)
        {
            if (targetPlayerHealth != null && !targetPlayerHealth.IsDead)
                EnterChase(targetPlayerHealth.transform.position, "постріл мисливської зброї");
            else
                EnterInvestigate(hitPoint, "постріл");
        }

        return damage;
    }

    public void ActivateForFinalHunt()
    {
        if (isDead)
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

        if (agent != null && agent.enabled)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.enabled = false;
        }

        if (rootCollider != null)
            rootCollider.enabled = false;

        if (visualRoot != null)
        {
            visualRoot.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            visualRoot.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        PlayOneShot(roarClip != null ? roarClip : synthRoar, 1.0f);
        Debug.LogWarning("[WerewolfAI] ВОВКУЛАКУ ЗНИЩЕНО!", this);

        OnHealthChanged?.Invoke(0f, maxHealth);
        OnWerewolfKilled?.Invoke();
    }

    private void HandleDayStarted(int dayNumber)
    {
        if (!isDead)
            EnterInactive();
    }

    private void HandleNightStarted(int dayNumber)
    {
        if (!isDead)
            ActivateForNight();
    }

    private void HandleNoiseEmitted(Vector3 noisePos, float radius, string sourceTag)
    {
        if (currentState == WerewolfState.Inactive ||
            currentState == WerewolfState.Stunned ||
            currentState == WerewolfState.RetreatAfterHit)
            return;

        // Ignore own noises or non-player ambient noises if needed
        float distToNoise = Vector3.Distance(transform.position, noisePos);
        if (distToNoise > radius)
            return;

        // During active Chase, only refresh last known position if the noise came from player
        if (currentState == WerewolfState.Chase)
        {
            if (sourceTag != "GeneratorHum" && sourceTag != "ElectricFenceRepel")
                lastKnownPlayerPos = noisePos;
            return;
        }

        if (sourceTag == "GeneratorHum")
        {
            // Generator hum lures the werewolf to prowl along the OUTSIDE of the base fence
            if (currentState == WerewolfState.Patrol)
            {
                Vector3 perimeterPos = PickBasePerimeterPosition();
                EnterInvestigate(perimeterPos, "гул генератора");
            }
            return;
        }

        EnterInvestigate(noisePos, $"{sourceTag} ({radius:F0} м)");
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

        Debug.Log("[WerewolfAI] День настав — Вовкулака сховався у лігві на краю карти (Inactive).", this);
    }

    private void ActivateForNight()
    {
        Vector3 spawnPos = SampleNavMeshPoint(lairPosition, 18f, lairPosition);
        transform.position = spawnPos;

        if (visualRoot != null)
            visualRoot.SetActive(true);

        if (rootCollider != null)
            rootCollider.enabled = true;

        if (agent != null)
        {
            agent.enabled = true;
            agent.Warp(spawnPos);
            agent.isStopped = false;
        }

        growlTimer = Random.Range(2f, 5f);
        PlayOneShot(roarClip != null ? roarClip : synthRoar, 0.7f);

        Debug.LogWarning($"[WerewolfAI] Ніч настала — Вовкулака вийшов на полювання з лігва ({spawnPos})!", this);
        EnterPatrol();
    }

    private void EnterPatrol()
    {
        currentState = WerewolfState.Patrol;
        arrivedAtDestination = false;
        stateTimer = 0f;
        loseTargetTimer = 0f;

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = patrolSpeed;
            SetDestinationSafe(PickNextPatrolPosition());
        }
    }

    private void EnterInvestigate(Vector3 worldPos, string reason)
    {
        Vector3 target = SampleNavMeshPoint(worldPos, 8f, worldPos);
        investigateTarget = target;
        currentState = WerewolfState.Investigate;
        arrivedAtDestination = false;
        stateTimer = investigateWaitDuration;

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = investigateSpeed;
            SetDestinationSafe(investigateTarget);
        }

        Debug.Log($"[WerewolfAI] Investigate ({reason}) → прямую до {investigateTarget}.", this);
    }

    private void EnterChase(Vector3 playerPos, string reason)
    {
        if (currentState != WerewolfState.Chase)
        {
            PlayOneShot(roarClip != null ? roarClip : synthRoar, 0.95f);
            Debug.LogWarning($"[WerewolfAI] ПОГОНЯ! Виявлено гравця ({reason})!", this);
        }

        currentState = WerewolfState.Chase;
        lastKnownPlayerPos = playerPos;
        loseTargetTimer = 0f;

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = chaseSpeed;
            SetDestinationSafe(lastKnownPlayerPos);
        }
    }

    private void EnterRetreatAfterHit(Vector3 playerPos)
    {
        currentState = WerewolfState.RetreatAfterHit;
        stateTimer = Random.Range(minRetreatDuration, maxRetreatDuration);
        loseTargetTimer = 0f;

        Vector3 awayDir = transform.position - playerPos;
        awayDir.y = 0f;
        if (awayDir.sqrMagnitude < 0.01f)
            awayDir = -transform.forward;
        awayDir.Normalize();

        // Add slight side angle so it ducks into the forest shadows
        Quaternion sideOffset = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f);
        Vector3 rawRetreatPoint = transform.position + (sideOffset * awayDir) * retreatDistance;
        rawRetreatPoint.x = Mathf.Clamp(rawRetreatPoint.x, -150f, 150f);
        rawRetreatPoint.z = Mathf.Clamp(rawRetreatPoint.z, -150f, 150f);

        Vector3 safeRetreat = SampleNavMeshPoint(rawRetreatPoint, 14f, PickNextPatrolPosition());

        if (agent != null && agent.enabled)
        {
            agent.isStopped = false;
            agent.speed = retreatSpeed;
            SetDestinationSafe(safeRetreat);
        }

        Debug.Log($"[WerewolfAI] Правило 2 сердець: гравець вижив — відступаю в тінь на {stateTimer:F1} с!", this);
    }

    #endregion

    #region State Updates

    private void UpdatePatrol()
    {
        if (TryDetectPlayer(out string detectReason))
        {
            EnterChase(targetPlayerHealth.transform.position, detectReason);
            return;
        }

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination && agent.remainingDistance <= patrolArriveDistance)
        {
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
        if (TryDetectPlayer(out string detectReason))
        {
            EnterChase(targetPlayerHealth.transform.position, detectReason);
            return;
        }

        if (agent == null || !agent.enabled || agent.pathPending)
            return;

        if (!arrivedAtDestination && agent.remainingDistance <= patrolArriveDistance)
        {
            arrivedAtDestination = true;
            stateTimer = investigateWaitDuration;
        }

        if (arrivedAtDestination)
        {
            // Look around suspiciously while investigating
            transform.Rotate(Vector3.up, 42f * Time.deltaTime);
            stateTimer -= Time.deltaTime;

            if (stateTimer <= 0f)
                EnterPatrol();
        }
    }

    private void UpdateChase()
    {
        if (targetPlayerHealth == null || targetPlayerHealth.IsDead)
        {
            EnterPatrol();
            return;
        }

        Transform playerTr = targetPlayerHealth.transform;
        Vector3 playerPos = playerTr.position;
        float distToPlayer = Vector3.Distance(transform.position, playerPos);

        // Attack check
        if (distToPlayer <= attackRange && !targetPlayerHealth.IsInvulnerable)
        {
            PerformAttack();
            return;
        }

        bool hasDirectLOS = HasLineOfSightToPlayer(playerTr);
        bool flashlightOn = targetFlashlight != null && targetFlashlight.IsOn;
        bool isCrouching = targetPlayerController != null && targetPlayerController.IsCrouching;

        bool clearlyTracked =
            (distToPlayer <= closeDetectionRadius && hasDirectLOS) ||
            (flashlightOn && IsFlashlightDetectable(playerTr)) ||
            (hasDirectLOS && !isCrouching && distToPlayer <= chaseMaintainSightRange);

        if (clearlyTracked)
        {
            lastKnownPlayerPos = playerPos;
            loseTargetTimer = 0f;
            SetDestinationSafe(playerPos);
        }
        else
        {
            // Player turned off flashlight, crouched, and/or broke direct LOS
            float loseRate = (!flashlightOn && isCrouching && !hasDirectLOS) ? 1.15f : 1.0f;
            loseTargetTimer += Time.deltaTime * loseRate;

            SetDestinationSafe(lastKnownPlayerPos);

            if (loseTargetTimer >= loseTargetDuration)
            {
                Debug.Log("[WerewolfAI] Втратив гравця у темряві — переходжу в Investigate до останньої позиції.", this);
                EnterInvestigate(lastKnownPlayerPos, "втрачена ціль");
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

        // Subtle electrical jitter feedback while stunned
        if (visualRoot != null)
            visualRoot.transform.localPosition = new Vector3(Random.Range(-0.04f, 0.04f), 0f, Random.Range(-0.04f, 0.04f));

        if (stateTimer <= 0f)
        {
            if (visualRoot != null)
                visualRoot.transform.localPosition = Vector3.zero;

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

        PlayOneShot(roarClip != null ? roarClip : synthRoar, 1.0f);
        targetPlayerHealth.TakeDamage(1);

        if (!targetPlayerHealth.IsDead)
        {
            // 2-Heart Rule: player survived with 1 heart left -> retreat into the shadows for 10-12s
            EnterRetreatAfterHit(targetPlayerHealth.transform.position);
        }
        else
        {
            EnterPatrol();
        }
    }

    #endregion

    #region Sensors (Flashlight & Proximity)

    private bool TryDetectPlayer(out string reason)
    {
        reason = null;

        if (targetPlayerHealth == null || targetPlayerHealth.IsDead)
            return false;

        Transform playerTr = targetPlayerHealth.transform;
        float dist = Vector3.Distance(transform.position, playerTr.position);

        // 1. Close proximity detection (< 3.5m) with clear line of sight
        if (dist < closeDetectionRadius && HasLineOfSightToPlayer(playerTr))
        {
            reason = $"близька дистанція ({dist:F1} м)";
            return true;
        }

        // 2. Flashlight cone / nearby beam detection
        if (targetFlashlight != null && targetFlashlight.IsOn && IsFlashlightDetectable(playerTr))
        {
            reason = "світло ліхтарика";
            return true;
        }

        return false;
    }

    private bool IsFlashlightDetectable(Transform playerTr)
    {
        if (targetFlashlight == null || !targetFlashlight.IsOn)
            return false;

        Vector3 origin = targetFlashlight.LightOrigin;
        Vector3 werewolfChest = transform.position + Vector3.up * 1.4f;

        // A) Werewolf is directly inside the flashlight cone without obstruction
        if (targetFlashlight.IsPointInLightCone(werewolfChest))
        {
            if (IsRayUnobstructed(origin, werewolfChest, playerTr))
                return true;
        }

        // B) Flashlight is shining onto a nearby surface in the dark (spot visible to monster)
        Vector3 beamEnd = origin + targetFlashlight.LightDirection * targetFlashlight.LightRange;
        if (Physics.Raycast(origin, targetFlashlight.LightDirection, out RaycastHit beamHit, targetFlashlight.LightRange, visionObstructionMask, QueryTriggerInteraction.Ignore))
            beamEnd = beamHit.point;

        float distToBeamSpot = Vector3.Distance(transform.position, beamEnd);
        if (distToBeamSpot <= flashlightBeamSpotNoticeRadius && HasLineOfSightToPlayer(playerTr))
            return true;

        // C) Bright flashlight source visible directly within notice radius
        float distToOrigin = Vector3.Distance(transform.position, origin);
        if (distToOrigin <= flashlightDirectNoticeRadius && HasLineOfSightToPlayer(playerTr))
            return true;

        return false;
    }

    private bool HasLineOfSightToPlayer(Transform playerTr)
    {
        Vector3 eyePos = transform.position + Vector3.up * 2.0f;
        Vector3 targetPos = playerTr.position + Vector3.up * 1.1f;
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

            // Ignore self and the player being tested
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
        // If BaseGenerator is running, its hum periodically lures the Werewolf to prowl along the outer electric fence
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
                Vector3 jitter = new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                return SampleNavMeshPoint(pt.position + jitter, 10f, pt.position);
            }
        }

        // Fallback random forest point outside base
        Vector2 randomDir = Random.insideUnitCircle.normalized;
        float randomDist = Random.Range(28f, 115f);
        Vector3 fallback = new Vector3(randomDir.x * randomDist, 0f, randomDir.y * randomDist);
        return SampleNavMeshPoint(fallback, 15f, transform.position);
    }

    private Vector3 PickBasePerimeterPosition()
    {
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

    private void SetDestinationSafe(Vector3 worldPos)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            return;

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

        ResolvePlayerReferencesIfMissing();
    }

    private void ResolvePlayerReferencesIfMissing()
    {
        if (targetPlayerHealth == null)
            targetPlayerHealth = PlayerHealth.LocalPlayer != null ? PlayerHealth.LocalPlayer : FindFirstObjectByType<PlayerHealth>();

        if (targetFlashlight == null)
            targetFlashlight = PlayerFlashlight.LocalFlashlight != null ? PlayerFlashlight.LocalFlashlight : FindFirstObjectByType<PlayerFlashlight>();

        if (targetPlayerController == null && targetPlayerHealth != null)
            targetPlayerController = targetPlayerHealth.GetComponent<PlayerController>();
    }

    #endregion

    #region Procedural Eerie Audio

    private void EnsureAudio()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 4f;
        audioSource.maxDistance = 36f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;

        if (growlClip == null) synthGrowl = CreateGrowlClip(0.85f, 75f, 110f);
        if (footstepClip == null) synthStep = CreateStepClip();
        if (roarClip == null) synthRoar = CreateGrowlClip(0.65f, 130f, 240f);
        if (stunClip == null) synthStun = CreateStunClip();
    }

    private void UpdateAmbientAudio()
    {
        if (audioSource == null)
            return;

        // Periodic eerie growling while prowling / investigating / chasing
        if (currentState == WerewolfState.Patrol || currentState == WerewolfState.Investigate || currentState == WerewolfState.Chase)
        {
            growlTimer -= Time.deltaTime;
            if (growlTimer <= 0f)
            {
                growlTimer = currentState == WerewolfState.Chase ? Random.Range(2.5f, 4.5f) : Random.Range(6f, 11f);
                PlayOneShot(growlClip != null ? growlClip : synthGrowl, currentState == WerewolfState.Chase ? 0.65f : 0.38f);
            }
        }

        // Heavy footsteps while moving
        if (agent != null && agent.enabled && agent.velocity.magnitude > 0.6f)
        {
            footstepTimer -= Time.deltaTime;
            if (footstepTimer <= 0f)
            {
                footstepTimer = agent.speed >= 7f ? 0.28f : 0.52f;
                PlayOneShot(footstepClip != null ? footstepClip : synthStep, agent.speed >= 7f ? 0.45f : 0.26f);
            }
        }
    }

    private void PlayOneShot(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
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
        const int samples = 2400; // ~110ms low thud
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
        const int samples = 9000; // ~0.4s electric zap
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
