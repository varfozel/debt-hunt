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
    [SerializeField] private string itemName = "Scrap metal";
    [SerializeField] private int value = 50;
    [SerializeField] private LootRarity rarity = LootRarity.Common;

    [Header("Stacking")]
    public string itemTypeId = "";
    public int maxStackSize = 1;

    [SyncVar(hook = nameof(OnStackCountChanged))]
    public int stackCount = 1;

    [SyncVar(hook = nameof(OnSyncedInventoryChanged))]
    private bool syncedInInventory;

    // Low bits hold work, polish and cracks. High bits carry the original fault until repaired.
    [SyncVar(hook = nameof(ConditionChanged))]
    internal int mended;

    internal void ConditionChanged(int before, int after)
    {
        if (DebtHunt.World.CampaignState.Active && Prefab is "Loot_Television" or "Loot_Pump" or "Loot_Radio")
            DebtHunt.World.CampaignScenery.ShowCondition(transform.Find("Visual"), Prefab, after);
    }

    // Everything that exists on this machine, lying about or in somebody's pocket.
    internal static readonly System.Collections.Generic.List<LootItem> All = new();

    // Ownership is private. The owner's SyncList resolves late spawns in PlayerInventory.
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
    // The name of its prefab. Asking an object for its name makes a new string every time, so it is asked once.
    private string prefab;
    internal string Prefab => prefab ??= name.Replace("(Clone)", "");
    // Fits no pocket, both arms carry it.
    internal bool Heavy => DebtHunt.World.CampaignRules.Heavy(Prefab);
    // What fits a pocket lies on this layer. Hands and eyes find it there, but nobody stumbles over it.
    internal const int Underfoot = 29;
    internal static void LayUnderfoot(GameObject thing, Collider[] parts)
    {
        thing.layer = Underfoot;
        foreach (Collider part in parts) part.gameObject.layer = Underfoot;
        for (int other = 0; other < 32; other++) Physics.IgnoreLayerCollision(Underfoot, other);
    }
    // One of them. The prices stand in CampaignRules.Goods, the number in the prefab counts no more.
    public int Value => DebtHunt.World.CampaignRules.Worth(Prefab, mended);
    public LootRarity Rarity => rarity;
    public string ItemTypeId => string.IsNullOrEmpty(itemTypeId) ? itemName : itemTypeId;
    public int MaxStackSize => Mathf.Max(1, maxStackSize);
    public int StackCount => Mathf.Max(1, stackCount);
    public bool IsStackable => MaxStackSize > 1;
    public int TotalValue => Value * StackCount;
    public bool IsInInventory => IsNetworkActive ? syncedInInventory : localInInventory;
    public uint OwnerNetId => syncedOwnerNetId;
    public virtual bool CanBeSold => Value > 0;

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedRigidbody = GetComponent<Rigidbody>();
        if (!Heavy) LayUnderfoot(gameObject, cachedColliders);
        maxStackSize = Mathf.Max(1, maxStackSize);
        stackCount = Mathf.Clamp(stackCount, 1, maxStackSize);
        originalLocalScale = transform.localScale;
        hasCachedOriginalScale = true;
    }

    private void OnEnable() => All.Add(this);

    private void OnDisable() => All.Remove(this);

    private void LateUpdate()
    {
        if (way != null)
            Glide(Time.deltaTime);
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

    // --- on its way to the ground ---

    // Where a thing comes to rest is settled at once and by the server. What falls or flies there is only the picture of it.
    private Transform picture;
    private Vector3 pictureAt;
    private Quaternion pictureTurn;
    private Vector3[] way;
    private float wayStep, wayTime, wayKnock, wayLoud;

    /// <summary>
    /// Shows the way to the place where the thing already lies. It knocks on the ground after so many seconds.
    /// </summary>
    internal void Toss(Vector3[] points, float step, float knock, float loudness)
    {
        if (IsNetworkActive && isServer)
            RpcToss(points, step, knock, loudness);
        Fly(points, step, knock, loudness);
    }

    [ClientRpc]
    private void RpcToss(Vector3[] points, float step, float knock, float loudness)
    {
        if (!isServer)
            Fly(points, step, knock, loudness);
    }

    private void Fly(Vector3[] points, float step, float knock, float loudness)
    {
        Land();
        if (points == null || points.Length < 2 || !(step > 0f))
            return;
        if (picture == null)
        {
            picture = transform.Find("Visual");
            if (picture == null)
                return;
            pictureAt = picture.localPosition;
            pictureTurn = picture.localRotation;
        }
        way = points;
        wayStep = step;
        wayTime = 0f;
        wayKnock = knock;
        wayLoud = loudness;
        Glide(0f);
    }

    private void Glide(float dt)
    {
        float before = wayTime;
        wayTime += dt;
        if (before < wayKnock && wayTime >= wayKnock)
            DebtHunt.World.CampaignSound.Thud(name, transform.position, wayLoud);

        float at = wayTime / wayStep;
        int i = (int)at;
        // On a guest the flight is told before the news that nobody holds the thing any more. His own copy knows it already.
        if (i >= way.Length - 1 || heldLocally || localInInventory)
        {
            Land();
            return;
        }

        // It turns over on the way and lies as it should when it arrives.
        Vector3 along = way[way.Length - 1] - way[0];
        Vector3 axis = Vector3.Cross(Vector3.up, new Vector3(along.x, 0f, along.z));
        float left = (way.Length - 1 - at) * wayStep;
        Quaternion tumble = axis.sqrMagnitude > 0.01f
            ? Quaternion.AngleAxis(-left * (wayLoud > 0f ? 420f : 110f), axis.normalized)
            : Quaternion.identity;
        picture.SetPositionAndRotation(
            Vector3.Lerp(way[i], way[i + 1], at - i) + transform.TransformPoint(pictureAt) - transform.position,
            tumble * (transform.rotation * pictureTurn));
    }

    private void Land()
    {
        if (way == null)
            return;
        way = null;
        picture.localPosition = pictureAt;
        picture.localRotation = pictureTurn;
    }

    /// <summary>
    /// Out of the hand and down, with a small hop at the end.
    /// </summary>
    internal void Fall(Vector3 hand)
    {
        const float g = 18f;
        const int fall = 9, hop = 3;
        Vector3 to = transform.position;
        float time = Mathf.Sqrt(2f * Mathf.Max(0.3f, hand.y - to.y) / g) + 0.05f;
        float up = (to.y - hand.y + 0.5f * g * time * time) / time;
        float step = time / fall;
        Vector3[] points = new Vector3[fall + hop + 1];
        for (int i = 0; i <= fall; i++)
        {
            float t = i * step;
            points[i] = Vector3.Lerp(hand, to, i / (float)fall);
            points[i].y = hand.y + up * t - 0.5f * g * t * t;
        }
        for (int i = 1; i <= hop; i++)
        {
            float t = i * step;
            points[fall + i] = to + Vector3.up * Mathf.Max(0f, 0.5f * g * t * (hop * step - t));
        }
        Toss(points, step, time, 0f);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();

        if (syncedInInventory && !heldLocally)
            SetRemoteHidden(true);

    }

    public virtual string GetInteractionPrompt()
    {
        var campaign = DebtHunt.World.CampaignState.Active;
        bool inspectable = campaign && DebtHunt.World.CampaignState.Inspectable(Prefab);
        if (inspectable && Input.GetMouseButton(1)) return campaign.Inspect(this);
        string hint = inspectable ? "\n[RMB] Hold to inspect" : "";
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && !localInv.CanAcceptItem(this))
            return (localInv.Carried != null ? "Your arms are full. G puts it down" : Heavy ? "Let go of the cart first" : "Your pockets are full") + hint;
        if (DebtHunt.World.CampaignState.Active != null && DebtHunt.World.CampaignState.Active.DescribeHeavy(this) is string told)
            return told + hint;

        string count = StackCount > 1 ? $" x{StackCount}" : "";
        string rare = rarity == LootRarity.Rare ? ", rare" : "";
        return $"[E] Pick up: {itemName.ToLowerInvariant()}{count}, ${TotalValue}{rare}" + hint;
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
            RpcSyncInventoryVisibility(inInventory);
        }
        else if (!IsNetworkActive)
        {
            if (inInventory && !heldLocally)
                SetRemoteHidden(true);
        }
    }

    // Where it stood before somebody took it: the arms fetch it from there.
    private Vector3 liftedAt;
    private Quaternion liftedTurn = Quaternion.identity;
    internal void Lifted(out Vector3 at, out Quaternion turn) =>
        (at, turn) = heldLocally ? (liftedAt, liftedTurn) : (transform.position, transform.rotation);

    /// <summary>
    /// Attaches this item visually to the local player's hand hold point.
    /// </summary>
    public void AttachToLocalHolder(Transform holdParent, bool visibleInHand)
    {
        bool wasAlreadyHeld = heldLocally;
        if (!wasAlreadyHeld)
            (liftedAt, liftedTurn) = (transform.position, transform.rotation);
        Land();
        localInInventory = true;
        heldLocally = true;
        SetPhysicsEnabled(false);

        if (holdParent != null)
        {
            transform.SetParent(holdParent, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        if (!wasAlreadyHeld && Heavy)
            DebtHunt.World.CampaignSound.At("carry_lift", transform.position, 0.9f, 16f);
        if (!wasAlreadyHeld && visibleInHand)
        {
            pickupAnimTimer = PickupAnimDuration;
            transform.localPosition = new Vector3(0.08f, -0.18f, 0.28f);
            if (hasCachedOriginalScale)
                transform.localScale = originalLocalScale * 0.55f;

            if (GameAudioLibrary.Instance != null && !Heavy)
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

    internal event Action Sold;

    public void OnSold()
    {
        if (!IsNetworkActive || isServer) Sold?.Invoke();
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
    private void RpcSyncInventoryVisibility(bool inInventory)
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
        if (newVal)
            Land(); // Picked up before it had come to rest.
        else
            heldLocally = false;

        if (!heldLocally)
            SetRemoteHidden(newVal);
    }

    private void SetRemoteHidden(bool hidden)
    {
        // A burning flare has put its colliders away for good. A message that comes later must not bring them back.
        if (this is FlareItem { Burning: true }) return;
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
