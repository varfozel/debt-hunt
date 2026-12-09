using UnityEngine;

public class BaseTerminal : MonoBehaviour, IInteractable
{
    [Header("References (Optional — auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private BaseTerminalUI terminalUI;
    [SerializeField] private DebtOutcomeUI outcomeUI;

    public string GetInteractionPrompt()
    {
        GameManager gm = ResolveGameManager();
        if (gm == null)
            return "[E] Відкрити термінал бази";

        if (gm.HasUnpaidDeadPlayer)
            return $"[E] Термінал бази (Викуп: ${gm.ReviveCost} | Баланс: ${gm.CurrentMoney})";

        if (gm.IsDebtPaid)
            return $"[E] Термінал бази (Борг сплачено | Баланс: ${gm.CurrentMoney})";

        if (gm.CanPayDebt)
            return $"[E] Термінал бази — МОЖНА СПЛАТИТИ БОРГ! (${gm.CurrentMoney} / ${gm.TargetDebt})";

        return $"[E] Термінал бази — Магазин і борг (${gm.CurrentMoney} / ${gm.TargetDebt})";
    }

    public void Interact(GameObject interactor)
    {
        BaseTerminalUI ui = ResolveTerminalUI();
        if (ui != null)
        {
            ui.Open(interactor);
            return;
        }

        // Fallback if BaseTerminalUI hasn't been built on Canvas yet
        GameManager gm = ResolveGameManager();
        if (gm == null)
        {
            Debug.LogError("[BaseTerminal] GameManager не знайдено в сцені!", this);
            return;
        }

        if (gm.HasUnpaidDeadPlayer && gm.TryPayRevive())
            return;

        DebtOutcomeUI outcome = ResolveOutcomeUI();
        if (gm.IsDebtPaid)
        {
            outcome?.ShowDebtPaidChoice();
            return;
        }

        if (gm.CanPayDebt && gm.TryPayFullDebt())
            outcome?.ShowDebtPaidChoice();
        else
            Debug.Log($"[BaseTerminal] Недостатньо коштів: ${gm.CurrentMoney} / ${gm.TargetDebt}.", this);
    }

    private GameManager ResolveGameManager()
    {
        if (gameManager == null)
            gameManager = GameManager.Instance;
        return gameManager;
    }

    private BaseTerminalUI ResolveTerminalUI()
    {
        if (terminalUI == null)
            terminalUI = BaseTerminalUI.Instance;
        return terminalUI;
    }

    private DebtOutcomeUI ResolveOutcomeUI()
    {
        if (outcomeUI == null)
            outcomeUI = DebtOutcomeUI.Instance;
        return outcomeUI;
    }
}
