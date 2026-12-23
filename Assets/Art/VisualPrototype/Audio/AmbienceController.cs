using UnityEngine;

namespace DebtHunt.Sound
{
    public sealed class AmbienceController : MonoBehaviour
    {
        public AudioManager manager;
        public AudioSource breeze,canopy;
        public AudioLowPassFilter[] filters;
        public AudioSource[] pool;
        public AudioClip[] birds,distant;
        public AudioClip branch;
        public float storm;
        readonly System.Random random=new();
        readonly float[] next=new float[3];
        readonly float[] gain=new float[3];
        readonly AudioClip[] previous=new AudioClip[3];
        float gap,phase,lastFilter=-1;
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        void OnEnable()
        {
            phase=Range(0,100);
            foreach(var bed in new[]{breeze,canopy})
            {
                bed.volume=0;
                bed.time=Range(0,bed.clip.length*.91f);
                bed.Play();
            }
            next[0]=Range(4,11); next[1]=Range(14,30); next[2]=Range(22,45);
        }

        void OnDisable()
        {
            breeze.Stop(); canopy.Stop();
            foreach(var voice in pool) voice.Stop();
        }

        void Update()
        {
            if(!manager.listener || !manager.listener.isActiveAndEnabled) return;
            float dt=Time.deltaTime;
            float indoor=manager.Indoors;
            float t=Time.time+phase;
            float gust=Mathf.PerlinNoise(t*.062f,.42f);
            var step=1-Mathf.Exp(-dt*1.35f);
            breeze.volume=Mathf.Lerp(breeze.volume,(.12f+.09f*gust+.19f*storm)*Mathf.Lerp(1,.21f,indoor),step);
            canopy.volume=Mathf.Lerp(canopy.volume,(.19f+.12f*Mathf.PerlinNoise(.85f,t*.097f))*Mathf.Lerp(1,.28f,indoor),step);
            if(Mathf.Abs(lastFilter-indoor)>.012f)
            {
                lastFilter=indoor;
                foreach(var f in filters) f.cutoffFrequency=Mathf.Lerp(15200,1850,indoor);
            }
            gap-=dt;
            for(int i=0;i<pool.Length;i++)
            {
                var source=pool[i];
                next[i]-=dt;
                if(source.isPlaying) source.volume=gain[i]*Mathf.Lerp(1,.23f,indoor);
                if(next[i]>0 || gap>0 || source.isPlaying) continue;
                if(i==0 && (storm>.45f || (DayNightCycle.Active && DayNightCycle.Active.IsNight))) continue;
                var choices=i==0?birds:distant;
                int j=random.Next(choices.Length);
                if(choices[j]==previous[i]) j=(j+1)%choices.Length;
                source.clip=previous[i]=i==1?branch:choices[j];
                float angle=Range(0,Mathf.PI*2);
                float radius=i==2?Range(24,35):Range(7,16);
                var p=manager.listener.transform.position+new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);
                source.transform.position=p+Vector3.up*Range(2,7);
                source.pitch=i==2?Range(.74f,.93f):Range(.89f,1.1f);
                gain[i]=(i==0 ? .35f : i==1 ? .22f : .21f)*Range(.76f,1);
                source.volume=gain[i]*Mathf.Lerp(1,.23f,indoor);
                source.Play();
                gap=source.clip.length/source.pitch+Range(1.8f,5);
                next[i]=i==0?Range(10,26):i==1?Range(31,69):Range(42,88);
            }
        }
    }
}
