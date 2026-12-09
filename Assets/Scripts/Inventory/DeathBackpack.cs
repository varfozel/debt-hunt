using System.Collections.Generic;
using UnityEngine;

public class DeathBackpack : MonoBehaviour, IInteractable
{
    [SerializeField] private string ownerName = "Гравець";

    private readonly List<LootItem> storedItems = new List<LootItem>();

    public string OwnerName => ownerName;
    public int StoredItemCount => storedItems.Count;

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

        if (storedItems.Count == 0)
            return $"Рюкзак {ownerName} порожній";

        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return $"Рюкзак {ownerName} ({storedItems.Count} шт.) — інвентар заповнений";

        return $"[E] Забрати речі з рюкзака {ownerName} ({storedItems.Count} шт.)";
    }

    public void Interact(GameObject interactor)
    {
        if (interactor == null)
            return;

        CleanupNulls();
        if (storedItems.Count == 0)
        {
            Destroy(gameObject);
            return;
        }

        PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
        if (inventory == null)
            inventory = interactor.GetComponentInParent<PlayerInventory>();

        if (inventory == null)
        {
            Debug.LogWarning("[DeathBackpack] На гравці відсутній компонент PlayerInventory!", interactor);
            return;
        }

        int transferred = 0;
        for (int i = storedItems.Count - 1; i >= 0; i--)
        {
            LootItem item = storedItems[i];
            if (item == null)
            {
                storedItems.RemoveAt(i);
                continue;
            }

            if (inventory.TryAddItem(item))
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
        else
        {
            Debug.Log($"[DeathBackpack] Інвентар заповнений — не вдалося забрати речі з рюкзака '{ownerName}'.", this);
        }

        if (storedItems.Count == 0)
            Destroy(gameObject);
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
