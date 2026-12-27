"""NAME.npz of heavy.py -> work/finds_in/NAME: three FBX and four pictures.   python sheet.py IN_FOLDER OUT_FOLDER NAME[,NAME...]
Dirt of the forest was planned as dirt.py and never written; here would be its place, every pixel knows where on the thing it lies."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SPLIT", HERE + "/../split")]
import numpy as np, split
from PIL import Image
IN, OUT, NAMES = sys.argv[1:4]; D = (DH_PROJECT + "/"); old, frame = split.read(D + "Assets/Campaign/Props/Spots/Parts/SPOT_FUEL.fbx"); some = next(iter(old.values()))
v = some.v[some.idx]; first = np.flatnonzero(np.r_[True, some.end[:-1]]); SIGN = np.sign((np.cross(v[first + 1] - v[first], v[first + 2] - v[first]) * some.normal[first]).sum(1).mean())


def geo(P, N, U):
    P, N, U = (np.asarray(x, float) for x in (P, N, U)); ok = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-10; P, N, U = P[ok], N[ok], U[ok]; bad = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) * SIGN < 0; o = np.arange(3 * len(P)).reshape(-1, 3); o[bad] = o[bad][:, ::-1]; o = o.ravel(); P, N, U = P.reshape(-1, 3)[o], N.reshape(-1, 3)[o], U.reshape(-1, 2)[o]
    q = split.Geo(); q.v, idx = np.unique(np.round(P, 5), axis=0, return_inverse=True); q.idx = np.ravel(idx); q.end = np.arange(len(q.idx)) % 3 == 2; q.normal = np.round(N / np.linalg.norm(N, axis=1, keepdims=True), 4); q.uv = [(some.uv[0][0], np.round(U, 5))]
    for k, x in vars(some).items():
        if k not in vars(q): setattr(q, k, np.zeros(len(P) // 3, int) if isinstance(x, np.ndarray) and len(x) == int(some.end.sum()) else x)
    return q


byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
for name in NAMES.split(","):
    b = dict(np.load(f"{IN}/{name}.npz")); ID = f"DH_LOOT_{name.upper()}_V01"; to = f"{OUT}/{name}"; os.makedirs(to, exist_ok=True)
    for k in range(3): split.write(f"{to}/{ID}{'_LOD%d' % k if k else ''}.fbx", frame, [(ID + (f"_LOD{k}" if k else ""), geo(b[f"p{k}"], b[f"n{k}"], b[f"u{k}"]))])
    g = {k[2:]: x.astype(np.float32) for k, x in b.items() if k[:2] == "b_"}; arm = g["arm"]; rough, metal, cave = arm[..., 1], arm[..., 2], arm[..., 0]
    if name == "Bust": metal, cave = np.zeros_like(rough), np.ones_like(rough)
    s = dict(color=g["color"], rough=rough, metal=metal, cave=cave, normal=g["normal"] * 2 - 1, at=g["at"][..., [0, 2, 1]], up=(g["world"] * 2 - 1)[..., [0, 2, 1]], shade=g["shade"], ink=g["ink"] > .5)
    if os.environ.get("DIRT"): import dirt; dirt.on(name, s)      # there is no dirt.py: the goods in the game were made without it
    n = s["normal"]; n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6); n[~np.isfinite(n).all(-1)] = (0, 0, 1); cave = s["cave"] * (.35 + .65 * np.clip(s["shade"] * 1.15, 0, 1))
    for kind, a in (("BaseColor", s["color"]), ("Normal", n * .5 + .5), ("MetallicSmoothness", np.concatenate([np.repeat(s["metal"][..., None], 3, -1), 1 - s["rough"][..., None]], -1)), ("Occlusion", np.repeat(cave[..., None], 3, -1))): assert np.isfinite(a).all(), (name, kind); Image.fromarray(byte(a)).save(f"{to}/{ID}_{kind}.png", compress_level=6)
    print(name, [len(b[f"p{k}"]) for k in range(3)], "box", b["p0"].reshape(-1, 3).min(0).round(3), b["p0"].reshape(-1, 3).max(0).round(3), "mean color", s["color"][s["ink"]].mean(0).round(2), flush=True)
