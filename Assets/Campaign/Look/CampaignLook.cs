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
            light=new Color(1,.73f,.52f),power=1.7f,sky=new Color(.47f,.525f,.645f),equator=new Color(.46f,.43f,.42f),
            ground=new Color(.25f,.212f,.182f),mirror=.6f,fog=new Color(.62f,.57f,.55f),density=.0125f,
            zenith=new Color(.25f,.35f,.5f),horizon=new Color(.74f,.62f,.56f),haze=.06f,cloud=new Color(.9f,.7f,.6f),
            shade=new Color(.46f,.45f,.52f),cover=.5f,glow=new Color(1.2f,.62f,.34f),tight=12,band=new Color(.75f,.36f,.24f),
            bandHeight=.13f,moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.15f,contrast=0,saturation=2
        };
        public Hour day=new Hour
        {
            light=new Color(1,.9f,.72f),power=3,sky=new Color(.585f,.64f,.705f),equator=new Color(.55f,.59f,.61f),
            ground=new Color(.35f,.325f,.27f),mirror=.75f,fog=new Color(.585f,.66f,.71f),density=.0045f,
            zenith=new Color(.27f,.42f,.6f),horizon=new Color(.64f,.72f,.78f),haze=.035f,cloud=new Color(.9f,.91f,.91f),
            shade=new Color(.63f,.68f,.74f),cover=.47f,glow=new Color(1,.74f,.46f),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=0,contrast=3,saturation=6
        };
        public Hour golden=new Hour
        {
            light=new Color(1,.66f,.37f),power=2.3f,sky=new Color(.51f,.55f,.665f),equator=new Color(.54f,.475f,.435f),
            ground=new Color(.32f,.25f,.19f),mirror=.65f,fog=new Color(.7f,.56f,.44f),density=.0085f,
            zenith=new Color(.27f,.36f,.5f),horizon=new Color(.8f,.62f,.47f),haze=.05f,cloud=new Color(.98f,.7f,.5f),
            shade=new Color(.49f,.44f,.48f),cover=.52f,glow=new Color(1.5f,.75f,.28f),tight=14,band=new Color(.9f,.42f,.14f),
            bandHeight=.12f,moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.1f,contrast=0,saturation=4
        };
        public Hour blue=new Hour
        {
            light=new Color(1,.6f,.4f),power=0,sky=new Color(.39f,.455f,.585f),equator=new Color(.355f,.39f,.48f),
            ground=new Color(.22f,.215f,.235f),mirror=.36f,fog=new Color(.225f,.26f,.335f),density=.0115f,
            zenith=new Color(.1f,.154f,.283f),horizon=new Color(.341f,.332f,.397f),haze=.055f,cloud=new Color(.423f,.376f,.441f),
            shade=new Color(.22f,.238f,.33f),cover=.5f,glow=new Color(0,0,0),tight=9,band=new Color(.65f,.26f,.11f),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=.25f,exposure=.85f,contrast=0,saturation=0
        };
        public Hour night=new Hour
        {
            light=new Color(.62f,.77f,1),power=.34f,sky=new Color(.213f,.277f,.373f),equator=new Color(.2f,.253f,.327f),
            ground=new Color(.134f,.15f,.175f),mirror=.22f,fog=new Color(.1f,.137f,.185f),density=.0168f,
            zenith=new Color(.03f,.05f,.095f),horizon=new Color(.115f,.155f,.215f),haze=.06f,cloud=new Color(.145f,.185f,.25f),
            shade=new Color(.07f,.093f,.135f),cover=.5f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(.95f,.98f,1.05f),moonSize=.021f,phase=.8f,stars=1,exposure=.8f,contrast=4,saturation=-14
        };
        public Hour fullMoon=new Hour
        {
            light=new Color(.72f,.84f,1),power=.52f,sky=new Color(.235f,.305f,.405f),equator=new Color(.215f,.275f,.36f),
            ground=new Color(.145f,.16f,.185f),mirror=.32f,fog=new Color(.145f,.195f,.26f),density=.0115f,
            zenith=new Color(.045f,.075f,.14f),horizon=new Color(.16f,.215f,.29f),haze=.045f,cloud=new Color(.26f,.32f,.42f),
            shade=new Color(.11f,.145f,.205f),cover=.36f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(1.35f,1.38f,1.42f),moonSize=.036f,phase=1,stars=.22f,exposure=.55f,contrast=4,saturation=-24
        };
        public Hour stormDay=new Hour
        {
            light=new Color(.8f,.87f,.93f),power=.38f,sky=new Color(.405f,.455f,.505f),equator=new Color(.357f,.39f,.42f),
            ground=new Color(.2f,.2f,.19f),mirror=.75f,fog=new Color(.42f,.475f,.51f),density=.0125f,
            zenith=new Color(.29f,.34f,.39f),horizon=new Color(.46f,.51f,.545f),haze=.3f,cloud=new Color(.5f,.545f,.58f),
            shade=new Color(.225f,.265f,.31f),cover=.97f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.28f,contrast=5,saturation=-10
        };
        public Hour stormNight=new Hour
        {
            light=new Color(.55f,.7f,.95f),power=.07f,sky=new Color(.2f,.255f,.335f),equator=new Color(.18f,.228f,.295f),
            ground=new Color(.12f,.135f,.158f),mirror=.22f,fog=new Color(.105f,.14f,.185f),density=.03f,
            zenith=new Color(.05f,.07f,.1f),horizon=new Color(.1f,.135f,.18f),haze=.9f,cloud=new Color(.105f,.138f,.18f),
            shade=new Color(.068f,.092f,.125f),cover=.98f,glow=new Color(0,0,0),tight=9,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=.76f,contrast=4,saturation=-16
        };
        public Hour mistDay=new Hour
        {
            light=new Color(1,.95f,.88f),power=.55f,sky=new Color(.53f,.581f,.62f),equator=new Color(.487f,.525f,.548f),
            ground=new Color(.307f,.307f,.29f),mirror=.6f,fog=new Color(.58f,.635f,.655f),density=.03f,
            zenith=new Color(.47f,.53f,.57f),horizon=new Color(.6f,.655f,.68f),haze=.9f,cloud=new Color(.66f,.7f,.72f),
            shade=new Color(.5f,.55f,.58f),cover=.85f,glow=new Color(.5f,.45f,.36f),tight=5,band=new Color(0,0,0),bandHeight=.1f,
            moon=new Color(0,0,0),moonSize=0,phase=0,stars=0,exposure=0,contrast=0,saturation=-8
        };
        public Hour mistNight=new Hour
        {
            light=new Color(.62f,.77f,1),power=.13f,sky=new Color(.195f,.25f,.33f),equator=new Color(.18f,.228f,.295f),
            ground=new Color(.122f,.137f,.16f),mirror=.2f,fog=new Color(.125f,.163f,.21f),density=.048f,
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
        [Tooltip("Tint of all needles, 1 is the colour of the picture")] [ColorUsage(false,true)] public Color needles=new Color(1,1,1);
        [Tooltip("Tint of the meadow, blades and ground alike, 1 is the colour of the picture")] [ColorUsage(false,true)] public Color grass=new Color(1,1,1);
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
