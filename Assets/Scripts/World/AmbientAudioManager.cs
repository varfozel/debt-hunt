using UnityEngine;

/// <summary>
/// Atmospheric forest audio manager synchronized with DayNightCycle:
/// - Daytime: gentle wind rushing through pine canopies
/// - Nighttime: eerie low drone + periodic distant wolf howls and twig snaps
/// Automatically synthesizes procedural fallback AudioClips when no external AudioClips are assigned.
/// </summary>
public class AmbientAudioManager : MonoBehaviour
{
    public static AmbientAudioManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private DayNightCycle dayNightCycle;

    [Header("Optional Custom AudioClips (Synthesized if empty)")]
    [SerializeField] private AudioClip dayWindLoopClip;
    [SerializeField] private AudioClip nightDroneLoopClip;
    [SerializeField] private AudioClip chaseMusicLoopClip;
    [SerializeField] private AudioClip[] nightHowlClips;
    [SerializeField] private AudioClip[] nightTwigSnapClips;

    [Header("Mix & Crossfade")]
    [SerializeField] [Range(0f, 1f)] private float dayWindVolume = 0.24f;
    [SerializeField] [Range(0f, 1f)] private float nightDroneVolume = 0.30f;
    [SerializeField] [Range(0f, 1f)] private float chaseMusicVolume = 0.42f;
    [SerializeField] [Range(0f, 1f)] private float nightEventVolume = 0.26f;
    [SerializeField] private float crossfadeDuration = 3.5f;
    [SerializeField] private float chaseFadeInDuration = 0.75f;
    [SerializeField] private float chaseFadeOutDuration = 3.2f;

    [Header("Night Random Ambient Events")]
    [SerializeField] private float minNightEventInterval = 10f;
    [SerializeField] private float maxNightEventInterval = 22f;

    private AudioSource dayWindSource;
    private AudioSource nightDroneSource;
    private AudioSource chaseMusicSource;
    private AudioSource nightEventSource;

    private AudioClip synthDayWind;
    private AudioClip synthNightDrone;
    private AudioClip synthChaseMusic;
    private AudioClip synthHowl;
    private AudioClip synthTwigSnap;

    private float nightBlend;
    private float chaseBlend;
    private float nextNightEventTimer;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        SetupAudioSources();
        EnsureSynthesizedClips();
    }

    private void Start()
    {
        ResolveDayNightCycle();

        bool isNightNow = dayNightCycle != null && dayNightCycle.IsNight;
        nightBlend = isNightNow ? 1f : 0f;
        ApplyLoopVolumes();
        StartLoops();
        ResetNightEventTimer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (dayNightCycle == null)
            ResolveDayNightCycle();

        bool isNight = dayNightCycle != null && dayNightCycle.IsNight;
        float targetBlend = isNight ? 1f : 0f;
        float rate = crossfadeDuration > 0.05f ? (Time.deltaTime / crossfadeDuration) : 1f;
        nightBlend = Mathf.MoveTowards(nightBlend, targetBlend, rate);

        bool isChased = false;
        for (int i = 0; i < WerewolfAI.All.Count; i++)
            isChased |= WerewolfAI.All[i] != null && WerewolfAI.All[i].IsChasingPlayer;
        float chaseTarget = isChased ? 1f : 0f;
        float chaseRate = isChased
            ? (chaseFadeInDuration > 0.05f ? Time.deltaTime / chaseFadeInDuration : 1f)
            : (chaseFadeOutDuration > 0.05f ? Time.deltaTime / chaseFadeOutDuration : 1f);
        chaseBlend = Mathf.MoveTowards(chaseBlend, chaseTarget, chaseRate);

        ApplyLoopVolumes();

        if (isNight && nightBlend > 0.65f)
        {
            nextNightEventTimer -= Time.deltaTime;
            if (nextNightEventTimer <= 0f)
            {
                PlayRandomNightOneShot();
                ResetNightEventTimer();
            }
        }
    }

    private void SetupAudioSources()
    {
        dayWindSource = CreateChildAudioSource("Ambient_DayWind", loop: true);
        nightDroneSource = CreateChildAudioSource("Ambient_NightDrone", loop: true);
        chaseMusicSource = CreateChildAudioSource("Ambient_ChaseTension", loop: true);
        nightEventSource = CreateChildAudioSource("Ambient_NightEvents", loop: false);
    }

    private AudioSource CreateChildAudioSource(string childName, bool loop)
    {
        Transform existing = transform.Find(childName);
        GameObject obj = existing != null ? existing.gameObject : new GameObject(childName);
        obj.transform.SetParent(transform, false);

        AudioSource src = obj.GetComponent<AudioSource>();
        if (src == null)
            src = obj.AddComponent<AudioSource>();

        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0f; // 2D stereo ambient bed
        src.volume = 0f;
        return src;
    }

    private void EnsureSynthesizedClips()
    {
        if (dayWindLoopClip == null)
            synthDayWind = CreateDayWindLoopClip();

        if (nightDroneLoopClip == null)
            synthNightDrone = CreateNightDroneLoopClip();

        if (chaseMusicLoopClip == null)
            synthChaseMusic = CreateChaseTensionLoopClip();

        if (nightHowlClips == null || nightHowlClips.Length == 0)
            synthHowl = CreateDistantHowlClip();

        if (nightTwigSnapClips == null || nightTwigSnapClips.Length == 0)
            synthTwigSnap = CreateTwigSnapClip();
    }

    private void StartLoops()
    {
        GameAudioLibrary lib = GameAudioLibrary.Instance;

        AudioClip dayClip = dayWindLoopClip != null
            ? dayWindLoopClip
            : (lib != null && lib.dayWindLoopClip != null ? lib.dayWindLoopClip : synthDayWind);
        if (dayWindSource != null && dayClip != null)
        {
            dayWindSource.clip = dayClip;
            if (!dayWindSource.isPlaying)
                dayWindSource.Play();
        }

        AudioClip nightClip = nightDroneLoopClip != null
            ? nightDroneLoopClip
            : (lib != null && lib.nightAmbientLoopClip != null ? lib.nightAmbientLoopClip : synthNightDrone);
        if (nightDroneSource != null && nightClip != null)
        {
            nightDroneSource.clip = nightClip;
            if (!nightDroneSource.isPlaying)
                nightDroneSource.Play();
        }

        AudioClip chaseClip = chaseMusicLoopClip != null
            ? chaseMusicLoopClip
            : (lib != null && lib.chaseTensionLoopClip != null ? lib.chaseTensionLoopClip : synthChaseMusic);
        if (chaseMusicSource != null && chaseClip != null)
        {
            chaseMusicSource.clip = chaseClip;
            if (!chaseMusicSource.isPlaying)
                chaseMusicSource.Play();
        }
    }

    private void ApplyLoopVolumes()
    {
        float chaseDuck = 1f - chaseBlend * 0.45f;

        if (dayWindSource != null)
            dayWindSource.volume = dayWindVolume * (1f - nightBlend * 0.72f) * chaseDuck;

        if (nightDroneSource != null)
            nightDroneSource.volume = nightDroneVolume * nightBlend * chaseDuck;

        if (chaseMusicSource != null)
            chaseMusicSource.volume = chaseMusicVolume * chaseBlend;
    }

    private void PlayRandomNightOneShot()
    {
        if (nightEventSource == null)
            return;

        bool playHowl = Random.value < 0.48f;
        AudioClip clip = null;

        if (playHowl)
        {
            clip = PickRandomClip(nightHowlClips) ?? synthHowl;
            nightEventSource.pitch = Random.Range(0.86f, 1.08f);
        }
        else
        {
            clip = PickRandomClip(nightTwigSnapClips) ?? synthTwigSnap;
            nightEventSource.pitch = Random.Range(0.82f, 1.24f);
        }

        if (clip == null)
            return;

        // Subtle stereo pan to make distant forest sounds feel directional around the player
        nightEventSource.panStereo = Random.Range(-0.85f, 0.85f);
        nightEventSource.PlayOneShot(clip, nightEventVolume * Random.Range(0.65f, 1.0f));
    }

    private void ResetNightEventTimer()
    {
        float minT = Mathf.Max(3f, minNightEventInterval);
        float maxT = Mathf.Max(minT, maxNightEventInterval);
        nextNightEventTimer = Random.Range(minT, maxT);
    }

    private void ResolveDayNightCycle()
    {
        if (dayNightCycle != null)
            return;

        dayNightCycle = DayNightCycle.Active != null ? DayNightCycle.Active : FindFirstObjectByType<DayNightCycle>();
    }

    private static AudioClip PickRandomClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0)
            return null;

        AudioClip picked = clips[Random.Range(0, clips.Length)];
        return picked;
    }

    #region Procedural Ambient Clip Synthesizers

    private static AudioClip CreateDayWindLoopClip()
    {
        const int sampleRate = 22050;
        const int lengthSeconds = 8;
        const int totalSamples = sampleRate * lengthSeconds;
        float[] data = new float[totalSamples];

        System.Random rng = new System.Random(101);
        float lp1 = 0f;
        float lp2 = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)sampleRate;
            float phase = (i / (float)totalSamples) * Mathf.PI * 2f;

            // Seamless looping breeze gusts
            float gust = 0.55f + 0.30f * Mathf.Sin(phase) + 0.15f * Mathf.Sin(phase * 3f + 1.1f);
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // Soft low-pass filter to emulate rustling pine needles & gentle wind
            lp1 += (white - lp1) * 0.045f;
            lp2 += (lp1 - lp2) * 0.032f;

            float whistle = Mathf.Sin(2f * Mathf.PI * (240f + Mathf.Sin(phase * 2f) * 35f) * t) * 0.015f;
            data[i] = Mathf.Clamp((lp2 * 2.6f + whistle) * gust * 0.45f, -0.8f, 0.8f);
        }

        AudioClip clip = AudioClip.Create("DayWindCanopy_Synth", totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateNightDroneLoopClip()
    {
        const int sampleRate = 22050;
        const int lengthSeconds = 8;
        const int totalSamples = sampleRate * lengthSeconds;
        float[] data = new float[totalSamples];

        System.Random rng = new System.Random(202);
        float lp = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)sampleRate;
            float loopPhase = (i / (float)totalSamples) * Mathf.PI * 2f;

            // Eerie pulsing sub-bass horror drone + cold night air
            float pulse = 0.65f + 0.35f * Mathf.Sin(loopPhase * 2f);
            float drone =
                Mathf.Sin(2f * Mathf.PI * 48f * t) * 0.34f +
                Mathf.Sin(2f * Mathf.PI * 71.5f * t) * 0.18f +
                Mathf.Sin(2f * Mathf.PI * 96f * t) * 0.08f;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (white - lp) * 0.018f;

            data[i] = Mathf.Clamp((drone * pulse + lp * 1.4f) * 0.42f, -0.85f, 0.85f);
        }

        AudioClip clip = AudioClip.Create("NightHorrorDrone_Synth", totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateDistantHowlClip()
    {
        const int sampleRate = 22050;
        const int totalSamples = (int)(sampleRate * 3.2f);
        float[] data = new float[totalSamples];

        float phase = 0f;
        for (int i = 0; i < totalSamples; i++)
        {
            float norm = i / (float)totalSamples;

            // Rise up to a haunting wolf howl peak, then fall gently
            float freq;
            if (norm < 0.25f)
                freq = Mathf.Lerp(260f, 510f, norm / 0.25f);
            else if (norm < 0.62f)
                freq = 510f + Mathf.Sin(norm * 24f) * 10f;
            else
                freq = Mathf.Lerp(510f, 300f, (norm - 0.62f) / 0.38f);

            phase += 2f * Mathf.PI * freq / sampleRate;

            float env = Mathf.Sin(Mathf.Clamp01(norm) * Mathf.PI);
            env = Mathf.Pow(env, 0.7f);

            float wave = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2f) * 0.22f + Mathf.Sin(phase * 3f) * 0.08f;
            data[i] = wave * env * 0.38f;
        }

        AudioClip clip = AudioClip.Create("DistantWolfHowl_Synth", totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateTwigSnapClip()
    {
        const int sampleRate = 22050;
        const int totalSamples = (int)(sampleRate * 0.35f);
        float[] data = new float[totalSamples];
        System.Random rng = new System.Random(303);

        for (int i = 0; i < totalSamples; i++)
        {
            float norm = i / (float)totalSamples;
            float snap1 = norm < 0.14f ? Mathf.Pow(1f - norm / 0.14f, 3.2f) : 0f;
            float snap2 = (norm > 0.22f && norm < 0.40f) ? Mathf.Pow(1f - (norm - 0.22f) / 0.18f, 3.5f) * 0.7f : 0f;
            float crack = (float)(rng.NextDouble() * 2.0 - 1.0);
            float woodTone = Mathf.Sin(2f * Mathf.PI * 820f * (i / (float)sampleRate));

            data[i] = (crack * 0.7f + woodTone * 0.3f) * (snap1 + snap2) * 0.65f;
        }

        AudioClip clip = AudioClip.Create("ForestTwigSnap_Synth", totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateChaseTensionLoopClip()
    {
        const int sampleRate = 22050;
        const int totalSamples = sampleRate * 4;
        float[] data = new float[totalSamples];

        for (int i = 0; i < totalSamples; i++)
        {
            float t = i / (float)sampleRate;
            float beatU = (t * 2.0f) % 1.0f;
            float kick = Mathf.Sin(2f * Mathf.PI * (82f - 48f * beatU) * beatU) * Mathf.Exp(-beatU * 9.5f) * 0.6f;
            float pulse = Mathf.Sin(2f * Mathf.PI * 55f * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 2f * t)) * 0.35f;
            data[i] = Mathf.Clamp((kick + pulse) * 0.65f, -0.85f, 0.85f);
        }

        AudioClip clip = AudioClip.Create("ChaseTension_Synth", totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    #endregion
}
