# The outside of the cabin: cladding, gables, windows, shutters, corners, foot. Executed inside bl_build.py when it is
# called with "outside".
# The base walls have boards nailed over all four windows from outside, their glass cannot be seen. So the windows are
# built new, in front of them.
SHARED = []

def share(prefab, at, yaw=0., group="Foot", name=None, R=None, far=1):
    SHARED.append((prefab, np.vstack([np.c_[rotY(yaw) if R is None else R, np.asarray(at, float)], [0, 0, 0, 1]]), group,
        name or prefab, far))
# outermost faces of the base walls over all of their tiers
UPO = V(0, 1, 0)
FF, SS, RR = -2.7065, 3.3325, 2.7075
under = lambda x: 4.6047 - .4453 * abs(x)                                         # underside of the roof boards

def slab(p, P, d, N, w, ya, yl, yr, t, cell, b=(0, 1), shift=0., g=.003, back=False, up=False):
    """standing board; the texture keeps the height it was painted for. yl, yr: upper end on both sides, so that it can follow the roof"""
    P, d, N = np.asarray(P, float), unit(d), unit(N)
    g = g if p.det == 0 else 0
    top = lambda s: yl + (yr - yl) * s / w
    q = lambda s, y, h: P + d * s + UPO * y + N * h
    m = lambda s, y: cuv(cell, b[0] + (b[1] - b[0]) * s / w, min(max((y + shift) / 3.1, 0), 1))
    A, B = g, w - g
    side = lambda sd: unit(d * sd + N * .25)
    p.poly([q(A, ya, t), q(B, ya, t), q(B, top(B), t), q(A, top(A), t)], [m(A, ya), m(B, ya), m(B, top(B)), m(A, top(A))], N,
        cell=cell)
    for s0, s1, sd in ((A, 0., -1), (B, w, 1)):
        if g:
            p.poly([q(s0, ya, t), q(s0, top(s0), t), q(s1, top(s1), t - g), q(s1, ya, t - g)],
                [m(s0, ya), m(s0, top(s0)), m(s1, top(s1)), m(s1, ya)], N + d * sd, np.array([N, N, side(sd), side(sd)]), cell)
        if p.det < 2:
            e = s1 - sd * .012
            p.poly([q(s1, ya, t - g), q(s1, top(s1), t - g), q(s1, top(s1), 0), q(s1, ya, 0)],
                [m(s1, ya), m(s1, top(s1)), m(e, top(s1)), m(e, ya)], d * sd, cell=cell)
    if p.det < 2:
        p.poly([q(0, ya, t - g), q(w, ya, t - g), q(w, ya, 0), q(0, ya, 0)], [m(0, ya), m(w, ya), m(w, ya + .02), m(0, ya + .02)],
            -UPO, cell=cell)
        if up:
            p.poly([q(0, yl, t), q(w, yr, t), q(w, yr, 0), q(0, yl, 0)], [m(0, yl), m(w, yr), m(w, yr - .02), m(0, yl - .02)],
                UPO, cell=cell)
    if back:
        p.poly([q(0, ya, 0), q(w, ya, 0), q(w, yr, 0), q(0, yl, 0)], [m(w, ya), m(0, ya), m(0, yl), m(w, yr)], -N, cell=cell)

def clad(name, start, d, N, length, y0, top, seed, holes=(), t=.026, shift=0., back=False, shadow=False, group="Cladding"):
    """boards of different width side by side; top(s): height at s metres along; holes: (from, to, low, high)"""
    p = piece(name, group, shadow=shadow)
    r = rng(seed)
    d, N = unit(d), unit(N)
    last = [-1] * 4
    marks = [0.] + sorted(x for h in holes for x in h[:2]) + [length]
    # a seam lies at both sides of every window, below its casing
    for x0, x1 in zip(marks, marks[1:]):
        n = max(1, math.ceil((x1 - x0) / .152))
        ws = r.uniform(.82, 1.13, n)
        ws *= (x1 - x0) / ws.sum()
        cut = next((h for h in holes if h[0] <= x0 + 1e-6 and h[1] >= x1 - 1e-6), None)
        x = x0
        for w in ws:
            k = int(r.integers(0, 9))
            while k in last: k = int(r.integers(0, 9))
            last = last[1:] + [k]
            c = min(w / .1793, 1)
            b = (0, c) if r.random() < .5 else (c, 0)
            tk = t + r.uniform(-.005, .004)
            gap = r.uniform(.002, .006)
            f = np.asarray(start, float) + d * x
            ya = y0 + r.uniform(0, .02)
            yl, yr = top(x), top(x + w - gap)
            for a, l, h in ([(ya, cut[2], cut[2]), (cut[3], yl, yr)] if cut else [(ya, yl, yr)]):
                if min(l, h) - a > .03:
                    slab(p, f, d, N, w - gap, a, l, h, tk, "out%d" % k, b, shift, back=back)
            x += w
    return p

def lying(p, P, L, W, length, h, t, seed, a=.40, cells=9):
    """boards laid end to end, cut out of the grey middle of the sheet"""
    r = rng(seed)
    L = unit(L)
    x = 0.
    while x < length - .02:
        l = min(r.uniform(.95, 1.25), length - x)
        l = length - x if length - x - l < .3 else l
        k = int(r.integers(0, cells))
        p.board(np.asarray(P, float) + L * x, L, W, l - .003, h, t + r.uniform(-.002, .002), "out%d" % k,
            (a, a + min(l / 3.1, .55)), (0, min(h / .1793, 1)), turn=True, bevel=.003, edge="oedge")
        x += l
# ------------------------------------------------------------------------------------------------------------------------
# windows: centre, along the wall, outwards, state. "shut" is the one with the blanket behind it
WIN = dict(fright=((2.024, 0, FF), (1, 0, 0), (0, 0, -1)), fleft=((-2.024, 0, FF), (1, 0, 0), (0, 0, -1)),
    left=((-SS, 0, 0), (0, 0, -1), (-1, 0, 0)), right=((SS, 0, 0), (0, 0, 1), (1, 0, 0)))

def outside():
    shell()
    gables()
    windows_out()
    corners()
    foot()
    bits()

def shell():
    top = lambda s: 3.08
    hole = lambda c: ((c - .565, c + .565, 1.19, 2.215),)
    clad("front_l", (-3.09, 0, FF), (1, 0, 0), (0, 0, -1), 2.19, .34, top, 201, hole(3.09 - 2.024))
    clad("front_r", (.90, 0, FF), (1, 0, 0), (0, 0, -1), 2.19, .34, top, 202, hole(2.024 - .90))
    clad("header", (-.90, 0, FF), (1, 0, 0), (0, 0, -1), 1.80, 2.30, top, 203)
    clad("side_l", (-SS, 0, 2.70), (0, 0, -1), (-1, 0, 0), 5.32, .22, lambda s: 3.11, 204, hole(2.70))
    clad("side_r", (SS, 0, -2.62), (0, 0, 1), (1, 0, 0), 5.32, .22, lambda s: 3.11, 205, hole(2.62))
    clad("rear", (3.33, 0, RR), (-1, 0, 0), (0, 0, 1), 6.66, .24, lambda s: 3.10, 206)

def gables():
    """follow the roof; the gables of the base are boxes whose corners come out of it"""
    for name, z, d, N, x0, seed in (("gable_f", FF, 1, V(0, 0, -1), -3.32, 211), ("gable_r", RR, -1, V(0, 0, 1), 3.32, 212)):
        clad(name, (x0, 0, z), (d, 0, 0), N, 6.64, 3.10, lambda s, x0=x0, d=d: under(x0 + d * s) + .012, seed, shift=-1.52,
            back=True, shadow=True, group="Gables")
        p = piece(name + "_band", "Gables", far=1)
        p.room = N
        if z > 0: lying(p, V(3.36, 3.03, z + .024), (-1, 0, 0), UPO, 6.72, .135, .022, seed + 10)
        for y, l in ((3.60, 4.1), (4.07, 2.05)):
            lying(p, V(-l / 2 * d, y, z + N[2] * .022), (d, 0, 0), UPO, l, .072, .018, seed + int(y * 10), .62)

def frame(name):
    c, d, N = WIN[name]
    c, d, N = np.asarray(c, float), unit(d), unit(N)
    return c, d, N, lambda s, y, h=0.: c + d * s + UPO * y + N * h

def windows_out():
    for k, name in enumerate(WIN):
        # the timber rings of the base stand that far out
        c, d, N, q = frame(name)
        r = rng(300 + k)
        closed = name == "fleft"
        side = name in ("left", "right")
        D = .0745 if side else .0785
        p = piece("trim_" + name, "Casings", shadow=True)
        p.room = N
        e = "trim%d"
        for sd, i in ((-1, 0), (1, 2)):
            p.board(q(sd * .534 - .060, 1.15), UPO, d, 1.03, .120, D + .004, e % i, (.02, .92), (0, .85), turn=True, bevel=.004,
                edge="wrap")
        p.board(q(-.632, 2.170) + UPO * r.uniform(-.003, .003), d, UPO, 1.264, .118, D + .012, e % 1, (0, 1), (0, .86), turn=True,
            bevel=.004, edge="wrap")
        p.board(q(-.655, 2.288), d, N, 1.31, D + .055, .017, e % 3, (0, 1), (0, .8), turn=True, bevel=.003, edge="wrap")
        p.board(q(-.64, 1.236), d, N, 1.28, D + .066, .019, e % 3, (1, 0), (0, .9), turn=True, bevel=.003, edge="wrap")
        p.board(q(-.612, 1.112), d, UPO, 1.224, .112, D + .002, e % 0, (1, 0), (0, .9), turn=True, bevel=.004, edge="wrap")
        if not closed:
            g = piece("pane_" + name, "Panes")
            n0 = N
            cu, cv = ((0, .319), (.348, .652), (.681, 1)), ((0, .481), (.519, 1))
            off = .0245 if side else .006
            for a, b in cu:
                for v0, v1 in cv:
                    t = r.normal(0, .007, 2)
                    P, uv = [], []
                    for u, v in ((a - .004, v0 - .004), (b + .004, v0 - .004), (b + .004, v1 + .004), (a - .004, v1 + .004)):
                        u, v = min(max(u, 0), 1), min(max(v, 0), 1)
                        P.append(q((u - .5) * .94, 1.231 + v * .942, off))
                        uv.append(cuv("amber", -.17 + .34 * u, .446 + .341 * v))
                    g.poly(P, uv, N, np.tile(unit(N + d * t[0] + UPO * t[1]), (4, 1)), "amber")
            for u, w in ((.3335, .032), (.6665, .032)):
                p.board(q((u - .5) * .94 - w / 2, 1.231, off), UPO, d, .942, w, .020, e % (1 if u < .5 else 3), (.05, .9),
                    (.1, .1 + w / .137), turn=True, bevel=.003, ends=False, edge="wrap")
            p.board(q(-.47, 1.702 - .02, off), d, UPO, .94, .040, .023, e % 0, (.02, .98), (.5, .8), turn=True, bevel=.003,
                ends=False, edge="wrap")
        shutters(name, p, q, d, N, r, closed, D)

def shutter(name, at, d, N, w, seed, tilt=0., brace=1, tier=2):
    """three boards on two ledges; at: lower corner on the hinge side"""
    p = piece(name, "Casings", shadow=True, far=tier)
    p.room = N
    r = rng(seed)
    R = lambda v: v
    c, s = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
    D_, U_ = d * c + UPO * s, UPO * c - d * s
    H = 1.12
    n = 3
    b = w / n
    for i in range(n):
        k = int(r.integers(0, 4))
        p.board(at + D_ * (b * i) + U_ * r.uniform(-.004, .004), U_, D_, H, b - .003, .021 + r.uniform(-.001, .002), "shut%d" % k,
            (.02, .92), (0, 1) if r.random() < .5 else (1, 0), turn=True, bevel=.003, edge="wrap")
    if DET < 2:
        for y in (.13, .87):
            p.board(at + D_ * .022 + U_ * y + N * .021, D_, U_, w - .044, .085, .019, "shut2", (.05, .05 + .42), (0, .9),
                turn=True, bevel=.003, edge="wrap")
        if brace:
            a, b_ = at + D_ * (.03 if brace > 0 else w - .10) + U_ * .22 + N * .021, at + D_ * (w - .10 if brace > 0
                else .03) + U_ * .86 + N * .021
            L = unit(b_ - a)
            p.board(a, L, np.cross(N, L), float(np.linalg.norm(b_ - a)), .075, .017, "shut1", (.05, .7), (0, .8), turn=True,
                bevel=.003, edge="wrap")
        for y in (.17, .91):                                                                      # strap hinges
            p.board(at + D_ * -.045 + U_ * y + N * .041, D_, U_, .26, .030, .004, "tinpat", (.55, .98), (.40, .48), bevel=.001,
                edge="wrap")
            f = at + D_ * -.050 + U_ * (y - .012) + N * .036
            if DET == 0: p.tube([f, f + U_ * .054], .008, "tinpat", 6, (.6, .7))

def shutters(name, p, q, d, N, r, closed, D):
    if closed:
        for sd in (-1, 1):
            shutter("shut_%s_%d" % (name, sd), q(sd * .4745, 1.166, D - .012), d * -sd, N, .472, 320 + sd, .5 * sd, 1)
        b = piece("bar_" + name, "Casings", shadow=True, far=1)
        b.room = N
        L = unit(d + UPO * .115)
        b.board(q(-.71, 1.52, D + .030), L, np.cross(N, L) if np.cross(N, L)[1] > 0 else -np.cross(N, L), 1.42, .135, .022,
            "out4", (.36, .80), (0, .75), turn=True, bevel=.003, edge="oedge")
        return
    if name == "fright":
        shutter("shut_fr_l", q(-.665, 1.150, .030), -d, N, .442, 331, 0, 1)
        shutter("shut_fr_r", q(.648, 1.158, .030), d, N, .40, 332, -3.2, -1)
    if name == "left":
        shutter("shut_l_a", q(-.66, 1.152, .036), -d, N, .46, 333, .6, -1)
        shutter("shut_l_b", q(.66, 1.150, .036), d, N, .46, 334, -.4, 1)
    if name == "right": shutter("shut_r_a", q(-.66, 1.150, .036), -d, N, .46, 335, .3, 1)

def corners():
    for sx in (-1, 1):
        p = piece("corner_f%d" % sx, "Cladding", far=1)
        r = rng(340 + sx)
        k = r.permutation(9)
        for i in range(2):
            slab(p, (sx * 3.072 + (.158 * i if sx > 0 else -.158 * i), 0, -2.852), (sx, 0, 0), (0, 0, -1), .156, .0, 3.02, 3.02,
                .013 + .002 * i, "out%d" % k[i], (0, .87))
        slab(p, (sx * 3.346, 0, -2.852), (0, 0, 1), (sx, 0, 0), .150, .0, 3.08, 3.08, .040, "out%d" % k[2], (0, .84))
        slab(p, (sx * 3.346, 0, -2.700), (0, 0, 1), (sx, 0, 0), .135, .0, 3.08, 3.08, .037, "out%d" % k[3], (0, .75))
        slab(p, (sx * 3.350, 0, 2.762), (0, 0, -1), (sx, 0, 0), .170, .0, 3.08, 3.08, .036, "out%d" % k[4], (0, .95))
        slab(p, (sx * 3.384, 0, 2.734), (-sx, 0, 0), (0, 0, 1), .172, .0, 3.06, 3.06, .028, "out%d" % k[5], (0, .96))

def rock(p, at, size, yaw, seed, cell):
    """field stone: a few flat faces, worn round; the texture runs from the earth at the bottom to the moss on top"""
    r = rng(seed)
    n = r.normal(size=(15, 3))
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    h = r.uniform(.70, 1.02, 15)
    ph = r.uniform(0, 6.28, 6)
    K = r.normal(size=(6, 3)) * 3.2
    R = rotY(yaw)
    size = np.asarray(size, float) / 2
    def fn(u, v):
        a, e = 2 * math.pi * u, math.radians(-38 + 128 * v)
        D = np.array([math.cos(a) * math.cos(e), math.sin(e), math.sin(a) * math.cos(e)])
        c = n @ D
        q = np.where(c > .05, h / np.maximum(c, .05), 9.)
        rad = (np.sum(q ** -9.)) ** (-1 / 9.)
        rad = min(rad, 1.12) * (1 + .035 * np.sin(K @ D + ph).sum() / 2.4)
        return np.asarray(at, float) + R @ (D * rad * size)
    v0 = p.k
    big = max(size) > .10
    p.sheet(fn, *((12, 7) if big else (9, 5)), cell, UPO)
    q = p.uv[-1]
    g = p.v[-1]
    lo, hi = g[:, 1].min(), g[:, 1].max()
    nu = max(1, int(round((12 if big else 9) * (1, .5, .25)[p.det])))
    u = np.tile(np.arange(nu + 1) / nu, len(q) // (nu + 1))
    s = min(2.6 * max(size), .98)
    o = r.uniform(0, 1 - s)
    p.uv[-1] = np.array([cuv(cell, o + s * abs(2 * a - 1), .03 + .94 * (y - lo) / (hi - lo)) for a, y in zip(u, g[:, 1])])

def foot():
    p = piece("beams", "Foot")
    r = rng(350)
    def beam(P, L, N, length, w, t, seed):
        q = rng(seed)
        L = unit(L)
        p.room = unit(N)
        x = 0.
        while x < length - .02:
            l = min(q.uniform(.9, 1.17), length - x)
            l = length - x if length - x - l < .25 else l
            k = int(q.integers(0, 2))
            a = (0, min(l / 1.173, 1))
            p.board(np.asarray(P, float) + L * x + UPO * q.uniform(-.006, .006), L, UPO, l - .004, w, t + q.uniform(-.003, .003),
                "foot%d" % k, a if q.random() < .5 else a[::-1], (0, 1), bevel=.006, edge="wrap")
            x += l
    def ledge(P, L, N, length, depth, seed):
        """moss on the upper side of the beam"""
        q = rng(seed)
        L, N = unit(L), unit(N)
        ph = q.uniform(0, 6.28, 5)
        hill = lambda x, v: (.004 + .011 * abs(math.sin(x * 9 + ph[0]) * math.sin(x * 3.7 + ph[1]))) * (1 - .8
            * v ** 3) + .002 * math.sin(x * 31 + ph[2]) * (1 - v)
        x = 0.
        n = max(1, round(length / .56))
        l = length / n
        for i in range(n if DET < 2 else 0):
            a = q.uniform(0, .3)
            b = (a, min(a + depth / .6, 1))
            u = (0, min(l / .577, 1))
            u = u if q.random() < .5 else u[::-1]
            b = b if q.random() < .5 else b[::-1]
            x0 = i * l
            p.sheet(lambda a_, v: np.asarray(P, float) + L * (x0 + l * a_) + N * (depth * v) + UPO * hill(x0 + l * a_, v), 7, 3,
                "mossy", UPO, u, b)
    for x0, l in ((-3.09, 2.16), (.93, 2.16)):
        beam((x0, .080, -2.812), (1, 0, 0), (0, 0, -1), l, .334, .022, 351 + int(x0))
        ledge((x0, .412, -2.728), (1, 0, 0), (0, 0, -1), l, .106, 361 + int(x0))
    for sx in (-1, 1):
        z = [-2.58, -2.27, -1.09, .11, 1.28, 2.47]
        for i, (a, b) in enumerate(((-2.48 + .22, -1.30), (-1.07, -.115), (.115, 1.075), (1.305, 2.255))):
            beam((sx * 3.391, -.02, a), (0, 0, 1), (sx, 0, 0), b - a, .285, .020, 370 + i + 10 * sx)
            ledge((sx * 3.366, .264, a), (0, 0, 1), (sx, 0, 0), b - a, .045, 380 + i + 10 * sx)
    beam((3.30, -.03, 2.781), (-1, 0, 0), (0, 0, 1), 6.60, .312, .020, 391)
    ledge((3.30, .282, 2.734), (-1, 0, 0), (0, 0, 1), 6.60, .066, 392)
    s = piece("stones", "Foot", shadow=True, angle=70)
    def row(P, L, N, length, seed, keep=.74):
        q = rng(seed)
        L, N = unit(L), unit(N)
        x = .06
        while x < length:
            w = q.choice([q.uniform(.10, .17), q.uniform(.18, .27), q.uniform(.26, .36)], p=[.42, .40, .18])
            hgt = w * q.uniform(.62, .92)
            dep = w * q.uniform(.7, .95)
            if q.random() < keep and (DET < 2 or w > .2):
                rock(s, np.asarray(P, float) + L * (x + w / 2) + N * (dep * .30 + q.uniform(.0, .05)) + UPO * (hgt * .16 - .03),
                    (w, hgt, dep), q.uniform(-25, 25) + math.degrees(math.atan2(L[2], L[0])), int(q.integers(1, 1 << 30)),
                    "ston%d" % int(q.integers(0, 2)))
            x += w * q.uniform(.82, 1.12)
    row((-3.40, 0, -2.835), (1, 0, 0), (0, 0, -1), 1.62, 401)
    row((1.80, 0, -2.835), (1, 0, 0), (0, 0, -1), 1.62, 402)
    row((-3.42, 0, 2.75), (0, 0, -1), (-1, 0, 0), 5.45, 403)
    row((3.42, 0, -2.70), (0, 0, 1), (1, 0, 0), 5.45, 404, .66)
    row((3.40, 0, 2.80), (-1, 0, 0), (0, 0, 1), 6.80, 405, .6)

def bits():
    # a hole in the left wall
    p = piece("tin", "Cladding", far=1)
    p.room = V(-1, 0, 0)
    p.board((-SS - .030, 1.02, -1.62), UPO, (0, 0, -1), .53, .565, .003, "tinpat", (0, 1), (0, 1), turn=True, bevel=.001,
        edge="wrap")
    # horse shoe over the door, for luck, it did not help
    if DET == 0:
        s = piece("shoe", "Cladding", far=0)
        P = [V(.052 * math.sin(a) * (1 + .10 * math.cos(a)), 2.262 - .060 * math.cos(a) * 1.05, -2.866)
            for a in np.linspace(math.radians(28), math.radians(332), 17)]
        s.tube([q_ * (1, 1, 1) for q_ in P], .0105, "tinpat", 6, (.05, .45), scale=.4, flat=.45)
