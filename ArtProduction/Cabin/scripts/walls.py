# Everything that is nailed, painted or smeared on the walls.
from kit3 import *
import dh_unity as U
FLOOR = .0185
REAR = 2.447
LEFT = -3.102
RIGHT = 3.102
FRONT = -2.458
BASE = U.ROOT + "/Assets/Art/WorldLocations/Base_0.prefab"
rng = lambda s: np.random.default_rng(s)

def boards(p, start, d, N, length, seed, y0=FLOOR, H=1.0, skip={}, pale=(), t=.010):
    """standing boards side by side; skip: index -> part of the height that is left"""
    r = rng(seed)
    d = unit(d)
    N = unit(N)
    p.room = N
    x = 0.
    i = 0
    last = [-9, -9, -9]
    while x < length - .03:
        w = min(r.uniform(.093, .1125), length - x)
        k = int(r.integers(0, 16))
        while k in last: k = int(r.integers(0, 16))
        last = last[1:] + [k]
        h = H + r.uniform(-.004, .004)
        P = np.asarray(start, float) + d * x + np.array([0, y0, 0]) + N * r.uniform(0, .0022)
        lean = d * r.normal(0, .0016) + np.array([0, 1, 0])
        tk = t + r.uniform(-.0015, .002)
        c = w / .1133
        if i in skip:
            left = skip[i]
            if left > 0:                                     # snapped off: splinters of different length
                m = 9
                e = left + np.cumsum(r.normal(0, .035, m))
                e -= e.mean() - left
                for j in range(m):
                    p.board(P + d * (w * j / m), lean, d, float(np.clip(e[j], .05, h)), w / m, tk, "wain%d" % k,
                        (0, float(np.clip(e[j], .05, h)) / 1.02), (c * j / m, c * (j + 1) / m), turn=True, bevel=.0008)
        elif i in pale:
            p.board(P, lean, d, h, w, tk + .002, "pale%d" % (i % 4), (.05 + .4 * (i % 2), .05 + .4 * (i % 2) + h / 2),
                (.05, .05 + w / .137), bevel=.0025)
        else:
            p.board(P, lean, d, h, w, tk, "wain%d" % k, (0, h / 1.02), (0, c) if r.random() < .5 else (c, 0), turn=True,
                bevel=.0026, bow=r.uniform(-.0015, .003), seg=2)
        x += w + r.uniform(.0012, .0042)
        i += 1

def rail(p, start, d, N, length, seed, out=.012, y=.988):
    r = rng(seed)
    d, N = unit(d), unit(N)
    p.room = N
    x = 0
    while x < length - .02:
        l = min(r.uniform(1.5, 2.0), length - x)
        l = length - x if length - x - l < .25 else l
        a = r.uniform(0, max(1 - l / 2, 0))
        P = np.asarray(start, float) + d * x + np.array([0, y + r.uniform(-.002, .002), 0])
        p.board(P, d, (0, 1, 0), l - .002, .046, out + .024, "cap", (a, min(a + l / 2, 1)), (0, .72), bevel=.004, edge="cap")
        x += l

def skirting(p, start, d, N, length, seed, out=.011, gaps=()):
    r = rng(seed)
    d, N = unit(d), unit(N)
    p.room = N
    x = 0
    k = 0
    while x < length - .02:
        l = min(r.uniform(1.4, 2.0), length - x)
        a = r.uniform(0, max(1 - l / 2, 0))
        if k not in gaps:
            p.board(np.asarray(start, float) + d * x + N * out + np.array([0, FLOOR + r.uniform(0, .003), 0]), d, (0, 1, 0),
                l - .003, .098, .013, "skirt", (a, min(a + l / 2, 1)), (1, 0) if False else (0, 1), bevel=.004)
        x += l
        k += 1

# --- decals: shells that follow the real triangles of what lies below -------------------------------------
class Skin:
    """triangles that decals may stick to: the room side of the base walls, floor, roof and the new boards"""
    def __init__(s):
        s.t = []
        s.n = []
    def base(s, want, keep):
        for p, name, W, mesh, ms in U.parts(BASE):
            if not any(w in p for w in want): continue
            m = U.unity_mesh(mesh)
            v = m["v"] @ W[:3, :3].T + W[:3, 3]
            q = v[m["vi"][m["t"]]]
            n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
            l = np.linalg.norm(n, axis=1)
            ok = l > 1e-9
            q, n = q[ok], n[ok] / l[ok, None]
            k = keep(q.mean(1), n)
            s.t.append(q[k])
            s.n.append(n[k])
        return s
    def piece(s, p, keep=None):
        v, t, n, uv = p.arrays()
        q = v[t]
        n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        l = np.linalg.norm(n, axis=1)
        ok = l > 1e-9
        q, n = q[ok], n[ok] / l[ok, None]
        k = keep(q.mean(1), n) if keep else np.ones(len(q), bool)
        s.t.append(q[k])
        s.n.append(n[k])
        return s
    def all(s): return np.concatenate(s.t), np.concatenate(s.n)

def clip(poly, uv, k, side, lim):
    """keeps the part of the polygon where uv[k] is on the good side of lim"""
    o, q = [], []
    m = len(poly)
    for i in range(m):
        a, b = poly[i], poly[(i + 1) % m]
        ua, ub = uv[i], uv[(i + 1) % m]
        da, db = (ua[k] - lim) * side, (ub[k] - lim) * side
        if da >= 0:
            o.append(a)
            q.append(ua)
        if (da >= 0) != (db >= 0):
            t = da / (da - db)
            o.append(a + (b - a) * t)
            q.append(ua + (ub - ua) * t)
    return o, q

def decal(p, skin, cell, proj, off=.0015, face=None, a=(0, 1), b=(0, 1), least=.25):
    """proj(points) -> (n,2) in 0..1; whatever lies outside is cut away. face: direction the decal is thrown from"""
    T, Nn = skin
    ok = np.ones(len(T), bool) if face is None else Nn @ unit(face) >= least
    w = np.asarray(proj(T.reshape(-1, 3)), float).reshape(-1, 3, 2)
    ok &= (w.min(1) < 1).all(1) & (w.max(1) > 0).all(1)
    got = 0
    for i in np.nonzero(ok)[0]:
        P, Q = list(T[i] + Nn[i] * off), list(w[i])
        for k, sd, lim in ((0, 1, 0), (0, -1, 1), (1, 1, 0), (1, -1, 1)):
            P, Q = clip(P, Q, k, sd, lim)
            if len(P) < 3: break
        if len(P) < 3: continue
        p.poly(P, [cuv(cell, a[0] + (a[1] - a[0]) * u, b[0] + (b[1] - b[0]) * v) for u, v in Q], Nn[i], cell=cell)
        got += 1
    return got

def plane(o, U_, V_, w, h):
    """a rectangle in space: origin corner, two directions, size"""
    o, U_, V_ = np.asarray(o, float), unit(U_), unit(V_)
    return lambda q: np.stack([(q - o) @ U_ / w, (q - o) @ V_ / h], -1)
