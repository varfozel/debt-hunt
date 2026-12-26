"""DH_SAFE_V01: Stepan's small iron safe, 0.55 x 0.70 x 0.50 m. Door turns on its hinge (+Y, up to 105 degrees), it carries the handle and four
number wheels, each an own child: 36 degrees around X for every digit."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

HX, HY = -.212, -.262                       # the hinge pin
WZ, WY, WR = .438, -.2615, .0240            # the wheels
WX = [-.0435, -.0145, .0145, .0435]


def build(p):
    q = p.q
    box(p, "body", (.55, .50, .665), (0, 0, .3675), mat="green", c=.012, skip="y- z-", weak={"y+": .30, "x-": .72, "x+": .72, "z+": .85}, keep=p.lod < 2)
    o = .012 if p.lod < 2 else 0
    frame = [(-.275 + o, .035 + o, .275 - o, .70 - o, -.25), (-.208, .0945, .208, .6405, -.25), (-.205, .0975, .205, .6375, -.247), (-.205, .0975, .205, .6375, -.200), (-.190, .1125, .190, .6225, -.200)]
    if p.lod: frame = [frame[0], (*frame[2][:4], -.25)] + frame[3:]
    loops(p, "frame", frame, "front", dens=1.2)
    loops(p, "room", [(-.190, .1125, .190, .6225, -.200), (-.190, .1125, .190, .6225, .205)], "inner", close=True, dens=.62)
    if p.lod < 2:
        box(p, "shelf", (.378, .355, .010), (0, .020, .372), mat="inner", c=.0015, dens=.7, skip="x- x+ y+")
        box(p, "shelf lip", (.378, .008, .024), (0, -.157, .366), mat="inner", c=.002, dens=.9, skip="x- x+")
        for x in (-1, 1):
            for y in (-1, 1): box(p, f"foot{x}{y}", (.082, .082, .050), (x * .212, y * .187, .025), mat="iron", c=.007, skip="z- z+", share="foot", dens=.7)
        box(p, "cornice", (.556, .506, .016), (0, 0, .679), mat="green", c=.005, skip="z- z+", dens=.8, weak={"y+": .4})
    if p.lod == 0:
        for i, z in enumerate((.17, .3675, .565)): lathe(p, f"hole{i}", [(.0145, 0), (0, 0)], 10, "dark", (.2046, -.2235, z), (0, -90, 0), share="hole", dens=.6)
        for i, (x, z) in enumerate([(a, b) for a in (-.240, .240) for b in (.066, .220, .3675, .515, .669)]): nail(p, f"rivet{i}", (x, -.2495, z), (90, 0, 0), .0082, .0045, "iron", "rivet", 8)

    with p.group("Door", pivot=(HX, HY, 0), pose=(0, 0, -104)):
        box(p, "slab", (.405, .053, .535), (0, -.2315, .3675), mat="front", c=.005, dens=1.2, weak={"y+": .6}, keep=p.lod < 2)
        if p.lod < 2:
            rim = [(-.1965, .1055, .1965, .6295, -.2578), (-.1935, .1085, .1935, .6265, -.2645), (-.1710, .1310, .1710, .6040, -.2645), (-.1670, .1350, .1670, .6000, -.2578)]
            loops(p, "rim", rim if p.lod == 0 else [rim[0], (*rim[0][:4], -.2645), (*rim[3][:4], -.2645), rim[3]], "front", dens=1.2)
        lock = [(-.081, .3955, .081, .4805, -.2578), (-.081, .3955, .081, .4805, -.2750), (-.0775, .3990, .0775, .4770, -.2785), (-.0600, .4215, .0600, .4545, -.2785), (-.0590, .4225, .0590, .4535, -.2765), (-.0590, .4225, .0590, .4535, -.2600)]
        loops(p, "lock", lock if p.lod == 0 else [lock[0], (*lock[0][:4], -.2785), (*lock[3][:4], -.2785), lock[5]] if p.lod == 1 else [lock[0], (*lock[0][:4], -.2785)], "steel", close=True, dens=1.5)
        if p.lod < 2:
            box(p, "plate", (.112, .003, .0355), (0, -.2590, .5475), mat="plate", c=.001, skip="y+", dens=1.9)
            box(p, "bolt box", (.330, .013, .440), (.012, -.1985, .3675), mat="inner", c=.004, skip="y-", dens=.65)
            for i, z in enumerate((.17, .3675, .565)): lathe(p, f"bolt{i}", [(.0120, 0), (.0120, .0042), (.0098, .0060), (0, .0060)] if p.lod == 0 else [(.012, 0), (.012, .006), (0, .006)], q(10, 5), "steel", (.2020, -.2235, z), (0, 90, 0), share="bolt")
            for i, z in enumerate((.190, .545)):
                pin = [(0, -.040), (.0088, -.0395), (.0118, -.0370), (.0118, -.0135), (.0098, -.0125), (.0098, -.0115), (.0118, -.0105), (.0118, .0125), (.0098, .0135), (.0098, .0145), (.0118, .0155), (.0118, .0370), (.0088, .0395), (0, .040)]
                lathe(p, f"hinge{i}", pin if p.lod == 0 else [(0, -.04), (.0118, -.038), (.0118, .038), (0, .04)], q(9, 5), "iron", (HX, HY, z), share="hinge", smooth=50, dens=1.2)
                box(p, f"leaf{i}", (.078, .005, .062), (-.1660, -.2600, z), mat="iron", c=.0015, skip="y+", share="leaf", dens=1.2)
        if p.lod == 0:
            for i, (x, z) in enumerate([(a, b) for a in (-.140, .164) for b in (.165, .3675, .570)]): nail(p, f"screw{i}", (x, -.1922, z), (-90, 0, 0), .0065, .003, "iron", "rivet", 6)
            for i, (x, z) in enumerate([(a, b) for a in (-.147, -.185) for b in (.172, .208, .527, .563)][:8]): nail(p, f"tack{i}", (x, -.2624, z), (90, 0, 0), .0045, .002, "iron", "rivet", 5)
            for x in (-1, 1): solid(p, f"mark{x}", [(x * .0615, -.2786, .4335), (x * .0615, -.2786, .4425), (x * .0690, -.2786, .4380), (x * .0650, -.2812, .4380)], [[0, 1, 3], [1, 2, 3], [2, 0, 3]] if x < 0 else [[1, 0, 3], [2, 1, 3], [0, 2, 3]], "red", share=f"mark{x}", flat=89, dens=1.6)
        with p.group("Handle", pivot=(0, -.2640, .305), parent="Door"):
            if p.lod == 2: box(p, "bar", (.150, .016, .018), (0, -.297, .305), mat="worn", share="bar far", own=True)
            else:
                lathe(p, "rose", [(.0300, 0), (.0295, .0030), (.0240, .0062), (.0135, .0082), (.0100, .0120), (.0092, .0260), (.0120, .0290), (.0120, .0420), (.0090, .0450), (0, .0455)] if p.lod == 0 else [(.030, 0), (.024, .006), (.010, .012), (.0092, .045), (0, .045)], q(14, 7), "worn", (0, -.2575, .305), (90, 0, 0), dens=1.3)
                arm = [(0, -.0785), (.0062, -.0770), (.0098, -.0715), (.0098, -.0660), (.0060, -.0600), (.0052, -.0540), (.0066, -.0300), (.0084, -.0100), (.0084, .0100), (.0066, .0300), (.0052, .0540), (.0060, .0600), (.0098, .0660), (.0098, .0715), (.0062, .0770), (0, .0785)]
                lathe(p, "bar", arm if p.lod == 0 else [(0, -.0785), (.0090, -.070), (.0058, -.055), (.0082, 0), (.0058, .055), (.0090, .070), (0, .0785)], q(9, 5), "worn", (0, -.2930, .305), (0, 90, 0), smooth=80, dens=1.3)
        if p.lod < 2:
            for i, x in enumerate(WX):
                with p.group(f"Wheel{i + 1}", pivot=(x, WY, WZ), parent="Door"):
                    ring = [(.0195, -.0098), (.0218, -.0098), (WR, -.0076), (WR, .0076), (.0218, .0098), (.0195, .0098)] if p.lod == 0 else [(WR, -.0088), (WR, .0088)]
                    lathe(p, "wheel", ring, 10, "dial", (x, WY, WZ), (0, 90, 0), share="wheel", smooth=20, dens=3.0)


def marks(t):
    x, y, z = t.xyz(t.pos); return t.image(f"{OUT}/masks/safe_front.png", (x + .275) / .55, z / .70)


def dial(t):
    x, y, z = t.xyz(t.pos); a = t.math("ARCTAN2", WZ - z, WY - y) / tau; u = (x - WX[0]) / .0155 + .5
    ink = t.image(f"{OUT}/masks/dial.png", u, 1.0 - (a + 1.05).fract())[0]; n, f = t.noise(t.loc, 90, 4), t.noise(t.loc, 260, 3); ed = t.edge(.0016)
    w = t.step((u - .5).abs() + n * .10, .455, .505); c = t.mix(n, hx("#B9AC86"), hx("#D3C9A6")); c = t.mix(t.step(n + f * .4, .72, .95) * .6, c, hx("#7A6338"))
    ink = ink * t.step(f, .22, .34); c = t.mix(ink * .96, c, hx("#0D0C0B")); m = (w + t.step(ed + f * .3, .55, .8) * .7).sat(); c = t.mix(m, c, t.mix(f, hx("#6F5B34"), hx("#A98C55")))
    return Skin(color=c, metal=m * .85, rough=t.lerp(m, .46, .38), h=ink * -.00025 + f * .00005, bev=.0008)


def plate_skin(t):
    k = brass(t, .55); x, y, z = t.xyz(t.pos); ink = t.image(f"{OUT}/masks/safe_plate.png", (x + .06) / .12, (z - .5475 + .02) / .04)[2]
    k["color"] = t.mix(ink * .35, k["color"], hx("#D9BE88")); k["h"] = k["h"] + ink * .0007; k["rough"] = t.lerp(ink * .6, k["rough"], .30); return k


p = Prop("DH_SAFE_V01"); p.ground = 0
GREEN = dict(base="#46544A", under="#6B4232", chips=.47, rust=.52, grime=.6, rough=.50)
p.mats = dict(green=lambda t: paint(t, **GREEN, low=(.03, .13)), front=lambda t: paint(t, **GREEN, marks=marks(t), low=(.03, .11)), inner=lambda t: paint(t, "#7E7A66", "#6B4232", .43, .55, .75, .62, 1.0, None, .2),
              steel=lambda t: iron(t, ("#2F3536", "#4B5254"), .42, 0, .7, .36, 0, 1.3), iron=lambda t: iron(t, ("#2F3536", "#4B5254"), .60, .15, 1.0, .42), worn=lambda t: iron(t, ("#3E4446", "#6A7274"), .30, 0, .3, .30, 0, 2.0),
              dial=dial, plate=plate_skin, dark=plain("#0B0A09", 0, .95, .1), red=plain("#9A2A1C", 0, .55, .3))
SHOTS = {"near day": dict(eye=(.34, -1.25, 1.02), at=(0, -.05, .36), fov=36), "lock day": dict(eye=(.10, -.68, .62), at=(0, -.26, .42), fov=34), "open day": dict(eye=(.40, -1.35, .95), at=(-.12, -.1, .36), fov=42, pose={"Door": (0, 0, -100), "Handle": (0, 90, 0), "Wheel1": (-36, 0, 0), "Wheel2": (-72, 0, 0)}),
         "near torch": dict(eye=(.25, -1.30, 1.20), at=(0, -.05, .38), fov=38, light="torch"), "5m torch": dict(eye=(.9, -4.8, 1.62), at=(0, 0, .35), fov=20, light="torch"), "5m day": dict(eye=(.9, -4.8, 1.62), at=(0, 0, .35), fov=20),
         "back day": dict(eye=(-1.0, .9, 1.0), at=(0, 0, .35), fov=38), "tier1": dict(eye=(.34, -1.25, 1.02), at=(0, -.05, .36), fov=36, lod=1), "tier2": dict(eye=(.34, -1.25, 1.02), at=(0, -.05, .36), fov=36, lod=2)}
if __name__ == "__main__": run(p, build, "Safe", SHOTS)
