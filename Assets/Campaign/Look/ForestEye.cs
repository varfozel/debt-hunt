using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // What happens between the forest and the eye: exposure that gets used to the dark, colours of the hour, smooth edges,
    // and a small mirror of the sky for everything wet or polished.
    internal sealed class ForestEye
    {
        readonly GameObject body;
        readonly VolumeProfile profile;
        readonly ColorAdjustments color;
        readonly Bloom bloom;
        readonly Vignette vignette;
        readonly FilmGrain grain;
        readonly ReflectionProbe mirror;
        readonly ForestSteady steady=new();
        readonly Cubemap plain;
        Transform dressed;
        PlayerFlashlight hand;
        Light beam;
        float close,full,given,nextMirror,begun,room;
        int step=-1,drawn=-1;

        internal ForestEye(Transform parent)
        {
            body=new GameObject("Forest eye");
            body.transform.SetParent(parent,false);
            profile=ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name="Forest eye";
            // The same curve at every hour, also where a scene brings another profile.
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            color=profile.Add<ColorAdjustments>();
            bloom=profile.Add<Bloom>();
            vignette=profile.Add<Vignette>();
            grain=profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.response.Override(.82f);
            vignette.smoothness.Override(.42f);
            vignette.color.Override(new Color(.01f,.014f,.02f));
            var volume=body.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=10;
            volume.sharedProfile=profile;

            // Where no mirror is drawn (low quality, a game without a window) wet things showed the noon of the first prototype at every hour.
            // They get a small sky in the colours of the hour instead.
            plain=new Cubemap(Edge,TextureFormat.RGBAHalf,true) {name="Plain sky"};
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=plain;

            // Sees the sky and nothing else.
            if(!QualitySettings.realtimeReflectionProbes) return;
            mirror=body.AddComponent<ReflectionProbe>();
            mirror.mode=ReflectionProbeMode.Realtime;
            mirror.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
            mirror.timeSlicingMode=ReflectionProbeTimeSlicingMode.IndividualFaces;
            mirror.clearFlags=ReflectionProbeClearFlags.Skybox;
            mirror.cullingMask=0;
            mirror.resolution=128;
            mirror.hdr=true;
            mirror.shadowDistance=0;
            mirror.importance=0;
            mirror.boxProjection=false;
            mirror.blendDistance=0;
            mirror.size=Vector3.one*6000;
            RenderPipelineManager.beginCameraRendering+=Pale;
            RenderPipelineManager.endCameraRendering+=Blue;
        }

        // dark 0 by day and 1 at night, home is true inside the cabin, haste asks for a new mirror soon because the sky changes quickly.
        internal void Look(CampaignLook look,in CampaignLook.Hour hour,Transform eye,float dark,bool home,bool haste,float dt)
        {
            Dress(eye);
            steady.Tick(eye);
            Glare(eye,dt);
            Spare(eye);
            // Who comes in from the daylight sees a dim room, and after a second he sees what is in it.
            room=Mathf.MoveTowards(room,home ? 1-dark : 0,dt*1.1f);
            Set(color.postExposure,hour.exposure+look.dazzle*close*dark+look.roomEye*room);
            Set(color.contrast,hour.contrast);
            Set(color.saturation,hour.saturation);
            Set(bloom.threshold,look.bloomFrom);
            Set(bloom.intensity,look.bloom);
            Set(bloom.scatter,look.bloomSpread);
            Set(vignette.intensity,look.vignette+.05f*dark);
            Set(grain.intensity,look.grain*(1+.6f*dark));

            day=1-dark;
            if(mirror)
            {
                // A new brightness makes the pipeline copy the mirror again, so it changes in steps.
                int now=Mathf.RoundToInt(hour.mirror*40);
                if(now!=step) mirror.intensity=(step=now)/40f;
                // The pipeline shows a copy of its own and takes a new one only when it is told that there is something new: once, when all six
                // sides are drawn, or a puddle would show half of the old sky.
                if(drawn>=0 && mirror.IsFinishedRendering(drawn))
                {
                    drawn=-1;
                    var sky=mirror.realtimeTexture;
                    if(sky) sky.IncrementUpdateCount();
                    if(sky && !told) Tell(sky,Time.unscaledTime-begun);
                }
            }
            // Mirror and plain sky follow the hour in the same steps: every five seconds by day, when only the clouds move, so slowly that nobody sees
            // a step, more often while the colours change, and at once when the hour has leapt, as it does in the dark between a death and the next dawn.
            var colours=(Vector4)hour.zenith+(Vector4)hour.horizon*2+(Vector4)hour.fog*4+(Vector4)hour.cloud*hour.cover+Vector4.one*(day*4);
            bool leap=(colours-shown).sqrMagnitude>.25f;
            if(Time.unscaledTime<nextMirror && !leap) return;
            // While its sides are being drawn a mirror does not hear the next call. If it is not ready after three seconds, it never will be.
            if(drawn>=0 && Time.unscaledTime<begun+3) return;
            begun=Time.unscaledTime;
            nextMirror=begun+(!mirror ? .5f : haste ? 2.5f : 5);
            // Smaller changes are not forgotten, they add up until they count.
            if((colours-shown).sqrMagnitude>1e-4f) { Paint(hour); shown=colours; }
            if(mirror) drawn=mirror.RenderProbe();
        }

        // Only a real window draws mirrors, so no test without one can say whether this one works. The log of a game can: grey by day, blue at night.
        bool told;
        void Tell(RenderTexture sky,float took)
        {
            told=true;
            AsyncGPUReadback.Request(sky,sky.mipmapCount-1,0,1,0,1,2,1,TextureFormat.RGBAFloat,r=>
            {
                var c=r.hasError ? Vector4.zero : r.GetData<Vector4>()[0];
                Debug.Log(System.FormattableString.Invariant($"Mirror of the sky: ready after {took:0.00} s, overhead ({c.x:0.000}, {c.y:0.000}, {c.z:0.000})"));
            });
        }

        // The sky of the hour by height alone, with its clouds spread evenly.
        const int Edge=16;
        readonly Color[] side=new Color[Edge*Edge];
        Vector4 shown=Vector4.one*-9;
        void Paint(in CampaignLook.Hour hour)
        {
            Vector4 zenith=Pale(hour.zenith.linear),horizon=Pale(hour.horizon.linear),fog=Pale(hour.fog.linear);
            Vector4 cloud=Pale(Color.Lerp(hour.shade,hour.cloud,.5f).linear),ground=hour.ground.linear*.5f;
            for(int part=0;part<3;part++)   // the four walls are alike, then ceiling and floor
            {
                for(int j=0;j<Edge;j++)
                    for(int i=0;i<Edge;i++)
                    {
                        float u=(i+.5f)/Edge*2-1,v=1-(j+.5f)/Edge*2,y=(part==0 ? v : part==1 ? 1 : -1)/Mathf.Sqrt(1+u*u+v*v),up=Mathf.Max(y,0);
                        var c=Vector4.Lerp(Vector4.Lerp(horizon,zenith,Mathf.Pow(up,.55f)),cloud,hour.cover*.9f);
                        c=Vector4.Lerp(c,fog,1-Mathf.Exp(-hour.haze/(up+.045f)));
                        side[j*Edge+i]=Vector4.Lerp(c,ground,-y*3);
                    }
                if(part==1) plain.SetPixels(side,CubemapFace.PositiveY);
                else if(part==2) plain.SetPixels(side,CubemapFace.NegativeY);
                else for(int k=0;k<4;k++) plain.SetPixels(side,Walls[k]);
            }
            plain.Apply(true);
        }
        static readonly CubemapFace[] Walls={CubemapFace.PositiveX,CubemapFace.NegativeX,CubemapFace.PositiveZ,CubemapFace.NegativeZ};

        // As blue as the sky stands above the forest, the puddles on a brown road looked like spilled paint. Real ones lie in a thin film of
        // mud. So by day the mirror, and nobody else, sees a sky with hardly any colour left. At night everything is blue, and stays so.
        const float Grey=.88f,Light=1.12f;
        static readonly int[] Colours={Shader.PropertyToID("_DhZenith"),Shader.PropertyToID("_DhHorizon"),Shader.PropertyToID("_DhCloud"),
            Shader.PropertyToID("_DhShade"),Shader.PropertyToID("_DhGlow"),Shader.PropertyToID("_DhBand")};
        readonly Vector4[] blue=new Vector4[Colours.Length];
        Color haze;
        float day;
        bool pale;

        Vector4 Pale(Vector4 c)
        {
            float g=(c.x*.21f+c.y*.72f+c.z*.07f)*Light,k=Grey*day;
            return new Vector4(Mathf.Lerp(c.x,g*1.05f,k),Mathf.Lerp(c.y,g,k),Mathf.Lerp(c.z,g*.92f,k),c.w);
        }

        void Pale(ScriptableRenderContext context,Camera camera)
        {
            if(pale || camera.cameraType!=CameraType.Reflection) return;
            pale=true;
            for(int i=0;i<Colours.Length;i++) Shader.SetGlobalVector(Colours[i],Pale(blue[i]=Shader.GetGlobalVector(Colours[i])));
            haze=RenderSettings.fogColor;
            RenderSettings.fogColor=((Color)Pale(haze.linear)).gamma;
        }

        void Blue(ScriptableRenderContext context,Camera camera)
        {
            if(!pale || camera.cameraType!=CameraType.Reflection) return;
            pale=false;
            for(int i=0;i<Colours.Length;i++) Shader.SetGlobalVector(Colours[i],blue[i]);
            RenderSettings.fogColor=haze;
        }

        // Boards at arm's length would be a white hole, the path ahead needs all the light there is. The eye closes a little and
        // the own lamp gives less in front of near things, so a lit room does not turn dark because of it. Only this machine sees
        // that: others have their own light for the same lamp, and the wolf asks for its angle and range.
        // close is 1 when the middle of the view is four metres away and 2 at two metres. It settles within half a second and
        // opens slowly, so a thin trunk that passes by changes nothing.
        void Glare(Transform eye,float dt)
        {
            var lamp=PlayerFlashlight.LocalFlashlight;
            if(lamp!=hand)
            {
                hand=lamp;
                beam=lamp ? System.Array.Find(lamp.GetComponentsInChildren<Light>(true),l=>l.type==LightType.Spot) : null;
                given=-1;
            }
            bool red=CampaignProfile.Chosen==Perk.RedFilter;
            float goal=0;
            if(lamp && lamp.IsOn && eye)
            {
                float away=12;
                // What one carries in the hands does not count.
                if(Physics.Raycast(eye.position,eye.forward,out var hit,away,~0,QueryTriggerInteraction.Ignore) && hit.transform.root!=eye.root)
                    away=Mathf.Max(hit.distance,1.6f);
                goal=(red ? .5f : 1)*4/away;
            }
            close=Mathf.MoveTowards(close,goal,dt*(goal>close ? 2.5f : .9f));
            if(!beam) return;
            // Whoever switches the filter writes the full power again.
            if(beam.intensity!=given) full=beam.intensity;
            beam.intensity=given=full*Mathf.Min(1,Near/Mathf.Max(close,Near));
        }

        const float Near=.5f;   // half at four metres, full power from eight metres on

        // The lamp is held next to the eye. Arms and whatever they carry are a hand away from it, would burn white in its light and
        // throw a shadow as big as a barn. They move to a layer of light of their own that every other lamp of the forest has, too.
        const uint Own=1u<<7;
        readonly System.Collections.Generic.List<Renderer> arms=new(),spared=new();
        float nextArms,nextLamps;
        void Spare(Transform eye)
        {
            if(!eye || Time.unscaledTime<nextArms) return;
            nextArms=Time.unscaledTime+.3f;
            // Thrown or laid down: it belongs to the forest again.
            for(int i=spared.Count-1;i>=0;i--)
            {
                var r=spared[i];
                if(r && r.transform.IsChildOf(eye)) continue;
                if(r) r.renderingLayerMask=1;
                spared.RemoveAt(i);
            }
            eye.GetComponentsInChildren(true,arms);
            foreach(var r in arms)
                if(r.renderingLayerMask!=Own)
                {
                    r.renderingLayerMask=Own;
                    if(!spared.Contains(r)) spared.Add(r);
                }
            // A flare that somebody lights shows on the hands a moment later.
            if(Time.unscaledTime<nextLamps) return;
            nextLamps=Time.unscaledTime+1.5f;
            foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if(l==beam) continue;
                var data=l.GetUniversalAdditionalLightData();
                if((data.renderingLayers&Own)==0) data.renderingLayers|=Own;
            }
        }

        static void Set(VolumeParameter<float> parameter,float value)
        {
            parameter.overrideState=true;
            parameter.value=value;
        }

        // The camera of the prefab has no smoothing at all, thin needles need it. No history buffers: they smear in the dark.
        int quality=-1;
        void Dress(Transform eye)
        {
            if(!eye || eye==dressed && quality==CampaignProfile.Quality) return;
            dressed=eye;
            quality=CampaignProfile.Quality;
            // The project forces the finest filtering on every picture. On the ground, seen flat, half of that looks the same.
            Texture.SetGlobalAnisotropicFilteringLimits(quality>1 ? 4 : 2,quality>1 ? 8 : 4);
            if(!eye.TryGetComponent<Camera>(out var camera)) return;
            var data=camera.GetUniversalAdditionalCameraData();
            data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=quality>1 ? AntialiasingQuality.High : quality>0 ? AntialiasingQuality.Medium : AntialiasingQuality.Low;
            // Night skies and fog are wide dark gradients, eight bits show steps in them.
            data.dithering=true;
        }

        internal void Forget()
        {
            RenderPipelineManager.beginCameraRendering-=Pale;
            RenderPipelineManager.endCameraRendering-=Blue;
            steady.Forget();
            if(beam && beam.intensity==given) beam.intensity=full;
            foreach(var r in spared) if(r) r.renderingLayerMask=1;
            foreach(var part in profile.components) CoreUtils.Destroy(part);
            CoreUtils.Destroy(profile);
            CoreUtils.Destroy(body);
            if(RenderSettings.customReflectionTexture==plain)
            {
                RenderSettings.defaultReflectionMode=DefaultReflectionMode.Skybox;
                RenderSettings.customReflectionTexture=null;
            }
            CoreUtils.Destroy(plain);
        }
    }
}
