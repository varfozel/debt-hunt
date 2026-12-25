using Mirror;
using UnityEngine;

/// <summary>
/// First-person camera controller with toggleable head-bobbing (walk/sprint/crouch),
/// damage/recoil camera shake, and smooth physical inertia for the flashlight & held items.
/// </summary>
public class PlayerCamera : MonoBehaviour
{
    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float minVerticalAngle = -80f;
    [SerializeField] private float maxVerticalAngle = 80f;

    [Header("Head Bobbing (Toggleable)")]
    [SerializeField] private bool enableHeadBob = true;
    [SerializeField] private float walkBobFrequency = 8.5f;
    [SerializeField] private float walkBobAmplitudeY = 0.036f;
    [SerializeField] private float walkBobAmplitudeX = 0.020f;
    [SerializeField] private float sprintBobFrequency = 13.5f;
    [SerializeField] private float sprintBobAmplitudeY = 0.064f;
    [SerializeField] private float sprintBobAmplitudeX = 0.036f;
    [SerializeField] private float crouchBobFrequency = 5.2f;
    [SerializeField] private float crouchBobAmplitudeY = 0.018f;
    [SerializeField] private float bobReturnSpeed = 9f;

    [Header("Flashlight & Hand Inertia")]
    [SerializeField] private bool enableEquipmentInertia = true;
    [SerializeField] private float swayAmount = 2.6f;
    [SerializeField] private float maxSwayAngle = 6.5f;
    [SerializeField] private float swaySmoothSpeed = 9f;

    private float verticalRotation = 0f;
    private NetworkIdentity ownerIdentity;
    private PlayerController playerController;

    private Vector3 baseLocalPos;
    private float bobTimer;
    private Vector3 currentBobOffset;

    private float shakeIntensity;
    private float shakeDuration;
    private float shakeRemaining;

    private Transform flashlightTransform;
    private Quaternion flashlightBaseLocalRot;
    private Transform handHoldTransform;
    private Vector3 handHoldBaseLocalPos;
    private Quaternion handHoldBaseLocalRot;
    private Quaternion currentSwayRot = Quaternion.identity;

    public bool EnableHeadBob
    {
        get => enableHeadBob;
        set => enableHeadBob = value;
    }

    private void Awake()
    {
        ownerIdentity = GetComponentInParent<NetworkIdentity>();
        playerController = GetComponentInParent<PlayerController>();
        baseLocalPos = transform.localPosition;
    }

    private void Start()
    {
        CacheEquipmentTransforms();
    }

    private void Update()
    {
        if (ownerIdentity != null && (NetworkServer.active || NetworkClient.active) && !ownerIdentity.isLocalPlayer)
            return;

        float mouseX = 0f;
        float mouseY = 0f;

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            mouseX = Input.GetAxis("Mouse X");
            mouseY = Input.GetAxis("Mouse Y");

            verticalRotation -= mouseY * mouseSensitivity * PlayerController.LookScale;
            verticalRotation = Mathf.Clamp(verticalRotation, minVerticalAngle, maxVerticalAngle);
        }

        Vector3 shakeOffset = Vector3.zero;
        float shakeRoll = 0f;
        if (shakeRemaining > 0f)
        {
            shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.deltaTime);
            float t = shakeDuration > 0.001f ? (shakeRemaining / shakeDuration) : 0f;
            float amp = shakeIntensity * (t * t);
            float n1 = Mathf.PerlinNoise(Time.time * 32f, 1.3f) * 2f - 1f;
            float n2 = Mathf.PerlinNoise(2.7f, Time.time * 32f) * 2f - 1f;
            float n3 = Mathf.PerlinNoise(Time.time * 28f, 9.1f) * 2f - 1f;
            shakeOffset = new Vector3(n1 * amp * 0.45f, n2 * amp * 0.45f, 0f);
            shakeRoll = n3 * amp * 16f;
        }

        UpdateHeadBobOffset();
        UpdateGroundLag();

        float crouchY = playerController != null ? playerController.CurrentCrouchOffsetY : 0f;
        transform.localPosition = baseLocalPos + new Vector3(0f, crouchY + groundLag, 0f) + currentBobOffset + shakeOffset;
        transform.localRotation = Quaternion.Euler(verticalRotation, 0f, shakeRoll);

        if (enableEquipmentInertia)
            UpdateEquipmentInertia(mouseX, mouseY);
    }

    // Steps, roots and door sills: the eyes follow the feet a moment later instead of jumping.
    private float groundLag;
    private float lastFeet;

    private void UpdateGroundLag()
    {
        float feet = playerController != null ? playerController.transform.position.y : 0f;
        float jump = lastFeet - feet;
        lastFeet = feet;
        if (playerController != null && playerController.IsGrounded && Mathf.Abs(jump) < 0.6f)
            groundLag = Mathf.Clamp(groundLag + jump, -0.32f, 0.32f);
        groundLag = Mathf.Lerp(groundLag, 0f, 1f - Mathf.Exp(-13f * Time.deltaTime));
    }

    public void TriggerCameraShake(float intensity, float duration)
    {
        shakeIntensity = Mathf.Max(shakeIntensity, Mathf.Clamp(intensity, 0.01f, 1.2f));
        shakeDuration = Mathf.Max(0.05f, duration);
        shakeRemaining = Mathf.Max(shakeRemaining, shakeDuration);
    }

    private void UpdateHeadBobOffset()
    {
        if (!enableHeadBob || playerController == null || !playerController.IsMovementEnabled || !playerController.IsGrounded || !playerController.IsMoving)
        {
            currentBobOffset = Vector3.Lerp(currentBobOffset, Vector3.zero, Time.deltaTime * bobReturnSpeed);
            return;
        }

        float freq;
        float ampY;
        float ampX;

        if (playerController.IsCrouching)
        {
            freq = crouchBobFrequency;
            ampY = crouchBobAmplitudeY;
            ampX = walkBobAmplitudeX * 0.5f;
        }
        else if (playerController.IsSprinting)
        {
            freq = sprintBobFrequency;
            ampY = sprintBobAmplitudeY;
            ampX = sprintBobAmplitudeX;
        }
        else
        {
            freq = walkBobFrequency;
            ampY = walkBobAmplitudeY;
            ampX = walkBobAmplitudeX;
        }

        bobTimer += Time.deltaTime * freq;
        Vector3 targetBob = new Vector3(
            Mathf.Cos(bobTimer * 0.5f) * ampX,
            Mathf.Sin(bobTimer) * ampY,
            0f);

        currentBobOffset = Vector3.Lerp(currentBobOffset, targetBob, Time.deltaTime * 14f);
    }

    private void UpdateEquipmentInertia(float mouseX, float mouseY)
    {
        if (flashlightTransform == null && handHoldTransform == null)
            CacheEquipmentTransforms();

        float yawLag = Mathf.Clamp(-mouseX * swayAmount, -maxSwayAngle, maxSwayAngle);
        float pitchLag = Mathf.Clamp(mouseY * swayAmount, -maxSwayAngle, maxSwayAngle);
        float walkRoll = currentBobOffset.x * 38f;

        Quaternion targetSway = Quaternion.Euler(pitchLag, yawLag, -walkRoll);
        currentSwayRot = Quaternion.Slerp(currentSwayRot, targetSway, Time.deltaTime * swaySmoothSpeed);

        if (flashlightTransform != null)
            flashlightTransform.localRotation = flashlightBaseLocalRot * currentSwayRot;

        if (handHoldTransform != null)
        {
            handHoldTransform.localRotation = handHoldBaseLocalRot * currentSwayRot;
            handHoldTransform.localPosition = handHoldBaseLocalPos + new Vector3(currentBobOffset.x * 0.55f, currentBobOffset.y * 0.45f, 0f);
        }
    }

    private void CacheEquipmentTransforms()
    {
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (child == null)
                continue;

            if (flashlightTransform == null && child.GetComponent<Light>() != null)
            {
                flashlightTransform = child;
                flashlightBaseLocalRot = child.localRotation;
            }
            else if (handHoldTransform == null && child.name.Contains("HoldPoint"))
            {
                handHoldTransform = child;
                handHoldBaseLocalPos = child.localPosition;
                handHoldBaseLocalRot = child.localRotation;
            }
        }
    }
}
