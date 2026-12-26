using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using DebtHunt.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.EditorTools
{
    // Puts the small places of the forest together out of the models of the project: Assets/Campaign/Props/Spots/Spot_<Kind>.prefab, and enters them in the campaign kit.
    //   -executeMethod DebtHunt.EditorTools.CampaignIntake.Run -dhsteps SpotsImport.Make
    // What stands where comes from Spots.json next to this file; ArtProduction/Props/spots/spots.py writes it together with the new shapes in Spots/Parts.
    // Can be repeated: prefabs, meshes and their ids stay the same files. Near by the models stand there as they are; further away each place is one or two meshes.
    public static class SpotsImport
    {
        const string Home="Assets/Campaign/Props/Spots",List="Assets/Editor/Campaign/Spots.json",KitPath="Assets/Campaign/Resources/CampaignKit.asset";
        static readonly string[] Models={"Assets/Campaign/Props/","Assets/Art/Production/Variants/","Assets/Art/ProceduralProps/"},Materials={"Assets/Campaign/Props/Spots/Parts/","Assets/Art/Production/Materials/","Assets/Campaign/Props/"};

        [Serializable] sealed class Book { public Spot[] spots; }
        [Serializable] sealed class Spot { public string name; public float[] reach; public float rule; public Put[] put; public Solid[] solid; public float[] use,loot; }
        [Serializable] sealed class Put { public string model,name,mat,child,without,dress; public float[] at,turn,scale; public int side,last; public Cut[] cuts; }
        [Serializable] sealed class Cut { public float[] lo,hi,pivot,at,turn,scale; public bool drop,only,flip; public float big,small; }
        [Serializable] sealed class Solid { public float[] at,turn,size; public bool round; public int side; }
        // one mesh of a model in one tier, seen from the root of the model
        struct Look { public Mesh mesh; public Material[] mats; public Matrix4x4 at; }
        [StructLayout(LayoutKind.Sequential)] struct Corner { public Vector3 p; public sbyte nx,ny,nz,nw,tx,ty,tz,tw; public ushort u,v; }

        static Vector3 V(float[] a) => new(a[0],a[1],a[2]);
        static Matrix4x4 M(float[] at,float[] turn,float[] scale) => Matrix4x4.TRS(V(at),Quaternion.Euler(V(turn)),V(scale));

        static void Make()
        {
            var book=JsonUtility.FromJson<Book>(File.ReadAllText(List));
            var made=new List<CampaignKit.Prop>();
            foreach(var s in book.spots) made.Add(new CampaignKit.Prop {name="Spot_"+s.name,prefab=Build(s)});
            var kit=AssetDatabase.LoadAssetAtPath<CampaignKit>(KitPath);
            if(!kit) throw new Exception("No campaign kit at "+KitPath);
            var names=made.Select(p=>p.name).ToHashSet();
            kit.props=kit.props.Where(p=>!names.Contains(p.name)).Concat(made).OrderBy(p=>p.name,StringComparer.Ordinal).ToArray();
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Spots] {made.Count} places in the kit: {string.Join(" ",made.Select(p=>p.name))}");
        }

        static GameObject Build(Spot s)
        {
            var root=new GameObject("Spot_"+s.name);
            try
            {
                var side=new[]{root.transform,Child(root.transform,"Before"),Child(root.transform,"After")};
                var parts=AssetDatabase.LoadAllAssetsAtPath($"{Home}/Parts/SPOT_{s.name.ToUpperInvariant()}.fbx").OfType<Mesh>().ToDictionary(m=>m.name);
                var own=new List<Mesh>();
                var near=new List<Renderer>();
                var far=new[]{null,new List<(Look,Matrix4x4)>[3],new List<(Look,Matrix4x4)>[3]};
                for(int t=1;t<3;t++) for(int k=0;k<3;k++) far[t][k]=new List<(Look,Matrix4x4)>();
                int count=0;
                foreach(var p in s.put)
                {
                    var looks=Looks(p,parts);
                    if(looks==null) { Debug.LogWarning($"[Spots] {s.name}: there is no model {p.model}, the place goes without it"); continue; }
                    var at=M(p.at,p.turn,p.scale);
                    string name=p.name!="" ? p.name : p.model;
                    for(int t=0;t<=Mathf.Min(2,p.last);t++)
                        for(int i=0;i<looks[t].Count;i++)
                        {
                            var l=looks[t][i];
                            if(p.cuts.Length>0)
                            {
                                l.mesh=Shaped(l.mesh,l.at,p.cuts,$"{s.name} {name} {t}{(i>0 ? " "+i : "")}");
                                l.at=Matrix4x4.identity;
                                if(!l.mesh) { if(t==0) Debug.LogWarning($"[Spots] {s.name}: nothing is left of {name}"); continue; }
                                if(t==0)
                                {
                                    // The same model twice, once before and once after: each shape needs a name of its own.
                                    if(own.Exists(m=>m.name==l.mesh.name)) l.mesh.name+=" side "+p.side;
                                    own.Add(l.mesh);
                                }
                            }
                            if(t>0) { far[t][p.side].Add((l,at)); continue; }
                            near.Add(Show(side[p.side],name+(looks[0].Count>1 && i>0 ? "_"+i : ""),l.mesh,l.mats,at*l.at));
                            count+=Triangles(l.mesh);
                        }
                }
                var tiers=new[]{near,new List<Renderer>(),new List<Renderer>()};
                string told="";
                for(int t=1;t<3;t++)
                {
                    int sum=0,draws=0;
                    for(int k=0;k<3;k++)
                    {
                        if(far[t][k].Count==0) continue;
                        var mesh=Merge($"{s.name}{(k==0 ? "" : k==1 ? " before" : " after")} far {t}",far[t][k],out var mats);
                        own.Add(mesh);
                        tiers[t].Add(Show(side[k],"Far"+t,mesh,mats,Matrix4x4.identity));
                        sum+=Triangles(mesh);
                        draws+=k<2 ? mats.Length : 0;
                    }
                    told+=$", tier {t}: {sum} in {draws} draws";
                }
                int n=0;
                foreach(var c in s.solid)
                {
                    var g=Child(side[c.side],"Solid_"+n++);
                    g.localPosition=V(c.at);
                    g.localRotation=Quaternion.Euler(V(c.turn));
                    if(c.round) { var a=g.gameObject.AddComponent<CapsuleCollider>(); a.radius=c.size[0]; a.height=c.size[1]; }
                    else g.gameObject.AddComponent<BoxCollider>().size=V(c.size);
                }
                if(s.use.Length==3) Child(root.transform,"Use").localPosition=V(s.use);
                for(int i=0;i*3<s.loot.Length;i++) Child(root.transform,"Loot_"+i).localPosition=new Vector3(s.loot[i*3],s.loot[i*3+1],s.loot[i*3+2]);
                Keep($"{Home}/Meshes/Spot_{s.name}.asset",own,near.Concat(tiers[1]).Concat(tiers[2]));
                var group=root.AddComponent<LODGroup>();
                group.SetLODs(tiers.Select((r,t)=>new LOD(.9f-.1f*t,r.ToArray())).ToArray());
                group.RecalculateBounds();
                float size=group.size;
                group.SetLODs(tiers.Select((r,t)=>new LOD(Mathf.Min(.98f-.01f*t,size*1.7320508f/s.reach[t]),r.ToArray())).ToArray());
                side[2].gameObject.SetActive(false);
                var made=PrefabUtility.SaveAsPrefabAsset(root,$"{Home}/Spot_{s.name}.prefab");
                Debug.Log($"[Spots] {s.name}: {near.Count} things, {count} triangles near{told}; size {size:F1}, {n} colliders, {s.loot.Length/3} places for finds");
                return made;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static int Triangles(Mesh m) { int n=0; for(int i=0;i<m.subMeshCount;i++) n+=(int)m.GetIndexCount(i)/3; return n; }
        static Transform Child(Transform up,string name) { var t=new GameObject(name).transform; t.SetParent(up,false); return t; }

        static Renderer Show(Transform up,string name,Mesh mesh,Material[] mats,Matrix4x4 at)
        {
            var t=Child(up,name);
            t.localPosition=at.GetPosition(); t.localRotation=at.rotation; t.localScale=at.lossyScale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterials=mats;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            return r;
        }

        // The meshes of a model in its three tiers. New shapes come out of the parts of the place.
        static List<Look>[] Looks(Put p,Dictionary<string,Mesh> parts)
        {
            var o=new[]{new List<Look>(),new List<Look>(),new List<Look>()};
            if(p.mat!="")
            {
                var m=Materials.Select(d=>AssetDatabase.LoadAssetAtPath<Material>(d+p.mat+".mat")).FirstOrDefault(x=>x);
                for(int t=0;t<3;t++) if(parts.TryGetValue($"{p.model}_{t}",out var mesh)) o[t].Add(new Look {mesh=mesh,mats=new[]{m},at=Matrix4x4.identity});
                return m && o.Any(x=>x.Count>0) ? o : null;
            }
            var prefab=Models.Select(d=>AssetDatabase.LoadAssetAtPath<GameObject>(d+p.model+".prefab")).FirstOrDefault(x=>x);
            if(!prefab) return null;
            var root=prefab.transform.worldToLocalMatrix;
            // Where a cover was taken off, the picture of a model has a black patch: such a thing is shown with a material that knows nothing of shade.
            var dress=string.IsNullOrEmpty(p.dress) ? null : AssetDatabase.LoadAssetAtPath<Material>(Materials[0]+p.dress+".mat");
            bool Under(Transform t,string name) { for(;t && t!=prefab.transform;t=t.parent) if(t.name==name) return true; return false; }
            void Add(int t,Renderer r)
            {
                if(r is not MeshRenderer || !r.enabled || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) return;
                if(p.child!="" && !Under(r.transform,p.child) || p.without!="" && Under(r.transform,p.without)) return;
                for(var q=r.transform;q && q!=prefab.transform;q=q.parent) if(!q.gameObject.activeSelf) return;
                o[t].Add(new Look {mesh=f.sharedMesh,mats=dress ? r.sharedMaterials.Select(_=>dress).ToArray() : r.sharedMaterials,at=root*r.transform.localToWorldMatrix});
            }
            var seen=new HashSet<Renderer>();
            foreach(var g in prefab.GetComponentsInChildren<LODGroup>(true))
            {
                var lods=g.GetLODs();
                foreach(var l in lods) foreach(var r in l.renderers) if(r) seen.Add(r);
                for(int t=0;t<3;t++) foreach(var r in lods[Mathf.Min(t,lods.Length-1)].renderers) if(r) Add(t,r);
            }
            foreach(var r in prefab.GetComponentsInChildren<MeshRenderer>(true)) if(!seen.Contains(r)) for(int t=0;t<3;t++) Add(t,r);
            return o[0].Count>0 ? o : null;
        }

        // Loose pieces of a model fall away, or are turned, scaled and moved. The first cut whose box holds a piece counts.
        static Mesh Shaped(Mesh m,Matrix4x4 at,Cut[] cuts,string name)
        {
            Vector3[] p=m.vertices,n=m.normals;
            var tan=m.tangents;
            var uv=m.uv;
            bool odd=at.determinant<0;
            var turn=at.inverse.transpose;
            for(int i=0;i<p.Length;i++) { p[i]=at.MultiplyPoint3x4(p[i]); n[i]=turn.MultiplyVector(n[i]).normalized; if(tan.Length>0) { var q=at.MultiplyVector(tan[i]).normalized; tan[i]=new Vector4(q.x,q.y,q.z,odd ? -tan[i].w : tan[i].w); } }
            // what hangs together: corners at one place are one
            var first=new Dictionary<Vector3Int,int>();
            var up=new int[p.Length];
            for(int i=0;i<p.Length;i++) { var key=Vector3Int.RoundToInt(p[i]*20000); if(!first.TryGetValue(key,out up[i])) first[key]=up[i]=i; }
            int Top(int i) { while(up[i]!=i) i=up[i]=up[up[i]]; return i; }
            var tris=Enumerable.Range(0,m.subMeshCount).Select(k=>m.GetTriangles(k)).ToArray();
            foreach(var t in tris) for(int i=0;i<t.Length;i+=3) { up[Top(t[i+1])]=Top(t[i]); up[Top(t[i+2])]=Top(t[i]); }
            var box=new Dictionary<int,Bounds>();
            for(int i=0;i<p.Length;i++) { int k=Top(i); if(box.TryGetValue(k,out var b)) { b.Encapsulate(p[i]); box[k]=b; } else box[k]=new Bounds(p[i],Vector3.zero); }
            bool only=cuts.Any(c=>c.only);
            var rule=new Dictionary<int,int>();
            foreach(var (k,b) in box)
            {
                rule[k]=-1;
                for(int c=0;c<cuts.Length && rule[k]<0;c++) { Vector3 lo=V(cuts[c].lo),hi=V(cuts[c].hi); float long_=Mathf.Max(b.size.x,b.size.y,b.size.z); if(long_>=cuts[c].big && long_<=cuts[c].small && b.min.x>=lo.x && b.min.y>=lo.y && b.min.z>=lo.z && b.max.x<=hi.x && b.max.y<=hi.y && b.max.z<=hi.z) rule[k]=c; }
            }
            bool Kept(int r) => r<0 ? !only : !cuts[r].drop;
            var moves=cuts.Select(c=>Matrix4x4.Translate(V(c.pivot)+V(c.at))*Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(V(c.turn)),V(c.scale))*Matrix4x4.Translate(-V(c.pivot))).ToArray();
            var fresh=new int[p.Length];
            Array.Fill(fresh,-1);
            var P=new List<Vector3>(); var N=new List<Vector3>(); var T=new List<Vector4>(); var U=new List<Vector2>();
            var sets=new List<List<int>>();
            foreach(var t in tris)
            {
                var o=new List<int>();
                for(int i=0;i<t.Length;i+=3)
                {
                    int r=rule[Top(t[i])];
                    if(!Kept(r)) continue;
                    bool flip=r>=0 && cuts[r].flip;
                    for(int c=0;c<3;c++)
                    {
                        int q=t[i+(flip ? 2-c : c)];
                        if(fresh[q]<0)
                        {
                            fresh[q]=P.Count;
                            var a=r<0 ? Matrix4x4.identity : moves[r];
                            P.Add(a.MultiplyPoint3x4(p[q])); N.Add(a.inverse.transpose.MultiplyVector(n[q]).normalized*(flip ? -1 : 1));
                            if(tan.Length>0) { var d=a.MultiplyVector(tan[q]).normalized; T.Add(new Vector4(d.x,d.y,d.z,flip ? -tan[q].w : tan[q].w)); }
                            U.Add(uv[q]);
                        }
                        o.Add(fresh[q]);
                    }
                }
                sets.Add(o);
            }
            if(P.Count==0) return null;
            var made=new Mesh {name=name};
            made.SetVertices(P); made.SetNormals(N); if(T.Count>0) made.SetTangents(T); made.SetUVs(0,U);
            made.subMeshCount=sets.Count;
            for(int k=0;k<sets.Count;k++) made.SetTriangles(sets[k],k);
            made.RecalculateBounds();
            return made;
        }

        // Everything of a tier in one mesh, one part for each material. Small numbers: half as big as usual on disk and in memory.
        static Mesh Merge(string name,List<(Look look,Matrix4x4 at)> all,out Material[] mats)
        {
            var corners=new List<Corner>();
            var sets=new SortedDictionary<string,(Material mat,List<int> tris)>(StringComparer.Ordinal);
            sbyte B(float x) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(x,-1,1)*127);
            foreach(var (l,put) in all)
            {
                var a=put*l.at;
                var turn=a.inverse.transpose;
                bool odd=a.determinant<0;
                Vector3[] p=l.mesh.vertices,n=l.mesh.normals;
                var tan=l.mesh.tangents;
                var uv=l.mesh.uv;
                int first=corners.Count;
                for(int i=0;i<p.Length;i++)
                {
                    Vector3 q=turn.MultiplyVector(n[i]).normalized,d=tan.Length>0 ? a.MultiplyVector(tan[i]).normalized : Vector3.right;
                    corners.Add(new Corner {p=a.MultiplyPoint3x4(p[i]),nx=B(q.x),ny=B(q.y),nz=B(q.z),tx=B(d.x),ty=B(d.y),tz=B(d.z),tw=(sbyte)((tan.Length>0 ? tan[i].w : 1)*(odd ? -1 : 1)<0 ? -127 : 127),u=Mathf.FloatToHalf(uv[i].x),v=Mathf.FloatToHalf(uv[i].y)});
                }
                for(int k=0;k<l.mesh.subMeshCount;k++)
                {
                    var mat=l.mats[Mathf.Min(k,l.mats.Length-1)];
                    if(!sets.TryGetValue(mat.name,out var set)) sets[mat.name]=set=(mat,new List<int>());
                    var t=l.mesh.GetTriangles(k);
                    for(int i=0;i<t.Length;i+=3) { set.tris.Add(first+t[i]); set.tris.Add(first+t[i+(odd ? 2 : 1)]); set.tris.Add(first+t[i+(odd ? 1 : 2)]); }
                }
            }
            var m=new Mesh {name=name};
            m.indexFormat=corners.Count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertexBufferParams(corners.Count,new VertexAttributeDescriptor(VertexAttribute.Position),new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.SNorm8,4),new VertexAttributeDescriptor(VertexAttribute.Tangent,VertexAttributeFormat.SNorm8,4),new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float16,2));
            m.SetVertexBufferData(corners,0,0,corners.Count);
            m.subMeshCount=sets.Count;
            int at_=0;
            foreach(var set in sets.Values) m.SetTriangles(set.tris,at_++);
            m.RecalculateBounds();
            mats=sets.Values.Select(x=>x.mat).ToArray();
            return m;
        }

        // The meshes of a place in one file. What is there already is written over, so that nothing that points to it gets lost.
        static void Keep(string path,List<Mesh> own,IEnumerable<Renderer> shown)
        {
            if(own.Count==0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string main=File.Exists(path) ? AssetDatabase.LoadMainAssetAtPath(path).name : null;
            var old=new Dictionary<string,Mesh>();
            foreach(var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray())
                if(!old.TryAdd(m.name,m) && !AssetDatabase.IsMainAsset(m)) UnityEngine.Object.DestroyImmediate(m,true);     // an earlier version wrote two shapes under one name
            var to=new Dictionary<Mesh,Mesh>();
            foreach(var m in own)
            {
                if(old.TryGetValue(m.name,out var o)) { EditorUtility.CopySerialized(m,o); old.Remove(m.name); to[m]=o; EditorUtility.SetDirty(o); }
                else { if(main==null) { AssetDatabase.CreateAsset(m,path); main=m.name; } else AssetDatabase.AddObjectToAsset(m,path); to[m]=m; }
            }
            foreach(var o in old.Values) if(o.name!=main) UnityEngine.Object.DestroyImmediate(o,true);
            foreach(var r in shown) { var f=r.GetComponent<MeshFilter>(); if(f.sharedMesh && to.TryGetValue(f.sharedMesh,out var m)) f.sharedMesh=m; }
            AssetDatabase.SaveAssets();
        }
    }
}
