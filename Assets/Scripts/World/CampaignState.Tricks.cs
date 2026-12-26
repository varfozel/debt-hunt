using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // What the forest does to people who feel too safe, what is told in the evening, and who comes back in the last hunt.
    public sealed partial class CampaignState
    {
        // --- said a little later, so that two messages do not fall on each other --------------------

        readonly List<(float at,string text,float seconds,int phase)> soon=new();
        // What was to be said tonight is not said in the morning: whoever sleeps skips the hours in between.
        int PhaseNow => clock ? clock.CurrentDay*2+(clock.IsNight ? 1 : 0) : 0;
        void Soon(float delay,string text,float seconds=9) => soon.Add((Time.time+delay,text,seconds,PhaseNow));
        // What belongs to his visit is said one after the other, each as long as it takes to read it.
        float thenFrom;
        void Then(string text)
        {
            if(passing || text.Length==0) return;
            float seconds=Mathf.Max(4,1.6f+text.Length/18f),at=Mathf.Max(Time.time,thenFrom);
            thenFrom=at+seconds+.7f;
            if(at<=Time.time) Say(text,seconds); else Soon(at-Time.time,text,seconds);
        }

        void Later()
        {
            for(int i=soon.Count-1;i>=0;i--)
            {
                if(Time.time<soon[i].at) continue;
                if(soon[i].phase==PhaseNow) Say(soon[i].text,soon[i].seconds);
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
            if(CampaignRules.Rule(day)==NightRule.Silence) knock=float.PositiveInfinity; // It is not heard tonight.
            if(Voiced) knock=FirstKnock();
            atDoor=0;
            SetLevel(Knocking,0);
            int missing=DueNow-game.CurrentMoney;
            if(CampaignRules.IsVisit(day+1) && missing>0) Soon(26,$"The collector comes at dawn. The cash box is ${missing} short. What is missing he takes in goods, for less than the buyer pays.",11);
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
        string caller="Stepan";
        GameObject opener;                  // the last one who opened the door of the cabin
        void Knock(float dt)
        {
            Answers(dt);
            if(atDoor>0)
            {
                atDoor-=dt;
                if(atDoor<=0) SetLevel(Knocking,0);
                if(!knocked || !knocked.opened) return;
                atDoor=0;
                Happens(Tale.LetIn,opener,whom:caller);
                if(Voiced) { LetIn(knocked); return; }
                var step=knocked.transform.position-Home.transform.position;
                step.y=0;
                // Not for as long as a bait would keep him: he has come for whoever opens.
                hunt.Lure(knocked.transform.position+step.normalized*1.6f,400,.8f);
                return;
            }
            if(Ebbs || (knock-=dt)>0) return;      // Who is gone does not knock.
            knock=Voiced ? 2 : 10;
            if(!devices.TryGetValue(Home.Socket("door"),out var door) || door.opened || Voiced && AnyRaid) return;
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
                if(Voiced ? Lingers(wolf) : Vector3.Distance(wolf.transform.position,door.transform.position)<45) return; // He would be seen knocking.
            knock=float.PositiveInfinity;
            knocked=door;
            caller=friend ?? "Stepan";
            atDoor=12;
            Sound("door_hit",door.transform.position+Vector3.up,.35f,18);
            Startle("There is a knock at the door. Nobody sleeps now.",atDoor);
            if(Voiced) { AskedIn(inside,friend,door.transform.position); return; }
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
            Near(door.transform.position,9,"It's breaking the door.",5);
        }

        internal void TowerShakes(Vector3 at)
        {
            if(Time.time<alarm) return;
            alarm=Time.time+CampaignRules.TowerHold+5;
            Near(at,11,"It's shaking the ladder. You will be thrown off in forty seconds.",6);
        }

        internal void Stirs(Vector3 at) => Near(at,14,"It's stirring. Don't move.",3);
    }
}
