using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random=UnityEngine.Random;

namespace DebtHunt.World
{
    // What an act leaves behind: gates off their posts, a dead line, lamps that dip.
    public sealed partial class CampaignScenery
    {
        sealed class Leaves { internal readonly List<Transform> bodies=new(); internal readonly List<Vector3> hinges=new(),open=new(),across=new(); internal readonly List<bool> turned=new(); internal float shut,waits; internal bool torn; }
        readonly List<Leaves> gateSets=new();
        readonly List<Transform> torn=new();     // a handle over every gap, and the snapped post as soon as there is a model of it
        Transform lineBitten,lineWhole,claws,fenceRoot;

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
                        set.hinges.Add(leaf.hinge);
                        var tip=Floor(leaf.hinge+Vector3.ProjectOnPlane(gate.position-leaf.hinge,Vector3.up).normalized*(gate.width*.5f-.06f)+Vector3.up*2);
                        set.open.Add((leaf.body.position-leaf.hinge)*2);
                        set.across.Add(tip-leaf.hinge);
                        set.turned.Add(Vector3.Dot(leaf.body.right,leaf.body.position-leaf.hinge)<0);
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
            if(CampaignKit.Has(WholeLine) && Generator) lineWhole=CampaignKit.Place(WholeLine,Generator,Generator.position,Generator.rotation);
            var leafOfHome=state.Home.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="CabinDoor");
            if(leafOfHome && CampaignKit.Has(Claws))
            {
                var wood=LocalBounds(leafOfHome);
                claws=CampaignKit.Place(Claws,leafOfHome,leafOfHome.position,leafOfHome.rotation);
                claws.gameObject.SetActive(false);
                claws.localPosition=new Vector3(wood.center.x,claws.localPosition.y,wood.min.z-.005f);
            }
            if(CampaignKit.Has(LineModel) && Generator)
            {
                lineBitten=CampaignKit.Place(LineModel,Generator,Generator.position,Generator.rotation);
                lineBitten.gameObject.SetActive(false);
                if(lineBitten.Find("Drip") is {} end) Drips(end);
            }
        }
        // What is left in the line runs out, drop by drop. It lives and stops with the model of the bitten line.
        static void Drips(Transform end)
        {
            var drops=end.gameObject.AddComponent<ParticleSystem>();
            drops.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=drops.main;
            main.playOnAwake=main.loop=true;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            main.startSpeed=0;
            main.startSize=new ParticleSystem.MinMaxCurve(.007f,.013f);
            main.gravityModifier=1;
            main.maxParticles=8;
            float high=Mathf.Max(.05f,end.position.y-end.parent.position.y);
            main.startLifetime=Mathf.Sqrt(2*high/9.81f);
            var shape=drops.shape;
            shape.enabled=false;
            var emission=drops.emission;
            emission.rateOverTime=1.7f;
            var r=end.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial=CampaignKit.Tint(CampaignKit.Active.glow,new Color(.05f,.038f,.02f,1));
            r.renderMode=ParticleSystemRenderMode.Stretch;
            r.velocityScale=.02f;
            r.lengthScale=1.2f;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        const string TornModel="DH_GATE_TORN",LineModel="DH_FUEL_LINE_BITTEN",WholeLine="DH_FUEL_LINE",Claws="DH_CLAW_MARKS";

        bool ShowSiege(string id,bool on)
        {
            if(id==CampaignState.Line) 
            {
                if(lineBitten) lineBitten.gameObject.SetActive(on);
                if(lineWhole) lineWhole.gameObject.SetActive(!on || !lineBitten);
                return true;
            }
            // Whoever comes to look sees that it has been at the door. A new hanging of the leaf turns the good side out.
            if(claws && id is CampaignState.Act or CampaignState.Act2 && state.DoorUnderAttack) { claws.gameObject.SetActive(true); return true; }
            if(claws && !on && id==state.HomeDoor?.id+"/broken") claws.gameObject.SetActive(false);
            if(id==CampaignState.Surged)
            {
                if(on && Time.time>settled) Flash();
                return true;
            }
            if(!id.StartsWith(CampaignState.Gate,StringComparison.Ordinal) || !int.TryParse(id.Substring(CampaignState.Gate.Length),out int gate) || gate>=torn.Count) return false;
            torn[gate].gameObject.SetActive(on);
            var set=gateSets[gate];
            if(on) set.shut=1;
            set.torn=on;
            Hang(gate,set);
            if(on && Time.time>settled) Sparks(Gates[gate].position+Vector3.up*1.2f,40,1.3f);
            return true;
        }

        // By day, without current and when somebody comes near, the leaves stand open. In the living wire they are shut, and torn ones lie in the yard.
        void Swing(float dt)
        {
            bool shuts=state.Clock.IsNight && state.Powered;
            for(int g=0;g<gateSets.Count;g++)
            {
                var set=gateSets[g];
                if(set.torn) continue;
                float goal=shuts ? 1 : 0;
                for(int i=0;i<PlayerHealth.AllPlayers.Count && goal>0;i++)
                {
                    var p=PlayerHealth.AllPlayers[i];
                    if(p && Vector3.ProjectOnPlane(p.transform.position-Gates[g].position,Vector3.up).sqrMagnitude<3.6f*3.6f) goal=0;
                }
                if(goal>0 && Cart && Vector3.ProjectOnPlane(Cart.position-Gates[g].position,Vector3.up).sqrMagnitude<3.6f*3.6f) goal=0;
                // Whoever has just gone through does not get it into his back.
                if(goal==0 && shuts) set.waits=2;
                else if((set.waits-=dt)>0) continue;
                if(goal==set.shut) continue;
                if(set.shut is 0 or 1) CampaignSound.At("door",Gates[g].position+Vector3.up,.35f,22);
                set.shut=Mathf.MoveTowards(set.shut,goal,dt*(goal>0 ? .7f : 2.6f));
                Hang(g,set);
            }
        }

        void Hang(int gate,Leaves set)
        {
            float t=Mathf.SmoothStep(0,1,set.shut);
            var inward=-(Gates[gate].rotation*Vector3.forward);
            for(int i=0;i<set.bodies.Count;i++)
            {
                var leaf=set.bodies[i];
                // The bars run from one end to the other, and one of the two leaves is built the other way round.
                var way=Vector3.Slerp(set.open[i],set.across[i],t);
                var middle=set.hinges[i]+way*.5f;
                float lean=0;
                if(set.torn)
                {
                    // What came through has thrown the first one flat into the yard. The other one hangs askew in its last hinge.
                    way=Quaternion.AngleAxis(Vector3.SignedAngle(way,inward,Vector3.up)*(i==0 ? .35f : .72f),Vector3.up)*way;
                    lean=i==0 ? 84 : 34;
                    middle=set.hinges[i]+way*.5f+(i==0 ? inward*1.1f : Vector3.zero);
                    if(i==0) middle=Floor(middle+Vector3.up*2)+Vector3.up*.1f;
                }
                var right=way.normalized;
                if(set.turned[i]) right=-right;
                var forward=Vector3.Cross(right,Vector3.up).normalized;
                var turn=Quaternion.LookRotation(forward,Vector3.Cross(forward,right));
                if(lean>0) turn=Quaternion.AngleAxis(Vector3.Dot(Vector3.Cross(right,Vector3.up),inward)>0 ? lean : -lean,right)*turn;
                leaf.SetPositionAndRotation(middle,turn);
                // Only a leaf that stands still is in anybody's way.
                if(leaf.TryGetComponent<Collider>(out var box)) box.enabled=!set.torn && set.shut==0;
            }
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
