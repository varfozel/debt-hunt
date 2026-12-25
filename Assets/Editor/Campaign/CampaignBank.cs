using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DebtHunt.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DebtHunt.EditorTools
{
    // The default world lies in the project, all others are made when the game starts. When the generator got the bank at the edge of the map,
    // the kept world still had none. This raises the outermost strip of its tiles: heights, paint and plants. The scene, the places and
    // everything farther than 21 m from the edge stay as they are. A second run finds the bank and changes nothing.
    public static class CampaignBank
    {
        const int Stone=3;                                              // ForestFloor, TrailDirt, SwampMud, MossyStone

        [MenuItem("Debt Hunt/Raise the Edge of the Default World")]
        public static void Raise() => Debug.Log("[bank] "+Work());

        // For the command line. Exit code 0: the bank is there. 1: not possible, nothing was written.
        public static void Run()
        {
            int code=0;
            try { Raise(); }
            catch(Exception e) { Debug.LogException(e); code=1; }
            EditorApplication.Exit(code);
        }

        static string Work()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Leave Play Mode first.");
            var scene=SceneManager.GetSceneByPath(CampaignBuild.Scene);
            bool opened=!scene.isLoaded;
            if(opened) scene=EditorSceneManager.OpenScene(CampaignBuild.Scene,OpenSceneMode.Additive);
            var spare=new GameObject("Bank") {hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var grid=scene.GetRootGameObjects().Select(o=>o.GetComponent<WorldGrid>()).Single(g=>g);
                // The generator lays out places and roads while it is created. It does so on a spare grid, not on the one in the scene.
                var copy=spare.AddComponent<WorldGrid>();
                grid.recipe.Apply(copy);
                return Raise(grid,new WorldLandscape(copy));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(spare);
                if(opened) EditorSceneManager.CloseScene(scene,true);
            }
        }

        static Vector2 Origin(WorldGrid grid,WorldChunk tile) => new Vector2(tile.index.x,tile.index.y)*grid.chunkSize-Vector2.one*(grid.size*.5f);

        static string Raise(WorldGrid grid,WorldLandscape land)
        {
            var work=new List<(WorldChunk tile,float[,] heights)>();
            int raised=0,there=0,odd=0;
            float worst=0;
            foreach(var tile in grid.chunks)
            {
                var data=tile.surface.terrainData;
                int n=data.heightmapResolution-1;
                var origin=Origin(grid,tile);
                var heights=data.GetHeights(0,0,n+1,n+1);
                bool mine=false;
                for(int z=0;z<=n;z++)
                for(int x=0;x<=n;x++)
                {
                    var p=origin+new Vector2(x,z)*(grid.chunkSize/(float)n);
                    float bank=land.Bank(p);
                    if(bank<=0) continue;
                    float old=heights[z,x]*data.size.y,want=land.Sample(p,out _,out _);
                    if(Mathf.Abs(old-want)<.05f) { there++; continue; }
                    if(Mathf.Abs(old+bank-want)>.05f) { odd++; worst=Mathf.Max(worst,Mathf.Abs(old+bank-want)); continue; }
                    heights[z,x]=want/data.size.y;
                    raised++;
                    mine=true;
                }
                if(mine) work.Add((tile,heights));
            }
            // First everything is compared, then something is written.
            if(odd>0) throw new InvalidOperationException($"The ground at the edge was not made by this generator: {odd} points differ, up to {worst:0.00} m. Nothing was changed.");
            if(raised==0) return $"the bank is already there, {there} points";
            int gone=0,moved=0;
            foreach(var (tile,heights) in work)
            {
                var data=tile.surface.terrainData;
                string plants=AssetDatabase.GetAssetPath(tile.forest);
                if(data.alphamapLayers!=Stone+1 || !File.Exists(plants)) throw new InvalidDataException(tile.Id);
                Undo.ClearUndo(data);
                data.SetHeights(0,0,heights);
                Paint(grid,tile,land);
                EditorUtility.SetDirty(data);
                File.WriteAllBytes(plants,Replant(grid,tile,land,tile.forest.bytes,ref gone,ref moved));
                AssetDatabase.ImportAsset(plants,ImportAssetOptions.ForceSynchronousImport);
            }
            AssetDatabase.SaveAssets();
            return $"{raised} points raised on {work.Count} tiles, {moved} plants set on the new ground, {gone} left out because it is too steep";
        }

        static void Paint(WorldGrid grid,WorldChunk tile,WorldLandscape land)
        {
            var data=tile.surface.terrainData;
            int n=data.alphamapResolution;
            var origin=Origin(grid,tile);
            var paint=data.GetAlphamaps(0,0,n,n);
            for(int z=0;z<n;z++)
            for(int x=0;x<n;x++)
            {
                float share=Mathf.Clamp01(land.Bank(origin+new Vector2(x,z)*(grid.chunkSize/(float)(n-1)))*.5f),dry=paint[z,x,0]+paint[z,x,Stone];
                if(share<=0) continue;
                float rock=Mathf.Max(dry*share,paint[z,x,Stone]);
                paint[z,x,0]=dry-rock;
                paint[z,x,Stone]=rock;
            }
            data.SetAlphamaps(0,0,paint);
        }

        // The file of the plants: one byte of habitat and density for every square metre, then the trees and boulders cell by cell.
        static byte[] Replant(WorldGrid grid,WorldChunk tile,WorldLandscape land,byte[] old,ref int gone,ref int moved)
        {
            int size=grid.chunkSize;
            float half=grid.size*.5f;
            var data=tile.surface.terrainData;
            var origin=Origin(grid,tile);
            using var reader=new BinaryReader(new MemoryStream(old));
            using var buffer=new MemoryStream();
            using var writer=new BinaryWriter(buffer);
            for(int z=0;z<size;z++)
            for(int x=0;x<size;x++)
            {
                int ground=reader.ReadByte();
                float bare=1-Mathf.Clamp01(land.Bank(origin+new Vector2(x+.5f,z+.5f)));
                writer.Write((byte)(ground&0xe0|Mathf.RoundToInt((ground&0x1f)*bare)));
            }
            int side=Mathf.CeilToInt(size/(float)WorldStreamingController.CellSize);
            for(int cell=0;cell<side*side;cell++)
            {
                int count=reader.ReadUInt16(),kept=0;
                long header=buffer.Position;
                writer.Write((ushort)0);
                for(int i=0;i<count;i++)
                {
                    byte model=reader.ReadByte();
                    var at=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    float factor=reader.ReadSingle(),yaw=reader.ReadSingle();
                    if(half-Mathf.Max(Mathf.Abs(at.x),Mathf.Abs(at.z))<21)
                    {
                        bool rock=model>=WorldStreamingController.Trees;
                        float u=(at.x-origin.x)/size,v=(at.z-origin.y)/size;
                        if(data.GetSteepness(u,v)>(rock ? 50 : 39)) { gone++; continue; }
                        at.y=data.GetInterpolatedHeight(u,v)-(rock ? .18f : .09f)*factor;
                        moved++;
                    }
                    writer.Write(model);
                    writer.Write(at.x);
                    writer.Write(at.y);
                    writer.Write(at.z);
                    writer.Write(factor);
                    writer.Write(yaw);
                    kept++;
                }
                long end=buffer.Position;
                buffer.Position=header;
                writer.Write((ushort)kept);
                buffer.Position=end;
            }
            if(reader.BaseStream.Position!=reader.BaseStream.Length) throw new InvalidDataException(tile.Id);
            return buffer.ToArray();
        }
    }
}
