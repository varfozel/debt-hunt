using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Relics: they come with the dark, call the wolf once somebody carries them, are money until dawn and dust after it.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Glows()
        {
            Quick();
            OpenTrack();
            yield return Must("start",900,Enter(report.seed));
            yield return Must("the hunt is ready",10,HuntIsReady());
            yield return Do("by day there is none",30,NoneByDay());
            for(int day=1;day<=CampaignRules.Nights;day++)
            {
                int now=day;
                yield return Must($"night {now}: dusk",60,Dusk_(now));
                yield return Do($"night {now}: where they lie",60,WhereTheyLie(now));
                switch(now)
                {
                    case 1: yield return Do("night 1: nobody has touched it",300,Untouched()); break;
                    case 2:
                        yield return Do("night 2: whoever carries one is called on",400,Calls(now));
                        yield return Do("night 2: money at the bench",120,SoldByNight());
                        break;
                    case 3:                                              // the first night with two of them
                        yield return Do("night 3: left and entered again",900,GlowsAgain());
                        yield return Do("night 3: the cart will not have it",120,NotOnTheCart());
                        break;
                    case 4: yield return Do("night 4: in the pack of a dead man",200,InThePack()); break;
                }
                yield return Must($"dawn {now+1}: dust",300,Dust_(now));
            }
        }

        static bool Glowing(string id) => id.StartsWith(CampaignState.RelicKey,StringComparison.Ordinal);
        KeyValuePair<string,LootItem>[] Tonight() => State.TestItems.Where(p=>p.Value && Glowing(p.Key)).OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray();
        static Light[] Embers() => FindObjectsByType<Light>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).Where(l=>l.name=="Relic light" && l.enabled && l.intensity>.05f).ToArray();

        IEnumerator NoneByDay()
        {
            Same("no relic of the night by day",Tonight().Length,0);
            // One that somebody found by day is a thing like any other.
            EmptyPockets();
            State.TestGive(CampaignState.Relics,Doorstep()+Vector3.right*.6f);
            Hold(CampaignState.Relics);
            yield return Frames(30);
            Same("and nothing glows",Embers().Length,0);
            Check("a relic of the day is none of the night",!State.OfTheNight(Bag.SelectedItem));
            dayRelic=true;
        }
        bool dayRelic;

        IEnumerator Dusk_(int day)
        {
            guarded=true;
            Inside();
            Same("the day before it",Day.CurrentDay,day);
            // Nothing owed at the next visit, otherwise the second one ends the week. The last part stays open: whoever has paid everything has won.
            if(State.DueNow>0 && State.VisitDay<CampaignRules.LastMorning) yield return PayAhead();
            EmptyPockets();
            Day.SetPaused(false);
            int since=said.Count;
            Day.ForceStartNight();
            yield return Frames(3);
            Need($"night {day}",Day.IsNight && Day.CurrentDay==day);
            Day.SetPaused(true);
            yield return Until("the howl is over",12,()=>Hunt.Out.All(w=>w.CurrentState!=WerewolfState.Howling));
            yield return Wait(2);
        }

        IEnumerator WhereTheyLie(int day)
        {
            var all=Tonight();
            var home=State.Home.transform.position;
            Same("so many of them tonight",all.Length,CampaignRules.Relics(day,1));
            var (from,to)=CampaignRules.RelicRing(day);
            var line=new List<Vector3>();
            float longest=0;
            for(int i=0;i<all.Length;i++)
            {
                string id=all[i].Key;
                var at=all[i].Value.transform.position;
                float far=Flat(at,home);
                Same(id+" belongs to this night",id.StartsWith(CampaignState.RelicKey+day+"/",StringComparison.Ordinal),true);
                Check(id+" lies in the ring of this night",far>=from-1 && far<=to+1,FormattableString.Invariant($"{far:0} m, from {from:0} to {to:0}"),false);
                for(int k=0;k<i;k++)
                    if(Flat(at,all[k].Value.transform.position)<44.5f) Check(id+" keeps away from the others",false,$"{Flat(at,all[k].Value.transform.position):0} m",false);
                if(State.SiteOf(Kind.Danger) is WorldPoi den && den && Flat(at,den.transform.position)<74.5f) Check(id+" keeps away from the den",false,$"{Flat(at,den.transform.position):0} m",false);
                float low=all[i].Value.GetComponentsInChildren<Collider>().Where(c=>c.enabled).Select(c=>c.bounds.min.y).DefaultIfEmpty(at.y).Min();
                if(!State.Ground(at,out var floor) || Mathf.Abs(low-floor.y)>.25f) Check(id+" lies on the ground",false,FormattableString.Invariant($"{low-floor.y:0.00} m above it at {Spot3(at)}"),false);
                bool way=Route(Doorstep(),floor,line);
                float rest=line.Count>0 ? Flat(line[^1],at) : 999,length=0;
                for(int k=1;k<line.Count;k++) length+=Vector3.Distance(line[k-1],line[k]);
                longest=Mathf.Max(longest,length);
                if(!way || rest>1.8f) Check(id+": there is a way to it",false,$"it ends {rest:0.0} m before {Spot3(at)}",false);
                if(Reach(all[i].Value,out _,3)<3) Check(id+" can be picked up",false,Why(all[i].Value),false);
                Check(id+" is one of the night",State.OfTheNight(all[i].Value),null,false);
            }
            Measure($"night {day}: the nearest",all.Length==0 ? -1 : all.Min(p=>Flat(p.Value.transform.position,home)),"m");
            Measure($"night {day}: the farthest way",longest,"m");
            Note($"night {day}: "+string.Join(", ",all.Select(p=>FormattableString.Invariant($"{p.Key} {Flat(p.Value.transform.position,home):0} m, ${State.Worth(p.Value)}"))));
            if(day<CampaignRules.Nights && all.Length>0)
                Check("one of them is not far",all.Min(p=>Flat(p.Value.transform.position,home))<=Mathf.Lerp(from,to,.35f)+1,$"{all.Min(p=>Flat(p.Value.transform.position,home)):0} m");
            // One light for each.
            yield return Wait(1.5f);
            var lights=Embers();
            foreach(var p in all) if(!lights.Any(l=>Flat(l.transform.position,p.Value.transform.position)<1)) Check(p.Key+" glows",false,$"{lights.Length} lights in all",false);
            // At night every relic glows, also one that has been lying in the forest since the morning.
            var others=LootItem.All.Where(i=>i && CampaignState.Is(i,CampaignState.Relics) && !State.OfTheNight(i)).ToArray();
            var stray=lights.Where(l=>!all.Any(p=>Flat(l.transform.position,p.Value.transform.position)<1) && !others.Any(o=>Flat(l.transform.position,o.transform.position)<1.5f)).ToArray();
            Check("nothing glows without a relic",stray.Length==0,string.Join(" ",stray.Select(l=>Spot3(l.transform.position))));
            Note($"night {day}: {lights.Length} lights, {others.Length} relics that are none of the night: {string.Join(" ",others.Select(o=>Spot3(o.transform.position)))}");
        }

        // He passes one that nobody has had in his hands, and goes on.
        IEnumerator Untouched()
        {
            var wolf=Wolf;
            var relic=Tonight().OrderByDescending(p=>Flat(p.Value.transform.position,Feet)).First();
            EmptyPockets();
            foreach(var w in Hunt.Out.ToArray()) Away(w);
            yield return Peace(wolf);
            var at=relic.Value.transform.position;
            int close=0;
            var ways=new HashSet<WerewolfState>();
            for(int turn=0;turn<3;turn++)
            {
                Bring(wolf,at+Quaternion.Euler(0,turn*120,0)*Vector3.forward*9);
                for(float t=0;t<14;t+=Time.deltaTime)
                {
                    yield return null;
                    ways.Add(wolf.CurrentState);
                    if(Flat(wolf.transform.position,at)<4) close++;
                }
            }
            Check("a relic nobody has carried is no bait",!ways.Contains(WerewolfState.Lured) && relic.Value && !relic.Value.IsInInventory,$"{string.Join(", ",ways)}, {close} frames beside it");
            // Thrown by hand it is one.
            Away(wolf);
            yield return Peace(wolf);
            Need("he can pick it up",Press(relic.Value),Why(relic.Value));
            yield return Frames(3);
            Check("he has it",relic.Value && relic.Value.IsInInventory && State.OfTheNight(relic.Value));
            Need("it is in his hand",Pick(CampaignState.Relics));
            Look(Feet+Me.transform.forward*6+Vector3.up*.6f);
            Bring(wolf,Feet+Vector3.ProjectOnPlane(Hunt.Lair-Feet,Vector3.up).normalized*70);
            yield return Frames(2);
            Click();
            yield return Frames(3);
            Check("it lies there",relic.Value && !relic.Value.IsInInventory);
            Inside();
            yield return Until("now he comes for it",60,()=>!relic.Value || wolf.CurrentState==WerewolfState.Lured && Flat(wolf.transform.position,relic.Value.transform.position)<4,()=>How(wolf));
            yield return Until("and takes it with him",CampaignHunt.Feast+20,()=>!relic.Value,()=>How(wolf));
            Check("it does not come back tonight",!Tonight().Any(p=>p.Key==relic.Key));
            Away(wolf);
        }

        // The wolf turns to whoever carries one, from as far as the rules say, and not from farther.
        IEnumerator Calls(int day)
        {
            var wolf=Wolf;
            float reach=(day<=1 ? 90 : 150)+55;
            foreach(var (far,comes) in new[]{(reach-45,true),(reach+70,false)})
            {
                foreach(var w in Hunt.Out.ToArray()) Away(w);
                EmptyPockets();
                yield return Peace(wolf);
                var relic=Tonight().OrderByDescending(p=>Flat(p.Value.transform.position,State.Home.transform.position)).FirstOrDefault().Value;
                if(!Check("there is one to carry",relic)) yield break;
                Need("he can pick it up",Press(relic),Why(relic));
                yield return Frames(2);
                var here=Feet;
                bool set=false;
                for(int a=0;a<24 && !set;a++) set=Bring(wolf,here+Quaternion.Euler(0,a*15,0)*Vector3.forward*far) && Mathf.Abs(Flat(wolf.transform.position,here)-far)<14;
                if(!Check($"he stands {far:0} m away",set,How(wolf))) continue;
                bool called=false;
                float after=-1,nearest=far;
                for(float t=0;t<40;t+=Time.deltaTime)
                {
                    yield return null;
                    nearest=Mathf.Min(nearest,Flat(wolf.transform.position,Feet));
                    if(wolf.CurrentState is WerewolfState.Lured or WerewolfState.Chase or WerewolfState.Alert or WerewolfState.Stalking or WerewolfState.Investigate && !called) { called=true; after=t; }
                    if(called && comes && nearest<40) break;
                }
                if(comes)
                {
                    Check("he is called",called && nearest<far-25,FormattableString.Invariant($"after {after:0} s, nearest {nearest:0} m, {How(wolf)}"));
                    Measure($"night {day}: from {far:0} m he turns after",after,"s");
                }
                else Note(FormattableString.Invariant($"from {far:0} m: {(called ? $"he turned after {after:0} s" : "he did not care")}, nearest {nearest:0} m"));
                Away(wolf);
                if(relic && Pick(CampaignState.Relics)) Bag.DropSelectedItem(true);
                yield return Frames(3);
            }
            EmptyPockets();
            Unbitten();
        }

        IEnumerator SoldByNight()
        {
            Away(Wolf);
            EmptyPockets();
            var relic=Tonight().FirstOrDefault();
            if(!Check("there is one left",relic.Value)) yield break;
            string id=relic.Key;
            Need("he can pick it up",Press(relic.Value),Why(relic.Value));
            yield return Frames(3);
            State.TestLevel(CampaignState.Wrecked,0);                    // the wolf was here while nobody was at home
            int money=Bank.CurrentMoney,worth=State.Worth(relic.Value);
            string words=Ask(State.Home.Socket("sale"));
            Check("the bench names the price",words.Contains(worth.ToString()),words);
            var bench=Device(State.Home.Socket("sale"));
            Need("the bench can be used",Reach(bench,out var spot,3)>0,Why(bench));
            Warp(spot.foot);
            Look(spot.aim);
            yield return Frames(2);
            Use(bench.id);
            yield return Frames(3);
            Same("sold by night",Bank.CurrentMoney,money+worth);
            Check("and gone",!relic.Value && Count(CampaignState.Relics)==0 && !Tonight().Any(p=>p.Key==id));
        }

        // Night, one in the pocket, one sold, the others in the forest: the same after loading.
        IEnumerator GlowsAgain()
        {
            var all=Tonight();
            if(!Check("some are left",all.Length>1,all.Length)) yield break;
            Need("one in the pocket",Press(all[0].Value),Why(all[0].Value));
            yield return Frames(3);
            Inside();
            string Told_() => string.Join("; ",Tonight().Select(p=>p.Key+(p.Value.IsInInventory ? " in the pocket" : " "+Spot3(p.Value.transform.position))));
            string words=Told_();
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            Need("it is still night",Day.IsNight);
            Day.SetPaused(true);
            guarded=true;
            var changed=Differences(before,Snapshot());
            Check("everything is as it was",changed.Count==0,string.Join("; ",changed));
            Same("the same relics at the same places",Told_(),words);
            yield return Wait(2);
            foreach(var p in Tonight().Where(p=>!p.Value.IsInInventory))
                Check(p.Key+" glows again",Embers().Any(l=>Flat(l.transform.position,p.Value.transform.position)<1),null,false);
            Check("the one in the pocket is still one of the night",Tonight().Any(p=>p.Value.IsInInventory && State.OfTheNight(p.Value)));
        }

        IEnumerator NotOnTheCart()
        {
            EmptyPockets();
            var relic=Tonight().FirstOrDefault().Value;
            if(!Check("there is one",relic)) yield break;
            Need("he can pick it up",Press(relic),Why(relic));
            yield return Frames(2);
            Pick(CampaignState.Relics);
            int load=State.TestCargo.Count;
            var side=BesideCart();
            Warp(side);
            yield return Frames(2);
            int since=said.Count;
            Use(State.Key(Kind.Settlement,"cart"));
            yield return Frames(3);
            Check("the cart does not take it",relic && relic.IsInInventory && State.TestCargo.Count==load,$"{State.TestCargo.Count} things on the cart");
            Check("and he is told why",said.Count>since);
        }

        // Whoever dies with one in his pocket finds no relic in his pack at dawn, and nothing broken either.
        IEnumerator InThePack()
        {
            EmptyPockets();
            var relic=Tonight().FirstOrDefault().Value;
            if(!Check("there is one",relic)) yield break;
            Need("he can pick it up",Press(relic),Why(relic));
            Hold("Loot_ScrapMetal");
            yield return Frames(2);
            guarded=false;
            yield return Dies();
            guarded=true;
            deadPack=Body.LastDeathBackpack;
            Check("his things lie in a pack",deadPack,deadPack ? $"{deadPack.StoredItemCount} things" : null);
        }
        DeathBackpack deadPack;

        IEnumerator Dust_(int day)
        {
            // One in the pocket, the others where they lie, and one of the day beside each of them.
            bool dead=Body.IsDead;
            int since=said.Count;
            if(!dead)
            {
                guarded=true;
                foreach(var w in Hunt.Out.ToArray()) Away(w);
                EmptyPockets();
                if(Tonight().FirstOrDefault().Value is LootItem one && one && !one.IsInInventory) { Press(one); yield return Frames(2); }
                Hold(CampaignState.Relics);
                Check("two of them in his pockets",Count(CampaignState.Relics)>=1 && dayRelic,Count(CampaignState.Relics));
            }
            Inside(!dead);
            int held=dead ? 0 : Count(CampaignState.Relics),dust=Tonight().Count(p=>p.Value.IsInInventory);
            Day.SetPaused(false);
            // Alone nobody lies dead until dawn, it comes for him.
            if(dead) yield return Until("dawn comes for the dead",15,()=>Day.CurrentDay==day+1 && !Day.IsNight,()=>$"day {Day.CurrentDay}, night {Day.IsNight}");
            else Day.ForceStartNextDay();
            yield return Frames(4);
            Same("a new day",Day.CurrentDay,day+1);
            yield return Until("everybody is up again",12,()=>!Body.IsDead);
            if(Day.CurrentDay<CampaignRules.LastMorning) Day.SetPaused(true);
            Same("no relic of the night is left",Tonight().Length,0);
            if(!dead)
            {
                Same("what was found by day stays in the pocket",Count(CampaignState.Relics),held-dust);
                if(dust>0) Check("he is told that it is dust",said.Count>since);
                Check("no pocket holds something that is gone",Enumerable.Range(0,PlayerInventory.SlotCount).All(i=>!Bag.GetSlot(i) || State.TestItems.Any(p=>p.Value==Bag.GetSlot(i))));
            }
            else if(deadPack)
            {
                yield return Frames(4);
                Check("his pack holds what is left",deadPack.StoredItemCount==1,$"{deadPack.StoredItemCount} things");
                Check("it can be emptied",Press(deadPack),Why(deadPack));
                yield return Frames(3);
                Check("the scrap is his again, the relic is dust",Count("Loot_ScrapMetal")==1 && Count(CampaignState.Relics)==0,$"{Count("Loot_ScrapMetal")} scrap, {Count(CampaignState.Relics)} relics");
            }
            yield return Wait(2);
            Same("nothing glows by day",Embers().Length,0);
            EmptyPockets();
            Check("nobody hunts by day",!Hunt.Out.Any() || Hunt.Out.All(w=>w.CurrentState is WerewolfState.GoingHome or WerewolfState.Asleep));
        }
    }
}
