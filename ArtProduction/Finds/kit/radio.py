"""DH_LOOT_RADIO_V01: a small transistor radio of dark red bakelite, 22 cm wide, ivory grille, brass round the dial, a leather handle, the aerial drawn out half way."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
X, H, D0, D1, Z0 = .1100, .1320, -.0290, .0290, .0030


def frame(x0, x1, z0, z1, r, k):
    P = []
    for cx, cz, a in ((x1 - r, z0 + r, -90), (x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180)): P += [(cx + r * cos(radians(a + 90 * i / k)), cz + r * sin(radians(a + 90 * i / k))) for i in range(k + 1)]
    return P


def build(p):
    K = p.lod; n = p.q(22, 14, 8); k = p.q(4, 2, 1); p.near = (.008, .024); O = frame(-X, X, Z0, H, .0240, k)
    plate(p, "case", O, D1 - D0, "bake", (0, D1, 0), (90, 0, 0), c=.0045 if K == 0 else 0, smooth=45, dens=1.0)
    if K < 2: sweep(p, "seam", [(x, .0060, z) for x, z in frame(-X - .0004, X + .0004, Z0 - .0004, H + .0004, .0244, k)], rect(.0024, .0034), "nickel", up=(0, 1, 0), closed=True, smooth=45, dens=.7)
    for s in (-1, 1): box(p, f"foot{s}", (.0200, .0420, .0034), (s * .0680, 0, .0017), mat="rubber", c=0, skip="z+", share="foot", dens=.6) if K < 2 else None
    # grille
    gx0, gx1, gz0, gz1 = -.0980, .0060, .0200, .1160
    box(p, "dark", (gx1 - gx0, .0008, gz1 - gz0), ((gx0 + gx1) / 2, D0 - .0003, (gz0 + gz1) / 2), mat="cloth" if K < 2 else "slats", c=0, skip="y+ x+ x- z+ z-", dens=.7, own=K == 2)
    if K < 2:
        m = 9 if K == 0 else 6
        for i in range(m): box(p, f"slat{i}", (gx1 - gx0 - .0020, .0034, (gz1 - gz0) / m * .56), ((gx0 + gx1) / 2, D0 - .0022, gz0 + (gz1 - gz0) * (i + .5) / m), mat="ivory", c=0, skip="y+ x+ x-", share=f"slat{i % 3}", smooth=30, dens=.9)
        sweep(p, "rim", [(x, D0 - .0022, z) for x, z in frame(gx0 - .0010, gx1 + .0010, gz0 - .0010, gz1 + .0010, .0070, p.q(2, 1))], rect(.0030, .0052), "ivory", up=(0, 1, 0), closed=True, smooth=45, dens=.9)
    # dial
    with p.at((.0590, D0, .0790), (90, 0, 0)):
        lathe(p, "bezel", [(.0400, -.0005), (.0400, .0045), (.0385, .0062), (.0358, .0062), (.0345, .0036)] if K == 0 else [(.0400, 0), (.0392, .0060), (.0348, .0052)] if K == 1 else [(.0400, 0), (.0370, .0055)], n, "brass", smooth=45)
        lathe(p, "dial", [(.0350, .0034), (.0150, .0044), (0, .0046)] if K == 0 else [(.0350, .0044), (0, .0050)], n, "flat dial", smooth=80, dens=1.35, flat=9)
        if K < 2: plate(p, "pointer", [(-.0009, -.0100), (.0009, -.0100), (.0011, .0220), (0, .0290), (-.0011, .0220)], .0010, "red", (0, 0, .0052), (0, 0, 38), back=False, smooth=30, dens=1.2)
        lathe(p, "tune", [(.0118, .0040), (.0114, .0140), (.0098, .0156), (0, .0162)] if K == 0 else [(.0118, .0040), (.0110, .0150), (0, .0160)], p.q(16, 9, 6), "grip", smooth=40, dens=1.1)
    for i, x in enumerate((.0350, .0830)):
        with p.at((x, D0, .0245), (90, 0, 0)): lathe(p, f"knob{i}", [(.0088, -.0005), (.0086, .0088), (.0074, .0100), (0, .0104)] if K == 0 else [(.0088, 0), (.0082, .0098), (0, .0104)], p.q(14, 8, 5), "grip", share="knob", smooth=40, dens=1.1)
    # handle
    for s in (-1, 1): lathe(p, f"post{s}", [(.0058, -.0010), (.0058, .0070), (.0044, .0084), (0, .0088)] if K == 0 else [(.0058, 0), (.0050, .0084), (0, .0088)], p.q(10, 6, 4), "brass", (s * .0760, .0040, H), share="post", smooth=45)
    A = [(-.0810, .0040, H + .0050), (-.0720, .0040, H + .0072), (-.0520, .0040, H + .0165), (-.0260, .0040, H + .0215), (0, .0040, H + .0228), (.0260, .0040, H + .0215), (.0520, .0040, H + .0165), (.0720, .0040, H + .0072), (.0810, .0040, H + .0050)]
    sweep(p, "handle", A if K == 0 else [A[0], A[2], A[4], A[6], A[8]] if K == 1 else [A[0], A[4], A[8]], rect(.0150, .0036, .0010) if K == 0 else rect(.0150, .0036), "strap", up=(0, 0, 1), smooth=60, dens=.8)
    # aerial
    a = V((.0985, .0170, H - .0060)); d = V((.36, .10, .93)).normalized(); at = lambda q: tuple(a + d * q)
    if K == 0:
        for name, q0, q1, r in (("tube", 0, .0420, .0027), ("mid", .0415, .0800, .0019), ("thin", .0795, .1120, .0012)): sweep(p, name, [at(q0), at(q1)], round_(r, 6), "nickel", smooth=70, dens=1.0)
        lathe(p, "tip", [(0, -.0030), (.0026, -.0014), (.0026, .0014), (0, .0030)], 7, "nickel", at(.1130), smooth=80); lathe(p, "socket", [(.0060, -.0010), (.0058, .0034), (.0036, .0044)], 9, "nickel", (a.x + .0005, a.y, H), smooth=45)
    else: sweep(p, "aerial", [at(0), at(.0600), at(.1150)], round_(.0024, p.q(6, 4, 3)), "nickel", own=True, scale=[1, .8, .55], smooth=70, dens=1.0)


NI = ("#D6D4CC", "#6E6A60")
def bakelite(t):
    P, L = t.pos, t.loc; big, mid, fine = t.noise(P, 16, 5, .6, 1.2), t.noise(P, 70, 5), t.noise(L, 900, 2); ed, cav = t.edge(.0032), t.cavity(.012); c = t.mix(t.step(big, .35, .70), hx("#2E0D09"), hx("#5A1A10")); c = t.mix(t.step(mid, .60, .85) * .35, c, hx("#7A2C18"))
    dull = t.step(t.up(), .4, .95) * .45 + t.step(big + mid * .3, .55, .9) * .30; c = t.mix(dull * .55, c, hx("#7A5C4A")); c = t.mix(t.step(ed + mid * .35, .42, .80) * .65, c, hx("#9A5A3C")); c = t.mix(t.step(cav + mid * .2, .30, .85) * .85, c, hx("#1A120C"))
    scr = t.step(t.noise(L, (60, 1500, 700), 2), .68, .74); c = t.mix(scr * .30, c, hx("#A8806A")); return Skin(color=c, metal=0.0, rough=t.lerp(dull.sat(), .20, .55) + fine * .05 + scr * .15, h=mid * .00005 - scr * .00005, bev=.0012)
def ivory(t):
    P, L = t.pos, t.loc; big, mid = t.noise(P, 30, 4), t.noise(P, 160, 4); ed, cav = t.edge(.0016), t.cavity(.006); c = t.mix(big, hx("#E4D6AE"), hx("#C9B27C")); c = t.mix(t.step(cav + mid * .3, .35, .9) * .9, c, hx("#3E2F1C")); chip = t.step(ed + mid * .6, .70, .80); c = t.mix(chip, c, hx("#B8904A")); return Skin(color=c, metal=chip * .9, rough=t.lerp(chip, .36, .30), h=chip * -.0001 + mid * .00004, bev=.0007)
def dial(t):
    x, y, z = t.xyz(t.loc); q = t.image(OUT + "/masks/radio_dial.png", x / .0720 + .5, y / .0720 + .5); big, mid = t.noise(t.pos, 50, 4), t.noise(t.pos, 220, 4); rr = (x * x + y * y) ** .5; c = t.mix(big, hx("#F0E4BE"), hx("#D9C48C")); c = t.mix(t.step(rr, .026, .036) * t.step(big + mid * .3, .4, .9) * .75, c, hx("#8A6A38")); c = t.mix(q[0], c, hx("#22160E")); c = t.mix(q[1], c, hx("#A8261A")); return Skin(color=c, metal=0.0, rough=.13 + mid * .06, h=mid * .00002, bev=.0004)
def grip(t):
    x, y, z = t.xyz(t.pos); a, b, h = t.xyz(t.loc); k = ivory(t); w = t.math("ARCTAN2", b, a); return k


p = Prop("DH_LOOT_RADIO_V01")
p.mats = {"bake": bakelite, "nickel": lambda t: metal(t, *NI, tarnish=.40, shine=.18, bev=.0005, reach=.003), "brass": lambda t: metal(t, "#E2B768", "#7A5A2A", tarnish=.40, shine=.20, bev=.0006), "rubber": plain("#22211F", 0, .9, .3, .0002, .001, 90), "cloth": plain("#3A2A1A", 0, .95, .35, .0003, .0006, 900), "slats": ivory, "ivory": ivory, "flat dial": dial, "red": plain("#A8261A", 0, .4, .2, .0001, .0004, 200), "grip": grip, "strap": strap}
if __name__ == "__main__": run(p, build, "Radio", {}, spp=(6, 4, 8))
