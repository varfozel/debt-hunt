using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The workbench: three blows that want the right moment, a better price for good ones, a noise for bad ones, and once is enough.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Benches()
        {
            Quick();
            OpenTrack();
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the clock waits",5,Still());
            yield return Do("what can be fixed up, and what not",400,WhatMends());
            yield return Do("none, one, two, three good ones",400,GoodAndBad());
            yield return Do("nobody strikes",120,NobodyStrikes());
            yield return Do("he goes away, looks at a page, takes something else",300,HalfDone());
            yield return Do("sold, and on the cart",200,MendedSold());
            yield return Do("left and entered again",900,MendedKept());
            yield return Must("the hunt is ready",10,HuntIsReady());
            yield return Do("the next visit is paid",30,PayAhead());
            yield return Must("night 1",60,Evening());
            yield return Do("who hears it",400,MendedHeard());
        }

        const string Coil="Loot_CopperCoil";
        WorldDevice Anvil => Device(State.Home.Socket("sale"));

        IEnumerator AtAnvil()
        {
            Need("the bench can be used",Reach(Anvil,out var spot,3)>0,Why(Anvil));
            Warp(spot.foot);
            Look(spot.aim);
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            yield return Frames(4);
            // The prompt is asked again only eight times in a real second.
            yield return Rest(.15f);
            Look(spot.aim);
            yield return Frames(2);
        }

        IEnumerator PressR()
        {
            CampaignKeys.Strike(KeyCode.R);
            yield return Frames(3);
        }

        // One blow, on the mark or beside it, in turn with R and with E.
        IEnumerator BlowOnce(bool good)
        {
            int blow=CampaignToil.Blow;
            for(float t=0;t<8 && CampaignToil.On && CampaignToil.Blow==blow;t+=Time.deltaTime)
            {
                float n=CampaignToil.Needle,wide=CampaignToil.To-CampaignToil.From;
                bool there=good ? n>CampaignToil.From+wide*.3f && n<CampaignToil.To-wide*.3f : n>.03f && n<CampaignToil.From-.08f;
                if(Time.time>CampaignToil.Struck+.42f && there) CampaignKeys.Strike((blow&1)==0 ? KeyCode.R : KeyCode.E);
                yield return null;
            }
            yield return Frames(2);
            Check(good ? "a good blow counts" : "a bad one does not",CampaignToil.Hit==good && CampaignToil.Blow==blow+1,$"hit {CampaignToil.Hit}, blow {CampaignToil.Blow}",false);
        }

        IEnumerator Hammered(int good,LootItem item)
        {
            Need("he has it in his hand",Bag.SelectedItem==item);
            yield return AtAnvil();
            yield return PressR();
            if(!Check("R begins",CampaignToil.On && CampaignToil.Bench,Ask(Anvil))) yield break;
            English("at the bench",CampaignToil.Words);
            float since=Time.time;
            // The good ones are not always the first.
            for(int i=0;i<CampaignRules.Blows;i++) yield return BlowOnce(good==1 ? i==1 : i<good);
            Same("so many were good",CampaignToil.Good,good);
            for(float t=0;t<3 && CampaignToil.On;t+=Time.deltaTime) yield return null;
            Check("it ends by itself",!CampaignToil.On);
            yield return Frames(3);
            lastWork=Time.time-since;
        }
        float lastWork;

        IEnumerator WhatMends()
        {
            var wrong=new List<string>();
            int can=0;
            foreach(string prefab in State.TestPrefabs.Keys.OrderBy(k=>k,StringComparer.Ordinal))
            {
                EmptyPockets();
                var item=Hold(prefab);
                yield return AtAnvil();
                bool want=CampaignRules.Mendable(prefab) && item.CanBeSold;
                bool says=Ask(Anvil).Contains("[R]");
                yield return PressR();
                bool on=CampaignToil.On && CampaignToil.Bench;
                if(on!=want || says!=want) wrong.Add($"{prefab}: {(want ? "can be fixed up" : "cannot")}, the prompt {(says ? "offers it" : "does not")}, R {(on ? "begins" : "does nothing")}");
                if(want) can++;
                Warp(Feet-Me.transform.forward*2.2f);
                yield return Frames(3);
                if(CampaignToil.On) { Check("whoever steps back has stopped",false,prefab,false); yield return Wait(8); }
            }
            Check("exactly the things of the rules",wrong.Count==0,string.Join("; ",wrong));
            Measure("things that can be fixed up",can);
            EmptyPockets();
            yield return AtAnvil();
            yield return PressR();
            Check("an empty hand fixes nothing",!CampaignToil.On);
        }

        IEnumerator GoodAndBad()
        {
            for(int good=0;good<=CampaignRules.Blows;good++)
            {
                EmptyPockets();
                var item=Hold(Coil);
                int plain=item.Value,before=State.Worth(item),since=said.Count,noise=Noise("Repair");
                yield return Hammered(good,item);
                if(!item) { Check("the thing is still there",false); continue; }
                int factor=before/Mathf.Max(1,plain),want=CampaignRules.Mended(plain,good)*factor;
                Same($"{good} good blows are written on it",item.mended,good>0 ? good : -1);
                Same($"{good} good blows, the price",State.Worth(item),want);
                Check("he is told",said.Count>since);
                Same("every blow is heard",Noise("Repair"),noise+CampaignRules.Blows);
                Measure($"{good} good blows take",lastWork,"s");
                yield return AtAnvil();
                Check("the bench names the new price",Ask(Anvil).Contains(want.ToString()),Ask(Anvil));
                Check("once is enough",!Ask(Anvil).Contains("[R]"),Ask(Anvil));
                yield return PressR();
                Check("R does nothing more",!CampaignToil.On);
            }
        }

        // He only watches the needle go round.
        IEnumerator NobodyStrikes()
        {
            EmptyPockets();
            var item=Hold(Coil);
            yield return AtAnvil();
            yield return PressR();
            Need("R begins",CampaignToil.On && CampaignToil.Bench);
            float t=0;
            for(;t<30 && CampaignToil.On;t+=Time.deltaTime) yield return null;
            Check("it does not wait for ever",!CampaignToil.On,$"{t:0} s");
            yield return Frames(3);
            Same("and it is no better",item.mended,-1);
            Same("nor worse",State.Worth(item)%item.Value,0);
        }

        IEnumerator HalfDone()
        {
            EmptyPockets();
            var item=Hold(Coil);
            // He walks away after two good ones.
            yield return AtAnvil();
            yield return PressR();
            yield return BlowOnce(true);
            yield return BlowOnce(true);
            var back=Feet;
            Warp(Feet-Me.transform.forward*2.4f);
            yield return Frames(3);
            Check("whoever steps away has stopped",!CampaignToil.On);
            Same("what he has struck counts",item.mended,2);
            // After a miss, too: walking away does not make it undone.
            EmptyPockets();
            item=Hold(Coil);
            yield return AtAnvil();
            yield return PressR();
            yield return BlowOnce(false);
            Warp(Feet-Me.transform.forward*2.4f);
            yield return Frames(3);
            Same("one miss and away: it is spoiled",item.mended,-1);
            // Before the first blow nothing has happened.
            EmptyPockets();
            item=Hold(Coil);
            yield return AtAnvil();
            yield return PressR();
            Check("R begins",CampaignToil.On && CampaignToil.Blow==0 && CampaignToil.Good==0,$"on {CampaignToil.On}, blow {CampaignToil.Blow}, good {CampaignToil.Good}");
            Warp(Feet-Me.transform.forward*2.4f);
            yield return Frames(3);
            Same("away before the first blow: nothing is written on it",item.mended,0);
            yield return AtAnvil();
            yield return PressR();
            Check("he can begin anew",CampaignToil.On && CampaignToil.Blow==0 && CampaignToil.Good==0,$"on {CampaignToil.On}, blow {CampaignToil.Blow}, good {CampaignToil.Good}");
            // A page over the screen.
            paused=true;
            CampaignMenu.Show(CampaignMenu.Page.Journal);
            yield return Frames(3);
            Check("a page ends it",!CampaignToil.On);
            CampaignMenu.Close();
            yield return Frames(3);
            paused=false;
            Same("nothing is written on it",item.mended,0);
            // Another thing in the hand when the last blow falls.
            EmptyPockets();
            item=Hold(Coil);
            var other=Hold("Loot_OldTools");
            Pick(Coil);
            yield return AtAnvil();
            yield return PressR();
            yield return BlowOnce(true);
            Pick("Loot_OldTools");
            yield return Frames(3);
            for(float t=0;t<30 && CampaignToil.On;t+=Time.deltaTime) yield return null;
            Check("the other thing is not fixed up by it",other && other.mended==0,other ? other.mended : 0);
            Check("and this one is what the blows made of it",item.mended!=0,item.mended);
            // He lets go of it.
            EmptyPockets();
            item=Hold(Coil);
            yield return AtAnvil();
            yield return PressR();
            yield return BlowOnce(true);
            Bag.DropSelectedItem(true);
            yield return Frames(3);
            for(float t=0;t<30 && CampaignToil.On;t+=Time.deltaTime) yield return null;
            Check("what lies on the ground is not fixed up",item && !item.IsInInventory && item.mended==0,item ? item.mended : 0);
            CampaignKeys.On=false;
        }

        IEnumerator MendedSold()
        {
            EmptyPockets();
            var item=Hold(Coil);
            yield return Hammered(3,item);
            int worth=State.Worth(item),money=Bank.CurrentMoney;
            yield return AtAnvil();
            Use(Anvil.id);
            yield return Frames(3);
            Same("he gets the better price",Bank.CurrentMoney,money+worth);
            // On the cart it keeps what was done to it.
            item=Hold(Coil);
            yield return Hammered(2,item);
            worth=State.Worth(item);
            string cart=State.Key(Kind.Settlement,"cart");
            Warp(BesideCart());
            yield return Frames(2);
            int load=State.TestCargo.Count;
            Use(cart);
            yield return Frames(3);
            Same("it lies on the cart",State.TestCargo.Count,load+1);
            Check("the cart knows it",State.TestCargo.Count>0 && State.TestCargo[^1]==Coil+"|2",State.TestCargo.Count>0 ? State.TestCargo[^1] : "empty");
        }

        // In the pocket, on the ground, on the cart, and one that was spoiled.
        IEnumerator MendedKept()
        {
            EmptyPockets();
            Warp(Doorstep());
            var ground=State.TestGive(Coil,Doorstep()+Vector3.right*.7f);
            ground.mended=3;
            var held=Hold(Coil);
            yield return Hammered(1,held);
            var spoiled=Hold("Loot_OldTools");
            yield return Hammered(0,spoiled);
            int one=State.Worth(held),two=State.Worth(spoiled),three=State.Worth(ground);
            string id=State.TestItems.First(p=>p.Value==ground).Key;
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            Day.SetPaused(true);
            var changed=Differences(before,Snapshot());
            Check("everything is as it was",changed.Count==0,string.Join("; ",changed));
            Need("both are in his pockets",Pick(Coil) && Count("Loot_OldTools")==1);
            Same("one good blow, the same price",State.Worth(Bag.SelectedItem),one);
            Pick("Loot_OldTools");
            Same("a spoiled one is a spoiled one",Bag.SelectedItem.mended,-1);
            Same("at its old price",State.Worth(Bag.SelectedItem),two);
            Check("the one on the ground, too",State.TestItems.TryGetValue(id,out var lies) && lies && State.Worth(lies)==three,State.TestItems.TryGetValue(id,out var l) && l ? State.Worth(l) : 0);
            Check("and the one on the cart",State.TestCargo.Contains(Coil+"|2"),string.Join(" ",State.TestCargo));
            yield return AtAnvil();
            yield return PressR();
            Check("a spoiled one stays spoiled",!CampaignToil.On);
        }

        // A bad blow rings through the forest, a good one hardly through the wall.
        IEnumerator MendedHeard()
        {
            var wolf=Wolf;
            var home=State.Home.transform.position;
            foreach(bool good in new[]{true,false})
            {
                Away(wolf);
                EmptyPockets();
                yield return Peace(wolf);
                var item=Hold(Coil);
                yield return AtAnvil();
                bool set=false;
                for(int a=0;a<24 && !set;a++) set=Bring(wolf,home+Quaternion.Euler(0,a*15,0)*Vector3.forward*34) && Flat(wolf.transform.position,home) is >28 and <40;
                if(!Check("he passes outside",set,How(wolf))) continue;
                yield return Wait(1.5f);
                var ways=new HashSet<WerewolfState>();
                yield return PressR();
                if(!Check("R begins at night, too",CampaignToil.On)) continue;
                float near=Flat(wolf.transform.position,Feet);
                for(int i=0;i<CampaignRules.Blows && CampaignToil.On;i++) { yield return BlowOnce(good); ways.Add(wolf.CurrentState); }
                for(float t=0;t<4;t+=Time.deltaTime) { yield return null; ways.Add(wolf.CurrentState); }
                string how=$"{near:0} m away, then {string.Join(", ",ways)}";
                if(good) Note("three good blows: "+how);
                else Check("he comes to look after a miss",ways.Any(w=>w is WerewolfState.Investigate or WerewolfState.Alert or WerewolfState.Chase or WerewolfState.Breaking or WerewolfState.Lured or WerewolfState.Stalking),how);
                Away(wolf);
            }
            CampaignKeys.On=false;
        }
    }
}
