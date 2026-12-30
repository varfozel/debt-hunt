using System;
using System.Linq;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // The repair sandbox: the cabin with everything that can be mended, all machines, spares and power, on a day that does not pass.
    // Alone only, and nothing of it is saved: no campaign, no perk, no win. Begun from the front page, see CampaignLobby.Practise.
    public sealed partial class CampaignState
    {
        internal static bool Sandbox;
        const int BoxSpares=9,BoxParts=50;
        // The widest first: they fit only in a few places. roll chooses the fault.
        internal static readonly (string prefab,int roll)[] Broken_=
        {
            (CampaignRules.Strongbox,0),("Loot_Pump",0),("Loot_Pump",1),("Loot_Generator",0),("Loot_ToolChest",0),("Loot_Projector",0),
            ("Loot_Television",0),("Loot_Television",1),("Loot_Register",0),("Loot_Clock",0),("Loot_Stove",0),("Loot_Bust",0)
        };
        static readonly string[] donors={CampaignRules.RadioGoods,"Loot_CopperCoil"};
        int boxNext;

        internal void SandboxBegin()
        {
            TestSkipMeeting();
            SandboxFill();
        }

        internal Pose SandboxFoot => new(Home.transform.TransformPoint(1.35f,FloorHigh,-1.11f),Home.transform.rotation*Quaternion.Euler(0,90,0));

        // Every frame. The day stands still, the tank, the tin and the van never run out.
        void TickSandbox()
        {
            if(!Sandbox || !ownsCampaign) return;
            if(!clock.IsPaused) clock.SetPaused(true);
            if(fuel<CampaignRules.TankSize-5) { fuel=CampaignRules.TankSize; SetLevel(Fuel,fuel); }
            if(Parts<20) SetLevel(PartsTin,BoxParts);
            foreach(string bin in bins) if(bin.Length>0 && Level(bin)<2) SetLevel(bin,BoxSpares);
            if(Level(VanLoad)>0) SetLevel(VanLoad,0);
            if(!session.Playing || CampaignMenu.Open || CampaignToil.On || !PlayerHealth.LocalPlayer) return;
            if(Input.GetKeyDown(KeyCode.F2)) SandboxNext();
            else if(Input.GetKeyDown(KeyCode.F3)) { SandboxFill(); CampaignHud.Say("Everything lies there broken again.",4); }
            else if(Input.GetKeyDown(KeyCode.F4)) SandboxUnbolt(PlayerHealth.LocalPlayer.GetComponent<PlayerInventory>());
        }

        // A new broken one straight onto the bench, in the order of the list. What lay there is gone.
        internal void SandboxNext()
        {
            var (prefab,roll)=Broken_[boxNext];
            boxNext=(boxNext+1)%Broken_.Length;
            Lay(Written(prefab,CampaignRules.AsFound(prefab,roll)));
            Sound(Cue("carry_set","crate"),scenery.BenchTop,.7f,14);
        }

        static bool OfSandbox(string prefab) => CampaignRules.CraftOf(prefab)!=Craft.None || CampaignRules.MachineFor(prefab)!=Craft.None || Array.IndexOf(donors,prefab)>=0;
        void SandboxClear(Func<string,bool> which)
        {
            foreach(var p in players.Values)
                if(p && p.TryGetComponent<PlayerInventory>(out var inv))
                    for(int i=0;i<=Mathf.Max(PlayerInventory.Arms,PlayerInventory.SlotCount-1);i++)
                        if(inv.GetSlot(i) is LootItem held && held && which(held.Prefab)) inv.ServerConsume(i);
            foreach(var item in LootItem.All.ToArray())
            {
                if(!item || item.IsInInventory || !which(item.Prefab) || !Fenced(item.transform.position)) continue;
                item.gameObject.SetActive(false);   // its place is free at once
                item.OnSold();
            }
            Physics.SyncTransforms();
        }

        internal void SandboxFill()
        {
            SandboxClear(OfSandbox);
            Lay("");
            boxNext=0;
            for(int i=1;i<=3;i++) SetLevel(MachineId((Craft)i),1);
            SetLevel(Wrecked,0);
            SetLevel(Line,0);
            fuel=CampaignRules.TankSize;
            SetLevel(Fuel,fuel);
            SetLevel(Power,1);
            SetLevel(PartsTin,BoxParts);
            foreach(string bin in bins) if(bin.Length>0) SetLevel(bin,BoxSpares);
            foreach(var (prefab,roll) in Broken_)
            {
                if(!prefabs.TryGetValue(prefab,out var model)) continue;
                int k=Nearest_(model,scenery.BenchTop,false,99);
                if(k<0) k=Nearest_(model,scenery.BenchTop,true,99);
                if(k<0) { Debug.LogWarning("Sandbox: no place for "+prefab); continue; }
                Pose_(k,model,out var stands,out Quaternion turn);
                var thing=Give(prefab,stands-Vector3.up*Rest(model),1,CampaignRules.AsFound(prefab,roll));
                if(thing) thing.DropToWorldAuthoritative(stands,turn);
                Physics.SyncTransforms();
            }
            for(int i=0;i<donors.Length;i++) SandboxSmall(donors[i],i);
        }
        // Small things lie on the floor at the left end of the bench.
        void SandboxSmall(string prefab,int place)
        {
            if(prefabs.ContainsKey(prefab)) Give(prefab,Home.transform.TransformPoint(1.55f-.42f*place,FloorHigh,-2.0f),1,CampaignRules.AsFound(prefab,0));
        }

        // The machines come off, so that one can bolt them on again: the drill press is in his arms, the other two lie beside the bench.
        internal void SandboxUnbolt(PlayerInventory inv)
        {
            if(inv.Carried) { CampaignHud.Say("Put down what you carry first.",4); return; }
            SandboxClear(p=>CampaignRules.MachineFor(p)!=Craft.None);
            for(int i=1;i<=3;i++) SetLevel(MachineId((Craft)i),0);
            IntoArms(inv,"Loot_DrillPress");
            SandboxSmall("Loot_SolderSet",2);
            SandboxSmall("Loot_JewelCase",3);
            CampaignHud.Say("The machines are off the bench. Bolt them on again.",5);
        }
    }
}
