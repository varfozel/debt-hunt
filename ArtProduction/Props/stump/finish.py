"""The stump, last step: packs its pictures and writes what the game needs.
  python finish.py PROJECT OUT        PROJECT is only read; out/Assets gets the new files, the changed Stump.prefab and, by base_stumps.py, a changed copy of Base_0.prefab
Needs out/shape.npz, out/paint.npz (paint.py) and out/bake.npz, out/fbx (bake.py). The tools of the small props (unity.py, pictures.py, fbxids.py) lie in the folder above, or in PROPS."""
import hashlib, os, re, shutil, sys
import numpy as np
from PIL import Image
PROJECT, OUT = (a.replace("\\", "/") for a in sys.argv[1:3]); HERE = os.path.dirname(os.path.abspath(__file__)); os.environ["PROPS_PROJECT"], os.environ["PROPS_OUT"] = PROJECT, OUT; sys.path[:0] = [HERE, os.environ.get("PROPS", os.path.dirname(HERE))]
from pictures import spread, small
import fbxids, unity
from unity import guid, num, NONE, xyz, f, heights
A, Y0, H = 2048, 4, 1216; HOME = "Assets/Campaign/Props/DH_STUMP"; OLD = "Assets/Art/ProceduralProps/Stump.prefab"; KINDS = ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"); REACH = (7, 18, 140)


def tile(a, known, steps):
    """grows into the gaps; the mantle goes on around the corner of the sheet"""
    return spread(a, known, steps)


def pictures():
    p, b = np.load(OUT + "/paint.npz"), np.load(OUT + "/bake.npz"); os.makedirs(OUT + "/png", exist_ok=True); m = b["normal"]; on = np.zeros((A, A), bool); on[Y0:Y0 + H] = m[Y0:Y0 + H, :, 0] > -1
    n = p["normal"].copy(); side = tile(np.where(on[..., None], m * 2 - 1, 0).astype(np.float32), on, 12); n[:Y0 + H + 6] = side[:Y0 + H + 6]; n /= np.maximum(1e-6, np.linalg.norm(n, axis=-1, keepdims=True))
    s = b["shade"][..., :1]; know = s[..., 0] > -1; shade = tile(np.where(know[..., None], s, 0).astype(np.float32), know, 12)[..., 0]; plain = np.zeros((A, A), bool); plain[1340:1840, 816:1152] = True; shade[plain] = .55      # the inside of the bark hangs in the shade
    ao = np.clip(shade, 0, 1) ** .85 * p["cave"]; rough = p["rough"]; color = np.clip(p["color"], 0, 1) * (1 - .22 * (1 - p["cave"]))[..., None]
    save = lambda a, kind: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f"{OUT}/png/DH_STUMP_{kind}.png", compress_level=7); zero = np.zeros((A, A), np.float32)
    save(color, "BaseColor"); save(n * .5 + .5, "Normal"); save(np.stack([zero, zero, zero, 1 - rough], -1), "MetallicSmoothness"); save(np.repeat(ao[..., None], 3, -1), "Occlusion")
    c = color[Y0:Y0 + H]; print(f"pictures: normal baked on {on[Y0:Y0 + H].mean():.0%} of the mantle, mean normal z {n[Y0:Y0 + H][on[Y0:Y0 + H]][:, 2].mean():.3f}, mean color {c.mean((0, 1)).round(3)}, mean shade {ao[know].mean():.2f}, smoothness {(1 - rough).min():.2f} to {(1 - rough).max():.2f}")


def files():
    unity.folder(HOME); tex = {}
    for kind in KINDS: rel = tex[kind] = f"{HOME}/DH_STUMP_{kind}.png"; os.makedirs(f"{OUT}/{HOME}", exist_ok=True); shutil.copyfile(f"{OUT}/png/DH_STUMP_{kind}.png", f"{OUT}/{rel}"); unity.picture_meta(rel, kind, 2048 if kind != "Occlusion" else 1024)
    mat = f"{HOME}/DH_STUMP.mat"; unity.material(mat, "DH_STUMP", tex, False); models = []
    for k in range(3):
        name = f"DH_STUMP_V01{'' if not k else f'_LOD{k}'}.fbx"; rel = f"{HOME}/{name}"; shutil.copyfile(f"{OUT}/fbx/{name}", f"{OUT}/{rel}"); unity.model_meta(rel); mesh = [i for i, (kind, n) in fbxids.ids(f"{OUT}/{rel}").items() if kind == "Mesh"]; assert len(mesh) == 1, (name, mesh); models.append((mesh[0], guid(rel)))
    return mat, models


def prefab(mat, models):
    """the old Stump.prefab with its name, ids and collider, and three children with the tiers in a group of their own.
    The old renderer stays and is off: every site lists it in the LODGroup of the whole place, and a renderer in two groups is an error in Unity. It holds the new mesh, so whoever switches it on sees the same stump."""
    raw = open(f"{PROJECT}/{OLD}", encoding="utf-8", newline="").read(); crlf = "\r\n" in raw; t = raw.replace("\r\n", "\n"); docs = re.split(r"(?=^--- !u!)", t, flags=re.M); pick = lambda k: next(i for i, d in enumerate(docs) if d.startswith(f"--- !u!{k} ")); assert sum(d.startswith("--- !u!1 ") for d in docs) == 1 and "LODGroup" not in t, "this is not the old stump"
    go, tr, mf, mr = (re.match(r"--- !u!\d+ &(-?\d+)", docs[pick(k)])[1] for k in (1, 4, 33, 23)); one = "  m_Materials:\n  - {fileID: 2100000, guid: %s, type: 2}\n" % guid(mat)
    docs[pick(33)] = re.sub(r"m_Mesh: \{.*\}", "m_Mesh: {fileID: %s, guid: %s, type: 3}" % models[0], docs[pick(33)]); docs[pick(23)], n = re.subn(r"  m_Materials:\n(?:  - \{.*\}\n)+", one, docs[pick(23)]); assert n == 1 and docs[pick(23)].count("  m_Enabled: 1\n") == 1
    body = docs[pick(23)].split("\n", 1)[1]; body = body[body.index("  m_Enabled: 1"):]; docs[pick(23)] = docs[pick(23)].replace("  m_Enabled: 1\n", "  m_Enabled: 0\n"); rs, kids, tail = [], [], ""; ID = lambda *a: num("DH_STUMP", *a)
    for k in (0, 1, 2):
        g, r, a, b = (ID(k, x) for x in ("go", "tr", "mf", "mr")); kids.append(r); rs.append(b)
        tail += f"--- !u!1 &{g}\nGameObject:\n{NONE}  serializedVersion: 6\n  m_Component:\n  - component: {{fileID: {r}}}\n  - component: {{fileID: {a}}}\n  - component: {{fileID: {b}}}\n  m_Layer: 0\n  m_Name: Tier{k}\n  m_TagString: Untagged\n  m_Icon: {{fileID: 0}}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1\n"
        tail += f"--- !u!4 &{r}\nTransform:\n{NONE}  m_GameObject: {{fileID: {g}}}\n  serializedVersion: 2\n  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}\n  m_LocalPosition: {{x: 0, y: 0, z: 0}}\n  m_LocalScale: {{x: 1, y: 1, z: 1}}\n  m_ConstrainProportionsScale: 0\n  m_Children: []\n  m_Father: {{fileID: {tr}}}\n  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}\n"
        tail += f"--- !u!33 &{a}\nMeshFilter:\n{NONE}  m_GameObject: {{fileID: {g}}}\n  m_Mesh: {{fileID: {models[k][0]}, guid: {models[k][1]}, type: 3}}\n--- !u!23 &{b}\nMeshRenderer:\n{NONE}  m_GameObject: {{fileID: {g}}}\n{body}"
    v = np.load(OUT + "/shape.npz"); v = v["v0"][np.unique(v["f0"])][:, [0, 2, 1]]; lo, hi = v.min(0), v.max(0); size = float((hi - lo).max()); lod = ID("lod")
    tail += f"--- !u!205 &{lod}\nLODGroup:\n{NONE}  m_GameObject: {{fileID: {go}}}\n  serializedVersion: 2\n  m_LocalReferencePoint: {xyz((lo + hi) / 2)}\n  m_Size: {f(size)}\n  m_FadeMode: 0\n  m_AnimateCrossFading: 0\n  m_LastLODIsBillboard: 0\n  m_LODs:\n" + "".join(f"  - screenRelativeHeight: {f(h)}\n    fadeTransitionWidth: 0\n    renderers:\n    - renderer: {{fileID: {r}}}\n" for h, r in zip(heights(size, REACH), rs)) + "  m_Enabled: 1\n"
    d = docs[pick(1)]; docs[pick(1)] = d.replace("  m_Layer:", f"  - component: {{fileID: {lod}}}\n  m_Layer:", 1); d = docs[pick(4)]; docs[pick(4)] = d.replace("  m_Children: []\n", "  m_Children:\n" + "".join(f"  - {{fileID: {k}}}\n" for k in kids)); assert docs[pick(4)] != d
    out = "".join(docs) + tail; p = f"{OUT}/{OLD}"; os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "w", encoding="utf-8", newline="").write(out.replace("\n", "\r\n") if crlf else out); print(f"prefab: bounds {lo.round(3)} to {hi.round(3)}, tiers change at {REACH} m; the old renderer {mr} stays, switched off")


if __name__ == "__main__":
    pictures(); mat, models = files(); prefab(mat, models); print("mesh of the first tier: {fileID: %s, guid: %s, type: 3}, material %s" % (*models[0], guid(mat)))
    import base_stumps; base_stumps.run(PROJECT, OUT, "m_Mesh: {fileID: %s, guid: %s, type: 3}" % models[0], "  - {fileID: 2100000, guid: %s, type: 2}\n" % guid(mat))
