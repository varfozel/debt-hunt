using UnityEngine;

public class PlayerInteraction : MonoBehaviour
{
    [SerializeField] private float interactionRange = 2.5f;
    [SerializeField] private InteractionUI interactionUI;

    private Camera playerCamera;
    private IInteractable currentInteractable;
    private bool interactionEnabled = true;

    public bool IsInteractionEnabled => interactionEnabled;

    private void Start()
    {
        playerCamera = GetComponentInChildren<Camera>();

        if (playerCamera == null)
            Debug.LogError("PlayerInteraction: No Camera found in children!", this);

        if (interactionUI == null)
            Debug.LogError("PlayerInteraction: InteractionUI reference is missing!", this);
    }

    private void Update()
    {
        if (!interactionEnabled)
            return;

        CheckForInteractable();
        HandleInteractionInput();
    }

    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
        if (!enabled)
        {
            currentInteractable = null;
            if (interactionUI != null)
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
            if (hit.collider.TryGetComponent(out IInteractable interactable))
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
