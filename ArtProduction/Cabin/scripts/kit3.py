# Mesh pieces in Unity axes (x right, y up, z to the rear). A triangle a,b,c faces along cross(b-a, c-a).
import numpy as np, math
import atlas
from atlas import uv as cuv
V = lambda *a: np.array(a, float)

def unit(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-9)

# Unity yaw
def rotY(d):
    a = math.radians(d)
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])

def rotX(d):
    a = math.radians(d)
    c, s = math.cos(a), math.sin(a)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])

def rotZ(d):
    a = math.radians(d)
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])

class Piece:
    """vertices with uv and optional own normal (nan = to be smoothed by angle)"""
    def __init__(s, name, group, det=0, far=2, shadow=False, angle=40):
        s.name, s.group, s.det, s.far, s.shadow, s.angle = name, group, det, far, shadow, angle
        s.v, s.t, s.n, s.uv = [], [], [], []
        s.k = 0
        s.set = None
    def add(s, v, uv, t, n=None, cell=None):
        if cell is not None:
            q = atlas.OF[cell]
            if s.set not in (None, q): raise Exception("%s mixes %s and %s" % (s.name, s.set, q))
            s.set = q
        v = np.asarray(v, float).reshape(-1, 3)
        s.v.append(v)
        s.uv.append(np.asarray(uv, float).reshape(-1, 2))
        s.t.append(np.asarray(t, int).reshape(-1, 3) + s.k)
        s.n.append(np.full_like(v, np.nan) if n is None else np.asarray(n, float).reshape(-1, 3))
        s.k += len(v)
    def poly(s, p, uv, out, n=None, cell=None):
        """convex polygon turned towards out"""
        p = np.asarray(p, float)
        c = np.cross(p[1] - p[0], p[2] - p[0])
        i = list(range(len(p)))
        if np.dot(c, out) < 0: i = i[::-1]
        s.add(p, uv, [(i[0], i[k], i[k + 1]) for k in range(1, len(p) - 1)], np.tile(unit(out), (len(p), 1)) if n is None else n,
            cell)
    def arrays(s):
        return np.concatenate(s.v), np.concatenate(s.t), np.concatenate(s.n), np.concatenate(s.uv)
    def move(s, R=np.eye(3), at=(0, 0, 0), scale=1.):
        R = np.asarray(R)
        s.v = [v @ R.T * scale + np.asarray(at) for v in s.v]
        s.n = [n @ R.T for n in s.n]
        return s
    # --- a board: P = back corner, L length, W width, N towards the room -----------------------------------
    def board(s, P, L, W, l, w, t, cell, a=(0, 1), b=(0, 1), turn=False, bevel=.0025, bow=0., seg=1, ends=True, edge="edge",
            back=False, twist=0., sides=True, rims=(1, 1)):
        """a: part of the cell used along the length, b: across. turn: the cell stands (length runs along v).
        edge="wrap": the picture of the front goes on round the corner. rims: worn edges along the length and at the ends"""
        P, L, W = np.asarray(P, float), unit(L), unit(W)
        N = np.cross(L, W)
        if s.__dict__.get("room") is not None and np.dot(N, s.room) < 0: N = -N
        m = (lambda u, v: cuv(cell, b[0] + (b[1] - b[0]) * v, a[0] + (a[1] - a[0]) * u)) if turn else (lambda u, v: cuv(cell,
            a[0] + (a[1] - a[0]) * u, b[0] + (b[1] - b[0]) * v))
        wrap = edge == "wrap"
        same = atlas.OF.get(edge) == atlas.OF[cell]
        e = (lambda u, v: cuv(edge, (u * l / 2.0) % 1 if l <= 2 else u, v)) if same else (lambda u, v: m(u,
            .02 if v < .5 else .02 + .02 * v))
        S_ = (lambda u, v1, sd, q: m(u, min(max(v1 - sd * (1 - q) * t / w, 0), 1))) if wrap else (lambda u, v1, sd, q: e(u, q))
        E_ = (lambda u, sd, v, q: m(min(max(u - sd * (1 - q) * t / l, 0), 1), v)) if wrap else (lambda u, sd, v, q: e(w / 2 * v,
            q))
        g = bevel if s.det == 0 else 0
        seg = seg if s.det == 0 else max(1, seg // 2) if s.det == 1 else 1
        def at(u, v, h):
            q = P + L * (u * l) + W * (v * w) + N * h
            k = bow * math.sin(math.pi * u) + twist * (v - .5) * (u - .5)
            return q + N * k
        su = np.linspace(0, 1, seg + 1)
        fu, fv = g / l, g / w
        for i in range(seg):
            u0, u1 = su[i], su[i + 1]
            c0, c1 = max(u0, fu), min(u1, 1 - fu)
            s.poly([at(c0, fv, t), at(c1, fv, t), at(c1, 1 - fv, t), at(c0, 1 - fv, t)],
                [m(c0, fv), m(c1, fv), m(c1, 1 - fv), m(c0, 1 - fv)], N, cell=cell)
            for v0, v1, sd in ((fv, 0, -1), (1 - fv, 1, 1)):
                if g and rims[0]:
                    s.poly([at(c0, v0, t), at(c1, v0, t), at(u1, v1, t - g), at(u0, v1, t - g)],
                        [m(c0, v0), m(c1, v0), m(u1, v1), m(u0, v1)], N + W * sd,
                        np.array([N, N, unit(W * sd + N * .2), unit(W * sd + N * .2)]), cell)
                if s.det < 2 and sides:
                    s.poly([at(u0, v1, t - g), at(u1, v1, t - g), at(u1, v1, 0), at(u0, v1, 0)],
                        [S_(u0, v1, sd, 1), S_(u1, v1, sd, 1), S_(u1, v1, sd, 0), S_(u0, v1, sd, 0)], W * sd, cell=cell)
        if (ends or g and rims[1]) and s.det < 2:
            for c, u, sd in ((fu, 0, -1), (1 - fu, 1, 1)):
                if g and rims[1]:
                    s.poly([at(c, fv, t), at(c, 1 - fv, t), at(u, 1, t - g), at(u, 0, t - g)],
                        [m(c, fv), m(c, 1 - fv), m(u, 1), m(u, 0)], N + L * sd,
                        np.array([N, N, unit(L * sd + N * .2), unit(L * sd + N * .2)]), cell)
                if ends:
                    s.poly([at(u, 0, t - g), at(u, 1, t - g), at(u, 1, 0), at(u, 0, 0)],
                        [E_(u, sd, 0, 1), E_(u, sd, 1, 1), E_(u, sd, 1, 0), E_(u, sd, 0, 0)], L * sd, cell=cell)
        if back:
            s.poly([at(0, 0, 0), at(1, 0, 0), at(1, 1, 0), at(0, 1, 0)], [m(0, 0), m(1, 0), m(1, 1), m(0, 1)], -N, cell=cell)
        return s
    def box(s, lo, hi, cell, a=(0, 1), b=(0, 1), bevel=.002, long=None):
        """a stick or block that is seen from all sides; the length runs along its longest axis"""
        lo, hi = np.asarray(lo, float), np.asarray(hi, float)
        d = hi - lo
        k = int(np.argmax(d)) if long is None else long
        i, j = [x for x in range(3) if x != k]
        E = np.eye(3)
        r = s.__dict__.get("room")
        s.room = None
        for (w, t, sg) in ((i, j, 1), (i, j, -1), (j, i, 1), (j, i, -1)):
            P = lo.copy()
            P[t] = (lo[t] + hi[t]) / 2
            L, W = E[k], E[w]
            N = np.cross(L, W)
            if np.dot(N, E[t]) * sg < 0:
                P[w] = hi[w]
                W = -W
            q = s.det
            s.det = max(q, 0)
            s.board(P, L, W, d[k], d[w], d[t] / 2, cell, a, b, bevel=bevel, ends=w == i, edge=cell, sides=False, rims=(w == i, 1))
            s.det = q
        s.room = r
        return s
    # --- turned things, pipes, sheets --------------------------------------------------------------------
    def lathe(s, prof, seg, uvf, cell, at=(0, 0, 0), close=False, arc=(0, 1)):
        """prof: (radius, height); uvf(k 0..1 along the profile, a 0..1 round, r, h) -> u, v inside the cell"""
        seg = max(6, int(seg * (1, .6, .4)[s.det]))
        p = np.array(prof, float)
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        d /= d[-1]
        v, uv = [], []
        for k, (r, h) in enumerate(p):
            for i in range(seg + 1):
                a = arc[0] + (arc[1] - arc[0]) * i / seg
                v.append((r * math.sin(2 * math.pi * a), h, r * math.cos(2 * math.pi * a)))
                uv.append(cuv(cell, *uvf(d[k], i / seg, r, h)))
        t = []
        for k in range(len(p) - 1):
            for i in range(seg):
                q = k * (seg + 1) + i
                w = q + seg + 1
                if p[k][0] > 1e-6: t.append((q, w, q + 1))
                if p[k + 1][0] > 1e-6: t.append((q + 1, w, w + 1))
        s.add(np.array(v) + np.asarray(at), uv, t, None, cell)
        return s
    def tube(s, path, r, cell, seg=6, a=(0, 1), scale=None, caps=True, flat=1., taper=None):
        """scale: texel length of the strip in metres (u runs along the pipe and wraps when it is longer)"""
        path = np.asarray(path, float)
        step = (1, 2, 4)[s.det]
        keep = list(range(0, len(path), step))
        keep += [len(path) - 1] if keep[-1] != len(path) - 1 else []
        path = path[keep]
        seg = max(3, (seg, max(4, seg // 2), 3)[s.det])
        n = len(path)
        T = np.gradient(path, axis=0)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        up = np.array([0, 1, 0.]) if abs(T[0][1]) < .9 else np.array([1., 0, 0])
        X = np.cross(T[0], up)
        X = unit(X)
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        total = scale or d[-1]
        v, uv = [], []
        for i in range(n):
            X = unit(X - T[i] * np.dot(X, T[i]))
            Y = np.cross(T[i], X)
            ri = r * (taper[0] + (taper[1] - taper[0]) * i / (n - 1) if taper else 1)
            for k in range(seg + 1):
                q = 2 * math.pi * k / seg
                v.append(path[i] + (X * math.cos(q) + Y * math.sin(q) * flat) * ri)
                w = d[i] / total
                w = abs((w + 1) % 2 - 1)
                uv.append(cuv(cell, a[0] + (a[1] - a[0]) * w, k / seg))
        t = []
        for i in range(n - 1):
            for k in range(seg):
                q = i * (seg + 1) + k
                w = q + seg + 1
                t += [(q, q + 1, w), (q + 1, w + 1, w)]
        c = np.array(v)
        if np.dot(np.cross(c[t[0][1]] - c[t[0][0]], c[t[0][2]] - c[t[0][0]]), c[t[0][0]] - path[0]) < 0:
            t = [(x, z, y) for x, y, z in t]
        s.add(v, uv, t, None, cell)
        if caps and s.det == 0:
            for i, sg in ((0, -1), (n - 1, 1)):
                s.poly([v[i * (seg + 1) + k] for k in range(seg)], [uv[i * (seg + 1) + k] for k in range(seg)], T[i] * sg,
                    cell=cell)
        return s
    def sheet(s, fn, nu, nv, cell, out, a=(0, 1), b=(0, 1), two=False):
        """fn(u, v) -> position; smooth surface seen from out"""
        k = (1, .5, .25)[s.det]
        nu, nv = max(1, int(round(nu * k))), max(1, int(round(nv * k)))
        v, uv = [], []
        for j in range(nv + 1):
            for i in range(nu + 1):
                v.append(fn(i / nu, j / nv))
                uv.append(cuv(cell, a[0] + (a[1] - a[0]) * i / nu, b[0] + (b[1] - b[0]) * j / nv))
        v = np.array(v, float)
        t = []
        for j in range(nv):
            for i in range(nu):
                q = j * (nu + 1) + i
                w = q + nu + 1
                t += [(q, q + 1, w), (q + 1, w + 1, w)]
        f = np.array(t)
        c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]).sum(0)
        t = f if np.dot(c, np.asarray(out, float)) >= 0 else f[:, [0, 2, 1]]
        s.add(v, uv, t, None, cell)
        return s
    def mesh(s, v, t, uv, cell, box=None):
        """any mesh; uv 0..1 (or its own box) goes into the cell"""
        uv = np.asarray(uv, float)
        if box is not None: uv = (uv - np.array(box[0])) / (np.array(box[1]) - np.array(box[0]))
        q = np.array(cuv(cell, uv[:, 0], uv[:, 1])).T if len(uv) else uv
        s.add(v, q, t, None, cell)
        return s

def curve(pts, n):
    """Catmull-Rom through the points"""
    p = np.asarray(pts, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    o = []
    m = len(p) - 3
    for i in range(n):
        x = i / (n - 1) * m
        k = min(int(x), m - 1)
        t = x - k
        a, b, c, d = p[k], p[k + 1], p[k + 2], p[k + 3]
        o.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return np.array(o)

def sag(a, b, drop, n=24):
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.linspace(0, 1, n)[:, None]
    return a + (b - a) * t - np.array([0, 1, 0]) * (4 * drop * t * (1 - t))
