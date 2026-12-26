using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // What a thing in the hand is good for. The owner of the campaign spends it, never the client.
    public sealed partial class CampaignState
    {
        readonly Dictionary<PlayerController,Perk> perks=new();
        sealed class Bait { public Vector3 at; public float until; public LootItem item; }
        readonly List<Bait> baits=new();

        internal static bool Is(LootItem item,string prefab) => item && item.name.StartsWith(prefab,StringComparison.Ordinal);
        internal Perk PerkOf(Component player) =>
            player && perks.TryGetValue(player.GetComponent<PlayerController>(),out var perk) ? perk : Perk.None;

        // --- selling ----------------------------------------------------------------

        internal int Worth(LootItem item,bool half=false)
        {
            if(!item || !item.CanBeSold) return 0;
            // The trader takes what fits a pocket. He knows no rate and pays half of the plain price.
            return half ? item.Heavy ? 0 : item.TotalValue/2 : Price(item.Prefab,item.mended)*item.StackCount;
        }

        // One thing from the hand. Everything at once when the hand holds nothing for sale.
        internal int Offered(PlayerInventory inv,bool half,out bool all)
        {
            all=false;
            if(!inv) return 0;
            // What can be mended goes onto the bench first, and the trader wants nothing heavy.
            if(inv.Carried) return half || CampaignRules.CraftOf(inv.Carried.Prefab)!=CampaignRules.Craft.None || VanRoom==0 ? 0 : Worth(inv.Carried);
            int one=Worth(inv.SelectedItem,half);
            if(one>0) return one;
            all=true;
            int sum=0;
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(!Kept(inv.GetSlot(i))) sum+=Worth(inv.GetSlot(i),half);
            return sum;
        }

        // Mushrooms are food, and for gold the collector gives more than any bench. They are only sold out of the hand.
        static bool Kept(LootItem item) => Is(item,"ForestMushroom") || Is(item,Gold);
        const string Gold="Loot_GoldBar";

        // What the people at home carry, what lies inside the fence and what stands on the cart.
        int GoodsAtHome()
        {
            bool AtHome(Vector3 p)
            {
                p-=Home.transform.position;
                p.y=0;
                return p.sqrMagnitude<15*15;
            }
            int sum=SellCart(Home.transform.position);
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || !AtHome(p.transform.position)) continue;
                var inv=p.GetComponent<PlayerInventory>();
                for(int i=0;i<=PlayerInventory.Arms;i++)
                {
                    int one=Worth(inv.GetSlot(i));
                    if(one<=0) continue;
                    sum+=one;
                    inv.ServerConsume(i);
                }
            }
            foreach(var loot in new List<LootItem>(spawned.Values))
                if(loot && !loot.IsInInventory && Worth(loot)>0 && AtHome(loot.transform.position))
                {
                    sum+=Worth(loot);
                    loot.OnSold();
                }
            if(Word(OnBench).Length>0)
            {
                sum+=Price(Loaded(Word(OnBench),out int mended),mended);
                SetWord(OnBench,"");
            }
            return sum;
        }

        void Sell(GameObject actor,bool half=false)
        {
            var inv=actor.GetComponent<PlayerInventory>();
            int sum=Offered(inv,half,out bool all);
            var sold=new List<(string what,int n)>();
            void Part(int slot)
            {
                sold.Add((Clean(inv.GetSlot(slot)),inv.GetSlot(slot).StackCount));
                inv.ServerConsume(slot);
            }
            if(all)
            {
                for(int i=0;i<PlayerInventory.SlotCount;i++)
                    if(Worth(inv.GetSlot(i))>0 && !Kept(inv.GetSlot(i))) Part(i);
                if(!half) sum+=SellCart(actor.transform.position,sold);
            }
            else if(sum>0)
            {
                if(inv.Carried) TakeInVan();
                Part(inv.SelectedSlotIndex);
            }
            if(sum<=0)
            {
                Tell(actor,!half && inv.Carried && VanRoom==0 ? VanShut : half ? "The trader is waiting for something to buy." : "Nothing to sell. The loot is out in the forest.");
                return;
            }
            Earn(sum);
            Track(actor,gold:sum);
            Sound("coins",actor.transform.position+Vector3.up,.9f,24);
            Say($"+${sum}. ${game.CurrentMoney} in the cash box.",4);
            SoldSomething();
            if(half) return;
            foreach(var (what,n) in sold) Worked(CampaignRules.Job.Sell,n,what);
        }

        // --- left mouse button --------------------------------------------------------

        // True when the campaign has an answer for this thing. Flares and medkits keep their own path.
        internal bool UseHeld(PlayerInventory inv)
        {
            var item=inv.SelectedItem;
            bool mine=Is(item,"Loot_") || Is(item,"Trap") || item is AxeItem or HuntingWeaponItem or DefibrillatorItem;
            if(!mine) return item is CanisterItem || (item && item.CanBeSold);
            var eye=inv.GetComponentInChildren<Camera>().transform;
            if(item is HuntingWeaponItem spear && !spear.Ready) return true;
            if(NetworkClient.active) CmdUseHeld((byte)inv.SelectedSlotIndex,item.netId,eye.position,eye.forward);
            else Held(inv,inv.SelectedSlotIndex,eye.position,eye.forward);
            return true;
        }

        [Command(requiresAuthority=false)]
        void CmdUseHeld(byte slot,uint expected,Vector3 eye,Vector3 aim,NetworkConnectionToClient sender=null)
        {
            if(!sender?.identity || !sender.identity.TryGetComponent<PlayerInventory>(out var inv)) return;
            var item=inv.GetSlot(slot);
            if(!item || item.netId!=expected || !(aim.sqrMagnitude>.9f && aim.sqrMagnitude<1.1f) ||
                !(Vector3.Distance(eye,inv.transform.position+Vector3.up*1.2f)<2.2f)) return;
            Held(inv,slot,eye,aim);
        }

        void Held(PlayerInventory inv,int slot,Vector3 eye,Vector3 aim)
        {
            if(!ownsCampaign || !Live || inv.GetComponent<PlayerHealth>().IsDead) return;
            var item=inv.GetSlot(slot);
            if(!item || item.Heavy) return;
            var actor=inv.gameObject;
            if(Is(item,"Loot_SwampArtifact")) Throw(inv,slot,eye,aim);
            else if(Is(item,"Loot_MilitaryCase")) Open(inv,slot);
            else if(item is AxeItem) Swing(inv,slot,eye,aim);
            else if(item is HuntingWeaponItem spear) Fire(spear,actor,eye,aim);
            else if(item is DefibrillatorItem) Shock(inv,slot);
            else if(Is(item,"Trap")) SetTrap(inv,slot,eye,aim);
            else if(Is(item,"Loot_")) Hurl(inv,slot,eye,aim);
            dirty=true;
        }

        // Flies like a stone and hops until it lies. The points of the way are two beats apart, everybody sees the same flight.
        const float Beat=.03f;
        static readonly List<Vector3> points=new();
        Vector3 Way(PlayerInventory inv,LootItem thing,Vector3 eye,Vector3 aim,float power,out float knock,out WerewolfAI struck)
        {
            struck=null;
            knock=0;
            points.Clear();
            points.Add(inv.Hand);
            var p=eye;
            var v=aim*power+Vector3.up*power*.25f;
            int hops=0;
            for(int i=1;i<=90;i++)
            {
                var step=v*Beat;
                bool lies=false;
                if(Physics.Raycast(p,step.normalized,out var hit,step.magnitude+.12f,~0,QueryTriggerInteraction.Ignore) &&
                    !hit.collider.transform.IsChildOf(inv.transform))
                {
                    p=hit.point+hit.normal*.13f;
                    struck=struck ? struck : hit.collider.GetComponentInParent<WerewolfAI>();
                    if(knock==0) knock=i*Beat;
                    lies=hit.normal.y>.5f && (++hops>2 || v.magnitude<3);
                    v=Vector3.Reflect(v,hit.normal)*.32f;
                }
                else p+=step;
                // A ray along an edge of the ground sometimes slips through it. Nobody could pick it up down there.
                if(Ground(p,out var soil) && p.y<soil.y-.05f)
                {
                    p=soil+Vector3.up*.13f;
                    if(knock==0) knock=i*Beat;
                    lies=lies || ++hops>2;
                    v=new Vector3(v.x,Mathf.Abs(v.y),v.z)*.32f;
                }
                v+=Vector3.down*(16.5f*Beat);
                if(lies || (i&1)==0) points.Add(p);
                if(lies) break;
            }
            if(Physics.Raycast(p+Vector3.up*.3f,Vector3.down,out var ground,30,~0,QueryTriggerInteraction.Ignore)) p=ground.point;
            p=Clear(p,thing);
            points.Add(p+Vector3.up*Rest(thing));
            if(knock==0) knock=(points.Count-1)*Beat*2;
            return p;
        }

        // Junk makes a noise where it comes down, and the wolf goes to see. It keeps its price.
        void Hurl(PlayerInventory inv,int slot,Vector3 eye,Vector3 aim)
        {
            var item=inv.GetSlot(slot);
            var floor=Way(inv,item,eye,aim,Is(item,"Loot_GoldBar") ? 8 : 13,out float knock,out var struck);
            if(item.StackCount>1)
            {
                item.SetStackCountAuthoritative(item.StackCount-1);
                item=Give(Clean(item),floor);
            }
            else if(item=inv.ServerTake(slot))
                item.DropToWorldAuthoritative(floor+Vector3.up*Rest(item),Slope(floor+Vector3.up*.1f)*Quaternion.Euler(0,inv.transform.eulerAngles.y,0));
            if(!item) return;
            item.Toss(points.ToArray(),Beat*2,knock,1);
            StartCoroutine(Crash(knock,struck ? inv.transform.position : floor));
        }

        // Whom it hits knows where it came from.
        IEnumerator Crash(float after,Vector3 at)
        {
            yield return new WaitForSeconds(after);
            NoiseSystem.EmitNoise(at,26,"Thrown");
        }

        // The artifact draws the wolf to where it lies. He takes it with him.
        void Throw(PlayerInventory inv,int slot,Vector3 eye,Vector3 aim)
        {
            var item=inv.ServerTake(slot);
            if(!item) return;
            var floor=Way(inv,item,eye,aim,13,out float knock,out _);
            item.DropToWorldAuthoritative(floor+Vector3.up*Rest(item),Slope(floor+Vector3.up*.1f)*Quaternion.Euler(0,inv.transform.eulerAngles.y,0));
            item.Toss(points.ToArray(),Beat*2,knock,1);
            baits.Add(new Bait {at=floor,until=Time.time+60,item=item});
            Sound("whisper",floor,.8f,30);
            Tell(inv.gameObject,"The relic whispers. The wolf hears it better than you do.");
            hunt.Lure(floor,200,CampaignHunt.Feast);
        }

        internal bool Baited(Vector3 near,out Vector3 at)
        {
            at=near;
            foreach(var b in baits)
                if(b.item && !b.item.IsInInventory && Time.time<b.until && Vector3.Distance(near,b.at)<200) { at=b.at; return true; }
            return false;
        }

        internal void TakeBait(Vector3 at)
        {
            int i=baits.FindIndex(b=>(b.at-at).sqrMagnitude<9);
            if(i<0) return;
            var item=baits[i].item;
            baits.RemoveAt(i);
            // Only where it was thrown. Somebody may have carried it off and put it down elsewhere.
            if(item && !item.IsInInventory && (item.transform.position-at).sqrMagnitude<9) item.OnSold();
        }

        void Open(PlayerInventory inv,int slot)
        {
            string id=spawned.FirstOrDefault(x=>x.Value==inv.GetSlot(slot)).Key ?? "case";
            uint n=2166136261;
            foreach(char c in id) n=(n^c)*16777619;
            int roll=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Loot,99,(int)(n&0xffffff))).Next(100);
            inv.ServerConsume(slot);
            Sound("crate",inv.transform.position+Vector3.up,.9f,22);
            NoiseSystem.EmitNoise(inv.transform.position,14,"Case");
            string prefab=CampaignRules.CaseContents(roll);
            if(prefab==null) { Tell(inv.gameObject,"Empty. You should have sold it."); return; }
            inv.ServerTryAddItem(Give(prefab,inv.transform.position+inv.transform.forward*.7f),slot,out _);
            Tell(inv.gameObject,"In the case: a "+Name(prefab)+".");
        }

        internal static string Name(string prefab) => prefab switch
        {
            "Medkit" => "medkit", "Flare" => "flare", "HuntingWeapon" => "shock spear",
            "Defibrillator" => "defibrillator", "Canister" => "fuel can", "Axe" => "axe", "Trap" => "bear trap",
            "Loot_ScrapMetal" => "scrap metal", "Loot_OldTools" => "old tools", "Loot_CopperCoil" => "copper coil",
            "Loot_SwampArtifact" => "swamp relic", "Loot_MilitaryCase" => "military case",
            "Loot_GoldBar" => "gold bar", "Loot_Boots" => "army boots", "Loot_Kettle" => "copper kettle", "Loot_Brandy" => "bottle of brandy",
            "Loot_Lamp" => "storm lamp", "Loot_Antlers" => "antlers", "Loot_Radio" => "transistor radio", "Loot_Coins" => "jar of coins",
            "Loot_Glasses" => "binoculars", "Loot_Watch" => "pocket watch", "Loot_Camera" => "old camera",
            "Loot_Candlestick" => "silver candlestick", "Loot_Samovar" => "samovar", "Loot_Violin" => "violin",
            "Loot_Generator" => "small generator", "Loot_ToolChest" => "tool chest", "Loot_Pump" => "water pump", "Loot_Television" => "television",
            "Loot_Stove" => "electric stove", "Loot_Projector" => "projector", "Loot_Register" => "cash register", "Loot_Clock" => "grandfather clock",
            "Loot_Bust" => "marble bust", "Loot_Strongbox" => "strongbox", "Loot_DrillPress" => "drill press", "Loot_SolderSet" => "soldering set",
            "Loot_JewelCase" => "jeweler's case",
            CampaignRules.BladeWord => "saw blade", CampaignRules.StoveWord => "iron stove", CampaignRules.BellWord => "bell", _ => "mushrooms"
        };

        // The one in the hand: sell, put, use what.
        internal static string Named(string prefab) => "the "+Name(prefab);

        WerewolfAI WolfInReach(Vector3 eye,Vector3 aim,float reach,float width)
        {
            foreach(var wolf in WerewolfAI.All)
            {
                if(!wolf || !wolf.IsActiveInWorld) continue;
                var to=wolf.transform.position+Vector3.up*1.2f-eye;
                if(to.magnitude<reach && Vector3.Angle(aim,to)<width) return wolf;
            }
            return null;
        }

        void Swing(PlayerInventory inv,int slot,Vector3 eye,Vector3 aim)
        {
            Sound("swing",eye,.7f,14);
            var wolf=WolfInReach(eye,aim,3.6f,55);
            if(!wolf) return;
            wolf.ApplyFlareBlind(3.2f,5);
            wolf.TakeWeaponDamage(20,20,wolf.transform.position);
            inv.ServerConsume(slot);
            Sound("axe",wolf.transform.position+Vector3.up,1,40);
            Say("The axe is stuck in the wolf's paw. Run.",5);
        }

        // The owner measures the shot, everyone sees the spark.
        void Fire(HuntingWeaponItem spear,GameObject actor,Vector3 eye,Vector3 aim)
        {
            if(!spear.Load()) return;
            var end=eye+aim*spear.Range;
            var hits=Physics.SphereCastAll(eye,.25f,aim,spear.Range,~0,QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var hit in hits)
            {
                if(hit.collider.transform.IsChildOf(actor.transform)) continue;
                end=hit.distance>0 ? hit.point : eye+aim*.6f;
                var wolf=hit.collider.GetComponentInParent<WerewolfAI>();
                if(wolf) wolf.TakeWeaponDamage(spear.Damage,spear.CriticalDamage,end);
                break;
            }
            NoiseSystem.EmitNoise(eye,spear.Loudness,"HuntingWeapon");
            Track(actor,noise:spear.Loudness);
            if(isServer) RpcSpark(spear.netId,actor.GetComponent<NetworkIdentity>().netId,eye,end);
            else spear.Spark(actor,eye,end);
        }

        [ClientRpc]
        void RpcSpark(uint spear,uint actor,Vector3 from,Vector3 to)
        {
            if(NetworkClient.spawned.TryGetValue(spear,out var item) && item &&
                NetworkClient.spawned.TryGetValue(actor,out var owner) && owner)
                item.GetComponent<HuntingWeaponItem>().Spark(owner.gameObject,from,to);
        }

        void Shock(PlayerInventory inv,int slot)
        {
            DeathBackpack best=null;
            float limit=3.5f*3.5f;
            foreach(var bag in FindObjectsByType<DeathBackpack>(FindObjectsSortMode.None))
            {
                float d=(bag.transform.position-inv.transform.position).sqrMagnitude;
                if(bag.CanFieldRevive && d<limit) { limit=d; best=bag; }
            }
            if(!best) { Tell(inv.gameObject,"Stand next to the backpack of the one who died."); return; }
            inv.ServerConsume(slot);
            var at=best.transform.position+Vector3.up*.8f;
            string whom=best.OwnerHealth ? NameOf(best.OwnerHealth.gameObject) : "a friend";
            Sound("defib",at,1,40);
            best.RequestServerFieldRevive(1,28);
            Happens(Tale.Raised,inv.gameObject,whom:whom);
        }

        // --- mushrooms ----------------------------------------------------------------

        // Forest mushrooms grow near the roads again every dawn, but never near the cabin: a cure is a walk.
        void Forage(int day)
        {
            // Enough for one cure a day. Nobody has joined yet when a game is loaded.
            int count=6+2*Mathf.Clamp(Mathf.Max(players.Count,data.crew),1,4);
            for(int i=0;i<count;i++)
            {
                var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Forage,day,i));
                for(int attempt=0;attempt<60;attempt++)
                {
                    var road=Grid.routes[rng.Next(Grid.routes.Length)];
                    if(road.points.Length<3) continue;
                    int j=rng.Next(1,road.points.Length-1);
                    var side=Vector3.Cross(Vector3.up,road.points[j+1]-road.points[j-1]).normalized;
                    var p=road.points[j]+side*((rng.Next(2)*2-1)*(6+(float)rng.NextDouble()*9));
                    float away=Vector3.Distance(p,Home.transform.position);
                    if(!Ground(p,out var floor) || away<CampaignRules.MushroomsFrom ||
                        Physics.CheckSphere(floor+Vector3.up*.55f,.4f,~0,QueryTriggerInteraction.Ignore)) continue;
                    Place($"forage/{day}/{i}","ForestMushroom",floor,1+rng.Next(2));
                    break;
                }
            }
        }
    }
}
