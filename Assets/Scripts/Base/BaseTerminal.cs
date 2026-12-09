using UnityEngine;

public class BaseTerminal : MonoBehaviour, IInteractable
{
    [Header("References (Optional — auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private DebtOutcomeUI outcomeUI;

    public string GetInteractionPrompt()
    {
        GameManager gm = ResolveGameManager();
        if (gm == null)
            return "[E] Термінал боргу";

        // Stage 3: Priority prompt for reviving a fallen teammate when no buyback is active yet
        if (gm.HasUnpaidDeadPlayer)
        {
            if (gm.CanPayRevive)
                return $"[E] Викупити напарника (${gm.ReviveCost}) | Баланс: ${gm.CurrentMoney} / Борг: ${gm.TargetDebt}";

            return $"Викуп напарника: ${gm.ReviveCost} (недостатньо коштів) | Баланс: ${gm.CurrentMoney}";
        }

        if (gm.IsDebtPaid)
            return $"Борг сплачено! Баланс: ${gm.CurrentMoney} | [E] Меню евакуації";

        if (gm.CanPayDebt)
            return $"[E] Сплатити борг (${gm.TargetDebt}) | Баланс: ${gm.CurrentMoney}";

        if (gm.HasPendingRevive)
            return $"Викуп оплачено (відродження вранці) | Баланс: ${gm.CurrentMoney} / ${gm.TargetDebt}";

        return $"Термінал боргу — Баланс: ${gm.CurrentMoney} / ${gm.TargetDebt} (недостатньо коштів)";
    }

    public void Interact(GameObject interactor)
    {
        GameManager gm = ResolveGameManager();
        if (gm == null)
        {
            Debug.LogError("[BaseTerminal] GameManager не знайдено в сцені!", this);
            return;
        }

        // Stage 3: Handle teammate revive payment first if a dead player needs buyback
        if (gm.HasUnpaidDeadPlayer)
        {
            if (gm.TryPayRevive())
                return;

            Debug.Log($"[BaseTerminal] Недостатньо коштів для викупу напарника (${gm.ReviveCost}). Баланс: ${gm.CurrentMoney}.", this);
            return;
        }

        DebtOutcomeUI ui = ResolveOutcomeUI();

        if (gm.IsDebtPaid)
        {
            Debug.Log("[BaseTerminal] Борг уже сплачено. Оберіть: «Евакуюватися» або «Залишитися на полювання».", this);
            if (ui != null)
                ui.ShowDebtPaidChoice();
            return;
        }

        if (!gm.CanPayDebt)
        {
            int missing = gm.TargetDebt - gm.CurrentMoney;
            Debug.Log($"[BaseTerminal] Недостатньо коштів для сплати боргу: ${gm.CurrentMoney} / ${gm.TargetDebt} (бракує ${missing}).", this);
            return;
        }

        if (gm.TryPayFullDebt())
        {
            if (ui != null)
                ui.ShowDebtPaidChoice();
        }
    }

    private GameManager ResolveGameManager()
    {
        if (gameManager != null)
            return gameManager;

        gameManager = GameManager.Instance;
        return gameManager;
    }

    private DebtOutcomeUI ResolveOutcomeUI()
    {
        if (outcomeUI != null)
            return outcomeUI;

        outcomeUI = DebtOutcomeUI.Instance;
        return outcomeUI;
    }
}
