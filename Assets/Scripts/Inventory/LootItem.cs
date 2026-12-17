using System;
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

    [Header("Stacking")]
    public string itemTypeId = "";
    public int maxStackSize = 1;

    [SyncVar(hook = nameof(OnStackCountChanged))]
    public int stackCount = 1;

    [SyncVar(hook = nameof(OnSyncedInventoryChanged))]
    private bool syncedInInventory;

    [SyncVar(hook = nameof(OnSyncedOwnerChanged))]
    private uint syncedOwnerNetId;

    public event Action<LootItem> OnStackChanged;

    private Collider[] cachedColliders;
    private Renderer[] cachedRenderers;
    private Rigidbody cachedRigidbody;
    private bool localInInventory;
    private bool heldLocally;
    private Vector3 originalLocalScale = Vector3.one;
    private bool hasCachedOriginalScale;
    private float pickupAnimTimer;
    private const float PickupAnimDuration = 0.20f;

    protected bool IsNetworkActive => NetworkServer.active || NetworkClient.active;

    public string ItemName => itemName;
    public int Value => value;
    public LootRarity Rarity => rarity;
    public string ItemTypeId => string.IsNullOrEmpty(itemTypeId) ? itemName : itemTypeId;
    public int MaxStackSize => Mathf.Max(1, maxStackSize);
    public int StackCount => Mathf.Max(1, stackCount);
    public bool IsStackable => MaxStackSize > 1;
    public int TotalValue => value * StackCount;
    public bool IsInInventory => IsNetworkActive ? syncedInInventory : localInInventory;
    public uint OwnerNetId => syncedOwnerNetId;
    public virtual bool CanBeSold => true;

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedRigidbody = GetComponent<Rigidbody>();
        maxStackSize = Mathf.Max(1, maxStackSize);
        stackCount = Mathf.Clamp(stackCount, 1, maxStackSize);
        originalLocalScale = transform.localScale;
        hasCachedOriginalScale = true;
    }

    private void LateUpdate()
    {
        if (pickupAnimTimer <= 0f)
            return;

        pickupAnimTimer = Mathf.Max(0f, pickupAnimTimer - Time.deltaTime);
        float t = 1f - (pickupAnimTimer / PickupAnimDuration);
        float ease = 1f - (1f - t) * (1f - t) * (1f - t); // Smooth cubic ease-out

        if (heldLocally)
        {
            transform.localPosition = Vector3.Lerp(new Vector3(0.08f, -0.18f, 0.28f), Vector3.zero, ease);
            transform.localScale = Vector3.Lerp(originalLocalScale * 0.55f, originalLocalScale, ease);
        }
        else
        {
            pickupAnimTimer = 0f;
            if (hasCachedOriginalScale)
                transform.localScale = originalLocalScale;
        }
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (syncedInInventory && !heldLocally)
            SetRemoteHidden(true);

        if (syncedInInventory && syncedOwnerNetId != 0)
            NotifyOwnerInventoryToSync();
    }

    public virtual string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && !localInv.CanAcceptItem(this))
            return "Інвентар заповнений (4/4)";

        string rarityLabel = rarity == LootRarity.Rare ? "Рідкісний" : "Звичайний";
        if (StackCount > 1)
            return $"[E] Підібрати {itemName} x{StackCount} (${TotalValue}, {rarityLabel})";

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

    public void SetStackCountAuthoritative(int newCount)
    {
        int clamped = Mathf.Clamp(newCount, 1, MaxStackSize);
        if (stackCount == clamped)
            return;

        if (!IsNetworkActive || isServer)
        {
            stackCount = clamped;
            OnStackChanged?.Invoke(this);
        }
        else
        {
            CmdSetStackCount(clamped);
        }
    }

    [Command(requiresAuthority = false)]
    private void CmdSetStackCount(int newCount)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        int clamped = Mathf.Clamp(newCount, 1, MaxStackSize);
        stackCount = clamped;
        OnStackChanged?.Invoke(this);
    }

    /// <summary>
    /// Prepares initial SyncVars before NetworkServer.Spawn so clients receive the exact stackCount & hidden state in the spawn packet.
    /// </summary>
    public void PrepareSpawnInInventory(uint ownerNetId, int initialStackCount)
    {
        stackCount = Mathf.Clamp(initialStackCount, 1, MaxStackSize);
        localInInventory = true;
        syncedInInventory = true;
        syncedOwnerNetId = ownerNetId;
        SetRemoteHidden(true);
    }

    /// <summary>
    /// Server-authoritative (or offline) state update when an item enters a player inventory or DeathBackpack.
    /// </summary>
    public void SetInInventoryAuthoritative(bool inInventory, uint ownerNetId)
    {
        localInInventory = inInventory;

        if (!inInventory)
            heldLocally = false;

        if (IsNetworkActive && isServer)
        {
            syncedInInventory = inInventory;
            syncedOwnerNetId = inInventory ? ownerNetId : 0u;
            if (inInventory && !heldLocally)
                SetRemoteHidden(true);
            RpcSyncInventoryVisibility(inInventory, ownerNetId);
        }
        else if (!IsNetworkActive)
        {
            if (inInventory && !heldLocally)
                SetRemoteHidden(true);
        }
    }

    /// <summary>
    /// Attaches this item visually to the local player's hand hold point.
    /// </summary>
    public void AttachToLocalHolder(Transform holdParent, bool visibleInHand)
    {
        bool wasAlreadyHeld = heldLocally;
        localInInventory = true;
        heldLocally = true;
        SetPhysicsEnabled(false);

        if (holdParent != null)
        {
            transform.SetParent(holdParent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        if (!wasAlreadyHeld && visibleInHand)
        {
            pickupAnimTimer = PickupAnimDuration;
            transform.localPosition = new Vector3(0.08f, -0.18f, 0.28f);
            if (hasCachedOriginalScale)
                transform.localScale = originalLocalScale * 0.55f;

            if (GameAudioLibrary.Instance != null)
            {
                AudioClip clip = IsStackable
                    ? GameAudioLibrary.Instance.pickupForageClip
                    : GameAudioLibrary.Instance.pickupLootClip;
                GameAudioLibrary.Play2D(clip, 0.55f, 0.08f);
            }
        }

        SetRenderersEnabled(visibleInHand);
    }

    /// <summary>
    /// Detaches from local holder (e.g. when stored into a backpack or dropped).
    /// </summary>
    public void DetachFromLocalHolder()
    {
        heldLocally = false;
        pickupAnimTimer = 0f;
        if (hasCachedOriginalScale)
            transform.localScale = originalLocalScale;
        transform.SetParent(null);
    }

    public void OnPickedUp(Transform holdParent, bool visibleInHand)
    {
        AttachToLocalHolder(holdParent, visibleInHand);

        if (IsNetworkActive)
        {
            if (isServer)
            {
                syncedInInventory = true;
                RpcSyncInventoryState(true, Vector3.zero, Quaternion.identity);
            }
            else
            {
                CmdSyncInventoryState(true, Vector3.zero, Quaternion.identity);
            }
        }
    }

    public void SetHeldVisualActive(bool active)
    {
        if (!heldLocally && !localInInventory)
            return;

        SetRenderersEnabled(active);
    }

    public void DropToWorldAuthoritative(Vector3 worldPosition, Quaternion worldRotation)
    {
        localInInventory = false;
        heldLocally = false;
        transform.SetParent(null);
        transform.SetPositionAndRotation(worldPosition, worldRotation);
        SetRenderersEnabled(true);
        SetPhysicsEnabled(true);

        if (IsNetworkActive && isServer)
        {
            syncedInInventory = false;
            syncedOwnerNetId = 0u;
            RpcSyncInventoryState(false, worldPosition, worldRotation);
        }
    }

    public void OnDropped(Vector3 worldPosition, Quaternion worldRotation)
    {
        localInInventory = false;
        heldLocally = false;
        transform.SetParent(null);
        transform.SetPositionAndRotation(worldPosition, worldRotation);
        SetRenderersEnabled(true);
        SetPhysicsEnabled(true);

        if (IsNetworkActive)
        {
            if (isServer)
            {
                syncedInInventory = false;
                syncedOwnerNetId = 0u;
                RpcSyncInventoryState(false, worldPosition, worldRotation);
            }
            else
            {
                CmdSyncInventoryState(false, worldPosition, worldRotation);
            }
        }
    }

    public void OnSold()
    {
        localInInventory = false;
        heldLocally = false;

        if (IsNetworkActive)
        {
            if (isServer)
                NetworkServer.Destroy(gameObject);
            else
                CmdDespawnItem();
            return;
        }

        Destroy(gameObject);
    }

    public void DespawnAuthoritative()
    {
        localInInventory = false;
        heldLocally = false;

        if (IsNetworkActive)
        {
            if (isServer)
                NetworkServer.Destroy(gameObject);
            else
                CmdDespawnItem();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    [Command(requiresAuthority = false)]
    private void CmdSyncInventoryState(bool inInventory, Vector3 dropPos, Quaternion dropRot)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        syncedInInventory = inInventory;
        if (!inInventory)
            syncedOwnerNetId = 0u;
        RpcSyncInventoryState(inInventory, dropPos, dropRot);
    }

    [ClientRpc]
    private void RpcSyncInventoryVisibility(bool inInventory, uint ownerNetId)
    {
        if (heldLocally)
        {
            if (!inInventory)
                heldLocally = false;
            return;
        }

        if (inInventory)
        {
            SetRemoteHidden(true);
            if (ownerNetId != 0)
                NotifyOwnerInventoryToSync();
        }
        else
        {
            SetRemoteHidden(false);
        }
    }

    [ClientRpc]
    private void RpcSyncInventoryState(bool inInventory, Vector3 dropPos, Quaternion dropRot)
    {
        if (inInventory)
        {
            if (!heldLocally)
                SetRemoteHidden(true);
        }
        else
        {
            localInInventory = false;
            heldLocally = false;
            transform.SetParent(null);
            transform.SetPositionAndRotation(dropPos, dropRot);
            SetRemoteHidden(false);
        }
    }

    [Command(requiresAuthority = false)]
    private void CmdDespawnItem()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        if (NetworkServer.active)
            NetworkServer.Destroy(gameObject);
        else
            Destroy(gameObject);
    }

    private void OnStackCountChanged(int oldVal, int newVal)
    {
        OnStackChanged?.Invoke(this);
    }

    private void OnSyncedInventoryChanged(bool oldVal, bool newVal)
    {
        if (!newVal)
            heldLocally = false;

        if (!heldLocally)
            SetRemoteHidden(newVal);
    }

    private void OnSyncedOwnerChanged(uint oldVal, uint newVal)
    {
        if (newVal != 0 && syncedInInventory)
            NotifyOwnerInventoryToSync();
    }

    private void NotifyOwnerInventoryToSync()
    {
        if (syncedOwnerNetId == 0)
            return;

        if (NetworkClient.spawned.TryGetValue(syncedOwnerNetId, out NetworkIdentity ownerIdentity) && ownerIdentity != null)
        {
            PlayerInventory inv = ownerIdentity.GetComponent<PlayerInventory>();
            if (inv != null)
                inv.RefreshSlotsFromNetwork();
        }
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
        maxStackSize = Mathf.Max(1, maxStackSize);
        stackCount = Mathf.Clamp(stackCount, 1, maxStackSize);
    }
}
