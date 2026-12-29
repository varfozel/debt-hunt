using System;
using UnityEngine;

namespace DebtHunt.World
{
    // The goal by night: where it is, what it does there and what helps; between its visits what is torn, and the bench.
    public sealed partial class CampaignState
    {
        static readonly string[] sides={"north","northeast","east","southeast","south","southwest","west","northwest"};
        // Two gates never have the same name: the finer word is only used when the plain one would fit both.
        // Exactly what does, see CampaignState.Gone.cs.
        string CallsIt => QuietWalk ? "Only something loud can still bring it back" : "Loud work or a walk in the forest can still bring it back";
        string[] gateNames;
        internal string GateName(int gate)
        {
            var gates=scenery.Gates;
            if(gateNames==null || gateNames.Length!=gates.Count)
            {
                gateNames=new string[gates.Count];
                float Turn(int i)
                {
                    var way=gates[i].position-Home.transform.position;
                    return Mathf.Repeat(Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg,360);
                }
                for(int i=0;i<gateNames.Length;i++)
                {
                    int plain=Mathf.RoundToInt(Turn(i)/90)%4*2;
                    bool twice=false;
                    for(int k=0;k<gateNames.Length;k++) twice|=k!=i && Mathf.RoundToInt(Turn(k)/90)%4*2==plain;
                    gateNames[i]=sides[twice ? Mathf.RoundToInt(Turn(i)/45)%8 : plain];
                }
            }
            return gate>=0 && gate<gateNames.Length ? gateNames[gate]+" gate" : "gate";
        }
        // While it paces up and down before the wire the mark goes with it: the lamp has to hit its eyes, not the posts. Only the one at this gate.
        Vector3 EyesAt(int gate)
        {
            var spot=GateSpot(gate);
            float least=9*9;
            var at=spot;
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf || !wolf.IsActiveInWorld) continue;
                float d=Vector3.ProjectOnPlane(wolf.transform.position-spot,Vector3.up).sqrMagnitude;
                if(d<least) { least=d; at=wolf.transform.position+Vector3.up*1.75f; }
            }
            return at;
        }
        Vector3 GateSpot(int gate) => gate>=0 && gate<scenery.Gates.Count ? scenery.Gates[gate].position+Vector3.up*1.5f : Home.transform.position;

        // For the book of the self-test.
        internal string Holes()
        {
            string all=Broken ? "door broken" : Ajar ? "door open" : "door shut";
            for(int i=0;i<scenery.Gates.Count && i<gateIds.Length;i++) if(On(gateIds[i])) all+=", "+GateName(i)+" torn";
            return all+(On(Hostage) ? ", generator taken" : On(Line) ? ", fuel line cut" : On(Power) ? ", power on" : ", power off");
        }

        // With two of them out there the goal stays with one until that one is answered. It goes over to the other when that is through the
        // wire or two steps further.
        bool OtherLeads;
        internal int ActNow => Mathf.RoundToInt(Level(OtherLeads ? Act2 : Act));
        void Follow_()
        {
            int one=Mathf.RoundToInt(Level(Act)),two=Mathf.RoundToInt(Level(Act2));
            if(one==0 && two==0)
            {
                OtherLeads=false;
                tornAt=otherAt=-1;
                Array.Clear(named_,0,named_.Length);
                return;
            }
            int now=OtherLeads ? two : one,other=OtherLeads ? one : two;
            // The quiet one alone is no goal before it is at the wire. It has its single crow.
            if(other>=3 && now<3 || other>=now+2 || OtherLeads && now==0) OtherLeads=!OtherLeads;
        }

        // Gates that a goal or a sentence has named since this act began. None is torn before he has heard of it.
        readonly bool[] named_=new bool[12];
        int tornAt=-1,otherAt=-1;  // otherAt: the gate at which he has been told of the other one
        bool tornKnown;
        void Names_(string text)
        {
            if(string.IsNullOrEmpty(text) || !text.Contains(" gate")) return;
            for(int i=0;i<scenery.Gates.Count && i<named_.Length;i++) if(!named_[i] && Speaks_(text,GateName(i))) named_[i]=true;
        }
        // "east gate" stands in "northeast gate", too.
        internal static bool Speaks_(string text,string gate)
        {
            int at=text.IndexOf(gate,StringComparison.Ordinal);
            return at>0 && text[at-1]==' ';
        }
        string Through_(int gate)
        {
            int key=gate*2+(OtherLeads ? 1 : 0);
            if(tornAt!=key) { tornAt=key; tornKnown=gate<named_.Length && named_[gate]; }
            return tornKnown ? $"The {GateName(gate)} is torn" : $"{(Level(Act)>0 && Level(Act2)>0 ? "The other one" : "It")} came through the {GateName(gate)}";
        }

        // Somebody follows the one, and the other has got to a gate nobody has named yet. The quiet one has the time of its crow for itself.
        void OtherOne_(Vector3 here)
        {
            string act=OtherLeads ? Act : Act2;
            int step=Mathf.RoundToInt(Level(act)),gate=Mathf.RoundToInt(Level(OtherLeads ? ActGate : Act2Gate));
            if(ActNow==0 || step>=9 || step<(OtherLeads ? 1 : 2) || gate<0 || gate>=named_.Length || (step<3 ? otherAt==gate || gate==GateNow : named_[gate]) || Silent && step<2 || !Fenced(here)) return;
            string text=step<3 ? $"The other one is at the {GateName(gate)}." : $"The other one came through the {GateName(gate)}.";
            named_[gate]=true;
            otherAt=gate;
            // The goal of the surge names both gates itself.
            CampaignHud.Say(text,5,()=>aim.id!="surge" && Mathf.RoundToInt(Level(act)) is >0 and <9 && (step>=3 || Mathf.RoundToInt(Level(OtherLeads ? ActGate : Act2Gate))==gate));
        }

        // Which of them has something of ours between its teeth.
        internal WerewolfAI Thief
        {
            get
            {
                foreach(var wolf in WerewolfAI.All) if(wolf && wolf.IsActiveInWorld && wolf.InJaws.Length>0) return wolf;
                return null;
            }
        }
        internal Goal TestDark(PlayerHealth me) => Dark(me,me.transform.position);
        WerewolfAI robber;      // of whom he has been told
        string tookShown;
        bool pressed_;
        // The other one is after him, or he cannot take another bite. Then the thief may go.
        internal bool Pressed(PlayerHealth me,Vector3 here,WerewolfAI thief)
        {
            if(!Bold(me)) return pressed_=true;
            float near=pressed_ ? 24 : 20;
            foreach(var wolf in WerewolfAI.All)
                if(wolf && wolf!=thief && wolf.IsActiveInWorld && !wolf.Beaten && wolf.InJaws.Length==0 && Fenced(wolf.transform.position) &&
                    (wolf.transform.position-here).sqrMagnitude<near*near) return pressed_=true;
            return pressed_=false;
        }
        Goal? Robbed_(PlayerHealth me,Vector3 here,Vector3 door)
        {
            var thief=Thief;
            if(!thief) { pressed_=false; return null; }
            if(!Pressed(me,here,thief))
                return new("thief",$"It has {Named(Loaded(thief.InJaws,out _))}",HudIcon.Wolf,thief.transform.position+Vector3.up*1.6f,
                    arms ? "Put down what you carry, G. Hurt it, and it lets go" : "Hurt it, and it lets go",0,0,true);
            string why=Bold(me) ? "The other one is close" : "One more bite kills you";
            if(!Fenced(here)) return null;
            if(!Indoors(here)) return new("inside","Get inside",HudIcon.House,Inner,why,0,0,true);
            if(Ajar) return new("door","Shut the door",HudIcon.House,door,why,0,0,true);
            return new("hide","Crouch in the dark, away from the door",HudIcon.Moon,Nook(),why,0,0,true);
        }
        // The goal says it. Whoever has another goal hears what is gone, and nothing that he should do.
        void Robber_()
        {
            var thief=Thief;
            if(thief==robber) return;
            robber=thief;
            if(!thief) return;
            tookShown=Word(Took);
            if(aim.id!="thief") CampaignHud.Say($"It has {Named(Loaded(thief.InJaws,out _))}.",6,()=>Thief==thief);
        }
        internal int GateNow => Mathf.RoundToInt(Level(OtherLeads ? Act2Gate : ActGate));

        Goal Dark(PlayerHealth me,Vector3 here)
        {
            bool home=Fenced(here),mine=CartPuller==me.transform;
            Vector3 bench=Device("sale",1),door=Device("door",1.1f);
            int act=ActNow;
            if(!mine && (home || !relicHeld) && Robbed_(me,here,door) is {id: not null} robbed) return robbed;
            if(!home || mine) return Outside(me,here,door,mine);
            if(relicHeld && act<4) return new("sell/relic","Sell the relic before dawn",HudIcon.Artifact,bench,Word(OnBench).Length>0 ? "Take it in your hand and press E. By dawn it is dust" : "By dawn it is dust",0,0,act<2);
            if(arms && (act==2 || act==3)) return new("lay","Put it down, G. You need your hands",HudIcon.Pack,null,act==2 ? $"It is at the {GateName(GateNow)}. Your lamp in its eyes holds it off" : "It is coming in",0,0,true);
            // Without current nothing holds it at the gate, and with one heart the next bite is the last: then the lamp is no plan.
            bool meek=(act==1 && !Silent || act==2) && (!Powered || !Bold(me));
            if(meek && !Indoors(here) && !(arms && act==1)) return new("inside",$"Something is at the {GateName(GateNow)}. Get inside",HudIcon.House,Inner,Powered ? "One more bite kills you" : "The fence is dead. Nothing stops it out there",0,0,true);
            if(meek && Ajar && !arms) return new("door","Shut the door",HudIcon.House,door,Powered ? "It is at the fence" : "The fence is dead. Nothing stops it out there",0,0,true);
            if(!meek && Both_(here) is {id: not null} both) return both;
            if(act>1 && !meek && Visit_(me,here,door,act) is {id: not null} threat) return threat;
            if(arms) return Arms(here,true);
            if(act==1 && !Silent && !meek)
            {
                int gate=GateNow;
                return new("sign",$"Something is at the {GateName(gate)}",HudIcon.Wolf,GateSpot(gate),(int)Level(Act2)>0 && Powered ? 
                    Level(Act2)>=2 ? $"The other one is at the {GateName((int)Level(Act2Gate))}. It wants your goods, not you" : "The other one is quiet. One crow calls at its gate. It wants your goods, not you" : Powered ? "Your lamp in its eyes holds it off. Or stay at the bench" : "The fence is dead. Nothing stops it out there",0,0,true);
            }
            if(meek)
            {
                // The bench stands behind the door. It hears the work, but it was coming anyway.
                if(Powered && benchDone is >0 and <CampaignRules.Whole && Work(here,false) is {id: "mend"} on) return on;
                return new("quiet",Powered ? "It is at the fence. Crouch in the dark, away from the door" : "No power tonight. Crouch in the dark, away from the door",HudIcon.Moon,Nook(),Powered ? "One more bite kills you" : "There is no fence. It comes to the door at once");
            }
            if(me.CurrentHearts<me.MaxHearts && Cure(me,here,true) is {id: not null} cure) return cure;
            // What it broke comes first: it comes back before dawn.
            if(On(Line) && !On(Hostage) && Parts>=LineParts) return new("line","Mend the fuel line",HudIcon.Hammer,scenery.GeneratorPosition,(LineParts==1 ? "Hold E, one part." : $"Hold E, {LineParts} parts.")+" Then start the generator again",0,0,true);
            if(!On(Hostage) && !On(Power) && !On(Line) && CanStart) return Engine(here,true);
            // A gate is worth the way through the yard only as part of a fence with current in it, and not to somebody whom one more bite kills.
            bool fence=On(GoneTonight) || Powered && Bold(me) && clock.PhaseTimeRemaining>25;
            for(int i=0;fence && i<scenery.Gates.Count && i<gateIds.Length;i++)
            {
                if(!On(gateIds[i]) || Parts<1) continue;
                return new("gate",$"Mend the {GateName(i)}",HudIcon.Hammer,GateSpot(i),"Hold E, one part. Until then it walks in as it likes",0,0,true);
            }
            if(Broken && Parts>0) return new("fix","Mend the cabin door",HudIcon.Hammer,door,"Hold E, one part",0,0,true);
            if(On(Wrecked) && Parts>=CampaignRules.MendBench.parts) return new("fix/bench","Set the bench right",HudIcon.Hammer,bench,$"Hold E, {CampaignRules.MendBench.parts} parts. The machines are still in place");
            if(Whole_ && (Low_ && (canHeld || Can()) || Level(Fuel)<TonightNeeds && Buys)) return Engine(here,false);
            // First what lies on the bench, then a machine, then what still stands outside.
            if(benchWord.Length>0 && Work(here,false) is {id: "mend"} begun) return begun;
            if(Parts>=CampaignRules.MachineParts && Bolts(bench) is {id: "bolt" or "fetch"} bolt) return bolt;
            if(Shelter(here,door,true) is {id: not null} dear) return dear;
            if(Late(here,door)) return Holds(door,true);
            if(Work(here,false) is {id: not null} job) return job;
            if(Shelter(here,door,false) is {id: not null} save) return save;
            if(worth>0) return Pocketed(bench);
            int due=game.IsDebtPaid ? 0 : DueNow;
            if(due>0 && game.CurrentMoney>=due) return new("pay",$"Put ${due} on the table in the cabin",HudIcon.Coin,Device("pay",.9f),VisitDay==clock.CurrentDay+1 ? "The collector takes it at dawn" : "",due,due);
            // One mends, the other one listens: an act nobody answers costs a piece.
            if(!On(GoneTonight) && Powered && BenchTaken(here) && Working)
            {
                string name=NameOf(mate_.gameObject);
                return new("watch",$"Watch the gates while {(name.Length<=12 ? name : "your friend")} mends",HudIcon.Moon,null,"Your lamp in its eyes holds it off");
            }
            bool quiet=On(GoneTonight) && clock.CurrentDay==1 && FirstGame; // the only night on which the wolf leaves him alone outside
            if((quiet || !On(GoneTonight)) && Bold(me) && Glow(here,door) is LootItem glow && glow && free>0) return new("relic",$"A relic glows {Vector3.Distance(glow.transform.position,door):0} m from the cabin: ${CampaignRules.Raw(Relics)}",HudIcon.Artifact,glow.transform.position+Vector3.up*.6f,
                quiet ? "It is gone for tonight. The forest is quiet now" : "Only for the brave. Or stay in and guard what you have");
            if((Broken || On(Line)) && !On(GoneTonight)) return new("broken","No parts left to mend it. Stay out of its sight",HudIcon.Wolf,null,"Scrap and old tools are parts");
            if(!Powered && !On(GoneTonight)) return new("quiet","No power tonight. Crouch in the dark, away from the door",HudIcon.Moon,Nook(),"There is no fence. It comes to the door at once");
            if(Ajar) return new("door",Indoors(here) ? "Shut the door" : "Go in and shut the door",HudIcon.House,door,Until());
            if(!Indoors(here)) return new("inside","Go inside",HudIcon.House,Inner,Until());
            // Nothing is left to do: the rest of the night may be slept away. Not beside somebody who still works.
            if(On(GoneTonight) && clock.PhaseTimeRemaining>20 && Restless()==null && !(BenchTaken(here) && Working)) return new("sleep","Lie down until dawn",HudIcon.Moon,Device("bunk",.6f),"Then the hours run. Whatever happens wakes you");
            if(On(GoneTonight)) return new("wait","It is gone for tonight",HudIcon.Moon,null,CallsIt);
            if(clock.PhaseTimeRemaining<30) return new("wait","Stay inside until dawn",HudIcon.Moon,null,"It is nearly over");
            if(Powered && waits>0 && Thirsty(false)) return new("wait","The fuel is for the fence. Watch the gates",HudIcon.Moon,null,"Every touch you turn away saves fuel");
            return new("wait",OneAct ? "Listen. The wolf is out there" : "Listen. It comes back before dawn",HudIcon.Moon,null,Silent ? "It makes no sound. When a lamp stutters, it is near" : "Watch the gates: crows, rattling cans, sparks");
        }

        // The first night of a first campaign has one act and no more.
        bool OneAct => clock.CurrentDay==1 && FirstGame;
        string Until() => On(GoneTonight) ? CallsIt : OneAct ? "The wolf is out there until dawn" : "It comes back before dawn";

        // A relic brings less than a medkit costs. Nobody wounded is sent out for one, and nobody far.
        bool Bold(PlayerHealth me) => me.CurrentHearts>1 && !Bleeding(me);

        // Whoever has no breath left cannot hold the door any more, and it would find him right behind it.
        bool gaveUp;
        bool Spent(PlayerHealth me)
        {
            float breath=me.TryGetComponent(out PlayerController legs) ? legs.StaminaNormalized : 1;
            return gaveUp=breath<(gaveUp ? .9f : .2f);
        }

        // Where he crouches: far from the door, from the best thing in the room and from the way between them. It stays the same for a while.
        Vector3 nook;
        double nookAt=-99;
        Vector3 Nook()
        {
            if(Now-nookAt<25 && Now>=nookAt) return nook;
            var door=devices.TryGetValue(Home.Socket("door"),out var leaf) ? leaf.ClosedAt : Home.transform.position;
            Best(out _,out var prize,out _,true);
            if(!Indoors(prize)) prize=Device("sale",0);
            nookAt=Now;
            return nook=Cell(p =>
            {
                Vector3 way=prize-door,to=p-door;
                way.y=to.y=0;
                float t=Mathf.Clamp01(Vector3.Dot(to,way)/Mathf.Max(.01f,way.sqrMagnitude));
                return (to-way*t).magnitude;
            },true)+Vector3.up*.5f;
        }

        // Where he puts things down: not on the bed, the stove or the bench, and not in the way.
        Vector3 floor_;
        bool swept;
        Vector3 Floor_
        {
            get
            {
                if(arms && FreePlace(arms,Home.transform.position,out var row)) return row;
                if(swept) return floor_;
                swept=true;
                return floor_=Cell(p =>
                {
                    float near=9;
                    foreach(string key in sockets)
                        if(devices.TryGetValue(Home.Socket(key),out var d) && d)
                        {
                            var to=(key=="door" ? d.ClosedAt : d.transform.position)-p;
                            to.y=0;
                            near=Mathf.Min(near,to.magnitude);
                        }
                    return near;
                },false)+Vector3.up*.5f;
            }
        }
        static readonly string[] sockets={"door","bunk","stove","sale","radio","pay"};

        // The best free spot of the floor of the cabin.
        Vector3 Cell(System.Func<Vector3,float> worth_,bool free_)
        {
            var best=Home.transform.TransformPoint(0,.12f,-.6f);
            float most=-1;
            for(float x=-2.2f;x<2.3f;x+=.55f)
                for(float z=-2.2f;z<2.3f;z+=.55f)
                {
                    var p=Home.transform.TransformPoint(x,.12f,z);
                    if(!Indoors(p)) continue;
                    float value=worth_(p);
                    if(value<=most || free_ && Taken_(p)) continue;
                    most=value;
                    best=p;
                }
            return best;
        }
        readonly Collider[] nudged_=new Collider[8];
        bool Taken_(Vector3 p)
        {
            int n=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.45f,p+Vector3.up*.9f,.32f,nudged_,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(!nudged_[i].GetComponentInParent<PlayerHealth>()) return true;
            return false;
        }

        // The middle of the room: a mark on the door would send him to the door, and E would shut it before his nose.
        Vector3 Inner => Home.transform.TransformPoint(0,1.2f,-.6f);

        // From its first touch of the wire until it goes.
        Goal? Visit_(PlayerHealth me,Vector3 here,Vector3 door,int act)
        {
            int gate=GateNow;
            // Who has one heart left hides from the first sign to the end. Two kinds of advice within a minute help nobody.
            bool inside=Indoors(here),frail=!Bold(me);
            string yard=Level(Act2)>0 ? "One of them is in the yard" : "It is in the yard";
            switch(act)
            {
                case 2: return new("wire",$"It is at the {GateName(gate)}. Your lamp in its eyes holds it off",HudIcon.Wolf,EyesAt(gate),
                    On(Surged) || Level(Fuel)<=CampaignRules.SurgeFuel ? "Every touch of the wire costs fuel" : "Or hold E at the generator: the surge throws it off, once a night",0,0,true);
                case 3 when Teaching: return new("watch","Watch the yard from cover",HudIcon.Wolf,GateSpot(gate),
                    "It came for the tools. Stolen goods turn up at its den.",0,0,true);
                case 3: return inside ? Ajar ? new("door",Through_(gate)+". Shut the door",HudIcon.House,door,"It comes for the best thing you have",0,0,true) :
                        frail ? new("hide","It is coming in. Crouch in the dark, away from the door",HudIcon.Wolf,Nook(),Spares_,0,0,true) :
                        new("hide",$"{Through_(gate)}. {yard}",HudIcon.Wolf,door,"Lean on the door when it comes",0,0,true) :
                    new("inside",Through_(gate)+". Get inside",HudIcon.House,Inner,"Shut the door behind you",0,0,true);
                case 4: return !inside ? new("inside",yard+". Get out of its way",HudIcon.Wolf,Inner,"It wants the best thing you have, not you",0,0,true) :
                    Ajar ? new("door","Shut the door",HudIcon.House,door,"It is in the yard",0,0,true) :
                    Broken ? Hide(frail) : !frail && Spent(me) ? new("hide","The door gives way. Crouch in the dark, away from it",HudIcon.Wolf,Nook(),"Lamp off (F). It wants the best thing you have, not you",0,0,true) : frail ? new("hide","It is at the door. Crouch in the dark, away from the door",HudIcon.Wolf,Nook(),Spares_,0,0,true) : new("lean","Lean on the door. Hold E",HudIcon.House,door,"It holds longer with your back against it",0,0,true);
                case 5: return Hide(frail);
                default: return null;
            }
        }
        const string Spares_="Let it take what it wants. Lamp off (F)";
        Goal Hide(bool frail) => new("hide","It is inside. Crouch in the dark, away from the door",HudIcon.Wolf,Nook(),frail ? Spares_ : "It takes one thing and goes. Or stand in its way",0,0,true);

        Goal Outside(PlayerHealth me,Vector3 here,Vector3 door,bool mine)
        {
            if(relicHeld && !mine) return new("carry","Bring the relic home. The wolf can smell it",HudIcon.Artifact,door,"Does it come? Step aside, crouch (Ctrl), light off, and let it pass",0,0,true);
            if(arms) return Arms(here,false);
            bool near=mine || !CartHome && !CartTaken && CargoBoards>0 && Vector3.Distance(here,cartAt)<45;
            if(near)
            {
                if(mine && Fenced(cartAt)) return new("park","Let go of the cart",HudIcon.Pack,cartAt+Vector3.up,"E. Then get what is on it inside",0,0,true);
                Lane(cartAt,-1,true,out var bend,out float back);
                return mine ? new("cart/home","Bring the cart home. It is dark",HudIcon.House,door,"It hears the wheels. Let go and hide if it comes",0,0,true,bend+Vector3.up*1.2f,back) :
                    new("cart/back","Take the cart and get home",HudIcon.Pack,cartAt+Vector3.up,"What stays out here is gone by morning",0,0,true);
            }
            if(free>0 && Bold(me) && Glow(here,door) is LootItem glow && glow) return new("relic",$"A relic glows in the forest: ${CampaignRules.Raw(Relics)}",HudIcon.Artifact,glow.transform.position+Vector3.up*.6f,
                "The wolf hunts whoever carries it. Bring it home before dawn");
            return new("home","Get back to the cabin",HudIcon.House,door,"The wolf is out",0,0,true);
        }
    }
}
