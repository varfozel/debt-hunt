using UnityEngine;

public class LootDropZone : MonoBehaviour, IInteractable
{
    [SerializeField] private string interactionPrompt = "[E] Здати лут на продаж";

    public string GetInteractionPrompt()
    {
        return interactionPrompt;
    }

    public void Interact(GameObject interactor)
    {
        string interactorName = interactor != null ? interactor.name : "Unknown";
        Debug.Log($"[LootDropZone] {interactorName} використав точку здачі луту (заглушка).", this);
    }
}
