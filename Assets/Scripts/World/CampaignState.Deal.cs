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

        void TickStock(float dt)
        {
            if(dealt>=data.crew || (dealAgain-=dt)>0) return;
            dealAgain=4;
            Deal();
        }

        // Also when a friend joins: his pieces come to the first ones, but not before anybody's eyes.
        void Deal()
        {
            int crew=Mathf.Clamp(data.crew,1,4);
            bool all=true;
            void Want(string id,string prefab)
            {
                if(prefab==null || data.collected.Contains(id) || spawned.ContainsKey(id)) return;
                if(prefabs.ContainsKey(prefab)) todo.Add((id,prefab));
                else lacking.Add(prefab);
            }
            for(int rank=1;rank<=BigSites+1;rank++)
            {
                int site=rank<=BigSites ? SiteOfRank(rank) : (int)WorldGrid.Site.DeepForest;
                if(site==0) continue;
                string key=StockKey+site+"/";
                todo.Clear();
                if(rank>BigSites) Want(key+"box",CampaignRules.Strongbox);
                else
                {
                    Want(key+"machine",CampaignRules.MachineAt(rank));
                    Want(key+"also",CampaignRules.AlsoAt(rank));
                    foreach(var craft in crafts)
                        for(int n=0;n<CampaignRules.Pieces(rank,craft,crew);n++) Want(key+craft+"/"+n,PieceOf(craft,site,n));
                }
                if(todo.Count>0)
                {
                    if(Watched(Grid.locations[site])) all=false;
                    else Lay(site);
                }
                if(rank!=1) continue;
                todo.Clear();
                Want(StockKey+"road",PieceOf(CampaignRules.Craft.Metal,site,7));
                if(todo.Count>0) LayBesideRoad(site);
            }
            if(lacking.Count>0) Debug.Log("This build has no model yet of "+string.Join(", ",lacking));
            lacking.Clear();
            if(all) dealt=crew;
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
            Spawn(new WorldCampaign.Item {id=id,prefab=prefab,count=1,position=floor+Vector3.up*Rest(prefabs[prefab]),turn=yaw});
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
            int short_=0;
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
                if(pick<0) { short_++; continue; }
                taken.Add(berths[pick].at);
                Stand(id,prefab,berths[pick].at,berths[pick].yaw);
            }
            if(short_>0) Debug.LogWarning($"No room for {short_} heavy pieces at {site.Id}");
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

        // All good places of a site, the best first. The cart is sent over the ground from the road, square by square. Whatever stands an arm's
        // length from where it gets to, with nothing between, can be loaded.
        List<Berth> Berths(int number,System.Random rng)
        {
            var site=Grid.locations[number];
            var middle=site.transform.position;
            int reach=Mathf.CeilToInt(site.radius+26),side=reach*2+1;
            var steps=new int[side*side]; // 0: not reached
            var floors=new Vector3[side*side];
            var queue=new Queue<int>();
            int Cell(Vector3 p)
            {
                int x=Mathf.RoundToInt(p.x-middle.x)+reach,z=Mathf.RoundToInt(p.z-middle.z)+reach;
                return x<0 || z<0 || x>=side || z>=side ? -1 : z*side+x;
            }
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
                        floors[c]=floor;
                        queue.Enqueue(c);
                    }
                }
            var reached=new List<int>();
            while(queue.Count>0)
            {
                int c=queue.Dequeue();
                reached.Add(c);
                if(steps[c]>45) continue;
                for(int k=0;k<4;k++)
                {
                    int x=c%side+(k==0 ? 1 : k==1 ? -1 : 0),z=c/side+(k==2 ? 1 : k==3 ? -1 : 0);
                    if(x<0 || z<0 || x>=side || z>=side) continue;
                    int next=z*side+x;
                    if(steps[next]!=0) continue;
                    var to=new Vector3(middle.x+x-reach,floors[c].y,middle.z+z-reach);
                    if(!Tread(to,.45f,out var floor) || !Passes(floor)) continue; // perhaps from another side
                    steps[next]=steps[c]+1;
                    floors[next]=floor;
                    queue.Enqueue(next);
                }
            }

            var doors=new List<Vector3>();
            foreach(var d in devices.Values) if(d.action==WorldDevice.Action.Door && d.site==site) doors.Add(d.ClosedAt);
            var lair=hunt.Lair;
            var list=new List<Berth>();
            var tried=new bool[side*side];
            foreach(int c in reached)
                for(int dz=-2;dz<=2;dz++)
                    for(int dx=-2;dx<=2;dx++)
                    {
                        int x=c%side+dx,z=c/side+dz;
                        if(x<0 || z<0 || x>=side || z>=side || tried[z*side+x]) continue;
                        var at=new Vector3(middle.x+x-reach,floors[c].y,middle.z+z-reach);
                        // On the road itself nothing stands in the way of the wheels.
                        if(steps[z*side+x]==1 || !Tread(at,.7f,out at)) continue;
                        if(Physics.Linecast(floors[c]+Vector3.up,at+Vector3.up*.7f,~0,QueryTriggerInteraction.Ignore)) continue;
                        tried[z*side+x]=true;
                        if(!Berthed(ref at,out float yaw,out bool wall) || scenery.OnRoad(at) || TrapNear(at,2) ||
                            Far(at,lair)<3.5f || doors.Exists(d=>Far(d,at)<1.5f)) continue;
                        float score=(float)rng.NextDouble()*1.2f+(wall ? 2 : 0)-steps[c]*.02f;
                        if(doors.Exists(d=>Far(d,at)<5)) score+=.8f;
                        if(Physics.Raycast(at+Vector3.up,Vector3.up,7,~0,QueryTriggerInteraction.Ignore)) score+=.4f;
                        float beyond=Far(at,middle)-site.radius-2;
                        if(beyond>0) score-=4+beyond*.2f; // only when the site itself is full
                        list.Add(new Berth {at=at,yaw=yaw,score=score});
                    }
            list.Sort((a,b)=>b.score!=a.score ? b.score.CompareTo(a.score) : a.at.x!=b.at.x ? a.at.x.CompareTo(b.at.x) : a.at.z.CompareTo(b.at.z));
            return list;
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
