using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;
using UnityEngine.AI;
using End=GameManager.RunState;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Job=DebtHunt.World.CampaignRules.Job;
using Task=DebtHunt.World.CampaignRules.Work;

namespace DebtHunt.World
{
    // Two games, second part: the guest uses everything the forest offers besides loot, and both look at what became of it.
    internal sealed partial class CampaignAutotest
    {
        bool friendGuarded;                                             // the host keeps the hearts of his guest full
        static readonly Task together=new() {job=Job.Sell,prefab="Loot_ScrapMetal",need=2,pay=90};
        static readonly Task atTheMast=new() {job=Job.Listen,place=(WorldPoiKind)(int)Kind.Radio,need=1,pay=260};

        void Strip(PlayerHealth who) { var inv=who.GetComponent<PlayerInventory>(); for(int i=0;i<PlayerInventory.SlotCount;i++) inv.ServerConsume(i); }
        void Give(string prefab,int count=1)
        {
            Strip(Friend);
            Need(prefab+" for the friend",State.TestHand(Friend.GetComponent<PlayerController>(),prefab,count));
        }
        IEnumerator Gets(string prefab)
        {
            yield return Soon(prefab+" is in the pocket",10,()=>Count(prefab)>0);
            Pick(prefab);
            yield return Rest(.5f);                                     // the host has to know what is in the hand
        }
        // In a game with a network the host's own key travels, too. It takes effect a frame later.
        IEnumerator PowerOn()
        {
            State.TestTank(CampaignRules.TankSize);
            EmptyPockets();
            if(!State.On(CampaignState.Power)) yield return Approach(Device(State.Home.Socket("generator")));
            yield return Rest(.3f);
            Need("the fence is live",State.On(CampaignState.Power));
            Inside();
        }
        void Yard(float ahead=3)
        {
            var home=State.Home.transform;
            var p=Doorstep()-home.forward*ahead;
            Warp(State.Ground(p,out var floor) ? floor : p,Quaternion.LookRotation(-home.forward).eulerAngles.y);
        }

        // --- what both can see -----------------------------------------------------------------------------------------

        static Transform PartOf(Transform whole,string name) => whole ? whole.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t!=whole && t.name==name) : null;

        // What the scenery makes of the levels. Also a guest who comes later has to see the same.
        string Apparent()
        {
            var lines=new List<string>();
            void Shown(string id,Transform body,params string[] parts)
            {
                if(!body || !body.gameObject.activeSelf) return;
                lines.Add(FormattableString.Invariant($"{id} {body.position.x:0.0} {body.position.y:0.0} {body.position.z:0.0} turned {body.eulerAngles.y:0}")+
                    string.Concat(parts.Select(n=>PartOf(body,n) is Transform t && t ? t.gameObject.activeSelf ? $", {n}" : $", no {n}" : $", {n} is missing")));
            }
            var s=State.Scenery;
            for(int i=0;i<s.TrapBodies.Length;i++) Shown(CampaignState.TrapIds[i],s.TrapBodies[i],"Open","Shut");
            Shown(CampaignState.Crate,s.LostCrate,"Lid");
            Shown(CampaignState.Pack,s.DeadPack,"Full");
            var door=PartOf(s.Safe,"Door");
            lines.Add("door of the safe: "+(door ? Mathf.RoundToInt(door.localEulerAngles.y).ToString() : "missing"));
            lines.Add(Fitted());
            return string.Join("\n",lines);
        }

        static readonly string[] fitted={"DH_BRACES_V01","DH_TINS_V01","DH_YARD_LIGHT_V01"};
        static string Fitted()
        {
            var all=FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            return string.Join("\n",fitted.Select(name=>$"{name} x{all.Count(t=>t.gameObject.activeSelf && t.name==name)}"));
        }

        static string Loot(Vector3 at,float within) => string.Join("\n",FindObjectsByType<LootItem>(FindObjectsSortMode.None)
            .Where(i=>!i.IsInInventory && Vector3.Distance(i.transform.position,at)<within)
            .Select(i=>FormattableString.Invariant($"{i.name.Replace("(Clone)","")} x{i.StackCount} {i.transform.position.x:0.0} {i.transform.position.z:0.0}")).OrderBy(l=>l,StringComparer.Ordinal));
        static int Pieces(string list) => list.Length==0 ? 0 : list.Split('\n').Length;

        // The picture of a thing has arrived where the thing is.
        bool Rests(LootItem item)
        {
            var shown=item.transform.Find("Visual");
            return shown && State.TestPrefabs.TryGetValue(item.name.Replace("(Clone)",""),out var model) &&
                (shown.localPosition-model.transform.Find("Visual").localPosition).sqrMagnitude<.0004f;
        }

        // --- fittings ----------------------------------------------------------------------------------------------------

        IEnumerator HostFits()
        {
            Money(CampaignRules.Fittings.Sum(f=>f.price)+35);
            Flag("fit");
            yield return Meet("fitted",120);
            Same("he has paid for all of it once",Bank.CurrentMoney,35);
            foreach(var f in CampaignRules.Fittings) Check(f.name+": it is here, too",State.On(f.id));
            Around("the braces count for the wolf",State.Hold(Device(State.Home.Socket("door"))),CampaignRules.DoorHold*2,.1);
            yield return Rest(.5f);
            Flag("fittings",Fitted()+"\n"+State.Word("stock"));
            yield return Meet("fittings-seen",60);
        }

        IEnumerator GuestFits()
        {
            yield return Meet("fit",60);
            yield return Soon("there is money for it",10,()=>Bank.CurrentMoney==CampaignRules.Fittings.Sum(f=>f.price)+35,()=>Bank.CurrentMoney);
            yield return Approach(Device(State.Home.Socket("radio")));
            CampaignMenu.Close();
            for(int i=0;i<CampaignRules.Fittings.Length;i++)
            {
                var f=CampaignRules.Fittings[i];
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                State.Buy(CampaignState.FirstFitting+i,Me.gameObject);
                yield return Soon(f.name+": in place",10,()=>State.On(f.id));
            }
            yield return Soon("paid once for each",10,()=>Bank.CurrentMoney==35,()=>Bank.CurrentMoney);
            Check("the ranger's map knows what lies where, here, too",State.Word("stock").Length>4,State.Word("stock"));
            Flag("fitted");
            string theirs="";
            yield return Meet("fittings",60,t=>theirs=t);
            Compare("the cabin looks the same",theirs,Fitted()+"\n"+State.Word("stock"));
            foreach(var name in fitted) Check(name+" hangs there",!Fitted().Contains(name+" x0"));
            Flag("fittings-seen");
        }

        // --- thrown and dropped --------------------------------------------------------------------------------------------

        IEnumerator HostSeesThrow()
        {
            Give("Loot_ScrapMetal");
            Flag("stone");
            foreach(string way in new[]{"thrown","dropped"})
            {
                string text="";
                yield return Meet(way,90,t=>text=t);
                Need(way+": it is known here, too",NetworkServer.spawned.TryGetValue(uint.Parse(text.Split(' ')[3]),out var thing) && thing);
                var item=thing.GetComponent<LootItem>();
                Around(way+": it lies where he sees it",Vector3.Distance(item.transform.position,Point(text)),0,.1);
                Check(way+": and so does its picture",Rests(item));
                Check(way+": it lies well",Lies(item)=="",Lies(item));
                Flag(way+"-seen");
            }
        }

        IEnumerator GuestThrows()
        {
            yield return Meet("stone",60);
            Yard();
            yield return Gets("Loot_ScrapMetal");
            var thing=Bag.SelectedItem;
            yield return Rest(1);
            Look(Eye.transform.position+Me.transform.forward*9+Vector3.up*1.6f);
            var from=Feet;
            Need("the left button throws it",State.UseHeld(Bag));
            yield return Soon("it has left the hand",10,()=>Count("Loot_ScrapMetal")==0 && !thing.IsInInventory);
            bool flew=false;
            for(double end=Real+3.5;Real<end;) { flew|=!Rests(thing); yield return null; }
            Check("it is seen flying",flew);
            Check("and it comes to rest",Rests(thing));
            Check("some way off",Flat(thing.transform.position,from) is >3 and <26,$"{Flat(thing.transform.position,from):0.0} m");
            Flag("thrown",Put(thing.transform.position)+" "+thing.netId);
            yield return Meet("thrown-seen",60);
            yield return PickUp(thing,"Loot_ScrapMetal");
            Need("G lets it fall",Bag.DropSelectedItem());
            yield return Soon("the hand is empty",10,()=>Count("Loot_ScrapMetal")==0 && !thing.IsInInventory);
            yield return Rest(1.5f);
            Check("it lies at his feet",Rests(thing) && Vector3.Distance(thing.transform.position,Feet)<2.2f,$"{Vector3.Distance(thing.transform.position,Feet):0.0} m");
            Flag("dropped",Put(thing.transform.position)+" "+thing.netId);
            yield return Meet("dropped-seen",60);
        }

        // --- iron in the grass ----------------------------------------------------------------------------------------------

        IEnumerator HostSeesTrap()
        {
            friendGuarded=true;
            if(Owned) Give("Trap"); else Strip(Friend);
            Flag("trap",Owned ? "own" : "none");
            if(Owned)
            {
                string id="";
                yield return Meet("trap-set",90,t=>id=t);
                Same("it is armed here, too",(int)State.Level(id),CampaignState.Armed);
                Check("it can be seen",Device(id).gameObject.activeInHierarchy);
                Flag("trap-seen",Put(Device(id).transform.position));
                yield return Meet("trap-lifted",90);
                Check("it is gone here, too",State.Level(id)==0 && !Device(id).gameObject.activeInHierarchy,State.Level(id));
            }
            string wild="";
            yield return Meet("caught",120,t=>wild=t);
            Same("it has snapped here, too",(int)State.Level(wild),CampaignState.Snapped);
            Check("it holds only the one who stepped in",State.HeldUntil==0 && !Me.Held);
            Check("the one it held is where he says",Flat(Friend.transform.position,State.PoseOf(wild).position)<2,$"{Flat(Friend.transform.position,State.PoseOf(wild).position):0.0} m from it");
            Flag("caught-seen",Apparent());
            yield return Meet("trap-over",60);
            friendGuarded=false;
        }

        IEnumerator GuestTraps()
        {
            string what="";
            yield return Meet("trap",60,t=>what=t);
            if(what=="own")
            {
                Yard(4);
                yield return Gets("Trap");
                yield return Rest(1);
                var before=Traps(CampaignState.Armed);
                // It wants level ground. Somebody who hears that turns round and tries again.
                bool Set() => Traps(CampaignState.Armed).Length==before.Length+1 && Count("Trap")==0;
                for(int a=0;a<6 && !Set();a++)
                {
                    Me.transform.rotation*=Quaternion.Euler(0,a*60,0);
                    Look(Feet+Me.transform.forward*2);
                    Need("the left button takes it",State.UseHeld(Bag));
                    for(double end=Real+1.5;Real<end && !Set();) yield return null;
                }
                Need("it is set",Set(),said.Count>0 ? said[^1] : "nothing was said");
                string mine=Traps(CampaignState.Armed).Except(before).First();
                Check("it holds nobody who has just set it",State.HeldUntil==0);
                Flag("trap-set",mine);
                var there=Vector3.zero;
                yield return Meet("trap-seen",60,t=>there=Point(t));
                Around("both see it in one place",Vector3.Distance(Device(mine).transform.position,there),0,.05);
                yield return Rest(1.5f);
                yield return Approach(Device(mine));
                yield return Soon("E lifts it",10,()=>State.Level(mine)==0 && Count("Trap")==1);
                Flag("trap-lifted");
            }
            else Note("this build has no bear trap in its catalogue");
            // Not one of those around the den: he sleeps there.
            string wild=CampaignState.TrapIds.Take(CampaignRules.WildTraps).Reverse().FirstOrDefault(id=>(int)State.Level(id)==CampaignState.Armed);
            Need("a rusty one lies somewhere",wild!=null);
            Warp(State.PoseOf(wild).position);
            yield return Soon("it snaps shut around his boot",10,()=>(int)State.Level(wild)==CampaignState.Snapped && State.HeldUntil>0,()=>State.Level(wild));
            double since=Real;
            Check("he goes nowhere",Me.Held);
            yield return Soon("it lets go",10,()=>State.HeldUntil==0 && !Me.Held);
            Around("after a while",Real-since,CampaignRules.TrapPlayer,.7);
            Flag("caught",wild);
            string theirs="";
            yield return Meet("caught-seen",60,t=>theirs=t);
            Compare("all traps look the same",theirs,Apparent());
            Flag("trap-over");
        }

        // --- the job of the day ------------------------------------------------------------------------------------------------

        string Offers() => string.Join("; ",new[]{false,true}.Select(night=>$"{Title(State.Work(night))} {State.WorkText(night)}"));

        IEnumerator HostShares()
        {
            friendGuarded=true;
            Strip(Friend);
            EmptyPockets();
            Money(100);
            var w=State.Work(false);
            Flag("offer",Offers());
            yield return Meet("job-done",150);
            Check("the job of the day is done here, too",State.WorkDone(false));
            Same("and paid once",Bank.CurrentMoney,100+w.pay);
            byDay.SetValue(State,together);
            State.TestLevel(DayWork,0);
            State.TestLevel(DayWork+"/done",0);
            Give("Loot_ScrapMetal");
            Flag("together");
            yield return Meet("half",90);
            Same("his piece counts",State.WorkHave(false),1);
            int before=Bank.CurrentMoney,worth=State.Worth(Hold("Loot_ScrapMetal"));
            yield return Approach(Device(Bench));
            yield return Rest(.3f);
            Check("mine makes it whole",State.WorkDone(false));
            Same("paid, and the goods, too",Bank.CurrentMoney,before+worth+together.pay);
            Flag("whole");
            friendGuarded=false;
        }

        IEnumerator GuestShares()
        {
            string offer="";
            yield return Meet("offer",60,t=>offer=t);
            Same("the radio offers both the same",Offers(),offer);
            var w=State.Work(false);
            Same("the first errand is a note",w.job,Job.Read);
            int before=Bank.CurrentMoney;
            yield return Approach(Device(State.Home.Socket("note/"+(int)w.place)));
            CampaignMenu.Close();
            yield return Soon("the guest can do it",10,()=>State.WorkDone(false) && Bank.CurrentMoney==before+w.pay,()=>$"${Bank.CurrentMoney}, done {State.WorkDone(false)}");
            Flag("job-done");
            yield return Meet("together",60);
            byDay.SetValue(State,together);
            yield return Gets("Loot_ScrapMetal");
            yield return Approach(Device(Bench));
            yield return Soon("one of two",10,()=>State.WorkHave(false)==1,()=>State.WorkHave(false));
            Flag("half");
            yield return Meet("whole",60);
            yield return Soon("two of two",10,()=>State.WorkDone(false) && State.WorkHave(false)==2,()=>State.WorkHave(false));
        }

        // --- four notes, one safe ------------------------------------------------------------------------------------------------

        IEnumerator HostSeesSafe()
        {
            friendGuarded=true;
            Strip(Friend);
            Flag("safe-shut");
            yield return Meet("code",240,t=>Same("the numbers are the same on both sides",t,Dial));
            string theirs="";
            yield return Meet("safe",90,t=>theirs=t);
            Check("it is open here, too",State.SafeOpen);
            Compare("the same things lie before it",theirs,Loot(State.Scenery.Safe.position,2.6f)+"\n"+Apparent());
            Flag("safe-seen");
            yield return Meet("letter",90);
            Check("his letter opens nothing on this screen",!CampaignMenu.Open);
            Check("the gold is his",Enumerable.Range(0,PlayerInventory.SlotCount).Any(i=>Named(Friend.GetComponent<PlayerInventory>().GetSlot(i),"Loot_GoldBar")));
            friendGuarded=false;
        }

        IEnumerator GuestOpensSafe()
        {
            yield return Meet("safe-shut",60);
            for(int k=0;k<4;k++)
            {
                int note=(int)State.DigitAt(k);
                yield return Approach(Device(State.Home.Socket("note/"+note)));
                Check($"note {note} opens on his screen",CampaignMenu.Open);
                CampaignMenu.Close();
                int which=k;
                yield return Soon($"number {k} is known",10,()=>State.SafeDigit(which)>=0,()=>Dial);
            }
            Flag("code",Dial);
            var safe=State.Scenery.Safe.position;
            Same("nothing lies before the safe",Loot(safe,2.6f),"");
            FreeHand();
            yield return Approach(Device(State.Home.Socket("safe")));
            yield return Soon("the guest can open it",10,()=>State.SafeOpen);
            yield return Soon("four things lie before it",10,()=>Pieces(Loot(safe,2.6f))==4,()=>Loot(safe,2.6f).Replace('\n',';'));
            yield return Rest(3);                                       // the door takes its time
            Flag("safe",Loot(safe,2.6f)+"\n"+Apparent());
            yield return Meet("safe-seen",60);
            yield return PickUp(Lying("Loot_GoldBar",safe,2.6f),"Loot_GoldBar");
            FreeHand();
            yield return Approach(Device(State.Home.Socket("safe")));
            Check("the letter opens on his screen",CampaignMenu.Open);
            Flag("letter");
            yield return Rest(1);
            CampaignMenu.Close();
        }

        // --- the saw ------------------------------------------------------------------------------------------------------------------

        IEnumerator HostSaws()
        {
            friendGuarded=guarded=true;
            string saw=State.Key(Kind.Sawmill,"saw");
            Money(0);
            Give("Canister");
            Flag("saw");
            yield return Meet("sawing",90);
            Check("the saw runs here, too",State.On(saw));
            jamming.SetValue(State,Clocks[saw]-3);
            yield return Meet("freed",90);
            Check("he has freed the log",State.On(saw) && !State.On(State.Jam));
            yield return Soon("the first part is paid",40,()=>Bank.CurrentMoney==CampaignRules.SawPart,()=>Bank.CurrentMoney);
            Flag("part");
            yield return Meet("part-seen",30);
            Clocks.Remove(saw);
            State.TestLevel(saw,0);
            friendGuarded=guarded=false;
        }

        IEnumerator GuestSaws()
        {
            string saw=State.Key(Kind.Sawmill,"saw");
            yield return Meet("saw",60);
            yield return Gets("Canister");
            yield return Approach(Device(saw));
            yield return Soon("the guest can start it",10,()=>State.On(saw) && Count("Canister")==0);
            Flag("sawing");
            yield return Soon("it jams",25,()=>State.On(State.Jam));
            yield return Approach(Device(saw));
            yield return Soon("he can free the log",10,()=>!State.On(State.Jam));
            Flag("freed");
            yield return Meet("part",60);
            yield return Soon("the money is seen here, too",10,()=>Bank.CurrentMoney==CampaignRules.SawPart,()=>Bank.CurrentMoney);
            Flag("part-seen");
            Yard();
        }

        // --- trader, binoculars, bell ------------------------------------------------------------------------------------------------------

        string Bargain => $"{State.SwapToday.want} for {State.SwapToday.count} x {State.SwapToday.give}";

        IEnumerator HostSeesSwap()
        {
            friendGuarded=true;
            Give(State.SwapToday.want);
            Money(0);
            Flag("swap",Bargain);
            yield return Meet("swapped",90);
            Same("the swap of the day is taken",(int)State.Level(CampaignState.Swapped),Day.CurrentDay);
            Same("no money changes hands",Bank.CurrentMoney,0);
            Flag("swap-seen");
            friendGuarded=false;
        }

        IEnumerator GuestSwaps()
        {
            string text="";
            yield return Meet("swap",60,t=>text=t);
            Same("the trader offers both the same",Bargain,text);
            var s=State.SwapToday;
            yield return Gets(s.want);
            yield return Approach(Device(State.Key(Kind.Shelter,"buyer")));
            int Got() => Count(s.give)+FindObjectsByType<LootItem>(FindObjectsSortMode.None).Where(i=>Named(i,s.give) && !i.IsInInventory && Flat(i.transform.position,Feet)<3).Sum(i=>i.StackCount);
            yield return Soon("he gets what was promised",10,()=>Count(s.want)==0 && Got()>=s.count,()=>$"{Count(s.want)} x {s.want}, {Got()} x {s.give}");
            Check("one of them in the hand",Count(s.give)>0);
            Flag("swapped");
            yield return Meet("swap-seen",60);
        }

        IEnumerator HostStaysBlind()
        {
            string bell=State.Key(Kind.Settlement,"bell");
            Flag("look");
            yield return Meet("peering",90);
            Check("only his eyes are at the glass",!State.Peering && Eye.fieldOfView>40,$"peering {State.Peering}, view {Eye.fieldOfView:0}");
            Flag("stock",State.Word("stock"));
            yield return Meet("rang-by-day",90);
            Check("the bell swings here, too",State.On(bell));
            Clocks.Remove(bell);
            State.TestLevel(bell,0);
            Flag("bell-rests");
        }

        IEnumerator GuestLooks()
        {
            string glass=State.Key(Kind.Lookout,"glass"),bell=State.Key(Kind.Settlement,"bell");
            yield return Meet("look",60);
            int since=said.Count;
            yield return Approach(Device(glass));
            yield return Rest(1);
            Check("his eyes are at the glass",State.Peering && Eye.fieldOfView<20,$"peering {State.Peering}, view {Eye.fieldOfView:0}");
            Spoke("he is told where things lie",since);
            Flag("peering");
            string stock="";
            yield return Meet("stock",60,t=>stock=t);
            yield return Soon("both know the same",10,()=>stock.Length>4 && State.Word("stock")==stock,()=>$"{stock} and {State.Word("stock")}");
            Warp(Feet+Vector3.ProjectOnPlane(Me.transform.position-Device(glass).transform.position,Vector3.up).normalized*.45f);
            yield return Rest(1);
            Check("a step takes his eyes back",!State.Peering && Eye.fieldOfView>40,$"peering {State.Peering}, view {Eye.fieldOfView:0}");
            yield return Approach(Device(bell));
            yield return Soon("the guest can ring the bell",10,()=>State.On(bell));
            Flag("rang-by-day");
            yield return Meet("bell-rests",60);
        }

        // --- after dark ------------------------------------------------------------------------------------------------------------------------

        static readonly System.Reflection.FieldInfo marks=Secret("marking");
        static int Floods() => FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l=>l.name=="Flood" && l.enabled);

        IEnumerator HostInTheDark()
        {
            friendGuarded=guarded=true;
            if(!Day.IsNight) { Day.SetPaused(false); Day.ForceStartNight(); Day.SetPaused(true); yield return Rest(1); }
            Strip(Friend);
            yield return PowerOn();
            Money(0);
            byNight.SetValue(State,atTheMast);
            State.TestLevel(NightWork,0);
            State.TestLevel(NightWork+"/done",0);
            Flag("dark");
            yield return Rest(2);
            Check("the lamps light the yard",State.Flooded && Floods()>0,$"{Floods()} lamps");
            yield return Meet("listening",120);
            Check("somebody listens",State.On(State.ListenId));
            yield return Meet("heard",60);
            Same("the job of the night is paid",Bank.CurrentMoney,atTheMast.pay);
            Check("the wolf is marked for a while",marks!=null && (float)marks.GetValue(State)>60,marks?.GetValue(State));
            yield return Meet("rang",90);
            Check("the bell swings here, too",State.On(State.Key(Kind.Settlement,"bell")));
            yield return Soon("he goes to the bell",25,()=>Hunt.Out.Any(w=>w.CurrentState==WerewolfState.Lured),()=>How(Wolf));
            Flag("lured");
            yield return Meet("home-again",60);
            State.TestLevel(CampaignState.BiteId(Friend),0);
            Unbitten();
            friendGuarded=guarded=false;
        }

        IEnumerator GuestInTheDark()
        {
            string mast=State.Key(Kind.Radio,"mast"),bell=State.Key(Kind.Settlement,"bell");
            yield return Meet("dark",60);
            byNight.SetValue(State,atTheMast);
            Yard();
            yield return Soon("the lamps light the yard here, too",10,()=>State.Flooded && Floods()>0,()=>$"flooded {State.Flooded}, {Floods()} lamps");
            FreeHand();
            yield return Approach(Device(mast));
            yield return Soon("the guest can listen in",10,()=>State.On(State.ListenId));
            double since=Real;
            Flag("listening");
            yield return Soon("he has heard it",32,()=>!State.On(State.ListenId));
            Around("after twenty seconds",Real-since,20,2);
            yield return Soon("the job is done",10,()=>State.WorkDone(true));
            Flag("heard");
            yield return Approach(Device(bell));
            yield return Soon("the guest can ring the bell",10,()=>State.On(bell));
            Flag("rang");
            Yard();
            yield return Meet("lured",60);
            yield return Soon("he is seen on his way there",10,()=>WerewolfAI.All.Any(w=>w && w.CurrentState==WerewolfState.Lured));
            Flag("home-again");
        }

        IEnumerator HostChokes()
        {
            friendGuarded=guarded=true;
            yield return PowerOn();
            choking.SetValue(State,0f);
            yield return Soon("the generator chokes",5,()=>State.On(CampaignState.Choke) && !State.On(CampaignState.Power));
            Flag("choked");
            yield return Meet("cleared",90);
            Check("the line is clear, the generator still off",!State.On(CampaignState.Choke) && !State.On(CampaignState.Power));
            Flag("cleared-seen");
            yield return Meet("runs-again",60);
            Check("it runs again",State.On(CampaignState.Power));
            State.TestLevel(CampaignState.BiteId(Friend),0);
            Unbitten();
            friendGuarded=guarded=false;
        }

        IEnumerator GuestClears()
        {
            var generator=Device(State.Home.Socket("generator"));
            yield return Meet("choked",60);
            yield return Soon("it has choked here, too",10,()=>State.On(CampaignState.Choke) && !State.On(CampaignState.Power));
            FreeHand();
            yield return Approach(generator);
            yield return Soon("the guest can clear the line",10,()=>!State.On(CampaignState.Choke));
            Flag("cleared");
            yield return Meet("cleared-seen",60);
            yield return Rest(.6f);
            generator.Interact(Me.gameObject);
            yield return Soon("and start it",10,()=>State.On(CampaignState.Power));
            Flag("runs-again");
            Yard();
        }

        // --- finds --------------------------------------------------------------------------------------------------------------------------------

        static string Tag(string id) => id.Replace('/','-');

        IEnumerator HostSeesFind(string id)
        {
            friendGuarded=true;
            Same(id+" lies about today",(int)State.Level(id),1);
            if(id==CampaignState.Pack) Check("crows sit on it",State.Scenery.Feeding);
            Strip(Friend);
            Money(0);
            Flag(Tag(id));
            string theirs="";
            yield return Meet(Tag(id)+"-searched",120,t=>theirs=t);
            Compare("the same things lie around it",theirs,Loot(State.PoseOf(id).position,3)+"\n"+Apparent());
            if(id==CampaignState.Pack)
            {
                Check("the crows are gone here, too",!State.Scenery.Feeding);
                Check("the envelope is in the box",Bank.CurrentMoney is >=40 and <=120,Bank.CurrentMoney);
            }
            Flag(Tag(id)+"-seen");
            friendGuarded=false;
        }

        IEnumerator GuestFinds(string id,int things)
        {
            yield return Meet(Tag(id),60);
            yield return Soon(id+" lies there",10,()=>(int)State.Level(id)==1);
            var at=State.PoseOf(id).position;
            var thing=Device(id);
            Check("it can be seen",thing.gameObject.activeInHierarchy && Vector3.Distance(thing.transform.position,at)<.1f);
            int before=Pieces(Loot(at,3));
            FreeHand();
            yield return Approach(thing);
            yield return Soon("the guest can search it",10,()=>(int)State.Level(id)==2);
            yield return Soon($"{things} things come out",10,()=>Pieces(Loot(at,3))==before+things,()=>Loot(at,3).Replace('\n',';'));
            if(id==CampaignState.Pack) yield return Soon("the crows are gone",10,()=>!State.Scenery.Feeding);
            yield return Rest(1);
            Flag(Tag(id)+"-searched",Loot(at,3)+"\n"+Apparent());
            yield return Meet(Tag(id)+"-seen",60);
        }

        // --- the bunk ---------------------------------------------------------------------------------------------------------------------------------

        IEnumerator HostLiesDown()
        {
            friendGuarded=guarded=true;
            Day.SetPaused(false);
            EmptyPockets();
            yield return Approach(Device(Bunk));
            yield return Rest(.3f);
            Need("the host lies down",State.Lies(Me),said.Count>0 ? said[^1] : "nothing was said");
            Check("alone he does not hurry the hours",!State.Dozing && Mathf.Abs(Day.Haste-1)<.001f);
            Flag("one-lies");
            yield return Meet("both-lie",90);
            Check("both of them do",State.Dozing && Day.Haste>8,Day.Haste);
            float from=Gone;
            double since=Real;
            yield return Rest(2.5f);
            Around("nine times as fast",(Gone-from)/(Real-since),9,1.5);
            Flag("hours");
            yield return Meet("one-up",60);
            Check("one who gets up is enough",State.Lies(Me) && !State.Dozing && Mathf.Abs(Day.Haste-1)<.001f);
            State.Use(Bunk,Me.gameObject);
            yield return Rest(.3f);
            Check("the host gets up, too",!State.Lies(Me));
            Flag("host-up");
            yield return Meet("guest-rose",90);
            Check("the bunk is empty again",!State.Lies(Friend) && !State.Dozing);
            Day.SetPaused(true);
            Flag("all-up");
            friendGuarded=guarded=false;
        }

        IEnumerator GuestLiesDown()
        {
            yield return Meet("one-lies",90);
            yield return Soon("he sees his friend lie there",10,()=>State.Lies(Friend) && !State.Dozing);
            FreeHand();
            yield return Approach(Device(Bunk));
            yield return Soon("there is room for the guest",10,()=>State.Lies(Me) && State.Dozing,()=>said.Count>0 ? said[^1] : "nothing was said");
            float from=Day.PhaseProgress;
            Flag("both-lie");
            yield return Meet("hours",60);
            Check("the hours run on this side, too",Day.PhaseProgress>from+.02f,$"{from:0.000} to {Day.PhaseProgress:0.000}");
            Yard();
            yield return Soon("a step gets him up",10,()=>!State.Lies(Me) && !State.Dozing);
            Flag("one-up");
            // Once more, now with E. From a guest that key takes a way of its own to the host.
            yield return Meet("host-up",60);
            yield return Approach(Device(Bunk));
            yield return Soon("the guest lies down again",10,()=>State.Lies(Me),()=>said.Count>0 ? said[^1] : "nothing was said");
            Check("alone he does not hurry the hours",!State.Dozing);
            yield return Rest(.5f);
            var door=Device(State.Home.Socket("door"));
            bool open=door.opened;
            State.Use(door.id,Me.gameObject);
            yield return Soon("E gets the guest up, whatever he looks at",10,()=>!State.Lies(Me));
            yield return Rest(1);
            Check("and nothing else answers to it",door.opened==open && !State.Lies(Me));
            Flag("guest-rose");
            yield return Meet("all-up",60);
        }

        // --- the last hunt for two ------------------------------------------------------------------------------------------------------------------------

        IEnumerator HostLast()
        {
            guarded=friendGuarded=true;
            Strip(Friend);
            EmptyPockets();
            Day.SetPaused(false);
            while(Day.CurrentDay<CampaignRules.LastMorning) { Day.ForceStartNextDay(); yield return Rest(.5f); }
            Money(State.StillOwed+100);
            string pay=State.Home.Socket("pay");
            yield return Approach(Device(pay));
            for(int i=0;i<3 && Bank.CurrentRunState==End.Playing;i++) { yield return Rest(.7f); State.Use(pay,Me.gameObject); }
            yield return Rest(.5f);
            Need("the debt is paid",Bank.CurrentRunState==End.DebtPaidDecision,Bank.CurrentRunState);
            Flag("free");
            yield return Meet("tried",60);
            Same("a guest does not answer for everyone",Bank.CurrentRunState,End.DebtPaidDecision);
            State.Decide(true);
            yield return Rest(1);
            Same("the last hunt",Bank.CurrentRunState,End.EndlessHunt);
            var wolf=Wolf;
            Need("one wolf who can die",wolf && Hunt.Out.Count()==1 && wolf.Mortal);
            Measure("health of the last wolf for two",wolf.MaxHealth);
            Flag("hunt",FormattableString.Invariant($"{wolf.netId} {wolf.MaxHealth:0}"));
            var goal=Vector3.zero;
            yield return Meet("armed",120,t=>goal=Point(t));
            EmptyPockets();
            if(State.On(CampaignState.Power)) yield return Approach(Device(State.Home.Socket("generator")));
            yield return Rest(.3f);
            Check("the fence is dead",!State.On(CampaignState.Power));
            Inside();
            yield return Soon("the howl is over",20,()=>wolf.CurrentState!=WerewolfState.Howling);
            Need("he can stand before the spear",NavMesh.SamplePosition(goal,out var hit,3,NavMesh.AllAreas) && wolf.GetComponent<NavMeshAgent>().Warp(hit.position),goal);
            wolf.ApplyFlareBlind(16,16);
            Flag("before-you");
            float health=wolf.CurrentHealth;
            yield return Meet("hurt",60);
            Check("the spear of the guest has hurt him",wolf.CurrentHealth<health,$"{health:0} to {wolf.CurrentHealth:0}");
            friendGuarded=false;
            for(int i=0;i<4 && !Friend.IsDead;i++) { Friend.TakeDamage(1); yield return Rest(3.4f); }
            Need("the friend is dead",Friend.IsDead);
            double since=Real;
            Flag("he-is-dead");
            yield return Soon("the rangers carry him back",95,()=>!Friend.IsDead);
            Around("after a bit more than a minute",Real-since,75,5);
            Same("with one heart",Friend.CurrentHearts,1);
            friendGuarded=true;
            yield return Meet("back-again",60);
            Same("the hunt goes on",Bank.CurrentRunState,End.EndlessHunt);
            for(int i=0;i<5 && !wolf.IsDead;i++) { wolf.TakeWeaponDamage(999,999,wolf.transform.position); yield return Rest(.2f); }
            yield return Soon("victory",10,()=>Bank.CurrentRunState==End.CompleteVictory,()=>Bank.CurrentRunState);
            yield return Rest(1);
            var card=State.Summary;
            Need("there is a card at the end",card!=null);
            Same("with two people on it",card.crew.Length,2);
            Check("and both names",card.crew.All(d=>d.name.Length>0),string.Join(", ",card.crew.Select(d=>d.name)));
            Same("one more win for the host",CampaignProfile.Wins,wins+1);
            Flag("card",JsonUtility.ToJson(card));
            yield return Meet("card-seen",60);
            guarded=friendGuarded=false;
        }

        IEnumerator GuestLast()
        {
            int won=CampaignProfile.Wins;
            yield return Meet("free",150);
            yield return Soon("the question is asked here, too",10,()=>Bank.CurrentRunState==End.DebtPaidDecision,()=>Bank.CurrentRunState);
            State.Decide(true);
            yield return Rest(1);
            Same("but not answered",Bank.CurrentRunState,End.DebtPaidDecision);
            Flag("tried");
            string text="";
            yield return Meet("hunt",60,t=>text=t);
            yield return Soon("the last hunt begins here, too",10,()=>Bank.CurrentRunState==End.EndlessHunt && Day.IsNight && Day.IsPermanentNight);
            var wolf=WerewolfAI.All.FirstOrDefault(w=>w && w.netId==uint.Parse(text.Split(' ')[0]));
            Need("the wolf is known here",wolf);
            yield return Soon("he is as strong as there",10,()=>Mathf.Abs(wolf.MaxHealth-float.Parse(text.Split(' ')[1]))<1,()=>wolf.MaxHealth);
            yield return Soon("two spears lie at the crate",10,()=>Loot(State.Scenery.CratePosition,5).Split('\n').Count(l=>l.StartsWith("HuntingWeapon"))==2,
                ()=>Loot(State.Scenery.CratePosition,5).Replace('\n',';'));
            yield return PickUp(Lying("HuntingWeapon",State.Scenery.CratePosition),"HuntingWeapon");
            // Seven metres of free view, whichever way that is.
            Vector3 stand=default,goal=default;
            bool room=false;
            for(int k=0;k<4 && !room;k++)
            {
                Yard(2+k*1.5f);
                stand=Feet;
                for(int a=0;a<24 && !room;a++)
                    room=State.Ground(stand+Quaternion.Euler(0,a*15,0)*Vector3.forward*7,out goal) && Mathf.Abs(goal.y-stand.y)<1.2f &&
                        Free(Eye.transform.position,goal+Vector3.up*1.2f) && Free(stand+Vector3.up*.7f,goal+Vector3.up*.9f);
            }
            Need("there is room for a shot",room);
            yield return Rest(1);
            Flag("armed",Put(goal));
            yield return Meet("before-you",90);
            yield return Soon("he stands before the spear",10,()=>Flat(wolf.transform.position,goal)<3.5f && wolf.IsExposed,()=>$"{Flat(wolf.transform.position,goal):0.0} m, exposed {wolf.IsExposed}");
            yield return Rest(1);
            Pick("HuntingWeapon");
            yield return Rest(.5f);
            float health=wolf.CurrentHealth;
            for(int i=0;i<5 && wolf.CurrentHealth>=health;i++)
            {
                yield return Loaded();
                Aim(wolf);
                State.UseHeld(Bag);
                yield return Rest(1);
            }
            Check("the guest can hurt him",wolf.CurrentHealth<health,$"{health:0} to {wolf.CurrentHealth:0}");
            Flag("hurt");
            yield return Soon("dead",45,()=>Body.IsDead);
            yield return Meet("he-is-dead",60);
            yield return Soon("nobody is left behind",100,()=>!Body.IsDead);
            Same("one heart",Body.CurrentHearts,1);
            yield return Rest(1.5f);
            Check("he can walk",Me.IsMovementEnabled && Hull.enabled);
            Check("he stands on the ground",Standing(out var why),why);
            Check("at the cabin",Flat(Feet,State.Home.transform.position)<24,$"{Flat(Feet,State.Home.transform.position):0} m");
            Flag("back-again");
            yield return Soon("victory here, too",60,()=>Bank.CurrentRunState==End.CompleteVictory,()=>Bank.CurrentRunState);
            string card="";
            yield return Meet("card",60,t=>card=t);
            yield return Soon("the same card",10,()=>State.Summary!=null && JsonUtility.ToJson(State.Summary)==card,()=>State.Summary==null ? "none" : JsonUtility.ToJson(State.Summary));
            yield return Soon("one more win for the guest, too",10,()=>CampaignProfile.Wins==won+1,()=>$"{won} became {CampaignProfile.Wins}");
            Flag("card-seen");
        }
    }
}
