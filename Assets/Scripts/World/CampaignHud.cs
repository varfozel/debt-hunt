using UnityEngine;

namespace DebtHunt.World
{
    // Placeholder with the agreed members. The real screen replaces this file.
    internal sealed class CampaignHud : MonoBehaviour
    {
        internal static void Build(Transform owner,PlayerController player,CampaignState state) { }
        internal static void Say(string text,float seconds=7) => Debug.Log("[Say] "+text);
        internal static void Hurt() { }
        internal static void Fade(float to,float seconds) { }
        internal static void Mark(Vector3 at,string who) { }
    }
}
