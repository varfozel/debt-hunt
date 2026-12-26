using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.World
{
    // Effects of things that are thrown and fired. The materials come from the kit, so a player build has them.
    internal static class CampaignFx
    {
        static Mesh quad;
        static Camera eye;

        internal static Transform Eye
        {
            get
            {
                if(!eye || !eye.isActiveAndEnabled) eye=Camera.main ? Camera.main : Object.FindFirstObjectByType<Camera>();
                return eye ? eye.transform : null;
            }
        }

        // A soft spot of light. Whoever owns it turns it to the eye.
        internal static Transform Spot(Transform parent,Vector3 at,Color color,float haze=1)
        {
            if(!quad)
            {
                quad=new Mesh {name="Fx quad"};
                quad.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(-.5f,.5f),new Vector3(.5f,.5f)};
                quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
                quad.colors=new[]{Color.white,Color.white,Color.white,Color.white};
                quad.triangles=new[]{0,2,1,2,3,1};
                quad.RecalculateBounds();
            }
            var go=new GameObject("Spot");
            go.transform.SetParent(parent,false);
            go.transform.position=at;
            go.transform.localScale=Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh=quad;
            var r=go.AddComponent<MeshRenderer>();
            var m=CampaignKit.Tint(CampaignKit.Active.glow,color);
            if(m && haze<1) { m=new Material(m); m.SetFloat("_Haze",haze); }
            Plain(r,m);
            return go.transform;
        }

        static void Plain(Renderer r,Material m)
        {
            r.sharedMaterial=m;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
        }

        static ParticleSystem Particles(Transform at,string name,Color material,bool smoke,int max,Vector2 life,Vector2 speed,Vector2 size)
        {
            var go=new GameObject(name);
            go.transform.SetParent(at,false);
            go.transform.localRotation=Quaternion.LookRotation(Vector3.up);
            var p=go.AddComponent<ParticleSystem>();
            p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=p.main;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startLifetime=new ParticleSystem.MinMaxCurve(life.x,life.y);
            main.startSpeed=new ParticleSystem.MinMaxCurve(speed.x,speed.y);
            main.startSize=new ParticleSystem.MinMaxCurve(size.x,size.y);
            main.maxParticles=max;
            // Its first bounds lie at the middle of the map, and Unity would let it sleep until somebody looks there.
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var r=go.GetComponent<ParticleSystemRenderer>();
            Plain(r,CampaignKit.Tint(smoke ? CampaignKit.Active.smoke : CampaignKit.Active.glow,material));
            if(!smoke)
            {
                r.renderMode=ParticleSystemRenderMode.Stretch;
                r.velocityScale=.03f;
                r.lengthScale=1.4f;
            }
            return p;
        }

        static void Fade(ParticleSystem p,Gradient colors)
        {
            var over=p.colorOverLifetime;
            over.enabled=true;
            over.color=colors;
        }

        static Gradient Ramp(Color a,Color b,Color c,float peak,float rise)
        {
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(a,0),new GradientColorKey(b,.4f),new GradientColorKey(c,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(peak,rise),new GradientAlphaKey(peak*.7f,.6f),new GradientAlphaKey(0,1)});
            return g;
        }

        // --- a burning signal flare ---------------------------------------------------------------

        internal static void Burn(Transform flare,Vector3 tip,float seconds) => flare.gameObject.AddComponent<FlareFire>().Kindle(tip,seconds);

        sealed class FlareFire : MonoBehaviour
        {
            Transform tip,core,halo;
            ParticleSystem sparks,smoke;
            Light lamp;
            float age,left,seed;

            internal void Kindle(Vector3 at,float seconds)
            {
                left=seconds;
                seed=Random.value*50;
                tip=new GameObject("Flame").transform;
                tip.SetParent(transform,false);
                tip.localPosition=at;
                lamp=new GameObject("Light").AddComponent<Light>();
                lamp.transform.SetParent(transform,false);
                lamp.transform.localPosition=at;
                lamp.type=LightType.Point;
                lamp.color=new Color(1,.2f,.2f);
                lamp.range=26;
                lamp.intensity=0;
                lamp.shadows=LightShadows.None;
                // The red of it is seen through the fog from the next clearing.
                core=Spot(tip,tip.position,new Color(1,.42f,.34f,.95f),.5f);
                halo=Spot(tip,tip.position,new Color(1,.1f,.09f,.34f),.35f);

                sparks=Particles(tip,"Sparks",new Color(1,.6f,.42f,1),false,170,new Vector2(.25f,.95f),new Vector2(1.6f,5.4f),new Vector2(.012f,.034f));
                var main=sparks.main;
                main.gravityModifier=1.05f;
                var emission=sparks.emission;
                emission.rateOverTime=115;
                var shape=sparks.shape;
                shape.shapeType=ParticleSystemShapeType.Cone;
                shape.angle=34;
                shape.radius=.012f;
                Fade(sparks,Ramp(new Color(1,.95f,.85f),new Color(1,.5f,.3f),new Color(.8f,.1f,.04f),1,.03f));
                sparks.Play();

                // The smoke stays in the air when the flare is gone.
                var trail=new GameObject("Flare smoke").transform;
                trail.position=tip.position;
                smoke=Particles(trail,"Smoke",Color.white,true,180,new Vector2(2.4f,4.6f),new Vector2(.5f,1.3f),new Vector2(.26f,.5f));
                main=smoke.main;
                // Many thin puffs make a column. Dark ones, or the flare itself paints them one flat red.
                main.startColor=new Color(.5f,.45f,.45f,.09f);
                main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
                emission=smoke.emission;
                emission.rateOverTime=30;
                emission.rateOverDistance=2.5f;
                shape=smoke.shape;
                shape.shapeType=ParticleSystemShapeType.Cone;
                shape.angle=14;
                shape.radius=.03f;
                var grow=smoke.sizeOverLifetime;
                grow.enabled=true;
                grow.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.5f,1,5));
                var wind=smoke.velocityOverLifetime;
                wind.enabled=true;
                wind.space=ParticleSystemSimulationSpace.World;
                wind.x=new ParticleSystem.MinMaxCurve(.15f,.6f);
                wind.y=new ParticleSystem.MinMaxCurve(.1f,.35f);
                wind.z=new ParticleSystem.MinMaxCurve(-.15f,.25f);
                Fade(smoke,Ramp(Color.white,Color.white,Color.white,1,.1f));
                smoke.Play();
                Object.Destroy(trail.gameObject,seconds+6);
            }

            void LateUpdate()
            {
                if(!tip) return;
                age+=Time.deltaTime;
                left-=Time.deltaTime;
                float burn=Mathf.Clamp01(age/.2f)*Mathf.Clamp01(left/1.6f);
                float flick=.8f+.3f*Mathf.PerlinNoise(Time.time*17,seed)+.08f*Mathf.Sin(Time.time*67+seed);
                lamp.intensity=27*burn*flick;
                // The light hangs a little above the flame, or the ground under a lying flare burns out to white.
                lamp.transform.position=tip.position+Vector3.up*.3f;
                var look=Eye;
                var size=transform.lossyScale;
                void Turn(Transform spot,float metres)
                {
                    if(look) spot.rotation=look.rotation;
                    metres*=burn*(.75f+.25f*flick);
                    spot.localScale=new Vector3(metres/size.x,metres/size.y,metres/size.z);
                }
                Turn(core,.62f);
                Turn(halo,5.2f);
                // It spits along the tube, wherever the tube points while it turns over in the air.
                sparks.transform.rotation=Quaternion.LookRotation(tip.up);
                if(smoke) smoke.transform.parent.position=tip.position;
                if(left<1.1f)
                {
                    sparks.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                    if(smoke) smoke.Stop(true,ParticleSystemStopBehavior.StopEmitting);
                }
            }

            void OnDestroy() { if(smoke) smoke.Stop(true,ParticleSystemStopBehavior.StopEmitting); }
        }

        // --- the discharge of the spear -----------------------------------------------------------

        internal static void Discharge(Vector3 from,Vector3 to)
        {
            if((to-from).sqrMagnitude<.01f) to=from+Vector3.forward*.1f;
            new GameObject("Discharge").AddComponent<Bolt>().Fire(from,to);
            var scenery=CampaignState.Active ? CampaignState.Active.Scenery : null;
            if(scenery)
            {
                scenery.Sparks(to,26,1.25f);
                scenery.Sparks(from,5,.6f);
            }
        }

        sealed class Bolt : MonoBehaviour
        {
            const float Life=.24f;
            readonly List<Vector3> v=new();
            readonly List<Vector2> uv=new();
            readonly List<Color> c=new();
            readonly List<int> t=new();
            Mesh mesh;
            Light lamp;
            Transform burst,mouth;
            Vector3 a,b;
            float age,next;

            internal void Fire(Vector3 from,Vector3 to)
            {
                a=from;
                b=to;
                mesh=new Mesh {name="Bolt"};
                mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                Plain(gameObject.AddComponent<MeshRenderer>(),CampaignKit.Tint(CampaignKit.Active.glow,new Color(.5f,.82f,1,1)));
                var at=new GameObject("Strike").transform;
                at.SetParent(transform,false);
                at.position=Vector3.MoveTowards(to,from,.35f);
                lamp=at.gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.color=new Color(.55f,.82f,1);
                lamp.range=17;
                lamp.shadows=LightShadows.None;
                burst=Spot(at,at.position,new Color(.55f,.84f,1,.95f));
                mouth=Spot(transform,from,new Color(.55f,.84f,1,.95f));
                LateUpdate();
            }

            void LateUpdate()
            {
                if(age>Life) { Destroy(gameObject); return; }
                float power=age<.07f ? 1 : 1-(age-.07f)/(Life-.07f);
                if((next-=Time.deltaTime)<=0)
                {
                    next=.035f;
                    v.Clear(); uv.Clear(); c.Clear(); t.Clear();
                    var view=Eye ? Eye.position : a;
                    Strand(a,b,.16f,.05f,power,view,3);
                    Strand(a,b,.2f,.036f,power*.7f,view,1);
                    mesh.Clear();
                    mesh.SetVertices(v);
                    mesh.SetUVs(0,uv);
                    mesh.SetColors(c);
                    mesh.SetTriangles(t,0);
                    lamp.intensity=34*power*Random.Range(.6f,1.1f);
                }
                if(Eye) burst.rotation=mouth.rotation=Eye.rotation;
                burst.localScale=Vector3.one*(1.5f*power);
                mouth.localScale=Vector3.one*(.45f*power);
                age+=Time.deltaTime;
            }

            // Halved again and again, every new middle is pushed aside: the usual way to draw lightning.
            void Strand(Vector3 from,Vector3 to,float rough,float width,float bright,Vector3 view,int forks)
            {
                float length=Vector3.Distance(from,to);
                int n=length<1.5f ? 8 : length<6 ? 16 : length<16 ? 32 : 64;
                var p=new Vector3[n+1];
                p[0]=from;
                p[n]=to;
                for(int step=n;step>1;step/=2)
                    for(int i=step/2;i<n;i+=step)
                        p[i]=(p[i-step/2]+p[i+step/2])*.5f+Random.insideUnitSphere*(Vector3.Distance(p[i-step/2],p[i+step/2])*rough);
                int first=v.Count;
                for(int i=0;i<=n;i++)
                {
                    var along=p[Mathf.Min(i+1,n)]-p[Mathf.Max(i-1,0)];
                    // Never thinner than two pixels, or a far bolt falls apart into dashes.
                    float wide=Mathf.Max(width,Vector3.Distance(p[i],view)*.0052f);
                    var side=Vector3.Cross(along,p[i]-view).normalized*(wide*.5f);
                    // The glow shader fades a stretched spark towards its ends. The middle third of the sprite keeps the bolt whole.
                    float u=.36f+.28f*i/n;
                    v.Add(p[i]-side);
                    v.Add(p[i]+side);
                    uv.Add(new Vector2(u,0));
                    uv.Add(new Vector2(u,1));
                    var tint=new Color(1,1,1,forks==0 ? bright*(1-(float)i/n) : bright); // a branch dies away
                    c.Add(tint);
                    c.Add(tint);
                    if(i==n) break;
                    int k=first+i*2;
                    t.Add(k); t.Add(k+1); t.Add(k+2);
                    t.Add(k+2); t.Add(k+1); t.Add(k+3);
                }
                for(int f=0;f<forks;f++)
                {
                    var root=p[Random.Range(1,n)];
                    var away=((to-from).normalized+Random.insideUnitSphere*1.1f).normalized;
                    Strand(root,root+away*Random.Range(.3f,Mathf.Clamp(length*.22f,.5f,1.9f)),.16f,width*.65f,bright*.55f,view,0);
                }
            }

            void OnDestroy() { if(mesh) Destroy(mesh); }
        }
    }
}
