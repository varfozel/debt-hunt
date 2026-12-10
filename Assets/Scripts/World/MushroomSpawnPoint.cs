using UnityEngine;

public enum MushroomBiomeType
{
    Forest,
    Swamp
}

public class MushroomSpawnPoint : MonoBehaviour
{
    [SerializeField] private MushroomBiomeType biomeType = MushroomBiomeType.Forest;
    [SerializeField] private string locationTag = "Forest";

    private LootItem currentMushroom;

    public MushroomBiomeType BiomeType => biomeType;
    public string LocationTag => locationTag;

    public bool IsEmpty
    {
        get
        {
            if (currentMushroom == null)
                return true;

            if (currentMushroom.IsInInventory)
                return true;

            float distSq = (currentMushroom.transform.position - transform.position).sqrMagnitude;
            return distSq > 2.25f;
        }
    }

    public void AssignSpawnedMushroom(LootItem mushroom)
    {
        currentMushroom = mushroom;
    }

    private void OnDrawGizmos()
    {
        Vector3 center = transform.position + Vector3.up * 0.16f;
        Color fill = biomeType == MushroomBiomeType.Swamp
            ? new Color(0.25f, 0.92f, 0.85f, 0.40f)
            : new Color(0.86f, 0.48f, 0.18f, 0.36f);
        Color wire = biomeType == MushroomBiomeType.Swamp
            ? new Color(0.32f, 1.0f, 0.92f, 0.95f)
            : new Color(0.96f, 0.58f, 0.24f, 0.95f);

        Gizmos.color = fill;
        Gizmos.DrawSphere(center, 0.24f);
        Gizmos.color = wire;
        Gizmos.DrawWireSphere(center, 0.24f);
    }
}
