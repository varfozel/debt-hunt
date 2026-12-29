using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Mirror;
using UnityEngine;
using End=GameManager.RunState;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Two games on one PC, one opens the forest, the other comes in. They tell each other how far they are through small files
    // in a shared folder, what they compare is what each of them has on its own screen.
    internal sealed partial class CampaignAutotest
    {
        const string Address="127.0.0.1";

        IEnumerable<Step> Host()
        {
            Slow();
            ClearFlags();
            CampaignOnline.Welcome=false;                                // a test never asks the router for anything
            if(Argument("-dhdeck")!=null) yield return Do("he has seen one campaign",5,Seen());
            yield return Must("open the game",900,Opens());
            yield return Must("a friend comes",900,FriendComes());
            yield return Pair("terms",120,SameTerms());
            yield return Pair("see",120,SeeEachOther(1.6f));
            yield return Pair("cards",60,SameCards());
            if(Argument("-dhdeck")!=null) yield return Pair("knock",200,HostIsOutside());
            yield return Pair("voice",300,HostTalks());
            yield return Pair("meet",300,HostMeets());
            if(!State.Seasoned && Argument("-dhonly")!=null) yield return Pair("lamp",90,SharedLamp(true));
            yield return Pair("use",240,HostUses());
            yield return Pair("trade",300,HostTrades());
            yield return Pair("spots",400,HostSpots());
            yield return Pair("salvage",150,SharedSalvage(true));
            yield return Pair("bench",300,HostBench());
            yield return Pair("cart",400,HostCart());
            yield return Pair("goods",300,HostGoods());
            yield return Pair("transport",300,SharedTransport(true));
            if(Argument("-dhonly")!=null) yield return Pair("backpack",120,OwnBackpack(true));
            yield return Pair("row",300,HostRow_());
            yield return Pair("clocks",120,BothClocks(true));
            yield return Pair("arms",400,HostArms());
            yield return Pair("anvil",400,HostAnvil());
            yield return Pair("goals",200,HostTwoGoals());
            yield return Pair("mate",600,Mate(true));
            if(Argument("-dhonly") is string named && named.Contains("aims")) yield return Pair("aims",900,BothAimed(true));
            yield return Pair("slips",300,HostSlips());
            yield return Pair("road",240,HostRoad());
            yield return Pair("throw",240,HostSeesThrow());
            yield return Pair("trap",300,HostSeesTrap());
            yield return Pair("safe",500,HostSeesSafe());
            yield return Pair("look",300,HostStaysBlind());
            yield return Pair("fall",300,HostRevives());
            yield return Pair("wolves",300,HostWolves());
            yield return Pair("tower",300,HostTower());
            yield return Pair("saw",300,HostSaws());
            yield return Pair("dark",500,HostInTheDark());
            yield return Pair("relics",400,HostRelics());
            yield return Pair("siege",900,HostSiege());
            yield return Pair("stands",700,HostStands());
            yield return Pair("spared",400,SparedInside(true));
            yield return Pair("gone",120,GoneBoth(true));
            yield return Pair("hold",240,HostHolds());
            yield return Pair("dawn",240,HostDawn());
            yield return Pair("crate",300,HostSeesFind(CampaignState.Crate));
            yield return Pair("bunk",240,HostLiesDown());
            yield return Pair("eve",240,HostEve());
            yield return Pair("collector",300,Pledges_(true));
            yield return Pair("pack",300,HostSeesFind(CampaignState.Pack));
            yield return Pair("two",600,TwoWolves(true));
            yield return Pair("fifth",240,HostFifth());
            yield return Pair("return",600,HostWaits());
            yield return Pair("rest",400,HostRests());
            yield return Pair("bye",240,HostEnds());
            yield return Must("the same game a day later",900,OpensAgain());
            yield return Must("the friend comes into the middle of it",900,FriendComes());
            yield return Pair("terms",120,SameTerms());
            if(Argument("-dhonly")!=null) yield return Pair("hauled",120,TransportAgain(true));
            if(Argument("-dhonly")!=null) yield return Pair("packed",60,BackpackAgain(true));
            yield return Pair("middle",240,HostTells());
            yield return Pair("awake",300,HostAwakes());
            yield return Pair("last",600,HostLast());
            yield return Do("the end",200,LastWord());
        }

        IEnumerable<Step> Join()
        {
            Slow();
            ClearFlags();
            yield return Do("he turns back twice",900,LosesPatience());
            yield return Must("come in",1500,ComesIn(true));
            yield return Pair("terms",120,SameTerms());
            yield return Pair("see",120,SeeEachOther(-1.6f));
            yield return Pair("cards",60,SameCards());
            if(Argument("-dhdeck")!=null) yield return Pair("knock",200,GuestOpens());
            yield return Pair("voice",300,GuestTalks());
            yield return Pair("meet",300,GuestMeets());
            if(!State.Seasoned && Argument("-dhonly")!=null) yield return Pair("lamp",90,SharedLamp(false));
            yield return Pair("use",240,GuestUses());
            yield return Pair("trade",300,GuestTrades());
            yield return Pair("spots",400,GuestSpots());
            yield return Pair("salvage",150,SharedSalvage(false));
            yield return Pair("bench",300,GuestBench());
            yield return Pair("cart",400,GuestCart());
            yield return Pair("goods",300,GuestGoods());
            yield return Pair("transport",300,SharedTransport(false));
            if(Argument("-dhonly")!=null) yield return Pair("backpack",120,OwnBackpack(false));
            yield return Pair("row",300,GuestRow_());
            yield return Pair("clocks",120,BothClocks(false));
            yield return Pair("arms",400,GuestArms());
            yield return Pair("anvil",400,GuestAnvil());
            yield return Pair("goals",200,GuestTwoGoals());
            yield return Pair("mate",600,Mate(false));
            if(Argument("-dhonly") is string named && named.Contains("aims")) yield return Pair("aims",900,BothAimed(false));
            yield return Pair("slips",300,GuestSlips());
            yield return Pair("road",240,GuestRoad());
            yield return Pair("throw",240,GuestThrows());
            yield return Pair("trap",300,GuestTraps());
            yield return Pair("safe",500,GuestOpensSafe());
            yield return Pair("look",300,GuestLooks());
            yield return Pair("fall",300,GuestFalls());
            yield return Pair("wolves",300,GuestWolves());
            yield return Pair("tower",300,GuestTower());
            yield return Pair("saw",300,GuestSaws());
            yield return Pair("dark",500,GuestInTheDark());
            yield return Pair("relics",400,GuestRelics());
            yield return Pair("siege",900,GuestSiege());
            yield return Pair("stands",700,GuestStands());
            yield return Pair("spared",400,SparedInside(false));
            yield return Pair("gone",120,GoneBoth(false));
            yield return Pair("hold",240,GuestLate());
            yield return Pair("dawn",240,GuestDawn());
            yield return Pair("crate",300,GuestFinds(CampaignState.Crate,3));
            yield return Pair("bunk",240,GuestLiesDown());
            yield return Pair("eve",240,GuestEve());
            yield return Pair("collector",300,Pledges_(false));
            yield return Pair("pack",300,GuestFinds(CampaignState.Pack,2));
            yield return Pair("two",600,TwoWolves(false));
            yield return Pair("fifth",240,GuestFifth());
            yield return Pair("return",600,GuestReturns());
            yield return Pair("rest",400,GuestRests());
            yield return Pair("bye",240,GuestIsLeft());
            yield return Must("come into the middle",1500,ComesIn(false));
            yield return Pair("terms",120,SameTerms());
            if(Argument("-dhonly")!=null) yield return Pair("hauled",120,TransportAgain(false));
            if(Argument("-dhonly")!=null) yield return Pair("packed",60,BackpackAgain(false));
            yield return Pair("middle",240,GuestCompares());
            yield return Pair("awake",300,GuestAwakes());
            yield return Pair("last",600,GuestLast());
            yield return Do("the end",200,LastWord());
        }

        // --- the string between two tins ------------------------------------------------------------------------

        string Shared => Argument("-dhshared",folder);
        string Other => scenario=="host" ? "join" : scenario=="join" ? "host" : "s0";
        static readonly int seat=Argument("-dhseat",0);                 // in a game of three or four: 0 opens it, the others come in this order
        static string Role => scenario is "party" or "duo" ? "s"+seat : scenario;
        bool Twosome => scenario is "host" or "join" or "party" or "duo";
        int visit;

        void ClearFlags()
        {
            Directory.CreateDirectory(Shared);
            foreach(var old in Directory.GetFiles(Shared,Role+".*.flag")) File.Delete(old);
        }

        void Flag(string name,string text="ok")
        {
            string path=Path.Combine(Shared,$"{Role}.{name}.flag");
            File.WriteAllText(path+".new",text);
            if(File.Exists(path)) File.Delete(path);
            File.Move(path+".new",path);
            Write($"flag  {name}: {(text.Length>90 ? text.Substring(0,90) : text)}");
        }

        IEnumerator Meet(string name,float seconds=60,Action<string> read=null) => MeetOf(Other,name,seconds,read);
        IEnumerator MeetOf(string who,string name,float seconds=60,Action<string> read=null)
        {
            string path=Path.Combine(Shared,$"{who}.{name}.flag"),over=Path.Combine(Shared,$"{who}.over.flag");
            double from=Real,look=0;
            while(true)
            {
                if(Real>=look)
                {
                    look=Real+.1;
                    bool gone=File.Exists(over);
                    if(File.Exists(path)) break;
                    if(gone || Real-from>seconds)
                    {
                        Check($"{(scenario is "host" or "join" ? "the other side" : who)} says '{name}'",false,gone ? "it has already ended" : $"not within {seconds:0} s");
                        throw new Halt(name);
                    }
                }
                yield return null;
            }
            read?.Invoke(File.ReadAllText(path));
        }

        // Both start every chapter together, whatever became of the one before. "-dhonly trade,look" plays only these, to look at one of them again:
        // a chapter that builds on another needs that one, too.
        Step Pair(string name,float limit,IEnumerator body) => Do(name,limit,Together(name,body));
        IEnumerator Together(string name,IEnumerator body)
        {
            if(Argument("-dhonly") is string only && !only.Split(',').Contains(name)) yield break;
            Flag("at-"+name);
            yield return Meet("at-"+name,420);
            yield return body;
            GoalNow_(name);
        }

        IEnumerator LastWord()
        {
            Flag("done");
            yield return Meet("done",120);
            if(session.Playing) yield return Leave();
        }

        static string Put(Vector3 p) => FormattableString.Invariant($"{p.x:0.000} {p.y:0.000} {p.z:0.000}");
        static Vector3 Point(string text)
        {
            var n=text.Split(' ').Take(3).Select(s=>float.Parse(s,CultureInfo.InvariantCulture)).ToArray();
            return new Vector3(n[0],n[1],n[2]);
        }

        // --- somebody else ----------------------------------------------------------------------------------------

        PlayerHealth Friend => PlayerHealth.AllPlayers.FirstOrDefault(p=>p && p.gameObject!=Me.gameObject);

        // A guest's key travels to the host, and the host looks where the guest stands. So he walks up first and presses then.
        IEnumerator Approach(Component target)
        {
            Need("there is something to press",target);
            // What has only just come to a stop needs a moment.
            Stance spot=default;
            for(double end=Real+6;Reach(target,out spot)==0 && Real<end;) yield return Rest(.5f);
            Need("it can be reached",Reach(target,out spot)>0,$"{target.name} at {target.transform.position:0.0}, "+Why(target));
            var thing=target.GetComponentInParent<IInteractable>();
            Warp(spot.foot);
            yield return Rest(1);
            // Two things may answer to one name, as the collector and his truck do.
            IInteractable seen=null;
            bool Shows() { Look(spot.aim); seen=Focus(); return seen==thing || seen is WorldDevice a && thing is WorldDevice b && a.id==b.id; }
            if(!Shows())
            {
                Note("not at once: "+Instead(thing,spot,seen));
                // Somebody may just walk through the picture, or the place is taken and he was pushed aside. Then from where he stands now.
                yield return Rest(1.5f);
                if(!Shows() && Reach(target,out spot)>0) { Warp(spot.foot); yield return Rest(1); }
            }
            Need("the prompt shows",Shows(),target.name+", "+Instead(thing,spot,seen));
            thing.Interact(Me.gameObject);
            yield return Rest(.1f);
        }

        // What the look really met, in which order, and how far he stands from where he wanted to be.
        string Instead(IInteractable thing,Stance spot,IInteractable seen)
        {
            var ray=new Ray(Eye.transform.position,Eye.transform.forward);
            var met=Physics.RaycastAll(ray,6,~0,QueryTriggerInteraction.Collide).Where(h=>!Mine(h.collider)).OrderBy(h=>h.distance).Take(5)
                .Select(h=>FormattableString.Invariant($"{Whole(h.collider)} at {h.distance:0.00} m"));
            return FormattableString.Invariant($"seen {(seen is Component c && c ? c.name : "nothing")} with an arm of {Arm:0.0} m, on the line: {string.Join(", ",met)}. ")+
                FormattableString.Invariant($"He stands {Flat(Feet,spot.foot):0.00} m beside and {Feet.y-spot.foot.y:0.00} m above his place {spot.foot.x:0.0} {spot.foot.y:0.0} {spot.foot.z:0.0}, aims {Vector3.Angle(ray.direction,spot.aim-ray.origin):0.0} degrees past, ")+
                FormattableString.Invariant($"the friend is {(Friend ? Vector3.Distance(Friend.transform.position,Me.transform.position) : -1):0.0} m away, the menu is {(CampaignMenu.Open ? "open" : "shut")}");
        }

        LootItem Lying(string prefab,Vector3 near,float within=6) => FindObjectsByType<LootItem>(FindObjectsSortMode.None)
            .Where(i=>Named(i,prefab) && !i.IsInInventory && Flat(i.transform.position,near)<within).OrderBy(i=>Flat(i.transform.position,near)).FirstOrDefault();

        IEnumerator PickUp(LootItem item,string prefab)
        {
            int had=Count(prefab);
            yield return Approach(item);
            yield return Soon(prefab+" is in the pocket",10,()=>Count(prefab)>had);
            Pick(prefab);
            yield return Rest(.5f);
        }

        // --- the way in ---------------------------------------------------------------------------------------------

        IEnumerator Opens()
        {
            Need("the code listens to the keys of the test",CampaignKeys.Listened,"put #define DHTEST before the first line of CampaignAutotest.Keys.cs");
            SignForTwo();
            yield return Enter(report.seed,true,"host");
            Check("this side owns the campaign",State.Owner && State.isServer && NetworkServer.active);
            Same("bodies move by themselves again",Physics.simulationMode,SimulationMode.FixedUpdate);
            State.TestStill=true;
            Day.SetPaused(true);                                         // the first day is shorter than what two people try out on it
            Same("alone at first",PlayerHealth.AllPlayers.Count,1);
            Same("debt for one",Bank.TargetDebt,CampaignRules.Debt(1));
            yield return Rest(1);
            Check("stands on the ground",Standing(out var why),why);
            visit=1;
            Flag("open1",session.Digest);
        }

        IEnumerator OpensAgain()
        {
            var kept=Read(report.seed);
            yield return Enter(report.seed,false,"host");
            Same("the day is the same",Day.CurrentDay,kept.day);
            Same("the money is the same",Bank.CurrentMoney,kept.balance);
            Same("the debt is the same",Bank.TargetDebt,kept.debt);
            visit=2;
            Flag("open2",session.Digest);
        }

        IEnumerator FriendComes()
        {
            yield return Meet("in"+visit,900);
            Same("two people",PlayerHealth.AllPlayers.Count,2);
            Check("nobody stands inside the other",Vector3.Distance(Friend.transform.position,Me.transform.position)>.9f,$"{Vector3.Distance(Friend.transform.position,Me.transform.position):0.0} m");
            Same("two of them owe more",Bank.TargetDebt,CampaignRules.Debt(2)+State.TestData.extra+State.Fines);
            Check("he has a name",State.NameOf(Friend.gameObject).Length>1,State.NameOf(Friend.gameObject));
            Flag("welcome"+visit);
        }

        IEnumerator LosesPatience()
        {
            yield return Meet("open1",900);
            yield return TurnsBack(report.seed,"join",Address);
        }

        IEnumerator ComesIn(bool first)
        {
            Need("the code listens to the keys of the test",CampaignKeys.Listened,"put #define DHTEST before the first line of CampaignAutotest.Keys.cs");
            visit=first ? 1 : 2;
            string digest="";
            yield return Meet("open"+visit,900,t=>digest=t);
            yield return Enter(report.seed,false,"join",Address);
            Same("the same forest on both sides",session.Digest,digest);
            Check("this side is a guest",!State.Owner && !NetworkServer.active && NetworkClient.active);
            yield return Rest(1);
            Same("bodies move by themselves again",Physics.simulationMode,SimulationMode.FixedUpdate);
            Same("two people",PlayerHealth.AllPlayers.Count,2);
            Check("stands on the ground",Standing(out var why),why);
            Check("inside the fence",Flat(Feet,State.Home.transform.position)<State.Scenery.Ring);
            Flag("in"+visit);
            yield return Meet("welcome"+visit);
        }

        // --- see ----------------------------------------------------------------------------------------------------------

        IEnumerator SeeEachOther(float beside)
        {
            var home=State.Home.transform;
            var p=Doorstep()-home.forward*2+home.right*beside;
            if(State.Ground(p,out var floor)) p=floor;
            Warp(p,beside>0 ? 90 : 270);
            yield return Rest(1.5f);
            Flag("stand",Put(Me.transform.position));
            Vector3 there=default;
            yield return Meet("stand",60,t=>there=Point(t));
            yield return Soon("the friend stands where he says",3,()=>Vector3.Distance(Friend.transform.position,there)<.5f,()=>Vector3.Distance(Friend.transform.position,there));
            Check("he has a body",Friend.GetComponentsInChildren<Renderer>().Any(r=>r.enabled && r.bounds.size.y>.9f),
                string.Join(", ",Friend.GetComponentsInChildren<Renderer>().Take(6).Select(r=>$"{r.name} {r.enabled}")));
            Check("his eyes are not mine",Friend.GetComponentsInChildren<Camera>().All(c=>!c.enabled) && Friend.GetComponentsInChildren<AudioListener>().All(c=>!c.enabled));
            Lamp(true);
            Flag("lamp");
            yield return Meet("lamp");
            yield return Soon("his lamp burns",8,()=>Friend.GetComponent<PlayerFlashlight>().IsOn);
            Flag("lamp-seen");
            yield return Meet("lamp-seen");
            Lamp(false);
        }

        // --- use -------------------------------------------------------------------------------------------------------------

        IEnumerator HostUses()
        {
            string id=State.Home.Socket("generator"),door=State.Home.Socket("door");
            yield return Approach(Device(id));
            Check("the machine runs",State.On(CampaignState.Power));
            Flag("power");
            yield return Meet("power-off",90);
            Check("the friend switched it off",!State.On(CampaignState.Power));
            yield return Meet("shut",90);
            Check("the friend shut the door",!Device(door).opened);
            yield return Meet("read",90);
            Check("the friend read a note, both know it",State.On("note/0"));
        }

        IEnumerator GuestUses()
        {
            string id=State.Home.Socket("generator"),door=State.Home.Socket("door");
            yield return Meet("power",90);
            yield return Soon("the machine runs here, too",10,()=>State.On(CampaignState.Power));
            yield return Approach(Device(id));
            yield return Soon("the guest can switch it off",10,()=>!State.On(CampaignState.Power));
            Flag("power-off");
            yield return Approach(Device(door));
            yield return Soon("the guest can shut the door",10,()=>!Device(door).opened);
            yield return Rest(.5f);
            Flag("shut");
            yield return Approach(Device(State.Home.Socket("note/0")));
            Check("the note opens on his own screen",CampaignMenu.Open);
            CampaignMenu.Close();
            yield return Soon("and counts for everyone",10,()=>State.On("note/0"));
            Flag("read");
        }

        // --- money ----------------------------------------------------------------------------------------------------------------

        IEnumerator SharedLamp(bool host)
        {
            var lamp=Device(State.Home.Socket("firstLamp"));
            int money=Bank.CurrentMoney;
            if(!host)
            {
                CampaignKeys.On=true;
                CampaignKeys.Hold(KeyCode.LeftShift);
                try { yield return Approach(lamp); }
                finally { CampaignKeys.Rest(); CampaignKeys.On=false; }
            }
            yield return Soon("both see the offer close",12,()=>State.Level("first/lamp")==2 && !lamp.gameObject.activeSelf);
            Same("keeping pays nothing",Bank.CurrentMoney,money);
            if(!host)
            {
                yield return Soon("guest has the lamp",10,()=>Count("Loot_Lamp")==1);
                Flag("kept");
            }
            else
            {
                yield return Meet("kept",30);
                Same("host gets no copy",Count("Loot_Lamp"),0);
            }
        }

        IEnumerator HostTrades()
        {
            Money(1000);
            int items=State.TestItems.Values.Count(i=>i);
            Flag("money");
            int worth=0;
            yield return Meet("sold",120,t=>worth=int.Parse(t));
            Same("his sale is in the box",Bank.CurrentMoney,1000+worth);
            yield return Meet("bought",120);
            Same("his order is paid from it",Bank.CurrentMoney,1000+worth-State.Price(1));
            yield return Meet("ready-to-bleed",90);
            Friend.TakeDamage(1);
            Same("one heart left, seen from here",Friend.CurrentHearts,1);
            yield return Meet("healed",60);
            yield return Soon("healed, seen from here",10,()=>Friend.CurrentHearts==2);
        }

        IEnumerator GuestTrades()
        {
            yield return Meet("money",60);
            yield return Soon("the box is the same on both screens",10,()=>Bank.CurrentMoney==1000,()=>Bank.CurrentMoney);
            var tools=Lying("Loot_OldTools",State.Home.transform.position,14);
            Need("tools lie on the porch",tools);
            yield return PickUp(tools,"Loot_OldTools");
            int worth=State.Worth(Bag.SelectedItem);
            yield return Approach(Device(State.Home.Socket("sale")));
            yield return Soon("sold",10,()=>Bank.CurrentMoney==1000+worth,()=>Bank.CurrentMoney);
            Same("the pocket is empty",Count("Loot_OldTools"),0);
            Flag("sold",worth.ToString());
            yield return Approach(Device(State.Home.Socket("radio")));
            Check("the shop opens on his own screen",CampaignMenu.Open);
            CampaignMenu.Close();
            State.Buy(1,Me.gameObject);
            yield return Soon("paid",10,()=>Bank.CurrentMoney==1000+worth-State.Price(1),()=>Bank.CurrentMoney);
            Flag("bought");
            yield return Rest(.5f);
            yield return PickUp(Lying("Medkit",State.Scenery.CratePosition),"Medkit");
            Flag("ready-to-bleed");
            yield return Soon("hurt",20,()=>Body.CurrentHearts==1);
            Pick("Medkit");
            yield return Rest(.5f);
            Handy();
            yield return Soon("healed",10,()=>Body.CurrentHearts==2);
            yield return Soon("the kit is used",10,()=>Count("Medkit")==0);
            Flag("healed");
        }

        // Kits and flares go through the pocket's own request, as the mouse button does it.
        void Handy()
        {
            var item=Bag.SelectedItem;
            Need("something is in the hand",item);
            var aim=Eye.transform.forward;
            string way=NetworkServer.active ? "UseEquipment" : "CmdUseEquipment";
            var method=typeof(PlayerInventory).GetMethod(way,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
            Need("the pocket has "+way,method!=null);
            method.Invoke(Bag,new object[]{Bag.SelectedSlotIndex,item.netId,aim});
        }

        // --- cart ------------------------------------------------------------------------------------------------------------------

        IEnumerator HostCart()
        {
            string id=State.Key(Kind.Settlement,"cart");
            EmptyPockets();
            yield return Approach(Device(id));
            Check("the cart is pulled",State.CartTaken && State.CartPuller==Me.transform);
            var cart=State.Scenery.Cart;
            var from=cart.position;
            var corners=new List<Vector3>();
            Need("there is a way",Route(Feet,Doorstep(),corners));
            yield return Tow(corners,18);
            Check("it follows",Flat(cart.position,from)>1.5f && Flat(cart.position,Feet)<4.5f,$"{Flat(cart.position,from):0.0} m from where it stood, {Flat(cart.position,Feet):0.0} m behind him");
            yield return Rest(1.5f);
            Flag("pulled",Put(cart.position));
            yield return Meet("saw-it",60);
            State.Use(id,Me.gameObject);
            yield return Rest(.5f);
            Check("let go",!State.CartTaken);
            Give("Loot_ScrapMetal");
            Flag("yours");
            yield return Meet("loaded",120);
            Same("one thing on it",State.CargoCount,1);
            yield return Meet("took",90);
            Check("he pulls it",State.CartTaken && State.CartPuller==Friend.transform);
            Vector3 there=default;
            yield return Meet("moved",120,t=>there=Point(t));
            Around("it is where he sees it",Vector3.Distance(cart.position,there),0,1.2);
            yield return Meet("left",60,t=>there=Point(t));
            Check("he let go",!State.CartTaken);
            yield return Meet("unloaded",60);
            Same("nothing left on it",State.CargoCount,0);
        }

        IEnumerator GuestCart()
        {
            string id=State.Key(Kind.Settlement,"cart");
            var cart=State.Scenery.Cart;
            if(State.Ground(cart.position+cart.right*6,out var aside)) Warp(aside);
            Vector3 there=default;
            yield return Meet("pulled",180,t=>there=Point(t));
            Around("the cart is where he sees it",Vector3.Distance(cart.position,there),0,1.2);
            Check("somebody pulls it",State.CartTaken && State.CartPuller==Friend.transform);
            Flag("saw-it");
            yield return Meet("yours",60);
            yield return Soon("scrap in the pocket",10,()=>Count("Loot_ScrapMetal")==1);
            Pick("Loot_ScrapMetal");
            yield return Approach(Device(id));
            yield return Soon("loaded",10,()=>State.CargoCount==1 && Count("Loot_ScrapMetal")==0,()=>State.CargoCount);
            Flag("loaded");
            FreeHand();
            yield return Approach(Device(id));
            yield return Soon("he pulls it",10,()=>State.CartTaken && State.CartPuller==Me.transform);
            Flag("took");
            var corners=new List<Vector3>();
            // No map of the forest on this side, only the road. Straight on is enough.
            var way=Vector3.ProjectOnPlane(Me.transform.position-cart.position,Vector3.up).normalized;
            for(int i=1;i<=6;i++) if(State.Ground(Feet+way*i*1.5f,out var step)) corners.Add(step);
            yield return Tow(corners,9);
            yield return Rest(1.5f);
            Flag("moved",Put(cart.position));
            yield return Rest(1);
            State.Use(id,Me.gameObject);
            yield return Soon("let go",10,()=>!State.CartTaken);
            yield return Rest(1);
            Flag("left",Put(cart.position));
            if(State.Ground(cart.position+cart.right*1.6f,out aside)) Warp(aside);
            yield return Rest(1);
            State.Unload(Me.gameObject);
            yield return Soon("unloaded",10,()=>State.CargoCount==0);
            Flag("unloaded");
        }

        // A few metres of the way, no matter what stands there.
        IEnumerator Tow(List<Vector3> corners,float metres)
        {
            float gone=0,time=0;
            foreach(var corner in corners)
                while(Flat(Feet,corner)>.5f)
                {
                    var way=Vector3.ProjectOnPlane(corner-Feet,Vector3.up).normalized;
                    var from=Feet;
                    Me.transform.rotation=Quaternion.RotateTowards(Me.transform.rotation,Quaternion.LookRotation(way),360*Time.deltaTime);
                    if(Hull.enabled) Hull.Move((way*2.6f*Me.SpeedMultiplier+Vector3.down*3)*Time.deltaTime);
                    gone+=Flat(from,Feet);
                    time+=Time.deltaTime;
                    if(gone>=metres || time>metres) yield break;
                    yield return null;
                }
        }

        // --- fall --------------------------------------------------------------------------------------------------------------------

        IEnumerator HostRevives()
        {
            EmptyPockets();
            Money(500);
            Give("Loot_ScrapMetal");
            yield return Meet("standing",60);
            Friend.TakeDamage(1);
            yield return Rest(3.4f);
            Friend.TakeDamage(1);
            yield return Rest(.5f);
            Check("he is down",Friend.IsDead);
            var pack=Friend.LastDeathBackpack;
            Need("his backpack lies there",pack);
            Same("with one thing in it",pack.StoredItemCount,1);
            yield return Approach(Device(State.Home.Socket("radio")));
            CampaignMenu.Close();
            Check("a defibrillator is for sale when there are two",State.Sold(4));
            State.Buy(4,Me.gameObject);
            yield return Rest(.5f);
            Same("paid",Bank.CurrentMoney,500-State.Price(4));
            yield return PickUp(Lying("Defibrillator",State.Scenery.CratePosition),"Defibrillator");
            yield return Approach(pack);
            yield return Soon("he gets up",10,()=>!Friend.IsDead);
            Same("with one heart",Friend.CurrentHearts,1);
            Same("the machine is used up",Count("Defibrillator"),0);
            Flag("up");
            yield return Meet("up",60);
            Friend.Heal(1);
        }

        IEnumerator GuestFalls()
        {
            if(State.Ground(Doorstep()-State.Home.transform.forward*3,out var floor)) Warp(floor);
            yield return Soon("scrap in the pocket",30,()=>Count("Loot_ScrapMetal")==1);
            yield return Rest(1);
            Flag("standing");
            yield return Soon("dead",30,()=>Body.IsDead);
            Check("the body does not move",!Me.IsMovementEnabled);
            yield return Soon("the pockets are empty",10,()=>Count("Loot_")==0);
            State.Caw(Me.transform.position);
            yield return Meet("up",180);
            yield return Soon("alive again",10,()=>!Body.IsDead && Body.CurrentHearts==1,()=>Body.CurrentHearts);
            Check("he can walk",Me.IsMovementEnabled && Hull.enabled);
            Check("he sees with his own eyes",Eye && Eye.isActiveAndEnabled);
            yield return Soon("his things are back",10,()=>Count("Loot_ScrapMetal")==1);
            yield return Rest(1);
            Check("he stands on the ground",Standing(out var why),why);
            Flag("up");
        }

        // --- wolves ---------------------------------------------------------------------------------------------------------------------

        IEnumerator HostWolves()
        {
            Friend.Heal(1);
            Inside(false);
            Day.SetPaused(false);
            Day.ForceStartNight();
            Day.SetPaused(true);
            Flag("night");
            yield return Soon("he is out",30,()=>Hunt.Out.Any(w=>w.CurrentState is not WerewolfState.Howling));
            yield return Rest(2);
            var wolf=Hunt.Out.First();
            var agent=wolf.GetComponent<UnityEngine.AI.NavMeshAgent>();
            wolf.ApplyFlareBlind(12,12);                                 // so that he stands still while both look at him
            yield return Rest(2.5f);
            Flag("wolf",Put(wolf.transform.position)+" "+(int)wolf.CurrentState);
            yield return Meet("wolf-seen",60);
        }

        IEnumerator GuestWolves()
        {
            yield return Meet("night",60);
            yield return Soon("it is night here, too",10,()=>Day.IsNight);
            yield return Soon("both wolves are known here",20,()=>WerewolfAI.All.Count==2,()=>WerewolfAI.All.Count);
            string text="";
            yield return Meet("wolf",90,t=>text=t);
            var at=Point(text);
            var wolf=WerewolfAI.All.Where(w=>w && w.IsActiveInWorld).OrderBy(w=>Vector3.Distance(w.transform.position,at)).FirstOrDefault();
            Need("he is out here, too",wolf);
            Around("and stands in the same place",Vector3.Distance(wolf.transform.position,at),0,.8);
            Same("in the same mood",(int)wolf.CurrentState,int.Parse(text.Split(' ')[3]));
            Check("he can be seen",wolf.GetComponentsInChildren<Renderer>().Any(r=>r.enabled && r.gameObject.activeInHierarchy));
            Flag("wolf-seen");
        }

        // --- dawn -----------------------------------------------------------------------------------------------------------------------------

        IEnumerator HostDawn()
        {
            if(!Day.IsNight) Day.ForceStartNight();
            Day.SetPaused(false);
            yield return Meet("standing2",60);
            Money(500);
            int day=Day.CurrentDay,tier=State.TestData.tier,debt=Bank.TargetDebt,left=State.Rescues;
            State.TestTier(2);                                          // the first night of a newcomer spares his last heart
            for(int i=0;i<3 && !(Body.IsDead && Friend.IsDead);i++)
            {
                if(!Friend.IsDead) Friend.TakeDamage(1);
                if(!Body.IsDead) Body.TakeDamage(1);
                yield return Rest(3.3f);
            }
            Need("both are dead",Body.IsDead && Friend.IsDead);
            State.TestTier(tier);
            Flag("both-dead");
            yield return Soon("dawn does not wait",14,()=>Day.CurrentDay==day+1 && !Day.IsNight,()=>$"day {Day.CurrentDay}");
            yield return Rest(2.5f);
            Check("both are alive",!Body.IsDead && !Friend.IsDead);
            Same("it costs twice, on the next payment",Bank.TargetDebt,debt+2*CampaignRules.ReviveCost);
            Same("and two rescues",State.Rescues,left-2);
            Check("nobody got up inside the other",Vector3.Distance(Friend.transform.position,Me.transform.position)>Hull.radius*2,
                $"{Vector3.Distance(Friend.transform.position,Me.transform.position):0.00} m between them");
            Check("he stands at the cabin",Flat(Friend.transform.position,State.Home.transform.position)<24,Friend.transform.position);
            Day.SetPaused(true);
            Flag("morning",$"{Day.CurrentDay} {State.Rescues} {Bank.TargetDebt} {State.DueNow}");
        }

        IEnumerator GuestDawn()
        {
            if(State.Ground(Doorstep()-State.Home.transform.forward*3,out var floor)) Warp(floor);
            yield return Rest(1);
            Flag("standing2");
            yield return Meet("both-dead",60);
            string told="";
            yield return Meet("morning",60,t=>told=t);
            yield return Rest(1);
            Same("the same day, rescues, debt and payment",$"{Day.CurrentDay} {State.Rescues} {Bank.TargetDebt} {State.DueNow}",told);
            Check("it is light",!Day.IsNight);
            Check("alive with one heart",!Body.IsDead && Body.CurrentHearts==1,Body.CurrentHearts);
            yield return Soon("the dark card goes",15,()=>!CampaignDark.On && Me.IsMovementEnabled);
            Check("he can walk",Me.IsMovementEnabled && Hull.enabled);
            yield return Rest(1);
            Check("he stands on the ground",Standing(out var why),why);
        }

        // --- the collector --------------------------------------------------------------------------------------------------------------------

        IEnumerator HostFifth()
        {
            Day.SetPaused(false);
            while(Day.CurrentDay<5) { Day.ForceStartNextDay(); yield return Rest(.5f); }
            int due=State.DueNow,paid=State.PaidIn;
            Need("something is due on the fifth day",due>0,due);
            Money(due+300);
            Flag("day5");
            yield return Meet("pressed",90);
            yield return Rest(1);
            Same("a guest who presses twice pays once",State.PaidIn,paid+due);
            Same("the rest stays in the box",Bank.CurrentMoney,300);
            Flag("counted");
        }

        IEnumerator GuestFifth()
        {
            string pay=State.Home.Socket("pay");
            yield return Meet("day5",60);
            yield return Soon("the fifth day here, too",10,()=>Day.CurrentDay==5 && State.DueNow>0);
            Need("the cash box can be reached",Reach(Device(pay),out var spot)>0);
            Warp(spot.foot);
            yield return Rest(1);
            State.Use(pay,Me.gameObject);
            State.Use(pay,Me.gameObject);
            Flag("pressed");
            yield return Meet("counted",60);
            Same("the guest sees the same sum",Bank.CurrentMoney,300);
        }

        // --- away and back ----------------------------------------------------------------------------------------------------------------------

        string Pockets() => string.Join(", ",Enumerable.Range(0,PlayerInventory.SlotCount).Select(i=>Bag.GetSlot(i) ? $"{i} {Bag.GetSlot(i).name.Replace("(Clone)","")} x{Bag.GetSlot(i).StackCount}" : i+" -"));

        IEnumerator HostWaits()
        {
            Strip(Friend);
            foreach(var prefab in new[]{"Loot_ScrapMetal","Loot_CopperCoil"})
                Need(prefab+" for the friend",State.TestHand(Friend.GetComponent<PlayerController>(),prefab));
            Friend.TakeDamage(1);
            Need("a stove for his arms",State.TestHand(Friend.GetComponent<PlayerController>(),"Loot_Stove"));
            yield return Rest(1);
            int items=State.TestItems.Values.Count(i=>i),since=said.Count,heavies=Heavies();
            Flag("packed");
            yield return Meet("leaving",60);
            yield return Soon("he is gone",150,()=>PlayerHealth.AllPlayers.Count==1);
            Same("the campaign knows it",State.TestPlayers.Count,1);
            Spoke("everyone is told",since);
            var file=Snapshot();
            var guest=file.survivors.FirstOrDefault(s=>s.key!="owner");
            Check("his things are in the file",guest!=null && guest.items.Count>=2 && guest.hearts==1,guest==null ? "no guest" : $"{guest.items.Count} things, {guest.hearts} hearts");
            var stove=Heavy("Loot_Stove");
            Check("what was in his arms lies here",stove && Flat(stove.transform.position,State.Home.transform.position)<120 && Heavies()==heavies,$"{Heavies()} heavy things, before {heavies}");
            Same("the debt stays",Bank.TargetDebt,CampaignRules.Debt(2)+State.TestData.extra+State.Fines);
            Flag("come-back");
            yield return Meet("back",600);
            Same("two people again",PlayerHealth.AllPlayers.Count,2);
            Same("nothing doubled and nothing lost",State.TestItems.Values.Count(i=>i),items);
            Same("and nothing in his arms",Lifted(Friend),"");
            Same("the heavy things are the same",Heavies(),heavies);
        }

        IEnumerator GuestReturns()
        {
            yield return Meet("packed",60);
            yield return Soon("two things in the pockets, one heart",10,()=>Count("Loot_ScrapMetal")>=1 && Count("Loot_CopperCoil")>=1 && Body.CurrentHearts==1);
            yield return Soon("and a stove in his arms",10,()=>Lifted(Body).StartsWith("Loot_Stove"));
            string before=Pockets();
            int day=Day.CurrentDay;
            Flag("leaving",before);
            yield return Leave();
            yield return Meet("come-back",200);
            yield return Enter(report.seed,false,"join",Address);
            yield return Soon("the same pockets",15,()=>Pockets()==before,()=>$"{before} became {Pockets()}");
            yield return Soon("one heart",1,()=>Body.CurrentHearts==1,()=>Body.CurrentHearts);
            Same("the same day",Day.CurrentDay,day);
            Check("his arms are empty, he can lift again",!Bag.Carried && !Me.Carrying);
            yield return Rest(1);
            Check("the stove lies there",Heavy("Loot_Stove"));
            Check("stands on the ground",Standing(out var why),why);
            Flag("back");
        }

        IEnumerator HostEnds()
        {
            State.TestLevel("note/3",1);
            State.TestLay(Tv+"|"+CampaignRules.Pack(55,0,1));
            State.TestLoad(Clockwork+"|"+CampaignRules.Pack(100,7,0),"Loot_Pump","Loot_Stove","Loot_ScrapMetal");
            // The cart somewhere else, so that a guest who comes later has something to be told.
            string id=State.Key(Kind.Settlement,"cart");
            EmptyPockets();
            yield return Approach(Device(id));
            var corners=new List<Vector3>();
            if(Route(Feet,Doorstep(),corners)) yield return Tow(corners,14);
            State.Use(id,Me.gameObject);
            yield return Rest(.5f);
            Flag("leaving");
            yield return Leave();
        }

        IEnumerator GuestIsLeft()
        {
            int before=menus;
            yield return Meet("leaving",120);
            yield return Soon("without a host he is back in the menu",150,()=>menus>before || session.Failed,()=>session.Message);
            if(session.Failed) { Note("message: "+session.Message); yield return Leave(); }
            Check("the menu works",session && !session.Playing && !session.Failed);
        }

        // --- in the middle of a campaign -----------------------------------------------------------------------------------------------------------

        static string World(CampaignState state) => string.Join("\n",state.LevelIds.Where(l=>state.Level(l)!=0 && !l.StartsWith("bite/") && l!=CampaignState.Fuel)
            .OrderBy(l=>l,StringComparer.Ordinal).Select(l=>FormattableString.Invariant($"{l} {state.Level(l):0.##}")));
        string Around() => FormattableString.Invariant($"day {Day.CurrentDay} night {Day.IsNight} money {Bank.CurrentMoney} debt {Bank.TargetDebt} paid {State.PaidIn} strikes {State.Strikes} cargo {State.CargoCount}\ncart {State.Word("cart")}\nbench {State.Word(CampaignState.OnBench)}\n")+
            "open "+string.Join(" ",State.devices.Values.Where(d=>d.opened).Select(d=>d.id).OrderBy(d=>d,StringComparer.Ordinal))+"\n"+World(State);
        static string Ground() => string.Join("\n",FindObjectsByType<LootItem>(FindObjectsSortMode.None).Where(i=>!i.IsInInventory)
            .Select(i=>FormattableString.Invariant($"{i.name.Replace("(Clone)","")} {i.transform.position.x:0} {i.transform.position.z:0}")).OrderBy(l=>l,StringComparer.Ordinal));

        IEnumerator HostTells()
        {
            Day.SetPaused(true);
            yield return Rest(1);
            Flag("world",Around());
            Flag("ground",Ground());
            Flag("cart",Put(State.Scenery.Cart.position));
            Flag("apparent",Apparent());
            yield return Meet("compared",60);
        }

        IEnumerator GuestCompares()
        {
            string world="",ground="";
            Vector3 cart=default;
            yield return Meet("world",60,t=>world=t);
            yield return Meet("ground",60,t=>ground=t);
            yield return Meet("cart",60,t=>cart=Point(t));
            yield return Rest(1);
            Compare("the same state of things",world,Around());
            Compare("the same things on the ground",ground,Ground());
            Around("the cart stands where the host has it",Vector3.Distance(State.Scenery.Cart.position,cart),0,.6);
            string apparent="";
            yield return Meet("apparent",60,t=>apparent=t);
            yield return Rest(2);                                       // the door of the safe takes its time
            Compare("and it all looks the same",apparent,Apparent());
            Flag("compared");
        }

        void Compare(string what,string theirs,string mine)
        {
            var a=theirs.Replace("\r","").Split('\n');
            var b=mine.Split('\n');
            var gone=a.Except(b).Take(6).ToArray();
            var extra=b.Except(a).Take(6).ToArray();
            Check(what,gone.Length==0 && extra.Length==0 && a.Length==b.Length,gone.Length==0 && extra.Length==0 ? $"{a.Length} and {b.Length} lines" :
                $"only the host: {string.Join(", ",gone)}; only the guest: {string.Join(", ",extra)}");
        }
    }
}
