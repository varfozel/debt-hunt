using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SellUI : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private GameObject sellPanel;
    [SerializeField] private Transform itemListParent;
    [SerializeField] private GameObject sellItemEntryPrefab;
    [SerializeField] private TextMeshProUGUI moneyText;

    [Header("References")]
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private DebtManager debtManager;
    [SerializeField] private PlayerController playerController;

    private Inventory currentInventory;
    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Start()
    {
        if (sellPanel != null)
            sellPanel.SetActive(false);
    }

    private void Update()
    {
        if (isOpen && Input.GetKeyDown(KeyCode.Escape))
            Close();
    }

    public void Open(GameObject interactor)
    {
        if (interactor == null) return;

        if (!interactor.TryGetComponent(out Inventory inventory))
        {
            Debug.LogWarning("SellUI: Interactor has no Inventory component!", this);
            return;
        }

        currentInventory = inventory;
        isOpen = true;

        if (sellPanel != null)
            sellPanel.SetActive(true);

        if (playerController != null)
            playerController.SetCursorLocked(false);

        RefreshUI();
    }

    public void Close()
    {
        isOpen = false;

        if (sellPanel != null)
            sellPanel.SetActive(false);

        if (playerController != null)
            playerController.SetCursorLocked(true);

        currentInventory = null;
    }

    private void RefreshUI()
    {
        ClearList();

        if (currentInventory == null) return;

        List<ItemData> items = currentInventory.GetItems();

        foreach (ItemData item in items)
        {
            GameObject entry = Instantiate(sellItemEntryPrefab, itemListParent);

            TextMeshProUGUI text = entry.GetComponentInChildren<TextMeshProUGUI>();
            if (text != null)
                text.text = $"{item.itemName} — ${item.value}";

            Button sellButton = entry.GetComponentInChildren<Button>();
            if (sellButton != null)
            {
                ItemData capturedItem = item;
                sellButton.onClick.AddListener(() => SellItem(capturedItem));
            }
        }

        UpdateMoneyText();
    }

    private void SellItem(ItemData item)
    {
        if (currentInventory == null || item == null) return;

        currentInventory.RemoveItem(item);

        if (moneyManager != null)
            moneyManager.AddMoney(item.value);

        if (debtManager != null)
            debtManager.PayDebt(item.value);

        RefreshUI();
    }

    private void UpdateMoneyText()
    {
        if (moneyText == null || moneyManager == null) return;
        moneyText.text = $"Money: ${moneyManager.CurrentMoney:N0}";
    }

    private void ClearList()
    {
        if (itemListParent == null) return;

        for (int i = itemListParent.childCount - 1; i >= 0; i--)
            Destroy(itemListParent.GetChild(i).gameObject);
    }
}
