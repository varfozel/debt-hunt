using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DebtHunt.World;
using static UnityEngine.Mathf;
using static DebtHunt.World.WorldStreamingController;

namespace DebtHunt.Art
{
    public sealed partial class WorldBuilder
    {
        static void Vegetation(WorldGrid grid,WorldLandscape field,WorldRecipe options,WorldChunk selected)
        {
            var stream=grid.GetComponent<WorldStreamingController>();
            if(!stream) stream=grid.gameObject.AddComponent<WorldStreamingController>();
            stream.enabled=false;
            stream.distance=options.streaming;
            stream.lodScale=options.lod;
            stream.vegetation=options.vegetation;
            stream.litter=Need<Material>(Palette+"Meadow.mat");
            stream.cover=Enumerable.Range(0,8).Select(i=>Need<Mesh>(Palette+"Cover"+i+".asset")).ToArray();
            Production.GroundCover(stream);
            stream.models=new Model[Trees+3];
            for(int i=0;i<Trees;i++)
            {
                var source=Need<GameObject>(Palette+(i<5?"Fir":"Pine")+i%5+".prefab");
                var root=source.transform;
                stream.models[i]=new Model {
                    tiers=Enumerable.Range(0,3).Select(k=>root.Find("Tier"+k).GetComponent<MeshFilter>().sharedMesh).ToArray(),
                    materials=root.Find("Tier0").GetComponent<MeshRenderer>().sharedMaterials };
            }
            for(int i=0;i<3;i++)
            {
                var rock=Need<GameObject>($"Assets/ZNS3D/FREE_VEGETATION_PACK/PREFABS/Rock_{i+1}.prefab");
                var mesh=rock.GetComponentInChildren<MeshFilter>().sharedMesh;
                stream.models[Trees+i]=new Model { tiers=new[]{mesh},
                    materials=Enumerable.Repeat(Need<Material>(Palette+"Lichen.mat"),mesh.subMeshCount).ToArray() };
            }
            foreach(var model in stream.models)
                if(model.tiers.Any(t=>!t || t.subMeshCount!=model.materials.Length) ||
                    model.materials.Any(m=>!m || !m.enableInstancing))
                    throw new InvalidDataException("Check vegetation tiers and GPU instancing.");
            int trees=0,rocks=0;
            var biomes=new int[6];
            foreach(var tile in grid.chunks)
            {
                if(selected && selected!=tile) continue;
                var bytes=field.Plants(tile,tile.surface.terrainData,biomes,ref trees,ref rocks);
                string path=Folder+"/"+tile.Id+".bytes";
                if(!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(bytes))
                {
                    File.WriteAllBytes(path,bytes);
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                }
                tile.forest=Need<TextAsset>(path);
                EditorUtility.SetDirty(tile);
            }
            stream.ValidateStreaming();
            stream.enabled=true;
            EditorUtility.SetDirty(stream);
            Debug.Log($"Vegetation: {trees} trees, {rocks} rocks. Habitat m² (enum order): {string.Join(", ",biomes)}");
        }
    }
}
