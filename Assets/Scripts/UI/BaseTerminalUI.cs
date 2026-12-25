using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BaseTerminalUI : MonoBehaviour
{
    public static BaseTerminalUI Instance { get; private set; }

    [Header("Core References (Auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private DebtOutcomeUI outcomeUI;
    [SerializeField] private Transform deliveryPoint;

    [Header("Shop Item Prefabs")]
    [SerializeField] private MedkitItem medkitPrefab;
    [SerializeField] private FuelCanister fuelCanisterPrefab;
    [SerializeField] private DefibrillatorItem defibrillatorPrefab;
    [SerializeField] private FlareItem flarePrefab;
    [SerializeField] private HuntingWeaponItem huntingWeaponPrefab;

    [Header("Shop Prices")]
    [SerializeField] private int medkitPrice = 60;
    [SerializeField] private int fuelCanisterPrice = 80;
    [SerializeField] private int defibrillatorPrice = 200;
    [SerializeField] private int flarePrice = 70;
    [SerializeField] private int huntingWeaponPrice = 150;

    [Header("UI Elements")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TextMeshProUGUI headerBalanceText;
    [SerializeField] private TextMeshProUGUI feedbackText;
    [SerializeField] private Button closeButton;

    [Header("Debt & Revive Buttons")]
    [SerializeField] private Button payDebtButton;
    [SerializeField] private TextMeshProUGUI payDebtButtonText;
    [SerializeField] private Button payReviveButton;
    [SerializeField] private TextMeshProUGUI payReviveButtonText;

    [Header("Shop Buttons")]
    [SerializeField] private Button buyMedkitButton;
    [SerializeField] private Button buyFuelCanisterButton;
    [SerializeField] private Button buyDefibrillatorButton;
    [SerializeField] private Button buyFlareButton;
    [SerializeField] private Button buyHuntingWeaponButton;

    private bool isOpen;
    private GameObject activeInteractor;
    private PlayerController activePlayerController;
    private PlayerInteraction activePlayerInteraction;
    private PlayerInventory activePlayerInventory;
    private FuelCarrier activeFuelCarrier;
    private int deliverySpawnCounter;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void Start()
    {
        ResolveReferences();
        SyncPricesFromBalanceConfig();

        if (closeButton != null) closeButton.onClick.AddListener(() => Close(relockCursor: true));
        if (payDebtButton != null) payDebtButton.onClick.AddListener(OnPayDebtClicked);
        if (payReviveButton != null) payReviveButton.onClick.AddListener(OnPayReviveClicked);

        if (buyMedkitButton != null) buyMedkitButton.onClick.AddListener(() => TryBuyInventoryItem(0, medkitPrefab, medkitPrice, "Medkit"));
        if (buyFuelCanisterButton != null) buyFuelCanisterButton.onClick.AddListener(TryBuyFuelCanister);
        if (buyDefibrillatorButton != null) buyDefibrillatorButton.onClick.AddListener(() => TryBuyInventoryItem(2, defibrillatorPrefab, defibrillatorPrice, "Defibrillator"));
        if (buyFlareButton != null) buyFlareButton.onClick.AddListener(() => TryBuyInventoryItem(3, flarePrefab, flarePrice, "Flare"));
        if (buyHuntingWeaponButton != null) buyHuntingWeaponButton.onClick.AddListener(() => TryBuyInventoryItem(4, huntingWeaponPrefab, huntingWeaponPrice, "Shock spear"));

        if (gameManager != null)
            gameManager.OnEconomyChanged += HandleEconomyChanged;

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (gameManager != null)
            gameManager.OnEconomyChanged -= HandleEconomyChanged;
    }

    private void Update()
    {
        if (!isOpen)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
            Close(relockCursor: true);
    }

    public void Open(GameObject interactor)
    {
        if (isOpen)
            return;

        ResolveReferences();
        SyncPricesFromBalanceConfig();
        activeInteractor = interactor;

        if (interactor != null)
        {
            activePlayerController = interactor.GetComponent<PlayerController>() ?? interactor.GetComponentInParent<PlayerController>();
            activePlayerInteraction = interactor.GetComponent<PlayerInteraction>() ?? interactor.GetComponentInParent<PlayerInteraction>();
            activePlayerInventory = interactor.GetComponent<PlayerInventory>() ?? interactor.GetComponentInParent<PlayerInventory>();
            activeFuelCarrier = interactor.GetComponent<FuelCarrier>() ?? interactor.GetComponentInParent<FuelCarrier>();
        }

        isOpen = true;
        if (panelRoot != null)
            panelRoot.SetActive(true);

        // Lock player movement, interaction, inventory & unlock cursor (PlayerCamera automatically stops rotating)
        if (activePlayerController != null)
        {
            activePlayerController.SetMovementEnabled(false);
            activePlayerController.SetCursorLocked(false);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (activePlayerInteraction != null)
            activePlayerInteraction.SetInteractionEnabled(false);

        if (activePlayerInventory != null)
            activePlayerInventory.SetInputEnabled(false);

        SetFeedback("Choose an action or gear to buy. [Esc] closes.", Color.white);
        RefreshUI();
    }

    public void Close(bool relockCursor)
    {
        if (!isOpen)
            return;

        isOpen = false;
        if (panelRoot != null)
            panelRoot.SetActive(false);

        if (activePlayerController != null)
        {
            activePlayerController.SetMovementEnabled(true);
            if (relockCursor)
                activePlayerController.SetCursorLocked(true);
        }
        else if (relockCursor)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (activePlayerInteraction != null)
            activePlayerInteraction.SetInteractionEnabled(true);

        if (activePlayerInventory != null)
            activePlayerInventory.SetInputEnabled(true);

        activeInteractor = null;
    }

    private void OnPayDebtClicked()
    {
        ResolveReferences();
        SyncPricesFromBalanceConfig();
        if (gameManager == null)
            return;

        if (gameManager.IsDebtPaid)
        {
            Close(relockCursor: false);
            if (outcomeUI != null)
                outcomeUI.ShowDebtPaidChoice();
            return;
        }

        if (!gameManager.CanPayDebt)
        {
            SetFeedback($"Not enough cash for the debt. You need ${gameManager.TargetDebt}.", new Color(1f, 0.4f, 0.35f));
            return;
        }

        if (gameManager.TryPayFullDebt())
        {
            Close(relockCursor: false);
            if (outcomeUI != null)
                outcomeUI.ShowDebtPaidChoice();
        }
    }

    private void OnPayReviveClicked()
    {
        ResolveReferences();
        SyncPricesFromBalanceConfig();
        if (gameManager == null)
            return;

        if (gameManager.TryPayRevive())
        {
            SetFeedback("Ransom paid. Your teammate comes back to the cabin next morning.", new Color(0.45f, 0.95f, 0.55f));
            RefreshUI();
        }
        else if (!gameManager.HasUnpaidDeadPlayer)
        {
            SetFeedback("No dead teammate needs a ransom right now.", new Color(0.85f, 0.85f, 0.6f));
        }
        else
        {
            SetFeedback($"Not enough cash for the ransom. You need ${gameManager.ReviveCost}.", new Color(1f, 0.4f, 0.35f));
        }
    }

    private void TryBuyInventoryItem(int shopIndex, LootItem prefab, int price, string displayName)
    {
        ResolveReferences();
        SyncPricesFromBalanceConfig();
        if (gameManager == null)
            return;

        if (gameManager.CurrentMoney < price)
        {
            SetFeedback($"Not enough cash for '{displayName}' (${price}). Cash: ${gameManager.CurrentMoney}.", new Color(1f, 0.4f, 0.35f));
            return;
        }

        Vector3 spawnPos = GetNextDeliveryPosition(0.25f);

        // If running as a remote co-op client, ask server-side BaseTerminal to deduct & spawn networked item
        BaseTerminal terminal = BaseTerminal.ActiveTerminal;
        if (terminal != null && terminal.IsNetworkActive && !terminal.isServer)
        {
            terminal.CmdRequestPurchaseItem(shopIndex, price, spawnPos);
            SetFeedback($"Bought: {displayName} (${price}). It is at the pickup spot next to the terminal.", new Color(0.45f, 0.98f, 0.52f));
            RefreshUI();
            return;
        }

        if (prefab == null)
        {
            SetFeedback($"Error: prefab '{displayName}' is not assigned in BaseTerminalUI.", new Color(1f, 0.35f, 0.35f));
            return;
        }

        if (!gameManager.SpendMoney(price))
        {
            SetFeedback($"Not enough cash for '{displayName}' (${price}). Cash: ${gameManager.CurrentMoney}.", new Color(1f, 0.4f, 0.35f));
            return;
        }

        LootItem spawned = Instantiate(prefab, spawnPos, Quaternion.identity);
        spawned.name = $"{prefab.name}_Bought";

        if (Mirror.NetworkServer.active && spawned.GetComponent<Mirror.NetworkIdentity>() != null)
            Mirror.NetworkServer.Spawn(spawned.gameObject);

        if (activePlayerInventory != null && activePlayerInventory.TryAddItem(spawned))
        {
            SetFeedback($"Bought: {displayName} (${price}). It is in your pockets.", new Color(0.45f, 0.98f, 0.52f));
            Debug.Log($"[BaseTerminalUI] Куплено '{displayName}' за ${price} → додано в PlayerInventory.", this);
        }
        else
        {
            SetFeedback($"Bought: {displayName} (${price}). Your slots are full, so it is next to the terminal.", new Color(1f, 0.85f, 0.35f));
            Debug.Log($"[BaseTerminalUI] Куплено '{displayName}' за ${price} → заспавнено на точці видачі {spawnPos}.", this);
        }

        RefreshUI();
    }

    private void TryBuyFuelCanister()
    {
        ResolveReferences();
        SyncPricesFromBalanceConfig();
        if (gameManager == null)
            return;

        if (gameManager.CurrentMoney < fuelCanisterPrice)
        {
            SetFeedback($"Not enough cash for a fuel can (${fuelCanisterPrice}). Cash: ${gameManager.CurrentMoney}.", new Color(1f, 0.4f, 0.35f));
            return;
        }

        Vector3 spawnPos = GetNextDeliveryPosition(0.30f);

        BaseTerminal terminal = BaseTerminal.ActiveTerminal;
        if (terminal != null && terminal.IsNetworkActive && !terminal.isServer)
        {
            terminal.CmdRequestPurchaseItem(1, fuelCanisterPrice, spawnPos);
            SetFeedback($"Bought: fuel can (${fuelCanisterPrice}). It is at the pickup spot next to the terminal.", new Color(0.45f, 0.98f, 0.52f));
            RefreshUI();
            return;
        }

        if (fuelCanisterPrefab == null)
        {
            SetFeedback("Error: the fuel can prefab is not assigned in BaseTerminalUI.", new Color(1f, 0.35f, 0.35f));
            return;
        }

        if (!gameManager.SpendMoney(fuelCanisterPrice))
        {
            SetFeedback($"Not enough cash for a fuel can (${fuelCanisterPrice}). Cash: ${gameManager.CurrentMoney}.", new Color(1f, 0.4f, 0.35f));
            return;
        }

        FuelCanister canister = Instantiate(fuelCanisterPrefab, spawnPos, Quaternion.identity);
        canister.name = "FuelCanister_Emergency";

        if (Mirror.NetworkServer.active && canister.GetComponent<Mirror.NetworkIdentity>() != null)
            Mirror.NetworkServer.Spawn(canister.gameObject);

        if (activeFuelCarrier != null && !activeFuelCarrier.HasCanister && activeFuelCarrier.TryPickUpCanister(canister))
        {
            SetFeedback($"Bought: fuel can (${fuelCanisterPrice}). It is in your hands.", new Color(0.45f, 0.98f, 0.52f));
            Debug.Log($"[BaseTerminalUI] Куплено аварійну каністру за ${fuelCanisterPrice} → передано у FuelCarrier.", this);
        }
        else
        {
            SetFeedback($"Bought: fuel can (${fuelCanisterPrice}). It is next to the terminal.", new Color(1f, 0.85f, 0.35f));
            Debug.Log($"[BaseTerminalUI] Куплено аварійну каністру за ${fuelCanisterPrice} → заспавнено на точці видачі {spawnPos}.", this);
        }

        RefreshUI();
    }

    private Vector3 GetNextDeliveryPosition(float yOffset)
    {
        deliverySpawnCounter++;
        Vector3 offset = new Vector3(((deliverySpawnCounter % 3) - 1) * 0.42f, yOffset, ((deliverySpawnCounter / 3) % 2) * 0.35f);

        if (deliveryPoint != null)
            return deliveryPoint.position + offset;

        if (activeInteractor != null)
            return activeInteractor.transform.position + activeInteractor.transform.forward * 1.1f + Vector3.up * yOffset;

        return new Vector3(-1.2f, yOffset, 7.2f) + offset;
    }

    private void HandleEconomyChanged(int money, int debt)
    {
        if (isOpen)
            RefreshUI();
    }

    private void RefreshUI()
    {
        ResolveReferences();
        SyncPricesFromBalanceConfig();
        if (gameManager == null)
            return;

        int money = gameManager.CurrentMoney;
        int debt = gameManager.TargetDebt;

        if (headerBalanceText != null)
        {
            headerBalanceText.text = gameManager.IsDebtPaid
                ? $"Cabin terminal   |   Cash: ${money}   |   Debt paid"
                : $"Cabin terminal   |   Cash: ${money}   |   Debt: ${debt}";
        }

        // Debt button
        if (payDebtButton != null)
        {
            payDebtButton.interactable = gameManager.IsDebtPaid || gameManager.CanPayDebt;
            if (payDebtButtonText != null)
            {
                payDebtButtonText.text = gameManager.IsDebtPaid
                    ? "Leave or stay for the final hunt"
                    : $"Pay the whole debt (${debt})";
            }
        }

        // Revive button
        if (payReviveButton != null)
        {
            payReviveButton.interactable = gameManager.CanPayRevive;
            if (payReviveButtonText != null)
            {
                if (gameManager.HasUnpaidDeadPlayer)
                    payReviveButtonText.text = $"Pay the ransom for a dead teammate (${gameManager.ReviveCost})";
                else if (gameManager.HasPendingRevive)
                    payReviveButtonText.text = "Ransom paid (back in the morning)";
                else
                    payReviveButtonText.text = $"Teammate ransom (${gameManager.ReviveCost}). Everyone is alive";
            }
        }

        // Shop buttons affordability
        if (buyMedkitButton != null) buyMedkitButton.interactable = money >= medkitPrice;
        if (buyFuelCanisterButton != null) buyFuelCanisterButton.interactable = money >= fuelCanisterPrice;
        if (buyDefibrillatorButton != null) buyDefibrillatorButton.interactable = money >= defibrillatorPrice;
        if (buyFlareButton != null) buyFlareButton.interactable = money >= flarePrice;
        if (buyHuntingWeaponButton != null) buyHuntingWeaponButton.interactable = money >= huntingWeaponPrice;
    }

    private void SetFeedback(string message, Color color)
    {
        if (feedbackText == null)
            return;

        feedbackText.text = message;
        feedbackText.color = color;
    }

    private void SyncPricesFromBalanceConfig()
    {
        GameBalanceConfig cfg = gameManager != null ? gameManager.BalanceConfig : GameBalanceConfig.Active;
        if (cfg == null)
            return;

        medkitPrice = cfg.medkitPrice;
        fuelCanisterPrice = cfg.fuelCanisterPrice;
        defibrillatorPrice = cfg.defibrillatorPrice;
        flarePrice = cfg.flarePrice;
        huntingWeaponPrice = cfg.huntingWeaponPrice;
    }

    private void ResolveReferences()
    {
        if (gameManager == null)
            gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

        if (outcomeUI == null)
            outcomeUI = DebtOutcomeUI.Instance != null ? DebtOutcomeUI.Instance : FindFirstObjectByType<DebtOutcomeUI>();
    }
}
