using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;

public class PlayerInventory : NetworkBehaviour
{
    public const int SlotCount = 4;

    public static PlayerInventory LocalInventory { get; private set; }

    [Header("Hold Point")]
    [SerializeField] private Transform itemHoldPoint;
    [SerializeField] private Vector3 autoHoldPointOffset = new Vector3(-0.36f, -0.30f, 0.72f);

    [Header("Controls")]
    [SerializeField] private KeyCode dropKey = KeyCode.G;
    [SerializeField] private float dropForwardDistance = 1.25f;

    public event Action OnInventoryChanged;
    public event Action<int> OnSelectedSlotChanged;

    private readonly LootItem[] slots = new LootItem[SlotCount];
    private int selectedSlotIndex = 0;
    private FuelCarrier fuelCarrier;
    private bool inputEnabled = true;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public int SelectedSlotIndex => selectedSlotIndex;
    public LootItem SelectedItem => slots[selectedSlotIndex];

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

    public int SellableLootCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null && slots[i].CanBeSold)
                    count++;
            }

            return count;
        }
    }

    public bool IsFull => OccupiedSlotCount >= SlotCount;
    public bool HasAnyLoot => OccupiedSlotCount > 0;
    public bool HasSellableLoot => SellableLootCount > 0;

    public int TotalLootValue
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null && slots[i].CanBeSold)
                    sum += slots[i].Value;
            }

            return sum;
        }
    }

    private void Awake()
    {
        fuelCarrier = GetComponent<FuelCarrier>();
    }

    private void OnEnable()
    {
        if (!IsNetworkActive && LocalInventory == null)
            LocalInventory = this;
    }

    private void OnDisable()
    {
        if (LocalInventory == this)
            LocalInventory = null;
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        LocalInventory = this;
    }

    public override void OnStopLocalPlayer()
    {
        if (LocalInventory == this)
            LocalInventory = null;
        base.OnStopLocalPlayer();
    }

    private void Update()
    {
        if (!HasLocalControl || !inputEnabled)
            return;

        HandleSlotSelectionInput();
        HandleUseItemInput();
        HandleDropInput();
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
    }

    public void ClearSelectedSlot()
    {
        if (slots[selectedSlotIndex] == null)
            return;

        slots[selectedSlotIndex] = null;
        OnInventoryChanged?.Invoke();
    }

    public LootItem GetSlot(int index)
    {
        if (index < 0 || index >= SlotCount)
            return null;

        return slots[index];
    }

    public bool TryAddItem(LootItem item)
    {
        if (item == null)
            return false;

        int targetSlot = FindTargetSlotForPickup();
        if (targetSlot < 0)
        {
            Debug.Log("[PlayerInventory] Інвентар заповнений (4/4 слоти)!", this);
            return false;
        }

        Transform holdParent = EnsureHoldPoint();
        slots[targetSlot] = item;
        item.OnPickedUp(holdParent, targetSlot == selectedSlotIndex && HasLocalControl);

        Debug.Log($"[PlayerInventory] Підібрано '{item.ItemName}' у слот {targetSlot + 1}.", this);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public void SelectSlot(int index)
    {
        if (index < 0 || index >= SlotCount)
            return;

        if (selectedSlotIndex == index)
            return;

        selectedSlotIndex = index;
        RefreshHeldVisuals();
        OnSelectedSlotChanged?.Invoke(selectedSlotIndex);
    }

    public bool DropSelectedItem()
    {
        LootItem item = slots[selectedSlotIndex];
        if (item == null)
            return false;

        slots[selectedSlotIndex] = null;

        Vector3 dropPos = CalculateDropPosition();
        Quaternion dropRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        item.OnDropped(dropPos, dropRot);

        Debug.Log($"[PlayerInventory] Викинуто '{item.ItemName}' зі слоту {selectedSlotIndex + 1}.", this);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public List<LootItem> ExtractAllItems()
    {
        List<LootItem> extracted = new List<LootItem>();

        for (int i = 0; i < SlotCount; i++)
        {
            LootItem item = slots[i];
            if (item == null)
                continue;

            extracted.Add(item);
            slots[i] = null;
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

            totalEarned += item.Value;
            soldCount++;
            slots[i] = null;
            item.OnSold();
        }

        if (soldCount > 0)
            OnInventoryChanged?.Invoke();

        return totalEarned;
    }

    public int SellSelectedItem(out string soldItemName)
    {
        LootItem item = slots[selectedSlotIndex];
        if (item == null || !item.CanBeSold)
        {
            soldItemName = null;
            return 0;
        }

        int earned = item.Value;
        soldItemName = item.ItemName;
        slots[selectedSlotIndex] = null;
        item.OnSold();

        OnInventoryChanged?.Invoke();
        return earned;
    }

    private void HandleSlotSelectionInput()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) SelectSlot(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) SelectSlot(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) SelectSlot(2);
        else if (Input.GetKeyDown(KeyCode.Alpha4)) SelectSlot(3);

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll > 0.01f)
        {
            int prev = (selectedSlotIndex - 1 + SlotCount) % SlotCount;
            SelectSlot(prev);
        }
        else if (scroll < -0.01f)
        {
            int next = (selectedSlotIndex + 1) % SlotCount;
            SelectSlot(next);
        }
    }

    private void HandleUseItemInput()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        if (!Input.GetMouseButtonDown(0))
            return;

        LootItem activeItem = slots[selectedSlotIndex];
        if (activeItem == null)
            return;

        if (activeItem.TryUse(gameObject))
        {
            slots[selectedSlotIndex] = null;
            OnInventoryChanged?.Invoke();
        }
    }

    private void HandleDropInput()
    {
        if (dropKey == KeyCode.None || !Input.GetKeyDown(dropKey))
            return;

        if (fuelCarrier != null && fuelCarrier.HasCanister)
            return;

        DropSelectedItem();
    }

    private int FindTargetSlotForPickup()
    {
        if (slots[selectedSlotIndex] == null)
            return selectedSlotIndex;

        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] == null)
                return i;
        }

        return -1;
    }

    private void RefreshHeldVisuals()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (slots[i] != null)
                slots[i].SetHeldVisualActive(i == selectedSlotIndex && HasLocalControl);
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

    private Vector3 CalculateDropPosition()
    {
        Camera playerCamera = GetComponentInChildren<Camera>(true);
        Vector3 forward = playerCamera != null ? playerCamera.transform.forward : transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
            forward = transform.forward;
        forward.Normalize();

        Vector3 origin = transform.position + Vector3.up * 1.0f + forward * dropForwardDistance;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 4f))
            return hit.point + Vector3.up * 0.22f;

        return transform.position + forward * dropForwardDistance + Vector3.up * 0.22f;
    }
}
