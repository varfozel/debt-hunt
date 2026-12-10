using Mirror;
using UnityEngine;

public enum LootRarity
{
    Common,
    Rare
}

public class LootItem : NetworkBehaviour, IInteractable
{
    [Header("Loot Info")]
    [SerializeField] private string itemName = "Металобрухт";
    [SerializeField] private int value = 50;
    [SerializeField] private LootRarity rarity = LootRarity.Common;

    [SyncVar(hook = nameof(OnSyncedInventoryChanged))]
    private bool syncedInInventory;

    private Collider[] cachedColliders;
    private Renderer[] cachedRenderers;
    private Rigidbody cachedRigidbody;
    private bool localInInventory;

    protected bool IsNetworkActive => NetworkServer.active || NetworkClient.active;

    public string ItemName => itemName;
    public int Value => value;
    public LootRarity Rarity => rarity;
    public bool IsInInventory => IsNetworkActive ? syncedInInventory : localInInventory;
    public virtual bool CanBeSold => true;

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (syncedInInventory && !localInInventory)
            SetRemoteHidden(true);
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
        localInInventory = true;
        SetPhysicsEnabled(false);

        transform.SetParent(holdParent, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        SetRenderersEnabled(visibleInHand);

        if (IsNetworkActive)
            CmdSyncInventoryState(true, Vector3.zero, Quaternion.identity);
    }

    public void SetHeldVisualActive(bool active)
    {
        if (!localInInventory)
            return;

        SetRenderersEnabled(active);
    }

    public void OnDropped(Vector3 worldPosition, Quaternion worldRotation)
    {
        localInInventory = false;
        transform.SetParent(null);
        transform.SetPositionAndRotation(worldPosition, worldRotation);
        SetRenderersEnabled(true);
        SetPhysicsEnabled(true);

        if (IsNetworkActive)
            CmdSyncInventoryState(false, worldPosition, worldRotation);
    }

    public void OnSold()
    {
        localInInventory = false;

        if (IsNetworkActive)
        {
            CmdDespawnItem();
            return;
        }

        Destroy(gameObject);
    }

    [Command(requiresAuthority = false)]
    private void CmdSyncInventoryState(bool inInventory, Vector3 dropPos, Quaternion dropRot)
    {
        syncedInInventory = inInventory;
        RpcSyncInventoryState(inInventory, dropPos, dropRot);
    }

    [ClientRpc]
    private void RpcSyncInventoryState(bool inInventory, Vector3 dropPos, Quaternion dropRot)
    {
        if (localInInventory)
            return;

        if (inInventory)
        {
            SetRemoteHidden(true);
        }
        else
        {
            transform.SetParent(null);
            transform.SetPositionAndRotation(dropPos, dropRot);
            SetRemoteHidden(false);
        }
    }

    [Command(requiresAuthority = false)]
    private void CmdDespawnItem()
    {
        if (NetworkServer.active)
            NetworkServer.Destroy(gameObject);
        else
            Destroy(gameObject);
    }

    private void OnSyncedInventoryChanged(bool oldVal, bool newVal)
    {
        if (!localInInventory)
            SetRemoteHidden(newVal);
    }

    private void SetRemoteHidden(bool hidden)
    {
        SetPhysicsEnabled(!hidden);
        SetRenderersEnabled(!hidden);
    }

    private void SetRenderersEnabled(bool enabled)
    {
        if (cachedRenderers == null || cachedRenderers.Length == 0)
            cachedRenderers = GetComponentsInChildren<Renderer>(true);

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            if (cachedRenderers[i] != null)
                cachedRenderers[i].enabled = enabled;
        }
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

    protected override void OnValidate()
    {
        base.OnValidate();
        value = Mathf.Max(1, value);
    }
}
