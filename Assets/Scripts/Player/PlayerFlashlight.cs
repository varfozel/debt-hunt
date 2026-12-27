using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// After the camera and the hands have moved.
[DefaultExecutionOrder(210)]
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
    // The red filter: a weaker light that the wolf notices late.
    [SyncVar(hook = nameof(OnFilterChanged))] private bool filtered;
    // The wolf notices this much of the light. The weak ring around it only shows the way.
    private const float Beam = 52f, Spread = 74f;
    private static readonly Color Clear = new Color(.9f, .955f, 1f), Red = new Color(1f, .16f, .09f);
    private static Texture2D lens;
    internal Color Colour => filtered ? Red : Clear;
    private float power;
    private Quaternion wrist = Quaternion.identity;
    private bool steady;
    // Where the light leaves the lamp: set by whoever draws the hand that holds it.
    internal Transform Grip { get; set; }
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
    public float SpotAngle => Beam;
    private Vector3 Shoulder => transform.TransformPoint(-.21f, motor && motor.IsCrouching ? 1.02f : 1.47f, .26f);
    private Quaternion Aim => transform.rotation * Quaternion.Euler(aimPitch * .1f, 0, 0);
    private Vector3 Hand => Grip ? Grip.position : Shoulder;
    public Vector3 LightOrigin => IsRemote ? Shoulder : spotLight.transform.position;
    public Vector3 LightDirection => IsRemote ? Aim * Vector3.forward : spotLight.transform.forward;

    private void Awake()
    {
        ResolveSpotLight();
        power = spotLight.intensity * 5f;
        // The pipeline's shadow bias grows with the reach and the angle of a lamp. For this one it is several centimetres:
        // enough to paint black masks on faces and black bands on the hems of coats.
        spotLight.GetUniversalAdditionalLightData().usePipelineSettings = false;
        spotLight.shadowNormalBias = .1f;
        spotLight.shadowBias = .4f;
        Dress(spotLight);
        DebtHunt.World.CampaignBeam.Attach(spotLight, true);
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

        if (Input.GetKeyDown(toggleKey) && !DebtHunt.World.CampaignMenu.Open && !(TryGetComponent(out PlayerController legs) && legs.Carrying))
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
        -Mathf.Asin(Mathf.Clamp((spotLight.transform.parent ? spotLight.transform.parent : spotLight.transform).forward.y,-1f,1f)) * Mathf.Rad2Deg * 10f);

    [Command(channel = Channels.Unreliable)]
    private void CmdAim(short pitch)
    {
        if (syncedIsOn) aimPitch = (short)Mathf.Clamp((int)pitch,-900,900);
    }

    private void LateUpdate()
    {
        if (spotLight.enabled && HasLocalControl) Carry();
        else steady = false;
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
            remoteBeam.range = spotLight.range;
            remoteBeam.shadows = LightShadows.None;
            remoteBeam.enabled = false;
            Dress(remoteBeam);
            DebtHunt.World.CampaignBeam.Attach(remoteBeam, false);
        }
        var beam = remoteBeam.transform;
        beam.SetPositionAndRotation(Hand, remoteBeam.enabled
            ? Quaternion.Slerp(beam.rotation,Aim,1f-Mathf.Exp(-18f*Time.deltaTime)) : Aim);
        remoteBeam.enabled = true;
    }

    // The arm is slower than the eye, and a hand is never quite still.
    private void Carry()
    {
        Transform eye = spotLight.transform.parent;
        if (!eye) return;
        Quaternion aim = eye.rotation;
        if (!steady || Quaternion.Angle(wrist, aim) > 60f) wrist = aim;
        steady = true;
        wrist = Quaternion.Slerp(wrist, aim, 1f - Mathf.Exp(-13f * Time.deltaTime));
        float t = Time.time, pace = motor ? Mathf.Clamp01(motor.CurrentHorizontalSpeed / 7f) : 0f, step = motor ? motor.Stride * Mathf.PI : 0f;
        Quaternion sway = Quaternion.Euler(
            (Mathf.PerlinNoise(t * .6f, 3.1f) - .5f) * 1.5f + Mathf.Sin(step * 2f) * pace * .7f,
            (Mathf.PerlinNoise(7.7f, t * .5f) - .5f) * 1.7f + Mathf.Sin(step) * pace * 1.1f, 0f);
        Vector3 head = Grip ? Grip.position : eye.TransformPoint(.18f, -.12f, .15f);
        // Close to a wall the hand reaches through it. The light stays on this side.
        if (Physics.Linecast(eye.position, head, out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore))
            head = Vector3.Lerp(eye.position, wall.point, .6f);
        spotLight.transform.SetPositionAndRotation(head, wrist * sway);
        // It stutters when he is near. Whoever notices has a second more than the others.
        float fear = DebtHunt.World.CampaignScenery.Fear(transform.position);
        float want = (filtered ? power * .5f : power) * Dimmed() * (fear > 0f && Mathf.PerlinNoise(t * 9f, 1.7f) < .3f + fear * .22f ? .3f : 1f);
        if (want != burning)
            spotLight.intensity = burning = want;
    }
    private float burning, close = 1f;

    // What is close to the lamp would burn out to white. The eye narrows then, so the light does it for him.
    private float Dimmed()
    {
        Transform lamp = spotLight.transform;
        float near = Mathf.Min(Near(lamp.forward, 2.4f), Near(lamp.forward - lamp.up * .3f, 1.9f));
        // Between 1.6 and 3.6 m a thing gets no more light than at arm's length, or faces turn white there. Farther away all as before.
        float most = Mathf.Min(near * near, Near(lamp.forward, 3.6f));
        return close = Mathf.Lerp(close, Mathf.Clamp(most, .004f, 1f), 1f - Mathf.Exp(-9f * Time.deltaTime));
    }

    private float Near(Vector3 way, float reach) =>
        Physics.Raycast(spotLight.transform.position, way, out RaycastHit met, reach, ~0, QueryTriggerInteraction.Ignore) ? met.distance / reach : 1f;

    internal void Filter(bool on)
    {
        filtered = on;
        OnFilterChanged(!on, on);
    }

    private void OnFilterChanged(bool oldValue, bool newValue)
    {
        Dress(spotLight);
        Dress(remoteBeam);
    }

    private void Dress(Light lamp)
    {
        if (!lamp) return;
        lamp.type = LightType.Spot;
        lamp.spotAngle = Spread;
        lamp.innerSpotAngle = Spread - 6f;
        lamp.color = filtered ? Red : Clear;
        lamp.intensity = filtered ? power * .5f : power;
        lamp.cookie = Lens;
    }

    // What a cheap lamp throws at a wall: a hot middle, faint rings around it, a weak even glow with a sharp rim, dust on the glass.
    private static Texture2D Lens
    {
        get
        {
            if (lens) return lens;
            const int n = Points;
            lens = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "Lens", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            lens.SetPixels32(DebtHunt.World.CampaignDrafts.Take("Lens", Glass));
            lens.Apply(false, true);
            return lens;
        }
    }

    private const int Points = 256;

    // Runs on any thread.
    internal static Color32[] Glass()
    {
        const int n = Points;
        var random = new System.Random(41);
        var dust = new Vector4[26];
        for (int i = 0; i < dust.Length; i++)
            dust[i] = new Vector4((float)random.NextDouble() * 1.7f - .85f, (float)random.NextDouble() * 1.7f - .85f,
                .012f + .03f * (float)random.NextDouble(), .05f + .13f * (float)random.NextDouble());
        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + .5f) / n * 2f - 1f, v = (y + .5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                float wobble = r * (1f + .02f * Mathf.Sin(a * 3f + .7f) + .012f * Mathf.Sin(a * 7f + 2f));
                float hot = Mathf.Exp(-Mathf.Pow(wobble / .235f, 2.6f));
                float corona = .34f * Mathf.Exp(-wobble * wobble / .16f);
                float rings = .035f * Mathf.Sin(wobble * 46f) * Mathf.Clamp01((wobble - .2f) * 8f) * Mathf.Clamp01((.72f - wobble) * 5f);
                float glow = .125f + .035f * Mathf.Clamp01(1f - Mathf.Abs(wobble - .84f) / .06f);
                float light = Mathf.Max(0f, hot * .8f + corona + rings + glow * (.92f + .16f * Mathf.PerlinNoise(u * 2.6f + 9f, v * 2.6f + 4f)));
                light *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.87f, .93f, wobble));
                foreach (Vector4 d in dust)
                {
                    float q = ((u - d.x) * (u - d.x) + (v - d.y) * (v - d.y)) / (d.z * d.z);
                    if (q < 6f) light *= 1f - d.w * Mathf.Exp(-q);
                }
                light = Mathf.Clamp01(light);
                float warm = Mathf.Clamp01(hot + corona);
                pixels[y * n + x] = new Color(light * Mathf.Lerp(.9f, 1f, warm), light * Mathf.Lerp(.95f, .985f, warm), light * Mathf.Lerp(1f, .93f, warm), light);
            }
        for (int i = 0; i < n; i++)
            pixels[i] = pixels[(n - 1) * n + i] = pixels[i * n] = pixels[i * n + n - 1] = new Color32(0, 0, 0, 0);
        return pixels;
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
