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
        int perimeter;
        bool powered;

        internal bool Ready => wolves.Count>0;
        internal Vector3 Lair => lair;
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

        // The whole map, on other threads, while the loading screen goes on living. Nothing of the campaign stands there yet.
        // Setup adds it, and then only the squares with something new in them are made again.
        internal static AsyncOperation Learn(WorldGrid grid,out NavMeshData paths)
        {
            var feet=Feet;
            var land=Land(grid);
            paths=new NavMeshData(feet.agentTypeID);
            return NavMeshBuilder.UpdateNavMeshDataAsync(paths,feet,PrototypeSurvival.CollectObstacles(land),land);
        }

        public void Setup(CampaignState campaign)
        {
            path=new NavMeshPath();
            state=campaign;
            var grid=campaign.Grid;
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var prefab=Beast;
            var bounds=Land(grid);
            var sources=PrototypeSurvival.CollectObstacles(bounds);
            sources.RemoveAll(s=>s.component && s.component.GetComponent<WorldDevice>() is WorldDevice d &&
                d.action==WorldDevice.Action.Door);
            home=grid.locations[0].transform.position;
            ring=campaign.Scenery.Ring;
            // Whoever comes without them learns everything here, and the picture stands still for it.
            mesh=campaign.session.TakePaths();
            if(!mesh) mesh=new NavMeshData(Feet.agentTypeID);
            if(NavMeshBuilder.UpdateNavMeshData(mesh,Feet,sources,bounds)) instance=NavMesh.AddNavMeshData(mesh);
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
            bool Reachable(Vector3 start,Vector3 end) =>
                NavMesh.CalculatePath(start,end,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
            bool Sample(Vector3 p,out NavMeshHit hit) => NavMesh.SamplePosition(p,out hit,2,NavMesh.AllAreas) &&
                Mathf.Abs(hit.position.y-p.y)<1;
            var danger=grid.locations[(int)WorldGrid.Site.DeepForest];
            if(!instance.valid || !Sample(danger.transform.TransformPoint(danger.patrol[0]),out var origin) ||
                Vector3.Distance(origin.position,home)<80)
            {
                Debug.LogWarning("Hunt disabled: no safe lair.");
                return;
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
                }
                foreach(var t in site.GetComponentsInChildren<Transform>())
                    if(t.name=="KitPortal") Doorway(t.position,t.forward);
            }
            var cabin=grid.locations[0].transform;
            bool homeOpen=Sample(cabin.TransformPoint(0,.1f,-.6f),out var hearth) && routes.Plan(lair,hearth.position,legs);
            Debug.Log($"Hunt bake {timer.ElapsedMilliseconds} ms, {route.Count} connected patrol marks, door paths {inside}/{total}, "+
                $"direct from lair {direct}/{total}, routed {routed}/{total}, cabin {(homeOpen ? "reachable" : "closed")}");
            if(route.Count<2 || !route.Exists(t=>Vector3.Distance(t.position,lair)>40))
            {
                Debug.LogWarning("Hunt disabled: no connected route.");
                return;
            }
            // Two animals, two navigators. The second one stays away until the campaign calls him.
            for(int i=0;i<2;i++)
            {
                var beast=Instantiate(prefab,lair,Quaternion.identity);
                beast.name=i==0 ? "Werewolf" : "Werewolf (pack)";
                var wolf=beast.GetComponent<WerewolfAI>();
                wolf.ConfigurePatrol(lair,route.ToArray(),i==0 ? routes : new HuntRoutes(grid));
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
            foreach(var p in PlayerHealth.AllPlayers) if(p) stays[p]=(p.transform.position,Time.time);
            var rule=final ? NightRule.Loner : CampaignRules.Rule(day);
            int count=final ? 1 : CampaignRules.Wolves(day,state.World);
            // With a full stomach he does not go far.
            if(fed)
            {
                if(rule==NightRule.Siege) count=1; // One eats, the other one comes.
                else rule=NightRule.First;
            }
            var senses=CampaignRules.Wolf(rule,state.World);
            if(fed && rule!=NightRule.Siege) senses.roam=70;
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
            for(int i=0;i<wolves.Count;i++)
                if(wolves[i]) wolves[i].BeginRest(i==0 && CampaignRules.SleepsInLair(day));
        }

        internal void Calm()
        {
            foreach(var wolf in wolves) if(wolf) wolf.Withdraw();
        }

        // --- fence ------------------------------------------------------------------

        internal void Fence(bool on)
        {
            powered=on;
            foreach(var gate in gates) gate.enabled=on;
            state.PathsChanged();
            if(!on) return;
            foreach(var wolf in Out)
            {
                var away=wolf.transform.position-home;
                away.y=0;
                if(away.magnitude<ring) wolf.RepelFromBase(Perimeter(wolf.transform.position));
            }
        }

        internal int AtFence
        {
            get
            {
                int n=0;
                if(powered)
                    foreach(var w in wolves)
                        if(w && w.IsActiveInWorld && !w.IsAsleep && Flat(w.transform.position)<ring+7) n++;
                return n;
            }
        }

        float Flat(Vector3 p)
        {
            p-=home;
            p.y=0;
            return p.magnitude;
        }

        // Behind the live wire. He neither goes there nor waits in front of it, and in the light of the yard he keeps still farther away.
        internal bool Barred(Vector3 p) => powered && Flat(p)<ring+(state.Flooded ? CampaignRules.FloodReach : 2);

        internal bool Housed(Vector3 p) => state.Indoors(p);

        // A room with its door shut. The way in leads through the door.
        internal bool Shut(Vector3 p) => state.ShutDoorNear(p,14);

        internal bool OnWire(Vector3 p) => powered && Mathf.Abs(Flat(p)-ring)<2.1f;

        internal void Spark(Vector3 at)
        {
            state.Zapped(at);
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
                var p=home+Quaternion.Euler(0,angle+i*(i%2==0 ? 36 : -36),0)*Vector3.forward*(ring+(state.Flooded ? CampaignRules.FloodReach+.5f : 2.5f)+Random.Range(0,2.5f));
                if(NavMesh.SamplePosition(p,out var hit,4,NavMesh.AllAreas) && Flat(hit.position)>ring+.8f) return hit.position;
            }
            return lair;
        }

        // --- where to next ------------------------------------------------------------

        // On foot from the lair he needs up to two minutes, longer than the first nights. He sets out from a place
        // nearer to the people, never where somebody could see him appear. The first night belongs to the lair.
        internal Vector3 SetOut(NightRule rule,Transform[] marks,WerewolfAI who)
        {
            var best=lair;
            if(rule==NightRule.First) return best;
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
            // With nobody at home there is nothing to besiege.
            if(rule==NightRule.Siege && Nearest(home)<60)
            {
                // Straight to a gate, one after the other. Without current they walk in.
                var gate=state.Scenery.Gates[perimeter++%state.Scenery.Gates.Count];
                var outward=Vector3.ProjectOnPlane(gate.position-home,Vector3.up).normalized;
                var target=powered ? gate.position+outward*1.2f : home+outward*Random.Range(4f,9f);
                if(NavMesh.SamplePosition(target,out var step,4,NavMesh.AllAreas)) return step.position;
            }
            if(roam>0)
            {
                for(int i=0;i<8;i++)
                {
                    var p=lair+Quaternion.Euler(0,Random.value*360,0)*Vector3.forward*Random.Range(20f,roam);
                    if(Settle(p,out var hit)) return hit;
                }
                return lair;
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

        internal float DoorHold(WorldDevice door) => state.Hold(door);
        internal Vector3 Home => home;

        // Whoever stays in one place behind a shut door is found in the end: in the siege at once, on other nights after 70 seconds.
        readonly Dictionary<PlayerHealth,(Vector3 at,float since)> stays=new();
        internal bool Cornered(NightRule rule,float roam,out Vector3 prey)
        {
            prey=default;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                var here=p.transform.position;
                // On a night near the den he does not smell what is far from it.
                if(roam>0 && (here-lair).sqrMagnitude>roam*roam*4) continue;
                if(!stays.TryGetValue(p,out var stay) || Vector3.Distance(stay.at,here)>18) stays[p]=stay=(here,Time.time);
                bool up=state.Scenery.OnTower(here);
                if(up && wolves.Exists(w=>w && w.Shakes)) continue; // One at the ladder is enough.
                if((rule!=NightRule.Siege && Time.time-stay.since<70) || (powered && Flat(here)<ring) || (!up && !state.ShutDoorNear(here,14))) continue;
                prey=up ? state.Scenery.TowerFoot : here;
                return true;
            }
            return false;
        }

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
            state.UnderAttack(door);
            NoiseSystem.EmitNoise(door.transform.position,24,"DoorBreak");
        }

        internal bool Break(WorldDevice door)
        {
            if(state.Propped(door)) { state.Bend(door); return false; }
            state.BreakDoor(door);
            return true;
        }

        // --- messages from the wolves -----------------------------------------------------

        internal void Howl(Vector3 at) => state.Sound("howl",at+Vector3.up*2,1,1400);
        internal void Bitten(PlayerHealth victim) => state.Bitten(victim);
        internal void Beaten(WerewolfAI wolf) => state.WolfBeaten(wolf);
        internal void Woken(WerewolfAI wolf) => state.WolfWoken(wolf);
        internal void Fed(Vector3 at) => state.TakeBait(at);
        internal bool Baited(Vector3 near,out Vector3 at) => state.Baited(near,out at);
        internal Perk PerkOf(Component player) => state.PerkOf(player);

        internal const float Feast=30; // How long a relic keeps him busy.
        internal void Lure(Vector3 at,float radius,float stay=14)
        {
            foreach(var wolf in wolves)
                if(wolf && Vector3.Distance(wolf.transform.position,at)<radius) wolf.Lure(at,stay);
        }
        // A relic in a pocket gives off a scent. The wolf decides whether it gets wind of it and has nothing better to do.
        internal void Call(Vector3 at,float radius)
        {
            foreach(var wolf in wolves) if(wolf) wolf.Scent(at,radius);
        }
        internal void Stirs(WerewolfAI wolf) => state.Stirs(wolf.transform.position);
        internal void Stalks(WerewolfAI wolf) => state.Sound("stalk",wolf.transform.position+Vector3.up*1.2f,.9f,48);

        internal void Scare(Vector3 at,float radius)
        {
            foreach(var wolf in wolves)
                if(wolf && Vector3.Distance(wolf.transform.position,at)<radius) wolf.Startle(at);
        }

        void OnDestroy()
        {
            if(instance.valid) instance.Remove();
            if(mesh) Destroy(mesh);
        }
    }
}
