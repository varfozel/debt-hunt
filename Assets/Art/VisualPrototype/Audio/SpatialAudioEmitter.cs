using UnityEngine;

namespace DebtHunt.Sound
{
    public sealed class SpatialAudioEmitter : MonoBehaviour
    {
        public AudioManager manager;
        public AudioSource source;
        public Light fireLight;
        public BaseGenerator generator;
        public bool running;
        public bool outside;
        [Range(0,1)] public float gain=.5f;
        public void SetRunning(bool value)=>running=value;

        void Update()
        {
            // Standalone props use the local switch. A bound physical device takes precedence.
            bool active=generator ? generator.isActiveAndEnabled && generator.IsRunning :
                running && (!fireLight || (fireLight.isActiveAndEnabled && fireLight.intensity>0));
            float proximity=outside ? 1-manager.Indoors : manager.Indoors;
            float volume=active ? gain*Mathf.Lerp(.28f,1,proximity) : 0;
            if(active && !source.isPlaying) source.Play();
            source.volume=Mathf.MoveTowards(source.volume,volume,Time.deltaTime*1.3f);
            if(!active && source.volume==0 && source.isPlaying) source.Stop();
        }

        void OnDisable()
        {
            source.Stop();
            source.volume=0;
        }
    }
}
