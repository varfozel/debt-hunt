using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.Art
{
    // Explicit, folder-scoped adapter for flat static scenes from sculta-3d 0.4.7.
    // It does not register a project-wide GLB importer or run during scene generation.
    public static class ScultaProps
    {
        const string Root = "Assets/Art/ProceduralProps/";
#pragma warning disable CS0649 // Populated by JsonUtility.
        [Serializable] class Document
        {
            public Node[] nodes;
            public Model[] meshes;
            public Surface[] materials;
            public Accessor[] accessors;
            public View[] bufferViews;
        }
        [Serializable] class Node { public int mesh; public float[] translation, rotation, scale, matrix; public int[] children; }
        [Serializable] class Model { public Primitive[] primitives; }
        [Serializable] class Primitive { public Attr attributes; public int indices, material, mode; }
        [Serializable] class Attr { public int POSITION, NORMAL, TEXCOORD_0; }
        [Serializable] class Accessor { public int bufferView, byteOffset, componentType, count; public string type; }
        [Serializable] class View { public int byteOffset, byteStride, byteLength; }
        [Serializable] class Surface { public string name; public Pbr pbrMetallicRoughness; }
        [Serializable] class Pbr { public float[] baseColorFactor; public float metallicFactor, roughnessFactor; }
#pragma warning restore CS0649

        [MenuItem("Debt Hunt/Art/Import Sculta Props")]
        public static void ImportAll() => Debug.Log(Import());

        public static string Import(bool missingOnly=false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Use Edit Mode.");
            return string.Join("\n",Directory.GetFiles(Root,"*.glb")
                .Where(p=>!missingOnly || !File.Exists(Path.ChangeExtension(p,".prefab")))
                .OrderBy(p=>p).Select(Bake));
        }

        static void Check(bool valid,string error)
        {
            if (!valid) throw new InvalidDataException(error);
        }

        static T Asset<T>(string path,Func<T> create) where T:UnityEngine.Object
        {
            var value=AssetDatabase.LoadAssetAtPath<T>(path);
            if (!value)
            {
                Check(!File.Exists(path),"Unexpected asset at "+path);
                value=create();
                AssetDatabase.CreateAsset(value,path);
            }
            EditorUtility.SetDirty(value);
            return value;
        }

        static Material MakeMaterial(Surface s)
        {
            Check(s.name.Length>0 && s.name.All(c=>char.IsLetterOrDigit(c) || c=='_'),"Bad surface name");
            // Surfaces are shared across the catalogue. Preserve the artist's material edits.
            var saved=AssetDatabase.LoadAssetAtPath<Material>(Root+s.name+".mat");
            if(saved) return saved;
            var mat=Asset(Root+s.name+".mat",()=>new Material(Shader.Find("Universal Render Pipeline/Lit")));
            var p=s.pbrMetallicRoughness;
            var rgba=p.baseColorFactor;
            var tint=new Color(rgba[0],rgba[1],rgba[2],rgba[3]).gamma;
            var maps=s.name switch
            {
                "Oak" or "Heartwood" or "ShadowWood"=>"WoodPlanks",
                "Oxide" or "Iron"=>"RustyMetal",
                "Granite"=>"WeatheredConcrete",
                "Bark"=>"TreeBark",
                "Moss"=>"ForestFloor",
                _=>null
            };
            if (maps!=null)
            {
                Texture2D Map(string channel) => AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/Art/Textures/PH_"+maps+"_"+channel+".jpg") ?? throw new FileNotFoundException(maps+" "+channel);
                mat.SetTexture("_BaseMap",Map("Albedo"));
                mat.SetTexture("_BumpMap",Map("Normal"));
                mat.SetTexture("_OcclusionMap",Map("AO"));
                mat.SetFloat("_BumpScale",.55f);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
                tint=Color.Lerp(tint,Color.white,s.name=="ShadowWood" ? .12f : .48f);
            }
            if(s.name=="Ember")
            {
                mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",new Color(4.1f,1.24f,.16f));
            }
            if(s.name=="Glazing")
            {
                mat.SetFloat("_Surface",1);
                mat.SetOverrideTag("RenderType","Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite",0);
                mat.SetShaderPassEnabled("ShadowCaster",false);
                mat.SetShaderPassEnabled("DepthOnly",false);
                mat.SetShaderPassEnabled("DepthNormals",false);
                mat.renderQueue=(int)RenderQueue.Transparent;
                tint.a=.18f;
            }
            mat.SetColor("_Color",tint);
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",p.metallicFactor);
            mat.SetFloat("_Smoothness",1-p.roughnessFactor);
            mat.enableInstancing=true;
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        internal static string Bake(string path)
        {
            path=path.Replace('\\','/');
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var name=Path.GetFileNameWithoutExtension(path);
            var bytes=File.ReadAllBytes(path);
            int Int(int i)=>BitConverter.ToInt32(bytes,i);
            Check(Int(0)==0x46546C67 && Int(4)==2 && Int(8)==bytes.Length && Int(16)==0x4e4f534a,"Invalid GLB "+name);
            var doc=JsonUtility.FromJson<Document>(Encoding.UTF8.GetString(bytes,20,Int(12)));
            int bin=28+Int(12);
            Check(Int(bin-4)==0x004e4942 && Int(bin-8)==bytes.Length-bin,"Invalid binary chunk");
            var verts=new List<Vector3>();
            var normals=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=doc.materials.Select(_=>new List<int>()).ToArray();
            int Offset(Accessor a,int size)
            {
                var v=doc.bufferViews[a.bufferView];
                Check(v.byteStride==0 || v.byteStride==size,"Interleaved input is unsupported");
                Check(a.count>0 && a.byteOffset>=0 && a.byteOffset+(long)size*a.count<=v.byteLength &&
                    v.byteOffset>=0 && (long)bin+v.byteOffset+v.byteLength<=bytes.Length,"Out of bounds GLB");
                return bin+v.byteOffset+a.byteOffset;
            }
            float F(int i)=>BitConverter.ToSingle(bytes,i);
            Vector3 V(int i)=>new Vector3(F(i),F(i+4),F(i+8));
            Vector3 Flip(Vector3 v)=>new Vector3(v.x,v.y,-v.z);
            foreach(var n in doc.nodes)
            {
                Check(!(n.matrix?.Length>0 || n.children?.Length>0 || n.scale?.Length>0),"Bake hierarchy and scale in Sculta");
                var t=n.translation;
                var r=n.rotation;
                var shift=t?.Length==3?new Vector3(t[0],t[1],t[2]):Vector3.zero;
                var rot=r?.Length==4?new Quaternion(r[0],r[1],r[2],r[3]):Quaternion.identity;
                foreach(var prim in doc.meshes[n.mesh].primitives)
                {
                    var pos=doc.accessors[prim.attributes.POSITION];
                    var norm=doc.accessors[prim.attributes.NORMAL];
                    var tex=doc.accessors[prim.attributes.TEXCOORD_0];
                    var ix=doc.accessors[prim.indices];
                    Check(prim.mode==4 && ix.type=="SCALAR" && ix.count%3==0 && (ix.componentType==5123 || ix.componentType==5125),"Expected indexed triangles");
                    Check(pos.count==norm.count && pos.count==tex.count && pos.type=="VEC3" && norm.type=="VEC3" && tex.type=="VEC2" &&
                        pos.componentType==5126 && norm.componentType==5126 && tex.componentType==5126,"Expected float positions, normals and UV0");
                    int p=Offset(pos,12), q=Offset(norm,12), u=Offset(tex,8), start=verts.Count;
                    for(int j=0;j<pos.count;j++)
                    {
                        var point=Flip(rot*V(p+j*12)+shift);
                        var normal=Flip(rot*V(q+j*12));
                        var coord=new Vector2(F(u+j*8),1-F(u+j*8+4));
                        Check(point.sqrMagnitude<1e6f && Mathf.Abs(normal.sqrMagnitude-1)<.01f && coord.sqrMagnitude<1e6f,"Invalid vertex");
                        verts.Add(point); normals.Add(normal); uv.Add(coord);
                    }
                    int size=ix.componentType==5123?2:4;
                    int first=Offset(ix,size);
                    int Id(int k)
                    {
                        int id=size==2?BitConverter.ToUInt16(bytes,first+2*k):Int(first+4*k);
                        Check(id>=0 && id<pos.count,"Invalid triangle index");
                        return start+id;
                    }
                    var dst=indices[prim.material];
                    for(int j=0;j<ix.count;j+=3)
                    {
                        // Reflect Z and reverse winding. Unity front is local -Z for these props.
                        int a=Id(j),b=Id(j+2),c=Id(j+1);
                        var cross=Vector3.Cross(verts[b]-verts[a],verts[c]-verts[a]);
                        Check(cross.sqrMagnitude>1e-18f,"Degenerate triangle in "+name);
                        var ab=uv[b]-uv[a]; var ac=uv[c]-uv[a];
                        Check(Mathf.Abs(ab.x*ac.y-ab.y*ac.x)>1e-12f,"Degenerate UV in "+name);
                        dst.Add(a); dst.Add(b); dst.Add(c);
                    }
                }
            }
            Check(verts.Count>0 && indices.All(x=>x.Count>0),"Empty model or material slot");
            var bounds=new Bounds(verts[0],Vector3.zero);
            foreach(var v in verts) bounds.Encapsulate(v);
            var pivot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            for(int i=0;i<verts.Count;i++) verts[i]-=pivot;
            var materials=doc.materials.Select(MakeMaterial).ToArray();
            var mesh=Asset(Root+name+".asset",()=>new Mesh());
            mesh.Clear();
            mesh.indexFormat=verts.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0,uv);
            mesh.subMeshCount=indices.Length;
            for(int i=0;i<indices.Length;i++) mesh.SetTriangles(indices[i],i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            AssetDatabase.SaveAssetIfDirty(mesh);
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            try
            {
                go.GetComponent<MeshFilter>().sharedMesh=mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials=materials;
                if(name=="KitPortal" || name=="KitLattice" || name=="KitSteps")
                {
                    void Box(float x,float y,float z,float w,float h,float d)
                    {
                        var box=go.AddComponent<BoxCollider>();
                        box.center=new Vector3(x,y,z);
                        box.size=new Vector3(w,h,d);
                    }
                    if(name=="KitPortal")
                    {
                        foreach(int sign in new[]{-1,1}) Box(sign*1.25f,1.5f,0,.5f,3,.32f);
                        Box(0,2.69f,0,2,.62f,.32f);
                    }
                    else if(name=="KitSteps")
                    {
                        Box(0,.08f,-.16f,2.25f,.16f,.32f);
                        Box(0,.16f,.16f,2.25f,.32f,.32f);
                    }
                    else foreach(int sign in new[]{-1,1})
                    {
                        Box(0,1.5f,sign*1.5f,3,3,.14f);
                        Box(sign*1.5f,1.5f,0,.14f,3,3);
                    }
                }
                else if(name=="Woodshed" || name=="RoofTruss" || name=="SplitFence" || name=="TrestleTable")
                    go.AddComponent<MeshCollider>().sharedMesh=mesh;
                else if(name=="RustyBarrel")
                {
                    var collider=go.AddComponent<MeshCollider>();
                    collider.sharedMesh=DrumHull(mesh.bounds);
                    collider.convex=true;
                }
                else
                {
                    var box=go.AddComponent<BoxCollider>();
                    box.center=mesh.bounds.center;
                    box.size=mesh.bounds.size;
                    if(name=="Stump") box.size=new Vector3(.49f,mesh.bounds.size.y,.49f);
                    if(name=="Deadfall" || name=="Runner") box.isTrigger=true;
                }
                Production.RestoreProp(go);
                var renderMesh=go.GetComponent<MeshFilter>().sharedMesh;
                var result=PrefabUtility.SaveAsPrefabAsset(go,Root+name+".prefab");
                Check(result && result.GetComponent<Collider>() && result.GetComponent<MeshFilter>().sharedMesh==renderMesh &&
                    result.GetComponent<MeshRenderer>().sharedMaterials.All(m=>m && m.shader.isSupported),"Invalid prefab "+name);
                return $"{name} {mesh.bounds.size:F3} m, base={mesh.bounds.min.y:F4}, {indices.Sum(x=>x.Count)/3} tris, {materials.Length} materials, {result.GetComponent<Collider>().GetType().Name}";
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static Mesh DrumHull(Bounds bounds)
        {
            var mesh=Asset(Root+"RustyBarrelHull.asset",()=>new Mesh());
            const int N=16;
            var vertices=new Vector3[2*N];
            var triangles=new List<int>();
            for(int i=0;i<N;i++)
            {
                float angle=i*2*Mathf.PI/N;
                vertices[i]=new Vector3(Mathf.Cos(angle)*bounds.extents.x,0,Mathf.Sin(angle)*bounds.extents.z);
                vertices[i+N]=vertices[i]+Vector3.up*bounds.size.y;
                int j=(i+1)%N;
                triangles.AddRange(new[]{i,i+N,j,j,i+N,j+N});
                if(i>0 && j!=0) triangles.AddRange(new[]{0,i,j,N,j+N,i+N});
            }
            mesh.Clear();
            mesh.vertices=vertices; mesh.triangles=triangles.ToArray();
            mesh.RecalculateBounds();
            AssetDatabase.SaveAssetIfDirty(mesh);
            return mesh;
        }
    }
}
