using UnityEngine;

public class HuntingWeaponItem : LootItem
{
    [Header("Hunting Electro-Weapon Settings")]
    [SerializeField] private float range = 34f;
    [SerializeField] private float hitSphereRadius = 0.25f;
    [SerializeField] private float fireCooldown = 0.85f;
    [SerializeField] private float normalDamage = 10f;
    [SerializeField] private float exposedCriticalDamage = 40f;
    [SerializeField] private float shotNoiseRadius = 26f;

    private float nextFireTime;
    private AudioSource audioSource;
    private AudioClip synthShotClip;
    private Light muzzleLight;
    private float muzzleTimer;
    private LineRenderer arcLine;
    private float arcTimer;

    public override bool CanBeSold => false;

    // The campaign measures the shot on its own authority and only asks for the numbers and the light.
    internal bool Ready => Time.time >= nextFireTime;
    internal float Range => range;
    internal float Damage => normalDamage;
    internal float CriticalDamage => exposedCriticalDamage;
    internal float Loudness => shotNoiseRadius;

    internal bool Load()
    {
        if (!Ready) return false;
        nextFireTime = Time.time + fireCooldown;
        return true;
    }

    internal void Spark(GameObject actor, Vector3 from, Vector3 to)
    {
        nextFireTime = Mathf.Max(nextFireTime, Time.time + fireCooldown);
        EnsureAudioAndMuzzle();
        AudioClip clip = GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.electroSpearShotClip != null
            ? GameAudioLibrary.Instance.electroSpearShotClip
            : synthShotClip;
        GameAudioLibrary.Play3D(clip, from, 0.95f, 70f);
        muzzleLight.transform.position = from + (to - from).normalized * 0.8f;
        muzzleLight.enabled = true;
        muzzleTimer = 0.08f;
        PlayerHealth owner = actor != null ? actor.GetComponent<PlayerHealth>() : null;
        if (owner != null && owner == PlayerHealth.LocalPlayer)
        {
            PlayerCamera cam = actor.GetComponentInChildren<PlayerCamera>();
            if (cam != null) cam.TriggerCameraShake(0.08f, 0.14f);
        }
        ShowElectricDischargeVFX(from + (to - from).normalized * 0.7f + Vector3.down * 0.12f, to);
    }

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Інвентар заповнений (4/4)";

        return $"[E] Підібрати {ItemName} (ЛКМ: постріл для фінального полювання)";
    }

    private void Update()
    {
        if (muzzleTimer > 0f)
        {
            muzzleTimer -= Time.deltaTime;
            if (muzzleTimer <= 0f && muzzleLight != null)
                muzzleLight.enabled = false;
        }

        if (arcTimer > 0f)
        {
            arcTimer -= Time.deltaTime;
            if (arcTimer <= 0f && arcLine != null)
                arcLine.enabled = false;
        }
    }

    public override bool TryUse(GameObject user)
    {
        if (user == null || Time.time < nextFireTime)
            return false;

        nextFireTime = Time.time + fireCooldown;
        EnsureAudioAndMuzzle();

        Camera cam = user.GetComponentInChildren<Camera>();
        Vector3 origin = cam != null ? cam.transform.position : user.transform.position + Vector3.up * 1.5f;
        Vector3 dir = cam != null ? cam.transform.forward : user.transform.forward;

        AudioClip shotClip = GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.electroSpearShotClip != null
            ? GameAudioLibrary.Instance.electroSpearShotClip
            : synthShotClip;

        if (audioSource != null && shotClip != null)
            audioSource.PlayOneShot(shotClip, 0.85f);

        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            muzzleTimer = 0.08f;
        }

        PlayerCamera playerCam = user.GetComponentInChildren<PlayerCamera>();
        if (playerCam != null)
            playerCam.TriggerCameraShake(0.08f, 0.14f);

        Vector3 beamStart = muzzleLight != null ? muzzleLight.transform.position : origin + dir * 0.55f;
        Vector3 beamEnd = origin + dir * range;

        NoiseSystem.EmitNoise(origin, shotNoiseRadius, "HuntingWeapon");

        // SphereCast for forgiving dark-forest aiming while ignoring the shooter
        RaycastHit[] hits = Physics.SphereCastAll(origin, hitSphereRadius, dir, range, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTr = hits[i].transform;
            if (hitTr == null || hitTr == user.transform || hitTr.IsChildOf(user.transform))
                continue;

            beamEnd = hits[i].point;
            ShowElectricDischargeVFX(beamStart, beamEnd);

            WerewolfAI werewolf = hitTr.GetComponentInParent<WerewolfAI>();
            if (werewolf != null)
            {
                float dealt = werewolf.TakeWeaponDamage(normalDamage, exposedCriticalDamage, hits[i].point);
                Debug.Log(
                    $"[HuntingWeaponItem] Влучання у Вовкулаку! Шкода: {dealt:F0} " +
                    $"(Залишилось HP: {werewolf.CurrentHealth:F0}/{werewolf.MaxHealth:F0}).",
                    this);
                // Reusable weapon — return false so it stays in PlayerInventory
                return false;
            }

            // Shot stopped by wall/tree/rock
            Debug.Log($"[HuntingWeaponItem] Постріл влучив у перешкоду ({hitTr.name}).", this);
            return false;
        }

        ShowElectricDischargeVFX(beamStart, beamEnd);
        Debug.Log("[HuntingWeaponItem] Постріл у темряву (промах).", this);
        return false;
    }

    private void ShowElectricDischargeVFX(Vector3 from, Vector3 to)
    {
        if (arcLine != null)
        {
            const int segments = 6;
            arcLine.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(from, to, t);
                if (i > 0 && i < segments)
                    p += Random.insideUnitSphere * 0.14f;
                arcLine.SetPosition(i, p);
            }

            arcLine.enabled = true;
            arcTimer = 0.09f;
        }

        GameObject sparkBurst = new GameObject("ElectroImpactSparks");
        sparkBurst.transform.position = to;
        ParticleSystem ps = sparkBurst.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.duration = 0.25f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        main.startColor = new Color(0.48f, 0.92f, 1f, 1f);
        main.gravityModifier = 0.7f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;

        ParticleSystemRenderer pr = sparkBurst.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (s != null)
            {
                Material m = new Material(s);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.55f, 0.95f, 1f, 1f));
                pr.sharedMaterial = m;
            }
        }

        ps.Play();
        Destroy(sparkBurst, 0.65f);
    }

    private void EnsureAudioAndMuzzle()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.25f;
        }

        if (synthShotClip == null)
            synthShotClip = CreateElectroShotClip();

        if (muzzleLight == null)
        {
            GameObject flashObj = new GameObject("MuzzleFlash");
            flashObj.transform.SetParent(transform, false);
            flashObj.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            muzzleLight = flashObj.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(0.45f, 0.88f, 1.0f);
            muzzleLight.range = 14f;
            muzzleLight.intensity = 16f;
            muzzleLight.shadows = LightShadows.None;
            muzzleLight.enabled = false;
        }

        if (arcLine == null)
        {
            GameObject arcObj = new GameObject("ElectroArcLine");
            arcObj.transform.SetParent(transform, false);
            arcLine = arcObj.AddComponent<LineRenderer>();
            arcLine.useWorldSpace = true;
            arcLine.startWidth = 0.06f;
            arcLine.endWidth = 0.025f;
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (s != null)
            {
                Material m = new Material(s);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.45f, 0.95f, 1f, 1f));
                arcLine.sharedMaterial = m;
            }
            arcLine.startColor = new Color(0.65f, 0.98f, 1f, 1f);
            arcLine.endColor = new Color(0.25f, 0.72f, 1f, 0.85f);
            arcLine.enabled = false;
        }
    }

    private static AudioClip CreateElectroShotClip()
    {
        const int sampleRate = 22050;
        const int samples = 6000; // ~0.27s punchy electro-rifle crack
        float[] data = new float[samples];
        System.Random rng = new System.Random(404);

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float norm = i / (float)samples;
            float env = Mathf.Pow(1f - norm, 2.8f);
            float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * (norm < 0.12f ? 0.9f : 0.25f);
            float zap = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(580f, 110f, norm) * t) * 0.65f;
            data[i] = (crack + zap) * env * 0.6f;
        }

        AudioClip clip = AudioClip.Create("HuntingWeaponShot_Synth", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
