using System;

namespace DebtHunt.World
{
    // The way home with a load: what breaks, what is heard, what lies across the road, and what the radio sells against it.
    public static partial class CampaignRules
    {
        internal const string StrapId="haul/strap",AxleId="haul/axle",WheelsId="haul/wheels";
        internal const int StrapDay=2;                          // the radio's job of this day pays a strap on top

        // Glass, clockwork and plaster. The rest only rattles.
        static readonly string[] fragile={"Loot_Television","Loot_Projector","Loot_Clock","Loot_Bust"};
        internal static bool Fragile(string prefab) => Array.IndexOf(fragile,prefab)>=0;

        // Meters from which the wolf hears it.
        internal const float CartLoud=20,CartQuiet=12,BellTied=20;
        internal static float CartHeard(bool axle) => axle ? CartQuiet : CartLoud;
        internal const float WheelsOffRoad=2.6f;

        // What one drive over the ruts makes of a piece. The road alone never ruins anything: it adds the first crack and no second one.
        internal static int Jolted(string prefab,int mended,bool tied)
        {
            if(tied || !Fragile(prefab)) return mended;
            Unpack(mended,out _,out _,out int cracks);
            return cracks>0 ? mended : mended+Pack(0,0,1);
        }

        internal const float RutsLong=14,Shoulder=.8f;          // meters; the shoulder still counts as road
        internal const int TreeFrom=3;                          // the day on which the tree comes down
        // Two halves of the work, so that two people need half the time.
        internal const int TreeHalves=2;
        internal const float TreeWork=6,TreeNoise=35,TrunkHalf=4.2f,TrunkOver=.9f;     // seconds for a half; meters
    }
}
