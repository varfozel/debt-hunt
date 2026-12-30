using Mirror;
using UnityEngine;

/// <summary>
/// The eyes of the player: they follow the steps, lean into a turn, sink at a landing, shake from a blow.
/// All of that can be switched off in the settings. The flashlight and the things in the hands lag behind a little.
/// </summary>
public class PlayerCamera : MonoBehaviour
{
    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float minVerticalAngle = -80f;
    [SerializeField] private float maxVerticalAngle = 80f;

    [Header("Head Bobbing (Toggleable)")]
    [SerializeField] private bool enableHeadBob = true;
#pragma warning disable 0414 // Values of the prototype. A built game reads the prefab in this order, so they go with the next change of the prefab.
    [SerializeField] private float walkBobFrequency = 8.5f;
    [SerializeField] private float walkBobAmplitudeY = 0.036f;
    [SerializeField] private float walkBobAmplitudeX = 0.020f;
    [SerializeField] private float sprintBobFrequency = 13.5f;
    [SerializeField] private float sprintBobAmplitudeY = 0.064f;
    [SerializeField] private float sprintBobAmplitudeX = 0.036f;
    [SerializeField] private float crouchBobFrequency = 5.2f;
    [SerializeField] private float crouchBobAmplitudeY = 0.018f;
    [SerializeField] private float bobReturnSpeed = 9f;
#pragma warning restore 0414

    [Header("Flashlight & Hand Inertia")]
    [SerializeField] private bool enableEquipmentInertia = true;
    [SerializeField] private float swayAmount = 2.6f;
    [SerializeField] private float maxSwayAngle = 6.5f;
    [SerializeField] private float swaySmoothSpeed = 9f;

    private float verticalRotation = 0f;
    private NetworkIdentity ownerIdentity;
    private PlayerController playerController;

    private Vector3 baseLocalPos;
    private Vector3 currentBobOffset;
    private Camera view;

    /// <summary>How far he looks down, degrees.</summary>
    internal float Pitch
    {
        get => verticalRotation;
        set => verticalRotation = Mathf.Clamp(value, minVerticalAngle, maxVerticalAngle);
    }

    internal float Tilt; // The body rolls over a rail.
    internal Vector3? Glass; // The binoculars he looks through. The eyes go there, and the view becomes narrow.
    private const float GlassView = DebtHunt.World.HudLook.GlassView;
    internal Pose? Bed; // He lies on the bunk: the eyes sink onto the pillow, and only the head still turns.
    internal Pose? Work; // He bends over the bench. The mouse moves his hand then, not his head.
    private Pose work;
    private float bends;
    private Pose bed;
    private float lies, heading;
    private Vector3 glass;
    private float zoom;
    private float weight, stepRoll, lean, dip, dipSpeed, breath, kick;
    private bool staleView = true;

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
        view = GetComponent<Camera>();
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

        if (Cursor.lockState == CursorLockMode.Locked && !Work.HasValue)
        {
            mouseX = Input.GetAxis("Mouse X");
            mouseY = Input.GetAxis("Mouse Y");

            verticalRotation -= mouseY * mouseSensitivity * PlayerController.LookScale * PlayerController.LookSlow;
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

        UpdateHeadBobOffset(mouseX);
        UpdateGroundLag();
        UpdateLanding();
        UpdateGlass();
        UpdateRunningView();

        float crouchY = playerController != null ? playerController.CurrentCrouchOffsetY : 0f;
        float tired = playerController != null && enableHeadBob ? 1f - playerController.StaminaNormalized : 0f;
        breath += Time.deltaTime * (1.9f + 3.4f * tired);
        float chest = Mathf.Sin(breath) * (0.0012f + 0.0055f * tired) * (enableHeadBob ? 1f : 0f);
        transform.localPosition = baseLocalPos + new Vector3(0f, crouchY + groundLag + dip + chest, 0f) + currentBobOffset + shakeOffset;
        transform.localRotation = Quaternion.Euler(verticalRotation - dip * 34f + chest * 30f, 0f, shakeRoll + stepRoll + lean + (enableHeadBob ? Tilt : 0f));

        if (zoom > 0f)
            transform.position = Vector3.Lerp(transform.position, glass, Mathf.SmoothStep(0f, 1f, zoom));
        UpdateBed();
        UpdateWork();

        if (enableEquipmentInertia)
            UpdateEquipmentInertia(mouseX, mouseY);
    }

    private void UpdateWork()
    {
        if (Work.HasValue)
            work = Work.Value;
        if (bends == 0f && !Work.HasValue)
            return;
        bends = Mathf.MoveTowards(bends, Work.HasValue ? 1f : 0f, Time.deltaTime * 3.4f);
        float w = Mathf.SmoothStep(0f, 1f, bends);
        transform.position = Vector3.Lerp(transform.position, work.position, w);
        transform.rotation = Quaternion.Slerp(transform.rotation, work.rotation, w);
    }

    private void UpdateBed()
    {
        if (lies == 0f && !Bed.HasValue)
            return;
        float yaw = transform.parent != null ? transform.parent.eulerAngles.y : 0f;
        if (Bed.HasValue)
            bed = Bed.Value;
        if (lies == 0f)
            heading = yaw;
        lies = Mathf.MoveTowards(lies, Bed.HasValue ? 1f : 0f, Time.deltaTime * 1.5f);
        float w = Mathf.SmoothStep(0f, 1f, lies);
        Quaternion head = Quaternion.Euler(Mathf.Clamp(verticalRotation * 0.5f, -25f, 25f), Mathf.Clamp(Mathf.DeltaAngle(heading, yaw) * 0.5f, -45f, 45f), 0f);
        transform.position = Vector3.Lerp(transform.position, bed.position, w);
        transform.rotation = Quaternion.Slerp(transform.rotation, bed.rotation * head, w);
    }

    private void UpdateGlass()
    {
        if (Glass.HasValue)
            glass = Glass.Value;
        if (zoom == 0f && !Glass.HasValue)
            return;
        bool lifting = Glass.HasValue && zoom < 1f;
        zoom = Mathf.MoveTowards(zoom, Glass.HasValue ? 1f : 0f, Time.deltaTime * 3.2f);
        // He looked down at the tripod when he pressed E. Through the glass he looks out over the forest.
        if (lifting)
            verticalRotation = Mathf.Lerp(verticalRotation, 2f, Mathf.SmoothStep(0f, 1f, zoom));
        PlayerController.LookSlow = Mathf.Lerp(1f, 0.24f, zoom);
        staleView = true;
    }

    private void OnDisable()
    {
        Glass = null;
        Bed = null;
        Work = null;
        zoom = lies = bends = 0f;
        staleView = true;
        PlayerController.LookSlow = 1f;
    }

    // Steps, roots and door sills: the eyes follow the feet a moment later instead of jumping.
    private float groundLag;
    private float lastFeet;

    private void UpdateGroundLag()
    {
        float feet = playerController != null ? playerController.transform.position.y : 0f;
        float jump = lastFeet - feet;
        lastFeet = feet;
        if (playerController != null && playerController.IsGrounded && !playerController.IsVaulting && Mathf.Abs(jump) < 0.6f)
            groundLag = Mathf.Clamp(groundLag + jump, -0.32f, 0.32f);
        groundLag = Mathf.Lerp(groundLag, 0f, 1f - Mathf.Exp(-13f * Time.deltaTime));
    }

    public void TriggerCameraShake(float intensity, float duration)
    {
        // One switch in the settings for everything that moves the view without the player.
        if (!enableHeadBob)
            return;

        shakeIntensity = Mathf.Max(shakeIntensity, Mathf.Clamp(intensity, 0.01f, 1.2f));
        shakeDuration = Mathf.Max(0.05f, duration);
        shakeRemaining = Mathf.Max(shakeRemaining, shakeDuration);
    }

    /// <summary>He comes down with so many metres per second.</summary>
    internal void Land(float speed)
    {
        if (!enableHeadBob)
            return;

        dipSpeed -= Mathf.Min(speed, 18f) * 0.3f;
        if (speed > 10f)
            TriggerCameraShake(0.08f + 0.25f * Mathf.InverseLerp(10f, 20f, speed), 0.4f);
    }

    // The knees give and push back.
    private void UpdateLanding()
    {
        if (dip == 0f && dipSpeed == 0f)
            return;

        float left = Mathf.Min(Time.deltaTime, 0.1f);
        while (left > 0f)
        {
            float dt = Mathf.Min(left, 0.01f);
            left -= dt;
            dipSpeed += (-160f * dip - 20f * dipSpeed) * dt;
            dip = Mathf.Clamp(dip + dipSpeed * dt, -0.4f, 0.1f);
        }
        if (Mathf.Abs(dip) < 0.0002f && Mathf.Abs(dipSpeed) < 0.002f)
            dip = dipSpeed = 0f;
    }

    // The head is lowest just after the foot has come down, and it swings over the leg that carries. The sound of the step comes from
    // the same count, so eyes and ears always agree.
    private void UpdateHeadBobOffset(float mouseX)
    {
        float dt = Time.deltaTime;
        bool walks = enableHeadBob && playerController != null && playerController.IsMovementEnabled && playerController.IsGrounded &&
            playerController.IsMoving && !playerController.IsVaulting;
        float speed = walks ? playerController.CurrentHorizontalSpeed : 0f;
        float run = Mathf.InverseLerp(4f, 7f, speed);
        bool low = walks && playerController.IsCrouching;
        weight = Mathf.MoveTowards(weight, Mathf.Clamp01(speed / 2f), 5f * dt);
        float phase = playerController != null ? playerController.Stride * Mathf.PI : 0f;
        Vector3 bob = new Vector3(
            Mathf.Sin(phase) * (low ? 0.012f : Mathf.Lerp(0.018f, 0.034f, run)),
            -Mathf.Cos(2f * phase - 0.5f) * (low ? 0.013f : Mathf.Lerp(0.023f, 0.046f, run)),
            0f) * weight;
        currentBobOffset = Vector3.Lerp(currentBobOffset, bob, 1f - Mathf.Exp(-22f * dt));
        stepRoll = Mathf.Lerp(stepRoll, Mathf.Sin(phase) * -Mathf.Lerp(0.22f, 0.75f, run) * weight, 1f - Mathf.Exp(-22f * dt));

        float into = !enableHeadBob || playerController == null || !playerController.IsMovementEnabled ? 0f :
            Mathf.Clamp(-playerController.Sidestep * 0.24f - mouseX * 0.22f * Mathf.Clamp01(speed / 4f), -2.2f, 2.2f);
        lean = Mathf.Lerp(lean, into, 1f - Mathf.Exp(-6f * dt));
    }

    // Whoever runs sees a little wider. A dead one looks through other eyes: his view is left alone.
    private void UpdateRunningView()
    {
        if (view == null || playerController == null)
            return;
        if (!playerController.IsMovementEnabled)
        {
            kick = 0f;
            staleView = true;
            return;
        }

        bool runs = enableHeadBob && playerController.IsSprinting && playerController.CurrentHorizontalSpeed > 4.6f;
        float before = kick;
        kick = Mathf.MoveTowards(kick, runs ? playerController.IsAdrenalineActive ? 7f : 4.5f : 0f, (runs ? 11f : 16f) * Time.deltaTime);
        if (kick == before && !staleView)
            return;
        staleView = false;
        view.fieldOfView = Mathf.Lerp(DebtHunt.World.CampaignProfile.Fov + kick, GlassView, Mathf.SmoothStep(0f, 1f, zoom));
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
            handHoldTransform.localPosition = handHoldBaseLocalPos + new Vector3(currentBobOffset.x * 0.55f, currentBobOffset.y * 0.45f + dip * 0.35f, 0f);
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
