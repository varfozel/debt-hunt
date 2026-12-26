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
        Transform dressed;
        PlayerFlashlight hand;
        Light beam;
        float close,full,given,nextMirror,room;
        int step=-1;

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

            // Sees the sky and nothing else. Without realtime probes in the quality settings the scene's own reflection stays.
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

            if(!mirror) return;
            day=1-dark;
            // A new brightness makes the pipeline copy the mirror again, so it changes in steps.
            int now=Mathf.RoundToInt(hour.mirror*40);
            if(now!=step) mirror.intensity=(step=now)/40f;
            if(Time.unscaledTime<nextMirror) return;
            nextMirror=Time.unscaledTime+(haste ? 2.5f : 11);
            mirror.RenderProbe();
        }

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
            if(beam && beam.intensity==given) beam.intensity=full;
            foreach(var r in spared) if(r) r.renderingLayerMask=1;
            foreach(var part in profile.components) CoreUtils.Destroy(part);
            CoreUtils.Destroy(profile);
            CoreUtils.Destroy(body);
        }
    }
}
