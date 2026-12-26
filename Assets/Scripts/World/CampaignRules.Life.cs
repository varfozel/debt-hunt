namespace DebtHunt.World
{
    // What a wound and a death cost.
    public static partial class CampaignRules
    {
        // For the whole team. One more in a first campaign.
        internal static int RescuesFor(int people,bool first) => 1+System.Math.Clamp(people,1,4)+(first ? 1 : 0);
    }
}
