using Mirror;
using UnityEngine;

public class PlayerInteraction : NetworkBehaviour
{
    [SerializeField] private float interactionRange = 2.5f;
    [SerializeField] private InteractionUI interactionUI;

    private Camera playerCamera;
    private IInteractable currentInteractable;
    private bool interactionEnabled = true;

    private bool IsNetworkActive => NetworkServer.active || NetworkClient.active;
    private bool HasLocalControl => !IsNetworkActive || isLocalPlayer;

    public bool IsInteractionEnabled => interactionEnabled;

    private void Start()
    {
        playerCamera = GetComponentInChildren<Camera>(true);

        if (interactionUI == null)
            interactionUI = FindFirstObjectByType<InteractionUI>();

        if (HasLocalControl && playerCamera == null)
            Debug.LogError("PlayerInteraction: No Camera found in children!", this);
    }

    public void SetInteractionUI(InteractionUI ui)
    {
        interactionUI = ui;
    }

    private void Update()
    {
        if (!HasLocalControl || !interactionEnabled)
            return;

        if (DebtHunt.World.CampaignMenu.Open)
        {
            currentInteractable = null;
            if (interactionUI != null) interactionUI.HidePrompt();
            return;
        }

        CheckForInteractable();
        HandleInteractionInput();
    }

    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
        if (!enabled)
        {
            currentInteractable = null;
            if (HasLocalControl && interactionUI != null)
                interactionUI.HidePrompt();
        }
    }

    private void CheckForInteractable()
    {
        currentInteractable = null;

        if (playerCamera == null) return;

        // He has just worked at the bench and still stands before it.
        var state = DebtHunt.World.CampaignState.Active;
        if (state && state.Bench && DebtHunt.World.CampaignStance.Still() && state.Bench.GetComponentInParent<IInteractable>() is { } bench)
        {
            currentInteractable = bench;
            if (interactionUI != null) interactionUI.ShowPrompt(bench.GetInteractionPrompt());
            return;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (FirstHit(ray, out RaycastHit hit))
        {
            IInteractable interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null)
            {
                currentInteractable = interactable;

                if (interactionUI != null)
                    interactionUI.ShowPrompt(interactable.GetInteractionPrompt());

                return;
            }
        }

        // Nothing under the crosshair: what he carries may belong on the bench right before him.
        if (state && arms == null)
            TryGetComponent(out arms);
        if (state && state.BenchFor(arms, ray) is { } table)
        {
            currentInteractable = table;
            if (interactionUI != null)
                interactionUI.ShowPrompt(table.GetInteractionPrompt());
            return;
        }

        if (interactionUI != null)
        {
            if (state && arms && Input.GetMouseButton(1) && arms.SelectedItem is LootItem held &&
                held && DebtHunt.World.CampaignState.Inspectable(held.Prefab))
                interactionUI.ShowPrompt(state.Inspect(held));
            else
                interactionUI.HidePrompt();
        }
    }

    private PlayerInventory arms;

    private static readonly RaycastHit[] hits = new RaycastHit[32];

    // The eyes are at the edge of the own capsule and leave it when the head moves. Whoever looks down must not meet himself.
    private bool FirstHit(Ray ray, out RaycastHit first)
    {
        first = default;
        float nearest = float.PositiveInfinity;
        int count = Physics.RaycastNonAlloc(ray, hits, interactionRange);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance >= nearest || hits[i].collider.transform.IsChildOf(transform)) continue;
            nearest = hits[i].distance;
            first = hits[i];
        }
        return nearest < float.PositiveInfinity;
    }

    private void HandleInteractionInput()
    {
        if (currentInteractable == null) return;

        if (Input.GetKeyDown(KeyCode.E))
            currentInteractable.Interact(gameObject);
    }
}
