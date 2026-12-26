using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The small places between the big ones: where they stand, whether everybody can get at them, what falls out, and that nothing falls out twice.
    internal sealed partial class CampaignAutotest
    {
        int here_;                                                      // the forest this chapter plays in

        // "-dhcodes 111,103" looks at these forests instead of the usual one.
        IEnumerable<Step> SmallOnes()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            var codes=Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : new[]{report.seed};
            foreach(int code in codes)
            {
                here_=code;
                yield return Chapter(code.ToString());
                yield return Must($"{code}: start",900,Enter(code));
                yield return Do($"{code}: the clock waits",5,Still());
                yield return Do($"{code}: where they are",60,WhereSmall());
                yield return Do($"{code}: the ground under them",60,GroundsSmall());
                // -dhquick 1: only how they lie, many forests in a minute.
                if(Argument("-dhquick",0)>0) { yield return Do($"{code}: leave",120,LeaveIfInside()); continue; }
                yield return Do($"{code}: on foot from the road",400,OnFoot());
                yield return Do($"{code}: half way he lets go",60,LetsGo());
                yield return Do($"{code}: every one is searched",1500,SearchAll());
                yield return Do($"{code}: left and entered again",900,SmallAgain());
                yield return Do($"{code}: the next mornings",900,FreshAgain());
                yield return Do($"{code}: leave",120,LeaveIfInside());
            }
            yield return Do("what they are worth",20,SmallWorth());
        }

        static string Small(int i,Spot s) => $"{SpotId(i)} {s.kind}";
        float ToRoad(Vector3 p,out Vector3 at)
        {
            float best=float.PositiveInfinity;
            at=p;
            foreach(var road in State.Grid.routes)
                for(int i=1;i<road.points.Length;i++)
                {
                    Vector3 a=road.points[i-1],b=road.points[i],way=b-a;
                    way.y=0;
                    float t=Mathf.Clamp01(Vector3.Dot(p-a,way)/Mathf.Max(.01f,way.sqrMagnitude));
                    var q=Vector3.Lerp(a,b,t);
                    float d=Flat(q,p)-road.width*.5f;
                    if(d<best) { best=d; at=q; }
                }
            return best;
        }

        // --- where -----------------------------------------------------------------------------------------------------

        IEnumerator WhereSmall()
        {
            var all=State.Spots;
            Check("the forest is full of them",all.Count is >=50 and <=80,all.Count);
            var kinds=all.GroupBy(s=>s.kind).ToDictionary(g=>g.Key,g=>g.Count());
            Note(string.Join(", ",kinds.OrderBy(k=>k.Key).Select(k=>$"{k.Key} {k.Value}")));
            foreach(SpotKind kind in Enum.GetValues(typeof(SpotKind)))
            {
                Check($"there is a {kind}",kinds.ContainsKey(kind));
                English("small place",WorldSpots.Name(kind));
            }
            Check("no kind is everywhere",kinds.Values.Max()<=9,kinds.Values.Max());
            var home=State.Home.transform.position;
            float least=float.PositiveInfinity,road=float.PositiveInfinity;
            string pair="",edge="";
            for(int i=0;i<all.Count;i++)
            {
                for(int k=0;k<i;k++)
                    if(Flat(all[i].at,all[k].at)<least) { least=Flat(all[i].at,all[k].at); pair=$"{Small(i,all[i])} and {Small(k,all[k])}"; }
                float r=ToRoad(all[i].at,out _)-all[i].radius;
                if(r<road) { road=r; edge=Small(i,all[i]); }
                foreach(var site in State.Grid.locations)
                    if(site && Flat(site.transform.position,all[i].at)<site.radius+all[i].radius+(site.kind==Kind.Danger ? 30 : 8))
                        Check($"{Small(i,all[i])} keeps away from {CampaignState.PlaceName(site.kind)}",false,$"{Flat(site.transform.position,all[i].at):0} m from its middle, radius {site.radius:0}",false);
                if(Flat(all[i].at,home)<State.Scenery.Ring+all[i].radius+6) Check($"{Small(i,all[i])} keeps away from the fence",false,Spot3(all[i].at),false);
            }
            Measure("nearest two of them",least,"m");
            Check("nobody sees two at one place",least>=38,$"{least:0.0} m, {pair}");
            Measure("nearest to a road",road,"m");
            Check("none stands on the road",road>=.6f,$"{road:0.0} m, {edge}");
            // Whoever does not dare to go far finds something, too.
            int near=all.Count(s=>Flat(s.at,home)<140);
            Check("some are near the cabin",near>=4,near);
            Measure("within 220 m of the cabin",all.Count(s=>Flat(s.at,home)<220));
            float first=all.Min(s=>Flat(s.at,home));
            Check("the nearest one is seen soon",first<100,$"{first:0} m");
            // How long somebody walks until something shows its question mark.
            int points=0,empty=0;
            float longest=0,run=0;
            Vector3 begins=default,from=default,to=default;
            foreach(var way in State.Grid.routes)
            {
                run=0;
                float gone=0,next=0;                                    // a look every five metres, however short the legs of a winding road are
                for(int i=1;i<way.points.Length;i++)
                {
                    float length=Flat(way.points[i-1],way.points[i]);
                    for(gone+=length;next<gone;next+=5)
                    {
                        var p=Vector3.Lerp(way.points[i],way.points[i-1],(gone-next)/length);
                        points++;
                        bool sees=all.Any(s=>Flat(s.at,p)<MarkFar);
                        if(!sees) empty++;
                        if(run==0) begins=p;
                        run=sees ? 0 : run+5;
                        if(run>longest) { longest=run; from=begins; to=p; }
                    }
                }
            }
            Measure("roads with a question mark in sight",100-100f*empty/Mathf.Max(1,points),"%");
            Measure("longest way on a road without a question mark in sight",longest,"m");
            Note($"it goes from {Spot3(from)} to {Spot3(to)}");
            Beside_();
            // Everywhere else, too: the whole map in squares of twenty metres.
            float half=State.Grid.size*.5f-45;
            int cells=0,bare=0;
            for(float x=-half;x<=half;x+=20) for(float z=-half;z<=half;z+=20) { cells++; if(!all.Any(s=>Flat(s.at,new Vector3(x,0,z))<MarkFar)) bare++; }
            Measure("the map with a question mark in sight",100-100f*bare/cells,"%");
            Note("digest of the small places: "+SmallDigest());
            yield break;
        }

        // How much of the roads has something beside it. A gap counts only where something could stand: level, dry, away from the big places.
        void Beside_()
        {
            var type=typeof(WorldSpots).GetNestedType("Soil",BindingFlags.NonPublic);
            var level=type?.GetMethod("Level",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
            var field=type?.GetField("grid",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance);
            if(level==null || field==null) { Note("the soil of the small places cannot be asked any more"); return; }
            var soil=Activator.CreateInstance(type,true);
            field.SetValue(soil,State.Grid);
            const float r=3.2f;
            float edge=State.Grid.size*.5f-42;
            var all=State.Spots;
            bool Could(Vector3 p)
            {
                if(Mathf.Abs(p.x)>edge || Mathf.Abs(p.z)>edge) return false;
                foreach(var l in State.Grid.locations)
                    if(l && Flat(l.transform.position,p)<r+(l.kind switch { Kind.Base => 45, Kind.Danger => l.radius+45, _ => l.radius+22 })) return false;
                foreach(var s in all) if(Flat(s.at,p)<42) return false;
                return ToRoad(p,out _)>1+r && (bool)level.Invoke(soil,new object[]{new Vector2(p.x,p.z),r,0f});
            }
            float roads=0,longest=0;
            int bare=0,steep=0,lying=0;
            foreach(var way in State.Grid.routes)
            {
                // Along this road, in metres from its beginning: the places beside it, and the points at which one more could stand.
                var stops=new List<float>();
                var room=new List<float>();
                float gone=0;
                foreach(var s in all)
                {
                    float at=0,best=20,where=-1;
                    for(int i=1;i<way.points.Length;i++)
                    {
                        Vector3 a=way.points[i-1],b=way.points[i],leg=Vector3.ProjectOnPlane(b-a,Vector3.up);
                        float t=Mathf.Clamp01(Vector3.Dot(s.at-a,leg)/Mathf.Max(.01f,leg.sqrMagnitude)),d=Flat(Vector3.Lerp(a,b,t),s.at)-way.width*.5f;
                        if(d<best) { best=d; where=at+t*leg.magnitude; }
                        at+=leg.magnitude;
                    }
                    if(where>=0) stops.Add(where);
                }
                lying+=stops.Count;
                for(int i=1;i<way.points.Length;i++)
                {
                    Vector3 a=way.points[i-1],b=way.points[i],leg=Vector3.ProjectOnPlane(b-a,Vector3.up);
                    float length=leg.magnitude;
                    var side=Vector3.Cross(Vector3.up,leg.normalized);
                    for(float d=0;d<length;d+=5)
                    {
                        bool fits=false;
                        for(int k=0;k<8 && !fits;k++) fits=Could(Vector3.Lerp(a,b,d/length)+side*((k%2==0 ? 1 : -1)*(way.width*.5f+r+1.6f+k/2*2.6f)));
                        if(fits) room.Add(gone+d);
                    }
                    gone+=length;
                }
                roads+=gone;
                stops.Add(0);
                stops.Add(gone);
                stops.Sort();
                for(int i=1;i<stops.Count;i++)
                {
                    float gap=stops[i]-stops[i-1];
                    if(gap<=160) continue;
                    var free=room.Where(d=>d>stops[i-1] && d<stops[i]).ToList();
                    string where=$"{way.from} to {way.to}, {gap:0} m from metre {stops[i-1]:0} of {gone:0}, room at {free.Count} of {gap/5:0} points{(free.Count>0 ? $" ({string.Join(" ",free.Take(8).Select(d=>d.ToString("0")))})" : "")}";
                    // One or two points can be missed by chance.
                    if(free.Count>2) { bare++; longest=Mathf.Max(longest,gap); Check("no road is empty where something could stand",false,where,false); }
                    else { steep++; Note("empty, and nothing could stand there: "+where); }
                }
            }
            Measure("small places beside the roads",lying);
            Measure("metres of road for each of them",roads/Mathf.Max(1,lying),"m");
            Check("every road has something beside it where the ground allows it",bare==0,$"{bare} gaps, the longest {longest:0} m; {steep} more where the ground is too steep",false);
        }

        // The same on every machine, to the centimetre.
        string SmallDigest()
        {
            uint hash=2166136261;
            void In(float f) { hash=(hash^(uint)Mathf.RoundToInt(f*100))*16777619; }
            foreach(var s in State.Spots) { In((int)s.kind); In(s.at.x); In(s.at.y); In(s.at.z); In(s.yaw); }
            return $"{State.Spots.Count}/{hash:x8}";
        }

        // --- on what ----------------------------------------------------------------------------------------------------

        // Solid things that do not belong to it: trees, rocks, fences, props of the forest.
        static readonly Collider[] crowd=new Collider[128];
        string Foreign(Vector3 at,float r,Transform own)
        {
            int n=Physics.OverlapCapsuleNonAlloc(at+Vector3.up*.35f,at+Vector3.up*2.4f,r,crowd,~0,QueryTriggerInteraction.Ignore);
            var names=new HashSet<string>();
            for(int i=0;i<n;i++)
                if(crowd[i] is not TerrainCollider && !Mine(crowd[i]) && !crowd[i].transform.IsChildOf(own) && !crowd[i].GetComponentInParent<LootItem>() && !crowd[i].GetComponentInParent<WerewolfAI>()) names.Add(Whole(crowd[i]));
            return string.Join(", ",names);
        }

        IEnumerator GroundsSmall()
        {
            var all=State.Spots;
            float steep=0,rough=0;
            for(int i=0;i<all.Count;i++)
            {
                var s=all[i];
                string name=Small(i,s);
                var d=Device(SpotId(i));
                if(!Check(name+" is there",d && d.gameObject.activeInHierarchy,Spot3(s.at),false)) continue;
                Check(name+" stands where it should",Vector3.Distance(d.transform.position,s.at)<.05f,$"{Spot3(d.transform.position)} instead of {Spot3(s.at)}",false);
                // The plane through the ground under it, and how far the ground leaves that plane.
                float sx=0,sz=0;
                var heights=new List<(Vector2 p,float y)>();
                for(int a=0;a<16;a++) foreach(float part in new[]{.5f,1f})
                {
                    var p=s.at+Quaternion.Euler(0,a*22.5f,0)*Vector3.forward*(s.radius*part);
                    if(!State.Ground(p,out var floor)) { Check(name+" has ground everywhere",false,Spot3(p),false); continue; }
                    heights.Add((new Vector2(p.x-s.at.x,p.z-s.at.z),floor.y));
                }
                float square=heights.Sum(h=>h.p.x*h.p.x),mean=heights.Average(h=>h.y);
                foreach(var h in heights) { sx+=h.p.x*(h.y-mean); sz+=h.p.y*(h.y-mean); }
                sx/=square; sz/=square;
                float slope=Mathf.Atan(Mathf.Sqrt(sx*sx+sz*sz))*Mathf.Rad2Deg,off=heights.Max(h=>Mathf.Abs(h.y-mean-sx*h.p.x-sz*h.p.y));
                steep=Mathf.Max(steep,slope);
                rough=Mathf.Max(rough,off);
                if(slope>9 || off>.45f) Check(name+" stands on level ground",false,FormattableString.Invariant($"{slope:0.0} degrees, {off:0.00} m uneven at {Spot3(s.at)}"),false);
                string strange=Foreign(s.at,s.radius*.72f,d.transform);
                if(strange.Length>0) Check(name+": nothing else stands in it",false,$"{strange} at {Spot3(s.at)}",false);
                var use=d.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Use");
                if(Check(name+" has a place for the hands",use,null,false) && State.Ground(use.position,out var below))
                {
                    float high=use.position.y-below.y;
                    if(high is <.15f or >1.45f) Check(name+": the hands do not reach there",false,$"{high:0.00} m over the ground",false);
                }
            }
            Measure("steepest ground",steep,"degrees");
            Measure("most uneven ground",rough,"m");
            // What else has its place in the forest and must not lie in one of them.
            foreach(string id in CampaignState.TrapIds.Append(CampaignState.Crate).Append(CampaignState.Pack))
            {
                var at=State.PoseOf(id).position;
                if(at==default) continue;
                int hit=Enumerable.Range(0,all.Count).FirstOrDefault(i=>Flat(all[i].at,at)<all[i].radius+1.5f);
                if(Flat(all[hit].at,at)<all[hit].radius+1.5f) Check($"{id} lies outside of the small places",false,$"in {Small(hit,all[hit])}",false);
            }
            yield break;
        }

        // --- how to get there ---------------------------------------------------------------------------------------------

        IEnumerator OnFoot()
        {
            var all=State.Spots;
            var line=new List<Vector3>();
            float longest=0;
            int fine=0;
            for(int i=0;i<all.Count;i++)
            {
                var s=all[i];
                string name=Small(i,s);
                var d=Device(SpotId(i));
                if(!d) continue;
                float straight=ToRoad(s.at,out var road);
                int places=Reach(d,out var stand,200);
                if(!Check(name+" can be used",places>=4,places>0 ? $"{places} places" : Why(d),false) && places==0) continue;
                // It must do to come from the side it shows to the road.
                var front=s.at+Quaternion.Euler(0,s.yaw,0)*Vector3.forward*(s.radius*.6f);
                if(!Physics.Raycast(front+Vector3.up*1.5f,Vector3.down,out _,4,~0,QueryTriggerInteraction.Ignore)) Check(name+" has ground before it",false,Spot3(front),false);
                bool way=Route(road,stand.foot,line) || Route(Doorstep(),stand.foot,line);
                float length=0;
                for(int k=1;k<line.Count;k++) length+=Vector3.Distance(line[k-1],line[k]);
                float rest=line.Count>0 ? Flat(line[^1],stand.foot) : 999;
                if(!way || rest>1.6f) { Check(name+": there is a way from the road",false,$"the way ends {rest:0.0} m before it, {Spot3(s.at)}",false); continue; }
                if(length>straight*2.2f+25) Check(name+": the way is not a detour",false,$"{length:0} m for {straight:0} m",false);
                longest=Mathf.Max(longest,length);
                fine++;
                if(i%8==7) yield return null;
            }
            Same("all of them have a way",fine,all.Count);
            Measure("longest way from a road",longest,"m");
            // Three of them really on foot, one of each distance.
            var home=State.Home.transform.position;
            foreach(int i in new[]{0,all.Count/2,all.Count-1}.Select(n=>Enumerable.Range(0,all.Count).OrderBy(k=>ToRoad(all[k].at,out _)).ElementAt(n)))
            {
                ToRoad(all[i].at,out var road);
                if(!Footing(road,out var start) || Reach(Device(SpotId(i)),out var stand,3)==0) continue;
                Warp(start);
                yield return Walk($"{Small(i,all[i])}: he walks there",stand.foot,1,4,240);
            }
        }

        // --- by hand -------------------------------------------------------------------------------------------------------

        sealed class Labours { public bool began,back,done; public float took,part,most; public string words=""; public int frames; }
        // E goes down and stays down. What the screen shows meanwhile is written down.
        IEnumerator HoldE(int i,Vector3 aim,float seconds,Labours told,float upTo=1.01f)
        {
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            float last=0;
            for(float t=0;t<seconds && !State.Searched(i);t+=Time.deltaTime)
            {
                Look(aim);
                yield return null;
                told.took+=Time.deltaTime;
                if(!CampaignToil.On) { if(told.began && State.Searched(i)) break; if(told.began) { told.frames++; if(told.frames>4) break; } continue; }
                told.began=true;
                told.words=CampaignToil.Words;
                if(CampaignToil.Part<last-.001f) told.back=true;
                last=told.part=CampaignToil.Part;
                told.most=Mathf.Max(told.most,last);
                if(last>=upTo) break;
            }
            told.done=State.Searched(i);
            CampaignKeys.Rest();
            yield return Frames(2);
        }

        LootItem[] Contents(int i,HashSet<string> before=null) => State.TestItems
            .Where(p=>p.Value && p.Key.StartsWith(SpotId(i)+"/",StringComparison.Ordinal) && (before==null || !before.Contains(p.Key))).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value).ToArray();

        // A nervous hand: lets go, walks off, comes back, is hit in between.
        IEnumerator LetsGo()
        {
            int i=Enumerable.Range(0,State.Spots.Count).Where(k=>!State.Searched(k) && Reach(Device(SpotId(k)),out _,3)>=3).OrderBy(k=>Flat(State.Spots[k].at,State.Home.transform.position)).First();
            var d=Device(SpotId(i));
            Reach(d,out var spot,3);
            EmptyPockets();
            Warp(spot.foot);
            Look(spot.aim);
            yield return Frames(3);
            Same("he has it before him",Focus(),d.GetComponentInParent<IInteractable>());
            // One short press opens nothing.
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.E);
            yield return Wait(.5f);
            Check("one press does not search it",!State.Searched(i) && !CampaignToil.On);
            var half=new Labours();
            yield return HoldE(i,spot.aim,12,half,.5f);
            Check("he has begun",half.began && half.most>=.45f,$"{half.most:0.00}");
            yield return Wait(.3f);
            Check("he lets go, and the work stops",!CampaignToil.On && !State.Searched(i) && Contents(i).Length==0);
            // Walking away ends it even with the key down.
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Wait(.4f);
            Check("he goes on",CampaignToil.On,CampaignToil.Part);
            Warp(spot.foot+(spot.foot-spot.aim).normalized*4);
            yield return Wait(.4f);
            Check("whoever walks away has stopped",!CampaignToil.On && !State.Searched(i));
            CampaignKeys.Rest();
            Warp(spot.foot);
            Look(spot.aim);
            // A page over the screen, too.
            yield return Frames(3);
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Wait(.3f);
            paused=true;
            CampaignMenu.Show(CampaignMenu.Page.Journal);
            yield return Frames(4);
            Check("a page over the screen ends it",!CampaignToil.On && !State.Searched(i));
            CampaignMenu.Close();
            yield return Frames(3);
            paused=false;
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Same("nothing has come out of it so far",Contents(i).Length,0);
        }

        readonly Dictionary<SpotKind,(int n,int things,float value,float seconds)> smallBook=new();
        readonly Dictionary<string,int> smallThings=new();

        IEnumerator SearchAll()
        {
            var all=State.Spots;
            var stands=new List<Stance>();
            int good=0,odd=0;
            smallBook.Clear();
            smallThings.Clear();
            guarded=true;
            for(int i=0;i<all.Count;i++)
            {
                if(State.Searched(i)) continue;
                var s=all[i];
                string name=Small(i,s);
                var d=Device(SpotId(i));
                stands.Clear();
                if(!d || Reach(d,out var spot,999,stands)==0) continue;    // already reported
                EmptyPockets();
                var had=new HashSet<string>(State.TestItems.Keys);
                var work=new Labours();
                string tried="";
                // Where it does not work he takes another place to stand, as everybody would.
                for(int t=0;t<4 && !work.done;t++)
                {
                    spot=stands[stands.Count*t/4];
                    Warp(spot.foot);
                    Look(spot.aim);
                    yield return Frames(2);
                    if(t==0 && string.IsNullOrWhiteSpace(Ask(d))) Check(name+" says what can be done",false,null,false);
                    work=new Labours();
                    yield return HoldE(i,spot.aim,t==0 ? 9 : 7,work);
                    if(work.done) break;
                    var eye=Eye.transform.position;
                    tried+=$" From {Spot3(spot.foot)}: began {work.began}, {work.most:0.00} after {work.took:0.0} s; he stands at {Spot3(Feet)}, eye {Spot3(eye)}, looks at {(Focus() is Component c ? c.name : "nothing")}, wants to {Spot3(spot.aim)}, "+
                        $"his ray meets {(Physics.Raycast(eye,Eye.transform.forward,out var met,6,~0,QueryTriggerInteraction.Collide) ? $"{Whole(met.collider)} after {met.distance:0.00} m" : "nothing")}.";
                }
                if(tried!="") Note($"{name}, {stands.Count} places to stand:{tried}");
                if(!Check(name+" can be searched",work.done,Why(d),false)) continue;
                if(work.back) Check(name+": the ring never runs back",false,null,false);
                if(string.IsNullOrWhiteSpace(work.words)) Check(name+": the screen says what he does",false,null,false);
                English("work by hand",work.words);
                if(work.took is <.8f or >6.5f) Check(name+": it takes a few seconds",false,$"{work.took:0.0} s",false);
                yield return Wait(.9f);
                var found=Contents(i,had);
                if(found.Length is <1 or >4) Check(name+" gives one to three things",false,$"{found.Length}: {string.Join(", ",found.Select(x=>x.name))}",false);
                float value=0;
                foreach(var item in found)
                {
                    string what=Plain(item);
                    value+=State.TestPrefabs.TryGetValue(what,out var model) && model.CanBeSold ? model.Value : 0;
                    smallThings[what]=(smallThings.TryGetValue(what,out int n) ? n : 0)+1;
                    var at=item.transform.position;
                    if(Flat(at,s.at)>s.radius+2) Check($"{name}: {what} lies near it",false,$"{Flat(at,s.at):0.0} m away",false);
                    // On something, and not in the air above it.
                    float low=item.GetComponentsInChildren<Collider>().Where(x=>x.enabled).Select(x=>x.bounds.min.y).DefaultIfEmpty(at.y).Min();
                    if(!Physics.Raycast(new Vector3(at.x,low+.25f,at.z),Vector3.down,out var under,1.2f,~0,QueryTriggerInteraction.Ignore)) Check($"{name}: {what} lies on something",false,Spot3(at),false);
                    else if(!under.collider.GetComponentInParent<LootItem>() && Mathf.Abs(low-under.point.y)>.2f) Check($"{name}: {what} lies on the ground",false,$"{low-under.point.y:0.00} m above {Whole(under.collider)}",false);
                }
                // Every fifth one keeps its things, to see whether they are still there after loading.
                if(i%5!=0)
                    foreach(var item in found)
                    {
                        if(!item) continue;
                        string what=Plain(item);
                        bool reached=Press(item);
                        yield return Frames(2);
                        if(!reached || item && !item.IsInInventory) Check($"{name}: {what} can be picked up",false,reached ? "E did nothing" : Why(item),false);
                        EmptyPockets();
                    }
                // Once more: nothing.
                if(i%7==0)
                {
                    Warp(spot.foot);
                    had=new HashSet<string>(State.TestItems.Keys);
                    var twice=new Labours();
                    Look(spot.aim);
                    CampaignKeys.On=true;
                    CampaignKeys.Strike(KeyCode.E);
                    CampaignKeys.Hold(KeyCode.E);
                    yield return Wait(1.2f);
                    CampaignKeys.Rest();
                    Check(name+" gives nothing twice",!CampaignToil.On && Contents(i,had).Length==0,Contents(i,had).Length);
                }
                smallBook.TryGetValue(s.kind,out var sum);
                smallBook[s.kind]=(sum.n+1,sum.things+found.Length,sum.value+value,sum.seconds+work.took);
                good++;
                if(value>=250) odd++;
            }
            CampaignKeys.On=false;
            Same("all of them were searched",good,all.Count);
            foreach(var k in smallBook.OrderBy(k=>k.Key)) Note(FormattableString.Invariant($"{k.Key,-9} {k.Value.n,2} x, {k.Value.things/(float)k.Value.n:0.0} things, ${k.Value.value/k.Value.n:0} each, {k.Value.seconds/k.Value.n:0.0} s"));
            Note("things: "+string.Join(", ",smallThings.OrderByDescending(p=>p.Value).Select(p=>$"{p.Key} {p.Value}")));
            Measure("worth of all small places",smallBook.Values.Sum(v=>v.value),"$");
            Measure("a small place is worth",smallBook.Values.Sum(v=>v.value)/Mathf.Max(1,good),"$");
            Measure("of them worth a shout",odd);
            Check("they give many kinds of things",smallThings.Count>=12,smallThings.Count);
            Check("no thing is half of everything",smallThings.Values.Max()<smallThings.Values.Sum()*.25f,smallThings.OrderByDescending(p=>p.Value).First());
        }

        // --- what stays --------------------------------------------------------------------------------------------------------

        IEnumerator SmallAgain()
        {
            EmptyPockets();
            Warp(Doorstep());
            var open=Enumerable.Range(0,State.Spots.Count).Where(i=>!State.Searched(i)).ToArray();
            string digest=SmallDigest();
            var before=Snapshot();
            int lying=State.TestItems.Count(p=>p.Value && p.Key.StartsWith("spot/",StringComparison.Ordinal));
            Check("some of their things still lie there",lying>5,lying);
            yield return Leave();
            yield return Enter(here_,false);
            Day.SetPaused(true);
            var changed=Differences(before,Snapshot());
            Check("everything is as it was",changed.Count==0,string.Join("; ",changed));
            Same("they stand where they stood",SmallDigest(),digest);
            Same("what was searched is searched",string.Join(" ",Enumerable.Range(0,State.Spots.Count).Where(i=>!State.Searched(i))),string.Join(" ",open));
            Same("their things still lie there",State.TestItems.Count(p=>p.Value && p.Key.StartsWith("spot/",StringComparison.Ordinal)),lying);
            int shown=Enumerable.Range(0,State.Spots.Count).Count(i=>Device(SpotId(i)) && Device(SpotId(i)).transform.Find("After") is Transform after && after && after.gameObject.activeInHierarchy==!State.Searched(i));
            Same("each looks the way it is",shown,0);
        }

        // Somebody has been there: near the cabin a few are worth a look again, every morning.
        IEnumerator FreshAgain()
        {
            guarded=true;
            var home=State.Home.transform.position;
            var days=new List<int>();
            while(Day.CurrentDay<CampaignRules.LastMorning)
            {
                var searched=new HashSet<int>(Enumerable.Range(0,State.Spots.Count).Where(State.Searched));
                yield return NextLight();
                yield return Frames(3);
                var fresh=searched.Where(i=>!State.Searched(i)).ToArray();
                days.Add(fresh.Length);
                foreach(int i in fresh)
                {
                    float far=Flat(State.Spots[i].at,home);
                    if(far is <38 or >231) Check("only near the cabin",false,$"{Small(i,State.Spots[i])}, {far:0} m",false);
                }
                foreach(int i in fresh)
                {
                    if(Reach(Device(SpotId(i)),out var spot,3)==0) continue;
                    var had=new HashSet<string>(State.TestItems.Keys);
                    EmptyPockets();
                    Warp(spot.foot);
                    Look(spot.aim);
                    yield return Frames(2);
                    var work=new Labours();
                    yield return HoldE(i,spot.aim,9,work);
                    yield return Wait(.9f);
                    var found=Contents(i,had);
                    Check($"day {Day.CurrentDay}: {Small(i,State.Spots[i])} gives something again",work.done && found.Length is >=1 and <=4,$"done {work.done}, {found.Length} things");
                    if(i%2==0) foreach(var item in found) { Press(item); yield return Frames(2); EmptyPockets(); }
                }
                Warp(Doorstep());
            }
            CampaignKeys.On=false;
            Note("fresh again at dawn: "+string.Join(" ",days));
            Check("three to five every morning",days.All(n=>n is >=3 and <=5),string.Join(" ",days));
        }

        // Straight to the next morning, whatever the collector thinks of it.
        IEnumerator NextLight()
        {
            guarded=true;
            Inside();
            int day=Day.CurrentDay;
            Day.SetPaused(false);
            Day.ForceStartNextDay();
            yield return Frames(3);
            Same("a new day",Day.CurrentDay,day+1);
            if(CampaignRules.IsVisit(Day.CurrentDay)) Money(State.DueNow+600);
            if(Day.CurrentDay<CampaignRules.LastMorning) Day.SetPaused(true);
            EmptyPockets();
        }

        IEnumerator SmallWorth()
        {
            Measure("a small place takes",smallBook.Values.Sum(v=>v.seconds)/Mathf.Max(1,smallBook.Values.Sum(v=>v.n)),"s");
            yield break;
        }
    }
}
