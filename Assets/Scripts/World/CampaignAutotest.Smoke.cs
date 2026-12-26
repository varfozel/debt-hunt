using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DebtHunt.Art;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The first five minutes: menu, forest, a sale, a purchase, out, in again, and the same three times over.
    internal sealed partial class CampaignAutotest
    {
        // What every world has to offer, whatever variant of a place was drawn.
        static readonly (Kind kind,string keys)[] offers=
        {
            (Kind.Base,"sale pay door generator radio stove map collector note/0 note/1 note/2 note/3 note/4 note/5 note/6 note/7 note/8 note/9 note/10 note/11 safe bunk"),
            (Kind.Sawmill,"saw crate/0 crate/1"), (Kind.Radio,"mast"), (Kind.Settlement,"kitchen cart crate/0 crate/1 crate/2 door/0 door/1 door/2 door/3 door/4 door/5 bell"),
            (Kind.Storage,"freight/0 freight/1 freight/2 crate/0 crate/1 crate/2 crate/3 crate/4 crate/5"), (Kind.Danger,"crate/0"),
            (Kind.Lookout,"ladder hatch lamp glass"), (Kind.Camp,"fire"), (Kind.Shelter,"buyer"), (Kind.Truck,"truck"), (Kind.Shed,"axe")
        };
        // Everything the rules put into the world by name.
        static readonly string[] wares={"Loot_ScrapMetal","Loot_OldTools","Loot_CopperCoil","Loot_SwampArtifact","Loot_MilitaryCase","Loot_GoldBar",
            "Loot_Boots","Loot_Kettle","Loot_Brandy","Loot_Lamp","Loot_Antlers","Loot_Radio","Loot_Coins","Loot_Glasses","Loot_Watch","Loot_Camera",
            "Loot_Candlestick","Loot_Samovar","Loot_Violin","ForestMushroom","Canister","Medkit","Flare","HuntingWeapon","Defibrillator","Axe"};

        IEnumerable<Step> Smoke()
        {
            Quick();
            yield return Must("menu",60,MenuIsThere());
            yield return Must("start",900,Enter(report.seed));
            yield return Do("stands in the yard",60,InTheYard());
            yield return Do("every thing is there",30,EverythingIsThere());
            yield return Do("screen and pages",60,Pages());
            yield return Do("every word is English",60,Words());
            yield return Do("home can be used",60,HomeInReach());
            yield return Do("generator",60,Machine());
            yield return Do("first sale, first purchase",120,Trade());
            yield return Do("out of the gate and back",240,Stroll());
            yield return Must("leave and come back",1200,ComeBack());
            yield return Do("three rounds",2400,Rounds(3));
        }

        IEnumerator MenuIsThere()
        {
            yield return Frames(5);
            Need("the session is there",session);
            Check("the player waits in the menu",!session.player.gameObject.activeSelf);
            Check("nothing is running",!session.Playing && !session.Failed,session.Message);
            var names=CoopCatalogue.Load().identities.Select(e=>e.prefab ? e.prefab.name : "(empty)").ToList();
            // A find whose model is not in this build yet is never laid out, something else lies in its place.
            foreach(var ware in wares)
                if(!names.Contains(ware) && prices.Any(p=>p.prefab==ware)) Note($"no model for {ware} in this build");
                else Check("the catalogue has "+ware,names.Contains(ware));
            var world=WorldCampaign.Create(session.Grid.recipe,Home);
            Same("8651 is a world without a condition",world.Condition,WorldCondition.Calm);
        }

        IEnumerator InTheYard()
        {
            yield return Wait(1.5f);
            Check("stands on the ground",Standing(out var why),why);
            float far=Flat(Feet,State.Home.transform.position);
            Check("inside the fence",far<State.Scenery.Ring,$"{far:0.0} m from the cabin, fence at {State.Scenery.Ring:0.0} m");
            Same("day",Day.CurrentDay,1);
            Check("it is daylight",!Day.IsNight);
            Same("two hearts",Body.CurrentHearts,2);
            Same("nothing earned yet",Bank.CurrentMoney,0);
            Same("debt for one",Bank.TargetDebt,CampaignRules.Debt(1));
            Check("the hunt is ready",Hunt && Hunt.Ready);
            Navigable();
            Check("the camera belongs to the player",Eye && Eye.isActiveAndEnabled);
            yield return Walk("to the cabin door",Doorstep(),1.5f);
            yield return Wait(.5f);
            Check("still on the ground",Standing(out why),why);
        }

        // The hunt counts the ways it found. In a built game a mesh nobody may read becomes a solid box, and a house without an inside.
        void Navigable()
        {
            var m=System.Text.RegularExpressions.Regex.Match(bake,@"bake (\d+) ms, (\d+) connected.*door paths (\d+)/(\d+), direct from lair (\d+)/\d+, routed (\d+)/(\d+), cabin (\w+)");
            if(!Check("the hunt tells about its navigation",m.Success,bake)) return;
            Measure("navigation bake",int.Parse(m.Groups[1].Value),"ms");
            Check("places to patrol",int.Parse(m.Groups[2].Value)>=10,m.Groups[2].Value);
            Same("a wolf fits through every door",m.Groups[3].Value,m.Groups[4].Value);
            Same("and finds the way to every door",m.Groups[6].Value,m.Groups[7].Value);
            Same("the cabin with its open door",m.Groups[8].Value,"reachable");
        }

        Vector3 Doorstep()
        {
            var home=State.Home;
            var p=home.transform.TransformPoint(home.entrances[0]);
            return State.Ground(p,out var floor) ? floor : p;
        }

        IEnumerator EverythingIsThere()
        {
            foreach(var (kind,keys) in offers)
            {
                var site=State.SiteOf(kind);
                if(!Check("the forest has: "+CampaignState.PlaceName(kind),site)) continue;
                foreach(var key in keys.Split(' '))
                    if(!State.devices.TryGetValue(site.Socket(key),out var d) || !d) Check($"{CampaignState.PlaceName(kind)} offers {key}",false,site.Socket(key));
            }
            foreach(string id in CampaignState.TrapIds.Append(CampaignState.Crate).Append(CampaignState.Pack)) if(!Device(id)) Check("there is a "+id,false);
            Measure("things to use",State.devices.Count);
            Measure("things to carry",State.TestItems.Count);
            Check("nobody lost a leg of the list",State.devices.Count>=52,State.devices.Count);
            yield break;
        }

        IEnumerator Pages()
        {
            Check("there is a screen",session.GetComponentsInChildren<Canvas>(true).Length>0 ||
                FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Any(m=>m.GetType().Name.StartsWith("CampaignHud",StringComparison.Ordinal)));
            paused=true;
            foreach(var page in new[]{CampaignMenu.Page.Pause,CampaignMenu.Page.Settings,CampaignMenu.Page.Shop,CampaignMenu.Page.Board,CampaignMenu.Page.Journal})
            {
                CampaignMenu.Show(page);
                yield return Frames(3);
                Check($"page {page} opens",CampaignMenu.Open);
                CampaignMenu.Close();
                yield return Frames(3);
                Check($"page {page} closes",!CampaignMenu.Open);
            }
            CampaignMenu.Read(0);
            yield return Frames(3);
            Check("a note opens",CampaignMenu.Open);
            CampaignMenu.Close();
            yield return Frames(3);
            Check("time runs again after the pages",Time.timeScale>0,Time.timeScale);
            Check("the player can move again",Me.IsMovementEnabled);
            paused=false;
        }

        // All texts that can be asked for: rules, notes, things, and what every thing says to every hand.
        IEnumerator Words()
        {
            foreach(NightRule rule in Enum.GetValues(typeof(NightRule))) { English("night",CampaignRules.Title(rule)); English("night",CampaignRules.Warning(rule)); }
            foreach(WorldCondition world in Enum.GetValues(typeof(WorldCondition))) { English("forest",CampaignRules.Title(world)); English("forest",CampaignRules.Note(world)); }
            foreach(var one in CampaignRules.Clauses) { English("clause",CampaignRules.Title(one)); English("clause",CampaignRules.Note(one)); }
            foreach(int trust in new[]{0,3,8,15}) English("trust",CampaignRules.NextTrust(trust));
            foreach(DebtHunt.World.Tale tale in Enum.GetValues(typeof(DebtHunt.World.Tale))) for(int i=0;i<2;i++)
                if(tale!=DebtHunt.World.Tale.None) English("tale",CampaignRules.Tell(tale,i,"Anna","the saw motor","Ben"));
            foreach(Perk perk in Enum.GetValues(typeof(Perk)))
            { English("perk",CampaignRules.Title(perk)); English("perk",CampaignRules.Note(perk)); English("perk",CampaignRules.Source(perk)); }
            foreach(var ware in CampaignRules.Shop) { English("shop",ware.name); English("shop",ware.note); }
            foreach(var note in CampaignNotes.All) { English("note",note.title); English("note",note.text); }
            foreach(Kind kind in Enum.GetValues(typeof(Kind))) English("place",CampaignState.PlaceName(kind));
            Same("notes, the last one lies in the safe",CampaignNotes.All.Length,CampaignState.SafeNote+1);
            EmptyPockets();
            // The find of another day and the traps nobody has laid yet are put away and have nothing to say.
            var things=State.devices.Values.Where(d=>d.action!=WorldDevice.Action.Collector && d.gameObject.activeInHierarchy).ToArray();
            int prompts=0;
            foreach(var ware in wares.Prepend(null))
            {
                if(ware!=null)
                {
                    if(!State.TestPrefabs.TryGetValue(ware,out var model)) continue;
                    English("thing",model.ItemName);
                    English("thing",CampaignState.Name(ware));
                    English("thing",CampaignState.Named(ware));
                    English("prompt of "+ware,model.GetInteractionPrompt());
                    Check(ware+" says something",!string.IsNullOrWhiteSpace(model.GetInteractionPrompt()) && !string.IsNullOrWhiteSpace(model.ItemName));
                    Hold(ware);
                }
                foreach(var d in things)
                {
                    prompts++;
                    if(string.IsNullOrWhiteSpace(Ask(d))) Check($"{d.id} says something to {ware ?? "an empty hand"}",false);
                }
                EmptyPockets();
                yield return null;
            }
            Measure("prompts read",prompts);
            Check("all of it is in English",foreign.Count==0,$"{foreign.Count} texts are not");
        }

        IEnumerator HomeInReach()
        {
            int seen=0;
            foreach(var d in State.devices.Values.Where(d=>d.site && d.site.kind==Kind.Base && d.action is not (WorldDevice.Action.Collector or WorldDevice.Action.Note or WorldDevice.Action.Spot) && d.gameObject.activeInHierarchy).ToArray())
            {
                InReach(d);
                seen++;
                yield return null;
            }
            Check("home was looked at",seen>=7,seen);
        }

        // A prompt that does nothing is worse than none: wherever the text shows, the key has to work.
        bool InReach(WorldDevice d)
        {
            int places=Reach(d,out var spot,3);
            string name=$"{d.id} ({d.name})";
            if(!Check(name+" can be looked at",places>0,d.transform.position)) return false;
            Warp(spot.foot);
            Look(spot.aim);
            return Check(name+" answers where its text shows",State.TestNear(Me.gameObject,d.id),$"from {spot.foot:0.0}, thing at {d.transform.position:0.0}");
        }

        IEnumerator Machine()
        {
            string id=State.Home.Socket("generator");
            Same("the machine is quiet at first",State.On(CampaignState.Power),false);
            Around("start fuel",State.TestFuel,CampaignRules.StartFuel,.01);
            Use(id);
            yield return null;
            Check("the machine runs",State.On(CampaignState.Power));
            float before=State.TestFuel,t=0;
            while(t<12) { t+=Time.deltaTime; yield return null; }
            Around("fuel per second",(before-State.TestFuel)/t,CampaignRules.FuelPerSecond,.02);
            Use(id);
            yield return null;
            Check("and stops",!State.On(CampaignState.Power));
        }

        IEnumerator Trade()
        {
            string bench=State.Home.Socket("sale");
            EmptyPockets();
            Use(bench);
            yield return null;
            Same("an empty bench pays nothing",Bank.CurrentMoney,0);
            Need("tools lie on the porch",State.TestItems.TryGetValue(State.Home.Socket("tools"),out var tools) && tools);
            Need("they can be picked up",Grab("the tools can be picked up",tools));
            yield return null;
            Need("tools are in the hand",Pick("Loot_OldTools"));
            int worth=State.Worth(Bag.SelectedItem);
            Around("price of tools",worth,State.TestPrefabs["Loot_OldTools"].Value,0);
            Use(bench);
            yield return Frames(2);
            Same("sold",Bank.CurrentMoney,worth);
            Same("the hand is empty",Count("Loot_OldTools"),0);

            Use(State.Home.Socket("radio"));
            yield return Frames(2);
            CampaignMenu.Close();
            Check("the radio is near enough to order",State.TestInShop(Me.gameObject));
            int spear=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="HuntingWeapon"),kit=Array.FindIndex(CampaignRules.Shop,w=>w.prefab=="Medkit");
            int items=State.TestItems.Count,since=said.Count,money=Bank.CurrentMoney;
            if(money<State.Price(spear))
            {
                State.Buy(spear,Me.gameObject);
                yield return null;
                Same("too dear stays on the shelf",Bank.CurrentMoney,money);
                Spoke("it says how much is missing",since,(State.Price(spear)-money).ToString());
            }
            if(money<State.Price(kit)) { Bank.AddMoney(State.Price(kit)-money); money=Bank.CurrentMoney; }
            State.Buy(kit,Me.gameObject);
            yield return Frames(2);
            Same("paid",Bank.CurrentMoney,money-State.Price(kit));
            Same("one parcel more",State.TestItems.Count,items+1);
            var parcel=State.TestItems.Values.FirstOrDefault(i=>Named(i,"Medkit"));
            Need("the parcel lies outside",parcel);
            Check("beside the crate",Vector3.Distance(parcel.transform.position,State.Scenery.CratePosition)<2.6f,parcel.transform.position);
            Grab("the parcel can be picked up",parcel);
            yield return null;
            Same("the kit is in the pocket",Count("Medkit"),1);
        }

        IEnumerator Stroll()
        {
            var gate=State.Scenery.Gates[0];
            var outward=gate.rotation*Vector3.forward;
            yield return Walk("out of the gate",gate.position+outward*9,1.5f);
            Check("outside the fence",Flat(Feet,State.Home.transform.position)>State.Scenery.Ring+4);
            yield return Walk("back to the door",Doorstep(),1.5f);
        }

        // A bit of everything that can be saved.
        IEnumerator Clutter()
        {
            Hold("Loot_ScrapMetal");
            Hold("ForestMushroom",2);
            Hold("Loot_CopperCoil");
            Warp(Doorstep()+State.Home.transform.right*3);
            Pick("Loot_CopperCoil");
            Bag.DropSelectedItem();
            yield return Frames(3);
            Use(State.Home.Socket("door"));
            yield return null;
            Use(State.Home.Socket("generator"));
            State.Use(State.Home.Socket("note/0"),Me.gameObject);
            CampaignMenu.Close();
            Pick("Loot_ScrapMetal");
            Me.GetComponent<PlayerFlashlight>().SetOn(true);
            Bank.AddMoney(333);
            Body.TakeDamage(1);
            State.Bitten(Body);
            var crate=State.devices.Values.FirstOrDefault(d=>d.action==WorldDevice.Action.Chest && d.site && d.site.kind==Kind.Sawmill);
            if(crate) Use(crate.id);
            Warp(Doorstep());
            yield return Wait(1);
        }

        IEnumerator ComeBack()
        {
            yield return Clutter();
            var before=Snapshot();
            float yard=Flat(Feet,State.Home.transform.position);
            Check("the clutter is worth saving",before.dropped.Count>1 && before.survivors[0].items.Count>=2,$"{before.dropped.Count} on the ground, {before.survivors[0].items.Count} in the pockets");
            yield return Leave();
            Check("the file is there",System.IO.File.Exists(WorldCampaign.PathFor(report.seed)));
            yield return Enter(report.seed,false);
            var after=Snapshot();
            var changed=Differences(before,after);
            Check("everything is as before",changed.Count==0,string.Join("; ",changed));
            var door=Device(State.Home.Socket("door"));
            Check("the door is still shut",door && !door.opened);
            Check("the machine still runs",State.On(CampaignState.Power));
            Same("one heart left",Body.CurrentHearts,1);
            Same("the bite is still there",State.Bite(Me),1);
            Same("the same thing in the hand",Named(Bag.SelectedItem,"Loot_ScrapMetal"),true);
            yield return Wait(1);
            Check("stands on the ground again",Standing(out var why),why);
        }

        // --- three times round --------------------------------------------------------------------------

        struct Census
        {
            public int objects,meshes,textures,materials,clips,ears,wolves,players,settings; public long memory,managed; public Dictionary<string,(int n,long bytes)> kinds;
            public override string ToString() => $"{objects} objects, {meshes} meshes, {textures} textures, {materials} materials, {clips} clips, "+
                $"{ears} noise listeners, {wolves} wolves, {players} players, {settings} settings listeners, {memory>>20} MB native, {managed>>20} MB managed";
        }

        // The screen and the sound listen to noises, too, so ask who it is.
        static int Ears(Type owner) =>
            ((Delegate)typeof(NoiseSystem).GetField("OnNoiseEmitted",BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static)?.GetValue(null))?
                .GetInvocationList().Count(d=>owner.IsInstanceOfType(d.Target)) ?? 0;

        static int Listeners(Type type,string field) =>
            (type.GetField(field,BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null) as Delegate)?.GetInvocationList().Length ?? 0;

        // Everything Unity keeps, by its kind: how many of them, and how much they hold as far as Unity knows it.
        static Dictionary<string,(int n,long bytes)> Kinds()
        {
            var all=new Dictionary<string,(int n,long bytes)>();
            foreach(var o in Resources.FindObjectsOfTypeAll<UnityEngine.Object>())
            {
                if(!o) continue;
                string kind=o.GetType().Name;
                all.TryGetValue(kind,out var sum);
                all[kind]=(sum.n+1,sum.bytes+Profiler.GetRuntimeMemorySizeLong(o));
            }
            return all;
        }
        static string Grown(Dictionary<string,(int n,long bytes)> a,Dictionary<string,(int n,long bytes)> b)
        {
            var more=b.Select(p=>{ a.TryGetValue(p.Key,out var was); return (kind:p.Key,n:p.Value.n-was.n,bytes:p.Value.bytes-was.bytes); }).Where(g=>g.n!=0 || g.bytes!=0).ToArray();
            return more.Length==0 ? "nothing" : string.Join(", ",more.OrderByDescending(g=>g.bytes).ThenByDescending(g=>g.n).Take(8)
                .Select(g=>FormattableString.Invariant($"{g.n:+0;-0;0} {g.kind} ({g.bytes/1048576.0:+0.0;-0.0;0} MB)")));
        }

        IEnumerator TakeCensus(Action<Census> result)
        {
            yield return Done(Resources.UnloadUnusedAssets());
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            yield return null;
            result(new Census
            {
                kinds=Kinds(),
                objects=FindObjectsByType<GameObject>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length,
                meshes=Resources.FindObjectsOfTypeAll<Mesh>().Length,textures=Resources.FindObjectsOfTypeAll<Texture>().Length,
                materials=Resources.FindObjectsOfTypeAll<Material>().Length,clips=Resources.FindObjectsOfTypeAll<AudioClip>().Length,
                ears=Listeners(typeof(NoiseSystem),"OnNoiseEmitted"),wolves=WerewolfAI.All.Count,players=PlayerHealth.AllPlayers.Count,
                settings=Listeners(typeof(CampaignProfile),"Changed"),
                memory=Profiler.GetTotalAllocatedMemoryLong(),managed=GC.GetTotalMemory(false)
            });
        }
        static IEnumerator Done(AsyncOperation work) { while(!work.isDone) yield return null; }

        static double Most(Census before) => before.memory*1.03+(8<<20);

        IEnumerator Rounds(int count)
        {
            yield return Leave();
            var rounds=new List<Census>();
            for(int i=1;i<=count;i++)
            {
                // Another forest, one that has to grow first. What is left over from it would show in the last count.
                if(i==count) yield return TurnsBack(103);
                yield return Enter(report.seed,false);
                yield return Wait(2);
                Same($"round {i}: two wolves",WerewolfAI.All.Count,2);
                Same($"round {i}: one player",PlayerHealth.AllPlayers.Count,1);
                Same($"round {i}: one ear per wolf",Ears(typeof(WerewolfAI)),2);
                Check($"round {i}: stands",Standing(out var why),why);
                Measure($"round {i} navigation triangles",NavMesh.CalculateTriangulation().indices.Length/3);
                yield return Leave();
                Census c=default;
                yield return TakeCensus(x=>c=x);
                rounds.Add(c);
                Note($"menu after round {i}: {c}");
            }
            var a=rounds[^2];
            var b=rounds[^1];
            // What piles up is more after every round. A block that is kept for a while comes and goes.
            var full=rounds.Take(rounds.Count-1).OrderBy(r=>r.memory).Last();
            // What was still learning a forest when he turned back lets go of it in its own time, on a busy machine after seconds.
            for(int again=0;again<6 && b.memory>Most(full);again++)
            {
                yield return Rest(1);
                yield return TakeCensus(x=>b=x);
                Note($"counted again: {b}");
            }
            Same("no wolf in the menu",b.wolves,0);
            Same("no player in the menu",b.players,0);
            Same("nobody listens in the menu",b.ears,0);
            Check("no objects pile up",b.objects<=a.objects+2,$"{a.objects} then {b.objects}");
            Check("no meshes pile up",b.meshes<=a.meshes+2,$"{a.meshes} then {b.meshes}");
            Check("no textures pile up",b.textures<=a.textures+2,$"{a.textures} then {b.textures}");
            Check("no materials pile up",b.materials<=a.materials+4,$"{a.materials} then {b.materials}");
            Check("no sounds pile up",b.clips<=a.clips+2,$"{a.clips} then {b.clips}");
            Check("no settings listeners pile up",b.settings<=a.settings,$"{a.settings} then {b.settings}");
            Check("memory stays level",b.memory<=Most(full),$"{string.Join(", ",rounds.Select(r=>r.memory>>20))} MB, at last {b.memory>>20} MB");
            var least=rounds.OrderBy(r=>r.memory).First();
            if(rounds.Any(r=>r.memory>Most(least)))
                Note($"more after round {rounds.IndexOf(full)+1} than after round {rounds.IndexOf(least)+1}: {Grown(least.kinds,full.kinds)}. Now: {Grown(least.kinds,b.kinds)}");
            Measure("memory in the menu",b.memory/1048576.0,"MB");
        }
    }
}
