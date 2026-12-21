using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // Only the campaign authority builds navigation or chooses the lair.
    public sealed class CampaignHunt : MonoBehaviour
    {
        NavMeshData mesh;
        NavMeshDataInstance instance;

        public void Setup(WorldGrid grid)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var prefab=CoopCatalogue.Load().identities.First(e=>e.prefab.GetComponent<WerewolfAI>()).prefab;
            var bounds=new Bounds(Vector3.up*48,new Vector3(grid.size,112,grid.size));
            var sources=PrototypeSurvival.CollectObstacles(bounds);
            sources.RemoveAll(s=>s.component && s.component.GetComponent<WorldDevice>() is WorldDevice d &&
                d.action==WorldDevice.Action.Door);
            var home=grid.locations[0];
            sources.Add(new NavMeshBuildSource { shape=NavMeshBuildSourceShape.Box, area=1,
                transform=Matrix4x4.TRS(home.transform.position,home.transform.rotation,Vector3.one),
                size=new Vector3(25,18,25) });
            var settings=NavMesh.GetSettingsByID(prefab.GetComponent<NavMeshAgent>().agentTypeID);
            settings.overrideVoxelSize=true;
            settings.voxelSize=.16f;
            mesh=NavMeshBuilder.BuildNavMeshData(settings,sources,bounds,Vector3.zero,Quaternion.identity);
            if(mesh) instance=NavMesh.AddNavMeshData(mesh);
            var path=new NavMeshPath();
            var route=new List<Transform>();
            bool Reachable(Vector3 start,Vector3 end) =>
                NavMesh.CalculatePath(start,end,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
            bool Sample(Vector3 p,out NavMeshHit hit) => NavMesh.SamplePosition(p,out hit,2,NavMesh.AllAreas) &&
                Mathf.Abs(hit.position.y-p.y)<1;
            var danger=grid.locations[(int)WorldGrid.Site.DeepForest];
            if(!instance.valid || !Sample(danger.transform.TransformPoint(danger.patrol[0]),out var origin) ||
                Vector3.Distance(origin.position,home.transform.position)<80)
            {
                Debug.LogWarning("Hunt disabled: no safe lair.");
                return;
            }
            var routes=new HuntRoutes(grid);
            var legs=new List<Vector3>();
            int inside=0,total=0,direct=0,routed=0;
            foreach(var site in grid.locations.Skip(1))
            {
                foreach(var local in site.patrol)
                {
                    if(!Sample(site.transform.TransformPoint(local),out var hit) ||
                        !routes.Plan(origin.position,hit.position,legs) || Vector3.Distance(hit.position,home.transform.position)<40) continue;
                    var mark=new GameObject(site.Id+" patrol").transform;
                    mark.SetParent(transform,false);
                    mark.position=hit.position;
                    route.Add(mark);
                }
                foreach(var t in site.GetComponentsInChildren<Transform>())
                {
                    if(t.name!="KitPortal") continue;
                    total++;
                    if(!Sample(t.position+t.forward*1.7f,out var entry) ||
                        !Sample(t.position-t.forward*1.7f,out var yard)) continue;
                    if(Reachable(yard.position,entry.position)) inside++;
                    if(routes.Plan(origin.position,entry.position,legs))
                    {
                        routed++;
                        if(legs.Count==1) direct++;
                    }
                }
            }
            Debug.Log($"Hunt bake {timer.ElapsedMilliseconds} ms, {route.Count} connected patrol marks, door paths {inside}/{total}, direct from lair {direct}/{total}, routed {routed}/{total}");
            if(route.Count<2 || !route.Exists(t=>Vector3.Distance(t.position,origin.position)>40))
            {
                Debug.LogWarning("Hunt disabled: no connected route.");
                return;
            }
            var wolf=Instantiate(prefab,origin.position,Quaternion.identity);
            wolf.GetComponent<WerewolfAI>().ConfigurePatrol(origin.position,route.ToArray(),routes);
            if(NetworkServer.active) NetworkServer.Spawn(wolf);
        }

        void OnDestroy()
        {
            if(instance.valid) instance.Remove();
            if(mesh) Destroy(mesh);
        }
    }
}
