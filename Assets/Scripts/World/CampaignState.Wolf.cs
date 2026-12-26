using UnityEngine;

namespace DebtHunt.World
{
    // What the wolf has learned about these people. It stays for the whole campaign, and it is saved.
    public sealed partial class CampaignState
    {
        const string Ducking="wolf/ducking",DuckingDay="wolf/ducking/day";

        // So near he finds somebody who ducks without a light.
        internal float DuckReach => CampaignRules.DuckReach((int)Level(Ducking));

        // What a thing looks like, for the jaws that carry it off.
        internal GameObject Model(string prefab) => prefabs.TryGetValue(prefab,out var model) && model ? model.gameObject : null;

        // He has caught one who ducked. From tomorrow on he looks closer; not twice for one night.
        internal void CaughtDucking()
        {
            if((int)Level(DuckingDay)==clock.CurrentDay) return;
            SetLevel(DuckingDay,clock.CurrentDay);
            SetLevel(Ducking,Mathf.Min(2,Level(Ducking)+1));
        }
    }

    public static partial class CampaignRules
    {
        static readonly float[] duckReach={1.6f,2.5f,4};
        internal static float DuckReach(int learned) => duckReach[Mathf.Clamp(learned,0,duckReach.Length-1)];
    }
}
