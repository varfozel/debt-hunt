using System.Collections;
using UnityEngine;

public class DefibrillatorItem : LootItem
{
    [Header("Defibrillator Settings")]
    [SerializeField] private float useRange = 3.5f;
    [SerializeField] private int reviveHearts = 1;
    [SerializeField] private float dischargeNoiseRadius = 28f;
    [SerializeField] private float flashLightIntensity = 42f;
    [SerializeField] private float flashDuration = 0.55f;

    public override bool CanBeSold => false;

    public override string GetInteractionPrompt()
    {
        PlayerInventory localInv = PlayerInventory.LocalInventory;
        if (localInv != null && localInv.IsFull)
            return "Your pockets are full";

        return "[E] Take the defibrillator. Brings a friend back at their backpack";
    }

    public override bool TryUse(GameObject user)
    {
        if (user == null)
            return false;

        DeathBackpack targetBackpack = FindTargetBackpack(user);
        if (targetBackpack == null)
        {
            Debug.Log("[DefibrillatorItem] Поруч немає рюкзака загиблого напарника для воскресіння.", this);
            return false;
        }

        return TryReviveBackpack(targetBackpack, user);
    }

    public bool TryReviveBackpack(DeathBackpack backpack, GameObject rescuer)
    {
        if (backpack == null || !backpack.CanFieldRevive)
        {
            Debug.Log("[DefibrillatorItem] Цей рюкзак не має загиблого власника для воскресіння.", this);
            return false;
        }

        PlayerHealth fallenPlayer = backpack.OwnerHealth;

        if (backpack.IsNetworkActive)
        {
            // Server-authoritative networked field revive + loud noise broadcast
            backpack.RequestServerFieldRevive(reviveHearts, dischargeNoiseRadius);
        }
        else
        {
            Vector3 revivePos = backpack.transform.position + Vector3.up * 0.9f;
            Quaternion reviveRot = rescuer != null
                ? Quaternion.Euler(0f, rescuer.transform.eulerAngles.y, 0f)
                : Quaternion.identity;

            fallenPlayer.RespawnWithHearts(revivePos, reviveRot, reviveHearts);

            GameManager gm = GameManager.Instance;
            if (gm != null)
                gm.NotifyPlayerRevivedInField(fallenPlayer);

            PlayerInventory revivedInventory = fallenPlayer.GetComponent<PlayerInventory>();
            if (revivedInventory != null)
                backpack.TransferItemsTo(revivedInventory);

            NoiseSystem.EmitNoise(backpack.transform.position + Vector3.up * 0.8f, dischargeNoiseRadius, "Defibrillator");
        }

        Vector3 flashPos = backpack.transform.position + Vector3.up * 0.8f;
        SpawnDischargeFlashAndSound(flashPos);

        Debug.LogWarning(
            $"[DefibrillatorItem] РОЗРЯД! {fallenPlayer.name} миттєво воскрешений у полі з {reviveHearts} серцем! " +
            $"Гучний шум ({dischargeNoiseRadius:F0} м) приманює Вовкулаку!",
            fallenPlayer);

        OnSold(); // Despawns on server if networked, otherwise destroys locally
        return true;
    }

    private DeathBackpack FindTargetBackpack(GameObject user)
    {
        Camera cam = user.GetComponentInChildren<Camera>();
        if (cam != null)
        {
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, useRange))
            {
                if (hit.collider.TryGetComponent(out DeathBackpack directBag) && directBag.CanFieldRevive)
                    return directBag;
            }
        }

        // Fallback: closest DeathBackpack within useRange
        Collider[] nearby = Physics.OverlapSphere(user.transform.position + Vector3.up * 0.8f, useRange);
        DeathBackpack closest = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < nearby.Length; i++)
        {
            if (nearby[i].TryGetComponent(out DeathBackpack bag) && bag.CanFieldRevive)
            {
                float dSq = (bag.transform.position - user.transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    closest = bag;
                }
            }
        }

        return closest;
    }

    private void SpawnDischargeFlashAndSound(Vector3 position)
    {
        GameObject fxObj = new GameObject("Defibrillator_DischargeFX");
        fxObj.transform.position = position;

        Light flashLight = fxObj.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(0.55f, 0.92f, 1.0f);
        flashLight.range = 24f;
        flashLight.intensity = flashLightIntensity;
        flashLight.shadows = LightShadows.None;

        AudioSource audio = fxObj.AddComponent<AudioSource>();
        audio.spatialBlend = 1f;
        audio.minDistance = 4f;
        audio.maxDistance = 35f;
        AudioClip zapClip = GameAudioLibrary.Instance != null && GameAudioLibrary.Instance.defibZapClip != null
            ? GameAudioLibrary.Instance.defibZapClip
            : CreateDischargeClip();
        audio.PlayOneShot(zapClip, 0.95f);

        DefibFlashRunner runner = fxObj.AddComponent<DefibFlashRunner>();
        runner.Play(flashLight, flashDuration);
    }

    private static AudioClip CreateDischargeClip()
    {
        const int sampleRate = 22050;
        const int samples = 11000; // ~0.5s electric charge + snap discharge
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)sampleRate;
            float norm = i / (float)samples;
            float env = Mathf.Pow(1f - norm, 2.2f);
            float buzz = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(920f, 180f, norm) * t) * 0.6f
                       + Mathf.Sin(2f * Mathf.PI * 1600f * t) * 0.4f * (norm < 0.15f ? 1f : 0.25f);
            data[i] = buzz * env * 0.55f;
        }

        AudioClip clip = AudioClip.Create("DefibrillatorZap_Synth", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private class DefibFlashRunner : MonoBehaviour
    {
        public void Play(Light lightComp, float duration)
        {
            StartCoroutine(FadeRoutine(lightComp, duration));
        }

        private IEnumerator FadeRoutine(Light lightComp, float duration)
        {
            float startIntensity = lightComp.intensity;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                lightComp.intensity = Mathf.Lerp(startIntensity, 0f, t * t);
                yield return null;
            }

            Destroy(gameObject, 0.35f);
        }
    }
}
