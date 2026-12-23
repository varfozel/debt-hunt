using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameHUD : MonoBehaviour
{
    public static GameHUD ActiveInstance { get; private set; }

    [Header("References (Optional — auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private DayNightCycle dayNightCycle;
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerFlashlight playerFlashlight;
    [SerializeField] private PlayerController playerController;

    [Header("Top-Left: Day & Phase Timer")]
    [SerializeField] private TextMeshProUGUI dayPhaseText;
    [SerializeField] private TextMeshProUGUI phaseTimerText;

    [Header("Top-Right: Money / Debt")]
    [SerializeField] private TextMeshProUGUI economyText;
    [SerializeField] private TextMeshProUGUI statusText;

    [Header("Bottom-Left: Stage 3 Survival (Health, Stamina, Flashlight, Noise)")]
    [SerializeField] private Image[] heartIcons = new Image[2];
    [SerializeField] private TextMeshProUGUI healthStatusText;
    [SerializeField] private TextMeshProUGUI staminaText;
    [SerializeField] private Image staminaBarFill;
    [SerializeField] private TextMeshProUGUI flashlightText;
    [SerializeField] private TextMeshProUGUI noiseStatusText;
    [SerializeField] private Image noiseBarFill;
    [SerializeField] private float maxDisplayNoiseRadius = 16f;

    [Header("Top-Left / Base Generator Status (Optional)")]
    [SerializeField] private TextMeshProUGUI generatorStatusText;
    [SerializeField] private Image generatorFuelBarFill;

    [Header("Full-Screen Damage Flash (Optional)")]
    [SerializeField] private Image damageFlashOverlay;
    [SerializeField] private float damageFlashFadeSpeed = 1.45f;

    [Header("Top-Center: Stage 5 Final Hunt Boss Bar (Optional)")]
    [SerializeField] private GameObject werewolfBossPanel;
    [SerializeField] private TextMeshProUGUI werewolfBossText;
    [SerializeField] private Image werewolfHealthFill;

    [Header("Bottom-Center: 4 Inventory Slots")]
    [SerializeField] private Image[] slotBackgrounds = new Image[PlayerInventory.SlotCount];
    [SerializeField] private Image[] slotAccentBars = new Image[PlayerInventory.SlotCount];
    [SerializeField] private TextMeshProUGUI[] slotItemTexts = new TextMeshProUGUI[PlayerInventory.SlotCount];
    [SerializeField] private TextMeshProUGUI[] slotValueTexts = new TextMeshProUGUI[PlayerInventory.SlotCount];

    [Header("Colors")]
    [SerializeField] private Color dayPhaseColor = new Color(1.0f, 0.90f, 0.55f);
    [SerializeField] private Color nightPhaseColor = new Color(0.55f, 0.72f, 1.0f);
    [SerializeField] private Color normalSlotColor = new Color(0.10f, 0.12f, 0.16f, 0.78f);
    [SerializeField] private Color selectedSlotColor = new Color(0.90f, 0.68f, 0.18f, 0.90f);
    [SerializeField] private Color rareItemTextColor = new Color(1.0f, 0.86f, 0.28f);
    [SerializeField] private Color medkitTextColor = new Color(0.45f, 1.0f, 0.62f);
    [SerializeField] private Color commonItemTextColor = Color.white;
    [SerializeField] private Color fullHeartColor = new Color(0.92f, 0.20f, 0.22f, 1f);
    [SerializeField] private Color emptyHeartColor = new Color(0.24f, 0.24f, 0.28f, 0.75f);

    private bool subscribed;
    private float damageFlashAlpha;

    private void Awake()
    {
        if (ActiveInstance == null)
            ActiveInstance = this;
    }

    // Runtime layout for scenes without a serialized HUD. Bind before Start.
    public void ConfigureEconomyView(TextMeshProUGUI balance, Image[] slots,
        TextMeshProUGUI[] names, TextMeshProUGUI[] values)
    {
        economyText = balance;
        slotBackgrounds = slots;
        slotItemTexts = names;
        slotValueTexts = values;
    }

    internal void ConfigureCampaignView(TextMeshProUGUI day, TextMeshProUGUI timer, Image[] hearts)
    {
        dayPhaseText = day;
        phaseTimerText = timer;
        heartIcons = hearts;
    }

    private void Start()
    {
        ResolveReferences();
        SubscribeEvents();
        RefreshAll();
    }

    private void OnDestroy()
    {
        if (ActiveInstance == this)
            ActiveInstance = null;

        UnsubscribeEvents();
    }

    private void Update()
    {
        if (!subscribed)
        {
            ResolveReferences();
            SubscribeEvents();
        }

        UpdateDayAndTimerUI();
        UpdateGeneratorStatusUI();
        UpdateHealthStatusDynamic();
        UpdateStaminaUI();
        UpdateNoiseAndStealthUI();
        UpdateWerewolfBossBarUI();
        UpdateDamageFlashUI();
    }

    public void TriggerDamageFlash(float peakAlpha = 0.55f)
    {
        damageFlashAlpha = Mathf.Max(damageFlashAlpha, Mathf.Clamp01(peakAlpha));
        UpdateDamageFlashUI();
    }

    public void BindLocalPlayer(
        PlayerController controller,
        PlayerInventory inventory,
        PlayerHealth health,
        PlayerFlashlight flashlight)
    {
        UnsubscribeEvents();

        playerController = controller;
        playerInventory = inventory;
        playerHealth = health;
        playerFlashlight = flashlight;

        ResolveReferences();
        SubscribeEvents();
        RefreshAll();
    }

    public void RefreshAll()
    {
        UpdateDayAndTimerUI();
        UpdateGeneratorStatusUI();
        UpdateEconomyUI();
        UpdateInventoryUI();
        UpdateHealthUI();
        UpdateStaminaUI();
        UpdateFlashlightUI();
        UpdateNoiseAndStealthUI();
        UpdateWerewolfBossBarUI();
    }

    private void ResolveReferences()
    {
        if (gameManager == null)
            gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

        if (dayNightCycle == null)
            dayNightCycle = DayNightCycle.Active != null ? DayNightCycle.Active : FindFirstObjectByType<DayNightCycle>();

        if (playerInventory == null)
            playerInventory = PlayerInventory.LocalInventory != null ? PlayerInventory.LocalInventory : FindFirstObjectByType<PlayerInventory>();

        if (playerHealth == null)
            playerHealth = PlayerHealth.LocalPlayer != null ? PlayerHealth.LocalPlayer : FindFirstObjectByType<PlayerHealth>();

        if (playerFlashlight == null)
            playerFlashlight = PlayerFlashlight.LocalFlashlight != null ? PlayerFlashlight.LocalFlashlight : FindFirstObjectByType<PlayerFlashlight>();

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();
    }

    private void SubscribeEvents()
    {
        if (subscribed)
            return;

        if (gameManager != null)
        {
            gameManager.OnEconomyChanged += HandleEconomyChanged;
            gameManager.OnRunStateChanged += HandleRunStateChanged;
        }

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged += UpdateInventoryUI;
            playerInventory.OnSelectedSlotChanged += HandleSlotSelected;
        }

        if (playerHealth != null)
            playerHealth.OnHealthChanged += HandleHealthChanged;

        if (playerFlashlight != null)
            playerFlashlight.OnFlashlightToggled += HandleFlashlightToggled;

        subscribed = gameManager != null || playerInventory != null || playerHealth != null || playerFlashlight != null;
    }

    private void UnsubscribeEvents()
    {
        if (!subscribed)
            return;

        if (gameManager != null)
        {
            gameManager.OnEconomyChanged -= HandleEconomyChanged;
            gameManager.OnRunStateChanged -= HandleRunStateChanged;
        }

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= UpdateInventoryUI;
            playerInventory.OnSelectedSlotChanged -= HandleSlotSelected;
        }

        if (playerHealth != null)
            playerHealth.OnHealthChanged -= HandleHealthChanged;

        if (playerFlashlight != null)
            playerFlashlight.OnFlashlightToggled -= HandleFlashlightToggled;

        subscribed = false;
    }

    private void HandleEconomyChanged(int currentMoney, int targetDebt)
    {
        UpdateEconomyUI();
    }

    private void HandleRunStateChanged(GameManager.RunState state)
    {
        UpdateEconomyUI();
    }

    private void HandleSlotSelected(int index)
    {
        UpdateInventoryUI();
    }

    private void HandleHealthChanged(int current, int max)
    {
        UpdateHealthUI();
    }

    private void HandleFlashlightToggled(bool isOn)
    {
        UpdateFlashlightUI();
    }

    private void UpdateDayAndTimerUI()
    {
        if (dayNightCycle == null)
            return;

        if (dayPhaseText != null)
        {
            string phaseName = dayNightCycle.IsNight ? "НІЧ" : "ДЕНЬ";
            dayPhaseText.text = $"ДЕНЬ {dayNightCycle.CurrentDay} / {dayNightCycle.TotalDays}  —  {phaseName}";
            dayPhaseText.color = dayNightCycle.IsNight ? nightPhaseColor : dayPhaseColor;
        }

        if (phaseTimerText != null)
        {
            string label = dayNightCycle.IsNight ? "До світанку" : "До ночі";
            phaseTimerText.text = $"{label}: {dayNightCycle.GetFormattedTimeRemaining()}";
        }
    }

    private void UpdateEconomyUI()
    {
        if (gameManager == null)
            return;

        if (economyText != null)
        {
            if (gameManager.IsDebtPaid)
            {
                economyText.text = $"БОРГ СПЛАЧЕНО  |  ${gameManager.CurrentMoney}";
                economyText.color = new Color(0.35f, 0.95f, 0.45f);
            }
            else if (gameManager.CanPayDebt)
            {
                economyText.text = $"${gameManager.CurrentMoney} / ${gameManager.TargetDebt}";
                economyText.color = new Color(0.45f, 1.0f, 0.45f);
            }
            else
            {
                economyText.text = $"${gameManager.CurrentMoney} / ${gameManager.TargetDebt}";
                economyText.color = Color.white;
            }
        }

        if (statusText != null)
        {
            switch (gameManager.CurrentRunState)
            {
                case GameManager.RunState.Extracted:
                    statusText.text = "ЕВАКУАЦІЯ УСПІШНА";
                    statusText.color = new Color(0.35f, 0.95f, 0.45f);
                    break;
                case GameManager.RunState.EndlessHunt:
                    statusText.text = "ФІНАЛЬНЕ ПОЛЮВАННЯ — ЗНИЩІТЬ ВОВКУЛАКУ!";
                    statusText.color = new Color(1.0f, 0.72f, 0.25f);
                    break;
                case GameManager.RunState.CompleteVictory:
                    statusText.text = "ПОВНА ПЕРЕМОГА — БОРГ СПЛАЧЕНО, МОНСТРА ЗНИЩЕНО!";
                    statusText.color = new Color(1.0f, 0.88f, 0.25f);
                    break;
                case GameManager.RunState.Defeated:
                    statusText.text = "ПОРАЗКА — БОРГ НЕ СПЛАЧЕНО";
                    statusText.color = new Color(1.0f, 0.30f, 0.25f);
                    break;
                default:
                    if (gameManager.HasPendingRevive)
                    {
                        statusText.text = "Викуп оплачено — відродження наступного ранку";
                        statusText.color = new Color(0.55f, 0.85f, 1.0f);
                    }
                    else if (gameManager.HasUnpaidDeadPlayer)
                    {
                        statusText.text = $"Гравець загинув! Викуп у терміналі: ${gameManager.ReviveCost}";
                        statusText.color = new Color(1.0f, 0.48f, 0.32f);
                    }
                    else
                    {
                        statusText.text = gameManager.CanPayDebt
                            ? "Достатньо коштів! Сплатіть борг у терміналі"
                            : "Збирайте лут і здавайте на базі";
                        statusText.color = gameManager.CanPayDebt
                            ? new Color(0.45f, 1.0f, 0.45f)
                            : new Color(0.78f, 0.80f, 0.84f);
                    }
                    break;
            }
        }
    }

    private void UpdateHealthUI()
    {
        if (playerHealth == null)
            return;

        if (heartIcons != null)
        {
            for (int i = 0; i < heartIcons.Length; i++)
            {
                if (heartIcons[i] != null)
                    heartIcons[i].color = i < playerHealth.CurrentHearts ? fullHeartColor : emptyHeartColor;
            }
        }

        UpdateHealthStatusDynamic();
    }

    private void UpdateHealthStatusDynamic()
    {
        if (healthStatusText == null || playerHealth == null)
            return;

        if (playerHealth.IsDead)
        {
            bool pending = gameManager != null && gameManager.HasPendingRevive;
            healthStatusText.text = pending
                ? "ВИКУП ОПЛАЧЕНО — ЧЕКАЙТЕ РАНКУ"
                : "ЗАГИБЛИЙ — ПОТРІБЕН ВИКУП ($150)";
            healthStatusText.color = pending
                ? new Color(0.55f, 0.85f, 1.0f)
                : new Color(1.0f, 0.32f, 0.28f);
        }
        else if (playerHealth.IsInvulnerable || playerHealth.IsAdrenalineActive)
        {
            healthStatusText.text = $"Здоров'я: {playerHealth.CurrentHearts}/{playerHealth.MaxHearts}  [АДРЕНАЛІН!]";
            healthStatusText.color = new Color(1.0f, 0.78f, 0.25f);
        }
        else
        {
            healthStatusText.text = $"Здоров'я: {playerHealth.CurrentHearts} / {playerHealth.MaxHearts}";
            healthStatusText.color = Color.white;
        }
    }

    private void UpdateFlashlightUI()
    {
        if (flashlightText == null || playerFlashlight == null)
            return;

        if (playerFlashlight.IsOn)
        {
            flashlightText.text = "[F] Ліхтарик: УВІМК";
            flashlightText.color = new Color(1.0f, 0.90f, 0.45f);
        }
        else
        {
            flashlightText.text = "[F] Ліхтарик: ВИМК";
            flashlightText.color = new Color(0.68f, 0.72f, 0.78f);
        }
    }

    private void UpdateNoiseAndStealthUI()
    {
        if (noiseStatusText == null && noiseBarFill == null)
            return;

        float continuousNoise = playerController != null ? playerController.CurrentContinuousNoiseRadius : 0f;
        float recentBurst = NoiseSystem.GetRecentNoiseRadius(1.25f);
        float effectiveNoise = Mathf.Max(continuousNoise, recentBurst);

        bool isCrouching = playerController != null && playerController.IsCrouching;
        float normalized = maxDisplayNoiseRadius > 0.01f ? Mathf.Clamp01(effectiveNoise / maxDisplayNoiseRadius) : 0f;

        Color barColor;
        string stateLabel;

        if (effectiveNoise <= 1.6f)
        {
            barColor = new Color(0.28f, 0.82f, 0.48f);
            stateLabel = isCrouching
                ? $"Скритність: ПРИСІД ({effectiveNoise:F1} м)"
                : $"Скритність: ТИХО ({effectiveNoise:F0} м)";
        }
        else if (effectiveNoise <= 7.5f)
        {
            barColor = new Color(0.95f, 0.80f, 0.22f);
            stateLabel = $"Шум: КРОКИ ({effectiveNoise:F0} м)";
        }
        else
        {
            barColor = new Color(0.96f, 0.28f, 0.22f);
            stateLabel = $"Шум: ГУЧНО ({effectiveNoise:F0} м)";
        }

        if (noiseStatusText != null)
        {
            noiseStatusText.text = stateLabel;
            noiseStatusText.color = barColor;
        }

        if (noiseBarFill != null)
        {
            noiseBarFill.fillAmount = normalized;
            noiseBarFill.color = barColor;
        }
    }

    private void UpdateStaminaUI()
    {
        if (staminaBarFill == null && staminaText == null)
            return;

        if (playerController == null)
            return;

        float norm = playerController.StaminaNormalized;
        bool exhausted = playerController.IsExhausted;
        Color barCol = exhausted
            ? new Color(0.95f, 0.30f, 0.22f)
            : (norm < 0.3f ? new Color(0.96f, 0.72f, 0.22f) : new Color(0.32f, 0.84f, 0.92f));

        if (staminaBarFill != null)
        {
            staminaBarFill.fillAmount = norm;
            staminaBarFill.color = barCol;
        }

        if (staminaText != null)
        {
            staminaText.text = exhausted
                ? "Витривалість: ВИСНАЖЕННЯ"
                : $"Витривалість: {Mathf.RoundToInt(norm * 100f)}%";
            staminaText.color = barCol;
        }
    }

    private void UpdateGeneratorStatusUI()
    {
        if (generatorStatusText == null && generatorFuelBarFill == null)
            return;

        BaseGenerator gen = BaseGenerator.ActiveGenerator;
        if (gen == null)
            return;

        float norm = gen.FuelNormalized;
        int pct = Mathf.RoundToInt(gen.FuelPercent);
        Color col;
        string label;

        if (gen.IsLowFuel)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 8f);
            col = Color.Lerp(new Color(1f, 0.35f, 0.15f), new Color(1f, 0.85f, 0.25f), pulse);
            label = $"ГЕНЕРАТОР: МАЛО ПАЛИВА! ({pct}%)";
        }
        else if (gen.IsRunning)
        {
            col = new Color(0.45f, 0.95f, 0.65f);
            label = $"ГЕНЕРАТОР: УВІМК ({pct}%)";
        }
        else if (gen.CurrentFuel <= 0.01f)
        {
            col = new Color(0.95f, 0.34f, 0.28f);
            label = "ГЕНЕРАТОР: ПОРОЖНІЙ (0%)";
        }
        else
        {
            col = new Color(0.75f, 0.80f, 0.86f);
            label = $"ГЕНЕРАТОР: ВИМК ({pct}%)";
        }

        if (generatorStatusText != null)
        {
            generatorStatusText.text = label;
            generatorStatusText.color = col;
        }

        if (generatorFuelBarFill != null)
        {
            generatorFuelBarFill.fillAmount = norm;
            generatorFuelBarFill.color = col;
        }
    }

    private void UpdateDamageFlashUI()
    {
        if (damageFlashOverlay == null)
            return;

        if (damageFlashAlpha > 0f)
            damageFlashAlpha = Mathf.Max(0f, damageFlashAlpha - Time.deltaTime * damageFlashFadeSpeed);

        Color c = damageFlashOverlay.color;
        c.r = 0.72f;
        c.g = 0.04f;
        c.b = 0.06f;
        c.a = damageFlashAlpha;
        damageFlashOverlay.color = c;
    }

    private void UpdateWerewolfBossBarUI()
    {
        if (werewolfBossPanel == null)
            return;

        WerewolfAI werewolf = WerewolfAI.ActiveInstance;
        FinalHuntManager hunt = FinalHuntManager.Instance;

        bool showBar = werewolf != null && !werewolf.IsDead &&
            ((hunt != null && hunt.IsFinalHuntActive) || werewolf.CurrentHealth < werewolf.MaxHealth);

        if (werewolfBossPanel.activeSelf != showBar)
            werewolfBossPanel.SetActive(showBar);

        if (!showBar)
            return;

        if (werewolfHealthFill != null)
        {
            werewolfHealthFill.fillAmount = werewolf.HealthNormalized;
            werewolfHealthFill.color = werewolf.IsExposed
                ? new Color(1.0f, 0.78f, 0.18f, 1f)
                : new Color(0.85f, 0.16f, 0.18f, 1f);
        }

        if (werewolfBossText != null)
        {
            string vulnerability = werewolf.IsExposed ? "ВРАЗЛИВИЙ (КРИТ!)" : "ЗАХИЩЕНИЙ (ФАЄР / ПАРКАН)";
            werewolfBossText.text = $"ВОВКУЛАКА: {Mathf.CeilToInt(werewolf.CurrentHealth)} / {Mathf.CeilToInt(werewolf.MaxHealth)} HP  —  {vulnerability}";
            werewolfBossText.color = werewolf.IsExposed ? new Color(1.0f, 0.86f, 0.25f) : Color.white;
        }
    }

    private void UpdateInventoryUI()
    {
        if (playerInventory == null)
            return;

        int selected = playerInventory.SelectedSlotIndex;

        for (int i = 0; i < PlayerInventory.SlotCount; i++)
        {
            LootItem item = playerInventory.GetSlot(i);
            bool isSelected = i == selected;

            if (slotBackgrounds != null && i < slotBackgrounds.Length && slotBackgrounds[i] != null)
                slotBackgrounds[i].color = isSelected ? selectedSlotColor : normalSlotColor;

            if (slotAccentBars != null && i < slotAccentBars.Length && slotAccentBars[i] != null)
            {
                if (item == null)
                    slotAccentBars[i].color = new Color(0.22f, 0.25f, 0.30f, 0.55f);
                else if (item is MedkitItem || item is DefibrillatorItem)
                    slotAccentBars[i].color = new Color(0.32f, 0.95f, 0.52f, 1f);
                else if (item is FlareItem || item is HuntingWeaponItem)
                    slotAccentBars[i].color = new Color(0.32f, 0.84f, 1.0f, 1f);
                else if (item.IsStackable)
                    slotAccentBars[i].color = new Color(0.68f, 0.90f, 0.34f, 1f);
                else
                    slotAccentBars[i].color = item.Rarity == LootRarity.Rare ? rareItemTextColor : new Color(0.75f, 0.78f, 0.82f, 1f);
            }

            if (slotItemTexts != null && i < slotItemTexts.Length && slotItemTexts[i] != null)
            {
                if (item != null)
                {
                    slotItemTexts[i].text = item.StackCount > 1
                        ? $"{item.ItemName} x{item.StackCount}"
                        : item.ItemName;

                    if (item is MedkitItem || item is DefibrillatorItem)
                        slotItemTexts[i].color = medkitTextColor;
                    else if (item is FlareItem || item is HuntingWeaponItem)
                        slotItemTexts[i].color = new Color(0.55f, 0.88f, 1.0f);
                    else
                        slotItemTexts[i].color = item.Rarity == LootRarity.Rare ? rareItemTextColor : commonItemTextColor;
                }
                else
                {
                    slotItemTexts[i].text = "—";
                    slotItemTexts[i].color = new Color(0.62f, 0.65f, 0.70f);
                }
            }

            if (slotValueTexts != null && i < slotValueTexts.Length && slotValueTexts[i] != null)
            {
                if (item == null)
                    slotValueTexts[i].text = "";
                else if (item is MedkitItem)
                    slotValueTexts[i].text = "ЛКМ: +1 серце";
                else if (item is DefibrillatorItem)
                    slotValueTexts[i].text = "E/ЛКМ: оживити";
                else if (item is FlareItem)
                    slotValueTexts[i].text = "ЛКМ: фаєр";
                else if (item is HuntingWeaponItem)
                    slotValueTexts[i].text = "ЛКМ: постріл";
                else if (item.StackCount > 1)
                    slotValueTexts[i].text = $"${item.TotalValue} (${item.Value}/шт)";
                else
                    slotValueTexts[i].text = $"${item.Value}";
            }
        }
    }
}
