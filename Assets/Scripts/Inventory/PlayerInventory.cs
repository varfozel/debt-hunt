using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class PlayerInventory : NetworkBehaviour
{
    // Everybody has four pockets. The hiking backpack, bought by each player for himself, opens four more.
    public const int BaseSlots = 4;
    public const int SlotCount = BaseSlots + 4;
    // One more place behind the pockets: a heavy thing in both arms. While it is there it is what he holds, and no pocket can be reached.
    internal const int Arms = SlotCount;

    public static PlayerInventory LocalInventory { get; private set; }

    [Header("Hold Point")]
    [SerializeField] private Transform itemHoldPoint;
    [SerializeField] private Vector3 autoHoldPointOffset = new Vector3(-0.36f, -0.30f, 0.72f);

    [Header("Controls")]
    [SerializeField] private KeyCode dropKey = KeyCode.G;
    [SerializeField] private float dropForwardDistance = 1.25f;

    public event Action OnInventoryChanged;
    public event Action<int> OnSelectedSlotChanged;

    // Server-authoritative synchronized slot netIds (the pockets and then the arms, 0 == empty)
    private readonly SyncList<uint> syncedSlotNetIds = new SyncList<uint>();

    // Not a thing in a pocket: it cannot be dropped, sold or lost.
    [SyncVar] private bool backpack;
    internal bool HasBackpack => backpack;
    /// <summary>How many pockets he can use now.</summary>
    public int Room => backpack ? SlotCount : BaseSlots;

    /// <summary>Server or solo.</summary>
    internal void ServerGiveBackpack()
    {
        if (backpack || (IsNetworkActive && !isServer))
            return;
        backpack = true;
        OnInventoryChanged?.Invoke();
    }

    private readonly LootItem[] slots = new LootItem[SlotCount + 1];
    private int selectedSlotIndex = 0;
    private FuelCarrier fuelCarrier;
    private bool inputEnabled = true;
    private bool hasPendingUnresolvedSlot;
    private float nextUse;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public int SelectedSlotIndex => slots[Arms] != null ? Arms : selectedSlotIndex;
    public LootItem SelectedItem => Stowed && slots[Arms] == null ? null : slots[SelectedSlotIndex];
    // After a heavy thing his hands stay empty until he chooses something. What the pocket holds is still there.
    internal bool Stowed { get; private set; }
    internal LootItem Carried => slots[Arms];
    // The pocket his hand returns to when the arms are free again.
    internal int Pocket => selectedSlotIndex;

    public int OccupiedSlotCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null)
                    count++;
            }

            return count;
        }
    }

    /// <summary>
    /// Total number of sellable item units across all slots (counting stackCount).
    /// </summary>
    public int SellableLootCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null && slots[i].CanBeSold)
                    count += slots[i].StackCount;
            }

            return count;
        }
    }

    public bool IsFull => OccupiedSlotCount >= Room;
    public bool HasAnyLoot => OccupiedSlotCount > 0;
    public bool HasSellableLoot => SellableLootCount > 0;

    /// <summary>
    /// Total sell value of all sellable items (sum of item.Value * item.StackCount).
    /// </summary>
    public int TotalLootValue
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null && slots[i].CanBeSold)
                    sum += slots[i].TotalValue;
            }

            return sum;
        }
    }

    private void Awake()
    {
        // Only the server and this player's client need the slot list.
        syncMode = SyncMode.Owner;
        fuelCarrier = GetComponent<FuelCarrier>();
    }

    private void OnEnable()
    {
        if (!IsNetworkActive && LocalInventory == null)
            LocalInventory = this;
    }

    private void OnDisable()
    {
        UnsubscribeAllSlotItems();
        laden = false;
        if (LocalInventory == this)
            LocalInventory = null;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        EnsureSyncListInitializedServer();
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        syncedSlotNetIds.Callback += OnSyncedSlotsChanged;
        RefreshSlotsFromNetwork();
    }

    public override void OnStopClient()
    {
        syncedSlotNetIds.Callback -= OnSyncedSlotsChanged;
        base.OnStopClient();
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        LocalInventory = this;
        RefreshSlotsFromNetwork();
    }

    public override void OnStopLocalPlayer()
    {
        if (LocalInventory == this)
            LocalInventory = null;
        base.OnStopLocalPlayer();
    }

    private void Update()
    {
        if (IsNetworkActive && hasPendingUnresolvedSlot)
            RefreshSlotsFromNetwork();

        // At the workbench both hands are busy.
        if (!HasLocalControl || !inputEnabled || DebtHunt.World.CampaignToil.Bench)
            return;

        FreeTorch();
        HandleSlotSelectionInput();
        HandleUseItemInput();
        HandleDropInput();
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
    }

    // Nobody holds a lamp under a generator. It comes on again by itself when the arms are free.
    private bool relight, laden;
    private void FreeTorch()
    {
        bool now = slots[Arms] != null;
        if (now == laden)
            return;
        laden = now;
        if (!TryGetComponent(out PlayerFlashlight torch))
            return;
        if (now)
            relight = torch.IsOn;
        if (relight)
            torch.SetOn(!now, false);
    }

    public LootItem GetSlot(int index)
    {
        if (index < 0 || index >= slots.Length)
            return null;

        return slots[index];
    }

    /// <summary>
    /// Returns true if the inventory can accept at least 1 unit of the given item (via stacking or a free slot).
    /// </summary>
    public bool CanAcceptItem(LootItem item)
    {
        if (item == null || slots[Arms] != null)
            return false;
        if (item.Heavy)
            return !InShafts;

        if (item.IsStackable)
        {
            string typeId = item.ItemTypeId;
            for (int i = 0; i < SlotCount; i++)
            {
                LootItem existing = slots[i];
                if (existing != null && existing.IsStackable && existing.ItemTypeId == typeId && existing.StackCount < existing.MaxStackSize)
                    return true;
            }
        }

        return !IsFull;
    }

    private bool InShafts => DebtHunt.World.CampaignState.Active != null && DebtHunt.World.CampaignState.Active.CartPuller == transform;

    public void ClearSelectedSlot()
    {
        if (IsNetworkActive && !isServer)
        {
            int idx = SelectedSlotIndex;
            SetLocalSlotReference(idx, null);
            CmdClearSlot(idx);
            OnInventoryChanged?.Invoke();
            return;
        }

        ServerClearSlot(SelectedSlotIndex);
    }

    [Command(requiresAuthority = false)]
    private void CmdClearSlot(int slotIndex)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ServerClearSlot(slotIndex);
    }

    private void ServerClearSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= slots.Length)
            return;

        SetLocalSlotReference(slotIndex, null);
        WriteSyncedSlotNetId(slotIndex, 0u);
        OnInventoryChanged?.Invoke();
    }

    public bool TryAddItem(LootItem item)
    {
        return TryAddItem(item, out _);
    }

    public bool TryAddItem(LootItem item, out bool fullyConsumed)
    {
        fullyConsumed = false;
        if (item == null)
            return false;

        if (!CanAcceptItem(item))
        {
            Debug.Log($"[PlayerInventory] Інвентар заповнений ({Room}/{Room} слотів)!", this);
            return false;
        }

        if (IsNetworkActive && !isServer)
        {
            CmdTryPickupItem(item.netId, selectedSlotIndex);
            fullyConsumed = true;
            return true;
        }

        return ServerTryAddItem(item, selectedSlotIndex, out fullyConsumed);
    }

    [Command]
    private void CmdTryPickupItem(uint itemNetId, int preferredSlot)
    {
        if (itemNetId == 0)
            return;

        if (!NetworkServer.spawned.TryGetValue(itemNetId, out NetworkIdentity identity) || identity == null)
            return;

        LootItem item = identity.GetComponent<LootItem>();
        if (item == null || item.IsInInventory || Vector3.Distance(transform.position,item.transform.position)>4f ||
            (item is FlareItem flare && flare.Burning) || GetComponent<PlayerHealth>().IsDead || !CanAcceptItem(item))
            return;

        ServerTryAddItem(item, preferredSlot, out _);
    }

    public bool ServerTryAddItem(LootItem item, int preferredSlot, out bool fullyConsumed)
    {
        fullyConsumed = false;
        if (item == null || (item.IsInInventory && item.OwnerNetId != 0))
            return false;

        EnsureSyncListInitializedServer();

        bool addedAny = false;

        // 1. If stackable, merge into existing matching stacks first (up to maxStackSize)
        if (item.IsStackable)
        {
            string typeId = item.ItemTypeId;
            for (int i = 0; i < SlotCount; i++)
            {
                LootItem existing = slots[i];
                if (existing == null || !existing.IsStackable || existing.ItemTypeId != typeId)
                    continue;

                int freeSpace = existing.MaxStackSize - existing.StackCount;
                if (freeSpace <= 0)
                    continue;

                int toMove = Mathf.Min(freeSpace, item.StackCount);
                existing.SetStackCountAuthoritative(existing.StackCount + toMove);
                addedAny = true;

                int remaining = item.StackCount - toMove;
                if (remaining <= 0)
                {
                    item.DespawnAuthoritative();
                    fullyConsumed = true;
                    Debug.Log($"[PlayerInventory] Додано {toMove} шт. '{existing.ItemName}' у стак слоту {i + 1} (тепер x{existing.StackCount}/{existing.MaxStackSize}).", this);
                    OnInventoryChanged?.Invoke();
                    return true;
                }

                item.SetStackCountAuthoritative(remaining);
            }
        }

        // 2. Place remaining item/stack into an empty slot
        int emptySlot = item.Heavy ? slots[Arms] == null ? Arms : -1 : FindEmptySlotForPickup(preferredSlot);
        if (emptySlot >= 0)
        {
            if (item.transform.parent && item.transform.parent.GetComponent<DeathBackpack>())
                item.transform.SetParent(null,true);
            SetLocalSlotReference(emptySlot, item);
            WriteSyncedSlotNetId(emptySlot, item.netId);
            item.SetInInventoryAuthoritative(true, netId);

            if (HasLocalControl)
                item.AttachToLocalHolder(EnsureHoldPoint(), ReferenceEquals(item, SelectedItem));

            fullyConsumed = true;
            addedAny = true;
            Debug.Log($"[PlayerInventory] Підібрано '{item.ItemName}' x{item.StackCount} у слот {emptySlot + 1}.", this);
            OnInventoryChanged?.Invoke();
            return true;
        }

        if (addedAny)
        {
            Debug.Log($"[PlayerInventory] Частково додано '{item.ItemName}', залишок x{item.StackCount} лишився на землі (інвентар повний).", this);
            OnInventoryChanged?.Invoke();
        }
        else
        {
            Debug.Log($"[PlayerInventory] Інвентар заповнений ({Room}/{Room} слотів)!", this);
        }

        return addedAny;
    }

    /// <summary>
    /// Server-authoritative (or offline) resource grant used by BerryBush harvest:
    /// merges into existing stacks first, fills empty slots next, and drops overflow on the ground.
    /// </summary>
    public void ServerAddResourceByPrefab(
        LootItem resourcePrefab,
        int amount,
        Vector3 overflowDropPos,
        out int addedToInventory,
        out int droppedOnGround)
    {
        addedToInventory = 0;
        droppedOnGround = 0;

        if (resourcePrefab == null || amount <= 0)
            return;

        if (IsNetworkActive && !isServer)
            return;

        EnsureSyncListInitializedServer();

        int remaining = amount;
        string typeId = resourcePrefab.ItemTypeId;
        int maxStack = resourcePrefab.MaxStackSize;

        // 1. Fill existing matching stacks
        if (maxStack > 1)
        {
            for (int i = 0; i < SlotCount && remaining > 0; i++)
            {
                LootItem existing = slots[i];
                if (existing == null || !existing.IsStackable || existing.ItemTypeId != typeId)
                    continue;

                int freeSpace = existing.MaxStackSize - existing.StackCount;
                if (freeSpace <= 0)
                    continue;

                int toAdd = Mathf.Min(freeSpace, remaining);
                existing.SetStackCountAuthoritative(existing.StackCount + toAdd);
                remaining -= toAdd;
                addedToInventory += toAdd;
            }
        }

        // 2. Spawn new stack(s) into free slots
        while (remaining > 0)
        {
            int emptySlot = FindEmptySlotForPickup(selectedSlotIndex);
            if (emptySlot < 0)
                break;

            int stackForSlot = Mathf.Min(remaining, maxStack);
            LootItem instance = Instantiate(resourcePrefab, transform.position, Quaternion.identity);
            instance.name = $"{resourcePrefab.name}_Harvested";
            instance.PrepareSpawnInInventory(netId, stackForSlot);

            if (IsNetworkActive && isServer && instance.GetComponent<NetworkIdentity>() != null)
                NetworkServer.Spawn(instance.gameObject);

            SetLocalSlotReference(emptySlot, instance);
            WriteSyncedSlotNetId(emptySlot, instance.netId);
            instance.SetInInventoryAuthoritative(true, netId);

            if (HasLocalControl)
                instance.AttachToLocalHolder(EnsureHoldPoint(), ReferenceEquals(instance, SelectedItem));

            remaining -= stackForSlot;
            addedToInventory += stackForSlot;
        }

        // 3. Any overflow spawns on the ground next to the source
        if (remaining > 0)
        {
            LootItem overflow = Instantiate(resourcePrefab, overflowDropPos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            overflow.name = $"{resourcePrefab.name}_Overflow";
            overflow.stackCount = remaining;

            if (IsNetworkActive && isServer && overflow.GetComponent<NetworkIdentity>() != null)
                NetworkServer.Spawn(overflow.gameObject);

            droppedOnGround = remaining;
        }

        if (addedToInventory > 0)
            OnInventoryChanged?.Invoke();
    }

    public void SelectSlot(int index)
    {
        if (index < 0 || index >= Room || slots[Arms] != null)
            return;

        if (selectedSlotIndex == index && !Stowed)
            return;

        selectedSlotIndex = index;
        Stowed = false;
        if (isLocalPlayer && !isServer && IsNetworkActive) CmdSelectSlot((byte)index);
        RefreshHeldVisuals();
        OnSelectedSlotChanged?.Invoke(selectedSlotIndex);
    }

    /// <summary>What he holds goes back into the pocket.</summary>
    internal void Stow()
    {
        if (Stowed || slots[Arms] != null)
            return;
        Stowed = true;
        if (isLocalPlayer && !isServer && IsNetworkActive) CmdStow();
        RefreshHeldVisuals();
        OnSelectedSlotChanged?.Invoke(selectedSlotIndex);
    }

    [Command]
    private void CmdStow() => Stow();

    // The key of the thing he holds puts it away.
    private void Press(int index)
    {
        if (index == selectedSlotIndex && SelectedItem != null) Stow();
        else SelectSlot(index);
    }

    [Command]
    private void CmdSelectSlot(byte index)
    {
        if (index < SlotCount) SelectSlot(index);
    }

    public bool DropSelectedItem(bool dropWholeStack = true)
    {
        if (slots[Arms] != null)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            // The place he sees marked is the place he means.
            int place = DebtHunt.World.CampaignScenery.Shown;
            if (IsNetworkActive && !isServer) CmdPutDown(ahead, (sbyte)place);
            else PutDown(ahead, place);
            return true;
        }

        LootItem item = SelectedItem;
        if (item == null)
            return false;

        Vector3 dropPos = CalculateDropPosition(item);
        Quaternion dropRot = DebtHunt.World.CampaignState.Slope(dropPos) * Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        if (IsNetworkActive && !isServer)
        {
            CmdDropSlot(selectedSlotIndex, dropWholeStack, dropPos, dropRot);
            return true;
        }

        return ServerDropSlot(selectedSlotIndex, dropWholeStack, dropPos, dropRot);
    }

    [Command]
    private void CmdDropSlot(int slotIndex, bool dropWholeStack, Vector3 dropPos, Quaternion dropRot)
    {
        if (!(Vector3.Distance(transform.position,dropPos)<4)) return;
        ServerDropSlot(slotIndex, dropWholeStack, dropPos, dropRot);
    }

    [Command]
    private void CmdPutDown(Vector3 ahead, sbyte place)
    {
        if (ahead.sqrMagnitude > 0.9f && ahead.sqrMagnitude < 1.1f && !GetComponent<PlayerHealth>().IsDead) PutDown(ahead, place);
    }

    // Server or solo. Before his feet, or beside him, or nowhere: then he keeps it.
    private void PutDown(Vector3 ahead, int place)
    {
        LootItem item = slots[Arms];
        if (item == null)
            return;
        DebtHunt.World.CampaignState state = DebtHunt.World.CampaignState.Active;
        Vector3 at;
        Quaternion turn;
        if (state != null ? state.SetDown(transform, ahead, place, item, out at, out turn) : DebtHunt.World.CampaignState.Room(transform, ahead, item, out at, out turn))
            LetFall(at, turn);
        else if (state != null)
            state.NoRoom(gameObject);
    }

    /// <summary>Server or solo: he dies or leaves. The heavy thing stays here, whether there is room for it or not.</summary>
    internal void ServerLetFall()
    {
        LootItem item = slots[Arms];
        if (item == null || (IsNetworkActive && !isServer))
            return;
        DebtHunt.World.CampaignState.Room(transform, transform.forward, item, out Vector3 at, out Quaternion turn);
        LetFall(at, turn);
    }

    private void LetFall(Vector3 at, Quaternion turn)
    {
        LootItem item = slots[Arms];
        SetLocalSlotReference(Arms, null);
        WriteSyncedSlotNetId(Arms, 0u);
        item.DropToWorldAuthoritative(at, turn);
        item.Fall(Hand);
        OnInventoryChanged?.Invoke();
    }

    private bool ServerDropSlot(int slotIndex, bool dropWholeStack, Vector3 dropPos, Quaternion dropRot)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
            return false;

        LootItem item = slots[slotIndex];
        if (item == null)
            return false;

        // Drop the entire slot object if Shift+G or only 1 unit left
        if (dropWholeStack || item.StackCount <= 1)
        {
            SetLocalSlotReference(slotIndex, null);
            WriteSyncedSlotNetId(slotIndex, 0u);
            item.DropToWorldAuthoritative(dropPos, dropRot);
            item.Fall(Hand);

            Debug.Log($"[PlayerInventory] Викинуто '{item.ItemName}' x{item.StackCount} зі слоту {slotIndex + 1}.", this);
            OnInventoryChanged?.Invoke();
            return true;
        }

        // Split 1 unit from stack and spawn it on the ground
        item.SetStackCountAuthoritative(item.StackCount - 1);

        LootItem singleDrop = SpawnSingleUnitForDrop(item, dropPos, dropRot);
        if (singleDrop != null)
        {
            singleDrop.Fall(Hand);
            Debug.Log($"[PlayerInventory] Викинуто 1 шт. '{item.ItemName}' (залишилось x{item.StackCount} у слоті {slotIndex + 1}).", this);
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    // Where the hand is, as far as everybody else can tell.
    internal Vector3 Hand
    {
        get
        {
            PlayerController body = GetComponent<PlayerController>();
            return transform.position + Vector3.up * (body != null && body.IsCrouching ? 0.7f : 1.2f) + transform.forward * 0.42f + transform.right * 0.2f;
        }
    }

    public List<LootItem> ExtractAllItems()
    {
        // No backpack holds it. It stays where he fell.
        ServerLetFall();
        List<LootItem> extracted = new List<LootItem>();

        for (int i = 0; i < SlotCount; i++)
        {
            LootItem item = slots[i];
            if (item == null)
                continue;

            item.DetachFromLocalHolder();
            extracted.Add(item);
            SetLocalSlotReference(i, null);
            WriteSyncedSlotNetId(i, 0u);
        }

        if (extracted.Count > 0)
            OnInventoryChanged?.Invoke();

        return extracted;
    }

    public int SellAllLoot(out int soldCount)
    {
        int totalEarned = 0;
        soldCount = 0;

        for (int i = 0; i < SlotCount; i++)
        {
            LootItem item = slots[i];
            if (item == null || !item.CanBeSold)
                continue;

            totalEarned += item.TotalValue;
            soldCount += item.StackCount;
        }

        if (soldCount <= 0)
            return 0;

        if (IsNetworkActive && !isServer)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null && slots[i].CanBeSold)
                    SetLocalSlotReference(i, null);
            }

            CmdSellAllLoot();
            OnInventoryChanged?.Invoke();
            return totalEarned;
        }

        ServerSellAllLoot();
        return totalEarned;
    }

    [Command(requiresAuthority = false)]
    private void CmdSellAllLoot()
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ServerSellAllLoot();
    }

    private void ServerSellAllLoot()
    {
        bool changed = false;

        for (int i = 0; i < SlotCount; i++)
        {
            LootItem item = slots[i];
            if (item == null || !item.CanBeSold)
                continue;

            SetLocalSlotReference(i, null);
            WriteSyncedSlotNetId(i, 0u);
            item.OnSold();
            changed = true;
        }

        if (changed)
            OnInventoryChanged?.Invoke();
    }

    public int SellSelectedItem(out string soldItemName)
    {
        return SellSelectedItem(out soldItemName, out _);
    }

    public int SellSelectedItem(out string soldItemName, out int soldCount)
    {
        LootItem item = slots[selectedSlotIndex];
        if (item == null || !item.CanBeSold)
        {
            soldItemName = null;
            soldCount = 0;
            return 0;
        }

        int earned = item.TotalValue;
        soldItemName = item.ItemName;
        soldCount = item.StackCount;

        if (IsNetworkActive && !isServer)
        {
            int idx = selectedSlotIndex;
            SetLocalSlotReference(idx, null);
            CmdSellSlot(idx);
            OnInventoryChanged?.Invoke();
            return earned;
        }

        ServerSellSlot(selectedSlotIndex);
        return earned;
    }

    [Command(requiresAuthority = false)]
    private void CmdSellSlot(int slotIndex)
    {
        if (NetworkManager.singleton is DebtHunt.Art.PrototypeNetworkManager) return;
        ServerSellSlot(slotIndex);
    }

    private void ServerSellSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
            return;

        LootItem item = slots[slotIndex];
        if (item == null || !item.CanBeSold)
            return;

        SetLocalSlotReference(slotIndex, null);
        WriteSyncedSlotNetId(slotIndex, 0u);
        item.OnSold();
        OnInventoryChanged?.Invoke();
    }

    public void RefreshSlotsFromNetwork()
    {
        if (!IsNetworkActive)
            return;

        hasPendingUnresolvedSlot = false;
        bool changed = false;

        int count = Mathf.Min(slots.Length, syncedSlotNetIds.Count);
        for (int i = 0; i < slots.Length; i++)
        {
            uint targetNetId = i < count ? syncedSlotNetIds[i] : 0u;
            LootItem resolved = null;

            if (targetNetId != 0)
            {
                if (NetworkClient.spawned.TryGetValue(targetNetId, out NetworkIdentity id) && id != null)
                {
                    resolved = id.GetComponent<LootItem>();
                }
                else if (isServer && NetworkServer.spawned.TryGetValue(targetNetId, out NetworkIdentity srvId) && srvId != null)
                {
                    resolved = srvId.GetComponent<LootItem>();
                }
                else
                {
                    hasPendingUnresolvedSlot = true;
                }
            }

            if (!ReferenceEquals(slots[i], resolved))
            {
                // A death backpack keeps the item spawned but removes it from the owner's hand.
                var previous = slots[i];
                if (isLocalPlayer && !isServer && previous && previous.IsInInventory &&
                    itemHoldPoint && previous.transform.parent == itemHoldPoint)
                {
                    previous.SetHeldVisualActive(false);
                    previous.DetachFromLocalHolder();
                }
                SetLocalSlotReference(i, resolved);
                changed = true;
            }

            if (resolved != null && HasLocalControl)
                resolved.AttachToLocalHolder(EnsureHoldPoint(), ReferenceEquals(resolved, SelectedItem));
        }

        if (changed)
            OnInventoryChanged?.Invoke();
    }

    private void OnSyncedSlotsChanged(SyncList<uint>.Operation op, int itemIndex, uint oldItem, uint newItem)
    {
        // A client gets the changes of one moment one by one. He looks at his hand in Update, once all of them are in.
        if (isServer) RefreshSlotsFromNetwork();
        else hasPendingUnresolvedSlot = true;
    }

    private void EnsureSyncListInitializedServer()
    {
        if (!IsNetworkActive || !isServer)
            return;

        while (syncedSlotNetIds.Count < slots.Length)
            syncedSlotNetIds.Add(0u);
    }

    private void WriteSyncedSlotNetId(int slotIndex, uint itemNetId)
    {
        if (!IsNetworkActive || !isServer || slotIndex < 0 || slotIndex >= slots.Length)
            return;

        EnsureSyncListInitializedServer();
        syncedSlotNetIds[slotIndex] = itemNetId;
    }

    private void SetLocalSlotReference(int index, LootItem newItem)
    {
        if (index < 0 || index >= slots.Length)
            return;

        LootItem prev = slots[index];
        // On a guest the thing may be destroyed before he looks: then it equals null, and his arms would stay full for ever.
        if (ReferenceEquals(prev, newItem))
            return;

        if (prev != null)
            prev.OnStackChanged -= HandleSlotItemStackChanged;

        slots[index] = newItem;

        if (newItem != null)
            newItem.OnStackChanged += HandleSlotItemStackChanged;

        if (index != Arms)
        {
            // What he picks up with this hand is in it.
            if (index == selectedSlotIndex && prev == null && slots[Arms] == null) Stowed = false;
            return;
        }
        if (newItem == null) Stowed = true;
        // What the hand held goes away, or comes out again.
        RefreshHeldVisuals();
        if (TryGetComponent(out PlayerController legs))
            legs.SetCarrying(newItem != null);
    }

    private void UnsubscribeAllSlotItems()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] != null)
                slots[i].OnStackChanged -= HandleSlotItemStackChanged;
        }
    }

    private void HandleSlotItemStackChanged(LootItem item)
    {
        OnInventoryChanged?.Invoke();
    }

    private LootItem SpawnSingleUnitForDrop(LootItem sourceItem, Vector3 dropPos, Quaternion dropRot)
    {
        if (DebtHunt.World.CampaignState.Active != null)
            return DebtHunt.World.CampaignState.Active.Split(sourceItem, dropPos);

        LootItem prefab = FindMatchingSpawnPrefab(sourceItem.ItemTypeId);
        LootItem spawned;

        if (prefab != null)
        {
            spawned = Instantiate(prefab, dropPos, dropRot);
            spawned.name = prefab.name;
        }
        else
        {
            // Fallback in offline tests where NetworkManager spawnPrefabs isn't loaded
            spawned = Instantiate(sourceItem, dropPos, dropRot);
            spawned.name = sourceItem.ItemName;
        }

        spawned.stackCount = 1;
        spawned.DropToWorldAuthoritative(dropPos, dropRot);

        if (IsNetworkActive && isServer && spawned.GetComponent<NetworkIdentity>() != null)
            NetworkServer.Spawn(spawned.gameObject);

        return spawned;
    }

    private static LootItem FindMatchingSpawnPrefab(string itemTypeId)
    {
        if (string.IsNullOrEmpty(itemTypeId))
            return null;

        if (NetworkManager.singleton != null && NetworkManager.singleton.spawnPrefabs != null)
        {
            List<GameObject> prefabs = NetworkManager.singleton.spawnPrefabs;
            for (int i = 0; i < prefabs.Count; i++)
            {
                if (prefabs[i] == null)
                    continue;

                LootItem candidate = prefabs[i].GetComponent<LootItem>();
                if (candidate != null && candidate.ItemTypeId == itemTypeId)
                    return candidate;
            }
        }

        ResourceSpawner spawner = FindFirstObjectByType<ResourceSpawner>();
        if (spawner != null)
            return spawner.FindStackablePrefabByTypeId(itemTypeId);

        return null;
    }

    private void HandleSlotSelectionInput()
    {
        for (int i = 0; i < Room; i++)
        {
            if (!Input.GetKeyDown(KeyCode.Alpha1 + i)) continue;
            Press(i);
            break;
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll > 0.01f)
        {
            int prev = (selectedSlotIndex - 1 + Room) % Room;
            SelectSlot(prev);
        }
        else if (scroll < -0.01f)
        {
            int next = (selectedSlotIndex + 1) % Room;
            SelectSlot(next);
        }
    }

    private void HandleUseItemInput()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        if (!Input.GetMouseButtonDown(0) || Time.unscaledTime < nextUse)
            return;

        // The second half of a double click must not use what has just fallen out of a case.
        nextUse = Time.unscaledTime + 0.25f;
        LootItem activeItem = SelectedItem;
        if (activeItem == null || activeItem.Heavy)
            return;

        if (IsNetworkActive && (activeItem is MedkitItem || activeItem is FlareItem))
        {
            var aim = GetComponentInChildren<Camera>().transform.forward;
            if (isServer) UseEquipment(selectedSlotIndex,activeItem.netId,aim);
            else CmdUseEquipment(selectedSlotIndex,activeItem.netId,aim);
            return;
        }
        if (DebtHunt.World.CampaignState.Active != null && DebtHunt.World.CampaignState.Active.UseHeld(this))
            return;
        if (activeItem.TryUse(gameObject))
            ClearSelectedSlot();
    }

    // --- campaign authority: take, spend, count ---

    internal LootItem ServerTake(int slot)
    {
        LootItem item = GetSlot(slot);
        if (item == null || (IsNetworkActive && !isServer)) return null;
        item.DetachFromLocalHolder();
        ServerClearSlot(slot);
        return item;
    }

    internal void ServerConsume(int slot)
    {
        LootItem item = GetSlot(slot);
        if (item == null || (IsNetworkActive && !isServer)) return;
        ServerClearSlot(slot);
        item.OnSold();
    }

    internal int CountUnits(string typeId)
    {
        int count = 0;
        for (int i = 0; i < SlotCount; i++)
            if (slots[i] != null && slots[i].ItemTypeId == typeId) count += slots[i].StackCount;
        return count;
    }

    internal bool ServerConsumeUnits(string typeId, int units)
    {
        if (CountUnits(typeId) < units) return false;
        for (int i = 0; i < SlotCount && units > 0; i++)
        {
            LootItem item = slots[i];
            if (item == null || item.ItemTypeId != typeId) continue;
            int take = Mathf.Min(units, item.StackCount);
            units -= take;
            if (take == item.StackCount) ServerConsume(i);
            else item.SetStackCountAuthoritative(item.StackCount - take);
        }
        return true;
    }

    [Command]
    private void CmdUseEquipment(int slot, uint expected, Vector3 aim) => UseEquipment(slot,expected,aim);

    private void UseEquipment(int slot, uint expected, Vector3 aim)
    {
        var item = GetSlot(slot);
        if (!item || item.netId != expected || GetComponent<PlayerHealth>().IsDead) return;
        if (item is FlareItem flare)
        {
            if (!(aim.sqrMagnitude > .9f && aim.sqrMagnitude < 1.1f) || flare.Burning) return;
            ServerClearSlot(slot);
            flare.Launch(transform.position + Vector3.up*1.4f + aim*.7f, (aim + Vector3.up*.22f).normalized);
        }
        else if (item is MedkitItem && item.TryUse(gameObject)) ServerClearSlot(slot);
    }

    private void HandleDropInput()
    {
        if (dropKey == KeyCode.None || !Input.GetKeyDown(dropKey))
            return;

        if (fuelCarrier != null && fuelCarrier.HasCanister)
            return;

        // G drops 1 unit; Shift + G drops the entire stack
        bool dropWholeStack = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        DropSelectedItem(dropWholeStack);
    }

    private int FindEmptySlotForPickup(int preferredSlot)
    {
        if (preferredSlot >= 0 && preferredSlot < Room && slots[preferredSlot] == null)
            return preferredSlot;

        for (int i = 0; i < Room; i++)
        {
            if (slots[i] == null)
                return i;
        }

        return -1;
    }

    private void RefreshHeldVisuals()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
                slots[i].SetHeldVisualActive(ReferenceEquals(slots[i], SelectedItem) && HasLocalControl);
        }
    }

    private Transform EnsureHoldPoint()
    {
        if (itemHoldPoint != null)
            return itemHoldPoint;

        Camera playerCamera = GetComponentInChildren<Camera>(true);
        Transform parent = playerCamera != null ? playerCamera.transform : transform;

        GameObject holdObj = new GameObject("LootHoldPoint");
        holdObj.transform.SetParent(parent, false);
        holdObj.transform.localPosition = autoHoldPointOffset;
        holdObj.transform.localRotation = Quaternion.identity;

        itemHoldPoint = holdObj.transform;
        return itemHoldPoint;
    }

    private Vector3 CalculateDropPosition(LootItem item)
    {
        Camera playerCamera = GetComponentInChildren<Camera>(true);
        Vector3 forward = playerCamera != null ? playerCamera.transform.forward : transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
            forward = transform.forward;
        forward.Normalize();

        // Things have no body, they stay where they are put: on the ground and on this side of a wall.
        float rest = DebtHunt.World.CampaignState.Rest(item);
        Vector3 chest = transform.position + Vector3.up;
        float reach = dropForwardDistance;
        if (Physics.Raycast(chest, forward, out RaycastHit wall, reach + 0.25f, ~0, QueryTriggerInteraction.Ignore))
            reach = Mathf.Max(0f, wall.distance - 0.25f);
        if (Physics.Raycast(chest + forward * reach, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            return DebtHunt.World.CampaignState.Clear(hit.point, item) + Vector3.up * rest;

        return transform.position + forward * reach + Vector3.up * rest;
    }
}
