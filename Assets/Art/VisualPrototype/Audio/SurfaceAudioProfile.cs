using UnityEngine;

namespace DebtHunt.Sound
{
    [CreateAssetMenu(menuName="Debt Hunt/Surface Audio Profile")]
    public sealed class SurfaceAudioProfile : ScriptableObject
    {
        public AudioClip[] clips;
        [Range(0,1)] public float gain=.65f;
        public Vector2 pitch=new Vector2(.94f,1.065f);

        public AudioClip Pick(System.Random random,AudioClip previous)
        {
            if(clips==null || clips.Length==0) return null;
            int start=random.Next(clips.Length);
            for(int i=0;i<clips.Length;i++)
            {
                var clip=clips[(start+i)%clips.Length];
                if(clip && clip!=previous) return clip;
            }
            return null;
        }
    }
}
