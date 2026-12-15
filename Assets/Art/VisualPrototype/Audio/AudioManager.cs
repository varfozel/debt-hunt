using UnityEngine;
using UnityEngine.Audio;

namespace DebtHunt.Sound
{
    // One per generated world. A future network spawn can bind only its local listener.
    public sealed class AudioManager : MonoBehaviour
    {
        public AudioMixer mixer;
        public AudioZone cabin;
        public AudioListener listener;
        public PlayerController player;
        public float Indoors { get; private set; }
        public enum Bus { Master, Ambience, SFX, Player, Music }

        public void Bind(PlayerController localPlayer, AudioListener localListener)
        {
            player=localPlayer;
            listener=localListener;
        }

        public bool SetVolume(Bus bus,float linear)
        {
            float db=20f*Mathf.Log10(Mathf.Clamp(linear,.0001f,1f));
            return mixer && mixer.SetFloat(bus+"Volume",db);
        }

        void LateUpdate()
        {
            if(!listener || !listener.isActiveAndEnabled) return;
            float target=cabin && cabin.isActiveAndEnabled ? cabin.Weight(listener.transform.position) : 0f;
            Indoors=Mathf.Lerp(Indoors,target,1f-Mathf.Exp(-4.8f*Time.deltaTime));
        }
    }
}
