using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // What belongs to the person and not to a campaign: name, perks, read notes, settings.
    // Others ask for these values in every frame, so PlayerPrefs is read once and written on change.
    internal static partial class CampaignProfile
    {
        const string Prefix="DebtHunt.";
        // What a person has lived through counts from this edition on: campaigns, wins, trust, perks, hints. The game before it was another one, with
        // other rules, and whoever knows only that one is a newcomer here. His old numbers stay in their old places and are not read any more.
        // Name, settings and read notes are his in every edition.
        const string Edition=Prefix+"2.";
        internal const string HintKey="guide2.";
        internal const int NameLength=16, NotesForFilter=6;
        internal const float FovMin=60, FovMax=95, SenseMin=.2f, SenseMax=3;
        internal static event Action Changed;

        static string name,microphone;
        static Perk chosen;
        static int perks,notes,gathered,quality,wins,played;
        static float volume,music,voiceVolume,sensitivity,fov;
        static bool headBob,voice,repeats;
        static int frames;

        static CampaignProfile()
        {
            Take();
            Application.focusChanged+=_=>Pace();
        }

        static void Take()
        {
            name=Clean(PlayerPrefs.GetString(Prefix+"Name",""));
            microphone=PlayerPrefs.GetString(Prefix+"Microphone","");
            chosen=(Perk)PlayerPrefs.GetInt(Edition+"Perk",0);
            perks=PlayerPrefs.GetInt(Edition+"Perks",0);
            gathered=PlayerPrefs.GetInt(Edition+"Notes",0);
            notes=PlayerPrefs.GetInt(Prefix+"Notes",0);
            wins=Mathf.Max(0,PlayerPrefs.GetInt(Edition+"Wins",0));
            played=Mathf.Max(wins,PlayerPrefs.GetInt(Edition+"Played",0));
            quality=Mathf.Clamp((int)Load("Quality",2,0,2),0,2);
            volume=Load("Volume",1,0,1);
            music=Load("Music",.8f,0,1);
            voiceVolume=Load("VoiceVolume",1,0,1.5f);
            sensitivity=Load("Sensitivity",1,SenseMin,SenseMax);
            fov=Load("Fov",72,FovMin,FovMax);
            headBob=Load("HeadBob",1,0,1)>.5f;
            voice=Load("Voice",1,0,1)>.5f;
            repeats=Load("Repeats",1,0,1)>.5f;
            frames=(int)Load("Frames",0,0,2);
            past=null;
            _=All;                              // now, and not when the first campaign ends: a second game on this computer may have written by then
        }

        // A damaged number in the registry gives the default, not a broken picture.
        static float Load(string key,float fallback,float min,float max)
        {
            float v=PlayerPrefs.GetFloat(Prefix+key,fallback);
            return v>=min && v<=max ? v : fallback;
        }

        static void Set(ref float field,string key,float value,float min,float max)
        {
            value=value>=min ? Mathf.Min(value,max) : min;
            if(field==value) return;
            field=value;
            PlayerPrefs.SetFloat(Prefix+key,value);
            Touch();
        }

        static void Set(ref bool field,string key,bool value)
        {
            if(field==value) return;
            field=value;
            PlayerPrefs.SetFloat(Prefix+key,value ? 1 : 0);
            Touch();
        }

        // The lobby has nobody who listens, so a change is applied here and not only announced.
        static void Touch()
        {
            Apply();
            Changed?.Invoke();
        }

        // --- the person -------------------------------------------------------------------------

        internal static string Name
        {
            get => name;
            set
            {
                value=Clean(value);
                if(name==value) return;
                name=value;
                PlayerPrefs.SetString(Prefix+"Name",value);
                Changed?.Invoke();
            }
        }

        // Rich text and control characters must not reach the screens of the others.
        static string Clean(string text)
        {
            var s=new StringBuilder(NameLength);
            foreach(char c in text??"")
            {
                if(s.Length>=NameLength) break;
                if(char.IsControl(c) || c=='<' || c=='>' || (s.Length==0 && char.IsWhiteSpace(c))) continue;
                s.Append(c);
            }
            return s.ToString();
        }

        internal static Perk Chosen
        {
            get => Has(chosen) ? chosen : Perk.None;
            set
            {
                if(chosen==value || !Has(value)) return;
                chosen=value;
                PlayerPrefs.SetInt(Edition+"Perk",(int)value);
                Changed?.Invoke();
            }
        }

        // Earned since the last campaign began. The page at the end shows them.
        internal static readonly List<Perk> Fresh=new();

        internal static bool Has(Perk perk) => perk==Perk.None || (perks&(1<<(int)perk))!=0;

        internal static void Unlock(Perk perk)
        {
            if(Has(perk) || CampaignState.Sandbox) return;
            perks|=1<<(int)perk;
            PlayerPrefs.SetInt(Edition+"Perks",perks);
            PlayerPrefs.Save();
            Fresh.Add(perk);
            CampaignHud.Say($"New perk: {CampaignRules.Title(perk)}. You can choose it before a game starts.",9);
            CampaignSound.Ui("ui_unlock");
            Changed?.Invoke();
        }

        // Every campaign that did not end with the collector. After the first one the debt is a bigger one.
        internal static int Wins
        {
            get => wins;
            set
            {
                if(wins==value) return;
                wins=Mathf.Max(0,value);
                PlayerPrefs.SetInt(Edition+"Wins",wins);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        // Campaigns seen to their end, won or lost. The first one teaches, the ones after it ask other questions: see CampaignState.Seasoned.
        internal static int Played
        {
            get => Mathf.Max(played,wins);
            set
            {
                if(played==value) return;
                played=Mathf.Max(0,value);
                PlayerPrefs.SetInt(Edition+"Played",played);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        internal static bool Read(int note) => (notes&(1<<note))!=0;

        internal static void NoteRead(int note)
        {
            if(note<0 || note>=CampaignNotes.All.Length || CampaignState.Sandbox) return;
            if(!Read(note))
            {
                notes|=1<<note;
                PlayerPrefs.SetInt(Prefix+"Notes",notes);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
            if((gathered&(1<<note))==0)
            {
                gathered|=1<<note;
                PlayerPrefs.SetInt(Edition+"Notes",gathered);
                PlayerPrefs.Save();
            }
            if(NotesGathered>=NotesForFilter) Unlock(Perk.RedFilter);
        }

        internal static int NotesRead => Count(notes);
        // Read in this edition: only these earn the red filter.
        internal static int NotesGathered => Count(gathered);
        static int Count(int bits)
        {
            int n=0;
            for(;bits!=0;bits&=bits-1) n++;
            return n;
        }

        // --- settings ---------------------------------------------------------------------------

        internal static float Volume { get => volume; set => Set(ref volume,"Volume",value,0,1); }
        internal static float Music { get => music; set => Set(ref music,"Music",value,0,1); }
        internal static float VoiceVolume { get => voiceVolume; set => Set(ref voiceVolume,"VoiceVolume",value,0,1.5f); }
        internal static float Sensitivity { get => sensitivity; set => Set(ref sensitivity,"Sensitivity",value,SenseMin,SenseMax); }
        internal static float Fov { get => fov; set => Set(ref fov,"Fov",value,FovMin,FovMax); }
        internal static bool HeadBob { get => headBob; set => Set(ref headBob,"HeadBob",value); }
        internal static bool Voice { get => voice; set => Set(ref voice,"Voice",value); }
        // The forest may use his voice, and he may hear it use the voices of others.
        internal static bool Repeats { get => repeats; set => Set(ref repeats,"Repeats",value); }
        // Pictures a second. 0: an even part of what the screen shows, never fewer than sixty, and the graphics card stays cool and quiet.
        // 1: as many as the screen shows. 2: as many as the card can draw.
        internal static int Frames
        {
            get => frames;
            set
            {
                if(frames==value) return;
                frames=value;
                PlayerPrefs.SetFloat(Prefix+"Frames",value);
                Touch();
            }
        }
        internal static int Refresh => Mathf.Max(30,Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
        internal static int Beat => Mathf.Clamp((Refresh+1)/60,1,4);

        // A world is made between the pictures of the loading screen, so they don't wait for the screen.
        static bool hurry;
        internal static bool Hurry
        {
            set
            {
                if(hurry==value) return;
                hurry=value;
                Pace();
            }
        }

        static void Pace()
        {
            // Nobody looks at a window that has been left. The world in it goes on, but it needs no beauty.
            bool seen=Application.isFocused || Application.isBatchMode || Application.isEditor || CampaignAutotest.Wanted;
            QualitySettings.vSyncCount=!seen || hurry || frames==2 ? 0 : frames==1 || Application.isBatchMode ? 1 : Beat;
            Application.targetFrameRate=hurry ? 200 : seen ? -1 : 30;
        }

        internal static int Quality
        {
            get => quality;
            set
            {
                value=Mathf.Clamp(value,0,2);
                if(quality==value) return;
                quality=value;
                PlayerPrefs.SetFloat(Prefix+"Quality",value);
                Touch();
            }
        }

        // Empty means the device Windows prefers. A headset that is not plugged in keeps its place in the settings.
        internal static string Microphone
        {
            get => microphone;
            set
            {
                value??="";
                if(microphone==value) return;
                microphone=value;
                PlayerPrefs.SetString(Prefix+"Microphone",value);
                Changed?.Invoke();
            }
        }

        internal static void Save() => PlayerPrefs.Save();

        // Cheap enough for every step of a slider: nothing is written that already has this value.
        internal static void Apply()
        {
            // An automatic test plays on somebody's computer. He should not hear a game that he cannot see.
            float loud=CampaignAutotest.Wanted ? 0 : volume;
            CampaignSound.Volume=loud;
            AudioListener.volume=loud;
            PlayerController.LookScale=sensitivity;
            Pace();
            Eyes();
            Picture();
        }

        static void Eyes()
        {
            var me=PlayerHealth.LocalPlayer;
            var eyes=me ? me.GetComponentInChildren<PlayerCamera>(true) : null;
            if(!eyes) return;
            eyes.EnableHeadBob=headBob;
            if(eyes.TryGetComponent<Camera>(out var view)) view.fieldOfView=fov;
        }

        // The highest step is what the project ships. The lower ones save the graphics card and change no rule:
        // the fog of a clear day already hides everything beyond two hundred metres.
        static readonly float[] scale={.7f,.85f,1}, shadow={.5f,.75f,1}, detail={.5f,.75f,1}, far={.6f,.8f,1}, grass={.45f,.75f,1};
        static UniversalRenderPipelineAsset pipeline;
        static float ownScale,ownShadow,ownDetail;

        static void Picture()
        {
            if(!pipeline)
            {
                pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if(!pipeline) return;
                ownScale=pipeline.renderScale;
                ownShadow=pipeline.shadowDistance;
                ownDetail=QualitySettings.lodBias;
#if UNITY_EDITOR
                // Play mode works on the real project settings. Leave them as they were.
                Application.quitting+=()=> { Tune(2); QualitySettings.vSyncCount=0; };
#endif
            }
            Tune(quality);
            var campaign=CampaignState.Active;
            if(!campaign || !campaign.session) return;
            var recipe=campaign.Grid.recipe;
            if(!campaign.Grid.TryGetComponent<WorldStreamingController>(out var forest)) return;
            forest.distance=recipe.streaming*far[quality];
            forest.lodScale=recipe.lod*detail[quality];
            forest.vegetation=recipe.vegetation*grass[quality];
        }

        static void Tune(int step)
        {
            if(!pipeline) return;
            if(pipeline.renderScale!=ownScale*scale[step]) pipeline.renderScale=ownScale*scale[step];
            if(pipeline.shadowDistance!=ownShadow*shadow[step]) pipeline.shadowDistance=ownShadow*shadow[step];
            if(QualitySettings.lodBias!=ownDetail*detail[step]) QualitySettings.lodBias=ownDetail*detail[step];
        }

        // Unity itself remembers the size of the window and Alt+Enter changes it too, so the screen is the only truth.
        internal static int Window => Screen.fullScreenMode switch
        {
            FullScreenMode.ExclusiveFullScreen => 1, FullScreenMode.Windowed => 2, _ => 0
        };

        internal static void Show(int wide,int tall,int window) => Screen.SetResolution(wide,tall,window switch
        {
            1 => FullScreenMode.ExclusiveFullScreen, 2 => FullScreenMode.Windowed, _ => FullScreenMode.FullScreenWindow
        });
    }
}
