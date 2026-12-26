using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // What he sees without a lamp, what thrown junk does to him, and how things lie that somebody drops or throws.
    internal sealed partial class CampaignAutotest
    {
        static readonly FieldInfo goesTo=typeof(WerewolfAI).GetField("investigateTarget",BindingFlags.NonPublic|BindingFlags.Instance),
            lastSeen=typeof(WerewolfAI).GetField("lastKnownPlayerPos",BindingFlags.NonPublic|BindingFlags.Instance),
            busyUntil=typeof(WerewolfAI).GetField("aside",BindingFlags.NonPublic|BindingFlags.Instance);

        // He is held on the spot and looks at the player, or past him by so many degrees.
        IEnumerator Stare(WerewolfAI wolf,Vector3 at,float turned,float seconds,float pace)
        {
            var agent=wolf.GetComponent<NavMeshAgent>();
            var across=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(Feet-at,Vector3.up).normalized);
            for(float t=0;t<seconds && !Notices(wolf);t+=Time.deltaTime)
            {
                if(agent.enabled) agent.Warp(at);
                wolf.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(Feet-at,Vector3.up))*Quaternion.Euler(0,turned,0);
                if(pace>0) Hull.Move((across*(Mathf.Sin(t*4)>=0 ? pace : -pace)+Vector3.down*2)*Time.deltaTime);
                yield return null;
            }
        }

        // What his look meets on the way to the player: from his eyes to the chest, as WerewolfAI has it.
        string Between(WerewolfAI wolf)
        {
            Vector3 from=wolf.transform.position+Vector3.up*2,way=Feet+Vector3.up*1.1f-from;
            int n=Physics.RaycastNonAlloc(new Ray(from,way.normalized),floors,way.magnitude,~0,QueryTriggerInteraction.Ignore);
            var met=floors.Take(n).Select(h=>h.collider.transform).Where(t=>!t.IsChildOf(Me.transform) && !t.IsChildOf(wolf.transform)).Select(t=>(t.parent ? t.parent.name+"/" : "")+t.name).ToArray();
            return FormattableString.Invariant($"{wolf.CurrentState}, {way.magnitude:0.0} m, {Vector3.Angle(wolf.transform.forward,Vector3.ProjectOnPlane(way,Vector3.up)):0} degrees aside, player {(Me.IsCrouching ? "ducked" : "upright")} at {Spot3(Feet)}, between them {(met.Length>0 ? string.Join(", ",met) : "nothing")}");
        }

        IEnumerator Eyes()
        {
            var wolf=Wolf;
            var senses=CampaignRules.Wolf(CampaignRules.Rule(Day.CurrentDay),State.World);
            float far=Mathf.Clamp(senses.sight,.5f,1.25f);
            yield return Peace(wolf);
            yield return Clearing(14);
            var line=Vector3.ProjectOnPlane(here-there,Vector3.up).normalized;
            var home=there;
            foreach(var (name,metres,turned,pace,low,seen) in new[]
            {
                ("upright and still at five metres",5*far,0f,0f,false,true),
                ("upright and still at seven metres",7*far,0f,0f,false,false),
                ("walking at seven metres",7*far,0f,3f,false,true),
                ("walking at eleven metres",11*far,0f,3f,false,false),
                ("walking at seven metres behind his back",7*far,180f,3f,false,false),
                ("walking at seven metres beside him",7*far,95f,2f,false,false),
                ("ducked at five metres, walking",5*far,0f,1.5f,true,false),
                ("ducked, outside his reach",State.DuckReach+1.2f,0f,0f,true,false),
                ("ducked, within his reach",State.DuckReach*.7f,0f,0f,true,true)
            })
            {
                if(low && !CampaignKeys.Listened) { Note("not tried without DHTEST: "+name); continue; }
                Lamp(false);
                if(!State.Ground(home+line*metres,out var foot)) continue;
                Away(wolf);
                Warp(foot);
                Look(home+Vector3.up*1.5f);
                if(low) { CampaignKeys.On=true; CampaignKeys.Hold(KeyCode.LeftControl); }
                yield return Wait(.5f);
                if(low) Need("he crouches",Me.IsCrouching);
                Bring(wolf,home);
                yield return Stare(wolf,home,turned,seen ? 2.5f : 2,pace);
                Same("the wolf notices whoever is "+name,Notices(wolf),seen);
                if(low) { CampaignKeys.Rest(); CampaignKeys.On=false; }
                if(Notices(wolf)) yield return Peace(wolf);
            }
        }

        static readonly MethodInfo sees=typeof(WerewolfAI).GetMethod("HasLineOfSightToPlayer",BindingFlags.NonPublic|BindingFlags.Instance);

        // Whoever ducks behind a rock or a trunk is gone. He stands six metres away on the other side, and only his eyes are asked.
        IEnumerator Hidden()
        {
            if(sees==null || !CampaignKeys.Listened) { Note("not tried, the keys are not ours"); yield break; }
            var wolf=Wolf;
            var agent=wolf.GetComponent<NavMeshAgent>();
            yield return Peace(wolf);
            var spots=new List<(Vector3 foot,Vector3 eye,float height,Vector3 top)>();
            foreach(var (top,wide,height) in Solids().Where(s=>s.height is >.4f and <1.4f && s.wide>.45f).OrderBy(s=>(s.top.x*7.3f+s.top.z*3.1f)%1).Take(700))
                for(int a=0;a<8;a++)
                {
                    var way=Quaternion.Euler(0,a*45,0)*Vector3.forward;
                    if(!Footing(top-way*(wide+.5f),out var foot) || !State.Ground(top+way*(6-wide-.5f),out var far) ||
                        !NavMesh.SamplePosition(far,out var hit,.6f,NavMesh.AllAreas) || Mathf.Abs(hit.position.y-foot.y)>.4f) continue;
                    spots.Add((foot,hit.position,height,top));
                    break;
                }
            Need("rocks and trunks to hide behind",spots.Count>40,spots.Count);
            var seen=new bool[spots.Count,2];
            foreach(int low in new[]{0,1})
            {
                Warp(spots[0].foot);
                CampaignKeys.On=true;
                if(low==1) CampaignKeys.Hold(KeyCode.LeftControl);
                yield return Wait(.5f);
                Need(low==1 ? "he crouches" : "he stands",Me.IsCrouching==(low==1));
                for(int i=0;i<spots.Count;i++)
                {
                    Warp(spots[i].foot);
                    if(agent.enabled) agent.Warp(spots[i].eye);
                    Physics.SyncTransforms();
                    seen[i,low]=(bool)sees.Invoke(wolf,new object[]{Me.transform});
                    if(i%40==39) yield return null;
                }
                CampaignKeys.Rest();
                CampaignKeys.On=false;
            }
            float worst=1;
            foreach(var (from,to) in new[]{(.4f,.6f),(.6f,.8f),(.8f,1f),(1f,1.4f)})
            {
                var of=Enumerable.Range(0,spots.Count).Where(i=>spots[i].height>=from && spots[i].height<to && seen[i,0]).ToArray();
                if(of.Length<5) { Note($"only {of.Length} rocks and trunks of {from:0.0} to {to:0.0} m"); continue; }
                float share=of.Count(i=>!seen[i,1])/(float)of.Length;
                Measure(FormattableString.Invariant($"hidden behind something {from:0.0} to {to:0.0} m high"),share*100,"%");
                if(from>=1) worst=share;
            }
            Check("whoever ducks behind something a metre high is not seen",worst>.85f,$"{worst*100:0} %");
            Inside();
            yield return Peace(wolf);
        }

        // The one thing on the ground that was not there before.
        LootItem Fresh(HashSet<string> before) => State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory && !before.Contains(p.Key)).Select(p=>p.Value).FirstOrDefault();
        HashSet<string> OnGround() => new(State.TestItems.Where(p=>p.Value && !p.Value.IsInInventory).Select(p=>p.Key));

        IEnumerator Thrown()
        {
            var wolf=Wolf;
            var agent=wolf.GetComponent<NavMeshAgent>();
            yield return Peace(wolf);
            yield return Clearing(36);
            EmptyPockets();
            Bring(wolf,there);
            yield return Until("he walks on",8,()=>wolf.CurrentState==WerewolfState.Patrol,()=>How(wolf));
            int worth=Hold("Loot_ScrapMetal",1).TotalValue;
            var before=OnGround();
            agent.Warp(there);
            var line=(there-here).normalized;
            Look(Eye.transform.position+line*9+Vector3.up*1.6f);
            int heard=Noise("Thrown");
            Click();
            yield return null;
            Same("nothing is left in the hand",Count("Loot_ScrapMetal"),0);
            var thrown=Fresh(before);
            Need("one lies out there",thrown);
            var lies=thrown.transform.position;
            Around("it flies about fourteen metres",Flat(lies,here),14,4.5);
            Same("nothing of its price is lost",thrown.TotalValue,worth);
            Check("it lies where a thing can lie",Lies(thrown)=="",Lies(thrown));
            yield return Until("it knocks when it comes down",3,()=>Noise("Thrown")>heard);
            yield return Until("he turns to the noise",2,()=>wolf.CurrentState==WerewolfState.Investigate,()=>How(wolf));
            if(goesTo!=null) Check("he goes to where it fell",Flat((Vector3)goesTo.GetValue(wolf),lies)<4,Flat((Vector3)goesTo.GetValue(wolf),lies));
            Inside();
            yield return Until("he gets there",30,()=>Flat(wolf.transform.position,lies)<4,()=>How(wolf));
            yield return Peace(wolf);
            Check("the thing has not moved",thrown && !thrown.IsInInventory && Vector3.Distance(thrown.transform.position,lies)<.01f);
            agent.Warp(there);
            EmptyPockets();
            Grab("it can be picked up again",thrown);
            yield return Frames(3);
            Same("and it is one piece",Count("Loot_ScrapMetal"),1);

            // A hit tells him where the thrower stands. He looks the other way, so he has not seen him before.
            yield return Peace(wolf);
            yield return Clearing(12);
            line=Vector3.ProjectOnPlane(here-there,Vector3.up).normalized;
            if(State.Ground(there+line*5,out var foot))
            {
                Warp(foot);
                EmptyPockets();
                Hold("Loot_OldTools");
                Bring(wolf,there);
                yield return Stare(wolf,there,180,.3f,0);
                Check("he has not noticed anybody behind him",!Notices(wolf),How(wolf));
                Look(wolf.transform.position+Vector3.up*1.2f);
                Click();
                var stood=Feet;
                float t=0;
                while(t<1.5f && !(wolf.CurrentState==WerewolfState.Investigate && Flat((Vector3)goesTo.GetValue(wolf),stood)<3) && !Notices(wolf)) { t+=Time.deltaTime; yield return null; }
                Check("whom it hits looks where it came from",Notices(wolf) || Flat((Vector3)goesTo.GetValue(wolf),stood)<3,$"after {t:0.0} s, {How(wolf)}, he goes to a place {Flat((Vector3)goesTo.GetValue(wolf),stood):0.0} m from the thrower");
            }

            // Out of sight, and something falls elsewhere: there he is. For some seconds he has had eyes for nothing but what has hit him.
            yield return Peace(wolf);
            if(busyUntil!=null) yield return Until("the hit is forgotten",30,()=>Time.time>(float)busyUntil.GetValue(wolf));
            yield return Clearing(14);
            line=Vector3.ProjectOnPlane(here-there,Vector3.up).normalized;
            float metres=4.2f*Mathf.Clamp(CampaignRules.Wolf(CampaignRules.Rule(Day.CurrentDay),State.World).sight,.5f,1);   // in mist he sees less far
            // Without a hump or a trunk between them.
            for(int i=0;i<4 && State.Ground(there+line*metres,out foot) && !Free(there+Vector3.up*1.5f,foot+Vector3.up*1.1f);i++) metres*=.8f;
            if(State.Ground(there+line*metres,out foot))
            {
                Warp(foot);
                Bring(wolf,there);
                yield return Stare(wolf,there,0,2.5f,2);
                string met=Between(wolf);
                yield return Until("he comes",5,()=>wolf.CurrentState==WerewolfState.Chase,()=>How(wolf)+", before: "+met);
                Inside();
                yield return Frames(3);
                var elsewhere=wolf.transform.position+Vector3.Cross(Vector3.up,line)*14;
                if(NavMesh.SamplePosition(elsewhere,out var hit,6,NavMesh.AllAreas)) elsewhere=hit.position;
                NoiseSystem.EmitNoise(elsewhere,26,"Thrown");
                if(lastSeen!=null) Check("he takes the noise for the runner",Flat((Vector3)lastSeen.GetValue(wolf),elsewhere)<3,$"{wolf.CurrentState}, {Flat((Vector3)lastSeen.GetValue(wolf),elsewhere):0.0} m from it");
                yield return Until("and looks for him there",15,()=>Flat(wolf.transform.position,elsewhere)<5,()=>How(wolf));
            }
            EmptyPockets();
            yield return Peace(wolf);
        }

        // --- how things lie ------------------------------------------------------------------------------------------------------

        // What is wrong with the way a thing lies: in a wall, under the ground, in the air.
        string Lies(LootItem item)
        {
            if(!item) return "gone";
            var t=item.transform;
            var box=item.GetComponent<BoxCollider>();
            var middle=box ? t.TransformPoint(box.center) : t.position+Vector3.up*.1f;
            var half=box ? Vector3.Max(box.size*.5f-Vector3.one*.04f,Vector3.one*.01f) : Vector3.one*.03f;
            int n=Physics.OverlapBoxNonAlloc(middle,half,around,t.rotation,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var c=around[i];
                if(Mine(c) || c is TerrainCollider || c.GetComponentInParent<LootItem>()) continue;
                // What has slid between the bunk and the wall has no room to lie free. A corner in the wood is no fault as long as he gets it back.
                float deep=box && Physics.ComputePenetration(box,t.position,t.rotation,c,c.transform.position,c.transform.rotation,out _,out float d) ? d : 1;
                if(deep>.1f) return FormattableString.Invariant($"{deep:0.00} m in ")+Whole(c)+(box ? FormattableString.Invariant($" ({c.GetType().Name} of {c.bounds.size:0.00} at {c.bounds.center:0.00}), a box of {box.size:0.00} round {box.center:0.00} at {t.eulerAngles:0}") : "");
            }
            if(!State.Ground(middle,out var ground)) return "off the map";
            if(middle.y<ground.y-.02f) return FormattableString.Invariant($"{ground.y-middle.y:0.00} m under the ground");
            float under=99;
            int m=Physics.RaycastNonAlloc(middle,Vector3.down,floors,60,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<m;i++) if(!floors[i].collider.transform.IsChildOf(t) && !Mine(floors[i].collider)) under=Mathf.Min(under,floors[i].distance);
            float body=box ? box.size.magnitude*.5f : .2f;
            return under>body+.12f ? FormattableString.Invariant($"{under:0.00} m over the ground, it is only {body*2:0.00} m long") : "";
        }

        // On what it lies and where, in the frame of the place it belongs to.
        string Below(LootItem item,Transform frame)
        {
            var t=item.transform;
            var middle=item.TryGetComponent<BoxCollider>(out var box) ? t.TransformPoint(box.center) : t.position;
            Collider best=null;
            float under=99;
            int m=Physics.RaycastNonAlloc(middle,Vector3.down,floors,60,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<m;i++)
                if(!floors[i].collider.transform.IsChildOf(t) && !Mine(floors[i].collider) && floors[i].distance<under) { under=floors[i].distance; best=floors[i].collider; }
            return FormattableString.Invariant($"at {frame.InverseTransformPoint(t.position):0.00} in the frame of {frame.name}, {under:0.00} m over ")+(best ? Whole(best) : "nothing");
        }

        IEnumerator AllLie()
        {
            int all=0;
            var bad=new List<string>();
            foreach(var pair in State.TestItems.ToArray())
            {
                if(!pair.Value || pair.Value.IsInInventory) continue;
                all++;
                string wrong=Lies(pair.Value);
                if(wrong!="") bad.Add($"{pair.Key} {pair.Value.name} {wrong}");
            }
            Check("every find lies on something and in nothing",bad.Count==0,$"{bad.Count} of {all}: "+string.Join("; ",bad.Take(12)));
            yield break;
        }

        // G. The thing is down at once, only its picture is half a second on the way.
        IEnumerator Drops()
        {
            var ways=new HashSet<string>();
            foreach(string prefab in State.TestPrefabs.Keys.OrderBy(k=>k,StringComparer.Ordinal).ToArray())
            {
                Warp(Doorstep());
                EmptyPockets();
                var item=Hold(prefab);
                var model=State.TestPrefabs[prefab].transform.Find("Visual");
                if(!model) { Note(prefab+" has no part called Visual, it appears on the ground at once"); EmptyPockets(); continue; }
                var picture=item.transform.Find("Visual");
                Need(prefab+" is dropped",Bag.DropSelectedItem());
                yield return Wait(.12f);
                Check(prefab+" is out of the hand",!item.IsInInventory && !Bag.SelectedItem);
                bool flies=Vector3.Distance(picture.localPosition,model.localPosition)>.02f;
                if(flies) ways.Add(prefab);
                // Somebody is quick and catches it.
                item.Interact(Me.gameObject);
                yield return Frames(3);
                Check(prefab+" can be caught in the air",item && item.IsInInventory);
                if(!Pick(prefab)) continue;
                item=Bag.SelectedItem;
                picture=item.transform.Find("Visual");
                Bag.DropSelectedItem();
                var at=item.transform.position;
                yield return Wait(1.4f);
                Check(prefab+" stays where it fell",Vector3.Distance(at,item.transform.position)<.001f,Vector3.Distance(at,item.transform.position));
                Check(prefab+" looks as if it lay there",Vector3.Distance(picture.localPosition,model.localPosition)<.002f && Quaternion.Angle(picture.localRotation,model.localRotation)<.5f &&
                    Vector3.Distance(picture.localScale,model.localScale)<.002f,
                    FormattableString.Invariant($"{Vector3.Distance(picture.localPosition,model.localPosition):0.000} m and {Quaternion.Angle(picture.localRotation,model.localRotation):0.0} degrees off, scale {picture.localScale:0.00} instead of {model.localScale:0.00}"));
                Check(prefab+" lies on something",Lies(item)=="",Lies(item));
                Grab(prefab+" can be picked up again",item);
                yield return Frames(2);
            }
            EmptyPockets();
            Check("they fall",ways.Count>8,string.Join(", ",ways));
        }

        // Out of every corner in every direction. Nothing may end in a wall or under the ground.
        IEnumerator Throws()
        {
            var stands=new List<(string name,Vector3 foot)> {("the cabin",State.Home.transform.TransformPoint(0,.12f,-.6f)),("the yard",Doorstep())};
            foreach(var site in session.Grid.locations.Where(l=>l))
                for(int k=0;k<8;k++)
                    if(Footing(site.transform.position+Quaternion.Euler(0,k*45+20,0)*Vector3.forward*site.radius*.4f,out var foot)) { stands.Add((CampaignState.PlaceName(site.kind),foot)); break; }
            int all=0,wrong=0,lost=0;
            float least=99,most=0;
            foreach(var (name,foot) in stands)
                for(int a=0;a<12;a++)
                {
                    Warp(foot);
                    EmptyPockets();
                    string prefab=a%4==3 ? "Loot_GoldBar" : a%2==0 ? "Loot_OldTools" : "Loot_CopperCoil";
                    var item=Hold(prefab);
                    var aim=Quaternion.Euler(-(a%5*17-22),a*30,0)*Vector3.forward;
                    Look(Eye.transform.position+aim*4);
                    all++;
                    Click();
                    yield return null;
                    if(!Check($"{prefab} leaves the hand",item && !item.IsInInventory && !Bag.SelectedItem,"",false)) continue;
                    var at=item.transform.position;
                    float far=Flat(at,foot);
                    if(prefab!="Loot_GoldBar") { least=Mathf.Min(least,far); most=Mathf.Max(most,far); }
                    string how=Lies(item);
                    // Where the game itself would put it now says whether it did not look or found no room.
                    if(how!="" && wrong++<8) Check("thrown things lie where a thing can lie",false,$"{prefab} from {name} {Spot3(foot)}, {a*30} degrees, {a%5*17-22} up, lies at {Spot3(at)}, {how}. "+
                        $"A free spot beside it: {Spot3(CampaignState.Clear(at-Vector3.up*CampaignState.Rest(item),item)+Vector3.up*CampaignState.Rest(item))}",false);
                    if(Reach(item,out _)==0 && lost++<10) Note($"nobody gets it back: {prefab} from {name} {Spot3(foot)}, {a*30} degrees, {a%5*17-22} up, lies at {Spot3(at)}");
                    if(item) item.OnSold();
                    yield return null;
                }
            Measure("throws",all);
            Measure("shortest throw",least,"m");
            Measure("longest throw",most,"m");
            Same("throws that end in something",wrong,0);
            Measure("throws nobody gets back",lost);
            EmptyPockets();
        }
    }
}
