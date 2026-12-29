using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // The hiking backpack: bought once by every player for himself, four more slots, and it is no thing in a slot. Needs the keys.
    internal sealed partial class CampaignAutotest
    {
        const string Junk="Loot_Kettle";
        static readonly int packWare=Array.FindIndex(CampaignRules.Fittings,f=>f.id==CampaignRules.BackpackId);

        IEnumerable<Step> Backpacks()
        {
            Quick();
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("enter",600,Enter(report.seed));
            yield return Do("four, then eight",120,FourThenEight());
            yield return Do("left and entered again",400,Again("eight full slots"));
            yield return Do("he still has it",30,StillPacked());
            yield return Do("leave",120,LeaveIfInside());
        }

        void AtRadio()
        {
            Need("the shop is reached",Reach(Device(State.Home.Socket("radio")),out var spot)>0);
            Warp(spot.foot);
        }
        IEnumerator OrderPack()
        {
            State.Buy(CampaignState.FirstFitting+packWare,Me.gameObject);
            if(Twosome) yield return Rest(1); else yield return Frames(3);
        }
        int Held_() => Enumerable.Range(0,PlayerInventory.SlotCount).Count(i=>Bag.GetSlot(i));

        IEnumerator FourThenEight()
        {
            EmptyPockets();
            Same("its price",CampaignRules.Fittings[packWare].price,350);
            Same("four slots",Bag.Room,4);
            for(int i=0;i<4;i++) State.TestHand(Me,Junk);
            Check("the fifth thing finds no place",Held_()==4 && Bag.IsFull && !State.TestHand(Me,Junk));
            Bag.SelectSlot(4);
            Check("no fifth slot to choose",Bag.Pocket<4,Bag.Pocket);
            AtRadio();
            yield return Frames(2);
            Money(349);
            yield return OrderPack();
            Check("not on credit",Bag.Room==4 && Bank.CurrentMoney==349,Bank.CurrentMoney);
            Money(700);
            yield return OrderPack();
            yield return OrderPack();
            Check("bought once",Bag.Room==8 && Bank.CurrentMoney==350,Bank.CurrentMoney);
            Same("it takes no slot",Held_(),4);
            for(int i=0;i<4;i++) State.TestHand(Me,Junk);
            Check("eight things, and then it is full",Held_()==8 && Bag.IsFull && !State.TestHand(Me,Junk),Held_());
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            CampaignKeys.Strike(KeyCode.Alpha8);
            yield return Frames(3);
            CampaignKeys.On=false;
            Check("key 8 takes the eighth",Bag.Pocket==7 && Bag.SelectedItem==Bag.GetSlot(7),Bag.Pocket);
            if(!Blind)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Pictures,"slots.png"));
                yield return Rest(1);
                paused=true;
                CampaignMenu.Show(CampaignMenu.Page.Shop);
                yield return Rest(1);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Pictures,"shop.png"));
                yield return Rest(1);
                CampaignMenu.Close();
                paused=false;
            }
            Bag.DropSelectedItem();
            yield return Frames(2);
            Same("and lays it down",Held_(),7);
            Bag.ServerConsume(0);
            var tv=State.TestHand(Me,Tv);
            Check("both arms are a place of their own",tv && Bag.Carried==tv && Held_()==6);
            Bag.ServerConsume(PlayerInventory.Arms);
            State.TestHand(Me,Junk);
            State.TestHand(Me,Junk);
            var fallen=Bag.ExtractAllItems();
            Check("death takes the things and leaves the backpack",fallen.Count==8 && Held_()==0 && Bag.Room==8,fallen.Count);
            foreach(var item in fallen) if(item) item.OnSold();
            for(int i=0;i<8;i++) State.TestHand(Me,Junk);
            Bag.SelectSlot(6);
        }

        IEnumerator StillPacked()
        {
            Check("eight slots, all full, the same one in his hand",Bag.Room==8 && Held_()==8 && Bag.Pocket==6,$"{Bag.Room}, {Held_()}, {Bag.Pocket}");
            yield break;
        }

        // The guest buys one. The host has none, and can still buy his own.
        IEnumerator OwnBackpack(bool host)
        {
            EmptyPockets();
            if(host) { Money(700); Flag("money"); yield return Meet("bought",60); }
            else
            {
                yield return Meet("money",60);
                yield return Soon("the money is there",10,()=>Bank.CurrentMoney==700);
                AtRadio();
                yield return Rest(1);
                yield return OrderPack();
                yield return OrderPack();
                yield return Soon("eight slots",10,()=>Bag.Room==8);
                Flag("bought");
            }
            if(host)
            {
                var his=Friend.GetComponent<PlayerInventory>();
                Check("the guest has one, the host does not",his.Room==8 && Bag.Room==4,$"{his.Room}, {Bag.Room}");
                Same("paid once",Bank.CurrentMoney,350);
                for(int i=0;i<8;i++) State.TestHand(Friend.GetComponent<PlayerController>(),Junk);
                Flag("filled");
                yield return Meet("chosen",60);
                yield return Soon("the host sees the eighth in his hand",10,()=>his.Pocket==7);
                AtRadio();
                yield return Rest(.5f);
                yield return OrderPack();
                Check("now he has his own",Bag.Room==8 && Bank.CurrentMoney==0,Bank.CurrentMoney);
                Yard();
            }
            else
            {
                yield return Meet("filled",60);
                yield return Soon("eight things in his slots",10,()=>Held_()==8,()=>Held_());
                Bag.SelectSlot(7);
                Flag("chosen");
                Yard();
            }
        }

        IEnumerator BackpackAgain(bool host)
        {
            Check("both still have theirs",Bag.Room==8,Bag.Room);
            if(!host) yield return Soon("and what was in it",10,()=>Held_()==8,()=>Held_());
        }
    }
}
