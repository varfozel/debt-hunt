using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // What is new for two: the collector talks to both, the small places are the same for both and are searched once, a guest fixes up what he
    // sells, and the relics glow, call the wolf and turn to dust for him, too.
    internal sealed partial class CampaignAutotest
    {
        // --- the first morning --------------------------------------------------------------------------------------------------

        static readonly MethodInfo remeet=typeof(CampaignState).GetMethod("RestoreMeeting",BindingFlags.NonPublic|BindingFlags.Instance);

        void ByHim(float side)
        {
            var at=State.Scenery.MeetingStand;
            var way=Vector3.ProjectOnPlane(Doorstep()-at,Vector3.up).normalized;
            var p=at+way*3.2f+Vector3.Cross(Vector3.up,way)*side;
            Warp(State.Ground(p,out var floor) ? floor : Doorstep());
            Look(at+Vector3.up*1.6f);
        }

        IEnumerator HostMeets()
        {
            friendGuarded=guarded=true;
            State.TestStill=false;
            EmptyPockets();
            Strip(Friend);
            // As on the first morning, only that the friend is there already.
            State.TestLevel("first/met",0);
            State.TestLevel(CampaignState.FirstSale,0);
            Need("he can be called back",remeet!=null);
            remeet.Invoke(State,null);
            ByHim(1.3f);
            yield return Soon("he talks",10,()=>State.Meeting && CampaignTalk.On);
            Check("the clock waits",Day.IsPaused);
            Flag("talks");
            string theirs="";
            yield return Meet("hears",60,t=>theirs=t);
            Same("both hear the same words",theirs,string.Join(" | ",State.Speech()));
            Check("he talks of the debt of two",State.Speech().Any(l=>l.Contains(Bank.TargetDebt.ToString())),State.Speech()[0]);
            yield return Soon("nobody is told what to do meanwhile",5,()=>State.Aim.id=="",()=>State.Aim.id);
            int line=CampaignTalk.Index;
            Flag("hurry");
            yield return Soon("the friend can hurry him along",10,()=>CampaignTalk.Index>line || !CampaignTalk.On,()=>CampaignTalk.Index);
            yield return Soon("he comes to an end",70,()=>!State.Meeting);
            yield return Rest(3.2f);
            Check("now there is something to do",State.Aim.id.Length>0,State.Aim.id);
            Check("the clock still waits",Day.IsPaused);
            Flag("ended",State.Aim.id);
            int worth=0;
            yield return Meet("first-sale",120,t=>worth=int.Parse(t));
            yield return Soon("the host knows of the sale",5,()=>State.On(CampaignState.FirstSale),()=>worth);
            State.TestSkipMeeting();
            State.TestStill=true;
            Day.SetPaused(true);
            Money(0);
            // The tools at the door are wanted once more later.
            State.TestGive("Loot_OldTools",Doorstep()+State.Home.transform.right*.8f);
            Flag("day-begins");
            friendGuarded=guarded=false;
        }

        IEnumerator GuestMeets()
        {
            yield return Meet("talks",60);
            ByHim(-1.3f);
            yield return Soon("he talks to the guest, too",10,()=>State.Meeting && CampaignTalk.On);
            Same("who talks",CampaignTalk.Who.Length>0,true);
            English("the collector",CampaignTalk.Line);
            Flag("hears",string.Join(" | ",State.Speech()));
            // A goal stands for two seconds and a half before it goes.
            yield return Soon("nobody is told what to do meanwhile",5,()=>State.Aim.id=="",()=>State.Aim.id);
            yield return Meet("hurry",30);
            int line=CampaignTalk.Index;
            CampaignKeys.On=true;
            CampaignKeys.Strike(KeyCode.Space);
            yield return Soon("the next line comes here, too",10,()=>CampaignTalk.Index>line || !CampaignTalk.On,()=>CampaignTalk.Index);
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            string his="";
            yield return Meet("ended",90,t=>his=t);
            Check("each has a thing to do, and there is one cart",State.Aim.id!="" && his!="" && !(State.Aim.id=="cart" && his=="cart"),$"{State.Aim.id}, the host: {his}");
            // Only the host knows that it is paused. Here it just does not move.
            float left=Day.PhaseTimeRemaining;
            yield return Rest(2);
            Check("the clock waits here, too",Mathf.Abs(Day.PhaseTimeRemaining-left)<.05f,$"{left:0.0} -> {Day.PhaseTimeRemaining:0.0}");
            var tools=Lying("Loot_OldTools",State.Home.transform.position,16);
            Need("something worth money lies by the cabin",tools);
            yield return PickUp(tools,"Loot_OldTools");
            yield return Soon("he is told where to sell it",8,()=>State.Aim.id is "sell" or "sell/first" or "parts",()=>State.Aim.id);
            int worth=State.Worth(Bag.SelectedItem);
            yield return Approach(Device(State.Home.Socket("sale")));
            yield return Soon("sold",10,()=>State.On(CampaignState.FirstSale) && Count("Loot_OldTools")==0);
            Flag("first-sale",worth.ToString());
            yield return Meet("day-begins",60);
        }

        // --- small places ---------------------------------------------------------------------------------------------------------

        IEnumerator AtSpot(int i)
        {
            Need("there is a place to search it from",Reach(Device(SpotId(i)),out atSpot,3)>0,Why(Device(SpotId(i))));
            Warp(atSpot.foot);
            Look(atSpot.aim);
            yield return Rest(1);
            Look(atSpot.aim);
            yield return Frames(3);
        }
        Stance atSpot;
        string Fallen(int i) => string.Join(", ",Loot(State.Spots[i].at,State.Spots[i].radius+3).Split('\n').Select(l=>l.Split(' ')[0]).OrderBy(l=>l,StringComparer.Ordinal));

        IEnumerator HostSpots()
        {
            friendGuarded=guarded=true;
            Strip(Friend);
            EmptyPockets();
            var near=Enumerable.Range(0,State.Spots.Count).Where(k=>!State.Searched(k) && Loot(State.Spots[k].at,State.Spots[k].radius+3).Length==0 && Reach(Device(SpotId(k)),out _,3)>=3)
                .OrderBy(k=>Flat(State.Spots[k].at,State.Home.transform.position)).Take(3).ToArray();
            Need("three of them near the cabin",near.Length==3);
            Flag("small",SmallDigest()+" "+string.Join(",",near));
            string theirs="";
            yield return Meet("small-one",120,t=>theirs=t);
            yield return Soon("searched, seen from here",10,()=>State.Searched(near[0]));
            yield return Rest(1);
            Same("the same things have fallen out",Fallen(near[0]),theirs);
            // Both hands at one place, at the same moment.
            yield return AtSpot(near[1]);
            yield return Meet("small-two",60);
            Flag("small-now");
            var work=new Labours();
            yield return HoldE(near[1],atSpot.aim,14,work);
            CampaignKeys.On=false;
            yield return Rest(2);
            Check("two at one place search it",State.Searched(near[1]),$"{work.most:0.00} after {work.took:0.0} s");
            Check("and it gives no more than for one",Contents(near[1]).Length is >=1 and <=CampaignRules.SpotFinds,string.Join(", ",Contents(near[1]).Select(Plain)));
            Flag("small-two-done",Fallen(near[1]));
            // The host at the third one, the guest looks on.
            yield return Meet("small-watch",60);
            yield return AtSpot(near[2]);
            yield return HoldE(near[2],atSpot.aim,14,work=new Labours());
            CampaignKeys.On=false;
            Check("the host can search one, too",work.done,$"{work.most:0.00}");
            yield return Rest(2);
            Flag("small-three",Fallen(near[2]));
            yield return Meet("small-taken",90,t=>theirs=t);
            Check("what he takes is gone from here",Pieces(Loot(State.Spots[near[2]].at,State.Spots[near[2]].radius+3))==int.Parse(theirs),Fallen(near[2]));
            friendGuarded=guarded=false;
        }

        IEnumerator GuestSpots()
        {
            string text="";
            yield return Meet("small",60,t=>text=t);
            var parts=text.Split(' ');
            Same("the same small places on both sides",SmallDigest(),parts[0]);
            var near=parts[1].Split(',').Select(int.Parse).ToArray();
            yield return AtSpot(near[0]);
            var work=new Labours();
            yield return HoldE(near[0],atSpot.aim,14,work);
            CampaignKeys.On=false;
            yield return Soon("the guest can search a place",10,()=>State.Searched(near[0]),()=>$"{work.most:0.00} after {work.took:0.0} s, began {work.began}");
            yield return Soon("and something falls out",10,()=>Loot(State.Spots[near[0]].at,State.Spots[near[0]].radius+3).Length>0);
            yield return Rest(1.5f);
            Flag("small-one",Fallen(near[0]));
            yield return AtSpot(near[1]);
            Flag("small-two");
            yield return Meet("small-now",90);
            yield return HoldE(near[1],atSpot.aim,14,work=new Labours());
            CampaignKeys.On=false;
            string his="";
            yield return Meet("small-two-done",60,t=>his=t);
            Same("the same things for both",Fallen(near[1]),his);
            // Not empty-handed: he looks from two steps away while the other works.
            yield return AtSpot(near[2]);
            Warp(atSpot.foot+(atSpot.foot-atSpot.aim).normalized*2.4f);
            Flag("small-watch");
            yield return Meet("small-three",90,t=>his=t);
            yield return Soon("searched, seen by the guest",10,()=>State.Searched(near[2]));
            yield return Rest(1);
            Same("he sees the same things",Fallen(near[2]),his);
            var first=FindObjectsByType<LootItem>(FindObjectsSortMode.None).Where(i=>!i.IsInInventory && Flat(i.transform.position,State.Spots[near[2]].at)<State.Spots[near[2]].radius+3).OrderBy(i=>i.netId).First();
            int before=Pieces(Loot(State.Spots[near[2]].at,State.Spots[near[2]].radius+3));
            yield return PickUp(first,Plain(first));
            Flag("small-taken",(before-1).ToString());
            Yard();
        }

        // --- workbench --------------------------------------------------------------------------------------------------------------

        // The guest works, the host sees every percent of it and holds the piece for him.
        IEnumerator HostBench()
        {
            friendGuarded=guarded=true;
            if(wolves==null) OpenTrack();
            Money(0);
            Outfit();
            State.TestLay("Loot_Television");
            Flag("piece");
            yield return Meet("begun",120);
            yield return Soon("the host sees who works",5,()=>State.Worker!=0 && State.Worker!=Me.netId);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Soon("he holds the piece for him",5,()=>State.Helper==Me.netId);
            Flag("steadied");
            yield return Meet("mended",240);
            CampaignKeys.Rest();
            CampaignKeys.On=false;
            Check("it is mended here, too",Lies(out int done,out _,out _) && done>=CampaignRules.Whole,State.Word(CampaignState.OnBench));
            Flag("mended-seen");
            yield return Meet("mended-sold",60);
            Same("nothing lies on the bench",State.Word(CampaignState.OnBench),"");
            Check("the better price is in the box",Bank.CurrentMoney>=CampaignRules.Full("Loot_Television")*7/10,Bank.CurrentMoney);
            friendGuarded=guarded=false;
        }

        IEnumerator GuestBench()
        {
            yield return Meet("piece",60);
            yield return Soon("he sees the piece",5,()=>State.Word(CampaignState.OnBench).Length>0);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            CampaignKeys.Hold(KeyCode.E);
            yield return Soon("he has begun",5,()=>State.Worker==Me.netId);
            CampaignKeys.Hold(KeyCode.E,false);
            Flag("begun");
            yield return Mends("careful",200);
            Check("he saw that somebody helps",sawHelper);
            Check("it is mended",Lies(out int done,out _,out _) && done>=CampaignRules.Whole,State.Word(CampaignState.OnBench));
            Flag("mended");
            yield return Meet("mended-seen",60);
            yield return AtAnvil();
            yield return PressR();
            yield return Soon("sold",10,()=>State.Word(CampaignState.OnBench)=="");
            CampaignKeys.On=false;
            Flag("mended-sold");
            Yard();
        }

        // --- relics -------------------------------------------------------------------------------------------------------------------

        static readonly MethodInfo crumbles=typeof(CampaignState).GetMethod("RelicsAtDawn",BindingFlags.NonPublic|BindingFlags.Instance);
        static LootItem[] AllRelics() => FindObjectsByType<LootItem>(FindObjectsSortMode.None).Where(i=>CampaignState.Is(i,CampaignState.Relics)).ToArray();
        static string Glimmer() => string.Join("; ",AllRelics().Where(i=>!i.IsInInventory)
            .Select(i=>FormattableString.Invariant($"{i.transform.position.x:0} {i.transform.position.z:0}")).OrderBy(l=>l,StringComparer.Ordinal))+$", {Embers().Length} lights";

        IEnumerator HostRelics()
        {
            friendGuarded=guarded=true;
            Need("it is night",Day.IsNight);
            Money(0);
            Strip(Friend);
            EmptyPockets();
            Inside(false);
            Same("one more for the friend",Tonight().Length,CampaignRules.Relics(Day.CurrentDay,2));
            yield return Rest(2.5f);
            Flag("glow",Glimmer());
            yield return Meet("glow-seen",60);
            Hunt.Calm();
            yield return Meet("carries",90);
            Roused();
            // An act is still to come: once it is gone for tonight it hears no scent any more.
            State.TestStray(true);
            State.TestLevel(CampaignState.GoneTonight,0);
            yield return Soon("the howl is over",20,()=>Wolf && Wolf.CurrentState!=WerewolfState.Howling);
            var wolf=Wolf;
            Check("he carries one of the night",Tonight().Any(p=>p.Value.IsInInventory));
            bool set=false;
            for(int a=0;a<24 && !set;a++) set=Bring(wolf,Friend.transform.position+Quaternion.Euler(0,a*15,0)*Vector3.forward*85) && Flat(wolf.transform.position,Friend.transform.position) is >60 and <110;
            if(Check("he stands far enough away",set,How(wolf)))
                yield return Soon("the wolf is called to the guest",25,()=>wolf.CurrentState is WerewolfState.Lured or WerewolfState.Investigate or WerewolfState.Alert or WerewolfState.Chase or WerewolfState.Stalking,()=>How(wolf));
            Hunt.Calm();
            Flag("called");
            int worth=0;
            yield return Meet("relic-sold",90,t=>worth=int.Parse(t));
            yield return Soon("money in the middle of the night",10,()=>Bank.CurrentMoney==worth,()=>Bank.CurrentMoney);
            yield return Meet("keeps-one",90);
            Check("there is one in his pocket",Tonight().Any(p=>p.Value.IsInInventory));
            // What the dawn does, only that the night goes on.
            Need("the dawn can be called",crumbles!=null);
            crumbles.Invoke(State,null);
            yield return Rest(1);
            Same("no relic is left",Tonight().Length,0);
            Flag("dust",Glimmer());                                      // what somebody may find by day stays
            yield return Meet("dust-seen",60);
            State.TestLevel(CampaignState.BiteId(Friend),0);
            Unbitten();
            friendGuarded=guarded=false;
        }

        IEnumerator GuestRelics()
        {
            string text="";
            yield return Meet("glow",60,t=>text=t);
            yield return Rest(.5f);
            Same("the same relics glow here",Glimmer(),text);
            Flag("glow-seen");
            Yard();
            LootItem Next() => AllRelics().Where(i=>!i.IsInInventory).OrderBy(i=>Flat(i.transform.position,State.Home.transform.position)).FirstOrDefault();
            var one=Next();
            Need("there is one to fetch",one);
            yield return PickUp(one,CampaignState.Relics);
            yield return Rest(1.2f);
            Check("it shines through his pocket",Embers().Any(l=>Flat(l.transform.position,Feet)<1.5f));
            yield return Soon("he is told to bring it home",8,()=>State.Aim.id is "carry" or "sell/relic",()=>State.Aim.id);
            Flag("carries");
            yield return Meet("called",60);
            int worth=State.Worth(Bag.SelectedItem);
            yield return Approach(Device(State.Home.Socket("sale")));
            yield return Soon("the bench takes it by night",10,()=>Count(CampaignState.Relics)==0);
            Flag("relic-sold",worth.ToString());
            one=Next();
            Need("there is another one",one);
            yield return PickUp(one,CampaignState.Relics);
            Yard();
            int since=said.Count;
            Flag("keeps-one");
            yield return Meet("dust",60,t=>text=t);
            yield return Soon("it is dust in his pocket",10,()=>Count(CampaignState.Relics)==0);
            Check("he is told so",said.Count>since);
            Same("the same is left in the forest",Glimmer(),text);
            Flag("dust-seen");
        }

        // --- the open door --------------------------------------------------------------------------------------------------------

        // Nothing heavy at home that somebody would have to bring inside.
        void Bare()
        {
            foreach(var i in LootItem.All.ToArray()) if(i && !i.IsInInventory && CampaignRules.Heavy(i.Prefab) && State.Fenced(i.transform.position)) i.OnSold();
            State.TestBench("");
            State.TestLoad();
        }

        // Whoever was sent to its lair for an earlier chapter comes out again.
        void Roused() { if(!Hunt.Out.Any()) Hunt.Night(Day.CurrentDay); }

        IEnumerator HostHolds()
        {
            friendGuarded=guarded=true;
            if(!Day.IsNight) { Day.SetPaused(false); Day.ForceStartNight(); Day.SetPaused(true); yield return Rest(1); }
            Money(0);
            // As long as a relic glows out there, the night has something better to offer than a door.
            crumbles?.Invoke(State,null);
            Bare();
            Roused();
            State.TestQuiet();
            yield return PowerOn();
            var door=Device(State.Home.Socket("door"));
            yield return Meet("in-the-yard",60);
            if(!door.opened)
            {
                yield return Rest(.7f);                                  // it has only just been shut
                Warp(door.ClosedAt+door.Inward*1.3f);
                State.Use(door.id,Me.gameObject);
                yield return Rest(.5f);
            }
            Need("the door stands open",door.opened);
            yield return Soon("he holds the door for his friend",10,()=>State.Aim.id=="hold",()=>State.Aim.id);
            Check("and is told for whom",State.Aim.text.Contains(State.NameOf(Friend.gameObject)),State.Aim.text);
            Flag("held");
            yield return Meet("came-in",60);
            yield return Soon("everybody is in, now shut it",10,()=>State.Aim.id=="door",()=>State.Aim.id);
            Flag("to-shut");
            yield return Meet("far-away",60);
            yield return Rest(3);
            Same("nobody waits at the open door for one who is far away",State.Aim.id,"door");
            Inside();
            yield return Soon("nothing more to do than to wait",10,()=>State.Aim.id is "wait" or "sleep",()=>State.Aim.id);
            Flag("shut-again");
            Unbitten();
            friendGuarded=guarded=false;
        }

        IEnumerator GuestLate()
        {
            Yard(14);
            Flag("in-the-yard");
            yield return Meet("held",60);
            yield return Rest(1);
            Check("the one outside is sent in",State.Aim.id is "door" or "home" or "inside",State.Aim.id);
            Warp(State.Home.transform.TransformPoint(.7f,.12f,-.6f));
            Flag("came-in");
            yield return Meet("to-shut",60);
            Yard(70);
            Flag("far-away");
            yield return Meet("shut-again",60);
            Yard();
        }
    }
}
