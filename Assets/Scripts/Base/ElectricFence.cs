using UnityEngine;

public class ElectricFence : MonoBehaviour
{
    [Header("Barrier Components")]
    [SerializeField] private Collider barrierCollider;
    [SerializeField] private Renderer[] barrierRenderers;

    [Header("Materials")]
    [SerializeField] private Material poweredMaterial;
    [SerializeField] private Material unpoweredMaterial;

    [Header("Options")]
    [SerializeField] private bool disableVisualWhenUnpowered = false;

    public bool IsPowered { get; private set; }

    private void Awake()
    {
        if (barrierCollider == null)
            barrierCollider = GetComponent<Collider>();
    }

    public void SetPowered(bool powered)
    {
        IsPowered = powered;

        if (barrierCollider != null)
            barrierCollider.enabled = powered;

        if (barrierRenderers == null)
            return;

        Material targetMaterial = powered ? poweredMaterial : unpoweredMaterial;

        for (int i = 0; i < barrierRenderers.Length; i++)
        {
            Renderer rend = barrierRenderers[i];
            if (rend == null)
                continue;

            if (disableVisualWhenUnpowered)
                rend.enabled = powered;
            else
                rend.enabled = true;

            if (targetMaterial != null)
                rend.sharedMaterial = targetMaterial;
        }
    }
}
