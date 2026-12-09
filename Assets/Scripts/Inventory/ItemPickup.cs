using UnityEngine;

public class ItemPickup : MonoBehaviour, IInteractable
{
    [Header("Item Data")]
    [SerializeField] private ItemData itemData;

    public ItemData ItemData => itemData;

    public void Interact(GameObject interactor)
    {
        if (itemData == null)
        {
            Debug.LogWarning("ItemPickup: No ItemData assigned!", this);
            return;
        }

        if (interactor == null)
            return;

        if (interactor.TryGetComponent(out Inventory inventory))
        {
            if (inventory.AddItem(itemData))
            {
                Destroy(gameObject);
            }
        }
    }

    public string GetInteractionPrompt()
    {
        if (itemData == null) return "[E] Pick up";
        return $"[E] Pick up {itemData.itemName}";
    }
}
