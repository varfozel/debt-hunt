using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Random=System.Random;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // The second half of the movement: roads, houses, fences and rocks of the real forest, and every way to get caught in them.
    internal sealed partial class CampaignAutotest
    {
        static readonly RaycastHit[] touches=new RaycastHit[32];

        static string Spot3(Vector3 p) => FormattableString.Invariant($"({p.x:0.0}, {p.y:0.0}, {p.z:0.0})");

        bool Mine(Collider c) => c.transform.IsChildOf(Me.transform);

        bool FreeAt(Vector3 foot,float width=.96f)
        {
            float r=Hull.radius;
            int n=Physics.OverlapCapsuleNonAlloc(foot+Vector3.up*(r+.12f),foot+Vector3.up*(1.8f-r),r*width,around,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(!Mine(around[i]) && !around[i].GetComponentInParent<LootItem>()) return false;
            return true;
        }

        // Somewhere to stand at this point, on the ground or on a floor not far above it. No roofs.
        bool Footing(Vector3 p,out Vector3 foot,float up=1.6f)
        {
            foot=default;
            if(!State.Ground(p,out var ground)) return false;
            int n=Physics.RaycastNonAlloc(ground+Vector3.up*(up+.3f),Vector3.down,floors,up+1.3f,~0,QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;
            for(int i=0;i<n;i++)
            {
                var hit=floors[i];
                if(hit.normal.y<.75f || hit.point.y>=best || hit.point.y>ground.y+up || Mine(hit.collider) || !FreeAt(hit.point)) continue;
                best=hit.point.y;
                foot=hit.point;
            }
            return best<float.PositiveInfinity;
        }

        Collider InTheWay(Vector3 way,out Vector3 at)
        {
            at=Feet;
            var hull=Hull;
            float r=hull.radius,near=float.PositiveInfinity;
            Collider first=null;
            way=Vector3.ProjectOnPlane(way,Vector3.up).normalized;
            int n=Physics.CapsuleCastNonAlloc(Feet+Vector3.up*(r+.32f)-way*.25f,Feet+Vector3.up*(hull.height-r)-way*.25f,r*.9f,way,touches,.75f,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                if(Mine(touches[i].collider) || touches[i].distance>=near || touches[i].distance<=0) continue;
                near=touches[i].distance;
                first=touches[i].collider;
                at=touches[i].point;
            }
            if(first) return first;
            n=Physics.OverlapCapsuleNonAlloc(Feet+Vector3.up*(r+.1f),Feet+Vector3.up*(hull.height-r),r+.12f,around,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(!Mine(around[i]) && (!first || around[i] is not TerrainCollider)) first=around[i];
            if(first) at=first.bounds.ClosestPoint(Feet+Vector3.up*.6f);
            return first;
        }

        // Whoever is stopped must see by what. Trunks and rocks are drawn without objects of their own, they share the solid of their tile.
        readonly Dictionary<Transform,Renderer[]> skins=new();
        bool Seeable(Collider c,Vector3 at)
        {
            if(!c || c is TerrainCollider || c.GetComponent<WorldChunk>()) return true;
            var site=c.GetComponentInParent<WorldPoi>();
            var whole=site ? site.transform : c.transform.parent ? c.transform.parent : c.transform;
            if(!skins.TryGetValue(whole,out var all)) skins[whole]=all=whole.GetComponentsInChildren<Renderer>(true);
            foreach(var r in all)
            {
                if(!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b=r.bounds;
                b.Expand(.7f);
                if(b.Contains(at)) return true;
            }
            return false;
        }

        // Where a player must never be.
        string Amiss()
        {
            var p=Feet;
            float half=session.Grid.size*.5f;
            if(Mathf.Abs(p.x)>half || Mathf.Abs(p.z)>half) return "outside the world";
            if(!State.Ground(p,out var floor)) return "without ground";
            if(p.y<floor.y-.7f) return FormattableString.Invariant($"{floor.y-p.y:0.0} m under the ground");
            var hull=Hull;
            float r=hull.radius;
            int n=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*(r+.1f),p+Vector3.up*(hull.height-r),r*.86f,around,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(!Mine(around[i]) && !around[i].GetComponentInParent<LootItem>())
                return "inside "+Whole(around[i])+FormattableString.Invariant($" ({around[i].GetType().Name}, {around[i].bounds.size:0.0} at {around[i].bounds.center:0.0})");
            return "";
        }

        // A step to the side, a step back, at last a jump. Whoever gets no metre away like that is caught.
        bool freed;
        IEnumerator GetOff(float yaw)
        {
            freed=false;
            var from=Feet;
            bool shift=CampaignKeys.Held(KeyCode.LeftShift);
            foreach(var (turn,jump) in new[]{(55f,false),(-55f,false),(110f,false),(-110f,false),(180f,false),(0f,true),(90f,true),(180f,true),(270f,true)})
            {
                Me.transform.rotation=Quaternion.Euler(0,yaw+turn,0);
                CampaignKeys.Stick=Vector2.up;
                if(jump) CampaignKeys.Strike(KeyCode.Space);
                for(float t=0;t<(jump ? .9f : .55f) && !freed;t+=Time.deltaTime) { yield return null; freed=Flat(from,Feet)>.9f; }
                if(freed) break;
            }
            CampaignKeys.Rest();
            if(shift) CampaignKeys.Hold(KeyCode.LeftShift);
        }

        // --- along a line ---------------------------------------------------------------------------------------------

        sealed class Trip
        {
            public float length,time;
            public int halts,hidden,caught,shut;
            public bool arrived;
            public readonly List<string> where=new();
        }

        static Vector3 Ahead(IReadOnlyList<Vector3> line,int i,Vector3 at,float far)
        {
            var from=at;
            for(;i<line.Count;i++)
            {
                float leg=Flat(from,line[i]);
                if(leg>=far) return Vector3.Lerp(from,line[i],far/leg);
                far-=leg;
                from=line[i];
            }
            return line[line.Count-1];
        }

        // He looks a little ahead and keeps W pressed, as everybody does. Whoever stands for a second hangs on something.
        // Strict: nothing may stop him here at all. Otherwise only what he cannot see, and what does not let go of him.
        IEnumerator Drive(Trip trip,string name,IReadOnlyList<Vector3> line,bool run,bool strict,float seconds=1200)
        {
            CampaignKeys.Rest();
            if(run) CampaignKeys.Hold(KeyCode.LeftShift);
            regard=$"{name}, from {Spot3(line[0])} to {Spot3(line[line.Count-1])}{(run ? ", running" : "")}";
            int i=1,hangs=0;
            float clock=0,still=0,beat=0;
            Vector3 mark=Feet,hung=default;
            while(clock<seconds)
            {
                for(;i<line.Count;i++)
                {
                    bool last=i==line.Count-1;
                    float left=Flat(Feet,line[i]);
                    if(left<(last ? .7f : 1.2f)) continue;
                    var leg=Vector3.ProjectOnPlane(line[i]-line[i-1],Vector3.up);
                    if(!last && left<5 && Vector3.Dot(Vector3.ProjectOnPlane(Feet-line[i-1],Vector3.up),leg)>=leg.sqrMagnitude) continue;
                    break;
                }
                if(i>=line.Count) break;
                var way=Vector3.ProjectOnPlane(Ahead(line,i,Feet,2.2f)-Feet,Vector3.up);
                if(way.sqrMagnitude>.0025f) Me.transform.rotation=Quaternion.RotateTowards(Me.transform.rotation,Quaternion.LookRotation(way),500*Time.deltaTime);
                CampaignKeys.Stick=Vector2.up;
                if(run && Me.CurrentStamina<30) Breathing=Me.MaxStamina;
                yield return null;
                float dt=Time.deltaTime;
                clock+=dt;
                trip.time+=dt;
                if((beat+=dt)<.5f) continue;
                beat=0;
                float moved=Flat(mark,Feet);
                trip.length+=moved;
                mark=Feet;
                if(!State.Ground(Feet,out var floor) || Feet.y<floor.y-1.5f)
                {
                    trip.caught++;
                    Check(name+": the ground carries him",false,$"{Amiss()} at {Spot3(Feet)}",false);
                    Warp(State.Ground(line[i],out var solid) ? solid : line[i]);
                    Calmly();
                    mark=Feet;
                    continue;
                }
                still=moved<.25f ? still+.5f : 0;
                if(still<1) continue;
                still=0;
                trip.halts++;
                var thing=InTheWay(way,out var at);
                bool seen=thing && Seeable(thing,at);
                string by=thing ? Whole(thing)+(seen ? "" : FormattableString.Invariant($", which cannot be seen: {thing.GetType().Name} {thing.bounds.size:0.0} round {thing.bounds.center:0.0}, touched at {at:0.0}")) : "nothing";
                string text=$"at {Spot3(Feet)} by {by}, on the way to {Spot3(line[i])}";
                trip.where.Add(text);
                if(!seen) trip.hidden++;
                if(strict || !seen) Check(name+": nothing holds him",false,text,false);
                var stopped1=Feet;
                hangs=Flat(hung,Feet)<2.5f ? hangs+1 : 1;
                hung=Feet;
                yield return GetOff(Quaternion.LookRotation(way).eulerAngles.y);
                if(!freed)
                {
                    trip.caught++;
                    Check(name+": he gets away from there",false,$"caught at {Spot3(stopped1)}, {by}. {Amiss()}",false);
                }
                if(!freed || hangs>=3)
                {
                    trip.shut++;
                    if(strict && freed) Check(name+": the way is open",false,text,false);
                    // Somewhere further along the line.
                    bool found=false;
                    for(float far=2;far<14 && !found;far+=1)
                    {
                        if(!Footing(Ahead(line,i,stopped1,far),out var foot)) continue;
                        Warp(foot);
                        found=true;
                    }
                    if(!found) { i++; if(i<line.Count && Footing(line[i],out var there)) Warp(there); }
                    Calmly();
                    hangs=0;
                }
                mark=Feet;
                if(run) CampaignKeys.Hold(KeyCode.LeftShift);
            }
            trip.arrived=i>=line.Count;
            CampaignKeys.Rest();
        }

        // --- houses -------------------------------------------------------------------------------------------------------

        IEnumerator Porch()
        {
            var door=Device(State.Home.Socket("door"));
            Need("there is a door",door);
            if(!door.opened) { State.Use(door.id,Near(door.id)); yield return Wait(.8f); }
            var gate=State.Scenery.Gates[0];
            Need("somewhere to stand at the gate",Footing(gate.position-gate.rotation*Vector3.forward*2,out var outside));
            Need("and in the cabin",Footing(door.ClosedAt+door.Inward*1.4f,out var inside));
            var corners=new List<Vector3>();
            Need("there is a way",Route(outside,inside,corners));
            var line=new List<Vector3> {outside};
            line.AddRange(corners);
            line.Add(inside);
            foreach(bool run in new[]{false,true})
                foreach(bool back in new[]{false,true})
                {
                    string how=(back ? "out of the cabin" : "into the cabin")+(run ? ", running" : ", walking");
                    var way=back ? Enumerable.Reverse(line).ToList() : line;
                    Warp(way[0],Quaternion.LookRotation(Vector3.ProjectOnPlane(way[1]-way[0],Vector3.up)).eulerAngles.y);
                    Calmly();
                    yield return Wait(.3f);
                    var trip=new Trip();
                    yield return Drive(trip,how,way,run,true,60);
                    Check(how+": he arrives",trip.arrived,FormattableString.Invariant($"{trip.length:0} m in {trip.time:0.0} s, {trip.halts} halts"));
                    Measure(how,trip.time>0 ? trip.length/trip.time : 0,"m/s");
                }
        }

        IEnumerator Thresholds()
        {
            int all=0,good=0;
            foreach(var id in State.devices.Values.Where(d=>d.action==UseType.Door).Select(d=>d.id).Distinct().OrderBy(d=>d,StringComparer.Ordinal).ToArray())
            {
                var d=Device(id);
                if(!d.opened) { State.Use(id,Near(id)); yield return Wait(.8f); }
                if(!d.opened) { Note(id+" does not open"); continue; }
                if(!Footing(d.ClosedAt-d.Inward*2,out var outside) || !Footing(d.ClosedAt+d.Inward*1.5f,out var inside)) { Note(id+": no room on one side of it"); continue; }
                foreach(bool run in new[]{false,true})
                    foreach(bool back in new[]{false,true})
                    {
                        all++;
                        var line=new List<Vector3> {back ? inside : outside,d.ClosedAt,back ? outside : inside};
                        Warp(line[0],Quaternion.LookRotation(Vector3.ProjectOnPlane(line[2]-line[0],Vector3.up)).eulerAngles.y);
                        Calmly();
                        yield return Wait(.2f);
                        var trip=new Trip();
                        yield return Drive(trip,id+(back ? " out" : " in"),line,run,true,8);
                        if(trip.arrived && trip.halts==0) good++;
                        else Check(id+(back ? ": he gets out" : ": he gets in")+(run ? " running" : ""),false,FormattableString.Invariant($"{trip.length:0.0} m in {trip.time:0.0} s, {trip.halts} halts"),false);
                    }
            }
            Same("every door lets him through, in and out",good,all);
        }

        IEnumerator PressE(Component target)
        {
            regard=target is WorldDevice device ? device.id : target.name;
            Need("he can reach it",Reach(target,out var spot)>0);
            Warp(spot.foot);
            Calmly();
            yield return Wait(.25f);
            Look(spot.aim);
            yield return null;
            Look(spot.aim);
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(2);
        }

        IEnumerator Ladder()
        {
            var scenery=State.Scenery;
            var ladder=Device(State.Key(Kind.Lookout,"ladder"));
            var hatch=Device(State.Key(Kind.Lookout,"hatch"));
            Need("there is a ladder",ladder && hatch);
            for(int round=0;round<2;round++)
            {
                yield return PressE(ladder);
                Need("the key E takes him up",scenery.Climbing);
                float time=0;
                CampaignKeys.Stick=Vector2.up;                              // he keeps walking, as everybody does
                while(scenery.Climbing && time<10) { time+=Time.deltaTime; if(round==1) CampaignKeys.Strike(KeyCode.E); yield return null; }
                CampaignKeys.Rest();
                Measure("up the ladder",time,"s");
                yield return Wait(.6f);
                Need("he stands on the lookout",scenery.OnTower(Feet) && Me.IsGrounded,$"{Spot3(Feet)} {Amiss()}");
                Check("inside nothing",Amiss()=="",Amiss());
                var top=Feet;
                if(round==0)
                {
                    var fell=new List<int>();
                    for(int a=0;a<16;a++)
                    {
                        Warp(top,a*22.5f);
                        Calmly();
                        CampaignKeys.Hold(KeyCode.LeftShift);
                        CampaignKeys.Stick=Vector2.up;
                        yield return Wait(1.6f);
                        CampaignKeys.Rest();
                        if(!scenery.OnTower(Feet)) fell.Add(a*22);
                    }
                    Check("nobody runs off the lookout by mistake",fell.Count==0,"falls in these directions: "+string.Join(", ",fell));
                    int jumped=0;
                    for(int a=0;a<16;a++)
                    {
                        Warp(top,a*22.5f);
                        Calmly();
                        yield return RunAt(true,1.6f,()=>{});
                        yield return Wait(1);
                        if(scenery.OnTower(Feet)) continue;
                        jumped++;
                        if(Amiss()!="") Check("whoever jumps off lands somewhere",false,$"{Amiss()} at {Spot3(Feet)}",false);
                        if(Body.CurrentHearts<2) Body.Heal(3);
                    }
                    Note($"with a jump he gets over the railing in {jumped} of 16 directions");
                    Warp(top);
                    Calmly();
                }
                yield return PressE(hatch);
                Need("E takes him down",scenery.Climbing);
                time=0;
                while(scenery.Climbing && time<10) { time+=Time.deltaTime; yield return null; }
                Measure("down the ladder",time,"s");
                yield return Wait(.4f);
                Check("he stands at its foot",Me.IsGrounded && Flat(Feet,scenery.LadderFoot.position)<2.5f && Amiss()=="",FormattableString.Invariant($"{Flat(Feet,scenery.LadderFoot.position):0.0} m from it, ")+Spot3(Feet)+" "+Amiss());
                var foot=Feet;
                CampaignKeys.Stick=Vector2.up;
                yield return Wait(.8f);
                CampaignKeys.Rest();
                if(Flat(foot,Feet)<1) { yield return GetOff(Me.transform.eulerAngles.y); Check("and can walk away",freed,Spot3(Feet)); }
            }
        }

        // --- cart ------------------------------------------------------------------------------------------------------------

        // A straight line of twelve metres with that grade and nothing on it.
        bool Hillside(float degrees,Random rng,out Vector3 from,out Vector3 way)
        {
            from=way=default;
            float want=Mathf.Tan(degrees*Mathf.Deg2Rad);
            for(int i=0;i<30000;i++)
            {
                var p=new Vector3((float)rng.NextDouble()*820-410,0,(float)rng.NextDouble()*820-410);
                var d=Quaternion.Euler(0,(float)rng.NextDouble()*360,0)*Vector3.forward;
                if(!State.Ground(p,out var a) || !State.Ground(p+d*12,out var b) || Mathf.Abs((b.y-a.y)/12-want)>want*.12f) continue;
                bool even=true;
                float before=a.y;
                for(int k=2;k<=12 && even;k+=2)
                {
                    even=State.Ground(p+d*k,out var c) && Mathf.Abs((c.y-before)/2-want)<want*.45f;
                    before=c.y;
                }
                if(!even) continue;
                var slant=b-a;
                if(Physics.CapsuleCast(a-d*3+Vector3.up*1.5f,a-d*3+Vector3.up*1.7f,1,slant.normalized,slant.magnitude+3,~0,QueryTriggerInteraction.Ignore)) continue;
                from=a;
                way=d;
                return true;
            }
            return false;
        }

        IEnumerator CartOnSlope()
        {
            string id=State.Key(Kind.Settlement,"cart");
            EmptyPockets();
            FreeHand();
            Use(id);
            yield return Frames(3);
            Need("he pulls the cart",State.CartTaken && State.CartPuller==Me.transform);
            var rng=new Random(report.seed);
            foreach(float degrees in new[]{3f,12,20,28,35})
            {
                if(!Hillside(degrees,rng,out var foot,out var way)) { Note($"no free hillside of {degrees} degrees in this forest"); continue; }
                foreach(bool down in new[]{false,true})
                {
                    string name=FormattableString.Invariant($"cart {(down ? "down" : "up")} {degrees:0} degrees");
                    var d=down ? -way : way;
                    var start=down ? foot+way*11 : foot+way;
                    State.Ground(start,out start);
                    // From behind the start, so that the cart follows him and is not in front.
                    if(State.Ground(start-d*3,out var behind)) { Warp(behind,Quaternion.LookRotation(d).eulerAngles.y); yield return Frames(2); }
                    Warp(start,Quaternion.LookRotation(d).eulerAngles.y);
                    Calmly();
                    yield return Wait(1);
                    float near=99,far=0,deep=0,high=0,jerk=0,tilt=0;
                    var last=State.Scenery.Cart.position;
                    CampaignKeys.Stick=Vector2.up;
                    var r=new Trace();
                    yield return Record(r,2.6f,()=>
                    {
                        var cart=State.Scenery.Cart;
                        float away=Vector3.Distance(cart.position,Me.transform.position);
                        near=Mathf.Min(near,away);
                        far=Mathf.Max(far,away);
                        jerk=Mathf.Max(jerk,Vector3.Distance(cart.position,last));
                        last=cart.position;
                        tilt=Mathf.Max(tilt,Vector3.Angle(cart.up,Vector3.up));
                        if(State.Ground(cart.position,out var floor)) { deep=Mathf.Max(deep,floor.y-cart.position.y); high=Mathf.Max(high,cart.position.y-floor.y); }
                        return false;
                    });
                    CampaignKeys.Rest();
                    float pace=r.Last(1);
                    Measure(name+", speed",pace,"m/s");
                    Check(name+": it moves",pace>.9f,pace);
                    Check(name+": it stays in his hands",far<4.2f && near>.9f,FormattableString.Invariant($"{near:0.0} to {far:0.0} m from him"));
                    Check(name+": the wheels stay on the ground",deep<.6f && high<1.3f,FormattableString.Invariant($"{deep:0.00} m below, {high:0.00} m above, leaning {tilt:0} degrees"));
                    Check(name+": it does not jump",jerk<.5f,FormattableString.Invariant($"{jerk:0.00} m in one frame"));
                    Check(name+": he is inside nothing",Amiss()=="",Amiss());
                }
                // Let go in the middle of the slope. It has a prop, so it stays.
                State.Use(id,Me.gameObject);
                yield return Frames(3);
                Check($"{degrees}: he lets go",!State.CartTaken);
                var stood=State.Scenery.Cart.position;
                yield return Wait(2);
                Check($"{degrees}: it stays where he left it",Vector3.Distance(stood,State.Scenery.Cart.position)<.05f,Vector3.Distance(stood,State.Scenery.Cart.position));
                yield return GetOff(Me.transform.eulerAngles.y);
                Check($"{degrees}: and he can walk away from it",freed && Amiss()=="",$"{Spot3(Feet)} {Amiss()}");
                CampaignKeys.Rest();
                Warp(BesideCart());
                yield return Wait(.2f);
                State.Use(id,Me.gameObject);
                yield return Frames(3);
                if(!State.CartTaken) { Check($"{degrees}: he takes it again",false,State.CartPuller ? State.CartPuller.name : "nobody"); yield break; }
            }
            State.Use(id,Me.gameObject);
            yield return Frames(3);
        }

        // The marsh holds his boots.
        IEnumerator Muddy()
        {
            var ears=State.Scenery.Ears;
            var rng=new Random(report.seed+5);
            foreach(var tile in session.Grid.chunks)
                for(int i=0;i<500;i++)
                {
                    var p=tile.transform.position+new Vector3(15+(float)rng.NextDouble()*(session.Grid.chunkSize-30),0,15+(float)rng.NextDouble()*(session.Grid.chunkSize-30));
                    if(!State.Ground(p,out var a) || !ears.Mud(a)) continue;
                    for(int k=0;k<8;k++)
                    {
                        var d=Quaternion.Euler(0,k*45,0)*Vector3.forward;
                        bool all=State.Ground(p+d*11,out var b) && Mathf.Abs(b.y-a.y)<.9f;
                        for(int j=1;j<=11 && all;j++) all=State.Ground(p+d*j,out var c) && ears.Mud(c);
                        if(!all || Physics.CapsuleCast(a+Vector3.up*.9f,a+Vector3.up*1.5f,.5f,(b-a).normalized,12,~0,QueryTriggerInteraction.Ignore)) continue;
                        Warp(a,k*45);
                        Calmly();
                        yield return Wait(.7f);
                        CampaignKeys.Stick=Vector2.up;
                        var r=new Trace();
                        yield return Record(r,2);
                        CampaignKeys.Rest();
                        Around("mud takes a fifth of his pace",r.Last(.8f),WalkPace*.8f,.2f);
                        yield break;
                    }
                }
            Note("no eleven metres of mud in this forest");
        }

        // --- climbing over things -----------------------------------------------------------------------------------------------

        // What TryVault feels in front of him, so that the same rail is not tried a hundred times.
        Collider Face(Vector3 foot,Vector3 way,out Vector3 at)
        {
            at=default;
            float body=Hull.radius;
            for(int i=0;i<3;i++)
                if(Physics.SphereCast(foot+Vector3.up*(.95f-.25f*i),.12f,way,out var hit,body+.85f,~0,QueryTriggerInteraction.Ignore) && !Mine(hit.collider)) { at=hit.point; return hit.collider; }
            return null;
        }

        bool TryOver(Vector3 foot,Vector3 way)
        {
            regard=$"what can be climbed from {Spot3(foot)} towards {Quaternion.LookRotation(way).eulerAngles.y:0} degrees";
            Warp(foot,Quaternion.LookRotation(way).eulerAngles.y);
            Calmly();
            groundField.SetValue(Me,true);
            return (bool)vaultMethod.Invoke(Me,new object[]{way});
        }

        // The name of a thing without its number, so that forty rails are one line of the report.
        static string Sort(Collider c)
        {
            if(c.GetComponent<WorldChunk>()) return "a rock or a log of the forest";
            static string Bare(string name) => System.Text.RegularExpressions.Regex.Replace(name,@"[\d_ ()]+$","");
            var t=c.transform;
            return (t.parent ? Bare(t.parent.name) : "")+"/"+Bare(t.name);
        }

        readonly Dictionary<string,(int count,float least,float most,Vector3 at)> crossed=new();
        int climbs,badClimbs;

        // He has just begun to climb. Where does he end?
        IEnumerator Landing(string name,Vector3 foot,Vector3 way,Collider over,Vector3 at)
        {
            climbs++;
            string kind=Sort(over);
            float time=0,high=0;
            while(Me.IsVaulting && time<2) { time+=Time.deltaTime; high=Mathf.Max(high,Feet.y-foot.y); yield return null; }
            crossed.TryGetValue(kind,out var c);
            crossed[kind]=(c.count+1,c.count==0 ? high : Mathf.Min(c.least,high),Mathf.Max(c.most,high),c.count==0 ? at : c.at);
            yield return Wait(.3f);
            var end=Feet;
            string wrong=Amiss();
            float far=Flat(foot,end);
            string where=$"from {Spot3(foot)} over {Whole(over)} to {Spot3(end)}";
            if(Me.IsVaulting) wrong="still climbing after two seconds";
            else if(wrong=="" && far<.5f) wrong="where he was before";
            else if(wrong=="" && end.y<foot.y-2.2f) wrong=FormattableString.Invariant($"{foot.y-end.y:0.0} m deeper");
            if(wrong!="" && badClimbs++<40) Check(name+": he lands well",false,wrong+", "+where,false);
            // Room to go on?
            int free=0;
            var hull=Hull;
            float r=hull.radius;
            for(int a=0;a<8;a++)
            {
                var w=Quaternion.Euler(0,a*45,0)*Vector3.forward;
                bool blocked=false;
                int n=Physics.CapsuleCastNonAlloc(end+Vector3.up*(r+.32f),end+Vector3.up*(hull.height-r),r*.9f,w,touches,1,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n && !blocked;i++) blocked=!Mine(touches[i].collider);
                if(!blocked) free++;
            }
            if(free>=2) yield break;
            yield return GetOff(Me.transform.eulerAngles.y);
            if(!freed && badClimbs++<40) Check(name+": he can go on from there",false,"caught, "+where,false);
        }

        IEnumerator SweepOver(string name,IEnumerable<Vector3> spots,int ways,float cell)
        {
            var done=new HashSet<string>();
            int budget=0,before=climbs;
            foreach(var p in spots)
            {
                if(++budget%60==0) yield return null;
                if(!Footing(p,out var foot)) continue;
                for(int a=0;a<ways;a++)
                {
                    var way=Quaternion.Euler(0,a*360f/ways,0)*Vector3.forward;
                    var over=Face(foot,way,out var at);
                    if(!over) continue;
                    string key=$"{over.GetInstanceID()} {Mathf.RoundToInt(at.x/cell)} {Mathf.RoundToInt(at.z/cell)} {a*8/ways}";
                    if(done.Contains(key) || !TryOver(foot,way)) continue;
                    done.Add(key);
                    yield return Landing(name,foot,way,over,at);
                }
            }
            Measure(name+": climbs tried",climbs-before);
        }

        static IEnumerable<Vector3> Raster(Vector3 middle,float radius,float step)
        {
            for(float x=-radius;x<=radius;x+=step)
                for(float z=-radius;z<=radius;z+=step)
                    if(x*x+z*z<=radius*radius) yield return middle+new Vector3(x,0,z);
        }

        IEnumerator Climbs(WorldPoi site,string name)
        {
            guarded=true;
            yield return SweepOver(name,Raster(site.transform.position,site.radius+4,1.1f),8,1.5f);
        }

        // The rocks and logs of the forest. Every prism of a tile's solid is twelve points: a trunk is five metres high, the rest are these.
        IEnumerable<(Vector3 top,float wide,float height)> Solids()
        {
            foreach(var tile in session.Grid.chunks)
            {
                if(!tile.TryGetComponent<MeshCollider>(out var solid) || !solid.sharedMesh || !solid.sharedMesh.isReadable) continue;
                var v=solid.sharedMesh.vertices;
                for(int i=0;i+11<v.Length;i+=12)
                {
                    Vector3 bottom=default,top=default;
                    for(int k=0;k<6;k++) { bottom+=v[i+k]/6; top+=v[i+6+k]/6; }
                    if(Vector3.Distance(bottom,top)>3) continue;
                    var p=tile.transform.TransformPoint(top);
                    if(State.Ground(p,out var floor)) yield return (p,Mathf.Max(Vector3.Distance(v[i],v[i+3]),Vector3.Distance(v[i+1],v[i+4]))*.5f,p.y-floor.y);
                }
            }
        }

        IEnumerator ForestClimbs()
        {
            guarded=true;
            var low=new List<Vector3>();
            foreach(var (p,wide,height) in Solids())
                if(height is >=.42f and <=1.35f)
                    for(int a=0;a<4;a++) low.Add(p+Quaternion.Euler(0,a*90,0)*Vector3.forward*(wide+.75f));
            yield return null;
            // The outermost stones lie on the bank that nobody gets up ("the edge of the forest" tries it). Behind them the map ends, and he is brought back.
            float rim=session.Grid.size*.5f-10;
            low.RemoveAll(p=>Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z))>rim);
            Measure("sides of low rocks and logs",low.Count);
            int skip=Mathf.Max(1,low.Count/2400);
            yield return SweepOver("forest",low.Where((_,i)=>i/4%skip==0),8,2);
            foreach(var c in crossed.OrderByDescending(p=>p.Value.count))
                Note(FormattableString.Invariant($"climbed {c.Value.count,5} x {c.Key}, {c.Value.least:0.00} to {c.Value.most:0.00} m, for example at ")+Spot3(c.Value.at));
            Measure("climbs in all",climbs);
            Same("bad landings",badClimbs,0);
        }

        // Never over the electric fence, a leaf of the gate, a window, a door, the cart, the truck or a crate that can be opened.
        IEnumerator Never()
        {
            guarded=true;
            var forbidden=new List<(string what,Collider solid)>();
            foreach(var c in FindObjectsByType<Collider>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            {
                if(c.isTrigger || !c.enabled || c is TerrainCollider || Mine(c)) continue;
                if(c.name.StartsWith("DH_KIT_FENCE",StringComparison.Ordinal)) forbidden.Add(("the electric fence",c));
                else if(Whole(c).IndexOf("window",StringComparison.OrdinalIgnoreCase)>=0) forbidden.Add(("a window",c));
                else if(c.GetComponentInParent<WorldDevice>() is WorldDevice d) forbidden.Add((d.action.ToString(),c));
                else if(State.Scenery.Cart && c.transform.IsChildOf(State.Scenery.Cart)) forbidden.Add(("the cart",c));
                else if(c.name.StartsWith("DH_KIT_TRUCK",StringComparison.Ordinal)) forbidden.Add(("the truck",c));
            }
            foreach(var group in forbidden.GroupBy(f=>f.what))
            {
                int tries=0,over=0;
                foreach(var (what,solid) in group)
                {
                    if(!solid) continue;
                    var b=solid.bounds;
                    float wide=Mathf.Max(b.extents.x,b.extents.z);
                    for(int a=0;a<16;a++)
                    {
                        var side=Quaternion.Euler(0,a*22.5f,0)*Vector3.forward;
                        for(int k=-1;k<=1;k++)
                        {
                            var p=b.center+side*(Mathf.Min(wide,Mathf.Abs(side.x)*b.extents.x+Mathf.Abs(side.z)*b.extents.z)+.55f)+Vector3.Cross(Vector3.up,side)*(k*wide*.6f);
                            if(!Footing(p,out var foot) || Face(foot,-side,out _)!=solid) continue;
                            tries++;
                            if(!TryOver(foot,-side)) continue;
                            over++;
                            if(over<=3) Check($"nobody climbs over {what}",false,$"{Whole(solid)} from {Spot3(foot)}",false);
                            float time=0;
                            while(Me.IsVaulting && time<2) { time+=Time.deltaTime; yield return null; }
                        }
                    }
                    if(tries%40==0) yield return null;
                }
                Check("nobody climbs over "+group.Key,over==0,$"{over} of {tries} tries, {group.Count()} of them",false);
            }
        }

        // A run and a jump at every window from both sides. The wolf would be glad of a way in, and the player of a way out.
        IEnumerator Windows()
        {
            guarded=true;
            int tries=0,through=0;
            foreach(var c in FindObjectsByType<Collider>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            {
                if(c.isTrigger || !c.enabled || Whole(c).IndexOf("window",StringComparison.OrdinalIgnoreCase)<0) continue;
                var b=c.bounds;
                var side=Vector3.ProjectOnPlane(c.transform.right,Vector3.up).normalized;
                var other=Vector3.ProjectOnPlane(c.transform.forward,Vector3.up).normalized;
                float Thick(Vector3 d) => Mathf.Abs(d.x)*b.extents.x+Mathf.Abs(d.z)*b.extents.z;
                if(Thick(other)<Thick(side)) side=other;
                foreach(int s in new[]{-1,1})
                {
                    if(!Footing(b.center+side*(s*2.1f),out var foot)) continue;
                    tries++;
                    Warp(foot,Quaternion.LookRotation(-side*s).eulerAngles.y);
                    Calmly();
                    yield return Wait(.15f);
                    CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    for(float t=0;t<1.2f && Gap()>.5f;t+=Time.deltaTime) yield return null;
                    CampaignKeys.Strike(KeyCode.Space);
                    yield return Wait(.45f);
                    CampaignKeys.Strike(KeyCode.Space);
                    yield return Wait(.6f);
                    CampaignKeys.Rest();
                    var to=Feet-b.center;
                    if(Vector3.Dot(to,side*s)>-.25f || Vector3.ProjectOnPlane(to,Vector3.up).magnitude>3) continue;
                    if(through++<6) Check("nobody jumps through a window",false,$"{Whole(c)} from {Spot3(foot)} to {Spot3(Feet)}",false);
                }
            }
            Same($"jumps through a window, {tries} tries",through,0);
        }

        // --- roofs --------------------------------------------------------------------------------------------------------------

        // Something in front of him that a jump may carry him onto.
        bool Ledge(Vector3 foot,Vector3 way,out float far)
        {
            for(far=.5f;far<2;far+=.3f)
            {
                int n=Physics.RaycastNonAlloc(foot+way*far+Vector3.up*1.5f,Vector3.down,floors,1.2f,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)
                    if(floors[i].normal.y>.55f && !Mine(floors[i].collider) && !floors[i].collider.GetComponentInParent<LootItem>() &&
                        !Physics.Raycast(floors[i].point+Vector3.up*.05f,Vector3.up,1.3f,~0,QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        // From crate to shed roof to cabin roof: how high does somebody get who wants to sit where no wolf can follow?
        IEnumerator Goat(WorldPoi site,string name)
        {
            guarded=true;
            var seen=new HashSet<Vector3Int>();
            Vector3Int Cell(Vector3 p) => Vector3Int.RoundToInt(new Vector3(p.x/.7f,p.y/.45f,p.z/.7f));
            var open=new List<(Vector3 foot,float over,string way)>();
            foreach(var p in Raster(site.transform.position,site.radius+2,1.2f)) if(Footing(p,out var foot) && seen.Add(Cell(foot))) open.Add((foot,0,""));
            int tries=0,steps=0;
            float top=0;
            string road="";
            var high=new List<(float over,string text)>();
            // The highest place first.
            while(open.Count>0 && tries<700 && steps++<6000)
            {
                int best=0;
                for(int i=1;i<open.Count;i++) if(open[i].over>open[best].over) best=i;
                var from=open[best];
                regard=$"what he gets up to from {Spot3(from.foot)}{(from.way.Length>0 ? ", "+from.way : "")}";
                open[best]=open[^1];
                open.RemoveAt(open.Count-1);
                for(int a=0;a<12;a++)
                {
                    var way=Quaternion.Euler(0,a*30,0)*Vector3.forward;
                    if(!Ledge(from.foot,way,out float far)) continue;
                    tries++;
                    Warp(from.foot,a*30);
                    Calmly();
                    yield return null;
                    CampaignKeys.Hold(KeyCode.LeftShift);
                    CampaignKeys.Stick=Vector2.up;
                    for(float t=0;t<.5f && Me.IsGrounded && Gap()>.4f && Flat(from.foot,Feet)<far-.75f;t+=Time.deltaTime) yield return null;
                    CampaignKeys.Strike(KeyCode.Space);
                    for(float t=0;t<.75f;t+=Time.deltaTime) { yield return null; if(t>.4f && Me.IsGrounded) break; }
                    CampaignKeys.Rest();
                    yield return Wait(.3f);
                    if(!Me.IsGrounded || Me.IsVaulting || Feet.y<from.foot.y+.3f || !State.Ground(Feet,out var ground) || !seen.Add(Cell(Feet))) continue;
                    var place=Feet;
                    float over=place.y-ground.y;
                    string on=Physics.Raycast(place+Vector3.up*.3f,Vector3.down,out var under,.9f,~0,QueryTriggerInteraction.Ignore) ? Whole(under.collider) : "?";
                    string text=from.way+FormattableString.Invariant($"{(from.way=="" ? "from "+Spot3(from.foot) : "")} > {on} {over:0.0}");
                    open.Add((place,over,text));
                    if(over>1.9f) high.Add((over,text));
                    if(over>top) { top=over; road=text; }
                }
                if(steps%30==0) yield return null;
            }
            Measure(name+", highest place he gets to",top,"m");
            Note($"{name}: {tries} jumps, highest: {road}");
            // On the lookout he is meant to be.
            if(site.kind==Kind.Lookout) yield break;
            Check(name+": no roof to sit on",high.Count==0,$"{high.Count} places higher than 1.9 m: "+string.Join("; ",high.OrderBy(h=>h.text.Length).Take(3).Select(h=>h.text)),false);
        }

        // --- the long walks -------------------------------------------------------------------------------------------------------

        void Tell(string name,Trip trip)
        {
            Measure(name+", length",trip.length,"m");
            Note(FormattableString.Invariant($"{name}: {trip.length:0} m in {trip.time:0} s, {(trip.time>0 ? trip.length/trip.time : 0):0.0} m/s, {trip.halts} halts, {trip.hidden} by something unseen, {trip.caught} times caught, {trip.shut} times no way"));
            foreach(var w in trip.where.Take(25)) Note("  halt "+w);
        }

        IEnumerator Roads(bool run,Func<int,bool> only=null)
        {
            guarded=true;
            Hunt.Calm();
            var all=new Trip();
            int n=0;
            foreach(var road in session.Grid.routes)
            {
                string name=$"road {n++} from {road.from} to {road.to}";
                if(only!=null && !only(n-1)) continue;
                var line=new List<Vector3>();
                foreach(var p in run ? road.points : road.points.Reverse()) if(State.Ground(p,out var floor)) line.Add(floor);
                if(line.Count<2) continue;
                int first=0;
                Vector3 start=default;
                while(first<line.Count-2 && !Footing(line[first],out start)) first++;
                line.RemoveRange(0,first);
                Warp(start,Quaternion.LookRotation(Vector3.ProjectOnPlane(line[1]-line[0],Vector3.up)).eulerAngles.y);
                Calmly();
                yield return Wait(.2f);
                var trip=new Trip();
                yield return Drive(trip,name,line,run,true,900);
                Check(name+(run ? ", running" : ", walking")+": he arrives",trip.arrived && trip.shut==0,$"{trip.length:0} m in {trip.time:0} s, {trip.halts} halts",false);
                all.length+=trip.length;
                all.time+=trip.time;
                all.halts+=trip.halts;
                all.hidden+=trip.hidden;
                all.caught+=trip.caught;
                all.shut+=trip.shut;
                all.where.AddRange(trip.where);
            }
            Tell(run ? "all roads, running" : "all roads, walking",all);
            Same("he never hangs on a road for more than a second",all.halts,0);
        }

        IEnumerator Round(WorldPoi site,string name)
        {
            guarded=true;
            Hunt.Calm();
            var middle=site.transform.position;
            var all=new Trip();
            var marks=new List<Vector3>();
            foreach(float part in new[]{1.1f,.85f,.6f,.35f})
            {
                float r=site.radius*part;
                int n=Mathf.Max(8,Mathf.RoundToInt(r*2*Mathf.PI/2.4f));
                for(int i=0;i<=n;i++) if(Footing(middle+Quaternion.Euler(0,360f*i/n,0)*Vector3.forward*r,out var foot)) marks.Add(foot);
                yield return null;
            }
            // And to everything somebody wants there, straight from outside and back.
            var goals=new List<Vector3>();
            foreach(var p in site.entrances.Concat(site.loot)) goals.Add(site.transform.TransformPoint(p));
            foreach(var d in State.devices.Values) if(d && d.site==site && d.action!=WorldDevice.Action.Spot) goals.Add(d.transform.position);
            var seen=new List<Vector3>();
            foreach(var g in goals)
            {
                // The prisoner belongs to the cabin and sits in the den.
                if(seen.Any(s=>Flat(s,g)<1.2f) || Flat(g,middle)>site.radius+12) continue;
                seen.Add(g);
                Vector3 beside=default;
                bool found=false;
                for(int a=0;a<8 && !found;a++) found=Footing(g+Quaternion.Euler(0,a*45,0)*Vector3.forward*.85f,out beside);
                if(!found) continue;
                var away=Vector3.ProjectOnPlane(g-middle,Vector3.up);
                if(away.sqrMagnitude<.5f) away=site.transform.forward;
                if(Footing(middle+away.normalized*(site.radius+1),out var outside)) { marks.Add(outside); marks.Add(beside); marks.Add(outside); }
            }
            Need("somewhere to walk",marks.Count>8,marks.Count);
            Warp(marks[0]);
            Calmly();
            yield return Wait(.2f);
            // Piece by piece, so that one lost leg does not end the walk.
            for(int i=1;i<marks.Count;i++)
            {
                if(Flat(Feet,marks[i])<.5f) continue;
                if(Flat(Feet,marks[i-1])>3) { Warp(marks[i-1]); Calmly(); }
                yield return Drive(all,name,new[]{Feet,marks[i]},i%3==0,false,Flat(Feet,marks[i])/2+7);
                if(i%60==0) Note($"{name}: {i} of {marks.Count}, {all.length:0} m, {all.halts} halts");
            }
            Tell(name,all);
            Same(name+": nothing holds him that he cannot see",all.hidden,0);
            Same(name+": he is never caught",all.caught,0);
        }

        IEnumerator Rim()
        {
            guarded=true;
            Hunt.Calm();
            float half=session.Grid.size*.5f;
            // The word is said once for each time he comes near, and he may stand near from the step before.
            // The log leaves out a line that is the same as the last one: so another one in between.
            Warp(Doorstep());
            CampaignHud.Say("To the edge.",1);
            yield return Frames(3);
            int over=0,all=0,told=said.Count;
            for(int side=0;side<4;side++)
                for(int k=-2;k<=2;k++)
                {
                    var outward=Quaternion.Euler(0,side*90,0)*Vector3.forward;
                    var along=Quaternion.Euler(0,side*90+90,0)*Vector3.forward;
                    Vector3 foot=default;
                    bool found=false;
                    for(int i=0;i<30 && !found;i++) found=Footing(outward*(half-34)+along*(k*half*.38f+i*1.3f),out foot);
                    if(!found) continue;
                    all++;
                    Warp(foot,side*90);
                    Calmly();
                    float farthest=0;
                    var mark=Feet;
                    int turn=1;
                    for(float t=0,beat=0;t<16 && Feet.y>-60;t+=Time.deltaTime)
                    {
                        CampaignKeys.Hold(KeyCode.LeftShift);
                        CampaignKeys.Stick=Vector2.up;
                        if(Breathing<30) Breathing=Me.MaxStamina;
                        if((beat+=Time.deltaTime)>.6f)
                        {
                            beat=0;
                            // Round a trunk, with a hop, like somebody who really wants to get out.
                            bool hangs=Flat(mark,Feet)<.5f;
                            mark=Feet;
                            Me.transform.rotation=Quaternion.Euler(0,side*90+(hangs ? 50*(turn=-turn) : 0),0);
                            if(hangs) CampaignKeys.Strike(KeyCode.Space);
                        }
                        farthest=Mathf.Max(farthest,Vector3.Dot(Feet,outward));
                        yield return null;
                    }
                    CampaignKeys.Rest();
                    Measure($"edge {side}/{k}: he gets as far as",farthest,"m");
                    if(Amiss()!="" || Feet.y<-60)
                    {
                        over++;
                        if(over<=4) Check("the forest does not end in a hole",false,$"walking from {Spot3(foot)} he is at {Spot3(Feet)}, {Amiss()}",false);
                    }
                    Warp(foot);
                    Calmly();
                    yield return null;
                }
            Same("falls off the edge of the forest",over,0);
            Check("the player is told that there is nothing out there",said.Count>told,said.Count-told);
            Measure("tries at the edge",all);
            // Whatever brings somebody below the ground, the game must bring him back.
            foreach(var (name,place) in new[]{("in the yard",Doorstep()),("on a road",session.Grid.routes[0].points[session.Grid.routes[0].points.Length/2])})
            {
                State.Ground(place,out var floor);
                Warp(floor);
                yield return Wait(.3f);
                Hull.enabled=false;
                Me.transform.position=floor+Vector3.down*6;
                Hull.enabled=true;
                Calmly();
                float time=0;
                yield return null;
                while(Amiss()!="" && time<10) { time+=Time.deltaTime; yield return null; }
                Check($"whoever gets below the ground {name} is brought back",Amiss()=="" && Flat(Feet,floor)<30,FormattableString.Invariant($"after {time:0.0} s, ")+Spot3(Feet)+" "+Amiss());
                Warp(floor);
                Calmly();
                yield return Wait(.3f);
            }
        }

        // Somebody who hammers on the keys. Most ways to get caught are found by people like that.
        IEnumerator Wild(float seconds,int first=0)
        {
            guarded=true;
            Hunt.Calm();
            var rng=new Random(report.seed*31+7+first);
            float Rand(float a,float b) => a+(float)rng.NextDouble()*(b-a);
            var sites=session.Grid.locations.Where(l=>l).ToArray();
            float next=0,move=0,look=0,reach=0;
            Vector3 anchor=default;
            int places=first,caught=0,lost=0;
            for(float clock=0;clock<seconds;clock+=Time.deltaTime)
            {
                if(clock>=next)
                {
                    next=clock+30;
                    CampaignKeys.Rest();
                    Hunt.Calm();
                    Vector3 foot=default;
                    for(bool found=false;!found;)
                    {
                        var site=sites[places%sites.Length];
                        var p=places%4==3 ? new Vector3(Rand(-440,440),0,Rand(-440,440)) :
                            site.transform.position+Quaternion.Euler(0,Rand(0,360),0)*Vector3.forward*site.radius*Mathf.Sqrt(Rand(0,1));
                        found=Footing(p,out foot);
                    }
                    places++;
                    regard=$"wild keys, begun at {Spot3(foot)}";
                    Warp(foot,Rand(0,360));
                    Calmly();
                    anchor=Feet;
                    reach=0;
                    look=clock+10;
                }
                if(clock>=move)
                {
                    move=clock+Rand(.12f,1.4f);
                    CampaignKeys.Rest();
                    Me.transform.rotation=Quaternion.Euler(0,Rand(0,360),0);
                    CampaignKeys.Stick=rng.Next(5)>0 ? Vector2.up : new Vector2(rng.Next(-1,2),rng.Next(-1,2));
                    if(rng.Next(2)==0) CampaignKeys.Hold(KeyCode.LeftShift);
                    if(rng.Next(8)==0) CampaignKeys.Hold(KeyCode.LeftControl);
                    if(rng.Next(3)==0) CampaignKeys.Strike(KeyCode.Space);
                }
                if(Breathing<20) Breathing=Me.MaxStamina;
                yield return null;
                reach=Mathf.Max(reach,Flat(anchor,Feet));
                if(!Me.IsVaulting && Me.IsGrounded || Feet.y<-60)
                {
                    string wrong=Feet.y<-60 ? "fallen out of the world" : Amiss();
                    if(wrong!="")
                    {
                        // One frame against a wall is nothing. Half a second is.
                        yield return Wait(.5f);
                        clock+=.5f;
                        wrong=Feet.y<-60 ? "fallen out of the world" : Amiss();
                        if(wrong!="")
                        {
                            if(lost++<12) Check("wild keys bring him nowhere he must not be",false,$"{wrong} at {Spot3(Feet)}, began at {Spot3(anchor)}",false);
                            next=clock;
                            continue;
                        }
                    }
                }
                if(clock<look) continue;
                if(reach<.7f)
                {
                    var p=Feet;
                    yield return GetOff(Me.transform.eulerAngles.y);
                    if(!freed && caught++<12) Check("wild keys do not catch him",false,$"caught at {Spot3(p)} between {string.Join(", ",Touching())}",false);
                    next=clock;
                }
                look=clock+10;
                anchor=Feet;
                reach=0;
            }
            CampaignKeys.Rest();
            Measure("places of the wild keys",places-first);
            Same("times caught by wild keys",caught,0);
            Same("times lost by wild keys",lost,0);
        }

        string[] Touching()
        {
            var hull=Hull;
            float r=hull.radius;
            int n=Physics.OverlapCapsuleNonAlloc(Feet+Vector3.up*r,Feet+Vector3.up*(hull.height-r),r+.2f,around,~0,QueryTriggerInteraction.Ignore);
            return around.Take(n).Where(c=>!Mine(c)).Select(Whole).Distinct().Take(6).ToArray();
        }
    }
}
