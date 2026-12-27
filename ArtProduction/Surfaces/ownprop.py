"""ownprop.py   what the painters of new meshes share (reel.py, jerry.py, coats.py ...): a thing from findgeo.py that takes the file of an older prop, boards of real wood laid by their place on the thing, stencils, the four sheets."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
from findpaint import *
from wood import Boards, endgrain
from machine import letters, stencil
OV = (DH_WORK + "/work/cabin/Assets/Art/Production/"); dot3 = lambda a, b: (a * np.asarray(b, np.float32)).sum(-1)
nrm3 = lambda n: n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
class Own(Thing):
    def __init__(s, key, name, N=2048, soft=1.5, files=None):
        base, v = (name.split("_V0")[0], "V0" + name.split("_V0")[1]) if "_V0" in name else (name, "V01"); s.key, s.name, s.N, s.files = key, name, N, files or [OV + "Atlas/%s/%s_%s.fbx" % (base, base, v)]; s.C = charts(s.files[0], N); s.c0 = np.full((N, N, 3), .5, np.float32); s.n0 = np.dstack([np.full((N, N, 2), .5, np.float32), np.ones((N, N), np.float32)]); s.m0 = np.zeros((N, N, 4), np.float32)
        a = cv2.resize(np.load(SC + "find_%s_ao.npy" % key), (N, N), interpolation=cv2.INTER_LINEAR); s.o0 = a; s.lie(60); inn = cv2.erode(s.on.astype(np.uint8), np.ones((5, 5))) > 0; iy, ix = edt(~inn, return_distances=False, return_indices=True); s.o0 = blur(np.clip(a[iy, ix], 0, 1).astype(np.float32), soft); s.sel = s.wide > 0; s.th = np.arctan2(s.z, s.x)
        s.info = json.load(open(SC + "find_%s.json" % key)); s.U, s.H = np.zeros((N, N), np.float32), np.zeros((N, N), np.float32); s.part = np.full((N, N), -1, np.int32); s.names = []; s.box = {}
        for i, (n, (x, y, w, h)) in enumerate(s.info["cells"].items()): q = np.s_[max(0, y - 7):y + h + 7, max(0, x - 7):x + w + 7]; Y, X = np.mgrid[q]; s.part[q] = i; s.U[q] = np.clip((X - x) / max(w - 1, 1), 0, 1); s.H[q] = np.clip(1 - (Y - y) / max(h - 1, 1), 0, 1); s.names.append(n); s.box[n] = q
    def one(s, *c): return np.ones((s.N, s.N, 3), np.float32) * np.array(c, np.float32)
    def frame(s):
        """directions on the thing in which the sheet runs to the right and up"""
        if not hasattr(s, "_f"):
            g = [np.gradient(s.pos, axis=1), -np.gradient(s.pos, axis=0)]; ok = cv2.erode(s.on.astype(np.uint8), np.ones((3, 3))) > 0; iy, ix = edt(~ok, return_distances=False, return_indices=True); s._f = [nrm3(a[iy, ix]).astype(np.float32) for a in g]
        return s._f
    def lay(s, img, u, v, right, up):
        """a picture (col, nor, rough) on the thing: u, v texels of the picture; right, up: where its x and its top point to on the thing. The normals turn with it"""
        h, w = img["col"].shape[:2]; mx, my = (u % w).astype(np.float32), (v % h).astype(np.float32); q = {k: cv2.remap(img[k].astype(np.float32), mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP) for k in ("col", "nor", "rough")}; T, B = s.frame(); d = q["nor"][..., :1] * np.asarray(right, np.float32) + q["nor"][..., 1:2] * np.asarray(up, np.float32); q["nor"] = nrm3(np.dstack([(d * T).sum(2), (d * B).sum(2), np.maximum(q["nor"][..., 2], .05)])).astype(np.float32); return q
    def put(s, col, rough, met, h=None, nor=None, ao=None, half=True, show_=True):
        """four sheets: colour and normal at full size, metal with smoothness and light at half"""
        N = s.N; n = np.zeros((N, N, 3), np.float32) + rgb(0, 0, 1); n = add_normal(n, nor, 1.) if nor is not None else n; n = add_normal(n, s.bump(np.where(s.sel, h, 0).astype(np.float32)), 1.) if h is not None else n; iy, ix = edt(~s.on, return_distances=False, return_indices=True); pad = lambda v: np.broadcast_to(np.asarray(v, np.float32), s.on.shape + (3,) * (np.ndim(v) == 3))[iy, ix]; ao = np.clip(s.o0 if ao is None else ao, .10, 1)
        col, n, rough, met, ao = pad(np.clip(col, 0, 1)), nrm3(pad(n)), pad(np.clip(rough, .08, .97)), pad(np.clip(met, 0, 1)), pad(ao); O = OV + "Textures/%s/%s" % (s.name, s.name); os.makedirs(os.path.dirname(O), exist_ok=True); write(O + "_BaseColor.png", q8(l2s(col))[..., ::-1]); write(O + "_Normal.png", q8(n * .5 + .5)[..., ::-1]); f = (lambda v: cv2.resize(v, (N // 2, N // 2), interpolation=cv2.INTER_AREA)) if half else (lambda v: v)
        me, sm_, o_ = f(met), f(1 - rough), f(ao); write(O + "_MetallicSmoothness.png", q8(np.dstack([me, me, me, sm_]))); write(O + "_Occlusion.png", q8(np.dstack([o_] * 3))); credits((DH_WORK + "/work/cabin/tex/credits.json")); m = s.on; print(s.name, "mean colour", (l2s(col[m].mean(0)) * 255).round(), "rough %.2f metal %.2f" % (rough[m].mean(), met[m].mean()), flush=True)
        if show_: show("../look/m_%s.jpg" % s.name, np.hstack([cv2.resize(col, (1200, 1200), interpolation=cv2.INTER_AREA), cv2.resize((n * .5 + .5) ** 2.2, (1200, 1200), interpolation=cv2.INTER_AREA)]))
def planks(B, widths, long, seed, tone, vary=.16, warm=.12, keep=.95, sat=.35, names=None):
    """boards of these widths side by side, long metres, grain along x: one picture and the rows where they meet, metres"""
    r = np.random.default_rng(seed); ppm = B.ppm; w = int(long * ppm); K = ("col", "nor", "rough"); o = {k: [] for k in K}; row = [0]; last = []
    for wd in widths:
        h = int(round(wd * ppm)); can = [i for i, b in enumerate(B.list) if (names is None or b[0] in names) and b[2] - 2 * int(.010 * ppm) >= h * .94 and i not in last] or [max((i for i in range(len(B.list)) if names is None or B.list[i][0] in names), key=lambda i: B.list[i][2])]; i = int(r.choice(can)); last = (last + [i])[-3:]; d = B.cut(i, w, int(r.integers(0, 4000)), fx=r.random() < .5, fy=r.random() < .5); H = d["col"].shape[0]; y = int(r.integers(0, max(1, H - h + 1))); d = {k: (d[k][y:y + h] if H >= h else cv2.resize(d[k], (w, h), interpolation=cv2.INTER_LINEAR)) for k in K}
        c = d["col"]; low = blur(lum(c), 90); c = c / (low / low.mean())[..., None] ** .6; l = lum(c); top = np.quantile(l, .5) * 1.45; c = c * np.where(l > top, (top + (l - top) * .22) / np.maximum(l, 1e-4), 1)[..., None]; q = r.uniform(0, 1); t = np.asarray(tone, np.float32) * (1 + r.uniform(-vary, vary)) * np.array([1 + q * warm * .5, 1, 1 - q * warm], np.float32); o["col"].append(tint(c, t, keep, sat)); o["nor"].append(d["nor"]); g = d["rough"]; o["rough"].append(np.clip(.74 + (g - g.mean()) * .9, .45, .95)); row.append(row[-1] + h)
    return {k: np.concatenate(a, 0).astype(np.float32) for k, a in o.items()}, np.array(row) / ppm
