using UnityEngine;

public class BaseGenerator : MonoBehaviour, IInteractable
{
    public static BaseGenerator ActiveGenerator { get; private set; }

    [Header("Fuel Settings")]
    [SerializeField] private float maxFuel = 100f;
    [SerializeField] private float currentFuel = 40f;
    [SerializeField] private float fuelConsumptionPerSecond = 1f;
    [SerializeField] private bool isRunning = false;

    [Header("Controlled Systems")]
    [SerializeField] private ElectricFence[] electricFences;
    [SerializeField] private Light[] baseLights;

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
    [SerializeField] private Vector3 baseCenter = Vector3.zero;
    [SerializeField] private float baseHalfExtent = 12.25f;
    [SerializeField] private float repelOutsideDistance = 17.5f;
    [SerializeField] private float generatorHumInterval = 8f;
    [SerializeField] private float generatorHumNoiseRadius = 55f;

    private float[] initialLightIntensities;
    private float flickerTimer;
    private bool isFlickerDimmed;
    private bool wasFlickering;
    private float humTimer;

    public float CurrentFuel => currentFuel;
    public float MaxFuel => maxFuel;
    public float FuelNormalized => maxFuel > 0f ? Mathf.Clamp01(currentFuel / maxFuel) : 0f;
    public float FuelPercent => FuelNormalized * 100f;
    public float RemainingSeconds => fuelConsumptionPerSecond > 0f ? currentFuel / fuelConsumptionPerSecond : float.PositiveInfinity;
    public bool IsRunning => isRunning;
    public bool IsFull => currentFuel >= maxFuel - 0.001f;
    public bool IsLowFuel => isRunning && currentFuel > 0f && RemainingSeconds <= lowFuelWarningSeconds;

    private void Awake()
    {
        if (ActiveGenerator == null)
            ActiveGenerator = this;

        maxFuel = Mathf.Max(0.01f, maxFuel);
        currentFuel = Mathf.Clamp(currentFuel, 0f, maxFuel);

        if (currentFuel <= 0f)
            isRunning = false;

        CacheLightIntensities();
    }

    private void OnDestroy()
    {
        if (ActiveGenerator == this)
            ActiveGenerator = null;
    }

    private void Start()
    {
        ApplyPowerState();
    }

    private void Update()
    {
        if (!isRunning)
            return;

        if (fuelConsumptionPerSecond > 0f)
        {
            currentFuel -= fuelConsumptionPerSecond * Time.deltaTime;

            if (currentFuel <= 0f)
            {
                currentFuel = 0f;
                SetRunning(false);
                Debug.Log("[BaseGenerator] Паливо закінчилося — генератор вимкнено.", this);
                return;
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

        // Running generator hum attracts Werewolf to prowl along the outer electric fence
        humTimer -= Time.deltaTime;
        if (humTimer <= 0f)
        {
            humTimer = generatorHumInterval;
            NoiseSystem.EmitNoise(transform.position, generatorHumNoiseRadius, "GeneratorHum");
        }
    }

    public string GetInteractionPrompt()
    {
        int fuelPercent = Mathf.RoundToInt(FuelPercent);
        string toggleAction = isRunning ? "[E] Вимкнути генератор" : "[E] Увімкнути генератор";

        FuelCarrier carrier = fuelCarrierOverride != null ? fuelCarrierOverride : FuelCarrier.LocalCarrier;
        if (carrier != null && carrier.HasCanister)
        {
            if (!IsFull)
                return $"[E] Заправити генератор ({fuelPercent}% палива)";

            return $"{toggleAction} ({fuelPercent}% палива — бак повний)";
        }

        if (!isRunning && currentFuel <= 0f)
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

        if (isRunning)
        {
            SetRunning(false);
        }
        else
        {
            if (currentFuel <= 0f)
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

        float previousFuel = currentFuel;
        currentFuel = Mathf.Clamp(currentFuel + amount, 0f, maxFuel);
        float actualAdded = currentFuel - previousFuel;

        Debug.Log($"[BaseGenerator] Заправлено +{actualAdded:F1} палива ({Mathf.RoundToInt(FuelPercent)}%).", this);

        if (isRunning && wasFlickering && RemainingSeconds > lowFuelWarningSeconds)
            RestoreFullLighting();
    }

    public void SetRunning(bool running)
    {
        if (running && currentFuel <= 0f)
            running = false;

        bool wasRunning = isRunning;
        isRunning = running;
        ApplyPowerState();

        if (!wasRunning && isRunning)
        {
            humTimer = 2f;
            TryRepelWerewolfIfInsideBase();
        }

        Debug.Log(isRunning
            ? $"[BaseGenerator] Генератор увімкнено ({Mathf.RoundToInt(FuelPercent)}% палива)."
            : $"[BaseGenerator] Генератор вимкнено ({Mathf.RoundToInt(FuelPercent)}% палива).", this);
    }

    private void TryRepelWerewolfIfInsideBase()
    {
        WerewolfAI targetWerewolf = werewolf != null ? werewolf : WerewolfAI.ActiveInstance;
        if (targetWerewolf == null || !targetWerewolf.IsActiveInWorld)
            return;

        Vector3 wPos = targetWerewolf.transform.position;
        float dx = Mathf.Abs(wPos.x - baseCenter.x);
        float dz = Mathf.Abs(wPos.z - baseCenter.z);

        // Inside or right on top of the 25x25m perimeter fence
        if (dx <= baseHalfExtent + 0.5f && dz <= baseHalfExtent + 0.5f)
        {
            Vector3 pushDir = new Vector3(wPos.x - baseCenter.x, 0f, wPos.z - baseCenter.z);
            if (pushDir.sqrMagnitude < 0.1f)
                pushDir = Vector3.back; // Default out through South Gate
            pushDir.Normalize();

            // Project cleanly outside the square perimeter fence
            float maxAxis = Mathf.Max(Mathf.Abs(pushDir.x), Mathf.Abs(pushDir.z));
            Vector3 outsidePos = baseCenter + (pushDir / Mathf.Max(0.01f, maxAxis)) * repelOutsideDistance;
            outsidePos.y = baseCenter.y;

            targetWerewolf.RepelFromBase(outsidePos);
            NoiseSystem.EmitNoise(outsidePos, 20f, "ElectricFenceRepel");
        }
    }

    public void ApplyPowerState()
    {
        if (electricFences != null)
        {
            for (int i = 0; i < electricFences.Length; i++)
            {
                if (electricFences[i] != null)
                    electricFences[i].SetPowered(isRunning);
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

                lightComp.enabled = isRunning;
                if (isRunning)
                    lightComp.intensity = initialLightIntensities[i];
            }
        }

        wasFlickering = false;
        isFlickerDimmed = false;
        flickerTimer = 0f;

        if (statusIndicatorRenderer != null)
        {
            Material targetMaterial = isRunning ? runningMaterial : stoppedMaterial;
            if (targetMaterial != null)
                statusIndicatorRenderer.sharedMaterial = targetMaterial;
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

            lightComp.enabled = isRunning;
            lightComp.intensity = initialLightIntensities[i];
        }
    }

    private void OnValidate()
    {
        maxFuel = Mathf.Max(0.01f, maxFuel);
        currentFuel = Mathf.Clamp(currentFuel, 0f, maxFuel);
        fuelConsumptionPerSecond = Mathf.Max(0f, fuelConsumptionPerSecond);
        lowFuelWarningSeconds = Mathf.Max(0f, lowFuelWarningSeconds);
        minFlickerInterval = Mathf.Max(0.01f, minFlickerInterval);
        maxFlickerInterval = Mathf.Max(minFlickerInterval, maxFlickerInterval);
    }
}
