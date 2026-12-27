using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // The backbone: what lies at the big sites, heavy things in the arms, the cart, the wolf's share, and all of it after loading.
    internal sealed partial class CampaignAutotest
    {
        // A build without the models of the heavy goods plays with boxes that bear their names. The same numbers on every machine,
        // so a guest knows them too when he has called this before he comes in.
        static readonly System.Reflection.FieldInfo assetNumber=typeof(Mirror.NetworkIdentity).GetField("_assetId",
            System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        static Transform dummies;
        static readonly Dictionary<string,LootItem> standIns=new();
        internal static void StandIn(Dictionary<string,LootItem> prefabs)
        {
            if(!prefabs.TryGetValue("Loot_MilitaryCase",out var model)) return;
            if(!dummies)
            {
                dummies=new GameObject("Stand-ins").transform;
                dummies.gameObject.SetActive(false);
                DontDestroyOnLoad(dummies.gameObject);
                standIns.Clear();
            }
            var names=CampaignRules.Metals.Concat(CampaignRules.Electrics).Concat(CampaignRules.Fines)
                .Concat(new[]{CampaignRules.Strongbox,"Loot_DrillPress","Loot_SolderSet","Loot_JewelCase"}).ToArray();
            for(int i=0;i<names.Length;i++)
            {
                if(prefabs.ContainsKey(names[i])) continue;
                if(!standIns.TryGetValue(names[i],out var copy) || !copy)
                {
                    copy=Instantiate(model,dummies);
                    copy.name=names[i];
                    if(CampaignRules.Heavy(names[i]) && copy.TryGetComponent<BoxCollider>(out var box)) box.size=new Vector3(.6f,.55f,.5f);
                    standIns[names[i]]=copy;
                }
                uint number=(uint)(0x44480000+i);
                assetNumber.SetValue(copy.GetComponent<Mirror.NetworkIdentity>(),number);
                if(!Mirror.NetworkClient.prefabs.ContainsKey(number)) Mirror.NetworkClient.RegisterPrefab(copy.gameObject);
                prefabs[names[i]]=copy;
            }
        }

        const string Tv="Loot_Television",Clockwork="Loot_Clock";
        WorldDevice Barrow => State.devices.Values.First(d=>d.action==WorldDevice.Action.Cart);
        static bool At(LootItem item) => item && !item.IsInInventory;
        IEnumerable<KeyValuePair<string,LootItem>> Stock => State.TestItems.Where(p=>p.Key.StartsWith(CampaignState.StockKey) && p.Value);

        IEnumerable<Step> Backbone()
        {
            Quick();
            var codes=Argument("-dhcodes",Home+",777,24489").Split(',').Select(int.Parse).ToArray();
            foreach(int code in codes)
            {
                yield return Chapter("forest "+code);
                yield return Must("enter "+code,600,Enter(code));
                yield return Do("what lies where",120,Laid());
            }
            yield return Chapter("by hand");
            yield return Must("enter",600,Enter(Home));
            yield return Do("in the arms",120,InArms());
            yield return Do("death lets it fall",60,LetsFall());
            yield return Do("the cart takes six",200,TakesSix());
            yield return Do("the wolf's share",60,Share());
            yield return Must("save and load",900,Reload());
            yield return Do("a dawn brings nothing back",120,NothingBack());
            yield return Do("a friend brings his pieces",120,FriendsPieces());
            yield return Do("out",120,Leave());
        }

        IEnumerator Laid()
        {
            var ranks=Enumerable.Range(1,4).Select(State.SiteOfRank).ToArray();
            Check("four ranks",ranks.Distinct().Count()==4 && ranks.All(s=>s>0),string.Join(",",ranks));
            Check("sorted by road",ranks.Zip(ranks.Skip(1),(a,b)=>State.Road(a)<=State.Road(b)).All(x=>x),string.Join(", ",ranks.Select(s=>State.Road(s).ToString("0"))));
            int worth=0;
            for(int rank=1;rank<=4;rank++)
            {
                int site=ranks[rank-1];
                foreach(var craft in new[]{Craft.Metal,Craft.Electric,Craft.Fine})
                    Same($"rank {rank}, {craft}",Stock.Count(p=>p.Key.StartsWith(CampaignState.StockKey+site+"/"+craft)),CampaignRules.Pieces(rank,craft,1));
                Same($"machine of rank {rank}",Stock.FirstOrDefault(p=>p.Key==CampaignState.StockKey+site+"/machine").Value?.Prefab,CampaignRules.MachineAt(rank));
                Same($"besides at rank {rank}",Stock.FirstOrDefault(p=>p.Key==CampaignState.StockKey+site+"/also").Value?.Prefab,CampaignRules.AlsoAt(rank));
            }
            worth=Stock.Where(p=>p.Value.Heavy && p.Value.Prefab!=CampaignRules.Strongbox).Sum(p=>CampaignRules.Full(p.Value.Prefab));
            Around("all of it mended",worth,4870,100);
            Same("the strongbox",Stock.Count(p=>p.Value.Prefab==CampaignRules.Strongbox),1);
            Same("one beside the road",Stock.Count(p=>p.Key==CampaignState.StockKey+"road"),1);
            var body=new Vector3(.29f,.2f,.24f);
            var hits=new Collider[16];
            foreach(var (id,item) in Stock.Select(p=>(p.Key,p.Value)))
            {
                if(!item.Heavy) continue;
                int n=Physics.OverlapBoxNonAlloc(item.transform.position+item.transform.up*.05f,body,hits,item.transform.rotation,~0,QueryTriggerInteraction.Ignore);
                var inside=hits.Take(n).Where(c=>c is not TerrainCollider && c.GetComponentInParent<LootItem>()!=item).Select(Whole).ToArray();
                if(inside.Length>0) Check(id+" stands free",false,string.Join(", ",inside)+" at "+item.transform.position.ToString("0.0"),false);
                if(Reach(item,out _)==0) Check(id+" can be lifted",false,Why(item),false);
            }
            // By road, or as near to one as a handcart is dragged.
            float road=Stock.Where(p=>p.Value.Heavy).Max(p=>RoadTo(p.Value.transform.position));
            Measure("farthest piece from a road",road,"m");
            Check("the cart gets near",road<48,road);
            var home=State.Home.transform.position;
            Measure("the one by the road from the cabin",Flat(Stock.First(p=>p.Key==CampaignState.StockKey+"road").Value.transform.position,home),"m");
            Check("no gold lies about",!State.TestItems.Values.Any(i=>i && i.Prefab=="Loot_GoldBar"));
            foreach(var (id,at) in Stock.Select(p=>(p.Key,p.Value.transform.position))) Note($"{id} at {at:0.0}");
            yield break;
        }

        float RoadTo(Vector3 p)
        {
            float best=float.MaxValue;
            foreach(var road in State.Grid.routes)
                for(int i=1;i<road.points.Length;i++)
                {
                    Vector3 a=road.points[i-1],leg=road.points[i]-a;
                    a.y=leg.y=0;
                    var to=new Vector3(p.x,0,p.z)-a;
                    best=Mathf.Min(best,(to-leg*Mathf.Clamp01(Vector3.Dot(to,leg)/Mathf.Max(.01f,leg.sqrMagnitude))).magnitude);
                }
            return best;
        }

        LootItem Lift(string prefab)
        {
            var item=State.TestGive(prefab,Feet+Me.transform.forward*1.2f);
            item.Interact(Me.gameObject);
            Need(prefab+" is in the arms",Bag.Carried==item,Bag.Carried ? Bag.Carried.Prefab : "nothing");
            return item;
        }

        // Open ground in the yard, beside the cart.
        void InYard()
        {
            var cart=State.Scenery.Cart;
            foreach(float z in new[]{.5f,-.6f,1.4f,-1.3f,2.1f}) foreach(float x in new[]{1.9f,-1.9f,2.4f,-2.4f,1.6f,-1.6f})
                if(State.Ground(cart.TransformPoint(x,0,z),out var floor) && CampaignState.Clear(floor,.45f)) { Warp(floor); Look(cart.position+cart.forward*.5f+Vector3.up*.7f); return; }
            Need("room beside the cart",false);
        }

        IEnumerator InArms()
        {
            EmptyPockets();
            InYard();
            var pocket=Hold("Loot_Kettle");
            int slot=Bag.SelectedSlotIndex;
            var tv=Lift(Tv);
            yield return Frames(2);
            Check("they see it on him",Me.Carrying && Bag.SelectedItem==tv);
            Bag.SelectSlot((slot+1)%4);
            Check("no pocket while he holds it",Bag.SelectedItem==tv && Bag.Pocket==slot,Bag.Pocket);
            var second=State.TestGive(Clockwork,Feet+Me.transform.forward*1.2f);
            second.Interact(Me.gameObject);
            Check("only one at a time",Bag.Carried==tv && At(second));
            second.OnSold();
            Me.transform.rotation*=Quaternion.Euler(0,180,0);
            Check("G puts it down",Bag.DropSelectedItem() && !Bag.Carried && At(tv),tv.transform.position);
            yield return Frames(3);
            Check("the arms are free, and stay so",!Me.Carrying && !Bag.SelectedItem && Bag.GetSlot(slot)==pocket);
            Bag.SelectSlot(slot);
            Check("what he chooses is in his hand",Bag.SelectedItem==pocket);
            Check("it lies beside him, not in him",Flat(tv.transform.position,Feet) is >.55f and <2.6f,Flat(tv.transform.position,Feet));
            Check("he can lift it again",Reach(tv,out _)>0,Why(tv));
            tv.OnSold();
            EmptyPockets();
        }

        IEnumerator LetsFall()
        {
            InYard();
            var tv=Lift(Tv);
            var kettle=State.TestHand(Me,"Loot_Kettle");
            var bag=Bag.ExtractAllItems();
            Check("not in the backpack, on the ground",!bag.Contains(tv) && At(tv) && !Bag.Carried,bag.Count);
            Check("the pockets are in it",bag.Contains(kettle),bag.Count);
            foreach(var item in bag) if(item) item.OnSold();
            tv.OnSold();
            yield return Frames(2);
        }

        IEnumerator TakesSix()
        {
            EmptyPockets();
            Same("boards for one",State.CartBoards,6);
            var names=new[]{Tv,Clockwork,"Loot_Generator","Loot_DrillPress",Tv};
            for(int i=0;i<names.Length;i++)
            {
                InYard();
                var item=Lift(names[i]);
                if(i==0) item.mended=CampaignRules.Pack(100,12,0);
                Barrow.Interact(Me.gameObject);
                yield return Frames(2);
                Check(names[i]+" is on the boards",!Bag.Carried && State.CargoCount==i+1,State.CargoBoards);
            }
            Same("six boards taken",State.CargoBoards,6);
            InYard();
            var more=Lift(Clockwork);
            Barrow.Interact(Me.gameObject);
            yield return Frames(2);
            Check("the seventh stays in the arms",Bag.Carried==more && State.CargoCount==5 && !State.CartTaken);
            State.TestLevel("test",0);
            Bag.ServerConsume(PlayerInventory.Arms);
            Same("true size, all shown",State.Scenery.Cart.Cast<Transform>().Count(t=>t.name=="Cargo"),5);
            Around("pace on the road with six",CampaignRules.CartPace(6,true),3.5,.01);
            Around("pace of the empty one",CampaignRules.CartPace(0,true),5,.01);
            Same("a machine is worth nothing to a buyer",State.Price("Loot_DrillPress",0)+State.Price("Loot_SolderSet",0)+State.Price("Loot_JewelCase",0),0);
            Around("off the road",CampaignRules.CartPace(6,false),2,.01);
            Barrow.Interact(Me.gameObject);
            yield return Frames(3);
            Check("he has the shafts",State.CartTaken && State.CartPuller==Me.transform);
            yield return Wait(.4f);                                     // three times a second he feels what is under his feet
            float want=CampaignRules.CartPace(6,State.Scenery.OnRoad(Me.transform.position));
            Check("the load is felt",Mathf.Abs(Me.SpeedMultiplier*Me.WalkSpeed-want)<.05f || Me.SpeedMultiplier*Me.WalkSpeed<want,Me.SpeedMultiplier*Me.WalkSpeed);
            // The first one, the mended one, comes off although it lies at the bottom, and the shafts fall.
            State.Unload(Me.gameObject,0);
            yield return Frames(2);
            Check("into the arms, as it was",Bag.Carried && Bag.Carried.Prefab==Tv && Bag.Carried.mended==CampaignRules.Pack(100,12,0) && State.CargoCount==4,Bag.Carried ? Bag.Carried.mended : -1);
            Check("and the shafts are down",!State.CartTaken);
            State.Unload(Me.gameObject);
            yield return Frames(2);
            Check("no second one into full arms",State.CargoCount==4);
            Barrow.Interact(Me.gameObject);
            yield return Frames(2);
            Same("back on it",State.CargoBoards,6);
            Same("price of a polished one",CampaignRules.Worth(Tv,CampaignRules.Pack(100,12,0)),202);
        }

        IEnumerator Share()
        {
            Check("the cart is inside the fence",State.CartHome);
            string word=Tv+"|"+CampaignRules.Pack(100,12,0);
            Check("the best one is on the cart",State.Best(out var best,out var at,out bool indoors) && best==word && !indoors,best);
            Check("it can be taken",State.Remove(best,at) && State.CargoCount==4 && !State.TestCargo.Contains(word));
            Check("only once",!State.Remove(best,at));
            State.Best(out var next,out _,out _);
            Check("then the next one",next is not null && next!=word && CampaignRules.Raw(CampaignState.Loaded(next,out _))==CampaignRules.Raw(Clockwork),next);
            var den=State.TestHunt.Lair;
            var back=State.Put(word,den);
            Check("it lies beside the bed",At(back) && back.mended==CampaignRules.Pack(100,12,0) && Flat(back.transform.position,den)<4.5f,back ? back.transform.position : Vector3.zero);
            int site=State.SiteAt(back.transform.position);
            yield return Rest(.6f);
            Check("and is counted there",site>0 && State.ValueLeft(site)>=180,State.ValueLeft(site));
            var floor=State.Put(Clockwork,State.Home.transform.position+Vector3.up*.3f);
            Check("one in the cabin is found, too",State.Best(out var inside,out var there,out bool roof) && inside==Clockwork && Flat(there,floor.transform.position)<13,inside);
            Note($"indoors {roof}");
            Check("and gone",State.Remove(Clockwork,floor.transform.position));
            yield return Frames(2);
        }

        IEnumerator Reload()
        {
            InYard();
            var tv=Lift(Tv);
            tv.mended=CampaignRules.Pack(57,0,1);
            int heavy=State.TestItems.Values.Count(i=>i && i.Heavy);
            var a=Snapshot();
            Same("nothing heavy in his pockets",a.survivors.Sum(s=>s.items.Count(i=>CampaignRules.Heavy(i.prefab))),0);
            Same("every piece is in the file",a.dropped.Count(i=>CampaignRules.Heavy(i.prefab)),heavy);
            yield return Enter(Home,false);
            Same("as many after loading",State.TestItems.Values.Count(i=>i && i.Heavy),heavy);
            var again=State.TestItems.Values.Where(i=>i && i.Prefab==Tv && i.mended==CampaignRules.Pack(57,0,1)).ToArray();
            Check("what he carried lies in the yard, once",again.Length==1 && State.Fenced(again[0].transform.position),again.Length);
            var b=Snapshot();
            foreach(var was in a.dropped.Where(i=>CampaignRules.Heavy(i.prefab)))
            {
                var now=b.dropped.Find(i=>i.id==was.id);
                if(now==null || Vector3.Distance(now.position,was.position)>.02f || Mathf.Abs(Mathf.DeltaAngle(now.turn,was.turn))>8 || now.mended!=was.mended)
                    Check(was.id+" is where it was",false,$"{was.position:0.00} {was.turn:0} became {(now==null ? "nothing" : $"{now.position:0.00} {now.turn:0}")}",false);
            }
            Same("the load",State.CargoCount,4);
        }

        IEnumerator NothingBack()
        {
            var gone=Stock.First(p=>p.Key.Contains("/Metal/"));
            string id=gone.Key;
            gone.Value.OnSold();
            int things=State.TestItems.Count(p=>p.Value && !p.Key.StartsWith("forage/"));
            State.GetType().GetMethod("PlacesAtDawn",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(State,new object[]{2});
            yield return Frames(3);
            Check("the sold piece is gone for good",!State.TestItems.ContainsKey(id));
            Same("no more things than before",State.TestItems.Count(p=>p.Value && !p.Key.StartsWith("forage/")),things);
            var home=State.Home.transform.position;
            Check("mushrooms only far out",State.TestItems.Where(p=>p.Key.StartsWith("forage/") && p.Value).All(p=>Vector3.Distance(p.Value.transform.position,home)>195));
        }

        IEnumerator FriendsPieces()
        {
            int before=Stock.Count(p=>p.Value.Heavy);
            State.Crew(2);
            // The places are looked for in slices of every frame, and that takes real time, however fast the clock of the test runs.
            yield return Soon("his pieces come",60,()=>Stock.Count(p=>p.Value.Heavy)>before,()=>Stock.Count(p=>p.Value.Heavy));
            int want=0;
            for(int rank=1;rank<=4;rank++) foreach(var craft in new[]{Craft.Metal,Craft.Electric,Craft.Fine})
                want+=CampaignRules.Pieces(rank,craft,2)-CampaignRules.Pieces(rank,craft,1);
            Same("half as many again",Stock.Count(p=>p.Value.Heavy)-before,want);
            Same("boards for two",State.CartBoards,8);
        }

        // --- two of them ------------------------------------------------------------------------------------------

        // Before he comes in: what the host sends must have a body here.
        static void StandIns()
        {
            var known=new Dictionary<string,LootItem>();
            foreach(var entry in DebtHunt.Art.CoopCatalogue.Load().identities)
                if(entry.prefab.TryGetComponent<LootItem>(out var loot)) known[entry.prefab.name]=loot;
            StandIn(known);
        }

        string Hoarded() => string.Join(";",LootItem.All.Where(i=>i && i.Heavy && !i.IsInInventory).Select(i=>i.netId+" "+i.Prefab+" "+i.mended).OrderBy(t=>t,System.StringComparer.Ordinal));
        string Ranked() => string.Join(";",Enumerable.Range(1,5).Select(s=>$"{State.Rank(s)} {State.PiecesLeft(s)} {State.ValueLeft(s)}"));

        IEnumerator HostGoods()
        {
            EmptyPockets();
            InYard();
            foreach(var name in new[]{Clockwork,Tv})
            {
                var item=Lift(name);
                item.mended=CampaignRules.Pack(100,name==Tv ? 5 : 0,0);
                Barrow.Interact(Me.gameObject);
                yield return Rest(.7f);
            }
            Lift("Loot_Generator");
            yield return Rest(1);
            Flag("goods-told",Hoarded()+"#"+Ranked()+"#"+State.Word("cart"));
            yield return Meet("goods-same",60);
            yield return Soon("the friend has it in his arms",30,()=>Friend.GetComponent<PlayerInventory>().Carried is LootItem tv && tv.Prefab==Tv && tv.mended==CampaignRules.Pack(100,5,0));
            yield return Rest(.5f);
            Check("and it is seen",Friend.GetComponent<PlayerController>().Carrying && Friend.GetComponent<NetworkPlayerSetup>().Shown);
            Flag("goods-seen");
            yield return Meet("goods-down",60);
            Check("he has put it down",!Friend.GetComponent<PlayerInventory>().Carried && !Friend.GetComponent<PlayerController>().Carrying);
            Check("the host knows that his hands are empty",Friend.GetComponent<PlayerInventory>().Stowed);
            Flag("goods-free");
            yield return Meet("goods-chosen",60);
            yield return Soon("the host sees him choose",5,()=>!Friend.GetComponent<PlayerInventory>().Stowed);
            Flag("goods-away");
            yield return Meet("goods-stowed",60);
            yield return Soon("the host sees his hands empty again",5,()=>Friend.GetComponent<PlayerInventory>().Stowed);
            Bag.ServerConsume(PlayerInventory.Arms);
            InYard();
            Barrow.Interact(Me.gameObject);
            yield return Soon("he has the shafts",10,()=>State.CartTaken && State.CartPuller==Me.transform);
            Flag("goods-pull");
            yield return Meet("goods-behind",60);
            bool helped=false;
            for(double end=Real+6;Real<end && !helped;)
            {
                var way=Vector3.ProjectOnPlane(-State.Scenery.Cart.forward,Vector3.up).normalized;
                if(Hull.enabled) Hull.Move((way*1.5f+Vector3.down*3)*Time.deltaTime);
                helped=State.CartPushed;
                yield return null;
            }
            Check("a friend behind it pushes",helped);
            State.Use(Barrow.id,Me.gameObject);
            Flag("goods-end");
        }

        IEnumerator GuestGoods()
        {
            EmptyPockets();
            string told=null;
            yield return Meet("goods-told",90,t=>told=t);
            yield return Rest(1);
            var parts=told.Split('#');
            Same("all heavy pieces, as they are",Hoarded(),parts[0]);
            Same("the same ranks, pieces and values",Ranked(),parts[1]);
            Same("the same load",State.Word("cart"),parts[2]);
            Check("the friend carries something",Friend.GetComponent<PlayerController>().Carrying);
            Flag("goods-same");
            InYard();
            yield return Rest(1);
            State.Unload(Me.gameObject,State.CargoCount-1);
            yield return Soon("into his arms",15,()=>Bag.Carried && Bag.Carried.Prefab==Tv,()=>Bag.Carried ? Bag.Carried.Prefab : "nothing");
            Check("no pocket is reached",Me.Carrying && Bag.SelectedItem==Bag.Carried);
            yield return Meet("goods-seen",60);
            Bag.DropSelectedItem();
            yield return Soon("put down",15,()=>!Bag.Carried && !Me.Carrying);
            yield return Rest(.5f);
            Check("his hands are empty",Bag.Stowed && !Bag.SelectedItem);
            Flag("goods-down");
            yield return Meet("goods-free",60);
            Bag.SelectSlot(1);
            Check("he chooses",!Bag.Stowed);
            Flag("goods-chosen");
            yield return Meet("goods-away",60);
            Bag.Stow();
            Flag("goods-stowed");
            yield return Meet("goods-pull",60);
            Flag("goods-behind");
            for(double from=Real;Real<from+7 && Me && (Real<from+1 || session.Playing && State && State.CartTaken);)
            {
                if(State.Ground(State.Scenery.Cart.TransformPoint(0,0,1.9f),out var floor)) Warp(floor);
                yield return null;
            }
            yield return Meet("goods-end",60);
        }
    }
}
