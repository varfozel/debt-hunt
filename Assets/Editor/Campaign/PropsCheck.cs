using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DebtHunt.EditorTools
{
    // Looks at the nine props of the mechanics (trap, safe, bell ...) after the import and before a build: -dhsteps PropsCheck.Make
    // Throws with the whole list when a prop would be seen broken. What is only odd goes into the log.
    // The table is written by work/kit2/source/check_cs.py: the numbers with which the shapes were built.
    public static class PropsCheck
    {
        const string Home="Assets/Campaign/Props/",Item="Assets/Prefabs/Loot/Trap.prefab",Model="Assets/Prefabs/Loot/Axe.prefab";
        const string Catalogue="Assets/Art/VisualPrototype/Resources/BorealCoop.asset";

        // The prop, its child (nothing: the body), the pivot of the child and the space that its first tier fills, both seen from the root, triangles.
        static readonly (string prop,string part,Vector3 pivot,Vector3 min,Vector3 max,int tris)[] built=
        {
            ("DH_BEAR_TRAP_V01","Open",new(0,0,0),new(-.4129f,-.0007f,-.2625f),new(.3478f,.0767f,.2516f),3641),
            ("DH_BEAR_TRAP_V01","Shut",new(0,0,0),new(-.4129f,-.0007f,-.2626f),new(.3478f,.2444f,.4054f),3673),
            ("DH_SAFE_V01","",new(0,0,0),new(-.278f,0,-.254f),new(.278f,.7f,.253f),618),
            ("DH_SAFE_V01","Door",new(-.212f,0,-.262f),new(-.2231f,.1f,-.2812f),new(.208f,.635f,-.1892f),1094),
            ("DH_SAFE_V01","Handle",new(0,.305f,-.264f),new(-.0785f,.2758f,-.303f),new(.0785f,.3342f,-.2575f),490),
            ("DH_SAFE_V01","Wheel1",new(-.0435f,.438f,-.2615f),new(-.0533f,.414f,-.2843f),new(-.0337f,.462f,-.2387f),100),
            ("DH_SAFE_V01","Wheel2",new(-.0145f,.438f,-.2615f),new(-.0243f,.414f,-.2843f),new(-.0047f,.462f,-.2387f),100),
            ("DH_SAFE_V01","Wheel3",new(.0145f,.438f,-.2615f),new(.0047f,.414f,-.2843f),new(.0243f,.462f,-.2387f),100),
            ("DH_SAFE_V01","Wheel4",new(.0435f,.438f,-.2615f),new(.0337f,.414f,-.2843f),new(.0533f,.462f,-.2387f),100),
            ("DH_BELL_V01","",new(0,0,0),new(-.339f,-.3212f,-.3778f),new(.7827f,2.7452f,.3786f),2047),
            ("DH_BELL_V01","Bell",new(.42f,2.236f,0),new(.2838f,1.935f,-.1919f),new(.5562f,2.2523f,.1362f),1166),
            ("DH_BELL_V01","Clapper",new(.42f,2.14f,0),new(.3918f,1.891f,-.0295f),new(.45f,2.142f,.0295f),180),
            ("DH_BELL_V01","Rope",new(.42f,2.224f,-.176f),new(.3726f,1.1047f,-.237f),new(.4924f,2.2247f,-.151f),454),
            ("DH_BELL_V01","Sign",new(.004f,1.545f,-.08f),new(-.2083f,1.4334f,-.1028f),new(.2182f,1.6554f,-.081f),110),
            ("DH_BINOCULARS_V01","",new(0,0,0),new(-.225f,-.0004f,-.225f),new(.225f,.899f,.225f),748),
            ("DH_BINOCULARS_V01","Head",new(0,.9f,0),new(-.1395f,.8975f,-.0322f),new(.1395f,1.0921f,.0322f),540),
            ("DH_BINOCULARS_V01","Tubes",new(0,1.068f,0),new(-.111f,1.0232f,-.122f),new(.111f,1.1128f,.1725f),2556),
            ("DH_CRATE_LOST_V01","",new(0,0,0),new(-.5328f,-.0851f,-.5821f),new(.6764f,.5968f,.314f),3078),
            ("DH_CRATE_LOST_V01","Lid",new(.0227f,.5731f,.2316f),new(-.4356f,.4888f,-.3767f),new(.4768f,.6472f,.242f),516),
            ("DH_PACK_DEAD_V01","",new(0,0,0),new(-.6346f,-.0202f,-.4129f),new(.6421f,.3487f,.347f),4105),
            ("DH_PACK_DEAD_V01","Full",new(-.0172f,.2557f,.0405f),new(-.1392f,-.0014f,-.2921f),new(.1855f,.4345f,.1328f),652),
            ("DH_BRACES_V01","",new(0,0,0),new(-.7288f,.1952f,-.0289f),new(.718f,2.0817f,.053f),1285),
            ("DH_TINS_V01","",new(0,0,0),new(-1.5002f,-.3537f,-.073f),new(1.5002f,.0034f,.0537f),3408),
            ("DH_YARD_LIGHT_V01","",new(0,0,0),new(-.2068f,-.176f,-.1977f),new(.2068f,.1815f,.164f),1970),
            ("DH_YARD_LIGHT_V01","Glass",new(0,0,.1f),new(-.1605f,-.1605f,.098f),new(.1605f,.1605f,.1145f),120),
            ("DH_TORCH_ANGLE","",new(0,0,0),new(-.0266f,-.1883f,-.0614f),new(.0266f,.0267f,.0018f),3184),
            ("DH_TORCH_ANGLE","Glass",new(0,0,0),new(-.0219f,-.0219f,-.016f),new(.0219f,.0219f,-.0022f),243),
            ("Assets/Art/Production/Variants/DH_HANDCART_V01","",new(0,0,0),new(-.7050f,-.0150f,-1.3225f),new(.7050f,1.1820f,1.3172f),8532),
            ("Assets/Art/Production/Variants/DH_HANDCART_V01","WheelL",new(-.6113f,.5f,.3943f),new(-.7243f,.0004f,-.1053f),new(-.5228f,.9996f,.8939f),2940),
            ("Assets/Art/Production/Variants/DH_HANDCART_V01","WheelR",new(.6113f,.5f,.3943f),new(.5228f,0,-.1057f),new(.7243f,1,.8943f),2940),
            ("Assets/Art/Production/Variants/DH_KIT_MILL_SAW_V01","",new(0,0,0),new(-1.45f,0,-.6125f),new(1.45f,1.5173f,.6125f),4886),
            ("Assets/Art/Production/Variants/DH_KIT_MILL_SAW_V01","Blade",new(0,.9587f,.0225f),new(-.49f,.4694f,-.5575f),new(.49f,1.448f,.4425f),632),
            ("Assets/Art/Production/Variants/DH_LOG_CARRIAGE_V01","",new(0,0,0),new(-1.3f,0,-.47f),new(1.3f,.1405f,.47f),256),
            ("Assets/Art/Production/Variants/DH_LOG_CARRIAGE_V01","Axle1",new(-.85f,.2205f,0),new(-.96f,.1104f,-.36f),new(-.74f,.3311f,.36f),348),
            ("Assets/Art/Production/Variants/DH_LOG_CARRIAGE_V01","Axle2",new(.85f,.2205f,0),new(.74f,.1104f,-.36f),new(.96f,.3311f,.36f),348),
            ("Assets/Art/Production/Variants/DH_LOG_CARRIAGE_V01","Carriage",new(0,0,0),new(-1.29f,.3211f,-.403f),new(1.29f,.82f,.403f),1056),
            ("Assets/Art/Production/Variants/DH_AXE_V01","",new(0,0,0),new(-.096f,0,-.0181f),new(.1098f,.7085f,.0181f),1462),
            ("Assets/Art/Production/Variants/DH_SPLIT_FENCE_V01","",new(0,0,0),new(-1.2312f,-.3014f,-.1394f),new(1.2309f,1.2204f,.1159f),2970),
            ("Assets/Art/Production/Variants/DH_SPLIT_FENCE_V02","",new(0,0,0),new(-1.2337f,-.3016f,-.1358f),new(1.2279f,1.2165f,.1133f),2730),
            ("Assets/Art/Production/Variants/DH_SPLIT_FENCE_V03","",new(0,0,0),new(-1.2273f,-.3008f,-.1417f),new(1.2322f,1.1321f,.1132f),2836),
            ("Assets/Art/Production/Variants/DH_BASE_GENERATOR_V01","",new(0,0,0),new(-.925f,0,-.625f),new(.925f,1.65f,.625f),1676),
            ("Assets/Art/Production/Variants/DH_BASE_GENERATOR_V01","Fan",new(-.782f,.6868f,.06f),new(-.7983f,.3926f,-.2096f),new(-.7657f,.9815f,.3294f),72),
            ("Assets/Art/Production/Variants/DH_FOREST_MUSHROOM_V01","",new(0,0,0),new(-.1826f,-.0223f,-.1308f),new(.188f,.1443f,.153f),3730),
            ("Assets/Art/Production/Variants/DH_SWAMP_MUSHROOM_V01","",new(0,0,0),new(-.1687f,-.0223f,-.1279f),new(.1615f,.1698f,.1522f),4003),
            ("Assets/Art/Production/Variants/DH_BOOT_PAIR_V02","",new(0,0,0),new(-.205f,0,-.1719f),new(.2623f,.3063f,.19f),2990),
            ("Assets/Art/Production/Variants/DH_FIRE_RING_V01","",new(0,0,0),new(-.68f,-.0462f,-.68f),new(.68f,.4677f,.68f),3591),
            ("Assets/Art/Production/Variants/DH_FIRE_RING_V02","",new(0,0,0),new(-.68f,-.046f,-.68f),new(.68f,.1359f,.68f),3425),
            ("Assets/Art/Production/Variants/DH_STORM_LAMP_V01","",new(0,0,0),new(-.0855f,0,-.085f),new(.0855f,.414f,.085f),2740),
            ("Assets/Art/Production/Variants/DH_RATIONS_V01","",new(0,0,0),new(-.1651f,-.0020f,-.1131f),new(.1648f,.2050f,.1095f),2960),
            ("Assets/Art/Production/Variants/DH_RATIONS_V02","",new(0,0,0),new(-.1690f,-.0007f,-.1187f),new(.1690f,.2050f,.1187f),3518),
            ("Assets/Prefabs/Loot/Loot_Generator","Visual",new(0,0,0),new(-0.3271f,-0.2309f,-0.2256f),new(0.3271f,0.2309f,0.2256f),4800),
            ("Assets/Prefabs/Loot/Loot_ToolChest","Visual",new(0,0,0),new(-0.3187f,-0.1919f,-0.1599f),new(0.3187f,0.1919f,0.1599f),3799),
            ("Assets/Prefabs/Loot/Loot_Pump","Visual",new(0,0,0),new(-0.3315f,-0.2187f,-0.1714f),new(0.3315f,0.2187f,0.1714f),4999),
            ("Assets/Prefabs/Loot/Loot_Television","Visual",new(0,0,0),new(-0.2700f,-0.2056f,-0.2119f),new(0.2700f,0.2056f,0.2119f),1799),
            ("Assets/Prefabs/Loot/Loot_Stove","Visual",new(0,0,0),new(-0.2010f,-0.3435f,-0.2591f),new(0.2010f,0.3435f,0.2591f),3799),
            ("Assets/Prefabs/Loot/Loot_Projector","Visual",new(0,0,0),new(-0.3136f,-0.2767f,-0.1686f),new(0.3136f,0.2767f,0.1686f),4799),
            ("Assets/Prefabs/Loot/Loot_Register","Visual",new(0,0,0),new(-0.2702f,-0.2796f,-0.2044f),new(0.2702f,0.2796f,0.2044f),4802),
            ("Assets/Prefabs/Loot/Loot_Clock","Visual",new(0,0,0),new(-0.2315f,-0.2885f,-0.1520f),new(0.2315f,0.2885f,0.1520f),4299),
            ("Assets/Prefabs/Loot/Loot_Bust","Visual",new(0,0,0),new(-0.1564f,-0.2962f,-0.1723f),new(0.1564f,0.2962f,0.1723f),4499),
            ("Assets/Prefabs/Loot/Loot_Strongbox","Visual",new(0,0,0),new(-0.3890f,-0.2513f,-0.2110f),new(0.3890f,0.2513f,0.2110f),5000),
            ("DH_BENCH_PRESS","",new(0,0,0),new(-.15f,0,-.2462f),new(.1604f,.8003f,.395f),5728),
            ("DH_BENCH_SOLDER","",new(0,0,0),new(-.1347f,-.0047f,-.2869f),new(.1735f,.1782f,.0564f),5131),
            ("DH_BENCH_JEWEL","",new(0,0,0),new(-.1455f,-.0001f,-.298f),new(.1397f,.2985f,.0918f),7178),
            ("DH_PARTS_TIN_0","",new(0,0,0),new(-.1043f,0,-.0693f),new(.1043f,.0576f,.0693f),648),
            ("DH_PARTS_TIN_1","",new(0,0,0),new(-.1043f,0,-.0693f),new(.1043f,.0576f,.0693f),7108),
            ("DH_PARTS_TIN_2","",new(0,0,0),new(-.1284f,0,-.0722f),new(.1103f,.0716f,.0704f),6062),
            ("DH_BENCH_WRECK","",new(0,0,0),new(-.5199f,-.0209f,-.4338f),new(.6599f,.0938f,.1875f),9620),
            ("DH_LAMP_HOOK","",new(0,0,0),new(-.017f,-.03f,-.1333f),new(.017f,.12f,0),538),
            ("DH_FUEL_LINE","",new(0,0,0),new(.3156f,-.0025f,-.818f),new(.7965f,1.078f,-.441f),1744),
            ("DH_FUEL_LINE_BITTEN","",new(0,0,0),new(.1909f,-.0098f,-1.0291f),new(.8264f,1.078f,-.441f),3008),
            ("Assets/Prefabs/Loot/Loot_DrillPress","Visual",new(0,0,0),new(-0.1435f,-0.3900f,-0.2995f),new(0.1435f,0.3900f,0.2995f),4554),
            ("Assets/Prefabs/Loot/Loot_SolderSet","Visual",new(0,0,0),new(-0.1350f,-0.1110f,-0.0740f),new(0.1350f,0.1110f,0.0740f),4155),
            ("Assets/Prefabs/Loot/Loot_JewelCase","Visual",new(0,0,0),new(-0.1395f,-0.1090f,-0.0845f),new(0.1395f,0.1090f,0.0845f),3846),
        };

        static readonly (string slot,string word,bool color)[] slots=
        {
            ("_BaseMap",null,true),("_BumpMap","_NORMALMAP",false),("_MetallicGlossMap","_METALLICSPECGLOSSMAP",false),("_OcclusionMap","_OCCLUSIONMAP",false)
        };

        static List<string> bad,odd;

        public static void Make()
        {
            bad=new List<string>();
            odd=new List<string>();
            int seen=0;
            foreach(var parts in built.GroupBy(b=>b.prop))
            {
                string path=(parts.Key.Contains('/') ? "" : Home)+parts.Key+".prefab";
                if(!File.Exists(path)) { odd.Add(parts.Key+" is not there yet"); continue; }
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab) { bad.Add(parts.Key+" does not load"); continue; }
                seen++;
                Scripts(prefab);
                Looks(prefab);
                Tiers(prefab);
                foreach(var b in parts) Stands(prefab,b);
                if(parts.Key.StartsWith("Assets/Prefabs/Loot/",StringComparison.Ordinal))
                {
                    if(!prefab.GetComponent<LootItem>()) bad.Add(parts.Key+": no LootItem");
                    if(!prefab.GetComponent<BoxCollider>()) bad.Add(parts.Key+": no collider");
                    if(!prefab.GetComponent<Mirror.NetworkIdentity>()) bad.Add(parts.Key+": no NetworkIdentity");
                }
                else if(prefab.GetComponentsInChildren<Collider>(true).Length>0) odd.Add(parts.Key+" has colliders of its own, the scenery adds others");
            }
            if(File.Exists(Item)) Loot(); else odd.Add(Item+" is not there yet");
            if(odd.Count>0) Debug.LogWarning("[props] odd:\n"+string.Join("\n",odd));
            if(bad.Count>0) throw new Exception($"{bad.Count} faults in the props:\n"+string.Join("\n",bad));
            Debug.Log($"[props] {seen} props and the bear trap for the pocket are whole");
        }

        static void Scripts(GameObject prefab)
        {
            foreach(var t in prefab.GetComponentsInChildren<Transform>(true))
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0) bad.Add($"{prefab.name}/{t.name}: a script is missing");
        }

        // Every renderer has a mesh, a material with a working shader, and pictures that were imported as what they are.
        static void Looks(GameObject prefab)
        {
            foreach(var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name=prefab.name+"/"+Way(r.transform,prefab.transform);
                var mesh=r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if(!mesh || mesh.vertexCount==0) { bad.Add(name+": no mesh"); continue; }
                if(r.sharedMaterials.Length!=mesh.subMeshCount) odd.Add($"{name}: {r.sharedMaterials.Length} materials for {mesh.subMeshCount} parts of the mesh");
                foreach(var m in r.sharedMaterials)
                {
                    if(!m) { bad.Add(name+": no material"); continue; }
                    if(!m.shader || m.shader.name.Contains("InternalError")) { bad.Add($"{name}: the shader of {m.name} does not work"); continue; }
                    foreach(var (slot,word,color) in slots)
                    {
                        if(!m.HasProperty(slot)) { odd.Add($"{m.name}: no {slot} in {m.shader.name}"); continue; }
                        var t=m.GetTexture(slot);
                        if(!t) { (m.renderQueue>=3000 ? odd : bad).Add($"{m.name}: {slot} is empty"); continue; }
                        if(word!=null && !m.IsKeywordEnabled(word)) bad.Add($"{m.name}: {word} is off, {t.name} is not seen");
                        if(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) is not TextureImporter i) { odd.Add($"{m.name}: {t.name} is not a picture file"); continue; }
                        if(slot=="_BumpMap" ? i.textureType!=TextureImporterType.NormalMap : i.sRGBTexture!=color)
                            bad.Add($"{t.name}: wrong import ({i.textureType}, sRGB {i.sRGBTexture})");
                        if(!i.mipmapEnabled) odd.Add(t.name+": no mip levels, it will flicker far away");
                    }
                    if(m.name.EndsWith("_GLASS") && !m.IsKeywordEnabled("_EMISSION")) bad.Add(m.name+": cannot glow");
                }
            }
        }

        static void Tiers(GameObject prefab)
        {
            var groups=prefab.GetComponentsInChildren<LODGroup>(true);
            if(groups.Length==0) { bad.Add(prefab.name+": no LODGroup"); return; }
            var held=new HashSet<Renderer>();
            foreach(var g in groups)
            {
                var lods=g.GetLODs();
                float last=2;
                for(int i=0;i<lods.Length;i++)
                {
                    if(lods[i].renderers.Length==0 || lods[i].renderers.Any(r=>!r)) bad.Add($"{prefab.name}/{g.name}: tier {i} holds nothing or a lost renderer");
                    if(lods[i].screenRelativeTransitionHeight>=last) bad.Add($"{prefab.name}/{g.name}: tier {i} does not begin after the one before");
                    last=lods[i].screenRelativeTransitionHeight;
                    foreach(var r in lods[i].renderers) if(r) held.Add(r);
                }
                if(lods.Length<2) odd.Add($"{prefab.name}/{g.name}: only {lods.Length} tier");
            }
            // One that belongs to no tier is drawn at every distance, over the others.
            foreach(var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                if(!held.Contains(r)) bad.Add($"{prefab.name}/{Way(r.transform,prefab.transform)}: belongs to no tier");
        }

        // The child has its name, its hinge is where it was built, and the shape neither lies on its side nor has another size.
        static void Stands(GameObject prefab,(string prop,string part,Vector3 pivot,Vector3 min,Vector3 max,int tris) b)
        {
            var root=prefab.transform;
            var part=b.part=="" ? root : prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t!=root && t.name==b.part);
            string name=b.prop+(b.part=="" ? "" : "/"+b.part);
            if(!part) { bad.Add(name+" is missing"); return; }
            var at=root.InverseTransformPoint(part.position);
            if((at-b.pivot).magnitude>.004f) bad.Add($"{name}: hinge at {at:F3} instead of {b.pivot:F3}");
            // A tier of several materials is several children: Tier0_bits, Tier0_press ...
            var box=new Bounds();
            int tris=0;
            foreach(Transform first in part)
            {
                if(first.name!="Tier0" && !first.name.StartsWith("Tier0_",StringComparison.Ordinal)) continue;
                var mesh=first.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if(!mesh) continue;
                var space=Space(mesh.bounds,first,root);
                if(tris==0) box=space; else box.Encapsulate(space);
                tris+=(int)(mesh.GetIndexCount(0)/3);
            }
            if(tris==0) { bad.Add(name+": no first tier"); return; }
            if((box.min-b.min).magnitude>.006f || (box.max-b.max).magnitude>.006f) bad.Add($"{name}: fills {box.min:F3} to {box.max:F3} instead of {b.min:F3} to {b.max:F3}");
            if(tris!=b.tris) odd.Add($"{name}: {tris} triangles instead of {b.tris}");
        }

        static void Loot()
        {
            var item=AssetDatabase.LoadAssetAtPath<GameObject>(Item);
            var axe=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if(!item) { bad.Add("Trap.prefab does not load"); return; }
            Scripts(item);
            Looks(item);
            var loot=item.GetComponent<TrapItem>();
            if(!loot) bad.Add("Trap.prefab: no TrapItem");
            else
            {
                var s=new SerializedObject(loot);
                string called=s.FindProperty("itemName")?.stringValue;
                if(called!="Bear trap") bad.Add($"Trap.prefab: itemName is \"{called}\"");
                if(loot.CanBeSold) bad.Add("Trap.prefab: can be sold");
            }
            if(axe)
            {
                // Built like the axe, only with its own script.
                var a=axe.GetComponents<Component>().Where(c=>c && c is not LootItem).Select(c=>c.GetType().Name).OrderBy(n=>n);
                var b=item.GetComponents<Component>().Where(c=>c && c is not LootItem).Select(c=>c.GetType().Name).OrderBy(n=>n);
                if(!a.SequenceEqual(b)) bad.Add($"Trap.prefab: {string.Join(" ",b)} on the root, the axe has {string.Join(" ",a)}");
                if(item.layer!=axe.layer || !item.CompareTag(axe.tag)) bad.Add("Trap.prefab: other layer or tag than the axe");
            }
            var hull=item.GetComponent<BoxCollider>();
            var filters=item.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh).ToArray();
            if(!hull || hull.isTrigger) bad.Add("Trap.prefab: no solid box collider");
            else if(filters.Length>0)
            {
                var look=Space(filters[0].sharedMesh.bounds,filters[0].transform,item.transform);
                foreach(var f in filters) look.Encapsulate(Space(f.sharedMesh.bounds,f.transform,item.transform));
                var box=new Bounds(hull.center,hull.size);
                if((box.center-look.center).magnitude>.03f || (box.size-look.size).magnitude>.05f) bad.Add($"Trap.prefab: collider {box.size:F3} at {box.center:F3}, shape {look.size:F3} at {look.center:F3}");
            }
            if(!AssetDatabase.GetDependencies(Catalogue,false).Contains(Item)) bad.Add("BorealCoop.asset does not list Trap.prefab, players who join would not see it");
        }

        static Bounds Space(Bounds b,Transform from,Transform to)
        {
            var m=to.worldToLocalMatrix*from.localToWorldMatrix;
            var box=new Bounds(m.MultiplyPoint3x4(b.center),Vector3.zero);
            for(int i=0;i<8;i++)
                box.Encapsulate(m.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)*2-1,(i&2)-1,(i&4)/2-1))));
            return box;
        }

        static string Way(Transform t,Transform root)
        {
            string way=t.name;
            while((t=t.parent) && t!=root) way=t.name+"/"+way;
            return way;
        }
    }
}
