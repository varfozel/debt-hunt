# The three shared wood sheets of the building kit, same layout as before: 1536 rows of boards, 256 of sawn ends,
# paint, moss.
from wood import *
KIT = "Assets/Art/Production/Textures/KIT_Shared/"
NEW = paths.BUILD + "/" + KIT
os.makedirs(NEW, exist_ok=True)
N = 2048
PX = 742

def write(p, a): cv2.imencode(".png", a, [cv2.IMWRITE_PNG_COMPRESSION, 9])[1].tofile(p)

q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
# weathered brown, silvered grey, old dark boards; sRGB
TONE = dict(Oak=(118, 102, 85), Heartwood=(125, 115, 102), ShadowWood=(98, 91, 82))
if __name__ == "__main__":
    B = Boards(PX, ["old_planks_02", "weathered_brown_planks", "weathered_planks", "brown_planks_03"])
    prev = []
    for name, seed, names, vary, rgh in (("Oak", 21, ("old_planks_02", "weathered_brown_planks", "brown_planks_03"), .17, .68),
            ("Heartwood", 34, ("old_planks_02", "weathered_brown_planks", "weathered_planks"), .19, .66),
            ("ShadowWood", 55, ("old_planks_02", "weathered_planks", "weathered_brown_planks"), .22, .70)):
        # the old sheets were so dark that every wall in the shade went black
        c0, n0, m0 = [read(paths.before(KIT + name + k)) for k in ("_BaseColor.png", "_Normal.png", "_MetallicSmoothness.png")]
        old = s2l(c0[..., :3])
        mean = old[:1536].mean((0, 1))
        tone = s2l(np.array(TONE[name], np.float32)[None, None] / 255)[0, 0]
        print(name, "mode", c0.shape, m0.shape, "mask G", m0[:1536, :, 1].mean(), "B", m0[:1536, :, 2].mean(), "metal strip",
            m0[1800:1910, :, 0].mean(), "normal strength", np.abs(n0[:1536, :, :2] - .5).mean() * 2)
        f, cuts = field(B, N, 1536, seed, tone, names, vary, rough=(rgh, 1.1))
        ends = [endgrain(256, PX, seed * 10 + i, tone * .92) for i in range(8)]
        E = {k: np.concatenate([e[k] for e in ends], 1) for k in ends[0]}
        col, nor, rough, ao, metal = old.copy(), n0[..., :3] * 2 - 1, 1 - m0[..., 3], m0[..., 1].copy(), m0[..., 0].copy()
        for a, k in ((col, "col"), (nor, "nor"), (rough, "rough"), (ao, "ao"), (metal, "metal")):
            a[:1536] = f[k]
            a[1536:1792] = E[k]
        # moss keeps its patches, the wood below it is new
        s = slice(1920, 2048)
        wet = {k: f[k][300:428] for k in f}
        green = smooth(level(old[s][..., 1] / np.maximum(old[s][..., 0], 1e-3), 1.02, 1.25))
        wet["col"] = wet["col"] * .7
        mo = dict(col=lerp(old[s], lum(old[s])[..., None] * np.array([.95, 1.06, .34], np.float32),
            np.full((128, N), .8, np.float32)) * .5, nor=nor[s].copy(), rough=np.full((128, N), .92, np.float32), ao=ao[s].copy(),
            metal=metal[s].copy())
        w = mixd(wet, mo, green)
        for a, k in ((col, "col"), (nor, "nor"), (rough, "rough"), (ao, "ao"), (metal, "metal")):
            a[s] = w[k]
        out = l2s(np.clip(col, 0, 1))
        al = [c0[..., 3:]] if c0.shape[2] == 4 else []
        write(NEW + name + "_BaseColor.png", q8(np.dstack([out[..., ::-1]] + al)))
        n = nor / np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6)
        write(NEW + name + "_Normal.png", q8((n * .5 + .5)[..., ::-1]))
        write(NEW + name + "_MetallicSmoothness.png", q8(np.dstack([m0[..., 2], ao, metal, 1 - rough])))
        print("   new mean", (l2s(f["col"].mean((0, 1))) * 255).round(), "old", (l2s(mean) * 255).round(), "cuts", cuts, "normal",
            np.abs(f["nor"][..., :2]).mean().round(3))
        prev.append(np.hstack([cv2.resize(col, (900, 900), interpolation=cv2.INTER_AREA), col[300:1200, 500:1400]]))
    show("../look/v_kit2.jpg", np.vstack(prev))
