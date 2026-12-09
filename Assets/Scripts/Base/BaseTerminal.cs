using UnityEngine;

public class BaseTerminal : MonoBehaviour, IInteractable
{
    [SerializeField] private string interactionPrompt = "[E] Відкрити термінал (магазин / викуп напарників)";

    public string GetInteractionPrompt()
    {
        return interactionPrompt;
    }

    public void Interact(GameObject interactor)
    {
        string interactorName = interactor != null ? interactor.name : "Unknown";
        Debug.Log($"[BaseTerminal] {interactorName} відкрив термінал магазину та викупу напарників (заглушка).", this);
    }
}
