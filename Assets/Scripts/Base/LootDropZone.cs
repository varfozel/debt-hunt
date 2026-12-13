using UnityEngine;

public class LootDropZone : MonoBehaviour, IInteractable
{
    [Header("References (Optional — auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;

    [Header("Sell Behavior")]
    [SerializeField] private bool sellAllLootInInventory = true;

    public string GetInteractionPrompt()
    {
        PlayerInventory inventory = PlayerInventory.LocalInventory;
        if (inventory == null)
            return "[E] Здати лут на продаж";

        if (sellAllLootInInventory)
        {
            if (inventory.HasSellableLoot)
                return $"[E] Продати весь лут ({inventory.SellableLootCount} шт. за ${inventory.TotalLootValue})";

            return "Зона здачі луту (немає луту для продажу)";
        }

        LootItem selected = inventory.SelectedItem;
        if (selected != null && selected.CanBeSold)
        {
            if (selected.StackCount > 1)
                return $"[E] Продати {selected.ItemName} x{selected.StackCount} (${selected.TotalValue})";

            return $"[E] Продати {selected.ItemName} (${selected.Value})";
        }

        return "Зона здачі луту (оберіть предмет для продажу)";
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null)
            return;

        PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
        if (inventory == null)
            inventory = interactor.GetComponentInParent<PlayerInventory>();

        if (inventory == null)
        {
            Debug.LogWarning("[LootDropZone] На гравці відсутній компонент PlayerInventory!", interactor);
            return;
        }

        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null)
        {
            Debug.LogError("[LootDropZone] GameManager не знайдено в сцені!", this);
            return;
        }

        if (sellAllLootInInventory)
        {
            int earned = inventory.SellAllLoot(out int soldCount);
            if (soldCount <= 0)
            {
                Debug.Log("[LootDropZone] У гравця немає луту для продажу.", this);
                return;
            }

            gm.AddMoney(earned);
            if (GameAudioLibrary.Instance != null)
                GameAudioLibrary.Play2D(GameAudioLibrary.Instance.sellCoinsClip, 0.72f, 0.05f);
            Debug.Log($"[LootDropZone] Продано {soldCount} од. луту за ${earned}. Баланс: ${gm.CurrentMoney} / ${gm.TargetDebt}.", this);
        }
        else
        {
            int earned = inventory.SellSelectedItem(out string soldName, out int soldCount);
            if (earned <= 0)
            {
                Debug.Log("[LootDropZone] У вибраному слоті немає луту для продажу.", this);
                return;
            }

            gm.AddMoney(earned);
            if (GameAudioLibrary.Instance != null)
                GameAudioLibrary.Play2D(GameAudioLibrary.Instance.sellCoinsClip, 0.72f, 0.05f);
            string qtyText = soldCount > 1 ? $" x{soldCount}" : "";
            Debug.Log($"[LootDropZone] Продано '{soldName}{qtyText}' за ${earned}. Баланс: ${gm.CurrentMoney} / ${gm.TargetDebt}.", this);
        }
    }
}
