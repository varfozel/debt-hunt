using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // One authority-side navigator per hunt. Road samples are hints, never teleport targets.
    public sealed class HuntRoutes
    {
        const float Span=110, Near=40;
        readonly List<Vector3> nodes=new();
        readonly NavMeshPath path=new();
        readonly float[] cost;
        readonly int[] previous;
        readonly bool[] visited;
        readonly List<Vector3> legs=new();
        readonly CampaignState campaign;
        int leg, lastDoorFrame=int.MinValue;
        Vector3 goal;
        float refresh,changed=-1;
        bool blocked, beside;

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

        // No road leads out of a shut room. Asked from in there the answer comes at once, because there is so little to search.
        // Unknown where no road is near.
        bool? Open(Vector3 p)
        {
            bool? open=null;
            for(int i=0;i<nodes.Count-2;i++)
            {
                if((nodes[i]-p).sqrMagnitude>=Span*Span) continue;
                if(Complete(p,nodes[i])) return true;
                open=false;
            }
            return open;
        }

        // Is the line between two points free? The wolf says so, he knows whom he is after.
        internal System.Func<Vector3,Vector3,bool> Free;
        // Asked from the man outwards: a ray that begins inside a stone sees nothing of it.
        bool Reaches(Vector3 place,Vector3 him) => Free(him+Vector3.up*1.1f,place+Vector3.up*2);

        // Somebody stands in a corner or on something where no mesh is. The nearest piece of it may lie behind a wall or inside a stone.
        // The nearest place from which the claws reach him.
        bool Within(Vector3 from,Vector3 him,int areas,out Vector3 best)
        {
            best=default;
            float least=float.PositiveInfinity;
            for(int i=0;i<24;i++)
            {
                var p=him+Quaternion.Euler(0,i*30,0)*Vector3.forward*(i<12 ? 1.3f : 2.1f);
                if(!NavMesh.SamplePosition(p,out var hit,.6f,areas) && !NavMesh.SamplePosition(p-Vector3.up*1.6f,out hit,1.1f,areas)) continue;
                float far=Vector3.ProjectOnPlane(hit.position-him,Vector3.up).magnitude,d=far+(hit.position-from).magnitude*.1f;
                if(d>=least || far>2.7f || !Reaches(hit.position,him) || !Complete(hit.position,from)) continue;
                least=d;
                best=hit.position;
            }
            return least<float.PositiveInfinity;
        }

        // A way to a place beside it, first on the side he comes from.
        bool Beside(Vector3 start,Vector3 end)
        {
            var side=Vector3.ProjectOnPlane(start-end,Vector3.up).normalized*14;
            for(int i=0;i<8;i++)
                if(campaign.Ground(end+Quaternion.Euler(0,(i+1)/2*(i%2==0 ? 45 : -45),0)*side,out var floor) &&
                    NavMesh.SamplePosition(floor,out var hit,4,NavMesh.AllAreas) && Open(hit.position)==true) return Plan(start,hit.position,legs);
            return false;
        }

        // A* over short, walkable connections. Test edges against the current carved mesh,
        // including the first and last legs, rather than trusting a straight line across a POI.
        internal bool Plan(Vector3 start,Vector3 end,List<Vector3> result)
        {
            result.Clear();
            // From far away the engine searches the whole forest before it gives up on a shut room.
            bool far=(start-end).sqrMagnitude>=Near*Near;
            var open=far ? Open(end) : null;
            if(open==false) return false;
            if(Complete(start,end)) { result.Add(end); return true; }
            if(open!=true) return false;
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
            // On the way to a shut house he looks for a new one only once he is near.
            bool holds=!blocked || beside && agent.hasPath && (agent.nextPosition-goal).sqrMagnitude>Near*Near;
            if(tracking && !DoorChanged && (Time.time<refresh || holds && (goal-destination).sqrMagnitude<.25f)) return;
            goal=destination;
            // Obstacle carving takes effect on a subsequent navigation update.
            if(Time.frameCount<=campaign.DoorChangedFrame+1)
            {
                agent.ResetPath();
                changed=Time.time;
                return;
            }
            lastDoorFrame=campaign.DoorChangedFrame;
            refresh=Time.time+.2f;
            legs.Clear();
            leg=0;
            blocked=true;
            beside=false;
            bool known=NavMesh.SamplePosition(goal,out var hit,2,agent.areaMask);
            if(tracking && Free!=null && (agent.nextPosition-goal).sqrMagnitude<Near*Near && !campaign.Indoors(goal) && !(known && ((hit.position-goal).sqrMagnitude<.8f*.8f || Reaches(hit.position,goal))) &&
                Within(agent.nextPosition,goal,agent.areaMask,out var place) && Plan(agent.nextPosition,place,legs) && Follow(agent))
            {
                blocked=false;
                return;
            }
            if(known && Plan(agent.nextPosition,hit.position,legs) && Follow(agent))
            {
                blocked=false;
                return;
            }
            // A sealed room or protected base has no route. Approach the last reachable
            // point and look around there instead of steering through the wall.
            refresh=Time.time+.75f;
            // From far away the engine's own search gives up somewhere in the forest, and there he would stand.
            if(known && (agent.nextPosition-goal).sqrMagnitude>Near*Near && Open(hit.position)==false &&
                Beside(agent.nextPosition,hit.position) && Follow(agent)) { beside=true; return; }
            legs.Clear();
            agent.ResetPath();
            if(NavMesh.SamplePosition(goal,out hit,15,agent.areaMask) &&
                agent.CalculatePath(hit.position,path) && path.status!=NavMeshPathStatus.PathInvalid)
                agent.SetPath(path);
        }

        bool Follow(NavMeshAgent agent) =>
            agent.CalculatePath(legs[leg],path) && path.status==NavMeshPathStatus.PathComplete && agent.SetPath(path);

        public void Advance(NavMeshAgent agent)
        {
            // The ground around a gate or a door is cut anew over several frames. What was found meanwhile may lead all around the fence.
            if(changed>=0 && Time.time>changed+.5f)
            {
                changed=-1;
                Move(agent,goal);
                return;
            }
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
