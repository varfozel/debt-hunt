using System;
using System.Collections.Generic;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // Wounds, death and the rangers who come only so many times. Whoever dies alone loses the hours until he wakes, and they are played out:
    // the generator burns, the wolf comes and takes, the collector settles from the cash box.
    public sealed partial class CampaignState
    {
        internal const string RescuesAll="rescues/all",RescuesUsed="rescues/used",Fine="fines";
        const string Perished="end/dead"; // The campaign ended because nobody was left.

        internal int Rescues => Mathf.Max(0,(int)Level(RescuesAll)-(int)Level(RescuesUsed));
        internal bool Bleeding(PlayerHealth who) => who && Bite(who)>0;
        // What the rangers have cost so far. It is part of the debt, but unlike the rest of it, it is due in full at the next payment.
        internal int Fines => (int)Level(Fine);

        // A friend who joins brings one more with him. Nobody takes it away when he leaves.
        void CountRescues() => SetLevel(RescuesAll,Mathf.Max(Level(RescuesAll),CampaignRules.RescuesFor(data.crew,data.tier<=1,Signed)));

        // Two for every day: its light, then its dark. Never zero.
        int Half => clock.CurrentDay*2+(clock.IsNight ? 1 : 0);

        WorldCampaign.Survivor ProfileOf(PlayerController p)
        {
            foreach(var pair in players) if(pair.Value==p) return data.survivors.Find(s=>s.key==pair.Key);
            return null;
        }

        // Everybody who is here is dead.
        bool Nobody()
        {
            bool any=false;
            foreach(var p in players.Values)
            {
                if(!p) continue;
                if(!p.GetComponent<PlayerHealth>().IsDead) return false;
                any=true;
            }
            return any;
        }

        // --- blood ------------------------------------------------------------------------------------

        // In a first campaign the first night takes everything but the last heart.
        internal bool Spared => ownsCampaign && data.tier<=1 && clock.CurrentDay==1 && clock.IsNight && game.CurrentRunState==GameManager.RunState.Playing;

        internal void Bitten(PlayerHealth victim)
        {
            if(!victim) return;
            data.hits++;
            Track(victim.gameObject,bites:1);
            if(victim.IsDead) return;
            if(Indoors(victim.transform.position)) { bittenAtHome[victim]=clock.CurrentDay; SetLevel(BiteId(victim)+AtHomeToo,clock.CurrentDay); }
            var id=BiteId(victim);
            if(Level(id)<1)
            {
                SetLevel(id,1);
                Tell(victim.gameObject,"You are bleeding, and the wolf can smell it. A brew, a medkit or a ration in the village stops it. Until then crouch with your light off.",11);
            }
            SaveNow(); // Quitting does not close a wound.
        }

        // In a first campaign the cabin costs everybody one bite a night. After that it goes for the things in there.
        const string AtHomeToo="/home";
        readonly Dictionary<PlayerHealth,int> bittenAtHome=new();
        internal bool Spares(PlayerHealth who)
        {
            if(data.tier>1 || !who || !clock.IsNight || clock.IsPermanentNight) return false;
            // The first night of all: when its visit is over it lets everybody go, so the glow in the forest can be fetched.
            if(clock.CurrentDay==1 && On(GoneTonight)) return true;
            if(!Indoors(who.transform.position)) return false;
            if(!bittenAtHome.TryGetValue(who,out int day)) bittenAtHome[who]=day=(int)Level(BiteId(who)+AtHomeToo);
            return day==clock.CurrentDay;
        }

        float drip;
        void Bleed(float dt)
        {
            if((drip-=dt)>0) return;
            drip=CampaignRules.BloodEvery;
            foreach(var p in players.Values)
            {
                if(!p || Bite(p)<=0 || p.GetComponent<PlayerHealth>().IsDead || hunt.Barred(p.transform.position)) continue;
                if(p.IsCrouching && !(p.TryGetComponent(out PlayerFlashlight lamp) && lamp.IsOn)) continue;
                hunt.Call(p.transform.position,CampaignRules.BloodRange);
            }
        }

        // Every way to get a heart back closes the wound as well. There are three: brew, medkit, ration.
        internal void Treated(PlayerHealth who)
        {
            if(!ownsCampaign || !Bleeding(who)) return;
            SetLevel(BiteId(who),0);
            data.cured++;
            Tell(who.gameObject,"The bleeding has stopped. The wolf has lost your scent.",6);
        }

        void NightIsOver(int day)
        {
            hunt.Day(day);
            SetWisp(Vector3.zero);
            foreach(var p in players.Values)
            {
                if(!p) continue;
                int bite=Bite(p);
                if(bite<=0) continue;
                if(bite<CampaignRules.Bled) SetLevel(BiteId(p),++bite);
                var health=p.GetComponent<PlayerHealth>();
                if(bite>=CampaignRules.Bled && health.CurrentHearts>1) health.RestoreHearts(1);
                Tell(p.gameObject,"You are still bleeding. Sleep does not heal it, and the wolf knows where you are.",6);
            }
        }

        // --- the moment of death ------------------------------------------------------------------------

        sealed class LostBag { public DeathBackpack bag; public string key; }
        readonly List<LostBag> bags=new();

        void Fell(PlayerHealth victim)
        {
            data.deaths++;
            Track(victim.gameObject,deaths:1);
            SetLevel(BiteId(victim),0); // The dead do not bleed.
            var player=victim.GetComponent<PlayerController>();
            LetGo(player);
            if(ProfileOf(player) is {} profile)
            {
                profile.fell=Half;
                profile.order=data.deaths;
                if(victim.LastDeathBackpack) bags.Add(new LostBag {bag=victim.LastDeathBackpack,key=profile.key});
            }
            if(!Nobody())
            {
                bool hunted=game.CurrentRunState==GameManager.RunState.EndlessHunt;
                string who=NameOf(victim.gameObject);
                Say(Rescues<=0 ? $"{who} is dead, and the rangers do not come any more. Only a defibrillator can bring them back." :
                    hunted ? $"{who} is dead. The rangers will carry them to the cabin in about a minute. Stay alive until then." :
                    $"{who} is dead. The rangers will carry them to the cabin at {(clock.IsNight ? "dawn" : "dusk")}. Their things lie where they fell, until dawn.",9);
            }
            SaveNow(); // And quitting does not raise the dead.
        }

        // What fits into no backpack falls beside it and stays, and so does a machine: without it nothing of its kind could ever be mended.
        internal void Shed(List<LootItem> carried,Vector3 at)
        {
            if(!ownsCampaign) return;
            int n=0;
            for(int i=carried.Count-1;i>=0;i--)
            {
                var item=carried[i];
                if(!item || !CampaignRules.Heavy(item.Prefab) && CampaignRules.MachineFor(item.Prefab)==CampaignRules.Craft.None) continue;
                carried.RemoveAt(i);
                var p=at+Quaternion.Euler(0,n++*70,0)*Vector3.forward*.9f+Vector3.up*.8f;
                if(Physics.Linecast(at+Vector3.up*.8f,p,~0,QueryTriggerInteraction.Ignore)) p=at+Vector3.up*.8f;
                if(Physics.Raycast(p,Vector3.down,out var under,30,~0,QueryTriggerInteraction.Ignore)) p=under.point;
                p=Clear(p,item);
                item.DropToWorldAuthoritative(p+Vector3.up*Rest(item),Slope(p+Vector3.up*.1f));
            }
        }

        // Dawn takes what nobody has fetched. The bag of somebody who is still dead stays: there he can be raised.
        void LoseBags()
        {
            foreach(var lost in bags)
            {
                if(!lost.bag) continue;
                foreach(var item in lost.bag.Contents())
                {
                    foreach(var pair in spawned) if(pair.Value==item) { data.Take(pair.Key); break; }
                    lost.bag.Discard(item);
                    item.OnSold();
                }
            }
            bags.RemoveAll(b=>!b.bag);
            dirty=true;
        }

        // --- the rangers ----------------------------------------------------------------------------------

        readonly List<(PlayerController who,WorldCampaign.Survivor profile)> fetched=new();

        // At dawn and at dusk they fetch whoever fell before, the first one first. One heart, and the bill.
        int CarryHome()
        {
            fetched.Clear();
            foreach(var pair in players)
                if(pair.Value && pair.Value.GetComponent<PlayerHealth>().IsDead && data.survivors.Find(s=>s.key==pair.Key) is {} profile && profile.fell<Half)
                    fetched.Add((pair.Value,profile));
            fetched.Sort((a,b)=>a.profile.order.CompareTo(b.profile.order));
            int back=0;
            string who="";
            foreach(var (p,profile) in fetched)
            {
                if(Rescues<=0) break;
                SetLevel(RescuesUsed,Level(RescuesUsed)+1);
                Wake(p,back++);
                profile.fell=0;
                who=who.Length==0 ? NameOf(p.gameObject) : who+" and "+NameOf(p.gameObject);
            }
            if(back==0) return 0;
            Charge(back);
            if(!passing) Sound("rangers",scenery.Gates[0].position+Vector3.up,1,110);
            if(!passing) Say($"The rangers carried {who} back to the cabin. {Bill(back)} {CampaignRules.Again(Rescues)}",10);
            return back;
        }

        string Bill(int back) => game.IsDebtPaid ? $"That cost ${back*CampaignRules.ReviveCost} from the cash box." :
            $"That puts ${back*CampaignRules.ReviveCost} on the next payment.";

        void Charge(int back)
        {
            int cost=back*CampaignRules.ReviveCost;
            // A debt that is paid does not grow again.
            if(game.IsDebtPaid)
            {
                cost=Mathf.Min(cost,game.CurrentMoney);
                if(cost>0) game.SpendMoney(cost);
                SetLevel(OwnMoney,Mathf.Max(0,Own-cost));
                return;
            }
            SetLevel(Fine,Fines+cost);
            game.SetDebt(game.TargetDebt+cost);
        }

        void Wake(PlayerController p,int slot)
        {
            var health=p.GetComponent<PlayerHealth>();
            game.NotifyPlayerRevivedInField(health);
            var pose=Bedside(slot);
            health.RespawnWithHearts(pose.position,pose.rotation,1);
        }

        // Before the last hunt nobody is left lying.
        void Raise()
        {
            if(Signed.Has(Clause.NoRangers)) return; // Nobody means nobody.
            int slot=0;
            foreach(var p in players.Values)
            {
                if(!p || !p.GetComponent<PlayerHealth>().IsDead) continue;
                Wake(p,slot++);
                if(ProfileOf(p) is {} profile) profile.fell=0;
            }
        }

        // On the boards of the cabin, house metres: the bunk stands to the right at the back, the way in is at the front.
        static readonly Vector2[] bedside={new(1.2f,1.1f),new(.3f,.9f),new(1.1f,.1f),new(.1f,-.2f),new(-.7f,.7f),new(.8f,-1),new(-.4f,-1.2f)};
        Pose Bedside(int slot)
        {
            Physics.SyncTransforms();
            for(int i=0;i<bedside.Length;i++)
            {
                var spot=bedside[(slot+i)%bedside.Length];
                var above=Home.transform.TransformPoint(spot.x,1.4f,spot.y);
                if(!Physics.Raycast(above,Vector3.down,out var floor,2.2f,~0,QueryTriggerInteraction.Ignore)) continue;
                var foot=floor.point+Vector3.up*.06f;
                if(Mathf.Abs(Home.transform.InverseTransformPoint(foot).y-Home.transform.InverseTransformPoint(above).y)<.9f || !Standable(foot)) continue;
                var door=Home.transform.TransformPoint(0,0,-2.6f)-foot;
                door.y=0;
                return new Pose(foot,Quaternion.LookRotation(door));
            }
            return session.Spawn(slot);
        }

        // Room for somebody who stands. The living and the dead count, things on the floor do not.
        static bool Standable(Vector3 foot)
        {
            const float r=.36f;
            int n=Physics.OverlapCapsuleNonAlloc(foot+Vector3.up*(r+.08f),foot+Vector3.up*(1.8f-r),r,crowd,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(crowd[i] is not TerrainCollider && !crowd[i].GetComponentInParent<LootItem>()) return false;
            foreach(var other in PlayerHealth.AllPlayers)
                if(other && !other.IsDead && (other.transform.position-foot).sqrMagnitude<1) return false;  // an arm's length
            return true;
        }

        // --- nobody is left awake ---------------------------------------------------------------------------

        float wiped,overdue;
        bool passing;                                  // The hours run by unseen: nothing is said and nothing is heard.
        readonly List<string> meanwhile=new();


        void Wiped(float dt)
        {
            if(!Nobody())
            {
                wiped=0;
                // Somebody left dead and came back days later, or a new friend brought one more rescue with him.
                if((overdue-=dt)>0) return;
                overdue=2;
                if(game.CurrentRunState==GameManager.RunState.Playing) CarryHome();
                return;
            }
            clock.Haste=0; // The last minute of a night does not run out while it is getting dark before his eyes.
            wiped+=dt;
            if(wiped<CampaignRules.LastBreath) return;
            wiped=0;
            if(game.CurrentRunState==GameManager.RunState.EndlessHunt || game.CurrentRunState==GameManager.RunState.Playing && Rescues<=0)
            {
                SetLevel(Perished,1);
                clock.SetPaused(true);
                hunt.Calm();
                Finish(GameManager.RunState.Defeated);
                return;
            }
            if(game.CurrentRunState==GameManager.RunState.Playing) Pass();
        }

        void Pass()
        {
            bool alone=players.Count<=1,playing=true,ran=On(Power);
            int fell=0,back=0,used=(int)Level(RescuesUsed);
            foreach(var p in players.Values) if(p && ProfileOf(p) is {} profile) fell=Mathf.Max(fell,profile.fell);
            float before=fuel,burned=0;
            string visit=null;
            bool Playing() => playing=playing && game.CurrentRunState==GameManager.RunState.Playing;
            void Settled()
            {
                if(!CollectorHere) return;
                int had=game.CurrentMoney,due=DueNow,struck=strikes;
                Settle();
                visit=strikes>struck ? $"The collector found ${due-had} too little in the cash box. He took the generator until tomorrow." :
                    had>game.CurrentMoney ? $"The collector took ${had-game.CurrentMoney} from the cash box." : "The collector came, counted and left.";
            }
            void Hours(float seconds)
            {
                // The night knows by itself what its hours cost.
                bool dark=clock.IsNight;
                if(dark)
                {
                    float tank=fuel;
                    var gone=PlayOutNight();
                    burned+=Mathf.Max(0,tank-fuel);
                    string took="";
                    for(int i=0;i<gone.Count;i++) took+=(i==0 ? "" : i==gone.Count-1 ? " and " : ", ")+Named(Loaded(gone[i],out _));
                    if(took.Length>0) meanwhile.Add($"The wolf came for what you had, and took {took}.");
                }
                for(float left=seconds;left>0 && Playing();left--)
                {
                    float dt=Mathf.Min(1,left),tank=fuel;
                    clock.Advance(dt);
                    TickTimers(dt);
                    if(dark) continue;
                    TickBase(dt);
                    burned+=Mathf.Max(0,tank-fuel);
                }
            }
            passing=true;
            meanwhile.Clear();
            try
            {
                if(clock.IsPaused) clock.SetPaused(false); // The first morning may stand still.
                LoseBags();
                // It may have become light or dark in the seconds in which he fell.
                if(fell<Half) CarryHome();
                else
                {
                    Settled();
                    if(Playing())
                    {
                        Hours(clock.PhaseTimeRemaining);
                        if(Playing())
                        {
                            if(clock.IsNight) clock.SkipToDawn();
                            else clock.SkipToDusk();
                        }
                    }
                }
                if(alone && (fell&1)==1 && !clock.IsNight && Playing())
                {
                    Settled();
                    if(Playing()) Hours((CampaignRules.Noon-clock.PhaseProgress)*clock.CurrentPhaseDuration);
                }
                back=(int)Level(RescuesUsed)-used;
            }
            finally { passing=false; }
            dirty=true;
            SaveNow();
            if(game.CurrentRunState!=GameManager.RunState.Playing) return; // Another page is open now, and it says what happened.
            if(Collector==Call.Leaving && alone) SetCall(Call.None); // He has long since driven off.
            var text=new System.Text.StringBuilder(alone ? "The rangers carried you home. " : "The rangers carried you home, all they could. ");
            text.Append(clock.IsNight ? $"Night {clock.CurrentDay} is falling." : alone && (fell&1)==1 ? $"It is noon of day {clock.CurrentDay}." : $"It is the dawn of day {clock.CurrentDay}.");
            if(meanwhile.Count<2)
            {
                if(ran && fuel<=0) meanwhile.Add(before>0 ? "The generator ran until the tank was empty." : "The tank is empty.");
                else if(burned>=1) meanwhile.Add($"The generator burned {Mathf.RoundToInt(burned)} fuel.");
            }
            if(visit!=null) meanwhile.Insert(0,visit);
            text.Append('\n');
            for(int i=0;i<meanwhile.Count && i<3;i++) text.Append('\n').Append(meanwhile[i]);
            text.Append("\n\nWhat you carried is gone. ").Append(Bill(back)).Append('\n').Append(CampaignRules.Again(Rescues));
            Darken(text.ToString(),9);
            if(clock.IsNight) Soon(9,DuskText(clock.CurrentDay),10);
        }

        void Darken(string text,float seconds)
        {
            if(isServer) RpcDarken(text,seconds);
            else CampaignDark.Show(text,seconds);
        }
        [ClientRpc] void RpcDarken(string text,float seconds) => CampaignDark.Show(text,seconds);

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
                if(Rescues<=0) continue;
                waiting.TryGetValue(health,out float t);
                if((waiting[health]=t+dt)<Carried) continue;
                waiting.Remove(health);
                SetLevel(RescuesUsed,Level(RescuesUsed)+1);
                Wake(p,0);
                Deliver("Flare");
                Sound("rangers",scenery.Gates[0].position+Vector3.up,1,110);
                Say($"The rangers carried {NameOf(p.gameObject)} back to the cabin. {CampaignRules.Again(Rescues)}");
            }
        }

        // --- the file ---------------------------------------------------------------------------------------

        void SaveBags(HashSet<string> carried)
        {
            data.bags.Clear();
            foreach(var lost in bags)
            {
                if(!lost.bag) continue;
                var bag=new WorldCampaign.Bag {key=lost.key,position=lost.bag.transform.position,turn=lost.bag.transform.eulerAngles.y};
                foreach(var item in lost.bag.Contents())
                    foreach(var pair in spawned)
                        if(pair.Value==item)
                        {
                            if(carried.Add(pair.Key)) { data.Take(pair.Key); bag.items.Add(Record(pair.Key,item)); }
                            break;
                        }
                if(bag.items.Count>0) data.bags.Add(bag);
            }
        }

        void RestoreBags()
        {
            foreach(var bag in data.bags)
            {
                var items=new List<LootItem>();
                foreach(var item in bag.items)
                {
                    item.position=bag.position;
                    if(Spawn(item) is LootItem thing) items.Add(thing);
                }
                if(items.Count>0) Lay(bag.key,null,bag.position,bag.turn,items);
            }
        }

        void Lay(string key,PlayerHealth owner,Vector3 at,float turn,List<LootItem> items)
        {
            var model=(owner ? owner : CoopCatalogue.Load().playerPrefab.GetComponent<PlayerHealth>()).BagModel;
            var bag=PlayerHealth.LayBag(model,owner,NamedBefore(key),items,at,Quaternion.Euler(0,turn,0));
            bags.Add(new LostBag {bag=bag,key=key});
        }
        string NamedBefore(string key) => data.deeds.Find(d=>d.key==key)?.name is {Length:>0} name ? name : "Debtor";

        // He comes back, and what he left lies there. The dead find their own bag, or whoever has a defibrillator would have nothing to kneel at.
        void Rejoin(string key,PlayerHealth health,WorldCampaign.Survivor saved)
        {
            bool found=false;
            foreach(var lost in bags)
                if(lost.key==key && lost.bag) { if(health.IsDead) lost.bag.Link(health); found=true; }
            if(health.IsDead && !found) Lay(key,health,saved.at+Vector3.up*.24f,saved.turn,new List<LootItem>());
        }

        void SaveStand(WorldCampaign.Survivor profile,PlayerController actor)
        {
            profile.at=actor.transform.position;
            profile.turn=actor.transform.eulerAngles.y;
            profile.stood=Half;
        }

        // Where somebody stood when he left, as long as it is still the same day or night. The dead always lie where they fell.
        internal bool WhereHeStood(string key,out Pose pose)
        {
            pose=default;
            var saved=data?.survivors.Find(s=>s.key==key);
            if(saved==null || saved.stood==0 || saved.hearts>0 && saved.stood!=Half || !Grid.At(saved.at)) return false;
            pose=new Pose(saved.at,Quaternion.Euler(0,saved.turn,0));
            Physics.SyncTransforms();
            pose.position+=Vector3.up*.05f;
            return saved.hearts<=0 || Standable(pose.position) || StandsNear(saved.at,out pose.position);
        }

        // Up at a railing, under a log, where a friend stands by now: beside it. Leaving the game must not be the short way home.
        bool StandsNear(Vector3 at,out Vector3 foot)
        {
            bool Try(Vector3 p,float up,float down,bool open,out Vector3 stands)
            {
                stands=p;
                if(!Physics.Raycast(p+Vector3.up*up,Vector3.down,out var floor,up+down,~0,QueryTriggerInteraction.Ignore) || floor.normal.y<.7f) return false;
                stands=floor.point+Vector3.up*.05f;
                // Not through a wall, as long as there is another place.
                return Standable(stands) && !(open && Physics.Linecast(at+Vector3.up*.9f,stands+Vector3.up*.9f,~0,QueryTriggerInteraction.Ignore));
            }
            for(int pass=0;pass<2;pass++)
                for(float far=.25f;far<=6;far+=far<2 ? .25f : .5f)
                    for(int i=0;i<16;i++)
                        if(Try(at+Quaternion.Euler(0,i*22.5f,0)*Vector3.forward*far,1,1.4f,pass==0,out foot)) return true;
            for(float far=0;far<=40;far+=far<6 ? .75f : 2)
                for(int i=0;i<16;i++)
                    if(Ground(at+Quaternion.Euler(0,i*22.5f,0)*Vector3.forward*far,out var soil) && !Steep(soil) && Try(soil,1,1.4f,false,out foot)) return true;
            foot=at;
            return false;
        }
    }
}
