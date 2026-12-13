using UnityEngine;
using UnityEngine.AI;

public class ElectricFence : MonoBehaviour
{
    [Header("Barrier Components")]
    [SerializeField] private Collider barrierCollider;
    [SerializeField] private NavMeshObstacle navMeshObstacle;
    [SerializeField] private Renderer[] barrierRenderers;

    [Header("Materials")]
    [SerializeField] private Material poweredMaterial;
    [SerializeField] private Material unpoweredMaterial;

    [Header("VFX & Audio")]
    [SerializeField] private ParticleSystem sparkParticles;
    [SerializeField] private AudioSource crackleAudioSource;
    [SerializeField] private AudioClip crackleClip;

    [Header("Options")]
    [SerializeField] private bool disableVisualWhenUnpowered = false;

    public bool IsPowered { get; private set; }
    public Collider BarrierCollider => barrierCollider;
    public NavMeshObstacle NavMeshObstacle => navMeshObstacle;
    public ParticleSystem SparkParticles => sparkParticles;

    private void Awake()
    {
        if (barrierCollider == null)
            barrierCollider = GetComponent<Collider>();

        if (navMeshObstacle == null)
            navMeshObstacle = GetComponent<NavMeshObstacle>();

        if (sparkParticles == null)
            sparkParticles = GetComponentInChildren<ParticleSystem>(true);

        if (crackleAudioSource == null)
            crackleAudioSource = GetComponent<AudioSource>();
    }

    public void SetPowered(bool powered)
    {
        IsPowered = powered;

        if (barrierCollider != null)
            barrierCollider.enabled = powered;

        if (navMeshObstacle != null)
        {
            navMeshObstacle.carving = true;
            navMeshObstacle.enabled = powered;
        }

        if (sparkParticles == null)
            sparkParticles = GetComponentInChildren<ParticleSystem>(true);

        if (sparkParticles != null)
        {
            var emission = sparkParticles.emission;
            emission.enabled = powered;

            if (powered)
            {
                if (!sparkParticles.isPlaying)
                    sparkParticles.Play();
            }
            else
            {
                sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (crackleAudioSource != null && Application.isPlaying)
        {
            AudioClip clip = crackleClip != null
                ? crackleClip
                : (GameAudioLibrary.Instance != null ? GameAudioLibrary.Instance.fenceCrackleLoopClip : null);

            if (powered && clip != null)
            {
                if (crackleAudioSource.clip != clip)
                    crackleAudioSource.clip = clip;
                crackleAudioSource.loop = true;
                if (!crackleAudioSource.isPlaying)
                    crackleAudioSource.Play();
            }
            else if (!powered && crackleAudioSource.isPlaying)
            {
                crackleAudioSource.Stop();
            }
        }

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
