using System.Collections.Generic;
using UnityEngine;

public class DeathBackpack : MonoBehaviour, IInteractable
{
    [SerializeField] private string ownerName = "Гравець";

    private readonly List<LootItem> storedItems = new List<LootItem>();
    private PlayerHealth ownerHealth;

    public string OwnerName => ownerName;
    public PlayerHealth OwnerHealth => ownerHealth;
    public bool CanFieldRevive => ownerHealth != null && ownerHealth.IsDead;
    public int StoredItemCount => storedItems.Count;

    public void Initialize(PlayerHealth owner, List<LootItem> items)
    {
        ownerHealth = owner;
        Initialize(owner != null ? owner.name : "Гравець", items);
    }

    public void Initialize(string deadPlayerName, List<LootItem> items)
    {
        ownerName = string.IsNullOrEmpty(deadPlayerName) ? "Гравець" : deadPlayerName;
        storedItems.Clear();

        if (items == null)
            return;

        for (int i = 0; i < items.Count; i++)
        {
            LootItem item = items[i];
            if (item == null)
                continue;

            item.OnPickedUp(transform, visibleInHand: false);
            storedItems.Add(item);
        }
    }

    public string GetInteractionPrompt()
    {
        CleanupNulls();

        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.SelectedItem is DefibrillatorItem && CanFieldRevive)
            return $"[E / ЛКМ] Воскресити {ownerName} дефібрилятором (1 серце, гучний розряд!)";

        if (storedItems.Count == 0)
            return $"Рюкзак {ownerName} порожній";

        if (localInv != null && localInv.IsFull)
            return $"Рюкзак {ownerName} ({storedItems.Count} шт.) — інвентар заповнений";

        return $"[E] Забрати речі з рюкзака {ownerName} ({storedItems.Count} шт.)";
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null)
            return;

        CleanupNulls();

        PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
        if (inventory == null)
            inventory = interactor.GetComponentInParent<PlayerInventory>();

        if (inventory == null)
        {
            Debug.LogWarning("[DeathBackpack] На гравці відсутній компонент PlayerInventory!", interactor);
            return;
        }

        // Stage 5: If holding a Defibrillator and owner is dead, revive immediately on [E]
        if (inventory.SelectedItem is DefibrillatorItem defib && CanFieldRevive)
        {
            if (defib.TryReviveBackpack(this, interactor))
                inventory.ClearSelectedSlot();
            return;
        }

        if (storedItems.Count == 0)
        {
            Destroy(gameObject);
            return;
        }

        TransferItemsTo(inventory);
    }

    public int TransferItemsTo(PlayerInventory targetInventory)
    {
        if (targetInventory == null)
            return 0;

        CleanupNulls();
        int transferred = 0;

        for (int i = storedItems.Count - 1; i >= 0; i--)
        {
            LootItem item = storedItems[i];
            if (item == null)
            {
                storedItems.RemoveAt(i);
                continue;
            }

            if (targetInventory.TryAddItem(item))
            {
                storedItems.RemoveAt(i);
                transferred++;
            }
            else
            {
                break;
            }
        }

        if (transferred > 0)
        {
            Debug.Log(
                $"[DeathBackpack] Забрано {transferred} предметів із рюкзака '{ownerName}'. Залишилось у рюкзаку: {storedItems.Count}.",
                this);
        }
        else if (storedItems.Count > 0)
        {
            Debug.Log($"[DeathBackpack] Інвентар заповнений — не вдалося забрати речі з рюкзака '{ownerName}'.", this);
        }

        if (storedItems.Count == 0 && !CanFieldRevive)
            Destroy(gameObject);

        return transferred;
    }

    private void CleanupNulls()
    {
        for (int i = storedItems.Count - 1; i >= 0; i--)
        {
            if (storedItems[i] == null)
                storedItems.RemoveAt(i);
        }
    }
}
