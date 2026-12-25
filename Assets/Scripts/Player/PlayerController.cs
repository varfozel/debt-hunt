using Mirror;
using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float runSpeed = 7f;
    [SerializeField] private float crouchSpeed = 2.0f;
    [SerializeField] private float jumpForce = 7f;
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
    [SerializeField] private float crouchStepInterval = 0.72f;
    [SerializeField] private float walkStepInterval = 0.48f;
    [SerializeField] private float sprintStepInterval = 0.30f;

    [Header("Mouse")]
    [SerializeField] private float mouseSensitivity = 2f;

    [SyncVar]
    private bool syncedIsCrouching;

    private CharacterController characterController;
    private Camera playerCamera;
    private PlayerCamera playerCameraController;
    private AudioSource footstepAudioSource;
    private Vector3 standingCameraLocalPos;
    private bool hasCachedCameraPos;

    private Vector3 velocity;
    private Vector3 walked; // Two moves in a frame: the controller itself only remembers the second one, the fall.
    private bool isGrounded;
    private bool wasGrounded = true;
    private float environmentSpeedMultiplier = 1f;
    private float adrenalineSpeedMultiplier = 1f;
    private float adrenalineTimer = 0f;

    private float currentStamina = 100f;
    private float staminaRegenDelayTimer;
    private float exhaustedTimer;
    private float tiredBreathCooldown;

    private bool movementEnabled = true;
    private bool isCrouching;
    private bool isSprinting;
    private float currentCrouchOffsetY;
    private float stepNoiseTimer;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public bool IsMoving => movementEnabled && new Vector2(walked.x, walked.z).magnitude > 0.1f;
    public bool IsGrounded => isGrounded;
    public bool IsCrouching => IsNetworkActive ? syncedIsCrouching : isCrouching;
    public bool IsSprinting => isSprinting;
    public bool IsMovementEnabled => movementEnabled;

    // Settings and the campaign: mouse, a heavy load, quiet boots.
    internal static float LookScale = 1f;
    internal bool Burdened;
    internal float NoiseScale = 1f;
    public bool IsAdrenalineActive => adrenalineTimer > 0f;
    public float SpeedMultiplier => environmentSpeedMultiplier * adrenalineSpeedMultiplier;
    public float CurrentHorizontalSpeed => new Vector2(walked.x, walked.z).magnitude;
    public float MaxStamina => maxStamina;
    public float CurrentStamina => currentStamina;
    public float StaminaNormalized => maxStamina > 0.01f ? Mathf.Clamp01(currentStamina / maxStamina) : 1f;
    public bool IsExhausted => exhaustedTimer > 0f;
    public float CurrentCrouchOffsetY => currentCrouchOffsetY;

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

        if (GameBalanceConfig.Active != null)
        {
            maxStamina = GameBalanceConfig.Active.maxStamina;
            sprintStaminaDrainPerSecond = GameBalanceConfig.Active.sprintStaminaDrainPerSecond;
            staminaRegenPerSecond = GameBalanceConfig.Active.staminaRegenPerSecond;
            staminaRegenDelay = GameBalanceConfig.Active.staminaRegenDelay;
            exhaustedLockDuration = GameBalanceConfig.Active.exhaustedLockDuration;
        }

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
        HandleMovement();
        UpdateCrouchCameraVisual();
    }

    private void HandleMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * LookScale;
        transform.Rotate(Vector3.up * mouseX);
    }

    private void HandleMovement()
    {
        wasGrounded = isGrounded;
        isGrounded = characterController.isGrounded;

        if (!wasGrounded && isGrounded && velocity.y < -3.5f)
        {
            float landRadius = isCrouching ? jumpLandNoiseRadius * 0.5f : jumpLandNoiseRadius;
            EmitPlayerNoise(transform.position, landRadius, "PlayerLand");
        }

        if (isGrounded && velocity.y < 0f)
            velocity.y = -2f;

        bool newCrouching = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        if (newCrouching != isCrouching)
        {
            isCrouching = newCrouching;
            if (IsNetworkActive && isLocalPlayer)
                CmdSetCrouching(isCrouching);
        }

        bool busy = DebtHunt.World.CampaignMenu.Open;
        float horizontal = busy ? 0f : Input.GetAxis("Horizontal");
        float vertical = busy ? 0f : Input.GetAxis("Vertical");

        Vector3 move = transform.right * horizontal + transform.forward * vertical;
        if (move.sqrMagnitude > 1f)
            move.Normalize();

        bool hasMoveInput = move.sqrMagnitude > 0.01f;
        bool wantsSprint = !isCrouching && hasMoveInput && !Burdened && Input.GetKey(KeyCode.LeftShift);
        UpdateStamina(wantsSprint);

        float baseSpeed = isCrouching ? crouchSpeed : (isSprinting ? runSpeed : walkSpeed);
        float finalSpeed = baseSpeed * environmentSpeedMultiplier * adrenalineSpeedMultiplier;

        characterController.Move(move * finalSpeed * Time.deltaTime);
        walked = characterController.velocity;

        if (!busy && !Burdened && Input.GetButtonDown("Jump") && isGrounded)
        {
            velocity.y = jumpForce;
            EmitPlayerNoise(transform.position, jumpLandNoiseRadius, "PlayerJump");
            PlayFootstepAudio(volumeScale: 0.9f);
        }

        velocity.y -= gravity * Time.deltaTime;
        characterController.Move(velocity * Time.deltaTime);

        HandleFootstepNoise(hasMoveInput);
    }

    private void UpdateStamina(bool wantsSprint)
    {
        if (tiredBreathCooldown > 0f)
            tiredBreathCooldown -= Time.deltaTime;

        if (exhaustedTimer > 0f)
            exhaustedTimer = Mathf.Max(0f, exhaustedTimer - Time.deltaTime);

        bool canSprint = exhaustedTimer <= 0f && currentStamina > 1f;
        isSprinting = wantsSprint && canSprint;

        if (isSprinting)
        {
            // Adrenaline slightly reduces stamina burn so escaping the monster feels responsive
            float drainScale = IsAdrenalineActive ? 0.55f : 1f;
            currentStamina = Mathf.Max(0f, currentStamina - sprintStaminaDrainPerSecond * drainScale * Time.deltaTime);
            staminaRegenDelayTimer = staminaRegenDelay;

            if (currentStamina <= 0.01f)
            {
                currentStamina = 0f;
                isSprinting = false;
                exhaustedTimer = exhaustedLockDuration;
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

    private void HandleFootstepNoise(bool hasMoveInput)
    {
        if (!isGrounded || !hasMoveInput)
        {
            stepNoiseTimer = 0.05f;
            return;
        }

        stepNoiseTimer -= Time.deltaTime;
        if (stepNoiseTimer > 0f)
            return;

        if (isCrouching)
        {
            stepNoiseTimer = crouchStepInterval;
            if (crouchNoiseRadius > 0.01f)
                EmitPlayerNoise(transform.position, crouchNoiseRadius, "PlayerCrouch");
            PlayFootstepAudio(0.24f);
        }
        else if (isSprinting)
        {
            stepNoiseTimer = sprintStepInterval;
            EmitPlayerNoise(transform.position, sprintNoiseRadius, "PlayerSprint");
            PlayFootstepAudio(0.78f);
        }
        else
        {
            stepNoiseTimer = walkStepInterval;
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
            walked = Vector3.zero;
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
