using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed partial class CampaignScenery
    {
        // What stands or lies there on this machine.
        internal Vector3 TestLeaf(int gate) => gateSets[gate].bodies[0].position;
        internal bool TestClaws => claws && claws.gameObject.activeSelf;
        internal bool TestLineBitten => lineBitten ? lineBitten.gameObject.activeSelf : state.On(CampaignState.Line);
    }

    // The siege with two people over the wire: both see the same, and the one who came in can do the same as the one who opened the game.
    internal sealed partial class CampaignAutotest
    {
        // The hunt itself lives on the machine of the host. The guest has the animals.
        static IEnumerable<WerewolfAI> Abroad => WerewolfAI.All.Where(w=>w && w.IsActiveInWorld);
        int ActAt => (int)State.Level(CampaignState.ActGate);

        IEnumerator HostSiege()
        {
            friendGuarded=guarded=true;
            if(!Day.IsNight) { Day.SetPaused(false); Day.ForceStartNight(); yield return Rest(1); }
            Day.SetPaused(true);
            Money(0);
            foreach(var i in LootItem.All.ToArray()) if(i && !i.IsInInventory && CampaignRules.Heavy(i.Prefab) && State.Fenced(i.transform.position)) i.OnSold();
            State.TestBench("");
            State.TestLoad("Loot_Television");
            State.TestLevel(CampaignState.PartsTin,9);
            State.TestTank(100);
            Inside();
            HaveCurrent();
            State.TestQuiet();
            yield return NextAct(0);
            Flag("sign");
            yield return Meet("at-gate",60);
            // The light of the guest is seen by the wolf, who lives on the machine of the host.
            yield return Soon("the friend's lamp drives it from the gate",60,()=>ActAt!=0 || State.AnyTorn || State.Level(CampaignState.Act)==0,()=>State.TestRaid);
            Check("before it has torn anything",!State.AnyTorn && ActAt!=0,State.TestRaid);
            Flag("driven");
            yield return Meet("lamp-off",30);

            State.TestQuiet();
            yield return NextAct(0);
            yield return Soon("a gate gives way",150,()=>State.AnyTorn,()=>State.TestRaid);
            int gate=Enumerable.Range(0,State.Scenery.Gates.Count).First(i=>State.On(CampaignState.GateId(i)));
            yield return Rest(1);
            Flag("torn",Put(State.Scenery.TestLeaf(gate))+" "+gate);
            yield return Soon("it has the thing in its jaws",90,()=>Hunt.Out.Any(w=>w.InJaws!=""),()=>State.TestRaid);
            Flag("jaws",Hunt.Out.First(w=>w.InJaws!="").InJaws);
            yield return Meet("jaws-seen",30);
            if(!State.On(CampaignState.Line)) { Note("this act went past the line"); State.TestLevel(CampaignState.Line,1); }
            Flag("line");
            yield return Meet("line-seen",30);
            State.TestQuiet();
            foreach(var w in Hunt.Out.ToArray()) w.Release();
            Flag("work");
            yield return Meet("mended",120);
            Check("the guest has mended the line",!State.On(CampaignState.Line));
            Check("the guest has mended the gate",!State.On(CampaignState.GateId(gate)));

            State.TestLoad();
            State.TestBench("Loot_Register");
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            Inside();
            yield return NextAct(-1);
            yield return Soon("it is at the door",120,()=>State.DoorUnderAttack && State.Scenery.TestClaws,()=>State.TestRaid);
            Flag("door");
            yield return Meet("door-seen",60);
            State.TestQuiet();
            State.TestBench("");
            HaveCurrent();
            Hunt.Calm();
            Unbitten();
            friendGuarded=guarded=false;
        }

        IEnumerator GuestSiege()
        {
            yield return Meet("sign",200);
            Warp(Behind(0,5));
            Lamp(true);
            Flag("at-gate");
            float end=Time.time+90;
            var driven=Meet("driven",120);
            bool flinched=false;
            while(driven.MoveNext())
            {
                var wolf=Abroad.OrderBy(w=>Flat(w.transform.position,Feet)).FirstOrDefault();
                Look(wolf && Time.time<end ? wolf.transform.position+Vector3.up*1.7f : State.Scenery.Gates[0].position+Vector3.up*1.5f);
                flinched|=wolf && wolf.TestSquints;
                yield return driven.Current;
            }
            Check("it holds a paw before its eyes here, too",flinched);
            Lamp(false);
            Inside(false);
            Flag("lamp-off");

            Vector3 leaf=default;
            int gate=0;
            yield return Meet("torn",220,t=>{ leaf=Point(t); gate=int.Parse(t.Split(' ').Last()); });
            yield return Soon("the same gate is torn here",10,()=>State.On(CampaignState.GateId(gate)));
            yield return Rest(.5f);
            Check("and lies in the same place",Vector3.Distance(State.Scenery.TestLeaf(gate),leaf)<.3f,$"{Vector3.Distance(State.Scenery.TestLeaf(gate),leaf):0.00} m");
            string word="";
            yield return Meet("jaws",120,t=>word=t);
            yield return Soon("the same thing is in its jaws here",5,()=>Abroad.Any(w=>w.InJaws==word),()=>string.Join(",",Abroad.Select(w=>w.InJaws)));
            yield return Soon("and there is a body to it",3,()=>Abroad.Any(w=>w.InJaws==word && w.TestHeld && Vector3.Distance(w.TestHeld.position,w.transform.position)<3.2f));
            Flag("jaws-seen");
            yield return Meet("line",30);
            yield return Soon("the line is bitten here",5,()=>State.On(CampaignState.Line) && State.Scenery.TestLineBitten);
            Flag("line-seen");
            yield return Meet("work",60);
            yield return Press(Device(State.Home.Socket("generator")),7);
            yield return Soon("the line is whole",8,()=>!State.On(CampaignState.Line));
            yield return Press(Device(CampaignState.GateId(gate)),7);
            yield return Soon("the gate is whole",8,()=>!State.On(CampaignState.GateId(gate)) && !State.Scenery.TornGate(gate).activeSelf);
            Inside(false);
            Flag("mended");
            yield return Meet("door",160);
            yield return Soon("the marks of its claws are on the door here",6,()=>State.Scenery.TestClaws);
            Flag("door-seen");
        }
    }
}
