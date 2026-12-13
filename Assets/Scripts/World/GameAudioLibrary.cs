using UnityEngine;

/// <summary>
/// Centralized runtime audio clip library wired to imported WAV assets in Assets/Audio/SFX and Assets/Audio/Music.
/// Provides clean one-shot 2D and 3D playback helpers so all gameplay scripts share consistent sound design.
/// </summary>
public class GameAudioLibrary : MonoBehaviour
{
    public static GameAudioLibrary Instance { get; private set; }

    [Header("Player Movement & Survival SFX")]
    public AudioClip stepGroundClip;
    public AudioClip stepWoodClip;
    public AudioClip stepSwampClip;
    public AudioClip breathTiredClip;
    public AudioClip flashlightClickClip;
    public AudioClip playerHurtClip;

    [Header("Base & Electrical Loops")]
    public AudioClip generatorHumLoopClip;
    public AudioClip fenceCrackleLoopClip;

    [Header("Inventory, Economy & Equipment SFX")]
    public AudioClip pickupLootClip;
    public AudioClip pickupForageClip;
    public AudioClip sellCoinsClip;
    public AudioClip flareHissClip;
    public AudioClip electroSpearShotClip;
    public AudioClip defibZapClip;

    [Header("Werewolf SFX")]
    public AudioClip werewolfGrowlClip;
    public AudioClip werewolfRoarClip;
    public AudioClip werewolfStepClip;
    public AudioClip werewolfStunClip;

    [Header("Music & Ambience Loops")]
    public AudioClip dayWindLoopClip;
    public AudioClip nightAmbientLoopClip;
    public AudioClip chaseTensionLoopClip;

    private AudioSource ui2DSource;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        ui2DSource = GetComponent<AudioSource>();
        if (ui2DSource == null)
            ui2DSource = gameObject.AddComponent<AudioSource>();

        ui2DSource.playOnAwake = false;
        ui2DSource.spatialBlend = 0f;
        ui2DSource.loop = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public static void Play2D(AudioClip clip, float volume = 0.65f, float pitchJitter = 0.05f)
    {
        if (clip == null)
            return;

        if (Instance != null && Instance.ui2DSource != null)
        {
            Instance.ui2DSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            Instance.ui2DSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }

    public static void Play3D(AudioClip clip, Vector3 position, float volume = 0.75f, float maxDistance = 24f, float pitchJitter = 0.08f)
    {
        if (clip == null)
            return;

        GameObject go = new GameObject($"SFX_{clip.name}");
        go.transform.position = position;

        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 1f;
        src.minDistance = 2f;
        src.maxDistance = Mathf.Max(4f, maxDistance);
        src.rolloffMode = AudioRolloffMode.Linear;
        src.volume = Mathf.Clamp01(volume);
        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.Play();

        Destroy(go, clip.length / Mathf.Max(0.25f, Mathf.Abs(src.pitch)) + 0.1f);
    }
}
