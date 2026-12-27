using UnityEngine;

namespace DebtHunt.World
{
    // The guard over the goals. If they lead him round in a circle, back to the very same state again and again, the goals of the circle are
    // struck off for a minute, and he gets the next best.
    public sealed partial class CampaignState
    {
        const int Rounds=6;                 // so often he may come back to the same state
        const float RoundsIn=120,Struck=60; // within so many seconds; and so long the circle is closed
        readonly int[] tracks=new int[64];  // what the line said and how the world stood when it said so
        readonly float[] trackAt=new float[64];
        readonly string[] trackIds=new string[64];
        readonly string[] struck=new string[3];
        readonly float[] struckTill=new float[3];
        int tracked,lastTrack;

        internal int Loops { get; private set; }            // for the self-test
        internal string LoopNames { get; private set; }="";

        static string Family(string id)
        {
            int slash=id.IndexOf('/');
            return slash<0 ? id : id.Substring(0,slash);
        }

        // This kind of goal belongs to a circle that has just been broken.
        bool Barred(string family)
        {
            for(int i=0;i<struck.Length;i++) if(struck[i]==family && Time.time<struckTill[i]) return true;
            return false;
        }

        // Money, parts, fuel cans and finds, what he holds, what lies on the bench and on the cart. Only what can come back counts as a circle.
        int WorldNow(string id,string text)
        {
            unchecked
            {
                int h=id.GetHashCode();
                h=h*31+text.GetHashCode();
                h=h*31+game.CurrentMoney;
                h=h*31+Parts;
                h=h*31+free;
                h=h*31+Word(OnBench).GetHashCode();
                h=h*31+Word("cart").GetHashCode();
                h=h*31+(arms ? arms.Prefab.GetHashCode()+arms.mended : 0);
                h=h*31+(On(Power) ? 1 : 0);
                return h;
            }
        }

        const float StandsFor=60;           // so long he may stand before the same line and nothing may change
        Vector3 stuckAt;
        float stuckSince;
        int stuckWorld;
        bool stuckTold;

        // Four times a second. One line in the log when a goal stands and he neither goes anywhere nor changes anything: then the goal asks
        // for what cannot be done, or he does not understand it. Waiting for the dawn and hiding are meant to be still.
        void Stuck(Vector3 here)
        {
            int now=WorldNow(aim.id,aim.text);
            bool calm=aim.id.Length==0 || clock.IsPaused || aim.id is "wait" or "sleep" or "hide" or "quiet" or "lean" or "steady" or "broken";
            if(calm || now!=stuckWorld || (here-stuckAt).sqrMagnitude>3*3)
            {
                stuckWorld=now;
                stuckAt=here;
                stuckSince=Time.time;
                stuckTold=false;
                return;
            }
            if(stuckTold || Time.time-stuckSince<StandsFor) return;
            stuckTold=true;
            var bag=PlayerInventory.LocalInventory;
            string hands=arms ? arms.Prefab : bag && bag.SelectedItem ? bag.SelectedItem.Prefab : "empty";
            Debug.LogWarning(System.FormattableString.Invariant($"STANDS {StandsFor:0} s before the goal {aim.id} '{aim.text}', day {clock.CurrentDay}{(clock.IsNight ? " night" : "")}, at {here.x:0.0} {here.y:0.0} {here.z:0.0}, ${game.CurrentMoney}, hands {hands}, free pockets {free}, fuel {Level(Fuel):0}, parts {Parts}"));
        }

        // Called with every new goal line.
        void Track(in Goal next)
        {
            // What the wolf does is no circle, and at night he is meant to wait between its visits.
            if(next.id.Length==0 || clock.IsNight && ActNow>0 || next.id is "wait" or "sleep" or "evening" or "hide" or "quiet" or "sign" or "wire" or "surge" or "thief" or "inside" or "door") return;
            int now=WorldNow(next.id,next.text);
            if(now==lastTrack) return;
            lastTrack=now;
            int at=tracked++%tracks.Length,same=0;
            tracks[at]=now;
            trackAt[at]=Time.time;
            trackIds[at]=next.id;
            for(int i=0;i<tracks.Length && i<tracked;i++) if(tracks[i]==now && Time.time-trackAt[i]<RoundsIn) same++;
            if(same<=Rounds) return;
            // The last few goals are the circle.
            Loops++;
            LoopNames="";
            int n=0;
            for(int back=0;back<struck.Length && back<tracked;back++)
            {
                string id=trackIds[(at-back+tracks.Length)%tracks.Length],family=Family(id);
                LoopNames=id+(LoopNames.Length>0 ? " > " : "")+LoopNames;
                bool known=false;
                for(int i=0;i<n;i++) known|=struck[i]==family;
                if(known) continue;
                struck[n]=family;
                struckTill[n++]=Time.time+Struck;
            }
            for(int i=n;i<struck.Length;i++) struck[i]=null;
            tracked=lastTrack=0;
            Debug.LogWarning("The goals went round in a circle: "+LoopNames);
        }
    }
}
