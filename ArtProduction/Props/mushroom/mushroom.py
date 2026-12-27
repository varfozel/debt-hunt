"""The mushrooms one can pick: a clump that has come up through moss, one cap lying on its back with the gills up, bites, needles, a leaf.
  python mushroom.py PROJECT forest|swamp SHEET OUT
Written under the old names (DH_FOREST_MUSHROOM_V01, DH_SWAMP_MUSHROOM_V01), so the ids stay and no prefab has to change. The ground is at y 0."""
import os, shutil, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../../spots/parts"), os.environ.get("SPLIT", HERE + "/../../split")]
PROJECT, KIND, SHEET, OUT = sys.argv[1:5]
import plain, split, keep
from shape import *
from sheet import SPAN
from form import TOP, UNDER, FOREST, SWAMP, limit
wood = KIND == "forest"; SET = "DH_FOREST_MUSHROOM" if wood else "DH_SWAMP_MUSHROOM"; NAME = SET + "_V01"; LIST = FOREST if wood else SWAMP; s = Shape(NAME, SET, 5 if wood else 6); g = s.g; T = np.array; TAU = 2 * np.pi; UP = T([0., 1, 0])

# ---- the cushion
WIDE, DEEP, TALL = (.158, .132, .034) if wood else (.142, .120, .026); LUMP = [(g.uniform(-.8, .8), g.uniform(-.8, .8), g.uniform(.16, .30), g.uniform(-.006, .009)) for _ in range(12)]
edge = lambda a: 1 + .08 * np.sin(2 * a + 1) + .06 * np.sin(3 * a + 4) + .045 * np.sin(5 * a + .6)
def ground(x, z):
    """height of the moss"""
    x, z = np.asarray(x, float), np.asarray(z, float); a = np.arctan2(z / DEEP, x / WIDE); r = np.clip(np.hypot(x / WIDE, z / DEEP) / edge(a), 0, 1); h = TALL * (1 - r ** 2.4) ** .9
    for u, v, w, d in LUMP: h = h + d * np.exp(-((x / WIDE - u) ** 2 + (z / DEEP - v) ** 2) / w ** 2) * (1 - r ** 4)
    return h - .007 * r ** 6
def slope(x, z, e=.003): return unit(np.stack([ground(x - e, z) - ground(x + e, z), np.full(np.shape(x), 2 * e), ground(x, z - e) - ground(x, z + e)], -1))
moss = lambda x, z: uv("moss", .5 + np.asarray(x) / SPAN, .5 + np.asarray(z) / SPAN)
for k, (rings, n) in enumerate((([0, .20, .40, .57, .71, .83, .93, 1], 26), ([0, .3, .62, .87, 1], 13), ([0, .6, 1], 8))):
    a = np.linspace(0, TAU, n + 1); r, H = np.meshgrid(rings, a, indexing="ij"); x, z = r * WIDE * edge(H) * np.cos(H), r * DEEP * edge(H) * np.sin(H); s.net(k, np.stack([x, ground(x, z), z], -1), moss(x, z), slope(x, z))
    if k < 2:                                                                                                                                            # the earth below, seen when one carries it
        rr = [1, .74, .36, 0]; r, H = np.meshgrid(rr, a, indexing="ij"); x, z = r * WIDE * edge(H) * np.cos(H), r * DEEP * edge(H) * np.sin(H); y = np.where(r > .99, ground(x, z), -.007 - .013 * (1 - r ** 2) - .004 * np.sin(5 * H + 9 * r) * (r > .01)); s.net(k, np.stack([x, y, z], -1), uv("soil", .5 + x / .36, .5 + z / .33), unit(np.stack([np.cos(H) * r, np.full(r.shape, -1.1), np.sin(H) * r], -1)))


class Cap:
    def __init__(c, shape, sheet, R, over, bites, seed):
        rnd = np.random.default_rng(seed); c.sheet, c.R, c.t, c.u, c.bites = sheet, R, TOP[shape], UNDER[shape], bites; c.a = [(k, rnd.uniform(.4, 1) * m, rnd.uniform(0, TAU)) for k, m in ((1, .030), (2, .045), (3, .040), (5, .028), (7, .016))]; c.b = [(k, rnd.uniform(.4, 1) * m, rnd.uniform(0, TAU)) for k, m in ((2, .075), (3, .060), (5, .040), (8, .020))]; c.M, c.at = np.eye(3), np.zeros(3); i = int(np.argmax(c.t[:, 0])); c.rho, c.q = c.t[:i + 1, 0], np.linspace(0, 1, len(c.t))[:i + 1]; c.p = np.linspace(0, 1, len(c.u))
    def place(c, rho, y, th): w = sum(m * np.sin(k * th + f) for k, m, f in c.a); v = sum(m * np.sin(k * th + f) for k, m, f in c.b); r = c.R * rho * (1 + rho * w); return np.stack([r * np.cos(th), c.R * (y + rho ** 2.5 * v), r * np.sin(th)], -1)
    def top(c, q, th): e = np.linspace(0, 1, len(c.t)); return c.place(np.interp(q, e, c.t[:, 0]), np.interp(q, e, c.t[:, 1]), th)
    def under(c, p, th): return c.place(np.interp(p, c.p, c.u[:, 0]), np.interp(p, c.p, c.u[:, 1]), th)
    def ends(c, th): L = limit(th, c.bites); return np.where(L < .995, np.interp(L, c.rho, c.q), 1.), np.where(L < c.u[0, 0], np.interp(-L, -c.u[:, 0], c.p), 0.), L          # how far the skin and the gills reach at a bite
    def normal(c, f, q, th, e=.012): a = f(np.clip(q + e, 0, 1), th) - f(np.clip(q - e, 0, 1), th); b = f(q, th + .03) - f(q, th - .03); n = np.cross(b, a); L = np.linalg.norm(n, axis=-1, keepdims=True); return np.where(L > 1e-12, n / np.maximum(L, 1e-12), UP)
    def world(c, P): return P @ c.M.T + c.at
    def angles(c, n):
        a = list(np.linspace(0, TAU, n + 1)[:-1])
        for m, w, _, _ in c.bites: a = [x for x in a if abs((x - m + np.pi) % TAU - np.pi) > w + .06] + [(m + w * x) % TAU for x in ((-1, -.93, -.72, -.45, -.15, .15, .45, .72, .93, 1) if n > 13 else (-1, -.5, .5, 1))]
        a = sorted(a); return T(a + [a[0] + TAU])
    def lay(c, k, tops, unders, n, spin):
        th = c.angles(n); qe, pe, L = c.ends(th); disc = lambda name, r, a: uv(name, .5 + .496 * r * np.cos(a + spin), .5 + .496 * r * np.sin(a + spin))
        Q, H = np.meshgrid(tops, th, indexing="ij"); q = np.minimum(Q, qe); N = c.normal(c.top, q, H); N[q < 1e-6] = UP; s.net(k, c.world(c.top(q, H)), uv(c.sheet, .5 + .496 * q * np.cos(H), .5 + .496 * q * np.sin(H)), N @ c.M.T)
        Q, H = np.meshgrid(unders, th, indexing="ij"); p = np.maximum(Q, pe); N = c.normal(c.under, p, H); s.net(k, c.world(c.under(p, H)), disc("gill", 1 - .83 * p, H), N @ c.M.T)
        if k < 2:
            for m, w, _, _ in c.bites:                                                                                                                   # the flesh in a bite
                on = np.flatnonzero(np.abs((th - m + np.pi) % TAU - np.pi) < w + .01); a = th[on]; A_, B_ = c.top(qe[on], a), c.under(pe[on], a); d = np.gradient(B_, axis=0); n_ = unit(np.cross(d, A_ - B_ + UP * 1e-5)); n_ *= np.sign((n_ * np.stack([np.cos(a), 0 * a, np.sin(a)], -1)).sum(-1, keepdims=True)); u = np.linspace(.05, .95, len(on)); s.net(k, c.world(np.stack([B_, A_])), uv("flesh", np.stack([u, u]), np.stack([0 * u + .04, 0 * u + .96])), np.stack([n_, n_]) @ c.M.T)


def bent(a, ta, b, tb, n=7): t = np.linspace(0, 1, n)[:, None]; return (2 * t ** 3 - 3 * t ** 2 + 1) * a + (t ** 3 - 2 * t ** 2 + t) * ta + (3 * t ** 2 - 2 * t ** 3) * b + (t ** 3 - t ** 2) * tb


# ---- the mushrooms
caps = []
for i, (shape, sheet, R_, (x, z), tall, (yaw, lean), st, bites, over) in enumerate(LIST):
    c = Cap(shape, sheet, R_, over, bites, 40 + i + (0 if wood else 20)); c.M = turn(yaw, lean, 0); axis = c.M @ UP; small = R_ < (.03 if wood else .02); name = "stem" if sheet == "cap" else "stem2"
    if over:                                                                                                                                             # it lies: let it down until it touches the moss
        a, q = np.meshgrid(np.linspace(0, TAU, 25), np.linspace(0, 1, 15)); P = c.world(c.top(q, a)); c.at = T([x, 0, z]); P = P + c.at; c.at[1] = np.max(ground(P[..., 0], P[..., 2]) - P[..., 1]) - .006; L = .030 if wood else .046; e = unit(axis + T([.18, 0, -.1])); path = bent(c.at - axis * L * 1.0, e * L, c.at + axis * .012, axis * L, 5); r = st * T([.96, 1.0, 1.0, 1.05, 1.12])
    else:
        foot = T([x, float(ground(x, z)) - .010, z]); c.at = foot + UP * (tall + .010) + T([axis[0], 0, axis[2]]) * (tall * .85); L = np.linalg.norm(c.at - foot); path = bent(foot, unit(UP + T([-axis[0], 0, -axis[2]]) * .25) * L, c.at + axis * .006, axis * L * .9, 8); r = st * (np.interp(np.linspace(0, 1, 8), [0, .12, .5, .85, 1], [1.16, 1.14, .96, .95, 1.10]) if wood else np.interp(np.linspace(0, 1, 8), [0, .1, .4, 1], [1.45, 1.2, .98, .92]))
    span = max(.05, np.linalg.norm(np.diff(path, axis=0), axis=1).sum() * 1.02); n = (11, 6, 4) if wood else (8, 5, 3); tube(s, path, r, name, n if not small else (n[0] - 2, n[1] - 1, 3), (1, 3, 9), span, 1.0, ("flesh" if over else None, None), .13 * i, (0, 1, 2))
    hi, mid, far = (26, 12, 7) if wood else (20, 9, 6); hi, mid = (hi, mid) if not small else (hi * 3 // 5, mid * 3 // 4); near = [0, .13, .29, .46, .62, .76, .87, .945, 1] if wood else [0, .14, .32, .52, .70, .84, .94, 1]; near = near if not small else near[::2] + ([1] if near[::2][-1] < 1 else [])
    c.lay(0, near, [0, .22, .55, 1] if wood else [0, .4, 1], hi, i * 1.3); c.lay(1, [0, .30, .62, .88, 1], [0, 1], mid, i * 1.3)
    if not small or wood: c.lay(2, [0, .5, 1], [0, 1], far, i * 1.3)
    caps.append(c)


# ---- what lies about: needles, a leaf, a twig
def slab(k, a, b, w, piece, n, lift=.0009, v=(0., 1.)): a, b, n = a + n * lift, b + n * lift, unit(n); d = unit(np.cross(n, b - a)) * w / 2; s.net(k, [[a - d, a + d], [b - d, b + d]], uv(piece, [[.08, .92], [.08, .92]], [[v[0]] * 2, [v[1]] * 2]), np.broadcast_to(n, (2, 2, 3)))
free = lambda x, z, m=.004: all(np.hypot(x - c.at[0], z - c.at[2]) > st + m for c, st in ((c, q[6]) for c, q in zip(caps, LIST)))
for i in range(44 if wood else 16):
    a, r = g.uniform(0, TAU), np.sqrt(g.uniform(.02, .86)); x, z = r * WIDE * np.cos(a), r * DEEP * np.sin(a)
    if not free(x, z): continue
    y, L = g.uniform(0, np.pi), g.uniform(.026, .052)
    for j in range(2 if g.random() < .45 else 1): d = T([np.cos(y + .16 * j), np.sin(y + .16 * j)]) * L; e = x + d[0], z + d[1]; A_, B_ = T([x, ground(x, z), z]), T([e[0], ground(*e), e[1]]); m = (A_ + B_) / 2; up_ = max(0, float(ground(m[0], m[2])) - m[1]) + g.uniform(.001, .004); slab(0, A_ + UP * up_, B_ + UP * up_, g.uniform(.0012, .0017), "needle" if g.random() < .72 else "needle2", slope(m[0], m[2]))
def onto(c, x, z): rho = min(np.hypot(x, z) / c.R, .97); q = float(np.interp(rho, c.rho, c.q)); th = np.arctan2(z, x); return c.world(c.top(T(q), T(th))), c.normal(c.top, T(max(q, .02)), T(th)) @ c.M.T
for c, many in zip(caps, (6, 3, 0, 0) if wood else (3, 0, 0, 2, 0, 0, 0)):
    for i in range(many):
        a, r, y, L = g.uniform(0, TAU), g.uniform(0, .5) * c.R, g.uniform(0, TAU), g.uniform(.022, .040); x, z = r * np.cos(a), r * np.sin(a); A_, n1 = onto(c, x, z); B_, n2 = onto(c, x + L * np.cos(y), z + L * np.sin(y)); m, n3 = onto(c, x + L / 2 * np.cos(y), z + L / 2 * np.sin(y)); up_ = max(0, float((m - (A_ + B_) / 2) @ n3)) + .0004; slab(0, A_ + n3 * up_, B_ + n3 * up_, .0014, "needle", unit(n1 + n2 + n3), .0005)
def leaf(k, mid, n, yaw, size, curl=.18):
    n = unit(n); a = unit(np.cross(n, [np.sin(yaw), .01, np.cos(yaw)])); b = np.cross(a, n); t = np.linspace(0, 1, 6); w = T([.10, .62, .92, .84, .50, .03]) * .5; P = T([[mid + (a * (x * w[i]) + b * (t[i] - .5) + n * (curl * (x * x * w[i] ** 2 * 3 + .9 * (t[i] - .45) ** 2))) * size for x in (-1, 0, 1)] for i in range(6)]); s.net(k, P, uv("leaf", [[.5 + x * w[i] for x in (-1, 0, 1)] for i in range(6)], [[t[i]] * 3 for i in range(6)]), None, False, True)
if wood: m, n = onto(caps[0], .020, .030); leaf(0, m + n * .0012, n, 2.1, .040, .10); leaf(0, T([-.092, float(ground(-.092, -.052)) + .003, -.052]), slope(-.092, -.052) + T([.1, 0, .2]), .7, .046); A_, B_ = T([-.118, float(ground(-.118, .02)) + .004, .020]), T([-.040, float(ground(-.04, .098)) + .004, .098]); tube(s, bent(A_, (B_ - A_) + UP * .015, B_, B_ - A_ - UP * .01, 4), [.0021, .0023, .0019, .0012], "twig", (5, 3, 3), (1, 3, 3), .12, 1.0, None, 0, (0, 1))
else: leaf(0, T([.090, float(ground(.090, .030)) + .003, .030]), slope(.09, .03) + T([.1, 0, .2]), .7, .040)


# ---- moss that stands up: it breaks the outline and hides the feet of the stems
def sprig(k, at, d, L, w, blades, yaw):
    for j in range(blades):
        y = yaw + j * np.pi / blades; e = unit(np.cross(d, [np.cos(y), 0, np.sin(y)]) + 1e-6); f = np.cross(d, e); lean = f * L * .30 * (1 if j % 2 else -1)
        for sg in (1, -1): s.add(k, [(at - e * w * .30, at + e * w * .30, at + d * L + lean)], [[unit(d * .75 + f * sg * .6)] * 3], [uv("sprig", [.18, .82, .5], [.02, .02, .98])])
spots = [(c.at[0] if o else x, c.at[2] if o else z, st) for c, (_, _, _, (x, z), _, _, st, _, o) in zip(caps, LIST)]
for i in range(84 if wood else 74):
    if i < 46: a = g.uniform(0, TAU); r = g.uniform(.80, 1.0); x, z = r * WIDE * edge(a) * np.cos(a), r * DEEP * edge(a) * np.sin(a); out = T([np.cos(a), 0, np.sin(a)]) * g.uniform(.2, .9)
    elif i < 70 or not wood: x0, z0, st = spots[i % len(spots)]; a = g.uniform(0, TAU); r = st + g.uniform(.002, .009); x, z = x0 + r * np.cos(a), z0 + r * np.sin(a); out = T([np.cos(a), 0, np.sin(a)]) * g.uniform(-.1, .5)
    else: a, r = g.uniform(0, TAU), np.sqrt(g.uniform(0, .7)); x, z = r * WIDE * np.cos(a), r * DEEP * np.sin(a); out = T([g.uniform(-.4, .4), 0, g.uniform(-.4, .4)])
    d = unit(slope(x, z) + out + UP * .2); L = g.uniform(.012, .024); at = T([x, float(ground(x, z)) - .003, z]); sprig(0, at, d, L, g.uniform(.007, .011), 2 if i % 3 else 3, g.uniform(0, 3))
    if i % 4 == 0: sprig(1, at, d, L * 1.2, .016, 1, g.uniform(0, 3))
if True:                                                                                                                                                 # blades of sedge or grass
    for i in range(6 if wood else 9):
        a = g.uniform(0, TAU); x, z = (-.07 + .02 * np.cos(a), .070 + .016 * np.sin(a) if i < 6 else -.02 + .02 * np.sin(a)) if not wood else (((-.118, .012), (.122, .030), (.01, -.108))[i % 3] + .012 * T([np.cos(a), np.sin(a)])); L, o = g.uniform(.10, .17) * (.62 if wood else 1), T([np.cos(a), 0, np.sin(a)]); P0 = T([x, float(ground(x, z)) - .004, z]); path = bent(P0, UP * L * 1.2 + o * L * .2, P0 + UP * L * .78 + o * L * .55, o * L * .9 - UP * L * .15, 5); e = unit(np.cross(UP, o)); w = T([.0022, .0027, .0025, .0017, .0003])[:, None] * (.8 if wood else 1)
        for sg in (1, -1): n = unit(np.cross(np.gradient(path, axis=0), e)) * sg; s.net(0, np.stack([path - e * w / 1, path + e * w / 1], 1), uv("blade", np.broadcast_to([.05, .95], (5, 2)), np.repeat(np.linspace(0, 1, 5)[:, None], 2, 1)), np.repeat(unit(n + UP * .25)[:, None], 2, 1))

print("triangles", s.tris())
for k, tail in enumerate(("", "_LOD1", "_LOD2")): rel = f"Assets/Art/Production/Atlas/{SET}/{NAME}{tail}.fbx"; names = list(split.read(f"{PROJECT}/{rel}")[0]); assert len(names) == 1, names; keep.swap(split, PROJECT, OUT, rel, {names[0]: s.t[k]})
os.makedirs(f"{OUT}/Assets/Art/Production/Textures/{SET}", exist_ok=True)
for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion") + (() if wood else ("Emission",)): rel = f"Assets/Art/Production/Textures/{SET}/{SET}_{kind}.png"; shutil.copyfile(f"{SHEET}/{SET}_{kind}.png", f"{OUT}/{rel}"); shutil.copyfile(f"{PROJECT}/{rel}.meta", f"{OUT}/{rel}.meta")
