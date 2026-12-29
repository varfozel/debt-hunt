using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // The way home with a load: the strap, the ruts, the tree, and what the radio sells for the cart. Needs the keys.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Transports()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            if(Argument("-dhwho")=="shots")
            {
                yield return Must("enter",600,Enter(report.seed));
                yield return Do("pictures",200,HaulingSeen());
                yield return Do("leave",120,LeaveIfInside());
                yield break;
            }
            foreach(int code in Argument("-dhcodes",report.seed+",777,24489,103").Split(',').Select(int.Parse))
            {
                yield return Chapter("forest "+code);
                yield return Must("enter "+code,600,Enter(code));
                yield return Do("where they are",60,HazardsLaid());
                yield return Do("no place is cut off",60,NothingCutOff());
            }
            yield return Chapter("by hand");
            yield return Must("enter",600,Enter(report.seed));
            yield return Do("the radio sells them",60,CartGoods());
            yield return Do("one strap",90,OneStrap());
            yield return Do("over the ruts and around them",300,OverRuts());
            yield return Do("saved in the ruts",400,SavedInRuts());
            yield return Do("what the wolf hears",120,HeardFrom());
            yield return Do("the tree",300,TreeDown());
            yield return Do("the clear road stays clear",400,StaysClear());
            yield return Do("the job of day 2",60,JobPaysStrap());
            yield return Do("leave",120,LeaveIfInside());
        }

        // With --window: what a player sees of it. Nobody but a person can judge these.
        IEnumerator HaulingSeen()
        {
            Slow();
            State.TestStill=true;
            Day.SetPaused(true);
            RoadBare();
            IEnumerator Shot(string name)
            {
                yield return Rest(1.2f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Pictures,name+".png"));
                yield return Rest(.6f);
            }
            State.TestLevel(Rules.StrapId,1);
            State.TestLoad(Tv);
            InYard();
            yield return Rest(1);
            Look(State.Scenery.TestCargoAt(0));
            yield return Shot("cart_loose");
            yield return PressX(0);
            yield return Shot("cart_strapped");
            State.TestLoad();
            foreach(string id in new[]{CampaignState.RutsId,CampaignState.TreeId})
            {
                if(id==CampaignState.TreeId) State.TestLevel(id,CampaignState.InTheWay);
                var pose=State.PoseOf(id);
                foreach(float back in new[]{-19f,-9f})
                {
                    if(State.Ground(pose.position+pose.rotation*new Vector3(0,0,back),out var floor)) Warp(floor);
                    yield return Rest(1);
                    Look(pose.position+Vector3.up*.3f);
                    yield return Shot($"{id.Substring(5)}_{-back:0}");
                }
            }
            State.TestLevel(CampaignState.TreeId,CampaignState.Cleared);
            yield return Shot("tree_cleared");
            Money(75);
            Need("the shop is reached",Reach(Device(State.Home.Socket("radio")),out var spot)>0);
            Warp(spot.foot);
            paused=true;
            CampaignMenu.Show(CampaignMenu.Page.Shop);
            yield return Shot("shop");
            CampaignMenu.Close();
            yield return Frames(3);
            CampaignMenu.Show(CampaignMenu.Page.Journal);
            yield return Shot("journal");
            CampaignMenu.Close();
            paused=false;
            Quick();
        }

        // --- where -------------------------------------------------------------------------------------------------

        IEnumerator HazardsLaid()
        {
            foreach(string id in new[]{CampaignState.RutsId,CampaignState.TreeId})
            {
                bool there=id==CampaignState.RutsId ? (int)State.Level(id)==CampaignState.InTheWay : State.On(id+"/plan");
                if(!Check(id+" has a place",there,State.Level(id))) continue;
                var at=State.PoseOf(id).position;
                Check(id+" lies on a road",RoadTo(at)<.8f,RoadTo(at));
                Check(id+": the way around is beside the road",!State.Scenery.OnRoad(State.AroundIt(id)));
                Measure($"{id} from the cabin",Flat(at,State.Home.transform.position),"m");
            }
            Same("the tree still stands",State.TreeState,0);
            // How long two of them go home with six pieces, one pulls and one pushes, before the road asks something of them.
            for(int rank=1;rank<=CampaignState.BigSites;rank++)
            {
                var way=State.TestWay(State.SiteOfRank(rank));
                float gone=0,last=0,most=0;
                for(int i=1;i<way.Count;i++)
                {
                    gone+=Vector3.Distance(way[i-1],way[i]);
                    if(!new[]{CampaignState.RutsId,CampaignState.TreeId}.Any(id=>Flat(State.PoseOf(id).position,way[i])<Vector3.Distance(way[i-1],way[i])*.5f+1)) continue;
                    most=Mathf.Max(most,gone-last);
                    last=gone;
                }
                Measure($"rank {rank}, home with six",gone/Rules.CartPace(6,true,true),"s");
                Measure($"rank {rank}, longest stretch with nothing",Mathf.Max(most,gone-last)/Rules.CartPace(6,true,true),"s");
            }
            yield break;
        }

        // The wolf's map knows the trunk, too. A whole way through the forest is more than it answers at once, so it is asked in pieces of the road.
        IEnumerator NothingCutOff()
        {
            var path=new NavMeshPath();
            string Broken_()
            {
                var gaps=new List<string>();
                for(int site=1;site<=CampaignState.BigSites;site++)
                {
                    var way=State.TestWay(site);
                    // Between the yard of the cabin and the first houses.
                    var home=State.Home.transform.position;
                    var end=State.Grid.locations[site];
                    var marks=way.Where(p=>Flat(p,home)>State.Scenery.Ring+8 && Flat(p,end.transform.position)>end.radius+4).Where((p,i)=>i%5==0)
                        .Where(p=>Flat(p,State.PoseOf(CampaignState.TreeId).position)>9).ToArray();
                    for(int i=1;i<marks.Length;i++)
                    {
                        bool ends=NavMesh.SamplePosition(marks[i-1],out var a,3,NavMesh.AllAreas)&NavMesh.SamplePosition(marks[i],out var b,3,NavMesh.AllAreas);
                        if(!ends || !NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete)
                            gaps.Add($"{State.SiteName(site)} at {marks[i]:0}");
                    }
                }
                return string.Join(", ",gaps);
            }
            Same("every road is whole",Broken_(),"");
            State.TestLevel(CampaignState.TreeId,CampaignState.InTheWay);
            yield return Rest(1);
            yield return Frames(5);
            Check("the trunk is solid",State.Scenery.FallenTree.GetComponent<Collider>().enabled);
            Same("and with the tree down there is a way around",Broken_(),"");
        }

        // --- the radio -----------------------------------------------------------------------------------------------

        IEnumerator CartGoods()
        {
            Need("the shop is reached",Reach(Device(State.Home.Socket("radio")),out var spot)>0);
            Warp(spot.foot);
            yield return Frames(2);
            foreach(var (id,price) in new[]{(Rules.StrapId,50),(Rules.AxleId,60),(Rules.WheelsId,90)})
            {
                int i=Array.FindIndex(Rules.Fittings,f=>f.id==id);
                Same(id+": its price",Rules.Fittings[i].price,price);
                Money(price-1);
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                yield return Frames(2);
                Check(id+": not on credit",!State.On(id));
                Money(price*2);
                for(int k=0;k<2;k++) { State.Buy(CampaignState.FirstFitting+i,Me.gameObject); yield return Frames(2); }
                Check(id+": bought once",State.On(id) && Bank.CurrentMoney==price,Bank.CurrentMoney);
                State.TestLevel(id,0);
            }
            Money(0);
        }

        // --- the strap -------------------------------------------------------------------------------------------------

        // Looks at this thing on the cart and presses X.
        IEnumerator PressX(int thing)
        {
            Look(State.Scenery.TestCargoAt(thing));
            Same("he looks at it",State.Scenery.Aimed(),thing);
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            CampaignKeys.Strike(KeyCode.X);
            yield return Frames(3);
            CampaignKeys.Rest();
            CampaignKeys.On=false;
        }

        IEnumerator OneStrap()
        {
            EmptyPockets();
            State.TestLoad(Tv,"Loot_Generator",Clockwork);
            yield return Frames(3);
            InYard();
            yield return Rest(.15f);
            Check("told what breaks",Ask(Barrow).Contains("fragile"),Ask(Barrow));
            yield return PressX(0);
            Same("no strap, no knot",State.Tied,-1);
            State.TestLevel(Rules.StrapId,1);
            yield return PressX(0);
            Same("the television is held",State.Tied,0);
            Same("one strap is seen",State.Scenery.Cart.Cast<Transform>().Count(t=>t.name=="Strap" && t.gameObject.activeSelf),1);
            yield return PressX(2);
            Same("now the clock, and only that",State.Tied,2);
            Same("the television is loose again",State.Loose(out _),0);
            State.Unload(Me.gameObject,0);
            yield return Frames(3);
            Check("the strap stays on the clock",State.Tied==1 && State.TestCargo[1]==Clockwork,$"{State.Tied} in {State.Word("cart")}");
            Bag.ServerConsume(PlayerInventory.Arms);
            yield return PressX(1);
            Same("and off it",State.Tied,-1);
            yield return PressX(1);
            State.Unload(Me.gameObject,1);
            yield return Frames(3);
            Check("what is lifted down has no strap",State.Tied==-1 && Bag.Carried && Bag.Carried.Prefab==Clockwork);
            yield return PressX(0);
            Same("not with full arms",State.Tied,-1);
            Bag.ServerConsume(PlayerInventory.Arms);
            yield return PressX(0);
            string word=State.Word("cart");
            Check("the wolf takes it, strap or no strap",State.Remove(word,State.Scenery.Cart.position) && State.Tied==-1 && State.CargoCount==0);
            Barrow.Interact(Me.gameObject);
            yield return Frames(3);
            State.TestLoad(Tv);
            yield return Frames(3);
            yield return PressX(0);
            Same("not with the shafts in his hands",State.Tied,-1);
            Barrow.Interact(Me.gameObject);
            var pump=State.TestHand(Me,Tv);
            Check("the card says fragile",pump && State.Inspect(pump).Contains("fragile"));
            Bag.ServerConsume(PlayerInventory.Arms);
        }

        // --- the ruts ------------------------------------------------------------------------------------------------------

        IEnumerator TakeShafts()
        {
            EmptyPockets();
            if(State.CartTaken) yield break;
            if(State.Ground(State.Scenery.Cart.TransformPoint(1.9f,0,.4f),out var beside)) Warp(beside);
            yield return Frames(2);
            State.Use(Barrow.id,Me.gameObject);
            yield return Frames(3);
            Need("he has the shafts",State.CartTaken && State.CartPuller==Me.transform);
        }

        // A line stays for a while before the next one comes, and that is counted by the clock on the wall.
        IEnumerator Lingers() { Slow(); yield return Rest(3); Quick(); }

        // Through it, or around it by the way that was looked for.
        Vector3[] Track_(string id,bool around,bool back=false)
        {
            var pose=State.PoseOf(id);
            float off=State.Level(id+"/side"),flat=id==CampaignState.RutsId ? Rules.RutsLong*.5f+2 : 4;
            var list=new List<Vector3>();
            for(float z=-flat-12;z<=flat+12;z+=1)
            {
                float aside=around ? off*Mathf.SmoothStep(0,1,(flat+6-Mathf.Abs(z))/6) : 0;
                var p=pose.position+pose.rotation*new Vector3(aside,0,z);
                list.Add(State.Ground(p,out var floor) ? floor : p);
            }
            if(back) list.Reverse();
            return list.ToArray();
        }

        float dragged;                  // seconds, below zero: he did not get through
        IEnumerator Drags(Vector3[] way,float most=60)
        {
            yield return TakeShafts();
            // The cart has to stand behind him before he sets out.
            var from=way[0]-(way[1]-way[0]).normalized*3;
            Warp(State.Ground(from,out var floor) ? floor : from,Quaternion.LookRotation(Vector3.ProjectOnPlane(way[1]-way[0],Vector3.up)).eulerAngles.y);
            yield return Frames(2);
            Warp(way[0]);
            yield return Wait(.5f);
            float time=0;
            foreach(var p in way)
                while(Flat(Feet,p)>.35f)
                {
                    var go=Vector3.ProjectOnPlane(p-Feet,Vector3.up).normalized;
                    Me.transform.rotation=Quaternion.LookRotation(go);
                    Hull.Move((go*Me.WalkSpeed*Me.SpeedMultiplier+Vector3.down*4)*Time.deltaTime);
                    if((time+=Time.deltaTime)>most) { dragged=-1; yield break; }
                    yield return null;
                }
            dragged=time;
            yield return Wait(.3f);
        }

        static int CracksOf(string word) { CampaignState.Loaded(word,out int mended); Rules.Unpack(mended,out _,out _,out int cracks); return cracks; }

        IEnumerator OverRuts()
        {
            State.TestStill=true;
            Day.SetPaused(true);
            RoadBare();
            State.TestLevel(Rules.StrapId,1);
            State.TestLevel(CampaignState.TiedId,0);
            string id=CampaignState.RutsId;
            int fault=Rules.AsFound(Tv,0);
            State.TestLoad(Tv+"|"+Rules.Pack(100,0,0),"Loot_Generator|"+Rules.Pack(100,0,0),Clockwork);
            yield return Drags(Track_(id,true));
            Check("around them he gets through",dragged>0,dragged);
            float around=dragged;
            Check("and nothing is cracked",State.TestCargo.All(w=>CracksOf(w)==0) && !State.On(CampaignState.RutsIn),State.Word("cart"));
            Check("he has been warned",State.On(id+"/seen"));
            // The goal, from the side the cart comes from.
            var track=Track_(id,false);
            yield return Drags(track.Take(5).ToArray());
            yield return Lingers();
            yield return Until("the line speaks of the strap",6,()=>State.Aim.id=="strap",()=>State.Aim.id+": "+State.Aim.text);
            State.Use(Barrow.id,Me.gameObject);
            yield return Frames(3);
            if(State.Ground(State.Scenery.Cart.TransformPoint(1.9f,0,.4f),out var beside)) Warp(beside);
            yield return Frames(2);
            yield return PressX(0);
            Same("the television is strapped down on the road",State.Tied,0);
            yield return TakeShafts();
            yield return Lingers();
            yield return Until("now only the way around helps the clock",6,()=>State.Aim.id=="detour",()=>State.Aim.id+": "+State.Aim.text);
            yield return Drags(track);
            Check("through them he is faster",dragged>0 && dragged<around,FormattableString.Invariant($"{dragged:0.0} s, around them {around:0.0} s"));
            Measure("through the ruts",dragged,"s");
            Measure("around the ruts",around,"s");
            var load=State.TestCargo.Select(CracksOf).ToArray();
            Check("the strapped one is whole, the loose clock is cracked, iron does not care",load.SequenceEqual(new[]{0,0,1}),string.Join(",",load));
            Same("the television keeps its price",State.Price(Tv,Rules.Pack(100,0,0)),180);
            yield return Drags(Track_(id,false,true));
            Same("a second drive cracks nothing twice",CracksOf(State.TestCargo[2]),1);
            State.TestLevel(CampaignState.TiedId,0);
            yield return Drags(track);
            Same("a loose television cracks",CracksOf(State.TestCargo[0]),1);
            Same("and is worth less",State.Price(Tv,Rules.Pack(100,0,1)),126);
            State.TestLoad(Tv+"|"+fault);
            yield return Drags(Track_(id,false,true));
            CampaignState.Loaded(State.TestCargo[0],out int now);
            Check("its fault is still known",Rules.Fault(now)==Rules.Fault(fault) && CracksOf(State.TestCargo[0])==1,now);
            Day.SetPaused(false);
        }

        // Nothing of the road events comes between.
        static void RoadBare() => CampaignState.RoadEmpty=true;

        IEnumerator SavedInRuts()
        {
            State.TestStill=true;
            Day.SetPaused(true);
            string id=CampaignState.RutsId;
            State.TestLoad(Tv,Clockwork);
            State.TestLevel(CampaignState.TiedId,2);
            State.TestLevel(CampaignState.RutsIn,0);
            var half=Track_(id,false).Where((p,i)=>i<=22).ToArray();
            yield return Drags(half);
            Check("he stands in the middle of it",State.On(CampaignState.RutsIn) && CracksOf(State.TestCargo[0])==1,State.Word("cart"));
            string load=State.Word("cart");
            var pose=State.PoseOf(id);
            yield return Leave();
            yield return Enter(report.seed,false);
            State.TestStill=true;
            Day.SetPaused(true);
            Same("the same load",State.Word("cart"),load);
            Same("the same strap",State.Tied,1);
            Check("the same ruts",State.PoseOf(id).position==pose.position && (int)State.Level(id)==CampaignState.InTheWay && State.On(Rules.StrapId));
            State.TestLoad(Clockwork,Clockwork);
            yield return TakeShafts();
            yield return Wait(1);
            Same("no second jolt from the same drive",State.TestCargo.Sum(CracksOf),0);
            Day.SetPaused(false);
        }

        // --- noise and wheels -------------------------------------------------------------------------------------------------------

        IEnumerator HeardFrom()
        {
            State.TestStill=true;
            Day.SetPaused(true);
            float cart=0,bell=0;
            void Hears(Vector3 at,float radius,string tag) { if(tag=="Cart") cart=radius; else if(tag=="Bell") bell=radius; }
            NoiseSystem.OnNoiseEmitted+=Hears;
            try
            {
                var way=Track_(CampaignState.TreeId,false);
                State.TestLoad("Loot_Generator");
                State.TestLevel(Rules.AxleId,0);
                yield return Drags(way);
                Same("the old axle",cart,Rules.CartLoud);
                State.TestLevel(Rules.AxleId,1);
                yield return Drags(Track_(CampaignState.TreeId,false,true));
                Same("the quiet one",cart,Rules.CartQuiet);
                var side=State.AroundIt(CampaignState.TreeId);
                Warp(side);
                yield return Wait(.8f);
                Around("off the road",Me.WalkSpeed*Me.SpeedMultiplier,Rules.OffRoad,.05);
                State.TestLevel(Rules.WheelsId,1);
                yield return Wait(.5f);
                Around("off the road with strong wheels",Me.WalkSpeed*Me.SpeedMultiplier,Rules.WheelsOffRoad,.05);
                State.TestLoad(Rules.BellWord);
                State.TestLevel(CampaignState.TiedId,1);
                Check("the strap holds the bell",State.BellTied && Ask(Barrow).Contains($"the bell {Rules.BellTied:0} m"),Ask(Barrow));
                State.TestLevel(CampaignState.TiedId,0);
            }
            finally { NoiseSystem.OnNoiseEmitted-=Hears; }
            Check("nothing else rang",bell==0,bell);
            Day.SetPaused(false);
        }

        // --- the tree --------------------------------------------------------------------------------------------------------------------

        IEnumerator TreeDown()
        {
            State.TestStill=true;
            Day.SetPaused(true);
            State.TestLoad(Tv);
            string id=CampaignState.TreeId;
            State.TestLevel(id,CampaignState.InTheWay);
            yield return Frames(4);
            yield return Drags(Track_(id,false),14);
            Check("nobody pulls the cart over it",dragged<0,dragged);
            yield return Drags(Track_(id,true));
            Check("around it he gets through",dragged>0,dragged);
            Measure("around the tree",dragged,"s");
            yield return Drags(Track_(id,false).Take(6).ToArray());
            yield return Lingers();
            yield return Until("the line speaks of it",8,()=>State.Aim.id=="clear",()=>State.Aim.id+": "+State.Aim.text);
            State.Use(Barrow.id,Me.gameObject);
            yield return Frames(3);
            var tree=Device(id);
            Need("the trunk can be reached",Reach(tree,out var spot)>0,Why(tree));
            Warp(spot.foot);
            Look(spot.aim);
            yield return Rest(.2f);
            Check("it says what to do",Ask(tree).StartsWith("[E] Hold"),Ask(tree));
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Wait(3);
            Check("not at once",State.TreeState==CampaignState.InTheWay && CampaignToil.On,CampaignToil.Part);
            yield return Until("half of it",6,()=>State.Level(CampaignState.TreeDone)==1);
            CampaignKeys.Rest();
            yield return Wait(.5f);
            Check("he lets go in between",!CampaignToil.On && State.TreeState==CampaignState.InTheWay);
            yield return Leave();
            yield return Enter(report.seed,false);
            State.TestStill=true;
            Day.SetPaused(true);
            Check("the half is not forgotten",State.TreeState==CampaignState.InTheWay && State.Level(CampaignState.TreeDone)==1);
            Warp(spot.foot);
            Look(spot.aim);
            yield return Rest(.2f);
            Look(spot.aim);
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Until("the road is clear",9,()=>State.TreeState==CampaignState.Cleared);
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            yield return Frames(3);
            yield return Drags(Track_(id,false));
            Check("and the cart rolls through",dragged>0,dragged);
        }

        IEnumerator StaysClear()
        {
            yield return Leave();
            yield return Enter(report.seed,false);
            Same("after loading",State.TreeState,CampaignState.Cleared);
            // A campaign from before there were any: the first loading finds the places, and this forest always has the same ones.
            string Where_() => string.Join(" ",new[]{CampaignState.RutsId,CampaignState.TreeId}.Select(id=>Put(State.PoseOf(id).position)+FormattableString.Invariant($" {State.Level(id+"/side"):0.00}")));
            string known=Where_();
            foreach(string id in State.LevelIds.Where(id=>id.StartsWith("haul/")).ToArray()) State.TestLevel(id,0);
            yield return Leave();
            yield return Enter(report.seed,false);
            Same("an old campaign gets them, too, in the same places",Where_(),known);
            Check("nothing is owned or cleared in it",State.TreeState==0 && !State.On(Rules.StrapId) && State.Tied==-1,State.TreeState);
            State.TestLevel(CampaignState.TreeId,CampaignState.Cleared);
            Check("nothing solid lies there",!State.Scenery.FallenTree.GetComponent<Collider>().enabled);
            State.Use(CampaignState.TreeId,Me.gameObject);
            yield return Frames(2);
            Check("and nothing to do",!CampaignToil.On && Ask(Device(CampaignState.TreeId))=="");
        }

        IEnumerator JobPaysStrap()
        {
            State.TestLevel(Rules.StrapId,0);
            Same("not on the first day",State.WorkGift,"");
            yield return Tomorrow();
            Same("day 2",Day.CurrentDay,2);
            Check("the job of day 2 pays one",State.WorkGift.Contains("strap"),State.WorkGift);
            State.TestWorked();
            Check("and it is his",State.WorkDone && State.On(Rules.StrapId) && State.WorkGift=="");
        }

        // --- two of them ------------------------------------------------------------------------------------------------------------------

        string Hauling() => FormattableString.Invariant($"{State.Word("cart")}#{State.Tied}#{State.On(Rules.StrapId)}#{State.Level(CampaignState.RutsId)}#{State.TreeState}#{State.Level(CampaignState.TreeDone)}#{Put(State.PoseOf(CampaignState.RutsId).position)}#{Put(State.PoseOf(CampaignState.TreeId).position)}");

        IEnumerator SharedTransport(bool host)
        {
            EmptyPockets();
            if(host)
            {
                State.TestLevel(Rules.StrapId,1);
                State.TestLevel(CampaignState.TiedId,0);
                State.TestLoad(Tv,Clockwork);
                Flag("strapped-ready");
            }
            else yield return Meet("strapped-ready",60);
            yield return Soon("two things on the cart",10,()=>State.CargoCount==2 && State.On(Rules.StrapId));
            var cart=State.Scenery.Cart;
            if(State.Ground(cart.TransformPoint(host ? 1.9f : -1.9f,0,.4f),out var beside)) Warp(beside);
            yield return Rest(1);
            // Both press at the same moment, each for another thing.
            Flag("press");
            yield return Meet("press",30);
            yield return PressX(host ? 0 : 1);
            yield return Rest(1.5f);
            Check("one of them was first, and one thing is held",State.Tied is 0 or 1,State.Tied);
            Flag("held",State.Tied.ToString());
            string his=null;
            yield return Meet("held",30,t=>his=t);
            Same("both see the same strap",State.Tied.ToString(),his);
            if(!host)
            {
                int other=1-State.Tied;
                yield return PressX(other);
                yield return Soon("the guest moves it",10,()=>State.Tied==other,()=>State.Tied);
                Flag("moved-strap",other.ToString());
            }
            else { yield return Meet("moved-strap",30,t=>his=t); Same("the host sees it",State.Tied.ToString(),his); }
            // The host pulls it through the ruts, the guest sees the crack.
            if(host)
            {
                State.TestLevel(CampaignState.RutsIn,0);
                yield return Drags(Track_(CampaignState.RutsId,false));
                Check("the loose one is cracked, the other one is not",State.TestCargo.Select(CracksOf).Where((c,i)=>c==(i==State.Tied ? 0 : 1)).Count()==2,State.Word("cart"));
                State.Use(Barrow.id,Me.gameObject);
                yield return Rest(1);
                State.TestLevel(CampaignState.TreeId,CampaignState.InTheWay);
                yield return Rest(1);
                Flag("rutted",Hauling());
            }
            else
            {
                yield return Meet("rutted",120,t=>his=t);
                yield return Rest(1);
                Same("the guest sees the same load, ruts and tree",Hauling(),his);
                Check("the trunk stands in his way, too",State.Scenery.FallenTree.GetComponent<Collider>().enabled);
            }
            // Each of them clears one half.
            var tree=Device(CampaignState.TreeId);
            var middle=State.PoseOf(CampaignState.TreeId);
            if(State.Ground(middle.position+middle.rotation*new Vector3(0,0,host ? 1.3f : -1.3f),out var foot)) Warp(foot);
            yield return Rest(1);
            Look(tree.GetComponent<Collider>().bounds.center);
            Flag("saws");
            yield return Meet("saws",60);
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            CampaignKeys.Hold(KeyCode.E);
            double from=Real;
            tree.Interact(Me.gameObject);
            yield return Soon("two clear it in half the time",Rules.TreeWork+3.5f,()=>State.TreeState==CampaignState.Cleared,()=>State.Level(CampaignState.TreeDone));
            Measure("two clear the tree",Real-from,"s");
            yield return Rest(.4f);
            Check("his hands are free again",!CampaignToil.On);
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            yield return Rest(1);
            Same("two halves, no more",(int)State.Level(CampaignState.TreeDone),Rules.TreeHalves);
            Yard();
            yield return Rest(1);
        }

        // After the host has opened the game again and the guest has come into it.
        IEnumerator TransportAgain(bool host)
        {
            yield return Rest(1);
            if(host) { Flag("still-hauling",Hauling()); yield return Meet("still-same",60); yield break; }
            string his=null;
            yield return Meet("still-hauling",60,t=>his=t);
            Same("who comes later sees the same",Hauling(),his);
            Same("the road is still clear",State.TreeState,CampaignState.Cleared);
            Flag("still-same");
        }
    }
}
