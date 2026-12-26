using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.World
{
    // Rain, its splashes and drifting mist around the one who looks. Every drop asks first whether there is a roof where it would land.
    internal sealed class ForestAir
    {
        const int Side=32;      // cells of one metre around the eye, kept in a ring
        const float Near=8, Far=15, Fall=13; // the drops one sees singly, and the ones that only make the air grey
        readonly CampaignScenery scenery;
        readonly WorldGrid grid;
        readonly ForestMap map;
        readonly GameObject body;
        readonly ParticleSystem rain,splash,mist;
        readonly int[] atX=new int[Side*Side],atZ=new int[Side*Side];
        readonly float[] floor=new float[Side*Side];
        readonly bool[] roof=new bool[Side*Side];
        float drops,crowns,cards;
        int budget;

        internal ForestAir(Transform parent,CampaignScenery campaign,WorldGrid world,ForestMap forest,CampaignLook look)
        {
            scenery=campaign;
            grid=world;
            map=forest;
            body=new GameObject("Forest air");
            body.transform.SetParent(parent,false);
            for(int i=0;i<atX.Length;i++) atX[i]=int.MinValue;
            rain=Make("Rain",CampaignKit.Tint(CampaignKit.Active.rain,Color.white),3200,ParticleSystemRenderMode.Stretch);
            splash=Make("Splashes",look.splash,420,ParticleSystemRenderMode.VerticalBillboard);
            mist=Make("Mist",look.veil,40,ParticleSystemRenderMode.VerticalBillboard);
            if(rain)
            {
                var r=rain.GetComponent<ParticleSystemRenderer>();
                r.velocityScale=.027f;
                r.lengthScale=1;
            }
            if(splash)
            {
                // Grows out of the ground and is gone. The lower half of its picture is empty and stays under the ground.
                Curve(splash.sizeOverLifetime,new AnimationCurve(new Keyframe(0,.35f,0,4),new Keyframe(.45f,1),new Keyframe(1,1.1f)));
                Fade(splash.colorOverLifetime,0,1,.35f,0);
            }
            if(mist)
            {
                Fade(mist.colorOverLifetime,.35f,0,.65f,0);
                var main=mist.main;
                main.startSize3D=true;
                // Two random numbers for every bank, so that no two of them show the same wisps.
                mist.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                    {ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV,ParticleSystemVertexStream.StableRandomXY});
            }
        }

        ParticleSystem Make(string name,Material material,int max,ParticleSystemRenderMode mode)
        {
            if(!material) return null;
            var go=new GameObject(name);
            go.transform.SetParent(body.transform,false);
            var p=go.AddComponent<ParticleSystem>();
            p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=p.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.playOnAwake=false;
            main.maxParticles=max;
            // Its first bounds lie at the middle of the map, and Unity would let it sleep until somebody looks there.
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=p.emission;
            emission.enabled=false;
            var shape=p.shape;
            shape.enabled=false;
            var r=go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial=material;
            r.renderMode=mode;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            p.Play();
            return p;
        }

        static void Curve(ParticleSystem.SizeOverLifetimeModule size,AnimationCurve curve)
        {
            size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,curve);
        }

        // Full between two moments of its life, from an alpha at birth to one at death.
        static void Fade(ParticleSystem.ColorOverLifetimeModule over,float full,float birth,float leave,float death)
        {
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0)},
                new[]{new GradientAlphaKey(birth,0),new GradientAlphaKey(1,Mathf.Max(full,.01f)),new GradientAlphaKey(1,leave),new GradientAlphaKey(death,1)});
            over.enabled=true;
            over.color=g;
        }

        // storm and haze 0 to 1, wind in metres per second.
        internal void Step(CampaignLook look,Transform eye,float storm,float haze,Vector2 wind,float dt)
        {
            if(!eye || dt<=0) return;
            // Few answers per frame are enough: who runs enters some hundred new cells in a second.
            budget=8;
            int quality=CampaignProfile.Quality;
            float share=quality>1 ? 1 : quality>0 ? .7f : .4f;
            var at=eye.position;
            Rain(look,at,storm*share,wind,dt);
            Splashes(look,at,eye.forward,storm*share,dt);
            Mist(look,at,haze,share,wind,dt);
        }

        void Rain(CampaignLook look,Vector3 at,float storm,Vector2 wind,float dt)
        {
            if(!rain || storm<.02f) return;
            // The number in the look counts the drops close by. Twice as many fall behind them.
            drops=Mathf.Min(drops+look.rain*3*storm*dt,180);
            var speed=new Vector3(1.2f+wind.x*.9f,-Fall,.4f+wind.y*.9f);
            for(;drops>=1;drops--)
            {
                bool near=Random.value<.34f;
                float reach=near ? Near : Far,x=at.x+Random.Range(-reach,reach),z=at.z+Random.Range(-reach,reach);
                // The cell where it lands, not the one where it starts.
                if(!Open(x,z,out float ground)) continue;
                if(Random.value<map.Crown(new Vector3(x,0,z))*.45f) continue;
                float top=at.y+Random.Range(5f,8f),life=(top-ground)/Fall;
                if(life<.05f) continue;
                life=Mathf.Min(life,1.1f);
                // A drop at arm's length is a hair and gone. As wide as the far ones it would be a white stick across the picture.
                float away=Mathf.InverseLerp(1,Far,new Vector2(x-at.x,z-at.z).magnitude);
                var drop=new ParticleSystem.EmitParams
                {
                    position=new Vector3(x-speed.x*life,top,z-speed.z*life),velocity=speed,startLifetime=life,
                    startSize=Random.Range(.8f,1.2f)*Mathf.Lerp(.009f,.034f,away),startColor=new Color(.76f,.87f,1,Random.Range(.75f,1.2f)*Mathf.Lerp(.26f,.5f,Mathf.Sqrt(away)))
                };
                rain.Emit(drop,1);
            }
        }

        void Splashes(CampaignLook look,Vector3 at,Vector3 ahead,float storm,float dt)
        {
            if(!splash || storm<.1f) return;
            crowns=Mathf.Min(crowns+look.splashes*2.2f*storm*dt,36);
            ahead.y=0;
            ahead=ahead.normalized*3.2f;
            for(;crowns>=1;crowns--)
            {
                // Most of them where one looks, denser near the feet.
                float a=Random.value*Mathf.PI*2,r=Random.value*7.5f;
                float x=at.x+ahead.x+Mathf.Cos(a)*r,z=at.z+ahead.z+Mathf.Sin(a)*r;
                if(!Open(x,z,out float ground) || at.y-ground>7) continue;
                if(Random.value<map.Crown(new Vector3(x,0,z))*.5f) continue;
                var crown=new ParticleSystem.EmitParams
                {
                    position=new Vector3(x,Height(x,z,ground)+.012f,z),velocity=Vector3.zero,startLifetime=Random.Range(.14f,.24f),
                    startSize=Random.Range(.045f,.095f),startColor=new Color(.8f,.88f,1,Random.Range(.45f,.8f))
                };
                splash.Emit(crown,1);
            }
        }

        void Mist(CampaignLook look,Vector3 at,float haze,float share,Vector2 wind,float dt)
        {
            if(!mist) return;
            const float Life=11;
            cards=haze<.03f ? 0 : Mathf.Min(cards+look.mistCards*share*haze*dt/Life,2);
            for(;cards>=1;cards--)
            {
                float a=Random.value*Mathf.PI*2,r=Random.Range(7f,26f);
                float x=at.x+Mathf.Cos(a)*r,z=at.z+Mathf.Sin(a)*r;
                if(!Ground(x,z,out float ground)) continue;
                float wide=Random.Range(9f,16f),high=Random.Range(2.2f,4f);
                var card=new ParticleSystem.EmitParams
                {
                    // Lies low: in hollows it is a lake, on slopes a veil.
                    position=new Vector3(x,ground+high*.36f,z),
                    velocity=new Vector3(wind.x*.3f+Random.Range(-.12f,.12f),.02f,wind.y*.3f+Random.Range(-.12f,.12f)),
                    startLifetime=Life*Random.Range(.8f,1.25f),startSize3D=new Vector3(wide,high,1),
                    startColor=new Color(1,1,1,look.mistCard*Mathf.Lerp(.5f,1,haze))
                };
                mist.Emit(card,1);
            }
        }

        // False under a roof and as long as nobody has looked at that metre yet.
        bool Open(float x,float z,out float ground)
        {
            int cx=Mathf.FloorToInt(x),cz=Mathf.FloorToInt(z),i=(cz&(Side-1))*Side+(cx&(Side-1));
            if(atX[i]!=cx || atZ[i]!=cz)
            {
                ground=0;
                if(--budget<0 || !Ground(cx+.5f,cz+.5f,out ground)) return false;
                atX[i]=cx;
                atZ[i]=cz;
                floor[i]=ground;
                roof[i]=scenery.Sheltered(new Vector3(cx+.5f,ground+.25f,cz+.5f));
            }
            ground=floor[i];
            return !roof[i];
        }

        bool Ground(float x,float z,out float height)
        {
            var p=new Vector3(x,0,z);
            var tile=grid.At(p);
            height=0;
            if(!tile || !tile.surface) return false;
            height=tile.surface.SampleHeight(p)+tile.surface.transform.position.y;
            return true;
        }

        // A splash has to sit on the slope itself, the middle of the cell can be a hand higher.
        float Height(float x,float z,float otherwise) => Ground(x,z,out float y) ? y : otherwise;

        internal void Forget()
        {
            if(body) Object.Destroy(body);
        }
    }
}
