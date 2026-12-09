using UnityEngine;

public class FuelSpawnPoint : MonoBehaviour
{
    [SerializeField] private string locationTag;

    public string LocationTag => locationTag;

    private void OnDrawGizmos()
    {
        Vector3 center = transform.position + Vector3.up * 0.275f;
        Vector3 size = new Vector3(0.36f, 0.55f, 0.22f);

        Gizmos.color = new Color(0.95f, 0.28f, 0.15f, 0.35f);
        Gizmos.DrawCube(center, size);

        Gizmos.color = new Color(1f, 0.55f, 0.15f, 0.95f);
        Gizmos.DrawWireCube(center, size);
    }
}
