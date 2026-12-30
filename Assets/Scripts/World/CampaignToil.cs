using UnityEngine;

namespace DebtHunt.World
{
    // Work of the hands of the player on this machine. Elsewhere he holds E to search, dig and mend. At the workbench he leans over the
    // piece and uses his hands: see CampaignMend. What comes of it is up to the owner of the campaign.
    internal static class CampaignToil
    {
        internal static bool On { get; private set; }
        internal static string Words { get; private set; }="";
        internal static float Part { get; private set; }     // 0 to 1 while E is held
        internal static Vector3 At { get; private set; }

        // At the workbench
        internal static bool Bench { get; private set; }     // he works on a piece, or holds it for a friend
        internal static bool Steadies { get; private set; }  // he only holds it for a friend
        internal static bool Close { get; private set; }     // his eyes are over the work, and his arms out of the picture
        internal static string Piece { get; private set; }
        internal static bool Installs { get; private set; }  // it is no piece but a machine that is bolted on
        internal static MendStage Stage => CampaignState.Active && CampaignState.Active.Scenery ? CampaignState.Active.Scenery.Mend : null;
        internal static MendJob Job => Bench && !Steadies && Stage is {Job: {mine: true}} s ? s.Job : null;
        internal static bool Pushes => Job is {pressed: true};
        internal static int Ended { get; private set; }=-9;  // the frame: the press that ends the work must not begin it again
        internal static float FinishedAt { get; private set; }=-9; // Time.time

        // For the self-test: hands that know the way, and how sure they are (1 sure, 0 clumsy).
        internal static bool Pilot;
        internal static float Sure=1,Speed=.55f;

        internal static bool Surges => On && cue==CampaignSound.Surge;

        static string id,cue,finished,kept;
        static System.Action then;
        static float seconds,beat,keptPart,keptAt,report,said,waits,glance;
        static int hearts;
        static bool fresh,down,loud,acted,slipped;
        static Vector3 from;
        static Vector2 hand;
        internal static Vector2 Hand => hand;               // on the board of the stage, also between two steps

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
            FinishedAt=-9;
        }

        static void Stop()
        {
            if(Bench && PlayerHealth.LocalPlayer && PlayerHealth.LocalPlayer.TryGetComponent<PlayerController>(out var legs) && legs.Eyes) legs.Eyes.Work=null;
            if(Bench) Ended=Time.frameCount;
            On=Bench=Steadies=Close=Installs=false;
            CampaignStance.Forget();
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

        internal static void BeginBench(CampaignState state,string prefab,Vector3 where,bool machine=false)
        {
            var me=PlayerHealth.LocalPlayer;
            if(On || !me) return;
            On=Bench=true;
            Installs=machine;
            id=null;
            Piece=prefab;
            At=where;
            from=me.transform.position;
            hearts=me.CurrentHearts;
            fresh=true;             // the press that has begun it does not end it
            down=loud=acted=slipped=false;
            report=said=waits=glance=0;
            hand=new Vector2(.02f,-.03f);
            state.MendBegin(machine ? prefab : "");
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
            if(!Bench && !Input.GetKey(KeyCode.E)) CampaignStance.Release();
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
        static void Leave(CampaignState state) => state.MendEnds();

        static void Work(CampaignState state,PlayerHealth me)
        {
            float dt=Time.deltaTime;
            uint number=CampaignState.Number(me);
            bool steadies=state.Worker!=0 && state.Worker!=number;
            if(!me.TryGetComponent<PlayerController>(out var legs)) return;
            bool ends=!fresh && Input.GetKeyDown(KeyCode.E) || legs.Steers;
            fresh=false;
            if(steadies!=Steadies)
            {
                // The other one has let go. Whoever only held the piece must not find himself at work.
                if(Steadies) ends=true;
                Steadies=steadies;
            }
            if(Steadies)
            {
                Close=false;
                if(ends) { Leave(state); Stop(); return; }
                if((said-=dt)>0) return;
                said=.4f;
                state.MendSteady();
                return;
            }
            var job=Job;
            // Sold, carried off by the wolf, the current gone, or somebody else was quicker.
            bool there=Installs ? state.Installs==Piece || job==null : CampaignState.Loaded(state.Word(CampaignState.OnBench),out _)==Piece;
            if(state.Worker==number || job!=null) waits=0; else waits+=dt;
            if(job!=null && job.Done && Stage.DoneFor>(state.MendOver ? 1.5f : 6)) ends=true;
            if(ends || !there && !(job is {Done: true}) || !state.Powered && !Installs || waits>1.5f) { Leave(state); Stop(); return; }
            if(job==null) return;

            // The right button lifts his head: he may look round while he works.
            bool looks=Input.GetMouseButton(1) && !Pilot;
            Close=!looks;
            legs.Eyes.Work=looks ? null : Stage.Eye(CampaignProfile.Fov);
            float wide=job is MendTune {Wide: true} ? 2.4f : 1;
            Vector2 before=hand;
            var h=new MendHand {dt=dt,room=job.step.room*(state.Helper!=0 ? CampaignRules.Steadied : 1)};
            if(Pilot && !job.Done)
            {
                job.Pilot(out var to,out bool press,out h.wheel);
                // Nobody's hand is a ruler.
                float t=Time.time;
                var stray=new Vector2(Mathf.PerlinNoise(t*3.1f,.5f)-.5f,Mathf.PerlinNoise(.5f,t*2.7f)-.5f)*(.022f*(1-Sure));
                hand=Vector2.MoveTowards(hand,to+stray,dt*Speed*(job.step.chore is CampaignRules.Chore.Weld or CampaignRules.Chore.Solder && press ? .11f : 1));
                h.held=press;
            }
            else if(!looks && (Cursor.lockState==CursorLockMode.Locked || CampaignKeys.On))
            {
                hand+=new Vector2(Input.GetAxis("Mouse X"),Input.GetAxis("Mouse Y"))*(.0105f*PlayerController.LookScale*wide);
                h.held=Input.GetMouseButton(0);
                float roll=Input.GetAxis("Mouse ScrollWheel");
                h.wheel=roll>.01f ? 1 : roll<-.01f ? -1 : Input.GetKeyDown(KeyCode.R) ? 1 : 0;
            }
            hand=new Vector2(Mathf.Clamp(hand.x,-MendJob.Half,MendJob.Half),Mathf.Clamp(hand.y,-MendJob.High,MendJob.High));
            h.at=hand;
            h.move=hand-before;
            h.down=h.held && !down;
            h.up=!h.held && down;
            down=h.held;
            if(!job.Done && dt>0)
            {
                float mistakes=job.v[0];
                job.Work(h);
                slipped|=job.v[0]>mistakes;
                loud|=job.loud;
                acted|=job.acted;
                job.loud=job.acted=false;
                if(job.Done) { FinishedAt=Time.time; Send(state); said=0; }
            }
            if((report-=dt)<=0) Send(state);
            // Told again until the owner has taken it: he may think that nobody is that quick.
            if(!job.Done || state.MendOver || (said-=dt)>0) return;
            said=.35f;
            state.MendDone(Stage.Index,job.fault);
        }

        static void Send(CampaignState state)
        {
            report=.1f;
            state.MendTell(Stage.Index,Stage.Report(),Job.pointer,(byte)Job.tool,Job.pressed,loud,acted,slipped);
            loud=acted=slipped=false;
        }
    }
}
