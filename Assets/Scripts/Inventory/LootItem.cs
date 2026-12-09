using UnityEngine;

public enum LootRarity
{
    Common,
    Rare
}

public class LootItem : MonoBehaviour, IInteractable
{
    [Header("Loot Info")]
    [SerializeField] private string itemName = "Металобрухт";
    [SerializeField] private int value = 50;
    [SerializeField] private LootRarity rarity = LootRarity.Common;

    private Collider[] cachedColliders;
    private Rigidbody cachedRigidbody;

    public string ItemName => itemName;
    public int Value => value;
    public LootRarity Rarity => rarity;
    public bool IsInInventory { get; private set; }
    public virtual bool CanBeSold => true;

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    public virtual string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Інвентар заповнений (4/4)";

        string rarityLabel = rarity == LootRarity.Rare ? "Рідкісний" : "Звичайний";
        return $"[E] Підібрати {itemName} (${value}, {rarityLabel})";
    }

    public virtual bool TryUse(GameObject user)
    {
        return false;
    }

    public void Interact(GameObject interactor)
    {
        if (IsInInventory || interactor == null)
            return;

        PlayerInventory inventory = interactor.GetComponent<PlayerInventory>();
        if (inventory == null)
            inventory = interactor.GetComponentInParent<PlayerInventory>();

        if (inventory == null)
        {
            Debug.LogWarning("[LootItem] На гравці відсутній компонент PlayerInventory!", interactor);
            return;
        }

        inventory.TryAddItem(this);
    }

    public void OnPickedUp(Transform holdParent, bool visibleInHand)
    {
        IsInInventory = true;
        SetPhysicsEnabled(false);

        transform.SetParent(holdParent, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        gameObject.SetActive(visibleInHand);
    }

    public void SetHeldVisualActive(bool active)
    {
        if (!IsInInventory)
            return;

        gameObject.SetActive(active);
    }

    public void OnDropped(Vector3 worldPosition, Quaternion worldRotation)
    {
        IsInInventory = false;
        transform.SetParent(null);
        transform.SetPositionAndRotation(worldPosition, worldRotation);
        gameObject.SetActive(true);
        SetPhysicsEnabled(true);
    }

    public void OnSold()
    {
        IsInInventory = false;
        Destroy(gameObject);
    }

    private void SetPhysicsEnabled(bool enabled)
    {
        if (cachedColliders == null || cachedColliders.Length == 0)
            cachedColliders = GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < cachedColliders.Length; i++)
        {
            if (cachedColliders[i] != null)
                cachedColliders[i].enabled = enabled;
        }

        if (cachedRigidbody != null)
        {
            cachedRigidbody.isKinematic = !enabled;
            cachedRigidbody.detectCollisions = enabled;
        }
    }

    private void OnValidate()
    {
        value = Mathf.Max(1, value);
    }
}
