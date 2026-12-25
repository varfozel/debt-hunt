using UnityEngine;

namespace DebtHunt.World
{
    // Placeholder with the agreed members. The real voice chat replaces this file.
    internal sealed class CampaignVoice : MonoBehaviour
    {
        internal static void Attach(CampaignState state,PlayerController player) { }
        internal static bool Talking(uint netId) => false;
    }
}
