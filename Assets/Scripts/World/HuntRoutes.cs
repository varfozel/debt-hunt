using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // One authority-side navigator per hunt. Road samples are hints, never teleport targets.
    public sealed class HuntRoutes
    {
        const float Span=110;
        readonly List<Vector3> nodes=new();
        readonly NavMeshPath path=new();
        readonly float[] cost;
        readonly int[] previous;
        readonly bool[] visited;
        readonly List<Vector3> legs=new();
        readonly CampaignState campaign;
        int leg, lastDoorFrame=int.MinValue;
        Vector3 goal;
        float refresh;
        bool blocked;

        public HuntRoutes(WorldGrid grid)
        {
            campaign=grid.GetComponent<WorldExplorer>().State;
            foreach(var road in grid.routes)
            {
                // Keep both pad edges, including the far bank of the protected base.
                Vector3? last=null;
                for(int i=0;i<road.points.Length;i++)
                {
                    var p=road.points[i];
                    if(last.HasValue && i!=road.points.Length-1 && (last.Value-p).sqrMagnitude<48*48) continue;
                    if(!NavMesh.SamplePosition(p,out var hit,4,NavMesh.AllAreas)) continue;
                    last=hit.position;
                    nodes.Add(hit.position);
                }
            }
            // Scratch endpoints. Only used by the single wolf on the main thread.
            nodes.Add(default);
            nodes.Add(default);
            cost=new float[nodes.Count];
            previous=new int[nodes.Count];
            visited=new bool[nodes.Count];
        }

        bool Complete(Vector3 from,Vector3 to) =>
            NavMesh.CalculatePath(from,to,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;

        // A* over short, walkable connections. Test edges against the current carved mesh,
        // including the first and last legs, rather than trusting a straight line across a POI.
        internal bool Plan(Vector3 start,Vector3 end,List<Vector3> result)
        {
            result.Clear();
            if(Complete(start,end)) { result.Add(end); return true; }
            if((start-end).sqrMagnitude<Span*Span) return false;
            int target=nodes.Count-2, source=target+1;
            nodes[source]=start;
            nodes[target]=end;
            System.Array.Fill(cost,float.PositiveInfinity);
            System.Array.Clear(visited,0,visited.Length);
            cost[source]=0;
            while(true)
            {
                int current=-1;
                float best=float.PositiveInfinity;
                for(int i=0;i<nodes.Count;i++)
                {
                    if(visited[i] || cost[i]>=best) continue;
                    float score=cost[i]+Vector3.Distance(nodes[i],end);
                    if(score<best) { current=i; best=score; }
                }
                if(current<0) return false;
                if(current==target)
                {
                    for(int i=target;i!=source;i=previous[i]) result.Add(nodes[i]);
                    result.Reverse();
                    return true;
                }
                visited[current]=true;
                for(int i=0;i<=target;i++)
                {
                    if(visited[i]) continue;
                    float d=Vector3.Distance(nodes[current],nodes[i]);
                    if(d>Span || cost[current]+d>=cost[i] || !Complete(nodes[current],nodes[i])) continue;
                    previous[i]=current;
                    cost[i]=cost[current]+d;
                }
            }
        }

        public bool DoorChanged => lastDoorFrame!=campaign.DoorChangedFrame;
        public bool FinalLeg => !DoorChanged && leg+1>=legs.Count;
        public bool Blocked => blocked;

        public void Move(NavMeshAgent agent,Vector3 destination,bool tracking=false)
        {
            if(tracking && !DoorChanged &&
                (Time.time<refresh || (!blocked && (goal-destination).sqrMagnitude<.25f))) return;
            goal=destination;
            // Obstacle carving takes effect on a subsequent navigation update.
            if(Time.frameCount<=campaign.DoorChangedFrame+1)
            {
                agent.ResetPath();
                return;
            }
            lastDoorFrame=campaign.DoorChangedFrame;
            refresh=Time.time+.2f;
            legs.Clear();
            leg=0;
            blocked=true;
            if(NavMesh.SamplePosition(goal,out var hit,2,agent.areaMask) &&
                Plan(agent.nextPosition,hit.position,legs) && Follow(agent))
            {
                blocked=false;
                return;
            }
            // A sealed room or protected base has no route. Approach the last reachable
            // point and look around there instead of steering through the wall.
            legs.Clear();
            refresh=Time.time+.75f;
            agent.ResetPath();
            if(NavMesh.SamplePosition(goal,out hit,15,agent.areaMask) &&
                agent.CalculatePath(hit.position,path) && path.status!=NavMeshPathStatus.PathInvalid)
                agent.SetPath(path);
        }

        bool Follow(NavMeshAgent agent) =>
            agent.CalculatePath(legs[leg],path) && path.status==NavMeshPathStatus.PathComplete && agent.SetPath(path);

        public void Advance(NavMeshAgent agent)
        {
            if(DoorChanged || (!blocked && (agent.isPathStale ||
                (agent.hasPath && agent.pathStatus!=NavMeshPathStatus.PathComplete))))
            {
                Move(agent,goal);
                return;
            }
            if(FinalLeg || (agent.hasPath && agent.remainingDistance>1.25f)) return;
            if((agent.nextPosition-legs[leg]).sqrMagnitude>4)
            {
                Move(agent,goal);
                return;
            }
            leg++;
            if(!Follow(agent)) Move(agent,goal);
        }

        public void Retry(NavMeshAgent agent) => Move(agent,goal);
    }
}
