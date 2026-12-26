using UnityEngine;

namespace DebtHunt.World
{
    // Work of the hands of the player on this machine: hold E to search, dig and bolt; at the workbench hold it, listen, and ease off in time.
    // Only the machine of the one who works counts the seconds. What comes of it is up to the owner of the campaign.
    internal static class CampaignToil
    {
        internal static bool On { get; private set; }
        internal static string Words { get; private set; }="";
        internal static float Part { get; private set; }     // 0 to 1 while E is held
        internal static Vector3 At { get; private set; }

        // At the workbench
        internal static bool Bench { get; private set; }     // the ring with the tension instead of plain progress
        internal static bool Steadies { get; private set; }  // he only holds the piece for a friend
        internal static bool Pushes { get; private set; }
        internal static float Tension { get; private set; }  // 0 to 100
        internal static float Numb => strain?.Numb ?? 0;
        internal static float Done { get; private set; }     // percent, as his own hands count it
        internal static float Polish { get; private set; }
        internal static int Cracks { get; private set; }
        internal static float CrackedAt { get; private set; }=-9; // Time.time
        internal static float MendedAt { get; private set; }=-9;
        internal static string Piece { get; private set; }

        internal static bool Surges => On && cue==CampaignSound.Surge;

        static string id,cue,finished,kept;
        static System.Action then;
        static float seconds,beat,keptPart,keptAt,slow,normal,hot,report,since,pressed;
        static int hearts;
        static bool again;                                   // the key has to come up first
        static CampaignRules.Strain strain;
        static Vector3 from;

        // With a thing from the pocket in his hand a short press at the bench sells it, and a long one is for the piece that lies there.
        const float Short=.25f;
        static string weighs,meant;
        static float weighed;

        internal static void Weigh(string bench,string prefab,Vector3 where)
        {
            if(On || weighs!=null) return;
            weighs=bench;
            meant=prefab;
            At=where;
            weighed=0;
        }

        static void Weigh(CampaignState state)
        {
            var me=PlayerHealth.LocalPlayer;
            string bench=weighs;
            if(!me || me.IsDead || CampaignMenu.Open || !state.Live) { weighs=null; return; }
            if(!Input.GetKey(KeyCode.E))
            {
                weighs=null;
                finished=bench;
                state.Use(bench,me.gameObject);
                return;
            }
            if((weighed+=Time.deltaTime)<Short) return;
            weighs=null;
            string word=state.Word(CampaignState.OnBench);
            if(word.Length==0 || CampaignState.Loaded(word,out _)!=meant) return;
            me.GetComponent<PlayerInventory>().Stow();
            BeginBench(state,meant,At);
        }

        internal static void Forget()
        {
            Stop();
            weighs=null;
            finished=kept=null;
            CrackedAt=MendedAt=-9;
        }

        static void Stop()
        {
            On=Bench=Steadies=Pushes=false;
            CampaignStance.Forget();
            Words="";
            Part=Tension=0;
            slow=normal=hot=0;
        }

        // True once, when this very thing has just been worked to its end.
        internal static bool Finished(string device)
        {
            if(finished==null || finished!=device) return false;
            finished=null;
            return true;
        }

        // Whoever gives an answer of his own is called at the end. Else it is as if the thing had been used.
        internal static void Begin(string device,string words,string sound,Vector3 where,float takes,System.Action answer=null)
        {
            var me=PlayerHealth.LocalPlayer;
            if(On || !me) return;
            On=true;
            Bench=false;
            id=device;
            then=answer;
            Words=words;
            cue=sound;
            At=where;
            seconds=Mathf.Max(.2f,takes);
            from=me.transform.position;
            beat=0;
            // Whoever lets go for a moment goes on where he was.
            Part=kept==device && Time.time<keptAt+6 ? keptPart : 0;
        }

        internal static void BeginBench(CampaignState state,string prefab,Vector3 where)
        {
            var me=PlayerHealth.LocalPlayer;
            if(On || !me) return;
            On=Bench=true;
            id=null;
            Piece=prefab;
            At=where;
            from=me.transform.position;
            hearts=me.CurrentHearts;
            strain=new CampaignRules.Strain(Random.Range(0,int.MaxValue));
            report=since=0;
            CampaignState.Loaded(state.Word(CampaignState.OnBench),out int mended);
            CampaignRules.Unpack(mended,out int done,out int polish,out int cracks);
            Done=done;
            Polish=polish;
            Cracks=cracks;
            again=false;
            pressed=0;
        }

        // The owner of the campaign knows better, but his answer is a moment old: small differences are left alone.
        static void Read(string word)
        {
            CampaignState.Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out int polish,out int cracks);
            if(done>=CampaignRules.Whole && Done<CampaignRules.Whole) Whole();
            else if(Mathf.Abs(done-Done)>9 || Steadies || Done>=CampaignRules.Whole && Time.time>MendedAt+1.2f) Done=done;
            if(Mathf.Abs(polish-Polish)>2 || Steadies) Polish=polish;
            Cracks=Mathf.Max(Cracks,cracks);
        }

        // Whoever wants to polish it takes hold once more. Nobody slips from the last percent into a crack.
        static void Whole()
        {
            Done=CampaignRules.Whole;
            MendedAt=Time.time;
            again=true;
            pressed=1; // and this press, however short it was, is none that takes it into his arms
        }

        // Every frame.
        internal static void Tick(CampaignState state)
        {
            if(weighs!=null) Weigh(state);
            if(!On) return;
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead || CampaignMenu.Open || !state.Live || (me.transform.position-from).sqrMagnitude>(CampaignStance.Taken && !CampaignStance.On ? .2f : 1.5f) ||
                Bench && me.CurrentHearts<hearts)
            {
                Keep();
                if(Bench) Leave(state);
                Stop();
                return;
            }
            hearts=me.CurrentHearts;
            Stand(state,me);
            if(Bench) { Work(state,me); return; }
            // A place that is on has been searched already. A gate or a line that is on is still broken, and has an answer of its own.
            if(!Input.GetKey(KeyCode.E) || then==null && state.On(id))
            {
                Keep();
                Stop();
                return;
            }
            Part=Mathf.Min(1,Part+Time.deltaTime/seconds);
            if(Time.time>=beat)
            {
                beat=Time.time+(cue=="bench_bolt" ? 1.9f : .8f); // three turns of the wrench are one sound
                if(cue!=CampaignSound.Surge) CampaignSound.At(cue,At,.8f,18); // That one is a single long breath, see CampaignSound.Toil.
            }
            if(Part<1) return;
            string done=id;
            var answer=then;
            kept=null;
            Stop();
            if(answer!=null) { answer(); return; }
            finished=done;
            state.Use(done,me.gameObject);
        }

        // Where he stands at the bench. Everything else he does from wherever he is.
        static void Stand(CampaignState state,PlayerHealth me)
        {
            if(!me.TryGetComponent<PlayerController>(out var legs)) return;
            if(!Input.GetKey(KeyCode.E)) CampaignStance.Release();
            else if(Bench || state.Bench && id==state.Bench.id || id=="hands/bench")
            {
                // Two stand side by side, the one who works on the left.
                float aside=Bench && Steadies ? .4f : Bench && state.Helper!=0 ? -.4f : 0;
                CampaignStance.Ask(legs,state.Scenery.BenchFoot(aside,out var aim),aim);
            }
            if(CampaignStance.On) from=me.transform.position;
        }

        static void Keep()
        {
            if(Bench || Part<=0) return;
            kept=id;
            keptPart=Part;
            keptAt=Time.time;
        }

        // What he has done until now is told, and that he is gone.
        static void Leave(CampaignState state) => state.Toil(slow,normal,hot,0,false,true);

        static void Work(CampaignState state,PlayerHealth me)
        {
            string word=state.Word(CampaignState.OnBench);
            // Sold, carried off by the wolf, or the current is gone.
            if(word.Length==0 || CampaignState.Loaded(word,out _)!=Piece || !state.Powered) { Leave(state); Stop(); return; }
            float dt=Time.deltaTime;
            bool key=Input.GetKey(KeyCode.E);
            if(!key) again=false;
            uint number=CampaignState.Number(me);
            bool steadies=state.Worker!=0 && state.Worker!=number;
            if(steadies!=Steadies)
            {
                Steadies=steadies;
                slow=normal=hot=0;
                // The other one has let go. Whoever only held the piece must not find himself at work with the key still down.
                if(!steadies) { Leave(state); Stop(); return; }
            }
            Read(word);
            since+=dt;
            if(Steadies)
            {
                Pushes=key;
                Tension=Mathf.MoveTowards(Tension,state.Level(CampaignState.Heat),dt*90);
                if(!key) { Leave(state); Stop(); return; }
                if(since<report) return;
                report=since+.4f;
                state.Toil(0,0,0,0,false,false);
                return;
            }
            // Of what is whole a short press means: give it to me. Whoever keeps the key down polishes.
            if(key) pressed=again ? 1 : pressed+dt;
            else
            {
                if(pressed>0 && pressed<.25f && Done>=CampaignRules.Whole) { Leave(state); Stop(); state.TakeOff(); return; }
                pressed=0;
            }
            Pushes=key && !again && strain.Numb<=0;
            if(Pushes)
            {
                float pace=CampaignRules.Pace(strain.Level);
                if(strain.Level<CampaignRules.Slack) slow+=dt;
                else if(strain.Level<CampaignRules.Taut) normal+=dt;
                else hot+=dt;
                if(Done>=CampaignRules.Whole) { if(strain.Level>=CampaignRules.Taut) Polish=Mathf.Min(CampaignRules.PolishFor(Piece),Polish+dt); }
                else if((Done=Mathf.Max(1,Done)+dt*pace/CampaignRules.WorkFor(Piece)*100)>=CampaignRules.Whole)
                {
                    Whole();
                    slow+=.1f; // his count and the owner's may be a hair apart
                    Send(state,false);
                    if(CampaignRules.PolishFor(Piece)==0) { Leave(state); Stop(); return; } // it is open, the hands come off by themselves
                }
            }
            bool cracks=strain.Step(dt,Pushes,state.Helper!=0);
            Tension=strain.Level;
            if(cracks)
            {
                CrackedAt=Time.time;
                Cracks++;
                Send(state,true);
                return;
            }
            if(since>=report) Send(state,false);
            if(key || Tension>0 || strain.Numb>0) return;
            Leave(state);
            Stop();
        }

        static void Send(CampaignState state,bool crack)
        {
            report=since+.4f;
            state.Toil(slow,normal,hot,Tension,crack,false);
            slow=normal=hot=0;
        }
    }
}
