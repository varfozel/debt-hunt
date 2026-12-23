using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace DebtHunt.Art
{
    static partial class Production
    {
        static T Need<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidDataException("Missing "+path);
        static Vector3 XYZ(JToken v) => new((float)v[0],(float)v[1],(float)v[2]);
        static readonly Dictionary<string,Material> pages=new();
        static Material Page(Entry e,string slot)
        {
            if (e.Meadow) return Need<Material>("Assets/Art/VisualPrototype/Canopy/Meadow.mat");
            var maps=e.report["textures"];
            bool cards=slot=="Leaves" && maps["Cards_Normal"]!=null;
            string prefix=cards ? "Cards_" : e.Trim ? slot+"_" : "";
            string SourceMap(string key) => (string)maps[prefix+key];
            string color=SourceMap(cards ? "BaseColor_Cutout" : "BaseColor");
            if (color==null) throw new InvalidDataException(e.key+" unknown FBX surface "+slot);
            string path=Root+"Materials/"+Path.GetFileNameWithoutExtension(color).Replace("_BaseColor","")+".mat";
            if (pages.TryGetValue(path,out var shared)) return shared;
            var shader=Shader.Find(cards ? "DebtHunt/Moving Needles" : "Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidDataException("URP surface shader unavailable");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create=!mat;
            if (create) mat=new Material(shader);
            mat.shader=shader;
            mat.enableInstancing=true;
            Texture2D Map(string src)=>Need<Texture2D>(e.Destination(Canonical(src)));
            mat.SetTexture("_BaseMap",Map(color));
            mat.SetColor("_BaseColor",Color.white);
            if (cards)
                mat.SetFloat("_Cutoff",.46f);
            else
            {
                mat.SetTexture("_BumpMap",Map(SourceMap("Normal")));
                mat.SetTexture("_OcclusionMap",Map(SourceMap("Occlusion")));
                mat.SetTexture("_MetallicGlossMap",Map(SourceMap("MetallicSmoothness")));
                mat.SetFloat("_Smoothness",1);
                mat.SetFloat("_Metallic",1);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (SourceMap("Emission") is string emission)
                {
                    mat.SetTexture("_EmissionMap",Map(emission));
                    mat.SetColor("_EmissionColor",Color.white);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                }
            }
            if (create) AssetDatabase.CreateAsset(mat,path);
            else AssetDatabase.SaveAssetIfDirty(mat);
            return pages[path]=mat;
        }

        static Mesh MeshAt(string path) => Need<GameObject>(path).GetComponentInChildren<MeshFilter>().sharedMesh;

        static MeshRenderer Bind(GameObject go, Mesh mesh,Material[] materials)
        {
            if (!go.TryGetComponent<MeshFilter>(out var filter)) filter=go.AddComponent<MeshFilter>();
            if (!go.TryGetComponent<MeshRenderer>(out var renderer)) renderer=go.AddComponent<MeshRenderer>();
            if (!mesh || materials.Length!=mesh.subMeshCount || materials.Any(m=>!m))
                throw new InvalidDataException("Bad render binding "+go.name);
            filter.sharedMesh=mesh;
            renderer.sharedMaterials=materials;
            if (PrefabUtility.IsPartOfPrefabInstance(go))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            return renderer;
        }

        static GameObject Child(Transform parent,string name)
        {
            var child=parent.Find(name);
            if (child) return child.gameObject;
            var obj=new GameObject(name);
            obj.layer=parent.gameObject.layer;
            obj.transform.SetParent(parent,false);
            return obj;
        }

        static void Edit(string path, Action<GameObject> action, string newName=null)
        {
            bool create=!File.Exists(path);
            if (create && newName==null) throw new FileNotFoundException(path);
            var go=create ? new GameObject(newName) : PrefabUtility.LoadPrefabContents(path);
            try
            {
                action(go);
                if (!PrefabUtility.SaveAsPrefabAsset(go,path)) throw new IOException(path);
            }
            finally
            {
                if (create) Object.DestroyImmediate(go);
                else PrefabUtility.UnloadPrefabContents(go);
            }
        }

        static void Variant(Entry e)
        {
            Edit(e.Prefab,go=>{
                var levels=new LOD[3];
                for (int i=0;i<3;i++)
                {
                    var model=Need<GameObject>(e.Model(i)).GetComponentInChildren<MeshFilter>();
                    var mesh=model.sharedMesh;
                    if (!mesh.HasVertexAttribute(VertexAttribute.Normal) || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0) ||
                        !mesh.HasVertexAttribute(VertexAttribute.Tangent) || mesh.isReadable)
                        throw new InvalidDataException("Check normals/tangents/UV or Read/Write "+e.Model(i));
                    if (i==0)
                    {
                        var size=e.Adapter ? Vector3.one : XYZ(e.report["dimensions_m_xyz"]);
                        var centre=e.Adapter ? Vector3.zero : (XYZ(e.report["bounds_min"])+XYZ(e.report["bounds_max"]))/2;
                        if (e.id=="DH_BERRY_BUSH")
                        {
                            // Report bounds include removable fruit. The standalone FBX is the bare bush.
                            var b=XYZ(e.report["validation"]["fbx_reimport"][0]["dims_blender"]);
                            size=new Vector3(b.x,b.z,b.y);
                            if (Mathf.Abs(mesh.bounds.center.x)>.06f || Mathf.Abs(mesh.bounds.center.z)>.06f)
                                throw new InvalidDataException("Foliage outside fruit envelope "+e.key);
                            centre=mesh.bounds.center;
                        }
                        if ((mesh.bounds.size-size).magnitude>.001f || (mesh.bounds.center-centre).magnitude>.001f)
                            throw new InvalidDataException($"FBX fit {e.key} {mesh.bounds.size:F5} {mesh.bounds.center:F5}, expected {size:F5} {centre:F5}");
                    }
                    var mats=e.Folder.Contains("/Trim/") ?
                        model.GetComponent<Renderer>().sharedMaterials.Select(m=>Page(e,m.name.Split('.')[0])).ToArray() :
                        new[]{Page(e,"")};
                    var renderer=Bind(Child(go.transform,"Tier"+i),mesh,mats);
                    levels[i]=new LOD(new[]{.38f,.14f,.009f}[i],new Renderer[]{renderer});
                }
                if (!go.TryGetComponent<LODGroup>(out var group)) group=go.AddComponent<LODGroup>();
                group.SetLODs(levels);
                group.RecalculateBounds();
            },e.key);
        }

        [MenuItem(Menu+"Import Completed Assets")]
        public static void Import()
        {
            var refresh=Stage();
            library=null;
            foreach (string folder in new[]{"Materials","Variants"})
                if (!AssetDatabase.IsValidFolder(Root+folder)) AssetDatabase.CreateFolder(Root.TrimEnd('/'),folder);
            pages.Clear();
            var all=Scan().Where(e=>e.reason==null).ToArray();
            var errors=new List<string>();
            foreach (var e in all)
            {
                try
                {
                    if (refresh.Contains(e.key) || !File.Exists(e.Prefab) || Enumerable.Range(0,3).Any(i=>
                        !Tier(e,i) || Tier(e,i).GetComponent<MeshFilter>().sharedMesh!=MeshAt(e.Model(i)) ||
                        Tier(e,i).sharedMaterials.Any(m=>!m))) Variant(e);
                    Check(Need<GameObject>(e.Prefab));
                }
                catch(Exception ex) { errors.Add(e.key+" "+ex.Message); }
            }
            if (errors.Count>0) throw new InvalidDataException(string.Join("\n",errors));
            Debug.Log($"Production library: {all.Length} variants, {pages.Count} material pages refreshed");
        }
    }
}
