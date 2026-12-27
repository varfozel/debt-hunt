"""The handcart, new: boards with worn edges and sawn ends, nails, iron straps, bent ash shafts, wheels made of felloes, spokes and a hub under an iron tire.
  python cart.py PROJECT SHEET OUT
Places, sizes and names are those of the delivered cart, so that everything that works with it goes on working: the floor lies at .712 m, the wheels are 1 m high and turn round
WheelL and WheelR at (-+.6113, .5, .3943), the hands hold the shafts at (-+.296, .38, -1.32). Unity's numbers: x to the right, y up, z ahead; the one who pulls stands at -z."""
import hashlib, os, re, shutil, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots"), os.environ.get("SPLIT", HERE + "/../split"), os.environ.get("PROPS", HERE + "/..")]
PROJECT, SHEET, OUT = [a for a in sys.argv[1:] if a != "--"][:3]; os.environ["PROPS_PROJECT"], os.environ["PROPS_OUT"] = PROJECT, OUT
import plain, split, fbxids, unity
from shape import *
from sheet import M as PX
HOME, NAME = "Assets/Campaign/Props/DH_HANDCART_V01", "DH_HANDCART_V01_SPLIT.fbx"; T = np.array; up, X, Z = T([0, 1., 0]), T([1., 0, 0]), T([0, 0, 1.]); AXLE = T([0, .5, .394251]); g = np.random.default_rng(5)


def curve(p, n):
    """a soft line through points"""
    p = T(p, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); t = np.linspace(0, len(p) - 3 - 1e-6, n); i = t.astype(int); f = (t - i)[:, None]; a, b, c, d = (p[i + k] for k in range(4)); return .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)


def plank(s, a, b, n, w, t, piece, tiers=(0, 1), c=.0035, bow=0.0, wear=1.0, cut=.004, end=None, segs=8, ends=(1, 1), row=None):
    """a board from a to b; n: its upper side, w: its width, t: its thickness. Its edges are worn unevenly, its ends sawn by hand"""
    a, b = T(a, float), T(b, float); d = unit(b - a); n = unit(T(n, float) - d * (T(n, float) @ d)); e = np.cross(n, d); L, (long, tall) = np.linalg.norm(b - a), PIECES[piece][4:]; o, under = g.uniform(0, max(1e-3, 1 - L / long), 2); turned = g.integers(2); sq = g.uniform(-cut, cut, (2, 2)); end = g.integers(4) if end is None else end; place = g.uniform(.05, .8); m = min(1, w / tall); low = g.uniform(0, 1 - m) if row is None else row
    for k in tiers:
        rows = segs if k == 0 else 1; q = np.linspace(0, 1, rows + 1); r = c if k == 0 else 0; bevel = np.full((rows + 1, 4), r) * (1 + wear * np.clip(g.normal(0, .55, (rows + 1, 4)), -.6, 1.9)) if k == 0 else np.zeros((rows + 1, 4)); mid = a + (b - a) * q[:, None] + n * (bow * np.sin(np.pi * q))[:, None]; slip = wear * g.normal(0, .0007, (rows + 1, 2)) if k == 0 else np.zeros((rows + 1, 2)); W, H = w / 2, t / 2
        ring = [(-1, 1, 0, 1, 0), (1, 1, 1, 1, 0), (1, 1, 1, 0, 1), (1, -1, 2, 0, 1), (1, -1, 2, 1, 0), (-1, -1, 3, 1, 0), (-1, -1, 3, 0, 1), (-1, 1, 0, 0, 1)]; pts = []                       # side, above or below, which edge, how far the edge is cut across and down
        for x, y, i, ax, ay in ring: along = (np.where(q == 0, sq[0, (x + 1) // 2], 0) + np.where(q == 1, sq[1, (x + 1) // 2], 0)); pts.append(mid + e * (x * (W + slip[:, (x + 1) // 2]) - x * ax * bevel[:, i])[:, None] + n * (y * H - y * ay * bevel[:, i])[:, None] + d * along[:, None])
        pts = np.stack(pts, 1); face = [n, None, e, None, -n, None, -e, None]; u, u2 = o + q * L / long, under + q * L / long; u, u2 = np.clip(u, 0, 1), np.clip(u2, 0, 1); across = lambda x, y: low + m * ((x if not turned else -x) + 1) / 2
        for i in range(8):
            j = (i + 1) % 8; nn = [face[i], face[i]] if face[i] is not None else [face[i - 1], face[(i + 1) % 8]]
            if face[i] is None and k: continue
            (x0, y0, *_), (x1, y1, *_) = ring[i], ring[j]; h = min(.5, t / tall)
            v0, v1 = (across(x0, y0), across(x1, y1)) if i in (0, 4) else ((across(x0, 0), across(x0, 0) + (-h if across(x0, 0) > .5 else h)) if i in (2, 6) else (across(x0, 0), across(x0, 0) + (-.02 if across(x0, 0) > .5 else .02)))
            uu = u2 if i in (3, 4, 5) else u; s.net(k, np.stack([pts[:, i], pts[:, j]], 1), uv(piece, np.stack([uu, uu], 1), np.broadcast_to(np.clip([v0, v1], 0, 1), (rows + 1, 2))), np.broadcast_to(np.stack(nn), (rows + 1, 2, 3)))
        for z, sg in ((0, -1), (-1, 1)):
            if ends[z]: P = pts[z]; f = lambda p: uv(f"end{end}", np.clip(.5 + (p - mid[z]) @ e / .15, 0, 1), np.clip(place + (p - mid[z]) @ n / .15, 0, 1)); s.fan(k, P.mean(0), np.vstack([P, P[:1]]), d * sg, f(P.mean(0)), f(np.vstack([P, P[:1]])))
    return s


def pole(s, path, r, piece, sides=(12, 6, 4), every=(1, 4, 12), flat=1.0, side=None, ends=(None, None), tiers=(0, 1, 2), shift=0.0):
    """something round along a path; the wood goes up one half of it and down the other, so that no seam shows. r: numbers or pairs (across, side)"""
    path = T(path, float); r = np.broadcast_to(T(r, float).reshape(len(np.atleast_1d(r)), -1), (len(path), 2)); run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; d, e, f = frame(path)
    if side is not None: f = unit(side - d * (d @ T(side, float))[:, None]); e = np.cross(f, d)
    for k in tiers:
        i = np.unique(np.r_[np.arange(0, len(path), every[k]), len(path) - 1]); a = np.linspace(0, 2 * np.pi, sides[k] + 1); grow = 1 / np.cos(np.pi / sides[k]) ** .5; C = np.cos(a)[None, :, None] * e[i, None] * r[i, :1, None] + np.sin(a)[None, :, None] * f[i, None] * r[i, 1:, None]; P = path[i, None] + C * grow; N = unit(np.cos(a)[None, :, None] * e[i, None] / r[i, :1, None] + np.sin(a)[None, :, None] * f[i, None] / r[i, 1:, None]); u = 1 - np.abs((run[i] / PIECES[piece][4] + shift) % 2 - 1); v = np.abs((a / np.pi) % 2 - 1); s.net(k, P, uv(piece, np.broadcast_to(u[:, None], P.shape[:2]), np.broadcast_to(.03 + .94 * v, P.shape[:2])), N)
        for q, sg, name in ((0, -1, ends[0]), (-1, 1, ends[1])):
            if name: s.fan(k, path[q], P[q], d[q] * sg, uv(name, .5, .5), uv(name, .5 + .2 * np.cos(a), .5 + .2 * np.sin(a)))
    return s


def dome(s, at, n, r=.010, h=.006, sides=8, tiers=(0,)):
    """the head of a bolt or a nail"""
    n = unit(T(n, float)); e = unit(np.cross(n, X if abs(n[0]) < .8 else up)); f = np.cross(n, e); a = np.linspace(0, 2 * np.pi, sides + 1); c = np.cos(a)[:, None] * e + np.sin(a)[:, None] * f; at = T(at, float); t = lambda x: uv("plate", .20 + .13 * np.cos(a) * x, .5 + .13 * np.sin(a) * x); mid = uv("plate", .20, .5)
    for k in tiers:
        if h < .003: s.fan(k, at + n * h, at + c * r, n, mid, t(1)); continue
        s.net(k, np.stack([at + c * r, at + c * r * .72 + n * h * .75]), np.stack([t(1), t(.72)]), np.stack([unit(c + n * .35), unit(c * .6 + n)])); s.fan(k, at + n * h, at + c * r * .72 + n * h * .75, n, mid, t(.72))
    return s


def body():
    s = Shape("Body")
    for i in range(6): x = -.3825 + i * .153; y = .6995 + g.normal(0, .0009); z = g.normal(0, .003, 2); plank(s, (x + g.normal(0, .0012), y, -.169 + z[0]), (x + g.normal(0, .0012), y, 1.160 + z[1]), up, .1475 - abs(g.normal(0, .0025)), .025, f"floor{(0, 2, 1, 3, 0, 2)[i]}", bow=g.uniform(-.002, .001))
    plank(s, (0, .6995, -.169), (0, .6995, 1.162), up, .912, .025, "side1", (2,))
    for z in (-.015, .4965, 1.0085): plank(s, (-.454, .656, z), (.454, .656, z), up, .071, .061, "beam", (0, 1), c=.005, segs=5)
    for i in range(6):
        for z in (-.015, .4965, 1.0085):
            for j in (-1, 1): dome(s, (-.3825 + i * .153 + j * .046 + g.normal(0, .003), .7125, z + j * .013 + g.normal(0, .003)), up, .0052, .0014, 6)
    for x in (-1, 1):
        for j, (y, w) in enumerate(((.7815, .137), (.9215, .1365))): plank(s, (x * .4435, y, -.169), (x * .4435, y, 1.162), (x, 0, 0), w, .028, f"side{(0, 1, 2, 3)[j * 2 + (x > 0)]}", bow=g.uniform(-.002, .004), c=.004 if j == 0 else .006, wear=1 if j == 0 else 1.5)
        plank(s, (x * .4435, .85, -.169), (x * .4435, .85, 1.162), (x, 0, 0), .28, .028, "side0", (2,))
        for z in (-.1175, 1.111):
            plank(s, (x * .4735, .655, z), (x * .4735 + g.normal(0, .003), 1.178, z + g.normal(0, .004)), (x, 0, 0), .050, .049, "post", (0, 1, 2), c=.006, wear=1.2, segs=6)
            for y in (.762, .905): dome(s, (x * .498, y + g.normal(0, .003), z), (x, 0, 0), .0105, .0065)
        for z in (.036, .9575):                                                                                                                          # an iron strap from under the floor over the upper edge
            plank(s, (x * .4602, .632, z), (x * .4602, .9945, z), (x, 0, 0), .046, .005, "iron", (0, 1), c=.0014, wear=.5, segs=4); plank(s, (x * .4627, .9935, z), (x * .4265, .9935, z), up, .046, .004, "iron", (0,), c=.0012, wear=.3, segs=2); plank(s, (x * .4275, .9945, z), (x * .4275, .935, z), (-x, 0, 0), .046, .004, "iron", (0,), c=.0012, wear=.3, segs=2)
            for y in (.656, .762, .905): dome(s, (x * .4627, y, z), (x, 0, 0), .0095, .006)
        for z in np.arange(4) * .24 + .22:
            for y in (.735, .826, .876, .966): dome(s, (x * .4574, y + g.normal(0, .004), z + g.normal(0, .02)), (x, 0, 0), .0045, .0012, 6) if abs(z - .9575) > .05 and g.random() < .5 else None
    for z, sg, rows in ((-.1845, -1, ((.7645, .107), (.8755, .108))), (1.1775, 1, ((.7815, .137), (.9215, .1365)))):
        for j, (y, w) in enumerate(rows):
            plank(s, (-.4575, y, z), (.4575, y, z), (0, 0, sg), w, .029, f"side{(3, 2, 1, 0)[j + (sg > 0) * 2]}", c=.004, bow=g.uniform(0, .004), wear=1.2, segs=6)
            for x in (-1, 1):
                for t in (-1, 1): dome(s, (x * .440 + g.normal(0, .003), y + t * w * .27, z + sg * .0147), (0, 0, sg), .0052, .0014, 6)
        lo, hi = rows[0][0] - rows[0][1] / 2, rows[1][0] + rows[1][1] / 2; plank(s, (-.4575, (lo + hi) / 2, z), (.4575, (lo + hi) / 2, z), (0, 0, sg), hi - lo, .029, "side2", (2,))
    for x in (-1, 1):                                                                                                                                    # the shafts: ash, bent by hand, thinner where they are held
        way = curve([(x * .296, .380, -1.320), (x * .304, .418, -1.02), (x * .325, .480, -.578), (x * .356, .543, -.10), (x * .394, .600, .394), (x * .404, .634, .85), (x * .407, .652, 1.316)], 34); z = way[:, 2]; r = .0250 + .0065 * np.clip((z + 1.16) / .16, 0, 1) ** 1.5; r[0], r[1] = .0185, .0245; r = r * (1 + .035 * np.sin(z * 9 + x) + .02 * np.sin(z * 23 + x)); pole(s, way, r, "ash", (14, 6, 4), (1, 5, 33), ends=("end1", "end3"))
        at = lambda zz: T([np.interp(zz, z, way[:, i]) for i in range(3)])
        for dz in (-.021, .021):                                                                                                                         # two bows of round iron hold it on the axle block
            c = at(.394 + dz); a = rad(np.linspace(0, 180, 7)); bow_ = np.stack([c[0] + .0372 * np.cos(a), c[1] - .002 + .0375 * np.sin(a), np.full(7, c[2])], 1); tube(s, np.vstack([[bow_[0] * [1, 0, 1] + up * .488], bow_, [bow_[-1] * [1, 0, 1] + up * .488]]), .0045, "iron", (6, 3, 3), tiers=(0,))
            for j in (-1, 1): dome(s, (c[0] + j * .0372, .4915, c[2]), -up, .0085, .010, 6)
        plank(s, (x * .394 - .055, .4945, .394), (x * .394 + .055, .4945, .394), up, .066, .004, "iron", (0,), c=.001, segs=1)
        c = at(-.015); plank(s, (c[0] - .045, .602, -.015), (c[0] + .045, .602, -.015), up, .070, .050, "beam", (0, 1), c=.005, segs=2)
        c = at(.4965); dome(s, c - up * .031, -up, .011, .009)
        c = at(-.5275); plank(s, (c[0] - x * .036, c[1], -.5275), (c[0] + x * .044, c[1], -.5275), up, .030, .024, "post", (0,), c=.003, segs=1)                    # the tenon of the crossbar comes out at the outer side
    y = .4862; plank(s, (-.300, y, -.5275), (.300, y, -.5275), up, .046, .038, "post", (0, 1), c=.005, segs=5); plank(s, (0, y - .012, -.5275), (.004, .004, -.5215), (0, 0, -1), .046, .038, "post", (0, 1, 2), c=.005, segs=5); plank(s, (.0036, .062, -.5222), (.004, -.012, -.5214), (0, 0, -1), .052, .044, "iron", (0, 1), c=.002, segs=1)      # the leg on which it stands
    for sg in (-1, 1): plank(s, (0, y - .10, -.5275 + sg * .0212), (0, y + .021, -.5275 + sg * .0238), (0, 0, sg), .030, .004, "iron", (0,), c=.001, segs=1); dome(s, (0, y, -.5275 + sg * .0255), (0, 0, sg), .0095, .006); dome(s, (0, y - .075, -.5275 + sg * .0235), (0, 0, sg), .007, .004, 6)
    plank(s, (-.500, .5325, .394), (.500, .5325, .394), up, .076, .072, "beam", (0, 1), c=.006, segs=5); tube(s, [(-.705, .5, .394), (-.45, .5, .394), (.45, .5, .394), (.705, .5, .394)], .0235, "iron", (12, 6, 3), (1, 3, 3))
    for x in (-1, 1): plank(s, (x * .470, .5325, .356), (x * .470, .5325, .432), up, .024, .078, "iron", (0,), c=.001, segs=1, wear=.2)
    c = T([.3195, .4665, -.70]); d = unit(T([.335, .492, -.52]) - c); e = unit(np.cross(d, up)); f = np.cross(e, d); a = np.linspace(0, 2 * np.pi * 6, 61); coil = c + np.outer(a / a[-1] * .084, d) + .0375 * (np.cos(a)[:, None] * e + np.sin(a)[:, None] * f); tail = curve([coil[-1], coil[-1] + [.020, -.045, .010], coil[-1] + [.012, -.150, .018], coil[-1] + [-.030, -.205, .004], coil[-1] + [-.058, -.150, -.020], coil[-1] + [-.052, -.040, -.030], coil[-1] + [-.048, .010, -.036]], 26); tube(s, np.vstack([coil, tail[1:]]), .0066, "rope", (6, 3, 3), (1, 5, 9), tiers=(0,)); tube(s, coil, .0066, "rope", (3, 3, 3), (1, 5, 9), tiers=(1,))      # a rope for the load
    return s


def sweep(s, k, prof, a0, a1, n, piece, u0=0.0, normals=None, turned=False):
    """a profile (radius, x, v on the sheet) led round the axle from a0 to a1; every side of it is flat"""
    a = np.linspace(a0, a1, n + 1); ring = np.stack([0 * a, np.cos(a), np.sin(a)], -1); long = PIECES[piece][4]; u = u0 + (a - a0) * prof[0][0] / long; u = np.clip(u, 0, 1); u = u[::-1] if turned else u
    for (r, x, v), (q, y, w) in zip(prof[:-1], prof[1:]): nn = unit(T([-(y - x), q - r]) if False else T([(y - x), -(q - r)])); N = ring * nn[0] + X * nn[1]; s.net(k, np.stack([ring * r + X * x, ring * q + X * y], 1), uv(piece, np.stack([u, u], 1), np.broadcast_to([v, w], (n + 1, 2))), np.stack([N, N], 1))


def wheel(name, seed, mirror):
    """round the x axis, its outer side at +x; the left one is its mirror"""
    s = Shape(name, seed=seed); h = np.random.default_rng(seed); R = lambda a: T([0, np.cos(a), np.sin(a)]); start = h.uniform(0, 6.28)
    for j in range(2):                                                                                                                                   # the tire, half and half
        a0 = start + np.pi * j; b = np.pi
        for k, n in ((0, 26), (1, 12), (2, 7)): sweep(s, k, [(.500, -.0225, .15), (.500, .0225, .85)], a0, a0 + b, n, "tread", .1 * j, turned=j); sweep(s, k, [(.500, .0225, .05), (.497, .0285, .15), (.4865, .0285, .40)], a0, a0 + b, n, "iron", .15 * j); sweep(s, k, [(.4865, -.0285, .60), (.497, -.0285, .85), (.500, -.0225, .95)], a0, a0 + b, n, "iron", .15 * j)
    for j in range(5):                                                                                                                                   # five felloes
        a0, b, u0 = start + 2 * np.pi / 5 * j, 2 * np.pi / 5, (0, .3, .6)[(j * 2 + seed) % 3]; e = h.normal(0, .0006)
        for k, n in ((0, 11), (1, 5), (2, 3)): c = .005 if k == 0 else 0; sweep(s, k, [(.488, .0262 + e, .98), (.434 + c, .0262 + e, .10 + c * 10), (.434, .0262 + e - c, .08), (.434, -.0262 - e + c, .62), (.434 + c, -.0262 - e, .10 + c * 10), (.488, -.0262 - e, .98)] if c else [(.488, .0262, .98), (.434, .0262, .10), (.434, -.0262, .10), (.488, -.0262, .98)], a0, a0 + b, n, "rim", u0)
        for a in (a0 + .05, a0 + b - .05): dome(s, R(a) * .461 + X * (.0262 + e), X, .006, .003, 6)
    for j in range(10):                                                                                                                                  # ten spokes, thick at the hub
        a = np.pi / 2 + j * np.pi / 5; d = R(a); r = T([.052, .085, .16, .30, .400, .437]); pole(s, d * r[:, None], np.stack([T([.0150, .0165, .0130, .0112, .0116, .0140]), T([.0215, .0220, .0180, .0146, .0140, .0165])], 1) * h.uniform(.96, 1.04), "spoke", (8, 4, 3), (1, 2, 5), side=X, shift=0)
    P = [(.027, -.0885), (.050, -.0885), (.0535, -.085), (.0535, -.062), (.061, -.057), (.0725, -.030), (.0750, .0), (.0725, .030), (.061, .057), (.0535, .062), (.0535, .085), (.050, .0885), (.027, .0885)]; W = np.stack([up, X, -Z], 1)
    around = lambda lo, hi: lambda i, a: uv("hub", np.abs((np.asarray(a) / np.pi) % 2 - 1), np.full(np.shape(a), np.interp(P[i][1], [-.0885, .0885], [lo, hi])))
    lathe(s, P, around(.02, .98), (0, 0, 0), W, sides=(20, 9, 5), every=(1, 3, 12), tiers=(0, 1)); lathe(s, [(.054, -.0885), (.070, -.02), (.070, .02), (.054, .0885), (0, .0885)], lambda i, a: uv("hub", np.abs((np.asarray(a) / np.pi) % 2 - 1), np.full(np.shape(a), i / 4.)), (0, 0, 0), W, sides=(5, 5, 5), tiers=(2,))
    for x in (-.0735, .0735): lathe(s, [(.0535, x - .0105), (.0562, x - .0098), (.0562, x + .0098), (.0535, x + .0105)], lambda i, a: uv("iron", .02 + .12 * np.abs((np.asarray(a) / np.pi) % 2 - 1), np.full(np.shape(a), .2 + .2 * i)), (0, 0, 0), W, sides=(20, 8, 5), tiers=(0,))
    iron = lambda i, a: uv("plate", .20 + .12 * np.cos(a) * (.4 + .2 * i), .5 + .12 * np.sin(a) * (.4 + .2 * i)); lathe(s, [(.0360, .0875), (.0360, .0915), (.020, .0915)], iron, (0, 0, 0), W, sides=(16, 8, 5), tiers=(0,)); lathe(s, [(.0235, .0905), (.0235, .1030), (.0205, .1055), (.0125, .1055), (.0125, .1110), (.0095, .1130), (0, .1130)], iron, (0, 0, 0), W, sides=(6, 6, 5), tiers=(0, 1), smooth=20)
    lathe(s, [(.050, .0887), (.034, .0887)], lambda i, a: uv("black", .5 + .3 * np.cos(a), .5 + .3 * np.sin(a)), (0, 0, 0), W, sides=(20, 8, 5), tiers=(0,))
    if mirror:
        for t in s.t: t[:] = [(P_ * [-1, 1, 1], N * [-1, 1, 1], q) for P_, N, q in t]
    return s


if __name__ == "__main__":
    old, frame_ = split.read(f"{PROJECT}/{HOME}/{NAME}"); order = list(old); shapes = {"Handcart_Body": body(), "Handcart_WheelL": wheel("L", 11, True), "Handcart_WheelR": wheel("R", 12, False)}; G = old[order[0]]; v = G.v[G.idx].reshape(-1, 3, 3); wind = np.sign((np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * G.normal.reshape(-1, 3, 3).sum(1)).sum(1).mean()); parts = []
    for name in order:                                                                                                                                   # the same names in the same order: the ids in the prefab stay
        who, k = name.rsplit("_LOD", 1); P, N, U = (np.concatenate(x) for x in zip(*shapes[who].t[int(k)])); N = unit(N); bad = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) * wind < 0; o = np.arange(len(P) * 3).reshape(-1, 3); o[bad] = o[bad][:, ::-1]; o = o.ravel(); P, N, U = P.reshape(-1, 3)[o], N.reshape(-1, 3)[o], U.reshape(-1, 2)[o]; assert np.isfinite(P).all() and np.isfinite(N).all() and (U >= 0).all() and (U <= 1).all(), name
        q = split.Geo(); q.v, idx = np.unique(np.round(P, 5), axis=0, return_inverse=True); q.idx = idx.ravel(); q.end = np.arange(len(P)) % 3 == 2; q.normal = np.round(N, 4); q.uv = [(b"UV0", np.round(U, 6))]; parts.append((name, q)); print(f"{name}: {len(P) // 3} triangles, before {(old[name].end).sum()}, {q.v.min(0).round(4).tolist()} to {q.v.max(0).round(4).tolist()}, before {old[name].v.min(0).round(4).tolist()} to {old[name].v.max(0).round(4).tolist()}")
    split.write(f"{OUT}/{HOME}/{NAME}", frame_, parts); a, b = (sorted(i for i, (kind, _) in fbxids.ids(f"{r}/{HOME}/{NAME}").items() if kind == "Mesh") for r in (PROJECT, OUT)); assert a == b, "the ids have changed"
    read = lambda p: open(p, encoding="utf-8", newline="").read(); put = lambda rel, text: (os.makedirs(os.path.dirname(f"{OUT}/{rel}"), exist_ok=True), open(f"{OUT}/{rel}", "w", encoding="utf-8", newline="").write(text))
    put(f"{HOME}/{NAME}.meta", read(f"{PROJECT}/{HOME}/{NAME}.meta")); tex = {}
    for kind, size in dict(BaseColor=2048, Normal=2048, MetallicSmoothness=1024, Occlusion=1024).items(): rel = tex[kind] = f"{HOME}/DH_CART_{kind}.png"; shutil.copyfile(f"{SHEET}/DH_CART_{kind}.png", f"{OUT}/{rel}"); unity.picture_meta(rel, kind, size)
    unity.material(f"{HOME}/DH_CART.mat", "DH_CART", tex, False); rel = "Assets/Art/Production/Variants/DH_HANDCART_V01.prefab"; t = read(f"{PROJECT}/{rel}"); mine = unity.guid(f"{HOME}/DH_CART.mat"); was = re.search(r"^guid: (\w+)", read(f"{PROJECT}/Assets/Art/Production/Materials/DH_HANDCART.mat.meta"), re.M)[1]; t, n = re.subn(was, mine, t); assert n == 9 or mine in t, n; put(rel, t); print("prefab shows the new sheet in", n, "places")
