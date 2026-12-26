using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DebtHunt.Art;
using Mirror;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.EditorTools
{
    // The finds of the forest as things that can be picked up, carried and sold: Assets/Prefabs/Loot/Loot_<Name>.prefab, entered in the catalogue of the network.
    //   -executeMethod DebtHunt.EditorTools.CampaignIntake.Run -dhsteps FindsImport.Make
    // Can be repeated. A find whose model is not there yet is left out, the game does not lay it out then.
    // Shapes and pictures of new models lie in Assets/Campaign/Props/Finds/<Name>, tools/finds.py brings them there.
    public static class FindsImport
    {
        const string Home="Assets/Campaign/Props/Finds/",Goods="Assets/Prefabs/Loot/",Old="Assets/Art/Production/Variants/",Props="Assets/Campaign/Props/";
        const string Catalogue="Assets/Art/VisualPrototype/Resources/BorealCoop.asset";
        const string Matt=Props+"DH_BINOCULARS/DH_BINOCULARS",Bright=Props+"DH_YARD_LIGHT/DH_YARD_LIGHT";

        // Name of the prefab without Loot_, what the player reads, price, a model the project already has (with the part of it that is meant),
        // how it is turned to lie as it would, how deep it lies in the moss.
        static readonly (string name,string called,int price,string model,string part,Vector3 turn,float sunk)[] finds=
        {
            ("Boots","Army boots",30,Old+"DH_BOOT_PAIR_V02",null,default,0),
            ("Kettle","Copper kettle",40,Old+"DH_KETTLE_V01",null,default,0),
            ("Brandy","Bottle of brandy",45,null,null,default,0),
            ("Lamp","Storm lamp",60,Old+"DH_STORM_LAMP_V01",null,default,0),
            ("Antlers","Antlers",70,null,null,default,0),
            ("Radio","Transistor radio",75,null,null,default,0),
            ("Coins","Jar of coins",90,null,null,default,0),
            ("Glasses","Binoculars",95,Props+"DH_BINOCULARS_V01","Tubes",default,0),
            ("Watch","Pocket watch",110,null,null,default,0),
            ("Camera","Old camera",130,null,null,default,0),
            ("Candlestick","Silver candlestick",140,null,null,default,0),
            ("Samovar","Samovar",160,null,null,default,0),
            ("Violin","Violin",190,null,null,default,0),
            ("ScrapMetal",null,0,null,null,default,0),
            // The old one gets its new shape. It lies on its back, the top of the head away from whoever put it down.
            ("SwampArtifact",null,0,null,null,new Vector3(-90,180,0),.02f),
        };

        struct Look { public Mesh mesh; public Material[] mats; public Matrix4x4 at; }
        static List<string> bad;

        static void Make()
        {
            bad=new List<string>();
            var made=new List<string>();
            var missing=new List<string>();
            foreach(var f in finds)
            {
                var tiers=Directory.Exists(Home+f.name) ? Fresh(f.name) : f.model!=null ? Known(f.model,f.part) : null;
                if(tiers==null) { missing.Add(f.name); continue; }
                string path=Goods+"Loot_"+f.name+".prefab";
                if(f.called==null && !File.Exists(path)) { bad.Add(path+" is not there"); continue; }
                made.Add(Build(path,f.called,f.price,tiers,f.turn,f.sunk));
                Enter(path);
                Check(path,f.called,f.price);
            }
            AssetDatabase.SaveAssets();
            foreach(string path in glowing)
            {
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
                if(!AssetDatabase.LoadAssetAtPath<Material>(path).IsKeywordEnabled("_EMISSION")) bad.Add(path+": cannot glow");
            }
            Debug.Log($"[finds] {made.Count} finds:\n{string.Join("\n",made)}"+(missing.Count>0 ? "\nno model yet: "+string.Join(", ",missing) : ""));
            if(bad.Count>0) throw new Exception($"{bad.Count} faults in the finds:\n"+string.Join("\n",bad));
        }

        // --- where the shapes come from ---

        static List<Look>[] Known(string model,string part)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(model+".prefab");
            if(!prefab) { bad.Add(model+" is not there"); return null; }
            var root=prefab.transform.worldToLocalMatrix;
            var tiers=new[]{new List<Look>(),new List<Look>(),new List<Look>()};
            foreach(var group in prefab.GetComponentsInChildren<LODGroup>(true))
            {
                var lods=group.GetLODs();
                for(int t=0;t<3;t++)
                    foreach(var r in lods[Mathf.Min(t,lods.Length-1)].renderers)
                    {
                        if(!r || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh || part!=null && !Under(r.transform,part)) continue;
                        tiers[t].Add(new Look {mesh=f.sharedMesh,mats=r.sharedMaterials,at=root*r.transform.localToWorldMatrix});
                    }
            }
            if(tiers.All(t=>t.Count>0)) return tiers;
            bad.Add($"{model}: no shape for every distance");
            return null;
        }

        static bool Under(Transform t,string name)
        {
            for(;t;t=t.parent) if(t.name==name) return true;
            return false;
        }

        static List<Look>[] Fresh(string name)
        {
            string home=Home+name+"/";
            string first=Directory.GetFiles(home,"*.fbx").Select(p=>Path.GetFileNameWithoutExtension(p)).FirstOrDefault(p=>!p.Contains("_LOD"));
            if(first==null) { bad.Add(home+": no shape"); return null; }
            var mat=Cloth(home,first);
            // A part called Glass comes with a material of its own.
            string pane=Directory.GetFiles(home,"*_GLASS.mat").FirstOrDefault();
            var glass=pane!=null ? AssetDatabase.LoadAssetAtPath<Material>(pane.Replace('\\','/')) : null;
            var tiers=new[]{new List<Look>(),new List<Look>(),new List<Look>()};
            for(int t=0;t<3;t++)
            {
                string path=home+first+(t==0 ? "" : "_LOD"+t)+".fbx";
                if(!File.Exists(path)) { if(t==0) return null; tiers[t]=tiers[t-1]; continue; }
                Shape(path);
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach(var f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!f.sharedMesh) continue;
                    bool clear=f.name.Contains("Glass") || f.sharedMesh.name.Contains("Glass");
                    if(clear && !glass) bad.Add(home+": the glass has no material");
                    tiers[t].Add(new Look {mesh=f.sharedMesh,mats=Enumerable.Repeat(clear ? glass : mat,f.sharedMesh.subMeshCount).ToArray(),at=f.transform.localToWorldMatrix});
                }
                if(tiers[t].Count==0) { bad.Add(path+": empty"); return null; }
            }
            return tiers;
        }

        // The settings of the other props: normals as they were made, nothing baked, nothing animated.
        static void Shape(string path)
        {
            var i=(ModelImporter)AssetImporter.GetAtPath(path);
            if(i.materialImportMode==ModelImporterMaterialImportMode.None && !i.importAnimation && i.animationType==ModelImporterAnimationType.None &&
                !i.bakeAxisConversion && i.importNormals==ModelImporterNormals.Import && i.importTangents==ModelImporterTangents.CalculateMikk &&
                !i.isReadable && !i.importCameras && !i.importLights) return;
            i.materialImportMode=ModelImporterMaterialImportMode.None;
            i.importAnimation=false;
            i.animationType=ModelImporterAnimationType.None;
            i.bakeAxisConversion=false;
            i.importNormals=ModelImporterNormals.Import;
            i.importTangents=ModelImporterTangents.CalculateMikk;
            i.isReadable=i.importCameras=i.importLights=false;
            i.SaveAndReimport();
        }

        static readonly List<string> glowing=new();
        static Material Cloth(string home,string name)
        {
            bool glows=File.Exists(home+name+"_Emission.png");
            string path=home+name+".mat",like=glows ? Bright+"_GLASS.mat" : Matt+".mat";
            var pattern=AssetDatabase.LoadAssetAtPath<Material>(like);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat) AssetDatabase.CreateAsset(mat=new Material(pattern) {name=name},path);
            else { mat.shader=pattern.shader; mat.CopyPropertiesFromMaterial(pattern); }
            foreach(var (slot,kind) in new[]{("_BaseMap","BaseColor"),("_BumpMap","Normal"),("_MetallicGlossMap","MetallicSmoothness"),("_OcclusionMap","Occlusion"),("_EmissionMap","Emission")})
            {
                if(kind=="Emission" && !glows) continue;
                var picture=Picture(home+name+"_"+kind+".png",(kind=="Emission" ? Bright : Matt)+"_"+kind+".png");
                mat.SetTexture(slot,picture);
                if(slot=="_BaseMap" && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex",picture);
            }
            mat.SetColor("_BaseColor",Color.white);
            // By day it is a dull old thing. At night the game turns it up.
            if(glows)
            {
                mat.SetColor("_EmissionColor",new Color(.004f,.004f,.004f,1));
                mat.EnableKeyword("_EMISSION");
                // With no flag at all the pipeline takes the keyword away again as soon as the file is written.
                mat.globalIlluminationFlags=pattern.globalIlluminationFlags;
                glowing.Add(path);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Imported like the picture of a prop that is known to be right.
        static Texture2D Picture(string path,string like)
        {
            if(AssetImporter.GetAtPath(path) is not TextureImporter i) { bad.Add(path+" is not there"); return null; }
            var pattern=(TextureImporter)AssetImporter.GetAtPath(like);
            var want=new TextureImporterSettings();
            pattern.ReadTextureSettings(want);
            var have=new TextureImporterSettings();
            i.ReadTextureSettings(have);
            var form=pattern.GetDefaultPlatformTextureSettings();
            var mine=i.GetDefaultPlatformTextureSettings();
            i.GetSourceTextureWidthAndHeight(out int w,out int h);
            form.maxTextureSize=Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(w,h)),64,2048);
            if(!TextureImporterSettings.Equal(want,have) || mine.maxTextureSize!=form.maxTextureSize || mine.textureCompression!=form.textureCompression || i.GetPlatformTextureSettings("Standalone").overridden)
            {
                i.SetTextureSettings(want);
                i.SetPlatformTextureSettings(form);
                i.ClearPlatformTextureSettings("Standalone");
                i.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // --- the thing itself ---

        static string Build(string path,string called,int price,List<Look>[] tiers,Vector3 turn,float sunk)
        {
            bool known=File.Exists(path);
            var root=known ? PrefabUtility.LoadPrefabContents(path) : new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                var way=Matrix4x4.Rotate(Quaternion.Euler(turn));
                var box=Space(tiers[0],way);
                way=Matrix4x4.Translate(-box.center)*way;
                box.center=Vector3.zero;
                var visual=Child(root.transform,"Visual",0);
                Bare(visual.gameObject);
                var kept=new HashSet<Transform>();
                var lods=new LOD[3];
                int[] count=new int[3];
                for(int t=0;t<3;t++)
                {
                    var shown=new List<Renderer>();
                    foreach(var look in tiers[t])
                    {
                        var part=Child(visual,"Tier"+t+(shown.Count>0 ? "_"+shown.Count : ""),-1);
                        kept.Add(part);
                        var at=way*look.at;
                        part.localPosition=at.GetPosition();
                        part.localRotation=at.rotation;
                        part.localScale=at.lossyScale;
                        Get<MeshFilter>(part).sharedMesh=look.mesh;
                        var r=Get<MeshRenderer>(part);
                        r.sharedMaterials=look.mats;
                        r.shadowCastingMode=t<2 && !look.mats.Any(Clear) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        shown.Add(r);
                        for(int s=0;s<look.mesh.subMeshCount;s++) count[t]+=(int)look.mesh.GetIndexCount(s)/3;
                    }
                    lods[t].renderers=shown.ToArray();
                }
                for(int i=visual.childCount-1;i>=0;i--) if(!kept.Contains(visual.GetChild(i))) UnityEngine.Object.DestroyImmediate(visual.GetChild(i).gameObject);
                for(int i=root.transform.childCount-1;i>=0;i--) if(root.transform.GetChild(i)!=visual) UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                var group=Get<LODGroup>(visual);
                for(int t=0;t<3;t++) lods[t].screenRelativeTransitionHeight=.9f-.1f*t;
                group.SetLODs(lods);
                group.RecalculateBounds();
                float size=group.size;
                float[] reach={2.5f+size*12,6+size*34,22+size*150};
                for(int t=0;t<3;t++) lods[t].screenRelativeTransitionHeight=Mathf.Min(.98f-.01f*t,size*1.7320508f/reach[t]);
                group.SetLODs(lods);

                // The campaign leaves a gap of 1.5 cm under the box of a thing. The shape is to stand on the ground, not over it. And a watch must not need the eye of a needle.
                foreach(var c in root.GetComponentsInChildren<Collider>(true)) if(c is not BoxCollider || c.gameObject!=root) UnityEngine.Object.DestroyImmediate(c);
                var hull=root.TryGetComponent<BoxCollider>(out var found) ? found : root.AddComponent<BoxCollider>();
                float low=box.min.y+.013f+sunk,high=Mathf.Max(box.max.y,low+.07f);
                hull.isTrigger=false;
                hull.center=new Vector3(0,(low+high)*.5f,0);
                hull.size=new Vector3(Mathf.Max(.14f,box.size.x),high-low,Mathf.Max(.14f,box.size.z));

                var identity=root.TryGetComponent<NetworkIdentity>(out var net) ? net : root.AddComponent<NetworkIdentity>();
                var loot=root.TryGetComponent<LootItem>(out var item) ? item : root.AddComponent<LootItem>();
                if(called!=null)
                {
                    var s=new SerializedObject(loot);
                    s.FindProperty("itemName").stringValue=called;
                    s.FindProperty("value").intValue=price;
                    s.FindProperty("rarity").enumValueIndex=price>=130 ? 1 : 0;
                    s.FindProperty("itemTypeId").stringValue="";
                    s.FindProperty("maxStackSize").intValue=1;
                    s.FindProperty("stackCount").intValue=1;
                    s.ApplyModifiedPropertiesWithoutUndo();
                }
                // Mirror numbers whatever lies in a scene. A prefab must not have such a number.
                identity.sceneId=0;
                PrefabUtility.SaveAsPrefabAsset(root,path);
                return FormattableString.Invariant($"  {root.name}: {box.size.x*100:0} x {box.size.y*100:0} x {box.size.z*100:0} cm, {count[0]} / {count[1]} / {count[2]} triangles, seen up to {reach[2]:0} m");
            }
            finally { if(known) PrefabUtility.UnloadPrefabContents(root); else UnityEngine.Object.DestroyImmediate(root); }
        }

        static bool Clear(Material m) => m && m.renderQueue>=3000;

        static Transform Child(Transform up,string name,int at)
        {
            var t=up.Find(name);
            if(!t) { t=new GameObject(name).transform; t.SetParent(up,false); }
            if(at>=0) t.SetSiblingIndex(at);
            t.gameObject.SetActive(true);
            t.localPosition=Vector3.zero;
            t.localRotation=Quaternion.identity;
            t.localScale=Vector3.one;
            return t;
        }
        static T Get<T>(Transform t) where T:Component => t.TryGetComponent<T>(out var c) ? c : t.gameObject.AddComponent<T>();
        static void Bare(GameObject g)
        {
            if(g.TryGetComponent<MeshRenderer>(out var r)) UnityEngine.Object.DestroyImmediate(r);
            if(g.TryGetComponent<MeshFilter>(out var f)) UnityEngine.Object.DestroyImmediate(f);
        }

        static Bounds Space(List<Look> looks,Matrix4x4 way)
        {
            var box=new Bounds();
            bool first=true;
            foreach(var look in looks)
            {
                var m=way*look.at;
                foreach(var v in look.mesh.vertices)
                {
                    var p=m.MultiplyPoint3x4(v);
                    if(first) box=new Bounds(p,Vector3.zero); else box.Encapsulate(p);
                    first=false;
                }
            }
            return box;
        }

        // Without this line nobody but the host would see it.
        static void Enter(string path)
        {
            var list=AssetDatabase.LoadAssetAtPath<CoopCatalogue>(Catalogue);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            string guid=AssetDatabase.AssetPathToGUID(path);
            if(list.identities.Any(e=>e.guid==guid && e.prefab==prefab)) return;
            list.identities=list.identities.Where(e=>e.guid!=guid && e.prefab).Append(new CoopCatalogue.Entry {prefab=prefab,guid=guid}).ToArray();
            EditorUtility.SetDirty(list);
        }

        static void Check(string path,string called,int price)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var loot=prefab ? prefab.GetComponent<LootItem>() : null;
            if(!loot) { bad.Add(path+": no LootItem"); return; }
            if(called!=null && loot.ItemName!=called) bad.Add($"{path}: \"{loot.ItemName}\"");   // what it is worth stands in CampaignRules.Goods
            if(!loot.CanBeSold) bad.Add(path+": cannot be sold");
            if(prefab.GetComponents<NetworkIdentity>().Length!=1 || prefab.GetComponentsInChildren<NetworkIdentity>(true).Length!=1) bad.Add(path+": needs one NetworkIdentity");
            if(!File.ReadAllText(path).Contains("\n  sceneId: 0")) bad.Add(path+": carries the number of a scene");
            if(prefab.GetComponentsInChildren<Collider>(true).Length!=1) bad.Add(path+": needs one collider");
            foreach(var t in prefab.GetComponentsInChildren<Transform>(true))
                if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0) bad.Add($"{path}/{t.name}: a script is missing");
            foreach(var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) bad.Add($"{path}/{r.name}: no mesh");
                foreach(var m in r.sharedMaterials)
                {
                    if(!m || !m.shader || m.shader.name.Contains("InternalError")) { bad.Add($"{path}/{r.name}: no material that works"); continue; }
                    if(Clear(m)) continue;
                    foreach(var (slot,word) in new[]{("_BaseMap",null),("_BumpMap","_NORMALMAP"),("_MetallicGlossMap","_METALLICSPECGLOSSMAP"),("_OcclusionMap","_OCCLUSIONMAP")})
                    {
                        if(!m.HasProperty(slot) || !m.GetTexture(slot)) bad.Add($"{m.name}: {slot} is empty");
                        else if(word!=null && !m.IsKeywordEnabled(word)) bad.Add($"{m.name}: {word} is off");
                    }
                }
            }
        }
    }
}
