using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static DebtHunt.World.WorldStreamingController;

namespace DebtHunt.World
{
    public sealed partial class WorldLandscape
    {
        public Vector2 Paint(WorldChunk tile,TerrainData data,TerrainLayer[] layers)
        {
            foreach(var _ in PaintRows(tile,data,layers)) { }
            return Origin(tile);
        }

        Vector2 Origin(WorldChunk tile) => (Vector2)tile.index*grid.chunkSize-Vector2.one*(grid.size*.5f);

        // The editor drains the same rows synchronously. A runtime frame boundary never resets RNG.
        internal IEnumerable<int> PaintRows(WorldChunk tile,TerrainData data,TerrainLayer[] layers)
        {
            int n=grid.resolution-1, metres=grid.chunkSize;
            if(data.heightmapResolution!=n+1) data.heightmapResolution=n+1;
            data.size=new Vector3(metres,WorldLandscape.HeightRange,metres);
            if(data.alphamapResolution!=n) data.alphamapResolution=n;
            data.baseMapResolution=n;
            data.terrainLayers=layers;
            var heights=new float[n+1,n+1];
            var weights=new float[n,n,4];
            var origin=Origin(tile);
            for(int z=0;z<=n;z++)
            for(int x=0;x<=n;x++)
            {
                if(x==0 && z%8==0) yield return z;
                var p=origin+new Vector2(x,z)*(metres/(float)n);
                heights[z,x]=Sample(p,out _,out _)/WorldLandscape.HeightRange;
                if(x==n || z==n) continue;
                p=origin+new Vector2(x*metres/(float)(n-1),z*metres/(float)(n-1));
                float h=Sample(p,out float road,out float wet);
                float dry=Max(0,1-road-wet);
                float rock=dry*Max(Clamp01(Bank(p)*.5f),SmoothStep(.05f,.95f,InverseLerp(25,46,h/(grid.relief*Min(1,grid.size/1000f)))));
                weights[z,x,0]=dry-rock;
                weights[z,x,1]=road;
                weights[z,x,2]=wet;
                weights[z,x,3]=rock;
            }
            data.SetHeights(0,0,heights);
            data.SetAlphamaps(0,0,weights);
        }

        public byte[] Plants(WorldChunk tile,TerrainData data,int[] biomes,ref int trees,ref int rocks)
        {
            var batch=new PlantBatch(biomes);
            foreach(var _ in PlantRows(tile,data,batch)) { }
            trees+=batch.trees;
            rocks+=batch.rocks;
            return batch.bytes;
        }

        internal sealed class PlantBatch
        {
            public readonly int[] biomes;
            public int trees,rocks;
            public byte[] bytes;
            public PlantBatch(int[] counts) => biomes=counts;
        }

        internal IEnumerable<int> PlantRows(WorldChunk tile,TerrainData data,PlantBatch batch)
        {
            int size=grid.chunkSize;
            var terrain=data;
            var origin=new Vector2(tile.transform.position.x,tile.transform.position.z);
            var rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.Forest,tile.index.x,tile.index.y));
            float Rand() => (float)rng.NextDouble();
            using var buffer=new MemoryStream();
            using var writer=new BinaryWriter(buffer);
            // High three bits store habitat, low five bits encode expected clumps per square metre.
            for(int z=0;z<size;z++)
            for(int x=0;x<size;x++)
            {
                if(x==0 && z%8==0) yield return z;
                var p=origin+new Vector2(x+.5f,z+.5f);
                var habitat=Habitat(p,out _,out _,out float density);
                batch.biomes[(int)habitat]++;
                writer.Write((byte)(((int)habitat<<5)|Clamp(RoundToInt(density*10),0,31)));
            }
            for(int z=0;z<size;z+=CellSize)
            for(int x=0;x<size;x+=CellSize)
            {
                if(x==0) yield return z;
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
                    var habitat=Habitat(p,out float forest,out float stone,out _);
                    float roll=Rand(),species=Rand(),scale=Rand(),yaw=Rand()*360;
                    float u=local.x/size,v=local.y/size;
                    int variant=rng.Next(15);
                    bool rock=roll<stone;
                    // No boulder hangs in the bank at the edge of the map either.
                    if(rock ? terrain.GetSteepness(u,v)>50 : roll>=stone+forest*grid.recipe.trees || terrain.GetSteepness(u,v)>39) continue;
                    bool fir=species<(habitat==Biome.DenseForest ? .8f : .38f);
                    int model=rock ? Trees+variant%3 : (fir?0:5)+variant%5;
                    float height=terrain.GetInterpolatedHeight(u,v);
                    float factor=rock ? .48f+scale*1.1f : scale<.13f ? .35f+scale*2 : .68f+scale*.59f;
                    writer.Write((byte)model);
                    writer.Write(p.x);writer.Write(height-(rock ? .18f : .09f)*factor);writer.Write(p.y);
                    writer.Write(factor);writer.Write(yaw);
                    count++;
                    if(rock) batch.rocks++; else batch.trees++;
                }
                long end=buffer.Position;
                buffer.Position=header;
                writer.Write(count);
                buffer.Position=end;
            }
            batch.bytes=buffer.ToArray();
        }
    }
}
