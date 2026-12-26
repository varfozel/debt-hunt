using System;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // Nights with their own rule, the bite, death, the last hunt and the two small tricks of the forest.
    public sealed partial class CampaignState
    {
        float hum,wiped,crowRest,wispRest;
        readonly Dictionary<PlayerController,float> growls=new();

        void RestoreNight()
        {
            hunt.Players(Mathf.Max(1,players.Count));
            if(data.Finished || game.CurrentRunState==GameManager.RunState.DebtPaidDecision) { hunt.Calm(); return; }
            if(game.CurrentRunState==GameManager.RunState.EndlessHunt) hunt.Night(CampaignRules.Nights,true);
            else if(clock.IsNight)
            {
                hunt.Night(clock.CurrentDay,false,FedTonight);
                // The dusk draws what goes wrong tonight, and the file does not know it. It is drawn again: what would be over by now is over.
                Evening();
                TroubleAtDusk(clock.CurrentDay);
                RelicsAtDusk(clock.CurrentDay);
                float gone=clock.PhaseProgress*clock.CurrentPhaseDuration;
                knock=knock>gone ? knock-gone : float.PositiveInfinity;
                choke=choke>gone && !On(Choke) ? choke-gone : float.PositiveInfinity;
                talk=talk>gone ? talk-gone : float.PositiveInfinity;
            }
            else hunt.Day(clock.CurrentDay);
        }

        void Dusk(int day)
        {
            // He does not stay for the night, and neither does his offer.
            if(day==1) { if(Collector==Call.Waiting) EndMeeting(); }
            else if(CollectorHere) Settle();
            if(game.CurrentRunState!=GameManager.RunState.Playing) return;
            bool fed=Feed(day);
            hunt.Night(day,false,fed);
            Say(CampaignRules.Dusk(day),10);
            if(fed) Soon(11,CampaignRules.Rule(day)==NightRule.Siege ? "One of them found what you left in the den and stays there. The other one is coming." :
                "It found what you left in its den. Tonight it stays close to home.",8);
            wispRest=25;
            Evening();
            TroubleAtDusk(day);
            WorkAtDusk(day);
            FindsAtDusk();
            RelicsAtDusk(day);
            if(day<=2) Soon(fed ? 17 : 9,"Something glows between the trees. Relics come up at night, and by dawn they are dust.",8);
        }

        void NightIsOver(int day)
        {
            hunt.Day(day);
            SetWisp(Vector3.zero);
            foreach(var p in players.Values)
            {
                if(!p) continue;
                int bite=Bite(p);
                if(bite is <=0 or >2) continue; // It does not get worse than that.
                SetLevel(BiteId(p),bite+1);
                Tell(p.gameObject,"The bite is spreading. The growling is louder than yesterday.",6);
            }
        }

        void TickNight(float dt)
        {
            Growl(dt);
            Later();
            Wiped(dt);
            Return(dt);
            Crows(dt);
            if(!clock.IsNight) return;
            Midnight();
            Wisp(dt);
            Relic(dt);
            Pull(dt);
            Knock(dt*clock.Haste);
            CampaignVoice.Haunt(dt*clock.Haste);
            TickWork(dt);
            TickTrouble(dt*clock.Haste);
            Tins(dt);
            // The generator keeps them out and tells them where the cabin is.
            if(!On(Power) || (hum-=dt)>0) return;
            hum=17;
            NoiseSystem.EmitNoise(scenery.GeneratorPosition,75,"GeneratorHum");
        }

        // --- bite ---------------------------------------------------------------------

        internal void Bitten(PlayerHealth victim)
        {
            if(!victim) return;
            data.hits++;
            Track(victim.gameObject,bites:1);
            if(victim.IsDead) return;
            var id=BiteId(victim);
            if(Level(id)>=1) return;
            SetLevel(id,1);
            Tell(victim.gameObject,"The wolf bit you. You can feel where it is, but you growl back. A brew on the cabin stove will cure it.",11);
        }

        void Growl(float dt)
        {
            foreach(var p in players.Values)
            {
                if(!p) continue;
                int bite=Bite(p);
                if(bite<=0 || p.GetComponent<PlayerHealth>().IsDead) { growls.Remove(p); continue; }
                float left=growls.TryGetValue(p,out float t) ? t-dt : 60f/bite;
                if(left<=0)
                {
                    left=60f/bite;
                    Sound("growl",p.transform.position+Vector3.up*1.5f,.55f+.15f*bite,16+8*bite);
                    NoiseSystem.EmitNoise(p.transform.position,18+10*bite,"Bite");
                }
                growls[p]=left;
            }
        }

        // --- death --------------------------------------------------------------------

        // Nobody waits for an empty forest. The night ends a few seconds after the last heart.
        void Wiped(float dt)
        {
            if(players.Count==0 || players.Values.Any(p=>p && !p.GetComponent<PlayerHealth>().IsDead)) { wiped=0; return; }
            wiped+=dt;
            if(wiped<7) return;
            wiped=0;
            // The last hunt may well begin on the last morning, so it is asked first.
            if(game.CurrentRunState==GameManager.RunState.EndlessHunt)
            {
                clock.SetPaused(true);
                hunt.Calm();
                Finish(GameManager.RunState.Defeated);
                return;
            }
            // He counts what is in the box before the day is skipped. After the last morning there is no dawn.
            if(CollectorHere) Settle();
            if(game.CurrentRunState!=GameManager.RunState.Playing || clock.CurrentDay>=CampaignRules.LastMorning) return;
            // Nobody kept the generator running through a night that nobody saw the end of.
            if(Level(NightWork+Over)==0) SetLevel(NightWork+Over,2);
            clock.SkipToDawn();
        }

        internal void WolfBeaten(WerewolfAI wolf)
        {
            Say("The wounded wolf has gone to its den. It won't come out before dawn.",8);
        }

        internal void WolfWoken(WerewolfAI wolf) => Sound("roar",wolf.transform.position+Vector3.up*1.6f,1,90);

        // --- last hunt ------------------------------------------------------------------

        void LastHunt()
        {
            game.BeginLastHunt();
            clock.EnterPermanentNight();
            hunt.Players(Mathf.Max(1,players.Count));
            hunt.Night(CampaignRules.Nights,true);
            for(int i=0;i<Mathf.Clamp(players.Count,1,4);i++)
            {
                Deliver("HuntingWeapon");
                Deliver("Flare");
                Deliver("Flare");
            }
            Say("The debt is paid, but nobody left. Spears and flares are by the crate. Blind the wolf first, then strike.",12);
        }

        internal void WolfDied()
        {
            if(game.CurrentRunState!=GameManager.RunState.EndlessHunt) return;
            data.kills++;
            clock.SetPaused(true);
            Finish(GameManager.RunState.CompleteVictory);
        }

        // --- crows ----------------------------------------------------------------------

        // A flock sleeps in the crowns. Running underneath tells the whole forest.
        void Crows(float dt)
        {
            if((crowRest-=dt)>0) return;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || !scenery.Flock(p.transform.position,13,out int flock)) continue;
                if(!Hurrying(p)) continue;
                crowRest=70;
                var at=scenery.Flocks[flock];
                if(isServer) RpcCrows(flock);
                else scenery.TakeOff(flock);
                Sound("crows",at+Vector3.up*7,1,130);
                NoiseSystem.EmitNoise(at,95,"Crows");
                return;
            }
        }
        [ClientRpc] void RpcCrows(int flock) => scenery.TakeOff(flock);

        readonly Dictionary<PlayerController,(Vector3 at,float time,float speed)> strides=new();

        // Remote sprinting is not replicated. Measure what the owner of the campaign can see.
        bool Hurrying(PlayerController p)
        {
            var now=p.transform.position;
            if(!strides.TryGetValue(p,out var last)) { strides[p]=(now,Time.time,0); return false; }
            float span=Time.time-last.time;
            if(span<.25f) return last.speed>5.4f;
            float speed=Vector3.ProjectOnPlane(now-last.at,Vector3.up).magnitude/span;
            if(span>1 || speed>14) speed=0;
            strides[p]=(now,Time.time,speed);
            return speed>5.4f;
        }

        // --- will-o'-the-wisp ---------------------------------------------------------------

        [SyncVar] Vector3 wisp;
        internal Vector3 WispAt => wisp;
        void SetWisp(Vector3 at) { if(wisp!=at) wisp=at; }

        // Looks like a friend's torch. It walks to the wolf. Whoever still catches it finds what it guarded.
        void Wisp(float dt)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || clock.CurrentDay<2) return;
            if(wisp==Vector3.zero)
            {
                if((wispRest-=dt)>0) return;
                wispRest=20;
                var lonely=players.Values.Where(p=>p && !p.GetComponent<PlayerHealth>().IsDead &&
                    Vector3.Distance(p.transform.position,Home.transform.position)>45 &&
                    !players.Values.Any(o=>o && o!=p && Vector3.Distance(o.transform.position,p.transform.position)<25)).ToArray();
                if(lonely.Length==0) return;
                var who=lonely[UnityEngine.Random.Range(0,lonely.Length)].transform;
                var side=Quaternion.Euler(0,UnityEngine.Random.Range(-50f,50f),0)*Vector3.ProjectOnPlane(who.forward,Vector3.up).normalized;
                if(Ground(who.position+side*36,out var floor)) SetWisp(floor+Vector3.up*1.35f);
                return;
            }
            var wolf=hunt.Out.FirstOrDefault();
            var goal=wolf ? wolf.transform.position : hunt.Lair;
            PlayerController follower=null;
            float near=float.PositiveInfinity;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead) continue;
                float d=Vector3.Distance(p.transform.position,wisp);
                if(d<near) { near=d; follower=p; }
            }
            if(!follower || near>70) { SetWisp(Vector3.zero); wispRest=45; return; }
            if(near<3.2f)
            {
                var spot=wisp;
                SetWisp(Vector3.zero);
                wispRest=90;
                if(Ground(spot,out var floor)) Give("Loot_SwampArtifact",floor);
                Sound("whisper",spot,.9f,25);
                return;
            }
            // It keeps its distance, waits for the one behind and never quite runs away.
            float pace=near<11 ? 6.4f : near<26 ? 2.4f : 0;
            var to=Vector3.ProjectOnPlane(goal-wisp,Vector3.up);
            if(to.magnitude<9) pace=near<9 ? .8f : 0;
            if(pace>0 && Ground(wisp+to.normalized*pace*dt,out var next)) SetWisp(next+Vector3.up*(1.35f+.12f*Mathf.Sin(Time.time*2.3f)));
        }

        // --- marks --------------------------------------------------------------------------

        internal void Point(GameObject actor,Vector3 at)
        {
            if(NetworkClient.active) CmdPoint(at);
            else scenery.Mark(at,"");
        }
        [Command(requiresAuthority=false)]
        void CmdPoint(Vector3 at,NetworkConnectionToClient sender=null)
        {
            if(sender?.identity && Vector3.Distance(sender.identity.transform.position,at)<320 && !Hasty(sender))
                RpcPoint(at,NameOf(sender.identity.gameObject));
        }

        // Nobody can drown the others in marks and cries.
        readonly Dictionary<int,float> quiet=new();
        bool Hasty(NetworkConnectionToClient who)
        {
            if(quiet.TryGetValue(who.connectionId,out float until) && Time.unscaledTime<until) return true;
            quiet[who.connectionId]=Time.unscaledTime+.5f;
            return false;
        }
        [ClientRpc] void RpcPoint(Vector3 at,string who) => scenery.Mark(at,who);

        internal void Caw(Vector3 at)
        {
            if(NetworkClient.active) CmdCaw(at);
            else Sound("caw",at,1,120);
        }
        [Command(requiresAuthority=false)]
        void CmdCaw(Vector3 at,NetworkConnectionToClient sender=null)
        {
            if(!sender?.identity || !sender.identity.TryGetComponent<PlayerHealth>(out var health) || !health.IsDead ||
                !(at.sqrMagnitude<4e6f) || Hasty(sender)) return;
            Sound("caw",at,1,120);
            RpcPoint(at,NameOf(sender.identity.gameObject));
        }
    }
}
