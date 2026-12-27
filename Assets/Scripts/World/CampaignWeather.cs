using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Hour=DebtHunt.World.CampaignLook.Hour;

namespace DebtHunt.World
{
    // Light, sky, fog and weather of the campaign. The clock writes a simple light of its own in Update, this is laid over it
    // in LateUpdate, also while the game is paused. What is random comes from the seed and the shared clock, so everybody
    // stands in the same rain and sees the same lightning. All numbers of the picture are in the asset CampaignLook.
    [DefaultExecutionOrder(220)]
    internal sealed class CampaignWeather : MonoBehaviour
    {
        internal float Storm,Mist;

        // Names of Weather.hlsl and Overcast.shader.
        static readonly int Wet=Id("_DhWet"),Wind=Id("_DhWind"),Home=Id("_DhHome"),Shelter=Id("_DhShelter"),Hearth=Id("_DhHearth"),
            Zenith=Id("_DhZenith"),Horizon=Id("_DhHorizon"),Cloud=Id("_DhCloud"),Shade=Id("_DhShade"),Glow=Id("_DhGlow"),SunDir=Id("_DhSunDir"),
            Band=Id("_DhBand"),MoonDir=Id("_DhMoonDir"),Moon=Id("_DhMoon"),Stars=Id("_DhStars"),Flash=Id("_DhFlash"),
            Tune=Id("_DhTune"),Needles=Id("_DhNeedles"),Meadow=Id("_DhMeadow");
        static int Id(string name) => Shader.PropertyToID(name);

        CampaignState state;
        CampaignScenery scenery;
        CampaignLook look;
        ForestMap map;
        ForestYard yards;
        ForestAir air;
        ForestEye eyes;
        Light sun;
        Light[] lamps;
        Matrix4x4 room;
        float yaw,high,soaked,pools,blow,drift,wood;
        Vector4 soil;       // what the ground was told last about water
        MaterialPropertyBlock floor;

        // Under dense crowns by day: steps by which the eye opens, and how much more light comes from the sky, from the side and from
        // moss and grass below. Judged on the screen: a table seven metres ahead has to be seen, and it is still a wood under a heavy sky.
        const float WoodEye=.80f,WoodSky=.10f,WoodSide=.14f,WoodGround=.34f;

        const float Puffs=9;                                // seconds of one gust
        static float puff;
        internal static float Breeze { get; private set; }
        internal static void Puff() => puff=1;

        internal void Setup(CampaignState campaign,CampaignScenery forest)
        {
            puff=Breeze=0;
            state=campaign;
            scenery=forest;
            look=CampaignLook.Active;
            sun=RenderSettings.sun;
            if(sun) yaw=sun.transform.eulerAngles.y;
            // The far picture of a terrain knows neither moss nor wet ground, so no tile may switch to it.
            foreach(var tile in state.Grid.chunks)
                if(tile && tile.surface) tile.surface.basemapDistance=2000;
            map=new ForestMap(state.Grid);
            yards=new ForestYard(state.Grid,scenery,look);
            air=new ForestAir(transform,scenery,state.Grid,map,look);
            eyes=new ForestEye(transform);
            // Where the sky never clears, it does not begin with a clear minute.
            if(state.World==WorldCondition.Downpour) Storm=soaked=pools=1;
            if(state.World==WorldCondition.Fog) Mist=1;
            // The room of the cabin becomes a box from -1 to 1, the shaders ask only whether a point is in it.
            room=(state.Home.transform.localToWorldMatrix*Matrix4x4.TRS(new Vector3(0,1.7f,0),Quaternion.identity,new Vector3(3.25f,1.95f,2.65f))).inverse;
            Shader.SetGlobalMatrix(Home,room);
            // Lamps hang on their props already, see CampaignScenery.Effects. The one on the porch and the camp fire are outside.
            // The fire in the stove may be a spot, daylight in the windows is one, too, and does not count.
            lamps=System.Array.FindAll(state.Home.GetComponentsInChildren<Light>(true),l=>
            {
                if(l.type!=LightType.Point && l.name!="Lamp light") return false;
                var q=state.Home.transform.InverseTransformPoint(l.transform.position);
                return Abs(q.x)<3.2f && Abs(q.z)<2.6f && q.y<3.6f;
            });
        }

        void OnDestroy()
        {
            map?.Forget();
            yards?.Forget();
            air?.Forget();
            eyes?.Forget();
            // Other scenes draw with the same shaders and know nothing of this weather.
            foreach(int id in new[]{Wet,Wind,Shelter,Hearth,Zenith,Horizon,Cloud,Shade,Glow,SunDir,Band,MoonDir,Moon,Stars,Flash,Tune,Needles,Meadow})
                Shader.SetGlobalVector(id,Vector4.zero);
        }

        // The ground around the viewer is painted and the grass stands. The loading screen waits for that.
        internal bool Settled => yards==null || yards.Settled;

        void LateUpdate()
        {
            if(!state || !state.Clock || eyes==null) return;
            var clock=state.Clock;
            float dt=Time.deltaTime,p=clock.PhaseProgress;
            bool night=clock.IsNight,endless=clock.IsPermanentNight;
            int day=clock.CurrentDay;
            var eye=CampaignFx.Eye;
            var at=eye ? eye.position : state.Home.transform.position;

            Fronts(night,day,p,dt);
            if(scenery.Ears) scenery.Ears.Storm=Storm;
            bool behind=state.session && !state.session.Playing,ground=map.Ready(false);

            float dark=Darkness(night,endless,day,p);
            var hour=Clear(night,endless,day,p);
            hour=CampaignLook.Mix(hour,CampaignLook.Mix(look.stormDay,look.stormNight,dark),Storm*.94f);
            bool fogs=state.World==WorldCondition.Fog;
            hour=CampaignLook.Mix(hour,CampaignLook.Mix(look.mistDay,look.mistNight,dark),Mist*(fogs ? 1 : .88f));
            if(fogs) hour.density=Max(hour.density,look.fogWorld);
            high=MoveTowards(high,scenery.OnTower(at) ? 1 : 0,dt*.7f);
            hour.density*=Lerp(1,look.towerFog,high);
            hour.haze*=Lerp(1,look.towerFog,high);

            // Whoever has walked under the firs for two seconds sees what is in there. Not at dusk or at night, in fog or storm: those are meant.
            float noon=night || endless ? 0 : (day>1 ? Ease(.03f,.14f,p) : 1)*(1-Ease(.68f,.84f,p))*(1-Storm)*(1-Mist)*(1-high);
            wood=MoveTowards(wood,ground ? map.Shade(at)*noon : 0,dt*.45f);
            hour.sky*=1+WoodSky*wood;
            hour.equator*=1+WoodSide*wood;
            hour.ground*=1+WoodGround*wood;
            hour.exposure+=WoodEye*wood;

            // One gust in a still forest: the crowns bend, and for some seconds a cloud lies before the sun.
            if(puff>0) { puff=Max(0,puff-dt/Puffs); Breeze=.5f*Pow(Sin(PI*puff),2); }
            else Breeze=0;
            hour.exposure-=.3f*Breeze;
            float gust=.6f+.8f*PerlinNoise(Time.time*.11f,3.3f);
            blow+=dt*(1+1.7f*(Storm+Breeze)*gust);
            drift+=dt*.004f*(1+2.2f*Storm);
            Lightning(at,dark);
            Heaven(hour,night,p);
            Water(hour.cover,dt);
            Shader.SetGlobalVector(Wind,new Vector4((Storm+Breeze)*gust,blow,1,0));
            Room();

            bool swamp=night && map.Damp(at)>.8f;
            air.Step(look,eye,Storm,Max(Mist,swamp ? .5f : 0),new Vector2(.93f,.37f)*(.5f+2.2f*(Storm+Breeze)*gust),dt);
            var q=room.MultiplyPoint3x4(at);
            eyes.Look(look,hour,eye,dark,Max(Abs(q.x),Max(Abs(q.y),Abs(q.z)))<1,!night && p>.6f || night && (p<.2f || p>.8f) || Storm>.05f && Storm<.95f,dt);
            // Last, because nothing else waits for the grass.
            yards.Tick(eye ? eye.GetComponent<Camera>() : null,ground,behind);
        }

        // --- time --------------------------------------------------------------------------------------------

        static float Ease(float from,float to,float p) => SmoothStep(0,1,InverseLerp(from,to,p));

        // Which weather comes is known from the seed, the day and the hour. Nothing has to be sent.
        void Fronts(bool night,int day,float p,float dt)
        {
            int front=(state.Grid.seed+day*3+(night ? 2 : 0)+Min(3,(int)(p*4)))&3;
            var world=state.World;
            // The first day shows the forest from its best side, as long as the forest itself has nothing against it.
            bool clear=world==WorldCondition.FullMoon && night || day==1 && !night && p<.72f;
            float storm=world==WorldCondition.Downpour || front==0 && !clear ? 1 : 0;
            float mist=world==WorldCondition.Fog || front==1 && !clear && world!=WorldCondition.Downpour ? 1 : 0;
            Storm=MoveTowards(Storm,storm,dt*.22f);
            Mist=MoveTowards(Mist,mist,dt*.16f);
        }

        // 0 in daylight, half at the blue hour between, 1 in the night.
        static float Darkness(bool night,bool endless,int day,float p)
        {
            if(endless) return 1;
            if(night) return Min(.5f+.5f*Ease(0,.14f,p),1-.5f*Ease(.88f,1,p));
            return Max(day>1 ? .5f*(1-Ease(0,.11f,p)) : 0,.5f*Ease(.82f,1,p));
        }

        // The sky without weather: blue hour, dawn, day, golden hour, blue hour, night.
        Hour Clear(bool night,bool endless,int day,float p)
        {
            var dark=state.World==WorldCondition.FullMoon ? look.fullMoon : look.night;
            if(night)
            {
                if(endless) return dark;
                return p<.5f ? CampaignLook.Mix(look.blue,dark,Ease(0,.14f,p)) : CampaignLook.Mix(dark,look.blue,Ease(.88f,1,p));
            }
            if(day>1 && p<.12f)
                return p<.035f ? CampaignLook.Mix(look.blue,look.dawn,Ease(0,.035f,p)) : CampaignLook.Mix(look.dawn,look.day,Ease(.035f,.12f,p));
            if(p<.80f) return CampaignLook.Mix(look.day,look.golden,Ease(.62f,.80f,p));
            return CampaignLook.Mix(look.golden,look.blue,Ease(.86f,.97f,p));
        }

        // Degrees above the horizon, and how much of its light is there. Sun and moon change places while neither gives any.
        static float Height(bool night,bool endless,int day,float p,out float strength)
        {
            strength=1;
            if(night)
            {
                if(!endless) strength=Ease(.03f,.14f,p)*(1-Ease(.86f,.96f,p));
                return Lerp(25,36,Sin(p*PI));
            }
            strength=1-Ease(.88f,.94f,p);
            float height=p<.66f ? Lerp(25,50,Sin(p/.66f*PI)) : Lerp(25,4.5f,Ease(.66f,.92f,p));
            if(day<2) return height;
            strength*=Ease(.004f,.05f,p);
            return Lerp(3,height,Ease(0,.13f,p));
        }

        // --- light and sky -----------------------------------------------------------------------------------

        void Heaven(in Hour hour,bool night,float p)
        {
            var clock=state.Clock;
            float height=Height(night,clock.IsPermanentNight,clock.CurrentDay,p,out float strength);
            // The clock turns the light through the day. Its own yaw is only there in the frames in which it has written it.
            if(sun && flash<=0) yaw=sun.transform.eulerAngles.y;
            float rest=night ? yaw-145-25*p : yaw-35*p;     // the morning's direction
            bool evening=night ? p<.5f : p>.5f;
            var burning=-(Quaternion.Euler(night ? 0 : height,night && evening ? rest+35 : night ? rest : yaw,0)*Vector3.forward);
            var hanging=Quaternion.Euler(height,yaw,0);
            float power=hour.power*strength;
            var tint=hour.light;
            var turn=hanging;
            Color sky=hour.sky,equator=hour.equator,ground=hour.ground,fog=hour.fog;
            if(flash>.01f)
            {
                // For a moment the lightning is the only sun.
                float light=flash*look.lightning;
                if(light>power)
                {
                    turn=bolt;
                    tint=new Color(.78f,.86f,1);
                    power=light;
                }
                var pale=new Color(.30f,.36f,.46f)*flash;
                sky+=pale;
                equator+=pale*.7f;
                ground+=pale*.3f;
                fog+=pale*.75f;
            }
            if(sun)
            {
                sun.transform.rotation=turn;
                sun.color=tint;
                sun.intensity=power;
                // By moonlight the shade of a trunk was a black bar on the ground. Haze and an eye that is used to the dark light it a little.
                // The change happens while neither of them shines. Lightning cuts as hard as the sun.
                sun.shadowStrength=night && flash<=.01f ? .78f : 1;
                // A light that is off costs no shadows, and the forest does not look for casters behind the viewer.
                sun.enabled=power>.004f;
            }
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=sky;
            RenderSettings.ambientEquatorColor=equator;
            RenderSettings.ambientGroundColor=ground;
            RenderSettings.reflectionIntensity=Clamp01(hour.mirror);
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=fog;
            RenderSettings.fogDensity=hour.density;

            Shader.SetGlobalVector(Zenith,With(hour.zenith.linear,1));
            Shader.SetGlobalVector(Horizon,With(hour.horizon.linear,hour.haze));
            Shader.SetGlobalVector(Cloud,With(hour.cloud.linear,hour.cover));
            Shader.SetGlobalVector(Shade,With(hour.shade.linear,drift));
            Shader.SetGlobalVector(Glow,With(hour.glow,hour.tight));
            Shader.SetGlobalVector(SunDir,burning);
            Shader.SetGlobalVector(Band,With(hour.band,hour.bandHeight));
            // The moon stands where its light comes from. By day and behind rain clouds there is none.
            bool shines=night && hour.moon.maxColorComponent*strength>.004f;
            Vector4 up=-(hanging*Vector3.forward);
            up.w=shines ? hour.moonSize : 0;
            Shader.SetGlobalVector(MoonDir,up);
            Shader.SetGlobalVector(Moon,With(hour.moon*strength,hour.phase));
            Shader.SetGlobalVector(Stars,new Vector4(hour.stars,Time.time,0,0));
            Shader.SetGlobalVector(Flash,flash>.01f ? With(new Color(aim.x,aim.y,aim.z),flash) : Vector4.zero);
        }

        static Vector4 With(Color c,float w) => new(c.r,c.g,c.b,w);

        // The forest is never quite dry. Rain darkens it within half a minute, hollows fill and empty more slowly.
        void Water(float cover,float dt)
        {
            soaked=MoveTowards(soaked,Storm>.25f ? 1 : 0,dt*(Storm>.25f ? Storm/32 : 1/240f));
            pools=MoveTowards(pools,Storm>.25f ? 1 : 0,dt*(Storm>.25f ? Storm/75 : 1/420f));
            float haze=Mist*.25f;
            // Behind closed clouds and in mist there is no disc in the sky that could glitter on wet things. Lightning is one. Three
            // percent of the sun are still a white hole in a puddle, so the value has to arrive at 1, although a storm is mixed in by .94 only.
            var wet=new Vector4(Lerp(.3f+haze,.72f,soaked),Lerp(.3f,1,pools),Storm,flash>.01f ? 0 : Max(InverseLerp(.6f,.9f,cover),Mist));
            Shader.SetGlobalVector(Wet,wet);
            // By day the puddles of the ground show the sky and never the sun: it was a white hole in the road wherever it came through the
            // trees. Metal and wood keep their light. The moon may glitter.
            if(flash<=.01f && !state.Clock.IsNight) wet.w=1;
            if((wet-soil).sqrMagnitude<1e-6f) return;
            soil=wet;
            floor??=new MaterialPropertyBlock();
            floor.SetVector(Wet,wet);
            foreach(var tile in state.Grid.chunks) if(tile && tile.surface) tile.surface.SetSplatMaterialPropertyBlock(floor);
        }

        // Walls of the cabin give back the light of its lamps and of the fire. The sky comes in only through door and windows.
        void Room()
        {
            var warm=Color.clear;
            foreach(var lamp in lamps)
                if(lamp && lamp.enabled) warm+=lamp.color.linear*lamp.intensity;
            Shader.SetGlobalVector(Hearth,warm*look.hearth);
            Shader.SetGlobalVector(Shelter,new Vector4(1,look.indoorSky,0,0));
            Shader.SetGlobalVector(Tune,new Vector4(look.crownShade,look.mossDark,look.through,1));
            Shader.SetGlobalVector(Needles,With(look.needles.linear,1));
            Shader.SetGlobalVector(Meadow,With(look.grass.linear,1));
        }

        // --- lightning ---------------------------------------------------------------------------------------

        const double Slot=17;
        long drawn=-1;
        double strike=double.MaxValue,thunder=double.MaxValue;
        float flash,near;
        Quaternion bolt;
        Vector3 aim;

        // Every seventeen seconds the seed says whether there is one, from where and how far away.
        void Lightning(Vector3 at,float dark)
        {
            double now=CampaignState.Now;
            long slot=(long)(now/Slot);
            if(slot!=drawn)
            {
                drawn=slot;
                uint dice=Dice((uint)state.Grid.seed*2654435761u^(uint)slot);
                if(Storm>.6f && dice%100<36)
                {
                    strike=slot*Slot+1+(dice>>7&1023)/1023.0*9;
                    float bearing=(dice>>17&511)/511f*360;
                    near=1-(dice>>26)/63f;
                    near*=near;
                    bolt=Quaternion.Euler(Lerp(24,48,near),bearing,0);
                    aim=-(bolt*Vector3.forward);
                    aim=new Vector3(aim.x,Lerp(.16f,.42f,near),aim.z).normalized;
                    // Sound needs three seconds for a kilometre. The voice stands at most 400 m away and brings its own part of that.
                    thunder=strike+Lerp(2700,480,near)/340-400/340f;
                }
            }
            flash=0;
            if(now>=strike)
            {
                float t=(float)(now-strike);
                if(t>1.2f) strike=double.MaxValue;
                // Two strokes in the same channel, never more than three flashes in a second.
                flash=(Stroke(t)+.62f*Stroke(t-.17f)+.34f*Stroke(t-.42f))*Lerp(.32f,1,near);
            }
            if(now<thunder) return;
            if(now-thunder<4)
                CampaignSound.At("thunder",at+new Vector3(aim.x,.3f,aim.z).normalized*400,Lerp(.75f,1,near),Lerp(640,1500,near));
            thunder=double.MaxValue;
        }

        static float Stroke(float t) => t<0 ? 0 : Min(t*40,1)*Exp(-t*13);

        static uint Dice(uint x)
        {
            x^=x>>16; x*=0x7feb352d;
            x^=x>>15; x*=0x846ca68b;
            return x^x>>16;
        }
    }
}
