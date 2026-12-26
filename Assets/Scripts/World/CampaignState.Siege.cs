using UnityEngine;

namespace DebtHunt.World
{
    // The night comes in acts: a sign at a gate, claws on the wire, the gate, the best thing in the cabin. Everything about an act is a
    // shared number, so a guest who comes late sees it and a saved game goes on in the middle of it.
    public sealed partial class CampaignState
    {
        // Act: 0 none, 1 sign, 2 wire, 3 torn, 4 door or cart, 5 inside. ActGate: which gate of the fence, from 0.
        internal const string Act="act",ActGate="act/gate",Line="line",Surged="surged",Gate="gate/";
        // On(GateId(n)): torn, open until somebody mends it.
        static readonly string[] gateIds={Gate+0,Gate+1,Gate+2,Gate+3,Gate+4,Gate+5,Gate+6,Gate+7,Gate+8,Gate+9,Gate+10,Gate+11};
        internal static string GateId(int gate) => gateIds[gate];

        // Fence and bench have current.
        internal bool Powered => On(Power) && !On(Line);

        // Loud work at night: the next visit comes that much sooner. Server or solo.
        internal void Hot(float seconds) { }

        // Fuel, for the screen. In the middle of a night only what is still to come.
        internal int TonightNeeds
        {
            get
            {
                if(!clock) return 0;
                int all=CampaignRules.NightFuel(clock.CurrentDay);
                return clock.IsNight ? Mathf.CeilToInt(all*(1-clock.PhaseProgress)) : all;
            }
        }
    }
}
