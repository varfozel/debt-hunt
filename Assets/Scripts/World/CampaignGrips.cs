using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Where both palms lie on every heavy thing: measured on its true surface, for its box is mostly air. In the space of HeldPose, metres of the
    // thing: the place on the skin, the way into it, and where the fingers go. One pair before the own eye, one on a body, seen by the others.
    // A new heavy thing needs a row here, the self-test asks for it.
    internal static class CampaignGrips
    {
        readonly struct Grips
        {
            internal readonly Vector3 half;
            internal readonly Vector3[] on,into,fingers; // own left, own right, a friend's left, a friend's right
            internal Grips(Vector3 half,Vector3 a,Vector3 ai,Vector3 af,Vector3 b,Vector3 bi,Vector3 bf,Vector3 c,Vector3 ci,Vector3 cf,Vector3 d,Vector3 di,Vector3 df)
            {
                this.half=half;
                on=new[]{a,b,c,d};
                into=new[]{ai,bi,ci,di};
                fingers=new[]{af,bf,cf,df};
            }
        }

        static readonly Dictionary<string,Grips> all=new()
        {
            {"Loot_Bust",new(new(0.156f,0.296f,0.172f),
                new(-.124f,.116f,-.031f),new(.993f,.119f,.000f),new(-.095f,.792f,.603f),
                new(.067f,.131f,-.052f),new(-.938f,.113f,.328f),new(.346f,.230f,.910f),
                new(-.069f,-.297f,.005f),new(.177f,.984f,.000f),new(.486f,-.088f,.869f),
                new(.051f,-.295f,-.005f),new(-.177f,.984f,.000f),new(-.486f,-.088f,.869f))},
            {"Loot_Clock",new(new(0.231f,0.288f,0.152f),
                new(-.220f,.161f,-.065f),new(.944f,.330f,.000f),new(-.080f,.228f,.971f),
                new(.219f,.158f,-.003f),new(-.944f,.330f,.000f),new(.080f,.228f,.971f),
                new(-.086f,-.270f,.039f),new(.177f,.984f,.000f),new(-.018f,.003f,1.000f),
                new(.080f,-.271f,.040f),new(-.177f,.984f,.000f),new(.018f,.003f,1.000f))},
            {"Loot_DrillPress",new(new(0.299f,0.390f,0.143f),
                new(-.232f,.307f,-.024f),new(.938f,.113f,.328f),new(-.123f,-.777f,.618f),
                new(.256f,.305f,-.013f),new(-.938f,.113f,.328f),new(.281f,.801f,.528f),
                new(-.170f,-.347f,.013f),new(.177f,.984f,.000f),new(.051f,-.009f,.999f),
                new(.050f,-.363f,.041f),new(-.170f,.944f,.283f),new(.070f,-.275f,.959f))},
            {"Loot_Generator",new(new(0.327f,0.231f,0.226f),
                new(-.306f,.100f,-.176f),new(.938f,.113f,-.328f),new(.101f,.817f,.568f),
                new(.315f,.105f,-.176f),new(-.938f,.113f,-.328f),new(-.101f,.817f,.568f),
                new(-.139f,-.219f,.041f),new(.177f,.984f,.000f),new(-.018f,.003f,1.000f),
                new(.156f,-.220f,-.059f),new(-.177f,.984f,.000f),new(-.051f,-.009f,.999f))},
            {"Loot_Projector",new(new(0.314f,0.277f,0.169f),
                new(-.261f,.063f,-.079f),new(.643f,-.766f,.000f),new(.600f,.500f,.600f),
                new(.310f,.115f,-.079f),new(-1.000f,.000f,.000f),new(.000f,.200f,.980f),
                new(-.184f,-.270f,.059f),new(.177f,.984f,.000f),new(.486f,-.088f,.869f),
                new(.140f,-.270f,.054f),new(-.177f,.984f,.000f),new(-.486f,-.088f,.869f))},
            {"Loot_Pump",new(new(0.332f,0.219f,0.171f),
                new(-.327f,.087f,-.015f),new(.981f,-.196f,.000f),new(.049f,.245f,.968f),
                new(.262f,.146f,-.017f),new(-.938f,.113f,.328f),new(.123f,-.777f,.618f),
                new(-.243f,-.143f,.021f),new(.177f,.984f,.000f),new(.486f,-.088f,.869f),
                new(.204f,-.144f,.019f),new(-.177f,.984f,.000f),new(-.486f,-.088f,.869f))},
            {"Loot_Register",new(new(0.270f,0.280f,0.204f),
                new(-.229f,.064f,-.008f),new(.993f,.119f,.000f),new(-.095f,.792f,.603f),
                new(.133f,.064f,-.005f),new(-.993f,.119f,.000f),new(.095f,.792f,.603f),
                new(-.267f,-.234f,.071f),new(.993f,.119f,.000f),new(.001f,-.012f,1.000f),
                new(.163f,-.237f,.070f),new(-.993f,.119f,.000f),new(-.001f,-.012f,1.000f))},
            {"Loot_Stove",new(new(0.259f,0.343f,0.201f),
                new(-.227f,.304f,-.129f),new(.981f,-.196f,.000f),new(.049f,.245f,.968f),
                new(.257f,.290f,-.129f),new(-1.000f,.000f,.000f),new(.000f,.245f,.968f),
                new(-.218f,-.218f,.018f),new(.993f,.119f,.000f),new(-.012f,.103f,.995f),
                new(.207f,-.219f,.017f),new(-.993f,.119f,.000f),new(-.033f,-.279f,.960f))},
            {"Loot_Strongbox",new(new(0.389f,0.251f,0.211f),
                new(-.368f,.175f,-.056f),new(.981f,-.196f,.000f),new(.156f,.779f,.608f),
                new(.370f,.175f,.011f),new(-.981f,-.196f,.000f),new(-.156f,.779f,.608f),
                new(-.239f,-.253f,.057f),new(.177f,.984f,.000f),new(.486f,-.088f,.869f),
                new(.239f,-.251f,.058f),new(-.177f,.984f,.000f),new(.018f,.003f,1.000f))},
            {"Loot_Television",new(new(0.270f,0.206f,0.212f),
                new(-.274f,.149f,-.086f),new(.981f,-.196f,.000f),new(.156f,.779f,.608f),
                new(.273f,.157f,-.113f),new(-.981f,-.196f,.000f),new(-.156f,.779f,.608f),
                new(-.224f,-.202f,.058f),new(.177f,.984f,.000f),new(.051f,-.009f,.999f),
                new(.220f,-.203f,.061f),new(-.177f,.984f,.000f),new(-.051f,-.009f,.999f))},
            {"Loot_ToolChest",new(new(0.319f,0.192f,0.160f),
                new(-.311f,.131f,-.010f),new(.981f,-.196f,.000f),new(.156f,.779f,.608f),
                new(.312f,.129f,.011f),new(-.981f,-.196f,.000f),new(-.156f,.779f,.608f),
                new(-.262f,-.191f,.051f),new(.177f,.984f,.000f),new(-.018f,.003f,1.000f),
                new(.255f,-.192f,.051f),new(-.177f,.984f,.000f),new(.018f,.003f,1.000f))},
        };

        internal static bool Known(string kind) => kind!=null && all.ContainsKey(kind);
        // The measure was taken of a thing of this size.
        internal static bool Fits(string kind,Vector3 half) => Known(kind) && (all[kind].half-half).magnitude<.006f;
        static int At(int side,bool own) => (own ? 0 : 2)+(side<0 ? 0 : 1);
        internal static Vector3 Into(string kind,int side,bool own) => all[kind].into[At(side,own)].normalized;
        internal static CampaignLabor.Palm Palm(string kind,int side,bool own,float size)
        {
            var g=all[kind];
            int i=At(side,own);
            return CampaignLabor.Palm.Flat(g.on[i]*size,g.into[i],g.fingers[i],side,.1f);
        }
    }
}
