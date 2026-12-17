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
        static void Vegetation(WorldGrid grid,WorldLandscape field,Options options,WorldChunk selected)
        {
            var stream=grid.GetComponent<WorldStreamingController>();
            if(!stream) stream=grid.gameObject.AddComponent<WorldStreamingController>();
            stream.enabled=false;
            stream.distance=options.streaming;
            stream.lodScale=options.lod;
            stream.vegetation=options.vegetation;
            stream.litter=Need<Material>(Palette+"Meadow.mat");
            stream.cover=Enumerable.Range(0,8).Select(i=>Need<Mesh>(Palette+"Cover"+i+".asset")).ToArray();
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
                int size=grid.chunkSize;
                var terrain=tile.surface.terrainData;
                var origin=new Vector2(tile.transform.position.x,tile.transform.position.z);
                var rng=new System.Random(unchecked(grid.seed*397 ^ tile.index.x*73856093 ^ tile.index.y*19349663));
                float Rand() => (float)rng.NextDouble();
                using var buffer=new MemoryStream();
                using var writer=new BinaryWriter(buffer);
                // High three bits store habitat, low five bits encode expected clumps per square metre.
                for(int z=0;z<size;z++)
                for(int x=0;x<size;x++)
                {
                    var p=origin+new Vector2(x+.5f,z+.5f);
                    var habitat=field.Habitat(p,options.biomes,out _,out _,out float density);
                    biomes[(int)habitat]++;
                    writer.Write((byte)(((int)habitat<<5)|Clamp(RoundToInt(density*10),0,31)));
                }
                for(int z=0;z<size;z+=CellSize)
                for(int x=0;x<size;x+=CellSize)
                {
                    long header=buffer.Position;
                    ushort count=0;
                    writer.Write(count);
                    // Jittered 4 m lattice gives neighbouring cells a shared minimum spacing.
                    int width=Min(size-x,CellSize),depth=Min(size-z,CellSize);
                    int cols=(width+1)/4,rows=(depth+1)/4;
                    for(int dz=0;dz<rows;dz++)
                    for(int dx=0;dx<cols;dx++)
                    {
                        float w=width/(float)cols,h=depth/(float)rows;
                        var local=new Vector2(x+dx*w+.85f+Rand()*(w-1.7f),z+dz*h+.85f+Rand()*(h-1.7f));
                        var p=origin+local;
                        var habitat=field.Habitat(p,options.biomes,out float forest,out float stone,out _);
                        float roll=Rand(),species=Rand(),scale=Rand(),yaw=Rand()*360;
                        float u=local.x/size,v=local.y/size;
                        int variant=rng.Next(15);
                        bool rock=roll<stone;
                        if(!rock && (roll>=stone+forest*options.trees || terrain.GetSteepness(u,v)>39)) continue;
                        bool fir=species<(habitat==Biome.DenseForest ? .8f : .38f);
                        int model=rock ? Trees+variant%3 : (fir?0:5)+variant%5;
                        float height=terrain.GetInterpolatedHeight(u,v);
                        float factor=rock ? .48f+scale*1.1f : scale<.13f ? .35f+scale*2 : .68f+scale*.59f;
                        writer.Write((byte)model);
                        writer.Write(p.x);writer.Write(height-(rock ? .18f : .09f)*factor);writer.Write(p.y);
                        writer.Write(factor);writer.Write(yaw);
                        count++;
                        if(rock) rocks++; else trees++;
                    }
                    long end=buffer.Position;
                    buffer.Position=header;
                    writer.Write(count);
                    buffer.Position=end;
                }
                string path=Folder+"/"+tile.Id+".bytes";
                var bytes=buffer.ToArray();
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
