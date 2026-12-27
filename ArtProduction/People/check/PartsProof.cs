using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DebtHunt.EditorTools
{
    // Lab only: do the new arms and the lids arrive in the engine as they left Blender? No graphics card needed.
    public static class PartsProof
    {
        const string Home="Assets/Art/Production/People/";
        static readonly StringBuilder told=new();
        static int failed;

        static void Expect(bool ok,string what) { if(!ok) failed++; told.AppendLine((ok ? "ok   " : "FAIL ")+what); }

        public static void Run()
        {
            int code=1;
            try
            {
                foreach(string who in new[]{"Debtor_1","Debtor_2","Debtor_3","Debtor_4","Collector"}) Lids(who);
                foreach(string who in new[]{"Arms_1","Arms_2","Arms_3","Arms_4"}) Arms(who);
                code=failed==0 ? 0 : 2;
            }
            catch(Exception e) { Debug.LogError("[proof] "+e); }
            foreach(string line in told.ToString().Split('\n')) if(line.Length>0) Debug.Log("[proof] "+line);
            EditorApplication.Exit(code);
        }

        // The same, then pictures of the lids (graphics card).
        public static void Everything()
        {
            try
            {
                foreach(string who in new[]{"Debtor_1","Debtor_2","Debtor_3","Debtor_4","Collector"}) Lids(who);
                foreach(string who in new[]{"Arms_1","Arms_2","Arms_3","Arms_4"}) Arms(who);
            }
            catch(Exception e) { Debug.LogError("[proof] "+e); }
            foreach(string line in told.ToString().Split('\n')) if(line.Length>0) Debug.Log("[proof] "+line);
            PeopleLook.Run();
        }

        static GameObject Stand(string who)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            return (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Home+who+".prefab"));
        }

        static void Lids(string who)
        {
            var body=Stand(who);
            var levels=body.GetComponentInChildren<LODGroup>().GetLODs();
            for(int i=0;i<levels.Length;i++)
                foreach(var skin in levels[i].renderers.OfType<SkinnedMeshRenderer>())
                {
                    var mesh=skin.sharedMesh;
                    int shape=mesh.GetBlendShapeIndex("Blink");
                    string text=$"{who} level {i}: {mesh.name}, {mesh.vertexCount} corners, {mesh.triangles.Length/3} triangles, {mesh.blendShapeCount} shapes";
                    if(i==2) { Expect(shape<0,text); continue; }
                    if(shape<0) { Expect(false,text+", no Blink"); continue; }
                    var move=new Vector3[mesh.vertexCount]; var turn=new Vector3[mesh.vertexCount]; var tangent=new Vector3[mesh.vertexCount];
                    mesh.GetBlendShapeFrameVertices(shape,mesh.GetBlendShapeFrameCount(shape)-1,move,turn,tangent);
                    Mesh open=new(),shut=new();
                    skin.SetBlendShapeWeight(shape,0); skin.BakeMesh(open);
                    skin.SetBlendShapeWeight(shape,100); skin.BakeMesh(shut);
                    skin.SetBlendShapeWeight(shape,0);
                    var a=open.vertices; var b=shut.vertices;
                    float most=0; int lids=0; var low=Vector3.positiveInfinity; var high=Vector3.negativeInfinity;
                    for(int k=0;k<a.Length;k++)
                    {
                        float d=(b[k]-a[k]).magnitude;
                        if(d<1e-5f) continue;
                        lids++; most=Mathf.Max(most,d); low=Vector3.Min(low,a[k]); high=Vector3.Max(high,a[k]);
                    }
                    int round=mesh.GetBlendShapeIndex("BlinkArc");
                    if(round>=0)
                    {
                        var lift=new Vector3[mesh.vertexCount];
                        mesh.GetBlendShapeFrameVertices(round,0,lift,turn,tangent);
                        int far=0; float up=0;
                        for(int k=0;k<lift.Length;k++) { up=Mathf.Max(up,lift[k].magnitude); if(lift[k].sqrMagnitude>1e-10f && move[k].sqrMagnitude<1e-12f) far++; }
                        Expect(up>.0003f && up<.006f,$"{who} level {i}: BlinkArc lifts {lift.Count(v=>v.sqrMagnitude>1e-10f)} corners by {up*1000:F1} mm at most, {far} of them do not move in Blink");
                        mesh.GetBlendShapeFrameVertices(shape,mesh.GetBlendShapeFrameCount(shape)-1,move,turn,tangent);
                    }
                    Expect(most>.004f && most<.013f && high.y-low.y<.08f,$"{text}; frame weight {mesh.GetBlendShapeFrameWeight(shape,0)}, Blink moves {lids} corners, at most {most*1000:F1} mm, normals of {turn.Count(n=>n.sqrMagnitude>1e-6f)}, region {low:F3} to {high:F3}");
                }
        }

        static void Arms(string who)
        {
            var arms=Stand(who);
            foreach(var skin in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh=skin.sharedMesh;
                var poses=mesh.bindposes;
                float off=0; string far="";
                for(int i=0;i<skin.bones.Length;i++)
                {
                    if(!skin.bones[i]) { off=99; continue; }
                    var rest=skin.transform.worldToLocalMatrix*skin.bones[i].localToWorldMatrix*poses[i];
                    float d=rest.MultiplyPoint3x4(Vector3.zero).magnitude; if(d>off) { off=d; far=skin.bones[i].name; }
                }
                var m=skin.sharedMaterial;
                string maps=string.Join(", ",new[]{"_BaseMap","_BumpMap","_MetallicGlossMap"}.Select(p=>m && m.HasProperty(p) && m.GetTexture(p) is Texture2D t ? $"{t.name} {t.width}x{t.height} {t.format}" : p+" NONE"));
                Expect(off<.002f && m && !maps.Contains("NONE") && mesh.blendShapeCount==0,$"{who}: {mesh.name}, {mesh.vertexCount} corners, {mesh.triangles.Length/3} triangles, {skin.bones.Length} bones, rest pose off by {off*1000:F2} mm at most ({far}), box {mesh.bounds.size:F3}, {(m ? m.name : "no material")}: {maps}");
            }
        }
    }
}
