"""place.py: where every texel of a finished prop lies: its position in metres, its normal, how far the next rim is. Painters of whole things (tarp.py, drum.py ...) start from here."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
from rewood import *
import hashlib, shutil
import remetal as M
BASE = (DH_WORK + "/work/cabin/base/"); SHEETS = ("_BaseColor.png", "_Normal.png", "_MetallicSmoothness.png")
cv2.setNumThreads(3)
S = lambda v, a, b: smooth(level(v, a, b)); K = lambda a, k: a * np.asarray(k)[..., None]
_tile = functools.lru_cache(60)(lambda s, o: level(tiled(2048, 2048, 26., 700 + s, o), .2, .8).astype(np.float32))
@functools.lru_cache(8)
def _specks(seed, count=5200, N=2048, wide=1.6):
    """round spots of 2 to 9 mm, each with its own turn to appear: tile of cover and of that number"""
    R = np.random.default_rng(900 + seed); a, t = np.zeros((N, N), np.uint8), np.full((N, N), 255, np.uint8); k = N / wide
    for i in range(count):
        x, y = R.uniform(0, N, 2); r = min(.0021 * R.uniform() ** -.55, .0095) * k; v = int(R.uniform(0, 250))
        for X in {x, x - N if x > N - 16 else x, x + N if x < 16 else x}:
            for Y in {y, y - N if y > N - 16 else y, y + N if y < 16 else y}: q = (int(X * 16), int(Y * 16)); cv2.circle(a, q, int(r * 16), 255, -1, cv2.LINE_AA, 4); cv2.circle(t, q, int(r * 16 + 16), v, -1, cv2.LINE_8, 4)
    return blur(a.astype(np.float32) / 255, 1.2), t.astype(np.float32) / 255
def sign(name): return hashlib.md5(open(NEW + name + "/" + name + SHEETS[0], "rb").read()).hexdigest()
def kept(name):
    """folder with the sheets as rewood.py and remetal.py left them, so that a painter can run twice. own.txt knows the painter's last sheet: when another one lies there, one of the two has run since and the copy is taken anew"""
    d = BASE + name + "/"
    if not os.path.exists(d + "own.txt") or open(d + "own.txt").read() != sign(name): os.makedirs(d, exist_ok=True); [shutil.copy(NEW + name + "/" + name + k, d) for k in SHEETS]
    return d
class Place:
    def __init__(s, name, files=None, wide=40):
        base = name.split("_V0")[0]; v = "V0" + name.split("_V0")[1] if "_V0" in name else "V01"; s.name, s.rel = name, "Assets/Art/Production/Textures/" + name + "/" + name; s.was = lambda k: read(before(s.rel + k)); s.c0, s.n0, s.m0 = (s.was(k) for k in ("_BaseColor.png", "_Normal.png", "_MetallicSmoothness.png"))
        o = s.was("_Occlusion.png") if os.path.exists(A + "Textures/" + name + "/" + name + "_Occlusion.png") else np.ones(s.c0.shape[:2], np.float32); s.o0 = o if o.ndim == 2 else o[..., 0]; N = s.N = s.c0.shape[0]; s.files = files or sorted(glob.glob(A + "Atlas/" + base + "/" + base + "_" + v + "*.fbx")); s.C = [c for f in s.files for c in charts(f, N)]
        s.lie(wide)
    def lie(s, wide):
        N, name = s.N, s.name; s.ids = np.zeros((N, N), np.int32)
        for i, c in enumerate(s.C):
            for q in c["X"]: cv2.fillConvexPoly(s.ids, np.round(q * 16).astype(np.int32), i + 1, cv2.LINE_8, 4)
        s.dist, (iy, ix) = edt(s.ids == 0, return_indices=True); s.near = lambda a: a[iy, ix]; s.wide = np.where(s.dist < wide, s.ids[iy, ix], 0); s.on = s.ids > 0; pos = np.zeros((N, N, 3), np.float32); nr = np.zeros((N, N, 3), np.float32); s.sc = np.concatenate([[260.], [c["D"] for c in s.C]]).astype(np.float32)[s.wide]
        for c in s.C:
            t = np.cross(c["P"][:, 1] - c["P"][:, 0], c["P"][:, 2] - c["P"][:, 0]); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12); t *= np.sign((t @ c["n"]).sum() + 1e-9)
            for q, p, n in zip(c["X"], c["P"], t):
                a0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); a1 = np.minimum(np.ceil(q.max(0)).astype(int) + 2, N)
                if (a1 <= a0).any(): continue
                e = np.linalg.lstsq(np.c_[q, np.ones(3)], p, rcond=None)[0]; m = np.zeros((a1[1] - a0[1], a1[0] - a0[0]), np.uint8); cv2.fillConvexPoly(m, np.round((q - a0) * 16).astype(np.int32), 1, cv2.LINE_8, 4); m = m > 0; Y, X = np.mgrid[a0[1]:a1[1], a0[0]:a1[0]]; w = np.s_[a0[1]:a1[1], a0[0]:a1[0]]; pos[w][m] = (X[..., None] * e[0] + Y[..., None] * e[1] + e[2])[m]; nr[w][m] = n
        s.pos, s.nrm = s.near(pos), s.near(nr); s.x, s.y, s.z = (s.pos[..., i] for i in range(3)); s.nx, s.ny, s.nz = (s.nrm[..., i] for i in range(3)); lines = [M.edges(q, N) for q in s.files]; far = []
        for i in (0, 1): m = np.zeros((N, N), np.uint8); cv2.polylines(m, [np.round(q * 16).astype(np.int32) for e in lines for q in e[i]], False, 1, 1, cv2.LINE_8, 4); far.append(edt(m == 0).astype(np.float32) / s.sc * 1000 if m.any() else np.full((N, N), 1e3, np.float32))
        s.rub, s.nook = far; s.old = s2l(s.c0[..., :3]); s.lo = s.pos[s.on].min(0); s.hi = s.pos[s.on].max(0); print(name, N, "charts", len(s.C), "texels per metre %.0f" % np.median(s.sc[s.on]), "from", s.lo.round(2), "to", s.hi.round(2), flush=True)
    def specks(s, a, b, much, seed):
        """colonies of mildew: more and more of the spots show where much (0..1) grows"""
        A_, T_ = _specks(seed); q = lambda F, how: cv2.remap(F, ((a / 1.6 * 2048 + seed * 311.3) % 2048).astype(np.float32), ((b / 1.6 * 2048 + seed * 97.1) % 2048).astype(np.float32), how, borderMode=cv2.BORDER_WRAP); return q(A_, cv2.INTER_LINEAR) * S(much - q(T_, cv2.INTER_NEAREST), -.02, .06)
    def kinds(s, find, need=None):
        """material of every chart: the class most of its old texels are nearest to; find: (name, colour, metal, smoothness)"""
        lab = lambda c: cv2.cvtColor(np.asarray(c, np.float32).reshape(-1, 1, 3), cv2.COLOR_RGB2LAB)[:, 0]; X = lab(s.c0[..., :3]); D = np.stack([((X - p) ** 2 * [.35, 1, 1]).sum(1) for p in lab(np.array([q[1] for q in find], np.float32) / 255)], 1)
        if len(find[0]) > 2: D = D + np.stack([((s.m0[..., 0].ravel() - q[2]) * 40) ** 2 + ((s.m0[..., 3].ravel() - q[3]) * 90) ** 2 for q in find], 1)
        k = D.argmin(1).reshape(s.N, s.N); names = list(dict.fromkeys(q[0] for q in find)); lut = np.array([names.index(q[0]) for q in find]); k = lut[k]; s.cls = k; n = np.stack([np.bincount(s.ids.ravel(), weights=(k == i).ravel(), minlength=len(s.C) + 1) for i in range(len(names))]); s.names = names
        for q, v in (need or {}).items(): i = names.index(q); n[i] = np.where(n[i] < v * n.sum(0), -1, n[i])
        s.kind = n.argmax(0); return {q: s.kind[s.wide] == i for i, q in enumerate(names)}
    def n2(s, a, b, wide, seed, o=4, tall=1.):
        """noise laid out in metres: a, b coordinates on the surface; blobs as large as wide, tall times as long along b"""
        return cv2.remap(_tile(seed, o), ((a / wide * 26 + seed * 131.7) % 2048).astype(np.float32), ((b / (wide * tall) * 26 + seed * 77.3) % 2048).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)
    def take(s, name, metres, a, b):
        """a library sheet as it lies on the thing: colour and normal. Taken from a smaller copy where the sheet has fewer texels than the source, else threads turn into a false pattern"""
        k = 1024 / (metres * float(np.median(s.sc[s.on]))); z = max(64, 1024 >> max(0, int(round(math.log2(max(k, 1)) - .35)))); q = M.FIT(name, z); mx, my = ((a / metres * z) % z).astype(np.float32), ((b / metres * z) % z).astype(np.float32); return {k: cv2.remap(q[k].astype(np.float32), mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP) for k in ("col", "nor", "rough")}
    def rope(s, which, pitch=.016):
        """laid rope on the charts of a kind: 0..1 across a strand, and where it lies on the sheet"""
        o = np.zeros((s.N, s.N), np.float32); w_ = np.zeros((s.N, s.N), bool)
        for i, c in enumerate(s.C):
            if not which[i + 1]: continue
            w = s.wide == i + 1
            if not w.any(): continue
            q = c["X"].reshape(-1, 2); mu = q.mean(0); e, E = np.linalg.eigh(np.cov((q - mu).T)); m = E[:, 0]; yy, xx = np.nonzero(w); across = ((np.c_[xx, yy] - mu) @ m) / c["D"]; along = s.pos[w] @ np.asarray(c["L"], float); o[w] = np.abs(np.sin(math.pi * (along + .9 * across) / pitch)); w_ |= w
        return o, w_
    def strips(s, maps, which, wide=18):
        """long thin bevels: the old sheet has blocks of noise there which look like hatching on the thing. Kept: how the colour changes along the strip"""
        g = lambda a: cv2.GaussianBlur(a.astype(np.float32)[None], (0, 0), 9, borderType=cv2.BORDER_REPLICATE)[0]; n = 0
        for i, c in enumerate(s.C):
            q = c["X"].reshape(-1, 2); mu = q.mean(0); E = np.linalg.eigh(np.cov((q - mu).T))[1]; size = np.ptp((q - mu) @ E, axis=0)
            if not which[i + 1] or size[0] > wide or size[1] < 30: continue
            x0, y0 = np.maximum(np.floor(q.min(0)).astype(int) - 42, 0); x1, y1 = np.ceil(q.max(0)).astype(int) + 42; w = np.s_[y0:y1, x0:x1]; m = s.wide[w] == i + 1; yy, xx = np.nonzero(m); ins = s.ids[w][m] == i + 1
            if not ins.any(): continue
            t = (np.c_[xx + x0, yy + y0] - mu) @ E[:, 1]; lo = t[ins].min(); N = int(np.ptp(t[ins])) + 1; k = np.clip((t - lo).astype(int), 0, N - 1); many = np.maximum(g(np.bincount(k[ins], minlength=N)), 1e-6); n += 1
            for a in maps:
                b = a[w]; v = b[m].reshape(len(k), -1); p = np.stack([g(np.bincount(k[ins], weights=v[ins, j], minlength=N)) / many for j in range(v.shape[1])], 1); b[m] = p[k].reshape(b[m].shape)
        print("   ", n, "strips smoothed"); return maps
    def relief(s, h, limit=1.6):
        """normal of a height map in metres"""
        return slope(np.clip(h * s.sc, -400, 400).astype(np.float32), limit)
    def save(s, col, rough, met, nor, keep=None, show_=True):
        keep = (s.wide == 0) if keep is None else keep | (s.wide == 0); col = np.where(keep[..., None], s.old, np.clip(col, 0, 1)).astype(np.float32); smo = np.where(keep, s.m0[..., 3], np.clip(1 - rough, .03, .9)); met = np.where(keep, s.m0[..., 0], np.clip(met, 0, 1)); nor = nor / np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6); nor = np.where(keep[..., None], s.n0[..., :3] * 2 - 1, nor); O = NEW + s.name + "/" + s.name; al = [s.c0[..., 3:]] if s.c0.shape[2] == 4 else []
        write(O + "_BaseColor.png", q8(np.dstack([l2s(col)[..., ::-1]] + al))); write(O + "_Normal.png", q8(np.dstack([(nor * .5 + .5)[..., ::-1]] + ([s.n0[..., 3:]] if s.n0.shape[2] == 4 else [])))); write(O + "_MetallicSmoothness.png", q8(np.dstack([s.m0[..., 2], s.m0[..., 1], met, smo])))
        print(s.name, "mean", (l2s(s.old[s.on].mean(0)) * 255).round(), "->", (l2s(col[s.on].mean(0)) * 255).round()); credits((DH_WORK + "/work/cabin/tex/credits.json"))
        if os.path.isdir(BASE + s.name): open(BASE + s.name + "/own.txt", "w").write(sign(s.name))
        if show_: show("../look/m_%s.jpg" % s.name, cv2.resize(np.hstack([s.old, col, (nor * .5 + .5) ** 2.2]).astype(np.float32), (2700, 900), interpolation=cv2.INTER_AREA))
    def base(s):
        """the sheet as rewood.py and remetal.py left it: colour (linear), roughness, metal, normal"""
        d = kept(s.name); c, n, m = (read(d + s.name + k) for k in SHEETS); return s2l(c[..., :3]), 1 - m[..., 3], m[..., 0], n[..., :3] * 2 - 1
    def age(s, col, rough, nor, on, much=1., foot=None, seed=0, algae=1., bumps=1.):
        """wood that stands in the open: silver where sun and rain get at it, green and dark near the ground, a little lichen. The grain stays"""
        a = np.where(np.abs(s.nx) > .6, s.z, s.x); b = np.where(np.abs(s.ny) > .6, s.z + .7, s.y); big, mid, sml, fine = s.n2(a, b, .50, 81 + seed), s.n2(a, b, .11, 82 + seed), s.n2(a, b, .030, 83 + seed), s.n2(a, b, .010, 84 + seed, 3); up = S(s.ny, .3, .8); under = S(-s.ny, .3, .8); foot = s.lo[1] if foot is None else foot; h = s.y - foot
        l = lum(col); g = np.clip(l / np.maximum(blur(l, 14), 1e-4), .35, 1.7); lvl = np.clip(blur(l, 30) / np.maximum(l[on & s.on].mean(), 1e-4), .55, 1.5); one = lambda c: np.ones(col.shape, np.float32) * np.array(c, np.float32); damp = S(.20 + .16 * (big - .5) + .08 * (mid - .5) - h, -.06, .12)
        A = np.clip((.50 + .30 * up + .55 * (big - .5) + .30 * (mid - .5) - .30 * damp) * (1 - .45 * under) * much, 0, .93); silver = K(one((.215, .198, .172)), (g ** 1.15) * (.62 + .38 * lvl) * (.86 + .28 * mid)); c = lerp(col, silver, A)
        film = S(s.n2(a, b, .34, 85 + seed) * .8 + .25 * sml + .32 * damp + .16 * under - .06 * up, .62, 1.0) * algae; c = lerp(c, c * np.array([.62, .74, .40], np.float32) + np.array([.004, .008, .0], np.float32), film * .62)
        spot = S(s.n2(a, b, .020, 86 + seed, 3) + .5 * S(s.n2(a, b, .30, 87 + seed), .55, .8) - .10 * under, 1.10, 1.22); c = lerp(c, K(one((.30, .32, .25)), .7 + .6 * fine), spot * .75 * algae); mud = S(.5 * sml + .4 * mid + 3.4 * (.07 - h), .50, .95) * (1 - .6 * up); c = lerp(c, K(one((.078, .056, .036)), .6 + .8 * sml), mud * .85); c = K(c, 1 - .30 * damp)
        w = (on & (s.wide > 0)).astype(np.float32); return lerp(col, c, w), lerp(rough, np.clip(np.maximum(rough, .74) + .10 * A + .06 * film - .10 * damp, .5, .97), w), add_normal(nor, s.relief(((spot * .0009 + film * (sml - .5) * .0007) * bumps * w).astype(np.float32)), 1.)
