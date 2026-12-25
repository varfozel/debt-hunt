using System;
using UnityEngine;

namespace DebtHunt.World
{
    // How the forest looks at every hour and in every weather. Edit the asset CampaignLook in Resources while the game runs:
    // it is read every frame, and an asset keeps what was changed in play mode.
    public sealed class CampaignLook : ScriptableObject
    {
        [Serializable]
        public struct Hour
        {
            [Header("Sun or moon")] public Color light;
            [Range(0,6)] public float power;
            [Header("Light from all sides")] public Color sky;
            public Color equator,ground;
            [Tooltip("Reflections of the sky")] [Range(0,1.5f)] public float mirror;
            [Header("Fog")] public Color fog;
            [Range(0,.1f)] public float density;
            [Header("Sky")] public Color zenith;
            public Color horizon;
            [Tooltip("How high the fog of the horizon climbs. Too little of it, and far trees are paler than the sky behind them")] [Range(0,1.6f)] public float haze;
            public Color cloud,shade;
            [Range(0,1)] public float cover;
            [Tooltip("Around the sun")] [ColorUsage(false,true)] public Color glow;
            [Range(1,30)] public float tight;
            [Tooltip("The burning strip above the horizon where the sun is")] [ColorUsage(false,true)] public Color band;
            [Range(.02f,.4f)] public float bandHeight;
            [Header("Moon and stars")] [ColorUsage(false,true)] public Color moon;
            [Tooltip("Radius in radians, the real one is .0045")] [Range(0,.08f)] public float moonSize;
            [Range(0,1)] public float phase,stars;
            [Header("Eye")] [Range(-3,3)] public float exposure;
            [Range(-60,60)] public float contrast,saturation;
        }

        // Written by a script from the table of the preview renders, change them there or in the asset.
        // <hours>
        public Hour dawn=new Hour
        {
            light=new Color(1,.73f,.52f),power=1.7f,sky=new Color(.41f,.46f,.57f),equator=new Color(.4f,.37f,.36f),
            ground=new Color(.19f,.16f,.135f),mirror=.6f,fog=new Color(.62f,.57f,.55f),density=.0125f,
            zenith=new Color(.25f,.35f,.5f),horizon=new Color(.74f,.62f,.56f),haze=.06f,cloud=new Color(.9f,.7f,.6f),
            shade=new Color(.35f,.37f,.46f),cover=.5f,glow=new Color(1.2f,.62f,.34f),tight=12,band=new Color(.75f,.36f,.24f),
            bandHeight=.13f,moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.15f,contrast=0,saturation=2
        };
        public Hour day=new Hour
        {
            light=new Color(1,.93f,.81f),power=2.1f,sky=new Color(.52f,.57f,.625f),equator=new Color(.47f,.505f,.52f),
            ground=new Color(.29f,.27f,.23f),mirror=.75f,fog=new Color(.6f,.67f,.7f),density=.005f,
            zenith=new Color(.33f,.45f,.57f),horizon=new Color(.63f,.7f,.74f),haze=.04f,cloud=new Color(.8f,.83f,.85f),
            shade=new Color(.46f,.51f,.56f),cover=.6f,glow=new Color(.9f,.72f,.48f),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.05f,contrast=0,saturation=0
        };
        public Hour golden=new Hour
        {
            light=new Color(1,.66f,.37f),power=2.3f,sky=new Color(.44f,.475f,.58f),equator=new Color(.46f,.405f,.37f),
            ground=new Color(.25f,.195f,.145f),mirror=.65f,fog=new Color(.7f,.56f,.44f),density=.0085f,
            zenith=new Color(.27f,.36f,.5f),horizon=new Color(.8f,.62f,.47f),haze=.05f,cloud=new Color(.98f,.7f,.5f),
            shade=new Color(.38f,.37f,.44f),cover=.52f,glow=new Color(1.5f,.75f,.28f),tight=14,band=new Color(.9f,.42f,.14f),
            bandHeight=.12f,moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.1f,contrast=0,saturation=4
        };
        public Hour blue=new Hour
        {
            light=new Color(1,.6f,.4f),power=0,sky=new Color(.27f,.345f,.47f),equator=new Color(.235f,.28f,.37f),
            ground=new Color(.1f,.11f,.135f),mirror=.4f,fog=new Color(.27f,.32f,.41f),density=.015f,zenith=new Color(.1f,.16f,.3f),
            horizon=new Color(.38f,.37f,.44f),haze=.055f,cloud=new Color(.42f,.38f,.46f),shade=new Color(.15f,.19f,.29f),cover=.5f,
            glow=new Color(0,0,0),tight=9,band=new Color(.75f,.3f,.13f),bandHeight=.1f,moon=new Color(0,0,0),moonSize=0,phase=0,
            stars=.25f,exposure=.45f,contrast=0,saturation=0
        };
        public Hour night=new Hour
        {
            light=new Color(.62f,.77f,1),power=.24f,sky=new Color(.175f,.23f,.315f),equator=new Color(.135f,.175f,.235f),
            ground=new Color(.07f,.08f,.1f),mirror=.22f,fog=new Color(.115f,.155f,.205f),density=.026f,
            zenith=new Color(.03f,.05f,.095f),horizon=new Color(.115f,.155f,.215f),haze=.06f,cloud=new Color(.2f,.25f,.33f),
            shade=new Color(.045f,.062f,.098f),cover=.5f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(.95f,.98f,1.05f),moonSize=.021f,phase=.8f,stars=1,exposure=.7f,contrast=4,saturation=-14
        };
        public Hour fullMoon=new Hour
        {
            light=new Color(.72f,.84f,1),power=.52f,sky=new Color(.215f,.28f,.375f),equator=new Color(.165f,.21f,.28f),
            ground=new Color(.085f,.095f,.115f),mirror=.32f,fog=new Color(.145f,.195f,.26f),density=.0145f,
            zenith=new Color(.045f,.075f,.14f),horizon=new Color(.16f,.215f,.29f),haze=.045f,cloud=new Color(.34f,.41f,.52f),
            shade=new Color(.07f,.095f,.145f),cover=.36f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(1.35f,1.38f,1.42f),moonSize=.036f,phase=1,stars=.22f,exposure=.5f,contrast=4,saturation=-24
        };
        public Hour stormDay=new Hour
        {
            light=new Color(.8f,.87f,.93f),power=.38f,sky=new Color(.345f,.39f,.435f),equator=new Color(.29f,.32f,.345f),
            ground=new Color(.15f,.15f,.14f),mirror=.75f,fog=new Color(.42f,.475f,.51f),density=.0125f,
            zenith=new Color(.29f,.34f,.39f),horizon=new Color(.46f,.51f,.545f),haze=.3f,cloud=new Color(.5f,.545f,.58f),
            shade=new Color(.225f,.265f,.31f),cover=.97f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.28f,contrast=5,saturation=-10
        };
        public Hour stormNight=new Hour
        {
            light=new Color(.55f,.7f,.95f),power=.07f,sky=new Color(.165f,.215f,.285f),equator=new Color(.13f,.167f,.22f),
            ground=new Color(.065f,.073f,.09f),mirror=.22f,fog=new Color(.105f,.14f,.185f),density=.03f,
            zenith=new Color(.05f,.07f,.1f),horizon=new Color(.1f,.135f,.18f),haze=.9f,cloud=new Color(.11f,.145f,.19f),
            shade=new Color(.06f,.082f,.112f),cover=.98f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.76f,contrast=4,saturation=-16
        };
        public Hour mistDay=new Hour
        {
            light=new Color(1,.95f,.88f),power=.55f,sky=new Color(.47f,.515f,.55f),equator=new Color(.43f,.465f,.485f),
            ground=new Color(.25f,.25f,.235f),mirror=.6f,fog=new Color(.58f,.635f,.655f),density=.03f,
            zenith=new Color(.47f,.53f,.57f),horizon=new Color(.6f,.655f,.68f),haze=.9f,cloud=new Color(.66f,.7f,.72f),
            shade=new Color(.5f,.55f,.58f),cover=.85f,glow=new Color(.5f,.45f,.36f),tight=5,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=0,contrast=0,saturation=-8
        };
        public Hour mistNight=new Hour
        {
            light=new Color(.62f,.77f,1),power=.13f,sky=new Color(.165f,.215f,.285f),equator=new Color(.135f,.175f,.23f),
            ground=new Color(.08f,.09f,.11f),mirror=.2f,fog=new Color(.125f,.163f,.21f),density=.048f,
            zenith=new Color(.09f,.12f,.16f),horizon=new Color(.12f,.157f,.205f),haze=1.3f,cloud=new Color(.13f,.17f,.22f),
            shade=new Color(.085f,.112f,.148f),cover=.8f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(.5f,.52f,.56f),moonSize=.021f,phase=.8f,stars=0,exposure=.7f,contrast=2,saturation=-16
        };
        // </hours>

        [Header("Air")]
        [Tooltip("Fog in the campaign where fog never lifts: sight about 30 m")] [Range(.02f,.1f)] public float fogWorld=.055f;
        [Tooltip("Share of the fog that is left on the watch tower")] [Range(.1f,1)] public float towerFog=.45f;
        [Tooltip("Brightness of the forest in a flash")] [Range(0,4)] public float lightning=1.5f;
        [Tooltip("Drops per second in a full storm")] [Range(0,3000)] public float rain=1250;
        [Tooltip("Splashes per second in a full storm")] [Range(0,1500)] public float splashes=420;
        [Tooltip("Banks of mist around the player at most")] [Range(0,40)] public float mistCards=18;
        [Tooltip("Strength of one bank of mist")] [Range(0,1)] public float mistCard=.55f;
        [Header("Clearings, read when a campaign starts")]
        [Tooltip("How dense the grass around houses and camps is")] [Range(0,1.5f)] public float meadow=1;
        [Range(.4f,1.8f)] public float meadowHeight=1;
        [Header("Cabin")]
        [Tooltip("Share of the sky's light that comes in through windows and door")] [Range(0,1)] public float indoorSky=.30f;
        [Tooltip("What boards and floor throw back from the lamps")] [Range(0,.1f)] public float hearth=.020f;
        [Header("Eye")]
        [Tooltip("Steps of exposure the eye closes at night when one's own flashlight lies on something four metres away. Twice as many at two metres")] [Range(-1,0)] public float dazzle=-.40f;
        [Range(0,1)] public float vignette=.22f;
        [Range(0,2)] public float bloom=.30f;
        [Range(0,2)] public float bloomFrom=.95f;
        [Range(0,1)] public float bloomSpread=.62f;
        [Range(0,1)] public float grain=.16f;
        [Tooltip("Stops by which the eye opens inside the cabin by day")] [Range(0,2)] public float roomEye=.6f;
        [Header("Forest, judged on the screen")]
        [Tooltip("Tint of all needles")] public Color needles=new Color(1,1,1);
        [Tooltip("Tint of the meadow, blades and ground alike")] public Color grass=new Color(1,1,1);
        [Tooltip("Light that shines through needles and blades")] [Range(0,3)] public float through=1;
        [Tooltip("Sun that is left on the far side of a crown behind the end of the shadows")] [Range(0,1)] public float crownShade=.05f;
        [Tooltip("How much the painted moss on roofs, logs and stones is darkened")] [Range(0,1)] public float mossDark=1;
        public Material splash,veil,flame;

        static CampaignLook active;
        internal static CampaignLook Active
        {
            get
            {
                if(active) return active;
                active=Resources.Load<CampaignLook>("CampaignLook");
                if(!active)
                {
                    Debug.LogWarning("CampaignLook is missing in Resources, the numbers of the code are used.");
                    active=CreateInstance<CampaignLook>();
                }
                return active;
            }
        }

        internal static Hour Mix(in Hour a,in Hour b,float t)
        {
            if(t<=0) return a;
            if(t>=1) return b;
            // A moon does not grow, it only fades: size and phase come from the side that has one.
            bool first=a.moonSize>=b.moonSize;
            return new Hour
            {
                light=Color.Lerp(a.light,b.light,t),power=Mathf.Lerp(a.power,b.power,t),
                sky=Color.Lerp(a.sky,b.sky,t),equator=Color.Lerp(a.equator,b.equator,t),ground=Color.Lerp(a.ground,b.ground,t),
                mirror=Mathf.Lerp(a.mirror,b.mirror,t),
                fog=Color.Lerp(a.fog,b.fog,t),density=Mathf.Lerp(a.density,b.density,t),
                zenith=Color.Lerp(a.zenith,b.zenith,t),horizon=Color.Lerp(a.horizon,b.horizon,t),haze=Mathf.Lerp(a.haze,b.haze,t),
                cloud=Color.Lerp(a.cloud,b.cloud,t),shade=Color.Lerp(a.shade,b.shade,t),cover=Mathf.Lerp(a.cover,b.cover,t),
                glow=Color.Lerp(a.glow,b.glow,t),tight=Mathf.Lerp(a.tight,b.tight,t),
                band=Color.Lerp(a.band,b.band,t),bandHeight=Mathf.Lerp(a.bandHeight,b.bandHeight,t),
                moon=Color.Lerp(a.moon,b.moon,t),moonSize=first ? a.moonSize : b.moonSize,phase=first ? a.phase : b.phase,
                stars=Mathf.Lerp(a.stars,b.stars,t),
                exposure=Mathf.Lerp(a.exposure,b.exposure,t),contrast=Mathf.Lerp(a.contrast,b.contrast,t),
                saturation=Mathf.Lerp(a.saturation,b.saturation,t)
            };
        }
    }
}
