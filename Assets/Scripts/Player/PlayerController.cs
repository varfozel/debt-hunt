using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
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

    private CharacterController characterController;
    private Camera playerCamera;
    private Vector3 standingCameraLocalPos;
    private bool hasCachedCameraPos;

    private Vector3 velocity;
    private bool isGrounded;
    private bool wasGrounded = true;
    private float environmentSpeedMultiplier = 1f;
    private float adrenalineSpeedMultiplier = 1f;
    private float adrenalineTimer = 0f;

    private bool movementEnabled = true;
    private bool isCrouching;
    private bool isSprinting;
    private float stepNoiseTimer;

    public bool IsMoving => movementEnabled && characterController != null && new Vector2(characterController.velocity.x, characterController.velocity.z).magnitude > 0.1f;
    public bool IsCrouching => isCrouching;
    public bool IsSprinting => isSprinting;
    public bool IsMovementEnabled => movementEnabled;
    public bool IsAdrenalineActive => adrenalineTimer > 0f;
    public float SpeedMultiplier => environmentSpeedMultiplier * adrenalineSpeedMultiplier;

    public float CurrentContinuousNoiseRadius
    {
        get
        {
            if (!movementEnabled || !IsMoving || !isGrounded)
                return 0f;

            if (isCrouching)
                return crouchNoiseRadius;

            return isSprinting ? sprintNoiseRadius : walkNoiseRadius;
        }
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera != null)
        {
            standingCameraLocalPos = playerCamera.transform.localPosition;
            hasCachedCameraPos = true;
        }
    }

    private void Start()
    {
        SetCursorLocked(true);
    }

    private void Update()
    {
        UpdateAdrenalineTimer();

        if (!movementEnabled)
            return;

        HandleMouseLook();
        HandleMovement();
        UpdateCrouchCameraVisual();
    }

    private void HandleMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        transform.Rotate(Vector3.up * mouseX);
    }

    private void HandleMovement()
    {
        wasGrounded = isGrounded;
        isGrounded = characterController.isGrounded;

        // Landing impact noise
        if (!wasGrounded && isGrounded && velocity.y < -3.5f)
        {
            float landRadius = isCrouching ? jumpLandNoiseRadius * 0.5f : jumpLandNoiseRadius;
            NoiseSystem.EmitNoise(transform.position, landRadius, "PlayerLand");
        }

        if (isGrounded && velocity.y < 0f)
            velocity.y = -2f;

        isCrouching = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);

        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");

        Vector3 move = transform.right * horizontal + transform.forward * vertical;
        if (move.sqrMagnitude > 1f)
            move.Normalize();

        bool hasMoveInput = move.sqrMagnitude > 0.01f;
        isSprinting = !isCrouching && hasMoveInput && Input.GetKey(KeyCode.LeftShift);

        float baseSpeed = isCrouching ? crouchSpeed : (isSprinting ? runSpeed : walkSpeed);
        float finalSpeed = baseSpeed * environmentSpeedMultiplier * adrenalineSpeedMultiplier;

        characterController.Move(move * finalSpeed * Time.deltaTime);

        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            velocity.y = jumpForce;
            NoiseSystem.EmitNoise(transform.position, jumpLandNoiseRadius, "PlayerJump");
        }

        velocity.y -= gravity * Time.deltaTime;
        characterController.Move(velocity * Time.deltaTime);

        HandleFootstepNoise(hasMoveInput);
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
                NoiseSystem.EmitNoise(transform.position, crouchNoiseRadius, "PlayerCrouch");
        }
        else if (isSprinting)
        {
            stepNoiseTimer = sprintStepInterval;
            NoiseSystem.EmitNoise(transform.position, sprintNoiseRadius, "PlayerSprint");
        }
        else
        {
            stepNoiseTimer = walkStepInterval;
            NoiseSystem.EmitNoise(transform.position, walkNoiseRadius, "PlayerWalk");
        }
    }

    private void UpdateCrouchCameraVisual()
    {
        if (!hasCachedCameraPos || playerCamera == null)
            return;

        Vector3 targetPos = standingCameraLocalPos + (isCrouching ? new Vector3(0f, crouchCameraOffsetY, 0f) : Vector3.zero);
        playerCamera.transform.localPosition = Vector3.Lerp(
            playerCamera.transform.localPosition,
            targetPos,
            Time.deltaTime * crouchTransitionSpeed);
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
            isCrouching = false;
            isSprinting = false;
        }
    }

    public void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
