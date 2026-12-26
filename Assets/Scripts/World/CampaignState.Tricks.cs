using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // What the forest does to people who feel too safe, what is told in the evening, and who comes back in the last hunt.
    public sealed partial class CampaignState
    {
        // --- said a little later, so that two messages do not fall on each other --------------------

        readonly List<(float at,string text,float seconds)> soon=new();
        void Soon(float delay,string text,float seconds=9) => soon.Add((Time.time+delay,text,seconds));
        void Later()
        {
            for(int i=soon.Count-1;i>=0;i--)
            {
                if(Time.time<soon[i].at) continue;
                Say(soon[i].text,soon[i].seconds);
                soon.RemoveAt(i);
            }
        }

        void Evening()
        {
            int day=clock.CurrentDay;
            warned.Clear();
            tolled=clock.PhaseProgress>=CampaignRules.Midnight;
            // The siege needs no tricks.
            knock=day>=2 && CampaignRules.Rule(day)!=NightRule.Siege ? Random.Range(30f,clock.CurrentPhaseDuration*.7f) : float.PositiveInfinity;
            atDoor=0;
            int missing=DueNow-game.CurrentMoney;
            if(CampaignRules.IsVisit(day+1) && missing>0) Soon(26,$"The collector comes at dawn. The cash box is ${missing} short.");
        }

        // Midnight has a voice, and whoever listens knows from where. Too close to somebody it keeps quiet.
        bool tolled;
        void Midnight()
        {
            if(tolled || game.CurrentRunState!=GameManager.RunState.Playing || clock.PhaseProgress<CampaignRules.Midnight) return;
            tolled=true;
            foreach(var wolf in hunt.Out)
            {
                bool near=false;
                foreach(var p in players.Values) near|=p && (p.transform.position-wolf.transform.position).sqrMagnitude<50*50;
                if(near) continue;
                hunt.Howl(wolf.transform.position);
                return;
            }
        }

        // --- a knock at the door ---------------------------------------------------------------------

        // It has heard our voices. Whoever opens has called the wolf to the doorstep.
        float knock=float.PositiveInfinity,atDoor;
        WorldDevice knocked;
        void Knock(float dt)
        {
            if(atDoor>0)
            {
                atDoor-=dt;
                if(!knocked || !knocked.opened) return;
                atDoor=0;
                var step=knocked.transform.position-Home.transform.position;
                step.y=0;
                // Not for as long as a bait would keep him: he has come for whoever opens.
                hunt.Lure(knocked.transform.position+step.normalized*1.6f,400,.8f);
                return;
            }
            if((knock-=dt)>0) return;
            knock=10;
            if(!devices.TryGetValue(Home.Socket("door"),out var door) || door.opened) return;
            string friend=null;
            var inside=new List<GameObject>();
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead) continue;
                if(Vector3.Distance(p.transform.position,door.transform.position)<14) inside.Add(p.gameObject);
                else if(Vector3.Distance(p.transform.position,Home.transform.position)>30) friend=NameOf(p.gameObject);
            }
            if(inside.Count==0) return;
            foreach(var wolf in hunt.Out)
                if(Vector3.Distance(wolf.transform.position,door.transform.position)<45) return; // He would be seen knocking.
            knock=float.PositiveInfinity;
            knocked=door;
            atDoor=12;
            Sound("door_hit",door.transform.position+Vector3.up,.35f,18);
            foreach(var actor in inside) Tell(actor,$"A knock at the door. “Open up, it's {friend ?? "Stepan"}.”",8);
        }

        // --- the relic tells on its carrier -------------------------------------------------------------

        internal bool Carries(PlayerHealth who,string prefab)
        {
            if(!who || !who.TryGetComponent<PlayerInventory>(out var inv)) return false;
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(Is(inv.GetSlot(i),prefab)) return true;
            return false;
        }

        float murmur;
        readonly HashSet<PlayerHealth> warned=new();
        void Relic(float dt)
        {
            if((murmur-=dt)>0) return;
            murmur=8;
            foreach(var p in players.Values)
            {
                if(!p) continue;
                var who=p.GetComponent<PlayerHealth>();
                if(who.IsDead || !Carries(who,"Loot_SwampArtifact")) continue;
                Sound("whisper",p.transform.position+Vector3.up*1.2f,.35f,12);
                if(warned.Add(who)) Tell(p.gameObject,"The wolf follows the scent of the relic. Step off your path, crouch with your light off, and let it pass.",9);
            }
        }

        // --- what the wolf does to those beside him ------------------------------------------------------

        void Near(Vector3 at,float radius,string text,float seconds)
        {
            foreach(var p in players.Values)
                if(p && !p.GetComponent<PlayerHealth>().IsDead && Vector3.Distance(p.transform.position,at)<radius) Tell(p.gameObject,text,seconds);
        }

        float alarm;
        internal void UnderAttack(WorldDevice door)
        {
            if(Time.time<alarm) return;
            alarm=Time.time+35;
            Near(door.transform.position,9,$"It's breaking the door. That takes it {(Hold(door)>30 ? "forty" : "twenty")} seconds.",6);
        }

        internal void TowerShakes(Vector3 at)
        {
            if(Time.time<alarm) return;
            alarm=Time.time+CampaignRules.TowerHold+5;
            Near(at,11,"It's shaking the ladder. You will be thrown off in forty seconds.",6);
        }

        internal void Stirs(Vector3 at) => Near(at,14,"It's stirring. Don't move.",3);

        // --- the last hunt has no dawn -------------------------------------------------------------------

        const float Carried=75;
        readonly Dictionary<PlayerHealth,float> waiting=new();
        void Return(float dt)
        {
            if(game.CurrentRunState!=GameManager.RunState.EndlessHunt) return;
            foreach(var p in players.Values)
            {
                if(!p) continue;
                var health=p.GetComponent<PlayerHealth>();
                if(!health.IsDead) { waiting.Remove(health); continue; }
                waiting.TryGetValue(health,out float t);
                if((waiting[health]=t+dt)<Carried) continue;
                waiting.Remove(health);
                var pose=session.Spawn();
                game.NotifyPlayerRevivedInField(health);
                health.RespawnWithHearts(pose.position,pose.rotation,1);
                Deliver("Flare");
                Say($"The rangers carried {NameOf(p.gameObject)} back to the cabin.");
            }
        }
    }
}
