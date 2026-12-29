using System;
using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // One reason to go to every place, and one price for it.
    public sealed partial class CampaignState
    {
        internal const int CartSize=6; // Boards for one player. What this cart really holds is CartBoards
        const float SawTime=60,FireTime=100,LampTime=90,EngineTime=60;
        internal WorldPoi SiteOf(Kind kind) => Array.Find(Grid.locations,l=>l && l.kind==kind);
        internal static Transform Find(WorldPoi site,string prefix,int index=0) => FindAll(site,prefix).Skip(index).FirstOrDefault();
        internal static IEnumerable<Transform> FindAll(WorldPoi site,string prefix) =>
            site ? site.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith(prefix,StringComparison.Ordinal) &&
                !(t.parent && t.parent.name.StartsWith(prefix,StringComparison.Ordinal))) : Enumerable.Empty<Transform>();

        // More things with one id: every stove of the village, every switchboard of the mast.
        readonly List<WorldDevice> handles=new();

        void BindPlaces()
        {
            var home=Home;
            void Put(Component target,WorldPoi site,string key,UseType action)
            {
                if(target) Offer(target.gameObject,site,key,action);
                else Debug.LogWarning($"Nothing to use as {site.Id}/{key}");
            }
            void Also(Component target,string id)
            {
                if(!target || !devices.TryGetValue(id,out var first) || target.GetComponent<WorldDevice>()) return;
                var d=target.gameObject.AddComponent<WorldDevice>();
                d.id=id;
                d.state=this;
                d.action=first.action;
                d.site=first.site;
                handles.Add(d);
                if(!target.GetComponent<Collider>()) Cover(target.gameObject);
            }
            Put(scenery.Generator,home,"generator",UseType.Generator);
            Put(scenery.Radio,home,"radio",UseType.Shop);
            Put(Find(home,"IronStove"),home,"stove",UseType.Stove);
            Also(Find(home,"Kettle"),home.Socket("stove"));
            Put(Find(home,"DH_MAP_BOARD"),home,"map",UseType.Map);
            Put(Find(home,"Bunk"),home,"bunk",UseType.Bunk);
            Put(scenery.Truck,home,"collector",UseType.Collector);
            var mill=SiteOf(Kind.Sawmill);
            if(mill) Put(Find(mill,"KitMillSaw"),mill,"saw",UseType.Saw);
            var mast=SiteOf(Kind.Radio);
            if(mast)
            {
                Put(Find(mast,"DH_RADIO_RECEIVER"),mast,"mast",UseType.Mast);
                foreach(var board in FindAll(mast,"KitSwitchboard")) Also(board,mast.Socket("mast"));
            }
            var village=SiteOf(Kind.Settlement);
            if(village)
            {
                Put(Find(village,"IronStove"),village,"kitchen",UseType.Kitchen);
                foreach(var stove in FindAll(village,"IronStove").Skip(1)) Also(stove,village.Socket("kitchen"));
            }
            cart=Whole(Find(village,"DH_HANDCART"));
            if(cart) Put(cart,village ? village : home,"cart",UseType.Cart);
            var depot=SiteOf(Kind.Storage);
            if(depot)
            {
                int i=0;
                foreach(var box in FindAll(depot,"KitFreight")) Put(box,depot,"freight/"+i++,UseType.Freight);
            }
            var camp=SiteOf(Kind.Camp);
            if(camp) Put(Find(camp,"FireRing"),camp,"fire",UseType.Fire);
            var shelter=SiteOf(Kind.Shelter);
            if(shelter) Put(Find(shelter,"WoodenCrate"),shelter,"buyer",UseType.Buyer);
            var wreck=SiteOf(Kind.Truck);
            if(wreck) Put(Find(wreck,"KitTruck"),wreck,"truck",UseType.Truck);
            var shed=SiteOf(Kind.Shed);
            if(shed) Put(Find(shed,"DH_AXE"),shed,"axe",UseType.Axe);
            var tower=SiteOf(Kind.Lookout);
            if(tower)
            {
                Put(scenery.LadderFoot,tower,"ladder",UseType.LadderUp);
                Put(scenery.LadderTop,tower,"hatch",UseType.LadderDown);
                Put(scenery.TowerLamp,tower,"lamp",UseType.Lamp);
            }
            int note=0;
            foreach(var book in scenery.Books) Offer(book.gameObject,home,"note/"+note++,UseType.Note);
            Put(scenery.Safe,home,"safe",UseType.Safe);
            if(village && scenery.Bell) Put(scenery.Bell,village,"bell",UseType.Bell);
            if(tower) Put(scenery.Binoculars,tower,"glass",UseType.Glass);
            // These two and the traps have the names of their levels, not of a place.
            void Loose(Transform target,string id,UseType action)
            {
                var d=Offer(target.gameObject,home,id,action);
                devices.Remove(d.id);
                devices[d.id=id]=d;
            }
            Loose(scenery.LostCrate,Crate,UseType.Find);
            Loose(scenery.DeadPack,Pack,UseType.Find);
            for(int i=0;i<TrapIds.Length;i++) Loose(scenery.TrapBodies[i],TrapIds[i],UseType.Trap);
            for(int i=0;i<Grid.Spots.Length;i++) Loose(scenery.SpotAt(i),SpotId(i),UseType.Spot);
            scenery.PutAway();
            int containers=devices.Values.Count(d=>d.action==UseType.Freight);
            PickScratching(containers);
            PickTwo(containers);
            if(cart) cartHome=new Vector4(cart.position.x,cart.position.y,cart.position.z,cart.eulerAngles.y);
        }

        // The cart waits in the yard, so that whoever goes for the second time need not walk home after every fourth thing.
        // It is no part of a village: one of the two has a broken one, and a village stops drawing its things when it is far away.
        Transform Whole(Transform old)
        {
            if(!CampaignKit.Has("DH_HANDCART_V01")) return old;
            var (at,turn)=scenery.CartStand();
            var whole=CampaignKit.Place("DH_HANDCART_V01",session.transform,at,turn);
            if(old) old.gameObject.SetActive(false);
            // Only the boards answer. A box around the raised shafts would stand on the eyes of the one who pulls.
            var box=whole.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=true;
            box.center=new Vector3(0,.62f,.5f);
            box.size=new Vector3(1.4f,1.2f,1.6f);
            return whole;
        }

        // Asked several times in every frame, put together once.
        readonly Dictionary<(Kind,string),string> keys=new();
        internal string Key(Kind kind,string key)
        {
            if(keys.TryGetValue((kind,key),out var full)) return full;
            var site=SiteOf(kind);
            return keys[(kind,key)]=site ? site.Socket(key) : key;
        }

        void RestorePlaces()
        {
            cartPose=data.cart!=Vector4.zero ? data.cart : cartHome;
            scenery.CartAt(cartPose);
            cargo.Clear();
            foreach(var item in data.load) cargo.Add(item.mended==0 ? item.prefab : item.prefab+"|"+item.mended);
            PublishCargo();
            if(data.news.Length>0) SetWord("radio",data.news);
            Forage(clock.CurrentDay);
            foreach(var timer in data.running) Run(timer.id,timer.value);
        }

        // --- dawn --------------------------------------------------------------------------------

        // The quiet places have their one service again. Nothing that was carried away comes back, but far out new mushrooms grow.
        void PlacesAtDawn(int day)
        {
            if(day<2) return;
            foreach(var key in new[]{Key(Kind.Shed,"taken"),Key(Kind.Camp,"burnt"),Key(Kind.Settlement,"cooked"),Key(Kind.Sawmill,"done"),Jam,SawPaid})
                SetLevel(key,0);
            // Only those nobody has picked. What a player laid down in the cabin is his.
            foreach(var old in spawned.Where(s=>s.Key.StartsWith("forage/") && s.Value && !data.collected.Contains(s.Key)).ToArray())
                old.Value.OnSold();
            Forage(day);
        }

        // --- using a place ----------------------------------------------------------------------

        // Menus and ladders belong to the one who presses the key.
        bool UseLocally(WorldDevice device,GameObject actor)
        {
            if(SlipHands(device,actor)) return true;
            switch(device.action)
            {
                case UseType.Shop: CampaignMenu.Show(CampaignMenu.Page.Shop); return true;
                case UseType.Gate: case UseType.Door: case UseType.Generator: return Labours(device,actor);
                case UseType.Doorpost: CampaignMenu.Show(CampaignMenu.Page.Doorpost); return true;
                case UseType.Map: CampaignMenu.Show(CampaignMenu.Page.Board); return true;
                case UseType.Note: CampaignMenu.Read(Number(device.id)); return false;
                case UseType.LadderUp:
                    if(CartPuller==actor.transform) CampaignHud.Say("Let go of the cart first.",3);
                    else scenery.Climb(actor,true);
                    return true;
                case UseType.LadderDown: scenery.Climb(actor,false); return true;
                case UseType.Safe when SafeOpen: CampaignMenu.Read(SafeNote); return true;
                case UseType.Glass: return Peer(device,actor);
                case UseType.Spot: return !Toiled(device,actor);
                case UseType.Fallen: return Clears(device,actor);
                case UseType.Sale: return Labours(device,actor) || HandAtBench(device,actor); // a wrecked one is set right first
                case UseType.Collector when Meeting: ListenOn(); return true;
                default: return false;
            }
        }

        static int Number(string id) => int.Parse(id.Substring(id.LastIndexOf('/')+1));

        void UsePlace(WorldDevice device,GameObject actor)
        {
            var inv=actor.GetComponent<PlayerInventory>();
            var held=inv.SelectedItem;
            void Spend() => inv.ServerConsume(inv.SelectedSlotIndex);
            var site=device.site;
            var at=device.transform.position;
            if(SlipGone(device) is string gone) { Tell(actor,gone+"."); return; }
            switch(device.action)
            {
                case UseType.Slip: TakeSlip(device,actor); break;
                case UseType.Generator: UseGenerator(actor); break;
                case UseType.Stove: UseStove(actor); break;
                case UseType.Bunk: LieDown(actor); break;
                case UseType.Collector: PayCollector(actor); break;
                case UseType.Buyer: if(!SellsCan(actor)) Sell(actor,true); break;
                case UseType.Safe: UseSafe(device,actor); break;
                case UseType.Find: UseFind(device,actor); break;
                case UseType.Spot: UseSpot(device,actor); break;
                case UseType.Trap: UseTrap(device,actor); break;
                case UseType.Bell: Ring(device,actor); break;
                case UseType.Glass: LookAround(actor); break;
                case UseType.Note:
                {
                    int n=Number(device.id);
                    if(n>=CampaignNotes.All.Length) break;
                    SetLevel("note/"+n,1);
                    Worked(CampaignRules.Job.Read,1,null,n<11 ? (Kind)n : Kind.Settlement);
                    break;
                }

                case UseType.Saw:
                    if(On(Jam))
                    {
                        SetLevel(Jam,0);
                        Sound("saw_free",at+Vector3.up,1,120);
                        NoiseSystem.EmitNoise(at,18,"Repair");
                        Tell(actor,"The log is free. The saw runs on.");
                        return;
                    }
                    if(On(device.id)) { Tell(actor,"The saw is running, and it pays as long as it runs."); return; }
                    if(!clock.IsNight) { Tell(actor,"Nobody pays for planks by day. The buyer's truck waits for the dark."); return; }
                    if(On(Key(Kind.Sawmill,"done"))) { Tell(actor,"Everything is sawn for tonight."); return; }
                    if(held is not CanisterItem) { Tell(actor,"The engine is dry. It needs a fuel can."); return; }
                    Spend();
                    SetLevel(SawPaid,0);
                    SetLevel(Jam,0);
                    SetLevel(SawStuck,0);
                    jamAt=SawJams==1 ? UnityEngine.Random.Range(13f,47f) : NextJam(SawTime);
                    Run(device.id,SawTime);
                    SetLevel(Key(Kind.Sawmill,"done"),1);
                    Say($"The saw is running. It pays ${SawWage} every twenty seconds and likes to jam. The whole forest hears it, and so does the wolf.",10);
                    break;

                case UseType.Mast:
                    if(AtMast(device,actor,inv,held)) return;
                    if(clock.IsNight && !Is(held,"Loot_CopperCoil")) { Listen(device,actor); return; }
                    int tomorrow=clock.CurrentDay+1;
                    if((int)Level(device.id)>=tomorrow) { Tell(actor,"The radio is already tuned: "+Forecast()); return; }
                    if(!Is(held,"Loot_CopperCoil")) { Tell(actor,"The winding is burned out. It needs a copper coil."); return; }
                    Spend();
                    SetLevel(device.id,tomorrow);
                    Sound("radio",at,1,40);
                    NoiseSystem.EmitNoise(at,26,"Radio");
                    Say((CampaignRules.Dealt ? "The mast runs until tomorrow. " : "Radio mast: ")+Forecast(),14);
                    Worked(CampaignRules.Job.Mast);
                    break;

                case UseType.Fire:
                    if(On(device.id)) return;
                    if(World==WorldCondition.Downpour) { Tell(actor,"The wood is soaked through. It won't light in this rain."); return; }
                    if(On(Key(Kind.Camp,"burnt"))) { Tell(actor,"It has all burned down for today. There will be brushwood tomorrow."); return; }
                    Run(device.id,FireTime);
                    SetLevel(Key(Kind.Camp,"burnt"),1);
                    NoiseSystem.EmitNoise(at,90,"Fire");
                    hunt.Scare(at,8.5f);
                    Say("The fire is lit. The wolf won't step into its light, but it sees it from far away.",7);
                    break;

                case UseType.Kitchen:
                    if(Wanted(CampaignRules.Job.Cook) && Is(held,"ForestMushroom"))
                    {
                        int pot=WorkToday.need;
                        if(!inv.ServerConsumeUnits("forest_mushroom",pot)) { Tell(actor,$"The pot takes {pot} mushrooms."); return; }
                        Sound("brew",at,.9f,14);
                        Worked(CampaignRules.Job.Cook,pot);
                        return;
                    }
                    if(On(Key(Kind.Settlement,"cooked"))) { Tell(actor,"No rations left today."); return; }
                    var health=actor.GetComponent<PlayerHealth>();
                    if(health.CurrentHearts>=health.MaxHearts) { Tell(actor,"You're not hurt. Leave the rations for somebody who needs them."); return; }
                    health.Heal(1);
                    SetLevel(Key(Kind.Settlement,"cooked"),1);
                    Sound("brew",at,.9f,14);
                    Tell(actor,"Hot porridge out of a tin. You got a heart back.");
                    break;

                case UseType.Axe:
                    if(On(Key(Kind.Shed,"taken"))) return;
                    var axe=Give("Axe",at);
                    if(!inv.ServerTryAddItem(axe,inv.SelectedSlotIndex,out _)) { axe.OnSold(); Tell(actor,"Your pockets are full."); return; }
                    SetLevel(Key(Kind.Shed,"taken"),1);
                    break;

                case UseType.Freight:
                    if(On(device.id)) return;
                    if(!Is(held,"Loot_OldTools") && held is not AxeItem) { Tell(actor,"Sealed. You need tools or an axe."); return; }
                    bool wild=Scratches(device);
                    Spend();
                    SetLevel(device.id,1);
                    Sound("container",at+Vector3.up,1,80);
                    NoiseSystem.EmitNoise(at,45,"Container");
                    var front=device.transform.TransformPoint(CampaignScenery.LocalBounds(device.transform).center);
                    var toward=Vector3.ProjectOnPlane(actor.transform.position-front,Vector3.up).normalized;
                    if(OpensStrange(device,actor,front)) break;
                    int things=2+(new System.Random(data.recipe.Stream(WorldRecipe.Domain.Loot,500,Number(device.id))).Next(100)<45 ? 1 : 0);
                    for(int i=0;i<things;i++)
                    {
                        var p=actor.transform.position-toward*.2f+Vector3.Cross(Vector3.up,toward)*((i-(things-1)*.5f)*.75f);
                        Place(device.id+"/contents/"+i,wild ? i==0 ? "Loot_SwampArtifact" : "Loot_CopperCoil" :
                            Roll(site,300+Number(device.id)*10+i),Ground(p,out var floor) ? floor : p);
                    }
                    if(wild) LetOut(front);
                    else Tell(actor,"The seal broke. So did the tool.");
                    break;

                case UseType.Lamp:
                    if(On(device.id)) { timers.Remove(device.id); SetLevel(device.id,0); return; }
                    Run(device.id,LampTime);
                    NoiseSystem.EmitNoise(site.transform.position,160,"Lamp");
                    Say("The lamp on the tower is lit. It can be seen from everywhere, and the wolf sees it, too.",7);
                    break;

                case UseType.Truck: UseTruck(device,actor,inv); break;
                case UseType.Cart:
                    UseCart(actor,inv);
                    if(CartTaken && LampOffered) SetLevel(SkipLamp,1);
                    break;
            }
        }

        internal string Forecast()
        {
            var wolf=hunt ? hunt.Out.FirstOrDefault() : null;
            var place=Nearest(wolf ? wolf.transform.position : hunt ? hunt.Lair : Home.transform.position);
            int most=0;
            for(int i=1;i<=BigSites;i++) if(ValueLeft(i)>ValueLeft(most)) most=i;
            string text=(most==0 ? "Nothing heavy is left out there." : $"The most is left {At(Grid.locations[most].kind)}: {PiecesLeft(most)} heavy pieces.")+
                $" Right now the wolf is near the {PlaceName(place.kind).ToLowerInvariant()}.";
            if(TonightLine is {Length: >0} tonight) text=tonight+" "+text;
            SetWord("radio",text);
            return text;
        }

        static string Goods(string prefab) => prefab switch
        {
            "Loot_ScrapMetal" => "scrap metal", "Loot_OldTools" => "old tools", "Loot_CopperCoil" => "copper coils",
            "Loot_SwampArtifact" => "swamp relics", "Loot_MilitaryCase" => "military cases", _ => Name(prefab)
        };

        internal WorldPoi Nearest(Vector3 p) => Grid.locations.OrderBy(l=>(l.transform.position-p).sqrMagnitude).First();

        internal static string PlaceName(Kind kind) => kind switch
        {
            Kind.Base => "Cabin", Kind.Sawmill => "Sawmill", Kind.Radio => "Radio mast", Kind.Settlement => "Village",
            Kind.Storage => "Depot", Kind.Danger => "Den", Kind.Lookout => "Lookout", Kind.Camp => "Camp",
            Kind.Shelter => "Shelter", Kind.Truck => "Truck", _ => "Woodshed"
        };

        // --- truck: the fourth way out ---------------------------------------------------------------

        void UseTruck(WorldDevice device,GameObject actor,PlayerInventory inv)
        {
            string id=device.id;
            if(On(id+"/run")) return;
            string part=PartOf(inv.SelectedItem);
            if(part!=null && !On(id+"/"+part))
            {
                inv.ServerConsume(inv.SelectedSlotIndex);
                SetLevel(id+"/"+part,1);
                Sound(part=="fuel" ? "pour" : "repair",device.transform.position+Vector3.up,.9f,22);
                NoiseSystem.EmitNoise(device.transform.position,16,"Repair");
                var left=Missing(id);
                Say(left.Length==0 ? "The truck runs. You can leave as soon as everyone is beside it." : "The truck still needs: "+left+".");
                return;
            }
            var need=Missing(id);
            if(need.Length>0) { Tell(actor,"It won't start. It still needs: "+need+"."); return; }
            if(clock.CurrentDay<CampaignRules.EscapeFrom) { Tell(actor,$"The collector's people still watch the road. The first chance is the night of day {CampaignRules.EscapeFrom}."); return; }
            if(!clock.IsNight) { Tell(actor,"By day they would see you on the road. Leave after dark."); return; }
            if(Scattered(device.transform.position)) { Tell(actor,"Not everyone is here. Are you leaving your friends in the forest?"); return; }
            Run(id+"/run",EngineTime);
            Sound("engine_start",device.transform.position+Vector3.up,1,160);
            NoiseSystem.EmitNoise(device.transform.position,600,"Engine");
            Say("The engine needs a minute, and the whole forest hears it. Stay by the truck.",10);
        }

        static string PartOf(LootItem item) =>
            item && CampaignRules.CraftOf(item.Prefab)==CampaignRules.Craft.Electric ? "power" : Is(item,"Loot_OldTools") ? "tools" : item is CanisterItem ? "fuel" : null;

        internal string Missing(string truck) => string.Join(", ",new[]{("power","something electric and heavy"),("tools","old tools"),("fuel","fuel can")}
            .Where(p=>!On(truck+"/"+p.Item1)).Select(p=>p.Item2));

        bool Scattered(Vector3 at) => players.Values.Any(p=>p && !p.GetComponent<PlayerHealth>().IsDead &&
            Vector3.Distance(p.transform.position,at)>13);

        // --- cart -------------------------------------------------------------------------------------

        [SyncVar] uint puller;
        [SyncVar] bool pulled;
        [SyncVar(hook=nameof(CartMoved))] Vector4 cartPose;
        internal Transform cart;
        Vector4 cartHome,yard;     // where it stands in the morning of the first day, and where it stood before he came to the door
        PlayerController porter;
        readonly List<string> cargo=new();
        float squeak;
        // The first value arrives before the scenery stands. OnStartClient puts the cart there.
        void CartMoved(Vector4 old,Vector4 next) { if(!isServer && scenery) scenery.CartAt(next); }
        internal Vector4 CartPose => cartPose;
        // Where the cart really stands, also while somebody pulls it.
        Vector4 CartNow => scenery.Cart is Transform t && t ? new Vector4(t.position.x,t.position.y,t.position.z,t.eulerAngles.y) : cartPose;
        internal bool CartTaken => pulled;
        internal Transform CartPuller
        {
            get
            {
                if(!pulled) return null;
                if(!Networked) return porter ? porter.transform : null;
                return NetworkClient.spawned.TryGetValue(puller,out var id) && id ? id.transform :
                    NetworkServer.active && NetworkServer.spawned.TryGetValue(puller,out id) && id ? id.transform : null;
            }
        }
        internal int CargoCount => Word("cart").Length==0 ? 0 : Word("cart").Split(';').Length;
        internal int CartBoards => CampaignRules.CartRoom(crew);
        // Taken boards. Asked every frame, counted when something was laid on or taken off.
        internal int CargoBoards
        {
            get
            {
                string load=Word("cart");
                if(ReferenceEquals(load,weighed)) return boards;
                weighed=load;
                boards=0;
                if(load.Length>0) foreach(string word in load.Split(';')) boards+=CampaignRules.Boards(Loaded(word,out _));
                return boards;
            }
        }
        string weighed="";
        int boards;
        internal bool CartHome => scenery.Cart is Transform t && t && Fenced(t.position);

        void PublishCargo() => SetWord("cart",string.Join(";",cargo));

        void UseCart(GameObject actor,PlayerInventory inv)
        {
            var player=actor.GetComponent<PlayerController>();
            if(pulled && porter==player) { LetGo(player); return; }
            var item=inv.SelectedItem;
            // Also while a friend holds the shafts. A full cart can be pulled with something in the hand: there is no other place left for it.
            if(item)
            {
                int need=CampaignRules.Boards(item.Prefab),free=CartBoards-CargoBoards;
                if(need<=free)
                {
                    if(item.StackCount>1) { Tell(actor,"Mushrooms are better off in your pocket."); return; }
                    if(OfTheNight(item)) { Tell(actor,"The relic won't lie still on the boards. You have to carry it."); return; }
                    bool weighs=item.Heavy;
                    cargo.Add(Written(item.Prefab,item.mended));
                    inv.ServerConsume(inv.SelectedSlotIndex);
                    PublishCargo();
                    if(weighs) Sound(Cue("cart_load_heavy","crate"),cart.position+Vector3.up*.6f,1,30);
                    else Sound("crate",cart.position+Vector3.up*.6f,.6f,14);
                    return;
                }
                if(item.Heavy)
                {
                    Tell(actor,free==0 ? "The cart is full." : $"It takes {need} boards, and only {(free==1 ? "one is" : free+" are")} free.");
                    return;
                }
            }
            if(pulled) return;
            porter=player;
            puller=player.netId;
            pulled=true;
            yard=default;
            if(told.Add(player.netId)) Tell(actor,"The cart squeaks, and it likes the road. E to let go, R to take a thing off.",6);
        }
        readonly HashSet<uint> told=new(); // who has heard what the cart is like. Once is enough

        void LetGo(PlayerController player)
        {
            if(!pulled || porter!=player) return;
            pulled=false;
            porter=null;
            cartPose=CartNow;
            dirty=true;
        }

        // The one he looks at, below zero the last one. He says how many he saw: if a friend was quicker, it would be another one.
        internal void Unload(GameObject actor,int index=-1)
        {
            int seen=CargoCount;
            if(seen==0) return;
            if(index<0 || index>=seen) index=seen-1;
            if(NetworkClient.active) CmdUnload((byte)index,(byte)seen);
            else ExecuteUnload(actor,index,seen);
        }
        [Command(requiresAuthority=false)]
        void CmdUnload(byte index,byte seen,NetworkConnectionToClient sender=null) { if(sender?.identity) ExecuteUnload(sender.identity.gameObject,index,seen); }

        void ExecuteUnload(GameObject actor,int index,int seen)
        {
            var t=scenery.Cart;
            if(!ownsCampaign || !Live || !t || cargo.Count!=seen || index>=seen || actor.GetComponent<PlayerHealth>().IsDead ||
                Vector3.Distance(actor.transform.position,t.position)>4.5f) return;
            string prefab=Loaded(cargo[index],out int mended);
            var inv=actor.GetComponent<PlayerInventory>();
            bool heavy=CampaignRules.Heavy(prefab);
            if(heavy && inv.Carried) { Tell(actor,"Your arms are full. G puts it down."); return; }
            if(SpecialUnloaded(prefab,index,actor)) return;
            if(!prefabs.ContainsKey(prefab)) return; // from a newer build. Better on the cart than nowhere
            // Nobody lifts it with the shafts in his hands.
            if(heavy) LetGo(actor.GetComponent<PlayerController>());
            Unstow(index);
            PublishCargo();
            var p=actor.transform.position+actor.transform.right*.55f+actor.transform.forward*.5f;
            var thing=Give(prefab,Ground(p,out var floor) ? floor : p,1,mended);
            if(heavy || inv.CanAcceptItem(thing)) inv.ServerTryAddItem(thing,inv.Pocket,out _);
            dirty=true;
        }

        // On the boards a thing is a word: its name, and how well it was fixed up.
        internal static string Loaded(string word,out int mended)
        {
            int bar=word.IndexOf('|');
            mended=0;
            if(bar<0) return word;
            int.TryParse(word.Substring(bar+1),out mended);
            return word.Substring(0,bar);
        }

        // Heavy pieces are sold one by one on the bench, where the price stands before one decides. Only the collector takes them off the boards.
        int SellCart(Vector3 bench,List<(string what,int n)> sold=null)
        {
            var t=scenery.Cart;
            if(!t || Vector3.Distance(t.position,bench)>13) return 0;
            int sum=0;
            for(int i=cargo.Count-1;i>=0;i--)
            {
                string prefab=Loaded(cargo[i],out int mended);
                if(!prefabs.TryGetValue(prefab,out var model) || CampaignRules.Raw(prefab)==0 ||
                    sold!=null && (prefab==Gold || CampaignRules.CraftOf(prefab)!=CampaignRules.Craft.None || SlipWants(prefab,mended))) continue; // broken pieces go over the bench
                if(sold!=null && CampaignRules.Heavy(prefab) && !TakeInVan(prefab)) continue;
                sum+=Price(prefab,mended);
                sold?.Add((prefab,1));
                Unstow(i);
            }
            PublishCargo();
            return sum;
        }

        void SaveCargo()
        {
            data.load.Clear();
            for(int i=0;i<cargo.Count;i++)
                data.load.Add(new WorldCampaign.Item {id="cart/"+data.made+"/"+i,prefab=Loaded(cargo[i],out int mended),count=1,mended=mended});
        }

        void TickPlaces(float dt)
        {
            sawNoise-=dt;
            string saw=Key(Kind.Sawmill,"saw");
            if(On(saw)) Sawing(saw,dt);
            TickListen(dt);
            TickFinds(dt);
            TickTraps(dt);
            TickDeck(dt);
            TickStock(dt);
            TickSlips(dt);
            TickPush(dt);
            TickTransport(dt);
            if(pulled && porter)
            {
                var at=porter.transform.position;
                if(porter.GetComponent<PlayerHealth>().IsDead) LetGo(porter);
                else if(Indoors(at) && Physics.Raycast(at+Vector3.up*1.2f,Vector3.up,out var roof,6,~0,QueryTriggerInteraction.Ignore) &&
                    roof.collider.GetComponentInParent<WorldPoi>()==Home)
                {
                    // Nobody takes it into the cabin. It stays where it was before he came to the door.
                    LetGo(porter);
                    if(yard!=default) cartPose=yard;
                }
                else
                {
                    if(!devices.TryGetValue(Home.Socket("door"),out var step) || (at-step.ClosedAt).sqrMagnitude>4.5f*4.5f) yard=CartNow;
                    if((squeak-=dt)<=0 && Moving(porter))
                    {
                        squeak=1.35f;
                        NoiseSystem.EmitNoise(at,CampaignRules.CartHeard(On(CampaignRules.AxleId)),"Cart");
                    }
                }
            }
        }
        // A friend who walks behind the cart puts his shoulder to it. No key for it: whoever follows it that closely wants to help.
        [SyncVar] bool shouldered;
        float helped;
        internal bool CartPushed => shouldered;
        void TickPush(float dt)
        {
            helped=Mathf.Max(0,helped-dt);
            if(pulled && players.Count>1 && scenery.Cart is Transform t && t)
                foreach(var p in players.Values)
                    if(p && p!=porter && !p.Carrying && Pushes(p,t) && !p.GetComponent<PlayerHealth>().IsDead && Moving(p)) helped=.6f;
            bool now=pulled && helped>0;
            if(shouldered!=now) shouldered=now;
        }
        // At the tailboard, not beside a wheel.
        static bool Pushes(PlayerController who,Transform t)
        {
            var at=t.InverseTransformPoint(who.transform.position);
            return at.z>1.1f && at.z<2.9f && Mathf.Abs(at.x)<1.1f;
        }
        float sawNoise,jamAt=-1,jammed;
        internal string Jam => Key(Kind.Sawmill,"saw/jam");
        string SawPaid => Key(Kind.Sawmill,"saw/paid");
        string SawStuck => Key(Kind.Sawmill,"saw/stuck");

        // It pays by the piece. Once in every shift a log gets stuck, and the one who ran off earns no more.
        void Sawing(string saw,float dt)
        {
            float left=timers.TryGetValue(saw,out float t) ? t : 0;
            var at=devices[saw].transform.position;
            if(On(Jam))
            {
                timers[saw]=left+dt; // Its clock stands still, too.
                if((jammed+=dt)<40) return;
                timers.Remove(saw);
                SetLevel(Jam,0);
                SetLevel(saw,0);
                Say("Nobody freed the log. The saw has died for tonight.",7);
                return;
            }
            if(sawNoise<=0)
            {
                sawNoise=6;
                NoiseSystem.EmitNoise(SiteOf(Kind.Sawmill).transform.position,420,"Sawmill");
                hunt.Lure(at,420);
            }
            if(Level(SawPaid)<Mathf.FloorToInt((SawTime-left)*CampaignRules.SawParts/SawTime)) PaySaw();
            // Saved in the middle of a shift: the log is still to come.
            if(jamAt<0 && Level(SawStuck)<SawJams) jamAt=NextJam(left);
            if(left>jamAt) return;
            jamAt=-1;
            jammed=0;
            SetLevel(SawStuck,Level(SawStuck)+1);
            SetLevel(Jam,1);
            Sound("saw_jam",at+Vector3.up,1,200);
            Say("The saw has jammed. Somebody has to free the log.",8);
        }

        void PaySaw()
        {
            SetLevel(SawPaid,Level(SawPaid)+1);
            Earn(SawWage);
            if(Level(SawPaid)<CampaignRules.SawParts) return;
            Say($"Everything is sawn. That makes ${SawWage*CampaignRules.SawParts}.",6);
        }

        bool Moving(PlayerController p) { Hurrying(p); return strides.TryGetValue(p,out var s) && s.speed>.5f; }

        void Expired(string id)
        {
            if(id==Key(Kind.Sawmill,"saw"))
            {
                // Dawn cuts a shift short: what is not sawn is not paid.
                while(clock.IsNight && !On(Jam) && Level(SawPaid)<CampaignRules.SawParts) PaySaw();
                SetLevel(Jam,0);
                return;
            }
            if(id==ListenId) { if(clock.IsNight) Heard(); return; }
            // The dead do not drive, and an ending that has come is not undone by an engine that still runs.
            if(!id.EndsWith("/truck/run") || !Live || players.Values.All(p=>!p || p.GetComponent<PlayerHealth>().IsDead)) return;
            var truck=devices.Values.First(d=>d.action==UseType.Truck);
            if(Scattered(truck.transform.position)) { Say("Nobody gets left behind. The engine died, but it will start again."); return; }
            clock.SetPaused(true);
            hunt.Calm();
            Finish(GameManager.RunState.Escaped);
        }
    }
}
