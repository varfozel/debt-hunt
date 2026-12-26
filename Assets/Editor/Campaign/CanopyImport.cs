using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DebtHunt.EditorTools
{
    // The needles of the trees. Unity makes the small copies of a picture by averaging, and averaged needles run together: a twig
    // three metres away looked as if it was cut out of paper. ArtProduction/Ground/copies.py draws every copy on its own, but an
    // imported picture cannot take them. So this puts them together into a texture asset and hands it to the six materials.
    // It can run as often as one likes. In batch mode it is one of the steps of CampaignIntake.
    public static class CanopyImport
    {
        const string Canopy="Assets/Art/VisualPrototype/Canopy/",Copies="ArtProduction/Ground/copies/";
        // Fir and pine, each in three tints.
        static readonly Color[] tints={new(.635f,.735f,.655f),new(.705f,.775f,.615f),new(.57f,.662f,.62f)};

        [MenuItem("Debt Hunt/Campaign/Import the needles")]
        public static void Make()
        {
            var spruce=Texture("SpruceSpray","SpruceNeedles");
            var pine=Texture("PineSpray","PineNeedles");
            for(int i=0;i<6;i++)
            {
                string path=Canopy+"Needles"+i+".mat";
                var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!m) throw new FileNotFoundException(path);
                foreach(var slot in new[] {"_BaseMap","_MainTex","_EmissionMap"})
                    if(m.HasProperty(slot) && (slot!="_EmissionMap" || m.GetTexture(slot))) m.SetTexture(slot,i<3 ? spruce : pine);
                m.SetColor("_BaseColor",tints[i%3]);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[picture] needles: two textures with drawn copies, six materials");
        }

        static Texture2D Texture(string source,string name)
        {
            Texture2D whole=null;
            for(int level=0;;level++)
            {
                string file=$"{Copies}{source}_{level:00}.png";
                if(!File.Exists(file)) throw new FileNotFoundException(file);
                var one=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!one.LoadImage(File.ReadAllBytes(file))) throw new InvalidDataException(file);
                whole??=new Texture2D(one.width,one.height,TextureFormat.RGBA32,true) {name=name};
                if(one.width!=Mathf.Max(1,whole.width>>level)) throw new InvalidDataException($"{file}: {one.width} texels wide");
                whole.SetPixels32(one.GetPixels32(),level);
                bool last=one.width==1;
                UnityEngine.Object.DestroyImmediate(one);
                if(last) break;
            }
            whole.Apply(false);
            var small=whole.GetPixels32(3);
            EditorUtility.CompressTexture(whole,TextureFormat.BC7,TextureCompressionQuality.Best);
            // Should the compressor ever make copies of its own, the trees would be paper again without a word.
            var packed=whole.GetPixels32(3);
            float off=0;
            for(int i=0;i<small.Length;i++) off+=Mathf.Abs(small[i].a-packed[i].a)+Mathf.Abs(small[i].g-packed[i].g);
            off/=small.Length;
            if(whole.mipmapCount<10 || off>8) throw new InvalidOperationException($"{name}: the copies did not survive, {off:0.0} off");
            whole.wrapMode=TextureWrapMode.Clamp;
            whole.filterMode=FilterMode.Trilinear;
            whole.anisoLevel=8;
            whole.mipMapBias=-.2f;
            string path=Canopy+name+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            // The same asset stays, or the materials would lose it.
            if(old) { EditorUtility.CopySerialized(whole,old); UnityEngine.Object.DestroyImmediate(whole); whole=old; }
            else AssetDatabase.CreateAsset(whole,path);
            using(var s=new SerializedObject(whole))
            {
                var readable=s.FindProperty("m_IsReadable");
                if(readable!=null && readable.boolValue) { readable.boolValue=false; s.ApplyModifiedPropertiesWithoutUndo(); }
            }
            EditorUtility.SetDirty(whole);
            Debug.Log($"[picture] {name}: {whole.width} texels, {whole.mipmapCount} copies, {whole.format}, compression {off:0.0} of 255 off");
            return whole;
        }

        // The same trees before and after an import: nothing of their size or their place may change.
        public static void Facts()
        {
            foreach(var file in new[] {"Fir0","Fir1","Fir2","Fir3","Fir4","Pine0","Pine1","Pine2","Pine3","Pine4"})
                foreach(var o in AssetDatabase.LoadAllAssetsAtPath(Canopy+file+".fbx"))
                    if(o is Mesh m)
                    {
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string _,out long id);
                        Debug.Log($"[picture] {file} {m.name} {id}: {m.bounds.min:0.00} to {m.bounds.max:0.00}, {m.vertexCount} points, {m.triangles.Length/3} triangles, {m.subMeshCount} materials");
                    }
        }
    }
}
