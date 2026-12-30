using System.Collections;
using DebtHunt.World;
using Mirror;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float runSpeed = 7f;
    [SerializeField] private float crouchSpeed = 2.0f;
#pragma warning disable 0414 // Values of the prototype. A built game reads the prefab in this order, so they go with the next change of the prefab.
    [SerializeField] private float jumpForce = 7f;
#pragma warning restore 0414
    [SerializeField] private float gravity = 20f;

    [Header("Crouch / Stealth")]
    [SerializeField] private float crouchCameraOffsetY = -0.45f;
    [SerializeField] private float crouchTransitionSpeed = 10f;

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float sprintStaminaDrainPerSecond = 22f;
    [SerializeField] private float staminaRegenPerSecond = 16f;
    [SerializeField] private float staminaRegenDelay = 0.75f;
    [SerializeField] private float exhaustedLockDuration = 1.6f;

    [Header("Noise Radii (meters)")]
    [SerializeField] private float crouchNoiseRadius = 1.0f;
    [SerializeField] private float walkNoiseRadius = 6.0f;
    [SerializeField] private float sprintNoiseRadius = 14.0f;
    [SerializeField] private float jumpLandNoiseRadius = 10.0f;
#pragma warning disable 0414
    [SerializeField] private float crouchStepInterval = 0.72f;
    [SerializeField] private float walkStepInterval = 0.48f;
    [SerializeField] private float sprintStepInterval = 0.30f;
#pragma warning restore 0414

    [Header("Mouse")]
    [SerializeField] private float mouseSensitivity = 2f;

    [SyncVar]
    private bool syncedIsCrouching;

    [SyncVar]
    private bool syncedCarrying;

    private CharacterController characterController;
    private Camera playerCamera;
    private PlayerCamera playerCameraController;
    private AudioSource footstepAudioSource;
    private Vector3 standingCameraLocalPos;
    private bool hasCachedCameraPos;

    // How a body moves: speed is gained and lost, it is never switched on. Metres per second, and per second of time.
    private const float Gain = 28f, RunUp = 9f, Brake = 22f, Air = 6f, Pull = 4.5f;
    private const float Sideways = 0.92f, Backwards = 0.76f;
    private const float JumpSpeed = 5.9f, TiredJump = 4.3f, JumpCost = 9f, VaultCost = 7f;
    private const float Stand = 1.8f, Ducked = 1.2f;
    private const float HardLanding = 10.5f, Hurts = 15f;

    private Vector3 velocity; // Only y: the fall.
    private Vector3 planar;   // Where the legs carry him.
    private Vector3 walked;   // What became of it: a wall in the way and he stands.
    private Vector3 slope = Vector3.up;
    private float sinceGround, sinceJump = 9f, jumpAsked = 9f, stagger;
    private float stride;     // Steps so far. What is behind the point is the way through the present one.
    private bool vaulting;
    private bool isGrounded;
    private bool wasGrounded = true;
    private float environmentSpeedMultiplier = 1f;
    private float adrenalineSpeedMultiplier = 1f;
    private float adrenalineTimer = 0f;

    private float currentStamina = 100f;
    private float staminaRegenDelayTimer;
    private float exhaustedTimer;
    private bool spent; // Out of breath. The next run needs a quarter of it.
    private float tiredBreathCooldown;

    private bool movementEnabled = true;
    private bool isCrouching;
    private bool isSprinting;
    private float currentCrouchOffsetY;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public bool IsMoving => movementEnabled && new Vector2(walked.x, walked.z).magnitude > 0.1f;
    public bool IsGrounded => isGrounded;
    public bool IsCrouching => IsNetworkActive ? syncedIsCrouching : isCrouching;
    public bool IsSprinting => isSprinting;
    public bool IsMovementEnabled => movementEnabled;

    // Settings and the campaign: mouse, a heavy load, quiet boots.
    internal static float LookScale = 1f;
    internal static float LookSlow = 1f; // Through binoculars the hand has to be calm.
    internal bool Burdened;
    internal bool Pulling; // The shafts of the cart in both hands.
    private bool carrying;
    /// <summary>A heavy thing in both arms. True on every machine; what it is stands in NetworkPlayerSetup.Shown, as for everything he holds.</summary>
    internal bool Carrying => IsNetworkActive && !isServer && !isLocalPlayer ? syncedCarrying : carrying;
    internal void SetCarrying(bool now)
    {
        carrying = now;
        if (isServer) syncedCarrying = now;
    }
    internal PlayerCamera Eyes => playerCameraController;
    /// <summary>He wants to go somewhere, or is already on his way.</summary>
    internal bool Steers => new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).sqrMagnitude >= 0.04f || vaulting;
    internal bool Stands => isGrounded;
    internal bool Held; // A trap has his boot. He falls, looks around and goes nowhere.
    internal float NoiseScale = 1f;
    public bool IsAdrenalineActive => adrenalineTimer > 0f;
    public float SpeedMultiplier => environmentSpeedMultiplier * adrenalineSpeedMultiplier;
    public float CurrentHorizontalSpeed => new Vector2(walked.x, walked.z).magnitude;
    public float MaxStamina => maxStamina;
    public float CurrentStamina => currentStamina;
    public float StaminaNormalized => maxStamina > 0.01f ? Mathf.Clamp01(currentStamina / maxStamina) : 1f;
    public bool IsExhausted => exhaustedTimer > 0f;
    public float CurrentCrouchOffsetY => currentCrouchOffsetY;
    internal float Stride => stride;
    internal float RunSpeed => runSpeed;
    internal float WalkSpeed => walkSpeed;
    internal bool IsVaulting => vaulting;
    /// <summary>Speed across the view, for the lean of the head.</summary>
    internal float Sidestep => Vector3.Dot(planar, transform.right);

    public float CurrentContinuousNoiseRadius
    {
        get
        {
            if (!movementEnabled || !IsMoving || !isGrounded)
                return 0f;

            if (isCrouching)
                return crouchNoiseRadius * NoiseScale;

            return (isSprinting ? sprintNoiseRadius : walkNoiseRadius) * NoiseScale;
        }
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        playerCamera = GetComponentInChildren<Camera>(true);
        playerCameraController = GetComponentInChildren<PlayerCamera>(true);
        if (playerCamera != null)
        {
            standingCameraLocalPos = playerCamera.transform.localPosition;
            hasCachedCameraPos = true;
        }

        maxStamina = CampaignRules.Stamina;
        sprintStaminaDrainPerSecond = CampaignRules.StaminaDrain;
        staminaRegenPerSecond = CampaignRules.StaminaGain;
        staminaRegenDelay = CampaignRules.StaminaPause;
        exhaustedLockDuration = CampaignRules.StaminaSpent;
        currentStamina = maxStamina;

        footstepAudioSource = gameObject.AddComponent<AudioSource>();
        footstepAudioSource.playOnAwake = false;
        footstepAudioSource.spatialBlend = 0.25f;
        footstepAudioSource.volume = 0.55f;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!isLocalPlayer && characterController != null)
            characterController.enabled = false;
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        if (characterController != null)
            characterController.enabled = true;
    }

    private void Start()
    {
        if (HasLocalControl && (NetworkSessionManager.Instance == null || NetworkSessionManager.Instance.IsConnected))
            SetCursorLocked(true);
    }

    private void Update()
    {
        UpdateAdrenalineTimer();

        if (!HasLocalControl || !movementEnabled)
            return;

        HandleMouseLook();
        if (!vaulting)
            CampaignStance.Step(this, characterController, Time.deltaTime);
        HandleMovement();
        UpdateCrouchCameraVisual();
    }

    private void HandleMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked || Eyes && Eyes.Work.HasValue)
            return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * LookScale * LookSlow;
        transform.Rotate(Vector3.up * mouseX);
    }

    private void HandleMovement()
    {
        float dt = Time.deltaTime;
        if (vaulting || dt <= 0f)
            return;

        wasGrounded = isGrounded;
        isGrounded = characterController.isGrounded && sinceJump > 0.08f;
        sinceJump += dt;
        if (!wasGrounded && isGrounded)
            Land(-velocity.y);
        if (isGrounded && velocity.y < 0f)
            velocity.y = 0f;

        // The ray starts inside the own capsule and never meets it. It is long, because on a cliff his middle hangs far out over the ground.
        slope = isGrounded && Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 1.6f, ~0, QueryTriggerInteraction.Ignore)
            ? floor.normal : Vector3.up;
        bool cliff = slope.y < 0.62f;
        sinceGround = isGrounded && !cliff ? 0f : sinceGround + dt;

        bool busy = DebtHunt.World.CampaignMenu.Open;
        Crouch(!busy && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C)), dt);

        Vector2 stick = busy || Held ? Vector2.zero : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (stick.sqrMagnitude < 0.04f)
            stick = Vector2.zero;
        else if (stick.sqrMagnitude > 1f)
            stick.Normalize();
        bool hasMoveInput = stick != Vector2.zero;

        // Nobody runs backwards, nobody runs with a load.
        bool wantsSprint = !isCrouching && hasMoveInput && stick.y > 0.35f && !Burdened && !Carrying && stagger <= 0f && Input.GetKey(KeyCode.LeftShift);
        UpdateStamina(wantsSprint);

        Vector3 wish = Wish(stick, dt);
        if (Held)
            planar = Vector3.zero;
        // While somebody speaks, the same key asks for his next sentence.
        jumpAsked = !busy && !Held && !CampaignTalk.On && Input.GetButtonDown("Jump") ? 0f : jumpAsked + dt;
        if (jumpAsked < 0.13f && (sinceGround < 0.1f || cliff) && sinceJump > 0.35f && !Burdened && !Carrying && stagger <= 0f)
        {
            jumpAsked = 9f;
            if (stick.y > 0.5f && TryVault(wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward))
                return;
            // From a cliff he pushes himself off, not up. Otherwise it could be climbed hop by hop.
            if (cliff)
                planar = new Vector3(slope.x, 0f, slope.z).normalized * 3.5f;
            Jump();
        }

        Vector3 along = planar;
        if (isGrounded)
        {
            // Along the ground, not into it: the same speed on a path that climbs, and no hopping down a slope.
            along.y = -(slope.x * planar.x + slope.z * planar.z) / Mathf.Max(0.35f, slope.y);
            along = along.normalized * planar.magnitude;
        }
        Vector3 motion = along * dt;
        if (isGrounded)
        {
            motion.y -= (2f + planar.magnitude * 0.5f) * dt;
        }
        else
        {
            motion.y += velocity.y * dt - 0.5f * gravity * dt * dt;
            velocity.y -= gravity * dt;
        }

        CollisionFlags met = characterController.Move(motion);
        walked = characterController.velocity;
        if ((met & CollisionFlags.Above) != 0 && velocity.y > 0f)
            velocity.y = 0f;

        // Whoever runs into something loses his speed there and does not carry it round the corner.
        float asked = new Vector2(along.x, along.z).magnitude, got = CurrentHorizontalSpeed;
        if (asked > 0.5f && got < asked * 0.85f)
            planar = Vector3.MoveTowards(planar, new Vector3(walked.x, 0f, walked.z), 40f * dt);

        HandleFootstepNoise(dt);
    }

    // Where the legs want to go, and how much of it they manage in this moment.
    private Vector3 Wish(Vector2 stick, float dt)
    {
        bool going = stick != Vector2.zero;
        float pace = isCrouching ? crouchSpeed : Carrying ? CampaignRules.ArmsPace : isSprinting ? runSpeed : walkSpeed;
        pace *= environmentSpeedMultiplier * adrenalineSpeedMultiplier;
        pace *= 1f - (1f - Sideways) * Mathf.Abs(stick.x) * (1f - Mathf.Abs(stick.y)) - (1f - Backwards) * Mathf.Max(0f, -stick.y);
        if (stagger > 0f)
        {
            stagger -= dt;
            pace *= 0.45f;
        }

        Vector3 wish = transform.right * stick.x + transform.forward * stick.y;
        if (isGrounded && going)
        {
            float climb = -Vector3.Dot(wish.normalized, slope) / Mathf.Max(0.35f, slope.y);
            pace *= climb > 0f ? Mathf.Lerp(1f, 0.74f, climb) : Mathf.Lerp(1f, 1.05f, -2f * climb);
        }
        wish *= pace;

        float rate = Brake;
        if (!isGrounded)
        {
            // In the air the legs push against nothing.
            rate = Air;
            wish = going ? Vector3.ClampMagnitude(wish, Mathf.Max(planar.magnitude, walkSpeed * 0.5f)) : planar;
        }
        else if (slope.y < 0.62f)
        {
            // Too steep to stand on.
            wish = wish * 0.4f + new Vector3(slope.x, 0f, slope.z).normalized * 4f;
            rate = 14f;
        }
        else if (Pulling)
        {
            rate = Pull;
        }
        else if (going)
        {
            bool faster = wish.sqrMagnitude > planar.sqrMagnitude && Vector3.Dot(planar, wish) > 0f;
            rate = faster && planar.magnitude > walkSpeed * 0.95f ? RunUp : Gain;
        }
        planar = Vector3.MoveTowards(planar, wish, rate * dt);
        return wish;
    }

    private void Jump()
    {
        bool strong = currentStamina > JumpCost && !IsExhausted && !isCrouching;
        velocity.y = (strong ? JumpSpeed : TiredJump) * Mathf.Sqrt(Mathf.Clamp(environmentSpeedMultiplier, 0.4f, 1f));
        currentStamina = Mathf.Max(0f, currentStamina - JumpCost);
        staminaRegenDelayTimer = Mathf.Max(staminaRegenDelayTimer, staminaRegenDelay);
        sinceJump = 0f;
        sinceGround = 9f;
        isGrounded = false;
        EmitPlayerNoise(transform.position, jumpLandNoiseRadius, "PlayerJump");
        PlayFootstepAudio(volumeScale: 0.9f);
    }

    private void Land(float speed)
    {
        // A step down is no landing.
        if (speed < 3.2f)
            return;

        float hard = Mathf.InverseLerp(6f, 16f, speed);
        EmitPlayerNoise(transform.position, (isCrouching ? 0.5f : 1f) * Mathf.Lerp(jumpLandNoiseRadius, 19f, hard), "PlayerLand");
        planar *= Mathf.Lerp(0.82f, 0.2f, hard);
        if (playerCameraController != null)
            playerCameraController.Land(speed);
        if (speed < HardLanding)
            return;

        stagger = Mathf.Lerp(0.35f, 1.3f, hard);
        if (speed < Hurts)
            return;
        if (!IsNetworkActive || isServer)
            Fell();
        else if (isLocalPlayer)
            CmdFell();
    }

    [Command]
    private void CmdFell() => Fell();

    // From the lookout to the ground costs a heart, but never the last one.
    private void Fell()
    {
        PlayerHealth body = GetComponent<PlayerHealth>();
        if (body != null && !body.IsDead && body.CurrentHearts > 1)
            body.TakeDamage(1);
    }

    private void Crouch(bool wanted, float dt)
    {
        // Under a table nobody stands up.
        if (!wanted && isCrouching && Physics.SphereCast(transform.position + Vector3.up * (Ducked - characterController.radius), characterController.radius * 0.9f,
                Vector3.up, out _, Stand - Ducked, ~0, QueryTriggerInteraction.Ignore))
            wanted = true;
        if (wanted != isCrouching)
        {
            isCrouching = wanted;
            if (IsNetworkActive && isLocalPlayer)
                CmdSetCrouching(isCrouching);
        }
        Fit(Mathf.MoveTowards(characterController.height, isCrouching ? Ducked : Stand, 5f * dt));
    }

    // The feet stay where they are.
    private void Fit(float height)
    {
        if (Mathf.Approximately(characterController.height, height))
            return;
        characterController.height = height;
        characterController.center = new Vector3(0f, height * 0.5f, 0f);
    }

    // --- thrown off the lookout -------------------------------------------------------------------------------

    internal const float OverRail = 0.45f;

    /// <summary>What he stands on is shaken until he goes over its edge. From there he falls by himself.</summary>
    internal void Throw(Vector3 over)
    {
        if (movementEnabled && !vaulting && characterController.enabled)
            StartCoroutine(Thrown(over));
    }

    private IEnumerator Thrown(Vector3 to)
    {
        vaulting = true;
        characterController.enabled = false;
        Vector3 from = transform.position, last = from;
        for (float time = 0f; time < OverRail;)
        {
            if (!movementEnabled || (transform.position - last).sqrMagnitude > 1f)
                break;
            time += Time.deltaTime;
            float way = Mathf.Clamp01(time / OverRail);
            last = Vector3.Lerp(from, to, way) + Vector3.up * (4.4f * way * (1f - way));
            transform.position = last;
            if (playerCameraController != null)
                playerCameraController.Tilt = 14f * Mathf.Sin(Mathf.PI * way);
            yield return null;
        }
        if (playerCameraController != null)
            playerCameraController.Tilt = 0f;
        characterController.enabled = true;
        vaulting = false;
        velocity = Vector3.zero;
        planar = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(to - from, Vector3.up), 1.2f);
        sinceJump = 0.1f;
        sinceGround = 9f;
        wasGrounded = isGrounded = false;
    }

    // --- over a rail, a log, a low rock -----------------------------------------------------------------------

    // Only what is low, thin and has room behind it. A sill has a wall above it and stays closed.
    private bool TryVault(Vector3 way)
    {
        if (!isGrounded || isCrouching || Pulling || Carrying || IsExhausted || currentStamina < VaultCost)
            return false;

        const int Firm = ~(1 << LootItem.Underfoot);   // over small things he walks, he does not climb them
        const QueryTriggerInteraction solid = QueryTriggerInteraction.Ignore;
        Vector3 feet = transform.position;
        float body = characterController.radius;
        // Rails have gaps, so four heights are felt. What only brushes the top of a log says nothing about its side.
        RaycastHit face = default;
        for (int i = 0; i < 4 && face.collider == null; i++)
            if (Physics.SphereCast(feet + Vector3.up * (0.95f - 0.23f * i), 0.12f, way, out RaycastHit hit, body + 0.85f, Firm, solid) && hit.normal.y <= 0.6f)
                face = hit;
        if (face.collider == null || face.rigidbody != null || face.collider is CharacterController ||
            Vector3.Dot(face.normal, way) > -0.5f || face.collider.GetComponentInParent<WerewolfAI>() || face.collider.GetComponentInParent<IInteractable>() != null)
            return false;

        Vector3 above = new Vector3(face.point.x, feet.y + 1.7f, face.point.z) + way * 0.06f;
        // The highest point of a log lies well behind its side.
        RaycastHit crest = default;
        for (float deep = 0f; deep < 0.5f; deep += 0.15f)
            if (Physics.SphereCast(above + way * deep, 0.1f, Vector3.down, out RaycastHit top, 1.4f, Firm, solid) && (crest.collider == null || top.point.y > crest.point.y))
                crest = top;
        if (crest.collider == null)
            return false;
        float height = crest.point.y - feet.y;
        if (height < 0.42f || height > 1.3f || Physics.Raycast(crest.point + Vector3.up * 0.1f, Vector3.up, 1.5f, Firm, solid))
            return false;

        for (float far = 0.5f; far < 1.7f; far += 0.2f)
        {
            Vector3 over = above + way * far;
            if (!Physics.Raycast(over, Vector3.down, out RaycastHit floor, 3.4f, Firm, solid))
                continue;
            float drop = floor.point.y - feet.y;
            if (drop > 0.35f || floor.normal.y < 0.7f)
                continue;
            Vector3 foot = floor.point + Vector3.up * 0.06f;
            // A little less at the feet because of slopes, but all of him has to fit: two things close together would squeeze him.
            if (Physics.CheckCapsule(foot + Vector3.up * (body + 0.02f), foot + Vector3.up * (Stand - body), body * 0.92f, Firm, solid) ||
                Physics.CheckCapsule(foot + Vector3.up * (body + 0.17f), foot + Vector3.up * (Stand - body), body * 1.04f, Firm, solid))
                continue;
            Vector3 from = feet + Vector3.up * (height + 0.5f), to = new Vector3(foot.x, from.y, foot.z);
            if (Physics.SphereCast(from, 0.32f, (to - from).normalized, out _, (to - from).magnitude, Firm, solid))
                return false;
            StartCoroutine(Vault(feet, foot, height, way));
            return true;
        }
        return false;
    }

    private IEnumerator Vault(Vector3 from, Vector3 to, float height, Vector3 way)
    {
        vaulting = true;
        float speed = Mathf.Max(planar.magnitude, walkSpeed * 0.7f), time = 0f;
        float length = Mathf.Lerp(0.56f, 0.4f, Mathf.InverseLerp(walkSpeed, runSpeed, speed)) + 0.08f * height;
        currentStamina = Mathf.Max(0f, currentStamina - VaultCost);
        staminaRegenDelayTimer = Mathf.Max(staminaRegenDelayTimer, staminaRegenDelay);
        EmitPlayerNoise(from, jumpLandNoiseRadius * 0.8f, "PlayerJump");
        characterController.enabled = false;
        Vector3 last = from;
        while (time < length)
        {
            // Bitten, or carried off to another place meanwhile.
            if (!movementEnabled || (transform.position - last).sqrMagnitude > 1f)
                break;
            time += Time.deltaTime;
            float way01 = Mathf.Clamp01(time / length), smooth = way01 * way01 * (3f - 2f * way01), up = Mathf.Sin(Mathf.PI * way01);
            last = Vector3.Lerp(from, to, smooth);
            last.y += Mathf.Max(0f, height + 0.06f - Mathf.Max(0f, last.y - from.y)) * up;
            transform.position = last;
            // The knees come up, not the eyes.
            currentCrouchOffsetY = -0.62f * up;
            if (playerCameraController != null)
                playerCameraController.Tilt = 4.5f * up;
            yield return null;
        }
        if (playerCameraController != null)
            playerCameraController.Tilt = 0f;
        characterController.enabled = true;
        vaulting = false;
        velocity = Vector3.zero;
        planar = way * (speed * 0.85f);
        sinceJump = 0.1f;
        wasGrounded = isGrounded = true;
        if (movementEnabled)
            EmitPlayerNoise(transform.position, jumpLandNoiseRadius * 0.7f, "PlayerLand");
    }

    // Work that takes the breath: a shoulder against a door. False: there is none left.
    internal bool Strain(float amount)
    {
        if (currentStamina <= 0f)
            return false;
        currentStamina = Mathf.Max(0f, currentStamina - amount);
        staminaRegenDelayTimer = staminaRegenDelay;
        if (currentStamina > 0f)
            return true;
        exhaustedTimer = exhaustedLockDuration;
        spent = true;
        PlayTiredBreathAudio();
        return false;
    }

    private void UpdateStamina(bool wantsSprint)
    {
        if (tiredBreathCooldown > 0f)
            tiredBreathCooldown -= Time.deltaTime;

        if (exhaustedTimer > 0f)
            exhaustedTimer = Mathf.Max(0f, exhaustedTimer - Time.deltaTime);

        // Whoever runs goes on until nothing is left and then has to walk for a while. A new run needs a little breath.
        // Whoever keeps the key down after the last breath would otherwise stumble on in steps of half a second.
        bool canSprint = exhaustedTimer <= 0f && currentStamina > (isSprinting ? 0f : spent ? maxStamina * 0.25f : 5f);
        isSprinting = wantsSprint && canSprint;
        if (isSprinting)
            spent = false;

        if (isSprinting)
        {
            currentStamina = Mathf.Max(0f, currentStamina - sprintStaminaDrainPerSecond * Time.deltaTime);
            staminaRegenDelayTimer = staminaRegenDelay;

            if (currentStamina <= 0.01f)
            {
                currentStamina = 0f;
                isSprinting = false;
                exhaustedTimer = exhaustedLockDuration;
                spent = true;
                PlayTiredBreathAudio();
            }
        }
        else
        {
            if (staminaRegenDelayTimer > 0f)
            {
                staminaRegenDelayTimer -= Time.deltaTime;
            }
            else if (currentStamina < maxStamina)
            {
                float regenScale = isCrouching ? 1.15f : 1f;
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenPerSecond * regenScale * Time.deltaTime);
            }
        }
    }

    private void PlayTiredBreathAudio()
    {
        if (tiredBreathCooldown > 0f || footstepAudioSource == null)
            return;

        if (GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.breathTiredClip != null)
        {
            tiredBreathCooldown = 2.2f;
            footstepAudioSource.pitch = Random.Range(0.95f, 1.06f);
            footstepAudioSource.PlayOneShot(GameAudioLibrary.Instance.breathTiredClip, 0.65f);
        }
    }

    private void PlayFootstepAudio(float volumeScale)
    {
        if (footstepAudioSource == null || GameAudioLibrary.Instance == null)
            return;

        AudioClip clip = ResolveSurfaceFootstepClip();
        if (clip == null)
            return;

        footstepAudioSource.pitch = Random.Range(0.88f, 1.12f);
        footstepAudioSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    private AudioClip ResolveSurfaceFootstepClip()
    {
        GameAudioLibrary lib = GameAudioLibrary.Instance;
        if (lib == null)
            return null;

        if (environmentSpeedMultiplier < 0.85f && lib.stepSwampClip != null)
            return lib.stepSwampClip;

        if (Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 1.8f, ~0, QueryTriggerInteraction.Ignore))
        {
            string hitName = hit.collider != null ? hit.collider.name.ToLowerInvariant() : string.Empty;
            if ((hitName.Contains("wood") || hitName.Contains("plank") || hitName.Contains("shelter") ||
                 hitName.Contains("floor") || hitName.Contains("deck") || hitName.Contains("ramp") ||
                 hitName.Contains("house") || hitName.Contains("porch")) &&
                lib.stepWoodClip != null)
            {
                return lib.stepWoodClip;
            }
        }

        return lib.stepGroundClip;
    }

    // A step is a length, not a time: whoever is slow takes fewer.
    private void HandleFootstepNoise(float dt)
    {
        float speed = CurrentHorizontalSpeed;
        if (!isGrounded || speed < 0.3f)
            return;

        float before = Mathf.Floor(stride);
        stride += speed * dt / (isCrouching ? 1.35f : Mathf.Lerp(1.5f, 2.15f, Mathf.InverseLerp(2f, 7f, speed)));
        if (Mathf.Floor(stride) == before)
            return;

        if (isCrouching)
        {
            if (crouchNoiseRadius > 0.01f)
                EmitPlayerNoise(transform.position, crouchNoiseRadius, "PlayerCrouch");
            PlayFootstepAudio(0.24f);
        }
        else if (isSprinting)
        {
            EmitPlayerNoise(transform.position, sprintNoiseRadius, "PlayerSprint");
            PlayFootstepAudio(0.78f);
        }
        else
        {
            EmitPlayerNoise(transform.position, walkNoiseRadius, "PlayerWalk");
            PlayFootstepAudio(0.50f);
        }
    }

    private void EmitPlayerNoise(Vector3 pos, float radius, string sourceTag)
    {
        radius *= NoiseScale;
        NoiseSystem.EmitNoise(pos, radius, sourceTag);

        if (IsNetworkActive && !isServer && isLocalPlayer)
            CmdReportNoise(pos, radius, sourceTag);
    }

    [Command]
    private void CmdSetCrouching(bool crouchState)
    {
        syncedIsCrouching = crouchState;
    }

    [Command]
    private void CmdReportNoise(Vector3 pos, float radius, string sourceTag)
    {
        // Only his own steps, and only as loud as steps can be.
        if (!(radius > 0f && radius < 20f) || !(Vector3.Distance(pos, transform.position) < 8f)) return;
        NoiseSystem.EmitNoise(pos, radius, sourceTag);
    }

    private void UpdateCrouchCameraVisual()
    {
        if (vaulting)
            return;

        float targetOffset = isCrouching ? crouchCameraOffsetY : 0f;
        currentCrouchOffsetY = Mathf.Lerp(currentCrouchOffsetY, targetOffset, Time.deltaTime * crouchTransitionSpeed);

        // If PlayerCamera is present, it combines crouch offset + head-bob + camera shake cleanly in one place
        if (playerCameraController != null || !hasCachedCameraPos || playerCamera == null)
            return;

        Vector3 targetPos = standingCameraLocalPos + new Vector3(0f, currentCrouchOffsetY, 0f);
        playerCamera.transform.localPosition = targetPos;
    }

    private void UpdateAdrenalineTimer()
    {
        if (adrenalineTimer <= 0f)
            return;

        adrenalineTimer -= Time.deltaTime;
        if (adrenalineTimer <= 0f)
        {
            adrenalineTimer = 0f;
            adrenalineSpeedMultiplier = 1f;
        }
    }

    public void TriggerAdrenalineBoost(float multiplier, float duration)
    {
        adrenalineSpeedMultiplier = Mathf.Clamp(multiplier, 1f, 2.5f);
        adrenalineTimer = Mathf.Max(adrenalineTimer, duration);

        if (IsNetworkActive && isServer && !isLocalPlayer && connectionToClient != null)
            TargetTriggerAdrenaline(connectionToClient, multiplier, duration);
    }

    [TargetRpc]
    private void TargetTriggerAdrenaline(NetworkConnectionToClient target, float multiplier, float duration)
    {
        adrenalineSpeedMultiplier = Mathf.Clamp(multiplier, 1f, 2.5f);
        adrenalineTimer = Mathf.Max(adrenalineTimer, duration);
    }

    public void SetSpeedMultiplier(float multiplier)
    {
        environmentSpeedMultiplier = Mathf.Clamp(multiplier, 0.1f, 2f);
    }

    public void ResetSpeedMultiplier()
    {
        environmentSpeedMultiplier = 1f;
    }

    public void SetMovementEnabled(bool enabled)
    {
        movementEnabled = enabled;
        if (!enabled)
        {
            velocity = Vector3.zero;
            planar = Vector3.zero;
            walked = Vector3.zero;
            stagger = 0f;
            Fit(Stand);
            // Otherwise the others and the wolf see him crouching until he ducks again.
            if (isCrouching && IsNetworkActive && isLocalPlayer)
                CmdSetCrouching(false);
            isCrouching = false;
            isSprinting = false;
        }
    }

    public void SetCursorLocked(bool locked)
    {
        if (!HasLocalControl)
            return;

        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
