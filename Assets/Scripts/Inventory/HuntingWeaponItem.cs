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

    public override bool CanBeSold => false;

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

        if (audioSource != null && synthShotClip != null)
            audioSource.PlayOneShot(synthShotClip, 0.85f);

        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            muzzleTimer = 0.08f;
        }

        NoiseSystem.EmitNoise(origin, shotNoiseRadius, "HuntingWeapon");

        // SphereCast for forgiving dark-forest aiming while ignoring the shooter
        RaycastHit[] hits = Physics.SphereCastAll(origin, hitSphereRadius, dir, range, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hitTr = hits[i].transform;
            if (hitTr == null || hitTr == user.transform || hitTr.IsChildOf(user.transform))
                continue;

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

        Debug.Log("[HuntingWeaponItem] Постріл у темряву (промах).", this);
        return false;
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
