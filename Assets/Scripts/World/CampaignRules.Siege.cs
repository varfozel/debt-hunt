using System;

namespace DebtHunt.World
{
    // The numbers of the night: when the wolf comes, what it does to the fence, and what every answer costs.
    public static partial class CampaignRules
    {
        // Fuel for a whole night: the engine, every touch of the wire, one surge, and some work at the bench.
        static readonly int[] nightFuel={52,89,95,101,101,102};
        public static int NightFuel(int day) => nightFuel[Math.Clamp(day,1,Nights)-1];
    }
}
