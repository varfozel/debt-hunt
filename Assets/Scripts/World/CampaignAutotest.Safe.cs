using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Is there a place where the wolf cannot get at anybody? Whoever finds one has beaten the night.
    internal sealed partial class CampaignAutotest
    {
        sealed class Refuge
        {
            public string name;
            public Vector3 foot,near;           // where the player stands, and a place some metres away where the wolf can come from
            public float area,high;
        }
        readonly List<Refuge> refuges=new();

        IEnumerable<Step> Safe()
        {
            Quick();
            frames=30;
            yield return Must("start",900,Enter(report.seed));
            yield return Do("where nobody can be bitten",1800,Refuges());
            yield return Do("dusk",200,Evening());
            // Of each kind only the largest.
            foreach(var r in refuges.GroupBy(r=>r.name).Select(g=>g.OrderByDescending(x=>x.area).First()).OrderByDescending(x=>x.area).Take(14))
                yield return Do($"he waits on {r.name}",400,HoldsOut(r));
        }

        IEnumerator Refuges()
        {
            float all=0;
            foreach(var site in State.Grid.locations.OrderBy(s=>s.name,StringComparer.Ordinal))
            {
                if(site==State.Home) continue;                          // that one has a door and a wire
                int had=refuges.Count;
                yield return Survey(site.kind.ToString(),site.transform.position,site.radius+5);
                var here=refuges.Skip(had).OrderByDescending(r=>r.area).ToArray();
                all+=here.Sum(r=>r.area);
                foreach(var r in here.Take(10)) Note(FormattableString.Invariant($"{r.name}: {r.area:0.0} square metres at {Spot3(r.foot)}, {r.high:0.0} m above the ground"));
            }
            Measure("places where the wolf cannot bite, at the ten sites",refuges.Count);
            Measure("together",all,"square metres");
            // Rocks and trunks between them, the high ones.
            int sites=refuges.Count,looked=0;
            foreach(var (top,wide,height) in Solids().Where(r=>r.height>1.1f && r.wide>.5f).OrderBy(r=>(r.top.x*7.3f+r.top.z*3.1f)%1).Take(220).ToArray())
            {
                if(State.Grid.locations.Any(l=>Flat(l.transform.position,top)<l.radius+5)) continue;
                looked++;
                yield return Survey("forest",top-Vector3.up*height,wide+2.6f);
            }
            var wild=refuges.Skip(sites).OrderByDescending(r=>r.area).ToArray();
            Measure("high rocks and trunks looked at",looked);
            Measure("of them safe from the wolf",wild.Length);
            foreach(var r in wild.Take(8)) Note(FormattableString.Invariant($"{r.name}: {r.area:0.0} square metres at {Spot3(r.foot)}, {r.high:0.0} m above the ground"));
            // The tower has a ladder, which he does not climb.
            if(Device(State.Key(Kind.Lookout,"hatch")) is WorldDevice hatch && hatch && Reach(hatch,out var spot)>0 && NavMesh.SamplePosition(State.SiteOf(Kind.Lookout).transform.position+Vector3.forward*7,out var foot,5,NavMesh.AllAreas))
                refuges.Add(new Refuge {name="Lookout: the tower",foot=spot.foot,near=foot.position,area=14,high=6});
        }

        const float Cell=.3f;
        static readonly FieldInfo looksThrough=typeof(WerewolfAI).GetField("visionObstructionMask",BindingFlags.NonPublic|BindingFlags.Instance);

        // Every place around a site where a person can stand and get to, and whether the wolf can stand near enough to it, with nothing between them.
        IEnumerator Survey(string name,Vector3 centre,float radius)
        {
            int n=Mathf.CeilToInt(2*radius/Cell);
            var feet=new List<Vector3>();
            var on=new List<Collider>();
            var from=new int[n*n+1];
            for(int c=0;c<n*n;c++)
            {
                from[c]=feet.Count;
                float x=centre.x-radius+(c%n+.5f)*Cell,z=centre.z-radius+(c/n+.5f)*Cell,y=centre.y+14;
                if(c%n==0 && c/n%6==0) yield return null;
                if((x-centre.x)*(x-centre.x)+(z-centre.z)*(z-centre.z)>radius*radius) continue;
                for(int k=0;k<9 && Physics.Raycast(new Vector3(x,y,z),Vector3.down,out var hit,y-centre.y+9,~0,QueryTriggerInteraction.Ignore);k++)
                {
                    y=hit.point.y-.3f;
                    if(hit.normal.y<.7f || Mine(hit.collider) || hit.collider.GetComponentInParent<LootItem>() || !FreeAt(hit.point,.85f)) continue;
                    feet.Add(hit.point);
                    on.Add(hit.collider);
                }
            }
            from[n*n]=feet.Count;
            yield return null;
            var cell=new int[feet.Count];
            for(int c=0;c<n*n;c++) for(int i=from[c];i<from[c+1];i++) cell[i]=c;

            // Where the wolf can stand: on his mesh, and on the piece of it that hangs together with the roads.
            var mesh=new Vector3[feet.Count];
            var part=new int[feet.Count];
            for(int i=0;i<feet.Count;i++)
            {
                part[i]=NavMesh.SamplePosition(feet[i],out var hit,.45f,NavMesh.AllAreas) && Mathf.Abs(hit.position.y-feet[i].y)<.5f ? 0 : -1;
                mesh[i]=hit.position;
                if(i%4000==0) yield return null;
            }
            Vector3 root=default;
            float least=float.PositiveInfinity;
            foreach(var road in State.Grid.routes)
                foreach(var p in road.points)
                    if(Flat(p,centre)<least && NavMesh.SamplePosition(p,out var hit,3,NavMesh.AllAreas))
                    {
                        least=Flat(p,centre);
                        root=hit.position;
                    }
            var comes=new bool[feet.Count];
            var queue=new Queue<int>();
            int parts=0;
            for(int s=0;s<feet.Count;s++)
            {
                if(part[s]!=0) continue;
                parts++;
                bool joined=NavMesh.CalculatePath(root,mesh[s],NavMesh.AllAreas,passage) && passage.status==NavMeshPathStatus.PathComplete;
                part[s]=parts;
                queue.Enqueue(s);
                while(queue.Count>0)
                {
                    int i=queue.Dequeue();
                    comes[i]=joined;
                    foreach(int j in Around(i,1))
                        if(part[j]==0 && Mathf.Abs(mesh[j].y-mesh[i].y)<.6f && !NavMesh.Raycast(mesh[i],mesh[j],out _,NavMesh.AllAreas)) { part[j]=parts; queue.Enqueue(j); }
                }
                if(parts%10==0) yield return null;
            }

            // Where a person gets to from there: steps, hops of .85 m, and over what is no higher than 1.3 m.
            var got=new bool[feet.Count];
            for(int i=0;i<feet.Count;i++) if(comes[i]) { got[i]=true; queue.Enqueue(i); }
            int done=0;
            while(queue.Count>0)
            {
                int i=queue.Dequeue();
                if(++done%3000==0) yield return null;
                foreach(int j in Around(i,1))
                {
                    float up=feet[j].y-feet[i].y;
                    if(got[j] || up>.85f || up<-4) continue;
                    if(up>.4f && !FreeAt(new Vector3(feet[i].x,feet[j].y,feet[i].z),.85f) || up<-.4f && !FreeAt(new Vector3(feet[j].x,feet[i].y,feet[j].z),.85f)) continue;
                    got[j]=true;
                    queue.Enqueue(j);
                }
                for(int d=0;d<8;d++)
                    for(int far=4;far<7;far++)
                    {
                        int x=cell[i]%n+Mathf.RoundToInt(Mathf.Sin(d*Mathf.PI/4)*far),z=cell[i]/n+Mathf.RoundToInt(Mathf.Cos(d*Mathf.PI/4)*far);
                        if(x<0 || z<0 || x>=n || z>=n) continue;
                        for(int j=from[z*n+x];j<from[z*n+x+1];j++)
                        {
                            float up=feet[j].y-feet[i].y;
                            if(got[j] || up>.35f || up<-1.7f) continue;
                            var a=feet[i]+Vector3.up*1.75f;
                            var b=new Vector3(feet[j].x,a.y,feet[j].z);
                            if(Physics.SphereCast(a,.32f,(b-a).normalized,out _,(b-a).magnitude,~0,QueryTriggerInteraction.Ignore)) continue;
                            got[j]=true;
                            queue.Enqueue(j);
                        }
                    }
            }

            // And where he has nothing to fear. The bite reaches 2.3 m from foot to foot (WerewolfAI.attackRange).
            int mask=looksThrough!=null ? (LayerMask)looksThrough.GetValue(WerewolfAI.All[0]) : ~0;
            var calm=new bool[feet.Count];
            for(int i=0;i<feet.Count;i++)
            {
                if(i%1500==0) yield return null;
                if(!got[i] || comes[i]) continue;
                bool bitten=false;
                foreach(int j in Around(i,8))
                {
                    if(!comes[j] || (mesh[j]-feet[i]).sqrMagnitude>2.2f*2.2f) continue;
                    Vector3 eye=mesh[j]+Vector3.up*2,look=feet[i]+Vector3.up*1.1f-eye;
                    if(Physics.Raycast(eye,look.normalized,out var hit,look.magnitude,mask,QueryTriggerInteraction.Ignore) && !Mine(hit.collider)) continue;
                    bitten=true;
                    break;
                }
                calm[i]=!bitten;
            }
            for(int s=0;s<feet.Count;s++)
            {
                if(!calm[s]) continue;
                var all=new List<int>();
                calm[s]=false;
                queue.Enqueue(s);
                while(queue.Count>0)
                {
                    int i=queue.Dequeue();
                    all.Add(i);
                    foreach(int j in Around(i,1)) if(calm[j] && Mathf.Abs(feet[j].y-feet[i].y)<.85f) { calm[j]=false; queue.Enqueue(j); }
                }
                if(all.Count<3) continue;
                var mid=all.Aggregate(Vector3.zero,(sum,i)=>sum+feet[i])/all.Count;
                int best=all.OrderBy(i=>(feet[i]-mid).sqrMagnitude).First();
                float high=State.Ground(feet[best],out var ground) ? feet[best].y-ground.y : 0;
                int start=Enumerable.Range(0,feet.Count).Where(i=>comes[i]).OrderBy(i=>Mathf.Abs(Vector3.Distance(mesh[i],feet[best])-7)).FirstOrDefault();
                refuges.Add(new Refuge {name=$"{name}: {Whole(on[best]).Split('/')[^1].Replace("(Clone)","")}, {(high<.6f ? "on the ground" : FormattableString.Invariant($"{high:0} m up"))}",
                    foot=feet[best],near=mesh[start],area=all.Count*Cell*Cell,high=high});
            }

            IEnumerable<int> Around(int i,int far)
            {
                int cx=cell[i]%n,cz=cell[i]/n;
                for(int z=Mathf.Max(0,cz-far);z<=Mathf.Min(n-1,cz+far);z++)
                    for(int x=Mathf.Max(0,cx-far);x<=Mathf.Min(n-1,cx+far);x++)
                        for(int j=from[z*n+x];j<from[z*n+x+1];j++) if(j!=i) yield return j;
            }
        }
        static NavMeshPath alley;                                        // not at once: the editor forbids it while a component is being made
        static NavMeshPath passage => alley??=new NavMeshPath();

        // Two minutes with a lamp in full view. What does the wolf do?
        IEnumerator HoldsOut(Refuge r)
        {
            var wolf=Wolf;
            NoKnock();
            guarded=true;
            yield return Peace(wolf);
            Away(wolf);
            Warp(r.foot);
            yield return Frames(6);
            Need("he stands there",Vector3.Distance(Feet,r.foot)<.8f,$"{Spot3(Feet)} instead of {Spot3(r.foot)}");
            Need("the wolf is near",Bring(wolf,r.near));
            int hits=State.TestData.hits;
            float t=0,least=999,below=0,call=3;
            var states=new Dictionary<WerewolfState,float>();
            while(t<120 && State.TestData.hits==hits)
            {
                Lamp(true);
                t+=Time.deltaTime;
                // Whoever is not seen has only hidden well. So he whistles, and now the wolf knows where he is.
                if(t>call) { call+=6; NoiseSystem.EmitNoise(Feet,60,"Whistle"); }
                float far=Vector3.Distance(wolf.transform.position,Feet);
                least=Mathf.Min(least,far);
                if(far<5) below+=Time.deltaTime;
                states[wolf.CurrentState]=(states.TryGetValue(wolf.CurrentState,out float had) ? had : 0)+Time.deltaTime;
                yield return null;
            }
            string did=string.Join(", ",states.OrderByDescending(p=>p.Value).Take(4).Select(p=>$"{p.Key} {p.Value:0} s"));
            Check("the wolf gets at him",State.TestData.hits>hits,FormattableString.Invariant($"after {t:0} s, {r.name}, {r.area:0.0} square metres, nearest {least:0.0} m, {below:0} s within five metres; {did}"));
            Lamp(false);
            yield return Peace(wolf);
        }
    }
}
