"""DH_TORCH_ANGLE: the flashlight in the player's hand, an old army one whose lamp sits at a right angle on the tube. The middle of the glass is the pivot, the
light leaves along +Z of Unity (here +Y), the tube hangs down. The fist closes between .055 and .135 m below the middle, nothing sticks out more than 2 mm there.
Child Glass: mirror and bulb with an own material, _EmissionColor lights them."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

SIDE = 1                                    # the switch: 1 on the +X side, -1 on the -X side
AX, R = -.034, .0175                        # the middle line of the tube behind the glass, its radius
RIM = [(-.0536, .0205), (-.0526, .0228), (-.0504, .0240), (-.0470, .0244), (.01, .0244)]      # outline of the lamp from behind: (y, radius)


def lamp_radius(y):
    for (a, r), (b, s) in zip(RIM, RIM[1:]):
        if y <= b: return r + (s - r) * max(0, y - a) / (b - a)
    return RIM[-1][1]


def wrapped(q):
    """the tape goes over the strip of the clip, and nobody wound it straight"""
    d = V((q.x, q.y - AX, 0)); a = math.atan2(q.x, -d.y); r = d.length
    if r > .0179: r += .0014 * min(1, max(0, 1 - abs(a) / .62) * 1.9)
    d = d.normalized() * r; return (d.x, AX + d.y, q.z + .0005 * sin(3 * a + 1 + q.z * 900) + .0003 * sin(7 * a + q.z * 400))


def build(p):
    n, m, near = p.q(30, 14, 7), p.q(24, 12, 6), p.lod == 0
    lay, tube = (-90, 0, 0), dict(at=(0, AX, 0), start=-pi / 2)
    # the lamp: a pressed back, a drawn shell with a crimped ring, a screwed ring in front
    lathe(p, "back", [(0, -.0522), (.0166, -.0522), (.0177, -.0533), (.0205, -.0536), (.0228, -.0526), (.0240, -.0504)] if near else [(0, -.0530), (.0205, -.0536), (.0240, -.0504)] if p.lod == 1 else [(0, -.0534), (.0240, -.0520)], n, "back", (0, 0, 0), lay, start=pi / 2, flat=9)
    lathe(p, "shell", [(.0240, -.0504), (.0244, -.0470), (.0244, -.0442), (.0252, -.0435), (.0252, -.0411), (.0244, -.0404), (.0244, -.0128)] if near else [(.0240, -.0504 if p.lod == 1 else -.0520), (.0244, -.0128)], n, "shell", (0, 0, 0), lay, start=pi / 2)
    lathe(p, "bezel", [(.0244, -.0156), (.0262, -.0144), (.0267, -.0132), (.0267, -.0012), (.0262, .0008)] if near else [(.0244, -.0156), (.0267, -.0138), (.0265, .0008)] if p.lod == 1 else [(.0265, -.0156), (.0265, .0008)], n, "bezel", (0, 0, 0), lay, start=pi / 2)
    lathe(p, "lip", [(.0262, .0008), (.0250, .0018), (.0228, .0018), (.0217, .0008), (.0212, -.0026)] if near else [(.0265, .0008), (.0238, .0018), (.0212, -.0020)] if p.lod == 1 else [(.0265, .0008), (.0212, .0004)], n, "lip", (0, 0, 0), lay, start=pi / 2, flat=9)
    # the tube, its collar and the cap that is screwed on below
    lathe(p, "tube", [(R, -.1560), (R, -.0576), (R + .0008, -.0568), (R + .0008, -.0556), (R, -.0548), (R, -.0120)] if near else [(R, -.1560), (R, -.0120)], m, "tube", dens=.86, **tube)
    if p.lod < 2: lathe(p, "collar", [(.0174, -.0323), (.0193, -.0315), (.0200, -.0305), (.0200, -.0277), (.0193, -.0267), (.0174, -.0259)] if near else [(.0174, -.0323), (.0199, -.0310), (.0199, -.0272), (.0174, -.0259)], m, "collar", **tube)
    lathe(p, "cap bottom", [(0, -.1688), (.0118, -.1688), (.0162, -.1680), (.0184, -.1661)] if near else [(0, -.1688), (.0184, -.1661)], m, "cap", flat=9, **tube)
    lathe(p, "cap", [(.0184, -.1661), (.0190, -.1643), (.0190, -.1546), (.0184, -.1530), (.0172, -.1522)] if near else [(.0184, -.1661), (.0190, -.1640), (.0186, -.1530), (.0172, -.1522)] if p.lod == 1 else [(.0184, -.1661), (.0184, -.1522)], m, "cap", **tube)
    # old cloth tape round the lower end, it also holds the foot of the clip
    T_ = [(.0174, -.1505), (.0183, -.1500), (.0185, -.1441), (.0182, -.1435), (.0186, -.1379), (.0183, -.1371), (.0186, -.1294), (.0174, -.1287)]
    lathe(p, "tape", T_ if near else [T_[0], T_[1], T_[6], T_[7]] if p.lod == 1 else [(.0186, -.1505), (.0186, -.1287)], m, "tape", smooth=60, **tube).bend(wrapped)
    if near:
        a = [(50, .0189), (63, .0191), (75, .0198), (86, .0213)]; sweep(p, "tape end", [(r * sin(radians(w)), AX - r * cos(radians(w)), -.1402 - .0004 * i) for i, (w, r) in enumerate(a)], rect(.0004, .0102), "tape", up=(0, 0, 1), smooth=60, dens=.9)
        # solder where the tube goes into the lamp
        w = .0180; ring = []
        for i in range(m): x, y = w * cos(tau * i / m), AX + w * sin(tau * i / m); ring.append((x, y, -sqrt(lamp_radius(y) ** 2 - x * x)))
        sweep(p, "solder", ring, round_(.0012, 4), "solder", closed=True, smooth=80, dens=.8)
        with p.at((0, AX, -.0291), (0, 0, -38)): nail(p, "collar screw", (.0198, 0, 0), (0, 90, 0), .0023, .0013, "screw", "screw", 8, 1.6)
        for i, (w, s) in enumerate(((90, 20), (210, 75), (330, -35))):      # three screws hold the back
            with p.at((.0193 * cos(radians(w)), -.0533, .0193 * sin(radians(w))), (90, 0, 0)):
                with p.at((0, 0, 0), (0, 0, s)): nail(p, f"screw{i}", (0, 0, 0), (0, 0, 0), .0021, .0011, "screw", "screw", 8, 1.6)
    # the clip: one bent sheet, flat on the tube where the hand is, a hook above it
    b = AX - R - .0005; P = [(b, -.1400), (b, -.0372), (b - .0004, -.0352), (b - .0018, -.0338), (b - .0040, -.0335), (b - .0060, -.0347), (b - .0068, -.0370), (b - .0066, -.0445), (b - .0060, -.0485), (b - .0068, -.0512), (b - .0090, -.0534)]
    if p.lod: P = [P[i] for i in ((0, 1, 3, 5, 8, 10) if p.lod == 1 else (0, 3, 5, 10))]
    sweep(p, "clip", [(0, y, z) for y, z in P], rect(.0010, .0095), "steel", up=(1, 0, 0), smooth=50, scale=[(1, 1)] * (len(P) - 2) + [(1, .96), (1, .74)])
    # the ring to hang it up
    if p.lod < 2:
        if near: sweep(p, "staple", [(-.0040, AX, -.1684), (-.0040, AX, -.1712), (-.0022, AX, -.1724), (.0022, AX, -.1724), (.0040, AX, -.1712), (.0040, AX, -.1684)], round_(.0009, 5), "steel", up=(0, 1, 0), smooth=80, caps=(0, 0))
        k = p.q(14, 8)
        with p.at((0, AX, -.1706), (9, 0, 14)): sweep(p, "ring", [(0, .0085 * sin(tau * i / k), -.0085 + .0085 * cos(tau * i / k)) for i in range(k)], round_(.0009, p.q(4, 3)), "steel", up=(1, 0, 0), closed=True, smooth=80)
    # the switch: slide in its guard, below it the small button for signals
    with p.at((0, AX, 0), (0, 0, 0 if SIDE > 0 else 180)):
        box(p, "switch", (.0060, .0150, .0210), (.0193 - .0030, 0, -.0437), mat="switch", c=.0011, skip="x-", smooth=40)
        if p.lod < 2:
            k = p.q(5, 3); G = [(.0204, .0050 * cos(pi * i / (k - 1) + h), -.0408 + g * .0016 + .0050 * sin(pi * i / (k - 1) + h)) for g, h in ((1, 0), (-1, pi)) for i in range(k)]
            sweep(p, "guard", G, rect(.0016, .0030, 0), "switch", up=(1, 0, 0), closed=True, smooth=40)
            box(p, "slide", (.0040, .0064, .0056), (.0204, 0, -.0396), mat="slide", c=.0007, skip="x-", smooth=40)
            if near: lathe(p, "button seat", [(.0032, -.0006), (.0031, .0008), (.0025, .0009), (.0023, .0002)], 10, "steel", (.0193, 0, -.0510), (0, 90, 0), smooth=50, flat=9, dens=1.2)
            lathe(p, "button", [(.0022, -.0002), (.0021, .0016), (.0014, .0021), (0, .0022)] if near else [(.0028, -.0002), (.0022, .0018), (0, .0021)], p.q(10, 6), "button", (.0193, 0, -.0510), (0, 90, 0), smooth=70, flat=9, dens=1.6)
    # the plate on the back of the lamp
    if p.lod < 2:
        w, h, c = .0128, .0066, .0018 if near else 0; O = [(w - c, -h), (w, -h + c), (w, h - c), (w - c, h), (-w + c, h), (-w, h - c), (-w, -h + c), (-w + c, -h)] if near else [(w, -h), (w, h), (-w, h), (-w, -h)]
        plate(p, "plate", O, .0010 if near else .0022, "plate", (0, -.0520, .0010), (90, 0, 0), .0002, back=False, dens=1.5)
        for i, (x, z) in enumerate(((-.0108, .0046), (.0108, .0046), (.0108, -.0046), (-.0108, -.0046))): nail(p, f"rivet{i}", (x, -.0529, .0010 + z), (90, 0, 0), .0011, .0007, "plate", "rivet", 6, 1.6)
    # mirror and bulb
    with p.group("Glass", pivot=(0, 0, 0)):
        lathe(p, "mirror", [(.0219, -.0022), (.0186, -.0084), (.0118, -.0134), (.0020, -.0160)] if near else [(.0219, -.0018), (.0118, -.0130), (0, -.0160)] if p.lod == 1 else [(.0219, -.0012), (0, -.0030)], p.q(24, 14, 7), "mirror", (0, 0, 0), lay, start=pi / 2, smooth=80, flat=99)
        if near: lathe(p, "socket", [(.0036, -.0160), (.0035, -.0118), (.0024, -.0110)], 9, "socket", (0, 0, 0), lay, smooth=50)
        if p.lod < 2: lathe(p, "bulb", [(.0023, -.0112), (.0039, -.0082), (.0037, -.0056), (.0021, -.0038), (0, -.0033)] if near else [(.0034, -.0150), (.0039, -.0070), (0, -.0033)], p.q(9, 5), "bulb", (0, 0, 0), lay, smooth=80, flat=0)


# ---------------------------------------------------------------- paint, at the scale of something 40 cm before the eye

OD = "#4F4F31"


def army(t, worn=.5, rust=.5, grime=.5, relief=None, seam=None, hand=None, grease=None, rub=None):
    """olive drab over red primer over steel. relief: (shape 0..1, height in metres), seam: 0..1 where the two halves meet, hand: scratches out of masks.py, rub: 0..1 where it lost its paint first"""
    P = t.pos; x, y, z = t.xyz(P); cav, ed = t.cavity(.0045), t.edge(.0015)
    big, mid, hi_, fine = t.noise(P, 26, 4), t.noise(P, 105, 5), t.noise(P, 390, 5, .62), t.noise(P, 1500, 3)
    field = hi_ * .60 + mid * .22 + ed * .50 + (worn - .5) * .34
    if relief: field = field + (relief[0] - .6) * .13
    if hand: field = field + hand[0] * .36
    if rub: field = field + rub * .13
    one, two = t.step(field, .580, .600), t.step(field, .625, .650)
    c = t.mix(big, t.dim(hx(OD), .80), t.dim(hx(OD), 1.18)); c = t.mix(t.step(mid, .42, .74) * .32, c, hx("#7A785C")); c = t.mix(t.step(t.up(), .4, .95) * .22, c, hx("#858267"))
    if grease: c = t.mix(grease * t.step(mid + big * .3, .4, .8) * .55, c, hx("#1E1C12"))
    low = t.step(cav * .95 + mid * .35 + ((relief[0].inv() * .30) if relief else 0.0), .36, .84); c = t.mix(low * grime, c, hx("#1D1A12"))
    c = t.mix(t.step(field + (rust - .5) * .2, .540, .605) * .45, c, hx("#45301F")); c = t.mix(one, c, hx("#4B3527"))
    eat = t.step(mid * .55 + fine * .40 + cav * .30 + (rust - .5) * .8, .50, .64); rusty = t.mix(fine, hx("#38200F"), hx("#7C4A2A"))
    c = t.mix(two, c, t.mix(eat, t.mix(hi_, hx("#7C817F"), hx("#A6AAA7")), rusty)); metal = two * eat.inv() * .96
    ro = t.lerp(t.step(hi_, .3, .7), .50, .66); ro = t.lerp(low * grime, ro, .86); ro = t.lerp(one, ro, .72); ro = t.lerp(two, ro, t.lerp(eat, t.lerp(fine, .26, .42), .9))
    if grease: ro = t.lerp(grease * two.inv(), ro, .40)
    h = mid * .00040 + fine * .000014 - one * .00005 - two * .00006 + two * eat * fine * .00010
    if relief: h = h + relief[0] * relief[1]
    if hand: h = h - hand[0] * .00005
    if seam is not None:
        d = x.abs(); g = t.step(d, .00055, .00020) * seam; s = t.step(d + (hi_ - .5) * .0060 + (mid - .47) * .0110, .0014, .0001) * seam
        c = t.mix(s * .80, c, rusty); c = t.mix(g * .85, c, hx("#130D08")); ro = t.lerp(s, ro, .92); metal = metal * s.inv(); h = h - g * .00050 + t.step(d, .0016, .0006) * seam * .00012
    if hand: c = t.mix(hand[1] * t.step(hi_, .3, .6) * .8, c, rusty)
    return Skin(color=c, metal=metal, rough=ro, h=h, bev=.0005, reach=.03)


def round_the(t, a, b, count, lo=-.25, hi=.45):
    """pads round a ring, so that wet fingers can turn it"""
    return t.step((t.math("ARCTAN2", a, b) * float(count)).sin(), lo, hi)


def marks(t, name, u, v): return t.image(f"{OUT}/masks/{name}.png", u, v)


def tube_marks(t): x, y, z = t.xyz(t.pos); return marks(t, "torch_tube", t.math("ARCTAN2", x, AX - y) * (R / .112) + .5, (z + .170) / .150)


def tube(t):
    x, y, z = t.xyz(t.pos); grip = t.step(z, -.0600, -.0625) * t.step(z, -.1262, -.1240); rib = t.step((z / .0040 * tau).sin(), -.3, .5) * grip
    return army(t, .50, .52, .75, (rib, .00045), t.math("GREATER_THAN", z, -1.0), tube_marks(t), grip)


def shell(t): x, y, z = t.xyz(t.pos); return army(t, .50, .50, .7, None, t.step(y, -.0402, -.0400), marks(t, "torch_head", t.math("ARCTAN2", x, z) * (.0246 / .156) + .5, (y + .055) / .056), None, (t.step(y, -.0462, -.0500) + t.step(z, .0120, .0240) * .55).sat())


def back(t):
    x, y, z = t.xyz(t.pos); r = t.vec("LENGTH", t.join(x, z, 0.0)); return army(t, .47, .48, .85, None, None, marks(t, "torch_back", (x + .026) / .052, (z + .026) / .052), None, t.step(r, .0196, .0228))


def bezel(t):
    x, y, z = t.xyz(t.pos); pads = (round_the(t, x, z, 40) + t.step(y, -.0122, -.0130) + t.step(y, -.0024, -.0016)).sat(); return army(t, .74, .42, .95, (pads, .00055))


def lip(t): return army(t, .80, .40, .8)


def cap(t):
    x, y, z = t.xyz(t.pos); r = t.vec("LENGTH", t.join(x, y - AX, 0.0)); pads = (round_the(t, x, AX - y, 34) + t.step(z, -.1552, -.1546) + t.step(z, -.1634, -.1640)).sat(); slot = t.step(r, .0128, .0132) + t.step(r, .0117, .0113); k = army(t, .76, .60, .95, (pads * t.step(z, -.1690, -.1686), .00050)); return k


def switch(t): return army(t, .67, .50, .95)


def collar(t): return army(t, .69, .55, .95)


def solder(t): return army(t, .52, .56, 1.0)


def steel(t, rust=.45):
    """blackened spring steel, bright where cloth and fingers rub it"""
    P = t.pos; cav, ed = t.cavity(.0035), t.edge(.0010); mid, hi_, fine = t.noise(P, 110, 5), t.noise(P, 420, 5, .6), t.noise(P, 1500, 3)
    bare = t.step(ed * .75 + hi_ * .55 + mid * .15, .50, .66); r = t.step(hi_ * .55 + mid * .40 + cav * .35 + (rust - .5) * .5, .545, .64)
    c = t.mix(mid, hx("#1D2022"), hx("#33373A")); c = t.mix(bare * .9, c, hx("#9DA19F")); c = t.mix(r, c, t.mix(fine, hx("#422416"), hx("#8E5230"))); c = t.mix(t.step(cav, .3, .85) * .75, c, hx("#15120D"))
    return Skin(color=c, metal=t.lerp(r, t.lerp(bare, .75, 1.0), .05), rough=t.lerp(r, t.lerp(bare, t.lerp(hi_, .42, .58), .27), .90), h=mid * .00016 + fine * .00001 + r * fine * .00010, bev=.0003, reach=.03)


def screw(t):
    x = t.xyz(t.loc)[0]; k = steel(t, .50); s = t.step(x.abs(), .00042, .00026); k["h"] = k["h"] - s * .00060; k["color"] = t.mix(s * .9, k["color"], hx("#0E0B08")); k["metal"] = t.lerp(s, k["metal"], .1); k["rough"] = t.lerp(s, k["rough"], .9); return k


def slide(t): z = t.xyz(t.pos)[2]; k = steel(t, .36); k["h"] = k["h"] + (z / .0013 * tau).sin() * .00022; k["color"] = t.mix(t.step((z / .0013 * tau).sin(), .1, -.7) * .75, k["color"], hx("#120F0A")); return k


def tape(t):
    """cotton tape, once white, black at the edges where the glue took the dirt"""
    P, L = t.pos, t.loc; x, y, z = t.xyz(P); a = t.math("ARCTAN2", x, AX - y) * .0185; w = .00105; mid, hi_, fine = t.noise(P, 95, 5), t.noise(P, 340, 5, .62), t.noise(P, 1400, 3)
    u, v = (a / w * tau).sin(), (z / w * tau).sin(); q = (u * v + 1.0) * .5; cav, ed = t.cavity(.0025), t.edge(.0010)
    soil = t.step(mid * .75 + hi_ * .35 + cav * .55, .46, .84); c = t.mix(hi_, hx("#8F856C"), hx("#ACA286")); c = t.mix(soil * .85, c, hx("#3B3223")); c = t.mix(q.inv() * .42, c, hx("#2A2318")); c = t.mix(t.step(cav, .25, .8) * .8, c, hx("#1B160E")); turn_ = 0.0
    for e in (-.1438, -.1375): turn_ = t.step((z - e - (a * 160.0 + 1.0).sin() * .0005).abs() + (hi_ - .5) * .0010, .0011, .0001) + turn_
    ends = t.step(z + (hi_ - .5) * .004, -.1318, -.1288) + t.step(z + (hi_ - .5) * .004, -.1478, -.1503); c = t.mix((turn_ * .70 + ends * .55).sat(), c, hx("#2A2217"))
    return Skin(color=c, metal=0.0, rough=t.lerp(soil, .93, .78), h=q * .00011 + mid * .00030 + hi_ * .00008, bev=.0003, reach=.02)


def nameplate(t):
    x, y, z = t.xyz(t.pos); m = marks(t, "torch_plate", (x + .0128) / .0256, (z - .0010 + .0066) / .0132)[2]; mid, hi_, fine = t.noise(t.pos, 130, 5), t.noise(t.pos, 460, 5, .6), t.noise(t.pos, 1700, 3); cav, ed = t.cavity(.0022), t.edge(.0009)
    old = t.step(hi_ * .5 + mid * .5 + cav * .5 - ed * .3, .40, .66); c = t.mix(hi_, hx("#96773F"), hx("#B7955A")); c = t.mix(old * .85, c, t.mix(fine, hx("#40391F"), hx("#54513A"))); c = t.mix(m * .92, c, hx("#17130B"))
    return Skin(color=c, metal=t.lerp((old * .8 + m).sat(), 1.0, .25), rough=t.lerp((old + m).sat(), t.lerp(fine, .28, .40), .74), h=mid * .00010 - m * .00016 - old * .00001, bev=.0003, reach=.02)


def glow(t, k, amount, warm=0.0): k["glow"] = t.dim(t.mix(warm, hx("#FFF1D2"), hx("#F3C27A")), amount); return k


def mirror(t):
    """silver on brass, spotted with age; lit it is brightest round the bulb"""
    x, y, z = t.xyz(t.pos); r = t.vec("LENGTH", t.join(x, z, 0.0)); mid, hi_ = t.noise(t.pos, 170, 4), t.noise(t.pos, 700, 4); ring = ((r / .0021 * tau).sin() + 1.0) * .5
    spot_ = t.step(hi_ * .6 + mid * .4 + t.step(r, .014, .0215) * .12, .60, .72); dust = t.step(mid, .45, .8) * .30
    c = t.mix(ring * .35, hx("#C4C6BF"), hx("#AEB0A8")); c = t.mix(spot_ * .75, c, hx("#4C4130")); c = t.mix(dust, c, hx("#8D8468"))
    k = Skin(color=c, metal=t.lerp(spot_ * .7, 1.0, .1), rough=t.lerp((spot_ + dust).sat(), .16, .55), h=ring * .00006 + mid * .00008, bev=.0004, reach=.02)
    hot = t.step(r, .0215, .0030) ** 1.4; return glow(t, k, (t.lerp(hot, .40, 1.0) * t.lerp(ring, .80, 1.0) * t.lerp(spot_, 1.0, .45)).sat(), hot.inv())


def bulb(t):
    x, y, z = t.xyz(t.pos); wire_ = t.step((z + .0002).abs(), .00045, .00015) * t.step(x.abs(), .0026, .0020); c = t.mix(t.step(y, -.0080, -.0045), hx("#6F6B5C"), hx("#B9B4A2")); c = t.mix(wire_, c, hx("#2A2017")); return glow(t, Skin(color=c, metal=0.0, rough=.10, h=0.0, bev=.0003, reach=.012), 1.0)


def socket(t): k = brass(t, .55, .36); k["h"] = 0.0; k["bev"] = .0003; k["reach"] = .012; return glow(t, k, .55, .5)


def button(t):
    hi_, mid = t.noise(t.pos, 520, 5), t.noise(t.pos, 150, 4); ed, cav = t.edge(.0010), t.cavity(.0020); off = t.step(ed * .7 + hi_ * .5, .52, .60); c = t.mix(mid, hx("#5E1D16"), hx("#842C20")); c = t.mix(off, c, hx("#8E918E")); c = t.mix(t.step(cav, .25, .8) * .85, c, hx("#140E0A"))
    return Skin(color=c, metal=off, rough=t.lerp(off, .46, .30), h=hi_ * .00002 - off * .00005, bev=.0003, reach=.02)


p = Prop("DH_TORCH_ANGLE"); p.lit = 0
p.mats = dict(tube=tube, shell=shell, back=back, bezel=bezel, lip=lip, cap=cap, collar=collar, solder=solder, switch=switch, steel=steel, screw=screw, slide=slide, tape=tape, plate=nameplate, mirror=mirror, bulb=bulb, socket=socket, button=button)
UP = dict(off=(0, 0, 1.5)); EYE = (.21, -.42, 1.60)
SHOTS = {"near day": dict(eye=EYE, at=(0, -.03, 1.435), fov=26, **UP), "eye day": dict(eye=EYE, at=(.21, .58, 1.60), fov=60, **UP), "eye torch": dict(eye=EYE, at=(0, -.03, 1.435), fov=26, light="torch", power=40, **UP),
         "front day": dict(eye=(.10, .40, 1.51), at=(0, -.02, 1.430), fov=30, **UP), "front lit": dict(eye=(.10, .40, 1.51), at=(0, -.02, 1.430), fov=30, lit=1.6, light="torch", power=14, **UP),
         "side day": dict(eye=(.50, -.03, 1.43), at=(0, -.03, 1.418), fov=26, **UP), "left day": dict(eye=(-.50, -.06, 1.43), at=(0, -.03, 1.418), fov=26, **UP), "back day": dict(eye=(.0, -.50, 1.47), at=(0, -.03, 1.418), fov=26, **UP), "below day": dict(eye=(.22, .22, 1.20), at=(0, -.03, 1.40), fov=34, **UP),
         "tier1": dict(eye=EYE, at=(0, -.03, 1.435), fov=26, lod=1, **UP), "tier2": dict(eye=EYE, at=(0, -.03, 1.435), fov=26, lod=2, **UP), "tier1 front": dict(eye=(.10, .40, 1.51), at=(0, -.02, 1.430), fov=30, lod=1, **UP)}
if __name__ == "__main__": run(p, build, "Torch", SHOTS)
