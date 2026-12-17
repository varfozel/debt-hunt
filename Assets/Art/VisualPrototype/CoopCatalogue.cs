using UnityEngine;

namespace DebtHunt.Art
{
    public sealed class CoopCatalogue : ScriptableObject
    {
        public GameObject playerPrefab, backpackPrefab;
        [System.Serializable]
        public struct Entry { public GameObject prefab; public string guid; }
        public Entry[] identities;
        public static CoopCatalogue Load() => Resources.Load<CoopCatalogue>("BorealCoop");
    }
}
