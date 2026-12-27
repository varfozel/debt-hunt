using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // The bunk in the cabin. When everybody who is alive lies down, the hours run, and the generator burns as much as ever. By day until dusk;
    // the night has to be lived through, only its rest, when it is gone for tonight, may be slept away.
    // Whatever happens at the cabin gets them up again.
    public sealed partial class CampaignState
    {
        const string LieKey="lie/";
        const float Hurry=9;
        static string LieId(Component player) => LieKey+player.GetComponent<NetworkIdentity>().netId;

        readonly Dictionary<PlayerController,Vector3> lying=new();
        // A guest's last steps to the bed arrive a moment after his key. They are no reason to get up.
        const float Settles=.8f;
        readonly Dictionary<PlayerController,float> settles=new();
        (int day,bool night) lain;
        float startled;
        string stir="";                    // what has startled them
        const string AtWire="Something touched the wire. Nobody sleeps now.";

        // Every machine knows who lies there and whether the hours run.
        [SyncVar] bool dozing;
        internal bool Dozing => dozing;
        internal bool Lies(Component player) => player && On(LieId(player));

        // Why nobody lies down now.
        string Restless()
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || clock.IsPermanentNight || clock.IsPaused) return "Nobody sleeps now.";
            if(CollectorHere) return "The collector is here. Nobody sleeps now.";
            if(startled>0) return stir;
            if(!clock.IsNight) return null;
            if(clock.CurrentDay>=CampaignRules.Nights) return "Nobody sleeps in the last night.";
            if(!On(GoneTonight)) return "Not while it is still out there";
            // A guest has no hunt of his own, so the wolves themselves are asked.
            foreach(var wolf in WerewolfAI.All) if(wolf && wolf.IsActiveInWorld && !wolf.IsAsleep && Fenced(wolf.transform.position)) return "It is inside the fence. Nobody sleeps now.";
            foreach(var p in PlayerHealth.AllPlayers) if(p && !p.IsDead && !Fenced(p.transform.position)) return "Not while somebody is outside the fence";
            return null;
        }

        // Something happens, and nobody sleeps through it.
        void Startle(string what,float seconds=6)
        {
            startled=seconds;
            stir=what;
        }

        // Whoever lies down for the last of the night must not find himself asleep through the day that has just begun.
        string Twilight() => clock.IsNight ? clock.PhaseTimeRemaining<20 ? "It is nearly dawn." : null :
            clock.CurrentPhaseDuration-clock.PhaseTimeRemaining<20 ? "The day has just begun." : null;

        void LieDown(GameObject actor)
        {
            var me=actor.GetComponent<PlayerController>();
            if(lying.ContainsKey(me)) { GetUp(me); return; }
            if((Restless() ?? Twilight()) is string why) { Tell(actor,why,5); return; }
            if(lying.Count==0) lain=(clock.CurrentDay,clock.IsNight);
            lying[me]=me.transform.position;
            if(isServer && !me.GetComponent<NetworkIdentity>().isLocalPlayer) settles[me]=Time.time+Settles;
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
            if(!who) return;
            SetLevel(LieId(who),0);
            // By night nobody sleeps on while somebody walks about.
            if(!clock.IsNight || !dozing) return;
            foreach(var p in lying.Keys.ToArray())
            {
                lying.Remove(p);
                if(!p) continue;
                SetLevel(LieId(p),0);
                Tell(p.gameObject,"Somebody got up, and you are awake.",4);
            }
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
                    if(!lying.ContainsKey(p)) continue; // Somebody else has woken him.
                    if(p && settles.TryGetValue(p,out float till))
                    {
                        if(Time.time<till) lying[p]=p.transform.position;
                        else settles.Remove(p);
                    }
                    if(p && why==null && !p.GetComponent<PlayerHealth>().IsDead && (p.transform.position-lying[p]).sqrMagnitude<.36f) continue;
                    if(why!=null) dozing=false;         // All of them get up, and each is told why.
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
            return Restless() ?? Twilight() ?? (clock.IsNight ? "[E] Lie down until dawn" : "[E] Lie down until dusk");
        }
    }
}
