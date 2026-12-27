# Everything that was put, hung, leaned or dropped. Executed inside bl_build.py (DET = tier 0, 1, 2).
from geo import cloth, model, keep
SHARED = []                                                # finished production props: (mesh prefab, matrix, group, name)
def share(prefab, at, yaw=0., group="Room", name=None, R=None, far=1): SHARED.append((prefab, np.vstack([np.c_[rotY(yaw) if R is None else R, np.asarray(at, float)], [0, 0, 0, 1]]), group, name or prefab, far))
def T3(*a): return a[DET]                                   # by tier
def wallR(w):
    """columns: along the wall, up, into the room"""
    u, z = dict(right=((0, 0, 1), (-1, 0, 0)), left=((0, 0, -1), (1, 0, 0)), front=((1, 0, 0), (0, 0, 1)), rear=((-1, 0, 0), (0, 0, -1)))[w]; return np.array([u, (0, 1, 0), z], float).T
def lib(name, group, cell, ID, tri, at, R=np.eye(3), scale=1., pick=None, base=None, only=None, **k):
    """library model, its origin moved to `base` (part of its box: 0 low, .5 middle, 1 high)"""
    n = T3(*tri)
    if not n: return None
    p = piece(name, group, **k); v, t, uv, m, names = model(ID, n, pick)
    if only is not None: v, t, uv = keep(v, t, uv, np.array([only(str(names[i])) for i in m]))
    if base is not None: v = v - (v.min(0) + (v.max(0) - v.min(0)) * np.array(base))
    p.mesh(v * scale @ np.asarray(R).T + np.asarray(at, float), t, uv, cell); return p
def drape(name, group, cell, file, tri, R, at, uvf=None, **k):
    n = T3(*tri)
    if not n: return None
    p = piece(name, group, angle=180, **k); v, t, uv = cloth(file, n); p.mesh(v @ np.asarray(R).T + np.asarray(at, float), t, uvf(uv) if uvf else uv, cell); return p
def nail(p, at, out, r=.0055, cell="nail"):
    at, out = np.asarray(at, float), unit(out); X = unit(np.cross(out, (.3, .9, .2))); Y = np.cross(out, X); n = T3(6, 4, 3); c = at + out * r * .55; ring = [at + (X * math.cos(q) + Y * math.sin(q)) * r for q in np.arange(n) * 2 * math.pi / n]
    for i in range(n): a, b = ring[i], ring[(i + 1) % n]; p.poly([a, b, c], [cuv(cell, .1, .5), cuv(cell, .9, .5), cuv(cell, .5, .5)], out + (a + b) / 2 * 0 + unit((a + b) / 2 - at) * .3, cell=cell)
def swing(a): return rotZ(a)
def things():
    stove(); pipe(); washing(); hangings(); front(); table(); bunk(); bench(); cabinet(); ceiling(); floor(); grime()
# ---------------------------------------------------------------------------------------------------------
def pipe():
    """the stove pipe: lengths of sheet iron pushed over each other, a bead above every joint, the folded seam turned a little each time, a damper above the kettle, a stay to the wall.
    The one that belongs to the place is a plain tube and hangs 12 cm above the stove, the game switches it off"""
    C, r, y0 = V(-1.7756, 0, 1.4453), .0875, .797; q = rng(61); around = lambda a: V(math.sin(a), 0, math.cos(a)); screws = piece("pipe_screws", "Stove", far=0)
    for k, (y1, turn) in enumerate(((1.42, 203), (2.40, 148), (3.38, 236), (4.06, 95))):
        L = y1 - y0; cell = "pipe%d" % k; p = piece("pipe%d" % k, "Stove", shadow=True, angle=50); lean = q.uniform(-.35, .35, 2) * (k < 3); off = V(q.uniform(-.0015, .0015), 0, q.uniform(-.0015, .0015)); ph = q.uniform(0, 6.28, 4)
        neck = T3([(r - .0015, 0), (r + .0014, 0), (r + .0014, .024), (r + .0052, .030), (r + .0052, .036), (r + .0014, .042), (r, .058)], [(r + .0014, 0), (r + .0052, .030), (r + .0052, .036), (r, .058)], [(r, 0)])
        p.lathe(neck + [(r, .058 + (L + .006 - .058) * x) for x in T3((.16, .33, .5, .67, .84, 1), (.5, 1), (1,))], 20, lambda d, a, rr, h: (a, min(h / L, 1)), cell)
        if DET == 0:                                                              # nobody ever carried a pipe home without a dent
            for i, v in enumerate(p.v):
                a = np.arctan2(v[:, 0], v[:, 2]); h = v[:, 1] / L; w = np.clip((h - .10) / .12, 0, 1) * np.clip((.985 - h) / .1, 0, 1); d = .0011 * np.sin(2 * a + ph[0]) * np.sin(5.1 * h + ph[1]) + .0008 * np.sin(5 * a + ph[2]) * np.sin(9 * h + ph[3]); d = d - (.006 * np.exp(-((np.angle(np.exp(1j * (a - ph[0]))) / .42) ** 2) - ((h - .5) / .11) ** 2) if k in (1, 2) else 0); p.v[i] = v * np.c_[1 + d * w / r, np.ones(len(v)), 1 + d * w / r]
        if DET < 2:                                                               # the folded seam
            z = lambda x, o, h: (x, h, math.sqrt(max((r + o) ** 2 - x * x, 0))); S_ = [(-.0062, 0), (-.0044, .0021), (.0044, .0021), (.0062, 0)]
            for (x0, o0), (x1, o1) in zip(S_[:-1], S_[1:]): p.poly([z(x0, o0, .044), z(x1, o1, .044), z(x1, o1, L), z(x0, o0, L)], [cuv(cell, .5 + x * 1.7, h) for x, h in ((x0, .05), (x1, .05), (x1, .99), (x0, .99))], (x0 + x1, 0, 1 if o0 == o1 else .6), cell=cell)
        R_ = rotX(lean[0]) @ rotZ(lean[1]) @ rotY(turn); p.move(R_, C + off + V(0, y0, 0))
        if DET == 0 and k:
            for a in (24, 141, 262): e = around(math.radians(turn + a)); nail(screws, C + off + V(0, y0 + .013, 0) + e * (r + .0012), e, .0046)
        y0 = y1
    p = piece("pipe_foot", "Stove", far=1, shadow=True, angle=35); p.lathe(T3([(.109, 0), (.109, .009), (.1035, .0155), (.0945, .0175), (.0945, .031), (.0880, .031)], [(.109, 0), (.109, .009), (.0945, .0175), (.0945, .031)], [(.1, 0), (.1, .02)]), 20, lambda d, a, rr, h: (a, .02 + d * .12), "pipe0", at=C + V(0, .7945, 0)) if DET < 2 else None
    if DET < 2:
        d = unit(V(.62, 0, -.78)); s = np.cross(d, (0, 1, 0)); c = C + V(0, 1.245, 0); p = piece("damper", "Stove", far=1, shadow=True); p.tube([c + d * (r - .004), c + d * (r + .034)], .0036, "iron", 6); e = s * .74 + V(0, .67, 0); n = np.cross(d, e); o = c + d * (r + .031)
        p.tube([o + e * (.050 * math.cos(a) + .022) + n * .0085 * math.sin(a) for a in np.linspace(0, 2 * math.pi, 13)], .0029, "iron", 5, caps=False); f = [o - d * .029 + (s * math.cos(a) + V(0, 1, 0) * math.sin(a)) * .017 for a in np.arange(10) * math.pi / 5]; p.poly(f, [cuv("iron", .1 + .08 * i, .5) for i in range(10)], d, cell="iron")
        h = 2.63; p = piece("stay_ring", "Stove", far=1, angle=30); p.lathe([(r + .001, 0), (r + .0042, .0012), (r + .0042, .0188), (r + .001, .020)], 20, lambda d_, a, rr, y: (a, .30 + y * 1.3), "pipe1", at=C + V(0, h, 0))
        p = piece("stay", "Stove", far=1, shadow=True); w = V(C[0] + .035, h + .045, REAR - .001); p.tube([C + V(.004, h + .010, r + .002), C + V(.010, h + .012, r + .06), w - V(0, 0, .03), w], .0046, "iron", 5)
        if DET == 0:
            f = [w + V(x * .024, y * .032, -.0022) for x, y in ((-1, -.8), (-.8, -1), (.8, -1), (1, -.8), (1, .8), (.8, 1), (-.8, 1), (-1, .8))]; p.poly(f, [cuv("iron", .1 + .1 * i, .4) for i in range(8)], (0, 0, -1), cell="iron"); nail(p, w + V(0, .022, -.0025), (0, 0, -1), .0045); nail(p, w + V(0, -.022, -.0025), (0, 0, -1), .0045)
        # the tin under the roof boards where it goes out
        def f(u, v):
            a = 2 * math.pi * u; k = 1 / max(abs(math.cos(a)), abs(math.sin(a))); q_ = .092 + (.205 * k - .092) * v; x, z = q_ * math.sin(a), q_ * math.cos(a); return V(C[0] + x, 3.8105 + .4455 * x - .0025 * math.sin(a * 3 + 1) * v, C[2] + z)
        p = piece("pipe_tin", "Stove", far=1, angle=30); p.sheet(f, 16, 1, "tin", (.4455, -1, 0), a=(.05, .95), b=(.1, .5))
        if DET == 0: [nail(p, V(*f(u, .90)) + V(0, -.003, 0), (.4, -.9, 0), .006) for u in (.125, .25, .375, .5, .625, .75, .875, 1.)]
LINE = (V(-3.095, 2.43, 1.15), V(-1.22, 2.43, 2.44), .13)
def online(t): a, b, d = LINE; return a + (b - a) * t - V(0, 4 * d * t * (1 - t), 0)
BASKET = (-2.845, -.07)                                                           # kindling, on the left wall below the window
def stove():
    for i, (x0, x1, dz) in enumerate(((-2.62, -1.915, 0.), (-1.945, -1.24, .0025))):
        p = piece("tin%d" % i, "Stove", far=1, angle=60); w = x1 - x0; f = lambda u, v: (x0 + w * u, .022 + 1.146 * v + .003 * math.sin(u * 7 + i), REAR - .0065 - dz - .0035 * math.sin(u * 9 + 2 * i) * math.sin(v * 7 + 1) - .003 * math.sin(v * 23 + i) * u); p.sheet(f, 10, 12, "tin", (0, 0, -1), a=(.02, .98) if i == 0 else (.98, .02))
        rim = [f(0, 0), f(0, .5), f(0, 1), f(.5, 1), f(1, 1), f(1, .5), f(1, 0)]
        for a, b in zip(rim[:-1], rim[1:]): p.tube([a, b], .0042, "tin", 4, a=(.05, .5), caps=False) if DET < 2 else None
        if DET == 0:
            for k in range(6): nail(p, V(*f(.05 + .18 * k, .978)) - V(0, 0, .003), (0, 0, -1), .008)
            for k in range(5): nail(p, V(*f(.03 if i == 0 else .97, .12 + .2 * k)) - V(0, 0, .003), (0, 0, -1), .008)
    p = piece("tin_floor", "Stove", angle=60); X0, Z0, W_, D_ = -2.42, .74, 1.06, 1.25; g = lambda u, v: (X0 + W_ * u, .0206 + .0016 * abs(math.sin(u * 8 + v * 5)) + .016 * max(0, u * .9 + (1 - v) - 1.55) ** 1.5, Z0 + D_ * v); p.sheet(g, 10, 10, "tin", (0, 1, 0), a=(0, 1), b=(1, 0)); tinfloor = p
    if DET < 2:
        for a, b in (((0, 0), (1, 0)), ((0, 0), (0, 1)), ((1, 0), (1, 1))): p.tube([V(*g(a[0] + (b[0] - a[0]) * s, a[1] + (b[1] - a[1]) * s)) for s in np.linspace(0, 1, 5)], .0034, "tin", 4, a=(.1, .7), caps=False)
    if DET == 0:
        S_ = Skin().piece(tinfloor).all(); q = piece("ash", "Grime", far=0); decal(q, S_, "ash", plane((-2.36, 0, .74), (1, 0, 0), (0, 0, 1), .84, .60), .0012, (0, 1, 0))
    # splinters and bark where the wood is chopped small
    p = piece("splinters", "Stove", far=0); r = rng(21)
    for i in range(T3(26, 0, 0)):
        c = V(r.normal(-2.10, .30), 0, r.normal(.86, .10)) if i < 15 else V(r.normal(-2.72, .10), 0, r.normal(.98, .07)); l, w, t = r.uniform(.018, .085), r.uniform(.004, .013), r.uniform(.002, .006); a = r.uniform(0, 6.28); L = V(math.cos(a), r.uniform(-.02, .05), math.sin(a)); y = .0235 if -2.42 < c[0] < -1.36 and c[2] > .74 else .0195; k = "pale%d" % (i % 4); s = r.uniform(0, .9); p.room = V(0, 1, 0); p.board(V(c[0], y, c[2]), L, np.cross((0, 1, 0), unit(L)), l, w, t, k, (s, s + .04), (.2, .2 + w * 6), bevel=0)
    for i, (x, z, a, s) in enumerate(((-2.36, 1.06, 40, .42), (-2.40, .86, 200, .34), (-2.52, 1.09, 300, .38))): lib("bark%d" % i, "Stove", "bark", "bark_debris_01", (120, 0, 0), (x, .0245 if x > -2.42 else .0195, z), rotY(a), s, ("bark_debris_01_" + "abc"[i],), (.5, 0, .5), far=0)
    # the line over the stove
    a, b, d = LINE; p = piece("line", "Stove", far=1, shadow=True); p.tube(sag(a, b, d, 22), .0021, "twine", 4, scale=.7, caps=False); nail(p, a, (1, 0, -.2), .007); nail(p, b, (0, 0, -1), .007)
    if DET < 2:
        r = rng(31); p = piece("slices", "Stove", far=1, shadow=True, angle=20)
        for s, n, L in ((.585, 8, .30), (.635, 9, .36), (.685, 7, .27)):
            o = online(s); path = [o + V(.006 * math.sin(k), -L * k / 6, .006 * math.cos(k * 1.7)) for k in range(7)]; p.tube(path, .0011, "twine", 3, caps=False)
            for k in range(n):
                c = o - V(0, L * (.16 + .84 * k / n), 0); R_ = rotY(r.uniform(0, 360)) @ rotX(r.uniform(-28, 28)) @ rotZ(r.uniform(-60, 60)); z = r.uniform(.040, .056); cap = [(-.5, .05), (-.44, .34), (-.24, .56), (0, .64), (.24, .56), (.44, .34), (.5, .05), (.3, -.03), (-.3, -.03)]; st = [(-.13, .02), (.13, .02), (.15, -.42), (-.12, -.46)]
                for sh in (cap, st):
                    P_ = [c + R_ @ V(x * z, y * z, .20 * z * (x * x * 3.2 - .3)) for x, y in sh]; q = [cuv("slice", .5 + x * .92, .5 + y * .92) for x, y in sh]; N_ = R_ @ V(0, 0, 1); p.poly(P_, q, N_, cell="slice"); p.poly([v + N_ * .0004 for v in P_], q, -N_, cell="slice")
    for i, (s, cell, yaw, k) in enumerate(((.075, "herb1", 15, .9), (.80, "herb0", 80, 1.), (.895, "herb2", 40, .95))): bunch("herb_line%d" % i, online(s), cell, yaw, k)
    for i, (s, yaw, k) in enumerate(((.17, 38, 1.), (.235, 28, .97))): sock("sock%d" % i, online(s) + V(0, .006, 0), yaw, k, i)
    mushrooms([(online(s), a, k) for s, a, k in ((.36, 20, 1.), (.415, 160, .92), (.47, 285, 1.06))])
    lib("dustpan", "Stove", "dustpan", "dustpan", (460, 160, 0), (-1.69, .0235, .93), rotY(212) @ rotX(0), 1., None, (.5, 0, .5), far=1)
    besom("broom", V(2.90, .019, .12), V(3.036, 1.10, -.362))                              # leans on the end of the workbench. Between stove and rack stands the safe (x -1.455 to -.90), nothing of ours there
    lib("basket", "Stove", "basket", "wicker_basket_01", (1300, 420, 120), (BASKET[0], .0195, BASKET[1]), rotY(24), 1.0, None, (.5, 0, .5))
    p = piece("kindling", "Stove", far=0); r = rng(41); p.room = None
    for i in range(T3(9, 0, 0)): a = r.uniform(-.35, .35); L = V(math.sin(a + .4), r.uniform(-.06, .10), math.cos(a + .4)); l = r.uniform(.24, .32); c = V(BASKET[0] + r.uniform(-.09, .09), .075 + .016 * (i // 3) + r.uniform(0, .02), BASKET[1]) - unit(L) * l / 2; p.room = V(0, 1, 0); p.board(c, L, np.cross((0, 1, 0), unit(L)), l, r.uniform(.018, .034), r.uniform(.012, .02), "pale%d" % (i % 4), (.1 * i, .1 * i + .15), (.1, .3), bevel=0)
    onions("onions", V(-1.425, 2.02, REAR - .002)); paperwall("scrap", V(-1.36, 1.235, REAR - .0015), "rear", .148, .187, "scrap", 3, 1)
def bunch(name, top, cell, yaw, k, group="Stove"):
    p = piece(name, group, far=1, angle=180)
    for j in range(T3(3, 2, 1)):
        a = math.radians(yaw + j * 180 / T3(3, 2, 1)); d = V(math.cos(a), 0, math.sin(a)); n = V(-math.sin(a), 0, math.cos(a)); h, w = .42 * k, .205 * k; p.sheet(lambda u, v: top + d * (u - .5) * w + V(0, .012 - (1 - v) * h, 0) + n * .02 * math.sin(v * 3 + j), 2, 4, cell, n)
    return p
def sock(name, top, yaw, k, i):
    if DET == 2: return
    p = piece(name, "Stove", far=1, shadow=True, angle=180); R_ = rotY(yaw); path = curve([(0, 0, 0), (.002, -.10, 0), (.0, -.20, 0), (.012, -.245, 0), (.055, -.285, 0), (.105, -.335, 0), (.128, -.375, 0)], 15) * k; wd = np.interp(np.linspace(0, 1, 15), [0, .1, .45, .62, .75, .93, 1], [.047, .044, .043, .058, .046, .038, .012]) * k; tg = np.gradient(path, axis=0); tg /= np.linalg.norm(tg, axis=1)[:, None]
    def f(u, v): j = min(int((1 - v) * 14 + .5), 14); a = u * 2 * math.pi; s = V(-tg[j][1], tg[j][0], 0); q = path[j] + s * math.cos(a) * wd[j] + V(0, 0, 1) * math.sin(a) * (.007 + .0045 * math.sin(j * .9 + i)) + V(0, 0, .008 * math.sin(j * .5 + i * 2)); return top + R_ @ q
    n = V(0, 0, 0); vs = 14; nu = 12; v, uv = [], []
    for j in range(vs + 1):
        for a in range(nu + 1): v.append(f(a / nu, 1 - j / vs)); w = a / nu * 2; uv.append(cuv("sock", min(w, 2 - w), 1 - j / vs))
    t = []
    for j in range(vs):
        for a in range(nu): q = j * (nu + 1) + a; b = q + nu + 1; t += [(q, q + 1, b), (q + 1, b + 1, b)]
    v = np.array(v); t = np.array(t); c = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); m = v[t].mean(1); ax = np.array([top + R_ @ path[min(int(x // (2 * nu)), 14)] for x in range(len(t))]); t = t if ((m - ax) * c).sum() > 0 else t[:, [0, 2, 1]]; p.add(v, uv, t, None, "sock")
    if DET == 0: q = piece(name + "_peg", "Stove", far=0); [q.board(top + R_ @ V(.012 * s, -.018, -.006 + .007 * z), R_ @ V(0, 1, .06 * (1 - 2 * z)), R_ @ V(1, 0, 0), .062, .009, .006, "pale1", (.2, .26), (.1, .2), bevel=0, back=True) for s in (-1.6, 1.2) for z in (0, 1)]
def besom(name, foot, head):
    p = piece(name, "Stove", far=1, shadow=False, angle=80); ax = unit(head - foot); L = np.linalg.norm(head - foot); X = unit(np.cross(ax, (0, 0, 1))); Z = np.cross(ax, X); r = rng(51); n = T3(46, 14, 0); h = .56
    for i in range(n):
        a = r.uniform(0, 2 * math.pi); q = math.sqrt(r.uniform(.05, 1)); x, z = math.cos(a) * q, math.sin(a) * q; e = r.uniform(.94, 1.03); path = [foot + ax * (h * (1 - s)) + X * x * (.020 + (.105 + .02 * r.uniform(-1, 1)) * s ** 1.5) + Z * z * (.016 + .022 * s ** 1.3) + ax * (-(e - 1) * h * s) for s in (0, .35, .7, 1)]; path = [np.where([False, q[1] < .021, False], .021, q) for q in path]; p.tube(path, .0060 if DET == 0 else .011, "bristle", 3, a=(r.uniform(0, .1), 1), caps=False, taper=(1, .45))
    p = piece(name + "_handle", "Stove", far=1); p.tube([foot + ax * (h - .16), foot + ax * (h + .2), head], .0125, "rail", 8, a=(0, 1))
    for s in (.43, .47, .52): p.lathe([(.0245, -.006), (.0275, 0), (.0245, .006)], 10, lambda k, a, r_, h_: (a, k), "twine") if False else p.tube([foot + ax * (h - .02 - (s - .43) * 1.0) + (X * math.cos(t) * .026 + Z * math.sin(t) * .022) for t in np.linspace(0, 2 * math.pi, 9)], .004, "twine", 4, scale=.4, caps=False)
def onions(name, top):
    p = piece(name, "Stove", far=1, shadow=False, angle=60); r = rng(61); p.tube([top + V(.004 * math.sin(k * 1.3), -.62 * k / 9, -.022) for k in range(10)], .011, "twine", 6, scale=.35); p.tube([top + V(0, .02, -.004), top + V(0, -.02, -.02)], .003, "twine", 4)
    v, t, uv, m, names = model("yellow_onion", T3(130, 40, 16)); c = (v.min(0) + v.max(0)) / 2; v = v - c; s0 = v.max(0)[1]
    for i in range(T3(11, 11, 6)): y = -.10 - .049 * i * (1 if DET < 2 else 1.8); a = (i % 3 - 1) * 62 + r.uniform(-14, 14); k = r.uniform(.62, .92); R_ = rotY(a) @ rotX(-62 + r.uniform(-20, 20)); o = top + V(math.sin(math.radians(a)) * .040, y, -.034 - .022 * math.cos(math.radians(a))); p.mesh(v * k @ R_.T + o, t, uv, "onion")
def mushrooms(spots):
    """whole caps of the same mushroom that grows in the forest, hung by the stem"""
    if DET == 2: return
    for i, (o, a, k) in enumerate(spots):
        p = piece("mushroom%d" % i, "Stove", far=1, shadow=True, angle=50); y = -.13 - .03 * (i % 2); p.tube([o, o + V(0, y, 0)], .0012, "twine", 3, caps=False); q = o + V(0, y, 0); R_ = rotY(a) @ rotZ(172 + 6 * (i - 1))
        p.lathe([(.0, 0), (.017, .004), (.0195, .022), (.016, .045), (.0145, .064), (.020, .078)], 10, lambda u, b, r_, h_: (b, .02 + .44 * u), "shroom"); pr = [(.020, .078), (.043, .070), (.057, .070), (.060, .078), (.053, .094), (.036, .108), (.016, .115), (0, .1165)]; p.lathe(pr, 14, lambda u, b, r_, h_: (b, .02 + 1.4 * u if u < .32 else .53 + .45 * (u - .32) / .68), "shroom"); n = len(p.v)
        for j in range(n - 2, n): p.v[j] = p.v[j] * k * 1.05 @ R_.T + q
# ---------------------------------------------------------------------------------------------------------
def paperwall(name, at, wall, w, h, cell, seed, far=0, curl=1., tilt=0., group="Paper", turned=False):
    """a sheet nailed to a wall, `at` = its lower left corner as the reader sees it; turned: nailed up with the head down"""
    if DET > far: return
    p = piece(name, group, far=far, angle=180); W3 = wallR(wall); U_, N_ = -W3[:, 0], W3[:, 2]; r = rng(seed); ph = r.uniform(0, 6.28, 5); c = r.uniform(.3, 1, 4) * curl; ct, st = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
    def f(u, v):
        x, y = u * w, v * h; o = .0016 + .0022 * (1 + math.sin(u * 7 + ph[0]) * math.sin(v * 6 + ph[1])) * curl
        for k, (a, b) in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))): d = 1 - (abs(u - a) * w + abs(v - b) * h) / .11; o += (.040 if b == 0 else .014) * c[k] * max(d, 0) ** 2
        return np.asarray(at, float) + U_ * (x * ct - y * st) + V(0, x * st + y * ct, 0) + N_ * o
    e = (1, 0) if turned else (0, 1); p.sheet(f, 6, 7, cell, N_, a=e, b=e)
    if DET == 0:
        q = piece(name + "_nails", group, far=0)
        for u, v in ((.06, .95), (.94, .95), (.5, .97))[:2 if w < .3 else 3]: nail(q, V(*f(u, v)), N_, .0042)
    return p
def washing():
    share("DH_WASHSTAND_V01", (-2.842, .019, .63), -90, "Washstand", "Washstand")
    R_ = wallR("left"); y0, z0 = 1.355, .765; lean = lambda y: -3.099 + .006 + .030 * y / .30
    p = piece("mirror_glass", "Mirror", far=1); P = [(lean(0), y0, z0), (lean(0), y0, z0 + .19), (lean(.285), y0 + .285, z0 + .19), (lean(.285), y0 + .285, z0)]; p.poly(P, [cuv("mirror", a, b) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))], (1, -.1, 0), cell="mirror")
    if DET < 2:
        for i, (a, b) in enumerate(((0, 1), (1, 2), (3, 2), (0, 3))): A_, B_ = V(*P[a]), V(*P[b]); d = unit(B_ - A_); q = (sum(V(*x) for x in P) / 4 - (A_ + B_) / 2); w = unit(q); p.room = V(1, 0, 0); p.board(A_ - d * .014 - w * .016 - V(.006, 0, 0), d, w, np.linalg.norm(B_ - A_) + .028, .022, .014, "frame2", (0, .8), (0, 1), bevel=.003, back=False)
        p.tube([V(lean(.28), y0 + .29, z0 + .03), V(-3.098, y0 + .385, z0 + .095), V(lean(.28), y0 + .29, z0 + .16)], .0016, "twine", 3, scale=.5, caps=False); nail(p, (-3.0985, y0 + .387, z0 + .095), (1, 0, 0), .006)
    # tar paper over the draught, held by laths
    p = piece("tar", "Paper", far=1, angle=180); r = rng(71); f = lambda u, v: (-3.0985 + .004 + .006 * abs(math.sin(u * 8 + 1)) * abs(math.sin(v * 7)) + .060 * max(0, (1 - v) + u - 1.62) ** 1.4 * 1.6, 1.30 + .93 * v + .006 * math.sin(u * 9), 1.10 + .86 * u + .008 * math.sin(v * 8)); p.sheet(f, 9, 9, "tar", (1, 0, 0), a=(0, 1), b=(0, 1))
    if DET < 2:
        p = piece("laths", "Paper", far=1); p.room = V(1, 0, 0)
        for i, (y, a, b, s) in enumerate(((1.385, 1.07, 1.80, .02), (1.79, 1.05, 2.02, -.012), (2.185, 1.08, 1.99, .01))): p.board((-3.098 + .004, y, a), (0, s, 1), (0, 1, 0), b - a, .034, .015, "batten", (.1 * i, .1 * i + (b - a) / 2), (0, 1), bevel=.003, edge="batten")
        if DET == 0:
            p = piece("lath_nails", "Paper", far=0)
            for y, a, b, s in ((1.402, 1.12, 1.76, .02), (1.807, 1.10, 1.98, -.012), (2.202, 1.14, 1.95, .01)): [nail(p, (-3.0785, y + s * (z - a), z), (1, 0, 0), .006) for z in np.linspace(a, b, 4)]
    # rope on a nail
    p = piece("rope", "Tools", far=1, shadow=False, angle=80); c = V(-3.086, 1.700, -2.10); n = T3(118, 60, 34); th = np.linspace(0, 2 * math.pi * 6.4, n); R0 = np.interp(th, np.linspace(0, th[-1], 7), [1., .93, 1.04, .97, 1.06, .95, 1.0])
    q = [c + V(.016 + .0032 * t / 1.6 + .007 * math.sin(t * .5 + 1), -.170 + (.168 + .010 * math.sin(t * .37)) * k * math.cos(t) - .010 * math.sin(t * .21), (.105 + .012 * math.cos(t * .43)) * k * math.sin(t) + .010 * math.sin(t * .29)) for t, k in zip(th, R0)]; p.tube(q, .0098, "rope", T3(6, 5, 4), scale=.8)
    for t0 in (.0, .5): p.tube([c + V(.036 + .013 * math.cos(t), -.305 + .012 * t - .036 * t0, .030 * math.sin(t) - .012) for t in np.linspace(t0, 6.6 + t0, T3(12, 8, 6))], .0098, "rope", T3(6, 5, 4), scale=.8) if DET < 2 else None
    p.tube(curve([c + V(.044, -.30, -.012), c + V(.050, -.36, -.024), c + V(.036, -.44, -.012), c + V(.030, -.475, .004)], T3(9, 5, 3)), .0098, "rope", T3(6, 5, 4), scale=.8); nail(p, c + V(.052, .012, 0), (1, .35, 0), .009); p.tube([c + V(-.02, -.004, 0), c + V(.053, .013, 0)], .0042, "iron", 5)
def hangings():
    # curtains, one side has lost two of its loops
    for name, file, wall, at, L in (("curtain_r1", "curtA", "right", (3.033, 2.322, -.615), .36), ("curtain_r2", "curtB", "right", (3.033, 2.322, .085), .56), ("curtain_l1", "curtC", "left", (-3.033, 2.322, .60), .34), ("curtain_l2", "curtA", "left", (-3.033, 2.322, -.245), .36), ("curtain_f", "curtA", "front", (2.255, 2.322, -2.389), .36)):
        drape(name, "Windows", "curtain", file, (860, 260, 90), wallR(wall), at, shadow=True)
    if DET < 2:
        p = piece("strings", "Windows", far=1)
        for wall, x, c, s in (("right", 3.033, 0, .66), ("left", -3.033, 0, .66), ("front", 2.024, None, .66)):
            W3 = wallR(wall); o = V(x, 2.323, 0) if c is not None else V(x, 2.323, -2.389); a, b = o - W3[:, 0] * s + W3[:, 2] * .030, o + W3[:, 0] * s + W3[:, 2] * .030; p.tube(sag(a, b, .016, 9), .0022, "twine", 4, scale=.6, caps=False)
            for e in (a, b): p.tube([e - W3[:, 2] * .034, e + W3[:, 2] * .006], .003, "iron", 4)
    drape("blanket", "Windows", "blanket", "blanket", (1700, 480, 160), np.eye(3), (0, 0, 0), shadow=True)
    if DET == 0:
        p = piece("blanket_nails", "Windows", far=0); [nail(p, (x, y, -2.440), (0, 0, 1), .008) for x, y in ((-2.74, 2.384), (-2.41, 2.362), (-2.03, 2.386), (-1.70, 2.374), (-1.345, 2.354))]
    # papers beside the bunk, over the draught
    for i, (z, y, c, t) in enumerate(((1.02, 1.215, "news0", 1.2), (1.38, 1.235, "news1", -1.5), (1.72, 1.205, "news0", .8), (2.08, 1.25, "news1", 2.2), (1.55, 1.045, "news1", -3.))[:5]): paperwall("news%d" % i, V(3.1005 - .002 * i, y, z), "right", .355, .487, c, 80 + i, 2, .8, t, turned=i in (2, 3)) if i != 4 else None
    # his own map above the bench: tracks, pins, a red thread to the place he asked himself about
    paperwall("map", V(3.1005, 1.765, -1.395), "right", .52, .375, "map", 92, 1, .35, -1.2)
    if DET == 0:
        p = piece("pins", "Paper", far=0); r = rng(93); W3 = wallR("right"); at = lambda u, v: V(3.0925, 1.765 + .375 * v - .011 * u, -1.395 - .52 * u); path = [at(.13, .60), at(.62, .73), at(.745, .67), at(.79, .52), at(.86, .24)]
        for q in path: nail(p, q, (-1, 0, 0), .0045)
        for a_, b_ in zip(path[:-1], path[1:]): p.tube(sag(a_ + V(-.004, 0, 0), b_ + V(-.004, 0, 0), .004, 5), .0011, "redline", 3, scale=.6, caps=False)
        B = lambda x, y: V(x, y, 2.3965); path = [B(-2.47, 1.735), B(-2.15, 1.575), B(-1.93, 1.715), B(-1.79, 1.43)]
        for q in path: nail(p, q, (0, 0, -1), .0045)
        for a_, b_ in zip(path[:-1], path[1:]): p.tube(sag(a_ + V(0, 0, -.004), b_ + V(0, 0, -.004), .006, 6), .0011, "redline", 3, scale=.6, caps=False)
    # calendar, pictures
    paperwall("calendar", V(1.545, 1.245, REAR - .003), "rear", .225, .323, "calendar", 91, 1, .55, .8)
    oval(V(2.30, 1.80, REAR)); frame("photo", V(2.735, 1.56, REAR), .150, .192, "photo2", 3.5)
def oval(top):
    R_ = wallR("rear"); v, t, uv, m, names = model("hanging_picture_frame_03", T3(1500, 500, 200)); n = [str(x) for x in names]; fr = keep(v, t, uv, np.array(["artwork" not in n[i] and "glass" not in n[i].lower() for i in m])); lo, hi = v.min(0), v.max(0); q = fr[0] - V((lo[0] + hi[0]) / 2, hi[1], hi[2]); q = q * .8 @ rotX(-2.5).T + top; p = piece("oval", "Pictures", far=1, angle=50); p.mesh(q, fr[1], fr[2], "oval")
    p = piece("oval_photo", "Pictures", far=1); a = np.linspace(0, 2 * math.pi, T3(25, 13, 9))[:-1]; W_, H_ = (hi[0] - lo[0]) * .8, (hi[1] - lo[1]) * .8; c = top + V(0, -H_ / 2, -.0075); p.poly([c + V(math.cos(x) * W_ * .375, math.sin(x) * H_ * .40, -.006 * math.sin(x)) for x in a], [cuv("photo1", .5 + .46 * math.cos(x), .52 + .46 * math.sin(x)) for x in a], (0, 0, -1), cell="photo1")
    drape("towel", "Pictures", "towel", "towel", (1500, 420, 130), R_, top + V(0, .0, -.0015), lambda q: np.c_[q[:, 1], 1 - np.abs(q[:, 0] * 2 - 1)], shadow=False)
def frame(name, c, w, h, cell, tilt):
    p = piece(name, "Pictures", far=1); R_ = rotZ(tilt); o = c + V(0, 0, -.004); P = [o + R_ @ V(a * w / 2, b * h / 2, -.004 - .006 * (b + 1) / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; p.poly(P, [cuv(cell, a, b) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))], (0, 0, -1), cell=cell); p.room = V(0, 0, -1); m = sum(P) / 4
    for a, b in ((0, 1), (1, 2), (3, 2), (0, 3)): A_, B_ = P[a], P[b]; d = unit(B_ - A_); x = unit(np.cross(d, (0, 0, 1))); x = x if np.dot(x, m - A_) > 0 else -x; p.board(A_ - d * .020 - x * .020 + V(0, 0, .006), d, x, np.linalg.norm(B_ - A_) + .040, .026, .017, "frame2", (0, 1 if h > .15 else .8), (1, 0), bevel=.004)
    if DET == 0: t = c + V(.004, h / 2 + .085, -.003); p.tube([P[3] + V(.02, .02, -.002), t, P[2] + V(-.02, .02, -.002)], .0013, "twine", 3, caps=False); nail(p, t, (0, 0, -1), .006)
# ---------------------------------------------------------------------------------------------------------
def front():
    # peg rail with the jacket and the hat; the rucksack hangs behind the door
    p = piece("pegs", "Door", far=1); p.room = V(0, 0, 1); p.board((-1.465, 1.735, FRONT), (1, .004, 0), (0, 1, 0), .455, .078, .020, "rail", (0, .8), (0, 1), bevel=.004, edge="rail")
    for x in (-1.395, -1.235, -1.075): p.tube([V(x, 1.772, FRONT + .018), V(x, 1.778, FRONT + .055), V(x, 1.796, FRONT + .082)], .0085, "rail", 6, a=(.1, .3), taper=(1, .8))
    drape("coat", "Door", "coat", "coat", (2100, 640, 220), np.eye(3), (-1.302, 1.782, FRONT + .010), lambda q: np.c_[np.clip(np.abs(q[:, 0]) / .72, 0, 1), np.clip((q[:, 1] + .02) / .89, 0, 1)], shadow=True)
    lib("hat", "Door", "hat", "fishermans_hat", (760, 260, 90), (-1.145, 1.800, FRONT + .068), rotZ(-13) @ rotX(64) @ rotY(20), .92, None, (.5, .75, .5), far=1)
    pack("pack", V(1.195, 1.70, FRONT))                                            # the door and its frame (x -.95 to .95) stay free for the braces that can be bought
    p = piece("mat", "Door", far=1, angle=180); p.sheet(lambda u, v: (-1.36 + .60 * u + .02 * v, .0200 + .0055 * (1 - max(abs(2 * u - 1), abs(2 * v - 1)) ** 8) + .012 * max(0, u + v - 1.72) ** 1.2 * 3, -2.43 + .46 * v - .02 * u), 9, 7, "mat", (0, 1, 0))
def pack(name, at):
    """old canvas rucksack: `at` is the nail"""
    p = piece(name, "Door", far=1, shadow=True, angle=70); H, Wd, D = .44, .165, .088; o = at + V(0, -.115 - H, .004); r = rng(101); ph = r.uniform(0, 6.28, 6)
    def body(u, v):
        a = u * 2 * math.pi; e = .62; w = Wd * (.80 + .34 * math.sin(min(v * 1.25 + .14, 1) * math.pi * .5) - .30 * max(0, v - .74) / .26 * .9); d = D * (1.05 - .25 * v - .55 * max(0, v - .80) / .20); lump = 1 + .035 * math.sin(a * 3 + ph[0] + v * 5) + .03 * math.sin(v * 11 + ph[1] + a); c, s = math.cos(a), math.sin(a); return o + V(math.copysign(abs(c) ** e, c) * w * lump, H * v * (1 - .03 * math.cos(a * 2 + ph[2])) - .012 * (1 - v) * (1 - abs(c)), D * 1.0 + math.copysign(abs(s) ** e, s) * d * lump)
    nu, nv = T3(22, 12, 8), T3(12, 7, 4); P = [[body(i / nu, j / nv) for i in range(nu + 1)] for j in range(nv + 1)]; v, uv, t = [], [], []
    for j in range(nv + 1):
        for i in range(nu + 1): w = i / nu * 2; w = (w if w < 1 else 2 - w); v.append(P[j][i]); uv.append(cuv("pack", .03 + .94 * abs(((i / nu + .25) * 2) % 2 - 1), .34 + .62 * j / nv))
    for j in range(nv):
        for i in range(nu): q = j * (nu + 1) + i; b = q + nu + 1; t += [(q, b, q + 1), (q + 1, b, b + 1)]
    v = np.array(v); t = np.array(t); c = v.mean(0); n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); t = t if ((v[t].mean(1) - c) * n).sum() > 0 else t[:, [0, 2, 1]]; p.add(v, uv, t, None, "pack"); p.poly([P[0][i] for i in range(nu)][::-1], [cuv("pack", .2 + .6 * (i % 7) / 7, .4) for i in range(nu)], (0, -1, 0), cell="pack")
    # lid falls over the front
    fl = lambda u, v: o + V((u - .5) * 2 * (Wd * 1.02 + .012 * v) * (1 - .10 * (v > .93)), H * 1.0 + .012 - max(0, v - .42) * .40 - .010 * (2 * u - 1) ** 2, D * .28 + min(v, .42) / .42 * D * 1.72 + .016 * math.sin(min(v, 1) * 3) + .006 * math.sin(u * 9 + v * 4) - .03 * (2 * u - 1) ** 4); p.sheet(fl, 8, 9, "pack", (0, .5, 1), b=(.95, .36))
    for s in (-1, 1) if DET < 2 else (): pc = o + V(s * .078, .10, D * 1.98); p.sheet(lambda u, v: pc + V((u - .5) * .118 * (1 - .12 * v), (v - .5) * .150, .030 * math.sin(math.pi * u) ** .55 * (1 - .45 * v) + .002), 6, 5, "pack", (0, 0, 1), a=(.1, .55), b=(.42, .80))
    p = piece(name + "_straps", "Door", far=0, angle=70)
    if DET == 0:
        for s in (-1, 1): p.tube(curve([o + V(s * .050, H - .02, .012), o + V(s * .105, H - .06, -.0 + .012), o + V(s * .185, H * .55, .030), o + V(s * .150, .10, .024), o + V(s * .105, .03, .020)], 9), .0165, "strap", 4, flat=.18, scale=.5); p.tube([o + V(s * .078, .30, D * 2.25), o + V(s * .078, .20, D * 2.36), o + V(s * .078, .095, D * 2.32)], .010, "strap", 4, flat=.2, scale=.5); p.box(o + V(s * .078 - .013, .196, D * 2.36), o + V(s * .078 + .013, .218, D * 2.36 + .005), "iron", bevel=0)
        p.tube(curve([o + V(-.028, H - .01, .014), o + V(-.018, H + .070, .016), at + V(0, .004, .020), o + V(.018, H + .070, .016), o + V(.028, H - .01, .014)], 9), .009, "strap", 4, flat=.25, scale=.4); p.tube([at - V(0, 0, .02), at + V(0, .006, .035)], .0035, "iron", 5); nail(p, at + V(0, .006, .034), (0, .3, 1), .0075)
# ---------------------------------------------------------------------------------------------------------
def turned(name, group, at, prof, cell, seg, uvf, far=1, R=np.eye(3), **k): p = piece(name, group, far=far, **k); p.lathe(prof, seg, uvf, cell); p.move(R, at); return p
def plate(name, at, R=np.eye(3), k=1., group="Table"):
    rad = .118 * k; flat = lambda c: (lambda u, a, r, h: (.5 + r / rad * .5 * math.sin(2 * math.pi * a), .5 + r / rad * .5 * math.cos(2 * math.pi * a))); turned(name, group, at, [(rad, .0205), (rad * .93, .0185), (rad * .72, .0060), (rad * .62, .0035), (0, .0030)], "plate", 26, flat("plate"), R=R, angle=70); turned(name + "_u", group, at, [(0, 0), (rad * .62, .0005), (rad * .73, .0040), (rad * .94, .0165), (rad, .0205)], "plateback", 20, flat("plateback"), R=R, angle=70)
def mug(name, at, cell, turn=0., over=False):
    """enamelled steel, 8 cm high; it stands where the project had plain yellow cups"""
    if DET > 1: return
    p = piece(name, "Table", far=1, angle=50); disc = lambda q, a: (.89 + .105 * q * math.sin(2 * math.pi * a), .5 + .46 * q * math.cos(2 * math.pi * a))
    p.lathe([(0, .0016), (.0335, .0006)], 18, lambda k, a, r, h: disc(r / .0335 * .66, a), cell)
    p.lathe([(.0335, .0006), (.0372, .002), (.0392, .008), (.0402, .040), (.0410, .0752), (.0428, .0786), (.0430, .0806), (.0418, .0822), (.0402, .0814)], 18, lambda k, a, r, h: (a * .752, min(h / .0822, 1)), cell)
    p.lathe([(.0402, .0814), (.0392, .040), (.0378, .009), (.034, .0036), (0, .0030)], 18, lambda k, a, r, h: disc(1 - .26 * min(k / .65, 1) - .74 * max((k - .65) / .35, 0), a), cell)
    p.tube(curve([V(.0395, .0668, 0), V(.0530, .0690, 0), V(.0650, .0640, 0), V(.0695, .0520, 0), V(.0680, .0390, 0), V(.0610, .0265, 0), V(.0500, .0185, 0), V(.0390, .0172, 0)], 14), .0046, "mugh" + cell[-1], 6, flat=.42)
    p.move(rotY(turn) @ (rotX(180) if over else np.eye(3)), np.asarray(at, float) + V(0, .0822 if over else 0, 0))
TOP = .7245
def table():
    share("DH_STORM_LAMP_V01", (-1.80, 1.835, -.74), 25, "Hanging lamp", "Hanging lamp", far=2)
    p = piece("lamp_wire", "Lamp wire", far=1); hook = V(-1.80, 2.255, -.74); p.tube(sag(V(-1.80, 2.905, -2.14), V(-1.80, 2.905, 0), .62 * .30, 15), .0016, "iron", 4) if False else None
    for z in (-2.14, 0.): p.tube([V(-1.80, 2.965, z), V(-1.80, 2.965, z + .080 * (1 if z < -1 else -1)), V(-1.80, 2.885, z + .082 * (1 if z < -1 else -1)), hook], .0017, "iron", 4)
    p.tube(curve([hook, hook + V(0, -.015, .010), hook + V(0, -.032, 0), hook + V(0, -.020, -.010)], 7), .0022, "iron", 5)
    plate("plate1", V(-1.955, TOP, -.835)); plate("plate2", V(-2.335, TOP, -1.005), k=.94); lib("bowl", "Table", "bowl", "wooden_bowl_01", (520, 180, 70), (-2.335, TOP + .006, -1.005), rotY(35), .50, None, (.5, 0, .5), far=1)
    lib("spoon", "Table", "spoon", "wooden_spoon", (260, 90, 0), (-1.93, TOP + .012, -.830), rotY(62) @ rotX(4), .82, None, (.5, 0, .5), far=1)
    wrap = lambda u, a, r, h: (a, min(h / .305, 1)); turned("bottle", "Table", V(-2.395, TOP, -.485), [(0, .002), (.034, 0), (.0375, .006), (.0378, .15), (.036, .172), (.026, .200), (.0155, .222), (.0135, .235), (.0133, .283), (.0163, .285), (.0163, .297), (.0125, .300)], "bottle", 20, wrap, angle=50, shadow=True)
    p = piece("candle", "Table", far=1); at = V(-2.395, TOP + .295, -.485); p.lathe([(.0125, -.012), (.0190, -.004), (.0135, .006), (.0112, .010), (.0110, .046), (.0098, .051), (.0040, .0475), (0, .0475)], 12, lambda u, a, r, h: (a, u), "candle"); p.move(np.eye(3), at)
    if DET == 0: p = piece("wick", "Table", far=0); p.tube([at + V(0, .046, 0), at + V(.001, .054, .001), at + V(.004, .060, .002)], .0011, "iron", 4)
    mug("mug_a", (-2.0286, TOP, -.5262), "mug1", 205); mug("mug_b", (-1.6532, TOP, -.954), "mug0", 80); mug("mug_c", (-.5971, .5152, 2.1068), "mug0", 20, over=True); mug("mug_d", (-.5971, 1.2678, 2.1068), "mug1", 300)
    # what the collector left
    for i, (c, x, z, a) in enumerate((("note2", -1.255, -.905, 74), ("note1", -1.235, -.930, 97), ("note0", -1.265, -.885, 112))):
        if DET == 2 and i < 2: continue
        p = piece("demand%d" % i, "Table", far=2, angle=180); R_ = rotY(a); w, h = .145, .206; r = rng(110 + i); b = r.uniform(.3, 1, 3); p.sheet(lambda u, v: V(x, TOP + .0008 + .0011 * i, z) + R_ @ V((u - .5) * w, .0012 * math.sin(v * 9 + i) ** 2 + .020 * b[0] * max(0, u + v - 1.60) ** 1.5 * 2 + .016 * b[1] * max(0, 1 - u + (1 - v) - 1.65) ** 1.5 * 2, (v - .5) * h), 5, 6, c, (0, 1, 0))
    lib("specs", "Table", "specs", "round_spectacles", (420, 0, 0), (-1.285, TOP + .0045, -.84), rotY(205), 1., None, (.5, 0, .5), far=0)
def bunk():
    m = lambda x: np.abs((x + 1) % 2 - 1); drape("plaid", "Bunk", "bed", "bed", (2800, 760, 240), np.eye(3), (-.003, .004, 0), lambda q: np.c_[m(q[:, 0] * 1.34 / .67), m(q[:, 1] * 1.22 / .52)], shadow=True)
    lib("suitcase", "Bunk", "suitcase", "vintage_suitcase", (1500, 460, 120), (2.36, .0195, 1.27), rotY(94) @ rotX(90), .82, ("vintage_suitcase_01_bottom", "vintage_suitcase_01_clasp", "vintage_suitcase_01_handle", "vintage_suitcase_01_top"), (.5, 0, .5))
    lib("clock", "Bunk", "clock", "alarm_clock_01", (900, 260, 0), (1.505, .5095, 2.125), rotY(196), .95, None, (.5, 0, .5), only=lambda n: "glass" not in n.lower(), far=1)
    r = rng(121); p = piece("candle_night", "Bunk", far=1); p.lathe([(0, .001), (.032, 0), (.036, .010), (.0355, .012), (.030, .003), (.0115, .004), (.0113, .034), (.009, .037), (.003, .035), (0, .035)], 14, lambda u, a, r_, h: (a, u), "wax"); p.move(np.eye(3), V(1.925, .5095, 1.80))
def bench():
    lib("boot_r", "Door", "boots", "rubber_boots", (820, 260, 90), (1.33, .0195, -2.285), rotY(8), 1., ("rubber_boots_dirt_r", "rubber_boots_dirty_r"), (.5, 0, .5)); lib("boot_l", "Door", "boots", "rubber_boots", (820, 260, 90), (1.60, .0195, -2.215), rotY(38) @ rotZ(88), 1., ("rubber_boots_dirty_l", "rubber_boots_dirt_l"), (.5, 0, .5))
    p = piece("twineball", "Bench", far=0, angle=80); r = rng(131); c = V(2.86, .8685 + .036, -.62); n = T3(120, 0, 0)
    if n: q = []; [q.append(c + rotY(i * 9.2) @ rotX(i * 3.1 + 20 * math.sin(i * .05)) @ V(.036 * math.cos(i * .52), .036 * math.sin(i * .52), 0)) for i in range(n)]; p.tube(q, .0036, "twine", 4, scale=.7, caps=False)
    lib("jug", "Bench", "jug", "metal_jug", (900, 300, 100), (1.115, 1.7215, 2.17), rotY(215), .86, None, (.5, 0, .5), far=1)
def cabinet():
    # cloth under the receiver, its point hangs over the edge
    if DET < 2:
        p = piece("napkin", "Cabinet", far=1, angle=180); Y0, ZF = 1.7215, 1.861
        def f(u, v):
            x = .72 + (u - .5) * .50 + .01 * math.sin(v * 5); z = 2.31 - v * .60; over = max(0, ZF - z); y = Y0 + .0016 + .0008 * math.sin(u * 17) * math.sin(v * 13); return (x, y - over + .0 * over, ZF - .0045 - .010 * abs(math.sin(u * 8)) * min(over * 8, 1)) if over > 0 else (x, y, z)
        p.sheet(f, 12, 18, "towel", (0, 1, -.5), a=(0, 1), b=(.72, .02))
def ceiling():
    r = rng(141)
    for i, (c, a, b, k) in enumerate((((3.10, 3.10, 2.44), (-.55, 0, 0), (0, -.02, -.60), "web0"), ((-3.10, 2.98, -2.44), (.50, 0, .04), (0, .03, .55), "web1"), ((-3.10, 3.05, 2.43), (.42, 0, 0), (0, -.45, -.03), "web0"), ((3.09, 1.01, 2.43), (-.26, .0, 0), (0, .02, -.24), "web1"), ((3.10, 2.30, -2.44), (-.38, .02, .02), (-.01, .40, .10), "web0"), ((-.30, 2.89, 2.18), (.34, 0, 0), (0, -.02, .25), "web1"))):
        if DET: continue
        p = piece("web%d" % i, "Webs", far=0); c, a, b = V(*c), V(*a), V(*b); P = [c, c + a, c + a + b, c + b]; n = np.cross(a, b); q = [cuv(k, x, y) for x, y in ((0, 0), (1, 0), (1, 1), (0, 1))]; p.poly(P, q, n, cell=k); p.poly([x + unit(n) * -.0008 for x in P], q, -n, cell=k)
RUGS = ((V(-.345, 0, -.83), 1.5, 0), (V(.395, 0, -.79), -2.6, 1))
def floor():
    m = lambda x: abs((x + 1) % 2 - 1)
    for n, (c, yaw, flip) in enumerate(RUGS):
        R_ = rotY(yaw); W_, L_ = .735, 2.10; r = rng(151 + n); ph = r.uniform(0, 6.28, 6)
        def f(u, v):
            q = c + R_ @ V((u - .5) * W_ * (1 - .010 * math.sin(v * 17 + ph[0])), 0, (v - .5) * L_); d = max(-.592 - q[0], q[0] - .684, -1.745 - q[2], q[2] - .107); on = min(max(1 - d / .05, 0), 1); on = on * on * (3 - 2 * on); e = min(u, 1 - u) * W_; rim = min(e / .010, 1); w = .0115 * max(0, math.sin((v - .62) * 34 + ph[1] + u * 1.4)) ** 3 * math.exp(-((v - .62 - .08 * n) / .10) ** 2) * (.4 + .6 * math.sin(u * 2.6 + .3)); lap = .006 * (n == 1) * min(max((q[0] * -1 + .055) / .03, 0), 1); fold = .05 * max(0, (v if n else 1 - v) + (u if n else 1 - u) - 1.86) ** 1.3 * 6
            return V(q[0], .0195 + .0130 * on + (.0065 + .0012 * math.sin(v * 41 + ph[2])) * math.sqrt(rim) + w + lap + fold, q[2])
        nu, nv = (8, 34); p = piece("rug%d" % n, "Rugs", angle=180); k = (1, .6, .35)[DET]; nu, nv = max(3, int(nu * k)), max(6, int(nv * k)); us = np.r_[0, .014, np.linspace(.06, .94, nu - 1), .986, 1]; v, uv, t = [], [], []
        vs = np.unique(np.r_[np.linspace(0, 1, nv + 1), .5])
        for b in vs:
            for a in us: v.append(f(a, b)); s = m(b * 2) if not flip else 1 - m(b * 2); uv.append(cuv("rug", s * .97 + .015, a if not flip else 1 - a))
        nn = len(us)
        for j in range(len(vs) - 1):
            for i in range(nn - 1): q = j * nn + i; b = q + nn; t += [(q, b, q + 1), (q + 1, b, b + 1)]
        p.add(v, uv, t, None, "rug")
        if DET == 0:
            p = piece("fringe%d" % n, "Rugs", far=0, angle=180)
            for e, s in ((0, -1), (1, 1)): p.sheet(lambda u, v: V(*f(u, e)) + R_ @ V(.004 * math.sin(u * 40), -.0045 - .0012 * v, s * .058 * (1 - v)), 8, 1, "fringe", (0, 1, 0), a=(0, 1), b=(0, 1))
    lib("stool", "Room", "stool", "wooden_stool_02", (900, 320, 110), (-2.33, .0225, .58), rotY(24), 1.1, None, (.5, 0, .5), shadow=False)
# ---------------------------------------------------------------------------------------------------------
def grime():
    if DET == 2: return
    inside = lambda c: (np.abs(c[:, 0]) < 3.2) & (np.abs(c[:, 2]) < 2.56)
    rear = Skin().base(("Wall_Back",), lambda c, n: (n[:, 2] < -.6) & (c[:, 2] > 2.40) & (c[:, 2] < 2.50)); left = Skin().base(("SideBay",), lambda c, n: (n[:, 0] > .6) & (c[:, 0] > -3.16) & (c[:, 0] < -3.0)); right = Skin().base(("SideBay",), lambda c, n: (n[:, 0] < -.6) & (c[:, 0] < 3.16) & (c[:, 0] > 3.0)); fr = Skin().base(("FrontBay", "Front_Header"), lambda c, n: (n[:, 2] > .6) & (c[:, 2] > -2.52) & (c[:, 2] < -2.36)); fl = Skin().base(("Floor_Visual",), lambda c, n: (n[:, 1] > .8) & (c[:, 1] > .012)); roof = Skin().base(("RoofSlope",), lambda c, n: (n[:, 1] < -.3) & inside(c))
    own = {p.name: p for p in PIECES}; walls_, floor_ = rear.all(), fl.all(); g = lambda n, far=1: piece(n, "Grime", far=far)
    p = g("whitewash"); W_, H_ = 2.165, 2.098
    decal(p, walls_, "white0", plane((-1.228, 1.030, 0), (1, 0, 0), (0, 1, 0), W_, H_), .0014); decal(p, walls_, "white1", plane((-1.228 + W_, 1.030, 0), (1, 0, 0), (0, 1, 0), W_, H_), .0014)
    p = g("soot"); decal(p, walls_, "soot", plane((-2.44, 1.12, 0), (1, 0, 0), (0, 1, 0), 1.32, 2.01), .0021); up = roof.all(); q = np.array([t for t in up[0]]); decal(p, up, "sootring", plane((-2.42, 0, .84), (1, 0, 0), (0, 0, 1), 1.28, 1.28), .003, (0, -1, 0), least=.1)
    if DET: return
    lw, rw, fw = left.all(), right.all(), fr.all(); wr = Skin().piece(own["wain_right"], lambda c, n: n[:, 0] < -.9).all(); wb = Skin().piece(own["wain_rear"], lambda c, n: n[:, 2] < -.9).all(); cs = Skin().piece(own["casing"], lambda c, n: n[:, 2] > .8) if False else None
    p = g("hands", 0); decal(p, fw, "hand0", plane((-.79, .84, 0), (-1, 0, 0), (0, 1, 0), .62, .60), .0016, (0, 0, 1)); decal(p, fw, "hand1", plane((1.42, .86, 0), (-1, 0, 0), (0, 1, 0), .62, .62), .0016, (0, 0, 1)); decal(p, wr, "hand1", plane((0, .60, .40), (0, 0, -1), (0, 1, 0), .60, .42), .0012, (-1, 0, 0)); decal(p, wb, "hand0", plane((1.42, .55, 0), (1, 0, 0), (0, 1, 0), .56, .44), .0012, (0, 0, -1))
    p = g("streaks", 0); decal(p, wr, "streak", plane((0, .40, .30), (0, 0, -1), (0, 1, 0), .34, .60), .0012, (-1, 0, 0)); decal(p, lw, "streak", plane((0, .45, -.42), (0, 0, 1), (0, 1, 0), .36, .74), .0016, (1, 0, 0)); decal(p, lw, "streak", plane((0, 1.95, 1.95), (0, 0, 1), (0, 1, 0), .46, 1.0), .0016, (1, 0, 0)); decal(p, rw, "streak", plane((0, 1.75, -1.95), (0, 0, -1), (0, 1, 0), .46, 1.2), .0016, (-1, 0, 0)); decal(p, rw, "streak", plane((0, 1.95, 2.40), (0, 0, -1), (0, 1, 0), .50, 1.0), .0016, (-1, 0, 0))
    p = g("ghost", 0); decal(p, rw, "ghost", plane((0, 1.80, -.86), (0, 0, -1), (0, 1, 0), .40, .51), .0017, (-1, 0, 0)); decal(p, walls_, "ghost", plane((2.62, 1.93, 0), (1, 0, 0), (0, 1, 0), .24, .306), .0026) if False else None
    # floor: wear first, dirt over it, shade last
    p = g("wear", 0)
    decal(p, floor_, "path", plane((1.05, 0, .55), (-1, 0, 0), (0, 0, 1), 2.6, 1.05), .0009, (0, 1, 0))
    decal(p, floor_, "path", plane((-.42, 0, -2.40), (0, 0, 1), (1, 0, 0), 3.3, .98), .0011, (0, 1, 0)); decal(p, floor_, "path", plane((1.10, 0, -2.45), (-1, 0, 0), (0, 0, 1), 2.2, .84), .0011, (0, 1, 0))
    decal(p, floor_, "path", plane((2.12, 0, -1.86), (-1, 0, 0), (0, 0, 1), 1.75, 1.10), .0010, (0, 1, 0)); decal(p, floor_, "path", plane((1.96, 0, -1.05), (0, 0, 1), (-1, 0, 0), 2.7, .92), .0008, (0, 1, 0))      # to the workbench and along the bunk
    p = g("shade", 0); S1 = lambda o, u, v, w, h: decal(p, floor_, "shade", plane(o, u, v, w, h), .0016, (0, 1, 0))
    for a, b in ((-1.24, .95), (.8, 3.1)): S1((a, 0, 2.436), (1, 0, 0), (0, 0, -1), b - a, .34)
    for a, b in ((-2.45, .1), (-.1, 2.45)): S1((3.09, 0, a), (0, 0, 1), (-1, 0, 0), b - a, .32); S1((-3.10, 0, a), (0, 0, 1), (1, 0, 0), b - a, .32)
    S1((-3.1, 0, -2.45), (1, 0, 0), (0, 0, 1), 2.3, .30); S1((.8, 0, -2.45), (1, 0, 0), (0, 0, 1), 2.3, .30); S1((-.86, 0, 2.03), (1, 0, 0), (0, 0, -1), 1.16, .18); S1((.33, 0, 1.87), (1, 0, 0), (0, 0, -1), 1.07, .20); S1((1.38, 0, 1.745), (1, 0, 0), (0, 0, -1), .65, .16); S1((2.06, 0, .32), (0, 0, 1), (-1, 0, 0), 1.9, .22)
    B1 = lambda x, z, w, d: decal(p, floor_, "blob", plane((x - w / 2, 0, z - d / 2), (1, 0, 0), (0, 0, 1), w, d), .0018, (0, 1, 0)); B1(-1.80, -.74, 1.75, 1.05); B1(2.50, 1.26, 1.15, 2.1); B1(2.60, -1.26, 1.15, 2.0); B1(-1.90, .12, .62, .62); B1(-1.57, -1.42, .62, .62); B1(-2.70, 1.60, .80, 1.15); B1(-2.83, .63, .72, 1.0); B1(-2.33, .58, .46, .38); B1(1.42, -.62, 1.75, 1.35); B1(1.90, -1.98, .62, .50); B1(BASKET[0], BASKET[1], .52, .46); B1(1.45, -2.25, .72, .34)
    # table top: rings and knife marks on the real boards
    top = Skin().base(("TrestleTable",), lambda c, n: (n[:, 1] > .9) & (c[:, 1] > .70)).all(); p = g("marks", 0); decal(p, top, "rings", plane((-1.66, 0, -.90), (1, 0, 0), (0, 0, 1), .30, .30), .0008, (0, 1, 0)); decal(p, top, "rings", plane((-2.02, 0, -.40), (0, 0, -1), (1, 0, 0), .26, .26), .0008, (0, 1, 0)); decal(p, top, "cuts", plane((-2.24, 0, -.98), (1, 0, 0), (0, 0, 1), .42, .36), .0007, (0, 1, 0)); decal(p, top, "cuts", plane((-1.34, 0, -.62), (0, 0, 1), (-1, 0, 0), .34, .30), .0007, (0, 1, 0)); decal(p, top, "blob", plane((-1.99, 0, -.965), (1, 0, 0), (0, 0, 1), .30, .30), .0006, (0, 1, 0)) if False else None
    # oakum pressed into the joints between the boards of the side walls
    p = piece("oakum", "Paper", far=0, angle=180); r = rng(161)
    for i, (sd, z0, z1, y0) in enumerate(((-1, -2.35, -1.55, 2.42), (-1, -1.25, -.72, 2.05), (-1, 1.0, 1.62, .78), (1, .80, 1.55, 2.02), (1, 1.72, 2.36, 2.55), (1, -1.55, -.80, 2.42), (1, -.45, .52, 2.70))):
        y = seams_y(sd, y0); a = r.uniform(0, .4); L = z1 - z0; p.sheet(lambda u, v: (sd * 3.1005 - sd * (.003 + .009 * math.sin(math.pi * v)), y + (v - .5) * (.030 + .010 * math.sin(u * 5 + i)) + .0025 * math.sin(u * 9 + i), z0 + u * L), 7, 2, "tuft0", (-sd, 0, 0), a=(a, a + L / 1.7), b=(.12, .88))
_seams = {}
def seams_y(s, want):
    """height of the joint of the side wall that lies nearest to `want`"""
    if s not in _seams:
        t, n = Skin().base(("SideBay",), lambda c, n: (n[:, 0] * -s > .6) & (np.abs(c[:, 0]) > 3.0) & (np.abs(c[:, 0]) < 3.16)).all(); y = np.unique(np.round(t[:, :, 1].ravel(), 3)); _seams[s] = y[(y > .2) & (y < 2.95)]
    y = _seams[s]; return float(y[np.abs(y - want).argmin()])
