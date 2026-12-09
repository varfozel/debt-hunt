using UnityEngine;
using TMPro;

public class InteractionUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI promptText;

    private void Start()
    {
        HidePrompt();
    }

    public void ShowPrompt(string text)
    {
        if (promptText == null) return;

        promptText.text = text;
        promptText.gameObject.SetActive(true);
    }

    public void HidePrompt()
    {
        if (promptText == null) return;

        promptText.gameObject.SetActive(false);
    }
}
