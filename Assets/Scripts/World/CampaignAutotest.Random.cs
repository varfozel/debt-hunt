using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using End=GameManager.RunState;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Somebody who presses everything with anything in the hand, at any hour, and leaves and comes back in the middle of it.
    // What breaks here is a mixture nobody has thought of. The log names every act, the same code of the forest repeats them.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Muddle()
        {
            Quick();
            for(int week=1;week<=Argument("-dhweeks",4);week++)
            {
                int seed=week==1 ? report.seed : report.seed+week*7919;
                yield return Chapter($"week {week} in the forest {seed}");
                yield return Must("start",900,Enter(seed));
                yield return Do("whatever comes to mind",1500,Anything(seed,320));
                yield return Do("leave",120,LeaveIfInside());
            }
        }

        IEnumerator Anything(int seed,int acts)
        {
            var dice=new System.Random(seed);
            UnityEngine.Random.InitState(seed);
            guarded=false;
            int loads=0,wrong=0,n=0;
            string before="";
            var known=new HashSet<string>();
            while(n++<acts && wrong<8)
            {
                var run=Bank.CurrentRunState;
                if(run is not (End.Playing or End.EndlessHunt or End.DebtPaidDecision)) break;
                string act;
                IEnumerator play=null;
                int roll=dice.Next(100);
                if(run==End.DebtPaidDecision) { bool stay=dice.Next(2)==0; act="decide "+(stay ? "to stay" : "to go"); play=Act(()=>State.Decide(stay)); }
                else if(Body.IsDead) { act="lie there"; play=Wait(dice.Next(1,8)); if(roll<30) State.Caw(Feet+Vector3.up*8); }
                else if(roll<34)
                {
                    // The places as often as the cabin, although the cabin has more things.
                    var home=State.devices.Values.Where(d=>d && d.gameObject.activeInHierarchy && d.site==State.Home && d.action!=WorldDevice.Action.Spot).ToArray();
                    var away=State.devices.Values.Where(d=>d && d.gameObject.activeInHierarchy && d.site!=State.Home).ToArray();
                    var small=State.devices.Values.Where(d=>d && d.gameObject.activeInHierarchy && d.action==WorldDevice.Action.Spot).ToArray();
                    int which=dice.Next(100);
                    var from=which<40 ? home : which<75 || small.Length==0 ? away : small;
                    var thing=from.OrderBy(d=>d.id,StringComparer.Ordinal).ElementAt(dice.Next(from.Length));
                    int times=dice.Next(8)==0 ? 3 : 1;
                    act=$"press {thing.id}{(times>1 ? " three times" : "")} with {InHand()}";
                    play=from==small ? Rob(thing) : Presses(thing,times);
                }
                else if(roll<48)
                {
                    string ware=State.TestPrefabs.ContainsKey("Trap") && dice.Next(10)==0 ? "Trap" : wares[dice.Next(wares.Length)];
                    if(!State.TestPrefabs.ContainsKey(ware)) ware="Loot_ScrapMetal";
                    act="find "+ware;
                    play=Act(()=>Find(ware));
                }
                else if(roll<55)
                {
                    var lying=State.TestItems.Where(i=>i.Value && !i.Value.IsInInventory).OrderBy(i=>i.Key,StringComparer.Ordinal).ToArray();
                    if(lying.Length==0) continue;
                    var item=lying[dice.Next(lying.Length)];
                    act="pick up "+item.Key;
                    play=Act(()=>Press(item.Value));
                }
                else if(roll<61) { int slot=dice.Next(PlayerInventory.SlotCount); act="take slot "+slot; play=Act(()=>Bag.SelectSlot(slot)); }
                else if(roll<68)
                {
                    act="use "+InHand();
                    var way=Quaternion.Euler(dice.Next(-25,35),dice.Next(360),0)*Vector3.forward;
                    play=Act(()=> { Look(Eye.transform.position+way*5); if(Bag.SelectedItem) Click(); });
                }
                else if(roll<73) { bool all=dice.Next(2)==0; act=$"drop {(all ? "all" : "one")} of {InHand()}"; play=Act(()=>Bag.DropSelectedItem(all)); }
                else if(roll<78)
                {
                    int ware=dice.Next(CampaignRules.Shop.Length+CampaignRules.Fittings.Length),fitting=ware-CampaignRules.Shop.Length;
                    act="buy "+(fitting<0 ? CampaignRules.Shop[ware].prefab : CampaignRules.Fittings[fitting].name);
                    play=Act(()=> { Near(State.Home.Socket("radio")); State.Buy(fitting<0 ? ware : CampaignState.FirstFitting+fitting,Me.gameObject); });
                }
                else if(roll<82) { int sum=dice.Next(1,9)*50; act="earn "+sum; play=Act(()=>Bank.AddMoney(sum)); }
                else if(roll<84) { act="unload the cart"; play=Act(()=> { Near(State.Key(Kind.Settlement,"cart")); State.Unload(Me.gameObject); }); }
                else if(roll<86) { act="get hurt"; play=Act(()=> { if(!Body.IsInvulnerable) Body.TakeDamage(1); }); }
                else if(roll<88) { bool on=dice.Next(2)==0; act="lamp "+(on ? "on" : "off"); play=Act(()=>Lamp(on)); }
                else if(roll<90) { float yaw=dice.Next(360); act="run somewhere"; play=Runs(yaw,dice.Next(2,7)); }
                else if(roll<93 && Day.CurrentDay<=CampaignRules.Nights && !Day.IsPaused && run==End.Playing)
                {
                    act=Day.IsNight ? "sleep until dawn" : "wait for dusk";
                    play=Act(()=> { if(Day.IsNight) Day.ForceStartNextDay(); else Day.ForceStartNight(); });
                }
                else if(roll<96 && !State.Scenery.Climbing) { act="leave the game and open it again"; loads++; play=OutAndIn(seed,"after: "+before); }
                else { act="wait"; play=Wait(dice.Next(2,25)); }

                Write($"act {n}: {act}");
                yield return play;
                yield return Frames(2);
                if(CampaignMenu.Open) { CampaignMenu.Close(); yield return Frames(2); }
                string bad=Wrong();
                if(bad!=null && known.Add(Regex.Replace(bad,@"[\d.,-]+","#"))) { wrong++; Check($"after '{act}', before that '{before}'",false,bad); }
                before=act;
            }
            Check("everything stayed in order",wrong==0,$"{n-1} acts, {loads} times left and opened again, day {Day.CurrentDay}, {Bank.CurrentRunState}");
            if(Bank.CurrentRunState is End.Playing or End.EndlessHunt or End.DebtPaidDecision) yield break;
            yield return Frames(3);
            Check("an end has its card and its file",State.Summary!=null && Read(seed).Finished,Bank.CurrentRunState);
        }

        static IEnumerator Act(Action what) { what(); yield return null; }
        string InHand() => Bag.SelectedItem ? $"{Bag.SelectedItem.name.Replace("(Clone)","")} x{Bag.SelectedItem.StackCount}" : "an empty hand";

        // Like a parcel at his feet. Whoever has no hand free leaves it there.
        void Find(string prefab)
        {
            var item=State.TestGive(prefab,Feet+Me.transform.forward*.7f);
            item.Interact(Me.gameObject);
            Pick(prefab);
        }

        IEnumerator Presses(WorldDevice thing,int times)
        {
            if(!Press(thing)) { Note("cannot be reached now"); yield break; }
            while(--times>0) { yield return null; State.Use(thing.id,Me.gameObject); }
            for(float t=0;State.Scenery.Climbing && t<30;t+=Time.deltaTime) yield return null;
        }

        IEnumerator Runs(float yaw,float seconds)
        {
            var way=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            Me.transform.rotation=Quaternion.LookRotation(way);
            for(float t=0;t<seconds && !Body.IsDead;t+=Time.deltaTime)
            {
                if(Hull.enabled) Hull.Move((way*6.4f*Me.SpeedMultiplier+Vector3.down*4)*Time.deltaTime);
                yield return null;
            }
        }

        // Whoever leaves takes nothing with him and loses nothing.
        IEnumerator OutAndIn(int seed,string when)
        {
            yield return Wait(1.2f);                                     // whatever was dropped has come to rest
            var a=Snapshot();
            yield return Leave();
            yield return Enter(seed,false);
            var changed=Differences(a,Snapshot());
            Check("the same after opening it again, "+when,changed.Count==0,string.Join("; ",changed));
        }

        // What must hold at any moment, whatever somebody has done.
        // The work of the hands needs a key that is held, and this test has none. So he begins where the work is done.
        static readonly System.Reflection.MethodInfo executes=typeof(CampaignState).GetMethod("Execute",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        IEnumerator Rob(WorldDevice spot)
        {
            if(Reach(spot,out var stand)==0) yield break;
            Warp(stand.foot);
            Look(stand.aim);
            yield return null;
            executes?.Invoke(State,new object[]{spot.id,Me.gameObject});
            yield return Wait(.8f);
        }

        string Wrong()
        {
            if(Bank.CurrentMoney<0) return $"money {Bank.CurrentMoney}";
            if(State.DueNow<0 || State.StillOwed<0 || State.PaidIn>Bank.TargetDebt) return $"paid {State.PaidIn} of {Bank.TargetDebt}, due {State.DueNow}";
            if(State.Strikes is <0 or >1) return $"strikes {State.Strikes}";
            if(!(State.TestFuel>=0 && State.TestFuel<=CampaignRules.TankSize+.01f)) return $"fuel {State.TestFuel}";
            if(Day.CurrentDay is <1 or >CampaignRules.LastMorning) return $"day {Day.CurrentDay}";
            if(State.CargoCount is <0 or >10) return $"{State.CargoCount} things on the cart";
            if(Body.CurrentHearts is <0 or >2 || Body.IsDead!=(Body.CurrentHearts==0)) return $"{Body.CurrentHearts} hearts, dead {Body.IsDead}";
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var item=Bag.GetSlot(i);
                if(!item) continue;
                if(!item.IsInInventory) return $"{item.name} is in pocket {i} and does not know it";
                if(item.StackCount<1 || item.StackCount>Mathf.Max(1,item.MaxStackSize)) return $"{item.name} x{item.StackCount} in pocket {i}";
                for(int k=i+1;k<PlayerInventory.SlotCount;k++) if(Bag.GetSlot(k)==item) return $"{item.name} is in two pockets";
            }
            float edge=State.Grid.size*.5f+30;
            foreach(var pair in State.TestItems)
            {
                var item=pair.Value;
                if(!item || item.IsInInventory) continue;
                var p=item.transform.position;
                if(!(Mathf.Abs(p.x)<edge && Mathf.Abs(p.z)<edge && p.y>-40 && p.y<160)) return $"{pair.Key} {item.name} is outside the world";
                if(State.Ground(p,out var floor) && p.y<floor.y-1.5f) return $"{pair.Key} {item.name} lies under the ground, {floor.y-p.y:0.0} m deep at {Spot3(p)}, he stands at {Spot3(Feet)}";
            }
            foreach(var id in State.LevelIds) if(float.IsNaN(State.Level(id)) || float.IsInfinity(State.Level(id))) return id+" is not a number";
            foreach(var d in State.devices) if(!d.Value) return d.Key+" is destroyed";
            var feet=Feet;
            if(State.Ground(feet,out var under) && feet.y<under.y-1.2f) return $"the player is {under.y-feet.y:0.0} m under the ground";
            if(feet.y<-40) return "the player fell out of the world";
            if(!Body.IsDead && !State.Scenery.Climbing && !CampaignMenu.Open && !Me.IsMovementEnabled) return "the player is alive and cannot move";
            if(Body.IsDead && Enumerable.Range(0,PlayerInventory.SlotCount).Any(i=>Bag.GetSlot(i))) return "the dead still carries something";
            return null;
        }
    }
}
