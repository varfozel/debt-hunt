using UnityEngine;

namespace DebtHunt.World
{
    // Placeholder with the agreed members. The real pages replace this file.
    public sealed class CampaignMenu : MonoBehaviour
    {
        public enum Page { None, Pause, Settings, Shop, Board, Journal, Note, Decision, Ending }
        public static bool Open => false;
        internal static void Build(WorldExplorer session,CampaignState state,PlayerController player) { }
        internal static void Show(Page page) { }
        internal static void Read(int note) => CampaignProfile.NoteRead(note);
        internal static void Close() { }
    }
}
