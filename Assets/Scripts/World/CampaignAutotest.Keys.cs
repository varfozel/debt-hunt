using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The fingers of the test on keyboard and mouse, for the parts of the game that are felt rather than counted.
    internal static class CampaignKeys
    {
        // Only code made with DHTEST (a first line in this file, tools/swap.sh does not add it) listens to them. The game that people play has no such door.
        internal const bool Listened=
#if DHTEST
            true;
#else
            false;
#endif
        internal static bool On;                                         // otherwise the real keyboard counts
        internal static Vector2 Stick,Mouse;
        static readonly HashSet<KeyCode> held=new();
        // The frame in which a key goes down and the one in which it comes up, and who has asked for them last.
        static readonly Dictionary<KeyCode,int> struck=new(),lifted=new(),asked=new(),awaited=new();

        // Who was told that a key has just gone down, and what he had before him in that moment.
        internal static string By="";
        internal static System.Func<string> Witness;

        // This frame, or the next one if somebody has already asked for the key. So everybody sees it once.
        static int Soonest(Dictionary<KeyCode,int> seen,KeyCode key) => Time.frameCount+(seen.TryGetValue(key,out int frame) && frame==Time.frameCount ? 1 : 0);
        internal static void Hold(KeyCode key,bool down=true)
        {
            if(down) held.Add(key);
            else if(held.Remove(key)) lifted[key]=Soonest(awaited,key);
        }
        // Down for exactly one frame, up in the one after it. With Hold behind it, it stays down.
        internal static void Strike(KeyCode key) { By=""; struck[key]=Soonest(asked,key); lifted[key]=struck[key]+1; }
        internal static void Rest() { Stick=Mouse=Vector2.zero; held.Clear(); struck.Clear(); lifted.Clear(); }
        internal static bool Struck(KeyCode key)
        {
            asked[key]=Time.frameCount;
            if(!struck.TryGetValue(key,out int frame) || frame!=Time.frameCount) return false;
            var who=new System.Diagnostics.StackTrace(2,false).GetFrame(0)?.GetMethod();
            if(who!=null && who.Name!="Any") By+=$"{who.DeclaringType?.Name}.{who.Name} ({Witness?.Invoke()}) ";
            return true;
        }
        internal static bool Lifted(KeyCode key)
        {
            awaited[key]=Time.frameCount;
            return !held.Contains(key) && lifted.TryGetValue(key,out int frame) && frame==Time.frameCount;
        }
        internal static bool Held(KeyCode key) => held.Contains(key) || Struck(key);
        internal static bool Any => held.Count>0 || AnyStruck;
        internal static bool AnyStruck => struck.ContainsValue(Time.frameCount);
    }
}

#if DHTEST
// A type of the project itself comes before those of a using line, so all code of the game asks this one instead of UnityEngine.Input.
internal static class Input
{
    static bool On => DebtHunt.World.CampaignKeys.On;
    internal static bool GetKey(KeyCode key) => On ? DebtHunt.World.CampaignKeys.Held(key) : UnityEngine.Input.GetKey(key);
    internal static bool GetKeyDown(KeyCode key) => On ? DebtHunt.World.CampaignKeys.Struck(key) : UnityEngine.Input.GetKeyDown(key);
    internal static bool GetKeyUp(KeyCode key) => On ? DebtHunt.World.CampaignKeys.Lifted(key) : UnityEngine.Input.GetKeyUp(key);
    internal static bool GetMouseButton(int button) => On ? DebtHunt.World.CampaignKeys.Held(KeyCode.Mouse0+button) : UnityEngine.Input.GetMouseButton(button);
    internal static bool GetMouseButtonDown(int button) => On ? DebtHunt.World.CampaignKeys.Struck(KeyCode.Mouse0+button) : UnityEngine.Input.GetMouseButtonDown(button);
    internal static bool GetButtonDown(string name) => On ? name=="Jump" && DebtHunt.World.CampaignKeys.Struck(KeyCode.Space) : UnityEngine.Input.GetButtonDown(name);
    internal static float GetAxis(string name) => On ? Axis(name) : UnityEngine.Input.GetAxis(name);
    internal static float GetAxisRaw(string name) => On ? Axis(name) : UnityEngine.Input.GetAxisRaw(name);
    static float Axis(string name) => name switch
    {
        "Horizontal" => DebtHunt.World.CampaignKeys.Stick.x,
        "Vertical" => DebtHunt.World.CampaignKeys.Stick.y,
        "Mouse X" => DebtHunt.World.CampaignKeys.Mouse.x,
        "Mouse Y" => DebtHunt.World.CampaignKeys.Mouse.y,
        _ => 0
    };
    // Nothing in the game asks for these today. They are here so that a new line somewhere does not stop the tests from compiling.
    internal static bool GetMouseButtonUp(int button) => On ? DebtHunt.World.CampaignKeys.Lifted(KeyCode.Mouse0+button) : UnityEngine.Input.GetMouseButtonUp(button);
    internal static bool GetButton(string name) => On ? name=="Jump" && DebtHunt.World.CampaignKeys.Held(KeyCode.Space) : UnityEngine.Input.GetButton(name);
    internal static bool GetButtonUp(string name) => On ? name=="Jump" && DebtHunt.World.CampaignKeys.Lifted(KeyCode.Space) : UnityEngine.Input.GetButtonUp(name);
    internal static bool anyKey => On ? DebtHunt.World.CampaignKeys.Any : UnityEngine.Input.anyKey;
    internal static bool anyKeyDown => On ? DebtHunt.World.CampaignKeys.AnyStruck : UnityEngine.Input.anyKeyDown;
    internal static string inputString => On ? "" : UnityEngine.Input.inputString;
    internal static Vector3 mousePosition => UnityEngine.Input.mousePosition;
    internal static Vector2 mouseScrollDelta => On ? Vector2.zero : UnityEngine.Input.mouseScrollDelta;
}

// The same door for what a person has: two games of one test share the registry of one Windows, but they are two people.
internal static class PlayerPrefs
{
    static string own;
    static string Of(string key)
    {
        if(own==null)
        {
            var all=System.Environment.GetCommandLineArgs();
            int i=System.Array.IndexOf(all,"-dhprofile");
            own=i>=0 && i+1<all.Length ? all[i+1]+"." : "";
        }
        return own+key;
    }
    internal static bool HasKey(string key) => UnityEngine.PlayerPrefs.HasKey(Of(key));
    internal static void DeleteKey(string key) => UnityEngine.PlayerPrefs.DeleteKey(Of(key));
    internal static int GetInt(string key,int fallback=0) => UnityEngine.PlayerPrefs.GetInt(Of(key),fallback);
    internal static float GetFloat(string key,float fallback=0) => UnityEngine.PlayerPrefs.GetFloat(Of(key),fallback);
    internal static string GetString(string key,string fallback="") => UnityEngine.PlayerPrefs.GetString(Of(key),fallback);
    internal static void SetInt(string key,int value) => UnityEngine.PlayerPrefs.SetInt(Of(key),value);
    internal static void SetFloat(string key,float value) => UnityEngine.PlayerPrefs.SetFloat(Of(key),value);
    internal static void SetString(string key,string value) => UnityEngine.PlayerPrefs.SetString(Of(key),value);
    internal static void Save() => UnityEngine.PlayerPrefs.Save();
}
#endif
