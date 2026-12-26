using UnityEngine;

namespace DebtHunt.World
{
    // Work of the hands of the player on this machine: hold E to search and dig, strike at the right moment at the workbench.
    // Only the machine of the one who works counts the seconds. What comes of it is up to the owner of the campaign.
    internal static class CampaignToil
    {
        internal const int Blows=CampaignRules.Blows;
        internal static bool On { get; private set; }
        internal static bool Bench { get; private set; }     // a ring with a needle instead of plain progress
        internal static bool Hit { get; private set; }
        internal static string Words { get; private set; }="";
        internal static float Part { get; private set; }     // 0 to 1 while E is held
        internal static float Needle { get; private set; }   // 0 to 1 round the ring, clockwise from the top
        internal static float From { get; private set; }
        internal static float To { get; private set; }
        internal static float Struck { get; private set; }=-9; // Time.time of the last blow
        internal static int Blow { get; private set; }
        internal static int Good { get; private set; }
        internal static Vector3 At { get; private set; }

        static string id,cue,finished,kept;
        static float seconds,beat,lap,keptPart,keptAt;
        static int laps;
        static Vector3 from;

        internal static void Forget()
        {
            Stop();
            finished=kept=null;
            Struck=-9;
        }

        static void Stop()
        {
            On=Bench=false;
            Words="";
            Part=0;
        }

        // True once, when this very thing has just been worked to its end.
        internal static bool Finished(string device)
        {
            if(finished==null || finished!=device) return false;
            finished=null;
            return true;
        }

        internal static void Begin(string device,string words,string sound,Vector3 where,float takes)
        {
            var me=PlayerHealth.LocalPlayer;
            if(On || !me) return;
            On=true;
            Bench=false;
            id=device;
            Words=words;
            cue=sound;
            At=where;
            seconds=Mathf.Max(.2f,takes);
            from=me.transform.position;
            beat=0;
            // Whoever lets go for a moment goes on where he was.
            Part=kept==device && Time.time<keptAt+6 ? keptPart : 0;
        }

        internal static void BeginBench(string words,Vector3 where)
        {
            var me=PlayerHealth.LocalPlayer;
            if(On || !me) return;
            On=Bench=true;
            id=null;
            Words=words;
            At=where;
            from=me.transform.position;
            Blow=Good=0;
            Hit=true;
            Struck=Time.time;   // The press that began it is no blow yet.
            Zone();
        }

        // Every blow comes a little faster and wants to be a little more exact.
        static void Zone()
        {
            lap=Blow switch { 0 => 1.9f, 1 => 1.6f, _ => 1.35f };
            float wide=Blow switch { 0 => .17f, 1 => .145f, _ => .12f };
            From=Random.Range(.38f,.96f-wide);
            To=From+wide;
            Needle=0;
            laps=0;
        }

        // Every frame.
        internal static void Tick(CampaignState state)
        {
            if(!On) return;
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead || CampaignMenu.Open || !state.Live || (me.transform.position-from).sqrMagnitude>(Bench ? 2.4f : 1.5f))
            {
                Keep();
                // Walking away from a bad blow does not make it undone.
                bool begun=Bench && Blow>0 && me && !me.IsDead;
                Stop();
                if(begun) state.Mended(Good);
                return;
            }
            if(Bench) { Hammer(state); return; }
            if(!Input.GetKey(KeyCode.E) || state.On(id))
            {
                Keep();
                Stop();
                return;
            }
            Part=Mathf.Min(1,Part+Time.deltaTime/seconds);
            if(Time.time>=beat)
            {
                beat=Time.time+.8f;
                CampaignSound.At(cue,At,.8f,18);
            }
            if(Part<1) return;
            string done=finished=id;
            kept=null;
            Stop();
            state.Use(done,me.gameObject);
        }

        static void Keep()
        {
            if(Bench || Part<=0) return;
            kept=id;
            keptPart=Part;
            keptAt=Time.time;
        }

        static void Hammer(CampaignState state)
        {
            if(Blow>=Blows)
            {
                if(Time.time<Struck+.6f) return;
                Stop();
                state.Mended(Good);
                return;
            }
            if(Time.time<Struck+.4f) return;
            Needle+=Time.deltaTime/lap;
            if(Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.E)) { Strike(state,Needle>=From && Needle<=To); return; }
            if(Needle<1) return;
            Needle-=1;
            if(++laps>=2) Strike(state,false);
        }

        static void Strike(CampaignState state,bool good)
        {
            Hit=good;
            Struck=Time.time;
            if(good) Good++;
            Blow++;
            state.Clang(good);
            if(Blow<Blows) Zone();
        }
    }
}
