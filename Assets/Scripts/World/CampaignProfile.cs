using System;
using UnityEngine;

namespace DebtHunt.World
{
    // Placeholder with the agreed members. What belongs to the person, not to a campaign.
    internal static class CampaignProfile
    {
        const string Prefix="DebtHunt.";
        internal static event Action Changed;
        static float Get(string key,float fallback) => PlayerPrefs.GetFloat(Prefix+key,fallback);
        static void Set(string key,float value) { PlayerPrefs.SetFloat(Prefix+key,value); Changed?.Invoke(); }
        internal static string Name { get => PlayerPrefs.GetString(Prefix+"Name",""); set { PlayerPrefs.SetString(Prefix+"Name",value); Changed?.Invoke(); } }
        internal static Perk Chosen { get => (Perk)PlayerPrefs.GetInt(Prefix+"Perk",0); set { PlayerPrefs.SetInt(Prefix+"Perk",(int)value); Changed?.Invoke(); } }
        internal static bool Has(Perk perk) => perk==Perk.None || (PlayerPrefs.GetInt(Prefix+"Perks",0)&(1<<(int)perk))!=0;
        internal static void Unlock(Perk perk) => PlayerPrefs.SetInt(Prefix+"Perks",PlayerPrefs.GetInt(Prefix+"Perks",0)|(1<<(int)perk));
        internal static void NoteRead(int note) => PlayerPrefs.SetInt(Prefix+"Notes",PlayerPrefs.GetInt(Prefix+"Notes",0)|(1<<note));
        internal static int NotesRead { get { int n=0; for(int bits=PlayerPrefs.GetInt(Prefix+"Notes",0);bits!=0;bits&=bits-1) n++; return n; } }
        internal static float Volume { get => Get("Volume",1); set => Set("Volume",value); }
        internal static float Music { get => Get("Music",.8f); set => Set("Music",value); }
        internal static float VoiceVolume { get => Get("VoiceVolume",1); set => Set("VoiceVolume",value); }
        internal static float Sensitivity { get => Get("Sensitivity",1); set => Set("Sensitivity",value); }
        internal static float Fov { get => Get("Fov",72); set => Set("Fov",value); }
        internal static bool HeadBob { get => Get("HeadBob",1)>.5f; set => Set("HeadBob",value ? 1 : 0); }
        internal static bool Voice { get => Get("Voice",1)>.5f; set => Set("Voice",value ? 1 : 0); }
        internal static int Quality { get => (int)Get("Quality",2); set => Set("Quality",value); }
        internal static string Microphone { get => PlayerPrefs.GetString(Prefix+"Microphone",""); set { PlayerPrefs.SetString(Prefix+"Microphone",value); Changed?.Invoke(); } }
        internal static void Apply()
        {
            AudioListener.volume=Volume;
            PlayerController.LookScale=Sensitivity;
        }
    }
}
