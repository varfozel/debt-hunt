"""The small places of the forest, one function each: what stands there, the new shapes and the cloth over them.
  python spots.py PROJECT OUT [KIND,KIND]
Without names it makes all. Every kind is made with its own chance, so that one does not change the others."""
import glob, os, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SPLIT", HERE + "/../split")]
import plain, split
from cloth import Cloth, box, ground, hull, placed, pleat, rod
from layout import Spot, cut
from shape import *
PROJECT, OUT, *names = [a for a in sys.argv[1:] if a != "--"]; HOME = "Assets/Campaign/Props/Spots/Parts"; SAMPLE = f"{PROJECT}/Assets/Campaign/Props/DH_SAFE/DH_SAFE_V01.fbx"
T = np.array; up = np.array([0, 1., 0]); lerp = lambda a, b, t: np.asarray(a) + (np.asarray(b) - np.asarray(a)) * np.asarray(t)[..., None]


def crumpled(cx, cz, w, h, yaw=0, y=.10, tight=.74, folds=5, seed=1, side=.94):
    """where a cloth begins that somebody has pulled together and let fall: waves across its long side that keep its length"""
    g = np.random.default_rng(seed); a = g.uniform(0, 6.3, 6); M = turn(yaw)
    def f(u, v):
        q = u + .035 * np.sin(v * 5 + a[0]) + .018 * np.sin(v * 13 + a[1]); x, lift = pleat(np.clip(q, 0, 1), w, w * tight, folds); z = (v - .5) * h * side + .03 * np.sin(u * 7 + a[2]); lift = lift * (.72 + .28 * np.sin(v * 4 + a[3] + u * 6)) + .018 * np.sin(v * 17 + a[4]) * np.sin(u * 11 + a[5]); return cx + M[0, 0] * x + M[0, 2] * z, y + lift, cz + M[2, 0] * x + M[2, 2] * z
    return f


def ragged(seed, by=.02, waves=9):
    """an outline that is not quite straight"""
    g = np.random.default_rng(seed); p = g.uniform(0, 6.3, (4, 3)); bump = lambda t, i: by * (np.sin(t * waves + p[i, 0]) + .6 * np.sin(t * waves * 2.3 + p[i, 1]) + .4 * np.sin(t * waves * 5.1 + p[i, 2]))
    def f(u, v): return np.clip(u + bump(v, 0) * (1 - u) ** 3 + bump(v, 1) * u ** 3, 0, 1), np.clip(v + bump(u, 2) * (1 - v) ** 3 + bump(u, 3) * v ** 3, 0, 1)
    return f


def wood(s, name, places, r=(.055, .08), long=(.30, .38), seed=1, bark="spruce", **k):
    """split firewood that lies about: x, z, yaw and, if it leans, height and pitch"""
    o = Shape(name, seed=seed); g = np.random.default_rng(seed)
    for x, z, yaw, *more in places:
        y, pitch = (more + [0, 0])[:2] if len(more) > 1 else (more[0], 0) if more else (None, 0); R = g.uniform(*r); L = g.uniform(*long); d = turn(yaw, pitch) @ [0, 0, 1.]; c = T([x, R * .62 if y is None else y, z]); face = unit(T([g.uniform(-.7, .7), g.uniform(-1, 1), g.uniform(-.7, .7)])); wedge(o, c - d * L / 2, c + d * L / 2, R, g.choice([80, 95, 120, 180]), face, bark, ends=(int(g.integers(4)), int(g.integers(4))))
    return o


# ================================================================ tent: somebody camped here, the boots still wait at the door
def tent():
    s = Spot("Tent", (18, 40, 220)); yaw = -50; M, at = s.put("DH_TARP_TENT_V01", (-.55, 0, -.95), yaw, dress="DH_TARP_TENT_BARE"); W = lambda p: np.asarray(p, float) @ M.T + at
    body = placed(hull([((0, .565, .825), .853 + .02), ((0, .565, -.825), .853 + .02), ((1, 0, 0), 1.215), ((-1, 0, 0), 1.215)]), at, M.T); ropes = [placed(rod((-1.32, 1.56, 0), (1.32, 1.56, 0), .014), at, M.T), placed(rod((1.22, 0, 0), (1.22, 1.61, 0), .03), at, M.T), placed(rod((-1.22, 0, 0), (-1.22, 1.61, 0), .03), at, M.T)]
    def start(u, v): x, z = (u - .5) * 2.86, (v - .5) * 1.93; a = rad(-10); q = np.stack([-.02 + x * np.cos(a) + z * np.sin(a), 1.68 + .05 * np.sin(u * 21) * np.sin(v * 9) + .03 * np.sin(u * 9 + 1), .60 - x * np.sin(a) + z * np.cos(a)], -1) @ M.T + at; return q[..., 0], q[..., 1], q[..., 2]
    c = Cloth(49, 33, (3.0, 1.99), start, bend=.06, rub=.42, seed=3, warp=ragged(3, .006)); c.hold((8, 48), W((1.235, 1.60, .01))); c.run(3.4, [body, *ropes, ground()], wind=lambda p, t: 1.5 * np.sin(p[:, 1:2] * 7 + t * 3 + p[:, :1] * 5) * T([.6, 0, -.4]), settle=.8); s.own(cloth(Shape("Fly"), c, "tarp", (0, 1, 1, 0), steps=(1, 4, 8)))
    # the entrance: two flaps, and a hem along the cut edges of the tent
    e = Shape("Hem", seed=4)
    for z in (-1, 1): along, inw = unit(T([0, 1.47, -1.0 * z])), unit(T([0, -.565, -.825 * z])); board(e, W(T([1.180, .785, .5 * z]) + inw * .006), (1.79, .018, .078), M @ np.stack([along, inw, np.cross(along, inw)], 1), "canvas", c=.004, tiers=(0, 1))
    s.own(e)
    def flap(name, sg, gap=0.0):
        o = Shape(name)
        for k, (nt, ns) in enumerate(((17, 13), (7, 4), (3, 2))):
            t, q = np.meshgrid(np.linspace(0, 1, nt), np.linspace(0, 1, ns), indexing="ij"); y = 1.49 - 1.43 * t; edge = (1.52 - y) / 1.47 + .003; far = -.05 * (1 - t) - .015; free = smoothstep(0, .35, q)
            x = 1.2205 + free * (.012 + .028 * np.sin(q * 8 + sg) * (.3 + t) + .012 * np.sin(t * 9 + q * 5)) + .026 * smoothstep(.60, .95, q) + gap * t ** 2 * q ** 2; x[:, 0] = 1.200                                  # its edge is turned in behind the hem, the other one lies over the pole
            o.net(k, W(np.stack([x, y, (edge + (far - edge) * q) * sg], -1)), uv("canvas", .10 + .48 * t, .05 + .90 * np.clip(q * edge, 0, 1)), both=True)
        return o
    def roll(name, sg):
        """the same flap when it is open: rolled up, with two cords around it, along the edge of the opening"""
        o = Shape(name, seed=6); X, top, foot = T([1., 0, 0]), T([1.219, 1.470, .030 * sg]), T([1.219, .080, .955 * sg]); d = unit(foot - top); side = np.cross(d, X) * -sg; ties = (.30, .69); R = lambda t: (.026 + .034 * t ** .8 + .004 * np.sin(t * 19 + 1)) * (1 - .38 * sum(np.exp(-((t - b) / .024) ** 2) for b in ties)); mid = lambda t: top + (foot - top) * t[:, None] + X * (R(t) * .85)[:, None] + side * (R(t) * .50 + .014 * np.sin(np.pi * t))[:, None]
        for k, (t, ns) in enumerate(((np.unique(np.r_[np.linspace(0, 1, 14), [b + c for b in ties for c in (-.040, -.018, 0, .018, .040)]]), 18), (T([0, .15, .30, .50, .69, .85, 1]), 7), (T([0, 1.]), 4))):
            q = np.linspace(0, 1, ns)[None]; an = 2 * np.pi * q + .7; r = R(t)[:, None] * (.88 + .24 * q) * (1 + .09 * np.sin(4 * np.pi * q + 1.3 + 3 * t[:, None]) + .06 * np.sin(6 * np.pi * q + 7 * t[:, None])); C = mid(t)[:, None]; P = C + X * (r * np.cos(an))[..., None] + side * (r * np.sin(an))[..., None]; t_ = uv("canvas", np.broadcast_to(.10 + .48 * t[:, None], r.shape), np.broadcast_to(.42 - .38 * q, r.shape)); N = outward(P, C)
            o.net(k, W(P), t_, N @ M.T); o.net(k, W(np.stack([P[:, -1], P[:, 0]], 1)), np.stack([t_[:, -1], t_[:, -1]], 1), both=True); o.fan(k, W(mid(t)[-1] - d * .012), W(P[-1]), M @ d, t_[-1, 0], t_[-1])
        for i, b in enumerate(ties):
            c, r = mid(T([b]))[0], R(T([b]))[0] * 1.05 + .003; lashing(o, W(c), M @ d, r, 2)
            for j in (-1, 1): tube(o, W(smooth_path(c + T([X * (r + .004) + side * .004 * j, X * (r + .016) + side * .014 * j - up * .030, X * (r + .010) + side * .020 * j - up * (.090 + .02 * i * j)]), 6)), .0045, "rope", (4, 3, 3), (1, 3, 5), tiers=(0,))
        return o
    s.own(flap("FlapLeft", 1, .20)); s.own(flap("FlapShut", -1, .05), "before"); s.own(roll("FlapOpen", -1), "after")
    # afterwards the blanket lies pulled out in front
    b = Cloth(43, 29, (1.9, 1.27), crumpled(*W((1.62, 0, -.10))[[0, 2]], 1.9, 1.27, yaw + 12, .10, .70, 5, 5), bend=.015, thick=.014, rub=1.0, seed=5, press=0); b.run(.8, [ground(), placed(box((0, .03, 0), (1.15, .03, .62)), at, M.T)], settle=.4, damp=.95); s.own(cloth(Shape("Blanket"), b, "wool", steps=(1, 7, 14)), "after")
    s.put("DH_FIRE_RING_V02", (1.52, -.015, 1.28), 40); s.own(log(Shape("Seat", seed=8), (2.38, .150, .22), (2.66, .135, 1.42), .165, .150, ends=(1, 3), bend=(.03, .02))); s.own(wood(s, "Wood", ((1.98, .06, 20), (1.84, .20, 48), (2.05, .20, -30, .12), (1.62, .28, 95), (.72, 2.10, 70)), seed=9), last=1)
    s.put("DH_BOOT_PAIR_V02", (.98, 0, .42), 48, last=1); s.put("DH_KETTLE_V01", (.86, .085, 1.62), 130, 0, 82, last=1); s.put("DH_RATIONS_V01", (2.18, 0, -.22), 25, last=1)
    s.solid(W((0, .72, 0)), (2.4, 1.44, 1.05), yaw); s.solid(W((0, .22, 0)), (2.4, .44, 1.75), yaw); s.pole((2.38, .15, .22), (2.66, .14, 1.42), .16); s.hands(*W((1.36, .55, 0))); s.finds((.42, .02, .82), (-.10, .02, 1.35), (.45, .02, 1.45), (-.05, .02, 1.95)); return s


# ================================================================ grave: a mound, a cross of two split birch logs, an embroidered towel and the cap of the dead man
def grave():
    s = Spot("Grave", (18, 40, 150)); yaw = 33; M = turn(yaw); c = T([.05, 0, .05]); W = lambda p: np.asarray(p, float) @ M.T + c; g = np.random.default_rng(21); ph = g.uniform(0, 6.3, 12); rough = lambda x, z: .5 * np.sin(x * 9 + ph[0]) * np.sin(z * 7 + ph[1]) + .3 * np.sin(x * 17 + z * 5 + ph[2]) + .25 * np.sin(z * 19 - x * 8 + ph[3]) + .15 * np.sin(x * 37 + ph[4]) * np.sin(z * 31 + ph[5])
    edge = lambda a, w, l, p=2.6: T([np.cos(a), np.sin(a)]) / (np.abs(np.cos(a) / w) ** p + np.abs(np.sin(a) / l) ** p) ** (1 / p) * (1 + .05 * np.sin(3 * a + ph[6]) + .04 * np.sin(5 * a + ph[7]) + .025 * np.sin(11 * a + ph[8]))
    def height(x, z, t): r = np.clip(1 - (np.abs(x) / .56) ** 2.0 - (np.abs(z) / 1.14) ** 3.0, 0, 1); return .27 * r ** .80 * (1 + .16 * np.sin(z * 2.2 + 1)) + .040 * rough(x, z) * (1 - .6 * t) - .10 * smoothstep(.80, 1, t)
    m = land(Shape("Mound", seed=22), height, lambda a: edge(a, .66, 1.24), rings=(13, 6, 3), segs=(44, 20, 10), scale=1.75, at=c, M=M, spin=.4)
    for i in range(78): a = g.uniform(0, 6.3); q = edge(a, .66, 1.24) * (g.uniform(.80, 1.14) if i < 38 else g.uniform(.05, .85)); r = g.uniform(.018, .052) * (1 if i < 38 else .75); y = max(float(height(q[0], q[1], np.hypot(*(q / (.66, 1.24))))), 0) if np.hypot(*(q / (.66, 1.24))) < 1 else 0; clod(m, W((q[0], y + r * .22, q[1])), r, tiers=(0,) if r < .036 else (0, 1))
    s.own(m, "before")
    # the cross
    C = turn(yaw - 17); foot, top = W((.02, -.35, -1.30)), W((.02, 0, -1.30)) + C @ [.09, 1.52, -.13]; at = lambda y: lerp(foot, top, T((y + .35) / 1.87)); x = Shape("Cross", seed=23); log(x, foot, top, .058, .047, "birch", (1, 3), sides=(12, 7, 4), rings=(7, 4, 2), bend=(.012, .010), lumps=.04, cut=.35); mid = at(1.10) + C @ [0, 0, .060]; arm = C @ unit(T([1, .13, .04])); wedge(x, mid - arm * .43, mid + arm * .40, .060, 180, C @ [0, -.12, -1.], "birch", "split", (0, 2), arc=(6, 4, 2), rough=.10)
    u = unit(top - foot); k = C @ [0, 0, 1.]; r = Shape("Lashing", seed=24)
    for i, (sg, off) in enumerate(((1, -.028), (1, 0), (1, .026), (-1, -.024), (-1, .004), (-1, .030))): a = np.linspace(0, 2 * np.pi, 25) + i; d = unit(u + sg * arm * .95); e = np.cross(d, k); e /= np.linalg.norm(e); tube(r, mid - k * .022 + e * off + np.cos(a)[:, None] * d * (.088 + .004 * (i % 2)) + np.sin(a)[:, None] * k * (.074 + .003 * i), .0062, "rope", (6, 3, 3), (1, 3, 8), tiers=(0, 1))
    tail = mid + k * .055 + T([[0, 0, 0], [.02, -.05, .02], [.015, -.12, .02], [.03, -.19, .012]]) @ C.T; tube(r, tail, .006, "rope", (6, 3, 3), (1, 1, 1), tiers=(0,)); s.own(x); s.own(r, last=1)
    # the towel hangs over one arm in folds; the wind has moved it
    hang = mid - arm * .255; bar = rod(mid - arm * .45, mid + arm * .43, .062); post = rod(foot, top, .058)
    def start(u_, v): across, front = pleat(v, .46, .25 + .03 * np.sin(u_ * 9), 3); q = hang + arm * across[..., None] + k * ((u_ - .40) * 1.5)[..., None] + up * (.080 + front * (.25 + 1.5 * np.abs(u_ - .40)))[..., None]; return q[..., 0], q[..., 1], q[..., 2]
    t = Cloth(49, 13, (1.5, .46), start, bend=.006, thick=.005, rub=.8, seed=25, press=0); t.hold((slice(None), slice(19, 20))); t.run(3.0, [bar, post, ground(height_at(m0 := (yaw, c), .24))], wind=lambda p, f: (1.0 + .8 * np.sin(f * 2.1 + p[:, 1:2] * 4)) * (C @ [.8, 0, .5]), settle=.5); s.own(cloth(Shape("Towel"), t, "linen", (0, .10, 1, .56), steps=(1, 6, 12)))
    s.own(beanie(Shape("Hat", seed=28), top - u * .150, C @ turn(20, 5, -9)))
    s.put("DH_STORM_LAMP_V01", W((.40, .10, -.86)), 40, 7, -9, last=1); s.put("DH_SPADE_V01", W((-.88, -.13, -.36)), 118, 9, 7, side="before")
    # dug open: the pit, the earth beside it, a small chest at the bottom
    def pit(o):
        for k_, (segs, keep) in enumerate(((48, range(10)), (20, (0, 2, 4, 6, 9)), (12, (0, 2, 4, 9)))):
            a = np.linspace(0, 2 * np.pi, segs + 1); a[-1] = 0; inn, out = T([edge(x_, .40, .92, 3.4) for x_ in a]), T([edge(x_, .82, 1.36) for x_ in a]); rows, cloths = [], []
            for f, h, wet in ((0, .015, 1), (.55, .020, 1), (.84, .035, 1), (.90, .10, 1), (.955, .20, 1), (1.02, .245, 0), (1.14, .255, 0), (.45, .15, 0), (.75, .05, 0), (1.0, -.12, 0)):
                far = len(rows) >= 7; p = inn * f if not far else inn * 1.14 + (out - inn * 1.14) * f; hill = .40 * np.exp(-((p[:, 0] + .74) / .27) ** 2 - ((p[:, 1] - .10) / .62) ** 2) * (0 if len(rows) < 6 else 1 if len(rows) < 9 else .5); y = h + hill + rough(p[:, 0], p[:, 1]) * (.030 if len(rows) > 5 else .012); rows.append(np.c_[p[:, 0], y, p[:, 1]]); cloths.append(uv("deep", np.clip(.5 + p[:, 1] / 2.6, 0, 1), np.clip(.5 + p[:, 0] / 1.1, 0, 1)) if len(cloths) < 3 else None)
            around = np.abs((np.arange(segs + 1) / segs * 4 + 1) % 2 - 1) * .92 + .04; run = np.cumsum([0] + [np.linalg.norm(rows[i + 1] - rows[i], axis=1).mean() for i in range(9)]) - .25; earth = lambda i: uv("earth", around, np.full(segs + 1, np.clip(.96 - run[i] / 1.5, 0, 1))); wall = lambda i: uv("deep", around, np.full(segs + 1, [.05, .05, .05, .55, .95][i]))
            P = np.stack([rows[i] for i in keep]); first = [i for i, q in enumerate(keep) if q <= 4][-1]; floor_ = [i for i, q in enumerate(keep) if q <= 2][-1]
            N = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))); N *= np.sign(N[..., 1:2] + 1e-9) * 1.0; W_ = P @ M.T + c; o.net(k_, W_[:floor_ + 1], np.stack([cloths[i] for i in keep[:floor_ + 1]]), N[:floor_ + 1] @ M.T); o.net(k_, W_[floor_:first + 1], np.stack([wall(i) for i in keep[floor_:first + 1]]), N[floor_:first + 1] @ M.T); o.net(k_, W_[first:], np.stack([earth(i) for i in keep[first:]]), N[first:] @ M.T)
    o = Shape("Pit", seed=26); pit(o)
    for i in range(46): a = g.uniform(0, 6.3); q = edge(a, .82, 1.36) * g.uniform(.72, 1.12); q = q if i % 3 else T([-.74 + g.normal() * .22, .10 + g.normal() * .42]); r_ = g.uniform(.02, .065); hill = .40 * np.exp(-((q[0] + .74) / .27) ** 2 - ((q[1] - .10) / .62) ** 2) + .05; clod(o, W((q[0], hill + r_ * .2, q[1])), r_, tiers=(0,) if r_ < .045 else (0, 1))
    s.own(o, "after"); b = Shape("Chest", seed=27); B = M @ turn(6, 4, -5); o_ = W((.02, .02, .18))
    def plank(p, size, R=np.eye(3), piece="gray"): board(b, o_ + B @ T(p, float), size, B @ R, piece, tiers=(0, 1))
    for sg in (-1, 1): plank((0, .11, sg * .155), (.60, .20, .018)); plank((sg * .292, .11, 0), (.292, .20, .018), turn(90))
    plank((0, .012, 0), (.58, .016, .30)); plank((.07, .215, .245), (.62, .018, .155), turn(4, -52, 2)); plank((.02, .245, -.10), (.62, .018, .160), turn(-7, 5, 1)); s.own(b, "after", last=1)
    s.put("DH_SPADE_V01", W((-.95, .30, .55)), 62, 86, 0, side="after")
    stones = ((-.66, .30, 0, 1.1), (-.60, .88, 60, 1.0), (.62, .62, 100, 1.2), (.70, -.18, 200, .95), (-.72, -.55, 150, 1.15), (.12, 1.32, 20, 1.05), (.58, -.78, 300, 1.0)); ring = ((.496, .063, .030), (-.134, .077, -.486), (-.385, .079, -.366), (-.506, .078, .204), (.188, .063, -.463), (.250, .066, .493), (-.521, .057, -.133))
    for i, ((x_, z_, a_, f_), p_) in enumerate(zip(stones, ring)): s.put("DH_FIRE_RING_V02", W((x_, .035, z_)), a_, 0, 0, f_, cuts=[cut(T(p_) - .17, T(p_) + .17, only=True, pivot=p_, at=-T(p_))], name=f"Stone{i}", last=1)
    s.pole(at(-.05), top, .06); s.solid(W((0, .10, 0)), (.95, .22, 2.1), yaw, side="before"); s.solid(W((-.74, .20, .10)), (.42, .40, 1.0), yaw, side="after"); s.hands(*W((.12, .45, .35))); s.finds((-.55, .02, 1.05), (-.95, .02, .35), (-.35, .02, 1.70), (1.45, .02, .75)); return s


def beanie(o, at, M=np.eye(3), r=.094, high=.225, slump=.060, tiers=(0, 1, 2)):
    """a knitted hat with its brim turned up; its opening is at the place"""
    prof = T([(.90, .055), (.93, .008), (1.02, 0), (1.10, .010), (1.12, .034), (1.09, .056), (1.00, .062), (1.02, .085), (1.03, .125), (.96, .165), (.80, .196), (.54, .216), (.24, .225), (0, .226)]); run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(prof * [r, high / .226], axis=0), axis=1))]
    for k, (seg, keep) in enumerate(((26, range(14)), (10, (1, 3, 5, 6, 8, 10, 12, 13)), (6, (2, 6, 9, 13)))):
        if k not in tiers: continue
        a = np.linspace(0, 2 * np.pi, seg + 1); q = prof[list(keep)]; h = q[:, 1:] * high / .226; soft = 1 + .035 * np.sin(a * 3 + 1) * (h / high) + .025 * np.sin(a * 7 + h * 40) * (h / high); P = np.stack([np.cos(a) * q[:, :1] * r * soft + slump * (h / high) ** 2.2, h - .030 * (h / high) ** 3 * (1 + np.cos(a)) + .004 * np.sin(a * 5), np.sin(a) * q[:, :1] * r * soft * 1.08], -1); N = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))); mid = T([0, high * .45, 0]); N *= np.sign((N * (P - mid)).sum(-1))[..., None]
        if 0 in keep: N[0] = -N[0]
        u_ = np.abs((a / (2 * np.pi) * 3 * 2) % 2 - 1); v_ = np.abs((run[list(keep)] / .20) % 2 - 1); o.net(k, P @ M.T + at, uv("knit", np.broadcast_to(u_, P.shape[:2]), np.broadcast_to(v_[:, None], P.shape[:2])), N @ M.T)
    return o


def height_at(place, high):
    """the ground with a mound on it, roughly: nothing hangs into it"""
    yaw, c = place; M = turn(yaw)
    def h(x, z): q = np.stack([x - c[0], 0 * x, z - c[2]], -1) @ M; return high * np.clip(1 - (q[:, 0] / .56) ** 2 - (np.abs(q[:, 2]) / 1.14) ** 3, 0, 1)
    return h


def smoothstep(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


# ================================================================ freight: pallets and crates that fell off a truck; one crate is still shut
def freight():
    s = Spot("Freight", (18, 40, 150)); g = np.random.default_rng(31); bodies = [ground()]
    def crate(at, yaw=0, pitch=0, roll=0, name="DH_WOODEN_CRATE_V01", mid=(0, .45, 0), half=(.50, .45, .405), last=2): M, p = s.put(name, at, yaw, pitch, roll, last=last); bodies.append(box(p + M @ T(mid), T(half) + .004, M.T)); s.solid(p + M @ T(mid), T(half) * 2, yaw, pitch, roll); return M, p
    def pallet(at, yaw=0, pitch=0, roll=0, v="1", flat=True):
        M, p = s.put(f"DH_PALLET_V0{v}", at, yaw, pitch, roll); bodies.append(box(p + M @ T([0, .07, 0]), (.60, .075, .455), M.T)); s.solid(p + M @ T([0, .07, 0]), (1.18, .15, .90), yaw, pitch, roll); return M, p
    pallet((-1.15, -.02, -.95), 17, 1.5, 2); crate((-1.22, .125, -.98), 24, 1.5, 2); pallet((1.30, -.045, -.70), -34, 3, -4); M, p = crate((1.62, .500, -1.02), -28, 0, 90 - 4, last=1)
    pallet((-.12, .245, -1.42), 8, -57, 3); pallet((-1.95, .02, .62), 68, 0, 9)
    M, p = s.put("DH_CRATE_LOST_V01", (-.10, .02, .62), 163, 0, 3, without="Lid"); s.put("DH_CRATE_LOST_V01", (-.10, .02, .62), 163, 0, 3, child="Lid", side="before"); s.put("DH_CRATE_LOST_V01", (.62, .20, 1.02), 96, -61, 4, child="Lid", side="after", pivot=(.02, .57, -.07)); s.solid(p + M @ T([.02, .24, -.03]), (.96, .60, .66), 163)
    # boards of a crate that burst, spread out in front of it, and the straw-pale lid
    o = Shape("Boards", seed=32)
    for x, y, z, yaw, pitch, roll, long, wide, piece in ((.95, .016, .52, 24, 0, 2, .96, .13, "gray"), (1.22, .030, .30, -51, 3, 0, .92, .12, "split"), (1.52, .018, .72, 78, 0, -3, .74, .13, "gray"), (.72, .055, -.18, 62, 9, 5, .98, .12, "split"), (2.15, .017, .15, 8, 0, 0, .88, .13, "gray"), (-.95, .015, 1.35, -12, 0, 2, .82, .12, "split"), (1.86, .20, -.18, 71, -21, 14, .90, .11, "split")): board(o, (x, y, z), (long, .020, wide), turn(yaw, pitch, roll), piece)
    s.own(o)
    # the tarp that was tied over the load; it has slipped off to one side
    c = Cloth(49, 33, (3.0, 1.99), lambda u, v: lerp3((3.05, 1.12, -1.75), (.35, 1.42, -2.05), (2.95, 1.10, -.05), (.15, 1.45, -.45), u, v), bend=.05, rub=.62, seed=33, warp=ragged(33, .006, 7)); c.run(3.2, bodies, wind=lambda p, t: 1.4 * np.sin(p[:, :1] * 6 + t * 2 + p[:, 2:] * 4) * T([.5, .3, .6]), settle=.8); s.own(canvas("Tarp", c, 2, steps=(1, 4, 8)))
    # lashing straps: one still tight around the standing crate, one torn off on the ground
    q = Shape("Straps", seed=34); C, at = turn(24, 1.5, 2), T([-1.22, .125, -.98]); loop = T([(-.53, .02), (-.53, .87), (-.46, .925), (.46, .925), (.53, .87), (.53, .02), (.40, -.012), (-.40, -.012), (-.53, .02)])
    ribbon(q, at + np.c_[loop[:, 0], loop[:, 1], np.full(9, .16)] @ C.T, .045, "strap", side=C @ [0, 0, 1.], every=(1, 1, 1)); ribbon(q, at + np.c_[loop[:, 0], loop[:, 1], np.full(9, -.19)] @ C.T, .045, "strap", side=C @ T([.03, 0, 1.]), every=(1, 1, 1))
    ribbon(q, smooth_path(((-.72, .012, .35), (-1.02, .010, .62), (-1.42, .012, .98), (-1.16, .010, 1.34), (-.80, .014, 1.52), (-.92, .010, 1.86)), 30), .045, "strap"); ribbon(q, smooth_path(((1.35, .012, 1.05), (1.62, .010, .86), (1.98, .012, .98), (2.12, .010, 1.30)), 18), .045, "strap")
    s.own(q, last=1); s.hands(-.08, .62, 1.0); s.finds((-.95, .02, 1.05), (.10, .02, 1.45), (1.02, .02, 1.12), (-.42, .02, 1.95)); return s


# ================================================================ well: the bucket hangs in the shaft; wind it up
def well():
    s = Spot("Well", (18, 40, 220)); yaw = 11; o = T([.05, 0, -.45]); M = turn(yaw); W = lambda p: np.asarray(p, float) @ M.T + o; mid = T([-.059, 0, 0]); COVER = (T([-.75, .829, -.62]), T([.65, .96, .62])); RING = (T([-.76, -.02, -.74]), T([.64, .831, .74])); g = np.random.default_rng(41)
    # the roof of the delivered well is a trough: both halves are turned around, the posts reach up to it and the board lies on the ridge
    fix = [cut(*COVER, drop=True), cut((-.75, -.02, -.75), (.65, .835, .75), drop=True, big=1.0), cut((-.92, -.02, -.09), (-.76, 2.25, .09), scale=(1, 1.27, 1)), cut((.64, -.02, -.09), (.80, 2.25, .09), scale=(1, 1.27, 1)), cut((-1.1, 2.74, -.10), (1.0, 2.82, .10), at=(0, .080, 0)), cut((-1.1, 2.04, -.121), (1.0, 2.87, .99), pivot=(-.059, 0, .4265), yaw=180, at=(0, 0, .105)), cut((-1.1, 2.04, -.99), (1.0, 2.87, .121), pivot=(-.059, 0, -.4265), yaw=180, at=(0, 0, -.105)), cut((-.20, 1.10, -.12), (.10, 1.445, .12), drop=True)]
    s.put("DH_WELL_V01", o, yaw, cuts=fix); s.put("DH_WELL_V01", o, yaw, cuts=[cut(*RING, only=True, pivot=mid, scale=(.71, 1.004, .71), flip=True, small=.45)], name="Shaft", last=1)
    d = unit(T([.60, 0, .80])); lean = 21; s.put("DH_WELL_V01", W(mid + d * .855 + up * .485), yaw + np.degrees(np.arctan2(d[0], d[2])), 90 - lean, 14, cuts=[cut(*COVER, only=True)], name="Cover", pivot=mid + up * .845)
    h = Shape("Ring", seed=47); n = 11                                                                                                         # what the stones lie in, and the beams that lie on them
    for r_, sg in ((.585, 1), (.478, -1)):
        for k, m_ in enumerate((24, 12, 8)): a = np.linspace(0, 2 * np.pi, m_ + 1); e = np.stack([np.cos(a), 0 * a, np.sin(a)], -1); P = np.stack([e * r_ + up * y for y in (.0, .40, .80)]) + mid; h.net(k, W(P), uv("gray" if k == 2 and sg > 0 else "deep", np.broadcast_to(np.abs((a / np.pi * 2) % 2 - 1), (3, m_ + 1)), np.broadcast_to(T([[.02], [.5], [.98]]), (3, m_ + 1))), np.broadcast_to(e * sg, P.shape) @ M.T)
    for i in range(n):
        a = (i + .5) / n * 2 * np.pi + .2; e, tn = T([np.cos(a), 0, np.sin(a)]), T([-np.sin(a), 0, np.cos(a)]); y0, y1 = .772 + g.uniform(-.004, .006), .828 + g.uniform(-.006, .008); half = np.pi / n - .012; lane = g.uniform(0, .5); q = [(rr * np.cos(a + z * half) / (np.cos(half) if rr > .5 else 1), rr * np.sin(a + z * half) / (np.cos(half) if rr > .5 else 1)) for rr, z in ((.435, -1), (.70, -1), (.70, 1), (.435, 1))]; bot, top_ = [mid + T([x_, y0, z_]) for x_, z_ in q], [mid + T([x_, y1, z_]) for x_, z_ in q]; c_ = np.mean(bot + top_, 0)
        for f in ((*top_,), (*bot,), *((bot[j], bot[(j + 1) % 4], top_[(j + 1) % 4], top_[j]) for j in range(4))):
            f = T(f); nn = unit(np.cross(f[1] - f[0], f[2] - f[0])); nn *= np.sign(nn @ (f.mean(0) - c_)); st = f - c_; uu = np.clip(.5 + (st @ tn) / 1.2 + (i % 3 - 1) * .28, 0, 1); vv = np.clip(lane + .25 + (st @ (e if abs(nn[1]) > .5 else up)) / .45, 0, 1); t = uv("gray", uu, vv); w3 = W(f); nn = M @ nn
            for k in (0, 1, 2): h.add(k, [(w3[0], w3[1], w3[2]), (w3[0], w3[2], w3[3])], [(nn,) * 3] * 2, [(t[0], t[1], t[2]), (t[0], t[2], t[3])])
    s.own(h)
    w = Shape("Water", seed=42); a = np.linspace(0, 2 * np.pi, 25); ring = np.stack([np.cos(a) * .47, 0 * a, np.sin(a) * .47], -1)
    for k, n in enumerate((1, 2, 4)): q = ring[::n]; w.fan(k, W(mid + up * .20), q @ M.T + W(mid + up * .20), up, uv("water", .5, .5), uv("water", .5 + .45 * np.cos(a[::n]), .5 + .45 * np.sin(a[::n])))
    s.own(w, last=1)
    r = Shape("RopeDown", seed=43); tube(r, W([(-.02, 1.46, .088), (-.022, 1.2, .080), (-.03, .8, .072), (-.035, .195, .066)]), .0085, "rope", (7, 4, 3), (1, 1, 1), tiers=(0, 1)); s.own(r, "before", last=1)
    b = T([.10, .826, .505]); s.put("DH_FIRE_BUCKET_V01", W(b), yaw + 35, side="after"); r = Shape("RopeUp", seed=44); tube(r, W(smooth_path(((-.02, 1.46, .088), (-.03, 1.28, .11), (-.01, 1.05, .20), (.05, 1.06, .36), (.09, 1.19, .46), (.10, 1.205, .50)), 22)), .0085, "rope", (7, 4, 3), (1, 2, 8), tiers=(0, 1)); s.own(r, "after", last=1)
    # a towel on a nail, a bench with a second bucket, a cup that somebody left
    nail = W((-.835, 1.86, .098)); fr = M @ T([0, 0, 1.]); sd = M @ T([1., 0, 0])
    def start(u, v): across, front = pleat(v, .44, .06 + .19 * u ** .5, 4); q = nail + fr * (.035 + front * (.35 + .5 * u))[..., None] + sd * across[..., None] - up * (u * .80 - .03 * np.abs(v - .5))[..., None]; return q[..., 0], q[..., 1], q[..., 2]
    post = placed(box((-.841, 1.3, 0), (.062, 1.5, .076)), o, M.T); t = Cloth(31, 25, (.86, .44), start, bend=.006, thick=.005, rub=.5, seed=45, press=0); t.hold((slice(9, 16), 0)); t.run(2.4, [post, ground()], wind=lambda p, f: (.5 + .5 * np.sin(f * 2 + p[:, 1:2] * 5)) * sd * .8, settle=.5); s.own(cloth(Shape("Towel"), t, "linen", (.43, .30, 1, .74), steps=(1, 6, 6)))
    c = Shape("Bench", seed=46); wedge(c, W((-1.62, .335, .10)), W((-1.42, .325, 1.18)), .150, 180, -up, "spruce", "split", (1, 2), arc=(7, 4, 2), rough=.06)
    for z in (.26, .98): q = T([-1.59 + (z - .1) * .185, 0, z]); log(c, W(q + [.01, -.20, 0]), W(q + [0, .215, 0]), .095, .088, "spruce", (3, 0), sides=(11, 7, 4), rings=(3, 2, 2), lumps=.05)
    s.own(c); s.put("DH_FIRE_BUCKET_V02", W((-1.12, .155, 1.28)), 62, 0, 84, last=1); s.put("DH_KETTLE_V01", W((-1.555, .330, .36)), 200, last=0)
    for k in (0, 45): s.solid(W(mid + up * .415), (1.14, .83, 1.14), yaw + k)
    for x in (-.841, .724): s.pole(W((x, 0, 0)), W((x, 2.7, 0)), .07)
    s.solid(W((-1.52, .20, .64)), (.32, .42, 1.12), yaw + 10.5); s.hands(*W((-.05, 1.0, .62))); s.finds((.75, .02, 1.30), (-.10, .02, 1.10), (.35, .02, 1.85), (-.60, .02, 1.75)); return s


# ================================================================ table: somebody got up in the middle of a meal and did not come back
def plate(o, at, M=np.eye(3), r=.115, tiers=(0, 1)): lathe(o, [(0, .001), (.62 * r, 0), (r, .020), (.985 * r, .024), (.60 * r, .007), (0, .006)], ["enamel", "enamel", "blue", "enamel", "enamel"], at, M, sides=(20, 9, 5), tiers=tiers)
def mug(o, at, M=np.eye(3), color="enamel", tiers=(0, 1)):
    lathe(o, [(0, .001), (.036, 0), (.040, .006), (.040, .078), (.042, .082), (.037, .080), (.036, .012), (0, .010)], [color] * 3 + ["blue", "blue", color, "glaze"], at, M, sides=(16, 7, 4), tiers=tiers); a = np.linspace(-1.35, 1.35, 9); tube(o, T(at) + np.stack([.040 + .026 * np.cos(a), .042 + .026 * np.sin(a), 0 * a], -1) @ M.T, .0036, color, (5, 3, 3), (1, 4, 4), tiers=(0,))
def bottle(o, at, M=np.eye(3), color="amber", tiers=(0, 1)): lathe(o, [(0, .004), (.034, 0), (.037, .006), (.037, .150), (.030, .180), (.0135, .212), (.0135, .250), (.0165, .252), (.0165, .264), (.011, .265), (.010, .278), (0, .279)], [color] * 9 + ["bone", "bone"], at, M, sides=(14, 7, 4), every=(1, 3, 5), tiers=tiers)
def candle(o, at, high=.07, r=.013, M=np.eye(3), tiers=(0, 1)): lathe(o, [(r * 2.3, 0), (r * 1.5, .004), (r * 1.02, .010), (r, high * .6), (r * 1.04, high), (r * .5, high - .003), (0, high - .004)], ["wax"] * 6, at, M, sides=(11, 6, 4), tiers=tiers); tube(o, T(at) + T([[0, high - .005, 0], [.001, high + .005, .001], [.004, high + .010, .002]]) @ M.T, .0014, "black", (4, 3, 3), tiers=(0,))


def table():
    s = Spot("Table", (18, 40, 150)); yaw = -15; o = T([.05, 0, -.40]); M, _ = s.put("DH_TRESTLE_TABLE_V01", o, yaw); W = lambda p: np.asarray(p, float) @ M.T + o; top = .772; bodies = [placed(box((0, top - .022, 0), (.782, .022, .423)), o, M.T), *(placed(box((x, .36, 0), (.07, .36, .30)), o, M.T) for x in (-.58, .58)), ground()]
    def start(cx, cz, turn_, y=.90): R = M @ turn(turn_); return lambda u, v: tuple(np.moveaxis(W((cx, y, cz)) + ((u - .5) * 1.5)[..., None] * (R @ [1., 0, 0]) + ((v - .5) * 1.0)[..., None] * (R @ [0, 0, 1.]) + (.02 * np.sin(u * 14) * np.sin(v * 11))[..., None] * up, -1, 0))
    c = Cloth(49, 33, (1.5, 1.0), start(.24, .27, 13), bend=.03, thick=.008, rub=.85, seed=51, press=.03); c.run(2.6, bodies, settle=.7); s.own(cloth(Shape("Cloth"), c, "linen", (0, 1, 1, 0), steps=(1, 4, 8)), "before")
    c = dropped(*W((.30, 0, .93))[[0, 2]], 1.5, 1.0, yaw + 22, 124, (41, 33), 4, .68, .007, bodies, seconds=.8); s.own(cloth(Shape("ClothFallen"), c, "linen", (0, 1, 1, 0), steps=(1, 4, 8)), "after")
    d = Shape("Meal", seed=53); y = top + .017; plate(d, W((-.36, y, .17)), turn(0, 2, 1)); plate(d, W((.30, y, .10)), turn(0, -1, 2)); mug(d, W((-.12, y, .24)), M @ turn(200)); mug(d, W((.55, y + .036, .20)), M @ turn(40, 0, 90) ); bottle(d, W((.02, y, -.02)), M); candle(d, W((.14, y, -.17)), .055); lathe(d, [(0, .001), (.050, 0), (.055, .012), (.050, .013), (0, .006)], ["glaze"] * 4, W((.14, y - .004, -.17)), M, sides=(14, 7, 4), tiers=(0, 1)); s.own(d, "before", last=1)
    d = Shape("MealAfter", seed=54); y = top + .001; plate(d, W((-.44, y, -.16)), turn(0, 2, 1)); plate(d, W((-.86, .055, .62)), M @ turn(20, 0, 27)); mug(d, W((-.60, .040, 1.02)), M @ turn(65, 0, 90)); mug(d, W((.62, y, -.22)), M @ turn(150)); bottle(d, W((.22, y + .037, -.24)), M @ turn(28, 90, 0)); candle(d, W((-.14, y, -.27)), .055); s.own(d, "after", last=1)
    s.put("DH_RATIONS_V01", W((-.52, top + .001, -.24)), yaw + 24, last=1); s.put("DH_STORM_LAMP_V01", W((.60, top + .010, -.06)), yaw + 70, side="before", last=1); s.put("DH_STORM_LAMP_V01", W((.98, .085, .35)), yaw + 70, 88, 0, side="after", last=1)
    s.put("DH_SPINDLE_CHAIR_V01", W((-.30, 0, -.86)), yaw + 14); s.put("DH_SPINDLE_CHAIR_V01", W((1.30, .225, -.32)), yaw + 60, 0, 90)
    s.solid(W((0, .385, 0)), (1.56, .77, .84), yaw); s.solid(W((-.30, .46, -.86)), (.44, .92, .42), yaw + 14); s.solid(W((1.0, .22, -.30)), (.90, .44, .50), yaw + 60); s.hands(*W((-.02, .92, .44))); s.finds(W((-.18, top + .01, .16)), W((.44, top + .01, .13)), W((-.35, .02, .95)), W((.12, .02, 1.45))); return s


# ================================================================ woodpile: a stack of firewood under a small roof, a stump with an axe
def heap(g, half, high, radii, tries=70):
    """round things dropped into a frame, each one to the lowest place it finds: x, y, radius"""
    c, missed = [], 0
    while missed < 4:
        r = g.uniform(*radii); xs = g.uniform(-half + r, half - r, tries); ys = np.full(tries, r)
        if c: C = T(c); d = np.abs(xs[:, None] - C[:, 0]); R = r + C[:, 2]; ys = np.maximum(ys, np.where(d < R, C[:, 1] + np.sqrt(np.maximum(R ** 2 - d ** 2, 0)), r).max(1))
        i = ys.argmin()
        if ys[i] + r > high: missed += 1; continue
        c.append((xs[i], ys[i], r))
    return c


def woodpile():
    s = Spot("Woodpile", (18, 40, 150)); yaw = 8; M = turn(yaw); o = T([-.25, 0, -.80]); W = lambda p: np.asarray(p, float) @ M.T + o; g = np.random.default_rng(61); both, before = Shape("Stack", seed=62), Shape("StackTop", seed=63); half = 1.13
    lying = heap(g, half, 1.16, (.047, .078)); front = M @ [0, 0, 1.]
    for i, (x, y, r) in enumerate(lying):
        kind = g.choice(3, p=(.56, .20, .24)); z = g.uniform(-.030, .034); L = g.uniform(.32, .37); lean = g.uniform(-.012, .012); a, b = W((x - lean, y, z - L / 2)), W((x + lean, y, z + L / 2)); hole = -.66 < x < .14 and y > .64 + .25 * abs(x + .26); top_ = not any(abs(x - q) < (r + t) * .7 and w > y for q, w, t in lying); o_ = Shape("one", seed=600 + i); bark = "birch" if g.random() < .15 else "spruce"; e = int(g.integers(4)), int(g.integers(4))
        if kind == 2: log(o_, a, b, r * 1.0, r * .97, bark, e, sides=(9, 6, 4), rings=(2, 2, 2), bend=(0, 0), lumps=.08, cut=.05)
        else: q = rad(g.choice([45, 135, 225, 315] if kind == 0 else [0, 90, 180, 270]) + g.normal() * 13); f = M @ T([np.cos(q), np.sin(q), 0]); R = r * (1.88 if kind == 0 else 1.34); c_ = f * R * (.60 if kind == 0 else .42); wedge(o_, a - c_, b - c_, R, g.uniform(80, 100) if kind == 0 else 180, f, bark, "split", e, arc=(3, 2, 1) if kind == 0 else (5, 3, 2), rough=.07)
        o_.t[2][:] = [(P, N, U) for P, N, U in o_.t[2] if N[0, 0] @ front > .5 or top_ and len(P) > 1]; o_.t[1][:] = [(P, N, U) for P, N, U in o_.t[1] if N[0, 0] @ front > -.5]; (before if hole else both).join(o_)
    def dark(o_, x0, x1, y0, y1): o_.net(0, W([[(x0, y0, .055), (x1, y0, .055)], [(x0, y1, .055), (x1, y1, .055)]]), uv("coal", [[0, 1], [0, 1]], [[0, 0], [1, 1]]), np.broadcast_to(front, (2, 2, 3))); [o_.t[k].append(o_.t[0][-1]) for k in (1, 2)]
    dark(both, -half + .04, half - .04, 0, .60); dark(both, -half + .04, -.66, .60, 1.02); dark(both, .14, half - .04, .60, 1.02); dark(before, -.66, .14, .60, 1.02)
    s.own(both); s.own(before, "before"); h = Shape("Shed", seed=64)
    for x in (-half - .10, half + .10):
        for z, top in ((.30, 1.60), (-.30, 1.90)): e = g.uniform(-.03, .03, 2); log(h, W((x, -.30, z)), W((x + e[0], top, z + e[1])), .050, .043, "spruce", (1, 3), sides=(9, 5, 3), rings=(4, 2, 2), lumps=.06)
    for z, y in ((.30, 1.625), (-.30, 1.925)): log(h, W((-half - .30, y, z)), W((half + .32, y + g.uniform(-.02, .02), z)), .044, .038, "spruce", (0, 2), sides=(9, 5, 3), rings=(5, 3, 2), lumps=.05)
    for i in range(5): board(h, W((-half / 2 - .02, .14 + i * .215, -.205)), (half * 1.05, .19, .018), M @ turn(0, 0, g.uniform(-1, 1)), "gray", tiers=(0, 1, 2)); board(h, W((half / 2 + .02, .14 + i * .215, -.210)), (half * 1.05, .19, .018), M @ turn(0, 0, g.uniform(-1, 1)), "gray", tiers=(0, 1, 2))
    n = 16; pitch = np.degrees(np.arctan2(.30, .60))
    for i in range(n):
        if i == 11: continue
        L = g.uniform(1.10, 1.20) * (.72 if i == 4 else 1); x = -half - .27 + i * (2 * half + .54) / (n - 1); board(h, W((x, 1.822 + (i % 2) * .017 + g.uniform(0, .004), .0 - (.14 if i == 4 else 0) * 1)) + M @ turn(0, pitch) @ [0, 0, g.uniform(-.03, .05)], (g.uniform(.165, .178), .018, L), M @ turn(g.uniform(-1.2, 1.2), pitch, g.uniform(-1.5, 1.5)), "gray" if i % 5 else "split")
    s.own(h); b = T([1.62, 0, .52]); s.put("Stump", W(b), 40, 0, 0, .56); s.put("DH_AXE_V01", W(b + [0, .372, 0]), yaw + 118, 0, -115, last=1, pivot=(.078, .640, 0))      # the far corner of the edge is 6 cm deep in the block, the haft rises to the side away from the pile
    # chips, and pieces that fell down
    f = Shape("Chips", seed=65)
    for i in range(110): q = b + T([g.normal() * .42, 0, g.normal() * .36]) if i < 80 else T([g.uniform(-1.1, 1.0), 0, g.uniform(.25, .8)]); L, w_ = g.uniform(.03, .09), g.uniform(.015, .04); R = turn(g.uniform(0, 360), g.uniform(-22, 22), g.uniform(-22, 22)); p = [W(q + [0, .016, 0]) + R @ v for v in ((-L / 2, 0, -w_ / 2), (L / 2, .004, -w_ / 3), (L * .4, 0, w_ / 2), (-L * .45, .003, w_ / 3))]; nn = R @ up; c_ = g.uniform(.1, .85, 2); t = uv("split", T([0, L, L * .9, .003]) / 1.2 + c_[0], T([0, 0, w_, w_]) / .52 + c_[1]); [f.add(0, [(p[0], p[1], p[2]), (p[0], p[2], p[3])], [(nn * z,) * 3] * 2, [(t[0], t[1], t[2]), (t[0], t[2], t[3])]) for z in (1, -1)]
    s.own(f, last=0); s.own(wood(s, "Loose", ((.92, .62, 35), (1.10, .86, -20), (2.16, .10, 75), (.78, .98, 80), (1.96, 1.05, 12), (-1.55, .42, 60, .17, 24), (1.30, 1.22, -52)), (.080, .105), (.32, .37), 66).moved(M, o), last=2)
    s.own(wood(s, "Pulled", ((-.72, .52, 15), (-.46, .74, -38), (-.10, .50, 62), (-.95, .82, 84), (-.28, 1.02, 8), (.18, .78, -70), (-.60, .60, 100, .15, 10), (.34, .50, 30), (-.18, .62, -15, .16, -12), (-1.10, .55, -25)), (.080, .105), (.32, .37), 67).moved(M, o), "after"); k = Shape("Box", seed=68); board(k, W((-.27, .735, -.03)), (.27, .13, .17), M @ turn(9, 0, 2), "red", c=.006, tiers=(0, 1)); board(k, W((-.27, .806, -.03)), (.28, .018, .18), M @ turn(9, 0, 2), "red", c=.004, tiers=(0, 1)); tube(k, W(T([[-.31, .815, -.02], [-.30, .845, -.015], [-.24, .846, -.01], [-.23, .815, -.01]])), .006, "iron", (5, 3, 3), tiers=(0,)); s.own(k, "after", last=1)
    s.solid(W((0, .56, 0)), (2 * half + .10, 1.12, .44), yaw); [s.pole(W((x, 0, z)), W((x, 1.6, z)), .05) for x in (-half - .10, half + .10) for z in (.30, -.30)]; s.solid(W(b + [0, .18, 0]), (.44, .36, .44), 40); s.hands(*W((-.27, .85, .32))); s.finds(W((-1.25, .02, 1.05)), W((-.62, .02, 1.45)), W((.05, .02, 1.50)), W((.62, .02, 1.62))); return s


# ================================================================ fuel: a compressor, barrels and cans that nobody came back for
def fuel():
    s = Spot("Fuel", (18, 40, 150)); g = np.random.default_rng(71); s.put("DH_AIR_COMPRESSOR_V01", (-1.18, -.01, -.62), 24, 0, 2); s.solid((-1.18, .50, -.62), (1.14, 1.0, .54), 24)
    far = Shape("BarrelsFar", seed=72); places = (((1.02, -.02, -1.02), 40, 0, 0), ((.36, -.06, -1.42), 130, 0, 5), ((1.86, .295, -.02), 62, 90, 0))
    for at, y, p, r in places:
        M, q = s.put("RustyBarrel", at if p == 0 else T(at) - turn(y, p, r) @ [0, .45, 0], y, p, r, last=0); lathe(far, [(0, .006), (.292, 0), (.297, .30), (.297, .60), (.292, .88), (0, .872)], ["glaze", "glaze", "glaze", "glaze", "coal"], q, M, sides=(16, 12, 7), tiers=(1, 2)); s.solid(q + M @ T([0, .45, 0]), (.56, .90, .56), y, p, r) if p == 0 else s.solid(q + M @ T([0, .45, 0]), (.30, .92, 0), y, p, r, round_=True)
    far.t[0] = []; s.own(far)
    M, q = s.put("DH_PALLET_V01", (.02, -.01, -.22), 13, 1, 0, last=1); W = lambda p: q + np.asarray(p, float) @ M.T; s.solid(W((0, .07, 0)), (1.18, .15, .90), 13)
    s.put("DH_JERRY_CAN_V02", W((-.36, .145, .10)), 13 + 82); s.put("DH_JERRY_CAN_V02", W((-.08, .145, .04)), 13 + 97, side="before"); s.put("DH_FUEL_CANISTER_V01", W((.22, .395, .09)), 13 + 78, side="before"); s.put("DH_FUEL_CANISTER_V01", W((.42, .395, -.22)), 13 + 20)
    s.put("DH_JERRY_CAN_V02", (.55, .095, .78), 38, 90, 0, side="after"); s.put("DH_FUEL_CANISTER_V01", W((.12, .255, .12)), 13 + 40, 90, 0, side="after"); s.put("DH_FUEL_CANISTER_V01", (-.92, .10, .86), -32, 90, 0)
    h = Shape("Hose", seed=73); a = np.linspace(0, 1, 60); coil = np.stack([-.62 + (.30 - .05 * np.sin(a * 9)) * np.cos(a * 14.5), .016 + .010 * (a * 2.3 % 1) + .012 * np.sin(a * 31) ** 2, .32 + (.27 + .04 * np.cos(a * 7)) * np.sin(a * 14.5)], -1); lead = smooth_path(((-1.02, .42, -.36), (-.90, .22, -.20), (-.62, .05, -.02), coil[0]), 14)[:-1]; end = smooth_path((coil[-1], coil[-1] + [-.16, -.005, .20], coil[-1] + [-.10, -.005, .55], coil[-1] + [.22, -.005, .78]), 14)[1:]; tube(h, np.vstack([lead, coil, end]), .0125, "cable", (7, 4, 3), (1, 3, 10), tiers=(0, 1)); tube(h, [end[-1], end[-1] + [.05, .001, .03]], .016, "tin", (8, 4, 3), tiers=(0,), ends=("tin", "black")); s.own(h, last=1)
    # oil that ran out of the lying barrel, a funnel, and barrier tape from the barrel to a stake
    p = Shape("Oil", seed=74); ph = g.uniform(0, 6.3, 12); wave = lambda a, k=1: 1 + .17 * np.sin(3 * a + ph[0]) + .10 * np.sin(5 * a + ph[1]) + k * (.055 * np.sin(9 * a + ph[2]) + .045 * np.sin(14 * a + ph[3]) + .035 * np.sin(23 * a + ph[4])); C = T([1.46, 0, .44])
    land(p, lambda x, z, t: .011 - .026 * t ** 5 + .006 * np.sin(x * 23 + ph[5]) * np.sin(z * 27 + ph[6]), lambda a: T([np.cos(a) * .60, np.sin(a) * .43]) * (wave(a) + .05 * np.sin(17 * a + ph[7]) + .04 * np.sin(31 * a + ph[8])), rings=(5, 2, 1), segs=(72, 24, 9), at=C); land(p, lambda x, z, t: .019 - .016 * t ** 8, lambda a: T([np.cos(a) * .47, np.sin(a) * .32]) * wave(a, 1.3), rings=(3, 2, 1), segs=(72, 24, 9), piece="water", at=C, scale=8)
    for i in range(26): a = g.uniform(0, 6.283); q = C + T([np.cos(a) * .60, 0, np.sin(a) * .43]) * wave(a) * g.uniform(.86, 1.35); r_ = g.uniform(.010, .046) * (1 if i < 9 else .5); land(p, lambda x, z, t: .015 - .010 * t ** 4, lambda b_, r_=r_, j=i: T([np.cos(b_), np.sin(b_)]) * r_ * (1 + .22 * np.sin(2 * b_ + j) + .14 * np.sin(3 * b_ + 2 * j)), rings=(1, 1, 1), segs=(11, 7, 5), piece="water", at=q, scale=8, tiers=(0,))
    s.own(p, last=1)
    f = Shape("Funnel", seed=75); lathe(f, [(.010, 0), (.013, .07), (.085, .15), (.088, .165), (.083, .152), (.010, .071)], ["tin"] * 5, T([1.02, .86, -1.02]) + [.09, .015, .06], turn(30, 0, 8), sides=(16, 8, 5), tiers=(0, 1)); s.own(f, last=1)
    t = Shape("Tape", seed=76); stake = T([2.28, 0, 1.22]); log(t, stake - up * .30, stake + [.05, 1.08, -.03], .026, .022, "split", (1, 3), sides=(7, 4, 3), rings=(3, 2, 2)); around = np.linspace(.3, .3 + 2 * np.pi, 15); hoop = T([1.02, .70, -1.02]) + np.stack([np.cos(around) * .312, .012 * np.sin(around * 2), np.sin(around) * .312], -1); ribbon(t, hoop, .075, "strip", side=up, tiers=(0,)); ribbon(t, T([1.02, .70, -1.02]) + (hoop - [1.02, .70, -1.02]) * [1.10, 1, 1.10], .075, "strip", side=up, tiers=(1, 2), every=(1, 1, 2)); x = np.linspace(0, 1, 18); a0, b0 = hoop[0], stake + [.05, .97, -.03]; sag = lerp(a0, b0, x) - up * (.13 * np.sin(np.pi * x) ** .9)[:, None]; ribbon(t, sag, .075, "strip", side=unit(up + T([.2, 0, .3])), twist=2.6, tiers=(0, 1, 2), every=(1, 2, 4)); ribbon(t, smooth_path((b0, b0 + [.05, -.10, .06], b0 + [.03, -.42, .10], b0 + [.10, -.80, .06], b0 + [.02, -.955, .22], b0 + [-.20, -.958, .40]), 18), .075, "strip", side=unit(T([.8, .1, .5])), twist=1.4, tiers=(0, 1, 2), every=(1, 2, 4)); s.own(t)
    s.pole(stake, stake + up * 1.05, .035); s.hands(*W((.05, .62, .12))); s.finds((-.18, .02, .92), (.30, .02, 1.42), (1.05, .02, 1.15), (-.45, .02, 1.62)); return s


def lerp3(a, b, c, d, u, v): a, b, c, d = (T(x, float) for x in (a, b, c, d)); q = (a * (1 - u[..., None]) + b * u[..., None]) * (1 - v[..., None]) + (c * (1 - u[..., None]) + d * u[..., None]) * v[..., None]; return q[..., 0], q[..., 1] + .02 * np.sin(u * 17) * np.sin(v * 13), q[..., 2]


def smooth_path(p, n):
    """a soft curve through points"""
    p = T(p, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); t = np.linspace(0, len(p) - 3 - 1e-6, n); i = t.astype(int); f = (t - i)[:, None]; a, b, c, d = (p[i + k] for k in range(4)); return .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)


def ribbon(s, path, wide, piece, tiers=(0, 1), every=(1, 3, 8), side=None, twist=0.0):
    """a flat band along a path, both sides"""
    path = T(path, float); d = unit(np.gradient(path, axis=0)); w = unit(np.cross(d, up)) if side is None else unit(np.broadcast_to(T(side, float), d.shape)); run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    if twist: a = np.linspace(0, twist, len(path))[:, None]; w = unit(w * np.cos(a) + np.cross(d, w) * np.sin(a))
    for k in tiers: i = np.unique(np.r_[np.arange(0, len(path), every[k]), len(path) - 1]); P = np.stack([path[i] - w[i] * wide / 2, path[i] + w[i] * wide / 2], 1); u = 1 - np.abs((run[i] / PIECES[piece][4]) % 2 - 1); s.net(k, P, uv(piece, np.stack([u, u], 1), np.broadcast_to([0., 1.], (len(i), 2))), both=True)
    return s


# ================================================================ things that several of the other places need
WIND = "DH_WINDTHROW"; angles = lambda R: (np.degrees(np.arctan2(R[0, 2], R[2, 2])), np.degrees(-np.arcsin(np.clip(R[1, 2], -1, 1))), np.degrees(np.arctan2(R[1, 0], R[1, 1])))       # yaw, pitch, roll of a matrix
def bark_uv(s, t): return np.stack([(8 + 4080 * np.clip(s, 0, 5.2) / 5.2) / 4096, 1 - (8 + 816 * np.clip(t, 0, 1)) / 2048], -1)                       # the mossy trunk on the sheet of the fallen trunks; its top is t = .5
def torn_uv(u, v): return np.stack([(2030 + 990 * np.clip(u, 0, 1)) / 4096, 1 - (1332 + 690 * np.clip(v, 0, 1)) / 2048], -1)                         # broken wood on it, the fibers run along v


def moss_uv(u, v): return np.stack([(1020 + 960 * np.clip(u, 0, 1)) / 4096, 1 - (860 + 960 * np.clip(v, 0, 1)) / 2048], -1)                               # the mossy ground on it


def canvas(name, c, strips=3, along=(0, 1), steps=(1, 5, 10)):
    """a Cloth of green canvas: strips sewn together, side by side across v"""
    o = Shape(name); N = c.normals(); T_ = uv("canvas", along[0] + (along[1] - along[0]) * c.u, 1 - np.abs((np.clip(c.v, 0, 1) * strips) % 2 - 1))
    for k in range(3): i, j = np.arange(0, c.nv, steps[k]), np.arange(0, c.nu, steps[k]); assert i[-1] == c.nv - 1 and j[-1] == c.nu - 1; q = np.ix_(i, j); o.net(k, c.P[q], T_[q], N[q], both=True)
    return o


def dropped(cx, cz, w, h, yaw, seed, n=(33, 25), folds=4, tight=.66, thick=.008, bodies=None, base=0.0, seconds=.7):
    """a cloth that somebody let fall: it touches the ground in the valleys of its folds and stays there"""
    g = np.random.default_rng(seed); a = g.uniform(0, 6.3, 4); f = crumpled(cx, cz, w, h, yaw, base + .05 + .16 * w / folds, tight, folds, seed, .92); c = Cloth(*n, (w, h), lambda u, v: f(u + np.sin(np.pi * u) * (.050 * np.sin(v * 4.2 + a[0]) + .030 * np.sin(v * 9.7 + u * 6 + a[1]) + .035 * np.sin(u * 8.3 + a[2])), v + .03 * np.sin(u * 5 + a[3])), bend=.012, thick=thick, rub=1.0, seed=seed, press=0); y = c.P[..., 1]; low = np.zeros(y.shape, bool); low[:, 1:-1] = (y[:, 1:-1] <= y[:, :-2]) & (y[:, 1:-1] < y[:, 2:]); low &= (np.arange(n[1]) % 4 == 2)[:, None] & (g.random(low.shape) < .8); to = c.P[low].copy(); to[:, 1] = base + thick
    c.hold(low, to); c.run(seconds, bodies or [ground()], settle=.35, damp=.94); return c


def model_height(name, at, M, scale=(1, 1, 1), cell=.05):
    """how high a delivered model stands above a place: x, z -> y"""
    f = glob.glob(f"{PROJECT}/Assets/Art/Production/**/{name}.fbx", recursive=True)[0]; V = np.concatenate([G.v[G.idx].reshape(-1, 3, 3) for G in split.read(f)[0].values()]); V = (V * T(scale, float)) @ M.T + T(at, float); g = np.random.default_rng(1); a = g.random((600, len(V), 2)); s = a.sum(-1) > 1; a[s] = 1 - a[s]; P = (V[None, :, 0] + a[..., :1] * (V[None, :, 1] - V[None, :, 0]) + a[..., 1:] * (V[None, :, 2] - V[None, :, 0])).reshape(-1, 3); lo = P.min(0) - .2; H = np.full((100, 100), -9.); np.maximum.at(H, (np.clip(((P[:, 0] - lo[0]) / cell).astype(int), 0, 99), np.clip(((P[:, 2] - lo[2]) / cell).astype(int), 0, 99)), P[:, 1])
    return lambda x, z: H[np.clip(((np.asarray(x) - lo[0]) / cell).astype(int), 0, 99), np.clip(((np.asarray(z) - lo[2]) / cell).astype(int), 0, 99)]


def outward(P, mid): N = unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1))); return N * (1 if (N * (P - mid)).sum() > 0 else -1)


def sack(o, at, M=np.eye(3), long=.70, wide=.46, deep=.28, seed=1, tiers=(0, 1, 2), piece="linen", tie=True):
    """a filled sack that lies on the ground, its tied neck points to +x"""
    g = np.random.default_rng(seed); ph = g.uniform(0, 6.3, 6); prof = T([(0, .10), (.015, .66), (.06, .90), (.18, 1.0), (.45, 1.0), (.66, .94), (.78, .73), (.86, .40), (.90, .20), (.93, .19), (.96, .34), (1.0, .50)]); box_ = lambda x: np.sign(x) * np.abs(x) ** .80
    u0, u1, turned = (.26, .72, seed % 2) if seed % 3 else (.72, .26, seed % 2)
    for k, (seg, keep) in enumerate(((30, range(12)), (12, (0, 1, 3, 5, 6, 8, 11)), (6, (0, 1, 4, 6, 8, 11)))):
        if k not in tiers: continue
        a = np.linspace(0, 2 * np.pi, seg + 1); u, r = prof[list(keep), :1], prof[list(keep), 1:]; ruff = 1 + .15 * np.sin(a * 6 + ph[0]) * smoothstep(.70, .92, u) + .035 * np.sin(a * 3 + ph[1] + u * 5) + .02 * np.sin(a * 5 + u * 14 + ph[4]); y = deep * (.47 + .52 * box_(np.sin(a)) * r * ruff) * (1 - .22 * smoothstep(.55, .95, u)); y = np.maximum(y, .010 * (1 + np.sin(a * 5 + u * 9))); z = wide / 2 * box_(np.cos(a)) * r * ruff * (1 + .05 * np.sin(u * 9 + ph[2])); x = (u - .5) * long + .03 * long * np.sin(a * 2 + ph[3]) * (u < .9); P = np.stack(np.broadcast_arrays(x, y, z), -1); N = outward(P, np.stack(np.broadcast_arrays(x, deep * .47, 0 * z), -1)); v_ = np.abs((a / np.pi) % 2 - 1); v_ = 1 - v_ if turned else v_; t_ = uv(piece, np.broadcast_to(u0 + (u1 - u0) * u, P.shape[:2]), np.broadcast_to(.03 + .94 * v_, P.shape[:2])); o.net(k, P @ M.T + at, t_, N @ M.T)
        q = -3 if k == 0 else -2; o.net(k, P[q:] @ M.T + at, t_[q:], -N[q:] @ M.T); o.fan(k, P[q, :-1].mean(0) @ M.T + at, P[q] @ M.T + at, M[:, 0], uv("leather", .5, .5), uv("leather", .5 + .3 * np.cos(a), .5 + .3 * np.sin(a)))                                    # the open end above the knot
    if tie: a = np.linspace(0, 2 * np.pi * 2, 19); tube(o, T(at) + np.stack([(.915 - .5) * long + .006 * np.sin(a * .5), deep * (.47 * .80 + .115 * np.sin(a)), wide / 2 * .235 * np.cos(a)], -1) @ M.T, .006, "rope", (5, 3, 3), (1, 6, 6), tiers=[0] if 0 in tiers else [])
    return o


def ball(o, at, r, piece="red", tiers=(0, 1), sides=(9, 5, 4)): h = rad(np.linspace(-90, 90, 6)); return lathe(o, np.c_[np.cos(h) * r, np.sin(h) * r * .92], [piece] * 5, at, turn(*o.g.uniform(0, 360, 3)), sides=sides, every=(1, 2, 3), tiers=tiers)


def splinter(o, base, d, out, long, wide, thick, piece="split", tiers=(0, 1)):
    """a pointed piece of torn wood: d where it points, out where its broad side looks"""
    d, out, base = unit(T(d, float)), T(out, float), T(base, float); out = unit(out - d * (out @ d)); e = np.cross(d, out); tip = base + d * long + e * o.g.uniform(-.3, .3) * wide; q = [base + e * x * wide / 2 + out * z * thick / 2 for x, z in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; c, r = o.g.uniform(.02, .55, 2)
    for i in range(4):
        a, b = q[i], q[(i + 1) % 4]; n = unit(np.cross(b - a, tip - a)); n = n * np.sign(n @ ((a + b) / 2 - base) + 1e-12); w = min(.4, np.linalg.norm(b - a) / .52)
        for k in tiers: o.add(k, [(a, b, tip)], [(n,) * 3], [uv(piece, [c, c, min(1, c + long / 1.2)], [r, r + w, r + w / 2])])
    return o


def rag(o, at, long, wide, sway=(.25, .12), piece="linen", part=(.0, 1.0), seed=1, tiers=(0, 1, 2), gathered=.18):
    """a strip of cloth that hangs from a knot, moved a little by the wind"""
    g = np.random.default_rng(seed); ph = g.uniform(0, 6.3, 5)
    for k, (m, n) in enumerate(((19, 8), (7, 4), (4, 2))):
        if k not in tiers: continue
        v, u = np.meshgrid(np.linspace(0, 1, m), np.linspace(-.5, .5, n), indexing="ij"); wide_ = gathered + (1 - gathered) * smoothstep(0, .30, v); P = T(at, float) + np.stack([u * wide * wide_ * (.82 + .10 * np.sin(v * 5 + ph[1])) + sway[0] * v ** 1.6 * long, -v * long * (1 - .10 * v), .13 * wide * np.sin(u * 11 + ph[0] + v * 2.2) * (1 - .4 * v) * wide_ + sway[1] * v ** 1.6 * long + .03 * np.sin(v * 6 + ph[2]) * v], -1); o.net(k, P, uv(piece, part[0] + (part[1] - part[0]) * v, .5 + u * min(1, wide / PIECES[piece][5])), both=True)
    return o


def toadstool(o, at, high=.11, r=.05, M=np.eye(3), tiers=(0, 1)):
    lathe(o, [(r * .34, -.02), (r * .26, high * .35), (r * .22, high * .92)], ["bone", "bone"], at, M, sides=(8, 4, 3), tiers=tiers); prof = T([(r * .20, high * .93), (r * .97, high * .84), (r, high * .89), (r * .86, high * 1.06), (r * .52, high * 1.20), (0, high * 1.26)]); lathe(o, prof, lambda i, a: uv("cap", .5 + prof[i, 0] / r * .47 * np.cos(a), .5 + prof[i, 0] / r * .47 * np.sin(a)) if i > 1 else dab("bone")(i, a), at, M, sides=(14, 7, 4), tiers=tiers); return o


def antler(o, at, M=np.eye(3), side=1, big=1.0, tiers=(0, 1)):
    """one beam with its points"""
    q = lambda *p: T(at, float) + (T(p, float) * [side * big, big, big]) @ M.T; tube(o, smooth_path(q((0, 0, 0), (.06, .06, .03), (.17, .15, .07), (.25, .30, .06), (.25, .46, .00), (.20, .58, -.07)), 16), np.linspace(.019, .005, 16) * big, "bone", (7, 4, 3), (1, 4, 15), tiers=tiers)
    for a, b, c, r in (((.045, .045, .025), (.06, .10, .11), (.07, .17, .17), .010), ((.17, .15, .07), (.22, .19, .15), (.24, .27, .21), .010), ((.25, .30, .06), (.31, .35, .11), (.33, .44, .14), .009), ((.25, .44, .01), (.31, .49, .02), (.34, .57, .02), .007)): tube(o, smooth_path(q(a, b, c), 6), np.linspace(r, .003, 6) * big, "bone", (6, 3, 3), (1, 5, 5), tiers=tiers)
    return o


def brush(o, a, b, inward, n, high=(1.25, 1.85), lean=.34):
    """sticks that lean against a fence: a, b the line of their feet (x, z), inward where the fence is"""
    a, b, q, g = T([a[0], 0, a[1]]), T([b[0], 0, b[1]]), T([inward[0], 0, inward[1]]), o.g
    for i in range(n):
        f = (i + g.uniform(.1, .9)) / n; h = g.uniform(*high); foot = a + (b - a) * f + q * g.uniform(-.06, .05); top = foot + up * h + q * lean * h / 1.2 + (b - a) * g.normal() * .09; path = smooth_path((foot - up * .12, (foot + top) / 2 + T([g.normal(), 0, g.normal()]) * .04 - q * .03, top), 7); r = g.uniform(.010, .018); tube(o, path, np.linspace(r, r * .35, 7), "spruce", (5, 3, 3), (1, 3, 6), shift=g.random(), tiers=(0, 1, 2) if i % 2 else (0, 1))
        for _ in range(3): p = path[g.integers(2, 6)]; d = unit(T([g.normal(), 1.1, g.normal()]) * .8 + unit(top - foot)); tube(o, T([p, p + d * .16, p + d * .34 + up * g.uniform(-.03, .05)]), T([r * .55, r * .40, r * .15]), "spruce", (4, 3, 3), (1, 2, 2), tiers=(0, 1) if _ == 0 else (0,), shift=g.random())
    return o


def lashing(o, at, axis, r=.050, turns=3, tiers=(0,)): e = unit(np.cross(axis, up) if abs(unit(T(axis, float))[1]) < .9 else np.cross(axis, [1., 0, 0])); f = np.cross(unit(T(axis, float)), e); a = np.linspace(0, 2 * np.pi * turns, 12 * turns + 1); tube(o, T(at, float) + np.cos(a)[:, None] * e * r + np.sin(a)[:, None] * f * r + unit(T(axis, float)) * (a / a[-1] - .5)[:, None] * .034, .0055, "rope", (4, 3, 3), (1, 4, 6), tiers=tiers)
def toolbox(o, at, M=np.eye(3)): W = lambda p: T(at, float) + T(p, float) @ M.T; board(o, W((0, .070, 0)), (.27, .13, .17), M, "red", c=.006, tiers=(0, 1)); board(o, W((0, .141, 0)), (.28, .018, .18), M, "red", c=.004, tiers=(0, 1)); tube(o, W([[-.04, .150, .01], [-.03, .180, .015], [.03, .181, .02], [.04, .150, .02]]), .006, "iron", (5, 3, 3), tiers=(0,))
def thermos(o, at, M=np.eye(3)): lathe(o, [(0, .001), (.043, 0), (.046, .010), (.046, .200), (.039, .226), (.043, .232), (.043, .295), (.036, .305), (0, .306)], ["red", "red", "red", "tin", "tin", "tin", "tin", "tin"], at, M, sides=(16, 7, 4), tiers=(0, 1))


def mitten(o, at, M=np.eye(3), side=1):
    """a knitted mitten, flat on the ground, the cuff at its origin"""
    prof = T([(0, .040, .012), (.015, .043, .016), (.060, .039, .015), (.075, .044, .017), (.115, .052, .019), (.155, .051, .018), (.190, .040, .015), (.208, .022, .010), (.213, .002, .003)]); at = T(at, float)
    def part(prof, at_, M_, tiers):
        for k, (seg, keep) in enumerate(((14, range(len(prof))), (7, range(0, len(prof), 2)))):
            if k not in tiers: continue
            a = np.linspace(0, 2 * np.pi, seg + 1); q = prof[list(keep)]; x, w, h = q[:, :1], q[:, 1:2], q[:, 2:]; y = np.maximum(h * (1 + np.sin(a) * 1.05), .001); P = np.stack(np.broadcast_arrays(x, y, w * np.cos(a)), -1); o.net(k, P @ M_.T + at_, uv("knit", np.abs((a / np.pi * 1.5) % 2 - 1) + 0 * x, np.clip(x / .22, 0, 1) + 0 * a), outward(P, np.stack(np.broadcast_arrays(x, h, 0 * w * a), -1)) @ M_.T)
    part(prof, at, M, (0, 1)); part(prof[3:] * [.42, .42, .75] - [.03, 0, 0], at + M @ T([.080, .002, side * .034]), M @ turn(-side * 38), (0,)); return o


# ================================================================ hide: a hunter sat here for nights; his things still lie under the blanket
def hide():
    s = Spot("Hide", (18, 40, 150)); g = np.random.default_rng(81); s.put("DH_SPLIT_FENCE_V01", (-.28, -.10, -1.50), 7); s.put("DH_SPLIT_FENCE_V02", (1.50, -.08, -.40), 84); s.solid((-.28, .55, -1.52), (2.5, 1.1, .22), 7); s.solid((1.52, .55, -.40), (2.5, 1.1, .22), 84)
    b = Shape("Brush", seed=82); brush(b, (1.00, -2.02), (-1.62, -1.70), (.12, .99), 18); brush(b, (2.02, -1.55), (1.76, .72), (-.99, -.10), 15); s.own(b)
    tops = [T(p) for p in ((-1.52, 1.46, -1.24), (1.28, 1.54, -1.32), (-1.36, 1.90, .66), (1.32, 1.98, .80))]; f = Shape("Frame", seed=83); rods = []
    for q in tops: log(f, (q[0] + g.normal() * .04, -.30, q[2] + g.normal() * .04), q, .040, .032, "birch", (1, 3), sides=(9, 5, 4), rings=(4, 2, 2), lumps=.06); lashing(f, q - up * .02, up, .046, 3)
    for i, j in ((0, 1), (2, 3)): d = unit(tops[j] - tops[i]); rods.append((tops[i] - d * .20, tops[j] + d * .22)); log(f, *rods[-1], .034, .028, "birch", (0, 2), sides=(9, 5, 4), rings=(5, 3, 2), bend=(0, 0), lumps=.05)
    s.own(f); mid = [((r_[0] + r_[1]) / 2, unit(r_[1] - r_[0])) for r_ in rods]; on = lambda i, u: mid[i][0] + up * .046 + (np.asarray(u) - .5)[..., None] * 3.0 * mid[i][1]
    def roof(u, v): q = (v - 1 / 30) / (26 / 30); return tuple(np.moveaxis(on(0, u) * (1 - q)[..., None] + on(1, u) * q[..., None] + (.05 * np.sin(np.clip(q, 0, 1) * np.pi))[..., None] * up, -1, 0))
    c = Cloth(41, 31, (3.05, 2.46), roof, bend=.05, rub=.7, seed=84, warp=ragged(84, .004), press=.05); cols = np.arange(0, 41, 5); [c.hold((row, cols), on(i, cols / 40)) for i, row in ((0, 1), (1, 27))]
    c.run(1.5, [rod(*rods[0], .034), rod(*rods[1], .034)], wind=lambda p, t: .8 * np.sin(p[:, :1] * 4 + t * 3) * T([0, 1., .3]), settle=.5); s.own(canvas("Roof", c))
    o = Shape("Seat", seed=85); log(o, (.02, -.03, -.50), (.05, .40, -.47), .19, .18, "spruce", (1, 2), sides=(16, 9, 6), rings=(3, 2, 2), lumps=.04, cut=.05); s.own(o); s.solid((.03, .19, -.48), (.34, .40, .34))
    # the case under the blanket, and what is left of it afterwards
    at = T([-.88, 0, -.62]); R = turn(27); s.put("DH_LOOT_MILITARY_CASE_V01", at + up * .125, 27, scale=1.15, side="before", last=1); s.put("DH_LOOT_MILITARY_CASE_V01", (-.66, .195, -.30), 62, 90, 0, 1.15, side="after", last=1); q = turn(43); m = at + [.03, 0, .04]
    c = Cloth(41, 31, (1.40, 1.02), lambda u, v: tuple(np.moveaxis(m + up * (.34 + .02 * np.sin(u * 9) * np.sin(v * 7))[..., None] + ((u - .5) * 1.40)[..., None] * q[:, 0] + ((v - .5) * 1.02)[..., None] * q[:, 2], -1, 0)), bend=.03, thick=.012, rub=.9, seed=86, press=.02); c.run(1.4, [ground(), placed(box((0, .125, 0), (.28, .13, .20)), at, R.T)], settle=.5); s.own(cloth(Shape("Blanket"), c, "wool", (.06, .06, .80, .86), steps=(1, 5, 10)), "before")
    c = dropped(-1.02, 1.38, 1.40, 1.02, 62, 88, (41, 31), 5, .70, .012); s.own(cloth(Shape("BlanketFallen"), c, "wool", (.06, .06, .80, .86), steps=(1, 5, 10)), "after")
    k = Shape("Things", seed=88); thermos(k, (.40, 0, -.72)); mug(k, (.30, .001, -.30), turn(140)); w = T([1.32, 1.60, .842]); board(k, w, (.15, .23, .022), turn(2), "gray", tiers=(0, 1)); [antler(k, w + [z * .020, .045, .012], turn(2, -14), z, .92) for z in (-1, 1)]; clod(k, w + [0, .040, .016], .034, piece="bone", squash=(.9, 1, .6), tiers=(0,)); s.own(k, last=1); s.put("DH_RATIONS_V02", (.44, 0, -1.02), 20, last=1)
    # a rag on a high pole shows him where the wind comes from
    p = Shape("Vane", seed=89); log(p, (-1.84, -.35, -1.66), (-1.76, 3.25, -1.74), .030, .017, "birch", (1, 3), sides=(8, 5, 3), rings=(6, 3, 2), bend=(.03, .04), lumps=.06); rag(p, (-1.755, 3.20, -1.715), 1.20, .36, (.30, .16), seed=90); s.own(p)
    [s.pole((q[0], 0, q[2]), q, .045) for q in tops]; s.hands(-.80, .45, -.28); s.finds((.40, .02, .10), (-.32, .02, .52), (.52, .02, 1.22), (-.02, .02, 1.74)); return s


# ================================================================ cart: it fell on its side, one wheel in the air, its load in front of it
def cart():
    s = Spot("Cart", (18, 40, 150)); g = np.random.default_rng(91); yaw = 70; at = T([-.05, .665, -1.10]); M, _ = s.put("DH_HANDCART_V01", at, yaw, 0, 93, cuts=[cut((.20, .20, -.80), (.45, .58, -.56), drop=True)]); W = lambda p: at + np.asarray(p, float) @ M.T
    s.solid(W((0, .83, .50)), (.96, .38, 1.44), yaw, 0, 93); s.solid(W((.61, .50, .39)), (.10, 1.0, 1.0), yaw, 0, 93); s.solid(W((-.62, .50, .39)), (.10, 1.0, 1.0), yaw, 0, 93); [s.pole(W((x, .36, -1.28)), W((x, .56, -.20)), .045) for x in (-.36, .36)]
    o = Shape("Sacks", seed=92); sack(o, W((-.425, .84, .42)), turn(yaw + 84), seed=1); sack(o, (.72, 0, .62), turn(24), seed=2); sack(o, (-.20, 0, .48), turn(108), .66, .44, .26, seed=3); sack(o, (.62, .235, .42), turn(-28, 0, 9), .66, .43, .26, seed=4); s.own(o); s.solid((.70, .14, .58), (.66, .28, .44), 24); s.solid((-.20, .13, .48), (.62, .26, .42), 108)
    o = Shape("SackShut", seed=93); sack(o, (.16, 0, 1.28), turn(-38), seed=5); sack(o, (-.96, .462, .22), turn(62), .64, .42, .25, seed=6); s.own(o, "before"); s.put("DH_WOODEN_CRATE_V02", (-.95, -.01, .22), 25, 1, 0, .52, side="before"); s.solid((-.95, .23, .22), (.52, .47, .42), 25, side="before")
    o = Shape("SackOpen", seed=94); sack(o, (.10, -.015, 1.24), turn(-38), .66, .50, .17, seed=5, tie=False); sack(o, (-1.62, 0, .70), turn(-70), .64, .42, .25, seed=6); s.own(o, "after"); s.put("DH_WOODEN_CRATE_V02", (-1.00, .255, .30), 40, 0, 90, .52, side="after"); s.solid((-1.00, .24, .30) + turn(40, 0, 90) @ T([0, .234, 0]), (.52, .47, .42), 40, 0, 90, side="after")
    ph = g.uniform(0, 6.3, 4); o = Shape("Flour", seed=95); land(o, lambda x, z, t: .085 * np.clip(1 - t, 0, 1) ** 1.3 + .010 * np.sin(x * 31 + ph[0]) * np.sin(z * 27 + ph[1]) * (1 - t) - .012 * t ** 5, lambda a: T([np.cos(a) * .40, np.sin(a) * .29]) * (1 + .16 * np.sin(3 * a + ph[2]) + .09 * np.sin(5 * a + ph[3]) + .05 * np.sin(11 * a)), rings=(7, 3, 2), segs=(36, 16, 9), piece="linen", at=(.42, 0, 1.52), spin=.4); [clod(o, (.42 + np.cos(q) * r_ * 1.25, .008, 1.52 + np.sin(q) * r_), g.uniform(.012, .034), piece="linen", squash=(1, .4, 1), tiers=(0,)) for q, r_ in zip(g.uniform(0, 6.283, 26), g.uniform(.34, .56, 26))]; s.own(o, "after")
    def apples(name, places, side=None): o = Shape(name, seed=96); [ball(o, (x, .034, z), g.uniform(.032, .040)) for x, z in places]; s.own(o, side, last=1)
    apples("Apples", ((-.48, .98), (-.62, 1.16), (-.40, 1.22), (-.74, .92), (.98, 1.12), (1.14, .98), (-.86, 1.40))); apples("ApplesMore", ((-.56, 1.40), (-1.12, .98), (-.98, 1.16), (-1.24, 1.22), (-.70, 1.62), (-1.02, 1.52), (-1.36, 1.02), (-.90, .84)), "after")
    r = Shape("Rope", seed=97); a = np.linspace(0, 1, 56); tube(r, np.vstack([np.stack([1.42 + (.17 + .02 * np.sin(a * 11)) * np.cos(a * 19), .010 + .016 * a * 3 % .034, .88 + (.16 + .02 * np.cos(a * 9)) * np.sin(a * 19)], -1), smooth_path(((1.58, .03, .86), (1.50, .010, 1.16), (1.22, .010, 1.34), (1.34, .010, 1.62)), 14)]), .011, "rope", (6, 3, 3), (1, 3, 9), tiers=(0, 1)); s.own(r, last=1)
    s.hands(-.78, .62, .56); s.finds((-.30, .02, 1.62), (.98, .02, 1.42), (-.82, .02, 2.02), (.22, .02, 2.12)); return s


# ================================================================ trailer: it broke down with a wheel off, and nobody came back for the load
def trailer():
    s = Spot("Trailer", (18, 40, 220), 4.5); yaw, lean = -16, 11; at = T([-.10, -.16, -.55]); M = turn(yaw, lean); W = lambda p: at + np.asarray(p, float) @ M.T; N = "DH_TRAILER_V01"; WHEEL = ((-.02, -.02, .79), (.73, .74, 1.05)); COVER = ((-.90, 1.13, -.83), (1.93, 1.74, .83))
    s.put(N, at, yaw, lean, cuts=[cut(*WHEEL, drop=True), cut(*COVER, drop=True, big=1.5)], dress="DH_TRAILER_BARE"); [s.put(N, at, yaw, lean, cuts=[cut(*COVER, only=True, big=1.5, flip=f_)], name=n_, side="before") for n_, f_ in (("Cover", True), ("CoverInside", False))]; s.put(N, (1.78, .13, 1.36), 35, -81, 0, cuts=[cut(*WHEEL, only=True)], name="Wheel", pivot=(.355, .36, .92))
    def load(model, p, y=0, scale=1, **k): R = M @ turn(y); s.put(model, W(p), *angles(R), scale, **k)
    load("DH_WOODEN_CRATE_V01", (1.42, .672, -.24), 8, .56); load("DH_WOODEN_CRATE_V02", (.78, .672, .34), -24, .50); load("DH_WOODEN_CRATE_V02", (1.36, 1.180, -.22), 31, .40, last=1); load("DH_JERRY_CAN_V01", (.98, .672, -.50), 60, last=1)
    o = Shape("Sacks", seed=101); sack(o, W((.12, .672, -.34)), M @ turn(94), .66, .48, .28, seed=11); sack(o, W((-.42, .672, .22)), M @ turn(78), .66, .48, .28, seed=12); sack(o, W((.10, .672, .40)), M @ turn(20), .62, .44, .26, seed=13); s.own(o)
    # the canvas pushed together over the first hoop
    way = T([(-.87, 1.00), (-.825, 1.14), (-.44, 1.73), (0, 1.755), (.44, 1.73), (.825, 1.14), (.87, 1.00)]); far_ = np.r_[0, np.cumsum(np.linalg.norm(np.diff(way, axis=0), axis=1))]
    def curtain(u, v): q = v * far_[-1]; z, y = np.interp(q, far_, way[:, 0]), np.interp(q, far_, way[:, 1]); nz, ny = z * .75, y - .95; n_ = np.hypot(nz, ny); x, lift = pleat(np.clip(u + .025 * np.sin(v * 9) + .012 * np.sin(v * 23), 0, 1), 1.50, .50 + .10 * np.sin(v * np.pi), 5); lift = lift * (.8 + .2 * np.sin(v * 7 + u * 9)) + .085; return tuple(np.moveaxis(W(np.stack([-.72 + x, y + lift * ny / n_, z + lift * nz / n_], -1)), -1, 0))
    c = Cloth(41, 31, (1.50, far_[-1]), curtain, bend=.012, thick=.012, rub=.9, seed=102, press=0); y_ = c.P @ M[:, 1]; low = np.zeros((31, 41), bool); low[:, 1:-1] = (y_[:, 1:-1] <= y_[:, :-2]) & (y_[:, 1:-1] < y_[:, 2:]); low &= (np.arange(31) % 5 == 0)[:, None]; low[[0, 30]] = False; c.hold(low); hoop = [rod(W(a), W(b), .018) for a, b in (((-.73, 1.70, -.42), (-.73, 1.70, .42)), ((-.73, 1.70, .42), (-.73, 1.14, .80)), ((-.73, 1.70, -.42), (-.73, 1.14, -.80)))]
    c.run(.7, [placed(box((.51, .85, 0), (1.40, .27, .825)), at, M.T), *hoop], settle=.35, damp=.95); s.own(canvas("CoverBack", c, along=(.2, .7)), "after")
    k = Shape("Marks", seed=103); ribbon(k, [W((x, .925, .828)) for x in np.linspace(-.84, 1.87, 28)], .095, "strip", side=M @ up, tiers=(0, 1, 2), every=(1, 3, 27)); ribbon(k, [W((1.912, .925, z)) for z in np.linspace(-.76, .76, 16)], .095, "strip", side=M @ up, tiers=(0, 1, 2), every=(1, 3, 15))
    q, R = T([-1.72, .02, 1.72]), turn(14, -9); [board(k, q + R @ T([x, y, 0]), (.43, .050, .012), R @ turn(0, 0, r), "red", c=.003) for x, y, r in ((0, .055, 0), (-.105, .235, 60), (.105, .235, -60))]; [tube(k, q + T([(x, .05, 0), (x * 1.3, -.02, z)]) @ R.T, .006, "iron", (5, 3, 3), tiers=(0, 1)) for x in (-.14, .14) for z in (-.13, .13)]
    toolbox(k, (1.02, 0, 1.52), turn(28)); tube(k, T([(.62, .016, 1.62), (.80, .014, 1.72), (.86, .014, 1.76)]), .011, "iron", (6, 3, 3), tiers=(0, 1), ends=("iron", "iron")); s.own(k)
    s.solid(W((.51, .79, 0)), (2.82, .68, 1.64), yaw, lean); s.solid(W((.51, 1.40, 0)), (2.76, .56, 1.30), yaw, lean, side="before"); s.solid(W((-1.36, .52, 0)), (1.0, .14, .56), yaw, lean); s.solid((1.78, .12, 1.36), (.60, .24, .60), 35); s.hands(*W((-.02, 1.26, .98))); s.finds((-.82, .02, 1.42), (-.18, .02, 1.36), (.32, .02, 1.95), (-.42, .02, 2.12)); return s


# ================================================================ pack: a backpack at a stump, a mat rolled out, one glove; nobody there
def pack():
    s = Spot("Pack", (18, 40, 150)); s.put("Stump", (.36, -.03, -.86), 20, 0, 0, .78); s.solid((.36, .25, -.86), (.62, .52, .62), 20); LOG = cut((-.66, -.05, .05), (.66, .28, .36), drop=True, big=1.0); at = T([.24, .0, -.40])
    s.put("DH_PACK_DEAD_V01", at, 176, cuts=[LOG], side="before"); s.put("DH_PACK_DEAD_V01", at, 176, cuts=[LOG], without="Full", side="after")
    k = Shape("Stick", seed=111); log(k, (-.60, -.25, -.42), (-.72, 1.66, -.50), .019, .015, "birch", (1, 3), sides=(8, 5, 3), rings=(5, 2, 2), bend=(.02, .01), lumps=.08); lashing(k, (-.713, 1.545, -.495), T([-.06, 1, -.04]), .021, 3); rag(k, (-.712, 1.55, -.475), .80, .34, (-.24, .14), part=(.45, 1.0), seed=112); s.own(k)
    # the mat, still half rolled up
    m = Shape("Mat", seed=113); a = T([.78, 0, -.18]); d = unit(T([.86, 0, .52])); e = np.cross(up, d); L = 1.18
    for k_, (n, w) in enumerate(((60, 5), (22, 2), (12, 2))):
        q = np.linspace(0, 1, n) ** (.80 if k_ else 1); run = q * 2.05; roll = np.clip(run - L, 0, None); r = .072 - .034 * roll / .87; ang = roll / .056; x = np.where(roll > 0, L + np.sin(ang) * r, run); y = np.where(roll > 0, .084 - np.cos(ang) * r, .014 + .008 * np.sin(run * 6)); z = np.linspace(-.28, .28, w); P = a + d * x[:, None, None] + up * np.maximum(y[:, None, None] + (.006 * np.sin(z * 9))[None, :, None], .009) + e * z[None, :, None]; m.net(k_, P, uv("tarp", np.broadcast_to((.08 + .82 * run / 2.05)[:, None], (n, w)), np.broadcast_to(.36 + (z + .28) / 1.99, (n, w))), both=True)
    s.own(m)
    o = Shape("Lost", seed=114); mitten(o, (-.98, .004, .52), turn(-38)); mitten(o, (-1.95, .004, 1.02), turn(15), -1); mug(o, (.98, .040, .92), turn(200, 0, 90)); s.own(o, last=1)
    # afterwards everything that was in it lies around
    c = dropped(-.46, .36, .98, .76, 30, 115, (33, 25), 4, .62); s.own(cloth(Shape("Shirt"), c, "linen", (.22, .10, .87, .86), steps=(1, 4, 8)), "after"); o = Shape("Spilled", seed=116); beanie(o, (.62, .070, .46), turn(60, 104, 20)); bottle(o, (.20, .036, .60), turn(75, 90)); s.own(o, "after", last=1); s.put("DH_LOGBOOK_V01", (-.10, .002, .72), 35, side="after", last=1); s.put("DH_RATIONS_V02", (.88, 0, .62), 120, side="after", last=1)
    s.hands(*(at + [-.02, .42, .22])); s.finds((-.75, .02, .98), (.42, .02, 1.05), (-.15, .02, 1.40), (.85, .02, 1.52)); return s


# ================================================================ cabinet: furniture that somebody threw out in the middle of the forest
def cabinet():
    s = Spot("Cabinet", (18, 40, 150)); N = "DH_WOODEN_CABINET_V02"; at = T([.12, -.07, -.92]); turned = (170, 5, -4); M = turn(*turned); W = lambda p: at + np.asarray(p, float) @ M.T; BODY = ((-.50, .15, -.2095), (.50, 1.79, .27)); L = ((-.49, .48, -.31), (-.004, 1.765, -.2035)); R = ((.003, .48, -.31), (.490, 1.765, -.2035)); MID = ((-.05, .20, -.26), (.05, 1.78, -.23)); put = lambda cuts, **k: s.put(N, at, *turned, cuts=cuts, **k)
    put([cut(*BODY, drop=True), cut(*L, drop=True), cut(*R, drop=True), cut(*MID, drop=True, big=1.0)]); put([cut(*b, only=True) for b in (BODY, L, R)] + [cut(*MID, only=True, big=1.0)], name="Shut", side="before")
    put([cut(*L, only=True, pivot=(-.484, 0, -.208), yaw=104)], name="DoorLeft", side="after"); put([cut(*R, only=True, pivot=(.483, 1.70, -.208), yaw=-122, roll=8)], name="DoorRight", side="after")
    for name, scale, pivot in (("SideLeft", (.045, 1, 1), (-.492, 0, 0)), ("SideRight", (.045, 1, 1), (.492, 0, 0)), ("Back", (1, 1, .05), (0, 0, .258))): put([cut(*BODY, only=True, pivot=pivot, scale=scale)], name=name, side="after")
    i = Shape("Inside", seed=123); B = lambda p, size, piece="split", R=np.eye(3), **k_: board(i, W(p), size, M @ R, piece, **{**dict(c=.001, tiers=(0, 1, 2)), **k_}); B((0, 1.115, .229), (.90, 1.27, .008)); [B((x, 1.115, .012), (.44, 1.27, .008), R=turn(90)) for x in (-.442, .442)]; B((0, .488, .012), (.885, .024, .436)); B((0, .905, .022), (.876, .026, .41)); B((0, 1.336, .022), (.876, .026, .41)); B((0, 1.744, .012), (.885, .012, .436))
    for x, pivot, turned_ in ((-.2445, (-.484, 0, -.208), turn(104)), (.2435, (.483, 1.70, -.208), turn(-122, 0, 8))): B(T(pivot) + turned_ @ (T([x, 1.12, -.2045]) - T(pivot)), (.458, 1.25, .005), R=turned_, tiers=(0, 1))
    s.own(i, "after")
    def inside(model, p, y=0, **k): s.put(model, W(p), *angles(M @ turn(y)), side="after", last=1, **k)
    inside("DH_PANTRY_SET_V02", (.12, .919, .02), 176); o = Shape("Shelves", seed=121); [plate(o, W((-.22, 1.350 + i * .013, .02)), M @ turn(i * 40, i % 2, 0), .105) for i in range(5)]; mug(o, W((.10, 1.350, -.02)), M @ turn(50)); mug(o, W((.24, 1.350, .05)), M @ turn(120), "blue"); board(o, W((-.10, .566, .04)), (.40, .13, .30), M @ turn(4), "wool", c=.03, tiers=(0, 1)); board(o, W((.24, .546, .03)), (.20, .09, .26), M @ turn(-9), "knit", c=.02, tiers=(0, 1)); s.own(o, "after", last=1)
    # a bed sheet lies over the top and hangs down in front of the doors; afterwards it is on the ground
    q = turn(9); c0 = T([.17, 1.93, -.27]); lay_ = lambda u, v: c0 + ((np.asarray(u) - .5) * 1.50)[..., None] * q[:, 0] + ((.5 - np.asarray(v)) * 1.0)[..., None] * q[:, 2]; c = Cloth(41, 31, (1.50, 1.00), lambda u, v: tuple(np.moveaxis(W(lay_(u, v) + (.02 * np.sin(u * 15) * np.sin(v * 9))[..., None] * up), -1, 0)), bend=.02, thick=.008, rub=.9, seed=122, press=.02); nails = lay_(T([8, 16, 24, 29]) / 40, T([2, 3, 4, 6]) / 30); nails[:, 1] = 1.863; c.hold(([2, 3, 4, 6], [8, 16, 24, 29]), W(nails)); c.run(1.9, [ground(), placed(box((0, 1.828, 0), (.535, .026, .30)), at, M.T), placed(box((0, .95, -.02), (.505, .86, .245)), at, M.T)], wind=lambda p, t: (1.2 if t < 1.0 else 0) * np.sin(p[:, 1:2] * 6 + t * 4) * T([.5, 0, .5]), settle=.6); s.own(cloth(Shape("SheetOn"), c, "linen", (0, 0, 1, 1), steps=(1, 5, 10)), "before")
    c = dropped(.62, .24, 1.50, 1.00, -28, 124, (41, 31), 5, .62); s.own(cloth(Shape("SheetOff"), c, "linen", (0, 0, 1, 1), steps=(1, 5, 10)), "after")
    # the washstand fell over, its basin and the soap lie on the ground
    V = "DH_WASHSTAND_V01"; BASIN = ((-.22, .765, -.22), (.14, .87, .18)); a = T([1.42, .40, .22]); w = (38, 0, -90); s.put(V, a, *w, cuts=[cut(*BASIN, drop=True), cut((-.37, .186, -.22), (.22, .52, .20), drop=True, small=.33)]); s.solid(a + turn(*w) @ T([-.02, .46, 0]), (.80, .94, .52), *w); s.put(V, (1.02, .005, 1.28), 20, 9, -7, cuts=[cut(*BASIN, only=True)], name="Basin", pivot=(-.0375, .77, -.023))
    s.put("DH_SPINDLE_CHAIR_V02", (-1.28, .225, .20), 128, 0, 90); s.solid(T([-1.28, .225, .20]) + turn(128, 0, 90) @ T([0, .46, 0]), (.46, .94, .44), 128, 0, 90)
    s.solid(W((0, .92, 0)), (1.04, 1.84, .56), *turned); s.hands(*W((.02, 1.05, -.50))); s.finds((-.30, .02, .62), (.10, .02, 1.18), (-.62, .02, 1.22), (-.22, .02, 1.75)); return s


# ================================================================ hollow: the wind broke an old tree; what lies in it was hidden by somebody
def hollow():
    s = Spot("Hollow", (18, 40, 150)); g = np.random.default_rng(131); A, B = T([.14, .37, .60]), T([-1.18, .31, -2.50]); L = np.linalg.norm(A - B); d = (A - B) / L; e = unit(np.cross(up, d)); f = np.cross(d, e); ph = g.uniform(0, 6.3, 8); lap = lambda x: (x + np.pi) % (2 * np.pi) - np.pi
    out = lambda a: np.cos(a)[..., None] * f + np.sin(a)[..., None] * e; R = lambda q, a: (.325 + .090 * q) * (1 + .05 * np.sin(2 * a + ph[0]) + .035 * np.sin(3 * a + ph[1] + q * 3) + .02 * np.sin(5 * a + q * 7)); gone = lambda a: .05 + .50 * np.exp(-(lap(a - .28) / .72) ** 2) + .045 * np.sin(4 * a + ph[2]) + .028 * np.sin(9 * a + ph[3]) + .016 * np.sin(17 * a + ph[4])
    t, dirt = Shape("Trunk", WIND, seed=132), Shape("Rot", seed=133); wall = .062
    for k, (m, n) in enumerate(((16, 28), (6, 14), (4, 8))):
        a = np.linspace(-np.pi, np.pi, n + 1); q = np.linspace(0, 1, m)[:, None]; far = q * (L - gone(a) * q ** 3); grow = 1 / np.cos(np.pi / n) ** .5; P = B + d * far[..., None] + out(a) * (R(q, a) * grow)[..., None]; axis = B + d * far[..., None]; t.net(k, P, bark_uv(.55 + far, np.broadcast_to(.5 + a / (2 * np.pi), far.shape)), outward(P, axis))
        edge = P[-1]; centre = axis[-1]; inn = centre + out(a) * ((R(1, a) - wall) * grow)[:, None]; u_ = np.abs((a / np.pi * 2) % 2 - 1); t.net(k, np.stack([edge, inn]), torn_uv(np.stack([u_, u_]), np.broadcast_to([[.02], [.12]], (2, n + 1))), np.broadcast_to(d, (2, n + 1, 3)))
        deep_ = T([0, .16, .38] if k == 0 else [0, .38]); rows = [inn] + [centre - d * h + out(a) * ((R(1, a) - wall - .02 - .16 * h) * grow)[:, None] for h in deep_[1:]]; I = np.stack(rows); t.net(k, I, torn_uv(np.broadcast_to(u_, I.shape[:2]), np.broadcast_to((.12 + deep_ * 1.5)[:, None], I.shape[:2])), np.broadcast_to(-out(a), I.shape))
        more = T([.38, .80, 1.35]); J = np.stack([centre - d * h + out(a) * ((R(1, a) - wall - .02 - .16 * h) * grow)[:, None] for h in more]); dirt.net(k, J, uv("deep", np.broadcast_to(u_, J.shape[:2]), np.broadcast_to(T([.9, .4, .05])[:, None], J.shape[:2])), np.broadcast_to(-out(a), J.shape)); dirt.fan(k, J[-1].mean(0), J[-1], d, uv("coal", .5, .5), uv("coal", .5 + .4 * np.cos(a), .5 + .4 * np.sin(a)))
        t.fan(k, B - d * .02, P[0], -d, torn_uv(.5, .5), torn_uv(.5 + .30 * np.cos(a), .5 + .44 * np.sin(a)))
    s.own(t); s.own(dirt); sp = Shape("Torn", seed=134)
    for i in range(24): a = g.uniform(-np.pi, np.pi); h = gone(a); b = B + d * (L - h - .02) + out(T(a)) * (R(1, a) - g.uniform(.012, .05)); splinter(sp, b, d + out(T(a)) * g.uniform(-.05, .30), out(T(a)), g.uniform(.10, .42), g.uniform(.035, .10), g.uniform(.012, .03), tiers=(0, 1) if i % 3 == 0 else (0,))
    # the stump it broke off from
    c = T([1.30, 0, -1.10]); w = Shape("Standing", WIND, seed=135); round_ = lambda a: T([np.cos(a), 0 * a, np.sin(a)]).T; flare = lambda y, a: (.385 + .02 * np.sin(2 * a + ph[5]) + .02 * np.sin(5 * a + ph[6])) * (1 + .10 * np.clip(1 - y, 0, 1)) + .20 * np.exp(-np.clip(y + .02, 0, None) / .13) * (.55 + .45 * np.cos(5 * a + ph[7])); high = lambda a: 1.02 + .20 * np.exp(-(lap(a - 2.2) / .6) ** 2) + .07 * np.sin(3 * a + ph[1]) + .045 * np.sin(7 * a + ph[2]) + .025 * np.sin(13 * a + ph[3])
    for k, (m, n) in enumerate(((10, 30), (5, 14), (3, 8))):
        a = np.linspace(0, 2 * np.pi, n + 1); q = np.linspace(0, 1, m)[:, None] ** 1.5; y = -.12 + q * (high(a) + .12); grow = 1 / np.cos(np.pi / n) ** .5; P = c + round_(a) * (flare(y, a) * grow)[..., None] + up * y[..., None]; w.net(k, P, bark_uv(1.6 + y, np.broadcast_to(.02 + .96 * np.abs((a / np.pi) % 2 - 1), y.shape)), outward(P, c + up * y[..., None]))
        inner = [P[-1]] + [c + round_(a) * (flare(high(a), a) * z * grow)[:, None] + up * (high(a) * (1 - z_) + z_ * .80)[:, None] + up * h * (.03 * np.sin(a * 11 + ph[4]) + .02 * np.sin(a * 23)) [:, None] for z, z_, h in ((.80, .35, 1), (.42, .8, 1.5))]; I = np.stack(inner); N = outward(I, c - up); w.net(k, I, torn_uv(np.broadcast_to(np.abs((a / np.pi * 2) % 2 - 1), I.shape[:2]), np.broadcast_to(T([.02, .2, .6])[:, None], I.shape[:2])), N); w.fan(k, c + up * .80, I[-1], up, torn_uv(.5, .9), torn_uv(np.abs((a / np.pi * 2) % 2 - 1), .62 + 0 * a))
    s.own(w)
    for i in range(30): a = g.uniform(0, 6.283) if i % 3 else g.normal(2.2, .5); r = flare(high(a), a) * g.uniform(.45, .96); y = high(a) - .06 - .10 * (1 - r / .4); splinter(sp, c + round_(T(a)) * r + up * y, up + round_(T(a)) * g.uniform(-.12, .22), round_(T(a)), g.uniform(.16, .40) * (1.7 if abs(lap(a - 2.2)) < .5 else 1), g.uniform(.04, .12), g.uniform(.014, .035), tiers=(0, 1, 2) if i % 3 == 0 else (0,))
    s.own(sp)
    # shelf fungi on the flank, toadstools at the foot
    o = Shape("Fungi", seed=136)
    for q, a, r in ((.80, .98, .13), (.755, 1.10, .10), (.84, 1.22, .085), (.60, .92, .12), (.565, 1.06, .09), (.40, 1.0, .10)): p = B + d * (L - .5 * 0) * q + out(T(a)) * (R(q, a) - .015); lathe(o, [(0, -.030), (.70 * r, -.022), (r, -.004), (.92 * r, .012), (.45 * r, .026), (0, .030)], ["bone", "wax", "bone", "glaze", "rust"], p, turn(g.uniform(0, 360), g.uniform(-7, 7), g.uniform(-7, 7)), sides=(16, 8, 5), tiers=(0, 1))
    [toadstool(o, (x, -.005, z), h, r, turn(g.uniform(0, 360), g.uniform(-9, 9), g.uniform(-9, 9))) for x, z, h, r in ((.70, .10, .15, .070), (.80, .22, .10, .050), (.62, .28, .08, .040), (.92, .02, .12, .055), (-.42, .62, .11, .052), (-.52, .50, .08, .040))]; s.own(o, last=1)
    o = Shape("Stuffed", WIND, seed=137); [clod(o, A - d * g.uniform(.16, .46) + e * g.normal() * .14 + f * (-.22 + abs(g.normal()) * .13), g.uniform(.07, .12), squash=(1, .75, 1), tiers=(0, 1), sheet=moss_uv) for _ in range(20)]; s.own(o, "before", last=1); s.own(sack(Shape("Hidden", seed=138), A - d * .02 - f * .315 + e * .03, turn(np.degrees(np.arctan2(-d[2], d[0])) + 14), .42, .27, .17, seed=138, tiers=(0, 1)), "before", last=1)
    o = Shape("Leaves", WIND, seed=139); [clod(o, (.22 + g.normal() * .24, .012, 1.02 + g.normal() * .15), g.uniform(.05, .11), squash=(1, .45, 1), tiers=(0, 1), sheet=moss_uv) for _ in range(22)]; s.own(o, "after", last=1); c = dropped(-.44, 1.16, .66, .52, 25, 140, (25, 19), 3, .66); s.own(cloth(Shape("Rag"), c, "linen", (.26, .10, .74, .82), steps=(1, 6, 6)), "after", last=1)
    s.pole(B, A - d * .12, .36); s.pole((1.30, 0, -1.10), (1.30, 1.0, -1.10), .42); s.hands(*(A + d * .10 + up * .10)); s.finds((.78, .02, .95), (-.72, .02, .75), (.05, .02, 1.62), (.72, .02, 1.60)); return s


# ================================================================ rock: a sleeping place under a tarp in the lee of a rock
def rock():
    s = Spot("Rock", (18, 40, 150)); s.put("DH_OUTCROP_V03", (.12, -.20, -2.12), 12, 0, 0, (.95, 1.30, .78), name="Back"); turned = (-6, 62, 4); M, q = s.put("DH_OUTCROP_V03", (-.05, .80, -1.62), *turned, (.92, .90, .92), name="Slab"); s.solid(q + M @ T([0, .30, 0]), (2.75, .56, 1.86), *turned); s.solid((.12, .35, -2.12), (2.7, .90, 1.5), 12)
    front = [T([-1.46, 1.44, .02]), T([1.40, 1.54, -.04])]; f = Shape("Poles", seed=141); h = model_height("DH_OUTCROP_V03", q, M, (.92, .90, .92))
    for i, p in enumerate(front): log(f, (p[0] * 1.02, -.30, p[2] + .05), p + up * .10, .034, .028, "spruce" if i else "birch", (1, 3), sides=(8, 5, 4), rings=(4, 2, 2), lumps=.07); peg = T([p[0] * 1.24, .02, p[2] + .84]); tube(f, smooth_path((p, (p + peg) / 2 - up * .03, peg), 8), .0065, "rope", (5, 3, 3), (1, 4, 7), tiers=(0, 1)); log(f, peg - up * .14, peg + T([p[0] * .03, .13, .05]), .016, .014, "split", (0, 1), sides=(6, 4, 3), rings=(2, 2, 2), tiers=(0, 1)); lashing(f, p + [0, .02, .02], unit(front[1] - front[0]), .050, 4)
    d = unit(front[1] - front[0]); beam = (front[0] - d * .22 + [0, .02, .055], front[1] + d * .20 + [0, .02, .055]); log(f, *beam, .032, .026, "spruce", (0, 2), sides=(8, 5, 4), rings=(5, 3, 2), bend=(0, 0), lumps=.06); s.own(f); mid = (beam[0] + beam[1]) / 2; on = lambda u: mid + up * .044 + (np.asarray(u) - .5)[..., None] * 2.96 * d
    def roof(u, v): x = -1.62 + 2.96 * u; z = -1.60; y = np.maximum(h(x, z + 0 * x), 1.52) + .05; e_ = on(u); q_ = (v / (26 / 30))[..., None]; return tuple(np.moveaxis(np.stack([x, y, z + 0 * x], -1) * (1 - q_) + e_ * q_ + (.06 * np.sin(np.clip(q_[..., 0], 0, 1) * np.pi))[..., None] * up, -1, 0))
    c = Cloth(41, 31, (3.0, 1.99), roof, bend=.05, rub=.8, seed=142, warp=ragged(142, .005), press=.04); lie = [(0, j) for j in (6, 13, 20, 27, 33)]; to = [T([-1.62 + 2.96 * j / 40, 0, -1.60]) for _, j in lie]; to = [p + up * (h(p[0], p[2]) + .014) for p in to]; c.hold(([0] * 5, [j for _, j in lie]), to); cols = np.arange(0, 41, 5); c.hold((26, cols), on(cols / 40)); c.run(1.6, [ground(h), rod(*beam, .031)], wind=lambda p, t: .8 * np.sin(p[:, :1] * 4 + t * 3) * T([0, 1., .3]), settle=.6); s.own(cloth(Shape("Tarp"), c, "tarp", (0, 1, 1, 0), steps=(1, 5, 10)))
    for i, (j, p_, f_) in enumerate(((6, (.496, .063, .030), 1.2), (20, (-.385, .079, -.366), 1.3), (33, (-.134, .077, -.486), 1.15))): r_ = c.P[1, j]; s.put("DH_FIRE_RING_V02", r_ + [0, .062 * f_, .02], 70 * i, 0, 0, f_, cuts=[cut(T(p_) - .17, T(p_) + .17, only=True, pivot=p_, at=-T(p_))], name=f"Weight{i}", last=1)
    BUNK, turned, at = "DH_BUNK_V01", (95, 1, 0), T([.05, -.03, -.34]); CLOTH, PILLOW = ((-.47, .535, -.87), (.47, .63, .41)), ((-.33, .54, .44), (.37, .68, .88)); s.put(BUNK, at, *turned, cuts=[cut(*CLOTH, drop=True), cut(*PILLOW, drop=True)], dress="DH_BUNK_BARE"); s.put(BUNK, at, *turned, cuts=[cut(*PILLOW, only=True)], name="Pillow", side="before"); s.put(BUNK, at, *turned, cuts=[cut(*PILLOW, only=True, pivot=(.02, .555, .66), yaw=58, roll=5, at=(.10, .015, -.30))], name="PillowMoved", side="after")
    s.solid((.05, .27, -.34), (.96, .54, 1.98), 95); s.put("DH_STORM_LAMP_V01", (-1.40, 0, .32), 20, last=1); s.put("DH_FIRE_BUCKET_V02", (1.22, 0, .52), 70, last=1); B = turn(*turned); W = lambda p: at + np.asarray(p, float) @ B.T
    c = Cloth(41, 31, (1.62, 1.22), lambda u, v: tuple(np.moveaxis(W(np.stack([(v - .5) * 1.18 + .10, .66 + .045 * np.sin(u * 14 + v * 4) * np.sin(v * 8 + 1) + .02 * np.sin(u * 31), .36 - u * 1.56], -1)), -1, 0)), bend=.03, thick=.013, rub=.95, seed=145, press=.02); c.run(1.3, [ground(), placed(box((0, .48, 0), (.431, .074, .905)), at, B.T), placed(box((0, .33, 0), (.466, .077, .92)), at, B.T)], settle=.5); s.own(cloth(Shape("Bedding"), c, "wool", (.04, .02, .89, .98), steps=(1, 5, 10)), "before")
    c = dropped(-.50, .80, 1.62, 1.22, 24, 143, (41, 31), 5, .64, .013); s.own(cloth(Shape("Blanket"), c, "wool", (.04, .02, .89, .98), steps=(1, 5, 10)), "after"); k = Shape("Things", seed=144); mug(k, (.36, .001, .36), turn(30)); bottle(k, (.62, .036, .52), turn(70, 90)); candle(k, (-1.17, .0, .18), .045); s.own(k, last=1)
    [s.pole((p[0], 0, p[2]), p, .04) for p in front]; s.hands(.05, .72, .14); s.finds((.48, .02, .95), (.02, .02, 1.78), (.62, .02, 1.50), (1.02, .02, 1.00)); return s


# ================================================================ pole: a power pole snapped; the cable is still tied to it
def line():
    s = Spot("Pole", (18, 40, 220), 4.5); g = np.random.default_rng(151); foot, top = T([1.35, 0, -1.25]), T([1.27, 1.42, -1.20]); o, sp = Shape("Poles", seed=152), Shape("Torn", seed=153); near, far = top + [.06, .03, .03], T([-2.80, .30, 1.15]); L = np.linalg.norm(far - near); d = (far - near) / L; P = lambda t: near + d * L * t
    log(o, foot - up * .35, top, .138, .126, "gray", (1, 2), sides=(14, 8, 6), rings=(5, 2, 2), lumps=.03, cut=.6); log(o, near, far, .122, .096, "gray", (2, 1), sides=(14, 8, 6), rings=(9, 5, 3), bend=(0, 0), lumps=.03, cut=.4)
    for i in range(20): a = g.uniform(0, 6.283); r = T([np.cos(a), 0, np.sin(a)]); splinter(sp, top + r * g.uniform(.03, .11) - up * .08, up + r * g.uniform(-.1, .25), r, g.uniform(.16, .52), g.uniform(.03, .08), g.uniform(.012, .028), tiers=(0, 1, 2) if i % 3 == 0 else (0,))
    side = unit(np.cross(d, up)); lift = np.cross(side, d); lift = lift * np.sign(lift[1])
    for i in range(16): a = g.uniform(0, 6.283); r = side * np.cos(a) + lift * np.sin(a); splinter(sp, near + r * g.uniform(.03, .10) + d * .08, -d + r * g.uniform(-.1, .25), r, g.uniform(.12, .40), g.uniform(.03, .07), g.uniform(.012, .025), tiers=(0, 1) if i % 3 == 0 else (0,))
    s.own(sp); c = far - d * .52 + lift * .09; slope = rad(24); arm = side * np.cos(slope) + lift * np.sin(slope); X = np.stack([arm, np.cross(d, arm), d], 1); board(o, c, (1.66, .085, .115), X, "gray", c=.006); ins = Shape("Insulators", seed=154); Y = np.stack([arm, d, np.cross(arm, d)], 1); prof = T([(0, 0), (.028, 0), (.030, .020), (.055, .028), (.058, .040), (.034, .055), (.034, .068), (.050, .078), (.052, .088), (.030, .104), (.024, .125), (0, .135)]) * 1.35; heads = []
    for x in (-.74, -.38, .38, .74): p = c + arm * x + d * .055; tube(ins, T([p, p + d * .07]), .011, "iron", (6, 3, 3), tiers=(0, 1)); lathe(ins, prof, ["porcelain"] * 11, p + d * .045, Y, sides=(14, 8, 5), every=(1, 1, 3)); heads.append(p + d * .15)
    # what is left of the wires
    q = Shape("Wires", seed=155); a = np.linspace(0, 1, 40); curl = lambda x, z, r, n, ph: np.stack([x + r * (1 - .35 * a) * np.cos(a * n * 6.283 + ph), .010 + .012 * a + .01 * np.sin(a * 17) ** 2, z + r * (1 - .35 * a) * np.sin(a * n * 6.283 + ph)], -1)
    for path in ((heads[0], heads[0] + d * .25 - up * .10, (-3.35, .012, 2.02), (-2.55, .010, 2.52), (-1.40, .012, 2.38), (-.55, .010, 2.72), (.35, .012, 2.50)), (heads[1], heads[1] + d * .20 + up * .02, (-3.55, .014, 1.15), (-3.72, .010, .35), (-3.30, .012, -.45), (-2.62, .010, -.70)), (heads[3], heads[3] + d * .22 + up * .04, (-3.42, .20, .62), (-3.20, .012, -.10), (-2.40, .012, .02), (-1.90, .010, -.52)), (top + [.09, -.12, .08], top + [.30, -.10, .22], (1.95, .40, -.50), (2.15, .012, -.10), (2.55, .010, .55), (2.30, .012, 1.25))): tube(q, smooth_path(path, 44), .0065, "wire", (5, 3, 3), (1, 4, 11), tiers=(0, 1))
    s.own(q, last=1); s.own(ins)
    # the yellow sign and the reflecting bands
    k = Shape("Sign", seed=156); Q = turn(-12, 3, 9); p = lerp(foot, top, T(.70)) + turn(-12) @ T([0, 0, .137]); board(k, p, (.275, .275, .005), Q, "tin", c=.002); w = T([(-.13, -.13), (.13, -.13), (.13, .13), (-.13, .13)]); f = p + np.c_[w, np.full(4, .0045)] @ Q.T; [k.add(t, [(f[0], f[1], f[2]), (f[0], f[2], f[3])], [(Q[:, 2],) * 3] * 2, [uv("sign", [1, 0, 0], [0, 0, 1]), uv("sign", [1, 0, 1], [0, 1, 1])]) for t in (0, 1, 2)]
    b = np.linspace(0, 2 * np.pi, 17); [ribbon(k, lerp(foot, top, T(y / 1.42)) + np.stack([np.cos(b), 0 * b, np.sin(b)], -1) * .143, .085, "strip", side=up, tiers=(0, 1, 2), every=(1, 2, 4)) for y in (.52,)]; b = np.linspace(0, 2 * np.pi, 17); ribbon(k, P(.70) + np.cos(b)[:, None] * side * .118 + np.sin(b)[:, None] * lift * .118, .085, "strip", side=d, tiers=(0, 1, 2), every=(1, 2, 4)); s.own(k); s.own(o)
    # the reel and its cable: tied around the pole, afterwards cut and coiled up
    s.put("DH_CABLE_REEL_V01", (-.42, -.02, -1.42), 32); s.solid((-.42, .56, -1.42), (1.02, 1.12, 1.10), 32); v = P(.40); b = np.linspace(0, 1, 50); loops = v + d * (b[:, None] - .5) * .22 + (np.cos(b * 4.2 * 6.283)[:, None] * side + np.sin(b * 4.2 * 6.283)[:, None] * lift) * .135; start = T([-.55, .98, -1.05]); tied = np.vstack([smooth_path((start, lerp(start, loops[0], T(.5)) - up * .14, loops[0]), 14)[:-1], loops, smooth_path((loops[-1], loops[-1] + [.05, -.30, .12], (v[0] + .22, .020, v[2] + .55), (v[0] + .62, .018, v[2] + .80)), 16)[1:]]); h = Shape("CableTied", seed=157); tube(h, tied, .018, "cable", (8, 4, 3), (1, 2, 5), tiers=(0, 1)); s.own(h, "before", last=1)
    h = Shape("CableCut", seed=158); tube(h, smooth_path((start, start + [.12, -.18, .20], start + [.10, -.60, .28], (-.38, .02, -.62), (-.10, .018, -.52)), 18), .018, "cable", (8, 4, 3), (1, 3, 6), tiers=(0, 1), ends=("black", "glaze")); m = np.linspace(0, 1, 90); tube(h, np.stack([.20 + (.27 + .025 * np.sin(m * 23)) * np.cos(m * 5.2 * 6.283), .018 + .030 * (m * 5.2 // 2) + .006 * np.sin(m * 40), .72 + (.25 + .025 * np.cos(m * 19)) * np.sin(m * 5.2 * 6.283)], -1), .018, "cable", (8, 4, 3), (1, 3, 9), tiers=(0, 1), ends=("glaze", "glaze")); s.own(h, "after", last=1)
    s.pole(near, far, .125); s.pole(foot, top, .15); s.solid(c, (1.66, .12, .14), *angles(np.stack([arm, np.cross(d, arm), d], 1))); s.hands(*(v + [.02, .06, .24])); s.finds((.85, .02, .62), (.30, .02, 1.45), (-.38, .02, 1.70), (.92, .02, 1.62)); return s


# ================================================================ shrine: the people of the forest leave something here, so that the nights stay quiet
def shrine():
    s = Spot("Shrine", (18, 40, 150)); g = np.random.default_rng(161); yaw = 7; o = T([.02, 0, -.52]); M = turn(yaw, -2, 3); W = lambda p: o + np.asarray(p, float) @ M.T; h = Shape("House", seed=162); B = lambda p, size, R=np.eye(3), piece="gray", **k: board(h, W(p), size, M @ R, piece, **k)
    B((0, .44, 0), (.13, 1.60, .13)); B((0, 1.235, .03), (.52, .028, .34)); B((0, 1.49, -.105), (.44, .50, .020)); B((0, 1.775, -.105), (.24, .10, .018)); B((0, 1.845, -.105), (.11, .07, .018)); [B((z * .218, 1.46, .005), (.020, .44, .235)) for z in (-1, 1)]; B((0, 1.47, -.091), (.41, .43, .006), piece="blue", tiers=(0, 1, 2)); B((0, 1.268, .190), (.48, .050, .016)); [B((z * .165, 1.795, .035), (.46, .024, .46), turn(0, 0, -z * 41), "gray") for z in (-1, 1)]; B((0, 1.925, .035), (.060, .030, .48), turn(0, 0, 45)); [B((z * .15, 1.12, .10), (.030, .26, .030), turn(0, -38, 0)) for z in (-1, 1)]
    [clod(h, W((x, y, z)), r, M @ turn(0, 0, -np.sign(x) * 41), "moss", (1, .22, 1), tiers=(0, 1)) for x, y, z, r in ((.20, 1.782, .16, .075), (.27, 1.722, .08, .060), (-.13, 1.842, -.08, .070), (-.24, 1.748, .10, .055), (.10, 1.868, -.10, .050))]
    # a carved wolf that somebody put there, and stubs of candles
    w = lambda p: W(T(p, float) + [0, 1.250, 0]); lathe(h, [(.040, 0), (.046, .02), (.034, .075), (.026, .100), (.034, .125), (.036, .150), (.022, .180), (0, .188)], ["split"] * 7, w((.03, 0, -.01)), M, sides=(9, 6, 4), tiers=(0, 1)); [splinter(h, w((.03 + z * .020, .165, -.012)), M @ T([z * .25, 1, 0]), M @ T([0, 0, 1.]), .052, .024, .014, "split", (0, 1)) for z in (-1, 1)]; splinter(h, w((.03, .142, .020)), M @ T([0, -.18, 1.]), M @ up, .058, .030, .024, "split", (0, 1)); a = np.linspace(0, 6.283, 13); ribbon(h, w(np.stack([.03 + .030 * np.cos(a), .103 + 0 * a, -.01 + .030 * np.sin(a)], -1)), .018, "red", side=M @ up, tiers=(0, 1), every=(1, 3, 6)); [candle(h, w((x, 0, z)), q, .012, M) for x, z, q in ((-.13, .06, .050), (.14, .05, .030), (-.09, -.03, .075))]; s.own(h)
    # an embroidered towel over the sill, a red ribbon on each side of it, the board with what people brought
    def over(u, v): run = u * 1.16; x, lift = pleat(v, .36, .31, 3); return tuple(np.moveaxis(W(np.stack([x, np.interp(run, (0, .15, .194, .212, 1.16), (1.258, 1.258, 1.300, 1.302, .354)), np.interp(run, (0, .15, .194, .212, 1.16), (.035, .183, .186, .206, .214)) + (lift * .7 + .02) * smoothstep(.20, .45, u)], -1)), -1, 0))
    c = Cloth(49, 13, (1.16, .36), over, bend=.006, thick=.006, rub=.9, seed=163, press=0); c.hold((np.arange(0, 13, 3), 8)); c.run(1.2, [placed(box((0, 1.235, .03), (.26, .014, .17)), o, M.T), placed(box((0, 1.268, .190), (.24, .025, .008)), o, M.T), placed(box((0, .60, 0), (.065, .60, .065)), o, M.T)], wind=lambda p, t: .6 * np.sin(p[:, 1:2] * 5 + t * 3) * T([.4, 0, .8]), settle=.4); s.own(cloth(Shape("Towel"), c, "linen", (.227, .22, 1, .58), steps=(1, 6, 12)))
    k = Shape("Ribbons", seed=164); [(rag(k, W((x, 1.250, .206)), long, .062, (sway, .09), "red", (0, 1), 165 + i, gathered=.5), ball(k, W((x, 1.252, .206)), .015)) for i, (x, long, sway) in enumerate(((-.226, .62, -.09), (.226, .52, -.13)))]; lashing(k, W((0, 1.105, 0)), M @ up, .098, 2); s.own(k)
    b = Shape("Altar", seed=168); R = turn(yaw + 5); D = lambda p: T([.0, 0, .30]) + np.asarray(p, float) @ R.T; board(b, D((0, .272, 0)), (1.02, .046, .34), R @ turn(0, 0, 1), "gray"); [log(b, D((x, -.05, 0)), D((x + .01, .250, .01)), .105, .10, "birch", (1, 2), sides=(12, 7, 5), rings=(2, 2, 2), lumps=.04, cut=.03) for x in (-.33, .34)]; s.own(b); y = .296
    k = Shape("Gifts", seed=169); [candle(k, D((x, y, z)), q, r) for x, z, q, r in ((-.44, .05, .090, .016), (-.39, -.06, .050, .014), (-.33, .08, .035, .017), (-.27, -.02, .120, .015), (-.20, .09, .022, .018), (-.15, -.08, .065, .013))]; p = D((.02, y, .02)); lathe(k, [(0, .002), (.045, 0), (.072, .022), (.086, .050), (.081, .050), (.066, .026), (0, .016)], ["glaze"] * 6, p, sides=(18, 9, 5), tiers=(0, 1)); [ball(k, p + [g.normal() * .026, .030 + g.uniform(0, .022), g.normal() * .026], .0125, tiers=(0,), sides=(7, 4, 3)) for _ in range(18)]; [toadstool(k, D((x, y - .055, z)), .085, .036, turn(g.uniform(0, 360), 80)) for x, z in ((.13, .10), (.17, .04))]; [lathe(k, [(0, 0), (.0135, 0), (.0135, .002), (0, .002)], ["tin"] * 3, D((x, y + .002, z)), sides=(12, 6, 4), tiers=(0,)) for x, z in ((.10, -.09), (.125, -.075), (.09, -.055), (.20, -.10), (.155, -.11))]; s.own(k, last=1)
    k = Shape("Bundle", seed=170); sack(k, D((.36, y, .0)), R @ turn(60), .24, .18, .125, seed=171, tiers=(0, 1)); s.own(k, "before", last=1); c = Cloth(25, 19, (.44, .34), crumpled(*D((.40, 0, .015))[[0, 2]], .44, .34, 30, y + .045, .72, 3, 172), bend=.010, thick=.005, rub=1.0, seed=172, press=0); c.run(.5, [placed(box((0, .272, 0), (.51, .024, .17)), (0, 0, .30), R.T), ground()], settle=.25, damp=.95); s.own(cloth(Shape("BundleOpen"), c, "linen", (.10, .25, .45, .75), steps=(1, 6, 6)), "after", last=1); k = Shape("Fallen", seed=173); [lathe(k, [(0, 0), (r_, 0), (r_ * .97, l_), (r_ * .6, l_ + .004), (0, l_ + .002)], ["wax"] * 4, (x, r_ + .001, z), turn(q, 90), sides=(9, 5, 4), tiers=(0, 1)) for x, z, q, r_, l_ in ((-.30, .72, 40, .015, .085), (.12, .66, 150, .013, .060), (.02, .80, 95, .014, .040))]; s.own(k, "after", last=1)
    k = Shape("Foot", seed=174); [toadstool(k, (x, -.004, z), q, r, turn(g.uniform(0, 360), g.uniform(-9, 9), g.uniform(-9, 9))) for x, z, q, r in ((.52, -.42, .14, .064), (.61, -.32, .10, .046), (.44, -.30, .08, .038), (-.55, -.10, .11, .050))]; s.own(k, last=1); ring = ((.496, .063, .030), (-.134, .077, -.486), (-.385, .079, -.366), (-.506, .078, .204), (.188, .063, -.463), (.250, .066, .493))
    for i, ((x_, z_, a_, f_), p_) in enumerate(zip(((-.34, -.68, 0, 1.1), (.34, -.80, 60, 1.2), (.20, -.22, 100, .9), (-.22, -.20, 200, 1.0), (.68, .42, 150, 1.0), (-.70, .36, 20, 1.15)), ring)): s.put("DH_FIRE_RING_V02", (x_, .030, z_), a_, 0, 0, f_, cuts=[cut(T(p_) - .17, T(p_) + .17, only=True, pivot=p_, at=-T(p_))], name=f"Stone{i}", last=1)
    s.solid(W((0, .60, 0)), (.18, 1.20, .18), yaw, -2, 3); s.solid(W((0, 1.58, .02)), (.62, .72, .42), yaw, -2, 3); s.solid(D((0, .14, 0)), (1.02, .30, .34), yaw + 5); s.hands(.30, .55, .56); s.finds((-.62, .02, .92), (.02, .02, 1.02), (.66, .02, 1.02), (-.20, .02, 1.60)); return s


ALL = dict(Tent=tent, Grave=grave, Freight=freight, Well=well, Table=table, Woodpile=woodpile, Fuel=fuel, Hide=hide, Cart=cart, Trailer=trailer, Pack=pack, Cabinet=cabinet, Hollow=hollow, Rock=rock, Pole=line, Shrine=shrine)
if __name__ == "__main__":
    names = names[0].split(",") if names else list(ALL); os.makedirs(f"{OUT}/{HOME}", exist_ok=True)
    for n in names:
        t = time.time(); s = ALL[n](); got = write(f"{OUT}/{HOME}/SPOT_{n.upper()}.fbx", s.shapes, SAMPLE, split); s.save(f"{HERE}/layout"); print(f"{n}: {time.time() - t:.0f} s, " + ", ".join(f"{k} {v[0]}" for k, v in got.items()), flush=True)
