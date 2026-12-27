"""out/face.npz, back.npz, side.npz -> the five sheets of the relic and its three meshes.
  relic_make.py sheets          png/DH_RELIC_V01_*.png
  relic_make.py dense           out/face0..2.npz, back0..2.npz for the triangle reducer (Blender, ../final/decim.py)
  relic_make.py mesh            out/DH_RELIC_V01.npz : v, n, uv, t of the three tiers in Blender's axes (Z up; the wolf looks to +Y, which is +Z in Unity)
In between everything is in the frame of the picture: x right, y up, z towards the eye, metres."""
import numpy as np, cv2, sys, os
from scipy.spatial import Delaunay
f4 = np.float32; HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"; cv2.setNumThreads(2); ID = "DH_RELIC_V01"
A, Z = .1535, .1425                       # metres per unit: across, and for the heights
SIZE = 1024; SF, CF = 362., (372., 372.)    # the face: pixels per unit, its middle
SB = 248.; BL, BR = (752. + SB * 1.012, 4. + SB * 1.016), (752. + 4, 4. + SB * 1.016 * 3 + 6)   # the back in two halves: where x = 0 lies in both
STRIP = [(4., 748. + 92 * k, 736., 86.) for k in range(3)]                             # the edge: three times 120 degrees
TOP, LOW = -.0005, -.0300                                                            # the edge of the disc reaches from here to here
edge = lambda th: 1 / (1 + .010 * np.interp(np.degrees(th) % 360, *_edge))


def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, 12.92 * x, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
def small(a, s):
    """soft enough to be drawn s times smaller"""
    return cv2.GaussianBlur(a.astype(f4), (0, 0), max(.01, .42 * s)) if s > 1.2 else a.astype(f4)


def sheets():
    F, B, S = [np.load(HERE + "out/%s.npz" % n) for n in ("face", "back", "side")]; n = F["H"].shape[0]; yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(f4) + .5; out = {}
    for k in ("color", "rough", "metal", "ao", "glow", "n"):
        f = small(F[k], n / 2.12 / SF); fm = cv2.remap(f, ((xx - CF[0]) / SF + 1.06) * n / 2.12 - .5, (1.06 + (yy - CF[1]) / SF) * n / 2.12 - .5, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE); a = fm.copy(); nb = B["H"].shape[0]; b = small(B[k], nb / 2.12 / SB)
        for (cx, cy), y0, y1 in ((BL, 0, 509), (BR, 509, SIZE)):
            m = np.s_[y0:y1, 746:SIZE]; a[m] = cv2.remap(b, ((xx[m] - cx) / SB + 1.06) * nb / 2.12 - .5, (1.06 + (yy[m] - cy) / SB) * nb / 2.12 - .5, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        s = S[k].astype(f4); s = np.concatenate([s[:, -40:], s, s[:, :40]], 1); W = S[k].shape[1]
        for i, (x0, y0, w, h) in enumerate(STRIP):
            m = np.s_[int(y0) - 3:int(y0 + h) + 3, 0:744]; a[m] = cv2.remap(s, 40 + (i + (xx[m] - x0) / w) * W / 3 - .5, (yy[m] - y0) / h * s.shape[0] - .5, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        out[k] = a
    os.makedirs(HERE + "png", exist_ok=True); save = lambda a, kind: cv2.imwrite(HERE + "png/%s_%s.png" % (ID, kind), (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)[..., [2, 1, 0] + ([3] if a.shape[-1] == 4 else [])])
    save(srgb(out["color"]), "BaseColor"); q = out["n"]; q /= np.maximum(np.linalg.norm(q, axis=-1, keepdims=True), 1e-6); save(q * .5 + .5, "Normal"); m = out["metal"]; save(np.stack([m, m, m, 1 - out["rough"]], -1), "MetallicSmoothness"); save(np.repeat(out["ao"][..., None], 3, -1), "Occlusion"); save(srgb(out["glow"]), "Emission")
    print("sheets written; light covers %.1f %% of the face" % (100 * (srgb(out["glow"])[:740, :740].max(-1) > .12).mean() / (np.pi / 4)))


def outline(K, split):
    """points round the disc, counter-clockwise from 0 degrees; the split bites into it above and below"""
    F = np.load(HERE + "out/face.npz"); n = len(F["xl"]); y = 1.06 - (np.arange(n) + .5) / n * 2.12; th = np.radians(np.arange(K) * 360. / K); R0 = .996; P = [(np.cos(t) * R0, np.sin(t) * R0) for t in th]
    if split:
        for s, bite in ((1, .050), (-1, .030)):
            Y = s * .985; a, b = [float(np.interp(Y, y[::-1], F[k][::-1])) for k in ("xl", "xr")]; c = (a + b) / 2; w = (b - a) / 2; q = [np.sqrt(R0 ** 2 - x * x) for x in (a, b)]; new = [(b, s * q[1]), (c + w * .35, s * (q[1] - bite)), (c - w * .35, s * (q[0] - bite)), (a, s * q[0])][::s]
            keep = [p for p in P if not (p[1] * s > 0 and a - .012 < p[0] < b + .012)]; ang = lambda p: np.arctan2(p[1], p[0]) % (2 * np.pi); i = sum(ang(p) < ang(new[0]) for p in keep); P = keep[:i] + new + keep[i:]
    return np.array(P)


def heights():
    F, B = [np.load(HERE + "out/%s.npz" % n) for n in ("face", "back")]; n = F["H"].shape[0]; nb = B["H"].shape[0]; hf = cv2.GaussianBlur(F["H"], (0, 0), .0035 / 2.12 * n); hb = cv2.GaussianBlur(B["H"], (0, 0), .0045 / 2.12 * nb)
    def at(h, m, x, y):
        k = -(-len(x) // 1024); g = lambda q: np.pad(q, (0, k * 1024 - len(q)), mode="edge").reshape(k, 1024).astype(f4); return cv2.remap(h, g((x + 1.06) * m / 2.12 - .5), g((1.06 - y) * m / 2.12 - .5), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).ravel()[:len(x)]
    dome = lambda r: LOW - .0130 * np.clip(1 - r ** 2, 0, 1) ** .75
    return lambda x, y: at(hf, n, x, y) * Z, lambda x, y: dome(np.hypot(x, y)) - at(hb, nb, x, y) * Z          # the back: x as one looks at it


TIERS = [(132, True, 6200, 1550, .0070), (60, True, 2080, 480, .0100), (24, False, 450, 130, .0180)]
def dense():
    zf, zb = heights()
    for l, (K, split, tf, tb, d) in enumerate(TIERS):
        O = outline(K, split); poly = (O * 30000).astype(np.int32)[:, None]
        g = np.arange(-1, 1, d); gx, gy = np.meshgrid(g, g); gx = gx + (np.arange(len(g)) % 2)[:, None] * d / 2; q = np.stack([gx.ravel(), gy.ravel()], 1); ins = np.array([cv2.pointPolygonTest(poly.astype(f4), (float(a * 30000), float(b * 30000)), True) for a, b in q]) / 30000; q = q[ins > d * .55]
        def build(name, parts, want, h, sgn):
            """parts: point lists whose first `fix` points stay where they are; what they share is welded"""
            V, T, G = [], [], []; n = 0
            for P, fix in parts:
                t = Delaunay(P).simplices; c = P[t].mean(1); ok = np.array([cv2.pointPolygonTest(poly.astype(f4), (float(a * sgn * 30000), float(b * 30000)), False) for a, b in c]) > 0; t = t[ok]; e1, e2 = P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]; ar = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]; t[ar < 0] = t[ar < 0][:, ::-1]; t = t[np.abs(ar) > 1e-9]; g_ = np.zeros(len(P)); g_[:fix] = 99; V.append(P); T.append(t + n); G.append(g_); n += len(P)
            P, t, reg = np.concatenate(V), np.concatenate(T), np.concatenate(G); _, first, inv = np.unique(np.round(P * 1e7).astype(np.int64), axis=0, return_index=True, return_inverse=True); P, reg, t = P[first], reg[first], inv.reshape(-1)[t]; on = np.abs(np.hypot(*(P / 1).T)) > 0; z = h(P[:, 0], P[:, 1]); rim = {tuple(q_) for q_ in np.round(O * [sgn, 1] * 1e7).astype(np.int64)}; z[[tuple(q_) in rim for q_ in np.round(P * 1e7).astype(np.int64)]] = TOP if sgn > 0 else LOW
            np.savez(HERE + "out/%s%d.npz" % (name, l), v=np.c_[P * A, z].astype(f4), t=t.astype(np.int32), reg=reg, want=np.array([want]), A=np.zeros((len(P), 3), f4)); print(name, l, "outline", len(O), "triangles", len(t), "->", want)
        build("face", [(np.r_[O, q], len(O))], tf, zf, 1); M = O * [-1, 1]; m = (14, 7, 4)[l]; ends = M[np.abs(M[:, 0]) < 1e-9]; assert len(ends) == 2, ends; seam = np.c_[np.zeros(m), np.linspace(ends[:, 1].min(), ends[:, 1].max(), m + 2)[1:-1]]; b = q * [-1, 1]
        build("back", [(np.r_[M[s_ * M[:, 0] > -1e-9], seam, b[s_ * b[:, 0] > d * .5]], int((s_ * M[:, 0] > -1e-9).sum()) + m) for s_ in (-1, 1)], tb, zb, -1)

def unfold(v, t, fixed, h):
    """pulls the points of folded triangles towards their neighbours until nothing lies over itself"""
    P = v[:, :2].copy(); near = [set() for _ in P]
    for a, b, c in t.tolist(): near[a] |= {b, c}; near[b] |= {a, c}; near[c] |= {a, b}
    for step in range(60):
        e1, e2 = P[t[:, 1]] - P[t[:, 0]], P[t[:, 2]] - P[t[:, 0]]; ar = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]; bad = ar < 2e-8
        if not bad.any(): break
        for k in np.unique(t[bad]):
            if not fixed[k]: P[k] += .35 * (P[list(near[k])].mean(0) - P[k])
    moved = np.abs(P - v[:, :2]).max(1) > 1e-7; v = v.copy(); v[:, :2] = P; v[moved, 2] = h(P[moved, 0] / A, P[moved, 1] / A) if moved.any() else 0; print("  folds after", step, "steps:", int(bad.sum()), "points moved:", int(moved.sum())); return v


def mesh():
    zf, zb = heights()
    tiers = []
    for l, (K, split, *_r) in enumerate(TIERS):
        O = outline(K, split); V, N, U, T = [], [], [], []; n = 0
        def add(v, nn, uv, t):
            nonlocal n; V.append(v); N.append(nn); U.append(uv); T.append(t + n); n += len(v)
        f = np.load(HERE + "out/face%d_out.npz" % l); v = f["v"].astype(float); on = np.abs(v[:, 2] - TOP) < 1e-7; v = unfold(v, f["t"], on & (np.hypot(v[:, 0], v[:, 1]) > .9 * A), zf); add(v, np.tile([0., 0, 1], (len(v), 1)), np.c_[CF[0] + v[:, 0] / A * SF, CF[1] - v[:, 1] / A * SF], f["t"])
        b = np.load(HERE + "out/back%d_out.npz" % l); v, t = b["v"].astype(float), b["t"]; v = unfold(v, t, (np.abs(v[:, 0]) < 1e-7) | (np.abs(v[:, 2] - LOW) < 1e-7) & (np.hypot(v[:, 0], v[:, 1]) > .9 * A), zb); c = v[t][:, :, 0]; side = np.where(np.abs(c).max(1) == np.abs(c.max(1)), 1, -1); side = np.where(c.mean(1) > 0, 1, -1); cross = (c.min(1) < -1e-5) & (c.max(1) > 1e-5)
        if cross.any(): print("tier", l, ":", int(cross.sum()), "triangles of the back lie across the seam")
        for s, (cx, cy) in ((-1, BL), (1, BR)):
            tt = t[side == s]; k, inv = np.unique(tt, return_inverse=True); w = v[k]; add(np.c_[-w[:, 0], w[:, 1], w[:, 2]], np.tile([0., 0, -1], (len(w), 1)), np.c_[cx + w[:, 0] / A * SB, cy - w[:, 1] / A * SB], inv.reshape(-1, 3))
        rings = [(0, TOP, 0.), (.010, -.0075, .22), (.010, -.0230, .78), (0, LOW, 1.)] if l == 0 else [(0, TOP, 0.), (.012, -.0150, .5), (0, LOW, 1.)] if l == 1 else [(0, TOP, 0.), (0, LOW, 1.)]; th = np.arctan2(O[:, 1], O[:, 0]) % (2 * np.pi); m = len(O); R = np.hypot(O[:, 0], O[:, 1])
        for i in range(m):
            j = (i + 1) % m; a, b_ = th[i], th[j] if j else 2 * np.pi; k = int(np.degrees((a + b_) / 2) // 120); x0, y0, w, h = STRIP[k]; e = O[j] - O[i]; e /= np.hypot(*e) + 1e-9; flat = np.array([e[1], -e[0]]); q, nn, uv = [], [], []
            for p, t_, r_ in ((O[i], a, R[i]), (O[j], b_, R[j])):
                er = np.array([np.cos(t_), np.sin(t_)]); nr = er if flat @ er > .8 else flat
                for bulge, z, vv in rings: q.append([*(p + er * bulge * (1 if r_ > .98 else 0)) * A, z]); nn.append([*nr, 0]); uv.append([x0 + (np.degrees(t_) / 120 - k) * w, y0 + vv * h])
            c_ = len(rings); t3 = [t for r_ in range(c_ - 1) for t in ((r_, r_ + 1, c_ + r_ + 1), (r_, c_ + r_ + 1, c_ + r_))]; add(np.array(q), np.array(nn), np.array(uv), np.array(t3))
        v, nn, uv, t = np.concatenate(V), np.concatenate(N), np.concatenate(U), np.concatenate(T); key = np.round(np.c_[v * 1e6, nn * 1e4, uv * 1e2]).astype(np.int64); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); v, nn, uv, t = v[first], nn[first], uv[first], inv.reshape(-1)[t]; t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
        g = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); ok = np.linalg.norm(g, axis=1) > 1e-10; t, g = t[ok], g[ok]; bad = ((g / np.linalg.norm(g, axis=1, keepdims=True)) * nn[t].mean(1)).sum(1) < -.05
        conv = lambda a: np.c_[-a[:, 0], a[:, 2], a[:, 1]]; tiers += [conv(v), conv(nn), np.c_[uv[:, 0] / SIZE, 1 - uv[:, 1] / SIZE], t]; print("tier", l, len(t), "triangles", len(v), "points, turned the wrong way", int(bad.sum()), "size", (v.max(0) - v.min(0)).round(4), "from", v.min(0).round(4), "to", v.max(0).round(4))
    np.savez(HERE + "out/%s.npz" % ID, **{"%s%d" % (k, l): tiers[4 * l + i] for l in range(3) for i, k in enumerate(("v", "n", "uv", "t"))})


for a in sys.argv[1:]: globals()[a]()
