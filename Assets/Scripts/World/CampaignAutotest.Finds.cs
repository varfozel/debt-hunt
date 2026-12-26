using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // Everything that can be found: it lies well, it is as big as a thing one carries, it has a name and a picture of its own, it goes into the
    // pocket and out again, and the workbench pays what was agreed on. A thing without a model is never laid out.
    internal sealed partial class CampaignAutotest
    {
        // The list of NEWPLAN.md, and what was there before it.
        static readonly (string prefab,int price)[] prices=
        {
            ("Loot_Boots",30),("Loot_Kettle",40),("Loot_Brandy",45),("Loot_Lamp",60),("Loot_Antlers",70),("Loot_Radio",75),("Loot_Coins",90),
            ("Loot_Glasses",95),("Loot_Watch",110),("Loot_Camera",130),("Loot_Candlestick",140),("Loot_Samovar",160),("Loot_Violin",190),
            ("Loot_ScrapMetal",50),("Loot_OldTools",85),("Loot_CopperCoil",120),("Loot_SwampArtifact",220),("Loot_MilitaryCase",300),("Loot_GoldBar",420)
        };
        (string prefab,int price)[] Modelled => prices.Where(p=>State.TestPrefabs.ContainsKey(p.prefab)).ToArray();

        IEnumerable<Step> Hoard()
        {
            if(Blind) Quick(); else Slow();
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the clock waits",5,Still());
            if(!Blind) yield return Must("a picture",60,Film(1280,720));
            yield return Do("the table and the names",60,HoardNames());
            foreach(var one in prices)
            {
                var it=one;
                yield return Do(it.prefab,90,HoardThing(it.prefab,it.price));
            }
            yield return Do("one of each, left and entered again",900,HoardAgain());
            yield return Do("leave",300,LeaveIfInside());
        }

        // Every name the places can give out, near the cabin and far from it.
        IEnumerator HoardNames()
        {
            yield return null;
            var names=new Dictionary<string,int>();
            var kinds=(SpotKind[])Enum.GetValues(typeof(SpotKind));
            var dice=new System.Random(5);
            int most=0,least=99;
            foreach(var kind in kinds)
                for(int i=0;i<600;i++)
                {
                    var list=CampaignRules.Finds(kind,dice,i%5*.25f);
                    most=Mathf.Max(most,list.Count);
                    least=Mathf.Min(least,list.Count);
                    foreach(string prefab in list) names[prefab]=names.GetValueOrDefault(prefab)+1;
                }
            Check("a place gives one to three things",least>=1 && most<=CampaignRules.SpotFinds,$"{least} to {most}");
            var known=prices.Select(p=>p.prefab).ToHashSet();
            foreach(string prefab in names.Keys.OrderBy(k=>k,StringComparer.Ordinal))
            {
                bool there=State.TestPrefabs.ContainsKey(prefab);
                if(prefab.StartsWith("Loot_",StringComparison.Ordinal)) Check($"{prefab} is on the price list",known.Contains(prefab),null,false);
                else Check($"{prefab} exists",there,null,false);
                if(!there) Check($"something lies there instead of {prefab}",State.TestPrefabs.ContainsKey(CampaignRules.Stand(prefab)),CampaignRules.Stand(prefab),false);
            }
            var without=prices.Where(p=>!State.TestPrefabs.ContainsKey(p.prefab)).Select(p=>p.prefab).ToArray();
            Measure("finds with a model",prices.Length-without.Length);
            Note($"no model yet: {(without.Length==0 ? "none" : string.Join(", ",without))}");
            foreach(var p in prices) if(!names.ContainsKey(p.prefab)) Note(p.prefab+" is in no small place");
            // What the display says of a thing it does not know is what it says of a mushroom.
            const string stranger="ForestMushroom";
            string word=HudWords.Short(stranger);
            var picture=HudWords.Picture(stranger);
            HudWords.Use(stranger,true,CampaignRules.MushroomsPerBrew,out string use);
            var words=new Dictionary<string,string>();
            foreach(var (prefab,_) in prices)
            {
                string mine=HudWords.Short(prefab);
                English(prefab,mine);
                Check($"{prefab} has a name in the display",mine!=word,mine,false);
                Check($"{prefab} has a picture in the display",HudWords.Picture(prefab)!=picture,HudWords.Picture(prefab),false);
                bool mouse=HudWords.Use(prefab,true,CampaignRules.MushroomsPerBrew,out string says);
                English(prefab,says);
                Check($"{prefab} is not for the stove",says!=use,says,false);
                Check($"{prefab} can be thrown or opened with the mouse",mouse,null,false);
                if(!words.TryAdd(mine,prefab)) Check($"{prefab} has a name of its own",false,$"{words[mine]} is called {mine}, too",false);
            }
        }

        IEnumerator HoardThing(string prefab,int price)
        {
            if(!State.TestPrefabs.TryGetValue(prefab,out var model) || !model) { yield return null; yield break; }
            EmptyPockets();
            Same("the price",model.Value,price);
            Check("it can be sold",model.CanBeSold);
            English(prefab,model.ItemName);
            Check("it has a name",!string.IsNullOrWhiteSpace(model.ItemName),model.ItemName,false);
            // On the floor of the yard, where it is level.
            var floor=Doorstep()+Vector3.ProjectOnPlane(Doorstep()-State.Home.transform.position,Vector3.up).normalized*1.4f;
            if(State.Ground(floor,out var ground)) floor=ground;
            var item=State.TestGive(prefab,floor);
            yield return Wait(1.2f);
            if(!Check("it lies there",item && !item.IsInInventory)) yield break;
            var body=Shape(item);
            Measure(prefab+" is",Mathf.Max(body.size.x,body.size.y,body.size.z)*100,"cm");
            Check("as big as a thing one carries",Mathf.Max(body.size.x,Mathf.Max(body.size.y,body.size.z)) is >.06f and <.75f,body.size);
            float under=body.min.y-floor.y;
            Check("it lies on the ground, not in it and not above it",under is >-.09f and <.06f,FormattableString.Invariant($"{under:0.000} m"));
            var skins=item.GetComponentsInChildren<Renderer>().Where(r=>r.enabled && r is MeshRenderer or SkinnedMeshRenderer).ToArray();
            Check("it can be seen",skins.Length>0 && skins.All(r=>r is SkinnedMeshRenderer || r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && f.sharedMesh.vertexCount>0),skins.Length);
            Check("no material is missing",skins.All(r=>r.sharedMaterials.All(m=>m && m.shader && (Blind || m.shader.isSupported) && !m.shader.name.StartsWith("Hidden/InternalError",StringComparison.Ordinal))),
                string.Join(", ",skins.SelectMany(r=>r.sharedMaterials).Select(m=>m ? m.shader.name : "none").Distinct()));
            Check("the ray of the eye finds it",item.GetComponentsInChildren<Collider>().Any(c=>c.enabled));
            if(!Blind) yield return Shoot("lies_"+prefab,floor+Vector3.up*1.62f+Vector3.ProjectOnPlane(Doorstep()-floor,Vector3.up).normalized*1.5f,body.center,40);
            Check("he can pick it up",Press(item),Why(item));
            yield return Frames(4);
            if(!Check("it is in his hand",item && item.IsInInventory && Pick(prefab) && Bag.SelectedItem==item)) yield break;
            yield return Wait(.6f);
            if(!Blind) { Look(Feet+Me.transform.forward*6+Vector3.up*1.2f); yield return Rest(.8f); yield return Screened("held_"+prefab); }
            // Put down and taken again.
            Bag.DropSelectedItem(true);
            yield return Wait(1.2f);
            if(!Check("he puts it down",item && !item.IsInInventory)) yield break;
            body=Shape(item);
            Need("there is ground under it",State.Ground(item.transform.position+Vector3.up*.3f,out ground));
            Check("it lies where he stands, on the ground",Flat(item.transform.position,Feet)<2.5f && body.min.y-ground.y is >-.12f and <.12f,
                FormattableString.Invariant($"{Flat(item.transform.position,Feet):0.0} m away, {body.min.y-ground.y:0.000} m above it"));
            Need("and takes it again",Press(item),Why(item));
            yield return Frames(3);
            // At the bench.
            var bench=Device(State.Home.Socket("sale"));
            Need("the bench can be used",Reach(bench,out var spot,3)>0,Why(bench));
            Warp(spot.foot);
            Look(spot.aim);
            yield return Rest(.15f);
            yield return Frames(3);
            Need("it is in his hand again",Pick(prefab));
            int factor=State.DoubleToday==prefab ? 2 : 1,money=Bank.CurrentMoney;
            Same("the bench would pay",State.Worth(item),price*factor);
            string ask=Ask(bench);
            Check("and says so",ask.Contains((price*factor).ToString()),ask);
            Use(bench.id);
            yield return Frames(3);
            Same("and pays it",Bank.CurrentMoney-money,price*factor);
            Check("the thing is gone",!item && Count(prefab)==0);
        }

        IEnumerator HoardAgain()
        {
            EmptyPockets();
            var all=Modelled;
            var home=State.Home.transform.position;
            // Round the cabin on the ground, two of them in his pockets.
            for(int i=0;i<all.Length;i++)
            {
                var p=home+Quaternion.Euler(0,i*360f/all.Length,0)*Vector3.forward*9.5f;
                if(State.Ground(p,out var floor)) State.TestGive(all[i].prefab,floor);
            }
            yield return Wait(1);
            Hold(all[0].prefab);
            Hold(all[Mathf.Min(1,all.Length-1)].prefab);
            var before=Snapshot();
            yield return Leave();
            yield return Enter(report.seed,false);
            Day.SetPaused(true);
            var changed=Differences(before,Snapshot());
            Check("everything lies where it lay",changed.Count==0,string.Join("; ",changed));
            foreach(var (prefab,_) in all) Check(prefab+" is there again",State.TestItems.Values.Any(i=>Named(i,prefab)),null,false);
        }
    }
}
