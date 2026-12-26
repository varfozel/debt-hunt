using System;
using System.Collections.Generic;
using UnityEngine;
using Random=UnityEngine.Random;

namespace DebtHunt.World
{
    // What an act leaves behind: gates off their posts, a dead line, lamps that dip.
    public sealed partial class CampaignScenery
    {
        sealed class Leaves { internal readonly List<Transform> bodies=new(); internal readonly List<Pose> stood=new(); }
        readonly List<Leaves> gateSets=new();
        readonly List<Transform> torn=new();     // a handle over every gap, and the snapped post as soon as there is a model of it
        Transform lineBitten,fenceRoot;

        internal GameObject TornGate(int gate) => torn[gate].gameObject;
        internal bool IsFence(Transform t) => fenceRoot && t.IsChildOf(fenceRoot);

        // Behind the fence and the generator, before the devices are bound.
        void Siege()
        {
            fenceRoot=root.Find("Fence");
            // Every gate has the two leaves beside it.
            foreach(var gate in Gates)
            {
                var set=new Leaves();
                foreach(var leaf in gateLeaves)
                    if(Vector3.ProjectOnPlane(leaf.hinge-gate.position,Vector3.up).magnitude<gate.width*.5f+.6f)
                    {
                        set.bodies.Add(leaf.body);
                        set.stood.Add(new Pose(leaf.body.position,leaf.body.rotation));
                    }
                gateSets.Add(set);
                var handle=new GameObject("Torn gate").transform;
                handle.SetParent(root,false);
                handle.SetPositionAndRotation(gate.position,gate.rotation);
                var box=handle.gameObject.AddComponent<BoxCollider>();
                box.isTrigger=true;
                box.center=new Vector3(0,.7f,0);
                box.size=new Vector3(gate.width,1.4f,1.1f);
                if(CampaignKit.Has(TornModel)) CampaignKit.Place(TornModel,handle,gate.position,gate.rotation);
                handle.gameObject.SetActive(false);
                torn.Add(handle);
            }
            if(CampaignKit.Has(LineModel) && Generator)
            {
                lineBitten=CampaignKit.Place(LineModel,Generator,Generator.position,Generator.rotation);
                lineBitten.gameObject.SetActive(false);
            }
        }
        const string TornModel="DH_GATE_TORN",LineModel="DH_FUEL_LINE_BITTEN";

        bool ShowSiege(string id,bool on)
        {
            if(id==CampaignState.Line) { if(lineBitten) lineBitten.gameObject.SetActive(on); return true; }
            if(id==CampaignState.Surged)
            {
                if(on && Time.time>settled) Flash();
                return true;
            }
            if(!id.StartsWith(CampaignState.Gate,StringComparison.Ordinal) || !int.TryParse(id.Substring(CampaignState.Gate.Length),out int gate) || gate>=torn.Count) return false;
            torn[gate].gameObject.SetActive(on);
            var set=gateSets[gate];
            bool model=CampaignKit.Has(TornModel);
            for(int i=0;i<set.bodies.Count;i++)
            {
                var leaf=set.bodies[i];
                var pose=set.stood[i];
                if(model) leaf.gameObject.SetActive(!on);
                else
                {
                    // Until there is a model the leaves lie flat, thrown inward by what came through.
                    var inward=-(Gates[gate].rotation*Vector3.forward);
                    var axis=pose.rotation*Vector3.right;
                    float side=Vector3.Dot(Vector3.Cross(axis,Vector3.up),inward)>0 ? 1 : -1;
                    leaf.SetPositionAndRotation(pose.position+(on ? Vector3.up*.12f : Vector3.zero),on ? Quaternion.AngleAxis(side*80,axis)*pose.rotation : pose.rotation);
                }
                if(leaf.TryGetComponent<Collider>(out var box)) box.enabled=!on;
            }
            if(on && Time.time>settled) Sparks(Gates[gate].position+Vector3.up*1.2f,40,1.3f);
            return true;
        }

        // The whole ring at once.
        void Flash()
        {
            foreach(var at in wire) Sparks(at,8,1.4f);
            Dip(1.6f);
        }

        // --- lamps ---------------------------------------------------------------------------------------------------

        float dipped=-9,deep;
        internal void Dip(float seconds) { dipped=Time.time; deep=seconds; }
        // 1: as always. What the wire takes, the lamps lack.
        internal float Dim
        {
            get
            {
                float t=(Time.time-dipped)/Mathf.Max(.01f,deep);
                if(t is <0 or >1) return 1;
                return Mathf.Lerp(.12f,1,t*t)*(Mathf.PerlinNoise(Time.time*21,3)>.42f ? 1 : .55f);
            }
        }
    }
}
