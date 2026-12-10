using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dynamically drives URP Global Volume Vignette & Color Adjustments based on local player health
/// (intensifying vignette with a subtle heartbeat pulse at 1 heart) and ensures post-processing is enabled on active cameras.
/// </summary>
[RequireComponent(typeof(Volume))]
public class AtmospherePostProcessController : MonoBehaviour
{
    [Header("Volume Reference")]
    [SerializeField] private Volume globalVolume;

    [Header("Vignette Settings")]
    [SerializeField] private float normalVignetteIntensity = 0.25f;
    [SerializeField] private Color normalVignetteColor = new Color(0.02f, 0.05f, 0.07f, 1f);

    [SerializeField] private float lowHealthVignetteBase = 0.45f;
    [SerializeField] private float lowHealthPulseAmplitude = 0.06f;
    [SerializeField] private float lowHealthPulseSpeed = 3.2f;
    [SerializeField] private Color lowHealthVignetteColor = new Color(0.32f, 0.03f, 0.04f, 1f);

    [SerializeField] private float deadVignetteIntensity = 0.62f;
    [SerializeField] private float transitionSpeed = 4.5f;

    [Header("Color Adjustments (Low Health / Death)")]
    [SerializeField] private float normalSaturation = -8f;
    [SerializeField] private float lowHealthSaturation = -18f;
    [SerializeField] private float deadSaturation = -65f;

    private Vignette vignetteOverride;
    private ColorAdjustments colorAdjustmentsOverride;
    private float cameraCheckTimer;

    private void Awake()
    {
        if (globalVolume == null)
            globalVolume = GetComponent<Volume>();

        CacheOverrides();
    }

    private void Start()
    {
        EnsureMainCameraPostProcessing();
    }

    private void Update()
    {
        cameraCheckTimer -= Time.deltaTime;
        if (cameraCheckTimer <= 0f)
        {
            cameraCheckTimer = 1.5f;
            EnsureMainCameraPostProcessing();
        }

        if (vignetteOverride == null && globalVolume != null)
            CacheOverrides();

        if (vignetteOverride == null)
            return;

        PlayerHealth localPlayer = PlayerHealth.LocalPlayer;
        bool isDead = localPlayer != null && localPlayer.IsDead;
        bool isLowHealth = localPlayer != null && !isDead && localPlayer.CurrentHearts <= 1;

        float targetIntensity = normalVignetteIntensity;
        Color targetColor = normalVignetteColor;
        float targetSaturation = normalSaturation;

        if (isDead)
        {
            targetIntensity = deadVignetteIntensity;
            targetColor = lowHealthVignetteColor;
            targetSaturation = deadSaturation;
        }
        else if (isLowHealth)
        {
            float pulse = (Mathf.Sin(Time.time * lowHealthPulseSpeed) * 0.5f + 0.5f) * lowHealthPulseAmplitude;
            targetIntensity = lowHealthVignetteBase + pulse;
            targetColor = lowHealthVignetteColor;
            targetSaturation = lowHealthSaturation;
        }

        float lerpT = 1f - Mathf.Exp(-transitionSpeed * Time.deltaTime);
        vignetteOverride.intensity.value = Mathf.Lerp(vignetteOverride.intensity.value, targetIntensity, lerpT);
        vignetteOverride.color.value = Color.Lerp(vignetteOverride.color.value, targetColor, lerpT);

        if (colorAdjustmentsOverride != null)
            colorAdjustmentsOverride.saturation.value = Mathf.Lerp(colorAdjustmentsOverride.saturation.value, targetSaturation, lerpT);
    }

    private void CacheOverrides()
    {
        if (globalVolume == null)
            return;

        // Access .profile at runtime to instantiate a safe runtime copy so we don't mutate the project asset during Play Mode
        VolumeProfile profile = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
        if (profile == null)
            return;

        profile.TryGet(out vignetteOverride);
        profile.TryGet(out colorAdjustmentsOverride);
    }

    private static void EnsureMainCameraPostProcessing()
    {
        Camera mainCam = Camera.main;
        if (mainCam == null)
            return;

        UniversalAdditionalCameraData camData = mainCam.GetUniversalAdditionalCameraData();
        if (camData != null && !camData.renderPostProcessing)
            camData.renderPostProcessing = true;
    }
}
