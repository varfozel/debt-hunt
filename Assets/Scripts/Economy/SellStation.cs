using UnityEngine;

public class SellStation : MonoBehaviour, IInteractable
{
    [SerializeField] private SellUI sellUI;

    public void Interact(GameObject interactor)
    {
        if (sellUI == null)
        {
            Debug.LogError("SellStation: SellUI reference is missing!", this);
            return;
        }

        sellUI.Open(interactor);
    }

    public string GetInteractionPrompt()
    {
        return "[E] Sell items";
    }
}
