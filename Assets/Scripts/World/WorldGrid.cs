using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Coordinates are metres from the map centre. Points and routes are shared by all tiles.
    [DisallowMultipleComponent]
    public sealed class WorldGrid : MonoBehaviour
    {
        public enum Site { Base=0, Sawmill=1, RadioTower=2, Settlement=3, Storage=4, DeepForest=5, Junction=6 }

        [System.Serializable]
        public struct Route
        {
            public Site from, to;
            public float width;
            public Vector3[] points;
        }

        public WorldRecipe recipe;
        public int seed, size, chunkSize, resolution;
        public float relief;
        public bool roads;
        public Vector3[] sites;
        public Vector3[] roadside,roadsideLinks;
        public WorldPoi[] library,locations;
        public Route[] routes;
        public WorldChunk[] chunks;
        public int Side => size/chunkSize;

        public WorldChunk At(int x,int z) =>
            x<0 || z<0 || x>=Side || z>=Side ? null : chunks[z*Side+x];

        public WorldChunk At(Vector3 position) => At(
            Mathf.FloorToInt((position.x+size*.5f)/chunkSize),
            Mathf.FloorToInt((position.z+size*.5f)/chunkSize));

        public void Connect()
        {
            foreach (var c in chunks)
            {
                int x=c.index.x, z=c.index.y;
                c.surface.SetNeighbors(At(x-1,z)?.surface,At(x,z+1)?.surface,
                    At(x+1,z)?.surface,At(x,z-1)?.surface);
            }
        }

        public WorldCampaign Campaign { get; private set; }

        Spot[] spots;
        // Asked for the first time when ground, roads and places are finished.
        internal Spot[] Spots => spots ??= WorldSpots.Plan(this);

        // Called once by the campaign owner before gameplay. Never regenerate on chunk activation.
        public void Begin(WorldCampaign campaign)
        {
            foreach(var _ in Generate(campaign)) { }
        }

        internal IEnumerable<string> Generate(WorldCampaign campaign)
        {
            if(!Application.IsPlaying(gameObject) || Campaign!=null)
                throw new System.InvalidOperationException("Start a campaign once per world scene");
            var settings=campaign.recipe;
            if(settings.Problem(this) is string issue) throw new System.InvalidOperationException(issue);
            var stream=GetComponent<WorldStreamingController>();
            if(JsonUtility.ToJson(recipe)!=JsonUtility.ToJson(settings))
            {
                settings.Apply(this);
                stream.enabled=false;
                var field=new WorldLandscape(this);
                yield return "Roads";
                var batch=new WorldLandscape.PlantBatch(new int[6]);
                int index=0;
                foreach(var tile in chunks)
                {
                    var data=new TerrainData();
                    try
                    {
                        string stage=$"Terrain {++index}/{chunks.Length}";
                        foreach(var _ in field.PaintRows(tile,data,tile.surface.terrainData.terrainLayers)) yield return stage;
                        stage=$"Forest {index}/{chunks.Length}";
                        foreach(var _ in field.PlantRows(tile,data,batch)) yield return stage;
                        tile.surface.terrainData=data;
                        tile.generated=batch.bytes;
                        tile.GetComponent<TerrainCollider>().terrainData=data;
                        tile.surface.Flush();
                    }
                    finally
                    {
                        if(tile.surface.terrainData!=data) Destroy(data);
                    }
                }
                yield return "Places";
                Connect();
                yield return "Places";
                WorldPoi.Place(this,field);
                yield return "Places";
                stream.distance=settings.streaming;
                stream.vegetation=settings.vegetation;
                stream.lodScale=settings.lod;
                yield return "Collisions";
                stream.enabled=true;
            }
            spots=null;
            foreach(var stage in stream.PrepareTiles()) yield return stage;
            Campaign=campaign;
        }

        void Awake() => Connect();
    }
}
