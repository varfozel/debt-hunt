"""Shapes and paint of the small props by rule (Blender 5.2, background, processor only).
Every prop is one script: build(p) is called for the tiers 0, 1, 2 and names its pieces; pieces of the same name share their place
in the one picture of the prop, so a tier never changes the colour. Metres, Z up, front to -Y; Unity gets (x, z, y), front to -Z.
make.py starts it. Alone: blender -b --factory-startup --python trap.py -- px=1024 do=bake,look only="near day"  (do=clay: only the shape)"""
import bpy, json, math, os, random, subprocess, sys, time, zlib
import numpy as np
from contextlib import contextmanager
from math import sin, cos, pi, tau, radians, sqrt
from mathutils import Vector as V, Matrix as M, Euler
from mathutils.geometry import tessellate_polygon

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from place import HERE, OUT
FACES = [(0, -1), (0, 1), (1, -1), (1, 1), (2, -1), (2, 1)]
AXES = {(0, 1): (V((0, 1, 0)), V((0, 0, 1))), (0, -1): (V((0, -1, 0)), V((0, 0, 1))), (1, -1): (V((1, 0, 0)), V((0, 0, 1))),
        (1, 1): (V((-1, 0, 0)), V((0, 0, 1))), (2, 1): (V((1, 0, 0)), V((0, 1, 0))), (2, -1): (V((-1, 0, 0)), V((0, 1, 0)))}


def hx(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c) + (1.0,)


def seed(name): return zlib.crc32(name.encode()) & 0xffffffff


def turn(rot): return Euler([radians(a) for a in rot]).to_matrix().to_4x4()


# ---------------------------------------------------------------- shapes

class Part:
    def __init__(s, p, name, mat, uv, smooth, dens, own):
        s.p, s.name, s.mat, s.group, s.smooth, s.dens, s.own = p, name, mat, p.now, smooth, dens, own
        s.uv = uv or name
        r = random.Random(seed(s.uv))
        s.rnd = r.random()
        s.off = V((r.uniform(-9, 9), r.choice((-1, 1)) * r.uniform(.015, .09), r.uniform(-.09, .09)))
        if mat.startswith(("rope", "log")): s.off = V((s.off.x, 0, 0))      # their middle line has to stay in the middle
        if mat.startswith(("screw", "flat")): s.off = V()                                  # the slot goes through the middle
        s.M = p.M.copy()
        s.v, s.loc, s.aux, s.t, s.tu, s.ti, s.plane, s.weak = [], [], [], [], [], [], {}, {}

    def vert(s, co, loc=None, aux=0):
        s.v.append(s.M @ V(co)); s.loc.append(V(co if loc is None else loc) + s.off); s.aux.append(aux)
        return len(s.v) - 1

    def tri(s, a, b, c, ua, ub, uc, i):
        if len({a, b, c}) < 3 or (s.v[b] - s.v[a]).cross(s.v[c] - s.v[a]).length < 2e-10: return
        s.t.append((a, b, c)); s.tu.append((tuple(ua), tuple(ub), tuple(uc))); s.ti.append(i)

    def quad(s, q, u, i):
        a, b, c, d = q
        if (s.v[a] - s.v[c]).length <= (s.v[b] - s.v[d]).length + 1e-9:
            s.tri(a, b, c, u[0], u[1], u[2], i); s.tri(a, c, d, u[0], u[2], u[3], i)
        else:
            s.tri(a, b, d, u[0], u[1], u[3], i); s.tri(b, c, d, u[1], u[2], u[3], i)

    def poly(s, idx, uv, i):
        """flat face, uv runs counter-clockwise seen from outside"""
        for a, b, c in tessellate_polygon([[V((u[0], u[1], 0)) for u in uv]]):
            A, B, C = uv[a], uv[b], uv[c]
            if (B[0] - A[0]) * (C[1] - A[1]) - (B[1] - A[1]) * (C[0] - A[0]) < 0: b, c = c, b
            s.tri(idx[a], idx[b], idx[c], uv[a], uv[b], uv[c], i)

    def bend(s, f):
        """f(point in prop space) -> new point"""
        s.v = [V(f(q)) for q in s.v]
        return s


class Prop:
    def __init__(s, id, seed_=1):
        s.id, s.lod, s.now, s.M = id, 0, "Body", M()
        s.tiers = {0: [], 1: [], 2: []}
        s.groups = {"Body": dict(pivot=V(), pose=None, parent=None, ghost=False)}
        s.mats, s.notes, s.ground, s.dense = {}, [], None, {}

    def part(s, name, mat, share=None, smooth=45, dens=1, own=False):
        q = Part(s, name, mat, share, smooth, dens, own); s.tiers[s.lod].append(q); return q

    def q(s, *v): return v[min(s.lod, len(v) - 1)]

    @contextmanager
    def at(s, loc=(0, 0, 0), rot=(0, 0, 0), k=1):
        old = s.M; s.M = old @ M.Translation(loc) @ turn(rot) @ M.Scale(k, 4)
        yield; s.M = old

    @contextmanager
    def group(s, name, pivot=(0, 0, 0), pose=None, parent=None, ghost=False):
        """an own child in Unity; pivot in prop space; pose: how it is turned while the paint is made; ghost: another look, not painted"""
        old = s.now; s.now = name; s.groups[name] = dict(pivot=V(pivot), pose=pose, parent=parent, ghost=ghost)
        yield; s.now = old

    def pose(s, g):
        G = s.groups[g]; up = s.pose(G["parent"]) if G["parent"] else M()
        if G["pose"] is None: return up
        return up @ M.Translation(G["pivot"]) @ turn(G["pose"]) @ M.Translation(-G["pivot"])


def box(p, name, size, at=(0, 0, 0), rot=(0, 0, 0), mat="iron", c=.003, skip="", grain="x", dens=1, share=None, smooth=50, own=False, keep=False, weak=None):
    """chamfered block; skip: faces nobody sees, like 'z- x+'; weak: {'y+': .4} gives a face less room in the picture"""
    s = p.part(name, mat, share, smooth, dens, own); s.weak = {FACES.index(("xyz".index(k[0]), -1 if k[1] == "-" else 1)): x for k, x in (weak or {}).items()}; s.M = s.M @ M.Translation(at) @ turn(rot)
    H = [x / 2 for x in size]
    if p.lod and not keep: c = 0
    c = min(c, .45 * min(H) * 2)
    order = {"x": (0, 1, 2), "y": (1, 0, 2), "z": (2, 0, 1)}[grain]
    off = {("xyz".index(t[0]), -1 if t[1] == "-" else 1) for t in skip.split()}
    area = {(k, g): H[(k + 1) % 3] * H[(k + 2) % 3] for k, g in FACES}
    known, at_ = {}, {}

    def vt(k, sg):
        key = (k, sg) if c > 0 else sg
        if key not in known:
            q = V([sg[i] * (H[i] - (0 if i == k or c == 0 else c)) for i in range(3)])
            known[key] = s.vert(q, [q[o] for o in order]); at_[known[key]] = q
        return known[key]

    def uv(face, i): e1, e2 = AXES[face]; q = at_[i]; return (q.dot(e1), q.dot(e2))

    def put(ids, face, out):
        q = [at_[i] for i in ids]
        if (q[1] - q[0]).cross(q[2] - q[0]).dot(out) < 0: ids = ids[::-1]
        (s.quad if len(ids) == 4 else lambda a, b, i: s.tri(*a, *b, i))(ids, [uv(face, i) for i in ids], FACES.index(face))

    for k, g in FACES:
        if (k, g) in off: continue
        a, b = [i for i in range(3) if i != k]
        ids = []
        for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            sg = [0, 0, 0]; sg[k], sg[a], sg[b] = g, x, y; ids.append(vt(k, tuple(sg)))
        n = V((0, 0, 0)); n[k] = g; put(ids, (k, g), n)
    if c > 0:
        for i in range(3):
            j, k = (i + 1) % 3, (i + 2) % 3
            for gi in (-1, 1):
                for gj in (-1, 1):
                    own_ = [f for f in ((i, gi), (j, gj)) if f not in off]
                    if not own_: continue
                    A, B = [0, 0, 0], [0, 0, 0]
                    A[i] = B[i] = gi; A[j] = B[j] = gj; A[k], B[k] = -1, 1; A, B = tuple(A), tuple(B)
                    n = V((0, 0, 0)); n[i], n[j] = gi, gj
                    put([vt(i, A), vt(i, B), vt(j, B), vt(j, A)], max(own_, key=lambda f: area[f]), n)
        for sg in [(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]:
            own_ = [f for f in ((0, sg[0]), (1, sg[1]), (2, sg[2])) if f not in off]
            if len(own_) > 1: put([vt(0, sg), vt(1, sg), vt(2, sg)], max(own_, key=lambda f: area[f]), V(sg))
    return s


def rect(w, h, c=0):
    """profile of a flat bar, c: cut corners"""
    a, b = w / 2, h / 2
    if c <= 0: return [(a, -b), (a, b), (-a, b), (-a, -b)]
    return [(a - c, -b), (a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c), (-a + c, -b)]


def round_(r, n, r2=None, twist=0):
    return [(r * cos(tau * i / n + twist), (r2 or r) * sin(tau * i / n + twist)) for i in range(n)]


def sweep(p, name, path, prof, mat, up=None, closed=False, caps=(1, 1), scale=None, dens=1, share=None, smooth=45, own=False, aux=None, cut=(0, 0), warp=None, tile=False):
    """a profile drawn along a path. up: fixed direction of the profile's second axis; scale: per point, number or (a, b);
    cut: slant of both ends (metres per metre across)"""
    s = p.part(name, mat, share, smooth, dens, own)
    P = [V(q) for q in path]; n, m = len(P), len(prof)
    D = [(P[(i + 1) % n] - P[i]).normalized() for i in range(n if closed else n - 1)]
    T, B = [], []
    for i in range(n):
        a = D[i - 1] if closed or i else D[0]; b = D[i % len(D)] if closed or i < n - 1 else D[-1]
        t = (a + b).normalized(); T.append(t); bend = b - a
        B.append((bend.normalized(), 1 / max(.45, sqrt(max(0, (1 + a.dot(b)) / 2)))) if bend.length > 1e-4 else None)
    F = []
    if up is None:
        nn = T[0].orthogonal().normalized() if abs(T[0].z) > .9 else (V((0, 0, 1)) - T[0] * T[0].z).normalized()
        for i in range(n):
            if i:
                ax = T[i - 1].cross(T[i])
                if ax.length > 1e-6: nn = M.Rotation(T[i - 1].angle(T[i]), 3, ax.normalized()) @ nn
            nn = (nn - T[i] * nn.dot(T[i])).normalized(); F.append((T[i].cross(nn).normalized(), nn))
    else:
        for i in range(n):
            U = V(up(i / max(1, n - 1)) if callable(up) else up); side = T[i].cross(U).normalized(); F.append((side, side.cross(T[i]).normalized()))
    length = [0]
    for i in range(1, n + (1 if closed else 0)): length.append(length[-1] + (P[i % n] - P[i - 1]).length)
    around = [0]
    for j in range(1, m + 1): around.append(around[-1] + math.dist(prof[j % m], prof[j - 1]))
    k0 = max([1] if scale is None else [max(x) if isinstance(x, tuple) else x for x in scale])
    ring = []
    for i in range(n):
        k = 1 if scale is None else scale[i]; ka, kb = k if isinstance(k, tuple) else (k, k)
        side, nn = F[i]; row = []
        for a, b in prof:
            o = side * a * ka + nn * b * kb
            if B[i]: o += B[i][0] * o.dot(B[i][0]) * (B[i][1] - 1)
            if not closed and i in (0, n - 1) and any(cut): o += T[i] * (a * ka * cut[0] + b * kb * cut[1]) * (1 if i else -1)
            q = P[i] + o
            if warp: q = V(warp(q, i / max(1, n - 1)))
            row.append(s.vert(q, (length[i], a * ka, b * kb), aux(i / max(1, n - 1)) if aux else 0))
        ring.append(row)
    for i in range(n if closed else n - 1):
        for j in range(m):
            a, b = ring[i], ring[(i + 1) % n]; l = (j + 1) % m; la, lb = (0, length[i + 1] - length[i]) if tile else (length[i], length[i + 1])      # tile: every stretch uses the same bit of the picture
            s.quad((a[j], b[j], b[l], a[l]), ((la, around[j] * k0), (lb, around[j] * k0), (lb, around[j + 1] * k0), (la, around[j + 1] * k0)), 0)
    if not closed:
        for end, on in ((0, caps[0]), (n - 1, caps[1])):
            if not on: continue
            k = 1 if scale is None else scale[end]; ka, kb = k if isinstance(k, tuple) else (k, k)
            if end == 0: s.poly(ring[0], [(a * ka, b * kb) for a, b in prof], 1)
            else: s.poly(ring[-1][::-1], [(-a * ka, b * kb) for a, b in prof][::-1], 2)
    return s


def lathe(p, name, prof, segs, mat, at=(0, 0, 0), rot=(0, 0, 0), dens=1, share=None, smooth=40, own=False, start=0, aux=None, flat=.35):
    """prof: (radius, height) from the bottom middle over the outside to the top middle"""
    s = p.part(name, mat, share, smooth, dens, own); s.M = s.M @ M.Translation(at) @ turn(rot)
    ring = []
    for j, (r, z) in enumerate(prof):
        x = aux[j] if aux else 0
        ring.append([s.vert((0, 0, z), None, x)] * (segs + 1) if r < 1e-6 else
                    (lambda w: w + w[:1])([s.vert((r * cos(start + tau * i / segs), r * sin(start + tau * i / segs), z), None, x) for i in range(segs)]))
    runs, last = [], None
    for j in range(len(prof) - 1):
        dr, dz = prof[j + 1][0] - prof[j][0], prof[j + 1][1] - prof[j][1]
        kind = ("flat", dr > 0) if abs(dz) <= flat * abs(dr) else ("wall", dz > 0)
        if kind != last: runs.append((kind, [])); last = kind
        runs[-1][1].append(j)
    for i, (kind, js) in enumerate(runs):
        R = max(max(prof[j][0], prof[j + 1][0]) for j in js); v = 0
        for j in js:
            (r0, z0), (r1, z1) = prof[j], prof[j + 1]; step = math.dist(prof[j], prof[j + 1])
            for a in range(segs):
                q = (ring[j][a], ring[j][a + 1], ring[j + 1][a + 1], ring[j + 1][a])
                A, B = start + tau * a / segs, start + tau * (a + 1) / segs
                if kind[0] == "flat":
                    g = -1 if kind[1] else 1
                    u = ((g * r0 * cos(A), r0 * sin(A)), (g * r0 * cos(B), r0 * sin(B)), (g * r1 * cos(B), r1 * sin(B)), (g * r1 * cos(A), r1 * sin(A)))
                else: u = ((A * R, v), (B * R, v), (B * R, v + step), (A * R, v + step))
                s.quad(q, u, i)
            v += step
    return s


def plate(p, name, outline, h, mat, at=(0, 0, 0), rot=(0, 0, 0), c=0, dens=1, share=None, smooth=50, own=False, back=True, grain="x", gaps=()):
    """flat shape cut from a sheet: outline counter-clockwise in x/y, from z = 0 to h, c: cut upper edge; gaps: edges without a side"""
    s = p.part(name, mat, share, smooth, dens, own); s.M = s.M @ M.Translation(at) @ turn(rot)
    if p.lod: c = 0
    O = [V(q).to_3d() for q in outline]; n = len(O)
    def inner(i):
        a, b = (O[i] - O[i - 1]).normalized(), (O[(i + 1) % n] - O[i]).normalized()
        na, nb = V((-a.y, a.x, 0)), V((-b.y, b.x, 0)); w = (na + nb); w = w / max(.3, w.length_squared / 2)
        return O[i] + w * c
    g = (lambda q: (q.y, q.x, q.z)) if grain == "y" else (lambda q: tuple(q))
    lo = [s.vert(q, g(q)) for q in O]; mid = [s.vert(q + V((0, 0, h - c)), g(q + V((0, 0, h - c)))) for q in O]
    top = [s.vert(inner(i) + V((0, 0, h)), g(inner(i) + V((0, 0, h)))) for i in range(n)] if c else mid
    if c:
        I = [inner(i) for i in range(n)]; s.poly(top, [(q.x, q.y) for q in I], 0)
        for i in range(n): j = (i + 1) % n; s.quad((mid[i], mid[j], top[j], top[i]), [(O[i].x, O[i].y), (O[j].x, O[j].y), (I[j].x, I[j].y), (I[i].x, I[i].y)], 0)
    else: s.poly(top, [(q.x, q.y) for q in O], 0)
    if back: s.poly(lo[::-1], [(-q.x, q.y) for q in O][::-1], 1)
    u = 0
    for i in range(n):
        j = (i + 1) % n; l = (O[j] - O[i]).length
        if i in gaps: continue
        s.quad((lo[i], lo[j], mid[j], mid[i]), ((u, 0), (u + l, 0), (u + l, h - c), (u, h - c)), 2); u += l
    return s


def solid(p, name, verts, faces, mat, at=(0, 0, 0), rot=(0, 0, 0), dens=1, share=None, smooth=50, own=False, flat=55, grain="x", aux=None):
    """any closed shape; its picture is cut into flat pieces that look the same way. Lower tiers find the piece by its direction."""
    s = p.part(name, mat, share, smooth, dens, own); s.M = s.M @ M.Translation(at) @ turn(rot)
    order = {"x": (0, 1, 2), "y": (1, 0, 2), "z": (2, 0, 1)}[grain]
    Q = [V(q) for q in verts]
    for i, q in enumerate(Q): s.vert(q, [q[o] for o in order], aux[i] if aux else 0)
    N, A = [], []
    for f in faces:
        n = V()
        for i in range(1, len(f) - 1): n += (Q[f[i]] - Q[f[0]]).cross(Q[f[i + 1]] - Q[f[0]])
        N.append(n.normalized()); A.append(n.length / 2)
    def axes(n):
        e1 = V((0, 0, 1)).cross(n) if abs(n.z) < .92 else V((1 if n.z > 0 else -1, 0, 0)); e1 = (e1 - n * e1.dot(n)).normalized()
        return e1, n.cross(e1)
    known = p.planes.get(s.uv) if p.lod and not own else None
    if known:
        L = max(1e-3, max((a - b).length for a in Q for b in Q[:1]))
        for f, n in zip(faces, N):
            c = sum((Q[v] for v in f), V()) / len(f)
            def good(kv):
                n0, e1, e2, d, b = kv[1]; u, w = c.dot(e1), c.dot(e2)
                return n0.dot(n) - (.5 * abs(c.dot(n0) - d) + max(0, b[0] - u, u - b[2]) + max(0, b[1] - w, w - b[3])) / L
            i, (_, e1, e2, _, _) = max(known.items(), key=good); s.poly(list(f), [(Q[v].dot(e1), Q[v].dot(e2)) for v in f], i)
        s.exact = True
        return s
    edge = {}
    for i, f in enumerate(faces):
        for a, b in zip(f, f[1:] + f[:1]): edge.setdefault((min(a, b), max(a, b)), []).append(i)
    near = [set() for _ in faces]
    for fs in edge.values():
        for a in fs: near[a] |= set(fs) - {a}
    left, i = set(range(len(faces))), 0
    for f0 in sorted(left, key=lambda f: -A[f]):
        if f0 not in left: continue
        piece, todo = [], [f0]; left.discard(f0)
        while todo:
            f = todo.pop(); piece.append(f)
            for g in near[f]:
                if g in left and N[g].dot(N[f0]) > cos(radians(flat)): left.discard(g); todo.append(g)
        e1, e2 = axes(N[f0]); us = [(Q[v].dot(e1), Q[v].dot(e2)) for f in piece for v in faces[f]]
        s.plane[i] = (N[f0], e1, e2, sum((Q[v] for v in faces[f0]), V()).dot(N[f0]) / len(faces[f0]), (min(u[0] for u in us), min(u[1] for u in us), max(u[0] for u in us), max(u[1] for u in us)))
        for f in piece: s.poly(list(faces[f]), [(Q[v].dot(e1), Q[v].dot(e2)) for v in faces[f]], i)
        i += 1
    if not p.lod: p.planes.setdefault(s.uv, s.plane)
    return s


def grid(p, name, P, mat, size, steps=((2, 2), (4, 4), (8, 8)), closed=False, dens=1, share=None, smooth=80, aux=None, flip=False, dense=True, off=0.0):
    """a skin given as rows x columns of points (cloth). Every tier takes some of the points, the picture is painted on all of them,
    so the folds stay in the normal map. size: (metres around, metres up); off: moves it along its normal"""
    P = np.asarray(P, float); R, C = P.shape[:2]
    if off:
        du = np.roll(P, -1, 1) - np.roll(P, 1, 1) if closed else np.gradient(P, axis=1); dv = np.gradient(P, axis=0); n = np.cross(du, dv); n /= np.maximum(1e-9, np.linalg.norm(n, axis=2, keepdims=True)); P = P + n * off
    def fill(s, a, b):
        rows = sorted(set(range(0, R, a)) | {R - 1}); cols = sorted(set(range(0, C, b)) | (set() if closed else {C - 1})); n = len(cols); last = C if closed else C - 1; s.exact = True
        num = [[s.vert(P[i, j], (j / last * size[0], i / (R - 1) * size[1], 0), aux[i, j] if aux is not None else 0) for j in cols] for i in rows]
        for i in range(len(rows) - 1):
            for j in range(n if closed else n - 1):
                k = (j + 1) % n; u0, u1 = cols[j] / last * size[0], (cols[k] if k else C) / last * size[0]; v0, v1 = rows[i] / (R - 1) * size[1], rows[i + 1] / (R - 1) * size[1]
                q, u = (num[i][j], num[i][k], num[i + 1][k], num[i + 1][j]), ((u0, v0), (u1, v0), (u1, v1), (u0, v1))
                if flip: q, u = q[::-1], tuple((size[0] - x, y) for x, y in u[::-1])
                s.quad(q, u, 0)
        return s
    s = fill(p.part(name, mat, share, smooth, dens), *steps[p.lod])
    if dense and not p.lod: p.dense[name] = fill(Part(p, name, mat, share, smooth, dens, False), 1, 1)
    return s


def loops(p, name, rows, mat, close=False, dens=1, smooth=50, share=None):
    """a stepped frame looked at from the front (-Y): rows of (x0, z0, x1, z1, y) from the outside inwards; the four sides are cut at the corners"""
    C = [[(a, y, b), (c, y, b), (c, y, d), (a, y, d)] for a, b, c, d, y in rows]; made = []
    for k in range(4):
        v, f = [], []
        for r in C: v += [r[k], r[(k + 1) % 4]]
        for i in range(len(C) - 1): f.append([2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2])
        made.append(solid(p, f"{name} {k}", v, f, mat, dens=dens, share=f"{share or name} {k}", smooth=smooth))
    if close: made.append(solid(p, f"{name} back", C[-1], [[0, 1, 2, 3]], mat, dens=dens, share=f"{share or name} back"))
    for q in made[1:]:
        q.loc = [x - q.off + made[0].off for x in q.loc]; q.off, q.rnd = made[0].off, made[0].rnd
    return made


def clod(p, name, at, size, mat="soil", rot=0, share=None, dens=.6):
    """a flat lump"""
    n = p.q(7, 5, 4); r = random.Random(seed(name))
    ring = [(cos(tau * i / n + .3) * r.uniform(.8, 1.15), sin(tau * i / n + .3) * r.uniform(.8, 1.15)) for i in range(n)]
    up = [(x * .62, y * .62) for x, y in ring]
    if p.lod == 2: return None
    v = [(x * size[0], y * size[1], 0) for x, y in ring] + [(x * size[0], y * size[1], size[2] * r.uniform(.6, .9)) for x, y in up] + [(0, 0, size[2])]
    f = [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)] + [[n + i, n + (i + 1) % n, 2 * n] for i in range(n)]
    return solid(p, name, v, f, mat, at, (0, 0, rot), dens, share, 80, flat=89)


def nail(p, name, at, rot=(0, 0, 0), r=.006, h=.0025, mat="iron", share="nail", segs=6, dens=1.5):
    if p.lod: return None
    return lathe(p, name, [(r, -.001), (r * .92, h * .6), (0, h)], segs, mat, at, rot, dens, share, 70)


def link(p, name, at, rot, L=.042, W=.026, d=.0068, mat="iron", share="link"):
    a, b = (L - d) / 2, (W - d) / 2; n = p.q(3, 1, 1); path = []
    for cx, a0 in ((a - b, -pi / 2), (-(a - b), pi / 2)):
        for i in range(n + 1): t = a0 + pi * i / n; path.append((cx + b * cos(t), b * sin(t), 0))
    with p.at(at, rot): return sweep(p, name, path, round_(d / 2, p.q(5, 3, 3)), mat, up=(0, 0, 1), closed=True, share=share, smooth=80)


# ---------------------------------------------------------------- the one picture

def fit(size, px, pad):
    """largest scale at which all pieces find a place"""
    keys = sorted(size, key=lambda k: -max(size[k])); W = float(px)
    def attempt(z):
        free, out = np.array([[0, 0, W, W]]), {}
        for k in keys:
            w, h = [math.ceil(x * z) + 2 * pad for x in size[k]]; best = None
            for r, (a, b) in enumerate(((w, h), (h, w))):
                dx, dy = free[:, 2] - free[:, 0] - a, free[:, 3] - free[:, 1] - b; ok = (dx >= 0) & (dy >= 0)
                if not ok.any(): continue
                sc = np.where(ok, np.minimum(dx, dy) + .001 * np.maximum(dx, dy) + .02 * (free[:, 1] + free[:, 0]), 1e9); i = int(sc.argmin())
                if best is None or sc[i] < best[0]: best = (sc[i], i, r, a, b)
            if best is None: return None
            _, i, r, a, b = best; x, y = free[i, 0], free[i, 1]; out[k] = (x, y, r); X, Y = x + a, y + b
            hit = (free[:, 0] < X) & (free[:, 2] > x) & (free[:, 1] < Y) & (free[:, 3] > y); new = [free[~hit]]
            for f in free[hit]:
                if f[0] < x: new.append([[f[0], f[1], x, f[3]]])
                if f[2] > X: new.append([[X, f[1], f[2], f[3]]])
                if f[1] < y: new.append([[f[0], f[1], f[2], y]])
                if f[3] > Y: new.append([[f[0], Y, f[2], f[3]]])
            free = np.concatenate(new)
            free = free[(free[:, 2] - free[:, 0] > 2 * pad + 1) & (free[:, 3] - free[:, 1] > 2 * pad + 1)]
            free = np.unique(free, axis=0)
            if len(free) > 1:
                inside = (free[:, None, 0] >= free[None, :, 0]) & (free[:, None, 1] >= free[None, :, 1]) & (free[:, None, 2] <= free[None, :, 2]) & (free[:, None, 3] <= free[None, :, 3])
                np.fill_diagonal(inside, False); free = free[~inside.any(1)]
        return out
    lo, hi = 1.0, sqrt(px * px / max(1e-9, sum(a * b for a, b in size.values()))); got = attempt(lo)
    for _ in range(15):
        mid = (lo + hi) / 2; r = attempt(mid)
        if r: lo, got = mid, r
        else: hi = mid
    return got, lo


def arrange(p, px, pad):
    p.first, area = {}, {}
    for lod in (0, 1, 2):
        for s in p.tiers[lod]:
            for u3, i in zip(s.tu, s.ti):
                key = (s.uv if lod == 0 or not s.own else f"{s.uv}@{lod}", i)
                if lod and not s.own: continue
                b = area.setdefault(key, [1e9, 1e9, -1e9, -1e9, s.dens * s.weak.get(i, 1), s])
                if b[5] is not s and lod == 0: continue      # the same piece used twice
                for x, y in u3: b[0], b[1], b[2], b[3] = min(b[0], x), min(b[1], y), max(b[2], x), max(b[3], y)
    p.area = area
    p.place, p.scale = fit({k: ((b[2] - b[0]) * b[4], (b[3] - b[1]) * b[4]) for k, b in area.items()}, px, pad)
    p.px, p.pad = px, pad
    if "list" in options()[1]:
        whole = {}
        for (n, i), b in area.items(): whole[n] = whole.get(n, 0) + (b[2] - b[0]) * (b[3] - b[1]) * b[4] ** 2
        total = sum(whole.values()); print("room:", ", ".join(f"{n} {x / total:.1%}" for n, x in sorted(whole.items(), key=lambda q: -q[1])[:26]), flush=True)
    used = sum((b[2] - b[0]) * (b[3] - b[1]) * b[4] ** 2 for b in area.values()) * p.scale ** 2 / px ** 2
    print(f"picture: {len(area)} pieces, {p.scale:.0f} px per metre at {px}, boxes fill {used:.0%}", flush=True)


def spot(p, key, u, box_=None):
    """metric place in a piece -> place in the picture"""
    b = p.area[key]; x, y, r = p.place[key]; d = b[4] * p.scale
    if box_:      # a coarser tier: stretch its piece over the original one
        u = [b[k] + (u[k] - box_[k]) / max(1e-9, box_[k + 2] - box_[k]) * (b[k + 2] - b[k]) for k in (0, 1)]
    a, c = (u[0] - b[0]) * d, (u[1] - b[1]) * d
    if r: a, c = (b[3] - b[1]) * d - c, a
    return ((x + p.pad + a) / p.px, (y + p.pad + c) / p.px)


# ---------------------------------------------------------------- meshes

def smooth_normals(s):
    v = np.array([tuple(q) for q in s.v]); t = np.array(s.t); e = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    n = e / np.maximum(1e-20, np.linalg.norm(e, axis=1, keepdims=True)); near = [[] for _ in v]
    for f, tri in enumerate(t):
        for a in tri: near[a].append(f)
    out = np.zeros((len(t), 3, 3)); lim = cos(radians(s.smooth))
    for f in range(len(t)):
        for k in range(3):
            g = np.array(near[t[f, k]]); g = g[n[g] @ n[f] > lim]; w = e[g].sum(0); out[f, k] = w / max(1e-20, np.linalg.norm(w))
    return out


def uvs(p, s, lod):
    out = np.zeros((len(s.t), 3, 2)); boxes = {}
    if (lod or p.area[(s.uv, s.ti[0])][5] is not s) and not (lod and s.own) and not getattr(s, "exact", False):
        for u3, i in zip(s.tu, s.ti):
            b = boxes.setdefault(i, [1e9, 1e9, -1e9, -1e9])
            for x, y in u3: b[0], b[1], b[2], b[3] = min(b[0], x), min(b[1], y), max(b[2], x), max(b[3], y)
    for f, (u3, i) in enumerate(zip(s.tu, s.ti)):
        key = (f"{s.uv}@{lod}" if lod and s.own else s.uv, i)
        if key not in p.area: raise SystemExit(f"tier {lod}: piece {key} of {s.name} is not in tier 0")
        for k in range(3): out[f, k] = spot(p, key, u3[k], boxes.get(i))
    return out


def mesh(p, name, parts, lod, move=None, mats=None):
    """one object from many parts; move(part) -> matrix"""
    vs, ts, us, ns, loc, pos, rnd, aux, mi = [], [], [], [], [], [], [], [], []; names = []
    for s in parts:
        if not s.t: continue
        m = move(s) if move else M(); k = len(vs); r = np.array(m.to_3x3())
        vs += [tuple(m @ q) for q in s.v]; ts += [(a + k, b + k, c + k) for a, b, c in s.t]
        us.append(uvs(p, s, lod)); ns.append((np.array(s.vn)[np.array(s.t)] if getattr(s, 'vn', None) is not None else smooth_normals(s)) @ r.T)
        loc += [tuple(q) for q in s.loc]; pos += [tuple(q) for q in s.v]; rnd += [s.rnd] * len(s.v); aux += s.aux
        if s.mat not in names: names.append(s.mat)
        mi += [names.index(s.mat)] * len(s.t)
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], ts)
    for x in names: me.materials.append(mats[x] if mats else None)
    me.polygons.foreach_set("material_index", np.array(mi, dtype=np.int32))
    me.uv_layers.new(name="UV0").data.foreach_set("uv", np.concatenate(us).astype(np.float32).ravel())
    for key, data in (("loc", loc), ("pos", pos)):
        me.attributes.new(key, "FLOAT_VECTOR", "POINT").data.foreach_set("vector", np.array(data, dtype=np.float32).ravel())
    for key, data in (("rnd", rnd), ("aux", aux)): me.attributes.new(key, "FLOAT", "POINT").data.foreach_set("value", np.array(data, dtype=np.float32))
    me.polygons.foreach_set("use_smooth", np.ones(len(ts), dtype=bool))
    me.normals_split_custom_set(np.concatenate(ns).reshape(-1, 3).tolist()); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    return ob


# ---------------------------------------------------------------- paint: a small language for shader nodes

class K:
    __slots__ = ("t", "o")
    def __init__(s, t, o): s.t, s.o = t, o
    def __add__(s, x): return s.t.math("ADD", s, x)
    __radd__ = __add__
    def __sub__(s, x): return s.t.math("SUBTRACT", s, x)
    def __rsub__(s, x): return s.t.math("SUBTRACT", x, s)
    def __mul__(s, x): return s.t.math("MULTIPLY", s, x)
    __rmul__ = __mul__
    def __truediv__(s, x): return s.t.math("DIVIDE", s, x)
    def __rtruediv__(s, x): return s.t.math("DIVIDE", x, s)
    def __neg__(s): return s.t.math("MULTIPLY", s, -1.0)
    def __pow__(s, x): return s.t.math("POWER", s, x)
    def hi(s, x): return s.t.math("MAXIMUM", s, x)
    def lo(s, x): return s.t.math("MINIMUM", s, x)
    def abs(s): return s.t.math("ABSOLUTE", s)
    def fract(s): return s.t.math("FRACT", s)
    def sin(s): return s.t.math("SINE", s)
    def sat(s): return s.t.math("ADD", s, 0.0, clamp=True)
    def inv(s): return s.t.math("SUBTRACT", 1.0, s, clamp=True)


class T:
    def __init__(s, mat):
        mat.use_nodes = True; s.nt = mat.node_tree; s.nt.nodes.clear(); s.keep = {}

    def new(s, kind, **a):
        n = s.nt.nodes.new(kind)
        for k, x in a.items(): setattr(n, k, x)
        return n

    def into(s, sock, x):
        if isinstance(x, K): s.nt.links.new(x.o, sock)
        elif x is not None: sock.default_value = x if not isinstance(x, tuple) else x[:len(sock.default_value)] if hasattr(sock.default_value, "__len__") else x[0]

    def once(s, key, make):
        if key not in s.keep: s.keep[key] = make()
        return s.keep[key]

    def math(s, op, a, b=None, c=None, clamp=False):
        n = s.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, x in enumerate((a, b, c)): s.into(n.inputs[i], x)
        return K(s, n.outputs[0])

    def vec(s, op, a, b=None, k=None):
        n = s.new("ShaderNodeVectorMath", operation=op); s.into(n.inputs[0], a)
        if b is not None: s.into(n.inputs[1], b)
        if k is not None: s.into(n.inputs["Scale"], k)
        return K(s, n.outputs["Value" if op in ("LENGTH", "DOT_PRODUCT", "DISTANCE") else "Vector"])

    def attr(s, name, vec=True):
        return s.once("a:" + name, lambda: K(s, s.new("ShaderNodeAttribute", attribute_name=name).outputs["Vector" if vec else "Fac"]))
    @property
    def loc(s): return s.attr("loc")
    @property
    def pos(s): return s.attr("pos")
    @property
    def rnd(s): return s.attr("rnd", False)
    @property
    def aux(s): return s.attr("aux", False)

    def xyz(s, v):
        n = s.new("ShaderNodeSeparateXYZ"); s.into(n.inputs[0], v); return [K(s, o) for o in n.outputs]

    def join(s, x, y, z=0.0):
        n = s.new("ShaderNodeCombineXYZ")
        for i, q in enumerate((x, y, z)): s.into(n.inputs[i], q)
        return K(s, n.outputs[0])

    def up(s): return s.once("up", lambda: s.xyz(K(s, s.new("ShaderNodeNewGeometry").outputs["Normal"]))[2])

    def noise(s, v, scale, detail=4.0, rough=.55, bend=0.0):
        if isinstance(scale, tuple): v, scale = s.vec("MULTIPLY", v, scale), 1.0
        n = s.new("ShaderNodeTexNoise"); s.into(n.inputs["Vector"], v)
        for k, x in (("Scale", scale), ("Detail", detail), ("Roughness", rough), ("Distortion", bend)): n.inputs[k].default_value = x
        return K(s, n.outputs[0])

    def cells(s, v, scale, kind="F1", out="Distance", rand=1.0):
        if isinstance(scale, tuple): v, scale = s.vec("MULTIPLY", v, scale), 1.0
        n = s.new("ShaderNodeTexVoronoi", feature=kind); s.into(n.inputs["Vector"], v); n.inputs["Scale"].default_value = scale
        if "Randomness" in n.inputs: n.inputs["Randomness"].default_value = rand
        return K(s, n.outputs[out])

    def step(s, x, lo, hi, a=0.0, b=1.0, kind="SMOOTHSTEP"):
        n = s.new("ShaderNodeMapRange", interpolation_type=kind, clamp=True)
        for i, q in enumerate((x, lo, hi, a, b)): s.into(n.inputs[i], q)
        return K(s, n.outputs[0])

    def mix(s, f, a, b, how="MIX"):
        n = s.new("ShaderNodeMix", data_type="RGBA", blend_type=how, clamp_factor=True); I = {i.identifier: i for i in n.inputs}
        s.into(I["Factor_Float"], f); s.into(I["A_Color"], a); s.into(I["B_Color"], b)
        return K(s, next(o for o in n.outputs if o.identifier == "Result_Color"))

    def lerp(s, f, a, b): return s.step(f, 0.0, 1.0, a, b, "LINEAR")
    def dim(s, c, k): return s.vec("SCALE", c, k=k)

    def ao(s, dist, inside=False, n=8):
        q = s.new("ShaderNodeAmbientOcclusion", samples=n, inside=inside); q.inputs["Distance"].default_value = dist
        return K(s, q.outputs["AO"])

    def cavity(s, dist=.02): return s.once(f"c{dist}", lambda: s.ao(dist).inv())
    def edge(s, dist=.005): return s.once(f"e{dist}", lambda: s.ao(dist, True).inv())

    def image(s, path, x, y):
        """a mask painted by a script; x, y from 0 to 1"""
        im = bpy.data.images.load(path, check_existing=True); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"
        n = s.new("ShaderNodeTexImage", extension="CLIP", interpolation="Cubic"); n.image = im; s.into(n.inputs[0], s.join(x, y))
        q = s.new("ShaderNodeSeparateColor"); s.nt.links.new(n.outputs["Color"], q.inputs[0])
        return [K(s, o) for o in q.outputs] + [K(s, n.outputs["Alpha"])]


class Skin(dict):
    """color, metal, rough, h (height in metres), bev (radius of rounded edges), glow"""


def wire(t, k, mode, target=None):
    nt = t.nt
    for n in [n for n in nt.nodes if n.get("end")]: nt.nodes.remove(n)
    def new(kind): n = nt.nodes.new(kind); n["end"] = 1; return n
    out = new("ShaderNodeOutputMaterial")
    def emit(x): e = new("ShaderNodeEmission"); t.into(e.inputs["Color"], x); nt.links.new(e.outputs[0], out.inputs[0])
    if mode == "color": emit(k["color"])
    elif mode == "mr":
        c = new("ShaderNodeCombineColor")
        for i, x in enumerate((k["metal"], k["rough"], k.get("wet", 0.0))): t.into(c.inputs[i], x)
        emit(K(t, c.outputs[0]))
    elif mode == "glow": emit(k.get("glow") or (0.0, 0.0, 0.0, 1.0))
    elif mode == "ao":
        a = new("ShaderNodeAmbientOcclusion"); a.samples = 16; a.inputs["Distance"].default_value = k.get("reach", .12); emit(K(t, a.outputs["Color"]))
    else:
        b = new("ShaderNodeBsdfPrincipled"); bv = new("ShaderNodeBevel"); bv.samples = 8; bv.inputs["Radius"].default_value = k.get("bev", .002)
        bp = new("ShaderNodeBump"); bp.inputs["Strength"].default_value = 1.0; bp.inputs["Distance"].default_value = 1.0
        t.into(bp.inputs["Height"], k.get("h", 0.0)); nt.links.new(bv.outputs[0], bp.inputs["Normal"]); nt.links.new(bp.outputs[0], b.inputs["Normal"])
        nt.links.new(b.outputs[0], out.inputs[0])
        if mode == "full":
            for key, x in (("Base Color", k["color"]), ("Metallic", k["metal"]), ("Roughness", k["rough"])): t.into(b.inputs[key], x)
    if target:
        for q in nt.nodes: q.select = False
        n = new("ShaderNodeTexImage"); n.image = target; n.select = True; nt.nodes.active = n


# ---------------------------------------------------------------- the paints of the family

def iron(t, tone=("#3E4547", "#5A6365"), rust=.5, soil=.0, forged=1.0, shine=.40, grass=0.0, edge=1.0, reach=.03):
    """dark steel that begins to rust; the colours of the generator and the fence"""
    P, L = t.pos, t.loc; big, mid, fine = t.noise(P, 6.5, 4), t.noise(L, 24, 5), t.noise(L, 95, 3)
    cav, ed = t.cavity(reach), t.edge(.005)
    r = t.step(big * .55 + mid * .45 + cav * .38 - ed * .10 + (rust - .5) * .55, .50, .66)
    wear = t.step(ed + mid * .5 - .25, .18, .52) * edge
    c = t.mix(mid, hx(tone[0]), hx(tone[1])); rc = t.mix(t.step(fine * .5 + mid * .6, .38, .74), hx("#46291C"), hx("#8E5230"))
    rc = t.mix(t.step(t.noise(L, 160, 2), .62, .75) * .6, rc, hx("#B0733E"))
    c = t.mix(r, c, rc); bare = (wear * (r * .55).inv()).sat(); c = t.mix(bare, c, hx("#8F9797"))
    metal, rough = t.lerp((r - bare).sat(), 1.0, .05), t.lerp((r - bare).sat(), t.lerp(mid, shine, shine + .22), t.lerp(fine, .78, .95))
    rough = t.lerp(bare, rough, .30)
    h = t.cells(L, 60, "SMOOTH_F1") * (.0011 * forged) + mid * .0004 + r * (fine * .0007) - t.step(t.noise(L, 130, 2), .62, .8) * r * .0006
    k = Skin(color=c, metal=metal, rough=rough, h=h, bev=.0016)
    return dirt(t, k, soil, grass)


def dirt(t, k, soil=.4, grass=0.0, low=0.0, high=.06, color=("#2A2119", "#4A3A28"), reach=.03):
    """soil in the corners and near the ground, a green film on what looks up"""
    if soil <= 0 and grass <= 0: return k
    z = t.xyz(t.pos)[2]; n, f = t.noise(t.pos, 17, 5), t.noise(t.pos, 70, 4); cav = t.cavity(reach)
    m = t.step(cav * .55 + t.step(z, low, high, .42, 0.0) + n * .5 + f * .16 + (soil - .5) * .7, .62, .80)
    if grass:
        g = t.step(t.noise(t.pos, 11, 4) + t.up() * .16 + cav * .12 + (grass - .5) * .5, .52, .72) * m.inv()
        k["color"] = t.mix(g * .8, k["color"], t.mix(f, hx("#3C4522"), hx("#6E7638"))); k["metal"] = k["metal"] * (g * .85).inv(); k["rough"] = t.lerp(g * .8, k["rough"], .86)
    k["color"] = t.mix(m, k["color"], t.mix(f, hx(color[0]), hx(color[1]))); k["metal"] = k["metal"] * m.inv() if isinstance(k["metal"], K) else k["metal"]
    k["rough"] = t.lerp(m, k["rough"], .95); k["h"] = (k["h"] if k.get("h") is not None else 0.0) + m * (.0009 + f * .0012)
    return k


def paint(t, base="#4A5A3E", under="#7B7E74", chips=.5, rust=.5, grime=.5, rough=.56, scale=1.0, marks=None, fade=.5, low=None):
    """enamel over primer over steel. marks: (bare, rust, line) masks painted by hand"""
    P, L = t.pos, t.loc; cav, ed = t.cavity(.035), t.edge(.006)
    big, mid, hi_, fine = t.noise(P, 4.2 * scale, 4), t.noise(P, 15 * scale, 5), t.noise(L, 48 * scale, 5, .62), t.noise(L, 150, 3)
    field = hi_ * .62 + big * .22 + ed * .42 + (chips - .5) * .34; hand = marks[0] if marks else 0.0
    one, two = t.step(field + hand * .8, .60, .625), t.step(field + hand * .62, .665, .70)
    c = t.mix(big, t.dim(hx(base), .80), t.dim(hx(base), 1.17)); c = t.mix(t.step(mid, .35, .75) * .35 * fade, c, hx("#8B9080"))
    c = t.mix(t.step(t.up(), .5, .95) * .30 * fade, c, hx("#9DA095"))
    run = t.noise(P, (26, 26, 1.7), 4); c = t.mix(t.step(run + mid * .3, .58, .86) * grime * .75, c, hx("#2B2A20"))
    c = t.mix(t.step(cav + mid * .35, .40, .85) * grime * 1.1, c, hx("#26231B"))
    if marks and len(marks) > 2: c = t.mix(marks[2] * t.step(hi_, .40, .54), c, hx("#A08A4C"))
    r = t.step(field + hand * .5 + (rust - .5) * .16, .555, .665); c = t.mix(r * .62, c, hx("#6B3E26"))
    if marks: c = t.mix(marks[1] * t.step(mid + fine * .3, .22, .7), c, hx("#744227"))
    c = t.mix(one, c, hx(under)); eat = t.step(mid * .6 + fine * .4 + (rust - .5) * .8, .40, .62)
    c = t.mix(two, c, t.mix(eat, hx("#6B7476"), t.mix(fine, hx("#4E2C1C"), hx("#8E5230"))))
    bare = two * eat.inv(); metal = bare * .95
    ro = t.lerp(t.step(t.noise(P, 30, 4), .3, .7), rough - .07, rough + .12); ro = t.lerp(r * .6, ro, .8); ro = t.lerp(two, ro, t.lerp(eat, .34, .9))
    ro = t.lerp(t.step(cav, .3, .8) * grime, ro, .86)
    h = one * -.00035 - two * .00025 + two * eat * fine * .0006 + t.noise(L, 260, 2) * .00006 + t.noise(P, 7, 2) * .0012
    k = Skin(color=c, metal=metal, rough=ro, h=h, bev=.003)
    return dirt(t, k, .45, 0, *low) if low else k


def brass(t, patina=.5, shine=.34):
    P, L = t.pos, t.loc; mid, fine = t.noise(L, 30, 5), t.noise(L, 120, 3); cav, ed = t.cavity(.015), t.edge(.004)
    c = t.mix(mid, hx("#9A7A45"), hx("#BE9A60")); g = t.step(cav * .8 + mid * .5 + t.noise(P, 9, 4) * .4 + (patina - .5) * .6, .55, .82)
    c = t.mix(g, c, t.mix(fine, hx("#3F3A24"), hx("#4F6E5C"))); w = t.step(ed + mid * .3, .30, .6); c = t.mix(w * .8, c, hx("#DDBB80"))
    bare = (g - w).sat().inv()
    return Skin(color=c, metal=t.lerp(bare, .15, 1.0), rough=t.lerp(bare, .78, t.lerp(mid, shine, shine + .16)), h=mid * .0003 + g * fine * .0004, bev=.0012)


def wood(t, light="#8A6A4C", dark="#4F3D31", grey="#77756E", old=.55, damp=(0.0, .5), green=0.0, cracks=.5, ring=.0085, stain=.6, marks=None, wet=1.0, saw=0.0):
    """boards cut from a round trunk: the rings lie around a heart beside the board, so faces and ends belong together"""
    L, P = t.loc, t.pos; x, y, z = t.xyz(L)
    bend = t.noise(L, (.7, 5, 5), 3); r = t.vec("LENGTH", t.join(0.0, y + (bend - .5) * .030, z + (t.noise(L, (.55, 4, 4), 2) - .5) * .024))
    knot = t.cells(L, (2.1, 7.5, 7.5)); kn = t.step(knot, .30, .10); r = r + kn * .012
    f = (r / ring).fract(); late = t.step(f, .45, .90) * t.step(f, .94, 1.0, 1.0, 0.0)
    fib, fine = t.noise(L, (9, 210, 210), 3, .6), t.noise(L, (30, 520, 520), 2)
    tone = (late * .50 + fib * .55 + (t.rnd - .5) * .45 - .06).sat(); c = t.mix(tone, hx(light), hx(dark))
    age = t.step(t.noise(P, 3.4, 4) * .8 + fib * .45 + (old - .5) * .8, .42, .86); c = t.mix(age * .85, c, t.dim(hx(grey), .72 + fib * .6))
    c = t.mix(t.step(knot, .13, .05) * .85, c, hx("#2C1B12")); cav, ed = t.cavity(.045), t.edge(.008)
    split = t.noise(L, (1.5, 62, 62), 3, .5); crack = t.step((split - .5).abs(), .004 + .014 * cracks, .0, 0.0, 1.0) * t.step(t.noise(L, (2.2, 16, 16), 2), .50, .62) if cracks else t.noise(L, 1, 0) * 0.0
    c = t.mix(t.step(ed + fib * .5, .42, .82) * .55, c, t.dim(hx(light), 1.25)); c = t.mix(t.step(cav, .22, .8) * .8, c, hx("#1D1714"))
    near = t.ao(.011).inv(); c = t.mix(t.step(near, .30, .75) * stain * .8, c, hx("#42291A")); c = t.mix(crack * .9, c, hx("#130E0B"))
    pz = t.xyz(P)[2]; d = t.step(pz + (t.noise(P, 6, 4) - .5) * .22, damp[0], damp[1], 1.0, 0.0) if damp else None
    ro = t.lerp(fib, .70, .86)
    if d is not None: c = t.mix(d * .55 * wet, c, t.dim(c, .45)); ro = t.lerp(d * .4 * wet, ro, .55)
    if green:
        g = t.step(t.noise(P, 8, 5) * .8 + cav * .25 + t.up() * .10 + (d * .22 if d is not None else 0.0) + (green - .5) * .5, .50, .74); c = t.mix(g * .75, c, t.mix(fib, hx("#2F3A20"), hx("#5F6B34"))); ro = t.lerp(g, ro, .92)
    h = late * -.0002 + fib * .0007 + fine * .0002 - crack * .0022 - t.step(knot, .13, .04) * .0005 + t.noise(L, (3, 24, 24), 2) * .0012
    if saw: h = h + ((x + (t.noise(L, 4, 1) - .5) * .02) / .0065 * tau).sin() * .00016 * saw
    if marks: c = marks(t, c, fib)
    return Skin(color=c, metal=0.0, rough=ro, h=h, bev=.0022)


def cloth(t, base="#5E5A3E", light="#8F8A78", dark="#2C281E", wet=.4, weave=.0034, low=(0.0, .16)):
    L, P = t.loc, t.pos; x, y, z = t.xyz(L); mid, big = t.noise(L, 11, 5), t.noise(P, 5, 4); cav, ed = t.cavity(.03), t.edge(.006)
    a, b = (x / weave * tau).sin(), ((y + z) / weave * tau).sin(); w = (a * b + 1.0) * .5
    c = t.mix(mid, t.dim(hx(base), .74), t.dim(hx(base), 1.22)); c = t.mix(t.step(ed + mid * .4, .32, .75) * .6, c, hx(light)); c = t.mix(w * .16, c, hx(dark))
    c = t.mix(t.step(cav + mid * .3, .35, .9) * .8, c, hx(dark)); d = t.step(t.xyz(P)[2] + (big - .5) * .14, low[0], low[1], 1.0, 0.0)
    c = t.mix((d * wet * 1.2).sat() * .8, c, hx("#221E15"))
    return Skin(color=c, metal=0.0, rough=t.lerp(d * wet, .92, .74), h=w * .00035 + mid * .0012, bev=.002)


def leather(t, base="#4A2C1C", worn="#8A6240"):
    L = t.loc; mid = t.noise(L, 14, 5); cr = t.cells(L, 130, "DISTANCE_TO_EDGE"); ed, cav = t.edge(.005), t.cavity(.02)
    c = t.mix(mid, t.dim(hx(base), .7), t.dim(hx(base), 1.35)); c = t.mix(t.step(ed + mid * .5, .35, .8) * .75, c, hx(worn)); c = t.mix(t.step(cr, .05, .0) * .5, c, hx("#1C110B"))
    c = t.mix(t.step(cav, .3, .9) * .8, c, hx("#1A120C"))
    return Skin(color=c, metal=0.0, rough=t.lerp(mid, .48, .74), h=t.step(cr, .0, .12) * .0004 + mid * .0008, bev=.0018)


def rope(t, base="#8A7853", dark="#3E3322", pitch=.030, strands=3, r=.011):
    L = t.loc; x, y, z = t.xyz(L); a = t.math("ARCTAN2", z, y)
    s = ((a * float(strands) + x / pitch * tau).sin() + 1.0) * .5; f = t.noise(L, (60, 260, 260), 3); mid = t.noise(L, 13, 4)
    c = t.mix(mid * .7 + f * .3, hx(base), t.dim(hx(base), .62)); c = t.mix(t.step(s, .45, .0) * .9, c, hx(dark))
    return Skin(color=c, metal=0.0, rough=.93, h=(s ** .6) * .0022 + f * .0004, bev=.001)


def plain(color, metal=0.0, rough=.8, vary=.25, h=.0005, bev=.0012, scale=30):
    def make(t):
        n, f = t.noise(t.loc, scale, 4), t.noise(t.loc, scale * 5, 3)
        c = t.mix(n, t.dim(hx(color), 1 - vary), t.dim(hx(color), 1 + vary)); c = t.mix(t.step(t.cavity(.02), .3, .9) * .6, c, hx("#1E1912"))
        return Skin(color=c, metal=metal, rough=t.lerp(f, rough - .06, min(1, rough + .06)), h=n * h + f * h * .4, bev=bev)
    return make


soil_skin = plain("#4A3A28", 0, .96, .45, .0035, .003, 45)


def grass_skin(t):
    x = t.xyz(t.loc)[0]; n = t.noise(t.loc, (12, 300, 300), 2)
    c = t.mix(t.rnd, hx("#66703A"), hx("#8C8248")); c = t.mix(n * .6, c, hx("#3B4522")); c = t.mix(t.aux * .5, c, hx("#A08D58"))
    return Skin(color=c, metal=0.0, rough=.78, h=n * .0003, bev=.0004)


# ---------------------------------------------------------------- baking on the processor

def stage(threads=4, card=False):
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"
    sc.render.threads_mode = "FIXED"; sc.render.threads = threads; sc.view_settings.view_transform = "Standard"; sc.unit_settings.system = "METRIC"
    if card:      # gpu=1: the graphics card does the same in a tenth of the time
        c = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP", "METAL"):
            try: c.compute_device_type = kind; c.refresh_devices()
            except TypeError: continue
            for d in c.devices: d.use = d.type == kind
            if any(d.use for d in c.devices): sc.cycles.device = "GPU"; sc.cycles.denoising_use_gpu = True; sc.cycles.denoiser = "OPTIX" if kind == "OPTIX" else "OPENIMAGEDENOISE"; print("on the card:", kind, flush=True); break
    return sc


def unique(p):
    seen, one, more = {}, [], []
    for s in p.tiers[0]:
        if p.groups[s.group]["ghost"] and s.uv in seen: continue
        (one if seen.setdefault(s.uv, s) is s else more).append(s)
    return one, more


def bake(p, spp=(9, 6, 12), paints=None):
    sc = bpy.context.scene; px = p.px; t0 = time.time(); mats, skins = {}, {}
    for name, make in p.mats.items():
        m = mats[name] = bpy.data.materials.new(name); t = T(m); skins[name] = (t, make(t))
    one, more = unique(p); move = lambda s: p.pose(s.group)
    late, late_more = [s for s in one if getattr(s, "late", 0)], [s for s in more if getattr(s, "late", 0)]; one, more = [s for s in one if s not in late], [s for s in more if s not in late_more]      # late: throws no shade on the paint of the others, because those are used in many places
    body = mesh(p, "PAINT", [p.dense.get(s.name, s) for s in one], 0, move, mats)
    lates = [mesh(p, n, x, 0, move, mats) for n, x in (("LATE", late), ("LATE MORE", late_more)) if x]
    folds = [(mesh(p, "NEAR " + s.name, [s], 0, move, {s.mat: bpy.data.materials.new("near " + s.name)}), mesh(p, "DENSE " + s.name, [p.dense[s.name]], 0, move, mats)) for s in one if s.name in p.dense]
    for q in folds:
        for o in q: o.hide_render = True
    rest = mesh(p, "MORE", more, 0, move, mats) if more else None; cage_, reach_ = getattr(p, "near", (.04, .12))
    if p.ground is not None:
        g = bpy.data.meshes.new("GROUND"); r = 3; g.from_pydata([(-r, -r, p.ground), (r, -r, p.ground), (r, r, p.ground), (-r, r, p.ground)], [], [(0, 1, 2, 3)]); o = bpy.data.objects.new("GROUND", g); bpy.context.collection.objects.link(o)
    far = [s for l in (1, 2) for s in p.tiers[l] if s.own]; low = None; out = {}
    if far: low = [(l, mesh(p, f"FAR{l}", [s for s in far if s in p.tiers[l]], l, move, {n: bpy.data.materials.new("far_" + n) for n in p.mats})) for l in (1, 2) if any(s in p.tiers[l] for s in far)]
    glow = any("glow" in k for _, k in skins.values())
    for mode, n in (("color", spp[0]), ("mr", spp[0]), ("normal", spp[1]), ("ao", spp[2])) + ((("glow", 4),) if glow else ()):
        im = bpy.data.images.new(mode, px, px, alpha=True, float_buffer=True); im.colorspace_settings.name = "Non-Color"; sc.cycles.samples = n
        for name, (t, k) in skins.items(): wire(t, k, mode, im)
        def go(ob, src=None, cage=cage_, reach=reach_):
            bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); ob.hide_render = False
            if src: src.select_set(True)
            if src is body and rest: rest.select_set(True)
            bpy.context.view_layer.objects.active = ob
            im.pixels.foreach_set(np.full(px * px * 4, -7, dtype=np.float32))      # what keeps this number was not painted
            bpy.ops.object.bake(type="NORMAL" if mode == "normal" else "EMIT", margin=0, use_clear=False, normal_space="TANGENT", use_selected_to_active=bool(src), cage_extrusion=cage if src else 0, max_ray_distance=reach if src else 0)
            a = np.empty(px * px * 4, dtype=np.float32); im.pixels.foreach_get(a); a = a.reshape(px, px, 4); a[..., 3] = a[..., 0] > -1; return a
        for _, o in low or []: o.hide_render = True
        for o in lates: o.hide_render = True
        a = go(body).copy()
        if lates:
            for o in lates: o.hide_render = False
            b = go(lates[0]); hit = b[..., 3] > .5; a[hit] = b[hit]
        def aim(o):
            for m in o.data.materials:
                m.use_nodes = True
                for q in m.node_tree.nodes: q.select = False
                n_ = m.node_tree.nodes.new("ShaderNodeTexImage"); n_.image = im; n_.select = True; m.node_tree.nodes.active = n_
        if mode == "normal" and folds:
            body.hide_render = True
            for o, src in folds:
                src.hide_render = False; aim(o); b = go(o, src, .012, .035); hit = b[..., 3] > .5; a[hit] = b[hit]; o.hide_render = src.hide_render = True
            body.hide_render = False
        for l, o in low or []:
            aim(o); b = go(o, body); hit = b[..., 3] > .5; a[hit] = b[hit]; o.hide_render = True
        out[mode] = a; print(time.strftime("%H:%M:%S"), f"  {mode}: {n} samples, {time.time() - t0:.0f} s, covered {(a[..., 3] > .5).mean():.0%}", flush=True)
    os.makedirs(f"{OUT}/bake", exist_ok=True); np.savez(f"{OUT}/bake/{p.id}.npz", **out)
    return out


# ---------------------------------------------------------------- delivery

def groups_of(p, lod): return [g for g in p.groups if any(s.group == g and s.t for s in p.tiers[lod])]


def export(p, short):
    """one FBX per tier. Vertices lie around the pivot of their child, the half turn makes the front look to Unity's -Z."""
    info = dict(id=p.id, px=p.px, scale=p.scale, tiers=[], groups={}, notes=p.notes); flip = M.Rotation(pi, 4, "Z"); os.makedirs(f"{OUT}/fbx", exist_ok=True)
    if getattr(p, "names", None):          # loot of the atlas: one single object per file with the names the file has always had
        for lod, (obj, geo) in enumerate(p.names):
            bpy.ops.object.select_all(action="DESELECT"); ob = mesh(p, "tmp", p.tiers[lod], lod, lambda s: flip); ob.name = obj; ob.data.name = geo; assert (ob.name, ob.data.name) == (obj, geo)
            ob.data.materials.clear(); [ob.data.materials.append(bpy.data.materials.get(n) or bpy.data.materials.new(n)) for n in p.slots]; ob.data.polygons.foreach_set("material_index", np.zeros(len(ob.data.polygons), dtype=np.int32))
            for a in ("loc", "pos", "rnd", "aux"): ob.data.attributes.remove(ob.data.attributes[a])
            co = np.array([v.co[:] for v in ob.data.vertices]); lo, hi = co.min(0), co.max(0); ob.select_set(True); path = f"{OUT}/fbx/{p.id}{'' if not lod else f'_LOD{lod}'}.fbx"
            bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, bake_anim=False, add_leaf_bones=False,
                                     axis_forward="-Z", axis_up="Y", bake_space_transform=True, global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS")
            info["tiers"].append(dict(file=os.path.basename(path), tris=len(ob.data.polygons), parts=dict(Body=dict(mesh=obj, tris=len(ob.data.polygons), verts=len(co), min=[-hi[0], lo[2], -hi[1]], max=[-lo[0], hi[2], -lo[1]])))); bpy.data.objects.remove(ob)
        json.dump(info, open(f"{OUT}/fbx/{p.id}.json", "w"), indent=1); print("tiers:", *[(t["tris"], [round(x, 4) for x in t["parts"]["Body"]["min"] + t["parts"]["Body"]["max"]]) for t in info["tiers"]], sep="\n  ", flush=True); return info
    for lod in (0, 1, 2):
        bpy.ops.object.select_all(action="DESELECT"); rows = {}; made = []
        for g in groups_of(p, lod):
            piv = p.groups[g]["pivot"]; ob = mesh(p, f"{short}_{g}_LOD{lod}", [s for s in p.tiers[lod] if s.group == g], lod, lambda s: flip @ M.Translation(-piv))
            while len(ob.data.materials) > 1: ob.data.materials.pop()
            ob.data.polygons.foreach_set("material_index", np.zeros(len(ob.data.polygons), dtype=np.int32))
            for a in ("loc", "pos", "rnd", "aux"): ob.data.attributes.remove(ob.data.attributes[a])
            co = np.array([v.co[:] for v in ob.data.vertices]); lo, hi = co.min(0), co.max(0); ob.select_set(True); made.append(ob)
            rows[g] = dict(mesh=ob.name, tris=len(ob.data.polygons), verts=len(ob.data.vertices), min=[-hi[0], lo[2], -hi[1]], max=[-lo[0], hi[2], -lo[1]])
        path = f"{OUT}/fbx/{p.id}{'' if not lod else f'_LOD{lod}'}.fbx"
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, bake_anim=False, add_leaf_bones=False,
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS")
        info["tiers"].append(dict(file=os.path.basename(path), tris=sum(r["tris"] for r in rows.values()), parts=rows))
        for o in made: bpy.data.objects.remove(o)
    for g, G in p.groups.items():
        if any(s.group == g for l in p.tiers.values() for s in l): info["groups"][g] = dict(pivot=[G["pivot"].x, G["pivot"].z, G["pivot"].y], parent=G["parent"])
    json.dump(info, open(f"{OUT}/fbx/{p.id}.json", "w"), indent=1)
    print("tiers:", *[f"{t['tris']} ({', '.join(f'{g} {r['tris']}' for g, r in t['parts'].items())})" for t in info["tiers"]], sep="\n  ", flush=True)
    return info


# ---------------------------------------------------------------- looking at it

def painted(p, clay=False):
    """the finished pictures on the meshes, as the engine will show them: without the back of a face. clay: only the shape, backs in magenta"""
    m = bpy.data.materials.new("FINAL"); t = T(m); out = t.new("ShaderNodeOutputMaterial"); b = t.new("ShaderNodeBsdfPrincipled"); d = f"{OUT}/png/{p.id}"
    mx, geo, back = t.new("ShaderNodeMixShader"), t.new("ShaderNodeNewGeometry"), t.new("ShaderNodeEmission" if clay else "ShaderNodeBsdfTransparent"); L = t.nt.links; L.new(geo.outputs["Backfacing"], mx.inputs[0]); L.new(b.outputs[0], mx.inputs[1]); L.new(back.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], out.inputs[0])
    if clay: back.inputs[0].default_value = (1, 0, .8, 1); b.inputs["Base Color"].default_value = (.42, .40, .36, 1); b.inputs["Roughness"].default_value = .6; return m
    def tex(kind, srgb): n = t.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(f"{d}_{kind}.png"); n.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; n.image.alpha_mode = "CHANNEL_PACKED"; return n
    c, ms, nm, ao = tex("BaseColor", 1), tex("MetallicSmoothness", 0), tex("Normal", 0), tex("Occlusion", 0)
    t.nt.links.new(t.mix(.55, K(t, c.outputs[0]), t.mix(1.0, K(t, c.outputs[0]), K(t, ao.outputs[0]), "MULTIPLY")).o, b.inputs["Base Color"])
    t.nt.links.new(t.xyz(K(t, ms.outputs[0]))[0].o, b.inputs["Metallic"]); t.nt.links.new((1.0 - K(t, ms.outputs[1])).o, b.inputs["Roughness"])
    nn = t.new("ShaderNodeNormalMap"); t.nt.links.new(nm.outputs[0], nn.inputs["Color"]); t.nt.links.new(nn.outputs[0], b.inputs["Normal"])
    if os.path.exists(f"{d}_Emission.png"): e = tex("Emission", 1); t.nt.links.new(e.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = p.__dict__.get("lit", 0); b.name = "LOOK"
    return m


def look(p, shots, size=(960, 640), spp=40, only=None, clay=False):
    """shots: name -> dict(eye, at, light='day'|'torch', lit=how strong the lamp shines, lod, show=[groups], pose={group: rot}, fov)"""
    sc = bpy.context.scene; final = painted(p, clay); os.makedirs(f"{OUT}/look", exist_ok=True)
    sc.render.resolution_x, sc.render.resolution_y = size; sc.cycles.samples = spp; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 5; sc.view_settings.exposure = 0
    for ob in list(bpy.data.objects): bpy.data.objects.remove(ob)
    w = bpy.data.worlds.new("sky"); sc.world = w; w.use_nodes = True; bg = w.node_tree.nodes["Background"] if "Background" in w.node_tree.nodes else w.node_tree.nodes.new("ShaderNodeBackground")
    gm = bpy.data.materials.new("floor"); t = T(gm); o = t.new("ShaderNodeOutputMaterial"); b = t.new("ShaderNodeBsdfPrincipled"); t.nt.links.new(b.outputs[0], o.inputs[0]); q = K(t, t.new("ShaderNodeTexCoord").outputs["Object"])
    t.into(b.inputs["Base Color"], t.mix(t.step(t.noise(q, 9, 8, .7), .4, .62), hx("#2E3220"), hx("#4D4632"))); b.inputs["Roughness"].default_value = .95
    bp = t.new("ShaderNodeBump"); t.into(bp.inputs["Height"], t.noise(q, 40, 6) * .02); bp.inputs["Distance"].default_value = 1.0; t.nt.links.new(bp.outputs[0], b.inputs["Normal"])
    g = bpy.data.meshes.new("floor"); g.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)]); g.materials.append(gm); fl = bpy.data.objects.new("floor", g); bpy.context.collection.objects.link(fl)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.sensor_fit = "VERTICAL"
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); bpy.context.collection.objects.link(sun); sun.rotation_euler = Euler((radians(48), 0, radians(38))); sun.data.angle = radians(6)
    lamp = bpy.data.objects.new("lamp", bpy.data.lights.new("lamp", "SPOT")); bpy.context.collection.objects.link(lamp); lamp.data.spot_size = radians(52); lamp.data.spot_blend = .7; lamp.data.shadow_soft_size = .02; lamp.data.color = (.867, .949, 1)
    built = {}
    for name, S in shots.items():
        if only and name not in only: continue
        lod, show, pose = S.get("lod", 0), S.get("show"), S.get("pose", {})
        for ob in built.values(): ob.hide_render = True
        for g_ in groups_of(p, lod):
            if show and g_ not in show or not show and p.groups[g_]["ghost"]: continue
            key = (lod, g_)
            if key not in built:
                built[key] = mesh(p, f"L{lod}{g_}", [s for s in p.tiers[lod] if s.group == g_], lod); m_ = built[key].data.materials; m_.clear(); m_.append(final); built[key].data.polygons.foreach_set("material_index", np.zeros(len(built[key].data.polygons), dtype=np.int32))
            ob = built[key]; ob.hide_render = False; mat = M(); at = g_
            while at:
                G = p.groups[at]
                if at in pose: mat = M.Translation(G["pivot"]) @ turn(pose[at]) @ M.Translation(-G["pivot"]) @ mat
                at = G["parent"]
            ob.matrix_world = M.Translation(S.get("off", (0, 0, 0))) @ mat
        fl.location.z = S.get("floor", 0); eye, to = V(S["eye"]), V(S["at"]); cam.location = eye; cam.rotation_euler = (to - eye).to_track_quat("-Z", "Y").to_euler(); cam.data.angle = radians(S.get("fov", 60)); cam.data.clip_start = .02
        if "LOOK" in final.node_tree.nodes: final.node_tree.nodes["LOOK"].inputs["Emission Strength"].default_value = S.get("lit", p.__dict__.get("lit", 0))
        day = S.get("light", "day") == "day"; sun.data.energy = 3.6 if day else 0; sun.hide_render = not day; lamp.hide_render = day
        c = hx("#A9BCC6") if day else hx("#0F222B"); bg.inputs[0].default_value = c; bg.inputs[1].default_value = 1.05 if day else .22
        lamp.location = eye + V((.18, 0, -.22)); lamp.rotation_euler = (to - lamp.location).to_track_quat("-Z", "Y").to_euler(); lamp.data.energy = S.get("power", 190) * max(.35, (to - eye).length ** 1.35 / 3)
        sc.render.filepath = f"{OUT}/look/{p.id}_{'clay ' if clay else ''}{name}.png"; sc.render.image_settings.file_format = "PNG"; t0 = time.time(); bpy.ops.render.render(write_still=True); print(f"  look {name} {time.time() - t0:.0f} s", flush=True)


def options():
    a = dict(x.split("=", 1) for x in sys.argv[sys.argv.index("--") + 1:] if "=" in x) if "--" in sys.argv else {}
    return int(a.get("px", 1024)), a.get("do", "bake,export").split(","), int(a.get("threads", 4)), a


def run(p, build, short, shots, pad=None, spp=None):
    px, do, threads, a = options(); stage(threads, a.get("gpu") == "1"); p.planes = {}; t0 = time.time()
    for lod in (0, 1, 2): p.lod = lod; p.now = "Body"; p.M = M(); build(p)
    p.lod = 0; arrange(p, px, pad or max(3, px // 170)); info = export(p, short)
    if "bake" in do: bake(p, spp or ((9, 6, 12) if px <= 1024 or a.get("gpu") == "1" else (4, 3, 6))); subprocess.run([os.environ.get("PY", "python"), f"{HERE}/pictures.py", p.id, str(a.get("out", px))], check=True)
    if "clay" in do: look(p, shots, tuple(int(x) for x in a.get("size", "520x380").split("x")), int(a.get("spp", 4)), a["only"].split(",") if "only" in a else None, True)
    if "look" in do: look(p, shots, tuple(int(x) for x in a.get("size", "960x640").split("x")), int(a.get("spp", 40)), a["only"].split(",") if "only" in a else None)
    print(f"{p.id} done in {time.time() - t0:.0f} s", flush=True)
    return info
