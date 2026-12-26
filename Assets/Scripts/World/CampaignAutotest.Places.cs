using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // Ten places and the cabin: go there, do what the place is for, look at what changed.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Places()
        {
            Quick();
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the clock waits",5,Still());
            yield return Do("every thing answers",400,AllInReach());
            yield return Do("nothing lies in a wall",60,AllLie());
            yield return Do("what falls out of the hand",300,Drops());
            yield return Do("what is thrown",600,Throws());
            yield return Do("every find can be picked up",600,AllFinds());
            yield return Do("crates",200,Crates());
            yield return Do("notes",120,ReadNotes());
            yield return Do("money box",60,Box());
            yield return Do("double price, half price",60,Prices());
            yield return Do("stove",60,Stove());
            yield return Do("medkit",60,Kit());
            yield return Do("tank and coil",60,Tank());
            yield return Do("military case",30,Case());
            yield return Do("sawmill",240,Sawmill());
            yield return Do("radio mast",60,Mast());
            yield return Do("settlement kitchen",60,Kitchen());
            yield return Do("storage",120,Storage());
            yield return Do("lookout tower",120,Tower());
            yield return Do("camp fire",240,Camp());
            yield return Do("truck in the forest",60,Wreck());
            yield return Do("shed",30,Shed());
            yield return Do("handcart",600,Cart());
            yield return Do("doors",200,Doors());
            yield return Do("the next morning",120,Morning());
            yield return Do("the cart stays where it was left",900,CartAfterLoading());
            yield return Do("walk to every place",2400,Tour());
        }

        IEnumerator Still()
        {
            Day.SetPaused(true);
            Check("the clock stands",Day.IsPaused);
            yield break;
        }

        // Also the second stove and the second switchboard, which share the number of the first.
        IEnumerator AllInReach()
        {
            int all=0,good=0;
            foreach(var d in FindObjectsByType<WorldDevice>(FindObjectsSortMode.None).OrderBy(d=>d.id,StringComparer.Ordinal).ThenBy(d=>d.transform.position.x).ToArray())
            {
                if(!d || d.action==UseType.Collector) continue;
                all++;
                if(InReach(d)) good++;
                yield return null;
            }
            Measure("things that answer",good);
            Same("all of them",good,all);
        }

        IEnumerator AllFinds()
        {
            int all=0,good=0;
            foreach(var pair in State.TestItems.ToArray())
            {
                var item=pair.Value;
                if(!item || item.IsInInventory) continue;
                all++;
                string name=$"{pair.Key} {item.name}";
                bool reached=Press(item);
                yield return Frames(2);
                bool got=reached && (!item || item.IsInInventory);
                if(got) good++;
                else Check(name+" can be picked up",false,reached ? $"{(item ? item.transform.position : default):0.0}, E did nothing" : Why(item));
                EmptyPockets();
            }
            Measure("finds",all);
            Same("all finds",good,all);
            Check("the forest is worth a walk",all>=25,all);
        }

        IEnumerator Crates()
        {
            foreach(var d in State.devices.Values.Where(d=>d.action==UseType.Chest).ToArray())
            {
                if(Reach(d,out _)==0) continue;                          // already reported
                Use(d.id);
                yield return Frames(2);
                Check(d.id+" opens",d.opened);
                if(!Check(d.id+" holds something",State.TestItems.TryGetValue(d.id+"/contents",out var item) && item)) continue;
                Check(d.id+" gives it",Press(item),$"{item.name} at {item.transform.position:0.0}");
                yield return Frames(2);
                EmptyPockets();
            }
        }

        IEnumerator ReadNotes()
        {
            paused=true;
            for(int i=0;i<CampaignNotes.All.Length;i++)
            {
                string id=State.Home.Socket("note/"+i);
                if(!Device(id) || Reach(Device(id),out _)==0) continue;
                Use(id);
                yield return Frames(2);
                Check($"note {i} counts as read",State.On("note/"+i));
                CampaignMenu.Close();
                yield return Frames(2);
            }
            paused=false;
            Same("the diary knows them all but the one in the safe",CampaignProfile.NotesRead,CampaignNotes.All.Length-1);
            Use(State.Home.Socket("map"));
            yield return Frames(3);
            Check("the map opens",CampaignMenu.Open);
            CampaignMenu.Close();
            yield return Frames(2);
        }

        IEnumerator Box()
        {
            string pay=State.Home.Socket("pay");
            Bank.SpendMoney(Bank.CurrentMoney);
            int paid=State.PaidIn,since=said.Count;
            Use(pay);
            yield return null;
            Same("nothing paid from an empty box",State.PaidIn,paid);
            Spoke("it says so",since);
            Bank.AddMoney(100);
            Use(pay);
            yield return null;
            Same("paid in",State.PaidIn,paid+100);
            Same("the box is empty",Bank.CurrentMoney,0);
        }

        IEnumerator Prices()
        {
            string bench=State.Home.Socket("sale"),buyer=State.Key(Kind.Shelter,"buyer");
            foreach(var prefab in CampaignRules.Valuables.Append("Loot_GoldBar"))
            {
                int value=State.TestPrefabs[prefab].Value,money=Bank.CurrentMoney;
                Hold(prefab);
                Use(bench);
                yield return Frames(2);
                Same("bench: "+prefab,Bank.CurrentMoney-money,State.DoubleToday==prefab ? value*2 : value);
            }
            State.TestLevel("swap/day",Day.CurrentDay);                  // his swap has a check of its own in "work"
            foreach(var prefab in new[]{"Loot_MilitaryCase","Loot_ScrapMetal"})
            {
                int money=Bank.CurrentMoney;
                Hold(prefab);
                Use(buyer);
                yield return Frames(2);
                Same("dealer: "+prefab,Bank.CurrentMoney-money,State.TestPrefabs[prefab].Value/2);
            }
            int before=Bank.CurrentMoney;
            Hold("Loot_OldTools");
            Hold("Loot_ScrapMetal");
            FreeHand();
            Use(bench);
            yield return Frames(2);
            Check("an empty hand sells everything",Bank.CurrentMoney-before>=State.TestPrefabs["Loot_OldTools"].Value+State.TestPrefabs["Loot_ScrapMetal"].Value && Count("Loot_")==0,Bank.CurrentMoney-before);
        }

        IEnumerator Stove()
        {
            string stove=State.Home.Socket("stove");
            EmptyPockets();
            yield return Unhurt();
            Same("whole and not bitten",State.Bite(Me)+2-Body.CurrentHearts,0);
            Hold("ForestMushroom",State.TestPrefabs["ForestMushroom"].MaxStackSize);
            Hold("ForestMushroom",State.TestPrefabs["ForestMushroom"].MaxStackSize);
            int kept=Bag.CountUnits("forest_mushroom");
            Use(stove);
            yield return null;
            Same("a healthy player keeps the mushrooms",Bag.CountUnits("forest_mushroom"),kept);
            EmptyPockets();
            Body.TakeDamage(1);
            State.Bitten(Body);
            Same("bitten",State.Bite(Me),1);
            Use(stove);
            yield return null;
            Same("no brew without mushrooms",State.Bite(Me),1);
            int need=State.BrewNeeds(Me),cured=State.TestData.cured;
            while(Bag.CountUnits("forest_mushroom")<need)
            {
                int have=Bag.CountUnits("forest_mushroom");
                Hold("ForestMushroom",Mathf.Min(need-have,State.TestPrefabs["ForestMushroom"].MaxStackSize));
                Need("mushrooms are counted",Bag.CountUnits("forest_mushroom")>have);
            }
            Use(stove);
            yield return Frames(2);
            Same("the bite is healed",State.Bite(Me),0);
            Same("a heart is back",Body.CurrentHearts,2);
            Same("the mushrooms are used",Bag.CountUnits("forest_mushroom"),0);
            Same("it is written down",State.TestData.cured,cured+1);
            Check("the herbalist is learned",CampaignProfile.Has(Perk.Herbalist));
        }

        IEnumerator Unhurt()
        {
            yield return Until("the last blow is over",30,()=>!Body.IsInvulnerable);
            Body.Heal(2);
        }

        IEnumerator Kit()
        {
            EmptyPockets();
            yield return Unhurt();
            Hold("Medkit");
            Check("a healthy player keeps the kit",!Click());
            yield return Frames(2);
            Same("it is still there",Count("Medkit"),1);
            Body.TakeDamage(1);
            Same("hurt",Body.CurrentHearts,1);
            Pick("Medkit");
            Check("a click heals",Click());
            yield return Frames(2);
            Same("a heart is back",Body.CurrentHearts,2);
            Same("the kit is used up",Count("Medkit"),0);
        }

        IEnumerator Tank()
        {
            string machine=State.Home.Socket("generator");
            EmptyPockets();
            if(State.On(CampaignState.Power)) { Use(machine); yield return null; }
            State.TestTank(0);
            Use(machine);
            yield return null;
            Check("it does not start with an empty tank",!State.On(CampaignState.Power));
            Hold("Canister");
            Use(machine);
            yield return null;
            Around("half a tank out of a canister",State.TestFuel,CampaignRules.CanisterFuel,.5);
            Same("the canister is used",Count("Canister"),0);
            Hold("Canister");
            Use(machine);
            yield return null;
            Around("a full tank after two",State.TestFuel,CampaignRules.TankSize,.5);
            Hold("Canister");
            Use(machine);
            yield return null;
            Same("a full tank takes nothing",Count("Canister"),1);
            Check("the canister does not keep anybody from the switch",State.On(CampaignState.Power));
            EmptyPockets();
            Hold("Loot_CopperCoil");
            Use(machine);
            yield return null;
            Check("the coil is in",State.On(CampaignState.Coil) && Count("Loot_CopperCoil")==0);
            float before=State.TestFuel,t=0;
            while(t<12) { t+=Time.deltaTime; yield return null; }
            Around("half the fuel per second",(before-State.TestFuel)/t,CampaignRules.FuelPerSecond*.5,.02);
            Hold("Loot_CopperCoil");
            Use(machine);
            yield return null;
            Same("a second coil is not wasted",Count("Loot_CopperCoil"),1);
            if(State.On(CampaignState.Power)) { EmptyPockets(); Use(machine); }
            State.TestLevel(CampaignState.Coil,0);
            State.TestTank(CampaignRules.StartFuel);
            EmptyPockets();
        }

        IEnumerator Case()
        {
            EmptyPockets();
            Hold("Loot_MilitaryCase");
            int since=said.Count;
            Look(Feet+Me.transform.forward*3);
            Check("a click opens the case",Click());
            yield return Frames(2);
            Same("the case is used up",Count("Loot_MilitaryCase"),0);
            var inside=Bag.SelectedItem;
            Note("inside: "+(inside ? inside.name : "nothing"));
            Spoke("it says what was inside",since,inside ? CampaignState.Name(inside.name.Replace("(Clone)","")) : null);
            EmptyPockets();
        }

        IEnumerator Sawmill()
        {
            string saw=State.Key(Kind.Sawmill,"saw");
            EmptyPockets();
            int money=Bank.CurrentMoney,since=said.Count;
            Use(saw);
            yield return null;
            Same("a dry engine pays nothing",Bank.CurrentMoney,money);
            Spoke("it says what is missing",since);
            Hold("Canister");
            Use(saw);
            yield return Frames(2);
            Same("nothing is paid in advance",Bank.CurrentMoney,money);
            Same("the canister is used",Count("Canister"),0);
            Check("the saw runs",State.On(saw));
            Hold("Canister");
            Use(saw);
            yield return Frames(2);
            Same("no second canister while it runs",Count("Canister"),1);
            // It pays every twenty seconds. Once a log jams, and its clock stands until somebody frees it.
            float ran=0,stood=0;
            int parts=0,jams=0;
            for(float t=0;t<120 && State.On(saw);t+=Time.deltaTime)
            {
                if(State.On(State.Jam))
                {
                    stood+=Time.deltaTime;
                    if(stood>6 && jams==0)
                    {
                        jams++;
                        int before=Bank.CurrentMoney;
                        Use(saw);
                        yield return Frames(2);
                        Check("the log is free",!State.On(State.Jam) && State.On(saw) && Bank.CurrentMoney==before);
                        Same("that costs no fuel",Count("Canister"),1);
                    }
                }
                else ran+=Time.deltaTime;
                int paid=(Bank.CurrentMoney-money)/CampaignRules.SawPart;
                if(paid>parts) { parts=paid; if(parts<=CampaignRules.SawParts) Around($"part {parts} is paid in time",ran,parts*20,1.5); }
                yield return null;
            }
            Same("it jams once",jams,1);
            Around("the shift takes a minute of sawing",ran,60,1.5);
            Same("the whole shift is paid",Bank.CurrentMoney,money+CampaignRules.SawPay);
            Use(saw);
            yield return Frames(2);
            Same("one shift a day",Bank.CurrentMoney,money+CampaignRules.SawPay);
            Same("the canister is still there",Count("Canister"),1);
            EmptyPockets();
        }

        IEnumerator Mast()
        {
            string mast=State.Key(Kind.Radio,"mast");
            EmptyPockets();
            Use(mast);
            yield return null;
            Same("no repair with empty hands",State.Level(mast),0f);
            int since=said.Count;
            Hold("Loot_CopperCoil");
            Use(mast);
            yield return Frames(2);
            Same("it announces tomorrow",State.Level(mast),Day.CurrentDay+1f);
            Same("the coil is used",Count("Loot_CopperCoil"),0);
            Check("radios work",State.RadioOnAir);
            Check("the forecast is kept",State.Word("radio").Length>10,State.Word("radio"));
            Spoke("the mast speaks",since);
            Hold("Loot_CopperCoil");
            Use(mast);
            yield return Frames(2);
            Same("a second coil is not wasted",Count("Loot_CopperCoil"),1);
            // Every switchboard with the prompt has to work, not only the receiver.
            foreach(var twin in FindObjectsByType<WorldDevice>(FindObjectsSortMode.None).Where(d=>d.id==mast && d!=Device(mast)).ToArray())
            {
                State.TestLevel(mast,0);
                EmptyPockets();
                Hold("Loot_CopperCoil");
                if(!Check(twin.name+" can be reached",Press(twin))) continue;
                yield return Frames(2);
                Same($"{twin.name} at {twin.transform.position:0.0} works",State.Level(mast),Day.CurrentDay+1f);
            }
            State.TestLevel(mast,Day.CurrentDay+1);
            EmptyPockets();
        }

        IEnumerator Kitchen()
        {
            string pot=State.Key(Kind.Settlement,"kitchen"),cooked=State.Key(Kind.Settlement,"cooked");
            yield return Unhurt();
            Use(pot);
            yield return null;
            Check("the healthy leave the food",!State.On(cooked));
            Body.TakeDamage(1);
            Same("hurt",Body.CurrentHearts,1);
            Use(pot);
            yield return Frames(2);
            Same("a heart for the hurt",Body.CurrentHearts,2);
            Check("eaten for today",State.On(cooked));
            foreach(var twin in FindObjectsByType<WorldDevice>(FindObjectsSortMode.None).Where(d=>d.id==pot && d!=Device(pot)).ToArray())
            {
                yield return Unhurt();
                Body.TakeDamage(1);
                State.TestLevel(cooked,0);
                if(!Check(twin.name+" can be reached",Press(twin),twin.transform.position)) continue;
                yield return Frames(2);
                Same($"{twin.name} at {twin.transform.position:0.0} works",Body.CurrentHearts,2);
            }
            State.TestLevel(cooked,1);
            yield return Unhurt();
        }

        IEnumerator Storage()
        {
            bool axe=State.TestPrefabs.ContainsKey("Axe");
            foreach(var d in State.devices.Values.Where(d=>d.action==UseType.Freight).OrderBy(d=>d.id,StringComparer.Ordinal).ToArray())
            {
                if(Reach(d,out _)==0) continue;
                EmptyPockets();
                Use(d.id);
                yield return null;
                Check(d.id+" stays shut without a tool",!State.On(d.id));
                string tool=axe && d.id.EndsWith("/1") ? "Axe" : "Loot_OldTools";
                Hold(tool);
                int items=State.TestItems.Count;
                Use(d.id);
                yield return Frames(2);
                Check(d.id+" opens",State.On(d.id));
                Same(tool+" breaks",Count(tool),0);
                var inside=State.TestItems.Where(p=>p.Key.StartsWith(d.id+"/contents")).Select(p=>p.Value).Where(i=>i).ToArray();
                Check(d.id+" gives two or three things",inside.Length is 2 or 3,string.Join(", ",inside.Select(i=>$"{i.name} at {i.transform.position:0.0}")));
                foreach(var item in inside)
                {
                    string name=item.name;
                    Grab($"{d.id}: {name} can be picked up",item);
                    yield return Frames(2);
                }
                EmptyPockets();
            }
        }

        IEnumerator Tower()
        {
            string foot=State.Key(Kind.Lookout,"ladder"),hatch=State.Key(Kind.Lookout,"hatch"),lamp=State.Key(Kind.Lookout,"lamp");
            Use(foot);
            yield return null;
            Check("climbing",State.Scenery.Climbing);
            yield return Until("up in time",6,()=>!State.Scenery.Climbing);
            yield return Wait(1.5f);
            Check("on the platform",State.Scenery.OnTower(Me.transform.position) && Me.IsGrounded,Me.transform.position);
            Check("can walk up there",Me.IsMovementEnabled);
            Use(lamp);
            yield return null;
            Check("the lamp burns",State.On(lamp));
            Use(lamp);
            yield return null;
            Check("and goes out",!State.On(lamp));
            Use(lamp);
            yield return Until("it goes out by itself",100,()=>!State.On(lamp));
            Check("still on the platform",State.Scenery.OnTower(Me.transform.position),Me.transform.position);
            Use(hatch);
            yield return null;
            yield return Until("down in time",6,()=>!State.Scenery.Climbing);
            yield return Wait(1);
            Check("back on the ground",Standing(out var why) && !State.Scenery.OnTower(Me.transform.position),why);
        }

        IEnumerator Camp()
        {
            string fire=State.Key(Kind.Camp,"fire"),burnt=State.Key(Kind.Camp,"burnt");
            Use(fire);
            yield return Frames(2);
            if(State.World==WorldCondition.Downpour) { Check("nothing burns in a downpour",!State.On(fire)); yield break; }
            Check("the fire burns",State.On(fire));
            Check("the wood is used",State.On(burnt));
            yield return Until("it burns down",110,()=>!State.On(fire));
            Use(fire);
            yield return Frames(2);
            Check("one fire a day",!State.On(fire));
        }

        IEnumerator Wreck()
        {
            string truck=State.Key(Kind.Truck,"truck");
            EmptyPockets();
            Use(truck);
            yield return null;
            Check("it does not start without parts",!State.On(truck+"/run"),State.Missing(truck));
            foreach(var (part,prefab) in new[]{("coil","Loot_CopperCoil"),("tools","Loot_OldTools"),("fuel","Canister")})
            {
                Hold(prefab);
                Use(truck);
                yield return Frames(2);
                Check($"{prefab} fits",State.On(truck+"/"+part) && Count(prefab)==0);
            }
            Same("nothing is missing",State.Missing(truck),"");
            Note("prompt: "+Ask(truck));
        }

        IEnumerator Shed()
        {
            EmptyPockets();
            string axe=State.Key(Kind.Shed,"axe");
            Use(axe);
            yield return Frames(2);
            Same("the axe is in the hand",Count("Axe"),1);
            Check("the nail is empty",!Device(axe).gameObject.activeInHierarchy);
            EmptyPockets();
        }

        // The whole way along the road, the way the cart is meant.
        IEnumerator Cart()
        {
            string id=State.Key(Kind.Settlement,"cart");
            Hold("Loot_ScrapMetal");
            Use(id);
            yield return null;
            Hold("Loot_OldTools");
            Use(id);
            yield return null;
            Same("two things on the boards",State.CargoCount,2);
            Hold("ForestMushroom",2);
            Use(id);
            yield return null;
            Same("mushrooms stay in the pocket",State.CargoCount,2);
            EmptyPockets();
            Use(id);
            yield return Frames(2);
            Need("the cart is pulled",State.CartTaken && State.CartPuller==Me.transform);
            Check("pulling is heavy",Me.Burdened);
            float worst=0,deep=0,high=0;
            yield return Walk("cart to the cabin",Doorstep(),2.5f,4,900,()=>
            {
                var cart=State.Scenery.Cart.position;
                worst=Mathf.Max(worst,Vector3.Distance(cart,Me.transform.position));
                if(!State.Ground(cart,out var floor)) return;
                deep=Mathf.Max(deep,floor.y-cart.y);
                high=Mathf.Max(high,cart.y-floor.y);
            });
            Check("the cart stays in the hands",worst<4.2f,$"{worst:0.0} m at most");
            Check("the cart stays on the ground",deep<.6f && high<1.2f,$"{deep:0.00} m below, {high:0.00} m above");
            // The hands are full, so E lets go wherever the ray finds the cart.
            State.Use(id,Me.gameObject);
            yield return Frames(2);
            Check("let go",!State.CartTaken);
            yield return Frames(20);
            Check("walks freely again",!Me.Burdened);
            Around("it stands where it was left",Vector3.Distance(State.Scenery.Cart.position,State.CartPose),0,.35);
            Warp(BesideCart());
            State.Unload(Me.gameObject);
            yield return Frames(2);
            Same("one thing unloaded",State.CargoCount,1);
            var dropped=State.TestItems.Values.FirstOrDefault(i=>Named(i,"Loot_OldTools") && !i.IsInInventory && Flat(i.transform.position,Feet)<2);
            Check("it lies beside the cart",dropped);
            int money=Bank.CurrentMoney;
            EmptyPockets();
            Use(State.Home.Socket("sale"));
            yield return Frames(2);
            Same("the bench takes what is on the cart",Bank.CurrentMoney-money,
                Flat(State.Scenery.Cart.position,Me.transform.position)<=13 ? State.TestPrefabs["Loot_ScrapMetal"].Value*(State.DoubleToday=="Loot_ScrapMetal" ? 2 : 1) : 0);
            Same("the cart is empty",State.CargoCount,0);
        }

        Vector3 BesideCart()
        {
            var p=State.Scenery.Cart.position+State.Scenery.Cart.right*1.7f;
            return State.Ground(p,out var floor) ? floor : p;
        }

        IEnumerator Doors()
        {
            foreach(var id in State.devices.Values.Where(d=>d.action==UseType.Door).Select(d=>d.id).Distinct().OrderBy(d=>d,StringComparer.Ordinal).ToArray())
            {
                var d=Device(id);
                if(Reach(d,out _)==0) continue;
                EmptyPockets();
                bool first=id==State.Home.Socket("door") || id.EndsWith("/door/0");
                if(d.opened) { Use(id); yield return Frames(2); }
                Check(id+" shuts",!d.opened);
                yield return Wait(.8f);                                 // the leaf swings
                var middle=d.ClosedAt+Vector3.up;
                Check(id+" really blocks the way",Physics.Raycast(middle-d.Inward*1.1f,d.Inward,out var hit,2.2f,~0,QueryTriggerInteraction.Ignore),
                    hit.collider ? hit.collider.name : "nothing in the doorway");
                Check(id+" is shut for the wolf",d.TryGetComponent<NavMeshObstacle>(out var carve) && carve.enabled);
                if(first)
                {
                    Hold("Loot_ScrapMetal");
                    Use(id);
                    yield return Frames(2);
                    Check(id+" is propped",State.Propped(d) && Count("Loot_ScrapMetal")==0 && !d.opened);
                    Use(id);
                    yield return Frames(2);
                    Check(id+" opens and the prop falls",d.opened && !State.Propped(d));
                    Use(id);
                    yield return Frames(2);
                    Hold("Loot_ScrapMetal");
                    Use(id);
                    yield return Frames(2);
                    Need(id+" is propped again",State.Propped(d));
                    Check(id+" holds the wolf once",!Hunt.Break(d) && !d.opened);
                    yield return Frames(2);
                    Check(id+" has lost its prop",!State.Propped(d) && !d.opened);
                    Check(id+" gives way without a prop",Hunt.Break(d));
                    yield return Frames(2);
                    Check(id+" is broken",State.On(id+"/broken") && d.opened);
                    State.Use(id,Me.gameObject);
                    yield return Frames(2);
                    Check(id+" cannot be shut again tonight",d.opened);
                }
                else
                {
                    Use(id);
                    yield return Frames(2);
                    Check(id+" opens",d.opened);
                }
            }
        }

        IEnumerator Morning()
        {
            EmptyPockets();
            Warp(Doorstep());
            int day=Day.CurrentDay;
            var broken=State.LevelIds.Where(l=>l.EndsWith("/broken") && State.On(l)).ToArray();
            Check("something was broken",broken.Length>0);
            Day.ForceStartNextDay();
            yield return Frames(3);
            Day.SetPaused(true);
            Same("a new day",Day.CurrentDay,day+1);
            foreach(var id in broken)
            {
                string door=id.Substring(0,id.Length-7);
                Check(door+" is mended",!State.On(id));
                Use(door);
                yield return Frames(2);
                Check(door+" works again",!Device(door).opened);
                Use(door);
                yield return Frames(2);
            }
            foreach(var key in new[]{State.Key(Kind.Shed,"taken"),State.Key(Kind.Camp,"burnt"),State.Key(Kind.Settlement,"cooked"),State.Key(Kind.Sawmill,"done")})
                Check(key+" starts over",!State.On(key));
            Check("the axe hangs again",Device(State.Key(Kind.Shed,"axe")).gameObject.activeInHierarchy);
            var fresh=State.TestItems.Where(p=>p.Key.EndsWith("#"+Day.CurrentDay)).ToArray();
            Same("new things in the forest",fresh.Length,CampaignRules.Refill(1));
            Check("a crate is full again",State.devices.Values.Any(d=>d.action==UseType.Chest && !d.opened));
            var grown=State.TestItems.Where(p=>p.Key.StartsWith($"forage/{Day.CurrentDay}/")).ToArray();
            Check("new mushrooms",grown.Length>=2,grown.Length);
            foreach(var pair in fresh.Concat(grown))
            {
                Grab(pair.Key+" can be picked up",pair.Value);
                yield return Frames(2);
                EmptyPockets();
            }
        }

        IEnumerator CartAfterLoading()
        {
            var at=State.Scenery.Cart.position;
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            var changed=Differences(before,Snapshot());
            Check("the second day comes back as it was",changed.Count==0,string.Join("; ",changed));
            Around("the cart stands where it was left",Vector3.Distance(State.Scenery.Cart.position,at),0,.6);
            Day.SetPaused(true);
        }

        // On foot from the gate to every place and through its entrance.
        IEnumerator Tour()
        {
            foreach(var site in State.Grid.locations.Where(l=>l && l.kind!=Kind.Base).ToArray())
            {
                string name=CampaignState.PlaceName(site.kind);
                var gate=State.Scenery.Gates[0];
                var goal=site.transform.TransformPoint(site.entrances.Length>0 ? site.entrances[0] : Vector3.zero);
                var corners=new List<Vector3>();
                var from=gate.position+gate.rotation*Vector3.forward*3;
                if(!Check(name+": a way on foot",Route(from,goal,corners),$"to {goal:0.0}")) continue;
                float length=0;
                for(int i=1;i<corners.Count;i++) length+=Vector3.Distance(corners[i-1],corners[i]);
                Measure($"way to {name}",length,"m");
                // The last stretch is where a place can be shut off.
                int start=corners.Count-1;
                float last=0;
                while(start>0 && last<70) { last+=Vector3.Distance(corners[start],corners[start-1]); start--; }
                if(!State.Ground(corners[start],out var floor)) floor=corners[start];
                Warp(floor);
                yield return null;
                bool arrived=false;
                yield return Try(Follow(name+": the last stretch",corners.Skip(start+1).ToList(),1.6f,4.5f,90),()=>arrived=true);
                if(arrived) Check(name+": stands there",Standing(out var why),why);
            }
        }

        // One stretch that fails must not cost the others.
        IEnumerator Try(IEnumerator inner,Action done)
        {
            while(true)
            {
                try { if(!inner.MoveNext()) break; }
                catch(Halt) { yield break; }
                yield return inner.Current;
            }
            done();
        }
    }
}
