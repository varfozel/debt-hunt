using System;

namespace DebtHunt.World
{
    // The numbers of the workbench. How things are mended there is in CampaignRules.Mend.cs.
    public static partial class CampaignRules
    {
        public const int StartParts=7,MachineParts=2,ScrapParts=2;
        public const float BenchQuiet=12,BenchLoud=45,BenchCrack=60;    // how far it is heard, meters
    }
}
