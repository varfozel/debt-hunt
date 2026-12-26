namespace DebtHunt.World
{
    // What a wound and a death cost.
    public static partial class CampaignRules
    {
        // For the whole team. One more in a first campaign.
        internal static int RescuesFor(int people,bool first) => 1+System.Math.Clamp(people,1,4)+(first ? 1 : 0);

        internal const float BloodRange=60,BloodEvery=5;    // meters, seconds: how far and how often the wolf gets wind of a wound
        internal const float LastBreath=3.5f;               // seconds of darkness before the hours nobody sees run by
        internal const float Noon=.5f;                      // where a day stands when somebody who died alone at night wakes up
        internal const int Bled=3;                          // the bite after its second dawn: one heart at most

        internal static string Again(int left) => left switch
        {
            <=0 => "They will not come again.",
            1 => "They will come once more.",
            2 => "They will come two more times.",
            _ => $"They will come {left} more times."
        };
    }
}
