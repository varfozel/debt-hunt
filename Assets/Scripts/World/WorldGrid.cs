using UnityEngine;

namespace DebtHunt.World
{
    // Coordinates are metres from the map centre. Points and routes are shared by all tiles.
    [DisallowMultipleComponent]
    public sealed class WorldGrid : MonoBehaviour
    {
        public enum Site { Base, Sawmill, RadioTower, Settlement, Storage, DeepForest, Junction }

        [System.Serializable]
        public struct Route
        {
            public Site from, to;
            public float width;
            public Vector3[] points;
        }

        public int seed, size, chunkSize, resolution;
        public float relief;
        public bool roads;
        public Vector3[] sites;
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

        void Awake() => Connect();
    }
}
