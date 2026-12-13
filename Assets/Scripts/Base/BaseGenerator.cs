using Mirror;
using UnityEngine;

public class BaseGenerator : NetworkBehaviour, IInteractable
{
    public static BaseGenerator ActiveGenerator { get; private set; }

    [Header("Fuel Settings")]
    [SerializeField] private float maxFuel = 100f;
    [SerializeField] private float currentFuel = 35f;
    [SerializeField] private float fuelConsumptionPerSecond = 0.25f;
    [SerializeField] private bool isRunning = false;

    [Header("Controlled Systems")]
    [SerializeField] private ElectricFence[] electricFences;
    [SerializeField] private Light[] baseLights;
    [SerializeField] private PoweredWindow[] baseWindows;

    [Header("VFX & Audio")]
    [SerializeField] private ParticleSystem exhaustSmokeParticles;
    [SerializeField] private AudioSource generatorAudioSource;
    [SerializeField] private AudioClip generatorHumClip;

    [Header("Low Fuel Flicker")]
    [SerializeField] private float lowFuelWarningSeconds = 25f;
    [SerializeField] private float minFlickerInterval = 0.06f;
    [SerializeField] private float maxFlickerInterval = 0.22f;
    [SerializeField] [Range(0f, 1f)] private float flickerDimMultiplier = 0.15f;

    [Header("Status Indicator (Optional)")]
    [SerializeField] private Renderer statusIndicatorRenderer;
    [SerializeField] private Material runningMaterial;
    [SerializeField] private Material stoppedMaterial;

    [Header("Player Reference (Optional)")]
    [SerializeField] private FuelCarrier fuelCarrierOverride;

    [Header("Stage 4 — Werewolf & Perimeter Defense")]
    [SerializeField] private WerewolfAI werewolf;
    [SerializeField] private Vector3 baseCenter = new Vector3(0f, 5f, -132f);
    [SerializeField] private float baseHalfExtent = 12.25f;
    [SerializeField] private float repelOutsideDistance = 17.5f;
    [SerializeField] private float generatorHumInterval = 8f;
    [SerializeField] private float generatorHumNoiseRadius = 55f;

    [SyncVar(hook = nameof(OnSyncedFuelChanged))]
    private float syncedCurrentFuel = 35f;

    [SyncVar(hook = nameof(OnSyncedRunningChanged))]
    private bool syncedIsRunning;

    private float[] initialLightIntensities;
    private float flickerTimer;
    private bool isFlickerDimmed;
    private bool wasFlickering;
    private float humTimer;
    private float fuelSyncTimer;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool IsAuthoritative => !IsNetworkActive || isServer;

    public float CurrentFuel => IsNetworkActive ? syncedCurrentFuel : currentFuel;
    public float MaxFuel => maxFuel;
    public float FuelNormalized => maxFuel > 0f ? Mathf.Clamp01(CurrentFuel / maxFuel) : 0f;
    public float FuelPercent => FuelNormalized * 100f;
    public float RemainingSeconds => fuelConsumptionPerSecond > 0f ? CurrentFuel / fuelConsumptionPerSecond : float.PositiveInfinity;
    public bool IsRunning => IsNetworkActive ? syncedIsRunning : isRunning;
    public bool IsFull => CurrentFuel >= maxFuel - 0.001f;
    public bool IsLowFuel => IsRunning && CurrentFuel > 0f && RemainingSeconds <= lowFuelWarningSeconds;

    private void Awake()
    {
        if (ActiveGenerator == null)
            ActiveGenerator = this;

        if (GameBalanceConfig.Active != null)
        {
            maxFuel = GameBalanceConfig.Active.generatorMaxFuel;
            currentFuel = GameBalanceConfig.Active.generatorStartingFuel;
            fuelConsumptionPerSecond = GameBalanceConfig.Active.generatorFuelConsumptionPerSecond;
            lowFuelWarningSeconds = GameBalanceConfig.Active.generatorLowFuelWarningSeconds;
        }

        if (exhaustSmokeParticles == null)
            exhaustSmokeParticles = GetComponentInChildren<ParticleSystem>(true);

        if (generatorAudioSource == null)
            generatorAudioSource = GetComponent<AudioSource>();

        maxFuel = Mathf.Max(0.01f, maxFuel);
        currentFuel = Mathf.Clamp(currentFuel, 0f, maxFuel);

        if (currentFuel <= 0f)
            isRunning = false;

        CacheLightIntensities();
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        syncedCurrentFuel = currentFuel;
        syncedIsRunning = isRunning;
        ApplyPowerState();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!isServer)
        {
            currentFuel = syncedCurrentFuel;
            isRunning = syncedIsRunning;
        }

        ApplyPowerState();
    }

    private void OnDestroy()
    {
        if (ActiveGenerator == this)
            ActiveGenerator = null;
    }

    private void Start()
    {
        if (!IsNetworkActive)
            ApplyPowerState();
    }

    private void Update()
    {
        if (!IsRunning)
            return;

        if (IsAuthoritative && fuelConsumptionPerSecond > 0f)
        {
            currentFuel -= fuelConsumptionPerSecond * Time.deltaTime;

            if (currentFuel <= 0f)
            {
                currentFuel = 0f;
                if (IsNetworkActive)
                    syncedCurrentFuel = 0f;

                SetRunning(false);
                Debug.Log("[BaseGenerator] Паливо закінчилося — генератор вимкнено.", this);
                return;
            }

            if (IsNetworkActive)
            {
                fuelSyncTimer -= Time.deltaTime;
                if (fuelSyncTimer <= 0f)
                {
                    fuelSyncTimer = 0.25f;
                    syncedCurrentFuel = currentFuel;
                }
            }
        }

        if (RemainingSeconds <= lowFuelWarningSeconds)
        {
            UpdateLowFuelFlicker();
        }
        else if (wasFlickering)
        {
            RestoreFullLighting();
        }

        if (IsAuthoritative)
        {
            humTimer -= Time.deltaTime;
            if (humTimer <= 0f)
            {
                humTimer = generatorHumInterval;
                NoiseSystem.EmitNoise(transform.position, generatorHumNoiseRadius, "GeneratorHum");
            }
        }
    }

    public string GetInteractionPrompt()
    {
        int fuelPercent = Mathf.RoundToInt(FuelPercent);
        string toggleAction = IsRunning ? "[E] Вимкнути генератор" : "[E] Увімкнути генератор";

        FuelCarrier carrier = fuelCarrierOverride != null ? fuelCarrierOverride : FuelCarrier.LocalCarrier;
        if (carrier != null && carrier.HasCanister)
        {
            if (!IsFull)
                return $"[E] Заправити генератор ({fuelPercent}% палива)";

            return $"{toggleAction} ({fuelPercent}% палива — бак повний)";
        }

        if (!IsRunning && CurrentFuel <= 0f)
            return $"Генератор порожній ({fuelPercent}%) — потрібна каністра";

        return $"{toggleAction} ({fuelPercent}% палива)";
    }

    public void Interact(GameObject interactor)
    {
        if (interactor != null)
        {
            FuelCarrier carrier = interactor.GetComponent<FuelCarrier>();
            if (carrier == null)
                carrier = interactor.GetComponentInParent<FuelCarrier>();

            if (carrier != null && carrier.HasCanister)
            {
                if (!IsFull)
                {
                    if (carrier.TryConsumeCanister(out float addedFuel))
                    {
                        AddFuel(addedFuel);
                        return;
                    }
                }
                else
                {
                    Debug.Log("[BaseGenerator] Бак генератора вже повний — перемикаємо живлення.", this);
                }
            }
        }

        if (IsNetworkActive && !isServer)
        {
            CmdTogglePower();
            return;
        }

        TogglePowerAuthoritative();
    }

    [Command(requiresAuthority = false)]
    private void CmdTogglePower()
    {
        TogglePowerAuthoritative();
    }

    private void TogglePowerAuthoritative()
    {
        if (IsRunning)
        {
            SetRunning(false);
        }
        else
        {
            if (CurrentFuel <= 0f)
            {
                Debug.Log("[BaseGenerator] Неможливо запустити генератор — бак порожній!", this);
                return;
            }

            SetRunning(true);
        }
    }

    public void AddFuel(float amount)
    {
        if (amount <= 0f)
            return;

        if (IsNetworkActive && !isServer)
        {
            CmdRefuel(amount);
            return;
        }

        ApplyRefuelAuthoritative(amount);
    }

    [Command(requiresAuthority = false)]
    private void CmdRefuel(float amount)
    {
        ApplyRefuelAuthoritative(amount);
    }

    private void ApplyRefuelAuthoritative(float amount)
    {
        if (amount <= 0f)
            return;

        float previousFuel = CurrentFuel;
        currentFuel = Mathf.Clamp(previousFuel + amount, 0f, maxFuel);
        if (IsNetworkActive)
            syncedCurrentFuel = currentFuel;

        float actualAdded = currentFuel - previousFuel;
        Debug.Log($"[BaseGenerator] Заправлено +{actualAdded:F1} палива ({Mathf.RoundToInt(FuelPercent)}%).", this);

        if (GameAudioLibrary.Instance != null)
            GameAudioLibrary.Play3D(GameAudioLibrary.Instance.pickupLootClip, transform.position, 0.7f, 14f);

        if (IsRunning && wasFlickering && RemainingSeconds > lowFuelWarningSeconds)
            RestoreFullLighting();
    }

    public void SetRunning(bool running)
    {
        if (running && CurrentFuel <= 0f)
            running = false;

        bool wasRunning = IsRunning;
        isRunning = running;

        if (IsNetworkActive && isServer)
            syncedIsRunning = running;

        ApplyPowerState();

        if (IsAuthoritative && !wasRunning && running)
        {
            humTimer = 2f;
            TryRepelWerewolfIfInsideBase();
        }

        Debug.Log(running
            ? $"[BaseGenerator] Генератор увімкнено ({Mathf.RoundToInt(FuelPercent)}% палива)."
            : $"[BaseGenerator] Генератор вимкнено ({Mathf.RoundToInt(FuelPercent)}% палива).", this);
    }

    private void OnSyncedRunningChanged(bool oldVal, bool newVal)
    {
        isRunning = newVal;
        ApplyPowerState();
    }

    private void OnSyncedFuelChanged(float oldVal, float newVal)
    {
        currentFuel = newVal;
        if (IsRunning && wasFlickering && RemainingSeconds > lowFuelWarningSeconds)
            RestoreFullLighting();
    }

    private void TryRepelWerewolfIfInsideBase()
    {
        WerewolfAI targetWerewolf = werewolf != null ? werewolf : WerewolfAI.ActiveInstance;
        if (targetWerewolf == null || !targetWerewolf.IsActiveInWorld)
            return;

        Vector3 wPos = targetWerewolf.transform.position;
        float dx = Mathf.Abs(wPos.x - baseCenter.x);
        float dz = Mathf.Abs(wPos.z - baseCenter.z);

        if (dx <= baseHalfExtent + 0.5f && dz <= baseHalfExtent + 0.5f)
        {
            Vector3 pushDir = new Vector3(wPos.x - baseCenter.x, 0f, wPos.z - baseCenter.z);
            if (pushDir.sqrMagnitude < 0.1f)
                pushDir = Vector3.back;
            pushDir.Normalize();

            float maxAxis = Mathf.Max(Mathf.Abs(pushDir.x), Mathf.Abs(pushDir.z));
            Vector3 outsidePos = baseCenter + (pushDir / Mathf.Max(0.01f, maxAxis)) * repelOutsideDistance;
            outsidePos.y = baseCenter.y;

            targetWerewolf.RepelFromBase(outsidePos);
            NoiseSystem.EmitNoise(outsidePos, 20f, "ElectricFenceRepel");
        }
    }

    public void ApplyPowerState()
    {
        bool running = IsRunning;

        if (electricFences != null)
        {
            for (int i = 0; i < electricFences.Length; i++)
            {
                if (electricFences[i] != null)
                    electricFences[i].SetPowered(running);
            }
        }

        if (baseLights != null)
        {
            if (initialLightIntensities == null || initialLightIntensities.Length != baseLights.Length)
                CacheLightIntensities();

            for (int i = 0; i < baseLights.Length; i++)
            {
                Light lightComp = baseLights[i];
                if (lightComp == null)
                    continue;

                lightComp.enabled = running;
                if (running)
                    lightComp.intensity = initialLightIntensities[i];
            }
        }

        if (baseWindows != null)
        {
            for (int i = 0; i < baseWindows.Length; i++)
            {
                if (baseWindows[i] != null)
                    baseWindows[i].ApplyState(running, dimmedFlicker: false);
            }
        }

        PoweredWindow.SetAllPowered(running, dimmedFlicker: false);

        wasFlickering = false;
        isFlickerDimmed = false;
        flickerTimer = 0f;

        if (statusIndicatorRenderer != null)
        {
            Material targetMaterial = running ? runningMaterial : stoppedMaterial;
            if (targetMaterial != null)
                statusIndicatorRenderer.sharedMaterial = targetMaterial;
        }

        UpdateExhaustAndAudio(running);
    }

    private void UpdateExhaustAndAudio(bool running)
    {
        if (exhaustSmokeParticles != null)
        {
            var emission = exhaustSmokeParticles.emission;
            emission.enabled = running;

            if (running)
            {
                if (!exhaustSmokeParticles.isPlaying)
                    exhaustSmokeParticles.Play();
            }
            else if (exhaustSmokeParticles.isPlaying)
            {
                exhaustSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (generatorAudioSource != null && Application.isPlaying)
        {
            AudioClip hum = generatorHumClip != null
                ? generatorHumClip
                : (GameAudioLibrary.Instance != null ? GameAudioLibrary.Instance.generatorHumLoopClip : null);

            if (running && hum != null)
            {
                if (generatorAudioSource.clip != hum)
                    generatorAudioSource.clip = hum;
                generatorAudioSource.loop = true;
                if (!generatorAudioSource.isPlaying)
                    generatorAudioSource.Play();
            }
            else if (!running && generatorAudioSource.isPlaying)
            {
                generatorAudioSource.Stop();
            }
        }
    }

    private void CacheLightIntensities()
    {
        if (baseLights == null)
        {
            initialLightIntensities = null;
            return;
        }

        initialLightIntensities = new float[baseLights.Length];
        for (int i = 0; i < baseLights.Length; i++)
        {
            initialLightIntensities[i] = baseLights[i] != null ? baseLights[i].intensity : 1f;
        }
    }

    private void UpdateLowFuelFlicker()
    {
        if (baseLights == null || baseLights.Length == 0)
            return;

        wasFlickering = true;
        flickerTimer -= Time.deltaTime;

        if (flickerTimer > 0f)
            return;

        isFlickerDimmed = !isFlickerDimmed;
        flickerTimer = Random.Range(minFlickerInterval, maxFlickerInterval);

        float multiplier = isFlickerDimmed ? flickerDimMultiplier : 1f;

        for (int i = 0; i < baseLights.Length; i++)
        {
            Light lightComp = baseLights[i];
            if (lightComp == null)
                continue;

            lightComp.enabled = true;
            lightComp.intensity = initialLightIntensities[i] * multiplier;
        }

        PoweredWindow.SetAllPowered(true, isFlickerDimmed);
    }

    private void RestoreFullLighting()
    {
        wasFlickering = false;
        isFlickerDimmed = false;

        if (baseLights == null)
            return;

        for (int i = 0; i < baseLights.Length; i++)
        {
            Light lightComp = baseLights[i];
            if (lightComp == null)
                continue;

            lightComp.enabled = IsRunning;
            lightComp.intensity = initialLightIntensities[i];
        }

        PoweredWindow.SetAllPowered(IsRunning, dimmedFlicker: false);
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        maxFuel = Mathf.Max(0.01f, maxFuel);
        currentFuel = Mathf.Clamp(currentFuel, 0f, maxFuel);
        fuelConsumptionPerSecond = Mathf.Max(0f, fuelConsumptionPerSecond);
        lowFuelWarningSeconds = Mathf.Max(0f, lowFuelWarningSeconds);
        minFlickerInterval = Mathf.Max(0.01f, minFlickerInterval);
        maxFlickerInterval = Mathf.Max(minFlickerInterval, maxFlickerInterval);
    }
}
