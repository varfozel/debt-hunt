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

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactionRange))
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

        if (interactionUI != null)
            interactionUI.HidePrompt();
    }

    private void HandleInteractionInput()
    {
        if (currentInteractable == null) return;

        if (Input.GetKeyDown(KeyCode.E))
            currentInteractable.Interact(gameObject);
    }
}
