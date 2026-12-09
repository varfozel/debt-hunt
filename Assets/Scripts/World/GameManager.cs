using UnityEngine;

/// <summary>
/// Central reference holder for the game systems.
/// Assign references in Inspector — no FindObjectOfType or singletons.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Inventory playerInventory;

    [Header("Economy")]
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private DebtManager debtManager;

    public PlayerController PlayerController => playerController;
    public Inventory PlayerInventory => playerInventory;
    public MoneyManager MoneyManager => moneyManager;
    public DebtManager DebtManager => debtManager;

    private void Awake()
    {
        ValidateReferences();
    }

    private void ValidateReferences()
    {
        if (playerController == null)
            Debug.LogError("GameManager: PlayerController reference is missing!", this);
        if (playerInventory == null)
            Debug.LogError("GameManager: Inventory reference is missing!", this);
        if (moneyManager == null)
            Debug.LogError("GameManager: MoneyManager reference is missing!", this);
        if (debtManager == null)
            Debug.LogError("GameManager: DebtManager reference is missing!", this);
    }
}
