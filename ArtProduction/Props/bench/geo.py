"""Small shapes with places on the sheet of bits. Meters, x right, y up, z ahead, front to -z. A shape is (P, N, U, swatch): U in meters, laid into the swatch by sheet.py's cells."""
import math
import numpy as np
V = lambda *a: np.array(a, float)
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def rot(axis, deg):
    a = unit(V(*{"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}[axis])) if isinstance(axis, str) else unit(axis); t = math.radians(deg); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K
def to(d):
    """turns the axis y into d"""
    d = unit(d); s = np.cross((0, 1, 0), d); c = d[1]; n = np.linalg.norm(s); return np.eye(3) if n < 1e-9 and c > 0 else rot("x", 180) if n < 1e-9 else rot(s / n, math.degrees(math.atan2(n, c)))


class Mesh:
    """collects triangles; paint: name of the swatch or of a library model's own picture"""
    def __init__(s): s.parts = {}
    def add(s, paint, P, N, U): s.parts.setdefault(paint, []).append((np.asarray(P, float).reshape(-1, 3, 3), np.asarray(N, float).reshape(-1, 3, 3), np.asarray(U, float).reshape(-1, 3, 2))); return s
    def join(s, o, R=np.eye(3), at=(0, 0, 0), k=1.):
        for w, l in o.parts.items():
            for P, N, U in l: s.add(w, P * k @ R.T + V(*at), N @ R.T, U)
        return s
    def box(s):
        q = np.concatenate([P.reshape(-1, 3) for l in s.parts.values() for P, _, _ in l]); return q.min(0), q.max(0)


class Kit:
    """fine: 0 near, 1 middle, 2 far"""
    def __init__(s, cells, fine=0, seed=1): s.cells, s.fine, s.r, s.m = cells, fine, np.random.default_rng(seed), Mesh()
    def seg(s, n): return max(4, int(round(n * (1, .6, .36)[s.fine])))
    def lay(s, sw, P, N, U):
        """puts the places of one piece somewhere into its swatch; what is too long goes back and forth"""
        x, y, w, h, mw, mh = s.cells[sw]; A = 1024.; U = np.asarray(U, float).reshape(-1, 2).copy(); U -= U.min(0); e = U.max(0); pad = 5
        for i, m in enumerate((mw, mh)): U[:, i] = m - np.abs((U[:, i] % (2 * m)) - m) if e[i] > m else U[:, i] + s.r.random() * (m - e[i])
        q = np.stack([(x + pad + U[:, 0] / mw * (w - 2 * pad)) / A, 1 - (y + h - pad - U[:, 1] / mh * (h - 2 * pad)) / A], 1); s.m.add("bits", P, N, q)
    def box(s, sw, w, h, d, at=(0, 0, 0), R=np.eye(3), c=.0012):
        """stands with the middle of its foot on at"""
        H = V(w, h, d) / 2; c = min(c, *(H * .45)); tri, nor, uv = [], [], []
        def quad(p, n, u): [(tri.append(p[i]), nor.append(n[i]), uv.append(u[i])) for i in (0, 1, 2, 0, 2, 3)]
        for ax in range(3):
            a, b = (ax + 1) % 3, (ax + 2) % 3
            for sg in (-1, 1):
                p = np.zeros((4, 3)); p[:, ax] = sg * H[ax]; p[:, a] = V(-1, 1, 1, -1) * (H[a] - c); p[:, b] = V(-1, -1, 1, 1) * (H[b] - c); n = np.zeros(3); n[ax] = sg; u = p[:, [b, a]] if ax == 1 else p[:, [a, b]] if ax == 2 else p[:, [b, a]]; quad(p, [n] * 4, u)
        if s.fine < 2:
            for ax in range(3):
                a, b = (ax + 1) % 3, (ax + 2) % 3
                for sa in (-1, 1):
                    for sb in (-1, 1): p = np.zeros((4, 3)); p[:, ax] = V(-1, 1, 1, -1) * (H[ax] - c); p[:2, a], p[2:, a] = sa * H[a], sa * (H[a] - c); p[:2, b], p[2:, b] = sb * (H[b] - c), sb * H[b]; n = np.zeros((4, 3)); n[:2, a] = sa; n[2:, b] = sb; quad(p, unit(n + .35 * np.roll(n, 2, 0)), np.stack([p[:, ax], V(0, 0, c, c)], 1))
        s.lay(sw, (np.array(tri) + V(0, H[1], 0)) @ R.T + V(*at), np.array(nor) @ R.T, uv)
    def lathe(s, sw, prof, n=16, at=(0, 0, 0), R=np.eye(3), sharp=38):
        """prof: (radius, height), from below to above on the outside"""
        q = np.array(prof, float); n = s.seg(n); e = np.diff(q, axis=0); L = np.linalg.norm(e, axis=1); nn = unit(np.stack([e[:, 1], -e[:, 0]], 1)); run = np.r_[0, np.cumsum(L)]; P, N, U = [], [], []; r_ = q[:, 0].max()
        for i in range(len(e)):
            if L[i] < 1e-7: continue
            n0 = unit(nn[i] + nn[i - 1]) if i and nn[i] @ nn[i - 1] > math.cos(math.radians(sharp)) else nn[i]; n1 = unit(nn[i] + nn[i + 1]) if i + 1 < len(e) and nn[i] @ nn[i + 1] > math.cos(math.radians(sharp)) else nn[i]
            for j in range(n):
                t = 2 * np.pi * np.arange(j, j + 2) / n; c, z = np.cos(t), np.sin(t); f = lambda k, w: V(q[w, 0] * c[k], q[w, 1], q[w, 0] * z[k]); g = lambda k, m: V(m[0] * c[k], m[1], m[0] * z[k]); u = lambda k, w: V(t[k] * r_, run[w])
                for tri in (((0, i, n0), (0, i + 1, n1), (1, i + 1, n1)), ((0, i, n0), (1, i + 1, n1), (1, i, n0))):
                    p = [f(k, w) for k, w, _ in tri]
                    if np.linalg.norm(np.cross(p[1] - p[0], p[2] - p[0])) > 1e-12: P += p; N += [g(k, m) for k, _, m in tri]; U += [u(k, w) for k, w, _ in tri]
        s.lay(sw, np.array(P) @ R.T + V(*at), np.array(N) @ R.T, U)
    def tube(s, sw, pts, r, n=8, cap=True, steps=None):
        """along points (a curve through them if steps is given); r: one number or one per point"""
        p = np.array(pts, float); r = np.full(len(p), r, float) if np.isscalar(r) else np.array(r, float)
        if steps:
            m = max(2, int(round(steps * (1, .6, .34)[s.fine]))); a = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); o, ro = [], []
            for i in range(len(p) - 1):
                for t in np.arange(m) / m: A, B, C, D = a[i:i + 4]; o.append(.5 * (2 * B + (C - A) * t + (2 * A - 5 * B + 4 * C - D) * t * t + (3 * B - A - 3 * C + D) * t ** 3)); ro.append(r[i] + (r[i + 1] - r[i]) * t)
            p, r = np.array(o + [p[-1]]), np.array(ro + [r[-1]])
        n = s.seg(n); d = unit(np.gradient(p, axis=0)); x = np.cross(d[0], (0, 1, 0) if abs(d[0][1]) < .9 else (1, 0, 0)); x = unit(x); X = []
        for i in range(len(p)): x = unit(x - d[i] * (x @ d[i])); X.append(x)
        X = np.array(X); Y = np.cross(d, X); t = 2 * np.pi * np.arange(n + 1) / n; ring = np.cos(t)[None, :, None] * X[:, None] + np.sin(t)[None, :, None] * Y[:, None]; Q = p[:, None] + ring * r[:, None, None]; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]; i, j = np.mgrid[:len(p) - 1, :n]; i, j = i.ravel(), j.ravel()
        a = np.stack([i, i + 1, i + 1, i, i + 1, i], 1).ravel(); b = np.stack([j, j, j + 1, j, j + 1, j + 1], 1).ravel(); s.lay(sw, Q[a, b], ring[a, b], np.stack([t[b] * r.max(), run[a]], 1))
        if cap and s.fine < 2:
            for k, sg in ((0, -1), (-1, 1)): c = np.array([[p[k], Q[k, j_], Q[k, j_ + 1]] for j_ in range(n)]).reshape(-1, 3); s.lay(sw, c, np.tile(d[k] * sg, (len(c), 1)), np.stack([(c - p[k]) @ X[k], (c - p[k]) @ Y[k]], 1))
    def plate(s, sw, poly, h, at=(0, 0, 0), R=np.eye(3)):
        """a flat outline (x, z), star shaped round 0, h high"""
        q = np.array(poly, float); m = len(q); P, N, U = [], [], []
        for y, sg in ((0, -1), (h, 1)):
            for j in range(m): a, b = q[j], q[(j + 1) % m]; P += [V(0, y, 0), V(a[0], y, a[1]), V(b[0], y, b[1])]; N += [V(0, sg, 0)] * 3; U += [V(0, 0), a, b]
        for j in range(m): a, b = q[j], q[(j + 1) % m]; e = b - a; n = unit(V(e[1], 0, -e[0])); n = n if n[0] * a[0] + n[2] * a[1] > 0 else -n; l = np.linalg.norm(e); c = [V(a[0], 0, a[1]), V(b[0], 0, b[1]), V(b[0], h, b[1]), V(a[0], h, a[1])]; w = [V(0, 0), V(l, 0), V(l, h), V(0, h)]; P += [c[i] for i in (0, 1, 2, 0, 2, 3)]; U += [w[i] for i in (0, 1, 2, 0, 2, 3)]; N += [n] * 6
        s.lay(sw, np.array(P) @ R.T + V(*at), np.array(N) @ R.T, U)
    # ---- what lies about in a workshop
    def screw(s, at, R=np.eye(3), l=.028, r=.0022, sw="steel"):
        s.lathe(sw, [(0, 0), (r * .5, .001), (r, l * .14), (r, l * .86), (r * 1.1, l * .87), (r * 2.1, l * .97), (r * 1.9, l), (0, l)], 7, at, R)
    def nut(s, at, R=np.eye(3), r=.0065, sw="steel"):
        s.lathe(sw, [(r * .5, .0055), (r * .5, 0), (r, 0), (r, .0055), (r * .5, .0055)], (6, 10, 14)[min(s.fine, 1)], at, R)
    def washer(s, at, R=np.eye(3), r=.009, sw="steel"): s.lathe(sw, [(r * .45, .0014), (r * .45, 0), (r, 0), (r, .0014), (r * .45, .0014)], 12, at, R)
    def spring(s, at, R=np.eye(3), r=.006, l=.034, turns=6, sw="steel"):
        t = np.linspace(0, 1, (turns * 7, turns * 5, turns * 3)[s.fine]); s.tube(sw, np.stack([r * np.cos(t * turns * 6.283), t * l, r * np.sin(t * turns * 6.283)], 1) @ R.T + V(*at), .0009, 5, False)
    def gear(s, at, R=np.eye(3), r=.018, teeth=16, h=.004, sw="brass"):
        if s.fine == 2: return s.lathe(sw, [(0, 0), (r, 0), (r, h), (0, h)], 16, at, R)
        o = []
        for i in range(teeth):
            for f, q in ((.02, .86), (.22, 1.), (.52, 1.), (.74, .86)): a = 2 * np.pi * (i + f) / teeth; o.append((q * r * math.cos(a), q * r * math.sin(a)))
        s.plate(sw, o, h, at, R); s.lathe("iron", [(0, h), (r * .2, h), (r * .2, h + .0025), (0, h + .0025)], 8, at, R)
    def valve(s, at, R=np.eye(3), h=.062, r=.012):
        """a radio tube"""
        s.lathe("black", [(0, 0), (r * .92, 0), (r * .92, h * .24), (0, h * .24)], 12, at, R); s.lathe("glass", [(r * .86, h * .24), (r, h * .34), (r, h * .74), (r * .7, h * .92), (r * .18, h), (0, h * 1.02)], 12, at, R)
        for x in (-.4, .4): s.tube("steel", np.array([(x * r, -.006, 0), (x * r, 0, 0)]) @ R.T + V(*at), .0009, 4)
