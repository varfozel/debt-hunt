using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The campaigns this person has behind him: the last ten of them, and what the lenders think of him. How many there were is Played.
    // Only his own name is ever written here, never that of a friend.
    internal static partial class CampaignProfile
    {
        [Serializable] internal sealed class Run
        {
            public string name="",thing="";     // what he had in a pocket at the end, a prefab
            public int seed,birth,day,end,place=-1,clauses;
            public bool night;
            internal bool Won => (GameManager.RunState)end!=GameManager.RunState.Defeated;
        }
        [Serializable] sealed class Past
        {
            public int trust;
            public List<Run> lines=new();       // the newest first
        }

        internal const int Kept=10;
        const string PastKey=Edition+"Past";
        static Past past;

        static Past All
        {
            get
            {
                if(past!=null) return past;
                string text=PlayerPrefs.GetString(PastKey,"");
                try { if(text.Length>0) past=JsonUtility.FromJson<Past>(text); }
                catch(Exception e) { Debug.LogWarning("The past is illegible: "+e.Message); }
                past??=new();
                past.lines??=new();
                past.lines.RemoveAll(l=>l==null);
                past.trust=Mathf.Max(0,past.trust);
                return past;
            }
        }

        internal static int Trust => All.trust;
        internal static IReadOnlyList<Run> Lines => All.lines;

        // What he signed for the next campaign. Not written down: every campaign asks anew.
        static Clause signed;
        internal static bool MaySign => wins>0;
        internal static Clause Signed { get => MaySign ? signed : Clause.None; set => signed=value; }

        // True when this one counts. Whoever drops out on the last page and comes back sees it a second time.
        internal static bool Record(Run run)
        {
            if(run.birth!=0 && All.lines.Exists(l=>l.birth==run.birth)) return false;
            All.lines.Insert(0,run);
            if(All.lines.Count>Kept) All.lines.RemoveRange(Kept,All.lines.Count-Kept);
            if(run.Won) All.trust+=CampaignRules.Points((Clause)run.clauses);
            KeepPast();
            return true;
        }

        static void KeepPast()
        {
            PlayerPrefs.SetString(PastKey,JsonUtility.ToJson(past));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // For the self-tests: the whole past as one text. Empty is somebody who has never played, null reads the file again.
        internal static string TestPast
        {
            get => JsonUtility.ToJson(All);
            set
            {
                if(value==null) { past=null; return; }
                past=value.Length>0 ? JsonUtility.FromJson<Past>(value) : new Past();
                KeepPast();
            }
        }
        // As if the game had just been started.
        internal static void TestStart() { past=null; signed=Clause.None; Take(); Changed?.Invoke(); }
        // As if the file came from before this was written.
        internal static void TestForget() { PlayerPrefs.DeleteKey(PastKey); past=null; }
    }
}
