using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DebtHunt.Art;
using Mirror;
using UnityEngine;
using static DebtHunt.World.WorldCampaign;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;

namespace DebtHunt.World
{
    // Only this shared identity replicates interactive scenery. Never spawn the scenery itself.
    public sealed class CampaignState : NetworkBehaviour
    {
        public WorldExplorer session;
        public readonly SyncDictionary<string,bool> changes=new();
        public readonly Dictionary<string,WorldDevice> devices=new();
        readonly Dictionary<string,LootItem> spawned=new();
        readonly Dictionary<string,PlayerController> players=new();
        readonly Dictionary<string,LootItem> prefabs=new();
        WorldCampaign data;
        GameManager game;
        DayNightCycle clock;
        LootDropZone sale;
        bool ownsCampaign,dirty;
        float nextSave;
        internal int DoorChangedFrame { get; private set; } = -2;
        WorldGrid Grid => session.Grid;

        public override void OnStartServer() => Initialize();
        public override void OnStartClient()
        {
            if(isServer) return;
            Bind();
            foreach(var change in changes) devices[change.Key].Apply(change.Value);
            changes.Callback+=Changed;
        }

        void Changed(SyncIDictionary<string,bool>.Operation op,string id,bool value)
        {
            if(id!=null && devices.TryGetValue(id,out var device)) device.Apply(value);
        }

        public void Initialize()
        {
            data=Grid.Campaign;
            Bind();
            game.RestoreCampaign(data);
            clock.RestoreCampaign(data);
            foreach(var id in data.open)
                if(devices.TryGetValue(id,out var device)) Set(device,true);
            foreach(var entry in CoopCatalogue.Load().identities)
                if(entry.prefab.TryGetComponent<LootItem>(out var loot)) prefabs.Add(entry.prefab.name,loot);
            var hunt=gameObject.AddComponent<CampaignHunt>();
            hunt.Setup(Grid);
            clock.OnDayStarted+=Dawn;
            foreach(var site in Grid.locations)
            {
                // The base has one guaranteed starter pickup on the porch.
                if(site.kind==Kind.Base)
                {
                    Place(site.Socket("tools"),"Loot_OldTools",site.transform.TransformPoint(1.25f,0,-4.6f));
                    continue;
                }
                for(int i=0;i<site.loot.Length;i++)
                    Place(site.Socket("loot/"+i),Roll(site,i),site.transform.TransformPoint(site.loot[i]));
            }
            foreach(var item in data.dropped) Spawn(item);
            game.OnEconomyChanged+=Economy;
            ownsCampaign=true;
            dirty=true;
        }

        void Dawn(int day)
        {
            foreach(var profile in data.survivors)
                if(profile.hearts==0 && !players.ContainsKey(profile.key)) profile.hearts=2;
            foreach(var p in players.Values)
            {
                if(!p) continue;
                var health=p.GetComponent<PlayerHealth>();
                if(!health.IsDead || game.IsDebtPaid) continue;
                game.NotifyPlayerRevivedInField(health);
                var pose=session.Spawn();
                health.Respawn(pose.position,pose.rotation);
            }
        }

        void Bind()
        {
            game=GetComponent<GameManager>();
            clock=GetComponent<DayNightCycle>();
            sale=gameObject.AddComponent<LootDropZone>();
            foreach(var site in Grid.locations)
            {
                int chest=0,door=0;
                WorldDevice Add(Transform t,string key,UseType action,bool register=true)
                {
                    var d=t.gameObject.AddComponent<WorldDevice>();
                    d.id=site.Socket(key);
                    d.state=this;
                    d.action=action;
                    d.site=site;
                    if(register) devices.Add(d.id,d);
                    return d;
                }
                foreach(var t in site.GetComponentsInChildren<Transform>())
                {
                    if(site.kind==Kind.Base && t.name=="RepairBench") Add(t,"sale",UseType.Sale);
                    if(site.kind==Kind.Base && t.name=="TrestleTable") Add(t,"pay",UseType.Payment);
                    if(site.kind==Kind.Base && t.name=="CabinDoor")
                    {
                        var d=Add(t,"door",UseType.Door);
                        d.Door(new Vector3(0,.11f,2.8f),Quaternion.identity);
                        d.Apply(false);
                    }
                    if(site.kind!=Kind.Base && t.name=="WoodenCrate") Add(t,"crate/"+chest++,UseType.Chest);
                    if(t.name!="KitPortal") continue;
                    var leaves=t.parent.Cast<Transform>().Where(l=>l.name=="KitLeaf" &&
                        Vector3.Distance(l.position,t.position)<1.6f).OrderBy(l=>l.localPosition.x).ToArray();
                    if(leaves.Length!=2) continue;
                    string key="door/"+door++;
                    var left=Add(leaves[0],key,UseType.Door);
                    var right=Add(leaves[1],key,UseType.Door,false);
                    left.Door(t.localPosition-Vector3.right*.49f,t.localRotation,right);
                    right.Door(t.localPosition+Vector3.right*.49f,t.localRotation);
                    left.Apply(false);
                }
            }
        }

        public void Use(string id,GameObject actor)
        {
            if(NetworkClient.active) CmdUse(id);
            else Execute(id,actor);
        }

        [Command(requiresAuthority=false)]
        void CmdUse(string id,NetworkConnectionToClient sender=null)
        {
            if(sender?.identity) Execute(id,sender.identity.gameObject);
        }

        void Execute(string id,GameObject actor)
        {
            if(!ownsCampaign || id==null || !devices.TryGetValue(id,out var device) || !actor ||
                actor.GetComponent<PlayerHealth>().IsDead || game.CurrentRunState!=GameManager.RunState.Playing ||
                !(Vector3.Distance(actor.transform.position,device.transform.position)<4f)) return;
            switch(device.action)
            {
                case UseType.Payment: game.TryPayFullDebt(); break;
                case UseType.Sale: sale.Interact(actor); break;
                case UseType.Door:
                    Set(device,device.opened);
                    break;
                case UseType.Chest:
                    if(device.opened) return;
                    var site=device.site;
                    var point=device.GetComponent<Collider>().bounds;
                    string reward=id+"/contents";
                    Place(reward,Roll(site,100+int.Parse(id.Substring(id.LastIndexOf('/')+1))),
                        point.center+Vector3.up*(point.extents.y+.08f)+device.transform.right*.25f);
                    Set(device,true);
                    break;
            }
            dirty=true;
        }

        void Set(WorldDevice device,bool value)
        {
            device.Apply(value);
            if(device.action==UseType.Door) DoorChangedFrame=Time.frameCount;
            if(isServer) changes[device.id]=value;
            if(value && !data.open.Contains(device.id)) data.open.Add(device.id);
            else if(!value) data.open.Remove(device.id);
        }

        string Roll(WorldPoi site,int index)
        {
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Loot,(int)site.kind,index));
            // Common and rare pools use the existing values and rarity on the prefabs.
            var (common,rare,weight)=site.kind switch
            {
                Kind.Sawmill => ("OldTools","MilitaryCase",24),
                Kind.Radio => ("CopperCoil","GoldBar",38),
                Kind.Settlement => ("ScrapMetal","MilitaryCase",14),
                Kind.Storage => ("CopperCoil","MilitaryCase",65),
                Kind.Danger => ("SwampArtifact","GoldBar",88),
                _ => ("OldTools","MilitaryCase",10)
            };
            return "Loot_"+(rng.Next(100)<weight ? rare : common);
        }

        void Place(string id,string prefab,Vector3 floor)
        {
            if(data.collected.Contains(id)) return;
            var box=prefabs[prefab].GetComponent<BoxCollider>();
            float bottom=box ? (box.size.y*.5f-box.center.y)*box.transform.localScale.y : .18f;
            Spawn(new Item {id=id,prefab=prefab,count=1,position=floor+Vector3.up*(bottom+.015f)});
        }

        LootItem Spawn(Item item)
        {
            var loot=Instantiate(prefabs[item.prefab],item.position,Quaternion.identity);
            loot.name=item.prefab;
            loot.Sold+=()=>spawned.Remove(item.id);
            loot.stackCount=item.count;
            spawned.Add(item.id,loot);
            if(isServer) NetworkServer.Spawn(loot.gameObject);
            return loot;
        }

        public void Enter(string key,PlayerController player)
        {
            var inv=player.GetComponent<PlayerInventory>();
            players.Add(key,player);
            var saved=data.survivors.Find(p=>p.key==key);
            if(saved==null) data.survivors.Add(new Survivor { key=key });
            else
            {
                player.GetComponent<PlayerHealth>().RestoreHearts(saved.hearts);
                player.GetComponent<PlayerFlashlight>().SetOn(saved.light,false);
                foreach(var item in saved.items)
                {
                    item.position=player.transform.position;
                    inv.ServerTryAddItem(Spawn(item),item.slot,out _);
                }
                inv.SelectSlot(saved.selected);
                if(isServer) TargetSlot(player.connectionToClient,saved.selected);
            }
            inv.OnInventoryChanged+=InventoryChanged;
            dirty=true;
        }

        [TargetRpc]
        void TargetSlot(NetworkConnectionToClient client,int slot)
        {
            if(NetworkClient.localPlayer) NetworkClient.localPlayer.GetComponent<PlayerInventory>().SelectSlot(slot);
        }

        void InventoryChanged()
        {
            foreach(var pair in spawned)
                if(!pair.Value || pair.Value.IsInInventory) data.Take(pair.Key);
            dirty=true;
        }

        void Economy(int money,int debt) => dirty=true;

        public void Depart(string key)
        {
            if(!players.TryGetValue(key,out var actor) || !actor) return;
            SaveNow();
            players.Remove(key);
            var inv=actor.GetComponent<PlayerInventory>();
            inv.OnInventoryChanged-=InventoryChanged;
            foreach(var item in data.survivors.Find(s=>s.key==key).items)
                if(spawned.Remove(item.id,out var held) && held) NetworkServer.Destroy(held.gameObject);
        }

        static Item Record(string id,LootItem item,int slot=-1) =>
            new Item {id=id,prefab=item.name,position=item.transform.position,slot=slot,count=item.StackCount};

        public void SaveNow()
        {
            if(!ownsCampaign || !game || !clock) return;
            data.balance=game.CurrentMoney;
            data.debt=game.TargetDebt;
            data.paid=game.IsDebtPaid;
            data.state=game.CurrentRunState;
            data.day=clock.CurrentDay;
            data.night=clock.IsNight;
            data.permanent=clock.IsPermanentNight;
            data.progress=clock.PhaseProgress;
            var carried=new HashSet<string>();
            foreach(var pair in players)
            {
                var actor=pair.Value;
                if(!actor) continue;
                var profile=data.survivors.Find(s=>s.key==pair.Key);
                profile.hearts=actor.GetComponent<PlayerHealth>().CurrentHearts;
                profile.light=actor.GetComponent<PlayerFlashlight>().IsOn;
                var inv=actor.GetComponent<PlayerInventory>();
                profile.selected=inv.SelectedSlotIndex;
                profile.items.Clear();
                for(int i=0;i<PlayerInventory.SlotCount;i++)
                {
                    var item=inv.GetSlot(i);
                    if(!item) continue;
                    var id=spawned.FirstOrDefault(x=>x.Value==item).Key;
                    if(id==null || !carried.Add(id)) continue;
                    data.Take(id);
                    profile.items.Add(Record(id,item,i));
                }
            }
            data.dropped.Clear();
            foreach(var pair in spawned)
            {
                if(!pair.Value || carried.Contains(pair.Key)) continue;
                if(data.collected.Contains(pair.Key) || pair.Key.EndsWith("/contents"))
                    data.dropped.Add(Record(pair.Key,pair.Value));
            }
            string path=session.SavePath;
            try
            {
                File.WriteAllText(path+".tmp",data.Save());
                if(File.Exists(path)) File.Replace(path+".tmp",path,null);
                else File.Move(path+".tmp",path);
                dirty=false;
            }
            catch(IOException e) { Debug.LogError("Campaign save failed: "+e.Message); }
        }

        void LateUpdate()
        {
            if(!ownsCampaign || Time.unscaledTime<nextSave) return;
            if(dirty || Time.unscaledTime>=nextSave+9)
            {
                SaveNow();
                nextSave=Time.unscaledTime+1;
            }
        }

        void OnApplicationQuit() => SaveNow();
    }
}
