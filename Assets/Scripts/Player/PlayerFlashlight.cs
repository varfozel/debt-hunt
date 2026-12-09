using System;
using UnityEngine;

public class PlayerFlashlight : MonoBehaviour
{
    public static PlayerFlashlight LocalFlashlight { get; private set; }

    [Header("Light Reference")]
    [SerializeField] private Light spotLight;
    [SerializeField] private bool startOn = false;

    [Header("Controls & Noise")]
    [SerializeField] private KeyCode toggleKey = KeyCode.F;
    [SerializeField] private float toggleNoiseRadius = 3f;

    [Header("Audio (Optional)")]
    [SerializeField] private AudioSource clickAudioSource;
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private bool synthesizeClickIfMissing = true;

    public event Action<bool> OnFlashlightToggled;

    private bool isOn;
    private bool controlEnabled = true;
    private AudioClip generatedClickClip;

    // Public properties for Stage 4 Werewolf AI light sensor
    public bool IsOn => isOn && spotLight != null && spotLight.enabled;
    public float LightRange => spotLight != null ? spotLight.range : 0f;
    public float SpotAngle => spotLight != null ? spotLight.spotAngle : 0f;
    public Vector3 LightOrigin => spotLight != null ? spotLight.transform.position : transform.position;
    public Vector3 LightDirection => spotLight != null ? spotLight.transform.forward : transform.forward;

    private void Awake()
    {
        ResolveSpotLight();
        EnsureClickAudio();
    }

    private void OnEnable()
    {
        if (LocalFlashlight == null)
            LocalFlashlight = this;
    }

    private void OnDisable()
    {
        if (LocalFlashlight == this)
            LocalFlashlight = null;
    }

    private void Start()
    {
        isOn = startOn;
        ApplyLightState();
    }

    private void Update()
    {
        if (!controlEnabled)
            return;

        if (Input.GetKeyDown(toggleKey))
            Toggle();
    }

    public void Toggle()
    {
        SetOn(!isOn, emitNoiseAndLog: true);
    }

    public void SetOn(bool state, bool emitNoiseAndLog = true)
    {
        isOn = state;
        ApplyLightState();

        if (emitNoiseAndLog)
        {
            PlayClickSound();
            NoiseSystem.EmitNoise(LightOrigin, toggleNoiseRadius, "FlashlightClick");
            Debug.Log($"[PlayerFlashlight] *Клац* Ліхтарик {(isOn ? "УВІМКНЕНО" : "ВИМКНЕНО")} (шум {toggleNoiseRadius:F0} м).", this);
        }

        OnFlashlightToggled?.Invoke(IsOn);
    }

    public void ForceOff()
    {
        if (!isOn && (spotLight == null || !spotLight.enabled))
            return;

        SetOn(false, emitNoiseAndLog: false);
    }

    public void SetControlEnabled(bool enabled)
    {
        controlEnabled = enabled;
        if (!enabled)
            ForceOff();
    }

    /// <summary>
    /// Helper for AI sensors: checks if a world point lies inside the active flashlight cone and range.
    /// </summary>
    public bool IsPointInLightCone(Vector3 worldPoint)
    {
        if (!IsOn)
            return false;

        Vector3 toPoint = worldPoint - LightOrigin;
        float dist = toPoint.magnitude;
        if (dist > LightRange || dist < 0.001f)
            return false;

        float halfAngle = SpotAngle * 0.5f;
        float angle = Vector3.Angle(LightDirection, toPoint / dist);
        return angle <= halfAngle;
    }

    private void ApplyLightState()
    {
        if (spotLight != null)
            spotLight.enabled = isOn;
    }

    private void ResolveSpotLight()
    {
        if (spotLight != null)
            return;

        Light[] childLights = GetComponentsInChildren<Light>(true);
        for (int i = 0; i < childLights.Length; i++)
        {
            if (childLights[i] != null && childLights[i].type == LightType.Spot)
            {
                spotLight = childLights[i];
                return;
            }
        }

        // Auto-create a Spot Light on the player's camera if none exists yet
        Camera cam = GetComponentInChildren<Camera>();
        Transform parent = cam != null ? cam.transform : transform;

        GameObject lightObj = new GameObject("PlayerFlashlight_SpotLight");
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = new Vector3(0.18f, -0.10f, 0.15f);
        lightObj.transform.localRotation = Quaternion.identity;

        spotLight = lightObj.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 28f;
        spotLight.spotAngle = 52f;
        spotLight.intensity = 18f;
        spotLight.color = new Color(1.0f, 0.96f, 0.88f);
        spotLight.shadows = LightShadows.Soft;
    }

    private void EnsureClickAudio()
    {
        if (clickAudioSource == null)
            clickAudioSource = GetComponent<AudioSource>();

        if (clickAudioSource == null && (clickClip != null || synthesizeClickIfMissing))
        {
            clickAudioSource = gameObject.AddComponent<AudioSource>();
            clickAudioSource.playOnAwake = false;
            clickAudioSource.spatialBlend = 0f;
            clickAudioSource.volume = 0.45f;
        }

        if (clickClip == null && synthesizeClickIfMissing)
            generatedClickClip = CreateClickAudioClip();
    }

    private void PlayClickSound()
    {
        if (clickAudioSource == null)
            return;

        AudioClip clipToPlay = clickClip != null ? clickClip : generatedClickClip;
        if (clipToPlay != null)
            clickAudioSource.PlayOneShot(clipToPlay);
    }

    private static AudioClip CreateClickAudioClip()
    {
        const int sampleRate = 22050;
        const int sampleCount = 550; // ~25ms crisp mechanical click
        float[] data = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float envelope = Mathf.Pow(1f - t, 3.5f);
            float wave = Mathf.Sin(2f * Mathf.PI * 1650f * (i / (float)sampleRate)) * 0.6f
                       + Mathf.Sin(2f * Mathf.PI * 3400f * (i / (float)sampleRate)) * 0.4f;
            data[i] = wave * envelope * 0.5f;
        }

        AudioClip clip = AudioClip.Create("FlashlightClick_Synth", sampleCount, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
