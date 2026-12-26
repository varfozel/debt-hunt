using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // The row of goods along the walls of the cabin: every place holds every piece, and whatever stands there, all ways stay open.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Stores()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("start",900,Enter(report.seed));
            State.TestStill=true;   // else the grace of the first day starts the clock again, and the wolf comes between
            yield return Do("the clock waits",5,Still());
            if(Argument("-dhwho","")=="plan") { yield return Do("plan of the room",60,PlanOfRoom()); yield break; }
            yield return Do("a floor strewn with small things",120,Strewn_());
            if(Argument("-dhwho","")=="strewn") { yield return Do("leave",90,Leave()); yield break; }
            if(Argument("-dhwho","")=="cart") { foreach(var load in CartLoads_) yield return Do("on the cart: "+string.Join(", ",load),60,RoadFree_(load)); yield return Do("leave",90,Leave()); yield break; }
            yield return Do("an empty room",120,Ways_("nothing stands there"));
            for(int k=0;k<Loads_.Length;k++)
            {
                int n=k;
                yield return Do($"load {n+1}: eight pieces in their places",200,Fill_(n));
                yield return Do($"load {n+1}: all ways, empty hands and a clock in the arms",300,Ways_("eight pieces"));
                yield return Do($"load {n+1}: two more",120,TwoMore_());
                yield return Do($"load {n+1}: all ways with ten",300,Ways_("ten pieces"));
            }
            yield return Do("the file keeps the row",600,RowSaved_());
            Check("the clock has stood all the time",Day.CurrentDay==1 && !Day.IsNight,$"day {Day.CurrentDay}{(Day.IsNight ? ", night" : "")}");
            yield return Do("under the roof of the porch",60,OnPorch_());
            yield return Do("the bench gives its piece to the row",60,BenchToRow_());
            yield return Do("what lies in the way tidies itself up",120,Tidies_());
            yield return Must("the second evening",240,ToNight(2));
            yield return Do("the wolf fetches a piece out of the row",400,WolfInRow_());
            yield return Do("leave",90,Leave());
        }

        static readonly string[][] CartLoads_=new[]{"Loot_Clock","Loot_Bust","Loot_Register","Loot_Projector","Loot_Stove","Loot_DrillPress","Loot_Strongbox","Loot_Generator","Loot_Pump","Loot_Television","Loot_ToolChest"}
            .Select(p=>new[]{p}).Concat(new[]
            {
                new[]{"Loot_Clock","Loot_Bust","Loot_Television","Loot_Register","Loot_Projector","Loot_Clock"},
                new[]{"Loot_Television","Loot_Clock","Loot_Clock","Loot_Bust","Loot_Bust","Loot_Television"},
                new[]{"Loot_Stove","Loot_Generator","Loot_Clock","Loot_ToolChest"}
            }).ToArray();

        // On a road with the shafts in his hands: with the cart behind him, and with the cart before him, as he has it when he takes it looking at it.
        IEnumerator RoadFree_(string[] load)
        {
            if(State.CartTaken) State.Use(Barrow.id,Me.gameObject);
            yield return Frames(3);
            State.TestLoad(load);
            yield return Rest(.6f);
            var road=State.Grid.routes.OrderByDescending(r=>r.points.Length).First();
            int j=road.points.Length/2;
            Vector3 a=road.points[j],b=road.points[j+3],way=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            foreach(bool ahead in new[]{false,true})
            {
                float yaw=Quaternion.LookRotation(way).eulerAngles.y;
                // The shafts point against the way of the cart's own front.
                var at=a+(ahead ? way*1.2f : -way*1.2f);
                State.Scenery.CartAt(new Vector4(at.x,a.y,at.z,ahead ? yaw : yaw+180));
                var foot=State.Scenery.Cart.TransformPoint(0,0,ahead ? -.95f : -1.75f);
                Warp(State.Ground(foot,out var floor) ? floor : foot,yaw);
                Look(Eye.transform.position+way*8);
                yield return Frames(4);
                if(!State.CartTaken) Barrow.Interact(Me.gameObject);
                yield return Frames(3);
                Check("he has the shafts",State.CartTaken && State.CartPuller==Me.transform);
                string bad=State.Scenery.TestStowed(out string where);
                if(!ahead) { Check("nothing in another thing, nothing far over the edge",bad=="",bad+where); Note(where); }
                float most=0,sum=0;
                int n=0;
                string what="";
                CampaignKeys.On=true;
                for(float t=0;t<3;t+=Time.deltaTime)
                {
                    var flat=Vector3.ProjectOnPlane(b-Me.transform.position,Vector3.up).normalized;
                    Look(Eye.transform.position+(Vector3.Dot(flat,way)>.3f ? flat : way)*8);
                    CampaignKeys.Stick=Vector2.up;
                    yield return null;
                    if(t<.6f) continue;
                    float now=State.Scenery.TestHidden(Eye,out string by);
                    if(now>most) { most=now; what=by; }
                    sum+=now;
                    n++;
                }
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                float side=Vector3.Dot(Vector3.ProjectOnPlane(State.Scenery.Cart.TransformPoint(0,0,.4f)-Me.transform.position,Vector3.up).normalized,Me.transform.forward);
                Check(ahead ? "the road is free with the cart before him" : "the road is free with the cart behind him",most<(load.Length>1 ? .15f : .06f),$"at most {most*100:0} %, on average {sum/Mathf.Max(1,n)*100:0} % hidden by {what}; cart {(side>0 ? "before" : "behind")} him, eye {Eye.transform.position.y-Feet.y:0.00} m, field {Eye.fieldOfView:0}");
                State.Use(Barrow.id,Me.gameObject);
                yield return Frames(3);
            }
        }

        static readonly string[][] Loads_=
        {
            new[]{"Loot_Generator","Loot_Clock","Loot_Television","Loot_Stove","Loot_Projector","Loot_Register","Loot_Bust","Loot_DrillPress"},
            new[]{"Loot_Pump","Loot_Pump","Loot_ToolChest","Loot_ToolChest","Loot_Generator","Loot_Clock","Loot_Clock","Loot_DrillPress"},
            new[]{"Loot_Strongbox","Loot_Stove","Loot_Stove","Loot_Stove","Loot_Strongbox","Loot_Projector","Loot_Television","Loot_Clock"}
        };
        Vector3 InRoom(float x,float z) => State.Home.transform.TransformPoint(x,.03f,z);
        LootItem[] Row_ => LootItem.All.Where(i=>i && i.Heavy && !i.IsInInventory && Flat(i.transform.position,State.Home.transform.position)<9).ToArray();
        void ClearRow_() { foreach(var i in Row_) i.OnSold(); EmptyPockets(); }

        // One after the other, as somebody does it who comes in with it: to a place he looks at, the next time without looking anywhere.
        IEnumerator Fill_(int load)
        {
            ClearRow_();
            State.TestBench("");
            yield return Frames(3);
            var random=new System.Random(load+report.seed);
            var names=Loads_[load].OrderBy(_=>load==0 ? 0 : random.Next()).ToArray();
            var used=new HashSet<int>();
            for(int i=0;i<names.Length;i++)
            {
                Warp(InRoom(-.15f+.3f*(i%2),-.35f));
                Look(load==1 ? InRoom(-3+6*(float)random.NextDouble(),-2+4*(float)random.NextDouble()) : State.TestShelf(i%9));
                var item=Lift(names[i]);
                yield return Rest(.35f);
                int shown=CampaignScenery.Shown;
                // Out of sight of all free places he turns round.
                for(int turn=0;turn<8 && shown<0;turn++) { Look(InRoom(Mathf.Sin(turn*.8f)*1.8f,-.35f+Mathf.Cos(turn*.8f)*1.8f)); yield return Rest(.25f); shown=CampaignScenery.Shown; }
                // Two places are wide enough for a strongbox. A third one, or one that comes late, stands where it is least in the way.
                if(names[i]==CampaignRules.Strongbox && shown<0) { Check("a strongbox can be put down",Bag.DropSelectedItem() && !Bag.Carried); yield return Rest(.7f); continue; }
                Check($"{names[i]}: a place is marked",shown>=0);
                Check($"{names[i]}: he can put it down",Bag.DropSelectedItem() && !Bag.Carried);
                yield return Rest(.7f);
                int stands=State.ShelfOf(item);
                Check($"{names[i]}: it stands where it was marked",stands==shown,$"{shown} marked, stands in {stands} at {State.Home.transform.InverseTransformPoint(item.transform.position):0.00}");
                Check($"{names[i]}: in a place of its own",stands<0 || used.Add(stands),stands);
            }
            foreach(var item in Row_)
            {
                Check($"{item.Prefab} in {State.ShelfOf(item)} can be lifted again",Reach(item,out _)>0,Why(item));
                Check($"{item.Prefab} is in nobody's way",State.ShelfOf(item)>=0 || !State.TestInWay(item));
                BenchFree_(item);
            }
        }

        // Half a meter round everybody who works at the bench: one alone, before something tall, or two.
        void BenchFree_(LootItem item)
        {
            var box=item.GetComponent<BoxCollider>();
            foreach(var p in new[]{InRoom(1.62f,-1.11f),InRoom(1.50f,-1.11f),InRoom(1.62f,-.71f),InRoom(1.62f,-1.51f)})
            {
                var off=item.transform.InverseTransformPoint(new Vector3(p.x,item.transform.position.y,p.z))-box.center;
                float far=new Vector2(Mathf.Max(0,Mathf.Abs(off.x)-box.size.x*.5f),Mathf.Max(0,Mathf.Abs(off.z)-box.size.z*.5f)).magnitude;
                if(far<.5f) Check($"{item.Prefab} leaves the bench free",false,$"{far:0.00} m from {State.Home.transform.InverseTransformPoint(p):0.00}");
            }
        }

        // One of everything that fits a pocket on his way from the door to the bench, a stove in his arms: as fast as over an empty floor.
        IEnumerator Strewn_()
        {
            ClearRow_();
            var small_=State.TestKinds.Where(k=>!CampaignRules.Heavy(k)).OrderBy(k=>k!="Flare").ThenBy(k=>k,System.StringComparer.Ordinal).ToArray();
            Note(string.Join(", ",small_));
            if(!State.HomeDoor.opened) State.Use(State.HomeDoor.id,Me.gameObject);
            yield return Rest(1.2f);
            var way=new List<Vector3>();
            Check("there is a way",State.TestWay(InRoom(0,-2.2f),InRoom(1.5f,-1.1f),way));
            var lie=new List<LootItem>();
            float empty=0;
            foreach(bool strewn in new[]{false,true})
            {
                if(strewn)
                {
                    int solid=0;
                    for(int i=0;i<small_.Length;i++)
                    {
                        var p=way[2+i*(way.Count-3)/small_.Length];
                        var item=State.TestGive(small_[i],p+State.Home.transform.right*(.22f*(i%3-1)));
                        if(!item) { Note($"{small_[i]}: not given"); continue; }
                        lie.Add(item);
                        if(item.GetComponentsInChildren<Collider>().Any(c=>!c.isTrigger && c.enabled)) solid++;
                    }
                    yield return Rest(1);
                    Check("they lie there, and a hand can meet them",lie.Count>=25 && solid==lie.Count,$"{lie.Count} of {small_.Length}, {solid} with a box");
                }
                Warp(way[0]);
                Look(way[4]+Vector3.up*1.6f);
                Lift("Loot_Stove");
                yield return Rest(.6f);
                float time=0,still=0,most=0,high=0;
                int k=0;
                CampaignKeys.On=true;
                while(time<9 && Flat(Feet,way[^1])>.3f)
                {
                    while(k<way.Count-1 && Flat(Feet,way[k])<.35f) k++;
                    Look(new Vector3(way[k].x,Eye.transform.position.y,way[k].z));
                    CampaignKeys.Stick=Vector2.up;
                    var was=Feet;
                    yield return null;
                    time+=Time.deltaTime;
                    still=time>.3f && Flat(was,Feet)<.25f*Time.deltaTime ? still+Time.deltaTime : 0;
                    most=Mathf.Max(most,still);
                    high=Mathf.Max(high,Feet.y-way[0].y);
                }
                CampaignKeys.Rest();
                CampaignKeys.On=false;
                string how=$"{time:0.00} s, stood for {most:0.00} s, {high:0.00} m up, at {State.Home.transform.InverseTransformPoint(Feet):0.00}";
                Check(strewn ? "with a stove over all of it to the bench" : "with a stove over the empty floor to the bench",Flat(Feet,way[^1])<=.3f && most<.2f,how);
                if(strewn) Check("nothing slows him down",time<empty+.25f && high<.12f,$"{how}; empty {empty:0.00} s");
                else empty=time;
                Bag.ServerConsume(PlayerInventory.Arms);
                yield return Frames(3);
            }
            int found=0;
            string lost="";
            foreach(var item in lie)
            {
                Vector3 to=item.GetComponentInChildren<Collider>().bounds.center,from=to+new Vector3(.12f,1.4f,.08f);
                if(Physics.RaycastAll(from,to-from,2,~0,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(item.transform))) found++; else lost+=item.Prefab+" ";
            }
            Same("a look still meets every one of them",found,lie.Count);
            if(lost!="") Note(lost);
            var flare=lie[0];
            Warp(way[0]);
            flare.Interact(Me.gameObject);
            yield return Rest(.6f);
            Check("and it can be picked up",flare.IsInInventory,flare.Prefab);
            EmptyPockets();
            foreach(var item in lie) if(item && !item.IsInInventory) item.OnSold();
            yield return Frames(4);
        }

        IEnumerator TwoMore_()
        {
            State.WaysOpen(out int before);
            foreach(string name in new[]{"Loot_Clock","Loot_Generator"})
            {
                Warp(InRoom(0,-.4f));
                Look(InRoom(0,1.5f));
                var item=Lift(name);
                yield return Rest(.4f);
                bool down=Bag.DropSelectedItem();
                yield return Rest(.7f);
                Note($"{name}: {(Bag.Carried ? "still in his arms" : "place "+State.ShelfOf(item)+" at "+State.Home.transform.InverseTransformPoint(item.transform.position).ToString("0.00"))}");
                Check($"{name} is down",down && !Bag.Carried);
                if(Bag.Carried) { Bag.ServerConsume(PlayerInventory.Arms); continue; }
                Check($"{name} is in nobody's way",State.ShelfOf(item)>=0 || !State.TestInWay(item));
                BenchFree_(item);
                Check($"{name} can be lifted again",Reach(item,out _)>0,Why(item));
            }
            State.WaysOpen(out int after);
            Same("and closes no way",after,before);
        }

        // On his own feet from one to the next, there and back.
        IEnumerator Ways_(string what)
        {
            if(!State.HomeDoor.opened) State.Use(State.HomeDoor.id,Me.gameObject);
            yield return Rest(1.2f);
            Check(what+": everything is reached from the door",State.WaysOpen(out int got),System.Convert.ToString(got,2));
            var stops=new (string name,Vector3 at)[]{("the door",InRoom(0,-2.2f)),("the bench",InRoom(1.5f,-1.1f)),("the bunk",InRoom(1.6f,.75f)),("the door",InRoom(0,-2.2f)),("the radio",InRoom(.75f,1.3f)),
                ("the table",InRoom(-.65f,-.75f)),("the safe",InRoom(-1.15f,1.35f)),("the left end of the bench",InRoom(1.55f,-.71f)),("the right end",InRoom(1.55f,-1.51f)),("the bench",InRoom(1.5f,-1.1f)),("the door",InRoom(0,-2.2f))};
            foreach(bool full in new[]{false,true})
            {
                Warp(stops[0].at);
                if(full) { Look(InRoom(0,1)); Lift("Loot_Clock"); yield return Frames(4); }
                var way=new List<Vector3>();
                for(int i=1;i<stops.Length;i++)
                {
                    string leg=$"{what}{(full ? ", with a clock" : "")}: from {stops[i-1].name} to {stops[i].name}";
                    if(!State.TestWay(Feet,stops[i].at,way)) { Check(leg,false,"no way"); Warp(stops[i].at); continue; }
                    float slow=0,time=0;
                    foreach(var p in way)
                        while(Flat(Feet,p)>.16f && slow<2.5f)
                        {
                            var was=Feet;
                            var go=Vector3.ProjectOnPlane(p-Feet,Vector3.up).normalized;
                            if(Hull.enabled) Hull.Move((go*Mathf.Min(2.2f,Flat(Feet,p)/Mathf.Max(.001f,Time.deltaTime))+Vector3.down*3)*Time.deltaTime);
                            time+=Time.deltaTime;
                            slow=Flat(was,Feet)<.4f*Time.deltaTime ? slow+Time.deltaTime : 0;
                            yield return null;
                        }
                    Check(leg,Flat(Feet,stops[i].at)<.5f,$"{State.Home.transform.InverseTransformPoint(Feet):0.00} after {time:0.0} s");
                    if(Flat(Feet,stops[i].at)>=.5f) Warp(stops[i].at);
                }
                if(full) Bag.ServerConsume(PlayerInventory.Arms);
            }
            foreach(var id in new[]{"door","sale","bunk","radio","stove"})
                if(State.Home.Socket(id) is string known && Device(known) is WorldDevice thing) Check($"{what}: {id} can be used",Reach(thing,out _)>0,Why(thing));
            yield return Frames(2);
        }

        string RowNow_() => string.Join(";",Row_.Select(i=>$"{i.Prefab} {i.mended} {State.ShelfOf(i)}").OrderBy(t=>t,System.StringComparer.Ordinal));
        IEnumerator RowSaved_()
        {
            yield return Fill_(0);
            Row_[0].mended=CampaignRules.Pack(100,0,0);
            Warp(InRoom(0,-.4f));
            Look(InRoom(0,1.5f));
            Lift("Loot_Clock");
            yield return Rest(.5f);
            State.TestLoad(CartLoads_[11]);
            yield return Rest(.8f);
            State.Scenery.TestStowed(out string stowed);
            string before=RowNow_();
            int count=Row_.Length;
            yield return Leave();
            yield return Enter(report.seed,false);
            State.TestStill=true;
            Day.SetPaused(true);
            yield return Frames(6);
            var row=Row_;
            string after=RowNow_();
            Note(after);
            yield return Rest(.8f);
            State.Scenery.TestStowed(out string again);
            Check("the cart is stowed as before",stowed.Length>0 && again==stowed,stowed+" / "+again);
            State.TestLoad();
            Same("one more than stood there: what he carried",row.Length,count+1);
            Check("each in the same place, in the same state",before.Split(';').All(t=>after.Split(';').Contains(t)),before);
            Check("and that one has a place, too",row.All(i=>State.ShelfOf(i)>=0),after);
            yield return Ways_("after loading");
        }

        IEnumerator OnPorch_()
        {
            ClearRow_();
            for(int i=0;i<4;i++)
            {
                Warp(State.Home.transform.TransformPoint(0,.12f,-3.4f));
                Look(State.TestShelf(9+i));
                var item=Lift(i%2==0 ? "Loot_Television" : "Loot_Clock");
                yield return Rest(.35f);
                int shown=CampaignScenery.Shown;
                Check($"piece {i+1}: a place on the porch is marked",shown>=0 && CampaignState.PorchShelf(shown),shown);
                Bag.DropSelectedItem();
                yield return Rest(.7f);
                Same($"piece {i+1} stands there",State.ShelfOf(item),shown);
                Check($"piece {i+1} can be lifted again",Reach(item,out _)>0,Why(item));
            }
            Warp(State.Home.transform.TransformPoint(0,.12f,-4.6f));
            yield return Strides(InRoom(0,1),2.5f);
            Check("he walks in between them",State.Indoors(Feet),State.Home.transform.InverseTransformPoint(Feet));
            ClearRow_();
        }

        IEnumerator BenchToRow_()
        {
            ClearRow_();
            State.TestBench("Loot_Television");
            Warp(InRoom(1.45f,-1.1f));
            Look(State.Scenery.BenchTop);
            Lift("Loot_Clock");
            yield return Rest(.3f);
            State.Use(State.Home.Socket("sale"),Me.gameObject);
            yield return Rest(.8f);
            Check("the clock lies on the bench",State.Word(CampaignState.OnBench).StartsWith("Loot_Clock"),State.Word(CampaignState.OnBench));
            Check("his arms are free",!Bag.Carried,Bag.Carried ? Bag.Carried.Prefab : "");
            Check("the television stands in the row",Row_.Length==1 && Row_[0].Prefab=="Loot_Television" && State.ShelfOf(Row_[0])>=0,RowNow_());
            State.TestBench("");
            ClearRow_();
        }

        IEnumerator Tidies_()
        {
            ClearRow_();
            Warp(InRoom(0,-.4f));
            Look(InRoom(0,1.5f));
            var item=State.TestGive("Loot_Television",InRoom(0,1.1f));
            yield return Rest(6);
            Check("it stays while he looks at it",State.ShelfOf(item)<0);
            Look(InRoom(0,-3));
            Warp(InRoom(0,-6));
            yield return Rest(7);
            Check("it has gone to a place when nobody looks",State.ShelfOf(item)>=0,State.Home.transform.InverseTransformPoint(item.transform.position));
            ClearRow_();
        }

        IEnumerator WolfInRow_()
        {
            yield return Fill_(0);
            int count=Row_.Length;
            State.TestLoad();
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            Inside();
            Warp(State.Home.transform.TransformPoint(40,0,40) is var far && State.Ground(far,out var floor) ? floor : InRoom(1.5f,-1.1f));
            Day.ForceStartNight();
            yield return Frames(3);
            HaveCurrent();
            State.TestLevel(CampaignState.Power,0);
            Hunt.Fence();
            guarded=true;
            yield return NextAct(-1);
            yield return Until("it has a piece in its jaws",150,()=>Hunt.Out.Any(w=>w.InJaws!=""),()=>State.TestRaid);
            var wolf=Hunt.Out.First(w=>w.InJaws!="");
            Note($"{wolf.InJaws} at {State.Home.transform.InverseTransformPoint(wolf.transform.position):0.00}");
            Same("one piece fewer",Row_.Length,count-1);
            yield return Until("it is out of the cabin with it",60,()=>!wolf || Flat(wolf.transform.position,State.Home.transform.position)>12,()=>wolf ? State.Home.transform.InverseTransformPoint(wolf.transform.position).ToString("0.0") : "");
            Day.SkipToDawn();
            yield return Frames(8);
            Check("at dawn the rest stands in the row",Row_.All(i=>State.ShelfOf(i)>=0),RowNow_());
        }

        // --- two of them ------------------------------------------------------------------------------------------

        string RowTold_() => string.Join(";",Row_.Select(i=>$"{i.netId} {i.Prefab} {State.ShelfOf(i)}").OrderBy(t=>t,System.StringComparer.Ordinal));

        // Both mean the same place at the same moment, five times over. One gets it, the other one the next.
        IEnumerator HostRow_()
        {
            ClearRow_();
            Bag.ServerConsume(PlayerInventory.Arms);
            State.TestLoad();
            State.TestBench("");
            State.TestSkipMeeting();
            for(int i=0;i<4;i++)
            {
                Warp(InRoom(-.5f,-.5f));
                Flag("row-come"+i);
                yield return Soon("the friend stands in the room",20,()=>State.Indoors(Friend.transform.position),()=>State.Home.transform.InverseTransformPoint(Friend.transform.position));
                Need("a television for the friend",State.TestHand(Friend.GetComponent<PlayerController>(),"Loot_Television"));
                Flag("row-lift"+i);
                Look(State.TestShelf(i*2));
                Lift(i%2==0 ? "Loot_Generator" : "Loot_Clock");
                yield return Soon("he has his, too",25,()=>Friend.GetComponent<PlayerInventory>().Carried);
                yield return Meet("row-ready"+i,60);
                yield return Rest(.6f);
                int mine=CampaignScenery.Shown;
                Check($"{i}: a place is marked for the host",mine>=0);
                Flag("row-now"+i,mine.ToString());
                yield return Rest(.15f);
                Bag.DropSelectedItem();
                yield return Meet("row-down"+i,60);
                yield return Rest(1.2f);
                Same($"{i}: all stand",Row_.Length,(i+1)*2);
                Check($"{i}: each in a place",Row_.All(p=>State.ShelfOf(p)>=0),RowTold_());
                Check($"{i}: no two in one place",Row_.Select(State.ShelfOf).Distinct().Count()==Row_.Length,RowTold_());
                Flag("row-told"+i,RowTold_());
                yield return Meet("row-same"+i,60);
            }
            Check("eight pieces and all ways are free",State.WaysOpen(out int got),System.Convert.ToString(got,2));
            ClearRow_();
            State.TestLoad(CartLoads_[11]);
            yield return Rest(1);
            State.Scenery.TestStowed(out string stowed);
            Flag("row-cart",stowed);
            yield return Meet("row-cart-same",60);
            State.TestLoad();
            Flag("row-end");
        }

        IEnumerator GuestRow_()
        {
            var small=LootItem.All.Where(i=>i && !i.Heavy).ToArray();
            Check("nothing small stops the guest",small.Length>0 && Physics.GetIgnoreLayerCollision(LootItem.Underfoot,Me.gameObject.layer) && small.All(i=>i.GetComponentsInChildren<Collider>(true).All(c=>c.gameObject.layer==LootItem.Underfoot)),small.Length);
            Bag.DropSelectedItem();
            for(int i=0;i<4;i++)
            {
                yield return Meet("row-come"+i,90);
                Warp(InRoom(.35f,-.75f));
                yield return Meet("row-lift"+i,90);
                yield return Soon("into his arms",10,()=>Bag.Carried);
                Look(State.TestShelf(i*2));
                yield return Rest(.8f);
                Flag("row-ready"+i);
                yield return Meet("row-now"+i,60,t=>Note($"the host means {t}, the guest {CampaignScenery.Shown}"));
                Check($"{i}: a place is marked for the guest",CampaignScenery.Shown>=0);
                Bag.DropSelectedItem();
                yield return Soon("put down",10,()=>!Bag.Carried);
                Flag("row-down"+i);
                string told=null;
                yield return Meet("row-told"+i,60,t=>told=t);
                yield return Soon($"{i}: the same row on both machines",5,()=>RowTold_()==told,()=>RowTold_()+" / "+told);
                Flag("row-same"+i);
            }
            string load=null,here="";
            yield return Meet("row-cart",60,t=>load=t);
            yield return Soon("the cart is stowed the same on both machines",8,()=> { State.Scenery.TestStowed(out here); return here==load && load.Length>0; },()=>here+" / "+load);
            Flag("row-cart-same");
            yield return Meet("row-end",60);
        }

        IEnumerator PlanOfRoom()
        {
            var home=State.Home.transform;
            Bounds Local(Bounds b)
            {
                var r=new Bounds(home.InverseTransformPoint(b.center),Vector3.zero);
                for(int i=0;i<8;i++) r.Encapsulate(home.InverseTransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(i%2*2-1,i/2%2*2-1,i/4*2-1))));
                return r;
            }
            Bounds OfMesh(Transform t,Bounds b)
            {
                var r=new Bounds(home.InverseTransformPoint(t.TransformPoint(b.center)),Vector3.zero);
                for(int i=0;i<8;i++) r.Encapsulate(home.InverseTransformPoint(t.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(i%2*2-1,i/2%2*2-1,i/4*2-1)))));
                return r;
            }
            bool Close(Bounds b) => b.min.x<3.6f && b.max.x>-3.6f && b.min.z<3.2f && b.max.z>-5.6f && b.min.y<2.4f && b.max.y>-.3f;
            string Told(Bounds b) => $"x {b.min.x:0.00}..{b.max.x:0.00} y {b.min.y:0.00}..{b.max.y:0.00} z {b.min.z:0.00}..{b.max.z:0.00}";
            foreach(var c in FindObjectsByType<Collider>(FindObjectsSortMode.None).OrderBy(c=>c.name))
            {
                if(c is TerrainCollider || c.transform.IsChildOf(Me.transform)) continue;
                var b=c is BoxCollider box ? OfMesh(c.transform,new Bounds(box.center,box.size)) : c is MeshCollider {sharedMesh: not null} m ? OfMesh(c.transform,m.sharedMesh.bounds) : Local(c.bounds);
                if(Close(b)) Note($"COL {(c.isTrigger ? "T" : c.enabled ? "S" : "-")} {c.GetType().Name[0]} {Whole(c)} | {Told(b)}");
            }
            foreach(var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).OrderBy(c=>c.name))
            {
                if(!r.enabled || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh || r.name.Contains("LOD1") || r.name.Contains("LOD2")) continue;
                var b=OfMesh(r.transform,f.sharedMesh.bounds);
                if(Close(b)) Note($"SEE {r.name} < {(r.transform.parent ? r.transform.parent.name : "")} | {Told(b)}");
            }
            // Where the body of a player fits (.), and what stands between floor and .8 m (#).
            Hull.enabled=false;
            Physics.SyncTransforms();
            float r0=Hull.radius;
            Note("columns x -3.2 to 3.2, rows z from 2.6 down to -5.4, every .1 m; lower case o: only a low box stands there");
            for(float z=2.6f;z>-5.4f;z-=.1f)
            {
                var line=new System.Text.StringBuilder();
                for(float x=-3.2f;x<3.25f;x+=.1f)
                {
                    bool low=Physics.CheckBox(home.TransformPoint(x,.47f,z),new Vector3(.05f,.4f,.05f),home.rotation,~0,QueryTriggerInteraction.Ignore);
                    bool body=Physics.CheckCapsule(home.TransformPoint(x,.12f+r0,z),home.TransformPoint(x,1.8f-r0,z),r0,~0,QueryTriggerInteraction.Ignore);
                    line.Append(low ? '#' : body ? '+' : '.');
                }
                Note($"{z,5:0.0} {line}");
            }
            Hull.enabled=true;
            Note($"radius {r0}, scale {home.lossyScale}, bench {(Reach(Anvil,out var spot)>0 ? home.InverseTransformPoint(spot.foot).ToString("0.00") : "none")}");
            yield break;
        }
    }
}
