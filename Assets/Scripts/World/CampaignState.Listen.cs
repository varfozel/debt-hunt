using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Ears and eyes: the mast at night, the binoculars, the bell, a whistle. And what the trader, the camp and the den have on offer.
    public sealed partial class CampaignState
    {
        // --- the mast after dark ------------------------------------------------------------------------

        const float ListenTime=20;
        internal string ListenId => Key(Kind.Radio,"mast/listen");
        GameObject listener;
        float hiss,marking,markBeat;

        void Listen(WorldDevice device,GameObject actor)
        {
            if(On(ListenId)) { Tell(actor,"Quiet. Somebody is listening."); return; }
            listener=actor;
            hiss=0;
            Run(ListenId,ListenTime);
            NoiseSystem.EmitNoise(device.transform.position,60,"Radio");
            Tell(actor,"Headphones on. Stay here and listen: something breathes on every channel.",8);
        }

        void TickListen(float dt)
        {
            if(On(ListenId))
            {
                bool here=listener && !listener.GetComponent<PlayerHealth>().IsDead && devices.TryGetValue(Key(Kind.Radio,"mast"),out var set) &&
                    handles.Append(set).Any(h=>h && h.id==set.id && Vector3.Distance(h.transform.position,listener.transform.position)<4.5f);
                if(!here)
                {
                    timers.Remove(ListenId);
                    SetLevel(ListenId,0);
                    if(listener) Tell(listener,"You took the headphones off too early.");
                    return;
                }
                if((hiss-=dt)<=0)
                {
                    hiss=5;
                    Sound("listen",listener.transform.position+Vector3.up*1.5f,.8f,12);
                }
            }
            if(marking<=0) return;
            marking-=dt;
            if((markBeat-=dt)>0) return;
            markBeat=2.5f;
            foreach(var wolf in hunt.Out) MarkAll(wolf.transform.position+Vector3.up*1.6f,HudWords.Beast);
        }

        void Heard()
        {
            marking=90;
            markBeat=0;
            Say(hunt.Out.Any() ? "The breathing has a direction now. The wolf is marked for a minute and a half." : "Only the wind. It isn't out there tonight.",7);
            Worked(Job.Listen);
        }

        internal void MarkAll(Vector3 at,string what)
        {
            if(isServer) RpcPoint(at,what);
            else if(!Networked) scenery.Mark(at,what);
        }

        // --- binoculars on the tower -----------------------------------------------------------------------

        // The eyes of one player go to the glass. A step, a blow or a second press puts it down.
        internal bool Peering { get; private set; }
        float peered=-9;

        bool Peer(WorldDevice device,GameObject actor)
        {
            if(Peering || Time.unscaledTime<peered+.35f) return true;
            var eyes=actor.GetComponentInChildren<PlayerCamera>();
            if(eyes && eyes.isActiveAndEnabled) StartCoroutine(Peers(device.transform,actor.transform,eyes));
            return false;
        }

        System.Collections.IEnumerator Peers(Transform glass,Transform body,PlayerCamera eyes)
        {
            var health=body.GetComponent<PlayerHealth>();
            var stood=body.position;
            int hearts=health.CurrentHearts;
            float Off() => Vector3.Angle(Vector3.ProjectOnPlane(body.forward,Vector3.up),glass.forward);
            Peering=true;
            if(Off()>50) body.rotation=glass.rotation;
            eyes.Glass=glass.position+Vector3.up*1.1f+glass.forward*.8f;
            yield return null;
            while(body && eyes && !health.IsDead && health.CurrentHearts>=hearts && !CampaignMenu.Open && (body.position-stood).sqrMagnitude<.09f && Off()<85 &&
                !Input.GetKeyDown(KeyCode.E) && !Input.GetKeyDown(KeyCode.Space) && Input.GetAxisRaw("Horizontal")==0 && Input.GetAxisRaw("Vertical")==0) yield return null;
            if(eyes) eyes.Glass=null;
            Peering=false;
            peered=Time.unscaledTime;
        }

        void LookAround(GameObject actor)
        {
            Stock();
            SetLevel("stock/day",clock.CurrentDay);
            var full=Grid.locations.Where(l=>l && l.kind!=Kind.Base).Select(l=>(l.kind,n:Lying(l))).Where(l=>l.n>0).OrderByDescending(l=>l.n).Take(4)
                .Select(l=>PlaceName(l.kind)).ToArray();
            string text=full.Length==0 ? "Nothing lies in the open today." : "Things lie here: "+string.Join(", ",full)+".";
            var wolf=hunt.Out.FirstOrDefault();
            if(wolf && Vector3.Distance(wolf.transform.position,actor.transform.position)<450)
            {
                MarkAll(wolf.transform.position+Vector3.up*1.6f,HudWords.Beast);
                text+=" Two eyes, over there.";
            }
            else if(!clock.IsNight && clock.CurrentDay>1) text+=" The wolf is asleep in its den.";
            foreach(string id in new[]{Crate,Pack})
                if((int)Level(id)==Closed) MarkAll(PoseOf(id).position+Vector3.up*.6f,id==Crate ? HudWords.Crate : HudWords.Crows);
            Tell(actor,text,10);
        }

        // --- the bell of the village ---------------------------------------------------------------------------

        const float BellRest=240;
        void Ring(WorldDevice bell,GameObject actor)
        {
            if(On(bell.id)) { Tell(actor,"The bell is still swinging. Give it a rest.",3); return; }
            Run(bell.id,BellRest);
            var at=bell.transform.position;
            Sound("bell",at+Vector3.up*2.2f,1,900);
            if(clock.IsNight) NoiseSystem.EmitNoise(at,300,"Bell"); // By day it would only wake him.
            hunt.Lure(at,1500,24);
            Say(clock.IsNight ? "The bell in the Village. Everybody heard it, and so did the wolf. It is on its way there." : "The bell in the Village. By day only the crows mind.",7);
            Worked(Job.Bell);
        }

        // --- a whistle ----------------------------------------------------------------------------------------------

        float whistled=-9;
        void Keys()
        {
            // Not with the same press that has just laid him down.
            if(Input.GetKeyDown(KeyCode.E) && Time.frameCount!=used && !CampaignMenu.Open && PlayerHealth.LocalPlayer) Rises(PlayerHealth.LocalPlayer.gameObject);
            if(Input.GetKeyDown(KeyCode.R) && AtBench && !CampaignMenu.Open) TryMend();
            if(CampaignTalk.On && !CampaignMenu.Open && Input.GetKeyDown(KeyCode.Space)) ListenOn();
            if(!Input.GetKeyDown(KeyCode.Q) || Cursor.lockState!=CursorLockMode.Locked || CampaignMenu.Open || Time.unscaledTime<whistled+1.6f) return;
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead) return;
            whistled=Time.unscaledTime;
            if(NetworkClient.active) CmdWhistle();
            else Whistle(me.gameObject);
        }
        [Command(requiresAuthority=false)]
        void CmdWhistle(NetworkConnectionToClient sender=null)
        {
            if(sender?.identity && !Hasty(sender)) Whistle(sender.identity.gameObject);
        }
        void Whistle(GameObject actor)
        {
            if(!ownsCampaign || !Live || !actor.TryGetComponent<PlayerHealth>(out var health) || health.IsDead) return;
            var at=actor.transform.position;
            Sound("whistle",at+Vector3.up*1.6f,.9f,110);
            NoiseSystem.EmitNoise(at,70,"Whistle");
            Track(actor,noise:20);
        }

        // --- the trader's swap -------------------------------------------------------------------------------------------

        internal CampaignRules.Swap SwapToday => CampaignRules.SwapOf(Grid.recipe.Stream(WorldRecipe.Domain.Prices,7),clock.CurrentDay);
        internal const string Swapped="swap/day",Seen="swap/seen";
        bool SwapOpen => (int)Level(Swapped)!=clock.CurrentDay;
        internal bool SwapKnown => (int)Level(Seen)==clock.CurrentDay;
        // "2 flares", "a gold bar"
        string SwapGift => SwapToday.count>1 ? $"{SwapToday.count} {Name(SwapToday.give)}s" : "a "+Name(SwapToday.give);
        internal string SwapText => $"{Name(SwapToday.want)} for {SwapGift}";

        // True when the trader took it as a swap.
        bool SwapWith(GameObject actor)
        {
            SetLevel(Seen,clock.CurrentDay);
            var inv=actor.GetComponent<PlayerInventory>();
            var s=SwapToday;
            var offer=inv.SelectedItem;
            if(!SwapOpen || !Is(offer,s.want) || Wanted(Job.Trade) && s.want=="Loot_SwampArtifact") return false;
            // One piece, not the whole stack.
            if(offer.StackCount>1) offer.SetStackCountAuthoritative(offer.StackCount-1);
            else inv.ServerConsume(inv.SelectedSlotIndex);
            SetLevel(Swapped,clock.CurrentDay);
            for(int i=0;i<s.count;i++)
            {
                var at=actor.transform.position+actor.transform.right*((i-(s.count-1)*.5f)*.5f)+actor.transform.forward*.6f;
                var thing=Give(s.give,Boards(at));
                if(i==0) inv.ServerTryAddItem(thing,inv.SelectedSlotIndex,out _);
            }
            Sound("coins",actor.transform.position+Vector3.up,.6f,16);
            Tell(actor,"“A fair swap. Don't ask where I got it.”",6);
            return true;
        }

        // --- a fire is good for more than light -------------------------------------------------------------------------------

        const int Roast=2;
        bool RoastOn(GameObject actor)
        {
            var inv=actor.GetComponent<PlayerInventory>();
            var health=actor.GetComponent<PlayerHealth>();
            if(!Is(inv.SelectedItem,"ForestMushroom")) return false;
            if(health.CurrentHearts>=health.MaxHearts) { Tell(actor,"You're not hurt. Save the mushrooms."); return true; }
            if(!inv.ServerConsumeUnits("forest_mushroom",Roast)) { Tell(actor,$"It takes {Roast} mushrooms."); return true; }
            health.Heal(1);
            Sound("brew",actor.transform.position+Vector3.up*.5f,.7f,12);
            Tell(actor,"Roasted on a stick. You got a heart back.");
            return true;
        }

        // --- the container that is not empty -----------------------------------------------------------------------------------------

        internal int Scratching { get; private set; }=-1;
        void PickScratching(int containers) => Scratching=containers>1 ? Grid.recipe.Stream(WorldRecipe.Domain.Loot,505)%containers : -1;
        internal bool Scratches(WorldDevice device) => Scratching>=0 && device.id.EndsWith("freight/"+Scratching) && !On(device.id);

        void LetOut(Vector3 at)
        {
            Sound("scratch",at,1,70);
            Sound("crows",at+Vector3.up*3,1,160);
            NoiseSystem.EmitNoise(at,170,"Container");
            hunt.Lure(at,500,18);
            Say("Something shot out of the container and into the forest. It left everything behind. The wolf will come and look.",9);
        }

        // --- the forest has to be fed ----------------------------------------------------------------------------------------------------

        internal const string Fed="fed";
        internal bool FedTonight => clock && clock.IsNight && (int)Level(Fed)==clock.CurrentDay;

        // Two relics that people carried into its bed.
        bool Feed(int day)
        {
            var gifts=spawned.Where(s=>s.Value && !s.Value.IsInInventory && Is(s.Value,"Loot_SwampArtifact") && data.collected.Contains(s.Key) &&
                Vector3.Distance(s.Value.transform.position,hunt.Lair)<9).Select(s=>s.Value).Take(2).ToArray();
            if(gifts.Length<2) return false;
            foreach(var gift in gifts) gift.OnSold();
            SetLevel(Fed,day);
            return true;
        }
    }
}
