using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // The wolf stands on the ground, in every scenario and every film. Measured at his bones: his root was right while he hung five metres over the fence.
    internal sealed partial class CampaignAutotest
    {
        const float OffGround=.4f, OffUnseen=.8f, OffLong=1; // unseen the body may keep a low step of a slope, .41 m was measured
        sealed class Sole { public readonly List<Transform> bones=new(); public Transform body; public Animator[] moves; public float over,under; public bool told; }
        readonly Dictionary<WerewolfAI,Sole> treads=new();
        readonly Plane[] view=new Plane[6];
        float treadTime,treadSeen,treadOver,treadUnder;                  // s, s before the camera, m, m
        int treadFaults;
        bool treading => scenario!="perf";

        // The bones are those of the last picture: nothing has moved them since.
        void Feet_()
        {
            if(!treading || !session || !session.State || !Me) return;
            var eye=Camera.main;
            if(eye) GeometryUtility.CalculateFrustumPlanes(eye,view);
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf) continue;
                if(!treads.TryGetValue(wolf,out var t)) treads[wolf]=t=Soles(wolf);
                if(t.bones.Count==0 || !wolf.IsActiveInWorld) { t.over=t.under=0; continue; }
                bool seen=eye && GeometryUtility.TestPlanesAABB(view,new Bounds(wolf.transform.position+Vector3.up*1.2f,new Vector3(2,2.6f,2)));
                // Without a picture nobody is ever seen and no bone moves. So the Animator gets what the real picture gives it: it works while the camera has him.
                if(Blind && shod!=wolf)
                    foreach(var a in t.moves) if(a) a.cullingMode=seen ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
                float over=float.PositiveInfinity,under=float.PositiveInfinity;
                foreach(var b in t.bones)
                {
                    Lies(b.position,out float floor,out float earth);
                    if(!float.IsNaN(floor)) over=Mathf.Min(over,b.position.y-floor);
                    if(!float.IsNaN(earth)) under=Mathf.Min(under,earth-b.position.y);
                }
                if(float.IsInfinity(over)) over=0;
                if(float.IsInfinity(under)) under=0;
                if(!seen) { over=t.body.position.y-wolf.transform.position.y; under=-over; } // Unseen he is frozen in the middle of a stride. The body has to be where he is.
                float dt=Time.deltaTime;
                treadTime+=dt;
                if(seen) treadSeen+=dt;
                float off=seen ? OffGround : OffUnseen;
                bool leaps=wolf.CurrentState==WerewolfState.Leaping;
                t.over=over>off && !leaps ? t.over+dt : 0;
                t.under=under>off && !leaps ? t.under+dt : 0;
                if(t.over>OffLong) treadOver=Mathf.Max(treadOver,over);
                if(t.under>OffLong) treadUnder=Mathf.Max(treadUnder,under);
                bool bad=t.over>OffLong || t.under>OffLong;
                if(bad && !t.told && treadFaults++<8)
                {
                    var agent=wolf.GetComponent<NavMeshAgent>();
                    Vector3 at=wolf.transform.position;
                    Lies(at,out float below,out _);
                    float mesh=NavMesh.SamplePosition(at,out var hit,9,NavMesh.AllAreas) ? hit.position.y-at.y : float.NaN;
                    Write(FormattableString.Invariant($"FEET  {(t.over>OffLong ? "over" : "under")} the ground: paws {(t.over>OffLong ? over : -under):0.00} m, root {at.y-below:0.00} m over it, body {t.body.position.y-at.y:0.00} m from the root, mesh {mesh:0.00} m, baseOffset {(agent ? agent.baseOffset : 0):0.00}, on mesh {agent && agent.isOnNavMesh}, {wolf.CurrentState}, seen {seen}, {Flat(Feet,at):0} m away, frame {dt*1000:0} ms, at {at:0.0}"));
                }
                t.told=bad;
            }
        }

        static Sole Soles(WerewolfAI wolf)
        {
            var t=new Sole {moves=wolf.GetComponentsInChildren<Animator>(true)};
            foreach(var b in wolf.GetComponentsInChildren<Transform>(true))
                if(b.name is "Toe_2_R" or "Toe_2_L" or "Paw_R" or "Paw_L" or "Hand_R" or "Hand_L" or "Middle_03_R" or "Middle_03_L") t.bones.Add(b);
            t.body=t.moves.Length>0 ? t.moves[0].transform : wolf.transform;
            return t;
        }

        // floor: the highest thing under this place that carries. earth: the forest floor alone, a table over his paw is no fault.
        void Lies(Vector3 p,out float floor,out float earth)
        {
            floor=Under(p);
            earth=float.NaN;
            int n=Physics.RaycastNonAlloc(new Vector3(p.x,p.y+30,p.z),Vector3.down,floors,60,1<<TerrainLayer,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++) if(floors[i].collider is TerrainCollider) earth=floors[i].point.y;
            if(float.IsNaN(floor)) floor=earth;
        }

        int terrainLayer=-1;
        int TerrainLayer
        {
            get
            {
                if(terrainLayer<0) terrainLayer=Terrain.activeTerrain ? Terrain.activeTerrain.gameObject.layer : 0;
                return terrainLayer;
            }
        }

        void FeetDone()
        {
            if(treadTime<=0) return;
            Measure("the wolf watched for his feet",treadTime,"s");
            Measure("of it before the camera",treadSeen,"s");
            Check("his feet are on the ground",treadFaults==0,FormattableString.Invariant($"{treadFaults} times longer than {OffLong} s, at worst {treadOver:0.00} m over and {treadUnder:0.00} m under it"),false);
        }
    }
}
