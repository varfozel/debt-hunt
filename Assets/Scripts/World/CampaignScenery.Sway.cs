using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // What hangs on a hook swings, what has a motor shakes. Every machine computes it alone, nothing of it is sent.
    public sealed partial class CampaignScenery
    {
        sealed class Pendulum
        {
            internal Transform body;
            internal Vector3 hook,arm;      // where it hangs, and from there to its origin at rest
            internal Quaternion rest;
            internal float pull,phase;
            internal bool inside;
            internal Vector2 lean,rate;     // degrees towards +X and +Z of the world
        }
        readonly List<Pendulum> hanging=new();
        static readonly Vector2 Breeze=new(.93f,.37f);
        Vector3 generatorRest;
        Quaternion generatorTurn;
        Transform blade;
        float runs,spin;

        // Call it before the light is added: the glow is a mesh, too.
        void Hang(Transform lamp,bool inside=false)
        {
            var box=new Bounds();
            foreach(var r in lamp.GetComponentsInChildren<MeshRenderer>())
            {
                if(r.isPartOfStaticBatch) return;
                if(box.size==Vector3.zero) box=r.bounds;
                else box.Encapsulate(r.bounds);
            }
            float tall=box.size.y;
            // What stands on a table does not swing.
            if(tall<.1f || Physics.Raycast(new Vector3(box.center.x,box.min.y+.06f,box.center.z),Vector3.down,out var hit,.12f,~0,QueryTriggerInteraction.Ignore) &&
                !hit.collider.transform.IsChildOf(lamp)) return;
            var hook=new Vector3(box.center.x,box.max.y,box.center.z);
            // The weight of a lamp sits low, so it swings about once a second.
            hanging.Add(new Pendulum {body=lamp,hook=hook,arm=lamp.position-hook,rest=lamp.rotation,pull=9.81f/(tall*.68f),phase=hook.x*1.7f+hook.z,inside=inside});
        }

        void Sway(Vector3 view,bool power,bool sawing)
        {
            float dt=Mathf.Min(Time.deltaTime,.05f),now=Time.time,storm=Weather ? Weather.Storm : 0;
            foreach(var p in hanging)
            {
                if(!p.body || (p.hook-view).sqrMagnitude>70*70) continue;
                float blows=p.inside ? .25f*storm : .9f+(1.6f+7*storm)*Mathf.PerlinNoise(now*.31f,p.phase),shivers=p.inside ? .3f*storm : 1.5f+9*storm;
                var wish=Breeze*blows+new Vector2(Mathf.PerlinNoise(now*1.3f,p.phase+7)-.5f,Mathf.PerlinNoise(p.phase+3,now*1.1f)-.5f)*shivers;
                p.rate+=((wish-p.lean)*p.pull-p.rate*(.13f*Mathf.Sqrt(p.pull)))*dt;
                p.lean=Vector2.ClampMagnitude(p.lean+p.rate*dt,38);
                var turn=Quaternion.Euler(-p.lean.y,0,p.lean.x);
                p.body.SetPositionAndRotation(p.hook+turn*p.arm,turn*p.rest);
            }

            // It shudders when it starts and when it dies, and trembles in between.
            runs=Mathf.MoveTowards(runs,power ? 1 : 0,dt/(power ? .9f : 1.5f));
            if(runs>0 || Generator.localPosition!=generatorRest)
            {
                float shake=.0011f*runs+.0045f*runs*(1-runs)*4;
                Generator.SetLocalPositionAndRotation(generatorRest+new Vector3(Mathf.Sin(now*71),Mathf.Sin(now*97)*.6f,Mathf.Sin(now*53)*.5f)*shake,
                    generatorTurn*Quaternion.Euler(0,0,Mathf.Sin(now*62)*shake*70));
            }

            // The blade needs a moment to come up to its speed, and longer to stand still.
            spin=Mathf.MoveTowards(spin,sawing ? 3300 : 0,dt*(sawing ? 2400 : 700));
            if(spin>0 && blade) blade.localRotation*=Quaternion.Euler(spin*dt,0,0);
        }

        // Something struck the wall: a door is being beaten in.
        internal void Jolt(Vector3 at,float hard)
        {
            foreach(var p in hanging)
            {
                float far=Vector3.Distance(p.hook,at);
                if(far<8) p.rate+=(Vector2)(Quaternion.Euler(0,0,p.phase*50+Time.time*90)*Vector2.right)*(hard*95*(1-far/8));
            }
        }
    }
}
