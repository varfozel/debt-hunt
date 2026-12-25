using UnityEngine;
using Mirror;

public class FlareItem : LootItem
{
    [Header("Flare Settings")]
    [SerializeField] private float throwSpeed = 12f;
    [SerializeField] private float burnDuration = 8f;
    [SerializeField] private float blindRadius = 16f;
    [SerializeField] private float stunDuration = 4.5f;
    [SerializeField] private float exposedDuration = 7f;
    [SerializeField] private float flareNoiseRadius = 24f;

    private bool isLit;
    public bool Burning => isLit;
    [SyncVar] private double expires;

    [Server]
    public void Launch(Vector3 origin, Vector3 direction)
    {
        DropToWorldAuthoritative(origin,Quaternion.identity);
        expires = NetworkTime.time + burnDuration;
        IgniteAndThrow(origin,direction);
        RpcLaunch(origin,direction);
    }

    [ClientRpc]
    private void RpcLaunch(Vector3 origin, Vector3 direction)
    {
        if (!isServer && !isLit) IgniteAndThrow(origin,direction);
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!isServer && expires > NetworkTime.time)
        {
            IgniteAndThrow(transform.position,Vector3.zero);
            isFlying = false;
            burnTimer = (float)(expires-NetworkTime.time);
        }
    }
    private float burnTimer;
    private float blindPulseTimer;
    private Vector3 throwVelocity;
    private bool isFlying;
    private Light flareLight;
    private AudioSource audioSource;

    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        if (isLit)
            return "Сигнальний фаєр горить";

        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Інвентар заповнений (4/4)";

        return $"[E] Підібрати {ItemName} (ЛКМ: кинути й осліпити монстра)";
    }

    public override bool TryUse(GameObject user)
    {
        if (user == null || isLit)
            return false;

        Camera cam = user.GetComponentInChildren<Camera>();
        Vector3 launchOrigin = cam != null
            ? cam.transform.position + cam.transform.forward * 0.7f
            : user.transform.position + Vector3.up * 1.4f + user.transform.forward * 0.7f;
        Vector3 launchDir = cam != null ? (cam.transform.forward + Vector3.up * 0.22f).normalized : user.transform.forward;

        IgniteAndThrow(launchOrigin, launchDir);
        return true;
    }

    private void IgniteAndThrow(Vector3 origin, Vector3 direction)
    {
        isLit = true;
        isFlying = true;
        burnTimer = burnDuration;
        blindPulseTimer = 0f;
        throwVelocity = direction * throwSpeed;

        transform.SetParent(null);
        transform.position = origin;
        gameObject.SetActive(true);

        // Disable colliders so the lit flare doesn't block player or weapon raycasts
        Collider[] cols = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
            cols[i].enabled = false;

        flareLight = gameObject.AddComponent<Light>();
        flareLight.type = LightType.Point;
        flareLight.color = new Color(1.0f, 0.22f, 0.28f);
        flareLight.range = 24f;
        flareLight.intensity = 26f;
        flareLight.shadows = LightShadows.None;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 4f;
        audioSource.maxDistance = 32f;
        AudioClip hiss = GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.flareHissClip != null
            ? GameAudioLibrary.Instance.flareHissClip
            : CreateFlareIgniteClip();
        audioSource.PlayOneShot(hiss, 0.8f);

        SpawnFlareSparkParticles();

        NoiseSystem.EmitNoise(origin, flareNoiseRadius, "SignalFlare");
        Debug.Log($"[FlareItem] Запущено сигнальний фаєр! Радіус осліплення: {blindRadius:F0} м.", this);

        TryBlindWerewolf();
    }

    private void SpawnFlareSparkParticles()
    {
        GameObject psObj = new GameObject("FlareSparksVFX");
        psObj.transform.SetParent(transform, false);
        psObj.transform.localPosition = Vector3.up * 0.14f;

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.duration = burnDuration;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.25f, 0.18f, 1f),
            new Color(1.0f, 0.78f, 0.35f, 1f));
        main.gravityModifier = 0.55f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 90;

        var emission = ps.emission;
        emission.rateOverTime = 42f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.04f;

        ParticleSystemRenderer rend = psObj.GetComponent<ParticleSystemRenderer>();
        if (rend != null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (s != null)
            {
                Material m = new Material(s);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1f, 0.45f, 0.3f, 1f));
                rend.sharedMaterial = m;
            }
        }

        ps.Play();
    }

    private void Update()
    {
        if (!isLit)
            return;

        if (isFlying)
            UpdateFlight();

        burnTimer -= Time.deltaTime;
        if (flareLight != null)
        {
            float fade = Mathf.Clamp01(burnTimer / 1.5f);
            float flicker = 0.85f + Mathf.PerlinNoise(Time.time * 18f, 0f) * 0.35f;
            flareLight.intensity = 26f * flicker * fade;
        }

        // Keep blinding during initial intense flash window
        if (burnTimer > burnDuration - 3.0f)
        {
            blindPulseTimer -= Time.deltaTime;
            if (blindPulseTimer <= 0f)
            {
                blindPulseTimer = 0.25f;
                TryBlindWerewolf();
            }
        }

        if (burnTimer <= 0f)
        {
            if (isServer) NetworkServer.Destroy(gameObject);
            else if (!IsNetworkActive) Destroy(gameObject);
        }
    }

    private void UpdateFlight()
    {
        float dt = Time.deltaTime;
        throwVelocity += Vector3.down * 18f * dt;
        Vector3 step = throwVelocity * dt;
        float dist = step.magnitude;

        if (dist > 0.001f && Physics.Raycast(transform.position, step / dist, out RaycastHit hit, dist + 0.15f, ~0, QueryTriggerInteraction.Ignore))
        {
            transform.position = hit.point + hit.normal * 0.12f;
            isFlying = false;
            NoiseSystem.EmitNoise(transform.position, flareNoiseRadius, "SignalFlare");
            TryBlindWerewolf();
            return;
        }

        transform.position += step;
        transform.Rotate(Vector3.right * 320f * dt);
    }

    private void TryBlindWerewolf()
    {
        if (IsNetworkActive && !isServer) return;
        for (int i = 0; i < WerewolfAI.All.Count; i++)
        {
            WerewolfAI werewolf = WerewolfAI.All[i];
            if (werewolf == null || !werewolf.IsActiveInWorld || werewolf.IsDead)
                continue;

            float dist = Vector3.Distance(transform.position, werewolf.transform.position);
            if (dist <= blindRadius)
                werewolf.ApplyFlareBlind(stunDuration, exposedDuration);
        }
    }

    private static AudioClip CreateFlareIgniteClip()
    {
        const int sampleRate = 22050;
        const int samples = 22050; // 1.0s hiss + pop
        float[] data = new float[samples];
        System.Random rng = new System.Random(77);

        for (int i = 0; i < samples; i++)
        {
            float norm = i / (float)samples;
            float env = norm < 0.06f ? (norm / 0.06f) : Mathf.Pow(1f - norm, 1.4f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            data[i] = noise * env * 0.35f;
        }

        AudioClip clip = AudioClip.Create("FlareHiss_Synth", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
