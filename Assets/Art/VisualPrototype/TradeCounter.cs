using UnityEngine;

namespace DebtHunt.Art
{
    public sealed class TradeCounter : MonoBehaviour, IInteractable
    {
        public PrototypeTrade world;
        public bool ledger;

        public string GetInteractionPrompt()
        {
            var game = GameManager.Instance;
            if (!game || !world || game.CurrentRunState != GameManager.RunState.Playing) return "Експедицію завершено";
            if (!ledger) return world.sales.GetInteractionPrompt();
            return game.CanPayDebt ? $"[E] Сплатити борг команди ${game.TargetDebt}" :
                $"До сплати бракує ${game.TargetDebt-game.CurrentMoney}";
        }

        public void Interact(GameObject actor)
        {
            if (world) world.CmdTrade(ledger);
        }
    }
}
