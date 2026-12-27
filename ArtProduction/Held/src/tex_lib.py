# CC0 sources and image helpers for the cabin textures. Arrays are float32, colour linear, normals +Y up.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import os, glob, json, functools
os.environ["OPENCV_IO_ENABLE_OPENEXR"] = "1"
import cv2, numpy as np
LIB = (DH_LIBRARY + "/"); OUT = (DH_WORK + "/wolf-pc/held/tex/"); PPM = 1024          # texels per metre on the walls
USED = {}
s2l = lambda c: np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4).astype(np.float32)
l2s = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055).astype(np.float32)
rgb = lambda *c: s2l(np.array(c, np.float32) / 255)
def read(p):
    a = cv2.imdecode(np.fromfile(p, np.uint8), cv2.IMREAD_UNCHANGED)
    a = a.astype(np.float32) / (65535 if a.dtype == np.uint16 else 255)
    if a.ndim == 3: a = a[..., [2, 1, 0, 3][:a.shape[2]]]
    return a
@functools.lru_cache(12)
def src(name, ppm=None, size=None, ref="diff"):
    """dict col nor rough ao disp metal of a library material; resized to ppm texels per metre when its size is known (size in metres overrides)."""
    d = {}
    if os.path.isdir(LIB + "polyhaven/textures/" + name):
        b = LIB + "polyhaven/textures/" + name + "/"; f = {os.path.basename(x).lower(): x for x in glob.glob(b + "**/*.*", recursive=True)}
        def g(*k):
            for w in k:
                for n in sorted(f):
                    if w in n and n.endswith((".jpg", ".png")) and "thumb" not in n: return f[n]
        c = g("_diff_", "_albedo_", "_col1", "_col_01", "_col_1", "_col"); d["col"] = s2l(read(c)[..., :3]); nn = g("nor_gl", "nor_dx", "_nor")
        if nn: d["nor"] = read(nn)[..., :3] * 2 - 1; d["nor"][..., 1] *= -1 if "dx" in os.path.basename(nn).lower() else 1
        else: d["nor"] = slope(blur(lum(d["col"]) ** .5 * 12, .7), 1.)
        if g("_arm_"): a = read(g("_arm_")); d["ao"], d["rough"], d["metal"] = a[..., 0], a[..., 1], a[..., 2]
        else:
            if g("_rough"): d["rough"] = read(g("_rough"))
            if g("_ao_"): d["ao"] = read(g("_ao_"))
            if g("_metal"): d["metal"] = read(g("_metal"))
        if g("_disp"): d["disp"] = read(g("_disp"))
        USED[name] = "Poly Haven, CC0, https://polyhaven.com/a/" + name
        if size is None:
            for l in open(LIB + "polyhaven/index.jsonl", encoding="utf-8"):
                if '"id": "%s"' % name in l: size = json.loads(l)["dimensions"][0] / 1000; break
    else:
        b = LIB + "ambientcg/materials/" + name + "/"; f = {os.path.basename(x): x for x in glob.glob(b + "*.jpg")}
        for k, w in (("col", "_Color"), ("nor", "_NormalGL"), ("rough", "_Roughness"), ("ao", "_AmbientOcclusion"), ("disp", "_Displacement"), ("metal", "_Metalness"), ("alpha", "_Opacity")):
            for n in f:
                if w + ".jpg" in n:
                    a = read(f[n]); a = np.dstack([a] * 3) if a.ndim == 2 and k in ("col", "nor") else a; d[k] = s2l(a[..., :3]) if k == "col" else a[..., :3] * 2 - 1 if k == "nor" else a
        USED[name] = "ambientCG, CC0, https://ambientcg.com/view?id=" + name
    for k in ("rough", "ao", "disp", "metal", "alpha"):
        if k in d and d[k].ndim == 3: d[k] = d[k][..., 0]
    h, w = d["col"].shape[:2]
    if ppm and size:
        s = ppm * size / w
        for k in d: d[k] = cv2.resize(d[k], (int(round(w * s)), int(round(h * s))), interpolation=cv2.INTER_AREA if s < 1 else cv2.INTER_CUBIC)
    h, w = d["col"].shape[:2]
    d.setdefault("rough", np.full((h, w), .8, np.float32)); d.setdefault("ao", np.ones((h, w), np.float32)); d.setdefault("metal", np.zeros((h, w), np.float32)); d.setdefault("disp", np.full((h, w), .5, np.float32))
    for k in d:
        if d[k].shape[:2] != (h, w): d[k] = cv2.resize(d[k], (w, h), interpolation=cv2.INTER_AREA)
    return d
def rot(d, k=1):
    """quarter turns counter clockwise; the normals turn with the picture"""
    o = {n: np.rot90(a, k).copy() for n, a in d.items()}; n = o["nor"]
    for _ in range(k % 4): n = np.stack([-n[..., 1], n[..., 0], n[..., 2]], 2)
    o["nor"] = n; return o
def flipx(d):
    o = {n: a[:, ::-1].copy() for n, a in d.items()}; o["nor"][..., 0] *= -1; return o
def flipy(d):
    o = {n: a[::-1].copy() for n, a in d.items()}; o["nor"][..., 1] *= -1; return o
def crop(d, x, y, w, h):
    """wraps around: the sources tile"""
    H, W = d["col"].shape[:2]; yi = (np.arange(h) + int(y)) % H; xi = (np.arange(w) + int(x)) % W; return {k: a[yi][:, xi] for k, a in d.items()}
def fit(d, w, h): return {k: cv2.resize(a, (w, h), interpolation=cv2.INTER_AREA if a.shape[1] > w else cv2.INTER_CUBIC) for k, a in d.items()}
lum = lambda c: c @ np.array([.2126, .7152, .0722], np.float32)
def noise(h, w, scale, seed=0, octaves=4, sx=1., sy=1., gain=.5):
    """smooth value noise 0..1, scale = size of the biggest blobs in texels"""
    r = np.random.default_rng(seed); o = np.zeros((h, w), np.float32); a = 1.; t = 0.
    for i in range(octaves):
        gx, gy = max(2, int(np.ceil(w / (scale * sx))) + 3), max(2, int(np.ceil(h / (scale * sy))) + 3); g = r.random((gy, gx)).astype(np.float32)
        X = np.arange(w, dtype=np.float32) / (scale * sx) + 1 + r.random(); Y = np.arange(h, dtype=np.float32) / (scale * sy) + 1 + r.random()
        mx, my = np.meshgrid(X, Y); o += a * cv2.remap(g, mx.astype(np.float32), my.astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REFLECT); t += a; a *= gain; scale *= .5
        if scale < 1.2: break
    o /= t; return o
def tiled(h, w, scale, seed=0, octaves=4, gain=.5):
    """like noise, but it repeats after h and w texels"""
    r = np.random.default_rng(seed); o = np.zeros((h, w), np.float32); a = 1.; t = 0.
    for i in range(octaves):
        gx, gy = max(2, round(w / scale)), max(2, round(h / scale)); g = np.pad(r.random((gy, gx)).astype(np.float32), 3, mode="wrap"); mx, my = np.meshgrid((np.arange(w, dtype=np.float32) + .5) * gx / w + 2.5, (np.arange(h, dtype=np.float32) + .5) * gy / h + 2.5); o += a * cv2.remap(g, mx, my, cv2.INTER_CUBIC, borderMode=cv2.BORDER_REFLECT); t += a; a *= gain; scale *= .5
        if scale < 1.2: break
    return o / t
def plates(h, w, sx, sy, seed=0, warp=.35):
    """cells around scattered points, about sx by sy texels, the way old paint and lime break: a random number per cell, and the distance to the next cell in texels"""
    r = np.random.default_rng(seed); gy, gx = int(h / sy) + 6, int(w / sx) + 6; px, py, val = r.random((3, gy, gx)).astype(np.float32); X, Y = np.meshgrid(np.arange(w, dtype=np.float32) / sx + 3, np.arange(h, dtype=np.float32) / sy + 3)
    if warp: X = X + (noise(h, w, max(sx, 3) * .9, seed + 1, 3, 1., max(1., sy / sx * .5)) - .5) * warp * 2; Y = Y + (noise(h, w, max(sy, 3) * .7, seed + 2, 3) - .5) * warp
    ix, iy = np.floor(X).astype(np.int32), np.floor(Y).astype(np.int32); d1 = np.full((h, w), 9., np.float32); d2 = d1.copy(); v = np.zeros((h, w), np.float32)
    for j in (-1, 0, 1):
        for i in (-1, 0, 1):
            cx, cy = np.clip(ix + i, 0, gx - 1), np.clip(iy + j, 0, gy - 1); d = np.hypot(cx + px[cy, cx] - X, cy + py[cy, cx] - Y); n = d < d1; d2 = np.where(n, d1, np.minimum(d2, d)); v = np.where(n, val[cy, cx], v); d1 = np.where(n, d, d1)
    return v, (d2 - d1) * .5 * min(sx, sy)
def level(x, lo, hi): return np.clip((x - lo) / (hi - lo), 0, 1)
def smooth(x): return x * x * (3 - 2 * x)
def blur(a, s): return cv2.GaussianBlur(a, (0, 0), s) if s > 0 else a
def lerp(a, b, m): return a + (b - a) * (m[..., None] if a.ndim == 3 and np.ndim(m) == 2 else m)
def slope(height, strength):
    """normal from a height map given in texels"""
    dx = cv2.Sobel(height, cv2.CV_32F, 1, 0, ksize=3, scale=.125); dy = cv2.Sobel(height, cv2.CV_32F, 0, 1, ksize=3, scale=.125)
    n = np.stack([-dx * strength, dy * strength, np.ones_like(dx)], 2); return n / np.linalg.norm(n, axis=2, keepdims=True)
def add_normal(a, b, k=1.):
    n = np.stack([a[..., 0] * 1 + b[..., 0] * k, a[..., 1] + b[..., 1] * k, a[..., 2] * (1 + (b[..., 2] - 1) * min(k, 1))], 2); return n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
def mixd(a, b, m):
    o = {k: lerp(a[k], b[k], m) for k in ("col", "nor", "rough", "ao", "metal")}; o["nor"] /= np.maximum(np.linalg.norm(o["nor"], axis=2, keepdims=True), 1e-6); return o
def tint(c, target, keep=.8, sat=.25):
    """gives a crop another mean colour but keeps its light and dark detail"""
    l = lum(c); m = l.mean(); g = (l / max(m, 1e-4))[..., None]; hue = c / np.maximum(l[..., None], 1e-4); hue = hue / hue.mean((0, 1), keepdims=True); return np.clip(np.asarray(target, np.float32) * (1 + (g - 1) * keep) * (1 + (hue - 1) * sat), 0, 1)
class Sheet:
    def __init__(s, name, size=2048, alpha=False, base=(.2, .18, .15)):
        s.name = name; s.n = size; s.col = np.zeros((size, size, 3), np.float32) + np.array(base, np.float32); s.nor = np.zeros((size, size, 3), np.float32); s.nor[..., 2] = 1
        s.rough = np.full((size, size), .8, np.float32); s.ao = np.ones((size, size), np.float32); s.metal = np.zeros((size, size), np.float32); s.alpha = np.zeros((size, size), np.float32) if alpha else None
    def put(s, d, x, y, pad=4, alpha=None):
        """writes a cell and drags its border outwards so that mip maps do not bleed"""
        h, w = d["col"].shape[:2]; x0, y0, x1, y1 = max(0, x - pad), max(0, y - pad), min(s.n, x + w + pad), min(s.n, y + h + pad)
        yi = np.clip(np.arange(y0, y1) - y, 0, h - 1); xi = np.clip(np.arange(x0, x1) - x, 0, w - 1)
        for k in ("col", "nor", "rough", "ao", "metal"): getattr(s, k)[y0:y1, x0:x1] = d[k][yi][:, xi]
        if s.alpha is not None:
            a = d.get("alpha") if alpha is None else alpha; a = np.ones((h, w), np.float32) if a is None else a; s.alpha[y0:y1, x0:x1] = a[yi][:, xi] if pad and a.min() > .99 else 0; s.alpha[y:y + h, x:x + w] = a
    def save(s, cutout=None):
        os.makedirs(OUT, exist_ok=True); c = l2s(np.clip(s.col, 0, 1)); n = s.nor / np.maximum(np.linalg.norm(s.nor, axis=2, keepdims=True), 1e-6)
        q = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
        def w(p, a): cv2.imencode(".png", a)[1].tofile(p)
        base = "_BaseColor.png" if s.alpha is None else "_BaseColor_Cutout.png"
        w(OUT + s.name + base, q(np.dstack([c[..., ::-1]] + ([s.alpha] if s.alpha is not None else []))))
        w(OUT + s.name + "_Normal.png", q((n * .5 + .5)[..., ::-1])); w(OUT + s.name + "_MetallicSmoothness.png", q(np.dstack([np.zeros_like(s.ao), s.ao, s.metal, 1 - s.rough])))
        print("saved", s.name, "mean", c.mean((0, 1)).round(3), "rough", s.rough.mean().round(3))
def show(p, c, q=88): cv2.imencode(".jpg", (np.clip(l2s(np.clip(c, 0, 1)), 0, 1) * 255 + .5).astype(np.uint8)[..., ::-1], [cv2.IMWRITE_JPEG_QUALITY, q])[1].tofile(p)
def credits(path, extra=()):
    old = json.load(open(path)) if os.path.exists(path) else {}
    old.update(USED); json.dump(dict(sorted(old.items())), open(path, "w"), indent=1)
