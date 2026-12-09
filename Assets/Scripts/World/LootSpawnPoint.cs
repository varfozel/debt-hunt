using UnityEngine;

public class LootSpawnPoint : MonoBehaviour
{
    [SerializeField] private LootRarity spawnRarity = LootRarity.Common;
    [SerializeField] private string locationTag;

    private LootItem currentLoot;

    public LootRarity SpawnRarity => spawnRarity;
    public string LocationTag => locationTag;

    public bool IsEmpty
    {
        get
        {
            if (currentLoot == null)
                return true;

            if (currentLoot.IsInInventory)
                return true;

            float distSq = (currentLoot.transform.position - transform.position).sqrMagnitude;
            return distSq > 2.25f; // Moved away > 1.5m
        }
    }

    public void AssignSpawnedLoot(LootItem loot)
    {
        currentLoot = loot;
    }

    private void OnDrawGizmos()
    {
        Vector3 center = transform.position + Vector3.up * 0.2f;
        Vector3 size = new Vector3(0.38f, 0.38f, 0.38f);

        Color fill = spawnRarity == LootRarity.Rare
            ? new Color(1.0f, 0.82f, 0.12f, 0.38f)
            : new Color(0.25f, 0.85f, 0.72f, 0.32f);

        Color wire = spawnRarity == LootRarity.Rare
            ? new Color(1.0f, 0.88f, 0.18f, 0.95f)
            : new Color(0.32f, 0.95f, 0.82f, 0.95f);

        Gizmos.color = fill;
        Gizmos.DrawCube(center, size);

        Gizmos.color = wire;
        Gizmos.DrawWireCube(center, size);
    }
}
