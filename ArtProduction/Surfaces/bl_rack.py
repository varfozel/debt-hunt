# blender -t 4 -b --factory-startup --python bl_rack.py -- x [mac] [thin]     clothes for the coat racks. mac: drapes a long raincoat on a peg (scene/cloth_mac.npz); thin: jacket, raincoat and hat in three tiers with the normals of the fine skin (scene/rack_NAME.npz)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_cloth import *                                       # "x" is no name there, so nothing is draped by it
from mathutils.kdtree import KDTree
W = (DH_WORK + "/work/cabin/"); todo2 = sys.argv[sys.argv.index("--") + 1:]
def pattern(half, neck, st, seed=1):
    """points and triangles of a flat pattern given by its right half"""
    poly = half + [(-x, y) for x, y in half[::-1]]; bd, tag = [], []; op = {3, len(poly) - 5, len(poly) - 1}
    def inside(p):
        c = False; j = len(poly) - 1
        for i in range(len(poly)):
            (xi, yi), (xj, yj) = poly[i], poly[j]
            if (yi > p[1]) != (yj > p[1]) and p[0] < (xj - xi) * (p[1] - yi) / (yj - yi) + xi: c = not c
            j = i
        return c
    for i in range(len(poly)):
        p, r = np.array(poly[i]), np.array(poly[(i + 1) % len(poly)]); n = max(1, int(round(np.linalg.norm(r - p) / st)))
        for k in range(n): bd.append(p + (r - p) * k / n); tag.append(i in op and k > 0)
    edge = np.array(bd); pts = []; y = st * .8; row = 0
    while y < neck + .1:
        x = -.8 + (row % 2) * st / 2
        while x < .8:
            if inside((x, y)) and np.min(np.linalg.norm(edge - (x, y), axis=1)) > st * .55: pts.append((x, y))
            x += st
        y += st * .866; row += 1
    V2 = [Vector(p) for p in bd] + [Vector(p) for p in pts]; vo, _, fo, _, _, _ = delaunay_2d_cdt(V2, [], [list(range(len(bd)))], 1, 1e-5); return np.array([tuple(p) for p in vo]), [f for f in fo if len(f) == 3], edge, tag
if "mac" in todo2:
    fresh(); box((-2, -3, -.3), (2, 3, 0), .003); L = .90; hem = .345; a = math.radians(27); sx, sy = .222, L - .055; sl = .62; cx, cy = sx + sl * math.sin(a), sy - sl * math.cos(a); nx, ny = math.cos(a), math.sin(a); cw, aw = .088, .115
    half = [(hem + .01, 0), (hem - .030, .28), (.272, .60), (cx - nx * cw, cy - ny * cw), (cx + nx * cw, cy + ny * cw), (sx + nx * aw * .92 + .012, sy + ny * aw * .5 - .01), (.17, L - .025), (.092, L), (.098, L + .058)]; vo, fo, edge, tag = pattern(half, L, .0165)
    n = len(vo); dist = np.min(np.linalg.norm(vo[:, None] - edge[None], axis=2), axis=1); puff = .022 * np.sqrt(np.clip(dist / .12, 0, 1)); isb = dist < 1e-4; bi = [int(np.argmin(np.linalg.norm(edge - p, axis=1))) if b else -1 for p, b in zip(vo, isb)]; r = np.random.default_rng(4); wave = .010 * np.sin(vo[:, 0] * 21 + 1) * np.clip(1 - vo[:, 1] / .8, 0, 1) + .006 * np.sin(vo[:, 0] * 47 + vo[:, 1] * 9)
    front = np.arange(n) + n; P = np.concatenate([np.stack([vo[:, 0], vo[:, 1] - L, .030 - puff * .55], 1), np.stack([vo[:, 0], vo[:, 1] - L, .036 + puff + wave], 1)])
    for i in range(n):
        if isb[i] and not tag[bi[i]] and vo[i, 1] < L: front[i] = i; P[i, 2] = .033
    F = [(a_, c_, b_) for a_, b_, c_ in fo] + [(front[a_], front[b_], front[c_]) for a_, b_, c_ in fo]; use = np.unique(np.array(F)); m = -np.ones(2 * n, int); m[use] = np.arange(len(use)); F = [tuple(int(k) for k in m[list(q)]) for q in F]; P = P[use]; side = (use >= n).astype(int); uv = np.concatenate([vo, vo])[use]; P[:, 1] += -.012
    pins = [i for i in range(len(P)) if side[i] == 0 and abs(uv[i][0]) < .024 and uv[i][1] > L - .004]; G = P.copy()
    for i in pins: G[i, 2] = .040 + .01 * abs(uv[i][0]) / .024; G[i, 0] *= .45
    np.savez(OUT + "mac_side.npz", side=side, nf=len(fo)); print("pins", len(pins)); run("mac", P, F, uv, pins, 150, G, mass=.45, tension=26, shear=11, bend=1.6, damp=1.6, selfd=.005, drag=14)
if "thin" in todo2:
    import geo                                               # the library's models and the thinning of the cabin
    def fine(v, t): n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); o = np.zeros_like(v); [np.add.at(o, t[:, k], n) for k in range(3)]; return o / np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-12)
    def tiers(name, v, t, uv, many, mat=None):
        n = fine(v, t); kd = KDTree(len(v)); [kd.insert(p, i) for i, p in enumerate(v)]; kd.balance(); o = {}
        for d, k in enumerate(many):
            fresh(); p, tt, q, m = geo.thin(v, t, uv, k, mat); c = np.cross(p[tt[:, 1]] - p[tt[:, 0]], p[tt[:, 2]] - p[tt[:, 0]]); w = np.zeros_like(p); [np.add.at(w, tt[:, j], c) for j in range(3)]; w /= np.maximum(np.linalg.norm(w, axis=1, keepdims=True), 1e-12); nn = []
            for x, a in zip(p, w): near_ = [i for _, i, _ in kd.find_n(x, (4, 10, 24)[d])]; s = [n[i] for i in near_ if n[i] @ a > .1]; nn.append(np.mean(s, 0) if s else a)
            nn = np.array(nn); o.update({"P%d" % d: p, "N%d" % d: nn / np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-12), "Q%d" % d: q, "T%d" % d: tt, "M%d" % d: m}); print(name, "tier", d, len(tt), "triangles", p.min(0).round(3), p.max(0).round(3), "uv", q.min(0).round(3), q.max(0).round(3), flush=True)
        np.savez(W + "scene/rack_%s.npz" % name, **o)
    for name in ("coat", "mac"):
        z = np.load(OUT + "cloth_%s.npz" % name); f = z["f"][:, :3]; nf = int(np.load(OUT + name + "_side.npz")["nf"]); tiers(name, z["v"], f, z["uv"], (3600, 900, 260), (np.arange(len(f)) >= nf).astype(int))
    fresh(); r = geo.model("fishermans_hat", 0); print("hat", [getattr(x, "shape", x) for x in r]); v, t, uv = r[0], r[1], r[2]; tiers("hat", v, t, uv, (1500, 420, 120))
