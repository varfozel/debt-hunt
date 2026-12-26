using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // The bunk in the cabin. When everybody who is alive lies down, the hours run, and the generator burns as much as ever.
    // Whatever happens at the cabin gets them up again.
    public sealed partial class CampaignState
    {
        const string LieKey="lie/";
        const float Hurry=9;
        static string LieId(Component player) => LieKey+player.GetComponent<NetworkIdentity>().netId;

        readonly Dictionary<PlayerController,Vector3> lying=new();
        (int day,bool night) lain;
        float startled;

        // Every machine knows who lies there and whether the hours run.
        [SyncVar] bool dozing;
        internal bool Dozing => dozing;
        internal bool Lies(Component player) => player && On(LieId(player));

        // Why nobody lies down now.
        string Restless()
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || clock.IsPermanentNight || clock.IsPaused) return "Nobody sleeps now.";
            if(CollectorHere) return "The collector is here. Nobody sleeps now.";
            if(startled>0) return "Something touched the wire. Nobody sleeps now.";
            if(!clock.IsNight) return null;
            if(CampaignRules.Rule(clock.CurrentDay)==NightRule.Siege) return "Nobody sleeps tonight.";
            if(atDoor>0) return "There is somebody at the door.";
            if(!On(Power)) return "Nobody sleeps while the fence is dead.";
            // A guest knows only which part of the night is over and how much is left.
            float part=clock.PhaseProgress,left=clock.PhaseTimeRemaining;
            if(part>=CampaignRules.Midnight) return null;
            float wait=left-left*(1-CampaignRules.Midnight)/(1-part);
            return $"Nobody sleeps before midnight. That's in about {Mathf.Max(1,Mathf.CeilToInt(wait/5))*5} seconds.";
        }

        internal bool Sleepy => clock.IsNight && Restless()==null;

        void LieDown(GameObject actor)
        {
            var me=actor.GetComponent<PlayerController>();
            if(lying.ContainsKey(me)) { GetUp(me); return; }
            if(Restless() is string why) { Tell(actor,why,5); return; }
            if(lying.Count==0) lain=(clock.CurrentDay,clock.IsNight);
            lying[me]=me.transform.position;
            SetLevel(LieId(me),1);
            int up=players.Values.Count(p=>p && !lying.ContainsKey(p) && !p.GetComponent<PlayerHealth>().IsDead);
            Tell(actor,up==0 ? "You close your eyes. A step gets you up." : up==1 ? "You lie down. One of you is still up." : $"You lie down. {up} of you are still up.",5);
        }

        // His eyes lie on the pillow and see the boards, not the bunk. So E gets him up wherever he looks, and nothing else answers to it.
        int rose=-1,used=-1;
        bool Rises(GameObject actor)
        {
            if(Time.frameCount==rose) return true;
            if(!Lies(actor.transform)) return false;
            rose=Time.frameCount;
            if(NetworkClient.active) CmdGetUp();
            else GetUp(actor.GetComponent<PlayerController>());
            return true;
        }
        [Command(requiresAuthority=false)]
        void CmdGetUp(NetworkConnectionToClient sender=null)
        {
            if(sender?.identity && sender.identity.TryGetComponent<PlayerController>(out var who)) GetUp(who);
        }

        void GetUp(PlayerController who)
        {
            lying.Remove(who);
            if(who) SetLevel(LieId(who),0);
        }

        void TickBunk(float dt)
        {
            startled-=dt;
            bool all=false;
            if(lying.Count>0)
            {
                // Dawn and dusk need no words, they have their own.
                string why=lain!=(clock.CurrentDay,clock.IsNight) ? "" : Restless();
                foreach(var p in lying.Keys.ToArray())
                {
                    if(p && why==null && !p.GetComponent<PlayerHealth>().IsDead && (p.transform.position-lying[p]).sqrMagnitude<.36f) continue;
                    GetUp(p);
                    if(p && why is {Length:>0}) Tell(p.gameObject,why,5);
                }
                all=lying.Count>0 && players.Values.All(p=>!p || lying.ContainsKey(p) || p.GetComponent<PlayerHealth>().IsDead);
            }
            if(dozing!=all) dozing=all;
            clock.Haste=all ? Hurry : 1;
        }

        string DescribeBunk()
        {
            if(Lies(PlayerHealth.LocalPlayer)) return "[E] Get up";
            return Restless() ?? (clock.IsNight ? "[E] Lie down until dawn" : "[E] Lie down until dusk");
        }
    }
}
