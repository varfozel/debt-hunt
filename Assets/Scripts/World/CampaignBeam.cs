using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.World
{
    // The visible part of a beam of light in the fog. Beam.shader adds the light up, this file tells it what the lamp does.
    internal static class CampaignBeam
    {
        const float Reach=140,Fade=25;      // nobody sees a beam through more fog than this
        const float Deep=.88f;              // the last part of the range is too weak to be seen in the fog
        const int Rings=6,Sides=20;         // the shader counts with the same numbers

        static readonly int LampId=Shader.PropertyToID("_Lamp"),ConeId=Shader.PropertyToID("_Cone"),GlassId=Shader.PropertyToID("_Glass"),
            MistId=Shader.PropertyToID("_Mist"),ClearId=Shader.PropertyToID("_Clear");
        static Mesh hull;
        static Texture3D mist;

        // own: the lamp in the hand of the one who looks. Its beam is seen from inside.
        internal static void Attach(Light lamp,bool own)
        {
            if(!lamp) return;
            var material=CampaignKit.Active.beam;
            if(!material || !material.shader.isSupported || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            foreach(Transform child in lamp.transform)
                if(child.TryGetComponent<Shaft>(out var old)) { old.Own=own; return; }

            var go=new GameObject("Beam");
            go.transform.SetParent(lamp.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=Hull;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            r.enabled=false;
            go.AddComponent<Shaft>().Watch(lamp,r,own,material.GetFloat(ClearId));
        }

        // Runs late, when the hand and the scenery have moved and dimmed their lamps.
        [DefaultExecutionOrder(1000)]
        sealed class Shaft : MonoBehaviour
        {
            internal bool Own;
            Light lamp;
            MeshRenderer body;
            MaterialPropertyBlock block;
            float clear,range,angle;

            internal void Watch(Light light,MeshRenderer renderer,bool own,float clearest)
            {
                lamp=light;
                body=renderer;
                Own=own;
                clear=clearest;
                block=new MaterialPropertyBlock();
                block.SetTexture(MistId,Mist);
            }

            void LateUpdate()
            {
                // A copy of the lamp made by somebody else, or the light is gone and its object is not.
                if(!lamp || !body) { Destroy(gameObject); return; }
                bool round=lamp.type==LightType.Point;
                float near=1;
                bool seen=lamp.enabled && lamp.intensity>0 && (round || lamp.type==LightType.Spot)
                    && RenderSettings.fog && RenderSettings.fogDensity>clear;
                if(seen && !Own)
                {
                    var eye=CampaignFx.Eye;
                    if(eye) near=Mathf.Clamp01((Reach-Vector3.Distance(eye.position,transform.position))/Fade);
                    seen=near>0;
                }
                if(body.enabled!=seen) body.enabled=seen;
                if(!seen) return;

                if(range!=lamp.range || angle!=lamp.spotAngle) Fit(round);
                var color=lamp.color.linear*(lamp.intensity*near);
                color.a=Own ? 1 : 0;
                Vector4 cone=new Vector4(-2,1,0,range*Deep),glass=new Vector4(.2f,Mathf.PI,1);
                if(!round)
                {
                    // In the fog no lamp has the hard rim that it draws on a wall, what is left of its light there is too weak to be
                    // seen. Of the own lamp, seen from inside, only the middle counts.
                    float half=angle*.5f*Mathf.Deg2Rad,rim=half*(Own ? .6f : .74f),inner=lamp.innerSpotAngle*.5f*Mathf.Deg2Rad;
                    cone.x=Mathf.Cos(rim);
                    cone.y=1/Mathf.Max(Mathf.Cos(Mathf.Min(inner,rim*.48f))-cone.x,.01f);
                    cone.z=1/(1-Mathf.Cos(half));
                    glass=new Vector4(lamp.cookie ? .12f : .16f,rim);
                }
                block.SetVector(LampId,color);
                block.SetVector(ConeId,cone);
                block.SetVector(GlassId,glass);
                body.SetPropertyBlock(block);
            }

            // The shader builds the cone from the lamp, so the engine has to be told how big it is.
            void Fit(bool round)
            {
                range=lamp.range;
                angle=Mathf.Clamp(lamp.spotAngle,2,170);
                var scale=lamp.transform.lossyScale;
                transform.localScale=new Vector3(Whole(scale.x),Whole(scale.y),Whole(scale.z));
                float far=range*Deep*1.05f,wide=round || angle>120 ? far : Mathf.Sin(angle*.5f*Mathf.Deg2Rad)*far*1.02f;
                float back=round ? far : 1.6f;
                body.localBounds=new Bounds(new Vector3(0,0,(far-back)*.5f),new Vector3(wide*2,wide*2,far+back));
            }

            static float Whole(float scale) => Mathf.Abs(scale)>1e-4f ? 1/scale : 1;
        }

        // Rings around the axis. xy is the direction to the side, z runs from 0 at the far tip to 1 behind the lamp.
        static Mesh Hull
        {
            get
            {
                if(hull) return hull;
                var points=new Vector3[(Rings+1)*(Sides+1)];
                var faces=new int[Rings*Sides*6];
                for(int r=0,n=0,f=0;r<=Rings;r++)
                    for(int s=0;s<=Sides;s++,n++)
                    {
                        float a=2*Mathf.PI*s/Sides;
                        points[n]=new Vector3(Mathf.Cos(a),Mathf.Sin(a),(float)r/Rings);
                        if(r==Rings || s==Sides) continue;
                        int down=n+Sides+1;
                        faces[f++]=n; faces[f++]=down; faces[f++]=n+1;
                        faces[f++]=n+1; faces[f++]=down; faces[f++]=down+1;
                    }
                hull=new Mesh {name="Beam hull",vertices=points,triangles=faces,hideFlags=HideFlags.DontSave};
                hull.UploadMeshData(true);
                return hull;
            }
        }

        // Drifting patches of mist without a seam: three layers of smooth noise, brought to an even contrast.
        static Texture3D Mist
        {
            get
            {
                if(mist) return mist;
                const int n=32;
                var value=new float[n*n*n];
                var random=new System.Random(5);
                Layer(value,n,3,1,random);
                Layer(value,n,6,.55f,random);
                Layer(value,n,12,.3f,random);
                float sum=0,square=0;
                foreach(float v in value) { sum+=v; square+=v*v; }
                float mean=sum/value.Length,scale=.21f/Mathf.Max(Mathf.Sqrt(square/value.Length-mean*mean),1e-4f);
                for(int i=0;i<value.Length;i++) value[i]=Mathf.Clamp01(.5f+(value[i]-mean)*scale);

                mist=new Texture3D(n,n,n,TextureFormat.R8,true)
                    {name="Mist",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
                for(int size=n,level=0;size>0;size/=2,level++)
                {
                    var bytes=new byte[size*size*size];
                    for(int i=0;i<bytes.Length;i++) bytes[i]=(byte)(value[i]*255+.5f);
                    mist.SetPixelData(bytes,level);
                    if(size>1) value=Half(value,size);
                }
                mist.Apply(false,true);
                return mist;
            }
        }

        // Gradient noise that repeats after the given number of cells.
        static void Layer(float[] value,int n,int cells,float weight,System.Random random)
        {
            var slope=new Vector3[cells*cells*cells];
            for(int i=0;i<slope.Length;i++)
            {
                float z=(float)random.NextDouble()*2-1,a=(float)random.NextDouble()*2*Mathf.PI,r=Mathf.Sqrt(1-z*z);
                slope[i]=new Vector3(r*Mathf.Cos(a),r*Mathf.Sin(a),z);
            }
            float step=(float)cells/n;
            for(int z=0,i=0;z<n;z++)
                for(int y=0;y<n;y++)
                    for(int x=0;x<n;x++,i++)
                    {
                        float px=(x+.5f)*step,py=(y+.5f)*step,pz=(z+.5f)*step;
                        int ix=(int)px,iy=(int)py,iz=(int)pz;
                        px-=ix; py-=iy; pz-=iz;
                        float sx=Ease(px),sy=Ease(py),sz=Ease(pz),sum=0;
                        for(int c=0;c<8;c++)
                        {
                            int a=c&1,b=c>>1&1,d=c>>2;
                            var g=slope[((iz+d)%cells*cells+(iy+b)%cells)*cells+(ix+a)%cells];
                            sum+=(g.x*(px-a)+g.y*(py-b)+g.z*(pz-d))*(a>0 ? sx : 1-sx)*(b>0 ? sy : 1-sy)*(d>0 ? sz : 1-sz);
                        }
                        value[i]+=sum*weight;
                    }
        }

        static float Ease(float t) => t*t*t*(t*(t*6-15)+10);

        static float[] Half(float[] from,int size)
        {
            int half=size/2;
            var to=new float[half*half*half];
            for(int z=0,i=0;z<half;z++)
                for(int y=0;y<half;y++)
                    for(int x=0;x<half;x++,i++)
                    {
                        float sum=0;
                        for(int c=0;c<8;c++) sum+=from[((2*z+(c>>2))*size+2*y+(c>>1&1))*size+2*x+(c&1)];
                        to[i]=sum/8;
                    }
            return to;
        }
    }
}
