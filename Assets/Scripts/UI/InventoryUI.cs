using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class InventoryUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform itemListParent;
    [SerializeField] private GameObject itemEntryPrefab;
    [SerializeField] private TextMeshProUGUI weightText;
    [SerializeField] private Inventory playerInventory;
    [SerializeField] private PlayerController playerController;

    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Start()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(false);

        if (playerInventory != null)
            playerInventory.OnInventoryChanged += OnInventoryChanged;
    }

    private void OnDestroy()
    {
        if (playerInventory != null)
            playerInventory.OnInventoryChanged -= OnInventoryChanged;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
            Toggle();
    }

    public void Toggle()
    {
        isOpen = !isOpen;

        if (inventoryPanel != null)
            inventoryPanel.SetActive(isOpen);

        if (playerController != null)
            playerController.SetCursorLocked(!isOpen);

        if (isOpen)
            RefreshUI();
    }

    private void OnInventoryChanged()
    {
        if (isOpen)
            RefreshUI();
    }

    private void RefreshUI()
    {
        ClearList();

        if (playerInventory == null) return;

        List<ItemData> items = playerInventory.GetItems();

        foreach (ItemData item in items)
        {
            GameObject entry = Instantiate(itemEntryPrefab, itemListParent);
            TextMeshProUGUI text = entry.GetComponentInChildren<TextMeshProUGUI>();

            if (text != null)
                text.text = $"{item.itemName} — {item.weight}kg — ${item.value}";
        }

        if (weightText != null)
            weightText.text = $"{playerInventory.CurrentWeight} / {playerInventory.MaxWeight} kg";
    }

    private void ClearList()
    {
        if (itemListParent == null) return;

        for (int i = itemListParent.childCount - 1; i >= 0; i--)
            Destroy(itemListParent.GetChild(i).gameObject);
    }
}
