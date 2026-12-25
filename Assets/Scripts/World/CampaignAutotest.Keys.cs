using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The fingers of the test on keyboard and mouse, for the parts of the game that are felt rather than counted.
    internal static class CampaignKeys
    {
        // Only code made with DHTEST (tools/swap.sh) listens to them. The game that people play has no such door.
        internal const bool Listened=
#if DHTEST
            true;
#else
            false;
#endif
        internal static bool On;                                         // otherwise the real keyboard counts
        internal static Vector2 Stick,Mouse;
        static readonly HashSet<KeyCode> held=new();
        static readonly Dictionary<KeyCode,int> struck=new();

        internal static void Hold(KeyCode key,bool down=true) { if(down) held.Add(key); else held.Remove(key); }
        // Down for exactly one frame: this one, or the next one if somebody has already asked for the key. So everybody sees it once.
        static readonly Dictionary<KeyCode,int> asked=new();
        internal static void Strike(KeyCode key) => struck[key]=Time.frameCount+(asked.TryGetValue(key,out int frame) && frame==Time.frameCount ? 1 : 0);
        internal static void Rest() { Stick=Mouse=Vector2.zero; held.Clear(); struck.Clear(); }
        internal static bool Struck(KeyCode key)
        {
            asked[key]=Time.frameCount;
            return struck.TryGetValue(key,out int frame) && frame==Time.frameCount;
        }
        internal static bool Held(KeyCode key) => held.Contains(key) || Struck(key);
    }
}

#if DHTEST
// A type of the project itself comes before those of a using line, so all code of the game asks this one instead of UnityEngine.Input.
internal static class Input
{
    static bool On => DebtHunt.World.CampaignKeys.On;
    internal static bool GetKey(KeyCode key) => On ? DebtHunt.World.CampaignKeys.Held(key) : UnityEngine.Input.GetKey(key);
    internal static bool GetKeyDown(KeyCode key) => On ? DebtHunt.World.CampaignKeys.Struck(key) : UnityEngine.Input.GetKeyDown(key);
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
}
#endif
