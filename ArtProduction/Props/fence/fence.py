"""The three split fences, new: spruce rails split by hand, half logs as posts, tied with twisted withies. V02: a tie has given way, one end of the rail has slipped. V03: the lower rail is broken.
The same frame, names and files as the delivered ones, the posts go .30 m into the ground now, so that no foot hangs in the air on a slope. All three show one sheet.
  python fence.py PROJECT SHEET OUT"""
import os, re, shutil, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots"), os.environ.get("SPLIT", HERE + "/../split")]
PROJECT, SHEET, OUT = sys.argv[1:4]
import plain, split, keep
from shape import *
SET = "Assets/Art/Production/"; T = np.array; up, X, Z = T([0, 1., 0]), T([1., 0, 0]), T([0, 0, 1.]); LONG = PIECES["skin"][4]


def curve(p, n):
    p = T(p, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); t = np.linspace(0, len(p) - 3 - 1e-6, n); i = t.astype(int); f = (t - i)[:, None]; a, b, c, d = (p[i + k] for k in range(4)); return .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)


class Timber:
    """split wood along a path: a round back and two flat sides that meet at the heart (open < 180) or one flat side (open = 180). out: where the round back looks"""
    def __init__(o, way, r, out, open_=140, seed=0, twist=0, back="skin", faces=("split0", "split1"), heart=.42, taper=(1, 1), rough=.05, lay=None):
        g = o.g = np.random.default_rng(seed); o.way = T(way, float); o.n = len(way); o.d = unit(np.gradient(o.way, axis=0)); o.run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(o.way, axis=0), axis=1))]; o.open, o.back, o.faces, o.heart = rad(open_), back, faces, heart
        q = o.run / o.run[-1]; wave = lambda k: sum(g.uniform(.3, 1) * np.sin(q * f * 6.28 + g.uniform(0, 6.28)) for f in (.6, 1.3, 2.4)) * k; o.r = r * (taper[0] + (taper[1] - taper[0]) * q) * (1 + wave(rough)); o.spin = rad(twist) * (q - .5) + wave(.05); o.dent = [wave(.05) for _ in range(12)]; o.thin, o.slant = np.ones(o.n), (0, 0); L = o.run / LONG; turn = [j for j in range(1, o.n - 1) if L[j] <= 1 and L[-1] - L[j] <= 1]; o.turn = [] if L[-1] <= 1 else [turn[g.integers(len(turn))]]; o.flip, o.over = g.random() < .5, g.random() < .5
        if lay: assert lay[0] in turn, (lay, turn); o.turn, o.flip, o.over = [lay[0]], lay[1], lay[2]                                                 # lay: the ring where the strip begins again, end for end, top for bottom
        o.off = 1 - L[o.turn[0]] if o.turn else g.uniform(0, 1 - L[-1]); f = T(out, float); f = unit(f - o.d * (o.d @ f)[:, None]); e = np.cross(o.d, f); c, s = np.cos(o.spin)[:, None], np.sin(o.spin)[:, None]; o.f, o.e = f * c + e * s, e * c - f * s
    def ring(o, i, cols, full=1.0):
        """arc and heart at the station i"""
        a = np.linspace(-o.open / 2, o.open / 2, cols + 1); j = np.linspace(0, 11, cols + 1).round().astype(int); rr = o.r[i] * full * (1 + T([o.dent[k][i] for k in j])); arc = o.way[i] + (np.cos(a)[:, None] * o.f[i] + np.sin(a)[:, None] * o.e[i]) * rr[:, None]
        if i == o.n - 1: arc = arc + o.d[i] * ((arc - o.way[i]) @ (o.e[i] * o.slant[0] + o.f[i] * o.slant[1]))[:, None]                                       # the top of a post is cut at a slant
        return arc, o.way[i] - o.f[i] * o.r[i] * full * (o.heart if o.open < 3.1 else 0) + o.e[i] * o.r[i] * .10 * o.dent[5][i] / .05
    def outline(o, x):
        """the section where it crosses the plane x: points y, z"""
        t = np.interp(x, o.way[:, 0], np.arange(o.n)) if o.way[-1, 0] > o.way[0, 0] else 0; i = int(np.clip(t, 0, o.n - 2)); w = t - i; p, q = (np.vstack([a, h[None]]) for a, h in (o.ring(i, 6), o.ring(i + 1, 6))); return (p + (q - p) * w)[:, 1:]
    def build(o, s, tiers=(0, 1, 2), stations=(1, 3, 99), arcs=(6, 3, 2), ends=("end0", "end1"), chop=(True, True)):
        for k in tiers:
            keep_ = np.unique(np.r_[np.arange(0, o.n, stations[k]), o.turn, o.n - 1].astype(int)); cols = arcs[k]; full = np.ones(o.n) if k == 0 else (.96, .92)[k - 1] / o.thin; grow = 1 / np.cos(o.open / cols / 2) ** .5
            R_ = [o.ring(i, cols, full[i] * grow) for i in keep_]; arc, core = np.stack([a for a, _ in R_]), np.stack([h for _, h in R_]); u = o.run[keep_] / LONG + o.off; j = int(np.flatnonzero(keep_ == o.turn[0])[0]) if o.turn else len(u) - 1; legs = [(slice(0, j + 1), u[:j + 1])] + ([(slice(j, None), u[j:] - 1)] if o.turn else []); assert all((q > -1e-6).all() and (q < 1 + 1e-6).all() for _, q in legs); mid = arc.mean(1, keepdims=True)
            wide = min(1., o.open * o.r.mean() / PIECES[o.back][5]); v0 = o.g.uniform(0, max(1e-3, 1 - wide)) if k == 0 else getattr(o, "v0", 0); o.v0 = v0; n = arc - (o.way[keep_] - o.f[keep_] * o.r[keep_, None] * .15)[:, None]; n = unit(n - o.d[keep_][:, None] * (n * o.d[keep_][:, None]).sum(-1, keepdims=True)); lay = lambda P_, piece, vs, N_: [s.net(k, P_[a], uv(piece, np.broadcast_to((1 - q if o.flip else q).clip(0, 1)[:, None], (len(q), len(vs))), np.broadcast_to(vs, (len(q), len(vs)))), N_[a]) for a, q in legs]; lay(arc, o.back, np.linspace(v0, v0 + wide, cols + 1)[::-1 if o.over else 1], n)
            sides = [(arc[:, 0], core, o.faces[0]), (core, arc[:, -1], o.faces[1])] if o.open < 3.1 else [(arc[:, 0], arc[:, -1], o.faces[0])]
            for j, (a, b, piece) in enumerate(sides):                                                                                                    # the flat sides, a little hollow
                m = 3 if k == 0 else 2; w = np.linspace(0, 1, m); P = a[:, None] + (b - a)[:, None] * w[None, :, None]; nn = unit(np.cross(o.d[keep_], b - a)); nn = nn * np.sign((nn * (P.mean(1) - mid[:, 0])).sum(1, keepdims=True)); L = np.linalg.norm(b - a, axis=1).mean() / PIECES[piece][5]; L = min(1, L)
                if k == 0: P[:, 1] -= nn * (o.r[keep_] * .06 * (1 + 2 * o.dent[j + 7][keep_] / .05 * .3))[:, None]
                N = np.stack([unit(nn + unit(b - a) * h * .22) for h in ((-1, 0, 1) if m == 3 else (0, 0))], 1) * 1.; lay(P, piece, ((1 - L) * .5 * (j + 1) + w * L) % 1.0001, N)
            for j, sg in ((0, -1), (-1, 1)):
                if ends[j] is None: continue
                P = np.vstack([arc[j], core[j][None], arc[j][:1]]) if o.open < 3.1 else np.vstack([arc[j], arc[j][:1]]); c = P[:-1].mean(0); dd = o.d[keep_][j] * sg; tip = c + dd * (.012 if chop[j] and k == 0 else 0); e, f = o.e[keep_[j]], o.f[keep_[j]]; q = uv(ends[j], .5 + (P - c) @ e / .16, .5 + (P - c) @ f / .16)
                s.fan(k, tip, P, dd, uv(ends[j], .5, .5), q) if not (chop[j] and k == 0) else s.add(k, [(tip, P[i], P[i + 1]) for i in range(len(P) - 1)], [(unit(dd + unit((P[i] + P[i + 1]) / 2 - c) * .45),) * 3 for i in range(len(P) - 1)], [(uv(ends[j], .5, .5), q[i], q[i + 1]) for i in range(len(P) - 1)])


def rail(s, a, b, r, seed, out=(.1, .35, -1), sag=.012, twist=16, open_=138, tiers=(0, 1, 2), chopped=(True, True), ends=("end0", "end1"), faces=("split0", "split1"), lay=None):
    """a rail; its ends are hewn thinner"""
    a, b = T(a, float), T(b, float); g = np.random.default_rng(seed); q = np.r_[0, .022, .05, np.linspace(.12, .88, 9), .95, .978, 1]; way = a + (b - a) * q[:, None] + np.sin(np.pi * q)[:, None] * [0, -sag, 0] + np.sin(2 * np.pi * q)[:, None] * [0, g.uniform(-.008, .008), g.uniform(-.006, .006)]; o = Timber(way, r, out, open_, seed, twist, "skin", faces, taper=(1.06, .94), lay=lay); shape = T([.62, .86, .98] + [1] * 9 + [.98, .84, .64])
    if not chopped[0]: shape[:7] = 1
    if not chopped[1]: shape[7:] = 1
    o.r, o.thin = o.r * shape, shape
    o.build(s, tiers, (1, 3, 99), (6, 3, 2), ends, chopped); return o


def post(s, x, top, seed, face=.030, r=.066, slant=.16, tiers=(0, 1, 2), lean=0.0, yaw=0):
    g = np.random.default_rng(seed); y = T([-.30, 0, .14, .34, .56, .78, .98, top]); y[-2] = min(y[-2], top - .06); way = np.stack([x + lean * y + .006 * np.sin(y * 5 + seed), y, np.full(8, face)], 1); o = Timber(way, r, (np.sin(rad(yaw)), 0, np.cos(rad(yaw))), 180, seed, g.uniform(-8, 8), "bark" if seed % 2 else "skin", ("split2", "split2"), taper=(1.10, .92)); o.slant = (g.uniform(-slant, slant), -g.uniform(.5, 1) * slant * 1.6); o.build(s, tiers, (1, 3, 99), (8, 4, 2), (None, "end2"), (False, True)); return o


def tie(s, o, x, y, seed, back=.100, side=.070, thick=.0062, tiers=(0, 1), tail=True):
    """two withies over cross: behind the post, over and under the rail"""
    g = np.random.default_rng(seed); sec = o.outline(x); c = sec.mean(0); h = hull(sec)
    def rim(deg):
        """how far the rail reaches in this direction (0 is up, 90 is to the front, 180 down)"""
        d = T([np.cos(rad(deg)), -np.sin(rad(deg))]); best = 0
        for p, q in zip(h, np.roll(h, -1, 0)):
            M = np.stack([d, p - q], 1)
            if abs(np.linalg.det(M)) > 1e-9:
                t, w = np.linalg.solve(M, p - c)
                if -1e-6 <= w <= 1 + 1e-6 and t > best: best = t
        return c + d * (best + thick * .8)
    for q in (1, -1):
        lift = g.uniform(-.006, .006); P = [(x, c[0] + q * .008, back + thick), (x - q * side * .75, c[0] + .030, back - .012)]; P += [(x - q * (side + thick) * 1.0, c[0] + .052, .045)]
        for deg, xx in ((5, .040), (45, .026), (90, .002), (135, -.024), (175, -.040)): v = rim(deg); P.append((x - q * xx + lift, *v))
        P += [(x + q * (side + thick), c[0] - .052, .045), (x + q * side * .75, c[0] - .030, back - .012), (x, c[0] - q * .008, back + thick)]; w = curve(P, 25); tube(s, w, thick * g.uniform(.9, 1.1), "withy", (5, 3, 3), (1, 4, 24), tiers=tiers, shift=g.uniform(0, 1))
    if tail and 0 in tiers: v = rim(20); a = T([x + .012, *v]); m = -np.sign(x); tube(s, curve([a, a + [m * .024, .007, -.003], a + [m * .056, .013, -.010], a + [m * .094, .008, -.020]], 6), T([1, 1, .9, .8, .6, .35]) * thick * .9, "withy", (4, 3, 3), tiers=(0,))


def hull(p):
    p = p[np.lexsort((p[:, 1], p[:, 0]))]
    def half(q):
        o = []
        for v in q:
            while len(o) > 1 and (o[-1][0] - o[-2][0]) * (v[1] - o[-2][1]) - (o[-1][1] - o[-2][1]) * (v[0] - o[-2][0]) <= 0: o.pop()
            o.append(v)
        return o
    a, b = half(p), half(p[::-1]); return T(a[:-1] + b[:-1])


def broken(s, o, j, seed, tiers=(0, 1)):
    """long splinters where the wood has torn"""
    g = np.random.default_rng(seed); arc, core = o.ring(j, 6); d = o.d[j] * (1 if j else -1); P = np.vstack([arc, core[None]]); c = P.mean(0)
    for i in range(15): m = c + (P[g.integers(0, len(P))] - c) * g.uniform(.15, .85); L, w = g.uniform(.03, .16), g.uniform(.009, .021); tip = m + d * L + g.normal(0, .010, 3); e, f = o.e[j], o.f[j]; ring = [m - d * .02 + (e * np.cos(t) + f * np.sin(t)) * w for t in (0, 2.1, 4.2, 6.2832)]; [s.add(k, [(ring[q], ring[q + 1], tip)], [(unit((ring[q] + ring[q + 1]) / 2 - m + d * .02),) * 3], [(uv("cut", .06 * i, .1), uv("cut", .06 * i, .9), uv("cut", .06 * i + min(.09, L / .5), .5))]) for q in range(3) for k in tiers if k == 0 or i < 4]


def fence(v):
    s = Shape("SplitFence")
    if v == 1:
        post(s, -1.150, 1.132, 11, .031); post(s, 1.150, 1.212, 12, .036, .068, yaw=6); a = rail(s, (-1.206, .505, -.050), (1.204, .488, -.052), .078, 21, lay=(6, False, False)); b = rail(s, (-1.204, .932, -.050), (1.206, .948, -.049), .076, 22, (-.1, .5, -1), .016, -18, 128, faces=("split2", "split0"), lay=(8, True, True)); [tie(s, r, x, y, 30 + i) for i, (r, x, y) in enumerate(((a, -1.13, .5), (a, 1.13, .5), (b, -1.13, .94), (b, 1.13, .94)))]
    if v == 2:
        post(s, -1.150, 1.132, 13, .031, lean=-.012); post(s, 1.150, 1.212, 14, .035, .067, yaw=-7); a = rail(s, (-1.206, .492, -.051), (1.206, .505, -.050), .077, 23, (.15, -.4, -1), .012, 14, 142, lay=(8, False, True)); b = rail(s, (-1.206, .846, -.052), (1.204, .940, -.049), .075, 24, (0, .6, -1), .010, 22, 130, faces=("split1", "split2"), lay=(6, True, False)); [tie(s, r, x, y, 40 + i) for i, (r, x, y) in enumerate(((a, -1.13, .5), (a, 1.13, .5), (b, 1.13, .94)))]
        for q, (y0, droop) in enumerate(((.945, .055), (.925, .10))): w = curve([(-1.150, y0 + .02, .104), (-1.222, y0, .055), (-1.205, y0 - .025, .018), (-1.150, y0 - droop, -.012 - .05 * q), (-1.095, y0 - .02, .018), (-1.078, y0 + .004, .055), (-1.150, y0 + .016, .104)] if q == 0 else [(-1.090, y0, .024), (-1.066, y0 - .045, -.040), (-1.060, y0 - .11, -.080), (-1.072, y0 - .19, -.098)], 15); tube(s, w, .0060, "withy", (5, 3, 3), (1, 5, 14), tiers=(0, 1), shift=.3 * q)
    if v == 3:
        post(s, -1.150, 1.126, 15, .028, .064); post(s, 1.152, 1.050, 16, .032, .063, yaw=9, lean=.014); b = rail(s, (-1.206, .930, -.046), (1.206, .938, -.048), .074, 26, (.1, .55, -1), .020, -16, 134, faces=("split0", "split2"), lay=(7, True, True)); a = rail(s, (-1.206, .498, -.047), (.190, .470, -.052), .076, 25, (0, .4, -1), .004, 10, 140, ends=("end0", "cut"), chopped=(True, False)); c = rail(s, (.262, .060, -.052), (1.215, .322, -.042), .074, 27, (.3, .5, -1), .006, 12, 140, ends=("cut", "end0"), chopped=(False, True))
        [tie(s, r, x, y, 50 + i) for i, (r, x, y) in enumerate(((a, -1.13, .5), (b, -1.13, .94), (b, 1.13, .94)))]; broken(s, a, a.n - 1, 61); broken(s, c, 0, 62)
    return s


if __name__ == "__main__":
    for v in (1, 2, 3):
        s = fence(v); print("V0%d" % v, s.tris())
        for k, tail in enumerate(("", "_LOD1", "_LOD2")):
            rel = f"{SET}Atlas/DH_SPLIT_FENCE/DH_SPLIT_FENCE_V0{v}{tail}.fbx"; name = list(split.read(f"{PROJECT}/{rel}")[0]); assert len(name) == 1, name; keep.swap(split, PROJECT, OUT, rel, {name[0]: s.t[k]})
    read = lambda p: open(p, encoding="utf-8", newline="").read(); first = f"{SET}Textures/DH_SPLIT_FENCE/DH_SPLIT_FENCE_"; g = {}; os.makedirs(os.path.dirname(f"{OUT}/{first}"), exist_ok=True)
    for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"):
        t = read(f"{PROJECT}/{first}{kind}.png.meta"); g[kind] = re.search(r"^guid: (\w+)", t, re.M)[1]; shutil.copyfile(f"{SHEET}/DH_SPLIT_FENCE_{kind}.png", f"{OUT}/{first}{kind}.png"); t2 = re.sub(r"(\n    buildTarget: DefaultTexturePlatform\r?\n    maxTextureSize: )\d+", r"\g<1>2048", t); open(f"{OUT}/{first}{kind}.png.meta", "w", encoding="utf-8", newline="").write(t2); print(kind, "2048 allowed" if t2 != t else "meta as before")
    for m in ("DH_SPLIT_FENCE_V02", "DH_SPLIT_FENCE_V03"):                                                                                              # the other two show the same pictures
        t = read(f"{PROJECT}/{SET}Materials/{m}.mat"); n = 0
        for kind, new in g.items(): old = re.search(r"^guid: (\w+)", read(f"{PROJECT}/{SET}Textures/{m}/{m}_{kind}.png.meta"), re.M)[1]; n += t.count(old); t = t.replace(old, new)
        assert n >= 4 or all(new in t for new in g.values()), (m, n); os.makedirs(f"{OUT}/{SET}Materials", exist_ok=True); open(f"{OUT}/{SET}Materials/{m}.mat", "w", encoding="utf-8", newline="").write(t); shutil.copyfile(f"{PROJECT}/{SET}Materials/{m}.mat.meta", f"{OUT}/{SET}Materials/{m}.mat.meta"); print(m, n, "pictures now from the first")
