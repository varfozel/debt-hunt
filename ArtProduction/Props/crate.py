"""DH_CRATE_LOST_V01: a transport crate of the collector, 0.9 x 0.6 x 0.6 m, that fell off the truck. It dug its front edge into the ground,
one corner is split, straw comes out, one steel band is torn. Pivot on the ground in the middle. Child Lid: hinge at the back upper edge, opens around +X."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

LOC, ROT = V((0, 0, -.018)), (6.8, 2.2, 0)              # how it lies
W, D, H, B = .90, .60, .560, .019                       # outer size without the lid, thickness of a board
TILT = M.Translation(LOC) @ turn(ROT)


def ragged(name, w, h, left=0, right=0, teeth=5):
    """outline of a board, one or both ends torn off: long fibres stand out"""
    r = random.Random(seed(name)); a, b = w / 2, h / 2
    def side(k, sg):
        if not k: return [(sg * a, -sg * b), (sg * a, sg * b)]
        q = []; m = 2 * teeth
        for i in range(m + 1):
            y = -b + h * i / m; q.append((sg * (a + (r.uniform(.25, 1.0) if i % 2 else -r.uniform(.15, 1.0)) * k), sg * (y + (0 if i in (0, m) else r.uniform(-.2, .2) * h / m))))
        return q
    return side(right, 1) + side(left, -1)


def board(p, name, size, at, rot=(0, 0, 0), left=0, right=0, share=None, dens=1, c=.0028, back=True, face="front", mat="crate"):
    """size: length, height; the outer side looks to: front -Y, back +Y, left -X, right +X, top +Z"""
    turn_ = {"front": (90, 0, 0), "back": (90, 0, 180), "left": (90, 0, -90), "right": (90, 0, 90), "top": (0, 0, 0)}[face]
    with p.at(at, rot), p.at((0, 0, 0), turn_), p.at((0, 0, -B / 2)):
        o = ragged(name, *size, left, right) if p.lod == 0 else ragged(name, *size)
        q = plate(p, name, o, B, mat, c=c if p.lod == 0 else 0, dens=dens, share=share, back=back, smooth=30); q.weak = {1: .42, 2: .8}; return q


def straw(p, name, a, b, rise, w=.0032, share=None):
    if p.lod: return
    a, b = V(a), V(b); m = a.lerp(b, .5) + V((0, 0, rise)); path = [a * (1 - t) ** 2 + m * 2 * t * (1 - t) + b * t * t for t in (0, .34, .68, 1)]
    sweep(p, name, path, [(w, -.0004), (0, w * .5), (-w, -.0004)], "straw", scale=[.9, 1, .9, .5], caps=(0, 0), smooth=30, share=share or "straw", dens=1.1)


def bed(p):
    """the straw in the crate, with the hollow where the goods lay"""
    nx, ny = p.q(9, 5, 3), p.q(7, 4, 3); r = random.Random(3); v = []
    for j in range(ny):
        for i in range(nx):
            x, y = -.425 + .85 * i / (nx - 1), -.275 + .55 * j / (ny - 1); q = math.hypot((x + .05) / .27, y / .16)
            v.append((x, y, .455 - .135 * max(0, 1 - q * q * .55) + .020 * sin(9 * x + 2) * cos(13 * y) + (r.uniform(-.012, .012) if p.lod == 0 else 0) - (.10 if x > .36 and y < -.2 else 0)))
    f = [[j * nx + i, j * nx + i + 1, (j + 1) * nx + i + 1, (j + 1) * nx + i] for j in range(ny - 1) for i in range(nx - 1)]
    solid(p, "bed", v, f, "bed", smooth=80, flat=80, dens=.72)


def build(p):
    with p.at(LOC, ROT):
        if p.lod == 2:
            box(p, "far body", (W, D, .50), (0, 0, .250), mat="crate", skip="z+ z-", own=True, dens=.34); box(p, "far bed", (W, D, .004), (0, 0, .486), mat="crate", skip="z- x- x+ y- y+", own=True, dens=.34)
            with p.group("Lid", pivot=TILT @ V((0, D / 2, H))): box(p, "far lid", (W + .02, D + .02, .036), (0, 0, H + .019), mat="crate", skip="z-", own=True, dens=.34)
        else:
            zs = [.106, .292, .478]; h = .178
            # the front with the stencil; the two upper boards broke at the right corner
            board(p, "front0", (W, h), (0, -D / 2 + B / 2, zs[0]))
            board(p, "front1", (W - .115, h), (-.0575, -D / 2 + B / 2, zs[1]), (0, 0, 0), right=.042); board(p, "front2", (W - .070, h - .004), (-.036, -D / 2 + B / 2 - .010, zs[2] + .001), (0, .5, -2.0), right=.050)
            for i, z in enumerate(zs): board(p, f"back{i}", (W, h - .001 * i), (0, D / 2 - B / 2, z), face="back", dens=.8, back=p.lod == 0)
            for i, z in enumerate(zs): board(p, f"left{i}", (D - 2 * B, h), (-W / 2 + B / 2, 0, z), face="left", dens=.95, back=p.lod == 0)
            board(p, "right0", (D - 2 * B, h), (W / 2 - B / 2, 0, zs[0]), face="right", dens=.95)
            board(p, "right1", (D - 2 * B, h), (W / 2 - B / 2 + .002, .004, zs[1]), (0, 0, 1.2), face="right", dens=.95); board(p, "right2", (D - 2 * B - .075, h), (W / 2 - B / 2 + .010, .040, zs[2] - .003), (0, 0, 3.4), left=.045, face="right", dens=.95)
            box(p, "floor", (W - 2 * B, D - 2 * B, .012), (0, 0, .024), mat="crate", skip="z- x- x+ y- y+", dens=.15)
            for x in (-.33, .33): box(p, f"skid{x}", (.070, D + .004, .036), (x, 0, .000), mat="crate", c=.003, grain="y", share="skid", dens=.6, skip="z+")
            # battens outside, posts inside
            for i, (x, t, z) in enumerate(((-.408, 0, .292), (.352, 1.2, .270))): box(p, f"batten{i}", (.062, .0185, .546 if i == 0 else .500), (x, -D / 2 - .0095, z), (0, t, 0), "crate", .0025, "y+", "z", dens=1)
            for i, x in enumerate((.408, -.408)): box(p, f"batten back{i}", (.062, .0185, .546), (x, D / 2 + .0095, .292), mat="crate", c=.0025, skip="y-", grain="z", dens=.7)
            for i, (x, y, g, long) in enumerate(((-.4075, -.2580, "a", .52), (-.4075, .2580, "b", .52), (.4075, .2580, "c", .52))): box(p, f"post{i}", (.042, .042, long), (x, y, .292), mat="crate", c=.002, skip="z- x- y-" if g == "a" else "z- x- y+" if g == "b" else "z- x+ y+", grain="z", dens=.55, share="post" if i else None)
            # the split corner: the post hangs outward, pieces of the boards still on it
            with p.at((.4180, -.2720, .060), (11.5, 9.0, -14)):
                box(p, "post split", (.042, .042, .500), (0, 0, .235), mat="crate", c=.003, skip="z-", grain="z", dens=1)
                board(p, "stump1", (.118, .150), (-.018, -.0310, .255), (0, -7, 3), left=.034, dens=1.1); board(p, "stump2", (.086, .120), (-.012, -.0310, .420), (0, 6, -4), left=.030, dens=1.1)
            if p.lod == 0:
                for i, (x, y, z, q, a, long) in enumerate(((.300, -.318, .335, (12, -8, 9), 1, .165), (.345, -.300, .432, (-20, 14, -16), 2, .130), (.395, -.330, .205, (8, 38, 20), 3, .110))):
                    r = random.Random(i + 9); w = r.uniform(.010, .017)
                    with p.at((x, y, z), q): solid(p, f"splinter{i}", [(-long / 2, -w, -.004), (-long / 2, w, -.003), (-long / 2, 0, .006), (long * .55, r.uniform(-.004, .004), 0)], [[0, 2, 1], [0, 1, 3], [1, 2, 3], [2, 0, 3]], "torn", flat=80, share="splinter", smooth=20)
            # steel bands: the left one holds, the right one is torn
            y0 = -D / 2 - .0008; prof = rect(.0014, .0285)
            sweep(p, "band left", [(-.286, y0, -.004), (-.286, y0, H + .001)], prof, "band", up=(1, 0, 0), caps=(0, 0), dens=1.2); sweep(p, "band left back", [(-.286, -y0, H + .001), (-.286, -y0, -.004)], prof, "band", up=(1, 0, 0), caps=(0, 0), dens=.8)
            tail = [(.268, y0, -.004), (.268, y0, .235), (.270, y0 - .006, .300), (.276, y0 - .034, .352), (.287, y0 - .084, .372), (.300, y0 - .128, .345), (.311, y0 - .140, .295)]
            sweep(p, "band torn", tail if p.lod == 0 else tail[::2], prof, "band", up=lambda t: (1, .10 + .5 * max(0, t - .4), .35 * max(0, t - .4)), dens=1.2); sweep(p, "band right back", [(.268, -y0, H + .001), (.268, -y0, -.004)], prof, "band", up=(1, 0, 0), caps=(0, 0), dens=.8, share="band left back")
            # handles of rope at both ends
            for s in (-1, 1):
                n = p.q(9, 4); x = s * (W / 2 + .004); path = [(x + s * .052 * sin(pi * i / (n - 1)) ** .7, .105 * cos(pi * i / (n - 1)), .402 - .062 * sin(pi * i / (n - 1))) for i in range(n)]
                sweep(p, f"grip{s}", path, round_(.0098, p.q(6, 3)), "rope", share="grip", smooth=80, caps=(0, 0), dens=1.1)
                if p.lod == 0:
                    for y in (-.105, .105): lathe(p, f"grip knot{s}{y}", [(0, -.006), (.0165, .000), (.0185, .010), (.0120, .020), (0, .022)], 7, "rope knot", (x - s * .004, y, .404), (0, 90 * s, 0), share="grip knot", smooth=80)
            bed(p)
            if p.lod == 0:
                r = random.Random(12)
                for i in range(22): x, y = r.uniform(-.40, .36), r.uniform(-.25, .25); a = r.uniform(0, tau); l = r.uniform(.06, .13); straw(p, f"stalk{i}", (x, y, .435), (max(-.42, min(.42, x + l * cos(a))), max(-.27, min(.27, y + l * sin(a))), .455 + r.uniform(0, .03)), r.uniform(.03, .07))
                for i in range(15): z = r.uniform(.20, .48); y = r.uniform(-.300, -.245); straw(p, f"spill{i}", (.385 + r.uniform(-.03, .03), y, z), (.455 + r.uniform(-.05, .09), y - r.uniform(.03, .13), z - r.uniform(.01, .15)), r.uniform(.01, .06))
                k = 0
                for x0, face, ys in ((-.408, "front", zs), (.352, "front", zs[:2])):
                    for z in ys:
                        for dz in (-.045, .045): nail(p, f"nail{k}", (x0 + (.008 if dz > 0 else -.009), -D / 2 - .0188, z + dz), (90, 0, 0), .0052, .0022, "iron", "nail", 6); k += 1
                for s in (-1, 1):
                    for z in zs[:2] if s > 0 else zs:
                        for y in (-.258, .258): nail(p, f"nail{k}", (s * (W / 2 + (.001 if s > 0 and z == zs[1] else 0)), y, z + .03 * (1 if y > 0 else -1)), (0, 90 * s, 0), .0048, .0020, "iron", "nail", 5); k += 1
                # nails that came out with the corner
                for i, (x, y, z, a) in enumerate(((.392, -.352, .355, 20), (.425, -.372, .487, -25))): sweep(p, f"bent{i}", [(x, y + .035, z - .004), (x, y + .006, z), (x + .012 * sin(radians(a)), y - .012, z + .010)], round_(.0019, 4), "iron", share="bent", smooth=80); nail(p, f"bent head{i}", (x + .012 * sin(radians(a)), y - .012, z + .010), (125, 0, a), .0048, .002, "iron", "nail", 5)
            with p.group("Lid", pivot=TILT @ V((0, D / 2, H)), pose=(-104, 0, 0)):
                with p.at((0, 0, H), (0, 0, .9)):
                    for i, y in enumerate((-.2035, 0, .2035)): board(p, f"lid{i}", (W + .008 - (.05 if i == 0 else 0), .2000), (-.026 if i == 0 else 0, y, B / 2 + .0008), (0, 0, 0), right=.040 if i == 0 else 0, face="top", dens=.95)
                    for i, x in enumerate((-.345, .372)): box(p, f"lid batten{i}", (.062, .560, .0185), (x, .006, B + .0100), (0, 0, [-1.0, 1.6][i]), "crate", .0025, "z-", "y", dens=.95)
                    sweep(p, "band lid", [(-.286, -D / 2 - .0008, -.012), (-.286, -D / 2 - .0005, B + .0012), (-.286, D / 2, B + .0012)], prof, "band", up=(1, 0, 0), caps=(0, 0), dens=1.1)
                    curl = [(.268, D / 2, B + .0012), (.268, -.060, B + .0014), (.264, -.150, B + .010), (.255, -.205, B + .046), (.244, -.205, B + .096), (.236, -.160, B + .118)]; sweep(p, "band lid torn", curl if p.lod == 0 else [curl[0], curl[2], curl[4]], prof, "band", up=(1, 0, 0), dens=1.1)
                    if p.lod == 0:
                        for i, (x, y) in enumerate([(a, b) for a in (-.345, .372) for b in (-.235, -.16, -.03, .045, .17, .235)]): nail(p, f"lid nail{i}", (x + (.012 if i % 2 else -.010), y, B + .0192), (0, 0, 0), .0052, .0022, "iron", "nail", 6)
                        box(p, "strike", (.10, .004, .05), (.0, .2985, -.02), mat="iron", c=.001, skip="y-", dens=.4)
    # what it pushed up when it hit the ground, and one piece that broke off
    for i, (x, y, a, b, h, r_) in enumerate(((-.36, -.345, .125, .052, .046, 6), (-.14, -.362, .130, .060, .040, -5), (.10, -.350, .120, .055, .050, 8), (.33, -.356, .135, .062, .047, -9), (.475, -.250, .070, .050, .034, 40), (-.49, -.23, .060, .045, .028, 70), (.02, -.440, .045, .035, .022, 20), (.27, -.455, .035, .028, .018, 60))): clod(p, f"clod{i}", (x, y, -.004), (a, b, h), "soil", r_, dens=.62)
    if p.lod < 2: board(p, "lost piece", (.205, .112), (.560, -.470, .013), (3, -4, 31), left=.040, right=.012, face="top", dens=1)
    if p.lod == 0:
        r = random.Random(8)
        for i in range(13): x, y, a, l = .47 + r.gauss(0, .07), -.37 + r.gauss(0, .06), r.uniform(0, tau), r.uniform(.05, .12); straw(p, f"ground straw{i}", (x, y, .004), (x + l * cos(a), y + l * sin(a), .004), r.uniform(.004, .03))


def own_space(t):
    """back to the crate before it was tilted"""
    d = t.vec("SUBTRACT", t.pos, tuple(LOC)); R = turn(ROT).to_3x3(); return [t.vec("DOT_PRODUCT", d, tuple(R.col[i])) for i in range(3)]


def planks(t):
    x, y, z = own_space(t); n, m = t.noise(t.pos, 22, 5), t.noise(t.pos, 7, 4)
    k = wood(t, "#A88A60", "#6B4F34", "#8F8A7C", .40, (-.02, .17), .12, .85, stain=.75, saw=1.0)
    ink = t.image(f"{OUT}/masks/crate_front.png", (x + .45) / .90, z / .60)[2] * t.step(y, -.2885, -.2895); f = t.noise(t.loc, (9, 210, 210), 3, .6)
    ink = ink * t.step(n * .75 + f * .45, .36, .56) ; k["color"] = t.mix(ink * .90, k["color"], t.mix(n, hx("#17130F"), hx("#2C241C"))); k["rough"] = t.lerp(ink, k["rough"], .62)
    c = t.step(t.cavity(.03) * .6 + m * .55, .50, .85); k["color"] = t.mix(c * .35, k["color"], hx("#2A2118")); return k


def straw_bed(t):
    P = t.pos; w = t.noise(P, 5, 3); a = t.noise(t.vec("ADD", P, t.join(w * .4, w * -.3, 0.0)), (26, 240, 60), 4, .65); b = t.noise(t.vec("ADD", P, t.join(w * -.5, w * .4, 1.0)), (230, 30, 60), 4, .65); m = t.step(t.noise(P, 14, 3), .46, .54); s = t.lerp(m, a, b)
    c = t.mix(t.step(s, .34, .62), hx("#5B4524"), hx("#B99A58")); c = t.mix(t.step(s, .60, .72) * .7, c, hx("#D9BE80")); c = t.mix(t.step(t.cavity(.08), .35, .9) * .75, c, hx("#2C2010"))
    return Skin(color=c, metal=0.0, rough=.86, h=s * .012, bev=.002)


def band(t):
    k = iron(t, ("#3A3F40", "#5B6264"), .58, 0, .15, .34, 0, .8, .012); k["h"] = k["h"] * .5; return k


def torn(t):
    f = t.noise(t.loc, (12, 260, 260), 3); return Skin(color=t.mix(f, hx("#B79A6C"), hx("#7D5F3E")), metal=0.0, rough=.86, h=f * .0011, bev=.0006)


def knot(t):
    n, f = t.noise(t.loc, 30, 4), t.noise(t.loc, (190, 190, 40), 3); x, y, z = t.xyz(t.loc); s = ((z * 300.0 + n * 3.0).sin() + 1.0) * .5
    c = t.mix(n * .6 + f * .4, hx("#8A7853"), hx("#54472F")); return Skin(color=t.mix(t.step(s, .4, 0.0) * .8, c, hx("#33291B")), metal=0.0, rough=.93, h=s * .0016 + f * .0005, bev=.001)


def stalk(t): x = t.xyz(t.loc)[0]; n = t.noise(t.loc, (20, 300, 300), 2); return Skin(color=t.mix(n, hx("#8E7238"), hx("#D8BC7A")), metal=0.0, rough=.7, h=n * .0003, bev=.0004)


p = Prop("DH_CRATE_LOST_V01"); p.ground = 0
p.mats = {"crate": planks, "torn": torn, "straw": stalk, "bed": straw_bed, "band": band, "iron": lambda t: iron(t, ("#2F3536", "#4B5254"), .62, 0, .5, .42), "rope": lambda t: rope(t, pitch=.030, r=.0098), "rope knot": knot, "soil": soil_skin}
SHOTS = {"near day": dict(eye=(.62, -1.55, 1.05), at=(.02, 0, .28), fov=44), "corner day": dict(eye=(1.05, -1.05, .72), at=(.38, -.25, .30), fov=38), "open day": dict(eye=(.50, -1.25, 1.35), at=(0, 0, .30), fov=46, show=["Body"]),
         "near torch": dict(eye=(.45, -1.7, 1.45), at=(.02, 0, .28), fov=42, light="torch"), "5m torch": dict(eye=(1.6, -4.7, 1.62), at=(0, 0, .28), fov=20, light="torch"), "5m day": dict(eye=(1.6, -4.7, 1.62), at=(0, 0, .28), fov=20),
         "back day": dict(eye=(-1.1, 1.35, 1.0), at=(0, 0, .28), fov=44), "lid day": dict(eye=(.9, -1.5, 1.2), at=(0, .1, .42), fov=52, pose={"Lid": (-100, 0, 0)}),
         "tier1": dict(eye=(.62, -1.55, 1.05), at=(.02, 0, .28), fov=44, lod=1), "tier2": dict(eye=(.62, -1.55, 1.05), at=(.02, 0, .28), fov=44, lod=2)}
if __name__ == "__main__": run(p, build, "LostCrate", SHOTS)
