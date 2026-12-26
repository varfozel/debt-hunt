using UnityEngine;

namespace DebtHunt.World
{
    // Wounds, death and the rangers who come only so many times.
    public sealed partial class CampaignState
    {
        internal const string RescuesAll="rescues/all",RescuesUsed="rescues/used";

        internal int Rescues => Mathf.Max(0,(int)Level(RescuesAll)-(int)Level(RescuesUsed));
        internal bool Bleeding(PlayerHealth who) => who && Bite(who)>0;

        // A friend who joins brings one more with him. Nobody takes it away when he leaves.
        void CountRescues() => SetLevel(RescuesAll,CampaignRules.RescuesFor(data.crew,data.tier<=1));
    }
}
