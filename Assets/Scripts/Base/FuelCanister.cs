using Mirror;
using UnityEngine;

public class FuelCanister : NetworkBehaviour, IInteractable
{
    [Header("Fuel")]
    [SerializeField] private float fuelAmount = 50f;
    [SerializeField] private string canisterName = "the fuel can";

    [SyncVar(hook = nameof(OnSyncedCarriedChanged))]
    private bool syncedIsCarried;

    private Collider[] cachedColliders;
    private Renderer[] cachedRenderers;
    private Rigidbody cachedRigidbody;
    private bool localIsCarried;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;

    public float FuelAmount => GameBalanceConfig.Active != null ? GameBalanceConfig.Active.canisterFuelAmount : fuelAmount;
    public bool IsCarried => IsNetworkActive ? syncedIsCarried : localIsCarried;

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedRigidbody = GetComponent<Rigidbody>();
        LootItem.LayUnderfoot(gameObject, cachedColliders);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (syncedIsCarried && !localIsCarried)
            SetRemoteHidden(true);
    }

    public string GetInteractionPrompt()
    {
        FuelCarrier localCarrier = FuelCarrier.LocalCarrier;
        if (localCarrier != null && localCarrier.HasCanister)
            return "Your hands are full. You already carry a fuel can";

        return $"[E] Pick up {canisterName} (+{Mathf.RoundToInt(FuelAmount)} fuel)";
    }

    public void Interact(GameObject interactor)
    {
        if (IsCarried || interactor == null)
            return;

        FuelCarrier carrier = interactor.GetComponent<FuelCarrier>();
        if (carrier == null)
            carrier = interactor.GetComponentInParent<FuelCarrier>();

        if (carrier == null)
        {
            Debug.LogWarning("[FuelCanister] На гравці відсутній компонент FuelCarrier!", interactor);
            return;
        }

        carrier.TryPickUpCanister(this);
    }

    public void OnPickedUp(Transform holdPoint, bool hideInSlot)
    {
        localIsCarried = true;
        SetPhysicsEnabled(false);

        if (IsNetworkActive)
        {
            if (isServer)
            {
                syncedIsCarried = true;
                RpcSyncCanisterState(true, Vector3.zero, Quaternion.identity);
            }
            else
            {
                CmdSetCarriedState(true, Vector3.zero, Quaternion.identity);
            }
        }

        if (hideInSlot || holdPoint == null)
        {
            transform.SetParent(holdPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            SetRenderersEnabled(false);
            return;
        }

        transform.SetParent(holdPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        SetRenderersEnabled(true);
    }

    public void OnDropped(Vector3 worldPosition, Quaternion worldRotation)
    {
        localIsCarried = false;
        transform.SetParent(null);
        transform.SetPositionAndRotation(worldPosition, worldRotation);
        SetRenderersEnabled(true);
        SetPhysicsEnabled(true);

        if (IsNetworkActive)
        {
            if (isServer)
            {
                syncedIsCarried = false;
                RpcSyncCanisterState(false, worldPosition, worldRotation);
            }
            else
            {
                CmdSetCarriedState(false, worldPosition, worldRotation);
            }
        }
    }

    public void OnConsumed()
    {
        localIsCarried = false;

        if (IsNetworkActive)
        {
            if (isServer)
            {
                if (NetworkServer.active)
                    NetworkServer.Destroy(gameObject);
                else
                    Destroy(gameObject);
            }
            else
            {
                CmdConsumeCanister();
            }
            return;
        }

        Destroy(gameObject);
    }

    [Command(requiresAuthority = false)]
    private void CmdSetCarriedState(bool carried, Vector3 dropPos, Quaternion dropRot)
    {
        syncedIsCarried = carried;
        RpcSyncCanisterState(carried, dropPos, dropRot);
    }

    [ClientRpc]
    private void RpcSyncCanisterState(bool carried, Vector3 dropPos, Quaternion dropRot)
    {
        if (localIsCarried)
            return;

        if (carried)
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
    private void CmdConsumeCanister()
    {
        if (NetworkServer.active)
            NetworkServer.Destroy(gameObject);
        else
            Destroy(gameObject);
    }

    private void OnSyncedCarriedChanged(bool oldVal, bool newVal)
    {
        if (!localIsCarried)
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
        fuelAmount = Mathf.Max(1f, fuelAmount);
    }
}
