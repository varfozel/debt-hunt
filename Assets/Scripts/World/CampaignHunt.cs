using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // Only the campaign authority builds navigation, chooses the lair and wakes the wolves.
    public sealed class CampaignHunt : MonoBehaviour
    {
        NavMeshData mesh;
        NavMeshDataInstance instance;
        CampaignState state;
        readonly List<WerewolfAI> wolves=new();
        readonly List<NavMeshObstacle> gates=new();
        NavMeshPath path; // Made in Setup: the editor forbids it in the constructor of a component.
        Vector3 lair,home;
        float ring;
        bool powered;

        internal bool Ready => wolves.Count>0;
        // Only the server knows it by itself. The others hear of it through the wolf.
        internal Vector3 Lair => lair!=Vector3.zero ? lair : WerewolfAI.BedPlace;
        internal IEnumerable<WerewolfAI> Out => wolves.Where(w=>w && w.IsActiveInWorld && !w.IsAsleep);

        static GameObject Beast => CoopCatalogue.Load().identities.First(e=>e.prefab.GetComponent<WerewolfAI>()).prefab;
        // The cells of the map stay a third of his radius, as the project has them. With .16 the radius takes a fourth cell,
        // and the doorway of the cabin, 1.66 m wide, falls shut whenever it stands badly on the grid.
        // Half of the threads stays free. Otherwise the picture, while it waits for its own small tasks, takes over one of these
        // long ones, and then it stands still until the last square is done.
        static NavMeshBuildSettings Feet
        {
            get
            {
                var feet=NavMesh.GetSettingsByID(Beast.GetComponent<NavMeshAgent>().agentTypeID);
                feet.maxJobWorkers=(uint)Mathf.Max(1,Unity.Jobs.LowLevel.Unsafe.JobsUtility.JobWorkerCount/2);
                return feet;
            }
        }
        static Bounds Land(WorldGrid grid) => new(Vector3.up*48,new Vector3(grid.size,112,grid.size));

        AsyncOperation learning;
        System.Diagnostics.Stopwatch timer;
        internal float Learned => learning==null || learning.isDone ? 1 : Mathf.Min(.99f,learning.progress);

        // The whole map, on other threads, while the loading screen goes on living. Everything that stands in his way stands there already.
        internal void Learn(CampaignState campaign)
        {
            path=new NavMeshPath();
            state=campaign;
            timer=System.Diagnostics.Stopwatch.StartNew();
            var grid=campaign.Grid;
            var bounds=Land(grid);
            var sources=PrototypeSurvival.CollectObstacles(bounds);
            sources.RemoveAll(s=>s.component && s.component.GetComponent<WorldDevice>() is WorldDevice d &&
                d.action==WorldDevice.Action.Door);
            home=grid.locations[0].transform.position;
            // With his shoulder he would run through the corner of the woodshed. Of the one at home: other places have one, too, and the
            // colliders come in no fixed order.
            var shed=sources.FirstOrDefault(s=>s.component && s.component.name=="Woodshed" && s.component.transform.IsChildOf(grid.locations[0].transform));
            if(shed.component && shed.component.TryGetComponent<Collider>(out var timber))
            {
                var house=grid.locations[0].transform;
                var middle=house.InverseTransformPoint(timber.bounds.center);
                sources.Add(new NavMeshBuildSource {shape=NavMeshBuildSourceShape.ModifierBox,area=1,size=new Vector3(4.14f+.8f,5,2.57f+.8f),
                    transform=Matrix4x4.TRS(house.TransformPoint(middle),house.rotation,Vector3.one)});
            }
            ring=campaign.Scenery.Ring;
            var feet=Feet;
            mesh=new NavMeshData(feet.agentTypeID);
            learning=NavMeshBuilder.UpdateNavMeshDataAsync(mesh,feet,sources,bounds);
        }

        // Whoever turns back while he learns: the other threads still read the forest.
        internal void Forget()
        {
            if(!mesh || learning==null || learning.isDone) return;
            NavMeshBuilder.Cancel(mesh);
        }

        Transform[] marks;
        HuntRoutes[] minds;

        // Where he can go, in slices. The wolves themselves come with Release.
        internal IEnumerable<object> Explore()
        {
            var campaign=state;
            var grid=campaign.Grid;
            instance=NavMesh.AddNavMeshData(mesh);
            foreach(var gap in campaign.Scenery.Gates)
            {
                var gate=new GameObject("Fence gate").AddComponent<NavMeshObstacle>();
                gate.transform.SetParent(transform,false);
                gate.transform.SetPositionAndRotation(gap.position+Vector3.up*1.2f,gap.rotation);
                gate.shape=NavMeshObstacleShape.Box;
                gate.size=new Vector3(gap.width+1.2f,5,1.1f);
                gate.carveOnlyStationary=false;
                gate.carving=true;
                gate.enabled=false;
                gates.Add(gate);
            }
            yield return null;
            bool Reachable(Vector3 start,Vector3 end) =>
                NavMesh.CalculatePath(start,end,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
            bool Sample(Vector3 p,out NavMeshHit hit) => NavMesh.SamplePosition(p,out hit,2,NavMesh.AllAreas) &&
                Mathf.Abs(hit.position.y-p.y)<1;
            var danger=grid.locations[(int)WorldGrid.Site.DeepForest];
            if(!instance.valid || !Sample(danger.transform.TransformPoint(danger.patrol[0]),out var origin) ||
                Vector3.Distance(origin.position,home)<80)
            {
                Debug.LogWarning("Hunt disabled: no safe lair.");
                yield break;
            }
            lair=origin.position;
            var routes=new HuntRoutes(grid);
            var legs=new List<Vector3>();
            var route=new List<Transform>();
            int inside=0,total=0,direct=0,routed=0;
            void Doorway(Vector3 middle,Vector3 forward)
            {
                total++;
                if(!Sample(middle+forward*1.7f,out var entry) || !Sample(middle-forward*1.7f,out var yard)) return;
                if(Reachable(yard.position,entry.position)) inside++;
                if(!routes.Plan(lair,entry.position,legs)) return;
                routed++;
                if(legs.Count==1) direct++;
            }
            foreach(var site in grid.locations.Skip(1))
            {
                foreach(var local in site.patrol)
                {
                    if(!Sample(site.transform.TransformPoint(local),out var hit) ||
                        !routes.Plan(lair,hit.position,legs) || Vector3.Distance(hit.position,home)<40) continue;
                    var mark=new GameObject(site.Id+" patrol").transform;
                    mark.SetParent(transform,false);
                    mark.position=hit.position;
                    route.Add(mark);
                    yield return null;
                }
                foreach(var t in site.GetComponentsInChildren<Transform>())
                    if(t.name=="KitPortal") { Doorway(t.position,t.forward); yield return null; }
            }
            var cabin=grid.locations[0].transform;
            bool homeOpen=Sample(cabin.TransformPoint(0,.1f,-.6f),out var hearth) && routes.Plan(lair,hearth.position,legs);
            Debug.Log($"Hunt bake {timer.ElapsedMilliseconds} ms, {route.Count} connected patrol marks, door paths {inside}/{total}, "+
                $"direct from lair {direct}/{total}, routed {routed}/{total}, cabin {(homeOpen ? "reachable" : "closed")}");
            if(route.Count<2 || !route.Exists(t=>Vector3.Distance(t.position,lair)>40))
            {
                Debug.LogWarning("Hunt disabled: no connected route.");
                yield break;
            }
            yield return null;
            minds=new[]{routes,new HuntRoutes(grid)};
            marks=route.ToArray();
        }

        internal void Release()
        {
            if(marks==null) return;
            var prefab=Beast;
            // Two animals, two navigators. The second one stays away until the campaign calls him.
            for(int i=0;i<2;i++)
            {
                var beast=Instantiate(prefab,lair,Quaternion.identity);
                beast.name=i==0 ? "Werewolf" : "Werewolf (pack)";
                var wolf=beast.GetComponent<WerewolfAI>();
                wolf.ConfigurePatrol(lair,marks,minds[i]);
                if(NetworkServer.active) NetworkServer.Spawn(beast);
                wolf.Join(this,1);
                wolf.OnWerewolfKilled+=state.WolfDied;
                wolves.Add(wolf);
            }
        }

        internal void Players(int count)
        {
            foreach(var wolf in wolves) if(wolf) wolf.UpdateHealthForPlayerCount(count);
        }

        internal void Night(int day,bool final=false,bool fed=false)
        {
            stays.Clear();
            foreach(var p in PlayerHealth.AllPlayers) if(p) stays[p]=(p.transform.position,Time.time,0);
            var rule=final ? NightRule.Loner : CampaignRules.Rule(day);
            int count=final ? 1 : CampaignRules.Wolves(day,state.Signed);
            // With a full stomach he does not go far.
            if(fed && rule==NightRule.Siege) count=1; // One eats, the other one comes.
            var senses=CampaignRules.Wolf(rule,state.World);
            // The first night is short: it has to arrive. Between two visits it goes back to what lies in its bed.
            senses.roam=fed && rule!=NightRule.Siege ? 70 : 0;
            if(final) { senses.sight=1.3f; senses.hearing=1.3f; senses.speed*=1.04f; }
            for(int i=0;i<wolves.Count;i++)
            {
                if(!wolves[i]) continue;
                if(i<count) wolves[i].BeginHunt(senses,rule,final);
                else wolves[i].Withdraw();
            }
        }

        internal void Day(int day)
        {
            if(den==Vector3.zero) den=lair;
            int site=state.SiteOfBed(day);
            if(wolves.Count>0 && wolves[0])
            {
                bool there=wolves[0].Bed(site>0 ? state.Grid.locations[site].transform.position : den);
                if(!there && site>0) state.StaysInDen();
                lair=there && WerewolfAI.BedPlace!=Vector3.zero ? WerewolfAI.BedPlace : den;
            }
            for(int i=0;i<wolves.Count;i++)
                if(wolves[i]) wolves[i].BeginRest(i==0 && CampaignRules.SleepsInLair(day));
            // Only now the last one has got home with what it held.
            state.SiegeAtDawn();
        }
        Vector3 den;

        internal void Calm()
        {
            foreach(var wolf in wolves) if(wolf) wolf.Withdraw();
        }

        // --- fence ------------------------------------------------------------------

        // Current in the wire closes every gate that still hangs in its posts. It throws nobody out: only the surge does.
        internal void Fence()
        {
            powered=state.Powered;
            for(int i=0;i<gates.Count;i++) gates[i].enabled=powered && !state.On(CampaignState.GateId(i));
            state.PathsChanged();
        }

        float Flat(Vector3 p)
        {
            p-=home;
            p.y=0;
            return p.magnitude;
        }

        // The yard, as long as he is not through: behind the wire during an act, and between the acts always. In the last hunt only the wire counts.
        internal bool Learning => !state.ComesAgain;
        internal bool Barred(Vector3 p) => Flat(p)<ring+2 && (state.Clock.IsPermanentNight ? powered && !state.AnyTorn : !state.Breached);

        internal bool Housed(Vector3 p) => state.Indoors(p);
        internal bool AtHome(Vector3 p) => Flat(p)<ring+8;
        internal bool KeepsOut(WerewolfAI wolf,Vector3 p) => Flat(p)<ring && !state.LetsIn(wolf);
        internal bool Spares(PlayerHealth who) => state.Spares(who);
        internal bool Unheard(string tag,float radius) => state.Unheard(tag,radius);

        // A room with its door shut. The way in leads through the door.
        internal bool Shut(Vector3 p) => state.ShutDoorNear(p,14);

        // Not in a gap that has no wire any more.
        internal bool OnWire(Vector3 p)
        {
            if(!powered || Mathf.Abs(Flat(p)-ring)>=2.1f) return false;
            var all=state.Scenery.Gates;
            for(int i=0;i<all.Count;i++)
                if(state.On(CampaignState.GateId(i)) && Vector3.ProjectOnPlane(p-all[i].position,Vector3.up).magnitude<all[i].width*.5f+1.5f) return false;
            return true;
        }

        internal void Spark(Vector3 at)
        {
            bool leaps=false;
            foreach(var wolf in wolves) leaps|=wolf && wolf.CurrentState==WerewolfState.Leaping;
            state.Zapped(at,leaps ? CampaignRules.TouchFuel : CampaignRules.BrushFuel);
            NoiseSystem.EmitNoise(at,18,"ElectricFenceRepel");
        }

        // A place outside the wire, on the side he came from.
        internal Vector3 Perimeter(Vector3 from)
        {
            var side=from-home;
            side.y=0;
            float angle=Mathf.Atan2(side.x,side.z)*Mathf.Rad2Deg+Random.Range(-45f,45f);
            for(int i=0;i<10;i++)
            {
                var p=home+Quaternion.Euler(0,angle+i*(i%2==0 ? 36 : -36),0)*Vector3.forward*(ring+2.5f+Random.Range(0,2.5f));
                if(NavMesh.SamplePosition(p,out var hit,4,NavMesh.AllAreas) && Flat(hit.position)>ring+.8f) return hit.position;
            }
            return lair;
        }

        // --- where to next ------------------------------------------------------------

        // On foot from the lair he needs up to two minutes, longer than the first nights. He sets out from a place
        // nearer to the people, never where somebody could see him appear.
        internal Vector3 SetOut(NightRule rule,Transform[] marks,WerewolfAI who)
        {
            var best=lair;
            bool Free(Vector3 p) => !Out.Any(w=>w!=who && Vector3.Distance(w.transform.position,p)<60);
            // Somebody is still out there: then he may well stand on the way home.
            float outside=float.PositiveInfinity;
            foreach(var player in PlayerHealth.AllPlayers)
                if(player && !player.IsDead && Flat(player.transform.position)>60) outside=Mathf.Min(outside,Flat(player.transform.position));
            if(outside<float.PositiveInfinity)
            {
                var between=marks.Where(m=>Flat(m.position)<outside && Nearest(m.position)>=110 && Free(m.position)).ToArray();
                if(between.Length>0) return between[Random.Range(0,between.Length)].position;
            }
            // Everybody is at home: any mark at a fair distance, so that nobody learns where he comes from.
            var around=marks.Where(m=>Nearest(m.position) is >=110 and <=300 && Free(m.position)).ToArray();
            if(around.Length>0) return around[Random.Range(0,around.Length)].position;
            float least=Nearest(lair);
            foreach(var mark in marks)
            {
                float near=Nearest(mark.position);
                if(near<110 || near>=least || !Free(mark.position)) continue;
                least=near;
                best=mark.position;
            }
            return best;
        }

        static float Nearest(Vector3 p)
        {
            float near=float.PositiveInfinity;
            foreach(var player in PlayerHealth.AllPlayers)
                if(player && !player.IsDead) near=Mathf.Min(near,Vector3.Distance(player.transform.position,p));
            return near;
        }

        internal Vector3 NextTarget(Vector3 from,NightRule rule,float roam,bool final,Transform[] marks,ref int last)
        {
            // Gone for tonight: out there, and never across the clearing.
            if(!final && state.Ebbs) return Afar(from,out var out_) ? out_ : from;
            // It has eaten: between two visits it goes back to what lies in its bed.
            if(roam>0)
            {
                for(int i=0;i<8;i++)
                {
                    var p=lair+Quaternion.Euler(0,Random.value*360,0)*Vector3.forward*Random.Range(20f,roam);
                    if(Settle(p,out var hit)) return hit;
                }
                return lair;
            }
            // Everybody is at home: round the cabin, out of the light, until the next act.
            if(!final && Farthest()<ring+4)
                for(int i=0;i<8;i++)
                {
                    var p=home+Quaternion.Euler(0,Random.value*360,0)*Vector3.forward*Random.Range(38f,65f);
                    if(Settle(p,out var hit)) return hit;
                }
            var victim=Victim(rule==NightRule.Loner);
            if(victim && (final || Random.value<.8f))
            {
                float near=final || rule==NightRule.Loner ? 18 : 30,far=final || rule==NightRule.Loner ? 45 : 80;
                for(int i=0;i<8;i++)
                {
                    var p=victim.transform.position+Quaternion.Euler(0,Random.value*360,0)*Vector3.forward*Random.Range(near,far);
                    if(Barred(p)) continue;
                    if(Settle(p,out var hit)) return hit;
                }
            }
            if(marks.Length==0) return lair;
            int next=Random.Range(0,marks.Length);
            if(next==last) next=(next+1)%marks.Length;
            last=next;
            return marks[next].position;
        }

        // On the same side of the cabin, so that the way there does not lead past the fence either.
        const float Keeps=60;
        bool Afar(Vector3 from,out Vector3 at)
        {
            var way=Vector3.ProjectOnPlane(from-home,Vector3.up);
            if(way.sqrMagnitude<1) way=Vector3.forward;
            for(int i=0;i<24;i++)
            {
                float turn=i<12 ? 35 : 75;
                var p=home+Quaternion.Euler(0,Random.Range(-turn,turn),0)*way.normalized*Random.Range(ring+100,ring+150);
                if(Settle(p,out at)) return true;
            }
            at=from;
            return false;
        }

        // Every second: whoever is still near goes, or is simply farther away where nobody sees it. True: all of them keep their distance.
        float leaves,lingering;
        bool away;
        internal bool Leave()
        {
            if(Time.time<leaves) return away;
            leaves=Time.time+1;
            away=true;
            foreach(var wolf in Out)
            {
                var p=wolf.transform.position;
                if(wolf.Beaten || Flat(p)>=ring+Keeps+8) continue;
                away&=Flat(p)>=ring+Keeps+2;
                lingering++;
                if(!wolf.Idles) { if(wolf.Directed) wolf.Release(); continue; }
                if(!(wolf.Seeks(out var goal) && Flat(goal)>ring+90) && !Afar(p,out goal)) continue;
                if(Nearest(p)>=55 || lingering>45 && Nearest(p)>=30) { wolf.Appear(goal); continue; }
                if(!(wolf.Seeks(out var now) && Flat(now)>ring+90)) wolf.Told(goal);
            }
            if(away) lingering=0;
            return away;
        }

        internal bool Settles(Vector3 p,out Vector3 at) => Settle(p,out at);
        bool Settle(Vector3 p,out Vector3 at)
        {
            at=p;
            if(!state.Ground(p,out var floor) || !NavMesh.SamplePosition(floor,out var hit,4,NavMesh.AllAreas)) return false;
            at=hit.position;
            return true;
        }

        PlayerHealth Victim(bool farthest)
        {
            PlayerHealth best=null;
            float score=float.NegativeInfinity;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                float s=farthest ? Flat(p.transform.position) : Random.value;
                if(state.Carries(p,"Loot_SwampArtifact")) s+=1000; // It whispers. He comes for it.
                if(s>score) { score=s; best=p; }
            }
            return best;
        }

        // --- doors ------------------------------------------------------------------

        internal float DoorHold(WorldDevice door) => CampaignRules.DoorHold;
        internal float Wear(WorldDevice door) => state.Wear(door);
        internal Vector3 Home => home;

        // Outside the wire nobody is safe by sitting still. Who stays in one place is reported, first some way off, then closer every time.
        // Behind a shut door out there, or up on the tower, it knows the place at once.
        readonly Dictionary<PlayerHealth,(Vector3 at,float since,int told)> stays=new();
        float looked;
        internal void Sitters()
        {
            if(Time.time<looked || state.Ebbs) return;
            looked=Time.time+1;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                var here=p.transform.position;
                if(Flat(here)<ring+1) { stays.Remove(p); continue; }
                if(!stays.TryGetValue(p,out var stay) || Vector3.Distance(stay.at,here)>CampaignRules.SitsWithin) { stays[p]=(here,Time.time,0); continue; }
                if(Time.time-stay.since<CampaignRules.SitsFor+stay.told*CampaignRules.SitsAgain) continue;
                WerewolfAI best=null;
                foreach(var w in wolves)
                    if(w && w.Idles && (!best || (w.transform.position-here).sqrMagnitude<(best.transform.position-here).sqrMagnitude)) best=w;
                if(!best) continue; // Both are busy. He keeps.
                Bring(best,here,60,95);
                Tell(best,here,stay.told);
                stay.told++;
                stays[p]=stay;
            }
        }

        // Somebody is about there. The first word is 20 to 40 meters wrong.
        internal void Tell(WerewolfAI wolf,Vector3 at,int report)
        {
            var (from,to)=CampaignRules.Wrong(state.Scenery.OnTower(at) || state.ShutDoorNear(at,14) ? 9 : report);
            for(int i=0;i<10;i++)
            {
                var p=at+Quaternion.Euler(0,Random.value*360,0)*Vector3.forward*Random.Range(from,to);
                if(Barred(p) || !Settle(p,out var hit)) continue;
                wolf.Told(hit);
                return;
            }
            wolf.Told(at);
        }

        internal bool Cornered(NightRule rule,float roam,out Vector3 prey)
        {
            prey=default;
            if(state.Ebbs) return false;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead || !stays.TryGetValue(p,out var stay) || Time.time-stay.since<CampaignRules.SitsFor) continue;
                var here=p.transform.position;
                if(roam>0 && (here-lair).sqrMagnitude>roam*roam*4) continue;
                bool up=state.Scenery.OnTower(here);
                if(up && wolves.Exists(w=>w && w.Shakes)) continue; // One at the ladder is enough.
                if(!up && !state.ShutDoorNear(here,14)) continue;
                prey=up ? state.Scenery.TowerFoot : here;
                return true;
            }
            return false;
        }

        // --- the stage of an act ---------------------------------------------------------------------------

        // Wolves that can be sent. Not the one that is given.
        internal WerewolfAI Upright(WerewolfAI but)
        {
            foreach(var w in wolves) if(w && w!=but && w.IsActiveInWorld && !w.IsAsleep && !w.Beaten) return w;
            return null;
        }
        internal WerewolfAI At(int i) => i<wolves.Count && wolves[i] && wolves[i].IsActiveInWorld && !wolves[i].IsAsleep ? wolves[i] : null;

        float Farthest()
        {
            float far=0;
            foreach(var p in PlayerHealth.AllPlayers) if(p && !p.IsDead) far=Mathf.Max(far,Flat(p.transform.position));
            return far;
        }

        Vector3 Outward(int gate) => Vector3.ProjectOnPlane(state.Scenery.Gates[gate].position-home,Vector3.up).normalized;
        Vector3 OnGround(Vector3 p) => state.Ground(p,out var floor) ? floor : p;
        internal Vector3 Front(int gate,float off=6,float aside=0) => OnGround(state.Scenery.Gates[gate].position+Outward(gate)*off+Vector3.Cross(Vector3.up,Outward(gate))*aside);
        internal Vector3 WireAt(int gate) => OnGround(state.Scenery.Gates[gate].position);
        // Four places in the yard, the first one behind the gate.
        internal Vector3 Yard(int gate,int step=0) => OnGround(home+Quaternion.Euler(0,step*105,0)*Outward(gate)*(ring-3.4f));
        // Beside the engine, on the side away from the cabin.
        internal Vector3 LineAt
        {
            get
            {
                var engine=state.Scenery.Generator ? state.Scenery.Generator.position : home;
                return OnGround(engine+Vector3.ProjectOnPlane(engine-home,Vector3.up).normalized*1.7f);
            }
        }

        // An act cannot wait until it has come from the other end of the forest. Where nobody sees it, it is simply nearer.
        internal void Bring(WerewolfAI wolf,Vector3 goal,float from,float to)
        {
            if(Vector3.Distance(wolf.transform.position,goal)<to+12 || Nearest(wolf.transform.position)<55) return;
            var side=Vector3.ProjectOnPlane(wolf.transform.position-goal,Vector3.up).normalized;
            for(int i=0;i<24;i++)
            {
                var p=goal+Quaternion.Euler(0,(i+1)/2*(i%2==0 ? 15 : -15),0)*side*Random.Range(from,to);
                if(Flat(p)<ring+12 || Nearest(p)<38 || !Settle(p,out var at)) continue;
                if(!NavMesh.CalculatePath(at,OnMesh(goal),NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete) continue;
                wolf.Appear(at);
                return;
            }
        }
        static Vector3 OnMesh(Vector3 p) => NavMesh.SamplePosition(p,out var hit,6,NavMesh.AllAreas) ? hit.position : p;

        // Nobody sits a night through on the tower. He does not climb, but he takes hold of the ladder and shakes it.
        internal bool Treed(WerewolfAI wolf,out Vector3 step,out Vector3 rungs)
        {
            step=rungs=default;
            var ladder=state.Scenery.LadderFoot;
            if(!ladder || Vector3.Distance(ladder.position,wolf.transform.position)>34 || wolves.Exists(w=>w && w!=wolf && w.Shakes)) return false;
            bool up=false;
            foreach(var p in PlayerHealth.AllPlayers) up|=p && !p.IsDead && state.Scenery.OnTower(p.transform.position);
            if(!up) return false;
            rungs=ladder.position+Vector3.up*1.2f;
            var away=Vector3.ProjectOnPlane(state.Scenery.TowerFoot-ladder.position,Vector3.up).normalized;
            if(!NavMesh.SamplePosition(ladder.position+away*1.4f,out var hit,1.4f,NavMesh.AllAreas)) return false;
            step=hit.position;
            return true;
        }

        internal void Shake(Vector3 rungs)
        {
            state.Sound("door_hit",rungs,1,70);
            state.TowerShakes(rungs);
            NoiseSystem.EmitNoise(rungs,24,"DoorBreak");
        }

        // The crash throws them off, each on his own machine. The ground does the rest.
        internal void ShakeDown(Vector3 rungs) => state.Sound("door_break",rungs,1,60);

        internal WorldDevice DoorBetween(Vector3 wolf,Vector3 victim,out Vector3 step)
        {
            step=victim;
            var door=state.ShutDoorNear(victim,14);
            // The door of the cabin is part of an act. Between them it leaves it alone.
            if(door==state.HomeDoor && !state.Breached && !state.Clock.IsPermanentNight) return null;
            if(!door || Vector3.Distance(door.transform.position,wolf)>34) return null;
            // One at a door. The other one keeps circling.
            if(wolves.Exists(w=>w && w.Breaks(door))) return null;
            var middle=door.TryGetComponent<Collider>(out var c) ? c.bounds.center : door.transform.position;
            foreach(var forward in new[]{door.transform.forward,-door.transform.forward})
            {
                var p=middle+forward*1.5f;
                p.y=door.transform.position.y;
                if(!NavMesh.SamplePosition(p,out var hit,1.4f,NavMesh.AllAreas) ||
                    !NavMesh.CalculatePath(wolf,hit.position,NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete) continue;
                step=hit.position;
                return door;
            }
            return null;
        }

        internal void Bang(WorldDevice door)
        {
            state.Sound("door_hit",door.transform.position+Vector3.up,1,70);
            // Somebody holds against it, and the planks take the blow through him.
            if(state.Wear(door)<1) state.Sound("door_lean",door.transform.position+Vector3.up,.9f,25);
            state.UnderAttack(door);
            NoiseSystem.EmitNoise(door.transform.position,24,"DoorBreak");
        }

        internal void Break(WorldDevice door) => state.BreakDoor(door);

        // --- messages from the wolves -----------------------------------------------------

        // From his errands (WerewolfAI.Raid.cs). Seized: his teeth close on it; the campaign takes it out of the world, or says no because it is gone.
        // Inside this call it may tell him where to with it: wolf.CarryOff.
        internal bool Seized(WerewolfAI wolf,string word) => state.Seized(wolf,word);
        internal void Carried(WerewolfAI wolf,string word) => state.GotAway(wolf,word);
        internal void Dropped(WerewolfAI wolf,string word,Vector3 at) => state.Dropped(wolf,word,at);
        internal void Howl(Vector3 at) { if(!CampaignState.Silent) state.Sound("howl",at+Vector3.up*2,1,1400); }
        internal void Bitten(PlayerHealth victim) => state.Bitten(victim);
        internal void Beaten(WerewolfAI wolf) => state.WolfBeaten(wolf);
        internal void Woken(WerewolfAI wolf) => state.WolfWoken(wolf);
        internal void Fed(Vector3 at) => state.TakeBait(at);
        internal bool Baited(Vector3 near,out Vector3 at) => state.Baited(near,out at);
        internal Perk PerkOf(Component player) => state.PerkOf(player);

        internal const float Feast=30; // How long a relic keeps him busy.
        internal void Lure(Vector3 at,float radius,float stay=14)
        {
            if(state.Ebbs) return;
            foreach(var wolf in wolves)
                if(wolf && Vector3.Distance(wolf.transform.position,at)<radius) wolf.Lure(at,stay);
        }
        // A relic in a pocket gives off a scent. The wolf decides whether it gets wind of it and has nothing better to do.
        internal void Call(Vector3 at,float radius)
        {
            if(state.Ebbs) return;
            foreach(var wolf in wolves) if(wolf) wolf.Scent(at,radius*CampaignState.ScentReach);
        }
        internal void Stirs(WerewolfAI wolf) => state.Stirs(wolf.transform.position);
        internal void Stalks(WerewolfAI wolf) { if(!CampaignState.Silent) state.Sound("stalk",wolf.transform.position+Vector3.up*1.2f,.9f,48); }

        internal void Scare(Vector3 at,float radius)
        {
            foreach(var wolf in wolves)
                if(wolf && Vector3.Distance(wolf.transform.position,at)<radius) wolf.Startle(at);
        }

        void OnDestroy()
        {
            Forget();
            if(instance.valid) instance.Remove();
            if(mesh) Destroy(mesh);
        }
    }
}
