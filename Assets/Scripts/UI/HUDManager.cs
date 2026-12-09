using UnityEngine;
using TMPro;

public class HUDManager : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TextMeshProUGUI debtText;
    [SerializeField] private TextMeshProUGUI moneyText;
    [SerializeField] private TextMeshProUGUI weightText;

    [Header("References")]
    [SerializeField] private DebtManager debtManager;
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private Inventory playerInventory;

    private void Start()
    {
        if (debtManager != null)
        {
            debtManager.OnDebtChanged += UpdateDebtUI;
            UpdateDebtUI(debtManager.CurrentDebt);
        }

        if (moneyManager != null)
        {
            moneyManager.OnMoneyChanged += UpdateMoneyUI;
            UpdateMoneyUI(moneyManager.CurrentMoney);
        }

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged += UpdateWeightUI;
            UpdateWeightUI();
        }
    }

    private void OnDestroy()
    {
        if (debtManager != null)
            debtManager.OnDebtChanged -= UpdateDebtUI;

        if (moneyManager != null)
            moneyManager.OnMoneyChanged -= UpdateMoneyUI;

        if (playerInventory != null)
            playerInventory.OnInventoryChanged -= UpdateWeightUI;
    }

    private void UpdateDebtUI(int debt)
    {
        if (debtText != null)
            debtText.text = $"DEBT: ${debt:N0}";
    }

    private void UpdateMoneyUI(int money)
    {
        if (moneyText != null)
            moneyText.text = $"MONEY: ${money:N0}";
    }

    private void UpdateWeightUI()
    {
        if (weightText == null || playerInventory == null) return;
        weightText.text = $"WEIGHT: {playerInventory.CurrentWeight} / {playerInventory.MaxWeight} kg";
    }
}
