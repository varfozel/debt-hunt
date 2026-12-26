"""DH_BELL_V01: the alarm bell of the village on one post, 2.7 m high, a shingle roof over it. The pivot is the foot of the post.
Children: Bell (turns around X in its hanging point, carries the lever), Clapper (inside of Bell), Rope (hangs from the lever), Sign (the board)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

BX, BZ = .420, 2.236                                    # hanging point
RIDGE, EAVE, HALF, X0, X1 = 2.690, 2.448, .335, -.275, .765
PITCH = math.degrees(math.atan2(RIDGE - EAVE, HALF)); LONG = math.hypot(RIDGE - EAVE, HALF)


def beam(p, name, a, b, w, h, up, mat="wood", c=.008, dens=1, share=None, n=3, wild=.05, cut=(0, 0), caps=(1, 1), bow=0):
    """a hewn timber from a to b, a little uneven"""
    a, b = V(a), V(b); n = p.q(n, 2, 2); r = random.Random(seed(name)); path = [a.lerp(b, i / (n - 1)) + V(up) * bow * 4 * (i / (n - 1)) * (1 - i / (n - 1)) for i in range(n)]
    return sweep(p, name, path, p.q(rect(w, h, c), rect(w, h), rect(w, h)), mat, up=up, scale=[(1 + r.uniform(-wild, wild), 1 + r.uniform(-wild, wild)) for _ in range(n)] if p.lod == 0 else None, dens=dens, share=share, cut=cut, caps=caps, smooth=35)


def stone(p, name, at, size, rot, share=None):
    n = p.q(8, 5, 4); r = random.Random(seed(name)); rows = [(.96, -.55), (1.05, .02), (.80, .62), (.38, .92)] if p.lod == 0 else [(1.0, -.4), (.72, .75)]
    v = []; w = [r.uniform(.80, 1.16) for _ in range(8)]
    for k, z in rows: v += [(k * size[0] * w[int(i * 8 / n)] * cos(tau * i / n), k * size[1] * w[(int(i * 8 / n) + 2) % 8] * sin(tau * i / n), size[2] * (z + r.uniform(-.06, .06))) for i in range(n)]
    f = [[j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i] for j in range(len(rows) - 1) for i in range(n)] + [[(len(rows) - 1) * n + i for i in range(n)]]
    solid(p, name, v, f, "stone", at, (0, 0, rot), .7, share, 38, flat=62)


def shingles(p, side):
    """side -1 is the front"""
    r = random.Random(31 + side); m = 4; step = LONG / m
    for row in range(m):
        x = X0 + r.uniform(-.012, .012); k = 0; down = (row + 1) * step + .026
        while x < X1 - .035:
            w = min(r.uniform(.068, .128), X1 + r.uniform(-.01, .014) - x); lost = (side, row, k) in ((-1, 3, 6), (1, 1, 3)); long = step + .075
            d = down + r.uniform(-.013, .010) - long / 2; tilt = r.uniform(-1.6, 1.6) + (7 if (side, row, k) == (-1, 2, 7) else 0)
            if not lost:
                y, z = side * d * cos(radians(PITCH)), RIDGE - d * sin(radians(PITCH))
                with p.at((x + w / 2, y, z), (-PITCH * side, 0, 0)):
                    box(p, f"shingle{side}{row}{k}", (w - .005, long, .013), (0, 0, .010 + .0065 * (row % 2)), (r.uniform(2.0, 4.2) * side, 0, tilt), "shingle", 0, "z- y+" if side < 0 else "z- y-", "y", share=f"shingle{(k * 5 + row * 3 + (2 if side > 0 else 0)) % 11}", dens=.95)
            x += w; k += 1


def build(p):
    r = random.Random(4)
    # the post stands .32 m in the ground
    zs = p.q([-.32, .0, .30, .75, 1.25, 1.75, 2.14, 2.285], [-.32, .75, 2.285], [-.32, 2.285])
    sweep(p, "post", [(.006 * sin(z * 2.3), .005 * cos(z * 1.7) - .005, z) for z in zs], p.q(rect(.158, .152, .017), rect(.158, .152), rect(.158, .152)), "post", up=(0, 1, 0), caps=(0, 0), scale=[(1.07 - .045 * max(0, z), 1.06 - .04 * max(0, z)) for z in zs], smooth=35, dens=.84)
    beam(p, "arm", (-.235, 0, 2.336), (.700, 0, 2.328), .112, .112, (0, 0, 1), c=.011, n=5, cut=(.10, -.12), wild=.04)
    beam(p, "knee", (.030, 0, 1.911), (.274, 0, 2.298), .062, .074, (-1, 0, .62), c=.007, caps=(0, 0))
    if p.lod < 2:
        for i, x in enumerate((-.185, .660)):
            beam(p, f"tie{i}", (x, -.315, 2.418), (x, .315, 2.418), .048, .055, (0, 0, 1), c=.005, share="tie", dens=.9)
            for s in (-1, 1): beam(p, f"rafter{i}{s}", (x, s * .334, EAVE - .020), (x, 0, RIDGE - .030), .046, .046, (0, -s, .7), c=.004, share="rafter", dens=.8, caps=(1, 0))
        for s in (-1, 1): beam(p, f"purlin{s}", (X0 + .03, s * .262, 2.468), (X1 - .03, s * .262, 2.468), .034, .034, (0, 0, 1), c=.003, share="purlin", dens=.7)
    if p.lod == 0:
        shingles(p, -1); shingles(p, 1)
        for s in (-1, 1):      # the boards under the shingles, seen from below
            with p.at(((X0 + X1) / 2, s * LONG / 2 * cos(radians(PITCH)), RIDGE - LONG / 2 * sin(radians(PITCH))), (-PITCH * s, 0, 0)): box(p, f"under{s}", (X1 - X0 + .012, LONG + .024, .008), (0, .014 * s, 0), mat="wood", c=0, share="under", dens=.55, weak={"z+": .3})
        for s in (-1, 1): box(p, f"ridge{s}", (X1 - X0 + .035, .098, .017), ((X0 + X1) / 2, s * .036, RIDGE + .010 + (.007 if s > 0 else 0)), (-PITCH * s, .4 * s, 0), "shingle", .002, share="ridge", dens=.9)
    else:
        for s in (-1, 1):
            with p.at(((X0 + X1) / 2, s * (LONG + .02) / 2 * cos(radians(PITCH)), RIDGE + .010 - (LONG + .02) / 2 * sin(radians(PITCH))), (-PITCH * s, 0, 0)): box(p, f"slope{s}", (X1 - X0 + .02, LONG + .055, .026), mat="shingle", skip="y-" if s > 0 else "y+", share=f"slope{s}", own=True, dens=p.q(1, .42, .22))
    if p.lod < 2:
        # strap iron that holds arm, post and bell
        for s in (-1, 1): box(p, f"splice{s}", (.046, .0045, .250), (.004, s * .0785, 2.262), (0, 0, 0), "iron", .001, "y+" if s < 0 else "y-", "z", share="splice")
        hoop = [(BX, -.060, 2.250), (BX, -.0605, 2.392), (BX, .0605, 2.392), (BX, .060, 2.250)] if p.lod == 0 else [(BX, -.060, 2.264), (BX, -.0605, 2.392), (BX, .0605, 2.392), (BX, .060, 2.264)]
        sweep(p, "hoop", [hoop[-1]] + hoop[:-1] if False else hoop, rect(.0050, .034), "iron", up=(1, 0, 0), closed=True, dens=1.2)
        with p.at((0, 0, 0)): box(p, "ground band", (.176, .170, .040), (.002, -.004, .235), (0, 0, 0), "iron", 0, "z+ z-" if p.lod else "", dens=.7)
    if p.lod == 0:
        for i, (x, y, z) in enumerate([(.004, -.081, z) for z in (2.160, 2.205, 2.318, 2.362)] + [(.045, -.0895, .235), (-.045, -.0895, .235)]): nail(p, f"bolt{i}", (x, y, z), (90, 0, 0), .0092, .006, "iron", "bolt", 6)
        for i, (y, z) in enumerate([(.081, z) for z in (2.160, 2.205, 2.318, 2.362)]): nail(p, f"bolt b{i}", (.004, y, z), (-90, 0, 0), .0092, .006, "iron", "bolt", 6)
        for i, (x, z) in enumerate(((.098, 2.008), (.238, 2.238))):
            for s in (-1, 1): nail(p, f"peg{i}{s}", (x, s * .031, z), (90 * -s, 0, 0), .0080, .004, "iron", "bolt", 6)
        # where the rope is hung up
        lathe(p, "cleat", [(.0095, -.004), (.0085, .030), (.0125, .034), (.0125, .040), (0, .043)], 7, "iron", (.074, -.010, 1.330), (0, 72, 0))
    for i, (a, d, x, y, z, t) in enumerate(((-100, .165, .145, .110, .092, 15), (-20, .205, .120, .100, .075, 60), (50, .175, .150, .105, .085, 100), (130, .200, .130, .115, .070, 20), (195, .185, .155, .115, .100, -30))):
        if p.lod < 2: stone(p, f"stone{i}", (d * cos(radians(a)), d * sin(radians(a)), .006), (x, y, z), t)

    with p.group("Bell", pivot=(BX, 0, BZ)):
        inner = [(0, -.092), (.056, -.096), (.0735, -.140), (.0865, -.200), (.1060, -.258), (.1210, -.290)]
        lip = [(.1290, -.3010), (.1350, -.2990), (.1362, -.2900)]
        outer = [(.1255, -.2690), (.1280, -.2650), (.1235, -.2605), (.1045, -.2150), (.0935, -.1650), (.0875, -.1180), (.0895, -.1140), (.0860, -.1085), (.0820, -.0890), (.0690, -.0720), (.0420, -.0625), (.0250, -.0610), (.0250, -.0540), (0, -.0530)]
        prof = inner + lip + outer if p.lod == 0 else [(0, -.092), (.062, -.10), (.0865, -.200), (.1210, -.290), (.1362, -.2960), (.1045, -.2150), (.0875, -.1100), (.0690, -.0700), (0, -.0560)] if p.lod == 1 else [(.090, -.19), (.128, -.296), (.1362, -.2960), (.0875, -.1100), (0, -.0560)]
        with p.at((BX, 0, BZ)):
            lathe(p, "bell", prof, p.q(20, 10, 7), "bronze", smooth=45, share="bell", own=p.lod == 2, flat=.30, dens=p.q(1, 1, .36))
            if p.lod < 2:
                k = p.q(7, 4)
                for s in (-1, 1): sweep(p, f"crown{s}", [(0, s * (.019 + .017 * sin(pi * i / (k - 1))), -.058 + .050 * i / (k - 1)) for i in range(k)], round_(.0078, p.q(6, 3)), "bronze", up=(1, 0, 0), share="crown", caps=(0, 0))
                lathe(p, "axle", [(0, -.058), (.0098, -.058), (.0098, .058), (0, .058)], p.q(8, 5), "iron", (0, 0, 0), (0, 90, 0))
                # the lever of the rope
                L = [(0, .030, -.004), (0, -.050, -.004), (0, -.135, .012), (0, -.176, .008)]
                sweep(p, "lever", L if p.lod == 0 else [L[0], L[-1]], p.q(rect(.022, .0095, .002), rect(.022, .0095)), "iron", up=(0, 0, 1), scale=[1.2, 1.1, .9, .8] if p.lod == 0 else None)
                if p.lod == 0: sweep(p, "eye", [(0, -.176 + .0135 * cos(tau * i / 9), -.004 + .0135 * sin(tau * i / 9)) for i in range(9)], round_(.0032, 5), "iron", up=(1, 0, 0), closed=True, smooth=80)
        with p.group("Clapper", pivot=(BX, 0, BZ - .096), parent="Bell"):
            if p.lod < 2:
                with p.at((BX, 0, BZ)): lathe(p, "clapper", [(0, -.345), (.0110, -.343), (.0120, -.325), (.0105, -.314), (.0230, -.304), (.0300, -.286), (.0270, -.266), (.0130, -.250), (.0078, -.235), (.0066, -.170), (.0072, -.100), (0, -.094)] if p.lod == 0 else [(0, -.34), (.026, -.300), (.026, -.268), (.0068, -.235), (0, -.094)], p.q(9, 5), "iron", smooth=60)

    top = V((BX, -.176, BZ - .012))
    with p.group("Rope", pivot=top):
        n = p.q(11, 5, 2); H = 1.02
        def hang(t): return top + V((.018 * sin(t * 3.1) * t - .012 * t, .014 * sin(t * 4.4), -H * t))
        sweep(p, "rope", [hang(i / (n - 1)) for i in range(n)], round_(.0112, p.q(6, 4, 3)), "rope", up=(1, 0, 0), smooth=80, caps=(0, 0), dens=1.1)
        e = hang(1)
        if p.lod < 2:
            lathe(p, "knot", [(0, -.026), (.0190, -.019), (.0255, -.003), (.0235, .013), (.0135, .026), (0, .028)], p.q(8, 5), "rope knot", e, (8, 5, 0), smooth=80, dens=1.2)
            lathe(p, "loop knot", [(0, -.020), (.0175, -.013), (.0205, .002), (.0165, .015), (0, .020)], p.q(8, 5), "rope knot", top + V((0, 0, -.022)), (0, 12, 0), share="knot", smooth=80, dens=1.0)
            for i in range(p.q(5, 0)):
                a = tau * i / 5; sweep(p, f"fray{i}", [e + V((.006 * cos(a), .006 * sin(a), -.018)), e + V((.014 * cos(a), .014 * sin(a), -.050)), e + V((.025 * cos(a + .4), .025 * sin(a + .4), -.083 - .008 * (i % 3)))], round_(.0042, 3), "rope end", scale=[1, .8, .25], caps=(0, 0), share="fray", smooth=80)
            # a rag so that the hand finds it in the dark
            q = hang(.80); lathe(p, "rag", [(.0128, -.030), (.0190, -.024), (.0172, -.006), (.0205, .008), (.0165, .024), (.0124, .029)] if p.lod == 0 else [(.013, -.03), (.0195, -.018), (.0195, .015), (.013, .029)], p.q(9, 5), "rag", q, smooth=60, dens=1.3)
            for i, (dx, dy, l, w) in enumerate(((.050, -.020, .150, .040), (-.030, -.045, .115, .034))):
                m = p.q(5, 3); path = [q + V((dx * sin(1.5 * t) + .012 * sin(7 * t + i), dy * sin(1.6 * t) + .010 * cos(6 * t), .004 - l * t ** 1.35)) for t in [j / (m - 1) for j in range(m)]]
                sweep(p, f"tail{i}", path, rect(w, .0024), "rag", up=lambda t, i=i: (.55 + .5 * sin(3 * t + i), -.8, .1), scale=[(.45 + .62 * min(1, 2.2 * j / (m - 1)), 1) for j in range(m)], cut=(0, .35 - .7 * i), smooth=70, dens=1.2)
        else: box(p, "rag far", (.030, .030, .13), hang(.84), mat="rag", share="rag far", own=True)

    with p.group("Sign", pivot=(.004, -.080, 1.545)):
        if p.lod < 2:
            with p.at((.004, -.0905, 1.545), (0, 5.2, 0)):
                o = [(-.205, -.090), (.198, -.094), (.206, -.030), (.199, .020), (.207, .089), (-.196, .093), (-.203, .045), (-.198, -.02)] if p.lod == 0 else [(-.205, -.090), (.202, -.094), (.206, .089), (-.200, .093)]
                plate(p, "board", o, .019, "sign", (0, .0095, 0), (90, 0, 0), .0025, dens=1.35, back=False)
                if p.lod == 0:
                    for i, (x, y) in enumerate(((-.035, .052), (.041, .047), (-.028, -.058), (.036, -.062))): nail(p, f"nail{i}", (x, -.0095, y), (90, 0, 0), .0062, .0028, "iron", "nail", 6)


def bronze(t):
    P, L = t.pos, t.loc; mid, fine, big = t.noise(L, 26, 5), t.noise(L, 110, 3), t.noise(P, 8, 4); cav, ed = t.cavity(.03), t.edge(.006); run = t.noise(P, (46, 46, 4.5), 4)
    c = t.mix(mid, hx("#4A3E27"), hx("#6E5A36")); c = t.mix(t.step(big + fine * .2, .45, .75) * .6, c, hx("#2F2A1E"))
    g = t.step(run * .72 + cav * .45 + big * .28 + fine * .12, .62, .88); c = t.mix(g * .85, c, t.mix(fine, hx("#3F6656"), hx("#7FA28C")))
    w = t.step(ed + mid * .35, .30, .62); c = t.mix(w * .9, c, hx("#C09A58")); bare = (g - w).sat().inv()
    return Skin(color=c, metal=t.lerp(bare, .10, .95), rough=t.lerp(bare, .82, t.lerp(w, t.lerp(mid, .44, .60), .30)), h=mid * .0005 + g * fine * .0004 + t.cells(L, 85, "SMOOTH_F1") * .0005, bev=.0016)


def rock(t):
    P = t.pos; n, m, f = t.noise(P, 7, 6, .6), t.noise(P, 28, 5), t.noise(P, 120, 3); up, cav = t.up(), t.cavity(.05)
    c = t.mix(n, hx("#4A4B48"), hx("#7C7B74")); c = t.mix(t.step(m + f * .3, .58, .80) * .6, c, hx("#99988C")); g = t.step(up * .30 + n * .7 + m * .25, .62, .86)
    c = t.mix(g * .9, c, t.mix(f, hx("#333F20"), hx("#6A7438"))); z = t.xyz(P)[2]; d = t.step(z + (m - .5) * .05 - cav * .03, .010, .055, 1.0, 0.0); c = t.mix(d, c, t.mix(f, hx("#241C14"), hx("#43341F")))
    return Skin(color=c, metal=0.0, rough=t.lerp(g, .84, .95), h=n * .004 + m * .0022 + f * .0006 + g * f * .002, bev=.006)


def board(t):
    k = wood(t, "#94866C", "#6A5B47", "#8A877C", .62, None, 0, .7, stain=.9); x, y, z = t.xyz(t.pos); a = radians(5.2); u, v = x - .004, z - 1.545; X, Y = u * cos(a) - v * sin(a), u * sin(a) + v * cos(a)
    ink = t.image(f"{OUT}/masks/bell_sign.png", (X + .21) / .42, (Y + .095) / .19)[2]; n, f = t.noise(t.pos, 34, 5), t.noise(t.loc, (14, 260, 260), 3)
    ink = ink * t.step(n * .7 + f * .5, .32, .50); k["color"] = t.mix(ink * .93, k["color"], t.mix(n, hx("#1B1714"), hx("#2E2823"))); k["rough"] = t.lerp(ink, k["rough"], .58); return k


def knot(t):
    n, f = t.noise(t.loc, 30, 4), t.noise(t.loc, (190, 190, 40), 3); x, y, z = t.xyz(t.loc); s = ((z * 210.0 + (n * 3.0)).sin() + 1.0) * .5
    c = t.mix(n * .6 + f * .4, hx("#8A7853"), hx("#54472F")); c = t.mix(t.step(s, .4, 0.0) * .8, c, hx("#33291B")); return Skin(color=c, metal=0.0, rough=.93, h=s * .0022 + f * .0006, bev=.001)


def rag(t):
    """was red once: bleached by the weather, dirty in patches. No t.edge here: cloth this thin is edge all over"""
    k = cloth(t, "#4D271E", "#5F3C30", "#2A1C14", .3, .0026, (.5, .9))
    k["color"] = t.mix(t.step(t.noise(t.pos, 24, 4), .50, .66) * .7, k["color"], hx("#322619")); return k


p = Prop("DH_BELL_V01"); p.ground = 0
p.mats = {"post": lambda t: wood(t, "#7E6448", "#46372B", "#77756D", .62, (-.05, .85), .40, .9, wet=.8), "wood": lambda t: wood(t, "#836A4C", "#49392C", "#75726A", .56, None, .22, .8),
          "shingle": lambda t: wood(t, "#74624B", "#3E342A", "#7D7B73", .72, None, .56, .55, stain=.2), "iron": lambda t: iron(t, ("#25292A", "#444A4B"), .66, 0, 1.2, .44), "bronze": bronze, "stone": rock, "sign": board,
          "rope": lambda t: rope(t, pitch=.034, r=.0112), "rope knot": knot, "rope end": plain("#7E6E4E", 0, .95, .35, .0006), "rag": rag}
SHOTS = {"whole day": dict(eye=(1.25, -3.3, 1.62), at=(.18, 0, 1.36), fov=48), "near day": dict(eye=(.85, -1.15, 1.70), at=(.33, 0, 2.20), fov=46), "sign day": dict(eye=(.22, -1.25, 1.62), at=(.12, 0, 1.50), fov=44),
         "near torch": dict(eye=(.60, -1.7, 1.62), at=(.22, 0, 1.95), fov=52, light="torch"), "5m torch": dict(eye=(1.4, -4.8, 1.62), at=(.18, 0, 1.35), fov=36, light="torch"), "5m day": dict(eye=(1.4, -4.8, 1.62), at=(.18, 0, 1.35), fov=36),
         "foot day": dict(eye=(.7, -1.1, .9), at=(.02, 0, .12), fov=40), "back day": dict(eye=(-1.6, 2.4, 1.9), at=(.18, 0, 1.6), fov=50), "swing day": dict(eye=(1.6, -1.0, 1.6), at=(.36, 0, 2.15), fov=42, pose={"Bell": (28, 0, 0), "Clapper": (-18, 0, 0)}),
         "tier1": dict(eye=(1.25, -3.3, 1.62), at=(.18, 0, 1.36), fov=48, lod=1), "tier2": dict(eye=(1.25, -3.3, 1.62), at=(.18, 0, 1.36), fov=48, lod=2)}
if __name__ == "__main__": run(p, build, "Bell", SHOTS)
