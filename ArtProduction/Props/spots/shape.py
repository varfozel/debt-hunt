"""Small shapes made of triangles, each corner with its place on the sheet. Unity's numbers: x to the right, y up, z ahead, meters.
A Shape has up to three tiers; every function gets the numbers of all tiers at once."""
import numpy as np
from sheet import uv, R as PIECES
rad = np.radians
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def turn(yaw=0, pitch=0, roll=0):
    """a matrix like Quaternion.Euler(pitch, yaw, roll) of Unity; for columns of numbers: M @ v"""
    y, p, r = rad(yaw), rad(pitch), rad(roll); Y = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]]); X = np.array([[1, 0, 0], [0, np.cos(p), -np.sin(p)], [0, np.sin(p), np.cos(p)]]); Z = np.array([[np.cos(r), -np.sin(r), 0], [np.sin(r), np.cos(r), 0], [0, 0, 1]]); return Y @ X @ Z


class Shape:
    def __init__(s, name, mat="DH_SPOT", seed=1): s.name, s.mat, s.t, s.g = name, mat, [[], [], []], np.random.default_rng(seed)
    def add(s, k, P, N, T):
        P, N, T = (np.asarray(x, float) for x in (P, N, T)); P, N, T = P.reshape(-1, 3, 3), N.reshape(-1, 3, 3), T.reshape(-1, 3, 2); big = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-9; s.t[k].append((P[big], N[big], T[big]))
    def net(s, k, P, T, N=None, flip=False, both=False):
        """a net of corners, rows and columns"""
        P, T = np.asarray(P, float), np.asarray(T, float); N = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))) * (-1 if flip else 1) if N is None else np.broadcast_to(N, P.shape); q = lambda A: np.stack([A[:-1, :-1], A[1:, :-1], A[1:, 1:], A[:-1, :-1], A[1:, 1:], A[:-1, 1:]], 2).reshape(-1, 3, A.shape[-1]); s.add(k, q(P), q(N), q(T))
        if both: s.add(k, q(P), -q(N), q(T))
    def fan(s, k, mid, ring, n, tm, tr):
        ring, tr = np.asarray(ring, float), np.asarray(tr, float); m = len(ring) - 1; s.add(k, [(mid, ring[i], ring[i + 1]) for i in range(m)], [(n, n, n)] * m, [(tm, tr[i], tr[i + 1]) for i in range(m)])
    def moved(s, M, at=(0, 0, 0)):
        """everything so far, turned and moved"""
        for t in s.t: t[:] = [(P @ M.T + np.array(at, float), N @ M.T, T) for P, N, T in t]
        return s
    def join(s, o, M=np.eye(3), at=(0, 0, 0), tiers=(0, 1, 2)):
        for k in tiers: s.t[k] += [(P @ M.T + np.array(at, float), N @ M.T, T) for P, N, T in o.t[k]]
        return s
    def tris(s): return [sum(len(P) for P, _, _ in t) for t in s.t]


def frame(path):
    """directions across a path, without twist"""
    path = np.asarray(path, float); d = unit(np.gradient(path, axis=0)); e = np.zeros_like(path); a = np.cross(d[0], [0, 1, 0]) if abs(d[0][1]) < .9 else np.cross(d[0], [1, 0, 0]); e[0] = unit(a)
    for i in range(1, len(path)): v = e[i - 1] - d[i] * (e[i - 1] @ d[i]); e[i] = unit(v)
    return d, e, np.cross(d, e)


def tube(s, path, r, piece, sides=(8, 5, 3), every=(1, 2, 4), span=None, around=1.0, ends=None, shift=0.0, tiers=(0, 1, 2)):
    """along a path; ends: which pieces of the sheet close it"""
    path = np.asarray(path, float); r = np.broadcast_to(np.asarray(r, float), len(path)); run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; long = PIECES[piece][4] if span is None else span; d, e, f = frame(path)
    for k in tiers:
        keep = np.unique(np.r_[np.arange(0, len(path), every[k]), len(path) - 1]); a = np.linspace(0, 2 * np.pi, sides[k] + 1); c = np.cos(a)[None, :, None] * e[keep, None] + np.sin(a)[None, :, None] * f[keep, None]; grow = 1 / np.cos(np.pi / sides[k]) ** .5; P = path[keep, None] + c * r[keep, None, None] * grow
        i = 0
        while i < len(keep) - 1:                                                                                                                           # a long rope begins again at the start of its piece
            j = i + 1
            while j < len(keep) - 1 and run[keep[j + 1]] - run[keep[i]] <= long: j += 1
            u = np.clip((run[keep[i:j + 1]] - run[keep[i]]) / long, 0, 1); u = u if span is None else u; T = uv(piece, np.broadcast_to(u[:, None], (j + 1 - i, len(a))), np.broadcast_to((a / (2 * np.pi) * around + shift) % 1.0001, (j + 1 - i, len(a)))); s.net(k, P[i:j + 1], T, c[i:j + 1]); i = j
        if ends:
            for q, sg, name in ((0, -1, ends[0]), (-1, 1, ends[1])):
                if name: t = uv(name, .5 + .46 * np.cos(a), .5 + .46 * np.sin(a)); s.fan(k, path[keep[q]], P[q], d[keep[q]] * sg, uv(name, .5, .5), t)
    return s


def log(s, a, b, ra, rb, bark="spruce", ends=(0, 2), sides=(14, 8, 5), rings=(7, 4, 2), bend=(.02, .01), lumps=.05, tiers=(0, 1, 2), cut=.10, shift=0.0):
    """a round log from a to b with its bark and both saw cuts"""
    a, b, g = np.array(a, float), np.array(b, float), s.g; d = unit(b - a); e = unit(np.cross(d, [0, 1, 0]) if abs(d[1]) < .9 else np.cross(d, [1, 0, 0])); f = np.cross(d, e); w = [(k, g.uniform(.3, 1) * lumps / k, g.uniform(0, 6.3), g.uniform(-4, 4)) for k in (2, 3, 1, 4)]; L = np.linalg.norm(b - a); off, tilt = g.uniform(0, max(1e-3, 1 - L / 1.2)) if L < 1.2 else 0, [g.uniform(-cut, cut, 2) for _ in range(2)]
    def ring(q, an, full=1.0): mid = a + (b - a) * q[:, None] + np.sin(np.pi * q)[:, None] * (e * bend[0] + f * bend[1]); r = (ra + (rb - ra) * q)[:, None] * full; rr = r * (1 + sum(m * np.sin(k * an[None] + p + z * q[:, None] * L) for k, m, p, z in w)); return mid, rr
    for k in tiers:
        times = max(1, round(L / 1.2)); an = np.linspace(0, 2 * np.pi, sides[k] + 1); q = np.linspace(0, 1, times * max(1, round((rings[k] - 1) / times)) + 1); mid, r = ring(q, an, 1 / np.cos(np.pi / sides[k]) ** .5); c = np.cos(an)[None, :, None] * e + np.sin(an)[None, :, None] * f; P = mid[:, None] + c * r[..., None]
        for j, sg in ((0, 0), (-1, 1)): P[j] += d * ((np.cos(an) * tilt[sg][0] + np.sin(an) * tilt[sg][1]) * r[j])[:, None]
        u = off + q * min(1, L / 1.2) if times == 1 else 1 - np.abs((q * times) % 2 - 1); s.net(k, P, uv(bark, np.broadcast_to(u[:, None], P.shape[:2]), np.broadcast_to((an / (2 * np.pi) * .98 + shift) % 1.0001, P.shape[:2])), None, flip=bool((np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)) * c).sum(-1).mean() < 0))
        for j, sg, z in ((0, -1, ends[0]), (-1, 1, ends[1])): t = uv(f"end{z}", .5 + .46 * np.cos(an), .5 + .46 * np.sin(an)); m = P[j][:-1].mean(0); n = unit(np.cross(P[j][len(an) // 3] - P[j][0], P[j][2 * len(an) // 3] - P[j][0])); n = n * np.sign(n @ d) * sg; s.fan(k, m, P[j], n, uv(f"end{z}", .5, .5), t)
    return s


def wedge(s, a, b, r, open_=90, facing=None, bark="spruce", pale="split", ends=(0, 1), arc=(4, 2, 1), rough=.05, tiers=(0, 1, 2), heart=.0):
    """a piece of split firewood from a to b: bark outside, two pale faces that meet at the heart. facing: the direction of the bark"""
    a, b, g = np.array(a, float), np.array(b, float), s.g; d = unit(b - a); f = unit(np.cross(d, g.normal(size=3))) if facing is None else np.asarray(facing, float); f = unit(f - d * (f @ d)); e = np.cross(d, f); L = np.linalg.norm(b - a); off, row, row2, turn0 = g.uniform(0, max(1e-3, 1 - L / 1.2)), g.uniform(0, .5), g.uniform(0, .5), g.uniform(0, 360); jit = g.uniform(-rough, rough, (3, 8)); wide = min(1, rad(open_) * r / PIECES[bark][5]); v0 = g.uniform(0, max(1e-3, 1 - wide))
    for k in tiers:
        an = rad(np.linspace(-open_ / 2, open_ / 2, arc[k] + 1)); qs = np.array([0, .5, 1]) if k == 0 else np.array([0, 1.]); grow = 1 if k == 0 else 1.03; u = off + qs * min(1, L / 1.2); rows = []
        for q in qs: j = jit[int(q * 2)]; m = a + (b - a) * q + (f * j[0] + e * j[1]) * r * (.6 if q == .5 else .3); apex = m - f * r * heart; rows.append((apex, [m + (np.cos(x) * f + np.sin(x) * e) * r * grow * (1 + .5 * j[2 + i % 6]) for i, x in enumerate(an)]))
        arcs = np.array([w for _, w in rows]); mids = np.array([m for m, _ in rows]); s.net(k, arcs, uv(bark, np.broadcast_to(u[:, None], arcs.shape[:2]), np.broadcast_to(v0 + np.linspace(0, wide, len(an)), arcs.shape[:2])), unit(arcs - mids[:, None]))
        for side, n, rr in ((0, -np.cos(rad(open_ / 2)) * e - np.sin(rad(open_ / 2)) * f, row), (-1, np.cos(rad(open_ / 2)) * e - np.sin(rad(open_ / 2)) * f, row2)):
            P = np.stack([mids, arcs[:, side]], 1); h = r / PIECES[pale][5]; s.net(k, P, uv(pale, np.broadcast_to(u[:, None], P.shape[:2]), np.broadcast_to([rr, min(1, rr + h)], P.shape[:2])), np.broadcast_to(unit(n), P.shape))
        for j, sg, z in ((0, -1, ends[0]), (-1, 1, ends[1])): x = an + rad(turn0); t = uv(f"end{z}", .5 + .46 * np.cos(x), .5 + .46 * np.sin(x)); s.fan(k, mids[j], arcs[j], d * sg, uv(f"end{z}", .5, .5), t)
    return s


def board(s, at, size, M=np.eye(3), piece="gray", end=None, c=.004, tiers=(0, 1, 2), row=None):
    """a sawn board or beam: its long side is x; the edges are broken. In tiers 1 and 2 without"""
    size, at, g = np.array(size, float) / 2, np.array(at, float), s.g; L, W = PIECES[piece][4:]; ax = np.argsort(-size); long = ax[0]; L = max(L, 2 * size[long]); o = g.uniform(0, max(1e-3, 1 - 2 * size[long] / L)); lanes = g.uniform(0, .7, 6) if row is None else np.full(6, row)
    def place(p, n):
        """where a corner lies on the sheet: along the wood and across it"""
        k = int(np.abs(n).argmax()); cross = [i for i in range(3) if i not in (k, long)] if k != long else [i for i in range(3) if i != long]; lane = lanes[k * 2 + (n[k] > 0)]
        if k == long: return uv(piece, np.clip(o + .02 + (p[cross[0]] + size[cross[0]]) / L * .3, 0, 1), np.clip(lane + (p[cross[1]] + size[cross[1]]) / W, 0, 1))
        return uv(piece, np.clip(o + (p[long] + size[long]) / L, 0, 1), np.clip(lane + (p[cross[0]] + size[cross[0]]) / W, 0, 1))
    for k in tiers:
        b = min(c, size.min() * .45) if k == 0 else 0
        for i in range(3):
            j, l = (i + 1) % 3, (i + 2) % 3
            for sg in (-1, 1):
                n = np.zeros(3); n[i] = sg; q = []
                for sj, sl in ((-1, -1), (1, -1), (1, 1), (-1, 1)): p = np.zeros(3); p[i], p[j], p[l] = sg * size[i], sj * (size[j] - b), sl * (size[l] - b); q.append(p)
                t = [place(p, n) for p in q]; W3 = [M @ p + at for p in q]; nn = M @ n; s.add(k, [(W3[0], W3[1], W3[2]), (W3[0], W3[2], W3[3])], [(nn,) * 3] * 2, [(t[0], t[1], t[2]), (t[0], t[2], t[3])])
                if b:
                    for sj in (-1, 1):                                                                                                                       # the broken edge towards axis j
                        n2 = np.zeros(3); n2[j] = sj; e = []
                        for sl in (-1, 1): p = np.zeros(3); p[i], p[j], p[l] = sg * size[i], sj * (size[j] - b), sl * (size[l] - b); p2 = p.copy(); p2[i], p2[j] = sg * (size[i] - b), sj * size[j]; e.append((p, p2))
                        t = [place(e[0][0], n), place(e[0][1], n), place(e[1][1], n), place(e[1][0], n)]; W4 = [M @ p + at for p in (e[0][0], e[0][1], e[1][1], e[1][0])]; n1, n3 = M @ n, M @ n2; s.add(k, [(W4[0], W4[1], W4[2]), (W4[0], W4[2], W4[3])], [(n1, n3, n3), (n1, n3, n1)], [(t[0], t[1], t[2]), (t[0], t[2], t[3])])
        if b:
            for x in (-1, 1):
                for y in (-1, 1):
                    for z in (-1, 1): sg = np.array([x, y, z]); p = [np.where(np.arange(3) == i, sg * size, sg * (size - b)) for i in range(3)]; n = [np.eye(3)[i] * sg for i in range(3)]; t = [place(q, n[long]) for q in p]; s.add(k, [[M @ q + at for q in p]], [[M @ q for q in n]], [t])
    return s


def lathe(s, prof, where, at=(0, 0, 0), M=np.eye(3), sides=(16, 8, 5), every=(1, 1, 1), tiers=(0, 1, 2), smooth=60, start=0):
    """prof: radius and height from below to above; where: a color for every piece of the profile, or where(i, a): places on the sheet for its points at the angles a"""
    prof = np.array(prof, float); at = np.array(at, float); seg = np.diff(prof, axis=0); n = unit(np.c_[seg[:, 1], -seg[:, 0]])
    for k in tiers:
        keep = np.unique(np.r_[np.arange(0, len(prof), every[k]), len(prof) - 1]); an = np.linspace(0, 2 * np.pi, sides[k] + 1) + start; out = np.stack([np.cos(an), 0 * an, np.sin(an)], -1); grow = 1 / np.cos(np.pi / sides[k]) ** .5
        for i, j in zip(keep[:-1], keep[1:]):
            nn = unit(np.array([prof[j][1] - prof[i][1], -(prof[j][0] - prof[i][0])])); lo, hi = nn, nn
            if i > 0 and nn @ n[i - 1] > np.cos(rad(smooth)): lo = unit(nn + n[i - 1])
            if j < len(prof) - 1 and nn @ n[j] > np.cos(rad(smooth)): hi = unit(nn + n[j])
            P = np.stack([out * prof[q][0] * grow + [0, prof[q][1], 0] for q in (i, j)]); N = np.stack([out * m[0] + [0, m[1], 0] for m in (lo, hi)]); T = np.stack([(where if callable(where) else dab(where[i]))(q, an - start) for q in (i, j)]); s.net(k, P @ M.T + at, T, N @ M.T)
    return s


def dab(name, w=.4, h=.4, u0=.3, v0=.3): return lambda i, a: uv(name, u0 + w * np.abs((np.asarray(a) / np.pi) % 2 - 1), np.full(np.shape(a), v0 + h * ((i * .37) % 1)))                     # a plain color


def clod(s, at, r, M=None, piece="earth", squash=(1, .7, .85), tiers=(0, 1), rough=.22, sheet=None):
    """a lump. sheet: another way from u, v to the place on the sheet"""
    g = s.g; t = (1 + 5 ** .5) / 2; V = unit(np.array([(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)], float)); F = np.array([(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]); M = turn(*g.uniform(0, 360, 3)) if M is None else M; Q = V * (1 + g.uniform(-rough, rough, (12, 1))) * np.array(squash) * r; N = unit(V / np.array(squash)); L = PIECES[piece][4]; c = g.uniform(.2, .8, 2)
    for k in tiers: P = Q[F] @ M.T + np.array(at, float); T = (sheet or (lambda a, b: uv(piece, a, b)))(np.clip(c[0] + (Q[F][..., 0] + .5 * Q[F][..., 1]) / L, 0, 1), np.clip(c[1] + (Q[F][..., 2] + .5 * Q[F][..., 1]) / L, 0, 1)); s.add(k, P, N[F] @ M.T, T)
    return s


def land(s, h, outline, rings=(12, 6, 3), segs=(40, 20, 10), piece="earth", at=(0, 0, 0), M=np.eye(3), scale=1.0, tiers=(0, 1, 2), power=1.0, spin=0.0):
    """earth over an outline (angle -> x, z); h(x, z, t) gives its height, t runs from 0 in the middle to 1 at the edge"""
    L = PIECES[piece][4] * scale; at = np.array(at, float); cs, sn = np.cos(spin), np.sin(spin)
    for k in tiers:
        a = np.linspace(0, 2 * np.pi, segs[k] + 1); a[-1] = 0; t = np.linspace(0, 1, rings[k] + 1) ** power; o = np.array([outline(x) for x in a]); X, Z = t[:, None] * o[None, :, 0], t[:, None] * o[None, :, 1]; Y = h(X, Z, np.broadcast_to(t[:, None], X.shape)); P = np.stack([X, Y, Z], -1); e = .012; dx, dz = [(h(X + i, Z + j, np.broadcast_to(t[:, None], X.shape)) - h(X - i, Z - j, np.broadcast_to(t[:, None], X.shape))) / (2 * e) for i, j in ((e, 0), (0, e))]; N = unit(np.stack([-dx, np.ones_like(dx), -dz], -1)); U = uv(piece, np.clip(.5 + (X * cs - Z * sn) / L, 0, 1), np.clip(.5 + (X * sn + Z * cs) / L, 0, 1)); s.net(k, P @ M.T + at, U, N @ M.T)
    return s


def cloth(s, c, piece, part=(0, 0, 1, 1), steps=(1, 3, 6), tiers=(0, 1, 2), skip=None, turned=False):
    """a Cloth, both sides. part: which part of the piece of the sheet it shows: u0, v0, u1, v1"""
    N = c.normals(); u, v = (c.v, c.u) if turned else (c.u, c.v); T = uv(piece, part[0] + (part[2] - part[0]) * u, part[1] + (part[3] - part[1]) * v)
    for k in tiers:
        i, j = np.arange(0, c.nv, steps[k]), np.arange(0, c.nu, steps[k]); assert i[-1] == c.nv - 1 and j[-1] == c.nu - 1, (c.nv, c.nu, steps); s.net(k, c.P[np.ix_(i, j)], T[np.ix_(i, j)], N[np.ix_(i, j)], both=True)
    return s


def write(path, shapes, sample, split):
    """one file with all shapes in all their tiers: name_0, name_1, name_2"""
    _, frame_ = split.read(sample); G = next(iter(_.values())); v = G.v[G.idx].reshape(-1, 3, 3); wind = np.sign((np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * G.normal.reshape(-1, 3, 3).sum(1)).sum(1).mean()); parts = []
    for sh in shapes:
        for k, t in enumerate(sh.t):
            if not t: continue
            P, N, T = (np.concatenate(x) for x in zip(*t)); N = unit(N); bad = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) * wind < 0; o = np.arange(len(P) * 3).reshape(-1, 3); o[bad] = o[bad][:, ::-1]; o = o.ravel(); P, N, T = P.reshape(-1, 3)[o], N.reshape(-1, 3)[o], T.reshape(-1, 2)[o]; assert np.isfinite(P).all() and np.isfinite(N).all() and (T >= 0).all() and (T <= 1).all(), sh.name
            g = split.Geo(); g.v, idx = np.unique(np.round(P, 5), axis=0, return_inverse=True); g.idx = idx.ravel(); g.end = np.arange(len(P)) % 3 == 2; g.normal = np.round(N, 4); g.uv = [(b"UV0", np.round(T, 6))]; parts.append((f"{sh.name}_{k}", g))
    split.write(path, frame_, parts); return {n: (int(g.end.sum()), g.v.min(0).round(3).tolist(), g.v.max(0).round(3).tolist()) for n, g in parts}
