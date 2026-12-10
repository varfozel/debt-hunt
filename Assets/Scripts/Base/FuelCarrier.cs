using Mirror;
using UnityEngine;

public class FuelCarrier : NetworkBehaviour
{
    public static FuelCarrier LocalCarrier { get; private set; }

    [Header("Carry Mode")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private bool hideCanisterInSlot = false;
    [SerializeField] private Vector3 autoHoldPointOffset = new Vector3(0.45f, -0.35f, 0.75f);

    [Header("Drop (Optional)")]
    [SerializeField] private KeyCode dropKey = KeyCode.G;
    [SerializeField] private float dropForwardDistance = 1.2f;

    private FuelCanister carriedCanister;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public bool HasCanister => carriedCanister != null;
    public FuelCanister CarriedCanister => carriedCanister;

    private void OnEnable()
    {
        if (!IsNetworkActive && LocalCarrier == null)
            LocalCarrier = this;
    }

    private void OnDisable()
    {
        if (LocalCarrier == this)
            LocalCarrier = null;
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        LocalCarrier = this;
    }

    public override void OnStopLocalPlayer()
    {
        if (LocalCarrier == this)
            LocalCarrier = null;
        base.OnStopLocalPlayer();
    }

    private void Update()
    {
        if (!HasLocalControl || !HasCanister)
            return;

        if (dropKey != KeyCode.None && Input.GetKeyDown(dropKey))
            DropCanister();
    }

    public bool TryPickUpCanister(FuelCanister canister)
    {
        if (canister == null)
            return false;

        if (HasCanister)
        {
            Debug.Log("[FuelCarrier] Вже тримаєте каністру в руках.", this);
            return false;
        }

        Transform targetHoldPoint = EnsureHoldPoint();
        carriedCanister = canister;
        canister.OnPickedUp(targetHoldPoint, hideCanisterInSlot);

        Debug.Log($"[FuelCarrier] Підібрано каністру (+{canister.FuelAmount:F0} палива).", this);
        return true;
    }

    public bool TryConsumeCanister(out float fuelAmount)
    {
        if (carriedCanister == null)
        {
            fuelAmount = 0f;
            return false;
        }

        fuelAmount = carriedCanister.FuelAmount;
        FuelCanister consumed = carriedCanister;
        carriedCanister = null;

        consumed.OnConsumed();
        return true;
    }

    public bool DropCanister()
    {
        if (carriedCanister == null)
            return false;

        Vector3 dropPosition = CalculateDropPosition();
        Quaternion dropRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        FuelCanister dropped = carriedCanister;
        carriedCanister = null;
        dropped.OnDropped(dropPosition, dropRotation);

        Debug.Log("[FuelCarrier] Каністру покладено на землю.", this);
        return true;
    }

    private Transform EnsureHoldPoint()
    {
        if (holdPoint != null)
            return holdPoint;

        Camera playerCamera = GetComponentInChildren<Camera>(true);
        Transform parent = playerCamera != null ? playerCamera.transform : transform;

        GameObject holdObj = new GameObject("CanisterHoldPoint");
        holdObj.transform.SetParent(parent, false);
        holdObj.transform.localPosition = autoHoldPointOffset;
        holdObj.transform.localRotation = Quaternion.identity;

        holdPoint = holdObj.transform;
        return holdPoint;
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
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3f))
            return hit.point + Vector3.up * 0.28f;

        return transform.position + forward * dropForwardDistance + Vector3.up * 0.28f;
    }
}
