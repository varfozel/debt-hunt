"""DH_LOOT_WATCH_V01: a pocket watch of worn gold, 7 cm over the crown, the lid half open with a small photograph in it, its chain beside it on the ground. It lies on its back, the lid stands up behind the dial."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
R, TILT = .0265, -9.0
PATH = [(.0004, -.0395, .0040), (.0065, -.0450, .0016), (.0170, -.0480, .0013), (.0285, -.0440, .0013), (.0370, -.0345, .0013), (.0405, -.0220, .0013), (.0378, -.0095, .0013), (.0372, .0030, .0013), (.0430, .0135, .0013)]


def along(P, step):
    """points at equal distances on a line through P, with its direction"""
    P = [V(q) for q in P]; Q = []
    for i in range(len(P) - 1):
        a, b, c, d = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
        for k in range(12): t = k / 12; Q.append(.5 * ((2 * b) + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    Q.append(P[-1]); out, rest = [], 0.0
    for a, b in zip(Q[:-1], Q[1:]):
        l = (b - a).length
        while rest <= l: out.append((a.lerp(b, rest / l), (b - a).normalized())); rest += step
        rest -= l
    return out


def build(p):
    n = p.q(24, 14, 8); p.near = (.0035, .010); K = p.lod
    with p.at((0, 0, .0009), (TILT * .5, 0, 0)):
        lathe(p, "case", [(0, .0004), (.0165, .0002), (.0236, .0018), (.0262, .0046), (.0265, .0062), (.0258, .0081), (.0247, .0093), (.0234, .0091), (.0229, .0078)] if K == 0 else [(0, .0003), (.0170, .0002), (.0262, .0046), (.0262, .0072), (.0240, .0092), (.0229, .0080)] if K == 1 else [(.0170, .0002), (.0264, .0060), (.0240, .0090)], n, "gold", smooth=50, dens=.8, flat=.0)
        lathe(p, "dial", [(.0231, .0079), (.0140, .0087), (0, .0089)] if K == 0 else [(.0231, .0082), (0, .0088)] if K == 1 else [(.0240, .0088), (0, .0089)], n, "flat dial", smooth=80, dens=1.7, flat=9)
        if K < 2:                                                          # nine minutes past ten; three o'clock points to the crown, so to the front
            for name, a, l, w in (("hour", 304.5, .0118, .0013), ("minute", 54, .0182, .0010)):
                O = [(-w * .5, -.0035), (w * .5, -.0035), (w * .55, l * .30), (w * 1.25, l * .62), (0, l), (-w * 1.25, l * .62), (-w * .55, l * .30)] if K == 0 else [(-w * .8, -.003), (w * .8, -.003), (0, l)]
                plate(p, name, O, .0003, "hand", (0, 0, .0091 if name == "hour" else .0095), (0, 0, -90 - a), back=False, dens=1.6, smooth=30)
        if K == 0: lathe(p, "pin", [(.0012, .0086), (.0012, .0100), (0, .0102)], 6, "gold", smooth=60)
        # crown and bow, towards the front
        lathe(p, "crown", [(.0023, -.0008), (.0023, .0020), (.0039, .0024), (.0041, .0058), (.0032, .0070), (0, .0072)] if K == 0 else [(.0036, -.0004), (.0038, .0062), (0, .0072)], p.q(12, 7, 5), "knurl", (0, -.0262, .0054), (90, 0, 0), smooth=40, dens=1.3)
        if K < 2: m = p.q(12, 7); sweep(p, "bow", [(.0062 * sin(tau * i / m), -.0338 - .0060 * cos(tau * i / m), .0054) for i in range(m)], round_(.0010, p.q(5, 3)), "gold", up=(0, 0, 1), closed=True, smooth=80)
        # the lid, turned up around its hinge at the back
        with p.at((0, .0262, .0094), (-103, 0, 0)):
            lathe(p, "inner", [(0, .0016), (.0215, .0006), (.0240, -.0006), (.0256, -.0011)] if K == 0 else [(0, .0014), (.0256, -.0010)], n, "flat inner", (0, -.0257, 0), smooth=60, dens=1.35, flat=9)
            lathe(p, "outer", [(.0256, -.0011), (.0263, .0004), (.0242, .0024), (.0160, .0034), (0, .0038)] if K == 0 else [(.0258, -.0010), (.0246, .0022), (0, .0036)], n, "flat outer", (0, -.0257, 0), smooth=60, dens=.8, flat=9)
        if K == 0: sweep(p, "hinge", [(-.0062, .0268, .0092), (.0062, .0268, .0092)], round_(.0013, 6), "gold", smooth=70)
    # the chain
    if K == 0:
        for i, (q, d) in enumerate(along(PATH, .0066)): a = math.degrees(math.atan2(d.y, d.x)); ring(p, f"link{i}", q + V((0, 0, .0004)), (28 if i % 2 else -34, -math.degrees(math.asin(d.z)), a), share=f"link{i % 2}")
        q, d = along(PATH, .001)[-1]; bar = V((-d.y, d.x, 0)); sweep(p, "bar", [q + d * .004 - bar * .0085 + V((0, 0, .0002)), q + d * .004 + bar * .0085 + V((0, 0, .0002))], round_(.0011, 5), "gold", smooth=70)
    else: Q = [q for q, d in along(PATH, .011 if K == 1 else .02)]; sweep(p, "chain", [q + V((0, 0, .0008)) for q in Q], rect(.0046, .0022) if K == 1 else [(.0023, -.0008), (0, .0014), (-.0023, -.0008)], "gold", up=(0, 0, 1), own=True, dens=.8, smooth=60)


def ring(p, name, at, rot, L=.0092, W=.0058, d=.0013, share=None):
    a, b = (L - d) / 2, (W - d) / 2; path = []
    for cx, a0 in ((a - b, -pi / 2), (-(a - b), pi / 2)):
        for i in range(4): t = a0 + pi * i / 3; path.append((cx + b * cos(t), b * sin(t), 0))
    with p.at(at, rot): return sweep(p, name, path, round_(d / 2, 4), "gold", up=(0, 0, 1), closed=True, share=share, smooth=80)


GOLD = ("#E8C078", "#7D5C2A")
def gold(t):
    x, y, z = t.xyz(t.pos); a = t.math("ARCTAN2", y, x); rr = (x * x + y * y) ** .5; edge = t.step(rr, .0255, .0260) * t.step(rr, .0270, .0268); return metal(t, *GOLD, tarnish=.36, shine=.20, relief=((a * 120.0).sin() * .5 + .5) * edge, deep=.00018, bev=.0004)
def knurl(t): x, y, z = t.xyz(t.pos); a = t.math("ARCTAN2", z - .0062, x); return metal(t, *GOLD, tarnish=.42, shine=.24, relief=(a * 14.0).sin() * .5 + .5, deep=.0004, bev=.0004)
def dial(t):
    x, y, _ = t.xyz(t.loc); u, v = -y / .0462 + .5, x / .0462 + .5; q = t.image(OUT + "/masks/watch_dial.png", u, v); mid = t.noise(t.pos, 300, 4); big = t.noise(t.pos, 90, 3); rr = (x * x + y * y) ** .5
    c = t.mix(mid * .5, hx("#F2ECDC"), hx("#DDD3BA")); c = t.mix(t.step(rr, .0150, .0235) * t.step(big, .35, .75) * .7, c, hx("#B09868")); c = t.mix(q[0], c, hx("#14130F")); c = t.mix(q[1], c, hx("#8E2A1C")); c = t.mix(q[2] * .75, c, hx("#FFFFFF")); return Skin(color=c, metal=0.0, rough=t.lerp(q[2], .055 + mid * .05, .5), h=q[2] * -.00008, bev=.0002)
def inner(t):
    x, y, _ = t.xyz(t.loc); k = metal(t, *GOLD, tarnish=.25, shine=.14, bev=.0004); ph = t.image(OUT + "/masks/watch_photo.png", .5 - x / .0330, .5 - y / .0330)[0]; rr = (x * x + y * y) ** .5; f = t.step(rr, .0157, .0154); g = t.step((rr - .0164).abs(), .0008, .0003)
    k["color"] = t.mix(f, k["color"], t.mix(ph, hx("#2A1C10"), hx("#E6D3A8"))); k["metal"] = k["metal"] * f.inv(); k["rough"] = t.lerp(f, k["rough"], .42); k["h"] = k["h"] + g * .0003; return k
def outer(t):
    x, y, _ = t.xyz(t.loc); a = t.math("ARCTAN2", y, x); rr = (x * x + y * y) ** .5; w = ((a * 36.0 + (rr * 900.0).sin() * 1.6).sin() * .5 + .5) * t.step(rr, .0085, .0095) * t.step(rr, .0225, .0215); g = t.step((rr - .0088).abs(), .0006, .0002) + t.step((rr - .0222).abs(), .0006, .0002); return metal(t, *GOLD, tarnish=.40, shine=.20, relief=(w * .8 + g).sat(), deep=.00022, bev=.0004)


p = Prop("DH_LOOT_WATCH_V01")
p.mats = {"gold": gold, "knurl": knurl, "flat dial": dial, "flat inner": inner, "flat outer": outer, "hand": lambda t: metal(t, "#3A4C82", "#1A2036", tarnish=.35, shine=.22, bev=.0002)}
SHOTS = {"near day": dict(eye=(.05, -.18, .12), at=(0, 0, .02), fov=34)}
if __name__ == "__main__": run(p, build, "Watch", SHOTS)
