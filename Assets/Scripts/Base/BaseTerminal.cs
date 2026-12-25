using Mirror;
using UnityEngine;

public class BaseTerminal : NetworkBehaviour, IInteractable
{
    public static BaseTerminal ActiveTerminal { get; private set; }

    [Header("References (Optional — auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private BaseTerminalUI terminalUI;
    [SerializeField] private DebtOutcomeUI outcomeUI;

    [Header("Networked Shop Prefabs (Spawned by Server on Purchase)")]
    [SerializeField] private MedkitItem medkitPrefab;
    [SerializeField] private FuelCanister fuelCanisterPrefab;
    [SerializeField] private DefibrillatorItem defibrillatorPrefab;
    [SerializeField] private FlareItem flarePrefab;
    [SerializeField] private HuntingWeaponItem huntingWeaponPrefab;

    public bool IsNetworkActive => NetworkServer.active || NetworkClient.active;

    private void Awake()
    {
        if (ActiveTerminal == null)
            ActiveTerminal = this;
    }

    private void OnDestroy()
    {
        if (ActiveTerminal == this)
            ActiveTerminal = null;
    }

    public string GetInteractionPrompt()
    {
        GameManager gm = ResolveGameManager();
        if (gm == null)
            return "[E] Open the cabin terminal";

        if (gm.HasUnpaidDeadPlayer)
            return $"[E] Use the terminal (Ransom: ${gm.ReviveCost} | Cash: ${gm.CurrentMoney})";

        if (gm.IsDebtPaid)
            return $"[E] Use the terminal (Debt paid | Cash: ${gm.CurrentMoney})";

        if (gm.CanPayDebt)
            return $"[E] Use the terminal. You can pay the debt (${gm.CurrentMoney} / ${gm.TargetDebt})";

        return $"[E] Use the terminal: shop and debt (${gm.CurrentMoney} / ${gm.TargetDebt})";
    }

    public void Interact(GameObject interactor)
    {
        BaseTerminalUI ui = ResolveTerminalUI();
        if (ui != null)
        {
            ui.Open(interactor);
            return;
        }

        GameManager gm = ResolveGameManager();
        if (gm == null)
        {
            Debug.LogError("[BaseTerminal] GameManager не знайдено в сцені!", this);
            return;
        }

        if (gm.HasUnpaidDeadPlayer && gm.TryPayRevive())
            return;

        DebtOutcomeUI outcome = ResolveOutcomeUI();
        if (gm.IsDebtPaid)
        {
            outcome?.ShowDebtPaidChoice();
            return;
        }

        if (gm.CanPayDebt && gm.TryPayFullDebt())
            outcome?.ShowDebtPaidChoice();
        else
            Debug.Log($"[BaseTerminal] Недостатньо коштів: ${gm.CurrentMoney} / ${gm.TargetDebt}.", this);
    }

    /// <summary>
    /// Server-authoritative Mirror Command for co-op shop purchases.
    /// itemIndex: 0=Medkit, 1=FuelCanister, 2=Defibrillator, 3=Flare, 4=HuntingWeapon.
    /// </summary>
    [Command(requiresAuthority = false)]
    public void CmdRequestPurchaseItem(int itemIndex, int price, Vector3 deliveryPosition)
    {
        GameManager gm = ResolveGameManager();
        if (gm == null)
            return;

        int authoritativePrice = price;
        GameBalanceConfig cfg = gm.BalanceConfig;
        if (cfg != null)
        {
            int cfgPrice = cfg.GetShopPrice(itemIndex);
            if (cfgPrice > 0)
                authoritativePrice = cfgPrice;
        }

        if (!gm.SpendMoney(authoritativePrice))
            return;

        GameObject prefabToSpawn = ResolvePrefabByIndex(itemIndex);
        if (prefabToSpawn == null)
        {
            Debug.LogError($"[BaseTerminal] Префаб для shop itemIndex={itemIndex} не призначено!", this);
            return;
        }

        GameObject spawned = Instantiate(prefabToSpawn, deliveryPosition, Quaternion.identity);
        spawned.name = $"{prefabToSpawn.name}_Shop";

        if (NetworkServer.active && spawned.GetComponent<NetworkIdentity>() != null)
            NetworkServer.Spawn(spawned);
    }

    private GameObject ResolvePrefabByIndex(int itemIndex)
    {
        switch (itemIndex)
        {
            case 0: return medkitPrefab != null ? medkitPrefab.gameObject : null;
            case 1: return fuelCanisterPrefab != null ? fuelCanisterPrefab.gameObject : null;
            case 2: return defibrillatorPrefab != null ? defibrillatorPrefab.gameObject : null;
            case 3: return flarePrefab != null ? flarePrefab.gameObject : null;
            case 4: return huntingWeaponPrefab != null ? huntingWeaponPrefab.gameObject : null;
            default: return null;
        }
    }

    private GameManager ResolveGameManager()
    {
        if (gameManager == null)
            gameManager = GameManager.Instance;
        return gameManager;
    }

    private BaseTerminalUI ResolveTerminalUI()
    {
        if (terminalUI == null)
            terminalUI = BaseTerminalUI.Instance;
        return terminalUI;
    }

    private DebtOutcomeUI ResolveOutcomeUI()
    {
        if (outcomeUI == null)
            outcomeUI = DebtOutcomeUI.Instance;
        return outcomeUI;
    }
}
