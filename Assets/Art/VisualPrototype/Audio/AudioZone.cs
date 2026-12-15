using UnityEngine;

namespace DebtHunt.Sound
{
    public sealed class AudioZone : MonoBehaviour
    {
        public Vector3 center=new Vector3(0,1.75f,0);
        public Vector3 size=new Vector3(6.85f,3.6f,5.56f);
        [Min(.05f)] public float blend=.65f;

        public float Weight(Vector3 position)
        {
            var p=transform.InverseTransformPoint(position)-center;
            var h=size*.5f;
            float edge=Mathf.Min(h.y-Mathf.Abs(p.y),Mathf.Min(h.x-Mathf.Abs(p.x),h.z-Mathf.Abs(p.z)));
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(-blend,blend,edge));
        }
    }
}
