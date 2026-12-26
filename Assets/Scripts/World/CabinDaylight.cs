using UnityEngine;

namespace DebtHunt.World
{
    // Daylight in the ranger's cabin. Its windows are boarded up from outside, neither sky nor sun gets in by itself. Three spots stand in for
    // the sky, a fourth throws the sun, the moon or a lightning through the bars of a window. All of them only read what the weather has set.
    [DefaultExecutionOrder(900)]
    internal sealed class CabinDaylight : MonoBehaviour
    {
        static readonly int Heat=Shader.PropertyToID("_EmissionColor"),Wet=Shader.PropertyToID("_DhWet");
        static Texture2D bars;
        readonly Light[] sky=new Light[3];
        readonly float[] full=new float[3];
        Light beam;
        Material outlook;
        Color heaven;
        Vector3 last;
        float reach;

        // interior: DH_CABIN_INTERIOR_V01, its origin is that of the cabin.
        internal static void Attach(Transform interior)
        {
            if(interior) interior.gameObject.AddComponent<CabinDaylight>();
        }

        void Awake()
        {
            // A blanket hangs before the fourth window.
            sky[0]=Lamp("Sky in the left window",new Vector3(-2.8f,1.95f,0),new Vector3(-1,.85f,.45f),13);
            sky[1]=Lamp("Sky in the right window",new Vector3(2.8f,1.95f,0),new Vector3(1,.85f,.45f),13);
            sky[2]=Lamp("Sky in the front window",new Vector3(2.02f,1.95f,-2.2f),new Vector3(1.7f,.95f,-.4f),10.4f);
            for(int i=0;i<sky.Length;i++) full[i]=sky[i].intensity;
            beam=Lamp("Sun through the bars",Vector3.zero,Vector3.down,0);
            beam.cookie=Bars;
            beam.enabled=false;
            // All panes share one material. They get a copy of it that may change.
            foreach(var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                var list=r.sharedMaterials;
                bool any=false;
                for(int i=0;i<list.Length;i++)
                {
                    if(!list[i] || list[i].name!="DH_CABIN_GLASS") continue;
                    if(!outlook) outlook=new Material(list[i]);
                    list[i]=outlook;
                    any=true;
                }
                if(any) r.sharedMaterials=list;
            }
        }

        void OnDestroy()
        {
            if(outlook) Destroy(outlook);
        }

        Light Lamp(string title,Vector3 at,Vector3 to,float power)
        {
            var light=new GameObject(title).AddComponent<Light>();
            light.transform.SetParent(transform,false);
            light.transform.localPosition=at;
            light.transform.localRotation=Quaternion.LookRotation(to-at,Vector3.forward);
            light.type=LightType.Spot;
            light.spotAngle=160;
            light.innerSpotAngle=60;
            light.range=8;
            light.intensity=power;
            // No shadows, the atlas belongs to the flashlight.
            light.shadows=LightShadows.None;
            return light;
        }

        void LateUpdate()
        {
            if(RenderSettings.ambientSkyColor!=heaven)
            {
                heaven=RenderSettings.ambientSkyColor;
                // At night the lamps burn and the sky is only a cold rest in the corners.
                var pale=heaven*Mathf.Min(1,.35f+heaven.maxColorComponent*1.1f);
                foreach(var light in sky) light.color=pale;
                // By day a pane shows the forest, at night it is all but black.
                var far=RenderSettings.fogColor.linear;
                if(outlook) outlook.SetColor(Heat,far*Mathf.Min(1.4f,far.maxColorComponent*4));
            }
            // A window has a size, a spot has none: the hands of whoever stands right before one would burn white. So he takes the light away, as he does in truth.
            var eye=Camera.main;
            for(int i=0;i<sky.Length;i++)
                sky[i].intensity=full[i]*(eye ? Mathf.Lerp(.17f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,2.3f,Vector3.Distance(eye.transform.position,sky[i].transform.position)))) : 1);
            Shine();
        }

        void Shine()
        {
            var sun=RenderSettings.sun;
            var d=sun && sun.enabled ? transform.InverseTransformDirection(sun.transform.forward) : Vector3.zero;
            // It comes in on the left or on the right, not through a window that it only grazes and not out of a closed sky.
            float open=Mathf.InverseLerp(.15f,.4f,Mathf.Abs(d.x))*(1-Shader.GetGlobalVector(Wet).w);
            bool on=open>0 && d.y<-.03f;
            if(beam.enabled!=on) beam.enabled=on;
            if(!on) return;

            // Where it lands: on the table, on the floor or low on a wall. Behind that the light ends, it has no shadow to end it.
            var from=new Vector3(d.x<0 ? 2.85f : -2.85f,1.72f,0);
            float way=(from.y-.73f)/-d.y;
            var top=from+d*way;
            if(top.x<-2.52f || top.x>-1.09f || top.z<-1.12f || top.z>-.35f) way=(from.y-.02f)/-d.y;
            if(Mathf.Abs(d.z)>.01f) way=Mathf.Min(way,2.45f/Mathf.Abs(d.z));
            way=Mathf.Min(way,5.9f/Mathf.Abs(d.x));
            // The sun creeps and so does its patch, only lightning jumps.
            reach=Vector3.Dot(d,last)<.99f ? way : Mathf.MoveTowards(reach,way,Time.deltaTime*.3f);
            last=d;

            beam.transform.localPosition=from;
            beam.transform.localRotation=Quaternion.LookRotation(d);
            beam.range=reach*1.35f;
            beam.spotAngle=2*Mathf.Rad2Deg*Mathf.Atan(.63f/reach);
            beam.innerSpotAngle=beam.spotAngle*.97f;
            beam.color=sun.color;
            beam.intensity=sun.intensity*open*reach*reach*1.6f;
        }

        // Six panes as the sun draws them on a floor: soft bars, uneven glass.
        static Texture2D Bars
        {
            get
            {
                if(bars) return bars;
                const int n=128;
                bars=new Texture2D(n,n,TextureFormat.RGBA32,false,true) {name="Bars",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                var pixels=new Color32[n*n];
                for(int y=0;y<n;y++)
                    for(int x=0;x<n;x++)
                    {
                        // The window fills two thirds of the picture, the round edge of the cone stays clear of its corners.
                        float u=((x+.5f)/n*2-1)*1.5f,v=((y+.5f)/n*2-1)*1.5f;
                        byte light=(byte)(255*Pane(u*1.5f+1.5f,3)*Pane(v+1,2)*Mathf.Clamp01(.62f+.5f*Mathf.PerlinNoise(u*2.3f+7,v*2.3f+2)));
                        pixels[y*n+x]=new Color32(light,light,light,255);
                    }
                bars.SetPixels32(pixels);
                bars.Apply(false,true);
                return bars;
            }
        }

        // s runs along a row of panes, each of them one long. Nothing on the bars, soft beside them.
        static float Pane(float s,int count) =>
            s<=0 || s>=count ? 0 : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,.15f,Mathf.Abs(s-Mathf.Round(s))));
    }
}
