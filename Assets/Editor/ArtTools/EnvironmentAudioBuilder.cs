using System;
using System.Linq;
using DebtHunt.Sound;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace DebtHunt.Art
{
    public static class EnvironmentAudioBuilder
    {
        const string Folder="Assets/Audio/Field/";
        static T Require<T>(string path) where T:UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing audio asset "+path);
        static AudioClip Clip(string name)=>Require<AudioClip>(Folder+name+".wav");
        static AudioMixerGroup Group(AudioMixer mixer,string name)=>mixer.FindMatchingGroups("Master/"+name).Single();
        static readonly string[] Surfaces={"Grass","Dirt","Gravel","Stone","Wood"};

        public static void Preflight()
        {
            var mixer=Require<AudioMixer>(Folder+"Environment.mixer");
            foreach(var bus in new[]{"Player","SFX","Ambience","Music"}) Group(mixer,bus);
            foreach(var surface in Surfaces)
                for(int i=0;i<6;i++) Clip(surface+i);
            foreach(var name in new[]{"Breeze","Canopy","Bough","Distant","Hearth","Embers",
                "Bird1","Bird2","Bird4","Bird6","Bird7","Bird8","Bird9","Bird10"}) Clip(name);
            Require<AudioClip>("Assets/Audio/SFX/SFX_Generator_Hum.wav");
        }

        static SurfaceAudioProfile Profile(string surface)
        {
            var path=Folder+surface+".asset";
            var profile=AssetDatabase.LoadAssetAtPath<SurfaceAudioProfile>(path);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<SurfaceAudioProfile>();
                profile.clips=Enumerable.Range(0,6).Select(i=>Clip(surface+i)).ToArray();
                AssetDatabase.CreateAsset(profile,path);
            }
            if(profile.clips==null || profile.clips.Any(c=>!c) || profile.clips.Distinct().Count()<2)
                throw new InvalidOperationException("Missing variants on "+surface);
            return profile;
        }

        static GameObject Child(Transform parent,string name)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            return go;
        }

        static AudioSource Source(Transform parent,string name,AudioMixerGroup group,AudioClip clip=null,float near=0,float far=24)
        {
            var src=Child(parent,name).AddComponent<AudioSource>();
            src.playOnAwake=false;
            src.loop=clip!=null;
            src.clip=clip;
            src.volume=clip?0:1;
            src.outputAudioMixerGroup=group;
            src.spatialBlend=near>0?1:0;
            src.dopplerLevel=0;
            src.rolloffMode=AudioRolloffMode.Linear;
            src.maxDistance=far;
            src.minDistance=near>0?near:1;
            return src;
        }

        // Called only while assembling a new Boreal_Generated subtree.
        public static void Create(Transform root,Terrain terrain)
        {
            var room=root.Find("Ranger quarters");
            var camp=root.Find("Camp");
            var manager=Child(root,"Environmental audio").AddComponent<AudioManager>();
            manager.mixer=Require<AudioMixer>(Folder+"Environment.mixer");
            manager.cabin=room.gameObject.AddComponent<AudioZone>();
            var player=Group(manager.mixer,"Player");
            var ambience=Group(manager.mixer,"Ambience");
            var sfx=Group(manager.mixer,"SFX");
            var feet=manager.gameObject.AddComponent<FootstepController>();
            feet.manager=manager;
            feet.grass=Profile("Grass"); feet.dirt=Profile("Dirt"); feet.gravel=Profile("Gravel");
            feet.wood=Profile("Wood"); feet.stone=Profile("Stone");
            feet.terrain=terrain;
            feet.cover=root.GetComponentInChildren<GroundCover>();
            var layers=terrain.terrainData.terrainLayers;
            feet.grassLayer=layers[3]; feet.trailLayer=layers[1]; feet.mudLayer=layers[2];
            feet.timberRoots=new[]{root.parent.Find("Props"),root.Find("Joinery"),room,camp,root.Find("Windfall")};
            feet.stoneRoots=new[]{root.Find("Outcrops"),root.parent.Find("Environment"),camp.Find("FireRing")};
            feet.voices=new AudioSource[2];
            feet.roomEffects=new AudioReverbFilter[2];
            for(int i=0;i<2;i++)
            {
                var v=feet.voices[i]=Source(manager.transform,"Foot "+i,player);
                v.priority=40;
                var reverb=feet.roomEffects[i]=v.gameObject.AddComponent<AudioReverbFilter>();
                reverb.reverbPreset=AudioReverbPreset.User;
                reverb.dryLevel=0;
                reverb.room=-1150;
                reverb.roomHF=-950;
                reverb.decayTime=.49f;
                reverb.decayHFRatio=.63f;
                reverb.reflectionsLevel=-1600;
                reverb.reverbLevel=-920;
                reverb.enabled=false;
            }

            var forest=manager.gameObject.AddComponent<AmbienceController>();
            forest.manager=manager;
            forest.breeze=Source(manager.transform,"Wind",ambience,Clip("Breeze"));
            forest.canopy=Source(manager.transform,"Leaves",ambience,Clip("Canopy"));
            forest.filters=new[]{forest.breeze.gameObject.AddComponent<AudioLowPassFilter>(),
                forest.canopy.gameObject.AddComponent<AudioLowPassFilter>()};
            forest.birds=new[]{1,4,6,7,8,9}.Select(i=>Clip("Bird"+i)).ToArray();
            forest.branch=Clip("Bough");
            forest.distant=new[]{Clip("Distant"),Clip("Bird2"),Clip("Bird10")};
            forest.pool=new[]{Source(manager.transform,"Birds",ambience,null,4,27),
                Source(manager.transform,"Branch",ambience,null,3,26),Source(manager.transform,"Far forest",ambience,null,9,55)};

            SpatialAudioEmitter Emitter(Transform prop,AudioClip clip,bool outdoors,float gain,float range,float height)
            {
                var e=prop.gameObject.AddComponent<SpatialAudioEmitter>();
                e.manager=manager;
                e.outside=outdoors;
                e.running=true;
                e.gain=gain;
                e.source=Source(prop,"Spatial loop",sfx,clip,1.2f,range);
                e.source.transform.localPosition=Vector3.up*height;
                return e;
            }
            var motor=Emitter(camp.Find("Woodshed/FieldGenerator"),
                Require<AudioClip>("Assets/Audio/SFX/SFX_Generator_Hum.wav"),true,.21f,12,.32f);
            motor.generator=motor.GetComponent<BaseGenerator>();
            var stove=Emitter(room.Find("IronStove"),Clip("Hearth"),false,.47f,7,.54f);
            stove.fireLight=room.Find("Firebox").GetComponent<Light>();
            var fire=Emitter(camp.Find("FireRing"),Clip("Embers"),true,.48f,9,.22f);
            fire.running=false; // The existing fire ring contains cold logs, no flame.
        }

        public static void Bind(Transform world)
        {
            var audio=world.GetComponentInChildren<AudioManager>(true);
            var pc=world.GetComponent<PrototypeLocalSession>().player;
            var listener=pc ? pc.GetComponentInChildren<AudioListener>(true) :
                world.Find("VisualPrototype_ReviewCamera").GetComponent<AudioListener>();
            audio.Bind(pc,listener);
        }
    }
}
