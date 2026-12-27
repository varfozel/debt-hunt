"""findgeo.py [NAME...]   the finds as geometry: turned, drawn and cut pieces, three tiers each. Unity axes (x right, y up, z forward), metres, front -Z, the ground is y = 0.
Result scene/find_NAME.npz: per tier P, N, Q (sheet 0..1, v from the bottom), T, A (piece of every triangle); scene/find_NAME.json: where every piece lies on the sheet."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, math, sys, json, os
import atlas
from scipy.spatial import Delaunay, cKDTree
W = (DH_WORK + "/work/cabin/"); pi = math.pi
V = lambda *a: np.array(a, float)
unit = lambda v: np.asarray(v, float) / max(np.linalg.norm(v), 1e-12)
sm = lambda x, a, b: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
def cat(P, n=24, closed=False):
    """smooth curve through points (centripetal enough for short pieces)"""
    P = np.asarray(P, float); k = len(P)
    if k == 2 and not closed: t = np.linspace(0, 1, 3)[:, None]; return P[0] * (1 - t) + P[1] * t
    G = lambda i: P[i % k] if closed else (2 * P[0] - P[1] if i < 0 else 2 * P[-1] - P[-2] if i >= k else P[i]); o = []
    for i in range(k if closed else k - 1):
        a, b, c, d = G(i - 1), G(i), G(i + 1), G(i + 2); t = np.linspace(0, 1, n, endpoint=False)[:, None]; l = np.linalg.norm(c - b); m0 = (c - a) / max(np.linalg.norm(b - a) + l, 1e-9) * l; m1 = (d - b) / max(l + np.linalg.norm(d - c), 1e-9) * l
        o.append((2 * t ** 3 - 3 * t ** 2 + 1) * b + (t ** 3 - 2 * t ** 2 + t) * m0 + (-2 * t ** 3 + 3 * t ** 2) * c + (t ** 3 - t ** 2) * m1)
    return np.concatenate(o + ([] if closed else [P[-1:]]))
def rdp(P, eps):
    """which points a line needs to stay within eps of itself"""
    keep = np.zeros(len(P), bool); keep[[0, -1]] = True; st = [(0, len(P) - 1)]
    while st:
        a, b = st.pop()
        if b - a < 2: continue
        d = P[b] - P[a]; l = np.linalg.norm(d); q = P[a + 1:b] - P[a]; e = np.linalg.norm(q, axis=1) if l < 1e-9 else np.linalg.norm(q - np.clip(q @ d / l / l, 0, 1)[:, None] * d, axis=1); i = int(e.argmax())
        if e[i] > eps: keep[a + 1 + i] = True; st += [(a, a + 1 + i), (a + 1 + i, b)]
    return np.nonzero(keep)[0]
def axis(y, up=(0, 0, 1)):
    """turns the axis of a turned piece (y) to a direction"""
    y = unit(y); u = np.asarray(up, float); x = np.cross(y, u); x = unit(x) if np.linalg.norm(x) > 1e-6 else unit(np.cross(y, V(1, 0, 0))); return np.stack([x, y, np.cross(x, y)], 1)
class Obj:
    def __init__(s, d, cells=None): s.d, s.cells, s.first, s.names = d, cells if cells is not None else {}, cells is None, []; s.V, s.N, s.Q, s.T, s.A, s.k = [], [], [], [], [], 0
    def put(s, part, w, h, P, N, Q, T):
        """a piece with its own place on the sheet, w x h metres; Q 0..1 on that place"""
        if s.first and not (part[0] == "=" and part in s.cells): assert part not in s.cells, part; s.cells[part] = (w, h)      # = : many alike share one place
        if part not in s.names: s.names.append(part)
        P, N, Q, T = (np.asarray(a) for a in (P, N, Q, T)); N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-12); a = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); T = T[np.linalg.norm(a, axis=1) > 1e-10]; a = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); turn = (a * N[T].sum(1)).sum(1) < 0; T = np.where(turn[:, None], T[:, ::-1], T)
        s.V.append(P); s.N.append(N); s.Q.append(np.clip(Q, 0, 1)); s.T.append(T + s.k); s.A.append(np.full(len(T), list(s.cells).index(part))); s.k += len(P); return slice(s.k - len(P), s.k)
    def done(s): s.P, s.N, s.Q, s.T, s.A = (np.concatenate(a) for a in (s.V, s.N, s.Q, s.T, s.A)); return s
    def of(s, *parts):
        """vertices of the named pieces (beginning of the name is enough)"""
        ids = [i for i, n in enumerate(s.cells) if any(n.startswith(p) for p in parts)]; m = np.zeros(len(s.P), bool); m[s.T[np.isin(s.A, ids)].ravel()] = True; return m
    def warp(s, fn, m=None):
        """moves points and turns their normals with them"""
        m = np.ones(len(s.P), bool) if m is None else m; P = s.P[m]; e = 2e-5; F = fn(P); J = np.stack([(fn(P + e * V(*(i == k for i in range(3)))) - F) / e for k in range(3)], 2); n = np.linalg.solve(np.swapaxes(J, 1, 2), s.N[m][..., None])[..., 0]; det = np.linalg.det(J); n = n * np.sign(det)[:, None]; s.P[m] = F; s.N[m] = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
EPS = [.00013, .0007, .0024]                                 # how far a tier may leave the true shape, metres; every find has its own
FINE = dict(Samovar=(.00036, .0017, .0060), Candlestick=(.0001, .0004, .0012), Violin=(.00018, .0009, .0050), Boots=(.0002, .001, .003))
def profile(prof, d, eps=None):
    """sections of a turned shape, cm: ("s", points) is a smooth curve, ("l", points) straight with hard corners. Returns runs of (r, y, nr, ny, way)"""
    D = []; way = 0.
    for kind, pts in prof:
        pts = np.asarray(pts, float) * .01
        for q in ([cat(pts, 40)] if kind == "s" else [np.linspace(a, b, 5) for a, b in zip(pts[:-1], pts[1:])]):
            t = np.gradient(q, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; D.append(np.c_[q, t[:, 1], -t[:, 0], way + l]); way += l[-1]
    eps = eps or EPS
    if d == 0: return [q[rdp(q[:, :2], eps[0])] for q in D], way
    q = np.concatenate(D); i = rdp(q[:, :2], eps[d]); q = q[i]; q = q[np.r_[True, np.linalg.norm(np.diff(q[:, :2], axis=0), axis=1) > 1e-6]]; s = np.diff(q[:, :2], axis=0); l = np.linalg.norm(s, axis=1); n = np.c_[s[:, 1], -s[:, 0]] / l[:, None]; runs, a = [], 0
    for j in range(1, len(q)):
        hard = j == len(q) - 1 or (n[j - 1] @ n[j] < .25 and min(l[j - 1], l[j]) > 2.2 * eps[d])
        if hard:
            r = q[a:j + 1].copy(); m = np.zeros((len(r), 2)); m[:-1] += n[a:j] * l[a:j, None]; m[1:] += n[a:j] * l[a:j, None]; r[:, 2:4] = m / np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-12); runs.append(r); a = j
    return runs, way
def grid(nu, nv, k=0): i = np.arange(nu * nv).reshape(nv, nu); a, b, c, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel(); return np.r_[np.c_[a, b, c], np.c_[a, c, e]] + k
def lathe(o, part, prof, seg, R=np.eye(3), at=(0, 0, 0), wide=None, turn=0., eps=None):
    """turned piece round the y axis"""
    runs, way = profile(prof, o.d, eps); seg = seg[o.d] if isinstance(seg, tuple) else seg; th = np.linspace(0, 2 * pi, seg + 1) + turn; rm = max(r[:, 0].max() for r in runs); w = wide or 2 * pi * rm * .92; P, N, Q, T, k = [], [], [], [], 0
    for r in runs:
        c, s = np.cos(th), np.sin(th); p = np.stack([r[:, :1] * c, np.repeat(r[:, 1:2], len(th), 1), r[:, :1] * s], -1); n = np.stack([r[:, 2:3] * c, np.repeat(r[:, 3:4], len(th), 1), r[:, 2:3] * s], -1); q = np.stack([np.repeat(np.linspace(0, 1, seg + 1)[None], len(r), 0), np.repeat(r[:, 4:5] / way, len(th), 1)], -1); P.append(p.reshape(-1, 3)); N.append(n.reshape(-1, 3)); Q.append(q.reshape(-1, 2)); T.append(grid(seg + 1, len(r), k)); k += p.shape[0] * p.shape[1]
    P, N = np.concatenate(P) @ np.asarray(R).T + np.asarray(at, float), np.concatenate(N) @ np.asarray(R).T; return o.put(part, w, way, P, N, np.concatenate(Q), np.concatenate(T))
def tube(o, part, pts, rad, seg, flat=None, closed=False, up=(0, 1, 0), eps=None, round_=.6, n=24, w=None, cut=0):
    """drawn piece along a line; rad at the points; flat: (across, along up) stretches the section; the ends are domed; cut: a long one in so many lengths that share one place on the sheet"""
    d = o.d; seg = seg[d] if isinstance(seg, tuple) else seg; pts = np.asarray(pts, float); rad = np.broadcast_to(np.asarray(rad, float), len(pts)); D = cat(np.c_[pts, rad], n, closed); C, r = D[:, :3], D[:, 3]
    if closed: C, r = np.r_[C, C[:1]], np.r_[r, r[:1]]
    l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]; t = np.gradient(C, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12); a = np.zeros_like(C); u = np.asarray(up, float); a[0] = unit(u - (u @ t[0]) * t[0]) if np.linalg.norm(np.cross(u, t[0])) > 1e-4 else unit(np.cross(t[0], V(.3, .5, .8)))
    for i in range(1, len(C)): q = a[i - 1] - (a[i - 1] @ t[i]) * t[i]; a[i] = unit(q)
    if closed: g = math.atan2(np.cross(a[-1], a[0]) @ t[0], a[-1] @ a[0]); f = l / l[-1] * g; b0 = np.cross(t, a); a = a * np.cos(f)[:, None] + b0 * np.sin(f)[:, None]
    b = np.cross(t, a); i = rdp(np.c_[C, r * 1.5], (eps or EPS)[d]); i = np.unique(np.r_[i, np.linspace(0, len(C) - 1, 3 if closed else 2).astype(int)]); dr = np.gradient(r, np.maximum(l, np.arange(len(l)) * 1e-9)); C, r, t, a, b, l0, dr = C[i], r[i], t[i], a[i], b[i], l[i], dr[i]
    if not closed:                                            # domed ends
        k = (.55, .92) if d == 0 else ()
        for end in (0, -1):
            sg = 1 if end else -1; ring = [(C[end] + sg * t[end] * r[end] * round_ * math.sqrt(max(0, 1 - (1 - q) ** 2)), r[end] * math.sqrt(1 - q * q), q) for q in k] + [(C[end] + sg * t[end] * r[end] * round_, 0., 1.)]; base = l0[end]
            for p, rr, q in ring:
                new = (p, rr, t[end], a[end], b[end], base + sg * r[end] * q, sg * 50. * q if q > .5 else 0)
                C, r, t, a, b, l0, dr = (np.r_[x, [y]] if end else np.r_[[y], x] for x, y in zip((C, r, t, a, b, l0, dr), new))
        dr = np.where(np.abs(dr) > 10, -np.sign(dr) * 3, dr); dr[[0, -1]] = 400, -400
        l0 = l0 - l0[0]
    th = np.linspace(0, 2 * pi, seg + 1); fa, fb = flat or (1, 1); e = a[:, None] * (np.cos(th)[:, None] * fb) + b[:, None] * (np.sin(th)[:, None] * fa); nn = a[:, None] * (np.cos(th)[:, None] / fb) + b[:, None] * (np.sin(th)[:, None] / fa); nn = nn / np.linalg.norm(nn, axis=2, keepdims=True) - t[:, None] * dr[:, None, None]; P = C[:, None] + e * r[:, None, None]; Q = np.stack([np.repeat(th[None] / 2 / pi, len(C), 0), np.repeat(l0[:, None] / l0[-1], len(th), 1)], -1)
    if cut:
        b_ = np.unique([int(np.abs(l0 - l0[-1] * i / cut).argmin()) for i in range(cut + 1)])
        for p, q in zip(b_[:-1], b_[1:]): u = np.repeat(((l0[p:q + 1] - l0[p]) / (l0[q] - l0[p]))[:, None], len(th), 1); o.put(part, w or 2 * pi * r.max() * .9, l0[-1] / cut, P[p:q + 1].reshape(-1, 3), nn[p:q + 1].reshape(-1, 3), np.stack([Q[p:q + 1, :, 0], u], -1).reshape(-1, 2), grid(seg + 1, q + 1 - p))
        return
    return o.put(part, w or 2 * pi * r.max() * .9, l0[-1], P.reshape(-1, 3), nn.reshape(-1, 3), Q.reshape(-1, 2), grid(seg + 1, len(C)))
def ears(p):
    """triangles of a simple polygon"""
    p = np.asarray(p, float); idx = list(range(len(p))); area = .5 * np.sum(p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]); idx = idx if area > 0 else idx[::-1]; o = []; cr = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]); guard = 0
    while len(idx) > 3 and guard < 5000:
        guard += 1; best = None
        for k in range(len(idx)):
            i, j, l = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]; a, b, c = p[i], p[j], p[l]
            if cr(a, b, c) <= 1e-14: continue
            if any(cr(a, b, p[m]) >= -1e-14 and cr(b, c, p[m]) >= -1e-14 and cr(c, a, p[m]) >= -1e-14 for m in idx if m not in (i, j, l)): continue
            q = min(np.linalg.norm(a - c), 1) / max(cr(a, b, c), 1e-12) * np.linalg.norm(a - c)
            if best is None or q < best[0]: best = (q, k, (i, j, l))
        if best is None: break
        o.append(best[2]); idx.pop(best[1])
    if len(idx) == 3: o.append(tuple(idx))
    return np.array(o)
def slab(o, part, poly, th, R=np.eye(3), at=(0, 0, 0), curve=None):
    """cut from a sheet: polygon in x, y, thickness along z. Two faces and the rim"""
    poly = np.asarray(poly, float); n = len(poly); lo, hi = poly.min(0), poly.max(0); T = ears(poly); R = np.asarray(R); at = np.asarray(at, float); Q = (poly - lo) / (hi - lo)
    for name, z in (("F", -th / 2), ("B", th / 2)): P = np.c_[poly, np.full(n, z)]; o.put(part + name, hi[0] - lo[0], hi[1] - lo[1], P @ R.T + at, np.repeat([[0, 0, np.sign(z)]], n, 0) @ R.T, Q, T)
    a = .5 * np.sum(poly[:, 0] * np.roll(poly[:, 1], -1) - np.roll(poly[:, 0], -1) * poly[:, 1]); e = np.roll(poly, -1, 0) - poly; ln = np.linalg.norm(e, axis=1); m = np.c_[e[:, 1], -e[:, 0]] / ln[:, None] * np.sign(a); s = np.r_[0, np.cumsum(ln)]; P, N, Q, T = [], [], [], []
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]; n0 = m[i] + m[i - 1] if m[i] @ m[i - 1] > .6 else m[i]; n1 = m[i] + m[(i + 1) % n] if m[i] @ m[(i + 1) % n] > .6 else m[i]; k = len(P); P += [(*p, -th / 2), (*q, -th / 2), (*q, th / 2), (*p, th / 2)]; N += [(*n0, 0), (*n1, 0), (*n1, 0), (*n0, 0)]; Q += [(s[i] / s[-1], 0), (s[i + 1] / s[-1], 0), (s[i + 1] / s[-1], 1), (s[i] / s[-1], 1)]; T += [(k, k + 1, k + 2), (k, k + 2, k + 3)]
    o.put(part + "R", s[-1], th, np.array(P) @ R.T + at, np.array(N) @ R.T, Q, T)
def loft(o, part, rings, normals, closed=True, w=None):
    """skin over rings of equal length (k, m, 3)"""
    rings, normals = np.asarray(rings, float), np.asarray(normals, float); k, m = rings.shape[:2]; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(rings, axis=0), axis=2).mean(1))]; g = np.linalg.norm(np.diff(rings, axis=1), axis=2); u = np.r_[0, np.cumsum(g.mean(0))]; o.put(part, w or g.sum(1).max(), l[-1], rings.reshape(-1, 3), normals.reshape(-1, 3), np.stack([np.repeat(u[None] / u[-1], k, 0), np.repeat(l[:, None] / l[-1], m, 1)], -1).reshape(-1, 2), grid(m, k))

# --- samovar: brass, 38 cm, tap in front, wooden grips at both sides ---------------------------------------
def samovar(o):
    d = o.d; pick = lambda *a: a[d]
    square = lambda P: P * np.stack([(lambda k: k)(1 + ((np.abs(np.cos(t)) ** 9 + np.abs(np.sin(t)) ** 9) ** (-1 / 9) - 1) * (1 - sm(P[:, 1], .0262, .0345)))] * 1 + [np.ones(len(P))] + [1 + ((np.abs(np.cos(t)) ** 9 + np.abs(np.sin(t)) ** 9) ** (-1 / 9) - 1) * (1 - sm(P[:, 1], .0262, .0345))], 1) if (t := np.arctan2(P[:, 2], P[:, 0])) is not None else P
    lathe(o, "plate", [("l", [(0, 1.5), (5.9, 1.5), (6.35, 1.65), (6.35, 2.15), (6.1, 2.35), (5.6, 2.4)]), ("s", [(5.6, 2.4), (5.3, 2.62), (5.0, 2.95)])], (32, 16, 8))
    lathe(o, "stem", [("s", [(5.0, 2.95), (4.3, 3.3), (3.3, 4.0), (2.75, 4.9), (2.6, 5.7), (2.8, 6.3)]), ("s", [(2.95, 6.3), (3.35, 6.5), (3.5, 6.8), (3.35, 7.1), (2.95, 7.3)])], (28, 14, 8))
    lathe(o, "low", [("s", [(3.0, 7.3), (4.4, 7.75), (6.3, 9.1), (7.9, 11.1), (9.05, 13.4), (9.85, 15.9)])], (36, 20, 9))
    lathe(o, "body", [("s", [(9.85, 15.9), (10.35, 18.4), (10.45, 20.6), (10.15, 22.6), (9.45, 24.3), (8.75, 25.5)]), ("l", [(8.75, 25.5), (8.95, 25.6)]), ("s", [(8.95, 25.6), (9.6, 25.85), (9.75, 26.2), (9.6, 26.55), (9.05, 26.7)])], (36, 20, 9))
    lathe(o, "lid", [("s", [(9.05, 26.7), (8.6, 26.75), (8.3, 27.0)]), ("s", [(8.3, 27.0), (7.4, 27.75), (6.0, 28.5), (4.8, 28.85), (4.1, 28.95)]), ("l", [(4.1, 28.95), (3.95, 29.3), (3.55, 29.35)])], (32, 18, 9))
    lathe(o, "pipe", [("s", [(3.55, 29.35), (3.35, 29.7), (3.3, 30.6), (3.4, 31.3)]), ("s", [(3.55, 31.3), (4.3, 31.55), (5.3, 32.1), (5.95, 32.75), (6.1, 33.25)]), ("l", [(6.1, 33.25), (5.85, 33.35)]), ("s", [(5.85, 33.35), (5.2, 32.75), (4.2, 32.4), (3.2, 32.35)])], (28, 14, 8))
    lathe(o, "cap", [("l", [(3.2, 32.35), (3.45, 32.4), (3.45, 32.8)]), ("s", [(3.45, 32.8), (3.1, 33.6), (2.2, 34.5), (1.1, 35.1), (.62, 35.35)])], (20, 10, 6)); lathe(o, "knob", [("s", [(.55, 35.35), (.62, 35.7), (1.05, 36.2), (1.32, 36.8), (1.2, 37.45), (.75, 37.88), (0, 38.0)])], (12, 7, 5))
    for i, (x, z) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1))): lathe(o, "foot%d" % i, [("s", [(0, 0), (.55, .03), (.95, .35), (1.05, .75), (.85, 1.2), (.62, 1.5)])], (10, 7, 5), at=(x * .0535, 0, z * .0535))
    # tap: rosette, barrel, spigot with a key like a leaf, spout
    F = axis((0, 0, -1), (0, 1, 0)); y = .122; lathe(o, "rose", [("s", [(2.3, -.3), (2.35, .1), (1.9, .42), (1.2, .55), (.95, .8)]), ("s", [(.8, .8), (.72, 1.6), (.74, 2.6)]), ("s", [(.9, 2.6), (1.02, 2.8), (.9, 3.0)])], (18, 11, 6), F, (0, y, -.0815))
    lathe(o, "spigot", [("l", [(0, -1.55), (.62, -1.55)]), ("s", [(.62, -1.55), (.82, -1.4), (.86, -1.1)]), ("s", [(.98, -1.1), (1.08, -.2), (1.12, .8)]), ("s", [(1.2, .8), (1.28, 1.0), (1.15, 1.2), (.6, 1.3)]), ("s", [(.42, 1.3), (.34, 1.7), (.4, 2.2)])], (14, 9, 6), at=(0, y, -.1205))
    tube(o, "spout", [(0, y, -.129), (0, y - .0005, -.1385), (0, y - .005, -.1455), (0, y - .0135, -.149), (0, y - .0225, -.150)], [.0078, .0076, .0072, .0068, .0076], (12, 8, 5), up=(1, 0, 0), round_=.02)
    K = V(0, y + .031, -.1205); ring = [K + V(.0125 * math.sin(a) * (1 - .25 * math.cos(a)), .0105 - .0105 * math.cos(a), 0) for a in np.linspace(0, 2 * pi, 10)[:-1]]; tube(o, "key", ring, .0022, (6, 5, 3), closed=True, flat=(1.5, 1), up=(0, 0, 1))
    if d < 2: tube(o, "keymid", [K + V(0, -.002, 0), K + V(0, .010, 0), K + V(0, .0225, 0)], [.0024, .0017, .0024], (6, 4, 3), up=(1, 0, 0))
    for i, s in enumerate((-1, 1)):
        lathe(o, "tip%d" % i, [("s", [(0, 0), (.36, .1), (.42, .4), (.3, .72), (0, .82)])], (7, 5, 4), axis((s, .55, 0)), K + V(s * .0118, .0125, 0))
        for j, z in enumerate((-.030, .030)):
            tube(o, "arm%d%d" % (i, j), [(s * .0985, .1955, z), (s * .110, .1905, z), (s * .1235, .1925, z), (s * .1335, .2015, z), (s * .1385, .2135, z * 1.08)], [.0058, .0042, .0040, .0044, .0062], (8, 6, 4), up=(0, 0, 1), flat=(1, 1.35)); lathe(o, "patch%d%d" % (i, j), [("s", [(1.5, -.35), (1.5, 0), (1.15, .28), (.5, .4), (0, .42)])], (12, 8, 5), axis((s, -.12, 0)), (s * .0985, .1955, z))
        lathe(o, "grip%d" % i, [("s", [(0, -3.75), (.55, -3.7), (.72, -3.4)]), ("s", [(.72, -3.4), (.98, -2.5), (1.12, -.9), (1.12, .9), (.98, 2.5), (.72, 3.4)]), ("s", [(.72, 3.4), (.55, 3.7), (0, 3.75)])], (11, 8, 5), axis((0, 0, 1), (0, 1, 0)), (s * .1390, .2165, 0))
        lathe(o, "stud%d" % i, [("s", [(.35, 0), (.3, .5), (.62, .95), (.68, 1.35), (.4, 1.72), (0, 1.8)])], (9, 7, 5), at=(s * .0635, .2815, 0))
    o.done(); o.warp(square, o.of("plate")); up = o.of("lid", "pipe", "cap", "knob", "stud"); tilt = lambda P, a, c: (P - c) @ np.array([[math.cos(a), math.sin(a), 0], [-math.sin(a), math.cos(a), 0], [0, 0, 1]]).T + c
    o.warp(lambda P: P + (tilt(P, math.radians(-4.2), V(0, .315, 0)) - P) * sm(P[:, 1], .296, .318)[:, None], o.of("pipe", "cap", "knob"))
    def dents(P):
        for c, w, dp, dr in DENTS: q = P - V(*c); r = np.linalg.norm(q, axis=1) / w; P = P + V(*dr) * (dp * (np.clip(1 - r * r, 0, 1) ** 2))[:, None]
        return P
    o.warp(dents, o.of("low", "body", "lid", "pipe", "plate"))
DENTS = (((.078, .176, -.066), .052, .0105, (-.74, .05, .66)), ((-.055, .205, .088), .066, .0125, (.5, -.05, -.86)), ((-.088, .150, -.030), .032, .0045, (.92, .15, .3)), ((.045, .327, .035), .034, .009, (-.65, -.45, -.5)), ((.02, .262, .094), .040, .0055, (-.1, -.3, -.95)), ((.062, .02, -.062), .03, .005, (-.4, .8, .4)))
# --- candlestick: silver, 24 cm with what is left of the candle -------------------------------------------
def candlestick(o):
    lathe(o, "under", [("s", [(0, .55), (3.2, .5), (5.2, .25), (5.75, .02)]), ("l", [(5.75, .02), (5.95, .06)])], (40, 20, 10))
    lathe(o, "base", [("s", [(5.95, .06), (6.0, .3), (5.8, .55)]), ("s", [(5.62, .55), (5.55, .85), (5.15, 1.15), (4.7, 1.25)]), ("s", [(4.62, 1.25), (4.2, 1.45), (3.2, 1.75), (2.45, 2.25), (1.95, 3.0), (1.65, 3.8), (1.52, 4.3)])], (40, 20, 10))
    lathe(o, "stem", [("s", [(1.62, 4.3), (2.02, 4.45), (2.16, 4.75), (2.0, 5.05), (1.5, 5.2)]), ("s", [(1.2, 5.25), (1.02, 5.7), (1.08, 6.4), (1.5, 7.6), (1.95, 8.9), (2.12, 9.9), (1.95, 10.8), (1.4, 11.5), (1.05, 11.8)]), ("s", [(1.2, 11.85), (1.5, 12.05), (1.56, 12.35), (1.4, 12.65), (1.0, 12.75)])], (26, 14, 8))
    lathe(o, "neck", [("s", [(.92, 12.8), (.84, 13.5), (.98, 14.9), (1.25, 16.2), (1.42, 17.0)]), ("s", [(1.5, 17.0), (1.8, 17.2), (1.85, 17.5), (1.6, 17.8), (1.2, 17.95)]), ("s", [(1.15, 18.0), (1.45, 18.7), (1.7, 19.5), (1.72, 20.1), (1.6, 20.45)])], (24, 13, 7))
    lathe(o, "pan", [("s", [(1.6, 20.45), (2.3, 20.52), (2.95, 20.75), (3.2, 21.05)]), ("l", [(3.2, 21.05), (3.1, 21.14)]), ("s", [(3.1, 21.14), (2.6, 20.95), (1.9, 20.85), (1.25, 20.85)])], (28, 15, 8))
    lathe(o, "wax", [("s", [(1.75, 20.86), (1.42, 21.0), (1.24, 21.35), (1.17, 22.0), (1.15, 22.65), (1.1, 22.95)]), ("s", [(1.1, 22.95), (.95, 23.1), (.6, 22.95), (0, 22.8)])], (22, 11, 6))
    tube(o, "wick", [(0, .227, 0), (.0004, .2325, .0003), (.0018, .2375, .0008), (.0042, .2402, .0012)], [.0011, .0011, .0012, .0009], (6, 4, 3), up=(1, 0, 0)); o.done()
    lobe = lambda P: P * np.stack([(k := 1 + .035 * np.cos(8 * np.arctan2(P[:, 2], P[:, 0])) * sm(np.hypot(P[:, 0], P[:, 2]), .030, .055)), 1 + 0 * k, k], 1); o.warp(lobe, o.of("under", "base"))
    def drips(P):                                              # wax that ran down on two sides and stands higher where the wind did not reach
        t = np.arctan2(P[:, 2], P[:, 0]); r = np.hypot(P[:, 0], P[:, 2]); h = P[:, 1]; k = np.zeros(len(P))
        for a, w, dp, y0 in DRIPS: k += dp * np.exp(-((np.angle(np.exp(1j * (t - a)))) / w) ** 2) * sm(h, .2305, .226) * (.55 + .45 * sm(h, y0 + .006, y0)) * sm(r, .004, .010)
        top = (.0042 * np.cos(t - 2.1) - .002) * sm(h, .223, .2305) * sm(r, .001, .009); q = P.copy(); q[:, 0] += k * np.cos(t); q[:, 2] += k * np.sin(t); q[:, 1] += top; return q
    o.warp(drips, o.of("wax"))
    lean = lambda P: P + np.stack([.052 * np.maximum(P[:, 1] - .055, 0) + .25 * np.maximum(P[:, 1] - .125, 0) ** 2, -.010 * np.maximum(P[:, 1] - .125, 0), .012 * np.maximum(P[:, 1] - .125, 0)], 1); o.warp(lean)
    o.warp(lambda P: P + V(-.35, .8, .5) * (.0065 * np.clip(1 - (np.linalg.norm(P - V(.040, .008, -.040), axis=1) / .034) ** 2, 0, 1) ** 2)[:, None], o.of("under", "base"))
DRIPS = ((.4, .30, .0030, .2125), (2.6, .24, .0024, .216), (-1.7, .34, .0034, .2105), (-2.7, .18, .0016, .219))
# --- violin: 58 cm, lies on its back, one string gone ------------------------------------------------------
LOW = [(0, 0), (30, 1.5), (55, 7.5), (77, 20), (93, 40), (101.5, 61), (103.5, 80), (101, 97), (96, 112), (92.3, 123), (92.2, 129.5), (94, 134.5)]; MID = [(94, 134.5), (84.5, 138.5), (72.5, 147), (62.5, 161), (57, 178), (55.2, 195), (57, 210), (61.8, 220.5), (69, 227.5), (78.5, 232.5)]; TOP = [(78.5, 232.5), (76.2, 240), (76.8, 253), (80.6, 268), (83.6, 284), (82.5, 300), (76, 317), (64, 332), (47, 344), (28, 351.5), (11, 354.6), (0, 355)]
def outline(step):
    """half of the body, bottom to top, as points about step apart; the two corners stay"""
    o = []
    for q in (LOW, MID, TOP): c = cat(np.array(q, float) * .001, 30); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]; n = max(3, int(round(l[-1] / step)) + 1); s = np.linspace(0, l[-1], n); o.append(np.c_[np.interp(s, l, c[:, 0]), np.interp(s, l, c[:, 1])])
    return np.concatenate([o[0], o[1][1:], o[2][1:]])
def around(step): h = outline(step); return np.r_[h, h[-2:0:-1] * [-1, 1]]            # counter clockwise in x, z seen with x right and z up
def inset(p, a):
    """moves a closed line inwards; at the corners as far as the edges ask"""
    e = np.roll(p, -1, 0) - p; e /= np.linalg.norm(e, axis=1, keepdims=True); n = np.c_[-e[:, 1], e[:, 0]]; m = n + np.roll(n, 1, 0); m /= np.maximum((m * m).sum(1, keepdims=True), 1e-9) / 2; l = np.linalg.norm(m, axis=1, keepdims=True); return p + a * m * np.minimum(1, 1.6 / l)
def violin(o):
    d = o.d; step = (.0085, .017, .036)[d]; C = around(step); n = len(C); half = n // 2; H = .015; dense = around(.002); tree = cKDTree(dense)
    def arch(p, side):
        t = np.clip(tree.query(p)[0] / .052, 0, 1); h = H * (t * t * (3 - 2 * t)); return h * (.93 + .07 * np.cos((p[:, 1] - .17) / .19))
    def plate(name, y, up):
        ring = inset(C, .0008); P = [ring]; k = [.0045, .012, .022] if d == 0 else [.012] if d == 1 else []; P += [q for a in k for q in [inset(C, a)[::1 if a < .02 else 2]]]; g = (.0145, .027, .05)[d]; X, Z = np.meshgrid(np.arange(-.11, .11, g), np.arange(0, .36, g * .87)); X = X + (np.arange(X.shape[0]) % 2)[:, None] * g / 2; q = np.c_[X.ravel(), Z.ravel()]; inside = poly_in(dense, q) & (tree.query(q)[0] > (.030, .024, .02)[d]); P = np.concatenate(P + [q[inside]]); T = Delaunay(P).simplices; m = P[T].mean(1); T = T[poly_in(ring, m)]; e = 1e-4; h = arch(P, 0); gx = (arch(P + [e, 0], 0) - arch(P - [e, 0], 0)) / 2 / e; gz = (arch(P + [0, e], 0) - arch(P - [0, e], 0)) / 2 / e
        o.put(name, .208, .356, np.c_[P[:, 0], y + up * h, P[:, 1]], np.c_[-gx, np.full(len(P), up), -gz] * [1, 1, 1] if up > 0 else np.c_[-gx, np.full(len(P), -1.), -gz], np.c_[(P[:, 0] + .104) / .208, (P[:, 1] + .0005) / .356], T); return ring
    def rim(name, rows):
        """band round the body: rows of (inset, y, normal out, normal up), two halves"""
        for s in (0, 1):
            i = np.arange(half + 1) if s == 0 else np.r_[np.arange(half, n), 0]; c0 = np.linalg.norm(np.diff(C[i], axis=0), axis=1); u = np.r_[0, np.cumsum(c0)]; R, N = [], []; e = np.roll(C, -1, 0) - C; e /= np.linalg.norm(e, axis=1, keepdims=True); m = np.c_[e[:, 1], -e[:, 0]]; m = m + np.roll(m, 1, 0); m /= np.linalg.norm(m, axis=1, keepdims=True)
            for a, y, no, nu in rows: q = inset(C, a); R.append(np.c_[q[:, 0], np.full(n, y), q[:, 1]][i]); N.append(np.c_[m[:, 0] * no, np.full(n, nu), m[:, 1] * no][i])
            loft(o, name + "LR"[s], R, N)
    plate("top", 0., 1); plate("back", -.0374, -1); q = .7
    rim("edgeT", [(.0008, 0, .2, 1), (0, -.0011, 1, .35), (0, -.0027, 1, -.35), (.0008, -.0037, .2, -1), (.0034, -.0037, 0, -1)] if d == 0 else [(.0008, 0, .5, .8), (0, -.0019, 1, 0), (.0034, -.0037, .2, -1)]); rim("ribs", [(.0032, -.0035, 1, 0), (.0032, -.0340, 1, 0)]); rim("edgeB", [(.0034, -.0337, 0, 1), (.0008, -.0337, .2, 1), (0, -.0347, 1, .35), (0, -.0363, 1, -.35), (.0008, -.0374, .2, -1)] if d == 0 else [(.0034, -.0337, .2, 1), (0, -.0355, 1, 0), (.0008, -.0374, .5, -.8)])
    # neck with the finger board, both along one line that rises towards the bridge
    fy = lambda z: .0032 + (.485 - z) * .0735; fw = lambda z: .0118 + (.485 - z) * .0345; m = (9, 6, 4)[d]; a = np.linspace(-1, 1, m); R, N = [], []
    for z in (.215, .485): w = fw(z); x = a * w; y = fy(z) - (.042 - np.sqrt(.042 ** 2 - x ** 2)); R.append(np.c_[x, y, np.full(m, z)]); N.append(np.c_[x / .042, np.sqrt(1 - (x / .042) ** 2), np.zeros(m)])
    loft(o, "board", R, N); Z = (.215, .485)
    for s in (-1, 1): e = [[(s * fw(z), fy(z) - (.042 - math.sqrt(.042 ** 2 - fw(z) ** 2)) - y, z) for y in (0, .0052)] for z in Z]; loft(o, "boardS" + "RL"[s < 0], e, np.full((2, 2, 3), 0.) + V(s, 0, 0))
    x = a * fw(.215); y = fy(.215) - (.042 - np.sqrt(.042 ** 2 - x ** 2)); yb = y.min() - .0052; loft(o, "boardE", [np.c_[x, y, np.full(m, .215)], np.c_[x, np.full(m, yb), np.full(m, .215)]], np.full((2, m, 3), 0.) + V(0, 0, -1)); d == 2 or loft(o, "boardU", [[(-fw(z), fy(z) - .0075, z), (fw(z), fy(z) - .0075, z)] for z in (.215, .352)], np.full((2, 2, 3), 0.) + V(0, -1, 0))
    k = (11, 7, 5)[d]; t = np.linspace(0, pi, k); R, N = [], []
    for z, dp, w in ((.3545, .0405, .0168), (.3575, .0335, .0167), (.363, .0235, .0166), (.371, .0178, .0164), (.385, .0156, .0160), (.43, .0142, .0143), (.470, .0132, .0126), (.485, .0130, .0119)) if d == 0 else ((.3545, .0405, .0168), (.363, .0235, .0166), (.385, .0156, .0160), (.485, .0130, .0119)):
        y0 = fy(z) - .0070; R.append(np.c_[-np.cos(t) * w, y0 - np.sin(t) ** .85 * dp, np.full(k, z)]); N.append(np.c_[-np.cos(t) / w, -np.sin(t) / dp, np.zeros(k)])
    N = np.array(N); N /= np.linalg.norm(N, axis=2, keepdims=True); N[:3, :, 2] -= .8; loft(o, "neck", R, N)
    if d < 2: lathe(o, "nut", [("l", [(0, -1.18), (.21, -1.18), (.21, 1.18), (0, 1.18)])], (6, 5, 4), axis((1, 0, 0), (0, 1, 0)), (0, fy(.485) - .0016, .4862))
    # peg box: two cheeks, floor, back; then the scroll
    c = V(.5525, -.0135); L = lambda z: (z - .485) / (.538 - .485); top_ = lambda z: fy(.485) - .0025 - .0125 * L(z); bot = lambda z: -.0170 - .0165 * L(z); wo = lambda z: .0120 - .0035 * L(z); zz = np.linspace(.484, .540, (6, 4, 2)[d]); tk = .0036
    for s in (-1, 1): A = [[(s * wo(z), bot(z) + .003, z), (s * wo(z), top_(z), z)] for z in zz]; loft(o, "cheek" + "RL"[s < 0], A, np.full((len(zz), 2, 3), 0.) + V(s, 0, 0)); d == 2 or loft(o, "lip" + "RL"[s < 0], [[(s * wo(z), top_(z), z), (s * (wo(z) - tk), top_(z), z)] for z in zz], np.full((len(zz), 2, 3), 0.) + V(0, 1, 0)); d == 2 or loft(o, "in" + "RL"[s < 0], [[(s * (wo(z) - tk), top_(z), z), (s * (wo(z) - tk), top_(z) - .0095, z)] for z in zz], np.full((len(zz), 2, 3), 0.) + V(-s, 0, 0))
    loft(o, "floor", [[(-(wo(z) - tk), top_(z) - .0095, z), (wo(z) - tk, top_(z) - .0095, z)] for z in zz], np.full((len(zz), 2, 3), 0.) + V(0, 1, .2)); b = np.linspace(0, pi, (6, 4, 3)[d]); loft(o, "spine", [np.c_[-np.cos(b) * wo(z), bot(z) + .003 - np.sin(b) * .003, np.full(len(b), z)] for z in zz], [np.c_[-np.cos(b), -np.sin(b) * 1.5, np.full(len(b), -.3)] for z in zz])
    turns = 2.15; ns = (46, 26, 12)[d]; f = np.linspace(-.62 * pi, (-.62 + 2 * turns) * pi, ns); r = lambda q: .0235 * np.exp(-.118 * (q + .62 * pi)); wd = lambda q: np.interp((q + .62 * pi) / (2 * pi), [0, .25, .6, 1.1, 1.6, 2.2], [.0085, .0068, .0076, .0122, .0172, .0208]); dirs = lambda q: np.c_[np.zeros(len(q)), np.sin(q), np.cos(q)]; at = V(0, c[1], c[0]); D = dirs(f); ro, ri, wx = r(f), np.minimum(r(f + 2 * pi), r(f) * .62), wd(f); ri[-1] = ri[-2] = 0
    out = [np.stack([at + D[i] * ro[i] + V(x_ * wx[i], 0, 0) for x_ in (-1, -.55, .55, 1)]) for i in range(ns)]; loft(o, "volute", out, np.repeat(D[:, None], 4, 1) + np.array([[-.5, 0, 0], [0, 0, 0], [0, 0, 0], [.5, 0, 0]]), w=.034)
    for s in (-1, 1): e = [np.stack([at + D[i] * ro[i] + V(s * wx[i], 0, 0), at + D[i] * (ro[i] * .5 + ri[i] * .5) + V(s * (wx[i] - .0011), 0, 0), at + D[i] * ri[i] + V(s * wx[i], 0, 0)]) for i in range(ns)]; loft(o, "ear" + "RL"[s < 0], e, np.full((ns, 3, 3), 0.) + V(s, 0, 0) + np.stack([D * .35, D * 0, -D * .35], 1), w=.017)
    # pegs, bridge, tail piece, strings
    for i, (z, s) in enumerate(((.4965, 1), (.5085, -1), (.5205, 1), (.5320, -1))):
        y = top_(z) - .0045; tw = (.35, 1.3, -.5, .9)[i]; A = axis((s, 0, 0), (0, 1, 0)); lathe(o, "peg%d" % i, [("l", [(0, -1.5), (.29, -1.5)]), ("s", [(.29, -1.5), (.33, 0), (.38, 1.35)]), ("s", [(.52, 1.35), (.56, 1.5), (.45, 1.65), (.34, 1.85)])], (8, 5, 4), A, (0, y, z)); u = V(0, math.cos(tw), math.sin(tw)); q = V(s * .0185, y, z); tube(o, "head%d" % i, [q, q + V(s * .0045, 0, 0), q + V(s * .0105, 0, 0), q + V(s * .0155, 0, 0), q + V(s * .0185, 0, 0)], [.0032, .0066, .0098, .0085, .0042], (10, 6, 4), flat=(.42, 1.), up=u, round_=.35)
    B = [(-20.5, 0), (-10.5, .2), (-8.5, 3.0), (-4, 4.6), (4, 4.6), (8.5, 3.0), (10.5, .2), (20.5, 0), (19.5, 3.2), (15.4, 6.0), (13.6, 9.5), (16.8, 12.5), (18.9, 16), (19.2, 19.2), (12, 21.4), (0, 22.4), (-12, 21.4), (-19.2, 19.2), (-18.9, 16), (-16.8, 12.5), (-13.6, 9.5), (-15.4, 6.0), (-19.5, 3.2)] if d == 0 else [(-20, 0), (20, 0), (14, 9), (19, 19), (0, 22.4), (-19, 19), (-14, 9)]; by = float(arch(np.array([[0, .160]]), 0)[0]); slab(o, "bridge", np.array(B) * .001, .0030, at=(0, by - .0006, .160))
    ty = by + .0085; tw = lambda z: np.interp(z, [.016, .030, .075, .118, .124], [.0085, .0110, .0145, .0208, .0195]); tz = (.016, .030, .075, .118, .124) if d < 2 else (.016, .075, .124); a = np.linspace(-1, 1, (7, 5, 3)[d]); yb = lambda z: np.interp(z, [.016, .124], [.0125, ty + .004]); loft(o, "tail", [np.c_[a * tw(z), yb(z) + .0062 * (1 - a * a) ** .8 * (tw(z) / .02), np.full(len(a), z)] for z in tz], [np.c_[a * .75, np.ones(len(a)), np.zeros(len(a))] for z in tz]); d == 2 or loft(o, "tailU", [np.c_[a[::-1] * tw(z), np.full(len(a), yb(z) - .0022), np.full(len(a), z)] for z in tz], np.full((len(tz), len(a), 3), 0.) + V(0, -1, 0))
    loft(o, "tailE", [np.c_[a * tw(.124), yb(.124) + .0062 * (1 - a * a) ** .8 * (tw(.124) / .02), np.full(len(a), .124)], np.c_[a * tw(.124), np.full(len(a), yb(.124) - .0022), np.full(len(a), .124)]], np.full((2, len(a), 3), 0.) + V(0, 0, 1)); lathe(o, "button", [("s", [(.35, -.2), (.42, .35), (.62, .55), (.66, .85), (.4, 1.1), (0, 1.15)])], (9, 6, 4), axis((0, 0, -1), (0, 1, 0)), (0, -.0185, .003))
    if d < 2:
        for s in (-1, 1): tube(o, "gut%d" % (s > 0), [(s * .006, .0125, .017), (s * .0062, .0085, .006), (s * .0058, .001, -.0010), (s * .0045, -.013, -.0025), (s * .0015, -.0195, -.0035)], .0010, (5, 4, 3), up=(1, 0, 0))
        for i in range(3):                                       # G, D, A; the thin one is gone
            xb = (-.0165, -.0055, .0055)[i]; xn = (-.0081, -.0027, .0027)[i]; xt = (-.0135, -.0045, .0045)[i]; rr = (.00062, .00055, .00048)[i]; top = by + (.0205, .0222, .0222)[i]; zp = (.5085, .5320, .5205)[i]; tube(o, "string%d" % i, [(xt, yb(.121) + .0055, .1205), (xb, top, .160)], rr, (4, 3, 3), round_=.2); tube(o, "stringL%d" % i, [(xb, top, .160), (xn, fy(.485) + .0009, .4855)], rr, (4, 3, 3), round_=.2); tube(o, "stringP%d" % i, [(xn, fy(.485) + .0009, .4855), (xn * .8, top_(zp) - .0035, zp)], rr, (4, 3, 3), round_=.2)
        w = np.linspace(0, 1, 15); tube(o, "curl", np.c_[.0058 + .010 * w + .0085 * np.sin(w * 15) * (.4 + w), top_(.4965) - .003 + .013 * np.sin(w * 2.6) + .0045 * np.cos(w * 15), .4965 - .046 * w], .00042, (4, 3, 3), n=8 if d == 0 else 3)
    o.done(); body = o.P[:, 2] < .40; low = lambda t: (o.P @ np.array([[1, 0, 0], [0, math.cos(t), math.sin(t)], [0, -math.sin(t), math.cos(t)]]).T)[:, 1]
    global REST
    if d == 0:                                                   # it rests on the arch of its back and on the scroll
        a, b = -.4, .4
        for _ in range(40): t = (a + b) / 2; h = low(t); a, b = (t, b) if h[body].min() > h[~body].min() else (a, t)
        REST = (t, low(t).min()); print("   violin lies at %.2f degrees" % math.degrees(t))
    t, h = REST; o.P = o.P @ np.array([[1, 0, 0], [0, math.cos(t), math.sin(t)], [0, -math.sin(t), math.cos(t)]]).T - V(0, h + .0015, .285); o.N = o.N @ np.array([[1, 0, 0], [0, math.cos(t), math.sin(t)], [0, -math.sin(t), math.cos(t)]]).T
# --- army boots: a pair, toes to -Z, the shafts lean against each other so that one fist can take them ---------
# side view, cm: front line and back line of the upper, half width, how boxy the lower half is; number = way from the top of the shaft to the toe
FRONT = [(-3.2, 28.2), (-2.3, 25), (-1.5, 22), (-1.0, 19), (-1.1, 16.4), (-1.9, 14.4), (-3.2, 12.8), (-4.8, 11.4), (-6.4, 10.2), (-7.9, 9.15), (-9.4, 8.2), (-10.9, 7.45), (-12.3, 6.8), (-13.6, 6.0), (-14.7, 4.95), (-15.35, 3.95)]
BACK = [(10.2, 29.2), (10.7, 26), (11.0, 22), (11.2, 18), (11.2, 14.6), (11.8, 11.0), (12.7, 7.6), (13.4, 5.0), (13.1, 3.3), (9.0, 3.0), (3.0, 2.6), (-3.0, 2.0), (-8.0, 1.75), (-11.4, 2.0), (-13.6, 2.35), (-15.0, 2.9)]
HALF = [2.55, 3.05, 3.6, 3.85, 3.75, 3.65, 3.65, 3.70, 3.72, 3.85, 4.35, 4.85, 5.0, 4.65, 3.75, 2.3]; BOXY = [2.2, 2.2, 2.2, 2.2, 2.2, 2.3, 2.8, 4.0, 5.5, 6.0, 6.0, 5.5, 5.0, 4.0, 3.2, 2.6]; SHIFT = [0, 0, 0, 0, 0, 0, 0, 0, .05, .2, .4, .5, .45, .30, .10, -.05]
SOLE = [(0, 14.25), (2.2, 13.75), (3.6, 12.1), (3.95, 9.3), (3.75, 6.0), (3.7, 2.5), (4.4, -2), (5.3, -6), (5.6, -9.2), (5.0, -12), (3.3, -14.7), (.7, -16.0), (-1.6, -15.9), (-3.3, -14.3), (-4.2, -11.5), (-4.55, -8), (-4.1, -4), (-3.35, 0), (-3.1, 4), (-3.35, 8), (-3.55, 11.3), (-2.3, 13.55)]
PHI = ((0, 30, 60, 88, 114, 136, 153, 161, 164, 180), (0, 50, 95, 135, 160, 180), (0, 75, 140, 180)); WAY = ((0, 1, 2, 3, 3.75, 4.3, 4.65, 5.05, 5.45, 5.85, 6.4, 7.2, 8.2, 9.3, 10.3, 11.1, 12, 13, 14.1, 15), (0, 2, 4, 5, 6.5, 8, 10, 12, 13.6, 15), (0, 4, 7, 11, 14.2))
HOLES = [.75, 1.75, 2.75, 3.7, 4.75, 5.85, 6.95, 8.05]          # rows of eyelets
def last(s, phi, raw=False):
    """a point on the upper of the right boot; s from the top 0 to the toe 15, phi 0 at the back seam, 180 in front, up to 360 on the inner side; cm"""
    s = np.asarray(s, float); ph = np.radians(np.asarray(phi, float)); s, ph = np.broadcast_arrays(s, ph); k = np.arange(16.); it = lambda T: np.stack([np.interp(s, FINE_, T[:, i]) for i in range(T.shape[1])], -1); a, b, w, bx, sh = (it(q) for q in TABLES); w, bx, sh = w[..., 0], bx[..., 0], sh[..., 0]; c = np.cos(ph); q = (1 + c) / 2; sn = np.sin(ph); pw = np.where(c > 0, bx, 2.35); x = w * np.sign(sn) * np.abs(sn) ** (2 / pw) * (1 + .10 * c * sm(s, 6, 9)); zy = a * (1 - q)[..., None] + b * q[..., None]; P = np.stack([x + sh, zy[..., 1], zy[..., 0]], -1)
    f = np.degrees(np.abs(np.angle(np.exp(1j * (ph - pi))))); front = 1 - sm(f, 45, 120); gap = (1 - sm(f, 15.5, 19.5)) * (1 - sm(s, 8.1, 9.0)); fold = .42 * np.exp(-((s - 4.48) / .22) ** 2) + .52 * np.exp(-((s - 5.25) / .24) ** 2) + .40 * np.exp(-((s - 6.12) / .30) ** 2); side = .22 * np.exp(-((s - 3.75 - .5 * np.cos(ph)) / .35) ** 2) + .25 * np.exp(-((s - 1.6 + .6 * np.cos(ph * 2)) / .5) ** 2); vamp = .24 * np.exp(-((s - 11.1) / .30) ** 2) + .16 * np.exp(-((s - 10.2) / .25) ** 2)
    mid = np.stack([sh, (a[..., 1] + b[..., 1]) / 2, (a[..., 0] + b[..., 0]) / 2], -1); d = mid - P; d /= np.maximum(np.linalg.norm(d, axis=-1, keepdims=True), 1e-6); return P + d * (fold * front + side * (1 - front) + vamp * (1 - sm(f, 50, 90)) + .42 * gap)[..., None]
FINE_ = np.linspace(0, 15, 241); TABLES = [cat(np.array(q, float).reshape(16, -1), 16) for q in (FRONT, BACK, HALF, BOXY, SHIFT)]
def last_n(s, phi): e = 1e-3; a = (last(s + e, phi) - last(s - e, phi)); b = (last(s, np.asarray(phi) + .3) - last(s, np.asarray(phi) - .3)); n = np.cross(a, b); return n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)
def welt(z): return np.interp(z, [-16, -13, -8, -3, 3, 9, 15], [2.75, 2.3, 1.95, 2.15, 2.75, 3.15, 3.3])
def floor_(z): return np.where(z < -8.5, ((-8.5 - z) / 7.5) ** 2 * 1.25, np.interp(z, [-5, 0, 3, 5.4, 15], [0, .55, 1.35, 1.5, 1.5]))
def boots(o):
    d = o.d; ph = np.array(PHI[d], float); ph = np.r_[ph, 360 - ph[-2::-1]]; S_ = np.array(WAY[d], float)
    for g in (1, -1):
        o.first = o.first and g > 0; k0 = len(o.V); m = len(ph); cm = lambda P: np.asarray(P) * .01
        P = last(S_[:, None], ph[None]); N = last_n(S_[:, None], ph[None]); N *= np.sign(((P - P.mean(1, keepdims=True)) * N).sum(-1).mean(1))[:, None, None]; tip = P[-1].mean(0) + [0, .1, -.55]; P = np.concatenate([P, np.repeat(tip[None, None], m, 1)]); N = np.concatenate([N, np.repeat(np.array([[[0, .2, -1.]]]), m, 1)]); u, v = np.array(PHI[d], float), None; full = np.array(PHI[0], float); dense = last(np.linspace(0, 15, 61)[:, None], np.linspace(0, 360, 73)[None]); lu = np.linalg.norm(np.diff(dense, axis=1), axis=2)[:40].mean(0); lu = np.r_[0, np.cumsum(lu)]; lv = np.linalg.norm(np.diff(dense, axis=0), axis=2).mean(1); lv = np.r_[0, np.cumsum(lv)]; U = np.interp(ph, np.linspace(0, 360, 73), lu / lu[-1]); L = np.r_[np.interp(S_, np.linspace(0, 15, 61), lv / lv[-1] * .985), 1.]; o.put("upper", lu[-1] * .01, lv[-1] * .01 / .985, cm(P).reshape(-1, 3), N.reshape(-1, 3), np.stack([np.repeat(U[None], len(L), 0), np.repeat(1 - L[:, None], m, 1)], -1).reshape(-1, 2), grid(m, len(L))); o.chart = dict(phi=np.linspace(0, 360, 73).tolist(), u=(lu / lu[-1]).tolist(), s=np.linspace(0, 15, 61).tolist(), v=(1 - lv / lv[-1] * .985).tolist())
        # lip folded down outside, lining, tongue
        T0 = last(0., ph); n0 = last_n(np.full(m, .15), ph); n0 *= np.sign(((T0 - T0.mean(0)) * n0).sum()); up = np.array([0, 1., 0]); i = np.nonzero(np.abs(ph - 180) > 17)[0]; i = np.r_[i[ph[i] > 180], i[(ph[i] < 180)][0 if ph[i][ph[i] > 180][-1] < 360 else 1:]]; q, n = T0[i], n0[i]; wav = np.interp(ph[i], [0, 60, 120, 164, 196, 250, 310, 360], [3.0, 2.5, 2.9, 2.2, 1.9, 2.7, 3.2, 3.0])[:, None]; R = [q, q + n * .42 + up * .30, q + n * .95 - up * .35, q + n * 1.05 - up * wav * .6, q + n * .85 - up * wav]; NN = [up + 0 * n, up * .9 + n * .4, n + up * .3, n, n - up * .4]
        if d: R, NN = [R[0], R[2], R[4]], [NN[0], NN[2], NN[4]]
        if d == 2: R, NN = [R[0], R[2]], [NN[0], NN[2]]
        loft(o, "lip", cm(R), NN)
        if d < 2: down = (.0, 4.5, 9.0) if d == 0 else (.0, 7.0); A = [last(a_, ph) for a_ in ((0., 2.6) if d == 0 else (0., 2.3))]; c = [a_.mean(0) for a_ in A]; loft(o, "lining", cm([a_ + (b_ - a_) * (.02 if j == 0 else .10) for j, (a_, b_) in enumerate(zip(A, c))]), [c_ - a_ for a_, c_ in zip(A, c)]); e = A[-1] + (c[-1] - A[-1]) * .10; o.put("well", .06, .06, cm(np.r_[e[:-1], [c[-1] - [0, .6, 0]]]), np.tile([0, 1., 0], (m, 1)), np.r_[np.c_[.5 + .5 * np.cos(np.radians(ph[:-1])), .5 + .5 * np.sin(np.radians(ph[:-1]))], [[.5, .5]]], [(j, (j + 1) % (m - 1), m - 1) for j in range(m - 1)])
        if d < 2:
            tx = np.array([-1.75, -.9, 0, .9, 1.75]) if d == 0 else np.array([-1.75, 0, 1.75]); ty = [(2.2, -.55), (0., -.05), (-1.6, .62), (-2.75, 1.15)] if d == 0 else [(2.2, -.5), (-2.75, 1.1)]; B0 = last(0., 180.); F = np.array([[(B0[0] + x_ * (1 - .24 * (j == len(ty) - 1)), B0[1] - a_ - .85 * (x_ / 1.75) ** 2 * (j == len(ty) - 1) - .10 * (x_ / 1.75) ** 2 * (a_ < 0), B0[2] + .62 - b_ + .30 * (x_ / 1.75) ** 2) for x_ in tx] for j, (a_, b_) in enumerate(ty)]); loft(o, "tongue", cm(F), np.tile([0, .25, -1.], (*F.shape[:2], 1))); loft(o, "tongueB", cm(F[:3 if d == 0 else 2] + [0, 0, .22]), np.tile([0, -.25, 1.], (3 if d == 0 else 2, len(tx), 1)))
        # sole with the welt, heel
        C = cat(np.array(SOLE, float), 12, True); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.r_[C, C[:1]], axis=0), axis=1))]; ns = (22, 13, 8)[d]; pick = np.linspace(0, l[-1], ns + 1)[:-1]; O_ = np.stack([np.interp(pick, l, np.r_[C[:, i_], C[:1, i_]]) for i_ in (0, 1)], 1); O_ = O_[::-1]; inn = lambda a_: inset(O_ if np.sum(O_[:, 0] * np.roll(O_[:, 1], -1) - np.roll(O_[:, 0], -1) * O_[:, 1]) > 0 else O_[::-1], a_); base = inn(0.); ring = lambda a_, f: np.c_[inn(a_)[:, 0], f(inn(a_)[:, 1]), inn(a_)[:, 1]]; e = np.roll(base, -1, 0) - np.roll(base, 1, 0); nm = np.c_[e[:, 1], 0 * e[:, 0], -e[:, 0]]; nm /= np.linalg.norm(nm, axis=1, keepdims=True); rows = [(1.55, lambda z: welt(z) + .22, 0, 1), (.10, lambda z: welt(z) + .02, .25, 1), (0, lambda z: welt(z) - .22, 1, 0), (.12, lambda z: welt(z) - .52, 1, -.4), (.32, floor_, 1, -.25)] if d == 0 else [(1.4, lambda z: welt(z) + .2, .1, 1), (0, lambda z: welt(z) - .15, 1, .2), (.30, floor_, 1, -.25)] if d == 1 else [(.3, lambda z: welt(z) + .1, 1, .6), (.30, floor_, 1, -.25)]
        cl = lambda a_: np.r_[a_, a_[:1]]; loft(o, "side", cm([cl(ring(a_, f_)) for a_, f_, _, _ in rows]), [cl(nm * o_ + up * n_) for _, _, o_, n_ in rows]); b_ = ring(.32, floor_); T = ears(b_[:, [0, 2]]); lo, hi = b_.min(0), b_.max(0); o.put("under", .105, .31, cm(b_), np.tile([0, -1., 0], (len(b_), 1)), np.c_[(b_[:, 0] - lo[0]) / (hi[0] - lo[0]), (b_[:, 2] - lo[2]) / (hi[2] - lo[2])], T)
        hb = inn(.25); hz = 5.6; keep = hb[:, 1] > hz + .4; j = np.nonzero(keep & ~np.roll(keep, 1))[0][0]; hb = np.roll(hb, -j, 0)[:keep.sum()]; a_, z_ = hb[0], hb[-1]; hb = np.r_[[[a_[0], hz]], hb, [[z_[0], hz]]]; worn = lambda p_: np.maximum(0, .55 * sm(p_[:, 1], 9.5, 14.6) * (1 + .5 * p_[:, 0] / 3.5)); top_ = np.c_[hb[:, 0], np.full(len(hb), 1.62), hb[:, 1]]; bot = np.c_[hb[:, 0] * .97, worn(hb), (hb[:, 1] - 10) * .97 + 10]; e = np.gradient(hb, axis=0); nh = np.c_[e[:, 1], 0 * e[:, 0], -e[:, 0]]; nh /= np.linalg.norm(nh, axis=1, keepdims=True); nh *= np.sign(((np.c_[hb[:, 0], 0 * hb[:, 0], hb[:, 1] - 10]) * nh).sum()); loft(o, "heel", cm([top_, bot]), [nh, nh]); T = ears(bot[:, [0, 2]]); o.put("heelU", .075, .09, cm(bot), np.tile([0, -1., 0], (len(bot), 1)), np.c_[(bot[:, 0] + 3.75) / 7.5, (bot[:, 2] - 5.6) / 9.], T); o.put("breast", .07, .016, cm([top_[0], top_[-1], bot[-1], bot[0]]), np.tile([0, 0, -1.], (4, 1)), [(0, 1), (1, 1), (1, 0), (0, 0)], [(0, 1, 2), (0, 2, 3)])
        # laces: crossed between the rows, a knot with two loose ends
        def band(pts, name, w_=.31, hi_=.20, nseg=None):
            pts = cat(np.asarray(pts, float), 6); pts = pts[np.linspace(0, len(pts) - 1, (nseg or 4) + 1 if d == 0 else 2).round().astype(int)]; t_ = np.gradient(pts, axis=0); t_ /= np.linalg.norm(t_, axis=1, keepdims=True); out = pts - CEN(pts); out /= np.linalg.norm(out, axis=1, keepdims=True); s_ = np.cross(t_, out); s_ /= np.linalg.norm(s_, axis=1, keepdims=True); again = o.first; o.first = o.first and name not in o.cells; loft(o, name, cm(np.stack([pts - s_ * w_, pts + out * hi_, pts + s_ * w_], 1)), np.stack([out - s_ * .9, out, out + s_ * .9], 1)); o.first = again
        AX = np.array([(3.6, 28.5), (4.5, 22), (5.0, 16), (3.5, 10.5), (-2., 6.), (-9., 4.)]); CEN = lambda p_: np.c_[np.full(len(p_), .2), np.interp(-(p_[:, 2] - p_[:, 1] * .55), -(AX[:, 0] - AX[:, 1] * .55)[::-1] if False else np.sort(-(AX[:, 0] - AX[:, 1] * .55)), AX[np.argsort(-(AX[:, 0] - AX[:, 1] * .55)), 1]), np.interp(-(p_[:, 2] - p_[:, 1] * .55), np.sort(-(AX[:, 0] - AX[:, 1] * .55)), AX[np.argsort(-(AX[:, 0] - AX[:, 1] * .55)), 0])]
        eye = lambda s_, side, lift=.16: (lambda p_, n_: p_ + n_ * (np.sign((p_ - CEN(p_[None])[0]) @ n_)) * lift)(last(s_, 180. + side * 24.), last_n(np.float64(s_), 180. + side * 24.))
        if d < 2:
            for i_ in range(7):
                for side in (1, -1) if d == 0 else ((1, -1)[i_ % 2],): a_, b_ = eye(HOLES[i_], side), eye(HOLES[i_ + 1], -side); c_ = (a_ + b_) / 2; c_ = c_ + (lambda v_: v_ / np.linalg.norm(v_))(c_ - CEN(c_[None])[0]) * (.34 if side > 0 else .20); band([a_, c_, b_], "lace")
        if d == 0:
            a_, b_ = eye(HOLES[0], 1, .15), eye(HOLES[0], -1, .15); c_ = (a_ + b_) / 2 + np.array([0, .05, -.55]); band([a_, c_ + [0, .15, 0], b_], "lace", .30, .2); w1 = [c_, c_ + [1.3, .5, -1.0], c_ + [2.4, -.9, -1.1], c_ + [2.7, -3.0, -.45], c_ + [2.2, -5.4, .55]]; w2 = [c_, c_ + [-1.1, .1, -1.0], c_ + [-1.7, -1.7, -1.1], c_ + [-1.5, -4.0, -.35], c_ + [-1.9, -6.6, .75]]; band(w1, "end", .24, .15, 7); band(w2, "end", .24, .15, 7); lathe(o, "knot", [("s", [(0, -.42), (.40, -.25), (.52, 0), (.40, .25), (0, .42)])], 7, axis((1, .3, 0), (0, 1, 0)), cm(c_ + [0, 0, -.12]))
        for q in range(k0, len(o.V)):                                # the shafts sink towards each other, the toes stand a little apart
            P = o.V[q] * 100; hgt = P[:, 1]; lean = 2.62 * sm(hgt, 8., 30.) + .35 * np.exp(-((hgt - 21) / 4.) ** 2); y_ = math.radians(-6.5); c_, s_ = math.cos(y_), math.sin(y_); f = lambda p_: np.stack([(p_[:, 0] * c_ - (p_[:, 2] - 8) * s_ + 6.15 - 2.50 * sm(p_[:, 1], 8., 28.5) - .30 * np.exp(-((p_[:, 1] - 21) / 4.) ** 2)) * g, p_[:, 1] - (.35 * sm(p_[:, 1], 10, 30) if g < 0 else 0) - .06, p_[:, 0] * s_ + (p_[:, 2] - 8) * c_ + 8 + (g * .55) * sm(p_[:, 1], 10, 30) + g * .35], 1); e_ = 1e-3; F0 = f(P); J = np.stack([(f(P + e_ * V(*(a_ == b_ for a_ in range(3)))) - F0) / e_ for b_ in range(3)], 2); n_ = np.linalg.solve(np.swapaxes(J, 1, 2), o.N[q][..., None])[..., 0]; o.V[q] = F0 * .01; o.N[q] = n_ / np.maximum(np.linalg.norm(n_, axis=1, keepdims=True), 1e-9)
            if g < 0: o.T[q] = o.T[q][:, ::-1]
        if g > 0: o.one = sum(len(a_) for a_ in o.T)
    o.done()
def poly_in(p, q):
    a, b = p, np.roll(p, -1, 0); r = np.zeros(len(q), bool)
    for (x0, y0), (x1, y1) in zip(a, b): c = (y0 > q[:, 1]) != (y1 > q[:, 1]); r ^= c & (q[:, 0] < (x1 - x0) * (q[:, 1] - y0) / (y1 - y0 if y1 != y0 else 1e-12) + x0)
    return r
def room(cells, gap=14):
    """the largest scale at which every piece finds its place on 2048 x 2048"""
    lo, hi = 200., 6000.; best = None
    for _ in range(16):
        m = (lo + hi) / 2
        try:
            if any(max(w, h) * m > 2030 for w, h in cells.values()): raise Exception
            best = (m, atlas.pack({k: (max(6, int(round(w * m))), max(6, int(round(h * m)))) for k, (w, h) in cells.items()}, gap)); lo = m
        except Exception: hi = m
    return best
# --- fuel can: the tin everybody carries. Rolled rims, pressed panels, one round handle, brass cap on a chain. The origin is its middle and the bar lies where the hand closes: x .05, 12 mm below the top
CX, CZ, CR = .1655, .1045, .030; CA, CB = CZ - CR, CX - CR; CQ = pi * CR / 2; CK = np.cumsum([CA, CQ, 2 * CB, CQ, 2 * CA, CQ, 2 * CB, CQ, CA]); CL = CK[-1]
_t = cat(np.array([(-.75, 14.9), (-.66, 15.75), (-.42, 16.17), (-.08, 16.25), (.14, 15.95), (.16, 15.2), (.10, 14.75), (0, 14.35)]) * .01, 14); _b = cat(np.array([(0, -23.35), (.11, -23.7), (.16, -24.3), (.09, -24.85), (-.12, -25.0), (-.38, -24.88), (-.50, -24.3)]) * .01, 14); CT = np.r_[_t, _b]; CW = np.r_[0, np.cumsum(np.linalg.norm(np.diff(CT, axis=0), axis=1))]; CTOP, CBOT = CW[len(_t) - 1], CW[len(_t)]; PANEL = (-.040, .145)
CDENT = ((2, .050, -.122, .0070, .058, .044, .3), (2, -.088, .052, .0030, .034, .028, 0), (2, .098, .070, .0022, .020, .030, .5), (6, -.030, -.070, .0095, .072, .055, -.4), (6, .095, .040, .0030, .030, .036, .2), (4, .012, -.150, .0045, .034, .044, 0), (8, -.030, .040, .0026, .024, .036, 0))
CHIT = (((.152, .163, .092), .042, .0095, (-.45, -.80, -.40)), ((.158, -.247, -.094), .050, .0085, (-.55, .65, .50)), ((-.085, .165, -.106), .038, .0055, (0, -.65, .75)), ((-.150, -.250, .100), .040, .0060, (.4, .7, -.5)))
def can_ring(u):
    """plan of the tin: point and outer normal, u metres round from the middle of the -X end towards +Z; the piece it lies on (odd: corners)"""
    u = np.clip(np.asarray(u, float), 0, CL); k = np.searchsorted(CK, u, side="right").clip(0, 8); s = u - np.r_[0, CK[:-1]][k]; A0 = np.array([(-CX, 0), (-CB, CA), (-CB, CZ), (CB, CA), (CX, CA), (CB, -CA), (CB, -CZ), (-CB, -CA), (-CX, -CA)]); D = np.array([(0, 1), (0, 0), (1, 0), (0, 0), (0, -1), (0, 0), (-1, 0), (0, 0), (0, 1)], float); M = np.array([(-1, 0), (0, 0), (0, 1), (0, 0), (1, 0), (0, 0), (0, -1), (0, 0), (-1, 0)], float); a = np.array([0, pi, 0, pi / 2, 0, 0, 0, -pi / 2, 0])[k] - s / CR; r = np.stack([np.cos(a), np.sin(a)], -1); odd = (k % 2 == 1)[..., None]; n = np.where(odd, r, M[k]); return A0[k] + np.where(odd, r * CR, D[k] * s[..., None]), n, k
def can_panel(k, p, y):
    """distance to the edge of the pressed panel (inside < 0) and the way across the face"""
    long = (k == 2) | (k == 6); s = np.where(long, p[..., 0], np.where(k % 2 == 0, p[..., 1], 1.)); r = np.where(long, .025, .020); a = np.abs(s) - np.where(long, .1245, .0625) + r; b = np.abs(y - PANEL[0]) - PANEL[1] + r; return np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r, s, long
def can_dent(k, s, y):
    d = 0.
    for f, s0, y0, deep, wa, wy, lean in CDENT: dy = y - y0; a = s - s0 + lean * dy; e = np.sqrt((a / wa) ** 2 + (dy / wy) ** 2); on = (k == f) if f != 8 else (k == 8) | (k == 0); d = d + on * deep * (np.exp(-e ** 2.5) - .10 * np.exp(-((e - 1.55) / .35) ** 2) + .12 * np.exp(-e ** 2) * np.exp(-((a * .8 + dy * .5) / .010) ** 2))
    return d
def can_hits(P):
    for c, w, dp, dr in CHIT: r = np.linalg.norm(P - V(*c), axis=-1) / w; P = P + V(*dr) * (dp * (np.clip(1 - r * r, 0, 1) ** 2))[..., None]
    return P
def can_shell(u, w):
    """the finished skin: u round, w metres down the section from the inner side of the upper rim"""
    u, w = np.broadcast_arrays(np.asarray(u, float), np.asarray(w, float)); p, n, k = can_ring(u); off, y = np.interp(w, CW, CT[:, 0]), np.interp(w, CW, CT[:, 1]); d, s, long = can_panel(k, p, y); edge = sm(np.minimum(y + .2335, .1435 - y), 0, .02); off = off - np.where(long, .0036, .0028) * sm(-d, 0, .0075) + np.where(long, .0024, .0008) * np.clip(-d / .09, 0, 1) - can_dent(k, s, y) * edge; q = p + n * off[..., None]; return can_hits(np.stack([q[..., 0], y, q[..., 1]], -1))
def can_normal(u, w, e=.0005):
    a = can_shell(np.clip(u + e, 0, CL), w) - can_shell(np.clip(u - e, 0, CL), w); b = can_shell(u, np.clip(w + e, 0, CW[-1])) - can_shell(u, np.clip(w - e, 0, CW[-1])); n = np.cross(b, a); n /= np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-12); m = can_ring(u)[1]; flat = np.interp(w, CW, CT[:, 1]); side = n[..., 0] * m[..., 0] + n[..., 2] * m[..., 1]; return n * np.sign(np.median(side[(flat < .13) & (flat > -.22)]) if ((flat < .13) & (flat > -.22)).any() else 1)
def can_lines(d):
    """columns and rows that a tier keeps"""
    B = ((-CB, -.1255, -.1165, -.078, -.039, 0, .039, .078, .1165, .1255), (-CB, -.120, 0, .120), (-CB,))[d]; E = ((CA, .0635, .0545, .028, 0, -.028, -.0545, -.0635), (CA, 0), (CA,))[d]; A = ((0, .028, .0545, .0635), (0,), (0,))[d]; m = (4, 2, 1)[d]; c = np.arange(m) / m * CQ; K = np.r_[0, CK]; u = [np.array(A), K[1] + c, K[2] + np.array(B) + CB, K[3] + c, K[4] + CA - np.array(E), K[5] + c, K[6] + np.array(B) + CB, K[7] + c, K[8] + np.sort(CA - np.array(E[:len(E) // 2 + 1] if d == 0 else (CA,)))[: (4 if d == 0 else 1)], [CL]]
    n = len(_t); eps = (.00022, .0011, .0030)[d]; y = ((.1055, .0980, .050, .003, -.044, -.090, -.136, -.1775, -.1850), (.102, -.040, -.182), ())[d]; w = np.r_[CW[:n][rdp(_t, eps)], [np.interp(-v, -CT[[n - 1, n], 1], [CTOP, CBOT]) for v in y], CW[n:][rdp(_b, eps)]]; return np.concatenate(u), w
def can(o):
    d = o.d; u, w = can_lines(d); P = can_shell(u[None], w[:, None]); N = can_normal(np.broadcast_to(u[None], P.shape[:2]), np.broadcast_to(w[:, None], P.shape[:2])); m = can_ring(u)[1]; N = np.where(((P[..., 1] < .14) & (P[..., 1] > -.23))[..., None], np.stack([m[:, 0], 0 * m[:, 0], m[:, 1]], 1)[None], N) if d else N; Q = np.stack(np.broadcast_arrays(u[None] / CL, 1 - w[:, None] / CW[-1]), -1); o.put("body", CL, CW[-1], P.reshape(-1, 3), N.reshape(-1, 3), Q.reshape(-1, 2), grid(len(u), len(w))); m = len(u) - 1
    for name, r, y, up, k in (("lid", P[0, :-1], .1490, 1, 1.), ("floor", P[-1, :-1], -.2430, -1, .5)): q = np.r_[r, [[0, r[:, 1].mean(), 0]]]; i = np.arange(m); o.put(name, 2 * CX * k, 2 * CZ * k, q, np.tile([0., up, 0], (m + 1, 1)), np.c_[q[:, 0] / 2 / CX + .5, q[:, 2] / 2 / CZ + .5], np.c_[i, np.roll(i, -1), np.full(m, m)])
    h = [(-.040, .1475), (-.040, .180), (-.0386, .206), (-.0305, .2268), (-.010, .2369), (.020, .2377), (.050, .2378), (.080, .2377), (.110, .2371), (.1305, .2272), (.1386, .206), (.140, .180), (.140, .1475)]; tube(o, "handle", [(x, y, .0008 * math.sin(40 * x)) for x, y in h], .0122, (12, 7, 4), up=(0, 0, 1), round_=.05)
    if d < 2:
        for i, x in enumerate((-.040, .140)): lathe(o, "foot%d" % i, [("s", [(2.05, -.12), (2.06, .10), (1.86, .24)]), ("s", [(1.86, .24), (1.48, .30), (1.32, .62), (1.20, .95)])], (14, 7, 5), at=(x, .149, 0))
    lathe(o, "neck", [("s", [(3.55, 14.8), (3.5, 15.15), (3.22, 15.38), (3.06, 15.75)]), ("l", [(3.06, 15.75), (3.02, 19.4)])], (22, 11, 6), at=(-.1160, 0, 0))
    lathe(o, "cap", [("l", [(3.05, 18.55), (3.52, 18.55)]), ("s", [(3.52, 18.55), (3.70, 18.68), (3.75, 18.95)]), ("l", [(3.75, 18.95), (3.68, 21.15)]), ("s", [(3.68, 21.15), (3.55, 21.55), (3.20, 21.72)]), ("l", [(3.20, 21.72), (2.55, 21.70)]), ("s", [(2.55, 21.70), (2.42, 21.52), (2.20, 21.46)]), ("l", [(2.20, 21.46), (0, 21.46)])], (24, 12, 6), at=(-.1160, 0, 0))
    if d < 2: a = math.radians(38); slab(o, "wing", np.array([(-2.35, -.15), (2.35, -.15), (2.30, .62), (2.02, 1.12), (1.55, 1.30), (-1.55, 1.30), (-2.02, 1.12), (-2.30, .62)] if d == 0 else [(-2.35, 0), (2.35, 0), (1.9, 1.3), (-1.9, 1.3)]) * .01, .0052, np.array([[math.cos(a), 0, -math.sin(a)], [0, 1, 0], [math.sin(a), 0, math.cos(a)]]), (-.1160, .2146, 0))
    if d == 0:                                                # the chain that keeps the cap: from a wire round the neck over the lid to the foot of the handle
        ring = [(-.1160 + .0322 * math.cos(q), .1772 + .0006 * math.sin(2 * q), .0322 * math.sin(q)) for q in np.linspace(0, 2 * pi, 17)[:-1]]; tube(o, "wire", ring, .0011, (5, 0, 0), closed=True, eps=[.0009] * 3)
        L_ = cat([(-.1010, .1765, .0300), (-.0950, .1640, .0440), (-.0820, .1518, .0530), (-.0660, .1510, .0540), (-.0520, .1512, .0440), (-.0440, .1545, .0290), (-.0410, .1610, .0170)], 30); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L_, axis=0), axis=1))]; m = 9
        for i in range(m):
            a, b = ([np.interp(v, l, L_[:, j]) for j in range(3)] for v in ((i + .5) / m * l[-1] - .0068, (i + .5) / m * l[-1] + .0068)); c, t = (np.array(a) + b) / 2, unit(np.array(b) - a); side = unit(np.cross(t, V(0, 1, 0)) + (V(0, .9, 0) if i % 2 else V(0, .15, 0)) * (1 if i % 4 < 2 else -1)); side = unit(side - (side @ t) * t); tube(o, "link%d" % i, [c + t * .0062 * math.cos(q) + side * .0036 * math.sin(q) for q in np.linspace(0, 2 * pi, 9)[:-1]], .00105, (4, 0, 0), closed=True, up=np.cross(t, side), eps=[.0009] * 3)
    o.done(); keep = o.of("handle", "foot", "neck", "cap", "wing", "wire", "link"); o.warp(lambda P: P + V(0, .0028, 0) * (1 - np.clip(np.hypot(P[:, 0], P[:, 2]) / .15, 0, 1) ** 2)[:, None], o.of("lid")); o.P[keep] = o.P[keep]
FINE["Can"] = (.00022, .0010, .0030)
# --- wooden cable drum, 1.16 m: flanges of two crossed layers of boards, old cable, its end on the ground. Ground y = 0, axis x. Reel is nearly full, Reel2 half used
RD, RN, RP = .580, 26, .880 / 26                             # radius of the flanges, places for a turn between them, thickness of the cable
RW = (.118, .152, .160, .138, .165, .150, .145, .132); RI = (.131, .158, .149, .163, .140, .156, .136, .127)     # widths of the boards: outer layer, inner layer
REEL = dict(Reel=dict(out=.432, turns=16, phi=17., broken=("L", 5, .37), sag=(9, 10), tail=[(0, .60, 0), (0, .50, -.002), (.003, .34, -.012), (.010, .16, -.034), (.030, .055, -.062), (.075, .0185, -.095), (.150, .0172, -.118), (.235, .0172, -.095), (.300, .0195, -.040)]),
            Reel2=dict(out=.318, turns=8, phi=-32., broken=("R", 2, .43), sag=(4, 5), tail=[(0, .60, 0), (0, .42, -.004), (-.004, .26, -.030), (-.010, .12, -.085), (-.005, .035, -.150), (.040, .0176, -.200), (.140, .0172, -.215), (.260, .0172, -.175), (.330, .0172, -.070), (.300, .0172, .050), (.200, .0195, .100)]))
def reel_frame(key):
    """directions of the boards: outer layer, inner layer"""
    a = math.radians(REEL[key]["phi"]); return V(0, math.cos(a), math.sin(a)), V(0, -math.sin(a), math.cos(a))
def reel(o, key="Reel"):
    d = o.d; J = REEL[key]; e1, e2 = reel_frame(key); C = V(0, RD, 0); rg = np.random.default_rng(7 if key == "Reel" else 8); st = math.radians((8, 16, 30)[d]); g = (.0019, 0, 0)[d]; b = np.r_[-RD, -RD + np.cumsum(RW)]; b[-1] = RD; at = lambda x, s, c: C + np.multiply.outer(np.asarray(x, float) * np.ones(np.shape(s)), V(1, 0, 0)) + np.multiply.outer(s, e1) + np.multiply.outer(c, e2)
    jag = [(0, .05), (.17, -.02), (.29, .055), (.41, .01), (.55, .075), (.70, 0), (.83, .045), (1, -.03)]; rb = .5765; ri = J["out"] - .045
    for side, sg in (("L", -1), ("R", 1)):
        ring = {0: [], 1: []}                                  # outer rim: runs of angles from the direction of the boards, upper and lower half
        for j in range(8):
            a, c = b[j] + (g if j else 0), b[j + 1] - (g if j < 7 else 0); t0, t1 = math.asin(max(-1, a / RD)), math.asin(min(1, c / RD)); t = np.linspace(t0, t1, max(2, int(math.ceil((t1 - t0) / st)) + 1)); top = np.c_[RD * np.cos(t), RD * np.sin(t)]; low = np.c_[-RD * np.cos(t), RD * np.sin(t)][::-1]; hurt = J["broken"][:2] == (side, j)
            if hurt: top = np.array([(J["broken"][2] + q, a + (c - a) * f) for f, q in (jag if d == 0 else (jag[0], jag[-1]))])
            else: ring[0].append(t)
            ring[1].append(pi - t[::-1]); p = np.r_[top, low]; p = p[np.r_[True, np.linalg.norm(np.diff(p, axis=0), axis=1) > 1e-5]]; p = p[:-1] if np.linalg.norm(p[0] - p[-1]) < 1e-5 else p; lo, hi = p.min(0), p.max(0); x = sg * (.4880 + (rg.uniform(-.0014, .0014) if d == 0 else 0)); tilt = rg.uniform(-.018, .018, 2); o.put("o%s%d" % (side, j), hi[0] - lo[0], hi[1] - lo[1], at(x, p[:, 0], p[:, 1]), np.repeat([V(sg, 0, 0) + tilt[0] * e1 + tilt[1] * e2], len(p), 0), (p - lo) / (hi - lo), ears(p))
            if hurt and d == 0: P, N, Q, T = [], [], [], []; [(P.extend(at(np.array([.466, .466, .4882, .4882]) * sg, np.array([u[0], v[0], v[0], u[0]]), np.array([u[1], v[1], v[1], u[1]]))), N.extend([e1] * 4), Q.extend([(k / 7, 0), ((k + 1) / 7, 0), ((k + 1) / 7, 1), (k / 7, 1)]), T.extend([(4 * k, 4 * k + 1, 4 * k + 2), (4 * k, 4 * k + 2, 4 * k + 3)])) for k, (u, v) in enumerate(zip(top[:-1], top[1:]))]; o.put("break", .16, .022, P, N, Q, T)
        rad = lambda t: np.multiply.outer(np.cos(t), e1) + np.multiply.outer(np.sin(t), e2)
        for half in (0, 1):
            a0 = -pi / 2 + pi * half; P, N, Q, T, k = [], [], [], [], 0; u = lambda t: (np.asarray(t) - a0) / pi; full = np.linspace(a0, a0 + pi, (24, 12, 7)[d])
            for t in sorted(ring[half], key=lambda q: q[0]):
                n = rad(t); w = (.4655, .4880) if d == 0 else (.4400, .4880)
                for x in w: P.append(C + n * RD + V(sg * x, 0, 0)); N.append(n); Q.append(np.c_[u(t), np.full(len(t), (x - .44) / .048)])
                T.append(grid(len(t), 2, k)); k += 2 * len(t)
            n = rad(full)
            if d == 0 or J["broken"][0] == side and half == 0:
                for x in (.4400, .4662): P.append(C + n * rb + V(sg * x, 0, 0)); N.append(n); Q.append(np.c_[u(full), np.full(len(full), (x - .44) / .048)])
                T.append(grid(len(full), 2, k))
            o.put("r%s%d" % (side, half), pi * RD, .048, *(np.concatenate(a) for a in (P, N, Q, T))); P = np.concatenate([C + n * r + V(sg * .4400, 0, 0) for r in (ri, rb)]); o.put("i%s%d" % (side, half), pi * (ri + rb) / 2, rb - ri, P, np.repeat([V(-sg, 0, 0)], len(P), 0), np.concatenate([np.c_[u(full), np.full(len(full), q)] for q in (0, 1)]), grid(len(full), 2))
        t = np.linspace(0, 2 * pi, 21)[:-1]; p = np.c_[np.cos(t), np.sin(t)] * rb
        if d == 0 or J["broken"][0] == side: o.put("k" + side, .58, .58, at(sg * .4655, p[:, 0], p[:, 1]), np.repeat([V(sg, 0, 0)], 20, 0), p / 2 / rb + .5, ears(p))
        Rx = axis((sg, 0, 0)); lathe(o, "hub" + side, [("l", [(11.6, 0), (11.6, .42), (11.3, .62), (4.3, .62), (4.3, -5.2), (0, -5.2)])], (28, 14, 8), Rx, (sg * .4880, RD, 0), turn=.1)
        for k in range(5):
            if d == 2: break
            a = math.radians(36 + 72 * k); q = at(sg * .4880, .275 * math.cos(a), .275 * math.sin(a))
            if d == 0: lathe(o, "=washer", [("l", [(2.9, 0), (2.9, .36), (.4, .36)])], (14, 0, 0), Rx, q); lathe(o, "=rod", [("l", [(.92, 1.7), (.92, 2.75), (.80, 2.9), (0, 2.9)])], (8, 0, 0), Rx, q)
            w = rg.uniform(0, 1); hexa = [(.0173 * math.cos(w + m * pi / 3), .0173 * math.sin(w + m * pi / 3)) for m in range(6)]; slab(o, "=nut", hexa, .0150, np.stack([V(0, 1, 0), V(0, 0, 1), V(sg, 0, 0)], 1), q + V(sg * (.0110 if d == 0 else .0075), 0, 0))
    k_ = J["turns"]; seg = (32, 24, 14)[d]; th = np.linspace(0, 2 * pi, seg + 1); inn = J["out"] - .0295; ring = lambda r, x, a: np.stack(np.broadcast_arrays(x, RD + r * np.cos(a + pi / 2), -r * np.sin(a + pi / 2)), -1)      # a turn begins in front and goes down
    if d == 0:
        P, N, Q, T, n = [], [], [], [], 0; zone = math.radians(62); shift = sm(th, 2 * pi - zone, 2 * pi); ph = np.radians([0, 55, 125, 180])
        for i, R in [(i, J["out"]) for i in range(k_)] + [(i, inn) for i in [0, k_ - 1] + list(range(k_, RN))]:
            low = R == inn; cross = 0 * shift if low and i in (0, k_ - 1) else shift; xc = np.minimum(-.44 + RP * (i + .5 + cross), .44 - RP / 2); r = R - RP / 2 + rg.uniform(-.0012, .0012) + (.011 * np.clip(-np.cos(th + pi / 2), 0, 1) ** 2 if not low and i in J["sag"] else 0) * np.ones_like(th)
            p = ring((r[None] + RP / 2 * np.sin(ph)[:, None]), xc[None] - RP / 2 * np.cos(ph)[:, None], th[None]); P.append(p.reshape(-1, 3)); m = ring(1., 0., th) - V(0, RD, 0); N.append(np.tile(m, (4, 1))); Q.append(np.stack(np.broadcast_arrays(th[None] / 2 / pi, ((i + (1 - np.cos(ph)) / 2) / RN)[:, None]), -1).reshape(-1, 2)); T.append(grid(seg + 1, 4, n)); n += p.shape[0] * p.shape[1]
        lathe(o, "core", [("l", [(100 * (inn - RP) + .3, -44), (100 * (inn - RP) + .3, 44)])], 12, axis((1, 0, 0)), (0, RD, 0), wide=.12)
    else:
        P, N, Q, T, n = [], [], [], [], 0; xs = -.44 + RP * k_; m = ring(1., 0., th) - V(0, RD, 0)
        for r, x0, x1 in ((J["out"] - .004, -.44, xs), (inn - .004, xs, .44)):
            for x in (x0, x1): P.append(ring(r, x, th)); N.append(m); Q.append(np.c_[th / 2 / pi, np.full(seg + 1, (x + .44) / .88)])
            T.append(grid(seg + 1, 2, n)); n += 2 * (seg + 1)
        for r in (inn - .004, J["out"] - .004): P.append(ring(r, xs, th)); N.append(m * .7 + V(.7, 0, 0)); Q.append(np.c_[th / 2 / pi, np.full(seg + 1, (k_ - .5) / RN)])
        T.append(grid(seg + 1, 2, n))
    o.put("cable", 1.75, .88, *(np.concatenate(a) for a in (P, N, Q, T))); xe, z = -.44 + RP * (k_ + .5), -(J["out"] - RP / 2)
    tube(o, "tail", [(xe + a, y, z + c) for a, y, c in J["tail"]], RP / 2, (9, 6, 4), up=(1, 0, 0), round_=.10, eps=(.0009, .0035, .012)); o.done()
FINE["Reel"] = FINE["Reel2"] = (.0004, .002, .006)
# --- jerry can, 20 litres: two pressed halves with a cross, sunk seam, three bars, cam spout. Ground y = 0, broad sides -Z and +Z, spout towards -X
JS = ((.172, .4255, .055), (-.045, .4255, .030), (-.070, .4375, .030), (-.172, .392, .030), (-.172, 0, .045), (.172, 0, .045)); JZ, JR = .084, .024; JAX = unit(V(-.425, .905, 0)); JAT = V(-.1215, .4150, 0); JPR = (.0055, .0125, .0052)
JDENT = dict(Jerry=(((.085, .115, -.084), .075, .0085, (0, 0, 1)), ((-.070, .300, .084), .060, .0055, (0, .1, -1)), ((.172, .035, .050), .050, .0095, (-.8, .5, -.35)), ((.160, .405, -.070), .045, .0070, (-.6, -.7, .4)), ((-.172, .200, .020), .055, .0050, (1, 0, 0))),
             Jerry2=(((-.040, .210, -.084), .105, .0150, (0, 0, 1)), ((.110, .330, -.084), .050, .0060, (0, 0, 1)), ((.060, .120, .084), .080, .0110, (0, .1, -1)), ((-.165, .030, -.060), .060, .0140, (.8, .5, .4)), ((.165, .400, .060), .055, .0120, (-.7, -.6, -.4)), ((.172, .210, -.010), .070, .0100, (-1, 0, 0))))
def outline(C, step, far=9.):
    """polygon with round corners (x, y, radius), against the clock: points, outer normals, way along it, where every corner begins"""
    C = [V(*c) for c in C]; n = len(C); P, N, first, start = [], [], [], []
    for i in range(n):
        a, v, b = C[i - 1][:2], C[i][:2], C[(i + 1) % n][:2]; r = C[i][2]; u1, u2 = unit(v - a), unit(b - v); cr = u1[0] * u2[1] - u1[1] * u2[0]; th = math.atan2(cr, u1 @ u2); t = r * math.tan(abs(th) / 2); s = np.sign(th); c = v - u1 * t + s * r * V(-u1[1], u1[0]); m = max(1, int(math.ceil(abs(th) / step - 1e-6))); first.append(len(P))
        for k in range(m + 1): q = th * k / m; d = V(u1[0] * math.cos(q) - u1[1] * math.sin(q), u1[0] * math.sin(q) + u1[1] * math.cos(q)); e = V(d[1], -d[0]); P.append(c + s * r * e); N.append(e)
    o, m = [], []
    for i in range(len(P)): start.append(len(o)); a, b = P[i], P[(i + 1) % len(P)]; k = max(1, int(math.ceil(np.linalg.norm(b - a) / far - 1e-6))); [(o.append(a + (b - a) * j / k), m.append(unit(N[i] + (N[(i + 1) % len(P)] - N[i]) * j / k))) for j in range(k)]
    o, m = np.array(o + o[:1]), np.array(m + m[:1]); return o, m, np.r_[0, np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))], [start[i] for i in first]
def jerry_way(x, y):
    """distance to the middle of the next pressed line: a frame with round corners and a cross in it"""
    x, y = np.asarray(x, float), np.asarray(y, float); hx, hy, r, cy = .112, .1415, .030, .2035; a, b = np.abs(x) - hx + r, np.abs(y - cy) - hy + r; d = np.abs(np.hypot(np.maximum(a, 0), np.maximum(b, 0)) + np.minimum(np.maximum(a, b), 0) - r)
    for s in (-1, 1): p, q = V(-hx + .009, s * (hy - .009)), V(hx - .009, -s * (hy - .009)); e = q - p; t = np.clip(((x - p[0]) * e[0] + (y - cy - p[1]) * e[1]) / (e @ e), 0, 1); d = np.minimum(d, np.hypot(x - p[0] - t * e[0], y - cy - p[1] - t * e[1]))
    return d
jerry_press = lambda x, y: JPR[2] * (1 - sm(jerry_way(x, y), JPR[0], JPR[1]))
def jerry_dent(P, key):
    D = np.zeros(np.shape(P))
    for c, w, dp, dr in JDENT[key]: r = np.linalg.norm(P - V(*c), axis=-1) / w; D = D + unit(V(*dr)) * (dp * np.clip(1 - r * r, 0, 1) ** 2)[..., None]
    return D
def inside(p, poly):
    x, y = p[:, 0], p[:, 1]; c = np.zeros(len(p), bool); q = np.roll(poly, -1, 0)
    for (ax, ay), (bx, by) in zip(poly, q):
        if ay != by: c ^= ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay) + ax)
    return c
def jerry(o, key="Jerry"):
    d = o.d; p, n, l, mark = outline(JS, math.radians((11.5, 23, 46)[d]), (.050, .12, 9.)[d]); zf = JZ - JR; an = np.radians(((90, 67.5, 45, 22.5, 0), (90, 45, 0), (90, 0))[d]); rows = [(JR * (1 - math.cos(a)), -zf - JR * math.sin(a), math.cos(a), -math.sin(a)) for a in an] + ([(0, -.0085, 1, 0), (.0045, -.0045, 1, 0)] if d == 0 else []); rows = np.array(rows + [(a, -b, c, -e) for a, b, c, e in rows[::-1]]); tr = np.r_[0, np.cumsum(np.hypot(np.diff(rows[:, 0]), np.diff(rows[:, 1])))]
    P = np.stack([np.c_[p - n * a, np.full(len(p), z)] for a, z, _, _ in rows]); N = np.stack([np.c_[n * c, np.full(len(p), s)] for _, _, c, s in rows]); P = P + (jerry_dent(P, key) if d < 2 else 0); m = mark[4]
    for name, q in (("sideA", np.s_[:m + 1]), ("sideB", np.s_[m:])): u = l[q] - l[q][0]; o.put(name, u[-1], tr[-1], P[:, q].reshape(-1, 3), N[:, q].reshape(-1, 3), np.stack(np.broadcast_arrays(u[None] / u[-1], tr[:, None] / tr[-1]), -1).reshape(-1, 2), grid(len(u), len(rows)))
    ring = (p - n * JR)[:-1]
    if d == 0:
        import cv2; k = 2500; X, Y = np.meshgrid(np.arange(-.15, .15, 1 / k), np.arange(.02, .40, 1 / k)); W_ = jerry_way(X, Y); q = [ring]
        for v in (JPR[0], (JPR[0] + JPR[1]) / 2, JPR[1]):
            for c in cv2.findContours((W_ < v).astype(np.uint8), cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)[0]:
                c = c[:, 0].astype(float); c = np.c_[X[0, 0] + (c[:, 0]) / k, Y[0, 0] + (c[:, 1]) / k]; c = np.r_[c, c[:1]]; c = c[np.sort(np.r_[rdp(c[:len(c) // 2 + 1], .0004), len(c) // 2 + rdp(c[len(c) // 2:], .0004)[1:]])]; s = np.linalg.norm(np.diff(c, axis=0), axis=1)
                if s.sum() < .03: continue
                q.append(np.concatenate([a + (b - a) * np.arange(m)[:, None] / m for a, b, m in zip(c[:-1], c[1:], np.maximum(1, np.ceil(s / .030)).astype(int))]))
        q.append(np.array([(x, y) for x in (-.135, .135) for y in np.arange(.05, .37, .035)])); q = np.concatenate(q); tk = np.unique(np.round(q / .0012).astype(int), axis=0, return_index=True)[1]; q = np.concatenate([ring, q[np.sort(tk[tk >= len(ring)])]]); T = Delaunay(q).simplices; T = T[inside(q[T].mean(1), ring)]
    else: q, T = ring, ears(ring)
    lo, hi = ring.min(0), ring.max(0)
    for name, s in (("faceF", -1), ("faceB", 1)): P = np.c_[q, np.full(len(q), s * JZ)]; P = P + (jerry_dent(P, key) if d < 2 else 0); P[len(ring):, 2] -= s * jerry_press(q[len(ring):, 0], q[len(ring):, 1]); o.put(name, hi[0] - lo[0], hi[1] - lo[1], P, np.tile([0., 0, s], (len(q), 1)), (q - lo) / (hi - lo), T)
    h = [(-.030, .420), (-.030, .452), (-.0275, .470), (-.017, .4825), (.002, .4868), (.055, .4872), (.108, .4868), (.127, .4825), (.1375, .470), (.140, .452), (.140, .420)]; bend = .012 if key == "Jerry2" else .002
    for i, z in enumerate((-.046, 0, .046)): tube(o, "bar%d" % i, [(x, y - (bend * math.exp(-((x - .08) / .04) ** 2) if i == 0 else 0), z + (bend * .6 * math.exp(-((x - .07) / .05) ** 2) if i == 0 else 0)) for x, y in h], .0088, (10, 6, 4), up=(0, 0, 1), round_=.05, eps=(.0004, .002, .011))
    A_ = axis(JAX, (0, 0, 1)); xs = V(.905, .425, 0); at = lambda x, s, z: JAT + xs * x + JAX * s + V(0, 0, z)
    lathe(o, "neck", [("s", [(2.95, -.5), (2.80, .10), (2.48, .42)]), ("l", [(2.48, .42), (2.45, 1.9)])], (20, 10, 6), A_, JAT); lathe(o, "cap", [("l", [(2.40, 1.72), (3.0, 1.72)]), ("s", [(3.0, 1.72), (3.13, 1.90), (3.13, 2.55)]), ("s", [(3.13, 2.55), (3.02, 3.0), (2.55, 3.32), (1.4, 3.5), (0, 3.54)])], (22, 11, 6), A_, JAT)
    if d < 2:
        tube(o, "cam", [at(0, s, z) for z, s in ((-.0335, .008), (-.0343, .022), (-.0338, .034), (-.0275, .0402), (-.012, .0416), (.012, .0416), (.0275, .0402), (.0338, .034), (.0343, .022), (.0335, .008))], .0019, (8, 4, 3), flat=(1, 4.6), up=xs, round_=.05, eps=(.0004, .002, .01)); tube(o, "lever", [at(x, s, 0) for x, s in ((-.007, .0432), (.012, .0438), (.028, .0425), (.041, .0370), (.050, .0290))], .0019, (8, 4, 3), flat=(1, 5.2), up=(0, 0, 1), round_=.05, eps=(.0004, .002, .01))
        for i, s in enumerate((-1, 1)): lathe(o, "=pin", [("s", [(.62, 0), (.58, .22), (.30, .34), (0, .36)])], (10, 6, 4), axis((0, 0, s)), at(0, .0125, s * .0350))
    o.done()
FINE["Jerry"] = FINE["Jerry2"] = (.0003, .0014, .005)
# --- coat racks: board with turned pegs. Rack: padded jacket, felt hat, belt. Rack2: coil of rope, long raincoat, canvas bag. Wall z = 0, front -Z, lower end y = 0
PEGS = (-.38, -.19, 0, .19, .38); CLOTHES = dict(Rack=("coat", (-.63, -.02, 1.26, .90), -.185, .857), Rack2=("mac", (-.66, -.02, 1.32, 1.00), .000, .857))
def plank(o, part, lx, ly, lz, c=.003, R=np.eye(3), at=(0, 0, 0), nx=1):
    """board seen from -Z, its back on z = 0: face, small bevel and four sides as one piece on the sheet. nx: columns along x"""
    d = o.d; hx, hy = lx / 2, ly / 2; prof = [(c, -lz, 0), (0, -lz + c, 1), (0, 0, 1)] if d < 2 else [(0, -lz, 0), (0, 0, 1)]; P, N, Q, T = [], [], [], []; W_, H_ = lx + 2 * lz, ly + 2 * lz; xs = np.linspace(-1, 1, nx + 1); R = np.asarray(R); at = np.asarray(at, float); k = 0; uv = lambda x, y: ((x + W_ / 2) / W_, (y + H_ / 2) / H_)
    c0 = prof[0][0]; f = np.array([(x * (hx - c0), y * (hy - c0)) for y in (-1, 1) for x in xs]); P.append(np.c_[f, np.full(len(f), -lz)]); N.append(np.tile([0., 0, -1], (len(f), 1))); Q.append(np.stack(uv(f[:, 0], f[:, 1]), 1)); T.append(grid(nx + 1, 2)); k = len(f)
    for ax, sg in ((1, -1), (1, 1), (0, -1), (0, 1)):
        run = xs if ax else V(-1, 1); h, l = (hy, hx) if ax else (hx, hy); way = 0.; last = None; rows = []
        for i, (off, z, side) in enumerate(prof):
            way += math.hypot(off - last[0], z - last[1]) if last else 0; last = (off, z); rows.append((off, z, h - c0 + way))
        for i in range(len(rows) - 1):
            (o0, z0, w0), (o1, z1, w1) = rows[i], rows[i + 1]; e = V(o0 - o1, z1 - z0); nn = unit(V(e[1], -e[0])); a, b = (l - o0) * run, (l - o1) * run; q = [np.c_[s, np.full(len(s), sg * (h - of)), np.full(len(s), z_)] for s, of, z_ in ((a, o0, z0), (b, o1, z1))]; g = [np.stack(uv(s, np.full(len(s), sg * w)), 1) if ax else np.stack(uv(np.full(len(s), sg * w), s), 1) for s, w in ((a, w0), (b, w1))]; m = V(0, sg * nn[0], nn[1]) if ax else V(sg * nn[0], 0, nn[1]); q = q if ax else [x[:, [1, 0, 2]] for x in q]
            P += q; N.append(np.tile(m, (2 * len(run), 1))); Q += g; T.append(grid(len(run), 2, k)); k += 2 * len(run)
    o.put(part, W_, H_, np.concatenate(P) @ R.T + at, np.concatenate(N) @ R.T, np.concatenate(Q), np.concatenate(T))
def cloth_piece(o, file, box_, at, back=.40, turn=(-1, 1, -1)):
    """a draped garment of bl_rack.py: front at full size, back small on the sheet"""
    z = np.load(W + "scene/rack_%s.npz" % file); P, N, Q, T, M = (z[k + str(o.d)] for k in "PNQTM"); x0, y0, w, h = box_; q = (Q - [x0, y0]) / [w, h]; P, N = P * V(*turn) + V(*at), N * V(*turn)
    for name, side, k in (("clothF", 1, 1.), ("clothB", 0, back)): u, i = np.unique(T[M == side], return_inverse=True); o.put(name, w * k, h * k, P[u], N[u], q[u], i.reshape(-1, 3))
def hat_piece(o, at, R, k=.92, w=.50):
    z = np.load(W + "scene/rack_hat.npz"); P, N, Q, T = (z[a + str(o.d)] for a in "PNQT"); o.put("hat", w, w, (P * k) @ np.asarray(R).T + V(*at), N @ np.asarray(R).T, Q, T)
def rot(ax, a): a = math.radians(a); c, s = math.cos(a), math.sin(a); return np.array(dict(x=((1, 0, 0), (0, c, -s), (0, s, c)), y=((c, 0, s), (0, 1, 0), (-s, 0, c)), z=((c, -s, 0), (s, c, 0), (0, 0, 1)))[ax], float)
def bag(o, at, w=.250, h=.200, t=.070, lean=-4):
    """canvas satchel: soft box, flap with two straps, a long strap to the peg"""
    d = o.d; m = (22, 14, 8)[d]; a = np.linspace(0, 2 * pi, m + 1) + pi / 4; se = lambda c, p: np.sign(c) * np.abs(c) ** p; L = rot("z", lean); at = V(*at); ys = ((0, .012, .05, .10, .15, .185, .200), (0, .03, .11, .19, .200), (0, .10, .200))[d]; half = lambda y: (w / 2 * (1 - .10 * (y / h) ** 2 - .16 * math.exp(-y / .010)), t / 2 * (1.08 - .70 * (y / h) ** 1.6 - .45 * math.exp(-y / .012)))
    ring = [np.c_[half(y)[0] * se(np.cos(a), .40), np.full(m + 1, y - .010 * 0), -t / 2 + half(y)[1] * se(np.sin(a), .55)] for y in ys]; Pn = np.stack(ring); du = np.gradient(np.concatenate([Pn[:, -2:-1], Pn, Pn[:, 1:2]], 1), axis=1)[:, 1:-1]; dv = np.gradient(Pn, axis=0); n = np.cross(du, dv); n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9); n = n * np.sign((n[len(ys) // 2] * (Pn[len(ys) // 2] - V(0, 0, -t / 2)) * [1, 0, 1]).sum(1).mean()); n[0] = n[0] * .3 + V(0, -.7, 0); T_ = lambda P: P @ L.T + at; loft(o, "bag", T_(Pn), n @ L.T)
    q = Pn[-1, :-1]; o.put("bagtop", w, t, T_(np.r_[q, [q.mean(0)]]), np.tile(L @ V(0, 1, 0), (len(q) + 1, 1)), np.c_[np.r_[q, [q.mean(0)]][:, 0] / w + .5, (np.r_[q, [q.mean(0)]][:, 2] + t) / t], np.array([(i, (i + 1) % len(q), len(q)) for i in range(len(q))]))
    fx = np.linspace(-1, 1, (9, 5, 3)[d]); s = np.linspace(0, 1, (9, 6, 4)[d]); prof = cat(np.array([(-.001, .195), (-.018, .2075), (-.045, .205), (-.0625, .188), (-.0735, .150), (-.0785, .100), (-.0775, .070)]), 12); pl = np.r_[0, np.cumsum(np.linalg.norm(np.diff(prof, axis=0), axis=1))]; z_ = np.interp(s * pl[-1], pl, prof[:, 0]); y_ = np.interp(s * pl[-1], pl, prof[:, 1]); X, S_ = np.meshgrid(fx, s); drop = .018 * (1 - X ** 2) * (S_ - .5).clip(0) * 2; P = np.stack([X * (w / 2 * .985) * (1 - .05 * (1 - S_)), y_[:, None] - drop, z_[:, None] + .010 * np.abs(X) ** 3 * sm(S_, .3, .8)], -1); du, dv = np.gradient(P, axis=1), np.gradient(P, axis=0); n = np.cross(du, dv); n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-9); n = n * (1 if n[-1, len(fx) // 2, 2] < 0 else -1); o.put("flap", w, pl[-1], T_(P.reshape(-1, 3)), n.reshape(-1, 3) @ L.T, np.c_[(X.ravel() + 1) / 2, 1 - S_.ravel()], grid(len(fx), len(s)))
    if d < 2:
        e = np.concatenate([P[:, 0], P[-1, 1:], P[::-1, -1][1:]]); c_ = P[len(s) // 2, len(fx) // 2]; k = len(e); e2 = e + V(0, .001, .0035); g = e - c_; g[:, 2] = 0; g /= np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9); l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(e, axis=0), axis=1))]; o.put("flaprim", l[-1], .006, T_(np.r_[e, e2]), np.r_[g, g] @ L.T, np.r_[np.c_[l / l[-1], np.zeros(k)], np.c_[l / l[-1], np.ones(k)]], grid(k, 2))
        for i, x in enumerate((-.062, .062)): j = np.linspace(.30, 1, 7 if d == 0 else 3); zz, yy = np.interp(j * pl[-1], pl, prof[:, 0]), np.interp(j * pl[-1], pl, prof[:, 1]) - .018 * (1 - (x / w * 2) ** 2) * (j - .5).clip(0) * 2; pts = [(x, b, a_ - .0030) for a_, b in zip(zz, yy)] + [(x, yy[-1] - .022, zz[-1] - .002), (x + .002, yy[-1] - .040, zz[-1] + .003)]; tube(o, "tab%d" % i, T_(np.array(pts)), .0016, (6, 4, 3), flat=(1, 6.6), up=L @ V(1, 0, 0), round_=.05, eps=(.0006, .002, .01))
        if d == 0:
            for i, x in enumerate((-.062, .062)): tube(o, "buckle%d" % i, T_(np.array([(x - .0125, .062, -.0835), (x - .0125, .084, -.0840), (x + .0125, .084, -.0840), (x + .0125, .062, -.0835)])), .0016, (6, 4, 3), closed=True, up=(0, 0, 1), n=6, eps=(.0008, .002, .01))
def rack(o, key="Rack"):
    d = o.d; file, box_, cx, cy = CLOTHES[key]; plank(o, "board", .92, .092, .022, .0035, at=(0, .848, 0), nx=(6, 2, 1)[d]); out = V(0, .20, -1); up = .845; A_ = axis(out, (0, 1, 0))
    for i, x in enumerate(PEGS):
        lathe(o, "=peg", [("s", [(1.55, 0), (1.52, .30), (1.15, .55)]), ("s", [(1.15, .55), (.86, 1.4), (.84, 4.4), (.92, 5.4)]), ("s", [(.92, 5.4), (1.28, 5.9), (1.42, 6.6), (1.18, 7.3), (.55, 7.65), (0, 7.7)])], (16, 9, 5), A_, (x, up, -.0215))
    cloth_piece(o, file, box_, (cx, cy, -.022))
    if key == "Rack":
        hat_piece(o, (.185, up + .006, -.094), rot("y", 180) @ rot("z", -13) @ rot("x", 64) @ rot("y", 20))
        r = np.random.default_rng(3); L = [(.366, .30, -.030), (.3655, .55, -.031), (.367, .78, -.038), (.3735, .850, -.052), (.3835, .858, -.058), (.3925, .848, -.052), (.397, .77, -.036), (.399, .60, -.030), (.4005, .415, -.029)]; tube(o, "belt", L, .0017, (6, 4, 3), flat=(1, 9.5), up=(0, 0, 1), round_=.05, eps=(.0008, .003, .012))
        if d < 2: tube(o, "beltbuckle", [(.3830, .400, -.0305), (.3830, .433, -.0305), (.4185, .433, -.0305), (.4185, .400, -.0305)], .0022, (7, 4, 3), closed=True, up=(0, 0, 1), n=8, eps=(.0008, .002, .01))
    else:
        r = np.random.default_rng(6); pts = []; x0 = -.375; n = 14; loops = (6, 6, 3)[d]
        for i in range(loops):
            w_, h_ = .078 + r.uniform(-.010, .012), .150 + r.uniform(-.012, .020); zc = -.034 - .0105 * (i % 3) - .006 * (i // 3); xc = x0 + r.uniform(-.008, .008)
            for a in np.linspace(0, 2 * pi, n, endpoint=False): pts.append((xc + w_ * math.sin(a) * (1 - .30 * math.cos(a)), up + .012 - h_ + h_ * math.cos(a) - .004 * (i % 3), zc - .010 * (.5 + .5 * math.cos(a)) + r.uniform(-.0015, .0015)))
        pts += [(x0 + .03, up - .02, -.066), (x0 + .055, up - .16, -.062), (x0 + .060, up - .40, -.040), (x0 + .052, up - .56, -.033)]; tube(o, "=rope", pts, .0062, (7, 5, 3), up=(0, 0, 1), round_=.3, n=6, eps=(.0009, .004, .014), cut=10)
        wrap = [(x0 + .024 * math.cos(a), up - .085 - .0125 * a / 2 / pi, -.045 + .026 * math.sin(a)) for a in np.linspace(0, 6 * pi, 25)]; tube(o, "wrap", wrap, .0060, (7, 4, 3), up=(0, 1, 0), round_=.2, n=5, eps=(.0010, .004, .012)) if d < 2 else None
        bag(o, (.350, .355, -.026)); B_ = V(.350, .355, -.026); tube(o, "strap", [B_ + V(-.108, .165, -.030), B_ + V(-.090, .260, -.028), B_ + V(-.030, .420, -.030), (.3745, up + .004, -.050), (.3845, up + .010, -.056), (.3925, up + .002, -.050), B_ + V(.075, .400, -.026), B_ + V(.108, .270, -.026), B_ + V(.118, .165, -.030)], .0015, (6, 4, 3), flat=(1, 11), up=(0, 0, 1), round_=.05, eps=(.0009, .003, .012))
    o.done()
FINE["Rack"] = FINE["Rack2"] = (.0004, .002, .007)
# --- map board of the cabin: frame, soft board, papers that stand off and curl, tacks, red string, a pencil on a thread. Wall z = 0, front -Z, middle at 0
SHEETS = dict(map=(.62, .47, -.165, .035, -1.4), photo=(.108, .138, .245, .205, 4.), list=(.122, .196, .425, .165, -3.), paw=(.156, .132, .268, -.045, -4.5), slip=(.118, .066, .448, -.045, 5.), bill=(.128, .176, .345, -.225, 2.5))
def on_sheet(name, u, v, lift=.0): w, h, x, y, a = SHEETS[name]; a = math.radians(a); p, q = (u - .5) * w, (v - .5) * h; return V(x + p * math.cos(a) - q * math.sin(a), y + p * math.sin(a) + q * math.cos(a), -.0140 - lift)
def paper(o, name, n, curls, folds=(), belly=.002, seed=0, base=.0010, back=True):
    """a sheet of paper: curls (corner u, corner v, reach, lift) in metres, folds (axis, place, rise): sharp lines where it was folded"""
    d = o.d; w, h, x, y, a = SHEETS[name]; nx, ny = [max(1, int(round(k * f))) for k, f in zip(n, ((1, 1), (.45, .45), (0, 0))[d])]; us = np.unique(np.r_[np.linspace(0, 1, nx + 1), [p for ax, p, _ in folds if ax == 0 and d < 2]]); vs = np.unique(np.r_[np.linspace(0, 1, ny + 1), [p for ax, p, _ in folds if ax == 1 and d < 2]]); U, Y = np.meshgrid(us, vs); r = np.random.default_rng(seed); ph = r.uniform(0, 6, 4)
    lift = base + belly * (.5 + .5 * np.sin(U * 5 + ph[0]) * np.sin(Y * 4 + ph[1])) * np.minimum(1, 4 * np.minimum(np.minimum(U, 1 - U) + .1, np.minimum(Y, 1 - Y) + .1)); X, Z = (U - .5) * w, (Y - .5) * h
    for ax, p, rise in folds: k = U if ax == 0 else Y; s = w if ax == 0 else h; lift = lift + rise * np.clip(1 - np.abs(k - p) * s / .055, 0, 1)
    if d < 2:
        for cu, cv, reach, up in curls: e = np.hypot((U - cu) * w, (Y - cv) * h); t = np.clip(1 - e / reach, 0, 1) ** 2; lift = lift + up * t; X = X - np.sign(cu - .5) * up * .45 * t ** 1.3; Z = Z - np.sign(cv - .5) * up * .45 * t ** 1.3
    A = math.radians(a); P = np.stack([x + X * math.cos(A) - Z * math.sin(A), y + X * math.sin(A) + Z * math.cos(A), -.0140 - lift], -1); du, dv = np.gradient(P, axis=1), np.gradient(P, axis=0); N = np.cross(dv, du); N /= np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-12); N = np.where(N[..., 2:3] > 0, -N, N); Q = np.c_[U.ravel(), Y.ravel()]; T = grid(len(us), len(vs)); o.put(name, w, h, P.reshape(-1, 3), N.reshape(-1, 3), Q, T)
    if d == 0 and back: o.put("=back", .16, .12, P.reshape(-1, 3) + N.reshape(-1, 3) * -.0002, -N.reshape(-1, 3), Q, T)
def board(o):
    d = o.d; hw, hh, fw, fd = .570, .380, .046, .027; R90 = rot("z", 90)
    plank(o, "frameT", 2 * hw, fw, fd, .004, at=(0, hh - fw / 2, 0), nx=(4, 1, 1)[d]); plank(o, "frameB", 2 * hw, fw, fd, .004, at=(0, -hh + fw / 2, 0), nx=(4, 1, 1)[d])
    for n, x in (("frameL", -1), ("frameR", 1)): plank(o, n, 2 * (hh - fw), fw, fd - .0015, .004, R=R90, at=(x * (hw - fw / 2), 0, 0), nx=(3, 1, 1)[d])
    ix, iy = hw - fw, hh - fw; P = np.array([(-ix, -iy), (ix, -iy), (ix, iy), (-ix, iy)]); o.put("cork", 2 * ix * .55, 2 * iy * .55, np.c_[P, np.full(4, -.0140)], np.tile([0, 0, -1.], (4, 1)), P / [2 * ix, 2 * iy] + .5, np.array([(0, 1, 2), (0, 2, 3)]))
    paper(o, "map", (12, 10), [(0, 0, .16, .020), (1, 0, .13, .014), (1, 1, .06, .005)], folds=[(0, .25, .0022), (0, .5, -.0008), (0, .75, .0026), (1, .5, .0024)], belly=.0022, seed=2); paper(o, "photo", (4, 5), [(1, 0, .06, .007), (0, 0, .05, .004)], belly=.0010, seed=3); paper(o, "list", (4, 7), [(0, 0, .09, .017), (1, 0, .10, .023)], belly=.0014, seed=4); paper(o, "paw", (5, 4), [(1, 1, .05, .006), (0, 0, .06, .009)], belly=.0012, seed=5); paper(o, "slip", (5, 2), [(1, 0, .05, .010)], belly=.0008, seed=6); paper(o, "bill", (4, 6), [(1, 1, .05, .008), (0, 0, .09, .015)], folds=[(1, .36, .0030), (1, .68, -.0004)], belly=.0010, seed=7)
    tacks = [("map", .02, .97, 0), ("map", .98, .965, 0), ("map", .5, .985, 0), ("map", .02, .52, 0), ("photo", .5, .945, 0), ("list", .5, .965, 0), ("paw", .08, .90, 0), ("slip", .10, .72, 0), ("bill", .48, .965, 0)]; F = axis((0, 0, -1), (0, 1, 0)); marks = dict(a=("photo", .50, .085), b=("map", .655, .585), c=("map", .300, .760), e=("paw", .52, .92), f=("map", .455, .235))
    for n, u, v, _ in tacks:
        if d < 2: p = on_sheet(n, u, v, .0024); lathe(o, "=tack", [("s", [(.56, 0), (.555, .05), (.44, .16), (.24, .22), (0, .235)])], (12, 7, 5), F, p, eps=[.0001, .0004, .001])
    if d < 2:
        for n, u, v in marks.values(): p = on_sheet(n, u, v, .0024); lathe(o, "=pin", [("l", [(.07, 0), (.07, .62)]), ("s", [(.12, .60), (.30, .72), (.36, .95), (.27, 1.2), (0, 1.30)])], (10, 6, 4), axis(V(.12, -.22, -1), (0, 1, 0)), p, eps=[.0001, .0005, .001])
        at = {k: on_sheet(*m, .0024 + .0062) + V(.0007, -.0013, 0) for k, m in marks.items()}
        for i, (p, q, sag) in enumerate((("a", "b", .006), ("b", "c", .003), ("b", "e", .012), ("b", "f", .004))): g = [at[p] * (1 - t) + at[q] * t + V(0, -sag * 4 * t * (1 - t), 0) for t in (0, .25, .5, .75, 1)]; tube(o, "string%d" % i, g, .00115, (5, 3, 3), eps=(.0004, .003, .01), n=6, round_=.2, w=.0080)
        if d == 0:
            for k, p in at.items(): tube(o, "=loop", [p + V(.0021 * math.cos(a), .0021 * math.sin(a), -.0012 + .0008 * math.sin(a * .5)) for a in np.linspace(0, 2 * pi, 7)[:-1]], .0011, 4, closed=True, up=(0, 0, 1), n=2, eps=(.0002, .002, .01), w=.0080)
        tube(o, "tail", [at["f"], at["f"] + V(.004, -.016, .0010), at["f"] + V(-.003, -.036, .0042), at["f"] + V(.004, -.058, .0052)], .00115, (5, 3, 3), eps=(.0004, .003, .01), n=6, round_=.2, w=.0080)
    x0 = -.503; tube(o, "thread", [(x0, .318, -.0175), (x0 + .004, .309, -.0175), (x0 + .001, .22, -.0160), (x0 - .001, .135, -.0170)], .0007, (4, 3, 3), eps=(.0004, .003, .01), n=6, round_=.2, w=.006) if d < 2 else None
    if d < 2: lathe(o, "=tack", [("s", [(.56, 0), (.555, .05), (.44, .16), (.24, .22), (0, .235)])], (12, 7, 5), F, (x0, .318, -.0140), eps=[.0001, .0004, .001])
    lathe(o, "pencil", [("l", [(.0, 0), (.06, .10), (.36, 1.55)]), ("l", [(.36, 1.55), (.36, 9.0)]), ("l", [(.36, 9.0), (0, 9.0)])], (6, 6, 3), rot("z", -1.2), (x0 - .0008, .046, -.0185), eps=[.0001, .0004, .001])
    o.done()
FINE["Board"] = (.0004, .002, .007)
# --- shelves with what is left of a household: jars, tins, an enamel mug, a crock, a bowl. Shelf (iron brackets) and Shelf2 (sawn brackets) hang on the wall z = 0; Pantry and Pantry2 stand in a cabinet, y = 0
def plate(o, part, lx, ly, lz, c, R, at, nx=1, k=1.):
    """a board with a smaller place on the sheet"""
    n = len(o.cells); plank(o, part, lx, ly, lz, c, R, at, nx)
    if o.first and part in o.cells and len(o.cells) > n: w, h = o.cells[part]; o.cells[part] = (w * k, h * k)
def normals_of(P, closed=True):
    q = np.concatenate([P[:, -2:-1], P, P[:, 1:2]], 1) if closed else P; du = np.gradient(q, axis=1); du = du[:, 1:-1] if closed else du; n = np.cross(du, np.gradient(P, axis=0)); return n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-12)
def jar(o, name, at, r, h, neck=.76, cap="tin", seed=0, turn=0.):
    """glass jar; cap: tin, cloth tied down, or paper"""
    d = o.d; R_, H_ = r * 100, h * 100; e = [.0002, .0009, .0030]; seg = (28, 14, 8); at = V(*at)
    lathe(o, name + "glass", [("s", [(.84 * R_, 0), (.955 * R_, .22), (R_, .85)]), ("s", [(R_, .85), (R_, H_ * .50), (R_, H_ * .705), (.968 * R_, H_ * .775), (.875 * R_, H_ * .832), ((neck + .02) * R_, H_ * .868), ((neck - .005) * R_, H_ * .905)])], seg, at=at, turn=turn, eps=e)
    if cap == "tin": lathe(o, name + "cap", [("s", [((neck + .015) * R_, H_ * .893), ((neck + .052) * R_, H_ * .902), ((neck + .050) * R_, H_ * .972), ((neck + .010) * R_, H_ * .997)]), ("s", [((neck + .010) * R_, H_ * .997), ((neck - .075) * R_, H_ * .986), (0, H_ * .988)])], seg, at=at, turn=turn, eps=e)
    else:
        n = (32, 14, 8)[d]; a = np.linspace(0, 2 * pi, n + 1); g = np.random.default_rng(seed); k = int(g.integers(8, 11)); ph = g.uniform(0, 6, 3); wav = np.sin(k * a + ph[0]) * .75 + .35 * np.sin((k // 2) * a + ph[1]) + .20 * np.sin(2 * a + ph[2]); rows = [(.02, 1.002, 0), (neck * .55, 1.0, 0), (neck * .93, .990, .002), (neck + .045, .962, .008), (neck + .022, .908, .010), (neck + .085, .878, .035), (neck + .175, .842, .072), (neck + .215, .806, .100)]; rows = rows if d == 0 else [rows[i] for i in ((0, 2, 4, 6, 7), (0, 3, 7))[d - 1]]
        P = np.stack([np.c_[r * (q + w * wav) * np.cos(a), np.full(n + 1, h * y) - (.010 * r * wav * (w > .03)), r * (q + w * wav) * np.sin(a)] for q, y, w in rows]); N = normals_of(P); N = N * np.sign((N[-1] * P[-1] * [1, 0, 1]).sum()); N[0] = V(0, 1, 0); loft(o, name + "cloth", P + at, N)
        if d < 2: tube(o, name + "tie", [at + V(r * (neck + .040) * math.cos(b), h * .908 + .0006 * math.sin(3 * b), r * (neck + .040) * math.sin(b)) for b in np.linspace(0, 2 * pi, 13)[:-1]], .0011, (5, 3, 3), closed=True, up=(0, 1, 0), n=2, eps=(.0004, .002, .01), w=.006)
def tincan(o, name, at, r, h, R=np.eye(3), turn=0., dent=0.):
    R_, H_ = r * 100, h * 100; s0 = o.k; lathe(o, name, [("s", [(.955 * R_, .10), (1.012 * R_, .03), (1.030 * R_, .16), (1.0 * R_, .34)]), ("l", [(R_, .34), (R_, H_ - .34)]), ("s", [(R_, H_ - .34), (1.030 * R_, H_ - .20), (1.030 * R_, H_ - .06), (.985 * R_, H_), (.945 * R_, H_ - .08)]), ("l", [(.945 * R_, H_ - .08), (.940 * R_, H_ - .30)]), ("l", [(.940 * R_, H_ - .30), (0, H_ - .30)])], (26, 13, 8), R, at, turn=turn, eps=[.00015, .0008, .003])
def mug(o, name, at, r, h, turn=0., seed=0):
    """turn: where the handle points, degrees, 0 = +x, 90 = towards the viewer (-z)"""
    d = o.d; R_, H_ = r * 100, h * 100; at = V(*at); lathe(o, name, [("s", [(.80 * R_, 0), (.90 * R_, .12), (.955 * R_, .55), (.985 * R_, 1.8), (R_, H_ - .5), (R_ * 1.004, H_ - .25)]), ("s", [(R_ * 1.004, H_ - .25), (1.050 * R_, H_ - .16), (1.052 * R_, H_ - .02), (1.0 * R_, H_), (.965 * R_, H_ - .12)]), ("s", [(.965 * R_, H_ - .12), (.960 * R_, H_ * .5), (.93 * R_, .75), (.80 * R_, .30)]), ("l", [(.80 * R_, .30), (0, .26)])], (28, 14, 8), at=at, turn=pi / 2, eps=[.0002, .0009, .0030])
    b = math.radians(-turn); e = V(math.cos(b), 0, math.sin(b)); q = [(.985, .84), (1.18, .885), (1.46, .80), (1.55, .60), (1.40, .36), (1.16, .215), (.975, .165)]; tube(o, name + "grip", [at + e * r * u + V(0, h * v, 0) for u, v in q], (.0026, .0027, .0029, .0029, .0028, .0027, .0025), (9, 5, 3), flat=(2.3, 1), up=e, round_=.3, eps=(.0004, .0016, .006))
def model(o, part, key, at, side, scale=1., turn=0., tilt=np.eye(3), mid=True):
    """a model of the library, made small by lib/pick.py; its own picture lies on the sheet as a square"""
    global PICK
    PICK = PICK or dict(np.load(W + "scene/pick.npz")); p, n, u = (PICK["%s|%d|%s" % (key, o.d, c)].reshape(-1, m).astype(float) for c, m in (("p", 3), ("n", 3), ("u", 2))); f = np.floor(u.reshape(-1, 3, 2).mean(1) + 1e-6); u = u - np.repeat(f, 3, 0); g = PICK[key + "|0|p"].reshape(-1, 3); lo, hi = g.min(0), g.max(0); c = V((lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2) if mid else V(0, 0, 0); r = rot("y", turn) @ tilt; q, i = np.unique(np.round(np.c_[p, n, u], 5), axis=0, return_inverse=True); o.put(part, side, side, ((q[:, :3] - c) * scale) @ r.T + V(*at), q[:, 3:6] @ r.T, q[:, 6:], i.reshape(-1, 3))
PICK = None
def boxtin(o, name, at, w, d_, h, turn=0., c=.010):
    """square tin with a slipped-on lid"""
    d = o.d; m = (6, 3, 1)[d]; ang = np.concatenate([np.linspace(0, pi / 2, m) + i * pi / 2 for i in range(4)] if m > 1 else [np.array([pi / 4 + i * pi / 2]) for i in range(4)]); ang = np.r_[ang, ang[:1] + 2 * pi]; quad = np.r_[np.repeat(np.arange(4), m), 0]; sx, sz = V(1, -1, -1, 1)[quad], V(1, 1, -1, -1)[quad]; cc = c if m > 1 else 0.; ring = lambda y, e: np.c_[sx * (w / 2 - cc) + (cc + e) * (np.cos(ang) if m > 1 else sx), np.full(len(ang), y), sz * (d_ / 2 - cc) + (cc + e) * (np.sin(ang) if m > 1 else sz)]
    nn = np.c_[np.cos(ang), 0 * ang, np.sin(ang)]; r = rot("y", turn); T_ = lambda P: P @ r.T + V(*at); body = [ring(0, -.0012), ring(.0016, 0), ring(h * .80, 0)]; bn = [nn * [1, 0, 1] + [0, -.8, 0], nn, nn]; lid = [ring(h * .795, .0004), ring(h * .797, .0011), ring(h - .0022, .0011), ring(h - .0004, -.0004), ring(h - .0007, -.0030), ring(h - .0016, -.0042)]; ln = [nn + [0, -1.2, 0], nn, nn, nn * .5 + [0, 1, 0], nn * -.2 + [0, 1, 0], [0, 1, 0] + 0 * nn]
    if d: lid, ln = [lid[1], lid[2], lid[3]], [ln[1], ln[2], ln[3]]
    loft(o, name + "body", T_(np.stack(body)), np.stack(bn) @ r.T); loft(o, name + "lid", T_(np.stack(lid)), np.stack(ln) @ r.T); q = lid[-1][:-1]; k = len(q); o.put(name + "top", w, d_, T_(np.r_[q, [q.mean(0)]]), np.tile([0, 1., 0], (k + 1, 1)), np.r_[q, [q.mean(0)]][:, [0, 2]] / [w * 1.02, d_ * 1.02] + .5, np.array([(i, (i + 1) % k, k) for i in range(k)]))
def bottle(o, name, at, r, h): R_, H_ = r * 100, h * 100; lathe(o, name, [("s", [(.86 * R_, 0), (.97 * R_, .22), (R_, .8)]), ("s", [(R_, .8), (R_, H_ * .35), (R_, H_ * .56), (.93 * R_, H_ * .625), (.62 * R_, H_ * .705), (.42 * R_, H_ * .765), (.37 * R_, H_ * .84), (.36 * R_, H_ * .90)]), ("s", [(.36 * R_, H_ * .90), (.45 * R_, H_ * .908), (.45 * R_, H_ * .938), (.35 * R_, H_ * .946)]), ("l", [(.29 * R_, H_ * .946), (.31 * R_, H_ * .998), (0, H_)])], (22, 11, 7), at=at, eps=[.0002, .0009, .003])
def pot(o, name, at, r, h, turn=0.):
    """enamel pot with a lid"""
    d = o.d; R_, H_ = r * 100, h * 100; at = V(*at); seg = (32, 16, 9); lathe(o, name, [("s", [(.84 * R_, 0), (.93 * R_, .16), (.985 * R_, .9), (R_, 2.4), (R_, H_ * .74 - .3)]), ("s", [(R_, H_ * .74 - .3), (1.035 * R_, H_ * .74 - .22), (1.038 * R_, H_ * .74), (.99 * R_, H_ * .74 + .06)])], seg, at=at, eps=[.0002, .001, .003]); lathe(o, name + "lid", [("s", [(.985 * R_, H_ * .74 + .02), (1.0 * R_, H_ * .74 + .12), (.97 * R_, H_ * .74 + .24)]), ("s", [(.97 * R_, H_ * .74 + .24), (.80 * R_, H_ * .80), (.48 * R_, H_ * .862), (.13 * R_, H_ * .885)]), ("s", [(.13 * R_, H_ * .885), (.10 * R_, H_ * .91), (.17 * R_, H_ * .945), (.19 * R_, H_ * .975), (.12 * R_, H_ * .997), (0, H_)])], seg, at=at, eps=[.0002, .001, .003])
    for i, s_ in enumerate((-1, 1)): e = V(math.cos(math.radians(turn)), 0, math.sin(math.radians(turn))) * s_; f = V(-e[2], 0, e[0]); tube(o, name + "ear%d" % i, [at + e * r * u + f * r * v + V(0, h * y, 0) for u, v, y in ((.975, -.30, .590), (1.13, -.29, .605), (1.24, -.17, .618), (1.27, 0, .622), (1.24, .17, .618), (1.13, .29, .605), (.975, .30, .590))], .0034, (8, 5, 3), flat=(1.5, 1), up=(0, 1, 0), eps=(.0004, .0016, .006))
def candle(o, name, at, r, h): lathe(o, name, [("s", [(3.9, .35), (4.25, .75), (4.45, .92), (4.35, 1.0), (3.6, .62), (2.3, .42), (r * 135, .40)]), ("s", [(r * 135, .40), (r * 108, .75), (r * 100, 1.5), (r * 101, h * 100 - .5), (r * 104, h * 100 - .15), (r * 92, h * 100), (r * 62, h * 100 - .28), (r * 16, h * 100 - .36)]), ("s", [(r * 16, h * 100 - .36), (.10, h * 100 - .1), (.11, h * 100 + .7), (0, h * 100 + .75)])], (20, 10, 6), at=at, eps=[.0002, .0009, .003])
LARDER = dict(                                                # what stands where: jars (x, z, r, h, neck, cap), and the rest
    Shelf=dict(jars=dict(a=(-.492, -.118, .0495, .172, .74, "tin"), b=(-.386, -.158, .0405, .116, .80, "cloth"), c=(.182, -.112, .0480, .166, .74, "tin")), crock=(-.228, -.120), tins=dict(t=(-.066, -.108, .0375, .108, 0), u=(-.068, -.105, .0385, .056, 1)), mug=(.058, -.162, .0430, .082, 40), bowl=(.352, -.128), rusty=(.505, -.108)),
    Shelf2=dict(pot=(-.455, -.128), jars=dict(a=(-.296, -.105, .0480, .166, .74, "cloth"), b=(-.196, -.160, .0400, .112, .80, "tin"), c=(.352, -.108, .0495, .172, .74, "tin")), box=(-.082, -.108, .100, .078, .128, 8), candle=(.040, -.170), bottle=(.136, -.096), mug=(.243, -.160, .0420, .078, 140), lying=(.488, -.128)),
    Pantry=dict(jars=dict(a=(-.216, .001, .0600, .238, .70, "tin"), b=(-.098, .010, .0465, .164, .74, "tin"), c=(.000, -.016, .0400, .114, .80, "cloth")), tins=dict(t=(.099, .010, .0375, .108, 0), u=(.0975, .0125, .0385, .056, 1)), mug=(.214, -.004, .0420, .080, 28)),
    Pantry2=dict(box=(-.226, .004, .098, .084, .150, -5), bottle=(-.124, .020), jars=dict(a=(-.030, .006, .0480, .166, .74, "cloth"), b=(.236, .000, .0400, .114, .80, "tin")), crock=(.108, .000)))
def larder(o, key):
    d = o.d; S_ = LARDER[key]; hang = key.startswith("Shelf"); top = .030 if hang else .0016; Y = lambda x, z, y=0.: (x, top + y, z)
    if hang:
        plate(o, "boardT", 1.16, .250, .011, .0035, rot("x", 90), (0, .019, -.127), nx=(4, 2, 1)[d], k=.75); plate(o, "boardB", 1.16, .250, .011, .003, rot("x", -90), (0, .019, -.127), nx=(4, 2, 1)[d], k=.42)
        for i, x in enumerate((-.405, .405)):
            if key == "Shelf":                                # iron: two legs and a stay
                plate(o, "ironV%d" % i, .026, .196, .004, .0008, np.eye(3), (x, -.092, .0), k=1.); plate(o, "ironH%d" % i, .026, .214, .0045, .0008, rot("x", -90), (x, .0085, -.111), k=1.); tube(o, "stay%d" % i, [(x, -.176, -.003), (x, -.150, -.020), (x, -.095, -.080), (x, -.030, -.158), (x, -.004, -.192), (x, .0025, -.206)], .0022, (6, 4, 4), flat=(1, 4.6), up=(1, 0, 0), round_=.1, eps=(.0006, .003, .01))
                if d == 0: [lathe(o, "=screw", [("s", [(.46, 0), (.40, .10), (.22, .17), (0, .19)])], (8, 6, 4), axis((0, 0, -1), (0, 1, 0)), (x, y, -.004)) for y in (-.030, -.158)]
            else:                                             # wood: sawn with a curve
                q = np.array([(-.002, .008), (-.232, .008), (-.232, -.014)] + [(-.225 + .197 * t - .012 * math.sin(3.6 * pi * t) * (1 - t), -.016 - .150 * t ** 1.7 - .012 * math.sin(2 * pi * t)) for t in np.linspace(.04, 1, (15, 7, 3)[d])] + [(-.026, -.196), (-.002, -.196)]); slab(o, "arm%d" % i, q, .022, np.array([(0, 0, 1.), (0, 1, 0), (1, 0, 0)]), (x, 0, 0))
        if key == "Shelf": mug(o, "hung", (.215, -.098, -.148), .0400, .072, turn=-58); tube(o, "nail", [(.2535, .010, -.1935), (.2535, -.012, -.1935), (.2525, -.0205, -.1965), (.2515, -.0190, -.2010)], .0015, (6, 4, 3), eps=(.0004, .002, .01)) if d < 2 else None
    else:                                                     # an old oilcloth under the things
        n = ((13, 4), (6, 2), (1, 1))[d]; X, Z = np.meshgrid(np.linspace(-.283, .283, n[0] + 1), np.linspace(-.064, .064, n[1] + 1)); e = .0013 + .0012 * (np.abs(X) > .27) * (.5 + .5 * np.sin(Z * 60)) * (d < 2); P = np.stack([X, e, Z], -1); o.put("cloth_", .566 * .6, .128 * .6, P.reshape(-1, 3), np.tile([0, 1., 0], (P.size // 3, 1)), np.c_[X.ravel() / .566 + .5, Z.ravel() / .128 + .5], grid(n[0] + 1, n[1] + 1))
    for n, (x, z, r, h, neck, cap) in S_["jars"].items(): jar(o, "jar%s_" % n, Y(x, z), r, h, neck, cap, seed=ord(n) + len(key))
    for n, (x, z, r, h, up) in S_.get("tins", {}).items(): tincan(o, "tin%s" % n, Y(x, z, .1085 if up else 0), r, h, turn=.4 * ord(n))
    if "lying" in S_: x, z = S_["lying"]; tincan(o, "tint", Y(x - .054, z, .0388), .0375, .108, rot("y", 12) @ rot("z", -90), turn=2.2)
    if "mug" in S_: x, z, r, h, t = S_["mug"]; mug(o, "mug", Y(x, z), r, h, t)
    if "crock" in S_: x, z = S_["crock"]; model(o, "crock", "ceramic_pot", Y(x, z), .26, *CROCK[hang], turn=0)
    if "bowl" in S_: x, z = S_["bowl"]; model(o, "bowl", "wooden_bowl_01", Y(x, z), .24, BOWL, turn=15); [model(o, "=onion", "yellow_onion", Y(x + a, z + c, .0135 + b), .11, .80, turn=t, tilt=rot("x", 40 * i)) for i, (a, b, c, t) in enumerate(((-.030, 0, .004, 20), (.030, .002, -.010, 130), (.004, .003, .034, 250)))] if d < 2 else None
    if "rusty" in S_: x, z = S_["rusty"]; model(o, "rusty", "can_rusted", Y(x, z), .26, RUSTY, turn=70)
    if "pot" in S_: x, z = S_["pot"]; pot(o, "pot", Y(x, z), .0860, .150, turn=6)
    if "box" in S_: x, z, w, q, h, t = S_["box"]; boxtin(o, "box", Y(x, z), w, q, h, t)
    if "bottle" in S_: x, z = S_["bottle"]; bottle(o, "bottle", Y(x, z), .0350, .188 if hang else .238)
    if "candle" in S_: x, z = S_["candle"]; candle(o, "candle", Y(x, z), .0120, .046)
    o.done()
CROCK, BOWL, RUSTY = {True: (.312,), False: (.25,)}, .62, .70      # real sizes: ceramic_pot .656 x .372 x .502, wooden_bowl_01 .313, can_rusted .125 x .151, yellow_onion .072
for k_ in ("Shelf", "Shelf2", "Pantry", "Pantry2"): FINE[k_] = (.0003, .0014, .005)
MAKE = dict(Samovar=samovar, Candlestick=candlestick, Violin=violin, Boots=boots, Can=can, Reel=reel, Reel2=lambda o: reel(o, "Reel2"), Jerry=jerry, Jerry2=lambda o: jerry(o, "Jerry2"), Rack=rack, Rack2=lambda o: rack(o, "Rack2"), Board=board, Shelf=lambda o: larder(o, "Shelf"), Shelf2=lambda o: larder(o, "Shelf2"), Pantry=lambda o: larder(o, "Pantry"), Pantry2=lambda o: larder(o, "Pantry2"))
if __name__ == "__main__":
    for name in sys.argv[1:] or MAKE:
        tiers = []; cells = None; EPS[:] = FINE[name]
        for d in range(3): o = Obj(d, cells); MAKE[name](o); cells = o.cells; tiers.append(o)
        ppm, at = room(cells); names = list(cells); C = np.array([at[n] for n in names], float); out = {}
        for d, o in enumerate(tiers):
            part = np.zeros(len(o.P), int); part[o.T.ravel()] = np.repeat(o.A, 3); c = C[part]; Q = np.c_[(c[:, 0] + .5 + o.Q[:, 0] * (c[:, 2] - 1)) / 2048, 1 - (c[:, 1] + .5 + (1 - o.Q[:, 1]) * (c[:, 3] - 1)) / 2048]; out.update({"P%d" % d: o.P, "N%d" % d: o.N, "Q%d" % d: Q, "T%d" % d: o.T, "A%d" % d: o.A}); used = np.unique(o.T); lo, hi = o.P[used].min(0), o.P[used].max(0); print("%s tier %d: %d triangles, %d points, size %s cm, from %s" % (name, d, len(o.T), len(used), ((hi - lo) * 100).round(1), (lo * 100).round(1)), "normal agrees %.4f" % ((np.cross(o.P[o.T[:, 1]] - o.P[o.T[:, 0]], o.P[o.T[:, 2]] - o.P[o.T[:, 0]]) * o.N[o.T].sum(1)).sum(1) > 0).mean())
        out.update(one=getattr(tiers[0], "one", 0)); np.savez(W + "scene/find_%s.npz" % name, **out); json.dump(dict(ppm=ppm, rest=list(map(float, REST)) if name == "Violin" else None, chart=getattr(tiers[0], "chart", None), cells={n: list(map(int, at[n])) for n in names}), open(W + "scene/find_%s.json" % name, "w")); print("   sheet: %.0f texels per metre at 2048, %.0f %% used" % (ppm, 100 * sum(w * h for _, _, w, h in at.values()) / 2048 ** 2))
