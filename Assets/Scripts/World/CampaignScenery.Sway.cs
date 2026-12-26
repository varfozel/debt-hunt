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
        Transform blade,fan,carriage,shutter;
        Transform[] axles={};
        Vector3 carriageRest,shutterRest;
        Quaternion shutterTurn;
        float runs,spin,feed=.6f,flap,flaps;        // the log stands where it lies in the prefab when feed is .6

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
            Rattle(dt);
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

            if(fan && runs>0) fan.localRotation*=Quaternion.Euler(1300*runs*dt,0,0);

            // The blade needs a moment to come up to its speed, and longer to stand still.
            spin=Mathf.MoveTowards(spin,sawing ? 3300 : 0,dt*(sawing ? 2400 : 700));
            if(spin>0 && blade) blade.localRotation*=Quaternion.Euler(spin*dt,0,0);
            // The log goes slowly into the saw and quickly back. When it jams it stays where it is.
            if(carriage && sawing && spin>1500)
            {
                feed=(feed+dt/11)%1;
                float way=feed<.82f ? feed/.82f : 1-Mathf.SmoothStep(0,1,(feed-.82f)/.18f);
                var to=carriageRest+Vector3.right*Mathf.Lerp(.40f,-.15f,way);
                // Wheels of 22 cm: a metre is one turn and a half.
                foreach(var a in axles) a.localRotation*=Quaternion.Euler(518.5f*(to.x-carriage.localPosition.x),0,0);
                carriage.localPosition=to;
            }

            // The shutter of the tower hangs on its two pins. In a storm the wind takes it off the wall and beats it back.
            if(shutter && (shutter.position-view).sqrMagnitude<90*90)
            {
                float gust=storm*Mathf.Max(0,Mathf.PerlinNoise(now*.55f,4.2f)-.38f)*190;
                flaps+=(gust-26*Mathf.Sin(flap*Mathf.Deg2Rad)-10*storm-flaps*.9f)*3*dt;
                flap+=flaps*dt;
                if(flap<0)
                {
                    if(flaps<-22) CampaignSound.At("door_hit",shutter.position+Vector3.up,Mathf.Clamp01(-flaps/90)*.35f,60);
                    flap=0;
                    flaps=flaps<-6 ? -flaps*.3f : 0;
                }
                else if(flap>38) { flap=38; flaps=Mathf.Min(0,flaps); }
                var turn=shutterTurn*Quaternion.Euler(0,flap,0);
                var pin=new Vector3(-.235f,0,0);
                shutter.SetLocalPositionAndRotation(shutterRest+shutterTurn*pin-turn*pin,turn);
            }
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
