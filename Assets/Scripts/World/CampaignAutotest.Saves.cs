using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using Call=DebtHunt.World.CampaignState.Call;
using Job=DebtHunt.World.CampaignRules.Job;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Task=DebtHunt.World.CampaignRules.Work;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // Somebody leaves in the middle of everything new and comes back. What was going on goes on, nothing is paid, given or lost twice.
    // The visits, the question at the end, the last hunt, the saw and the siege are saved in the scenarios they belong to.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Saves()
        {
            Quick();
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the clock waits",5,Still());
            yield return Do("three numbers of four",300,SafeBetween());
            yield return Do("the safe has just been opened",300,SafeLeft());
            yield return Do("with his eyes at the glass",200,GlassLeft());
            yield return Do("a campaign of the old design",60,OldRefused());
            yield return Do("with a foot in a trap",400,TrapsKept());
            yield return Do("a thing in the air",400,FlightKept());
            yield return Do("while the bell swings",200,BellKept());
            yield return Do("with the cart in his hands",300,CartKept());
            yield return Do("bitten, one door shut, one broken",300,DoorsKept());
            yield return Must("dawn 2",300,Tomorrow());
            yield return Do("day 2: the crate",400,FindKept(CampaignState.Crate));
            yield return Do("day 2: a container and a wooden box",300,BoxesKept());
            yield return Do("day 2: asleep on the bunk",200,BunkLeft());
            yield return Must("night 2",60,Evening());
            yield return Do("night 2: lamp and fire",300,FiresKept());
            yield return Do("night 2: with the headphones on",300,ListenLeft());
            yield return Must("dawn 3",300,Tomorrow());
            yield return Do("day 3: half of the money is paid",400,VisitKept());
            yield return Do("day 3: the backpack",400,FindKept(CampaignState.Pack));
            yield return Do("day 3: two relics in his bed",300,DenKept());
            yield return Must("night 3",60,Evening());
            yield return Do("night 3: what goes wrong tonight",300,TroubleKept());
            yield return Do("night 3: he has eaten",300,FedKept());
        }

        // Out in the middle of it, and in again.
        IEnumerator Again(string what,string expected=null,bool alive=true)
        {
            bool still=Day.IsPaused,safe=guarded;
            var before=Snapshot();
            var stood=Feet;
            yield return Leave();
            yield return Enter(report.seed,false);
            guarded=safe;
            var after=Snapshot();
            if(still) Day.SetPaused(true);
            var changed=Differences(before,after).Where(d=>expected==null || !d.StartsWith(expected,StringComparison.Ordinal)).ToArray();
            Check(what+": it comes back as it was",changed.Length==0,string.Join("; ",changed));
            if(!alive) yield break;
            yield return Wait(1.8f);                                    // the door of an open safe swings open once more
            bool stands=Standing(out string why);
            // Not even leaving the game brings him home. Who was at home already may begin at its door.
            Check(what+": he is where he was",stands && (Flat(Feet,stood)<6 || AtHome && Flat(stood,State.Home.transform.position)<24),$"{why}, {Flat(Feet,stood):0} m from there");
            Check(what+": his hands and feet are free",Me.IsMovementEnabled && Hull.enabled && !Me.Held && State.HeldUntil==0 && !Me.Burdened && !State.Peering && Eye.fieldOfView>40 && Up,
                $"moves {Me.IsMovementEnabled}, held {Me.Held}, burdened {Me.Burdened}, peering {State.Peering}, view {Eye.fieldOfView:0}, on the bunk {!Up}");
        }

        IEnumerator ReadNote(int note)
        {
            paused=true;
            Use(State.Home.Socket("note/"+note));
            yield return Frames(3);
            CampaignMenu.Close();
            yield return Frames(2);
            paused=false;
        }

        // --- the safe ------------------------------------------------------------------------------------------------------------

        IEnumerator SafeBetween()
        {
            string safe=State.Home.Socket("safe");
            for(int k=0;k<3;k++) yield return ReadNote((int)State.DigitAt(k));
            string dial=Dial;
            Same("one number is missing",dial.Count(c=>c=='?'),1);
            yield return Again("three numbers of four");
            Same("the same three numbers are known",Dial,dial);
            Use(safe);
            yield return Frames(2);
            Check("it stays shut",!State.SafeOpen);
            yield return ReadNote((int)State.DigitAt(3));
            Check("the last number is known",!Dial.Contains('?') && Dial.StartsWith(dial.Substring(0,3),StringComparison.Ordinal),$"{dial} became {Dial}");
        }

        IEnumerator SafeLeft()
        {
            string safe=State.Home.Socket("safe");
            var at=State.Scenery.Safe.position;
            EmptyPockets();
            string before=Loot(at,2.6f);
            Use(safe);
            yield return Frames(3);
            Need("the safe is open",State.SafeOpen);
            yield return Wait(4);                                       // the door takes its time
            string lies=Loot(at,2.6f),seen=Apparent();
            Same("four things lie before it",Pieces(lies)-Pieces(before),4);
            yield return Again("the safe is open");
            yield return Wait(4);
            Same("the same things lie before it",Loot(at,2.6f),lies);
            Same("and it looks the same",Apparent(),seen);
            // All of them first: one lies on the other, and what is taken from under it says nothing about the loading.
            var heap=State.TestItems.Values.Where(i=>i && !i.IsInInventory && Vector3.Distance(i.transform.position,at)<2.6f).ToArray();
            foreach(var item in heap) Check($"{item.name} lies well after loading",Lies(item)=="",Lies(item));
            foreach(var item in heap)
            {
                string name=item.name;
                Grab($"{name} can be picked up after loading",item);
                yield return Frames(2);
            }
            EmptyPockets();
            int things=State.TestItems.Count;
            paused=true;
            Use(safe);
            yield return Frames(3);
            Check("the letter can be read, and nothing comes out twice",CampaignMenu.Open && State.TestItems.Count==things,$"{things} things, now {State.TestItems.Count}");
            CampaignMenu.Close();
            yield return Frames(2);
            paused=false;
        }

        // --- by day ---------------------------------------------------------------------------------------------------------------

        // Refused with a clear word, and the file stays as it is.
        IEnumerator OldRefused()
        {
            yield return null;
            var old=Snapshot();
            old.edition=0;
            string word="";
            try { WorldCampaign.Load(old.Save()); }
            catch(OldCampaignException e) { word=e.Message; }
            Check("it is refused",word.Length>20,word);
        }

        IEnumerator GlassLeft()
        {
            paused=true;
            Use(State.Key(Kind.Lookout,"glass"));
            yield return Wait(.6f);
            Need("his eyes are at the glass",State.Peering);
            yield return Again("with his eyes at the glass");
        }

        // One sprung, one bent, one set by himself, and his own foot in the next one.
        IEnumerator TrapsKept()
        {
            guarded=true;
            string mine=null;
            if(Owned)
            {
                Yard(4);
                Hold("Trap");
                var before=Traps(CampaignState.Armed);
                for(int a=0;a<6 && mine==null;a++)
                {
                    Me.transform.rotation*=Quaternion.Euler(0,a*60,0);
                    Look(Feet+Me.transform.forward*2);
                    Click();
                    yield return Frames(3);
                    mine=Traps(CampaignState.Armed).Except(before).FirstOrDefault();
                }
                Need("his own trap is set",mine!=null);
            }
            // The first ones lie around the den, and somebody sleeps there. He steps into one of the village.
            var wild=Traps(CampaignState.Armed).Where(id=>id!=mine).Reverse().ToArray();
            if(!Check("three rusty ones are armed",wild.Length>=3,wild.Length)) yield break;
            State.TestLevel(wild[1],CampaignState.Snapped);
            State.TestLevel(wild[2],CampaignState.Bent);
            Warp(State.PoseOf(wild[0]).position);
            yield return Until("the iron holds him",3,()=>State.HeldUntil>0);
            string seen=Apparent();
            yield return Again("with a foot in a trap");
            Same("every trap is as it was",Apparent(),seen);
            if(mine==null) yield break;
            yield return Wait(1.5f);
            Warp(State.PoseOf(mine).position);
            yield return Until("his own one bites after loading, too",3,()=>State.HeldUntil>0 && (int)State.Level(mine)==CampaignState.Snapped,()=>State.Level(mine));
            yield return Until("and lets go",CampaignRules.TrapPlayer+1,()=>State.HeldUntil==0 && !Me.Held);
        }

        IEnumerator FlightKept()
        {
            foreach(bool thrown in new[]{true,false})
            {
                string how=thrown ? "thrown" : "dropped";
                Yard(5);
                EmptyPockets();
                var thing=Hold("Loot_ScrapMetal");
                Look(Eye.transform.position+Me.transform.forward*9+Vector3.up*1.6f);
                if(thrown) Click(); else Need("G lets it fall",Bag.DropSelectedItem());
                yield return Frames(3);
                Check(how+": it is still in the air",!thing.IsInInventory && !Rests(thing));
                var at=thing.transform.position;
                yield return Again(how);
                var there=State.TestItems.Values.FirstOrDefault(i=>Named(i,"Loot_ScrapMetal") && !i.IsInInventory && Vector3.Distance(i.transform.position,at)<.1f);
                if(!Check(how+": it lies where it was going to",there,Spot3(at))) continue;
                Check(how+": and lies well",Rests(there) && Lies(there)=="",Lies(there));
                Grab(how+": it can be picked up",there);
                yield return Frames(2);
            }
            EmptyPockets();
        }

        IEnumerator BellKept()
        {
            string bell=State.Key(Kind.Settlement,"bell");
            Use(bell);
            yield return Wait(2);
            Need("it swings",State.On(bell));
            yield return Again("while the bell swings");
            float left=Clocks.TryGetValue(bell,out float t) ? t : 0;
            int since=said.Count;
            Use(bell);
            yield return Frames(2);
            Check("nobody rings it twice in a row",State.On(bell) && Clocks[bell]<=left,$"{left:0} s, then {Clocks[bell]:0} s");
            Spoke("he is told why",since);
            Clocks[bell]=1;
            yield return Until("then it rests",5,()=>!State.On(bell));
        }

        IEnumerator CartKept()
        {
            string id=State.Key(Kind.Settlement,"cart");
            yield return CartHome();
            foreach(string prefab in new[]{"Loot_ScrapMetal","Loot_OldTools"}) { Hold(prefab); Use(id); yield return Frames(2); }
            EmptyPockets();
            Use(id);
            yield return Frames(2);
            Need("he pulls the cart",State.CartTaken && Me.Burdened);
            var way=(Doorstep()-State.Home.transform.position).normalized;
            var from=State.Scenery.Cart.position;
            for(float t=0;t<2.5f;t+=Time.deltaTime) { Hull.Move((way*2.2f+Vector3.down*4)*Time.deltaTime); yield return null; }
            var at=State.Scenery.Cart.position;
            Check("he has pulled it for some metres",Flat(at,from)>2,$"{Flat(at,from):0.0} m");
            yield return Again("with the cart in his hands");
            Check("nobody pulls it",!State.CartTaken);
            Around("it stands where he let go",Vector3.Distance(State.Scenery.Cart.position,at),0,.35);
            Same("everything is still on it",State.CargoCount,2);
            FreeHand();
            Use(id);
            yield return Frames(2);
            Check("he can take it again",State.CartTaken && Me.Burdened);
            State.Use(id,Me.gameObject);
            yield return Frames(2);
        }

        static string Hinge(WorldDevice d) => FormattableString.Invariant($"{(d.opened ? "open" : "shut")} at {d.transform.localPosition:0.00} turned {d.transform.localEulerAngles:0}, ")+
            (d.TryGetComponent<Collider>(out var c) && c.enabled ? "solid" : "fallen");

        IEnumerator DoorsKept()
        {
            var home=Device(State.Home.Socket("door"));
            var other=State.devices.Values.Where(d=>d.action==UseType.Door && d.site && d.site.kind!=Kind.Base).OrderBy(d=>d.id,StringComparer.Ordinal).FirstOrDefault(d=>Reach(d,out _)>0);
            Need("there are two doors",home && other);
            EmptyPockets();
            foreach(var d in new[]{home,other}) if(d.opened) { Use(d.id); yield return Frames(2); }
            Hunt.Break(other);
            yield return Wait(2);                                       // it falls
            Need("one is shut, one is broken",!home.opened && State.On(other.id+"/broken"));
            string one=Hinge(home),two=Hinge(other),first=home.id,second=other.id;
            State.TestLevel(CampaignState.BiteId(Body),2);
            guarded=true;
            yield return Again("bitten, one door shut, one broken");
            Same("the bite has not healed",(int)State.Level(CampaignState.BiteId(Body)),2);
            Same("the shut door is as it was",Hinge(Device(first)),one);
            Same("the broken door is as it was",Hinge(Device(second)),two);
            EmptyPockets();
            Use(first);
            yield return Frames(2);
            Check("the shut one opens",Device(first).opened);
            State.Use(second,Near(second));
            yield return Frames(2);
            Check("the broken one stays broken",State.On(second+"/broken") && Device(second).opened);
            Unbitten();
        }

        // --- finds and boxes ---------------------------------------------------------------------------------------------------------

        IEnumerator FindKept(string id)
        {
            Need(id+" lies about today",(int)State.Level(id)==1);
            var at=State.PoseOf(id).position;
            Inside();
            yield return Frames(3);
            string seen=Apparent();
            yield return Again(id+", closed");
            Same(id+": it looks as before",Apparent(),seen);
            Check(id+": it stands where it stood",Vector3.Distance(Device(id).transform.position,at)<.1f && Device(id).gameObject.activeInHierarchy,Spot3(Device(id).transform.position));
            if(id==CampaignState.Pack) Check("the crows are back on it",State.Scenery.Feeding);
            EmptyPockets();
            string before=Loot(at,3);
            Use(id);
            yield return Frames(3);
            Same(id+" has been searched",(int)State.Level(id),2);
            yield return Wait(2);
            string lies=Loot(at,3);
            Same(id+": things around it",Pieces(lies)-Pieces(before),id==CampaignState.Crate ? 3 : 2);
            seen=Apparent();
            yield return Again(id+", searched");
            Same(id+": the same things around it",Loot(at,3),lies);
            Same(id+": it still looks searched",Apparent(),seen);
            if(id==CampaignState.Pack) Check("no crow sits on an empty one",!State.Scenery.Feeding);
            int money=Bank.CurrentMoney,things=State.TestItems.Count;
            EmptyPockets();
            Use(id);
            yield return Frames(2);
            Check(id+" gives nothing twice",Bank.CurrentMoney==money && State.TestItems.Count==things,$"${Bank.CurrentMoney-money}, {State.TestItems.Count-things} more things");
        }

        IEnumerator BoxesKept()
        {
            var box=State.devices.Values.FirstOrDefault(d=>d.action==UseType.Freight && State.Scratches(d)) ?? State.devices.Values.FirstOrDefault(d=>d.action==UseType.Freight && !State.On(d.id));
            var crate=State.devices.Values.Where(d=>d.action==UseType.Chest && !d.opened).OrderBy(d=>d.id,StringComparer.Ordinal).FirstOrDefault(d=>Reach(d,out _)>0);
            Need("there is something to open",box && crate);
            string one=box.id,two=crate.id;
            guarded=true;
            EmptyPockets();
            Hold("Loot_OldTools");
            Use(one);
            yield return Frames(3);
            Use(two);
            yield return Frames(3);
            string Inside(string id) => string.Join(", ",State.TestItems.Where(p=>p.Value && p.Key.StartsWith(id+"/contents",StringComparison.Ordinal)).OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>p.Value.name+" "+Put(p.Value.transform.position)));
            string first=Inside(one),second=Inside(two);
            Check("both had something in them",first.Length>0 && second.Length>0,first+"; "+second);
            yield return Again("both boxes are open");
            Same("what was in the container",Inside(one),first);
            Same("what was in the box",Inside(two),second);
            Check("nothing scratches in it any more",!State.Scratches(Device(one)) && State.On(one));
            Check("the box is still open",Device(two).opened);
            int things=State.TestItems.Count;
            EmptyPockets();
            Hold("Loot_OldTools");
            State.Use(one,Near(one));
            yield return Frames(2);
            Same("the tools are not wasted on it",Count("Loot_OldTools"),1);
            EmptyPockets();
            State.Use(two,Near(two));
            yield return Frames(2);
            Check("nothing comes out twice",State.TestItems.Count<=things,$"{things} things, now {State.TestItems.Count}");
        }

        IEnumerator BunkLeft()
        {
            guarded=true;
            Day.SetPaused(false);
            yield return LiesDown();
            yield return Wait(1);
            Check("the hours run",Day.Haste>8,Day.Haste);
            yield return Again("asleep on the bunk");
            Check("nobody lies there after loading",!State.LevelIds.Any(l=>l.StartsWith("lie/",StringComparison.Ordinal) && State.On(l)));
            yield return LiesDown("he can lie down again");
            State.Use(Bunk,Me.gameObject);
            yield return Frames(3);
            Check("and get up",Up);
            yield return EyesBack();
            Day.SetPaused(true);
        }

        // --- after dark -----------------------------------------------------------------------------------------------------------------

        // Lights are switched off when nobody is near enough to see them, so he goes there and looks.
        int shine;
        IEnumerator Shine(params string[] ids)
        {
            shine=0;
            foreach(string id in ids)
            {
                Near(id);
                yield return Wait(1.5f);
                // Beside the big lamp on the tower stands a small one that burns every night, and the player may have his own.
                bool tower=id.EndsWith("/lamp") && State.Scenery.TowerLamp;
                var at=tower ? State.Scenery.TowerLamp.position+Vector3.up*.42f : Device(id).transform.position;
                if(FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l=>l.enabled && l.intensity>.01f && !l.GetComponentInParent<PlayerController>() &&
                    Vector3.Distance(l.transform.position,at)<(tower ? .6f : 2.4f))) shine++;
            }
        }
        static bool Ringed() => FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None).Any(o=>o.name=="Fire keeps him away" && o.enabled);

        IEnumerator FiresKept()
        {
            string fire=State.Key(Kind.Camp,"fire"),lamp=State.Key(Kind.Lookout,"lamp");
            bool wet=State.World==WorldCondition.Downpour;
            EmptyPockets();
            State.TestLevel(State.Key(Kind.Camp,"burnt"),0);
            if(!wet) Use(fire);
            Use(lamp);
            yield return Wait(14);
            Need("both burn",(wet || State.On(fire)) && State.On(lamp));
            var burning=wet ? new[]{lamp} : new[]{lamp,fire};
            yield return Shine(burning);
            Same("both give light",shine,burning.Length);
            if(!wet) Check("the wolf is kept out of the light",Ringed());
            Inside();
            yield return Again("while lamp and fire burn");
            yield return Wait(14);
            Need("both still burn",(wet || State.On(fire)) && State.On(lamp));
            yield return Shine(burning);
            Same("both still give light",shine,burning.Length);
            if(!wet) Check("the wolf is still kept out of it",Ringed());
            Clocks[lamp]=1;
            if(!wet) Clocks[fire]=1;
            yield return Until("they burn down as ever",5,()=>!State.On(lamp) && !State.On(fire));
            yield return Wait(2);
            yield return Shine(burning);
            Check("no light is left",shine==0 && !Ringed(),$"{shine} still shine, ring {Ringed()}");
            Inside();
        }

        IEnumerator ListenLeft()
        {
            string mast=State.Key(Kind.Radio,"mast");
            EmptyPockets();
            Use(mast);
            yield return Wait(6);
            Need("he listens",State.On(State.ListenId));
            yield return Again("with the headphones on","running lost: "+State.ListenId);
            Check("he does not listen from home",!State.On(State.ListenId));
            Use(mast);
            yield return Frames(2);
            Check("he can listen again",State.On(State.ListenId));
            yield return Until("until he has heard it",25,()=>!State.On(State.ListenId));
            Inside();
        }

        // --- day 3 ------------------------------------------------------------------------------------------------------------------------

        IEnumerator VisitKept()
        {
            string pay=State.Home.Socket("pay");
            yield return Collector();
            int due=State.DueNow;
            Need("something is due",due>100,due);
            EmptyPockets();
            Money(due-100);
            Use(pay);
            yield return Frames(2);
            Same("most of it is paid",State.DueNow,100);
            yield return Wait(10);
            yield return Again("half of the money is paid");
            Same("he still waits",State.Collector,Call.Waiting);
            Same("for the rest of it",State.DueNow,100);
            Money(135);
            Use(pay);
            yield return Frames(2);
            Check("the rest is paid",State.DueNow==0 && Bank.CurrentMoney==35,$"${State.DueNow} due, ${Bank.CurrentMoney} left");
            yield return HeLeaves();
            Same("no strike",State.Strikes,0);
        }

        IEnumerator DenKept()
        {
            yield return LayRelics();
            yield return Again("two relics in his den");
            Same("they still lie there",Relics,2);
            guarded=true;
        }

        static readonly FieldInfo senses=typeof(WerewolfAI).GetField("senses",BindingFlags.NonPublic|BindingFlags.Instance);
        float Roam => Wolf && senses?.GetValue(Wolf) is CampaignRules.Senses s ? s.roam : -1;

        IEnumerator FedKept()
        {
            Check("he has eaten",State.FedTonight && Relics==0,$"fed {State.FedTonight}, {Relics} relics left");
            float roam=Roam;
            Check("and stays near his den",roam is >0 and <100,$"{roam} m");
            yield return Again("he has eaten");
            Check("he has still eaten",State.FedTonight && Relics==0,$"fed {State.FedTonight}, {Relics} relics left");
            Same("and still stays there",Roam,roam);
            Same("as many wolves as before",Hunt.Out.Count(),CampaignRules.Wolves(Day.CurrentDay,State.Signed));
        }

        // The dusk draws them, and nobody writes them down. Whoever loads must not get a quieter night for it.
        IEnumerator TroubleKept()
        {
            string Ahead() => string.Join(", ",new[]{("knock",Secret("knock")),("voice",talking)}.Where(x=>(float)x.Item2.GetValue(State)<999).Select(x=>x.Item1));
            Same("a knock and a voice lie ahead",Ahead(),"knock, voice");
            yield return Again("trouble lies ahead");
            Same("it still does",Ahead(),"knock, voice");
        }

        // --- a campaign of an older build ------------------------------------------------------------------------------------------

        // -dhold FILE: the file that another build has written goes on here. What it says must stand in the game as well. The line
        // "he goes on" is for comparing two builds with each other: day, money, goods and what he is told next.
        IEnumerable<Step> Onward()
        {
            string file=Argument("-dhold");
            yield return Must("menu",60,MenuIsThere());
            yield return Must("the old file goes on",600,GoesOn(file));
            yield return Do("and once more",600,GoesOn(null));
            yield return Do("leave",120,LeaveIfInside());
        }

        IEnumerator GoesOn(string file)
        {
            if(file!=null)
            {
                Need("there is a file",File.Exists(file),file);
                Slot(report.seed);
                Wipe(report.seed);
                File.Copy(file,WorldCampaign.PathFor(report.seed),true);
            }
            else yield return Leave();
            var before=Read(report.seed);
            Same("the file is of this code",before.recipe.seed,report.seed);
            yield return Enter(report.seed,false,welcome:true);
            var after=Snapshot();
            var changed=Differences(before,after);
            Check("it goes on as it was left",changed.Count==0,string.Join("; ",changed));
            Same("the piece on the bench",after.bench,before.bench);
            Same("the same bench in the game",State.Word(CampaignState.OnBench),before.bench);
            Same("pieces on the cart",State.CargoCount,before.load.Count);
            Same("day",(Day.CurrentDay,Day.IsNight),(before.day,before.night));
            Same("cash",Bank.CurrentMoney,before.balance);
            Check("he stands",Standing(out string why),why);
            aimShown?.SetValue(State,-9f);
            yield return Until("he is told what to do",12,()=>State.Aim.id!="");
            Note($"he goes on: day {Day.CurrentDay}{(Day.IsNight ? " night" : "")}, ${Bank.CurrentMoney}, ${State.DueNow} due, bench {after.bench}, cart {string.Join(" ",after.load.Select(i=>i.prefab+"|"+i.mended))}, goal {State.Aim.id} '{State.Aim.text}'");
        }

        // --- a world of an older build --------------------------------------------------------------------------------------------

        // Since it was saved the small places of its forest have been put elsewhere. One is made here: what this build writes, without the
        // word that says how its places were drawn up. "-dhold a.json,b.json" names real ones.

    }
}
