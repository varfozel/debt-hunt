using System;
using System.Collections.Generic;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Where the heavy pieces stand. The owner of the campaign looks for the places once, out of the seed, and from then on they are things
    // like all others: sent to every guest and written into the save.
    public sealed partial class CampaignState
    {
        internal const string StockKey="stock/";
        int dealt;              // for so many players everything has been laid out
        float dealAgain;
        readonly List<(string id,string prefab)> todo=new();
        readonly HashSet<string> lacking=new();

        bool looks;
        void TickStock(float dt)
        {
            if(dealt>=data.crew || looks || (dealAgain-=dt)>0) return;
            dealAgain=4;
            StartCoroutine(DealAgain());
        }

        // The others are playing already, so the places are looked for in small slices.
        System.Collections.IEnumerator DealAgain()
        {
            looks=true;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            for(int rank=1;rank<=BigSites;rank++)
            {
                int site=SiteOfRank(rank);
                if(site==0 || Watched(Grid.locations[site])) continue;
                Wanted(rank,site,Mathf.Clamp(data.crew,1,4));
                if(todo.Count==0) continue;
                watch.Restart();
                foreach(var _ in Survey(site))
                    if(watch.Elapsed.TotalMilliseconds>2.5) { yield return null; watch.Restart(); }
            }
            Deal();
            looks=false;
        }

        // Also when a friend joins: his pieces come to the first ones, but not before anybody's eyes.
        void Deal()
        {
            int crew=Mathf.Clamp(data.crew,1,4);
            bool all=true;
            for(int rank=1;rank<=BigSites+1;rank++)
            {
                int site=rank<=BigSites ? SiteOfRank(rank) : (int)WorldGrid.Site.DeepForest;
                if(site==0) continue;
                Wanted(rank,site,crew);
                if(todo.Count>0)
                {
                    if(Watched(Grid.locations[site])) all=false;
                    else Lay(site);
                }
                if(rank!=1) continue;
                todo.Clear();
                Owes(StockKey+"road",PieceOf(CampaignRules.Craft.Metal,site,7));
                if(todo.Count>0) LayBesideRoad(site);
            }
            if(lacking.Count>0) Debug.Log("This build has no model yet of "+string.Join(", ",lacking));
            lacking.Clear();
            surveyed.Clear();
            if(all) dealt=crew;
        }
        void Owes(string id,string prefab)
        {
            if(prefab==null || data.collected.Contains(id) || spawned.ContainsKey(id)) return;
            if(prefabs.ContainsKey(prefab)) todo.Add((id,prefab));
            else lacking.Add(prefab);
        }
        // What this site still owes them.
        void Wanted(int rank,int site,int crew)
        {
            string key=StockKey+site+"/";
            todo.Clear();
            if(rank>BigSites) { Owes(key+"box",CampaignRules.Strongbox); return; }
            Owes(key+"machine",CampaignRules.MachineAt(rank));
            Owes(key+"also",CampaignRules.AlsoAt(rank));
            foreach(var craft in crafts)
                for(int n=0;n<CampaignRules.Pieces(rank,craft,crew);n++) Owes(key+craft+"/"+n,PieceOf(craft,site,n));
        }
        static readonly CampaignRules.Craft[] crafts={CampaignRules.Craft.Metal,CampaignRules.Craft.Electric,CampaignRules.Craft.Fine};

        bool Watched(WorldPoi site)
        {
            foreach(var p in players.Values)
                if(p && Vector3.Distance(p.transform.position,site.transform.position)<site.radius+45) return true;
            return false;
        }

        // One after the other out of a shuffled row, so that a site does not hold four times the same.
        string PieceOf(CampaignRules.Craft craft,int site,int n)
        {
            var names=new List<string>(CampaignRules.Made(craft));
            foreach(var name in names) if(!prefabs.ContainsKey(name)) lacking.Add(name);
            if(names.Exists(prefabs.ContainsKey)) names.RemoveAll(name=>!prefabs.ContainsKey(name));
            int turn=data.recipe.Stream(WorldRecipe.Domain.Loot,600+(int)craft,site)%names.Count;
            return names[(turn+n)%names.Count];
        }

        void Stand(string id,string prefab,Vector3 floor,float yaw)
        {
            data.Take(id);
            Spawn(new WorldCampaign.Item {id=id,prefab=prefab,count=1,mended=InitialFault(prefab,id),position=floor+Vector3.up*Rest(prefabs[prefab]),turn=yaw});
        }

        // --- a site ----------------------------------------------------------------------------------------

        // As large as the largest of them, so the places do not depend on which model it is.
        static readonly Vector3 bulk=new(.42f,.4f,.42f);
        static readonly Collider[] touched=new Collider[24];

        struct Berth { internal Vector3 at; internal float yaw,score; }

        void Lay(int number)
        {
            var site=Grid.locations[number];
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Loot,640,number));
            Physics.SyncTransforms();
            // What goes into a pocket lies where such things always lay, on tables and boards.
            var marks=new List<Vector3>();
            foreach(var mark in site.loot) marks.Add(site.transform.TransformPoint(mark));
            for(int i=marks.Count-1;i>0;i--) { int j=rng.Next(i+1); (marks[i],marks[j])=(marks[j],marks[i]); }
            var berths=Berths(number,rng);
            var taken=new List<Vector3>();
            // Pieces of the first deal keep their distance from the new ones, too.
            foreach(var item in LootItem.All) if(item && !item.IsInInventory && item.Heavy) taken.Add(item.transform.position);
            var missed=new List<(string id,string prefab)>();
            foreach(var (id,prefab) in todo)
            {
                bool heavy=CampaignRules.Heavy(prefab);
                if(!heavy && marks.Count>0)
                {
                    var mark=marks[^1];
                    marks.RemoveAt(marks.Count-1);
                    if(Place(id,prefab,mark)) { data.Take(id); continue; }
                }
                int pick=berths.FindIndex(b=>!taken.Exists(t=>Far(t,b.at)<1.35f));
                if(pick<0) { missed.Add((id,prefab)); continue; }
                taken.Add(berths[pick].at);
                Stand(id,prefab,berths[pick].at,berths[pick].yaw);
            }
            if(missed.Count==0) return;
            // A site without its goods is worse than a long picture. All of it is looked at anew, nothing remembered.
            Debug.LogWarning($"No room for {missed.Count} heavy pieces at {site.Id}, once more");
            berths=Berths(number,rng);
            foreach(var (id,prefab) in missed)
            {
                int pick=berths.FindIndex(b=>!taken.Exists(t=>Far(t,b.at)<1.35f));
                if(pick<0) { Debug.LogWarning($"No room for {id}"); continue; }
                taken.Add(berths[pick].at);
                Stand(id,prefab,berths[pick].at,berths[pick].yaw);
            }
        }

        static float Far(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;

        // The ground a step further on: level enough, not higher or lower than a cart can go.
        static bool Tread(Vector3 from,float step,out Vector3 floor)
        {
            floor=from;
            if(!Physics.Raycast(from+Vector3.up*1.5f,Vector3.down,out var hit,3,~0,QueryTriggerInteraction.Ignore) ||
                hit.normal.y<.86f || Mathf.Abs(hit.point.y-from.y)>step || hit.collider.GetComponentInParent<LootItem>()) return false;
            floor=hit.point;
            return true;
        }

        static bool Passes(Vector3 floor)
        {
            int n=Physics.OverlapSphereNonAlloc(floor+Vector3.up*1.02f,.75f,touched,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(touched[i] is not TerrainCollider && !touched[i].GetComponentInParent<LootItem>()) return false;
            return true;
        }

        // Where something could stand, before chance and the wolf have their say.
        struct Stall { internal Vector3 at; internal float yaw; internal int steps; internal bool wall,roof; }
        // The ground around a site by the metre: how many steps from the road, and the stalls found from there. What the rays have said is
        // remembered: when a mushroom lies there later, only the squares around it are asked again.
        sealed class Plot
        {
            internal Vector3 middle;
            internal int reach,side,reached,road;
            internal int[] steps;
            internal Vector3[] floors;
            internal readonly List<Stall> stalls=new();
            internal Dictionary<Collider,Bounds> stood;
            internal readonly Dictionary<int,Vector3?> ways=new();                     // square and side: the ground there, or no way
            internal readonly Dictionary<int,(bool seen,Stall? stall)> looks=new();    // square and one of the 25 around it
        }
        readonly Dictionary<int,Plot> surveyed=new();

        // All big sites of a new campaign, while the wolf still learns. One that has been laid out once needs nothing more.
        IEnumerable<object> SurveyAll()
        {
            foreach(string id in Grid.Campaign.collected) if(id.StartsWith(StockKey,StringComparison.Ordinal)) yield break;
            for(int rank=1;rank<=BigSites+1;rank++)
            {
                int site=rank<=BigSites ? SiteOfRank(rank) : (int)WorldGrid.Site.DeepForest;
                if(site!=0) foreach(var step in Survey(site)) yield return step;
            }
        }

        // All good places of a site, the best first.
        List<Berth> Berths(int number,System.Random rng)
        {
            surveyed.Remove(number,out var plot);
            int before=plot!=null ? plot.stalls.Count : -1;
            foreach(var _ in Survey(number,plot)) { }
            surveyed.Remove(number,out plot);
            Debug.Log($"Room at {Grid.locations[number].Id}: {plot.stalls.Count} stalls, {before} before the small things lay there, {plot.reached} squares from {plot.road} on the road");
            var site=Grid.locations[number];
            var middle=site.transform.position;
            var doors=new List<Vector3>();
            foreach(var d in devices.Values) if(d.action==WorldDevice.Action.Door && d.site==site) doors.Add(d.ClosedAt);
            var traps=new List<Vector3>();
            for(int i=0;i<TrapIds.Length;i++) if(On(TrapIds[i])) traps.Add(TrapAt(i));
            var lair=hunt.Lair;
            var list=new List<Berth>();
            foreach(var r in plot.stalls)
            {
                var at=r.at;
                if(traps.Exists(t=>(t-at).sqrMagnitude<4) || Far(at,lair)<3.5f || doors.Exists(d=>Far(d,at)<1.5f)) continue;
                float score=(float)rng.NextDouble()*1.2f+(r.wall ? 2 : 0)-r.steps*.02f;
                if(doors.Exists(d=>Far(d,at)<5)) score+=.8f;
                if(r.roof) score+=.4f;
                float beyond=Far(at,middle)-site.radius-2;
                if(beyond>0) score-=4+beyond*.2f; // only when the site itself is full
                list.Add(new Berth {at=at,yaw=r.yaw,score=score});
            }
            list.Sort((a,b)=>b.score!=a.score ? b.score.CompareTo(a.score) : a.at.x!=b.at.x ? a.at.x.CompareTo(b.at.x) : a.at.z.CompareTo(b.at.z));
            return list;
        }

        // What stands on this ground and where.
        static Dictionary<Collider,Bounds> Solids(Plot plot)
        {
            Physics.SyncTransforms();
            var all=new Dictionary<Collider,Bounds>();
            foreach(var body in Physics.OverlapBox(plot.middle,new Vector3(plot.reach+5,200,plot.reach+5),Quaternion.identity,~0,QueryTriggerInteraction.Ignore)) all[body]=body.bounds;
            return all;
        }

        // Between the survey and the deal small things were laid out, a mushroom here, a trap there. These squares are near one.
        HashSet<int> Changed(Plot plot)
        {
            var near=new HashSet<int>();
            var now=Solids(plot);
            void Around(Bounds b)
            {
                int Row(float at,float from) => Mathf.Clamp(Mathf.RoundToInt(at-from)+plot.reach,0,plot.side-1);
                for(int z=Row(b.min.z-3,plot.middle.z);z<=Row(b.max.z+3,plot.middle.z);z++)
                    for(int x=Row(b.min.x-3,plot.middle.x);x<=Row(b.max.x+3,plot.middle.x);x++) near.Add(z*plot.side+x);
            }
            foreach(var (body,b) in now) if(!plot.stood.TryGetValue(body,out var was)) Around(b); else if(was!=b) { Around(was); Around(b); }
            foreach(var (body,b) in plot.stood) if(!now.ContainsKey(body)) Around(b);
            return near;
        }

        // The cart is sent over the ground from the road, square by square. Whatever stands an arm's length from where it gets to, with nothing
        // between, can be loaded. Tens of thousands of rays, so in slices.
        IEnumerable<object> Survey(int number,Plot known=null)
        {
            var site=Grid.locations[number];
            var middle=site.transform.position;
            int reach=Mathf.CeilToInt(site.radius+26),side=reach*2+1;
            var steps=new int[side*side]; // 0: not reached
            var floors=new Vector3[side*side];
            var plot=new Plot {middle=middle,reach=reach,side=side,steps=steps,floors=floors};
            var near=known!=null ? Changed(known) : null;
            if(near is {Count: 0}) { surveyed[number]=known; yield break; }
            plot.stood=Solids(plot);
            var queue=new Queue<int>();
            int Cell(Vector3 p)
            {
                int x=Mathf.RoundToInt(p.x-middle.x)+reach,z=Mathf.RoundToInt(p.z-middle.z)+reach;
                return x<0 || z<0 || x>=side || z>=side ? -1 : z*side+x;
            }
            // True: what was found out from this square about that one still holds.
            bool Holds(int from,int about) => known!=null && !near.Contains(about) && known.steps[from]!=0 && known.floors[from]==floors[from];
            foreach(var road in Grid.routes)
                for(int i=1;i<road.points.Length;i++)
                {
                    Vector3 a=road.points[i-1],b=road.points[i];
                    if(Far(a,middle)>reach+30 && Far(b,middle)>reach+30) continue;
                    int parts=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)));
                    for(int k=0;k<=parts;k++)
                    {
                        var p=Vector3.Lerp(a,b,k/(float)parts);
                        int c=Cell(p);
                        if(c<0 || steps[c]>0 || !Ground(p,out var floor)) continue;
                        steps[c]=1;
                        plot.road++;
                        floors[c]=floor;
                        queue.Enqueue(c);
                    }
                }
            var reached=new List<int>();
            while(queue.Count>0)
            {
                int c=queue.Dequeue();
                reached.Add(c);
                if(reached.Count%32==0) yield return null;
                if(steps[c]>45) continue;
                for(int k=0;k<4;k++)
                {
                    int x=c%side+(k==0 ? 1 : k==1 ? -1 : 0),z=c/side+(k==2 ? 1 : k==3 ? -1 : 0);
                    if(x<0 || z<0 || x>=side || z>=side) continue;
                    int next=z*side+x;
                    if(steps[next]!=0) continue;
                    if(!Holds(c,next) || !known.ways.TryGetValue(c*4+k,out var way))
                    {
                        var to=new Vector3(middle.x+x-reach,floors[c].y,middle.z+z-reach);
                        way=Tread(to,.45f,out var floor) && Passes(floor) ? floor : null;
                    }
                    plot.ways[c*4+k]=way;
                    if(way is not Vector3 there) continue; // perhaps from another side
                    steps[next]=steps[c]+1;
                    floors[next]=there;
                    queue.Enqueue(next);
                }
            }

            var tried=new bool[side*side];
            for(int n=0;n<reached.Count;n++)
            {
                if(n%16==15) yield return null;
                int c=reached[n];
                for(int k=0;k<25;k++)
                {
                    int x=c%side+k%5-2,z=c/side+k/5-2,cell=z*side+x;
                    // On the road itself nothing stands in the way of the wheels.
                    if(x<0 || z<0 || x>=side || z>=side || tried[cell] || steps[cell]==1) continue;
                    if(!Holds(c,cell) || !known.looks.TryGetValue(c*25+k,out var look)) look=Look(floors[c],new Vector3(middle.x+x-reach,floors[c].y,middle.z+z-reach));
                    plot.looks[c*25+k]=look;
                    if(!look.seen) continue;
                    tried[cell]=true;
                    if(look.stall is not Stall stall) continue;
                    stall.steps=steps[c];
                    plot.stalls.Add(stall);
                }
            }
            plot.reached=reached.Count;
            surveyed[number]=plot;
        }

        // Seen: an arm's length from the cart and nothing between. Then a thing stands there or it does not, from the next square it is no better.
        (bool seen,Stall? stall) Look(Vector3 cart,Vector3 at)
        {
            if(!Tread(at,.7f,out at)) return default;
            if(Physics.Linecast(cart+Vector3.up,at+Vector3.up*.7f,~0,QueryTriggerInteraction.Ignore)) return default;
            if(!Berthed(ref at,out float yaw,out bool wall) || scenery.OnRoad(at)) return (true,null);
            return (true,new Stall {at=at,yaw=yaw,wall=wall,roof=Physics.Raycast(at+Vector3.up,Vector3.up,7,~0,QueryTriggerInteraction.Ignore)});
        }

        // With its back to a wall when there is one, else as the ground lies.
        bool Berthed(ref Vector3 at,out float yaw,out bool wall)
        {
            wall=false;
            yaw=0;
            float near=1.3f;
            RaycastHit back=default;
            for(int k=0;k<8;k++)
                if(Physics.Raycast(at+Vector3.up*.5f,Quaternion.Euler(0,k*45,0)*Vector3.forward,out var hit,near,~0,QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(hit.normal.y)<.3f && hit.collider is not TerrainCollider && !hit.collider.GetComponent<WorldChunk>())
                {
                    near=hit.distance;
                    back=hit;
                    wall=true;
                }
            if(wall)
            {
                var away=Vector3.ProjectOnPlane(back.normal,Vector3.up).normalized;
                var to=new Vector3(back.point.x,at.y,back.point.z)+away*.5f;
                yaw=Quaternion.LookRotation(-away).eulerAngles.y;
                if(Tread(to,.3f,out to) && Vacant(to,Quaternion.Euler(0,yaw,0),bulk)) { at=to; return true; }
                wall=false;
            }
            yaw=Mathf.Repeat(at.x*37+at.z*61,360);
            return Vacant(at,Quaternion.Euler(0,yaw,0),bulk);
        }

        // --- the one by the road -----------------------------------------------------------------------------

        // The first heavy thing a newcomer meets, on his way to the nearest site.
        void LayBesideRoad(int site)
        {
            var way=ways[site];
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Loot,650,site));
            for(int round=0;round<2;round++)
            {
                float from=round==0 ? CampaignRules.RoadsideFrom : 60,to=round==0 ? CampaignRules.RoadsideTo : 230,gone=0;
                var good=new List<(Vector3 at,float yaw)>();
                for(int i=1;i<way.Count;i++)
                {
                    float leg=Vector3.Distance(way[i-1],way[i]);
                    var side=Vector3.Cross(Vector3.up,way[i]-way[i-1]).normalized;
                    for(float d=0;d<leg;d+=2)
                    {
                        if(gone+d<from || gone+d>to) continue;
                        var middle=Vector3.Lerp(way[i-1],way[i],d/leg);
                        foreach(int hand in hands)
                            for(float off=2;off<6;off+=.5f)
                            {
                                if(!Ground(middle+side*(hand*off),out var at) || scenery.OnRoad(at)) continue;
                                float yaw=Quaternion.LookRotation(side*hand).eulerAngles.y;
                                if(Steep(at) || TrapNear(at,3) || !Vacant(at,Quaternion.Euler(0,yaw,0),bulk) || SiteAt(at)!=0 ||
                                    Array.Exists(Grid.Spots,s=>Far(s.at,at)<s.radius+3)) continue;
                                good.Add((at,yaw));
                                break;
                            }
                    }
                    gone+=leg;
                }
                if(good.Count==0) continue;
                var (spot,turn)=good[rng.Next(good.Count)];
                Stand(todo[0].id,todo[0].prefab,spot,turn);
                return;
            }
            Debug.LogWarning("No room for the piece beside the road");
        }
        static readonly int[] hands={1,-1};

        // Free ground for this thing at the place or a few steps from it.
        Vector3 FreeBeside(Vector3 at,LootItem model)
        {
            var box=model.GetComponent<BoxCollider>();
            if(!model.Heavy || !box) return Clear(at,model);
            for(int ring=0;ring<5;ring++)
                for(int k=0;k<(ring==0 ? 1 : 8);k++)
                {
                    var p=at+Quaternion.Euler(0,k*45+ring*20,0)*Vector3.forward*(ring*.8f);
                    if(ring>0 && Physics.Linecast(at+Vector3.up*.9f,p+Vector3.up*.9f,~0,QueryTriggerInteraction.Ignore)) continue;
                    if(Tread(p,1.2f,out var floor) && Vacant(floor,Quaternion.identity,box.size*.5f)) return floor;
                }
            return at;
        }
    }
}
