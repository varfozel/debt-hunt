"""The two fire rings: cold (V02, ash and half burnt branches) and warm (V01, a stack of branches over embers).   python ring.py PROJECT OUT"""
import os, sys, shutil
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ["SPLIT"]]
import numpy as np, plain, split, keep
from sheet import R, REACH, SMALL, uv
from form import stones, height
PROJECT, OUT = sys.argv[1:3]; up = np.array([0, 1., 0]); unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def flat(P): n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); return np.repeat(unit(n)[:, None], 3, 1)


def ash(radii, k, seed):
    r = np.array(radii); a = np.arange(k + 1) * 2 * np.pi / k; X, Z = r[:, None] * np.cos(a), r[:, None] * np.sin(a); Y = height(X, Z, seed); Y[-1] = 0; e = 1e-3; N = unit(np.stack([-(height(X + e, Z, seed) - height(X - e, Z, seed)) / (2 * e), np.ones_like(X), -(height(X, Z + e, seed) - height(X, Z - e, seed)) / (2 * e)], -1)); P = np.stack([X, Y, Z], -1); T = []
    for i in range(len(r) - 1):
        for j in range(k):
            if r[i] > 0: T += [[(i, j), (i + 1, j), (i + 1, j + 1)], [(i, j), (i + 1, j + 1), (i, j + 1)]]
            else: T.append([(0, j), (1, j), (1, j + 1)])
    T = np.array(T); p, n = P[T[..., 0], T[..., 1]], N[T[..., 0], T[..., 1]]; s = np.where((T[..., 1].mean(1) + 1e-6) % k < k / 2, 1, -1)[:, None]; return p, n, uv("ash", (p[..., 0] * s + REACH) / (2 * REACH), np.clip(p[..., 2] * s / REACH, 0, 1), 0)


def stick(a, b, rad, tile, k, n, seed, u0=0., u1=1., bend=.02):
    """from a (bark) to b (burnt)"""
    g = np.random.default_rng(seed); a, b = np.array(a, float), np.array(b, float); t = np.linspace(0, 1, n + 1); d = unit(b - a); s1 = unit(np.cross(d, up)); s2 = np.cross(s1, d); wave = np.sin(np.pi * t)[:, None] * bend * g.uniform(-1, 1) + (np.sin(2 * np.pi * t + g.uniform(0, 6)) - np.sin(g.uniform(0, 6)))[:, None] * bend * .15; mid = a + (b - a) * t[:, None] + s1 * wave + s2 * wave * .4; thin = rad * (1 - .18 * t) * np.where(t > .97, .62, 1); w = np.arange(k + 1) * 2 * np.pi / k; rough = 1 + g.uniform(-.13, .13, (n + 1, k)); rough = np.concatenate([rough, rough[:, :1]], 1); O = s1 * np.cos(w)[:, None] + s2 * np.sin(w)[:, None]; P = mid[:, None] + O[None] * (thin[:, None] * rough)[..., None]; ps, ns, us = [], [], []; V0 = g.uniform(0, 1)
    U = np.stack(np.broadcast_arrays((u0 + (u1 - u0) * t)[:, None], (w / 2 / np.pi)[None]), -1); q = [[(i, j), (i + 1, j), (i + 1, j + 1)] for i in range(n) for j in range(k)] + [[(i, j), (i + 1, j + 1), (i, j + 1)] for i in range(n) for j in range(k)]; q = np.array(q); ps.append(P[q[..., 0], q[..., 1]]); ns.append(O[q[..., 1]]); uu = U[q[..., 0], q[..., 1]]; us.append(uv(f"stick{tile}", uu[..., 0], uu[..., 1]))
    for i, s, name in ((0, -1, "end"), (n, 1, "burnt")): c = mid[i] + d * s * rad * (.05 if s < 0 else .5); tri = np.stack([np.broadcast_to(c, (k, 3)), P[i, :-1], P[i, 1:]], 1); nn = flat(tri); nn = np.where((nn[:, :1] @ d)[..., None] * s < 0, -nn, nn); e = np.stack([.5 + .48 * np.cos(w), .5 + .48 * np.sin(w)], -1); e = np.stack([np.full((k, 2), .5), e[:-1], e[1:]], 1); ps.append(tri); ns.append(nn); us.append(uv(name, e[..., 0], e[..., 1]))
    return np.concatenate(ps), np.concatenate(ns), np.concatenate(us)


def coal(at, size, seed):
    g = np.random.default_rng(seed); c = np.array([[x, y, z] for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)], float) * [1, .62, .75] * size / 2 * (1 + g.uniform(-.28, .28, (8, 3))); f, t = g.uniform(0, 6.3), g.uniform(-.5, .5); M = np.array([[np.cos(f), 0, np.sin(f)], [0, 1, 0], [-np.sin(f), 0, np.cos(f)]]) @ np.array([[1, 0, 0], [0, np.cos(t), -np.sin(t)], [0, np.sin(t), np.cos(t)]]); c = c @ M.T; ps, us = [], []
    for ax in range(3):
        for s in (0, 1): i = [j for j in range(8) if (j >> (2 - ax) & 1) == s]; a, b, d_, e = i[0], i[1], i[3], i[2]; w = size / .16; o = g.uniform(0, max(1 - w, .01), 2); q = o + np.array([[0, 0], [w, 0], [w, w], [0, w]]); ps += [[c[a], c[b], c[d_]], [c[a], c[d_], c[e]]]; us += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]]
    p = np.array(ps); n = flat(p); n = np.where((n[:, :1] * p.mean(1, keepdims=True)).sum(-1, keepdims=True) < 0, -n, n); u = np.array(us); h = height(at[0], at[1]) if len(at) < 3 else at[2]; return p + [at[0], h + size * .10, at[1]], n, uv("coal", u[..., 0], u[..., 1])


def on(x, z, rad, lift=0): return x, float(height(x, z, SEED)) + rad * .8 + lift, z
def ring(kind, tier):
    out = []; S = stones(kind); g = np.random.default_rng(4)
    for i in range(12):
        for f, s in (SMALL[kind] if i == 11 else [(0., 1.)]):
            if i == 11 and tier == 2: continue
            p, n, u = S[i][2][min(2, tier + (i == 11))]; c = (p.reshape(-1, 3).min(0) + p.reshape(-1, 3).max(0)) / 2 * [1, 0, 1]; f = np.radians(f); M = np.array([[np.cos(f), 0, np.sin(f)], [0, 1, 0], [-np.sin(f), 0, np.cos(f)]]); p = ((p - c) * s + c) @ M.T; n = n @ M.T; no = p[..., 1].max(1) > -.035; out.append((p[no], n[no], uv(f"stone{i}", u[no][..., 0], u[no][..., 1])))
    out.append(ash(([0, .07, .14, .21, .28, .35, .42, .49, .56, .62, REACH], [0, .20, .42, REACH], [0, .40, REACH])[tier], (28, 12, 8)[tier], SEED)); k, n = ((7, 5), (4, 2), (3, 1))[tier]
    if kind == "cold": L = [((-.37, .10), (-.01, -.05), .021, 0, 0, 0, 0), ((.29, .21), (-.05, .035), .018, 1, 0, 0, 0), ((.17, -.33), (.015, -.02), .022, 2, 0, 0, 0), ((-.05, .33), (.075, .01), .015, 0, 0, .032, 0), ((.36, -.07), (-.07, -.075), .014, 1, 0, .036, 0), ((-.25, -.16), (-.09, -.22), .017, 2, 0, 0, .35), ((.15, .10), (.25, -.01), .012, 0, 0, 0, .45), ((-.215, .600), (-.055, .09), .024, 1, .035, .020, 0)]
    else: L = [((np.cos(a) * d, np.sin(a) * d), (np.cos(a) * -.028, np.sin(a) * -.028), r, i % 3, 0, h, 0) for i, (a, d, r, h) in enumerate(((.25, .33, .021, .37), (1.15, .30, .017, .33), (2.05, .34, .022, .36), (2.95, .31, .016, .30), (3.75, .33, .020, .385), (4.65, .32, .018, .34), (5.55, .30, .015, .29)))] + [((-.30, -.17), (.10, .02), .023, 1, 0, .012, .1), ((.27, -.24), (-.02, .06), .021, 2, 0, .010, .1), ((.10, .34), (.03, -.08), .020, 0, 0, .012, .1)]
    for i, (a, b, r, tile, la, lb, u0) in enumerate(L):
        if tier < 2 or kind == "warm" and i < 7 and i % 2 == 0: out.append(stick(on(*a, r, la), on(*b, r, lb), r, tile, k, n, 60 + i, u0, bend=.018 if tier < 2 else 0))
    if tier < 2:
        for i in range(22 if tier < 1 else 0):
            a, d = g.uniform(0, 6.28), .27 * np.sqrt(g.uniform(.02, 1)); out.append(coal((np.cos(a) * d, np.sin(a) * d), g.uniform(.012, .036), 200 + i))
    return out


for kind, v in (("cold", "V02"), ("warm", "V01")):
    SEED = 0 if kind == "cold" else 1
    for tier in range(3):
        rel = f"Assets/Art/Production/Atlas/DH_FIRE_RING/DH_FIRE_RING_{v}{('', '_LOD1', '_LOD2')[tier]}.fbx"; name = list(split.read(f"{PROJECT}/{rel}")[0])[0]; parts = ring(kind, tier); P = np.concatenate([p.reshape(-1, 3) for p, _, _ in parts]); assert all(np.isfinite(x).all() for q in parts for x in q); keep.swap(split, PROJECT, OUT, rel, {name: parts}); print(v, "tier", tier, sum(len(p) for p, _, _ in parts), "triangles", P.min(0).round(4).tolist(), P.max(0).round(4).tolist())
        if kind == "cold" and tier < 2:  # the boxes by which Spots.json takes single stones: one stone in each, nothing else
            for x, z in ((-.385, -.366), (-.134, -.486), (-.506, .204), (.188, -.463), (.496, .030), (.250, .493), (-.521, -.133)): inside = [j for j, (p, _, _) in enumerate(parts) if (np.abs(p[..., [0, 2]] - [x, z]) <= .17).all() and p[..., 1].min() > -.09 and p[..., 1].max() < .226]; print("BOX", (x, z), "holds", inside) if len(inside) != 1 else None
