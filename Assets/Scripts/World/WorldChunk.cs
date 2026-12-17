using UnityEngine;

namespace DebtHunt.World
{
    [DisallowMultipleComponent, RequireComponent(typeof(Terrain), typeof(TerrainCollider))]
    public sealed class WorldChunk : MonoBehaviour
    {
        public Vector2Int index;
        public Terrain surface;
        public TextAsset forest;
        public string Id => $"Tile_{index.x:D2}_{index.y:D2}";
    }
}
