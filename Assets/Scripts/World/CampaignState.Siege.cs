using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Random=UnityEngine.Random;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // The night comes in acts: a sign at a gate, claws on the wire, the gate, the best thing in the cabin. This is the director: it says
    // what comes next, CampaignHunt and WerewolfAI do it. What people can do against it is in CampaignState.Hold.cs.
    // What everybody has to know of an act are shared levels. A guest who comes late sees them, and a saved game goes on in the middle.
    public sealed partial class CampaignState
    {
        // Act: 0 none, 1 sign, 2 wire, 3 torn, 4 door, 5 inside. ActGate: which gate of the fence, from 0. The second wolf of the
        // nights 3 and 6 has act2 and act2/gate. It comes quietly, so the screen should keep quiet about it, too.
        internal const string Act="act",ActGate="act/gate",Act2="act2",Act2Gate="act2/gate",Line="line",Surged="surged",Gate="gate/",
            Wrecked="bench/wrecked",Took="took";
        const string Wreck="wreck",Nothing="nothing";    // errands that are no thing
        // On(GateId(n)): torn, open until somebody mends it.
        static readonly string[] gateIds={Gate+0,Gate+1,Gate+2,Gate+3,Gate+4,Gate+5,Gate+6,Gate+7,Gate+8,Gate+9,Gate+10,Gate+11};
        internal static string GateId(int gate) => gateIds[gate];

        const int Idle=0,Sign=1,Wire=2,Torn=3,AtDoor=4,Inside=5,Hunting=9;
        sealed class Raid
        {
            internal string act,at;
            internal bool loud;
            internal WerewolfAI wolf;
            internal int phase,gate,touches,held,rounds,step;
            internal bool line,listens,carrying,dazed;
            internal float clock,touchAt,lamp,waits,health,shy,look;
            internal string word;
            internal Vector3 thing;
        }
        readonly Raid[] raids={new() {act=Act,at=ActGate,loud=true},new() {act=Act2,at=Act2Gate}};

        int planned,begun,visits,lastGate=-1;    // acts of tonight, those that have begun, those at the cabin, and where the last one was
        float rest,owed,loud;                    // seconds until the next act, seconds of loud work during this one, loud work after the last one
        bool stolen;                             // One act, one thing.

        // Fence and bench have current.
        internal bool Powered => On(Power) && !On(Line);
        // He is through, or there is nothing to get through. Between the acts the yard has its peace.
        internal bool Breached => raids[0].phase is >=Torn and <Hunting || raids[1].phase is >=Torn and <Hunting;
        internal bool AnyTorn
        {
            get
            {
                for(int i=0;i<scenery.Gates.Count;i++) if(On(GateId(i))) return true;
                return false;
            }
        }
        // For everybody: he stands at the door of the cabin and works on it.
        internal bool DoorUnderAttack => (int)Level(Act)==AtDoor || (int)Level(Act2)==AtDoor;

        // Fuel, for the screen. In the middle of a night only what is still to come.
        internal int TonightNeeds
        {
            get
            {
                if(!clock) return 0;
                int all=Rules.NightFuel(clock.CurrentDay);
                return clock.IsNight ? Mathf.CeilToInt(all*(1-clock.PhaseProgress)) : all;
            }
        }

        // Loud work at night: the next visit comes that much sooner. Server or solo.
        internal void Hot(float seconds)
        {
            if(!ownsCampaign || !clock.IsNight || seconds<=0) return;
            stirred=Time.time;
            if(raids[0].phase!=Idle || raids[1].phase!=Idle) { owed+=seconds; return; }
            if(begun<planned) { rest-=seconds; return; }
            if((loud+=seconds)<Rules.LoudCalls) return;
            loud=0;
            planned++;
            rest=0;
        }

        // --- dusk, save, dawn ------------------------------------------------------------------------------

        void SiegeAtDusk(int day,bool fed)
        {
            planned=fed ? Mathf.Max(1,Rules.Acts(day)-1) : Rules.Acts(day);
            rest=Rules.FirstSign(day)*(fed ? 2 : 1);
            begun=visits=0;
            owed=loud=0;
            foreach(var raid in raids) Clear(raid);
            SetLevel(Surged,0);
            SetWord(Took,"");
        }

        void Clear(Raid raid)
        {
            raid.phase=Idle;
            raid.line=raid.listens=raid.carrying=raid.dazed=false;
            raid.word=null;
            SetLevel(raid.act,0);
        }

        // Called by CampaignHunt when the light comes, after the wolf has got away with what it held.
        internal void SiegeAtDawn()
        {
            foreach(var raid in raids) Clear(raid);
            if(data.stolen.Length==0) return;
            var bed=hunt.Lair;
            int n=0;
            foreach(string word in data.stolen.Split(';'))
            {
                float turn=(40+n*55)*Mathf.Deg2Rad,far=2.2f+n/6*.9f;
                Put(word,bed+new Vector3(Mathf.Sin(turn)*far,.3f,Mathf.Cos(turn)*far));
                n++;
            }
            data.stolen="";
            dirty=true;
        }

        // The site where the goods still there are worth the most, decided once in the morning.
        internal const string BedChoice="bed/site",BedDay="bed/day";
        internal int SiteOfBed(int day)
        {
            if((int)Level(BedDay)==day) return (int)Level(BedChoice);
            int best=0;
            if(day>=3)
                for(int i=1;i<=BigSites;i++)
                    if(ValueLeft(i)>(best==0 ? 0 : ValueLeft(best)) && Road(i)<Rules.DayLength(day)*2.4f) best=i;
            SetLevel(BedDay,day);
            SetLevel(BedChoice,best);
            return best;
        }

        static string F(float v) => v.ToString("0.#",CultureInfo.InvariantCulture);
        // Quitting is no way out: the act, its second and what it holds in its jaws are written down.
        void KeepSiege()
        {
            data.siege="";
            if(!clock.IsNight) return;
            string text=$"{planned};{begun};{visits};{lastGate};{F(rest)};{F(owed)};{F(loud)};{(stolen ? 1 : 0)}";
            foreach(var r in raids)
                text+=$"|{(r.carrying ? Idle : r.phase)};{r.gate};{r.touches};{r.held};{r.rounds};{F(r.clock)};{F(r.touchAt)};{(r.line ? 1 : 0)}";
            foreach(var r in raids) if(r.carrying && r.word!=null) text+="|"+r.word.Replace('|','/');
            data.siege=text;
        }

        // False: there is nothing to go on with.
        void RestoreSiege()
        {
            string text=data.siege;
            if(string.IsNullOrEmpty(text)) { SiegeAtDusk(clock.CurrentDay,FedTonight); begun=clock.PhaseProgress>.5f ? planned : 0; return; }
            var parts=text.Split('|');
            float[] N(string s) => Array.ConvertAll(s.Split(';'),x=>float.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out float v) ? v : 0);
            var all=N(parts[0]);
            if(all.Length<8 || parts.Length<3) { SiegeAtDusk(clock.CurrentDay,FedTonight); return; }
            planned=(int)all[0]; begun=(int)all[1]; visits=(int)all[2]; lastGate=(int)all[3]; rest=all[4]; owed=all[5]; loud=all[6]; stolen=all[7]>0;
            for(int i=0;i<2;i++)
            {
                var r=raids[i];
                var v=N(parts[i+1]);
                Clear(r);
                r.wolf=hunt.At(i);
                if(v.Length<8 || v[0]==Idle || !r.wolf || v[1]>=scenery.Gates.Count) continue;
                r.gate=(int)v[1]; r.touches=(int)v[2]; r.held=(int)v[3]; r.rounds=(int)v[4]; r.clock=v[5]; r.touchAt=v[6]; r.line=v[7]>0;
                r.health=float.NegativeInfinity;
                r.waits=r.shy=r.lamp=0;
                r.step=0;
                Phase(r,(int)v[0]);
            }
            for(int i=3;i<parts.Length;i++) Lost(parts[i].Replace('/','|'));
        }

        void Phase(Raid raid,int phase)
        {
            raid.phase=phase;
            SetLevel(raid.at,raid.gate);
            SetLevel(raid.act,phase==Hunting ? 0 : phase);
        }

        // --- every frame -------------------------------------------------------------------------------------

        void TickSiege(float dt)
        {
            if(!clock.IsNight || clock.IsPermanentNight || game.CurrentRunState!=GameManager.RunState.Playing || !hunt.Ready) return;
            Stirring();
            hunt.Sitters();
            float left=clock.PhaseTimeRemaining;
            foreach(var raid in raids)
                if(raid.phase!=Idle) Step(raid,dt);
            // Those outside kept it busy. The cabin still gets its visit.
            bool due=visits==0 && left<Rules.LastCall && left>25;
            if(due) foreach(var raid in raids) if(raid.phase==Hunting && !raid.wolf.IsChasingPlayer) Clear(raid);
            if(raids[0].phase!=Idle || raids[1].phase!=Idle) return;
            rest-=dt;
            if(!due && (rest>0 || begun>=planned || left<30)) return;
            Begin(due);
        }

        void Begin(bool cabin)
        {
            begun++;
            var first=hunt.Awake(null);
            if(!first) { begun=planned; rest=0; return; } // Beaten, all of them. The night is won.
            var second=hunt.Awake(first);
            PlayerHealth outside=null;
            bool home=false;
            float far=0;
            foreach(var p in players.Values)
            {
                if(!p || !p.TryGetComponent<PlayerHealth>(out var who) || who.IsDead) continue;
                float d=Vector3.ProjectOnPlane(p.transform.position-Home.transform.position,Vector3.up).magnitude;
                if(d<scenery.Ring+4) home=true;
                else if(d>far) { far=d; outside=who; }
            }
            stolen=false;
            bool follows=!cabin && outside && (home ? Rules.Rule(clock.CurrentDay)==NightRule.Loner && Random.value<.5f : Random.value<Rules.Follows);
            if(follows) Follow(raids[0],first,outside);
            else Attack(raids[0],first,-1);
            if(second) Attack(raids[1],second,follows ? -1 : raids[0].gate);
            if(!follows || second) visits++;
        }

        void Reset(Raid raid,WerewolfAI wolf)
        {
            raid.wolf=wolf;
            raid.touches=raid.held=raid.rounds=raid.step=0;
            raid.clock=raid.lamp=raid.waits=raid.shy=raid.look=0;
            raid.line=raid.listens=raid.carrying=raid.dazed=false;
            raid.word=null;
            raid.health=wolf.CurrentHealth;
        }

        void Follow(Raid raid,WerewolfAI wolf,PlayerHealth who)
        {
            Reset(raid,wolf);
            Phase(raid,Hunting);
            hunt.Bring(wolf,who.transform.position,60,95);
            hunt.Tell(wolf,who.transform.position,0);
        }

        void Attack(Raid raid,WerewolfAI wolf,int taken)
        {
            Reset(raid,wolf);
            raid.gate=OtherGate(lastGate,taken);
            raid.touchAt=raid.loud ? Rules.TouchFirst : Rules.QuietTouch;
            raid.listens=Rules.Rule(clock.CurrentDay)==NightRule.Hearing && !Powered;
            if(raid.loud || taken<0) lastGate=raid.gate;
            Phase(raid,Sign);
            var front=hunt.Front(raid.gate);
            hunt.Bring(wolf,front,40,60);
            wolf.Prowl(front);
            if(raid.loud) Signal(raid.gate);
        }

        void Signal(int gate) => Sound("crows",scenery.Gates[gate].position+Vector3.up*7,1,130);

        // Never the same one twice running, and not where the other one stands, as long as there are enough of them.
        int OtherGate(int last,int taken)
        {
            int n=scenery.Gates.Count;
            if(n<2) return 0;
            int pick=Random.Range(0,n);
            for(int i=0;i<n;i++)
            {
                int g=(pick+i)%n;
                if(g!=last && g!=taken) return g;
            }
            for(int i=0;i<n;i++) if((pick+i)%n!=taken) return (pick+i)%n;
            return pick;
        }

        // --- one act ------------------------------------------------------------------------------------------

        void Step(Raid raid,float dt)
        {
            var wolf=raid.wolf;
            if(!wolf || !wolf.IsActiveInWorld || wolf.Beaten || wolf.IsAsleep) { Finish(raid,false); return; }
            float health=wolf.CurrentHealth;
            if(health<raid.health-.5f) { Finish(raid,true); return; } // A wound is enough for this time.
            raid.health=health;
            switch(wolf.CurrentState)
            {
                // Its own leap at the wire is not one of these.
                case WerewolfState.Stunned: raid.dazed=true; return;
                case WerewolfState.RetreatAfterHit: Finish(raid,false); return; // One bite, or a fire in its face.
                case WerewolfState.Chase: case WerewolfState.Alert: case WerewolfState.Stalking: case WerewolfState.Lured: case WerewolfState.Howling: return;
            }
            raid.clock+=dt;
            if(raid.phase==Hunting) { if(raid.clock>Rules.HuntsFor) Finish(raid,false); return; }
            if(raid.carrying)
            {
                if(wolf.InJaws.Length==0 && wolf.CurrentState is not WerewolfState.Seizing) Finish(raid,false);
                return;
            }
            // A flare or a trap. At the wire it loses this touch, inside the fence it has had enough.
            if(raid.dazed)
            {
                raid.dazed=false;
                if(raid.phase>=Torn) { Finish(raid,true); return; }
                LetGo(raid);
                if(raid.phase==Idle) return;
            }
            if(raid.phase==Sign) StepSign(raid,dt);
            else if(raid.phase==Wire) StepWire(raid,dt);
            else StepYard(raid,dt);
        }

        void StepSign(Raid raid,float dt)
        {
            if(raid.listens && raid.step>0) { Listens(raid,dt); return; }
            var front=hunt.Front(raid.gate);
            raid.wolf.Prowl(front);
            if(raid.clock<Rules.TouchFirst) return;
            if(!raid.wolf.Reached(front,3.5f) && raid.waits<25)
            {
                raid.clock=Rules.TouchFirst;
                raid.waits+=dt;
                if(raid.waits>10) hunt.Bring(raid.wolf,front,40,60);
                return;
            }
            if(raid.listens && !Powered) { raid.step=1; raid.waits=0; return; }
            if(!Powered || On(GateId(raid.gate))) { Enter(raid); return; }
            Phase(raid,Wire);
        }

        void StepWire(Raid raid,float dt)
        {
            if(!Powered || On(GateId(raid.gate))) { Enter(raid); return; }
            var wolf=raid.wolf;
            bool stands=wolf.CurrentState is WerewolfState.Prowling or WerewolfState.Patrol;
            if(stands) wolf.Prowl(hunt.Front(raid.gate,raid.shy>0 ? 13 : 6));
            raid.shy-=dt;
            raid.lamp=stands && raid.shy<=0 && InItsEyes(wolf) ? raid.lamp+dt : Mathf.Max(0,raid.lamp-dt);
            if(raid.lamp>=Rules.LampHold) { LetGo(raid); return; }
            if(raid.clock<raid.touchAt) return;
            if(raid.touches<(raid.loud ? Rules.Touches : 1))
            {
                if(!wolf.Touch(hunt.WireAt(raid.gate))) return;
                raid.touches++;
                raid.touchAt=raid.clock+Rules.TouchEvery;
                return;
            }
            if(!stands) return;
            Tear(raid.gate);
            Enter(raid);
        }

        // It lets this touch go. After two it tries the next gate, and after two gates it has enough.
        void LetGo(Raid raid)
        {
            raid.lamp=0;
            raid.shy=3;
            raid.touchAt=raid.clock+Rules.TouchEvery;
            Sound("snarl",raid.wolf.transform.position+Vector3.up*1.4f,.8f,45);
            if(++raid.held<Rules.LampTurns) return;
            int next=OtherGate(raid.gate,raids[raid.loud ? 1 : 0].phase!=Idle ? raids[raid.loud ? 1 : 0].gate : -1);
            if(++raid.rounds>=Rules.LampRounds || next==raid.gate) { Finish(raid,true); return; }
            raid.held=raid.touches=0;
            raid.gate=next;
            if(raid.loud) lastGate=next;
            raid.clock=raid.shy=raid.waits=0;
            raid.touchAt=Rules.TouchFirst;
            Phase(raid,Sign);
            if(raid.loud) Signal(next);
        }

        internal void Tear(int gate)
        {
            if(On(GateId(gate))) return;
            SetLevel(GateId(gate),1);
            hunt.Fence();
            Sound(Cue("post_snap","door_break"),scenery.Gates[gate].position+Vector3.up,1,90);
            NoiseSystem.EmitNoise(scenery.Gates[gate].position,20,"ElectricFenceRepel");
        }

        void Enter(Raid raid)
        {
            raid.clock=Mathf.Max(raid.clock,Rules.TearAt);
            raid.waits=raid.look=0;
            raid.listens=false;
            // Every second visit begins with the line.
            raid.line=raid.loud && Powered && visits%2==0;
            Phase(raid,Torn);
        }

        void StepYard(Raid raid,float dt)
        {
            var wolf=raid.wolf;
            var door=HomeDoor;
            if(raid.line)
            {
                var spot=hunt.LineAt;
                raid.waits+=dt;
                if(Powered && raid.waits<14)
                {
                    wolf.Prowl(spot);
                    if(!wolf.Reached(spot,2.2f)) return;
                    BiteLine();
                }
                raid.line=false;
                raid.waits=0;
            }
            // One act, one thing. The second one looks for people meanwhile and takes over when the first one was stopped.
            var other=raids[raid.loud ? 1 : 0];
            if(stolen) { Finish(raid,false); return; }
            if(!raid.loud && other.phase is >=Torn and <Hunting && other.wolf) { wolf.Prowl(hunt.Yard(raid.gate)); return; }
            if(door && wolf.Breaks(door)) 
            {
                if(raid.phase!=AtDoor)
                {
                    // Before the first blow the claws go over the planks: now it is at the door.
                    Phase(raid,AtDoor);
                    Sound("claws_wall",door.transform.position+Vector3.up*1.3f,1,45);
                }
                return;
            }
            if(raid.phase!=Inside && Indoors(wolf.transform.position)) Phase(raid,Inside);
            else if(raid.phase==AtDoor && !door.opened) Phase(raid,Torn);
            if(wolf.CurrentState==WerewolfState.Seizing) return;
            // Things are sold, carried in and thrown about while it is on its way.
            if((raid.look-=dt)<=0)
            {
                raid.look=1;
                raid.word=Prize(out raid.thing);
            }
            wolf.Fetch(raid.thing,raid.word);
            // It does not get there. That is no reason to stand in the yard until dawn.
            if((raid.waits+=dt)>35) Finish(raid,false);
        }

        // The best heavy piece, else a fuel can, else the bench gets it.
        string Prize(out Vector3 at)
        {
            if(Best(out string word,out at,out _)) return word;
            foreach(var item in LootItem.All)
                if(item is CanisterItem && !item.IsInInventory && Fenced(item.transform.position)) { at=item.transform.position; return item.Prefab; }
            at=devices.TryGetValue(Home.Socket("sale"),out var bench) ? bench.transform.position : Home.transform.position;
            return On(Wrecked) ? Nothing : Wreck;
        }

        void BiteLine()
        {
            SetLevel(Line,1);
            Switch(false,Cue("line_bitten","choke"));
            Say("It has bitten through the fuel line. The current is gone until somebody mends it.",8);
        }

        void Finish(Raid raid,bool thrownOff)
        {
            var wolf=raid.wolf;
            Clear(raid);
            if(wolf && wolf.IsActiveInWorld && !wolf.Beaten)
            {
                // Shut in with us: it goes out the way it would have come.
                bool inside=Fenced(wolf.transform.position);
                if(inside && Powered && !AnyTorn) Tear(raid.gate);
                if(thrownOff) wolf.Startle(Home.transform.position);
                else wolf.Release();
            }
            if(raids[0].phase!=Idle || raids[1].phase!=Idle) return;
            float quiet=Rules.QuietAfter(clock.CurrentDay);
            rest=Mathf.Max(8,quiet-owed);
            owed=0;
        }

        // --- night 4: it hears ------------------------------------------------------------------------------------

        readonly Dictionary<PlayerController,Vector3> stood=new();
        float stirred=-99,stirBeat;
        // Somebody at home walks about. On hands and knees nobody hears him.
        void Stirring()
        {
            if((stirBeat-=Time.deltaTime)>0) return;
            stirBeat=.5f;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead) continue;
                var now=p.transform.position;
                if(stood.TryGetValue(p,out var then) && (now-then).sqrMagnitude>1.2f*1.2f && (now-then).sqrMagnitude<49 && AtHome(now)) stirred=Time.time;
                stood[p]=now;
            }
        }

        // No current and nobody moves: through the yard, three times it stands and listens, and out again.
        void Listens(Raid raid,float dt)
        {
            if(Powered || Time.time-stirred<1) { Enter(raid); return; }
            var spot=hunt.Yard(raid.gate,raid.step-1);
            raid.wolf.Prowl(spot);
            raid.waits+=dt;
            if(!raid.wolf.Reached(spot,1.5f) && raid.waits<14) return;
            if((raid.shy+=dt)<4) return;
            raid.shy=raid.waits=0;
            if(++raid.step>3) Finish(raid,false);
        }

        // --- what it takes -----------------------------------------------------------------------------------------------

        Raid RaidOf(WerewolfAI wolf) => raids[0].wolf==wolf && raids[0].phase!=Idle ? raids[0] : raids[1].wolf==wolf && raids[1].phase!=Idle ? raids[1] : null;

        // Its teeth close on it.
        internal bool Seized(WerewolfAI wolf,string word)
        {
            var raid=RaidOf(wolf);
            if(raid==null) return false;
            if(word==Wreck)
            {
                SetLevel(Wrecked,1);
                Sound("crate",raid.thing+Vector3.up*.8f,1,50);
                Say("It has wrecked the bench. The machines are still in place.",8);
            }
            if(word is Wreck or Nothing) { stolen=true; return false; }
            if(stolen || !Remove(word,raid.thing)) { raid.look=0; return false; }
            stolen=true;
            raid.carrying=true;
            raid.word=word;
            if(Powered && !AnyTorn) Tear(raid.gate);
            Sound(Cue("drag","container"),raid.thing+Vector3.up*.4f,1,40);
            Say($"It has {Named(Loaded(word,out _))}. Hurt it, and it lets go.",6);
            wolf.CarryOff(hunt.Front(raid.gate,85));
            dirty=true;
            return true;
        }

        void Lost(string word)
        {
            data.stolen+=(data.stolen.Length>0 ? ";" : "")+word;
            string took=Word(Took);
            SetWord(Took,took.Length>0 ? took+";"+word : word);
            dirty=true;
        }

        internal void GotAway(WerewolfAI wolf,string word)
        {
            if(string.IsNullOrEmpty(word)) return;
            Lost(word);
            Say($"It got away with {Named(Loaded(word,out _))}. Whatever it takes lies beside its bed in the morning.",8);
            if(RaidOf(wolf) is Raid raid) Finish(raid,false);
        }

        internal void Dropped(WerewolfAI wolf,string word,Vector3 at)
        {
            Put(word,at);
            Say($"It dropped {Named(Loaded(word,out _))}.",6);
            if(RaidOf(wolf) is Raid raid) Finish(raid,true);
        }

        // --- a night that nobody sees the end of ----------------------------------------------------------------------------

        // Everybody here is dead and the hours until dawn are skipped: the acts still to come take their things, the engine drinks what
        // it needs. Comes back with the words of what is gone. Whoever calls this lets the dawn come right after it.
        internal List<string> PlayOutNight()
        {
            var gone=new List<string>();
            if(!ownsCampaign || !clock.IsNight || clock.IsPermanentNight) return gone;
            float left=clock.PhaseTimeRemaining,use=Rules.FuelPerSecond;
            int still=hunt.Awake(null) ? Mathf.Max(visits==0 ? 1 : 0,planned-begun) : 0;
            foreach(var raid in raids)
            {
                bool running=raid.phase is >Idle and <Hunting;
                if(running && raid.carrying) { Lost(raid.word); gone.Add(raid.word); }
                else if(running && raid.loud && !stolen) still++;
                raid.carrying=false;
                if(raid.phase!=Idle && raid.wolf) raid.wolf.Forget();
                Clear(raid);
            }
            still=Mathf.Min(still,Mathf.CeilToInt(left/Rules.ActLength));
            for(int i=0;i<still;i++)
            {
                float span=Mathf.Min(left,Rules.ActLength);
                left-=span;
                visits++;
                Burn(On(Power) ? span*use+Rules.Touches*Rules.TouchFuel : 0);
                if(Powered)
                {
                    Tear(lastGate=OtherGate(lastGate,-1));
                    if(visits%2==0) BiteLine();
                }
                string word=Prize(out var at);
                if(Indoors(at) && HomeDoor is WorldDevice door && !On(door.id+"/broken")) BreakDoor(door);
                if(word==Wreck) SetLevel(Wrecked,1);
                else if(word!=Nothing && Remove(word,at)) { Lost(word); gone.Add(word); }
            }
            if(On(Power)) Burn(left*use);
            begun=planned;
            dirty=true;
            return gone;
        }

        // Out of the tank. At zero the engine dies.
        internal void Burn(float amount)
        {
            if(amount<=0) return;
            fuel=Mathf.Max(0,fuel-amount);
            SetLevel(Fuel,Mathf.Ceil(fuel));
            if(fuel>0 || !On(Power)) return;
            Switch(false);
            Say("The generator has died. The fence is dead, too.",9);
        }

        // Sounds that are still being made have an older one that stands in for them.
        internal static string Cue(string cue,string until) => CampaignKit.Clips(cue).Length>0 ? cue : until;
    }
}
