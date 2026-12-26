"""DH_BEAR_TRAP_V01: long spring jaw trap, 0.42 m across the open jaws. Children Open and Shut are two complete looks,
Folded (jaws shut, springs swung in, chain laid over) is the thing in the hand. All three share one picture."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

HINGE, RX, RY = .031, .196, .204


def ring(phi, k=1.0): c, s_ = cos(phi), sin(phi); return V((k * RX * math.copysign(abs(c) ** .88, c), k * RY * abs(s_) ** .88, 0))


def jaw(p, spin, close):
    """one half ring with teeth, both jaws are the same piece turned by 180 degrees"""
    with p.at((0, 0, HINGE), (0, 0, spin)), p.at((.0045, .0078 if close else 0, 0), (close, 0, 0)):
        n = p.q(16, 9, 5); path = [ring(pi * i / n) for i in range(n + 1)]
        sweep(p, "jaw", path, p.q(rect(.0190, .0105, .0026), rect(.0190, .0105), round_(.012, 3)), "steel", up=(0, 0, 1), share="jaw", caps=(0, 0))
        count = 8 if p.lod < 2 else 4
        for i in range(count):
            phi = pi * (i + (.30 if p.lod < 2 else .5)) / (count - .15); a, b = ring(phi - .02), ring(phi + .02); d = (b - a).normalized()
            q = ring(phi, .982); r = random.Random(seed(f"tooth{i}{spin}")); k = r.uniform(.86, 1.06) * p.q(1, 1, 1.7)
            w, e, h, lean = .0122 * p.q(1, 1, 1.3), .0058, .0400 * k, .0135
            v = [(-w, -e, 0), (w, -e, 0), (w, e, 0), (-w, e, 0)]; tip = [(-w * .16, -e * .3 + lean, h), (w * .16, -e * .3 + lean, h), (w * .16, e * .3 + lean, h), (-w * .16, e * .3 + lean, h)]
            with p.at((q.x, q.y, .0035), (0, 0, math.degrees(math.atan2(d.y, d.x)))):
                if p.lod == 0: solid(p, "tooth", v + tip, [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 6, 7]], "steel", share="tooth", smooth=20, dens=1.5, aux=[0] * 4 + [1] * 4, flat=50)
                else: solid(p, "tooth", v + [(0, lean, h)], [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]], "steel", share="tooth", smooth=20, dens=1.5, aux=[0] * 4 + [1])
        if p.lod == 0:
            for x in (-1, 1): lathe(p, "eye", [(0, -.0054), (.0138, -.0054), (.0138, .0054), (0, .0054)], 9, "steel", (x * RX, 0, 0), (0, 90, 0), share="eye")


def spring(p, spin, top, swing=0):
    """a leaf bent back on itself, its eyes run on the post. top: height of the upper eye"""
    with p.at((0, 0, 0), (0, 0, spin)), p.at((.205, 0, 0), (0, 0, swing)):
        L, r, n = .128, .0115, p.q(7, 3, 1); z0 = .0085; free = top > .04
        low = [(.012, 0, .0095), (.066, 0, .0075), (L, 0, z0 - .001)] if p.lod < 2 else [(.012, 0, .009), (L, 0, z0)]
        bow = [(L + r * sin(pi * (i + .5) / n), 0, z0 - .001 + r - r * cos(pi * (i + .5) / n)) for i in range(n)]
        hi_ = ([(L, 0, z0 + 2 * r), (.098, 0, .041), (.055, 0, .061), (.012, 0, top)] if free else [(L - .002, 0, z0 + 2 * r - .002), (.066, 0, .0255), (.012, 0, top)])
        if p.lod == 2: hi_ = [hi_[0], hi_[-1]]
        path = low + bow + hi_; m = len(path)
        sweep(p, "leaf", path, p.q(rect(.0056, .0290, .0013), rect(.0056, .0290), rect(.007, .0290)), "steel", up=(0, 1, 0), share="leaf",
              scale=[(1, .74 + .30 * sin(pi * i / (m - 1))) for i in range(m)], caps=(0, 0))
        if p.lod < 2:
            o = [(.0205, .011), (.0140, .0178), (-.0140, .0178), (-.0205, .011), (-.0205, -.011), (-.0140, -.0178), (.0140, -.0178), (.0205, -.011)] if p.lod == 0 else [(.0205, .0178), (-.0205, .0178), (-.0205, -.0178), (.0205, -.0178)]
            for name, z in (("collar low", .0095), ("collar top", top)):
                sweep(p, name, [(x - .002, y, z) for x, y in o], p.q(rect(.0052, .0088, .0011), rect(.0052, .0088)), "steel", up=(0, 0, 1), closed=True, share="collar")


def chain(p, pts, ring_at, ring_rot, z=.0105):
    pts = [V(q) if len(q) == 3 else V((*q, z)) for q in pts]; L = [0]
    for a, b in zip(pts, pts[1:]): L.append(L[-1] + (b - a).length)
    def on(u):
        for i in range(len(pts) - 1):
            if u <= L[i + 1] or i == len(pts) - 2: return pts[i].lerp(pts[i + 1], (u - L[i]) / (L[i + 1] - L[i]))
    if p.lod == 2: sweep(p, "links", pts[::3] + [V(ring_at)], round_(.007, 3), "steel", up=(0, 0, 1), share="link", caps=(0, 0)); return
    n = int(L[-1] / .0288)
    for i in range(n):
        u = (i + .5) * L[-1] / n; d = (on(u + .008) - on(max(0, u - .008))).normalized(); r = random.Random(seed(f"link{i}"))
        link(p, f"link{i}", on(u), ((52 if i % 2 else -38) + r.uniform(-9, 9), -math.degrees(math.asin(max(-1, min(1, d.z)))), math.degrees(math.atan2(d.y, d.x)) + r.uniform(-7, 7)), mat="steel")
    with p.at(ring_at, ring_rot):
        k = p.q(14, 7); sweep(p, "big ring", [(.0275 * cos(tau * i / k), .0275 * sin(tau * i / k), 0) for i in range(k)], round_(.0046, p.q(6, 3)), "steel", up=(0, 0, 1), closed=True, share="big ring", smooth=80)


def frame(p, turned=0, dog="set", pan=0):
    P = [(-.213, 0, .052), (-.213, 0, .017), (-.2115, 0, .0085), (-.2065, 0, .0042), (-.199, 0, .003)]
    if p.lod: P = [P[0], (-.213, 0, .006), (-.205, 0, .003)]
    P = P + [(-x, y, z) for x, y, z in P[::-1]]
    sweep(p, "base", P, p.q(rect(.0056, .034, .0013), rect(.0056, .034)), "steel", up=(0, 1, 0))
    if p.lod == 0:
        for x in (-1, 1): lathe(p, "pin", [(.0046, -.021), (.0046, .009), (.0088, .009), (.0080, .0128), (0, .0140)], 7, "steel", (x * .206, 0, HINGE), (0, 90 * x, 0), share="pin")
    with p.at((0, 0, 0), (0, 0, turned)):
        c = [(0, -.088, .008), (0, .219, .008), (0, .2275, .0105), (0, .2335, .0165), (0, .2355, .049)] if p.lod == 0 else [(0, -.088, .008), (0, .233, .008), (0, .2355, .049)]
        sweep(p, "cross", c, p.q(rect(.0052, .028, .0012), rect(.0052, .028)), "steel", up=(1, 0, 0))
        if p.lod < 2: lathe(p, "rivet", [(.0085, .0), (.0078, .003), (0, .0048)], p.q(7, 5), "steel", (0, -.062, .0105), share="rivet", smooth=80)
        if p.lod < 2:
            D = {"set": [(.236, .0475), (.205, .0482), (.140, .0455), (.075, .0425), (.0435, .0400)], "off": [(.236, .0485), (.262, .0535), (.312, .034), (.365, .0125), (.405, .0045)], "up": [(.236, .048), (.214, .0535), (.150, .0535), (.085, .0525), (.045, .0515)]}[dog]
            if p.lod: D = [D[0], D[2], D[4]]
            sweep(p, "dog", [(0, y, z) for y, z in D], p.q(rect(.0042, .0125, .001), rect(.0042, .0125)), "steel", up=(1, 0, 0), share="dog", scale=[(1, 1.15 - .45 * i / (len(D) - 1)) for i in range(len(D))])
            if p.lod == 0: lathe(p, "dog pin", [(0, -.016), (.0052, -.016), (.0052, .016), (0, .016)], 7, "steel", (0, .2365, .0485), (0, 90, 0), share="dog pin")
        with p.at((0, 0, .0305), (pan, 0, 0)), p.at((0, 0, -.0305)):
            prof = p.q([(0, .0295), (.040, .0305), (.0485, .0335), (.0515, .0365), (.0505, .0388), (.0465, .0394), (.040, .0378), (.018, .0368), (0, .0366)], [(0, .0300), (.0505, .0350), (.0495, .0394), (0, .0368)], [(.050, .036), (0, .038)])
            lathe(p, "pan", prof, p.q(18, 9, 6), "steel", share="pan")
            if p.lod == 0: box(p, "pan foot", (.018, .011, .024), (0, 0, .0195), mat="steel", c=.0015, skip="z- z+")


def litter(p, rows):
    """birch leaves that fell on it"""
    if p.lod == 2: return
    for i, (x, y, z, a, k, tip) in enumerate(rows):
        with p.at((x, y, z), (tip, -tip * .6, a), k):
            v = [(-.021, 0, .001), (-.008, -.0125, .0035), (.008, -.0105, .003), (.024, 0, .0), (.008, .0105, .003), (-.008, .0125, .0035), (0, 0, .0005)]
            f = [[0, 1, 6], [1, 2, 6], [2, 3, 6], [3, 4, 6], [4, 5, 6], [5, 0, 6]] if p.lod == 0 else [[0, 1, 3], [0, 3, 5]]
            solid(p, "litter", v, f, "litter", share="litter", smooth=80, flat=80)


def grass(p, rows):
    if p.lod == 2: return
    for i, (a, b, h, w) in enumerate(rows):
        a, b = V((*a, .001)), V((*b, .004)); m = a.lerp(b, .45) + V((0, 0, h)); n = p.q(5, 3); path = []
        for k in range(n): t = k / (n - 1); path.append(a * (1 - t) ** 2 + m * 2 * t * (1 - t) + b * t * t)
        sweep(p, f"blade{i}", path, [(w, -.0002), (0, w * .28), (-w, -.0002)], "grass", scale=[.7, 1.0, .90, .60, .12] if n == 5 else [.8, .9, .12], caps=(0, 0), smooth=30, aux=lambda t: t, dens=1.2)


def clods(p):
    for i, (x, y, a, b, h, r) in enumerate(((.032, .030, .024, .017, .011, 20), (-.038, -.022, .030, .016, .009, 60), (.012, .112, .017, .020, .009, 5), (-.150, .012, .024, .017, .009, 80), (.166, -.014, .021, .014, .008, 10), (-.008, -.094, .024, .016, .008, 35))):
        clod(p, f"clod{i}", (x, y, .0015), (a, b, h), "soil", r)


GROUND = [(-.352, .002), (-.384, -.020), (-.402, -.060), (-.392, -.106), (-.352, -.137), (-.300, -.146), (-.258, -.170)]


def build(p):
    with p.group("Open"):
        frame(p); jaw(p, 0, 0); jaw(p, 180, 0); spring(p, 0, .0190, 9); spring(p, 180, .0190, -7); clods(p)
        chain(p, GROUND, (-.232, -.192, .007), (6, -4, 30))
        grass(p, [((.115, .250), (.020, .095), .100, .0046), ((.128, .238), (.085, .070), .082, .0038), ((-.215, -.110), (-.050, -.070), .092, .0045), ((-.225, -.090), (-.090, -.005), .078, .0036), ((.060, -.262), (.095, -.100), .086, .0042), ((.048, -.255), (.000, -.125), .070, .0034)])
        litter(p, [(.016, .010, .0385, 25, 1, 3), (-.105, .004, .0062, 160, .85, -4), (.096, -.128, .002, 70, 1, 5), (-.090, .130, .002, -35, .9, 4)])
    with p.group("Shut", ghost=True):
        frame(p, dog="off", pan=-13); jaw(p, 0, 87); jaw(p, 180, 87); spring(p, 0, .0800, 9); spring(p, 180, .0800, -7); clods(p)
        chain(p, GROUND, (-.232, -.192, .007), (6, -4, 30))
        grass(p, [((.115, .250), (.020, .095), .060, .0046), ((.128, .238), (.085, .070), .052, .0038), ((-.215, -.110), (-.050, -.070), .062, .0045), ((-.225, -.090), (-.090, -.005), .048, .0036), ((.060, -.262), (.095, -.100), .056, .0042), ((.048, -.255), (.000, -.125), .040, .0034)])
        litter(p, [(.040, .052, .0095, 25, 1, 9), (-.105, .004, .0062, 160, .85, -4), (.096, -.128, .002, 70, 1, 5), (-.090, .130, .002, -35, .9, 4)])
    with p.group("Folded", ghost=True):
        frame(p, turned=-90, dog="up", pan=0); jaw(p, 0, 90); jaw(p, 180, 90); spring(p, 0, .0190, 166); spring(p, 180, .0190, 166)
        y = -.0245
        chain(p, [(-.085, -.040, .030), (-.110, -.034, .058), (-.125, y, .090), (-.110, y, .122), (-.075, y, .140), (-.030, y, .136), (.010, y, .118), (.050, y, .108), (.088, y, .116)], (.112, y - .002, .140), (84, 0, 8))


def skin(t):
    """dark forged iron: brown rust where water stands (corners, joints, pits), bright where it rubs (hinge) and bites (teeth)"""
    P, L = t.pos, t.loc; big, mid, fine, grain = t.noise(P, 13, 4), t.noise(L, 52, 5), t.noise(L, 210, 4), t.noise(L, 620, 2); cav, ed = t.cavity(.018), t.edge(.0042); pock = t.cells(L, 240)
    c = t.mix(mid, hx("#302F2D"), hx("#4E4C48")); c = t.mix(t.step(fine, .50, .70) * .45, c, hx("#625F59"))
    pits = t.step(pock, .26, .08) * t.step(big * .8 + mid * .6, .60, .78); r = (t.step(cav * .80 + mid * .62 + big * .52 + fine * .16, .67, .84) + pits * .9).sat()
    rc = t.mix(t.step(fine * .6 + mid * .5, .44, .68), hx("#38231A"), hx("#66412C")); rc = t.mix(t.step(grain * .5 + fine * .6, .54, .68) * .55, rc, hx("#855C41"))
    c = t.mix(t.step(big * .7 + mid * .5, .50, .76) * .45, c, hx("#4E3A2C")); c = t.mix(r * .94, c, rc)
    x, y, z = t.xyz(P); dx = x.abs() - .200; dz = z - HINGE; hinge = t.step((dx * dx + y * y + dz * dz) ** .5, .022, .040, 1.0, 0.0)
    rub = t.step(ed + mid * .45 + hinge * .42, .42, .74) * t.lerp(hinge, .40, .95); tip = t.step(t.aux + (mid - .5) * .5, .26, .66); w = (rub * t.step(cav, .75, .30)).hi(tip * .95)
    c = t.mix(w, c, t.mix(grain, hx("#9A9C98"), hx("#CDCFCA"))); metal = t.lerp(w, t.lerp(r, .80, .06), 1.0); rough = t.lerp(w, t.lerp(r, t.lerp(mid, .42, .62), .88), .27)
    k = Skin(color=c, metal=metal, rough=rough, h=t.cells(L, 60, "SMOOTH_F1") * .0016 + mid * .0004 - pits * .0005 + r * fine * .0005, bev=.0016)
    return dirt(t, k, .44, .08, 0.0, .020)


p = Prop("DH_BEAR_TRAP_V01"); p.mats = dict(steel=skin, soil=soil_skin, grass=grass_skin, litter=plain("#8A6A34", 0, .7, .4, .0006, .0006, 60)); p.ground = 0
SHOTS = {"near day": dict(eye=(.42, -.62, .62), at=(0, 0, .02), fov=42, show=["Open"]), "top day": dict(eye=(.02, -.30, 1.25), at=(-.03, 0, 0), fov=36, show=["Open"]),
         "near torch": dict(eye=(.30, -.95, 1.0), at=(0, 0, .03), fov=40, light="torch", show=["Open"]), "5m torch": dict(eye=(.6, -4.9, 1.62), at=(0, 0, .1), fov=22, light="torch", show=["Open"]),
         "shut day": dict(eye=(.55, -.72, .42), at=(0, 0, .09), fov=42, show=["Shut"]), "folded day": dict(eye=(.10, -.80, .30), at=(0, 0, .1), fov=36, show=["Folded"]),
         "tier1": dict(eye=(.42, -.62, .62), at=(0, 0, .02), fov=42, show=["Open"], lod=1), "tier2": dict(eye=(.42, -.62, .62), at=(0, 0, .02), fov=42, show=["Open"], lod=2), "5m day": dict(eye=(.6, -4.9, 1.62), at=(0, 0, .1), fov=22, show=["Open"])}
run(p, build, "BearTrap", SHOTS)
