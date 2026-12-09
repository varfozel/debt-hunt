using UnityEngine;

public class FuelCanister : MonoBehaviour, IInteractable
{
    [Header("Fuel")]
    [SerializeField] private float fuelAmount = 40f;
    [SerializeField] private string canisterName = "каністру з паливом";

    private Collider[] cachedColliders;
    private Rigidbody cachedRigidbody;

    public float FuelAmount => fuelAmount;
    public bool IsCarried { get; private set; }

    private void Awake()
    {
        cachedColliders = GetComponentsInChildren<Collider>(true);
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    public string GetInteractionPrompt()
    {
        FuelCarrier localCarrier = FuelCarrier.LocalCarrier;
        if (localCarrier != null && localCarrier.HasCanister)
            return "Руки зайняті (вже тримаєте каністру)";

        return $"[E] Підібрати {canisterName} (+{Mathf.RoundToInt(fuelAmount)} палива)";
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
        IsCarried = true;
        SetPhysicsEnabled(false);

        if (hideInSlot || holdPoint == null)
        {
            transform.SetParent(holdPoint, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            gameObject.SetActive(false);
            return;
        }

        transform.SetParent(holdPoint, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    public void OnDropped(Vector3 worldPosition, Quaternion worldRotation)
    {
        IsCarried = false;
        transform.SetParent(null);
        transform.SetPositionAndRotation(worldPosition, worldRotation);
        gameObject.SetActive(true);
        SetPhysicsEnabled(true);
    }

    public void OnConsumed()
    {
        IsCarried = false;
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
        fuelAmount = Mathf.Max(1f, fuelAmount);
    }
}
