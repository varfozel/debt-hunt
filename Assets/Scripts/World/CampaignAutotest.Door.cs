using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // The leaf of the cabin stands open in nobody's way, and the bench answers to whoever stands before it with something for it.
    internal sealed partial class CampaignAutotest
    {
        // What the screen asks of him in a night: one thing at a time, and no gate falls that nobody has spoken of.
        sealed class Orders_
        {
            static readonly string[] fight={"Hurt it","Throw scrap","stop it","lamp in its eyes"},
                hides={"Get inside","Shut the door","Crouch in the dark","Lose it","Get out of its way","Go inside"};
            readonly CampaignAutotest test;
            readonly HashSet<string> named=new(),against=new(),unnamed=new(),late=new(),thieves=new();
            float both,gone,robbed;
            int chased,hidden;
            internal Orders_(CampaignAutotest test) { this.test=test; }
            static bool Any(string text,string[] words)
            {
                foreach(string one in words) if(text.Contains(one)) return true;
                return false;
            }
            internal void Watch()
            {
                var state=test.State;
                // The goal is chosen four times in a second of the real clock, however fast the night of the test runs.
                float dt=Time.unscaledDeltaTime;
                if(!test.Day.IsNight || test.Body.IsDead) return;
                Quiet_();
                var aim=state.Aim;
                string goal=(aim.text ?? "")+". "+(aim.more ?? "");
                bool torn=(aim.text ?? "").Contains("gate is torn");
                int gates=state.Scenery.Gates.Count;
                for(int i=0;torn && i<gates;i++) if(CampaignState.Speaks_(aim.text,state.GateName(i)) && !named.Contains(state.GateName(i))) unnamed.Add(aim.text);
                bool clash=false,speaks=false;
                foreach(string said in CampaignHud.TestLines.ToArray())
                {
                    for(int i=0;i<gates;i++) if(CampaignState.Speaks_(said,state.GateName(i))) named.Add(state.GateName(i));
                    if(Any(said,fight) && Any(goal,hides) || Any(said,hides) && Any(goal,fight)) { clash=true; if(both>.7f) against.Add($"'{said}' beside '{aim.text}'"); }
                    if(!state.Thief && said.StartsWith("It has the ",StringComparison.Ordinal) && !said.StartsWith("It has the bench",StringComparison.Ordinal)) speaks=true;
                }
                both=clash ? both+dt : 0;
                for(int i=0;i<gates;i++) if(CampaignState.Speaks_(goal,state.GateName(i))) named.Add(state.GateName(i));
                gone=speaks || aim.id=="thief" && !state.Thief ? gone+dt : 0;
                if(gone>.9f) late.Add(aim.text);
                if(state.Thief is {} thief)
                {
                    robbed+=dt;
                    bool lets=state.Pressed(test.Body,test.Feet,thief);
                    if(robbed>.7f && !lets && aim.id=="thief") chased++;
                    else if(robbed>.7f && lets && aim.id!="thief") hidden++;
                    // The other one may just have come near, or gone: the goal is chosen a few times in a second.
                    wrong=robbed>.7f && lets==(aim.id=="thief") ? wrong+dt : 0;
                    if(wrong>.7f) thieves.Add($"'{aim.text}' while it carries {thief.InJaws}");
                }
                else robbed=wrong=0;
            }
            float wrong,came=-1;
            int quiet,quietAt;
            readonly List<string> holds=new(),early=new();
            // From the arrival of the quiet one at a gate to its fall: at every gate as long as at an undisturbed first one.
            void Quiet_()
            {
                var state=test.State;
                int step=(int)state.Level(CampaignState.Act2),gate=(int)state.Level(CampaignState.Act2Gate);
                if(step==2 && (quiet!=2 || gate!=quietAt)) came=Time.time;
                if(!state.Powered) came=-1;     // nothing holds it then
                if(step==3 && quiet==2 && came>=0)
                {
                    float held=Time.time-came;
                    string line=FormattableString.Invariant($"{state.GateName(gate)} {held:0.0} s");
                    holds.Add(line);
                    if(held<CampaignRules.QuietTouch-CampaignRules.TouchFirst+CampaignRules.TearAfter-1.5f) early.Add(line);
                }
                quiet=step;
                quietAt=gate;
            }
            internal void Tell(int night)
            {
                test.Check($"night {night}: no gate falls to the quiet one before its time",early.Count==0,string.Join(", ",holds));
                test.Check($"night {night}: no sentence against the goal",against.Count==0,string.Join(" / ",against.Take(3)));
                test.Check($"night {night}: every torn gate was named before",unnamed.Count==0,string.Join(" / ",unnamed.Take(3)));
                test.Check($"night {night}: what a wolf had goes with it",late.Count==0,string.Join(" / ",late.Take(3)));
                test.Check($"night {night}: the goal is the thief as long as it carries something",thieves.Count==0,string.Join(" / ",thieves.Take(3)));
                test.Note($"orders of night {night}: {chased} frames after the thief, {hidden} frames in hiding from the other, named {string.Join(", ",named)}");
            }
        }

        bool weighed;
        // All within one frame: one of the two has the clock between its teeth, the other one is far away, near, and near on the wrong side of the wire.
        void ThiefOrOther_()
        {
            var two=Hunt.Out.Take(2).ToArray();
            var stood=two.Select(w=>w.transform.position).ToArray();
            var had=two[0].InJaws;
            var feet=Me.transform.position;
            Vector3 home=State.Home.transform.position,yard=State.HomeDoor.ClosedAt-State.HomeDoor.Inward*5;
            string Goal_(Vector3 me,Vector3 other)
            {
                Me.transform.position=me;
                two[1].transform.position=other;
                var goal=State.TestDark(Body);
                return goal.id+": "+goal.text+" | "+goal.more;
            }
            two[0].TestJaws("Loot_Clock|0");
            two[0].transform.position=yard+Vector3.right*3;
            string far=Goal_(yard,home+Vector3.forward*80),near=Goal_(yard,yard+Vector3.right*8),room=Goal_(State.Home.transform.TransformPoint(0,1,.5f),yard);
            two[0].TestJaws(had);
            string none=Goal_(yard,home+Vector3.forward*80);
            for(int i=0;i<2;i++) two[i].transform.position=stood[i];
            Me.transform.position=feet;
            Check("alone with the thief the goal is the thief",far.StartsWith("thief: It has the grandfather clock") && far.Contains("lets go"),far);
            Check("with the other one beside him it is the house",near.StartsWith("inside: Get inside"),near);
            Check("and in the house the door or the dark",room.StartsWith("door:") || room.StartsWith("hide:"),room);
            Check("without a thief nobody speaks of one",!none.StartsWith("thief"),none);
        }

        IEnumerable<Step> Doorway_()
        {
            Quick();
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the open leaf",60,LeafAside_());
            yield return Do("the floor before the bench",60,BeforeBench_());
            if(Blind) yield break;
            yield return Must("a picture",120,Film(1280,720));
            yield return Do("five pictures",600,DoorPictures_());
        }

        Vector3 InHouse_(float x,float y,float z) => State.Home.transform.TransformPoint(x,y,z);

        IEnumerator Stands_(bool open)
        {
            var door=State.HomeDoor;
            if(State.On(door.id+"/broken")) State.TestLevel(door.id+"/broken",0);
            if(door.opened!=open) State.Use(door.id,Me.gameObject);
            yield return Wait(1.5f);
            Need(open ? "the door stands open" : "the door is shut",door.opened==open);
        }

        IEnumerator LeafAside_()
        {
            yield return Stands_(true);
            var door=State.HomeDoor;
            var wood=door.GetComponent<BoxCollider>();
            Physics.SyncTransforms();
            var home=State.Home.transform;
            Vector3 lie=home.InverseTransformPoint(wood.transform.TransformPoint(wood.center));
            Note(FormattableString.Invariant($"the middle of the leaf at {lie:0.00} of the house, turned {Vector3.Angle(wood.transform.forward,door.Inward):0} degrees"));
            var half=Vector3.Scale(wood.size,wood.transform.lossyScale)*.5f-Vector3.one*.015f;
            var meets=Physics.OverlapBox(wood.transform.TransformPoint(wood.center),half,wood.transform.rotation,~0,QueryTriggerInteraction.Collide)
                .Where(c=>c!=wood && c is not TerrainCollider && !c.GetComponentInParent<PlayerHealth>()).Select(c=>c.transform.parent ? c.transform.parent.name+"/"+c.name : c.name).ToArray();
            Check("nothing stands in the open leaf",meets.Length==0,string.Join(", ",meets));
            Check("it swings through the room, not through the porch",Vector3.Dot(door.TestMiddle(.5f)-door.ClosedAt,door.Inward)>.4f,
                FormattableString.Invariant($"{Vector3.Dot(door.TestMiddle(.5f)-door.ClosedAt,door.Inward):0.00} m inside at half way"));
            // With wide arms he needs as much room as without: what counts is the way of his middle.
            foreach(string key in new[]{"sale","pay","stove","radio","bunk"})
            {
                if(Reach(Device(State.Home.Socket(key)),out var spot)==0) { Check("a place to stand at "+key,false); continue; }
                float Pass_(Vector3 from,Vector3 to)
                {
                    float least=99;
                    for(int i=0;i<=60;i++)
                    {
                        var p=Vector3.Lerp(from,to,i/60f)+Vector3.up;
                        least=Mathf.Min(least,Flat(p,wood.ClosestPoint(p)));
                    }
                    return least;
                }
                // To the bench: the middle of its front. From the threshold the post of the frame itself is nearer than .45 m to the straight line.
                var goal=key=="sale" ? InHouse_(1.55f,0,-1.2f) : spot.foot;
                float sill=Pass_(door.ClosedAt,goal),step=Pass_(door.ClosedAt+door.Inward*.5f,goal);
                Check($"the way to {key} passes the leaf",step>=.45f && sill>=.25f,FormattableString.Invariant($"{sill:0.00} m from the threshold, {step:0.00} m from one step inside"));
            }
            // On foot from the doorway to the bench, and the leaf never comes before his eyes.
            foreach(string load in new[]{"","Loot_Television"})
            {
                EmptyPockets();
                if(load.Length>0) yield return InArms_(load);
                Reach(Device(State.Home.Socket("sale")),out var bench);
                Warp(door.ClosedAt+door.Inward*-.6f);
                yield return Frames(2);
                float hits=0;
                for(float t=0;t<4 && Flat(Feet,bench.foot)>.35f;t+=Time.deltaTime)
                {
                    Look(bench.aim);
                    Hull.Move(Vector3.ProjectOnPlane(bench.foot-Feet,Vector3.up).normalized*2.6f*Time.deltaTime+Vector3.down*.02f);
                    yield return null;
                    if(ReferenceEquals(Focus(),door)) hits+=2.6f*Time.deltaTime;
                }
                Check($"he gets to the bench {(load.Length>0 ? "with a television" : "with empty hands")}",Flat(Feet,bench.foot)<.6f,$"{Flat(Feet,bench.foot):0.00} m");
                Check("the door speaks for less than a step",hits<.45f,FormattableString.Invariant($"{hits:0.00} m of the way"));
            }
            EmptyPockets();
        }

        IEnumerator InArms_(string prefab)
        {
            var thing=State.TestGive(prefab,Me.transform.position+Me.transform.forward*.8f);
            yield return Frames(3);
            thing.Interact(Me.gameObject);
            yield return Wait(.4f);
            Need(prefab+" is in his arms",Bag.Carried is LootItem held && held.Prefab==prefab);
        }

        IEnumerator BeforeBench_()
        {
            State.TestBench("");
            State.TestLevel(CampaignState.PartsTin,9);
            // An earlier step may have bolted them on.
            foreach(var craft in new[]{CampaignRules.Craft.Metal,CampaignRules.Craft.Electric}) State.TestLevel(CampaignState.MachineId(craft),0);
            var wood=State.Bench.GetComponent<BoxCollider>();
            foreach(string load in new[]{"Loot_DrillPress","Loot_Television"})
            {
                EmptyPockets();
                Warp(InHouse_(.6f,0,-1.2f));
                yield return Frames(2);
                yield return InArms_(load);
                foreach(float off in new[]{1.1f,1.7f,2.1f})
                {
                    var edge=wood.ClosestPoint(InHouse_(0,1,-1.2f));
                    var foot=edge-State.Home.transform.right*off;
                    foot.y=State.Home.transform.position.y;
                    Warp(foot);
                    yield return Frames(3);
                    var floor=edge-State.Home.transform.right*.5f;
                    floor.y=State.Home.transform.position.y;
                    Look(floor);
                    yield return Frames(2);
                    var seen=Focus() as Component;
                    Check(FormattableString.Invariant($"{load}, {off:0.0} m before the bench, eyes on the floor"),seen && seen.GetComponentInParent<WorldDevice>()==State.Bench,seen ? seen.name : "nothing");
                    Look(foot-State.Home.transform.right*2+Vector3.up);
                    yield return Frames(2);
                    Check("with his back to it the bench is silent",!ReferenceEquals(Focus(),State.Bench));
                }
            }
            // Out of the hand: the soldering set and scrap.
            foreach(string load in new[]{"Loot_SolderSet","Loot_ScrapMetal"})
            {
                EmptyPockets();
                Warp(InHouse_(.6f,0,-1.2f));
                yield return Frames(2);
                State.TestGive(load,Me.transform.position+Me.transform.forward*.8f).Interact(Me.gameObject);
                yield return Wait(.4f);
                int slot=-1;
                for(int i=0;i<PlayerInventory.SlotCount;i++) if(Bag.GetSlot(i) is LootItem one && one && one.Prefab==load) slot=i;
                Need(load+" is in a pocket",slot>=0);
                foreach(bool hand in new[]{true,false})
                {
                    if(hand) Bag.SelectSlot(slot); else Bag.SelectSlot((slot+1)%PlayerInventory.SlotCount);
                    yield return new WaitForSecondsRealtime(.4f);
                    var edge=wood.ClosestPoint(InHouse_(0,1,-1.2f));
                    var foot=edge-State.Home.transform.right*2.1f;
                    foot.y=State.Home.transform.position.y;
                    Warp(foot);
                    yield return Frames(3);
                    var floor=edge-State.Home.transform.right*.5f;
                    floor.y=foot.y;
                    Look(floor);
                    // Goal and prompt are chosen a few times in a second of the real clock.
                    yield return new WaitForSecondsRealtime(.6f);
                    var seen=Focus() as Component;
                    bool speaks=seen && seen.GetComponentInParent<WorldDevice>()==State.Bench;
                    string says=speaks ? State.Bench.GetInteractionPrompt().Replace("\n"," / ") : "nothing";
                    // Out of the pocket it speaks to whom the goal has sent there.
                    if(hand || State.Aim.id is "bolt" or "parts" or "sell") Check($"{load} in {(hand ? "his hand" : "his pocket")}, 2.1 m before the bench",speaks,$"{says}, goal {State.Aim.id}: {State.Aim.text}");
                    else Note($"{load} in his pocket: {says}, goal {State.Aim.id}: {State.Aim.text}");
                    if(!hand && State.Aim.id=="bolt") Check("and names the key",says.Contains($"[{slot+1}] Take"),says);
                }
            }
            EmptyPockets();
        }

        IEnumerator DoorPictures_()
        {
            yield return Stands_(true);
            IEnumerator Shot_(string name,Vector3 foot,Vector3 at)
            {
                if(!float.IsNaN(foot.x)) Warp(foot);
                yield return Frames(4);
                for(int i=0;i<20;i++) { Look(at); yield return null; }
                Snap(name);
                yield return Frames(2);
            }
            yield return Shot_("open from inside",InHouse_(-.6f,0,.6f),InHouse_(1.1f,1.1f,-2.4f));
            yield return Shot_("open from the porch",InHouse_(-.5f,0,-4.6f),InHouse_(.6f,1.2f,-1.6f));
            yield return Shot_("open from the bunk side",InHouse_(1.4f,0,.2f),InHouse_(1.5f,1.1f,-2.4f));
            Warp(InHouse_(0,0,-1.7f));
            yield return InArms_("Loot_Television");
            for(int k=0;k<3;k++) yield return Shot_("to the bench "+k,InHouse_(.05f+.35f*k,0,-2.4f+.35f*k),InHouse_(2.6f,.8f,-1.2f));
            EmptyPockets();
            var wolf=WerewolfAI.All.FirstOrDefault(w=>w);
            if(wolf)
            {
                var away=Me.transform.position;
                Warp(InHouse_(-.4f,0,1.4f));
                wolf.transform.SetPositionAndRotation(State.HomeDoor.ClosedAt,Quaternion.LookRotation(State.HomeDoor.Inward));
                if(wolf.TryGetComponent<UnityEngine.AI.NavMeshAgent>(out var agent)) agent.Warp(State.HomeDoor.ClosedAt);
                yield return Shot_("the wolf in the door",new Vector3(float.NaN,0,0),State.HomeDoor.ClosedAt+Vector3.up*1.2f);
            }
            State.BreakDoor(State.HomeDoor);
            yield return Wait(2);
            yield return Shot_("the broken door",InHouse_(-.6f,0,.6f),InHouse_(.3f,.6f,-2.2f));
            State.TestLevel(State.HomeDoor.id+"/broken",0);
            yield return Wait(1.5f);
            yield return Shot_("mended",InHouse_(-.6f,0,.6f),InHouse_(.6f,1.1f,-2.4f));
        }
    }
}
