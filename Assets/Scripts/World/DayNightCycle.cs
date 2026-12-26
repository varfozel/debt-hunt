using System;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;

public class DayNightCycle : NetworkBehaviour
{
    public static DayNightCycle Active { get; private set; }

    [Serializable]
    public struct DayPhaseSchedule
    {
        public float dayDurationSeconds;
        public float nightDurationSeconds;

        public DayPhaseSchedule(float daySeconds, float nightSeconds)
        {
            dayDurationSeconds = daySeconds;
            nightDurationSeconds = nightSeconds;
        }
    }

    [Header("Schedule (6 Days, see CampaignRules)")]
    [SerializeField] private DayPhaseSchedule[] daySchedules = RuleSchedules();

    private static DayPhaseSchedule[] RuleSchedules()
    {
        var all = new DayPhaseSchedule[DebtHunt.World.CampaignRules.Nights];
        for (int i = 0; i < all.Length; i++)
            all[i] = new DayPhaseSchedule(DebtHunt.World.CampaignRules.DayLength(i + 1), DebtHunt.World.CampaignRules.NightLength(i + 1));
        return all;
    }

    [SerializeField] [Min(0.1f)] private float timeScaleMultiplier = 1f;
    [SerializeField] private bool loopAfterFinalDayIfEndless = true;

    [Header("Debug / Testing Hotkeys")]
    [SerializeField] private bool enableDebugHotkeys = true;
    [SerializeField] private KeyCode forceNightKey = KeyCode.N;
    [SerializeField] private KeyCode forceNextDayKey = KeyCode.M;

    [Header("Directional Light")]
    [SerializeField] private Light directionalLight;
    [SerializeField] private float sunYaw = -35f;
    [SerializeField] private float sunrisePitch = 20f;
    [SerializeField] private float noonPitch = 56f;
    [SerializeField] private float duskPitch = 7f;
    [SerializeField] private float moonPitch = 26f;

    [Header("Light Colors & Intensities (Day / Dusk / Night)")]
    [SerializeField] private Color dayLightColor = new Color(0.784f, 0.863f, 0.890f);      // #C8DCE3 cool-grey overcast daylight
    [SerializeField] private Color duskLightColor = new Color(0.478f, 0.580f, 0.639f);     // #7A94A3 cold twilight
    [SerializeField] private Color nightLightColor = new Color(0.227f, 0.361f, 0.459f);    // #3A5C75 cold moonlight
    [SerializeField] private float dayMinIntensity = 1.12f;                                // 1.1-1.3 daytime range
    [SerializeField] private float dayMaxIntensity = 1.26f;
    [SerializeField] private float duskIntensity = 0.45f;
    [SerializeField] private float nightIntensity = 0.12f;

    [Header("Ambient Lighting (#5E7882 Day -> #0A161E Night)")]
    [SerializeField] private bool controlAmbientLight = true;
    [SerializeField] private Color dayAmbientColor = new Color(0.369f, 0.471f, 0.510f);    // #5E7882
    [SerializeField] private Color duskAmbientColor = new Color(0.173f, 0.263f, 0.302f);   // #2C434D
    [SerializeField] private Color nightAmbientColor = new Color(0.039f, 0.086f, 0.118f);  // #0A161E
    [SerializeField] private float dayReflectionIntensity = 0.65f;
    [SerializeField] private float nightReflectionIntensity = 0.12f;

    [Header("Skybox Control (0.85 Day -> 0.42 Dusk -> 0.15 Night)")]
    [SerializeField] private Material customSkyboxMaterial;
    [SerializeField] private float daySkyboxExposure = 0.85f;
    [SerializeField] private float duskSkyboxExposure = 0.42f;
    [SerializeField] private float nightSkyboxExposure = 0.15f;
    [SerializeField] private Color daySkyTint = new Color(0.55f, 0.68f, 0.73f);            // Bright overcast cool-grey sky (never black!)
    [SerializeField] private Color duskSkyTint = new Color(0.24f, 0.37f, 0.43f);
    [SerializeField] private Color nightSkyTint = new Color(0.08f, 0.16f, 0.22f);

    [Header("ExponentialSquared Fog (#4A6973 0.015 Day -> #27414B 0.025 Dusk -> #0F222B 0.042 Night)")]
    [SerializeField] private bool controlFog = true;
    [SerializeField] private Color dayFogColor = new Color(0.290f, 0.412f, 0.451f);        // #4A6973
    [SerializeField] private Color duskFogColor = new Color(0.153f, 0.255f, 0.294f);       // #27414B
    [SerializeField] private Color nightFogColor = new Color(0.059f, 0.133f, 0.169f);      // #0F222B
    [SerializeField] private float dayFogDensity = 0.015f;
    [SerializeField] private float duskFogDensity = 0.025f;
    [SerializeField] private float nightFogDensity = 0.042f;

    public event Action<int> OnDayStarted;
    public event Action<int> OnNightStarted;
    public event Action OnFinalNightEnded;

    [SyncVar(hook = nameof(OnSyncedDayChanged))]
    private int syncedCurrentDay = 1;

    [SyncVar(hook = nameof(OnSyncedNightChanged))]
    private bool syncedIsNight;

    [SyncVar(hook = nameof(OnSyncedPermNightChanged))]
    private bool syncedIsPermanentNight;

    [SyncVar]
    private float syncedPhaseTimeRemaining = 420f;

    [SyncVar]
    private float syncedPhaseProgress;

    private int currentDay = 1;
    private bool isNight = false;
    private float phaseElapsed = 0f;
    private float currentPhaseDuration = 420f;
    private bool isPaused = false;
    internal float MoreNight { get; set; } // Seconds more for every night, by a clause. The same on every machine.
    internal float Haste = 1f; // Hours that nobody is awake for run faster.
    private bool isCycleFinished = false;
    private bool isEndlessMode = false;
    private bool isPermanentNight = false;
    private float netSyncTimer;
    private Material runtimeSkyboxInstance;

    private static readonly int ExposureProp = Shader.PropertyToID("_Exposure");
    private static readonly int SkyTintProp = Shader.PropertyToID("_SkyTint");
    private static readonly int GroundColorProp = Shader.PropertyToID("_GroundColor");
    private static readonly int AtmosphereThicknessProp = Shader.PropertyToID("_AtmosphereThickness");
    private static readonly int SunSizeProp = Shader.PropertyToID("_SunSize");

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool IsAuthoritative => !IsNetworkActive || isServer;

    public int CurrentDay => IsNetworkActive ? syncedCurrentDay : currentDay;
    public int TotalDays => daySchedules != null && daySchedules.Length > 0 ? daySchedules.Length : 6;
    public bool IsNight => IsNetworkActive ? syncedIsNight : isNight;
    public bool IsPermanentNight => IsNetworkActive ? syncedIsPermanentNight : isPermanentNight;
    // A guest is not told. He sees that the seconds, which come five times a second, do not come any more.
    public bool IsPaused => IsAuthoritative ? isPaused : Time.unscaledTime > heardAt + 1.2f;
    private float heardAt, heardTime = -1f;
    public bool IsCycleFinished => isCycleFinished;
    public float CurrentPhaseDuration => IsAuthoritative ? currentPhaseDuration :
        CurrentDay > TotalDays ? currentPhaseDuration : IsNight ? GetScheduleForDay(CurrentDay).nightDurationSeconds : GetScheduleForDay(CurrentDay).dayDurationSeconds;
    public float PhaseTimeRemaining => IsNetworkActive ? Mathf.Max(0f, syncedPhaseTimeRemaining) : Mathf.Max(0f, currentPhaseDuration - phaseElapsed);
    public float PhaseProgress => IsNetworkActive ? syncedPhaseProgress : (currentPhaseDuration > 0.001f ? Mathf.Clamp01(phaseElapsed / currentPhaseDuration) : 1f);

    /// <summary>
    /// Resets all serialized phase colors, intensities, skybox exposures, and fog densities to the canonical
    /// Day (#C8DCE3 / #4A6973 0.015), Dusk (0.45 / #27414B 0.025), and Night (#3A5C75 0.12 / #0F222B 0.042) preset.
    /// </summary>
    public void ApplyCanonicalPhasePreset(Light sunLight = null, Material skyboxMat = null)
    {
        if (sunLight != null)
            directionalLight = sunLight;
        if (skyboxMat != null)
            customSkyboxMaterial = skyboxMat;

        sunrisePitch = 20f;
        noonPitch = 56f;
        duskPitch = 7f;
        moonPitch = 26f;

        dayLightColor = new Color(0.784f, 0.863f, 0.890f);      // #C8DCE3
        duskLightColor = new Color(0.478f, 0.580f, 0.639f);     // #7A94A3
        nightLightColor = new Color(0.227f, 0.361f, 0.459f);    // #3A5C75
        dayMinIntensity = 1.12f;
        dayMaxIntensity = 1.26f;
        duskIntensity = 0.45f;
        nightIntensity = 0.12f;

        controlAmbientLight = true;
        dayAmbientColor = new Color(0.369f, 0.471f, 0.510f);    // #5E7882
        duskAmbientColor = new Color(0.173f, 0.263f, 0.302f);   // #2C434D
        nightAmbientColor = new Color(0.039f, 0.086f, 0.118f);  // #0A161E
        dayReflectionIntensity = 0.65f;
        nightReflectionIntensity = 0.12f;

        daySkyboxExposure = 0.85f;
        duskSkyboxExposure = 0.42f;
        nightSkyboxExposure = 0.15f;
        daySkyTint = new Color(0.55f, 0.68f, 0.73f);
        duskSkyTint = new Color(0.24f, 0.37f, 0.43f);
        nightSkyTint = new Color(0.08f, 0.16f, 0.22f);

        controlFog = true;
        dayFogColor = new Color(0.290f, 0.412f, 0.451f);        // #4A6973
        duskFogColor = new Color(0.153f, 0.255f, 0.294f);       // #27414B
        nightFogColor = new Color(0.059f, 0.133f, 0.169f);      // #0F222B
        dayFogDensity = 0.015f;
        duskFogDensity = 0.025f;
        nightFogDensity = 0.042f;
    }

    // Opt-in for scenes with an authored daytime light rig. Fullscene keeps its preset.
    private bool useSceneDay;
    private Color sky, horizon, ground;
    public void CaptureSceneDay(Light sun)
    {
        useSceneDay = true;
        directionalLight = sun;
        sunYaw = sun.transform.eulerAngles.y;
        sunrisePitch = sun.transform.eulerAngles.x;
        dayLightColor = sun.color;
        dayMinIntensity = sun.intensity;
        dayMaxIntensity = sun.intensity * 1.12f;
        sky = RenderSettings.ambientSkyColor;
        horizon = RenderSettings.ambientEquatorColor;
        ground = RenderSettings.ambientGroundColor;
        dayAmbientColor = sky;
        dayReflectionIntensity = RenderSettings.reflectionIntensity;
        dayFogDensity = RenderSettings.fog ? RenderSettings.fogDensity : 0;
        dayFogColor = RenderSettings.fogColor;
        var material = RenderSettings.skybox;
        if (material && material.HasProperty(ExposureProp)) daySkyboxExposure = material.GetFloat(ExposureProp);
        if (material && material.HasProperty(SkyTintProp)) daySkyTint = material.GetColor(SkyTintProp);
    }

    private void Awake()
    {
        if (Active == null)
            Active = this;

        EnsureDefaultSchedules();
        ResolveDirectionalLight();
        EnsureRuntimeSkyboxInstance();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        BeginDay(1);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!isServer)
        {
            currentDay = syncedCurrentDay;
            isNight = syncedIsNight;
            isPermanentNight = syncedIsPermanentNight;
            UpdateLighting(syncedPhaseProgress);
        }
    }

    private void OnDestroy()
    {
        if (Active == this)
            Active = null;

        if (runtimeSkyboxInstance != null)
            Destroy(runtimeSkyboxInstance);
    }

    private void Start()
    {
        if (!IsNetworkActive && !restored)
            BeginDay(1);
    }

    private void Update()
    {
        HandleDebugHotkeys();

        if (!IsAuthoritative)
        {
            if (heardTime != syncedPhaseTimeRemaining) { heardTime = syncedPhaseTimeRemaining; heardAt = Time.unscaledTime; }
            UpdateLighting(syncedPhaseProgress);
            return;
        }

        if (isPaused || isCycleFinished || isPermanentNight)
        {
            // Weather is laid over these values every frame.
            if (DebtHunt.World.CampaignState.Active != null)
                UpdateLighting(isPermanentNight ? 0.5f : PhaseProgress);
            return;
        }

        phaseElapsed += Time.deltaTime * timeScaleMultiplier * Haste;
        float progress = currentPhaseDuration > 0.001f ? Mathf.Clamp01(phaseElapsed / currentPhaseDuration) : 1f;
        UpdateLighting(progress);

        if (IsNetworkActive)
        {
            netSyncTimer -= Time.deltaTime;
            if (netSyncTimer <= 0f)
            {
                netSyncTimer = 0.2f;
                syncedPhaseTimeRemaining = Mathf.Max(0f, currentPhaseDuration - phaseElapsed);
                syncedPhaseProgress = progress;
            }
        }

        if (phaseElapsed >= currentPhaseDuration)
            AdvancePhase();
    }

    private void HandleDebugHotkeys()
    {
        if (!Application.isEditor || !enableDebugHotkeys || !IsAuthoritative || DebtHunt.World.CampaignState.Active != null)
            return;

        if (forceNightKey != KeyCode.None && Input.GetKeyDown(forceNightKey))
            ForceStartNight();
        else if (forceNextDayKey != KeyCode.None && Input.GetKeyDown(forceNextDayKey))
            ForceStartNextDay();
    }

    [ContextMenu("Force Start Night")]
    public void ForceStartNight()
    {
        if (IsNetworkActive && !isServer)
        {
            CmdForceStartNight();
            return;
        }

        isCycleFinished = false;
        isPaused = false;
        BeginNight();
        Debug.Log($"[DayNightCycle][Debug] Примусово викликано Ніч {currentDay}!", this);
    }

    [Command(requiresAuthority = false)]
    private void CmdForceStartNight()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ForceStartNight();
    }

    [ContextMenu("Force Next Day")]
    public void ForceStartNextDay()
    {
        if (IsNetworkActive && !isServer)
        {
            CmdForceStartNextDay();
            return;
        }

        isCycleFinished = false;
        isPaused = false;
        isPermanentNight = false;
        if (IsNetworkActive)
            syncedIsPermanentNight = false;

        BeginDay(currentDay + 1);
        Debug.Log($"[DayNightCycle][Debug] Примусово викликано День {currentDay}!", this);
    }

    [Command(requiresAuthority = false)]
    private void CmdForceStartNextDay()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ForceStartNextDay();
    }

    public void SetPaused(bool paused)
    {
        isPaused = paused;
    }

    public void EnableEndlessMode()
    {
        isEndlessMode = true;
        isCycleFinished = false;
        isPaused = false;
    }

    public void EnterPermanentNight()
    {
        if (IsNetworkActive && !isServer)
            return;

        isEndlessMode = true;
        isCycleFinished = false;
        isPaused = false;
        isPermanentNight = true;

        bool wasNight = isNight;
        isNight = true;
        phaseElapsed = currentPhaseDuration * 0.5f;

        if (IsNetworkActive)
        {
            syncedIsPermanentNight = true;
            syncedIsNight = true;
            syncedPhaseProgress = 0.5f;
        }

        UpdateLighting(0.5f);
        Debug.LogWarning("[DayNightCycle] Увімкнено ПОСТІЙНУ НІЧ для фінального полювання!", this);

        if (!wasNight)
            OnNightStarted?.Invoke(currentDay);
    }

    public string GetFormattedTimeRemaining()
    {
        if (IsPermanentNight)
            return "ENDLESS NIGHT";

        int totalSeconds = Mathf.CeilToInt(PhaseTimeRemaining);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes:00}:{seconds:00}";
    }

    bool restored;
    // The campaign has one more morning after the last night: the collector's.
    internal bool lastMorning;
    private int LastDay => TotalDays + (lastMorning ? 1 : 0);

    // Everyone is dead. Nobody has to watch the rest of the night.
    internal void SkipToDawn()
    {
        if ((IsNetworkActive && !isServer) || isPermanentNight || isCycleFinished || currentDay >= LastDay) return;
        BeginDay(currentDay + 1);
    }

    // Everyone died by day.
    internal void SkipToDusk()
    {
        if ((IsNetworkActive && !isServer) || isPermanentNight || isCycleFinished || isNight) return;
        BeginNight();
    }

    // Hours that nobody sees. The day or the night does not end by it, that is what the two above are for.
    internal void Advance(float seconds)
    {
        if (IsNetworkActive && !isServer) return;
        phaseElapsed = Mathf.Clamp(phaseElapsed + seconds, 0f, Mathf.Max(0f, currentPhaseDuration - 0.01f));
        if (!isServer) return;
        syncedPhaseTimeRemaining = currentPhaseDuration - phaseElapsed;
        syncedPhaseProgress = Mathf.Clamp01(phaseElapsed / currentPhaseDuration);
    }

    internal void RestoreCampaign(DebtHunt.World.WorldCampaign save)
    {
        if (IsNetworkActive && !isServer) return;
        restored=true;
        BeginDay(Mathf.Clamp(save.day,1,LastDay));
        if (save.permanent) { EnterPermanentNight(); return; }
        if (save.night) BeginNight();
        phaseElapsed=Mathf.Clamp01(save.progress)*currentPhaseDuration;
        if (isServer)
        {
            syncedPhaseProgress=Mathf.Clamp01(save.progress);
            syncedPhaseTimeRemaining=currentPhaseDuration-phaseElapsed;
        }
        UpdateLighting(Mathf.Clamp01(save.progress));
    }

    private void BeginDay(int dayNumber)
    {
        currentDay = Mathf.Max(1, dayNumber);
        isNight = false;
        phaseElapsed = 0f;

        DayPhaseSchedule schedule = GetScheduleForDay(currentDay);
        currentPhaseDuration = Mathf.Max(1f, schedule.dayDurationSeconds);

        if (IsNetworkActive && isServer)
        {
            syncedCurrentDay = currentDay;
            syncedIsNight = false;
            syncedPhaseTimeRemaining = currentPhaseDuration;
            syncedPhaseProgress = 0f;
        }

        UpdateLighting(0f);
        Debug.Log($"[DayNightCycle] Розпочався День {currentDay}/{TotalDays} (світла фаза: {GetFormattedTimeRemaining()}).", this);
        OnDayStarted?.Invoke(currentDay);
    }

    private void BeginNight()
    {
        isNight = true;
        phaseElapsed = 0f;

        DayPhaseSchedule schedule = GetScheduleForDay(currentDay);
        currentPhaseDuration = Mathf.Max(1f, schedule.nightDurationSeconds);

        if (IsNetworkActive && isServer)
        {
            syncedIsNight = true;
            syncedPhaseTimeRemaining = currentPhaseDuration;
            syncedPhaseProgress = 0f;
        }

        UpdateLighting(0.2f);
        Debug.Log($"[DayNightCycle] Настала Ніч {currentDay}/{TotalDays} (тривалість: {GetFormattedTimeRemaining()}).", this);
        OnNightStarted?.Invoke(currentDay);
    }

    private void AdvancePhase()
    {
        if (!isNight)
        {
            BeginNight();
            return;
        }

        if (currentDay >= LastDay && !isEndlessMode)
        {
            isCycleFinished = true;
            Debug.Log($"[DayNightCycle] Фінальна {currentDay}-та ніч завершилася!", this);
            OnFinalNightEnded?.Invoke();

            if (isEndlessMode && loopAfterFinalDayIfEndless)
            {
                isCycleFinished = false;
                BeginDay(currentDay + 1);
            }

            return;
        }

        BeginDay(currentDay + 1);
    }

    private void OnSyncedDayChanged(int oldVal, int newVal)
    {
        if (isServer) return;
        currentDay = newVal;
        if (!syncedIsNight)
            OnDayStarted?.Invoke(newVal);
    }

    private void OnSyncedNightChanged(bool oldVal, bool newVal)
    {
        if (isServer) return;
        isNight = newVal;
        if (newVal)
            OnNightStarted?.Invoke(syncedCurrentDay);
        else
            OnDayStarted?.Invoke(syncedCurrentDay);
    }

    private void OnSyncedPermNightChanged(bool oldVal, bool newVal)
    {
        if (isServer) return;
        isPermanentNight = newVal;
    }

    private DayPhaseSchedule GetScheduleForDay(int dayNumber)
    {
        EnsureDefaultSchedules();
        int index = Mathf.Clamp(dayNumber - 1, 0, daySchedules.Length - 1);
        var one = daySchedules[index];
        one.nightDurationSeconds += MoreNight;
        return one;
    }

    private void UpdateLighting(float progress)
    {
        if (directionalLight == null)
            ResolveDirectionalLight();

        bool nightNow = IsNight;
        Color lightColor;
        float intensity;
        Color ambientColor;
        Color fogColor;
        float fogDensity;
        float skyExposure;
        Color skyTint;
        float atmoThickness;
        float reflectionInt;

        if (!nightNow)
        {
            float sunPitch;

            // Daytime (0.00 .. 0.80): full atmospheric overcast day (#C8DCE3 @ 1.1-1.3, Skybox 0.85, Ambient #5E7882, Fog #4A6973 @ 0.015)
            // Dusk (0.80 .. 1.00): smooth transition into Dusk (0.45, Fog #27414B @ 0.025)
            if (progress < 0.80f)
            {
                float dayArc = Mathf.Sin((progress / 0.80f) * Mathf.PI); // 0 -> 1 at midday -> 0 late afternoon
                sunPitch = Mathf.Lerp(sunrisePitch, noonPitch, dayArc);
                lightColor = dayLightColor;
                intensity = Mathf.Lerp(dayMinIntensity, dayMaxIntensity, dayArc);
                ambientColor = dayAmbientColor;
                fogColor = dayFogColor;
                fogDensity = dayFogDensity;
                skyExposure = daySkyboxExposure;
                skyTint = daySkyTint;
                atmoThickness = 0.96f;
                reflectionInt = dayReflectionIntensity;
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (progress - 0.80f) / 0.20f);
                sunPitch = Mathf.Lerp(sunrisePitch, duskPitch, t);
                lightColor = Color.Lerp(dayLightColor, duskLightColor, t);
                intensity = Mathf.Lerp(dayMinIntensity, duskIntensity, t);
                ambientColor = Color.Lerp(dayAmbientColor, duskAmbientColor, t);
                fogColor = Color.Lerp(dayFogColor, duskFogColor, t);
                fogDensity = Mathf.Lerp(dayFogDensity, duskFogDensity, t);
                skyExposure = Mathf.Lerp(daySkyboxExposure, duskSkyboxExposure, t);
                skyTint = Color.Lerp(daySkyTint, duskSkyTint, t);
                atmoThickness = Mathf.Lerp(0.96f, 0.70f, t);
                reflectionInt = Mathf.Lerp(dayReflectionIntensity, 0.32f, t);
            }

            if (useSceneDay && CurrentDay > 1 && progress < .1f)
            {
                float dawn = Mathf.SmoothStep(0, 1, progress * 10);
                sunPitch = Mathf.Lerp(duskPitch, sunPitch, dawn);
                intensity = Mathf.Lerp(duskIntensity, intensity, dawn);
                lightColor = Color.Lerp(duskLightColor, lightColor, dawn);
                ambientColor = Color.Lerp(duskAmbientColor, ambientColor, dawn);
                fogColor = Color.Lerp(duskFogColor, fogColor, dawn);
                fogDensity = Mathf.Lerp(duskFogDensity, fogDensity, dawn);
                skyExposure = Mathf.Lerp(duskSkyboxExposure, skyExposure, dawn);
                skyTint = Color.Lerp(duskSkyTint, skyTint, dawn);
                reflectionInt = Mathf.Lerp(.32f, reflectionInt, dawn);
            }
            if (directionalLight != null)
            {
                directionalLight.transform.rotation = Quaternion.Euler(sunPitch, sunYaw + progress * 35f, 0f);
                directionalLight.color = lightColor;
                directionalLight.intensity = intensity;
            }

            ApplyAtmosphere(ambientColor, fogColor, fogDensity, skyExposure, skyTint, atmoThickness, reflectionInt);
        }
        else
        {
            if (progress < 0.12f && !IsPermanentNight)
            {
                float t = Mathf.SmoothStep(0f, 1f, progress / 0.12f);
                lightColor = Color.Lerp(duskLightColor, nightLightColor, t);
                intensity = Mathf.Lerp(duskIntensity, nightIntensity, t);
                ambientColor = Color.Lerp(duskAmbientColor, nightAmbientColor, t);
                fogColor = Color.Lerp(duskFogColor, nightFogColor, t);
                fogDensity = Mathf.Lerp(duskFogDensity, nightFogDensity, t);
                skyExposure = Mathf.Lerp(duskSkyboxExposure, nightSkyboxExposure, t);
                skyTint = Color.Lerp(duskSkyTint, nightSkyTint, t);
                atmoThickness = Mathf.Lerp(0.70f, 0.40f, t);
                reflectionInt = Mathf.Lerp(0.32f, nightReflectionIntensity, t);
            }
            else if (progress > 0.90f && !IsPermanentNight)
            {
                float t = Mathf.SmoothStep(0f, 1f, (progress - 0.90f) / 0.10f);
                lightColor = Color.Lerp(nightLightColor, duskLightColor, t);
                intensity = Mathf.Lerp(nightIntensity, duskIntensity, t);
                ambientColor = Color.Lerp(nightAmbientColor, duskAmbientColor, t);
                fogColor = Color.Lerp(nightFogColor, duskFogColor, t);
                fogDensity = Mathf.Lerp(nightFogDensity, duskFogDensity, t);
                skyExposure = Mathf.Lerp(nightSkyboxExposure, duskSkyboxExposure, t);
                skyTint = Color.Lerp(nightSkyTint, duskSkyTint, t);
                atmoThickness = Mathf.Lerp(0.40f, 0.70f, t);
                reflectionInt = Mathf.Lerp(nightReflectionIntensity, 0.32f, t);
            }
            else
            {
                lightColor = nightLightColor;
                intensity = nightIntensity;
                ambientColor = nightAmbientColor;
                fogColor = nightFogColor;
                fogDensity = nightFogDensity;
                skyExposure = nightSkyboxExposure;
                skyTint = nightSkyTint;
                atmoThickness = 0.40f;
                reflectionInt = nightReflectionIntensity;
            }

            if (directionalLight != null)
            {
                directionalLight.transform.rotation = Quaternion.Euler(moonPitch, sunYaw + 145f + progress * 25f, 0f);
                directionalLight.color = lightColor;
                directionalLight.intensity = intensity;
            }

            ApplyAtmosphere(ambientColor, fogColor, fogDensity, skyExposure, skyTint, atmoThickness, reflectionInt);
        }
    }

    private void ApplyAtmosphere(
        Color ambientColor,
        Color fogColor,
        float fogDensity,
        float skyboxExposure,
        Color skyTint,
        float atmosphereThickness,
        float reflectionIntensity)
    {
        if (controlAmbientLight)
        {
            if (useSceneDay)
            {
                float daylight = Mathf.InverseLerp(duskAmbientColor.maxColorComponent, sky.maxColorComponent,
                    ambientColor.maxColorComponent);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = ambientColor;
                RenderSettings.ambientEquatorColor = Color.Lerp(ambientColor, horizon, daylight);
                RenderSettings.ambientGroundColor = Color.Lerp(ambientColor * .6f, ground, daylight);
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = ambientColor;
            }
            RenderSettings.reflectionIntensity = reflectionIntensity;
        }

        if (controlFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
        }

        EnsureRuntimeSkyboxInstance();
        if (runtimeSkyboxInstance != null)
        {
            if (runtimeSkyboxInstance.HasProperty(ExposureProp))
                runtimeSkyboxInstance.SetFloat(ExposureProp, skyboxExposure);
            if (runtimeSkyboxInstance.HasProperty(SkyTintProp))
                runtimeSkyboxInstance.SetColor(SkyTintProp, skyTint);
            if (runtimeSkyboxInstance.HasProperty(GroundColorProp))
                runtimeSkyboxInstance.SetColor(GroundColorProp, fogColor);
            if (runtimeSkyboxInstance.HasProperty(AtmosphereThicknessProp))
                runtimeSkyboxInstance.SetFloat(AtmosphereThicknessProp, atmosphereThickness);
            if (runtimeSkyboxInstance.HasProperty(SunSizeProp))
                runtimeSkyboxInstance.SetFloat(SunSizeProp, IsNight ? 0.012f : 0.03f);
        }
    }

    private void EnsureRuntimeSkyboxInstance()
    {
        if (!Application.isPlaying || runtimeSkyboxInstance != null)
            return;

        Material source = customSkyboxMaterial != null ? customSkyboxMaterial : RenderSettings.skybox;
        Shader proc = Shader.Find("Skybox/Procedural");

        if (source != null && source.shader != null)
            runtimeSkyboxInstance = new Material(source) { name = "DebtHunt_RuntimeSkybox" };
        else if (proc != null)
            runtimeSkyboxInstance = new Material(proc) { name = "DebtHunt_RuntimeSkybox" };

        if (runtimeSkyboxInstance != null)
            RenderSettings.skybox = runtimeSkyboxInstance;
    }

    private void ResolveDirectionalLight()
    {
        if (directionalLight != null)
            return;

        if (RenderSettings.sun != null)
        {
            directionalLight = RenderSettings.sun;
            return;
        }

        Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional)
            {
                directionalLight = lights[i];
                return;
            }
        }
    }

    private void EnsureDefaultSchedules()
    {
        if (daySchedules != null && daySchedules.Length > 0)
            return;

        daySchedules = RuleSchedules();
    }
}
