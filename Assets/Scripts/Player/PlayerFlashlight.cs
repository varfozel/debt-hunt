using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class PlayerFlashlight : NetworkBehaviour
{
    public static PlayerFlashlight LocalFlashlight { get; private set; }
    public static readonly List<PlayerFlashlight> AllFlashlights = new List<PlayerFlashlight>();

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

    [SyncVar(hook = nameof(OnSyncedIsOnChanged))]
    private bool syncedIsOn;
    [SyncVar] private short aimPitch;
    private Light remoteBeam;
    private PlayerController motor;
    private PlayerHealth health;
    private float nextAim, refreshAim;
    private short sentPitch;
    private bool IsRemote => IsNetworkActive && !isLocalPlayer && !isOwned;

    private bool localIsOn;
    private bool controlEnabled = true;
    private AudioClip generatedClickClip;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public bool IsOn => IsNetworkActive ? syncedIsOn : localIsOn && spotLight && spotLight.enabled;
    public float LightRange => spotLight != null ? spotLight.range : 0f;
    public float SpotAngle => spotLight != null ? spotLight.spotAngle : 0f;
    private Vector3 Shoulder => transform.TransformPoint(-.21f, motor && motor.IsCrouching ? 1.02f : 1.47f, .26f);
    private Quaternion Aim => transform.rotation * Quaternion.Euler(aimPitch * .1f, 0, 0);
    public Vector3 LightOrigin => IsRemote ? Shoulder : spotLight.transform.position;
    public Vector3 LightDirection => IsRemote ? Aim * Vector3.forward : spotLight.transform.forward;

    private void Awake()
    {
        ResolveSpotLight();
        motor = GetComponent<PlayerController>();
        health = GetComponent<PlayerHealth>();
        EnsureClickAudio();
    }

    private void OnEnable()
    {
        if (!AllFlashlights.Contains(this))
            AllFlashlights.Add(this);

        if (!IsNetworkActive && LocalFlashlight == null)
            LocalFlashlight = this;
    }

    private void OnDisable()
    {
        AllFlashlights.Remove(this);

        if (LocalFlashlight == this)
            LocalFlashlight = null;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        syncedIsOn = startOn;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        localIsOn = syncedIsOn;
        ApplyLightState(localIsOn);
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        LocalFlashlight = this;
        ApplyLightState(syncedIsOn);
    }

    public override void OnStopLocalPlayer()
    {
        if (LocalFlashlight == this)
            LocalFlashlight = null;
        base.OnStopLocalPlayer();
    }

    private bool offlineLightSet;

    private void Start()
    {
        if (!IsNetworkActive && !offlineLightSet)
        {
            localIsOn = startOn;
            ApplyLightState(localIsOn);
        }
    }

    private void Update()
    {
        if (!HasLocalControl || !controlEnabled)
            return;

        if (Input.GetKeyDown(toggleKey))
            Toggle();
    }

    public void Toggle()
    {
        bool targetState = !(IsNetworkActive ? syncedIsOn : localIsOn);
        SetOn(targetState, emitNoiseAndLog: true);
    }

    public void SetOn(bool state, bool emitNoiseAndLog = true)
    {
        if (IsNetworkActive)
        {
            if (isServer)
                ApplyServerFlashlightState(state, emitNoiseAndLog);
            else if (isLocalPlayer)
                CmdSetFlashlight(state, emitNoiseAndLog, ReadPitch());
            return;
        }

        offlineLightSet = true;
        localIsOn = state;
        ApplyLightState(localIsOn);

        if (emitNoiseAndLog)
        {
            PlayClickSound();
            NoiseSystem.EmitNoise(LightOrigin, toggleNoiseRadius, "FlashlightClick");
            Debug.Log($"[PlayerFlashlight] *Клац* Ліхтарик {(localIsOn ? "УВІМКНЕНО" : "ВИМКНЕНО")} (шум {toggleNoiseRadius:F0} м).", this);
        }

        OnFlashlightToggled?.Invoke(IsOn);
    }

    [Command]
    private void CmdSetFlashlight(bool state, bool emitNoiseAndLog, short pitch)
    {
        if (state && health && health.IsDead) return;
        aimPitch = (short)Mathf.Clamp((int)pitch,-900,900);
        ApplyServerFlashlightState(state, emitNoiseAndLog);
    }

    private short ReadPitch() => (short)Mathf.RoundToInt(
        -Mathf.Asin(Mathf.Clamp(spotLight.transform.forward.y,-1f,1f)) * Mathf.Rad2Deg * 10f);

    [Command(channel = Channels.Unreliable)]
    private void CmdAim(short pitch)
    {
        if (syncedIsOn) aimPitch = (short)Mathf.Clamp((int)pitch,-900,900);
    }

    private void LateUpdate()
    {
        if (!IsNetworkActive || !syncedIsOn) return;
        if (isLocalPlayer)
        {
            // NetworkTransform already carries yaw. Refresh a stationary aim after packet loss.
            if (Time.unscaledTime < nextAim) return;
            nextAim = Time.unscaledTime + .08334f;
            short pitch = ReadPitch();
            if (Mathf.Abs(pitch-sentPitch)<5 && Time.unscaledTime < refreshAim) return;
            sentPitch = pitch;
            refreshAim = Time.unscaledTime + .5f;
            if (isServer) aimPitch = pitch;
            else CmdAim(pitch);
            return;
        }
        if (!isClient || !IsRemote) return;
        if (!remoteBeam)
        {
            var mount = new GameObject("ThirdPersonFlashlight");
            mount.transform.SetParent(transform.Find("Visual") ?? transform,false);
            remoteBeam = mount.AddComponent<Light>();
            remoteBeam.type = LightType.Spot;
            remoteBeam.color = spotLight.color;
            remoteBeam.intensity = spotLight.intensity;
            remoteBeam.range = spotLight.range;
            remoteBeam.spotAngle = spotLight.spotAngle;
            remoteBeam.innerSpotAngle = spotLight.innerSpotAngle;
            remoteBeam.shadows = LightShadows.None;
            remoteBeam.enabled = false;
        }
        var beam = remoteBeam.transform;
        beam.SetPositionAndRotation(Shoulder, remoteBeam.enabled
            ? Quaternion.Slerp(beam.rotation,Aim,1f-Mathf.Exp(-18f*Time.deltaTime)) : Aim);
        remoteBeam.enabled = true;
    }

    private void ApplyServerFlashlightState(bool state, bool emitNoiseAndLog)
    {
        if (state && isLocalPlayer) aimPitch = ReadPitch();
        syncedIsOn = state;
        ApplyLightState(state);

        if (emitNoiseAndLog)
        {
            NoiseSystem.EmitNoise(LightOrigin, toggleNoiseRadius, "FlashlightClick");
            RpcPlayClickFeedback(state);
        }
    }

    [ClientRpc]
    private void RpcPlayClickFeedback(bool state)
    {
        PlayClickSound();
        if (isLocalPlayer && !isServer)
            NoiseSystem.EmitNoise(LightOrigin, toggleNoiseRadius, "FlashlightClick");
    }

    private void OnSyncedIsOnChanged(bool oldValue, bool newValue)
    {
        localIsOn = newValue;
        ApplyLightState(newValue);
        OnFlashlightToggled?.Invoke(IsOn);
    }

    public void ForceOff()
    {
        SetOn(false, emitNoiseAndLog: false);
    }

    public void SetControlEnabled(bool enabled)
    {
        controlEnabled = enabled;
        if (!enabled)
            ForceOff();
    }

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

    private void ApplyLightState(bool state)
    {
        if (spotLight != null)
            spotLight.enabled = state && !IsRemote;
        if (remoteBeam && (!state || !IsRemote)) remoteBeam.enabled = false;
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

        Camera cam = GetComponentInChildren<Camera>(true);
        Transform parent = cam != null ? cam.transform : transform;

        GameObject lightObj = new GameObject("PlayerFlashlight_SpotLight");
        lightObj.transform.SetParent(parent, false);
        lightObj.transform.localPosition = new Vector3(0.18f, -0.10f, 0.15f);
        lightObj.transform.localRotation = Quaternion.identity;

        spotLight = lightObj.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 38f;
        spotLight.spotAngle = 52f;
        spotLight.intensity = 30f;
        spotLight.color = new Color(0.867f, 0.949f, 1.0f); // #DDF2FF cold white-blue flashlight contrasting with warm amber #FF9B3D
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
            clickAudioSource.spatialBlend = 0.6f;
            clickAudioSource.volume = 0.45f;
        }

        if (clickClip == null && synthesizeClickIfMissing)
            generatedClickClip = CreateClickAudioClip();
    }

    private void PlayClickSound()
    {
        if (clickAudioSource == null)
            return;

        AudioClip clipToPlay = clickClip != null
            ? clickClip
            : (GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.flashlightClickClip != null
                ? GameAudioLibrary.Instance.flashlightClickClip
                : generatedClickClip);
        if (clipToPlay != null)
            clickAudioSource.PlayOneShot(clipToPlay);
    }

    private static AudioClip CreateClickAudioClip()
    {
        const int sampleRate = 22050;
        const int sampleCount = 550;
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
