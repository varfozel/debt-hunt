using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // What happens beside the road, on this screen: a hare, two ravens, a snap between the trees, prints, a kill, a motor far away, a gust.
    // Everything is made once with the world and lies hidden until it is wanted.
    public sealed partial class CampaignScenery
    {
        readonly List<Bird> strays=new();
        Transform prints,kill,stain;
        Mesh printsMesh,stainMesh;
        Material printsLook,stainLook;
        Texture2D paw,smear;
        Vector3 straysTo;
        bool straysSit,straysOut;
        int lain;                                           // the day on which prints or a kill were laid out

        void Waysides()
        {
            if(CampaignKit.Has("Raven"))
                for(int i=0;i<2;i++)
                {
                    strays.Add(Crow(nowhere,Quaternion.identity,-1,i*2.7f+1.1f));
                    strays[i].raven.Sit(nowhere);
                }
            var smoke=CampaignKit.Active.smoke;
            if(smoke)
            {
                paw=Paw();
                printsLook=Flat(smoke,paw,new Color(.028f,.021f,.015f,.9f),"Prints");
                stainLook=Flat(smoke,smear=Smear(),new Color(.16f,.012f,.008f,.62f),"Stain");
                prints=Sheet("Prints",printsLook,out printsMesh);
                stain=Sheet("Stain",stainLook,out stainMesh);
            }
            if(!CampaignKit.Has("Hare")) return;
            kill=CampaignKit.Place("Hare",root,nowhere,Quaternion.identity);
            foreach(var c in kill.GetComponentsInChildren<Collider>()) Destroy(c);
            kill.gameObject.SetActive(false);
        }

        void ForgetWaysides()
        {
            foreach(var o in new Object[]{printsMesh,stainMesh,printsLook,stainLook,paw,smear}) if(o) Destroy(o);
        }

        internal void Happen(RoadThing kind,Vector3 at,Vector3 to)
        {
            var view=CampaignFx.Eye ? CampaignFx.Eye.position : at;
            switch(kind)
            {
                case RoadThing.Hare: Hares.Settle(at,view); break;
                case RoadThing.Ravens: Alight(at,to); break;
                case RoadThing.Snap:
                    CampaignSound.At("branch",at,1,95);
                    if(Ears) Ears.Hold(7);
                    break;
                case RoadThing.Prints: Tread(at,to-at); break;
                case RoadThing.Kill: Fall(at,to); break;
                case RoadThing.Motor: CampaignSound.At("engine_start",at+Vector3.up,1,300); break;
                case RoadThing.Gust: CampaignWeather.Puff(); break;
            }
        }

        // --- ravens ------------------------------------------------------------------------------------------

        void Alight(Vector3 at,Vector3 to)
        {
            if(strays.Count==0) return;
            straysTo=to;
            straysSit=straysOut=true;
            var side=Vector3.Cross(Vector3.up,to-at).normalized;
            for(int i=0;i<strays.Count;i++)
            {
                strays[i].home=Floor(at+side*(i==0 ? .5f : -.45f)+(to-at).normalized*(i*.5f)+Vector3.up*3);
                strays[i].body.rotation=Quaternion.Euler(0,Random.value*360,0);
                strays[i].raven.Sit(strays[i].home);
            }
            CampaignSound.At("caw",at+Vector3.up*.5f,.8f,120);
        }

        // They go up when somebody is near and fly on: along the road, later to where the wolf sleeps.
        void MoveStrays(Vector3 view)
        {
            if(lain!=0 && lain!=state.Clock.CurrentDay) ClearWaysides();
            if(!straysOut) return;
            float dt=Time.deltaTime;
            if(straysSit)
            {
                var place=strays[0].home;
                bool come=false;
                float near=float.MaxValue;
                foreach(var p in PlayerHealth.AllPlayers)
                {
                    if(!p || p.IsDead) continue;
                    float gap=(p.transform.position-place).sqrMagnitude;
                    near=Mathf.Min(near,gap);
                    come|=gap<13*13;
                }
                if(come)
                {
                    straysSit=false;
                    var way=straysTo-place;
                    float bearing=Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg;
                    for(int i=0;i<strays.Count;i++) strays[i].raven.Startle(.05f+i*.35f,bearing,straysTo,9+i*2);
                    CampaignSound.At("caw",place+Vector3.up,.9f,110);
                }
                // He has gone another way. Nobody sees them leave.
                else if(near>110*110 || state.Clock.IsNight && near>45*45)
                {
                    straysSit=false;
                    foreach(var b in strays) b.raven.Leave();
                }
            }
            bool out_=false;
            foreach(var b in strays)
            {
                b.raven.Step(dt,view);
                out_|=!b.raven.Away;
            }
            straysOut=out_;
        }

        // --- on the ground -------------------------------------------------------------------------------------

        // The smoke is lit by sky, sun and lamps, so a flat patch of it is a stain in every light.
        static Material Flat(Material smoke,Texture2D map,Color color,string name)
        {
            var m=new Material(smoke) {name=name};
            m.SetTexture("_BaseMap",map);
            m.SetColor("_BaseColor",color);
            m.SetFloat("_Dense",3);
            m.SetFloat("_Soft",.02f);
            m.SetFloat("_Near",.05f);
            m.SetFloat("_Tear",0);
            m.SetFloat("_Scatter",1);
            return m;
        }

        Transform Sheet(string name,Material look,out Mesh mesh)
        {
            var go=new GameObject(name);
            go.transform.SetParent(root,false);
            go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            mesh=new Mesh {name=name};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=look;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        float Soil(Vector3 p)
        {
            var tile=state.Grid.At(p);
            return tile && tile.surface ? tile.surface.SampleHeight(p)+tile.transform.position.y : p.y;
        }

        // A square that lies on the ground, bent over it.
        void Patch(List<Vector3> v,List<Vector2> uv,List<int> t,Vector3 at,Vector3 ahead,float wide,float length,int cuts,bool mirror=false)
        {
            var side=new Vector3(ahead.z,0,-ahead.x);
            int start=v.Count,row=cuts+1;
            for(int y=0;y<=cuts;y++)
                for(int x=0;x<=cuts;x++)
                {
                    float a=x/(float)cuts,b=y/(float)cuts;
                    var p=at+side*((a-.5f)*wide)+ahead*((b-.5f)*length);
                    p.y=Soil(p)+.022f;
                    v.Add(p);
                    uv.Add(new Vector2(mirror ? 1-a : a,b));
                }
            for(int y=0;y<cuts;y++)
                for(int x=0;x<cuts;x++)
                {
                    int i=start+y*row+x;
                    t.Add(i); t.Add(i+row); t.Add(i+1);
                    t.Add(i+1); t.Add(i+row); t.Add(i+row+1);
                }
        }

        static void Fill(Mesh mesh,List<Vector3> v,List<Vector2> uv,List<int> t)
        {
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetUVs(0,uv);
            var white=new Color32[v.Count];
            System.Array.Fill(white,new Color32(255,255,255,255));
            mesh.SetColors(white);
            mesh.SetTriangles(t,0);
        }

        // It walked: hind feet nearly in the prints of the front ones, a hand's breadth beside its line.
        void Tread(Vector3 at,Vector3 way)
        {
            if(!prints) return;
            way.y=0;
            way.Normalize();
            var side=new Vector3(way.z,0,-way.x);
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var t=new List<int>();
            for(int i=0;i<20;i++)
            {
                bool left=i%4<2,hind=i%2==1;
                float along=(i/2-4.5f)*.72f+(hind ? -.2f : .06f);
                var p=at+way*along+side*((left ? -.17f : .17f)+Random.Range(-.02f,.02f));
                Patch(v,uv,t,p,Quaternion.Euler(0,Random.Range(-7f,7f)+(left ? -5 : 5),0)*way,hind ? .27f : .31f,hind ? .31f : .35f,2,left);
            }
            Fill(printsMesh,v,uv,t);
            prints.gameObject.SetActive(true);
            lain=state.Clock.CurrentDay;
        }

        void Fall(Vector3 at,Vector3 to)
        {
            lain=state.Clock.CurrentDay;
            if(kill)
            {
                kill.SetPositionAndRotation(at,Quaternion.Euler(0,Random.value*360,0));
                kill.gameObject.SetActive(true);
                var anim=kill.GetComponentInChildren<Animator>();
                if(anim)
                {
                    anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    anim.enabled=true;
                    anim.Play("Lie",0,.3f);
                    anim.Update(0);
                    anim.enabled=false;
                }
                // On its side, the legs away from the slope.
                float tall=.075f;
                kill.SetPositionAndRotation(Floor(at+Vector3.up*3)+Vector3.up*tall,kill.rotation*Quaternion.Euler(0,0,88));
            }
            if(stain)
            {
                var v=new List<Vector3>();
                var uv=new List<Vector2>();
                var t=new List<int>();
                var way=(to-at).normalized;
                way.y=0;
                Patch(v,uv,t,at,way,.75f,.6f,5);
                // Something was pulled along here.
                var side=new Vector3(way.z,0,-way.x);
                Patch(v,uv,t,at-way*.85f+side*.03f,Quaternion.Euler(0,3,0)*way,.46f,2.4f,10);
                Fill(stainMesh,v,uv,t);
                stain.gameObject.SetActive(true);
            }
            var beside=new Vector3(to.z-at.z,0,at.x-to.x).normalized*.75f;
            Alight(at+beside,to+beside);
        }

        // By the next morning something has taken it.
        void ClearWaysides()
        {
            lain=0;
            if(prints) prints.gameObject.SetActive(false);
            if(stain) stain.gameObject.SetActive(false);
            if(kill) kill.gameObject.SetActive(false);
        }

        // Blood that was pulled over the ground: streaks along the way, torn where the stones are.
        static Texture2D Smear()
        {
            const int n=128;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true) {name="Smear",wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            var px=new Color32[n*n];
            for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    float u=(x+.5f)/n,w=(y+.5f)/n;
                    float streak=Mathf.PerlinNoise(u*13+2.3f,w*2.4f+7.1f),torn=Mathf.PerlinNoise(u*21+31,w*27+5);
                    px[y*n+x]=new Color32(128,128,255,(byte)(Mathf.Clamp01(streak*1.9f-.62f)*Mathf.Lerp(.45f,1,torn)*255));
                }
            t.SetPixels32(px);
            t.Apply(true,true);
            return t;
        }

        // One paw: a broad pad, four toes with their claws. Drawn once, dark where the ground is pressed in.
        static Texture2D Paw()
        {
            const int n=64;
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true) {name="Paw",wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            var px=new Color32[n*n];
            for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    float u=(x+.5f)/n*2-1,w=(y+.5f)/n*2-1;
                    float a=Mathf.Max(Oval(u,w,0,-.30f,.40f,.30f),Mathf.Max(Oval(u,w,-.20f,-.44f,.22f,.18f),Oval(u,w,.20f,-.44f,.22f,.18f)));
                    a=Mathf.Max(a,Mathf.Max(Oval(u,w,-.20f,.30f,.155f,.23f),Oval(u,w,.20f,.32f,.155f,.23f)));
                    a=Mathf.Max(a,Mathf.Max(Oval(u,w,-.52f,.04f,.15f,.21f),Oval(u,w,.52f,.06f,.15f,.21f)));
                    a=Mathf.Max(a,Mathf.Max(Oval(u,w,-.23f,.66f,.05f,.12f),Oval(u,w,.23f,.68f,.05f,.12f)));
                    a=Mathf.Max(a,Mathf.Max(Oval(u,w,-.62f,.36f,.05f,.11f),Oval(u,w,.62f,.38f,.05f,.11f)));
                    px[y*n+x]=new Color32(128,128,255,(byte)(a*255));
                }
            t.SetPixels32(px);
            t.Apply(true,true);
            return t;

            static float Oval(float u,float w,float cx,float cy,float rx,float ry)
            {
                float x=(u-cx)/rx,y=(w-cy)/ry;
                return Mathf.Clamp01((1.12f-Mathf.Sqrt(x*x+y*y))*3.2f);
            }
        }
    }
}
