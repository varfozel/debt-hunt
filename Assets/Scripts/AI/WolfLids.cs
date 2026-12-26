using UnityEngine;

/// <summary>
/// The light of his eyes belongs behind his lids. The glow that is seen from far away is a card in front of the eye and knows nothing of them:
/// without this he lies asleep with two burning points. Here it goes out as the lids close, so he also blinks from far away, and it fades when he dies.
/// Sits on the figure beside the Animator and needs nothing from anybody.
/// </summary>
[DisallowMultipleComponent]
public sealed class WolfLids : MonoBehaviour
{
    private const float Narrow = 27f, Shut = 35f;           // degrees the upper lid has come down: he howls below the first, sleeps and blinks above the second
    private const float Dying = 2.5f;                       // seconds

    private static readonly int Glow = Shader.PropertyToID("_Glow"), GlowFar = Shader.PropertyToID("_GlowFar"), Shine = Shader.PropertyToID("_Shine"), IrisTint = Shader.PropertyToID("_IrisTint");
    private static readonly int IsDead = Animator.StringToHash("IsDead");

    private Animator animator;
    private Transform left, right;
    private Quaternion leftOpen, rightOpen;                 // as he was built, whatever clip holds him now
    private Renderer[] eyes;
    private MaterialPropertyBlock block;
    private float shownLids = 1f, shownLife = 1f, life = 1f;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>(true);
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
        {
            if (bone.name == "LidUp_L") left = bone;
            else if (bone.name == "LidUp_R") right = bone;
        }
        eyes = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.sharedMaterial && r.sharedMaterial.HasProperty(GlowFar));
        if (!left || !right || eyes.Length == 0) { enabled = false; return; }
        leftOpen = Built(left);
        rightOpen = Built(right);
        block = new MaterialPropertyBlock();
    }

    private Quaternion Built(Transform bone)
    {
        foreach (SkinnedMeshRenderer skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform[] bones = skin.bones;
            int own = System.Array.IndexOf(bones, bone), above = System.Array.IndexOf(bones, bone.parent);
            if (own < 0 || above < 0 || !skin.sharedMesh) continue;
            Matrix4x4[] bind = skin.sharedMesh.bindposes;
            if (own < bind.Length && above < bind.Length) return (bind[above] * bind[own].inverse).rotation;
        }
        return bone.localRotation;
    }

    private void LateUpdate()
    {
        float down = Mathf.Min(Quaternion.Angle(leftOpen, left.localRotation), Quaternion.Angle(rightOpen, right.localRotation));
        float lids = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Narrow, Shut, down));
        bool dead = animator && animator.runtimeAnimatorController && animator.isActiveAndEnabled && animator.GetBool(IsDead);
        life = dead ? Mathf.MoveTowards(life, 0f, Time.deltaTime / Dying) : 1f;
        if (Mathf.Abs(lids - shownLids) + Mathf.Abs(life - shownLife) > 0.004f || lids + life >= 2f && shownLids + shownLife < 2f) Show(lids, life);
    }

    private void OnDisable()
    {
        if (block != null) Show(1f, 1f);
    }

    private void Show(float lids, float life)
    {
        shownLids = lids;
        shownLife = life;
        foreach (Renderer eye in eyes)
        {
            if (!eye) continue;
            if (lids >= 1f && life >= 1f) { eye.SetPropertyBlock(null); continue; }
            Material paint = eye.sharedMaterial;
            block.Clear();
            block.SetFloat(Glow, paint.GetFloat(Glow) * lids * life);
            block.SetFloat(GlowFar, paint.GetFloat(GlowFar) * lids * life);
            block.SetFloat(Shine, paint.GetFloat(Shine) * lids * Mathf.Lerp(0.3f, 1f, life));
            block.SetColor(IrisTint, paint.GetColor(IrisTint) * Mathf.Lerp(0.08f, 1f, lids) * Mathf.Lerp(0.5f, 1f, life));
            eye.SetPropertyBlock(block);
        }
    }
}
