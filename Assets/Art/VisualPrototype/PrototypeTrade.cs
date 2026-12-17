using Mirror;
using UnityEngine;

namespace DebtHunt.Art
{
    // Spawned on the shared clock identity. The sender never supplies a price or player ID.
    public sealed class PrototypeTrade : NetworkBehaviour
    {
        public Transform bench, ledger;
        public LootDropZone sales;
        [SyncVar] public int weatherSeed;

        [Command(requiresAuthority=false)]
        public void CmdTrade(bool pay, NetworkConnectionToClient sender = null)
        {
            var actor = sender?.identity;
            var station = pay ? ledger : bench;
            var game = GameManager.Instance;
            if (!actor || !station || !game || game.CurrentRunState != GameManager.RunState.Playing ||
                actor.GetComponent<PlayerHealth>().IsDead ||
                Vector3.Distance(actor.transform.position,station.position) > 4) return;
            if (pay) game.TryPayFullDebt();
            else sales.Interact(actor.gameObject);
        }
    }
}
