using UnityEngine;

namespace DebtHunt.World
{
    [DisallowMultipleComponent, RequireComponent(typeof(Terrain), typeof(TerrainCollider))]
    public sealed class WorldChunk : MonoBehaviour
    {
        public Vector2Int index;
        public Terrain surface;
        public TextAsset forest;
        [System.NonSerialized] public byte[] generated;
        void OnDestroy()
        {
            if(generated!=null && surface) Destroy(surface.terrainData);
        }
        public string Id => $"Tile_{index.x:D2}_{index.y:D2}";
    }
}
