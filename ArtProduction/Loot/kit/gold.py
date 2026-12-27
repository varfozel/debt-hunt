"""DH_LOOT_GOLD_BAR_V01: a cast bar, 262 x 117 x 71 mm. The metal sank while it cooled: a hollow with rings on the top; there it was struck with a mark,
the fineness and a number. One corner fell on stone."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
A, B, C = .1310, .0585, .0115; ZB, ZT, TILT = -.0355, .0350, .262          # half length, half width, round of the standing edges, bottom, top, how far the sides lean in
W_ = lambda a, k: sin(a * k + k * k * 1.7)


def outline(nc, nl, ns):
    """points round the bar as (corner or side point, direction): the same order for every height"""
    out = []
    for q, (sx, sy, a0) in enumerate(((1, -1, -90), (1, 1, 0), (-1, 1, 90), (-1, -1, 180))):
        for i in range(nc + 1): out.append(("c", sx, sy, radians(a0 + 90 * i / nc), q, i / nc))
        n = ns if q % 2 == 0 else nl; nx, ny, _ = ((1, 1, 0), (-1, 1, 0), (-1, -1, 0), (1, -1, 0))[q]
        for i in range(1, n + 1): out.append(("s", (sx, sy), (nx, ny), i / (n + 1), q, 0))
    return out


def spot_(o, inset, c):
    """where a point of the outline lies when everything is pulled in by inset"""
    a, b = A - inset, B - inset; c = max(.0005, c)
    if o[0] == "c": _, sx, sy, w, _, _ = o; return V((sx * (a - c) + c * cos(w), sy * (b - c) + c * sin(w)))
    _, (sx, sy), (nx, ny), f, q, _ = o; d = [V((c, 0)), V((0, c)), V((-c, 0)), V((0, -c))][q]
    return V((sx * (a - c), sy * (b - c))).lerp(V((nx * (a - c), ny * (b - c))), f) + d


def build(p):
    nc, nl, ns = ((4, 9, 4), (2, 2, 1), (1, 0, 0))[p.lod]; o = outline(nc, nl, ns); n = len(o); lean = lambda z: (z - ZB) * TILT; T0 = lean(ZT)
    # (pulled in, height, round of the corner, how far inside the rim)
    L = [(.0046, ZB, .0080, -1), (.0016, ZB + .0011, .0105, -1), (.0004, ZB + .0038, .0115, -1), (lean(-.012) - .0004, -.012, .0115, -1), (lean(.010) - .0005, .010, .0112, -1), (lean(.0255), .0255, .0108, -1), (lean(.0310) + .0006, .0316, .0104, -.0006), (T0 + .0012, .0341, .0094, 0), (T0 + .0034, .0352, .0080, .0022), (T0 + .0058, .0350, .0066, .0046),
         (T0 + .0092, .0338, .0050, .0080), (T0 + .0140, .0326, .0036, .0128), (T0 + .0205, .0318, .0024, .0193), (T0 + .0285, .0314, .0014, .0273), (T0 + .0348, .0313, .0012, .0336), (T0 + .0389, .0313, .0006, .0377)] if p.lod == 0 else \
        [(.0030, ZB, .009, -1), (.0002, ZB + .0030, .0115, -1), (lean(.0290), .0290, .0108, -1), (T0 + .0014, .0344, .0090, 0), (T0 + .0052, .0350, .0068, .0040), (T0 + .0140, .0326, .0036, .0128)] if p.lod == 1 else [(0, ZB, .010, -1), (T0 - .0004, .0342, .008, 0), (T0 + .0040, .0346, .006, .003)]
    s = p.part("bar", "flat gold", None, 62, 1.0, False); s.weak = {1: .50}; rows = []
    for k, (inset, z, c, d) in enumerate(L):
        row = []
        for w in o:
            q = spot_(w, inset, c); a = math.atan2(q.y / B, q.x / A); h = z
            if p.lod == 0:
                rim = max(0, 1 - abs(z - .0345) / .0045) * max(0, 1 - max(d, 0) / .0090) if d > -1 else 0; h += rim * (.00055 * W_(a, 3) + .00035 * W_(a, 7) + .0009 * max(0, cos(a - 3.05)) ** 6); q *= 1 + rim * .0035 * W_(a, 5)            # the rim is uneven, at one end the metal ran over a little
                if d <= 0: q *= 1 + .0022 * W_(a, 4) * sin((z + .04) * 40)
                hit = V((A - .012, -B + .012, .031)); e = (V((q.x, q.y, h)) - hit).length
                if e < .030: f = (1 - e / .030) ** 1.2; q -= V((.0088, -.0072)) * f; h -= .0070 * f                      # the corner that fell on stone
                if d > .001: h -= .0014 * max(0, 1 - ((q.x - .022) / .090) ** 2 - (q.y / .034) ** 2) ** 2
            row.append(s.vert((q.x, q.y, h), None, d))
        rows.append(row)
    top0 = next(k for k, l in enumerate(L) if l[3] >= 0); lens = [0]
    for i in range(n): lens.append(lens[-1] + (spot_(o[(i + 1) % n], 0, C) - spot_(o[i], 0, C)).length)
    up = [0]
    for k in range(1, len(L)): up.append(up[-1] + math.dist(L[k][:2], L[k - 1][:2]))
    side = lambda i: (o[i][4] * 2 + (0 if o[i][5] < .499 else 1)) if o[i][0] == "c" else o[i][4] * 2 + 1       # half a corner belongs to either side
    face = {0: 3, 1: 0, 2: 0, 3: 1, 4: 1, 5: 2, 6: 2, 7: 3}
    for k in range(len(L) - 1):
        for i in range(n):
            j = (i + 1) % n; a, b, c_, d_ = rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]
            if k >= top0: s.quad((a, b, c_, d_), [(s.v[w].x, s.v[w].y) for w in (a, b, c_, d_)], 0)
            else: f = face[side(i)]; g = (lambda x: x - lens[-1] if f == 3 and x > lens[-1] * .5 else x); u0, u1 = g(lens[i]), g(lens[i + 1]) if i + 1 < n or f != 3 else 0.0; s.quad((a, b, c_, d_), ((u0, up[k]), (u1, up[k]), (u1, up[k + 1]), (u0, up[k + 1])), 2 + f)
    shut = lambda f: s.poly(f, [(s.v[w].x, s.v[w].y) for w in f], 0); r = rows[-1]
    if nl > 2:
        # The last loop is 2 mm wide and 147 mm long and not flat. One polygon over it becomes upright slivers, a black line along the bar: ends and quads instead.
        k1, k2, k3 = nc + 1 + ns, 2 * (nc + 1) + ns + nl, 3 * (nc + 1) + 2 * ns + nl; far, near = r[k1 + nc + 1:k2], r[k3 + nc + 1:][::-1]      # the two long rows, both from +x to -x
        shut([near[0]] + r[:k1 + nc + 1] + [far[0]]); shut([far[-1]] + r[k2:k3 + nc + 1] + [near[-1]])
        for i in range(nl - 1): shut([near[i], far[i], far[i + 1], near[i + 1]])
    else: shut(r)
    s.poly(rows[0][::-1], [(-s.v[w].x, s.v[w].y) for w in rows[0]][::-1], 1)
    p.near = (.006, .02)


def gold(t):
    x, y, z = t.xyz(t.loc); P = t.pos; big, mid, fine, tiny = t.noise(P, 22, 4), t.noise(P, 85, 5), t.noise(P, 330, 4), t.noise(P, 1500, 3); top = t.step(t.aux, .0008, .0045); st = t.image(OUT + "/masks/gold_top.png", x / .224 + .5, y / .084 + .5); deep, halo, burr = [q * top for q in st[:3]]
    # rings of the cooling metal, close together at the rim, dying away to the middle
    d = t.aux + (big - .5) * .0050 + (mid - .5) * .0016; fall = t.math("POWER", 2.718, d.hi(0.0) * -62.0); rip = ((d * 2050.0).sin() * .55 + (d * 3450.0 + big * 9.0).sin() * .30) * fall * top + (d * 620.0 + (big - .5) * 7.0).sin() * 1.7 * t.math("POWER", 2.718, d.hi(0.0) * -34.0) * top; rip = rip * t.step(t.aux, .0265, .0100); wave = (t.noise(t.vec("MULTIPLY", P, (1.0, 2.3, 1.0)), 60, 2) - .5) * top
    # sides: the grainy skin of the mould, two or three laps where the metal rose in steps
    lap = t.step((t.noise(t.vec("MULTIPLY", P, (5.0, 5.0, 46.0)), 1.0, 3, .55, .8) - .5).abs(), .020, .002) * top.inv() * t.step(big, .40, .56); pit = t.step(t.cells(P, 430), .22, .08) * t.step(mid, .50, .62) * t.lerp(top, 1.0, .25); grain = t.cells(P, 760, "SMOOTH_F1")
    # scratches in three directions, few and long
    def scr(a, sc, lo): u, v = x * cos(a) + y * sin(a) + z * .6, y * cos(a) - x * sin(a) + z * .8; q = t.join(u * 16.0, v * sc, a * 9.0); return t.step(t.noise(q, 1.0, 2, .5), lo, lo + .022) * t.step(t.noise(t.join(u, v, a), 30, 2), .48, .60)
    s1, s2, s3 = scr(.35, 900.0, .690), scr(1.2, 1200.0, .700), scr(2.6, 760.0, .695); sc = (s1 + s2 + s3).sat(); cav, ed = t.cavity(.010), t.edge(.0035)
    low = t.step(z, -.008, -.036); seam = t.step((t.aux - .0062).abs(), .0042, .0004) * top; dirt = t.step(big * .55 + mid * .45 + cav * .35 + low * .24 + seam * .17 - ed * .35 + top * .02, .52, .80); mud = (t.step(deep, .25, .95) * t.step(mid, .30, .50) * .82 + t.step(halo, .30, 1.0) * t.step(mid, .42, .62) * .30 + pit * .6 + lap * .30).sat()
    c = t.mix(mid, (.82, .525, .155, 1.0), (1.0, .71, .27, 1.0)); c = t.mix(t.step(big, .40, .66) * .45, c, (.74, .42, .115, 1.0)); c = t.mix(dirt * .74, c, (.22, .125, .045, 1.0)); c = t.mix(mud, c, (.085, .050, .024, 1.0)); c = t.mix((ed * 1.2 + burr * .5).sat() * .6 * mud.inv(), c, (1.0, .77, .34, 1.0)); c = t.mix(sc * .55 * mud.inv(), c, (1.0, .82, .43, 1.0))
    rough = .26 + big * .12 + (mid - .5) * .16 + (tiny - .5) * .10 + dirt * .16 + mud * .28 + top.inv() * .06 - ed * .06 - sc * .05
    h = rip * .00020 + wave * .0012 - deep * .0010 + burr * .00022 + (grain - .5) * .00020 * t.lerp(top, 1.0, .35) + mid * .00034 * t.lerp(top, 1.0, .5) - lap * .00030 - pit * .00055 - sc * .00012 + (fine - .5) * .00006
    return Skin(color=c, metal=(1.0 - mud * .55 - dirt * .10).sat(), rough=rough.sat(), h=h, bev=.0008)


p = Prop("DH_LOOT_GOLD_BAR_V01"); p.names = [("Loot_GoldBar", "Loot_GoldBar_LOD0.003"), ("Loot_GoldBar_LOD1", "Loot_GoldBar_LOD1.002"), ("Loot_GoldBar_LOD2", "Loot_GoldBar_LOD2.002")]; p.slots = ["Mat_Loot_GoldBar", "Mat_Loot_GoldBar_2"]
p.mats = {"flat gold": gold}
if __name__ == "__main__": run(p, build, "Loot_GoldBar", {}, pad=4, spp=(12, 8, 16))
