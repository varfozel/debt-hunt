"""view.py OUT [WxH] [columns=N] [floor=grass|needles|none] ITEM...      whole prefabs and models, no Blender, no graphics card
ITEM is [OLD:][TWO:|HAND:]FILE[@DIST][:TURN[:UP]]   TWO: seen from both sides, for cloth without a back. HAND: carried by its handle in front of the own eye (HeldPose.Hung of the game: TURN is the yaw, UP the size there, default 138 and .72, the fuel can).   FILE is a .prefab (project path, overlay first, OLD: only the project), an .fbx with its sheets beside it, or the name of a finished prop (Variants).
@DIST: metres to the thing, seen as the game shows it at 1080 lines from 1.65 m above the ground, only a cut-out of that picture. Without it the thing fills the picture. Day in the upper row, lamp in the lower; 'day' as a word: day only."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys, os, re, math, glob, pickle, time, json, numpy as np, cv2
cv2.setNumThreads(2)
from tex_lib import read, s2l, src
import dh_unity as U
from quick import Eye, raster, lit, ggx, unit, over
ROOT = U.ROOT + "/"; OV = (DH_WORK + "/work/cabin/"); SS = 2
def now():
    f = OV + "scene/guids_now.pickle"; g = pickle.load(open(f, "rb"))
    for p in glob.glob(OV + "Assets/**/*.meta", recursive=True): g.setdefault(re.search(r"guid: (\w+)", open(p, encoding="utf-8").read(400)).group(1), p[len(OV):-5].replace("\\", "/"))      # new files of the overlay
    return {k: ROOT + v for k, v in g.items()}
U.guids = now if False else (lambda G=now(): G)
def over_file(p, old):
    q = p.replace("\\", "/"); k = q.find("/Assets/"); n = OV + q[k + 1:] if k >= 0 else q; return n if not old and k >= 0 and os.path.exists(n) else q
CACHE = {}
def pyramid(a):
    p = [a.astype(np.float32)]
    while min(p[-1].shape[:2]) > 8: p.append(np.dstack([cv2.resize(p[-1][..., i:i + 3], None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA) for i in range(0, a.shape[2], 3)]))
    return p
def stack(c, n, q, e):
    h, w = c.shape[:2]; f = lambda a, d: np.full((h, w, 3), d, np.float32) if a is None else cv2.resize(a, (w, h), interpolation=cv2.INTER_AREA) if a.shape[:2] != (h, w) else a
    return pyramid(np.dstack([s2l(c[..., :3]), f(n, .5) if n is not None else np.dstack([np.full((h, w), v, np.float32) for v in (.5, .5, 1)]), f(q, 1.), f(s2l(e[..., :3]) if e is not None else None, 0.)]))
def rd3(p): a = read(p); return np.dstack([a] * 3) if a.ndim == 2 else a[..., :3]
def mat_file(p, old):
    if (p, old) in CACHE: return CACHE[p, old]
    m = U.material(over_file(p, old)); t = {k: over_file(v[0], old) for k, v in m["tex"].items() if os.path.exists(over_file(str(v[0]), old))}; num = m["num"]; get = lambda k: rd3(t[k]) if k in t else None
    c = get("_BaseMap"); c = c if c is not None else np.ones((8, 8, 3), np.float32); q = read(t["_MetallicGlossMap"]) if "_MetallicGlossMap" in t else None; oc = get("_OcclusionMap"); h, w = c.shape[:2]
    if q is not None and q.ndim == 3 and q.shape[2] == 4: q = np.dstack([q[..., 0], cv2.resize(oc[..., 1], q.shape[1::-1]) if oc is not None else np.ones(q.shape[:2], np.float32), q[..., 3] * num.get("_Smoothness", 1)])
    else: q = np.dstack([np.full((h, w), num.get("_Metallic", 0), np.float32), cv2.resize(oc[..., 1], (w, h)) if oc is not None else np.ones((h, w), np.float32), np.full((h, w), num.get("_Smoothness", .3), np.float32)])
    e = get("_EmissionMap") if max(m["col"].get("_EmissionColor", (0, 0, 0, 1))[:3]) > 0 else None; bc = np.array(m["col"].get("_BaseColor", (1, 1, 1, 1))[:3], np.float32); p_ = stack(c, get("_BumpMap"), q, e)
    r = dict(pyr=p_, tint=s2l(bc), scale=m["tex"].get("_BaseMap", (0, (1, 1), (0, 0)))[1:], bump=num.get("_BumpScale", 1)); CACHE[p, old] = r; return r
def loose(f):
    """an fbx with NAME_BaseColor / _Normal / _MetallicSmoothness (or _Albedo, _Mask) beside it"""
    d = os.path.dirname(f); g = lambda *k: next((p for w in k for p in sorted(glob.glob(d + "/*" + w + ".*") + glob.glob(d + "/*/*" + w + ".*")) if p.lower().endswith((".png", ".jpg"))), None); c, n, q, e = g("_BaseColor", "_Albedo", "_albedo"), g("_Normal", "_normal"), g("_MetallicSmoothness", "_Mask", "_mask"), g("_Emission")
    if not c: return dict(pyr=stack(np.full((8, 8, 3), .5, np.float32), None, None, None), tint=np.ones(3), scale=((1, 1), (0, 0)), bump=1)
    a = rd3(c); m = read(q) if q else None; o_ = g("_Occlusion"); m = np.dstack([m[..., 0], cv2.resize(rd3(o_)[..., 1], m.shape[1::-1]) if o_ else m[..., 1], m[..., 3]]) if m is not None and m.shape[2] == 4 else None; return dict(pyr=stack(a, rd3(n) if n else None, m, rd3(e) if e else None), tint=np.ones(3), scale=((1, 1), (0, 0)), bump=1)
def gather(item, old):
    P, N, T, I, M = [], [], [], [], []
    def add(m, W, mats):
        t = m["t"]; v = np.asarray(m["v"], float) @ W[:3, :3].T + W[:3, 3]; it = np.linalg.inv(W[:3, :3]); n = unit(np.asarray(m["n"], float) @ it); fl = np.linalg.det(W[:3, :3]) < 0; t = t[:, [0, 2, 1]] if fl else t; P.append(v[m["vi"][t]]); N.append(n[t]); T.append(np.asarray(m["uv"], float)[t]); s = m["mat"]; k = len(M); M.extend(mats); I.append(k + np.minimum(s, len(mats) - 1))
    if item.endswith(".json"):                                  # [[file, x, y, z, yaw], ...]
        for f, x, y, z, yaw, *sc in json.load(open(item)):
            p, n, q, i, m = gather(f, old); a = math.radians(yaw); c, s = math.cos(a), math.sin(a); W = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]); P.append(p @ W.T * (sc[0] if sc else 1) + [x, y, z]); N.append(n @ W.T); T.append(q); I.append(i + len(M)); M.extend(m)
    elif item.endswith(".fbx"): add(U.unity_mesh(item), np.eye(4), [loose(item)])
    else:
        f = item if item.endswith(".prefab") else "Assets/Art/Production/Variants/" + item + ".prefab"; f = f if ":" in f or f.startswith("/") else over_file(ROOT + f, old)
        for p, n, W, mesh, mats in U.parts(f):
            if mesh and mats: add(U.unity_mesh(over_file(mesh, old)), np.asarray(W, float), [mat_file(x, old) for x in mats if x])
    return np.concatenate(P), np.concatenate(N), np.concatenate(T), np.concatenate(I), M
FLOOR = {"grass": ("brown_mud_leaves_01", 1.6, .85), "needles": ("forrest_ground_01", 2., .8), "none": None}
def sample(pyr, uv, dens, z, fl):
    H, W = pyr[0].shape[:2]; lev = np.clip(np.round(np.log2(np.maximum(dens * max(H, W) * z / fl, 1e-3)) - .3), 0, len(pyr) - 1).astype(int); tx = np.zeros((len(uv), pyr[0].shape[2]), np.float32)
    for l in np.unique(lev):
        k = np.nonzero(lev == l)[0]; h_, w_ = pyr[l].shape[:2]; mx = ((uv[k, 0] % 1) * w_ - .5).astype(np.float32); my = ((1 - uv[k, 1] % 1) * h_ - .5).astype(np.float32); pad = -len(k) % 1024; mx, my = (np.pad(a, (0, pad)).reshape(-1, 1024) for a in (mx, my))
        for j in range(0, tx.shape[1], 3): tx[k, j:j + 3] = cv2.remap(pyr[l][..., j:j + 3], mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP).reshape(-1, 3)[:len(k)]
    return tx
def picture(item, old, dist, turn, up, w, h, floor, nights=(0, 1), two=False, hand=None):
    P, VN, UV, MI, M = gather(item, old)
    if hand: q = P.reshape(-1, 3); lo, hi = q.min(0), q.max(0); a = math.radians(hand[0]); R = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]]); P = ((P - [(lo[0] + hi[0]) / 2 + .05, hi[1] - .012, (lo[2] + hi[2]) / 2]) * hand[1]) @ R.T + [.205, 1.65 - .165, .44]; VN = VN @ R.T; dist = .5
    if two: P, VN, UV, MI = np.concatenate([P, P[:, ::-1]]), np.concatenate([VN, -VN[:, ::-1]]), np.concatenate([UV, UV[:, ::-1]]), np.r_[MI, MI]
    lo, hi = np.percentile(P.reshape(-1, 3), .2, 0), np.percentile(P.reshape(-1, 3), 99.8, 0); mid = (lo + hi) / 2; d = hi - lo; y = math.radians(turn); g = 0. if dist else lo[1] - .001
    if dist: at = np.array([mid[0] + dist * math.sin(y), g + 1.65, mid[2] - dist * math.cos(y)]); eye = Eye(at, mid, 65, w * SS, h * SS); eye.fl = 1080 / 2 / math.tan(math.radians(32.5)) * SS
    else: r = max(np.hypot(d[0], d[2]) * .62, d[1] * .78, .06); r = max(r, .5 * max(np.hypot(d[0], d[2]) * h / w, d[1]) * 1.15); q = r / math.tan(math.radians(19)) * 1.05; p = math.radians(up); eye = Eye(mid + q * np.array([math.sin(y) * math.cos(p), math.sin(p), -math.cos(y) * math.cos(p)]), mid, 38, w * SS, h * SS); dist = q
    if hand: eye = Eye((0, 1.65, 0), mid, 65, w * SS, h * SS); eye.fl = 1080 / 2 / math.tan(math.radians(32.5)) * SS
    ext = max(np.linalg.norm(d), .2) * (2.2 if floor == "none" else 6) + (dist * 2 if floor != "none" else 0); q = np.linspace(-1, 1, 25) ** 3 * ext; a_, b_ = np.meshgrid(np.arange(24), np.arange(24)); at_ = lambda i, j: np.stack([q[i.ravel()] + mid[0], np.full(i.size, g), q[j.ravel()] + mid[2]], 1); G = np.concatenate([np.stack([at_(a_, b_), at_(a_, b_ + 1), at_(a_ + 1, b_ + 1)], 1), np.stack([at_(a_, b_), at_(a_ + 1, b_ + 1), at_(a_ + 1, b_)], 1)]); K = len(P); fd = FLOOR.get(floor)
    if fd: s_ = src(fd[0]); fm = CACHE.setdefault("floor" + floor, dict(pyr=pyramid(np.dstack([s_["col"] * fd[2], s_["nor"] * .5 + .5, np.zeros_like(s_["rough"]), s_["ao"], np.clip(1 - s_["rough"], 0, .35), np.zeros_like(s_["col"])])), tint=np.ones(3), scale=((1, 1), (0, 0)), bump=1)); M = M + [fm]
    P = np.concatenate([P, G]); UV = np.concatenate([UV, G[..., [0, 2]] / (fd[1] if fd else 1)]); VN = np.concatenate([VN, np.tile([0., 1, 0], (len(G), 3, 1))]); MI = np.r_[MI, [len(M) - 1 if fd else -1] * len(G)]
    depth, who, where = raster(eye, P); s = who >= 0; i = who[s]; b = where[s]; b = np.c_[1 - b.sum(1), b]; pos = (P[i] * b[..., None]).sum(1); nr = unit((VN[i] * b[..., None]).sum(1)); uv = (UV[i] * b[..., None]).sum(1); z = depth[s]
    e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]; u1, u2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]; de = u1[:, 0] * u2[:, 1] - u1[:, 1] * u2[:, 0]; de = np.where(np.abs(de) < 1e-12, 1e-12, de); T = unit((e1 * u2[:, 1:] - e2 * u1[:, 1:]) / de[:, None])[i]; B = unit((e2 * u1[:, :1] - e1 * u2[:, :1]) / de[:, None])[i]; T = unit(T - nr * (T * nr).sum(1, keepdims=True)); B = unit(B - nr * (B * nr).sum(1, keepdims=True))
    dens = np.sqrt(np.abs(de) / np.maximum(np.linalg.norm(np.cross(e1, e2), axis=1), 1e-12))[i]; tx = np.zeros((len(i), 12), np.float32); mi = MI[i]; bs = np.ones(len(i))
    for k in np.unique(mi):
        if k < 0: continue
        m = M[k]; a = mi == k; (sx, sy), (ox, oy) = m["scale"]; t_ = sample(m["pyr"], uv[a] * [sx, sy] + [ox, oy], dens[a] * math.sqrt(abs(sx * sy)), z[a], eye.fl); t_[:, :3] *= m["tint"]; tx[a] = t_; bs[a] = m["bump"]
    al = tx[:, :3]; nm = tx[:, 3:6] * 2 - 1; me, oc, sm = tx[:, 6], tx[:, 7], tx[:, 8]; em = tx[:, 9:]; fl_ = mi < 0; al[fl_] = (.085, .072, .050); nm[fl_] = (0, 0, 1); me[fl_] = 0; oc[fl_] = 1; sm[fl_] = .1; em[fl_] = 0; nm[:, :2] *= bs[:, None]
    Nn = unit(T * nm[:, :1] + B * nm[:, 1:2] + nr * np.maximum(nm[:, 2:], .05)); Nn[fl_] = (0, 1, 0); V = unit(eye.at - pos); ro = 1 - sm; f0 = over(np.full_like(al, .04), al, me); di = al * (1 - me)[:, None]; R_ = 2 * (Nn * V).sum(1, keepdims=True) * Nn - V; out = []
    hit = np.clip((pos[:, 1] - g) / max(.35 * d[1], .05), 0, 1) if fd else None
    for night in nights:
        if night: k = max(np.linalg.norm(d), .2) * 1.25; a = y + .75; Lp = Eye(mid + k * np.array([math.sin(a), .55, -math.cos(a)]), mid, 100, 1024, 1024); col = np.array([1., .60, .28]) * .95 * k * k * 3.4; sky, hor, gr = np.array([.010, .014, .024]), np.array([.012, .016, .026]), np.array([.006, .006, .006]); ev = 1.15
        else: Lp = Eye(mid + 30 * unit(-eye.r * .75 + np.array([0, 1.05, 0]) - unit(eye.f * [1, 0, 1]) * .55), mid, math.degrees(2 * math.atan(max(np.linalg.norm(d), .2) * 1.3 / 30)), 1400, 1400); col = np.array([1, .93, .80]) * 3.6 * 900; sky, hor, gr = np.array([.34, .44, .62]), np.array([.62, .66, .70]), np.array([.13, .105, .07]); ev = .62
        dl = Lp.at - pos; d2 = (dl * dl).sum(1); L = dl / np.sqrt(d2)[:, None]; ld = raster(Lp, P[:K], False)[0]; bias = (.012 + np.linalg.norm(d) * .012) if night else .012 + np.linalg.norm(d) * .004; sh = lit(eye, Lp, P, ld, pos + nr * .004, bias) * ((nr * L).sum(1) > 0); E = col * (sh / d2)[:, None]; nl = np.clip((Nn * L).sum(1), 0, 1)
        hem = lambda q: np.where((q > 0)[:, None], over(np.tile(hor, (len(q), 1)), np.tile(sky, (len(q), 1)), np.clip(q, 0, 1) ** .5), over(np.tile(hor, (len(q), 1)), np.tile(gr, (len(q), 1)), np.clip(-q * 3, 0, 1))); env = over(hem(R_[:, 1]), hem(Nn[:, 1]), ro); fr = f0 + np.maximum(sm[:, None] - f0, 0) * ((1 - np.clip((Nn * V).sum(1), 0, 1)) ** 5)[:, None]
        c_ = di / math.pi * nl[:, None] * E + ggx(Nn, V, L, ro, f0) * E + di * hem(Nn[:, 1]) * .8 * oc[:, None] + env * fr * (1 - .5 * ro[:, None]) * oc[:, None] + em * (1.6 if night else 1.); im = np.zeros((eye.h, eye.w, 3), np.float32) + (np.array([.012, .017, .030]) if night else np.array([.50, .56, .62])); im[s] = c_; im = im * ev; im = np.clip(im * (2.51 * im + .03) / (im * (2.43 * im + .59) + .14), 0, 1); out.append(cv2.resize(np.where(im <= .0031308, im * 12.92, 1.055 * np.maximum(im, 1e-9) ** (1 / 2.4) - .055).astype(np.float32), (w, h), interpolation=cv2.INTER_AREA))
    return out, d, K
if __name__ == "__main__":
    a = sys.argv[1:]; out = a.pop(0); w, h, n, floor, nights = 480, 300, 5, "needles", (0, 1); cols = []
    while a and (a[0][0].isdigit() and "x" in a[0] or a[0].startswith(("columns=", "floor=")) or a[0] == "day"):
        q = a.pop(0)
        if q == "day": nights = (0,)
        elif q[0].isdigit(): w, h = (int(k) for k in q.split("x"))
        elif q.startswith("columns"): n = int(q[8:])
        else: floor = q[6:]
    for q in a:
        old = q.startswith("OLD:"); f = q[4:] if old else q; two = f.startswith("TWO:"); f = f[4:] if two else f; hold = f.startswith("HAND:"); f = f[5:] if hold else f; drive = f[:2] if f[1:3] == ":/" else ""; f, *k = f[len(drive):].split(":"); f = drive + f; dist = 0.
        if "@" in f: f, dist = f.split("@"); dist = float(dist)
        T0 = time.time(); c, size, tris = picture(f, old, dist, float(k[0]) if k else 28., float(k[1]) if len(k) > 1 else 14., w, h, floor, nights, two, ((float(k[0]) if k else 138., float(k[1]) if len(k) > 1 else .72) if hold else None)); t = ("OLD " if old else "") + ("in the hand " if hold else "") + os.path.basename(f).split(".")[0] + (" %g m" % dist if dist else ""); print("%-46s %d triangles, size %s, %.0f s" % (t, tris, size.round(2), time.time() - T0), flush=True)
        for j, im in enumerate(c): cv2.putText(im, t, (6, 16), cv2.FONT_HERSHEY_SIMPLEX, .42, (1, 1, 1) if nights[j] else (.05, .05, .05), 1, cv2.LINE_AA)
        cols.append(c)
    n = min(len(cols), n); z = np.zeros((h, w, 3), np.float32); rows = []
    for b in range(0, len(cols), n): g = cols[b:b + n]; [rows.append(np.hstack([c[j] for c in g] + [z] * (n - len(g)))) for j in range(len(nights))]
    cv2.imencode(".jpg", (np.vstack(rows)[..., ::-1] * 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90])[1].tofile("../look/" + out + ".jpg"); print("wrote", out)
