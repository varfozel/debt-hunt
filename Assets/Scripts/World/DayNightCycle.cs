using System;
using Mirror;
using UnityEngine;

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

    [Header("Schedule (6 Days, ~27 min total)")]
    [SerializeField] private DayPhaseSchedule[] daySchedules =
    {
        new DayPhaseSchedule(210f, 60f),   // Day 1: 3:30 day / 1:00 night
        new DayPhaseSchedule(180f, 90f),   // Day 2: 3:00 day / 1:30 night
        new DayPhaseSchedule(150f, 120f),  // Day 3: 2:30 day / 2:00 night
        new DayPhaseSchedule(120f, 150f),  // Day 4: 2:00 day / 2:30 night
        new DayPhaseSchedule(90f, 180f),   // Day 5: 1:30 day / 3:00 night
        new DayPhaseSchedule(75f, 195f)    // Day 6: 1:15 day / 3:15 night
    };

    [SerializeField] [Min(0.1f)] private float timeScaleMultiplier = 1f;
    [SerializeField] private bool loopAfterFinalDayIfEndless = true;

    [Header("Debug / Testing Hotkeys")]
    [SerializeField] private bool enableDebugHotkeys = true;
    [SerializeField] private KeyCode forceNightKey = KeyCode.N;
    [SerializeField] private KeyCode forceNextDayKey = KeyCode.M;

    [Header("Directional Light")]
    [SerializeField] private Light directionalLight;
    [SerializeField] private float sunYaw = -35f;
    [SerializeField] private float sunrisePitch = 10f;
    [SerializeField] private float noonPitch = 58f;
    [SerializeField] private float duskPitch = 3f;
    [SerializeField] private float moonPitch = 22f;

    [Header("Light Colors & Intensities")]
    [SerializeField] private Color dayLightColor = new Color(0.561f, 0.686f, 0.722f);     // #8FAFB8 cool diffused overcast light
    [SerializeField] private Color duskLightColor = new Color(0.45f, 0.42f, 0.44f);
    [SerializeField] private Color nightLightColor = new Color(0.220f, 0.353f, 0.439f);   // #385A70 low cold moonlight
    [SerializeField] private float dayMaxIntensity = 1.15f;
    [SerializeField] private float duskIntensity = 0.46f;
    [SerializeField] private float nightIntensity = 0.16f;

    [Header("Ambient Lighting")]
    [SerializeField] private bool controlAmbientLight = true;
    [SerializeField] private Color dayAmbientColor = new Color(0.28f, 0.40f, 0.44f);
    [SerializeField] private Color duskAmbientColor = new Color(0.16f, 0.25f, 0.30f);
    [SerializeField] private Color nightAmbientColor = new Color(0.05f, 0.10f, 0.14f);

    [Header("Dark Stylized Realism Fog (ExponentialSquared)")]
    [SerializeField] private bool controlFog = true;
    [SerializeField] private Color dayFogColor = new Color(0.176f, 0.290f, 0.325f);       // #2D4A53 gloomy teal-blue forest
    [SerializeField] private Color duskFogColor = new Color(0.122f, 0.212f, 0.251f);      // #1F3640 cold dusk
    [SerializeField] private Color nightFogColor = new Color(0.043f, 0.090f, 0.118f);     // #0B171E dense dark-blue night
    [SerializeField] private float dayFogDensity = 0.018f;
    [SerializeField] private float duskFogDensity = 0.026f;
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
    private float syncedPhaseTimeRemaining = 210f;

    [SyncVar]
    private float syncedPhaseProgress;

    private int currentDay = 1;
    private bool isNight = false;
    private float phaseElapsed = 0f;
    private float currentPhaseDuration = 210f;
    private bool isPaused = false;
    private bool isCycleFinished = false;
    private bool isEndlessMode = false;
    private bool isPermanentNight = false;
    private float netSyncTimer;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool IsAuthoritative => !IsNetworkActive || isServer;

    public int CurrentDay => IsNetworkActive ? syncedCurrentDay : currentDay;
    public int TotalDays => daySchedules != null && daySchedules.Length > 0 ? daySchedules.Length : 6;
    public bool IsNight => IsNetworkActive ? syncedIsNight : isNight;
    public bool IsPermanentNight => IsNetworkActive ? syncedIsPermanentNight : isPermanentNight;
    public bool IsPaused => isPaused;
    public bool IsCycleFinished => isCycleFinished;
    public float CurrentPhaseDuration => currentPhaseDuration;
    public float PhaseTimeRemaining => IsNetworkActive ? Mathf.Max(0f, syncedPhaseTimeRemaining) : Mathf.Max(0f, currentPhaseDuration - phaseElapsed);
    public float PhaseProgress => IsNetworkActive ? syncedPhaseProgress : (currentPhaseDuration > 0.001f ? Mathf.Clamp01(phaseElapsed / currentPhaseDuration) : 1f);

    private void Awake()
    {
        if (Active == null)
            Active = this;

        EnsureDefaultSchedules();
        ResolveDirectionalLight();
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
    }

    private void Start()
    {
        if (!IsNetworkActive)
            BeginDay(1);
    }

    private void Update()
    {
        HandleDebugHotkeys();

        if (!IsAuthoritative)
        {
            UpdateLighting(syncedPhaseProgress);
            return;
        }

        if (isPaused || isCycleFinished || isPermanentNight)
            return;

        phaseElapsed += Time.deltaTime * timeScaleMultiplier;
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
        if (!enableDebugHotkeys)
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
            return "ПОСТІЙНА НІЧ";

        int totalSeconds = Mathf.CeilToInt(PhaseTimeRemaining);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        return $"{minutes:00}:{seconds:00}";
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

        UpdateLighting(0f);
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

        if (currentDay >= TotalDays && !isEndlessMode)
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
        return daySchedules[index];
    }

    private void UpdateLighting(float progress)
    {
        if (directionalLight == null)
            return;

        bool nightNow = IsNight;

        if (!nightNow)
        {
            float sunPitch;
            Color lightColor;
            float intensity;
            Color ambientColor;
            Color fogColor;
            float fogDensity;

            if (progress < 0.5f)
            {
                float t = progress / 0.5f;
                sunPitch = Mathf.Lerp(sunrisePitch, noonPitch, Mathf.SmoothStep(0f, 1f, t));
                lightColor = Color.Lerp(Color.Lerp(duskLightColor, dayLightColor, 0.65f), dayLightColor, t);
                intensity = Mathf.Lerp(dayMaxIntensity * 0.72f, dayMaxIntensity, t);
                ambientColor = Color.Lerp(Color.Lerp(duskAmbientColor, dayAmbientColor, 0.7f), dayAmbientColor, t);
                fogColor = Color.Lerp(Color.Lerp(duskFogColor, dayFogColor, 0.65f), dayFogColor, t);
                fogDensity = Mathf.Lerp(Mathf.Lerp(duskFogDensity, dayFogDensity, 0.65f), dayFogDensity, t);
            }
            else if (progress < 0.75f)
            {
                float t = (progress - 0.5f) / 0.25f;
                sunPitch = Mathf.Lerp(noonPitch, 22f, t);
                lightColor = Color.Lerp(dayLightColor, Color.Lerp(dayLightColor, duskLightColor, 0.4f), t);
                intensity = Mathf.Lerp(dayMaxIntensity, dayMaxIntensity * 0.8f, t);
                ambientColor = Color.Lerp(dayAmbientColor, Color.Lerp(dayAmbientColor, duskAmbientColor, 0.35f), t);
                fogColor = Color.Lerp(dayFogColor, Color.Lerp(dayFogColor, duskFogColor, 0.45f), t);
                fogDensity = Mathf.Lerp(dayFogDensity, Mathf.Lerp(dayFogDensity, duskFogDensity, 0.45f), t);
            }
            else
            {
                float t = (progress - 0.75f) / 0.25f;
                sunPitch = Mathf.Lerp(22f, duskPitch, t);
                lightColor = Color.Lerp(Color.Lerp(dayLightColor, duskLightColor, 0.4f), duskLightColor, t);
                intensity = Mathf.Lerp(dayMaxIntensity * 0.8f, duskIntensity, t);
                ambientColor = Color.Lerp(Color.Lerp(dayAmbientColor, duskAmbientColor, 0.35f), duskAmbientColor, t);
                fogColor = Color.Lerp(Color.Lerp(dayFogColor, duskFogColor, 0.45f), duskFogColor, t);
                fogDensity = Mathf.Lerp(Mathf.Lerp(dayFogDensity, duskFogDensity, 0.45f), duskFogDensity, t);
            }

            directionalLight.transform.rotation = Quaternion.Euler(sunPitch, sunYaw + progress * 35f, 0f);
            directionalLight.color = lightColor;
            directionalLight.intensity = intensity;

            if (controlAmbientLight)
                RenderSettings.ambientLight = ambientColor;

            ApplyFog(fogColor, fogDensity);
        }
        else
        {
            Color lightColor;
            float intensity;
            Color ambientColor;
            Color fogColor;
            float fogDensity;

            if (progress < 0.12f)
            {
                float t = progress / 0.12f;
                lightColor = Color.Lerp(duskLightColor, nightLightColor, t);
                intensity = Mathf.Lerp(duskIntensity, nightIntensity, t);
                ambientColor = Color.Lerp(duskAmbientColor, nightAmbientColor, t);
                fogColor = Color.Lerp(duskFogColor, nightFogColor, t);
                fogDensity = Mathf.Lerp(duskFogDensity, nightFogDensity, t);
            }
            else if (progress > 0.90f && !IsPermanentNight)
            {
                float t = (progress - 0.90f) / 0.10f;
                lightColor = Color.Lerp(nightLightColor, duskLightColor * 0.75f, t);
                intensity = Mathf.Lerp(nightIntensity, duskIntensity * 0.55f, t);
                ambientColor = Color.Lerp(nightAmbientColor, duskAmbientColor * 0.75f, t);
                fogColor = Color.Lerp(nightFogColor, duskFogColor, t * 0.75f);
                fogDensity = Mathf.Lerp(nightFogDensity, duskFogDensity, t * 0.75f);
            }
            else
            {
                lightColor = nightLightColor;
                intensity = nightIntensity;
                ambientColor = nightAmbientColor;
                fogColor = nightFogColor;
                fogDensity = nightFogDensity;
            }

            directionalLight.transform.rotation = Quaternion.Euler(moonPitch, sunYaw + 145f + progress * 25f, 0f);
            directionalLight.color = lightColor;
            directionalLight.intensity = intensity;

            if (controlAmbientLight)
                RenderSettings.ambientLight = ambientColor;

            ApplyFog(fogColor, fogDensity);
        }
    }

    private void ApplyFog(Color color, float density)
    {
        if (!controlFog)
            return;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = color;
        RenderSettings.fogDensity = density;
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

        daySchedules = new[]
        {
            new DayPhaseSchedule(210f, 60f),
            new DayPhaseSchedule(180f, 90f),
            new DayPhaseSchedule(150f, 120f),
            new DayPhaseSchedule(120f, 150f),
            new DayPhaseSchedule(90f, 180f),
            new DayPhaseSchedule(75f, 195f)
        };
    }
}
