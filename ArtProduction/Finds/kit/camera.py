"""DH_LOOT_CAMERA_V01: an old folding camera, 14 cm wide, standing open on its door: black leather, nickel edges, dark red bellows. The front (lens) looks to -Y."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
X, D0, D1, H = .0700, -.0040, .0290, .0840; ZC = .0425


def oval(w, y0, y1, k, grow=0.0):
    """the body seen from above: straight sides, round ends; counter-clockwise"""
    r = (y1 - y0) / 2 + grow; c = (y0 + y1) / 2; x = w + grow - r; P = [(x + r * cos(a), c + r * sin(a)) for a in [-pi / 2 + pi * i / k for i in range(k + 1)]]; return P + [(-x + r * cos(a), c + r * sin(a)) for a in [pi / 2 + pi * i / k for i in range(k + 1)]]


def build(p):
    K = p.lod; k = p.q(5, 3, 2); p.near = (.006, .018); n = p.q(20, 12, 8)
    plate(p, "body", oval(X, D0, D1, k), H - .0080, "hide", (0, 0, .0040), own=False, smooth=50, back=False)
    for name, z in (("base", 0.0), ("top", H - .0042)): plate(p, name, oval(X, D0, D1, k, .0009), .0042, "nickel", (0, 0, z), c=.0010, smooth=40, share=None)
    # the frame of the opening and the dark behind the bellows
    if K < 2:
        for s in (-1, 1): box(p, f"side{s}", (.0030, .0032, .0660), (s * .0365, D0 - .0010, ZC), mat="nickel", c=0, skip="y+", share="side", smooth=30)
        for s, z in ((-1, ZC - .0345), (1, ZC + .0345)): box(p, f"cross{s}", (.0760, .0032, .0030), (0, D0 - .0010, z), mat="nickel", c=0, skip="y+", share="cross", smooth=30)
    box(p, "hollow", (.0700, .0012, .0660), (0, D0 - .0003, ZC), mat="black", c=0, skip="y+ x+ x- z+ z-", dens=.4)
    # the door it stands on
    L = .0720; box(p, "door", (.0700, L, .0036), (0, D0 - L / 2 - .0010, .0060), mat="hide", c=0, smooth=30, dens=.75)
    if K < 2:
        box(p, "bed", (.0640, L - .0050, .0010), (0, D0 - L / 2 - .0010, .0083), mat="black", c=0, skip="z-", dens=.7)
        for s in (-1, 1): box(p, f"rail{s}", (.0034, L - .0080, .0022), (s * .0175, D0 - L / 2 - .0010, .0098), mat="nickel", c=0, skip="z- y+", share="rail", smooth=30)
        box(p, "foot", (.0240, .0030, .0060), (0, D0 - L - .0005, .0030), mat="nickel", c=0, smooth=30)
        for s in (-1, 1): sweep(p, f"strut{s}", [(s * .0350, D0 - .0010, .0640), (s * .0345, D0 - .0400, .0100)], rect(.0012, .0040), "nickel", up=(0, .8, .55), share="strut", caps=(0, 0), smooth=30)
    else: box(p, "foot", (.0240, .0030, .0060), (0, D0 - L - .0005, .0030), mat="nickel", c=0, smooth=30)
    # bellows
    y0, y1 = D0 - .0010, D0 - .0560; f = p.q(12, 6, 1); path = [(0, y0 + (y1 - y0) * i / f, ZC + (.0040 * i / f)) for i in range(f + 1)]; sc = []
    for i in range(f + 1): t = i / f; k_ = 1 - t * .42; sc.append(k_ * (1 if i % 2 == 0 or K == 2 else .86))
    sweep(p, "bellows", path, rect(.0620, .0600, .0085) if K < 2 else rect(.0600, .0580), "bellows", up=(0, 0, 1), scale=sc, caps=(0, 0), smooth=24, dens=.9)
    # what carries the lens
    yl = y1; zl = ZC + .0040; O = [(-.0200, -.0215), (.0200, -.0215), (.0235, -.0170), (.0235, .0150), (.0165, .0235), (-.0165, .0235), (-.0235, .0150), (-.0235, -.0170)]
    with p.at((0, yl, zl), (90, 0, 0)):
        plate(p, "board", O, .0030, "black", c=.0007, smooth=40, back=K < 1)
        lathe(p, "shutter", [(.0205, .0028), (.0205, .0085), (.0192, .0098), (.0128, .0098), (.0128, .0145), (.0120, .0152), (.0104, .0152), (.0098, .0128)] if K == 0 else [(.0205, .0028), (.0200, .0098), (.0126, .0099), (.0120, .0150), (.0098, .0150)] if K == 1 else [(.0205, .0028), (.0200, .0100), (.0110, .0150)], n, "flat ring", smooth=40, dens=1.35)
        lathe(p, "lens", [(.0100, .0126), (.0070, .0140), (0, .0147)] if K == 0 else [(.0100, .0146), (0, .0150)], p.q(14, 8, 6), "flat lens", smooth=80, dens=1.1, flat=9)
        if K == 0:
            sweep(p, "lever", [(.0185, .0060, .0060), (.0248, .0092, .0066)], rect(.0024, .0012), "nickel", up=(0, 0, 1), smooth=30); lathe(p, "nut", [(.0022, .0028), (.0022, .0062), (0, .0066)], 7, "nickel", (.0178, -.0165, 0), smooth=40, share="nut"); lathe(p, "nut2", [(.0022, .0028), (.0022, .0062), (0, .0066)], 7, "nickel", (-.0178, -.0165, 0), smooth=40, share="nut")
    if K < 2: box(p, "slide", (.0420, .0080, .0135), (0, yl + .0015, .0175), mat="black", c=0, skip="z-", dens=.8)
    # on top: finder, knob, release
    with p.at((0, 0, H)):
        box(p, "finder", (.0330, .0230, .0150), (-.0040, .0120, .0074), mat="nickel", c=.0016 if K == 0 else 0, skip="z-", smooth=35)
        if K < 2: box(p, "window", (.0190, .0008, .0090), (-.0040, .0003, .0080), mat="flat lens", c=0, skip="y+", share="window"); box(p, "small", (.0060, .0008, .0060), (.0085, .0003, .0080), mat="flat lens", c=0, skip="y+", share="window") if K == 0 else None
        lathe(p, "knob", [(.0040, 0), (.0040, .0022), (.0092, .0026), (.0094, .0088), (.0080, .0098), (0, .0100)] if K == 0 else [(.0092, .0010), (.0092, .0092), (0, .0100)], p.q(18, 9, 6), "knurl", (.0480, .0125, 0), smooth=40)
        if K < 2: lathe(p, "wheel", [(.0070, 0), (.0070, .0034), (0, .0040)], p.q(14, 7), "knurl", (-.0470, .0125, 0), smooth=40); lathe(p, "release", [(.0026, 0), (.0026, .0046), (0, .0052)], p.q(8, 5), "nickel", (.0270, .0070, 0), smooth=50)
    # a strap at one end that has dropped to the ground
    if K < 2:
        S = [(X - .0010, .0125, .0700), (X + .0100, .0125, .0720), (X + .0190, .0110, .0560), (X + .0235, .0070, .0300), (X + .0220, .0010, .0085), (X + .0120, -.0110, .0016), (X - .0040, -.0260, .0012), (X - .0110, -.0450, .0012), (X - .0060, -.0640, .0013)] if K == 0 else [(X - .001, .0125, .0700), (X + .0190, .0110, .0560), (X + .0220, .0010, .0085), (X - .0040, -.0260, .0012), (X - .0060, -.0640, .0013)]
        sweep(p, "strap", S, rect(.0085, .0018), "strap", up=lambda t: (.3, .05, 1) if t > .45 else (1, 0, .25 + t), smooth=70, dens=.8)
    if K == 0:
        for s in (-1, 1): box(p, f"lug{s}", (.0030, .0100, .0060), (s * (X + .0010), .0125, .0700), mat="nickel", c=0, share="lug", smooth=30)


NI = ("#D6D4CC", "#6E6A60")
def nickel(t): return metal(t, *NI, tarnish=.40, shine=.20, bev=.0005, reach=.003)
def knurl(t): x, y, z = t.xyz(t.loc); return metal(t, *NI, tarnish=.42, shine=.24, relief=(x * 2300.0).sin() * .5 + .5, deep=.0004, bev=.0004)
def hide(t):
    L = t.loc; big, mid, fine = t.noise(t.pos, 35, 4), t.noise(L, 240, 4), t.noise(L, 900, 2); cr = t.cells(L, 620, "DISTANCE_TO_EDGE"); ed, cav = t.edge(.0022), t.cavity(.006); w = t.step(ed + mid * .5 + big * .25, .52, .86)
    c = t.mix(mid, hx("#17130F"), hx("#2B241D")); c = t.mix(w * .85, c, hx("#7C5737")); c = t.mix(t.step(big + mid * .25, .68, .92) * .5, c, hx("#4A3A2A")); c = t.mix(t.step(cav, .35, .9) * .6, c, hx("#0C0A08")); return Skin(color=c, metal=0.0, rough=t.lerp(w, .46 + fine * .08, .70), h=t.step(cr, 0, .22) * .00022 + mid * .00010, bev=.0009)
def bellows(t):
    big, mid = t.noise(t.pos, 60, 4), t.noise(t.loc, 420, 4); ed, cav = t.edge(.0026), t.cavity(.006); c = t.mix(mid, hx("#5E1712"), hx("#86241A")); c = t.mix(t.step(ed + mid * .3, .30, .75) * .55, c, hx("#B96A4C")); c = t.mix(t.step(cav + big * .2, .35, .9) * .85, c, hx("#1C0906")); return Skin(color=c, metal=0.0, rough=.62, h=mid * .00016, bev=.0006)
def ring(t):
    x, y, z = t.xyz(t.loc); rr = (x * x + y * y) ** .5; q = t.image(OUT + "/masks/camera_ring.png", x / .0384 + .5, y / .0384 + .5); f = t.step(z, .0090, .0096) * t.step(z, .0108, .0102) * t.step(rr, .0126, .0131); k = metal(t, *NI, tarnish=.35, shine=.18, bev=.0004); black = t.mix(t.noise(t.pos, 200, 3), hx("#0E0E0F"), hx("#1C1B1A"))
    k["color"] = t.mix(f, k["color"], t.mix((q[0] + q[1]).sat(), t.mix(q[2], black, hx("#B02A1C")), hx("#D8D4C6"))); k["metal"] = k["metal"] * f.inv(); k["rough"] = t.lerp(f, k["rough"], .38); return k
def lens(t):
    x, y, z = t.xyz(t.loc); rr = (x * x + y * y) ** .5; c = t.mix(t.step(rr, .001, .0095), hx("#0A0D1C"), hx("#1C2D4E")); c = t.mix(t.step((x * .7 + y * .7 - .0035).abs(), .0022, .0004) * t.step(rr, .0085, .006), c, hx("#6E5C9E")); return Skin(color=c, metal=0.0, rough=.05, h=x * 0.0, bev=.0002)


p = Prop("DH_LOOT_CAMERA_V01")
p.mats = {"hide": hide, "nickel": nickel, "knurl": knurl, "bellows": bellows, "flat ring": ring, "flat lens": lens, "black": lambda t: metal(t, "#1C1B1A", "#0D0C0B", tarnish=.5, shine=.34, bev=.0005), "strap": strap}
if __name__ == "__main__": run(p, build, "Camera", {}, spp=(6, 4, 8))
