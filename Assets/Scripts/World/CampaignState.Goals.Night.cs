using UnityEngine;

namespace DebtHunt.World
{
    // The goal by night: where it is, what it does there and what helps; between its visits what is torn, and the bench.
    public sealed partial class CampaignState
    {
        static readonly string[] sides={"north","northeast","east","southeast","south","southwest","west","northwest"};
        // Two gates never have the same name: the finer word is only used when the plain one would fit both.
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
        Vector3 GateSpot(int gate) => gate>=0 && gate<scenery.Gates.Count ? scenery.Gates[gate].position+Vector3.up*1.5f : Home.transform.position;

        // For the book of the self-test.
        internal string Holes()
        {
            string all=Broken ? "door broken" : Ajar ? "door open" : "door shut";
            for(int i=0;i<scenery.Gates.Count && i<gateIds.Length;i++) if(On(gateIds[i])) all+=", "+GateName(i)+" torn";
            return all+(On(Hostage) ? ", generator taken" : On(Line) ? ", fuel line cut" : On(Power) ? ", power on" : ", power off");
        }

        internal int ActNow => Mathf.RoundToInt(Level(Act));

        Goal Dark(PlayerHealth me,Vector3 here)
        {
            bool home=Fenced(here),mine=CartPuller==me.transform;
            Vector3 bench=Device("sale",1),door=Device("door",1.1f);
            int act=ActNow;
            if(!home || mine) return Outside(me,here,door,mine);
            if(relicHeld && act<4) return new("sell/relic","Sell the relic before dawn",HudIcon.Artifact,bench,Word(OnBench).Length>0 ? "Take it in your hand and press E. By dawn it is dust" : "By dawn it is dust",0,0,act<2);
            if(arms && (act==2 || act==3)) return new("lay","Put it down, G. You need your hands",HudIcon.Pack,null,act==2 ? $"It is at the {GateName(Mathf.RoundToInt(Level(ActGate)))}. Your lamp in its eyes holds it off" : "It is coming in",0,0,true);
            // Without current nothing holds it at the gate, and with one heart the next bite is the last: then the lamp is no plan.
            bool meek=(act==1 && !Silent || act==2) && (!Powered || !Bold(me));
            if(meek && !Indoors(here) && !(arms && act==1)) return new("inside",$"Something is at the {GateName(Mathf.RoundToInt(Level(ActGate)))}. Get inside",HudIcon.House,Inner,Powered ? "One more bite kills you" : "The fence is dead. Nothing stops it out there",0,0,true);
            if(meek && Ajar && !arms) return new("door","Shut the door",HudIcon.House,door,Powered ? "It is at the fence" : "The fence is dead. Nothing stops it out there",0,0,true);
            if(act>1 && !meek && Visit_(me,here,door,act) is {id: not null} threat) return threat;
            if(arms) return Arms(here,true);
            if(act==1 && !Silent && !meek)
            {
                int gate=Mathf.RoundToInt(Level(ActGate));
                return new("sign",$"Something is at the {GateName(gate)}",HudIcon.Wolf,GateSpot(gate),Powered ? "Your lamp in its eyes holds it off. Or stay at the bench" : "The fence is dead. Nothing stops it out there",0,0,true);
            }
            if(meek)
            {
                // The bench stands behind the door. It hears the work, but it was coming anyway.
                if(Powered && benchDone is >0 and <CampaignRules.Whole && Work(here,false) is {id: "mend"} on) return on;
                return new("quiet",Powered ? "It is at the fence. Crouch in the dark, away from the door" : "No power tonight. Crouch in the dark, away from the door",HudIcon.Moon,null,Powered ? "One more bite kills you" : "There is no fence. It comes to the door at once");
            }
            if(me.CurrentHearts<me.MaxHearts && Cure(me,here,true) is {id: not null} cure) return cure;
            // What it broke comes first: it will be back in half a minute.
            if(On(Line) && Parts>=LineParts) return new("line","Mend the fuel line",HudIcon.Hammer,scenery.GeneratorPosition,(LineParts==1 ? "Hold E, one part." : $"Hold E, {LineParts} parts.")+" Then start the generator again",0,0,true);
            if(!On(Hostage) && !On(Power) && !On(Line) && CanStart) return Engine(here,true);
            for(int i=0;i<scenery.Gates.Count && i<gateIds.Length;i++)
            {
                if(!On(gateIds[i]) || Parts<1) continue;
                return new("gate",$"Mend the {GateName(i)}",HudIcon.Hammer,GateSpot(i),"Hold E, one part. Until then it walks in as it likes",0,0,true);
            }
            if(Broken && Parts>0) return new("fix","Mend the cabin door",HudIcon.Hammer,door,"Hold E, one part",0,0,true);
            if(On(Wrecked) && Parts>=CampaignRules.MendBench.parts) return new("fix/bench","Set the bench right",HudIcon.Hammer,bench,$"Hold E, {CampaignRules.MendBench.parts} parts. The machines are still in place");
            if(!On(Hostage) && Level(Fuel)<TonightNeeds && (canHeld || Can() || fuelLack>Spare && Orders())) return Engine(here,false);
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
            if(Bold(me) && Glow(here,door) is LootItem glow && glow && free>0) return new("relic",$"A relic glows in the forest: ${CampaignRules.Raw(Relics)}",HudIcon.Artifact,glow.transform.position+Vector3.up*.6f,
                "Only for the brave. Or stay in and guard what you have");
            if(Broken || On(Line)) return new("broken","No parts left to mend it. Stay out of its sight",HudIcon.Wolf,null,"Scrap and old tools are parts");
            if(!Powered) return new("quiet","No power tonight. Crouch in the dark, away from the door",HudIcon.Moon,null,"There is no fence. It comes to the door at once");
            if(Ajar) return new("door",Indoors(here) ? "Shut the door" : "Go in and shut the door",HudIcon.House,door,"It comes back several times a night");
            if(!Indoors(here)) return new("inside","Go inside",HudIcon.House,Inner,"It comes back several times a night");
            return new("wait","Listen. It comes back before dawn",HudIcon.Moon,null,Silent ? "It makes no sound. When a lamp stutters, it is near" : "Watch the gates: crows, rattling cans, sparks");
        }

        // A relic brings less than a medkit costs. Nobody wounded is sent out for one, and nobody far.
        bool Bold(PlayerHealth me) => me.CurrentHearts>1 && !Bleeding(me);

        // The middle of the room: a mark on the door would send him to the door, and E would shut it before his nose.
        Vector3 Inner => Home.transform.TransformPoint(0,1.2f,-.6f);

        // From its first touch of the wire until it goes.
        Goal? Visit_(PlayerHealth me,Vector3 here,Vector3 door,int act)
        {
            int gate=Mathf.RoundToInt(Level(ActGate));
            bool inside=Indoors(here);
            switch(act)
            {
                case 2: return new("wire",$"It is at the {GateName(gate)}. Your lamp in its eyes holds it off",HudIcon.Wolf,GateSpot(gate),
                    On(Surged) || Level(Fuel)<=CampaignRules.SurgeFuel ? "Every touch of the wire costs fuel" : "Or hold E at the generator: the surge throws it off, once a night",0,0,true);
                case 3: return inside ? Ajar ? new("door",$"The {GateName(gate)} is torn. Shut the door",HudIcon.House,door,"It comes for the best thing you have",0,0,true) :
                        new("hide",$"The {GateName(gate)} is torn. It is in the yard",HudIcon.Wolf,door,"Lean on the door when it comes",0,0,true) :
                    new("inside",$"The {GateName(gate)} is torn. Get inside",HudIcon.House,Inner,"Shut the door behind you",0,0,true);
                case 4: return !inside ? new("inside","It is in the yard. Get out of its way",HudIcon.Wolf,Inner,"It wants the best thing you have, not you",0,0,true) :
                    Ajar ? new("door","Shut the door",HudIcon.House,door,"It is in the yard",0,0,true) :
                    Broken ? Hide() : me.CurrentHearts<2 ? new("hide","It is at the door. Crouch in the dark, away from the door",HudIcon.Wolf,null,"One more bite kills you",0,0,true) : new("lean","Lean on the door. Hold E",HudIcon.House,door,"It holds longer with your back against it",0,0,true);
                case 5: return Hide();
                default: return null;
            }
        }
        static Goal Hide() => new("hide","It is inside. Crouch in the dark, away from the door",HudIcon.Wolf,null,"It takes one thing and goes. Or stand in its way",0,0,true);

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
