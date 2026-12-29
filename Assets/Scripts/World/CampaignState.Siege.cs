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
            Wrecked="bench/wrecked",Took="took",Smashed="broke",GoneTonight="act/gone"; // GoneTonight: tonight nothing comes any more, unless somebody calls it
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
            internal int phase,gate,touches,held,step;
            internal bool line,listens,carrying,dazed,fled,back,runs;
            internal float clock,touchAt,lamp,waits,health,shy,look,aside,paces,stands;
            internal Vector3 stood;
            internal bool yard,signed,work; // work: it has come for the noise of the bench
            internal string word;
            internal Vector3 thing;
            internal LootItem fallen; // what it has knocked out of somebody's arms
        }
        readonly Raid[] raids={new() {act=Act,at=ActGate,loud=true},new() {act=Act2,at=Act2Gate}};

        int planned,begun,visits,lastGate=-1;    // acts of tonight, those that have begun, those at the cabin, and where the last one was
        float busy;                              // seconds the wolf has kept an act waiting
        float rest,owed,loud;                    // seconds until the next act, seconds of loud work during this one, loud work after the last one
        int extras;                              // visits because nobody answered
        int main,mains;                          // acts that lie over the night by the clock, and those of them that have begun
        bool presses;                            // the next one has no hour: nobody answered the last one, or loud work has called it
        float breath;                            // so long nothing may call the next one
        bool answered;                           // somebody did something against this act
        bool stolen;                             // One act, one thing.
        int again;                               // how often it has come back in this act, because there are several of us and nobody did anything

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
                // The last morning has no evening. Who stays for the wolf gets a night that no tank is measured for.
                if(!clock || NoFenceTonight || clock.CurrentDay>=Rules.LastMorning && !clock.IsNight) return 0;
                int all=Rules.NightFuel(clock.CurrentDay,Signed);
                return clock.IsNight ? Mathf.CeilToInt(all*(1-clock.PhaseProgress)) : all;
            }
        }

        // Loud work at night: the next visit comes that much sooner. Server or solo.
        internal void Hot(float seconds)
        {
            if(!ownsCampaign || !clock.IsNight || seconds<=0) return;
            stirred=Time.time;
            if(raids[0].phase!=Idle || raids[1].phase!=Idle) { owed+=seconds; return; }
            if(HotCallsBack(seconds)) return;
            if(begun<planned) { rest=Mathf.Max(rest-seconds,breath); return; }
            if((loud+=seconds)<Rules.LoudCalls) return;
            loud=0;
            planned++;
            presses=true;
            rest=0;
            SetLevel(GoneTonight,0);
        }

        // --- dusk, save, dawn ------------------------------------------------------------------------------

        void SiegeAtDusk(int day,bool fed)
        {
            int home=HeavyAtHome,acts=Rules.Acts(day,home);
            planned=fed ? Mathf.Max(1,acts-1) : acts;
            if(home>Rules.RichHome) Soon(18,"It smells what you keep.",6);
            extras=0;
            answered=false;
            main=planned;
            presses=false;
            begun=visits=again=mains=0;
            rest=Hour(0,fed);
            breath=0;
            SetLevel(GoneTonight,0);
            ebbs=false;
            owed=loud=heat=0;
            foreach(var raid in raids) Clear(raid);
            SetLevel(Surged,0);
            SetWord(Took,"");
            SetWord(Smashed,"");
            SetWord(TookOut,"");
            beyond.Clear();
        }

        float NightTime => Rules.NightLength(clock.CurrentDay,Signed);
        // Seconds after dusk at which act k comes, the first one is 0.
        float Hour(int k,bool fed)
        {
            int day=clock.CurrentDay;
            double roll=new System.Random(Dealing(21,day*16+k)).NextDouble()*2-1;
            return Rules.SignAt(k,main,Rules.FirstSign(day)*(fed ? 2 : 1),NightTime,roll);
        }

        // What everything heavy inside the fence, on the cart and on the bench would bring as it stands.
        int HeavyAtHome
        {
            get
            {
                int sum=0;
                void Add(string prefab,int mended) { if(Rules.Heavy(prefab)) sum+=Rules.Worth(prefab,mended); }
                foreach(var item in LootItem.All)
                    if(item && (Fenced(item.transform.position) || !item.IsInInventory && PutOut(item.mended,item.transform.position))) Add(item.Prefab,item.mended);
                if(CartHome) foreach(string load in cargo) Add(Loaded(load,out int m),m);
                else foreach(string load in cargo) if(Loaded(load,out int m) is var prefab && PutOut(m,scenery.Cart.position)) Add(prefab,m);
                string bench=Word("bench");
                if(bench.Length>0) Add(Loaded(bench,out int done),done);
                return sum;
            }
        }

        // Mended and yet outside the fence, close by: somebody has put it out so that the wolf finds nothing at home.
        // What is still as it was found is safe out there, a cart may be left on the way.
        const float OutBy=80,OutWatched=25;
        bool PutOut(int mended,Vector3 at) => Rules.WorkState(mended)!=0 && !Fenced(at) && Vector3.ProjectOnPlane(at-Home.transform.position,Vector3.up).sqrMagnitude<OutBy*OutBy;

        // For every visit of the night one of those, two at most. Whoever stands beside them keeps them.
        void TakesPutOut()
        {
            int n=clock.CurrentDay>2 || data.tier>1 ? Mathf.Min(visits,2) : 0;
            string all="";
            bool offCart=false;
            for(;n>0;n--)
            {
                string word=null;
                bool load=false;
                var at=Vector3.zero;
                int best=0;
                void Look(string prefab,int mended,Vector3 where,bool onCart)
                {
                    int worth=Rules.Heavy(prefab) && PutOut(mended,where) ? Rules.Worth(prefab,mended) : 0;
                    if(worth<=best) return;
                    foreach(var p in players.Values) if(p && !p.GetComponent<PlayerHealth>().IsDead && (p.transform.position-where).sqrMagnitude<OutWatched*OutWatched) return;
                    best=worth;
                    word=Written(prefab,mended);
                    at=where;
                    load=onCart;
                }
                foreach(var item in LootItem.All) if(item && !item.IsInInventory) Look(item.Prefab,item.mended,item.transform.position,false);
                foreach(string one in cargo) Look(Loaded(one,out int m),m,scenery.Cart.position,true);
                if(word==null || !Remove(word,at)) break;
                Lost(word);
                all+=(all.Length>0 ? ";" : "")+word;
                offCart|=load;
            }
            if(all.Length==0) return;
            string what=Things(all);
            SetWord(TookOut,(offCart ? "It found the cart outside the fence. " : "It found something outside the fence. ")+
                char.ToUpperInvariant(what[0])+what.Substring(1)+(all.Contains(";") ? " are gone." : " is gone."));
            Say(Word(TookOut),8);
        }
        internal const string TookOut="took/out";

        // Once a day, while there is still light enough to bring it in.
        int warnedOut;
        void WarnPutOut()
        {
            if(clock.IsNight || clock.IsPaused || !ComesAgain || warnedOut==clock.CurrentDay || clock.PhaseTimeRemaining>90) return;
            bool cartOut=false,other=false;
            foreach(string one in cargo) { string prefab=Loaded(one,out int m); cartOut|=Rules.Heavy(prefab) && PutOut(m,scenery.Cart.position); }
            if(!cartOut) foreach(var item in LootItem.All) other|=item && !item.IsInInventory && item.Heavy && PutOut(item.mended,item.transform.position);
            if(!cartOut && !other) return;
            warnedOut=clock.CurrentDay;
            Say(cartOut ? "The cart is outside the fence. What is mended is safer inside." : "Something mended lies outside the fence. It is safer inside.",7);
        }

        void Clear(Raid raid)
        {
            raid.phase=Idle;
            raid.line=raid.listens=raid.carrying=raid.dazed=raid.fled=raid.back=false;
            raid.word=null;
            if(raid.wolf) raid.wolf.thief=false;
            SetLevel(raid.act,0);
        }

        // Called by CampaignHunt when the light comes, after the wolf has got away with what it held.
        internal void SiegeAtDawn()
        {
            foreach(var raid in raids) Clear(raid);
            TakesPutOut();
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
            if(DealtBed(day) is var bed and >=0) best=bed;
            else if(day>=3)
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
            string text=$"{planned};{begun};{visits};{lastGate};{F(rest)};{F(owed)};{F(loud)};{(stolen ? 1 : 0)};{extras};{(answered ? 1 : 0)};{again};{main};{mains};{(presses ? 1 : 0)}";
            foreach(var r in raids)
                text+=$"|{(r.carrying ? Idle : r.phase)};{r.gate};{r.touches};{r.held};{F(r.clock)};{F(r.touchAt)};{(r.line ? 1 : 0)}";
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
            if(all.Length<10 || parts.Length<3) { SiegeAtDusk(clock.CurrentDay,FedTonight); return; }
            planned=(int)all[0]; begun=(int)all[1]; visits=(int)all[2]; lastGate=(int)all[3]; rest=all[4]; owed=all[5]; loud=all[6]; stolen=all[7]>0; extras=(int)all[8]; answered=all[9]>0; again=all.Length>10 ? (int)all[10] : 0;
            main=all.Length>11 ? (int)all[11] : planned; mains=all.Length>12 ? (int)all[12] : begun; presses=all.Length>13 && all[13]>0;
            for(int i=0;i<2;i++)
            {
                var r=raids[i];
                var v=N(parts[i+1]);
                Clear(r);
                r.wolf=hunt.At(i);
                if(v.Length<7 || v[0]==Idle || !r.wolf || v[1]>=scenery.Gates.Count) continue;
                r.gate=(int)v[1]; r.touches=(int)v[2]; r.held=(int)v[3]; r.clock=v[4]; r.touchAt=v[5]; r.line=v[6]>0;
                r.health=float.NegativeInfinity;
                r.waits=r.shy=r.lamp=0;
                r.step=0;
                Phase(r,(int)v[0]);
                r.back=true;
            }
            for(int i=3;i<parts.Length;i++) Lost(parts[i].Replace('/','|'));
        }

        void Phase(Raid raid,int phase)
        {
            raid.phase=phase;
            if(raid.wolf) raid.wolf.thief=!raid.loud;
            SetLevel(raid.at,raid.gate);
            SetLevel(raid.act,phase==Hunting ? 0 : phase);
        }

        // --- every frame -------------------------------------------------------------------------------------

        void TickSiege(float dt)
        {
            if(!clock.IsNight || clock.IsPermanentNight || game.CurrentRunState!=GameManager.RunState.Playing || !hunt.Ready) return;
            Stirring();
            hunt.Sitters();
            Strays();
            float left=clock.PhaseTimeRemaining;
            foreach(var raid in raids)
                if(raid.phase!=Idle) Step(raid,dt);
            // Those outside kept it busy. The cabin still gets its visit.
            bool due=visits==0 && !On(GoneTonight) && left<Rules.LastCall && left>25 && !Hungers;
            if(due) foreach(var raid in raids) if(raid.phase==Hunting && !raid.wolf.IsChasingPlayer) Clear(raid);
            if(raids[0].phase!=Idle || raids[1].phase!=Idle) { ebbs=false; return; }
            rest-=dt;
            breath-=dt;
            bool over=begun>=planned || left<(presses ? 30 : Rules.LastSign);
            Ebb(!due && over && visits>0 && breath<=Rules.QuietAfter(clock.CurrentDay)-6,dt);
            over=begun>=planned || left<(presses ? 30 : Rules.LastSign); // it may just have been called back
            if(rest>0 && (!due || busy>0) || !due && (over && !Hungers || left<30)) return;
            if(atDoor>0 && Voiced || KnocksFirst()) return; // It is at the door already.
            Begin(due);
        }

        // Everybody may know it: the quiet that is left means something. Not in a night in which it still comes for those outside or knocks at
        // the door, and in the last one only when none of them can come any more.
        void GoneForTonight()
        {
            if(On(GoneTonight) || Voiced || Tonight(NightRule.Hunger) || clock.CurrentDay>=Rules.Nights && hunt.Upright(null)) return;
            SetLevel(GoneTonight,1);
            Say("It is gone for tonight.",7);
        }

        // A noise in the yard, a torn gate or a dead fence, and no act: then its next act begins right there, as if it had just torn the gate. It
        // costs no act more than the night has anyway. Before the first one, for some seconds after each, and when it is gone, it stays outside.
        bool Stray => raids[0].phase==Idle && raids[1].phase==Idle && begun<planned && mains>0 && breath<=0 && clock.PhaseTimeRemaining>30;
        internal bool LetsIn(WerewolfAI wolf) => clock.IsPermanentNight || (RaidOf(wolf) is Raid raid ? raid.phase is >=Torn and <Hunting : Stray);
        void Strays()
        {
            if(raids[0].phase!=Idle || raids[1].phase!=Idle || breath>0) return;
            foreach(var wolf in hunt.Out)
            {
                if(!wolf.Idles || !Fenced(wolf.transform.position)) continue;
                bool hears=wolf.Seeks(out var noise) && Fenced(noise);
                if(!Indoors(wolf.transform.position) && !(hears && Stray)) continue;
                begun=Mathf.Min(begun+1,planned);
                if(presses) presses=false; else mains=Mathf.Min(mains+1,main);
                visits++;
                stolen=answered=false;
                again=0;
                SetLevel(GoneTonight,0);
                var raid=raids[0];
                Reset(raid,wolf);
                raid.gate=NearGate(wolf.transform.position);
                raid.work=hears && Bench is {} table && (noise-table.transform.position).sqrMagnitude<5*5;
                Phase(raid,Indoors(wolf.transform.position) ? Inside : Torn);
                wolf.Growls();
                return;
            }
        }
        // The torn one next to it. With the fence dead any of them will do.
        int NearGate(Vector3 p)
        {
            int best=0;
            float least=float.PositiveInfinity;
            for(int i=0;i<scenery.Gates.Count;i++)
            {
                float d=(scenery.Gates[i].position-p).sqrMagnitude+(On(GateId(i)) ? 0 : 1e6f);
                if(d<least) { least=d; best=i; }
            }
            return best;
        }

        void Begin(bool cabin)
        {
            begun++;
            var first=hunt.Upright(null);
            if(!first) { begun=planned; rest=0; return; } // Beaten, all of them. The night is won.
            // Still after somebody, or running from a fire: that comes first, and it does not go on for ever.
            if(!first.Idles && !first.Directed && busy<30) { begun--; busy+=1; rest=1; return; }
            busy=0;
            if(presses) presses=false; else mains++;
            SetLevel(GoneTonight,0);
            if(RingsByItself()) return;
            var second=hunt.Upright(first);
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
            stolen=answered=false;
            again=0;
            if(Hungers && outside) home=false;
            bool follows=!cabin && outside && (home ? Rules.Rule(clock.CurrentDay)==NightRule.Loner && Random.value<.5f : Hungers || Random.value<Rules.Follows);
            if(follows) Follow(raids[0],first,outside);
            else Attack(raids[0],first,-1);
            if(second) Attack(raids[1],second,follows ? -1 : raids[0].gate);
            if(!follows || second) visits++;
        }

        void Reset(Raid raid,WerewolfAI wolf)
        {
            raid.wolf=wolf;
            raid.touches=raid.held=raid.step=0;
            raid.clock=raid.lamp=raid.waits=raid.shy=raid.look=raid.aside=raid.paces=raid.stands=0;
            raid.yard=raid.signed=raid.work=false;
            raid.fallen=null;
            raid.line=raid.listens=raid.carrying=raid.dazed=raid.fled=raid.runs=raid.back=false;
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

        internal void TestQuietOne() => Attack(raids[1],hunt.Upright(null),-1);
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

        void Signal(int gate) { if(!Silent) Sound("crows",scenery.Gates[gate].position+Vector3.up*7,1,130); }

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
            if(health<raid.health-.5f) { answered=true; Finish(raid,true); return; } // A wound is enough for this time.
            raid.health=health;
            // One act, one bite or one thing. The other one has nothing more to look for here.
            if(stolen && raid.phase is >=Torn and <Hunting && !raid.carrying && wolf.CurrentState!=WerewolfState.Seizing) { Finish(raid,true); return; }
            switch(wolf.CurrentState)
            {
                // Its own leap at the wire is not one of these.
                case WerewolfState.Stunned: raid.dazed=true; return;
                case WerewolfState.RetreatAfterHit:
                    if(raid.fled) return;
                    if(raid.phase is >=Torn and <Hunting)
                    {
                        stolen=true;
                        if(wolf.HasBitten && Returns(raid)) { raid.fled=true; return; }
                    }
                    if(raid.phase!=Sign) Finish(raid,false); // One bite, or a fire in its face.
                    return;
                // It howls over somebody whom it has killed. That is more than enough for one act.
                case WerewolfState.Howling: if(raid.phase is >=Torn and <Hunting && !raid.back) Finish(raid,false); return;
                case WerewolfState.Chase: case WerewolfState.Alert: case WerewolfState.Stalking: case WerewolfState.Lured: return;
            }
            // Out of a saved game it begins with its howl, far away. Nobody is rid of an act by leaving in the middle of it.
            if(raid.back)
            {
                raid.back=false;
                if(raid.phase!=Hunting) hunt.Bring(wolf,hunt.Front(raid.gate),40,60);
            }
            raid.fled=false;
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
                answered=true;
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
            // It has a sign, too: a single crow, a moment after the many.
            if(!raid.loud && !raid.signed && raid.clock>Rules.QuietSign)
            {
                raid.signed=true;
                if(!Silent) Sound("caw",scenery.Gates[raid.gate].position+Vector3.up*5,.6f,75);
            }
            var front=hunt.Front(raid.gate);
            bool there=raid.wolf.Reached(front,5.5f);
            if(!there) raid.wolf.Prowl(front,raid.runs);
            else if(!Squints(raid,dt)) raid.wolf.Prowl(Paces(raid,dt),false,true);
            if(raid.clock<Rules.TouchFirst) return;
            if(!there && raid.waits<25)
            {
                raid.clock=Rules.TouchFirst;
                raid.waits+=dt;
                if(raid.waits>10) hunt.Bring(raid.wolf,front,40,60);
                return;
            }
            if(raid.listens && !Powered) { raid.step=1; raid.waits=0; return; }
            if(!Powered || On(GateId(raid.gate))) { Enter(raid); return; }
            raid.lamp=0;
            Phase(raid,Wire);
        }

        void StepWire(Raid raid,float dt)
        {
            if(!Powered || On(GateId(raid.gate))) { Enter(raid); return; }
            var wolf=raid.wolf;
            bool stands=wolf.CurrentState is WerewolfState.Prowling or WerewolfState.Patrol;
            raid.shy-=dt;
            Vector3 lit=default;
            bool shines=stands && raid.shy<=0 && InItsEyes(wolf,out lit);
            raid.lamp=shines ? raid.lamp+dt : Mathf.Max(0,raid.lamp-dt);
            if(stands) wolf.Squint(shines && raid.lamp>.15f);
            // In the light it stands where it is.
            if(stands && !shines) { if(raid.shy>0) wolf.Prowl(hunt.Front(raid.gate,9,raid.aside)); else wolf.Prowl(Paces(raid,dt),false,true); }
            else if(shines) wolf.Prowl(wolf.transform.position,false,true);
            if(raid.lamp>=Rules.LampHold) { wolf.Dazzled(lit); LetGo(raid); return; }
            if(raid.clock<raid.touchAt) return;
            if(raid.touches<(raid.loud ? Rules.Touches : 1))
            {
                if(!wolf.Touch(hunt.WireAt(raid.gate))) return;
                raid.touches++;
                raid.touchAt=raid.clock+(raid.touches<(raid.loud ? Rules.Touches : 1) ? Rules.TouchEvery : Rules.TearAfter);
                return;
            }
            if(!stands) return;
            Tear(raid.gate);
            Enter(raid);
        }

        // It does not stand there like a post until the next leap. Some steps to one side, a look through the wire, some steps to the other.
        Vector3 Paces(Raid raid,float dt)
        {
            if((raid.paces-=dt)<=0)
            {
                raid.paces=Random.Range(3f,4.6f);
                raid.aside=raid.aside>1 ? Random.Range(-4.2f,-1.8f) : raid.aside<-1 ? Random.Range(1.8f,4.2f) : Random.value<.5f ? -3 : 3;
            }
            return hunt.Front(raid.gate,3.2f,raid.aside);
        }

        // Already before the first touch it does not like the lamp. That alone does not send it away.
        bool Squints(Raid raid,float dt)
        {
            bool shines=raid.lamp>=0 && InItsEyes(raid.wolf,out _);
            // A second and a half of it, then it slinks out of the light to the other side.
            if(shines && (raid.lamp+=dt)>1.5f) { raid.lamp=-2.5f; raid.paces=0; shines=false; }
            else if(!shines) raid.lamp=Mathf.MoveTowards(raid.lamp,0,dt);
            raid.wolf.Squint(shines);
            if(shines) raid.wolf.Prowl(raid.wolf.transform.position,false,true);
            return shines;
        }

        // It lets this touch go. After two it runs round to another gate and goes on from there, the third one in the same act is enough for it.
        void LetGo(Raid raid)
        {
            raid.lamp=0;
            raid.shy=3;
            raid.touchAt=raid.clock+Rules.TouchEvery;
            if(!Silent) Sound("snarl",raid.wolf.transform.position+Vector3.up*1.4f,.8f,45);
            raid.held++;
            answered=true;
            if(raid.held>Rules.LampTurns) { Finish(raid,true); return; }
            if(raid.held<Rules.LampTurns) return;
            var other=raids[raid.loud ? 1 : 0];
            int next=OtherGate(raid.gate,other.phase!=Idle ? other.gate : -1);
            if(next==raid.gate) return;
            raid.gate=next;
            if(raid.loud) lastGate=next;
            raid.clock=raid.shy=raid.waits=raid.aside=raid.paces=0;
            raid.runs=true;
            raid.signed=false;
            // The one touch of the quiet one counts for its gate only, and he has as long as at the first. Otherwise this one fell the moment
            // it got there.
            if(!raid.loud) raid.touches=0;
            raid.touchAt=raid.loud ? Rules.TouchFirst : Rules.QuietTouch;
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
            raid.line=raid.loud && Powered && (visits%2==0 || Bites);
            Phase(raid,Torn);
            if(raid.loud) raid.wolf.Halts(Rules.InTheGap); // The other one lets people alone, it needs no such moment.
        }

        void StepYard(Raid raid,float dt)
        {
            var wolf=raid.wolf;
            var door=HomeDoor;
            wolf.Squint(false);
            if(wolf.Halted) { wolf.Prowl(wolf.transform.position); return; }
            if(raid.line)
            {
                var spot=hunt.LineAt;
                raid.waits+=dt;
                if(Powered && raid.waits<14)
                {
                    wolf.Prowl(spot);
                    if(!wolf.Reached(spot,2.2f)) return;
                    if(TrapAtLine(wolf,spot)) return;
                    BiteLine();
                }
                raid.line=false;
                raid.waits=0;
            }
            // One act, one thing. While the first one is in the house the second takes what stands outside, or waits for its turn.
            var other=raids[raid.loud ? 1 : 0];
            if(stolen) { Finish(raid,false); return; }
            if(!raid.loud)
            {
                bool both=other.phase is >=Torn and <Hunting && other.wolf;
                raid.yard=LiesInYard(out _,out _);
                if(both && !raid.yard) { wolf.Prowl(hunt.Yard(raid.gate)); return; }
            }
            if(!Teaching && door && wolf.Breaks(door))
            {
                if(raid.phase!=AtDoor)
                {
                    // Before the first blow the claws go over the planks: now it is at the door.
                    Phase(raid,AtDoor);
                    if(!Silent) Sound("claws_wall",door.transform.position+Vector3.up*1.3f,1,45);
                }
                return;
            }
            if(raid.phase!=Inside && Indoors(wolf.transform.position)) Phase(raid,Inside);
            else if(raid.phase==AtDoor && !door.opened) Phase(raid,Torn);
            if(wolf.CurrentState==WerewolfState.Seizing) return;
            if(!Teaching && raid.phase==Inside && Disarms(raid)) return;
            // Things are sold, carried in and thrown about while it is on its way.
            if((raid.look-=dt)<=0)
            {
                raid.look=1;
                raid.word=Prize(out raid.thing,raid.yard);
                if(Teaching && raid.word==Nothing) { Finish(raid,false); return; }
                if(!Teaching && raid.work && Bench is {} table && !Beyond(OnTop(table)) && Word(OnBench) is {Length: >0} worked && Wanted(Loaded(worked,out int done),done))
                {
                    raid.word=worked;
                    raid.thing=OnTop(table);
                }
            }
            wolf.Fetch(raid.thing,raid.word);
            // It stands before an open door or in the yard and gets no further. First something that lies outside, and if there is nothing, away with it.
            if((wolf.transform.position-raid.stood).sqrMagnitude>.6f*.6f) { raid.stood=wolf.transform.position; raid.stands=0; }
            else if((raid.stands+=dt)>5)
            {
                raid.stands=0;
                // The same roof over both and still no way to it: that piece is left alone tonight, and it takes the next best.
                if(beyond.Count<4 && raid.word!=null && raid.word is not (Wreck or Nothing) && Wanted(Loaded(raid.word,out int state),state) && Indoors(raid.thing)==Indoors(wolf.transform.position))
                {
                    beyond.Add(raid.thing);
                    raid.look=0;
                    raid.waits=Mathf.Min(raid.waits,18); // Four times at most, so the act still ends.
                    return;
                }
                if(raid.yard || !LiesInYard(out _,out _)) { Finish(raid,true); return; }
                raid.yard=true;
                raid.look=0;
            }
            // It does not get there. That is no reason to stand in the yard until dawn.
            if((raid.waits+=dt)>35) Finish(raid,false);
        }

        // Several people, and none of them did anything against it: this act costs one thing more for every friend. It comes again, the way in is open.
        bool Returns(Raid raid)
        {
            if(Teaching || answered || again>=Friends || clock.PhaseTimeRemaining<25) return false;
            again++;
            stolen=raid.carrying=false;
            raid.word=null;
            raid.waits=raid.look=0;
            Phase(raid,Torn);
            Say("Nobody stood in its way. It is coming back for more.",6);
            return true;
        }
        // Several of us, and nobody lifted a finger: for every friend one more mended piece in the cabin gets a crack, the best ones first. The
        // second crack is the end of it, as at the bench. Alone nothing of this happens.
        int MostExtras => Rules.ExtraVisits+2*Friends;
        // Whom it may not bite any more tonight does not keep the best piece in his arms: the blow costs no heart, but the piece falls, and it
        // takes that one.
        bool Disarms(Raid raid)
        {
            var wolf=raid.wolf;
            LootItem piece=raid.fallen;
            PlayerHealth who=null;
            if(!piece || piece.IsInInventory)
            {
                piece=null;
                int best=Best(out string lies,out _,out _) ? WorthOf(lies) : 0;
                foreach(var p in players.Values)
                    if(p && p.TryGetComponent<PlayerHealth>(out var one) && !one.IsDead && Spares(one) && p.TryGetComponent<PlayerInventory>(out var arms) &&
                        arms.Carried is LootItem held && held && Wanted(held.Prefab,held.mended) && WorthOf(Written(held.Prefab,held.mended))>=best)
                    {
                        piece=held;
                        who=one;
                        best=WorthOf(Written(held.Prefab,held.mended))+1;
                    }
                if(!piece) return false;
            }
            if(who && (who.transform.position-wolf.transform.position).sqrMagnitude<2.6f*2.6f)
            {
                wolf.Blow(who.transform.position);
                who.GetComponent<PlayerInventory>().ServerLetFall();
                raid.fallen=piece;
                raid.look=0;
                Tell(who.gameObject,$"It has knocked {Named(piece.Prefab)} out of your arms.",6);
                who=null;
            }
            // On foot after him, or to what lies there now.
            raid.thing=who ? who.transform.position : piece.transform.position;
            raid.word=Written(piece.Prefab,piece.mended);
            if((raid.look-=Time.deltaTime)<=0) { raid.look=.3f; wolf.Fetch(raid.thing,raid.word); }
            return (raid.waits+=Time.deltaTime)<=35;
        }

        void Rages()
        {
            if(Teaching) return;
            for(int n=Friends;n>0 && Smash();n--) { }
        }
        bool Smash()
        {
            LootItem piece=null;
            string bench=Word(OnBench),word=null;
            int best=0;
            bool Better(string load)
            {
                int worth=Mended(load) ? WorthOf(load) : 0;
                if(worth<=best || CampaignRules.CraftOf(Loaded(load,out int state))==CampaignRules.Craft.None) return false;
                CampaignRules.Unpack(state,out _,out _,out int had);
                if(had>1) return false;
                best=worth;
                word=load;
                return true;
            }
            if(bench.Length>0) Better(bench);
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && Indoors(item.transform.position) && Better(Written(item.Prefab,item.mended))) piece=item;
            if(word==null) return false;
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out int polish,out int cracks);
            string left=++cracks>1 ? "" : prefab+"|"+CampaignRules.Pack(done,polish,cracks);
            var at=piece ? piece.transform.position : scenery.BenchTop;
            if(piece)
            {
                piece.OnSold();
                if(left.Length>0) Put(left,at);
            }
            else SetWord(OnBench,left);
            if(left.Length==0) AddParts(CampaignRules.ScrapParts);
            Sound(Cue("bench_crack","bench_miss"),at,1,70);
            Sound("crate",at,1,60);
            string all=Word(Smashed);
            SetWord(Smashed,all.Length>0 ? all+";"+word : word);
            Say(left.Length>0 ? $"Nobody stopped it. It has thrown {Named(prefab)} over. Now there is a crack in it." : $"Nobody stopped it. It has broken {Named(prefab)} for good.",8);
            dirty=true;
            return true;
        }

        internal int TestFriends;   // the self-test plays alone
        int Friends
        {
            get
            {
                int n=TestFriends-1;
                foreach(var p in players.Values) if(p) n++;
                return Mathf.Max(0,n);
            }
        }

        // The best heavy piece, else a fuel can, else the bench gets it. When it comes again, what lies on the bench stays there, with a crack in it.
        readonly List<Vector3> beyond=new();    // where the pieces lie that it could not get at tonight
        bool Beyond(Vector3 at) { foreach(var p in beyond) if((p-at).sqrMagnitude<.5f*.5f) return true; return false; }
        // Machines stay, as in Best.
        static bool Wanted(string prefab,int mended) => Rules.Heavy(prefab) && Rules.Worth(prefab,mended)>0;
        bool LiesInYard(out string word,out Vector3 at)
        {
            word=null;
            at=default;
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && Wanted(item.Prefab,item.mended) && Fenced(item.transform.position) && !Indoors(item.transform.position) && !Beyond(item.transform.position))
                {
                    word=Written(item.Prefab,item.mended);
                    at=item.transform.position;
                    return true;
                }
            if(!CartHome || cargo.Count==0 || Beyond(CartLoad)) return false;
            foreach(string load in cargo) if(Wanted(Loaded(load,out int mended),mended)) word=load;
            at=CartLoad;
            return word!=null;
        }

        string Prize(out Vector3 at,bool outdoors=false)
        {
            if(Teaching) return TrialTarget(out at) ? Written("Loot_OldTools",0) : Nothing;
            if(outdoors && LiesInYard(out string lies,out at)) return lies;
            if(Best(out string word,out at,out _)) return word;
            foreach(var item in LootItem.All)
                if(item is CanisterItem && !item.IsInInventory && Fenced(item.transform.position)) { at=item.transform.position; return item.Prefab; }
            at=devices.TryGetValue(Home.Socket("sale"),out var bench) ? bench.transform.position : Home.transform.position;
            return On(Wrecked) ? Nothing : Wreck;
        }

        // What it does to the bench, instead of taking something along.
        void Damage(string word)
        {
            if(word!=Wreck || On(Wrecked)) return;
            SetLevel(Wrecked,1);
            Sound("crate",(Bench is {} table ? table.transform.position : Home.transform.position)+Vector3.up*.8f,1,50);
            Say("It has wrecked the bench. The machines are still in place.",8);
        }

        void BiteLine()
        {
            SetLevel(Line,Rules.MendLine.parts+(Bites ? Rules.WireParts : 0));
            Switch(false,Cue("line_bitten","choke"));
            Say("It has bitten through the fuel line. The current is gone until somebody mends it.",8);
        }

        // Not in the first night of somebody's first campaign: he is still learning what helps.
        internal bool ComesAgain => clock.CurrentDay>1 || !FirstGame;

        void Finish(Raid raid,bool thrownOff)
        {
            var wolf=raid.wolf;
            bool cabin=raid.phase is >Idle and <Hunting;
            if(wolf && wolf.Beaten) answered=true;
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
            if(cabin && stolen && !answered) Rages();
            breath=Rules.QuietAfter(clock.CurrentDay);
            // Beaten off early it does not come earlier.
            float quiet=Mathf.Max(breath,Hour(mains,FedTonight)-(NightTime-clock.PhaseTimeRemaining)-owed);
            if(cabin && !answered && extras<MostExtras && ComesAgain)
            {
                extras++;
                planned++;
                presses=true;
                quiet=breath=Mathf.Max(8,Rules.Unanswered-owed);
            }
            rest=Mathf.Max(breath,quiet);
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
            if(word is Wreck or Nothing)
            {
                Damage(word);
                stolen=true;
                Returns(raid);
                return false;
            }
            if(Teaching && (!TrialTarget(out var target) || (target-raid.thing).sqrMagnitude>.01f)) { raid.look=0; return false; }
            if(stolen || !Remove(word,raid.thing)) { raid.look=0; return false; }
            stolen=true;
            raid.carrying=true;
            raid.word=word;
            if(Powered && !AnyTorn) Tear(raid.gate);
            Sound(Cue("drag","container"),raid.thing+Vector3.up*.4f,1,40);
            // What it has and what to do about it says the goal of every machine, see Robbed_.
            wolf.CarryOff(hunt.Front(raid.gate,85));
            dirty=true;
            return true;
        }

        void Lost(string word)
        {
            data.stolen+=(data.stolen.Length>0 ? ";" : "")+word;
            string took=Word(Took);
            SetWord(Took,took.Length>0 ? took+";"+word : word);
            Happens(Tale.Taken,null,Named(Loaded(word,out _)),WorthOf(word));
            dirty=true;
        }

        internal void GotAway(WerewolfAI wolf,string word)
        {
            if(string.IsNullOrEmpty(word)) return;
            Lost(word);
            Say($"It got away with {Named(Loaded(word,out _))}. Whatever it takes lies beside its bed in the morning.",8);
            if(RaidOf(wolf) is Raid raid && !Returns(raid)) Finish(raid,false);
        }

        internal void Dropped(WerewolfAI wolf,string word,Vector3 at)
        {
            Put(word,at);
            Happens(Tale.LetGo,null,Named(Loaded(word,out _)),WorthOf(word));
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
            int still=hunt.Upright(null) ? Mathf.Max(visits==0 ? 1 : 0,planned-begun) : 0;
            float quiet=Mathf.Max(0,rest);
            int next=mains+(presses ? 0 : 1);
            foreach(var raid in raids)
            {
                bool running=raid.phase is >Idle and <Hunting;
                if(running && raid.carrying) { Lost(raid.word); gone.Add(raid.word); }
                else if(running && raid.loud && !stolen) { still++; quiet=0; next=mains; }
                raid.carrying=false;
                if(raid.phase!=Idle && raid.wolf) raid.wolf.Forget();
                Clear(raid);
            }
            // Nobody answers any of them, so it comes the extra times as well, as long as the night lasts.
            while(still>0 && left-quiet>Rules.ActLength*.5f)
            {
                still--;
                left-=quiet;
                float span=Mathf.Min(left,Rules.ActLength);
                left-=span;
                visits++;
                Burn(On(Power) ? (quiet+span)*use+Rules.Touches*Rules.TouchFuel : 0);
                if(Powered)
                {
                    Tear(lastGate=OtherGate(lastGate,-1));
                    if(visits%2==0 || Bites) BiteLine();
                }
                for(again=0;again<=Friends;again++)
                {
                    string word=Prize(out var at);
                    if(Indoors(at) && HomeDoor is WorldDevice door && !On(door.id+"/broken")) BreakDoor(door);
                    if(word is Wreck or Nothing) Damage(word);
                    else if(Remove(word,at)) { Lost(word); gone.Add(word); }
                }
                again=0;
                Rages();
                bool more=extras<MostExtras && ComesAgain;
                if(more) { extras++; still++; }
                quiet=more ? Rules.Unanswered : Mathf.Max(Rules.QuietAfter(clock.CurrentDay),Hour(next++,FedTonight)-(NightTime-left));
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
