"""DH_BINOCULARS_V01: heavy field glasses on a wooden stand, 1.15 m high, for the lookout tower. Eyepieces to the front (-Z in Unity), pivot on the floor.
Children: Head (iron fork, turns around Y), Tubes inside of Head (the glasses, tilt around X). Nobody has to turn them."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

NECK, AXLE = .900, 1.068
OX, EX = .0560, .0345                          # middle of the big lenses, middle of the eyepieces


def timber(p, name, a, b, w, h, up, c=.004, dens=1, share=None, cut=(0, 0), caps=(1, 1)):
    a, b = V(a), V(b); n = p.q(3, 2, 2); r = random.Random(seed(name))
    return sweep(p, name, [a.lerp(b, i / (n - 1)) for i in range(n)], p.q(rect(w, h, c), rect(w, h)), "wood", up=up, scale=[(1 + r.uniform(-.03, .03), 1 + r.uniform(-.03, .03)) for _ in range(n)] if not p.lod else None, dens=dens, share=share, cut=cut, caps=caps, smooth=35)


def build(p):
    # the stand
    timber(p, "post", (0, 0, .020), (0, 0, .868), .074, .074, (0, 1, 0), .008, caps=(0, 0) if p.lod else (0, 1))
    timber(p, "foot x", (-.225, 0, .0225), (.225, 0, .0225), .066, .045, (0, 0, 1), .006, dens=.8); timber(p, "foot y", (0, -.225, .0225), (0, .225, .0225), .066, .0452, (0, 0, 1), .006, dens=.8, share="foot x")
    if p.lod < 2:
        for i in range(4):
            a = pi / 2 * i; d = V((cos(a), sin(a), 0)); timber(p, f"strut{i}", d * .186 + V((0, 0, .038)), d * .030 + V((0, 0, .300)), .040, .034, tuple(d + V((0, 0, .6))), .003, dens=.7, share="strut", caps=(0, 0))
        lathe(p, "cap", [(.0600, .8480), (.0600, .8760), (.0560, .8810), (.0300, .8840), (.0300, .8980), (0, .8990)] if p.lod == 0 else [(.060, .848), (.060, .880), (.030, .884), (.030, .899)], p.q(16, 8), "iron", smooth=40)
    if p.lod == 0:
        for i in range(4): a = pi / 2 * i + pi / 4; nail(p, f"cap nail{i}", (.0600 * cos(a), .0600 * sin(a), .8620), (90, 0, math.degrees(a) + 90), .0050, .0026, "iron", "nail", 6)
        for i in range(4):
            a = pi / 2 * i; nail(p, f"strut nail{i}", (.0520 * cos(a), .0520 * sin(a), .2820), (0, 58, math.degrees(a)), .0052, .0026, "iron", "nail", 6)
        # the lens caps hang on a cord
        sweep(p, "cord", [(.034, -.036, .842), (.044, -.050, .790), (.040, -.052, .700), (.036, -.048, .628)], round_(.0021, 4), "cord", caps=(0, 0), smooth=80); lathe(p, "cover", [(0, -.0045), (.0440, -.0045), (.0460, -.0020), (.0460, .0105), (.0435, .0110), (.0430, .0000), (0, -.0010)], 14, "black", (.0355, -.0475, .583), (82, 0, 14), smooth=40)
    with p.group("Head", pivot=(0, 0, NECK)):
        if p.lod < 2:
            lathe(p, "neck", [(.0225, .8975), (.0225, .9180), (.0330, .9225), (.0330, .9320), (0, .9330)] if p.lod == 0 else [(.026, .8975), (.032, .932), (0, .933)], p.q(14, 7), "iron", smooth=40)
            H = [(-.1105, 0, 1.092), (-.1115, 0, 1.040), (-.1085, 0, .985), (-.0900, 0, .9480), (-.0600, 0, .9370), (.0600, 0, .9370), (.0900, 0, .9480), (.1085, 0, .985), (.1115, 0, 1.040), (.1105, 0, 1.092)]
            sweep(p, "fork", H if p.lod == 0 else [H[0], H[2], H[4], H[5], H[7], H[9]], p.q(rect(.0085, .0300, .002), rect(.0085, .030)), "iron", up=(0, 1, 0), smooth=50)
            for s in (-1, 1): lathe(p, f"knob{s}", [(.0070, 0), (.0070, .0060), (.0195, .0070), (.0215, .0100), (.0200, .0160), (.0215, .0220), (.0180, .0255), (0, .0265)] if p.lod == 0 else [(.020, .004), (.0205, .022), (0, .026)], p.q(11, 6), "brass", (s * .1130, 0, AXLE), (0, 90 * s, 0), share="knob", smooth=35)
        else: box(p, "fork far", (.235, .032, .150), (0, 0, .985), mat="iron", share="fork far", own=True, dens=.5)
        with p.group("Tubes", pivot=(0, 0, AXLE), parent="Head"):
            for s in (-1, 1):
                if p.lod == 2: lathe(p, f"barrel{s}", [(.030, -.095), (.046, .172), (0, .172)], 5, "black", (s * OX * .96, 0, AXLE), (-90, 0, 0), share="barrel far", own=True, dens=.5); continue
                B = [(0, -.0560), (.0360, -.0560), (.0395, -.0530), (.0395, -.0100), (.0385, .0000), (.0330, .0120), (.0325, .0380), (.0345, .0420), (.0345, .0470), (.0330, .0510), (.0405, .1080), (.0415, .1120), (.0445, .1140), (.0455, .1180), (.0455, .1700), (.0440, .1725), (.0418, .1720), (.0405, .1560), (.0385, .1540)]
                lathe(p, f"barrel{s}", B if p.lod == 0 else [(0, -.056), (.0395, -.053), (.0390, 0), (.0325, .035), (.0410, .110), (.0455, .118), (.0455, .172), (.040, .158)], p.q(18, 9), "tube", (s * OX, 0, AXLE), (-90, 0, 0), share="barrel", smooth=35, dens=1.15)
                lathe(p, f"lens{s}", [(.0400, .1535), (.0260, .1575), (0, .1590)] if p.lod == 0 else [(.040, .157), (0, .158)], p.q(18, 9), "glass", (s * OX, 0, AXLE), (-90, 0, 0), share="lens", smooth=80)
                E = [(0, .0150), (.0200, .0150), (.0200, .0230), (.0170, .0250), (.0165, .0470), (.0190, .0500), (.0200, .0530), (.0215, .0700), (.0222, .0850), (.0205, .0880), (.0165, .0860), (.0125, .0780)]
                lathe(p, f"eye{s}", E if p.lod == 0 else [(.0175, .02), (.0170, .050), (.0220, .087), (.0125, .080)], p.q(14, 7), "black", (s * EX, -.0340, AXLE), (90, 0, 0), share="eye", smooth=40, dens=1.2)
                lathe(p, f"eye glass{s}", [(.0128, .0775), (0, .0790)], p.q(12, 6), "glass", (s * EX, -.0340, AXLE), (90, 0, 0), share="eye glass", smooth=80, dens=1.2)
                # the housing of the prisms joins both
                O = [(s * .0190, -.0290), (s * .0300, -.0370), (s * .0720, -.0400), (s * .0900, -.0300), (s * .0965, -.0050), (s * .0900, .0230), (s * .0700, .0330), (s * .0300, .0330), (s * .0190, .0240)]
                if s < 0: O = O[::-1]
                with p.at((0, -.0500, AXLE), (90, 0, 0)): plate(p, f"prism{s}", [(x, y) for x, y in O] if p.lod == 0 else [O[i] for i in ((0, 2, 4, 6, 8) if s > 0 else (0, 2, 4, 6, 8))], .0140, "black", c=.0022, share="prism" if s > 0 else "prism l", smooth=40)
                if p.lod == 0:
                    for k, (x, z) in enumerate(((.036, -.026), (.080, -.018), (.080, .014), (.036, .023))): nail(p, f"screw{s}{k}", (s * x, -.0640, AXLE + z), (90, 0, 0), .0030, .0012, "brass", "screw", 6)
            if p.lod < 2:
                lathe(p, "hinge", [(0, -.0780), (.0085, -.0780), (.0095, -.0750), (.0095, .1080), (.0070, .1110), (0, .1110)] if p.lod == 0 else [(.009, -.078), (.009, .110), (0, .110)], p.q(9, 5), "iron", (0, 0, AXLE), (-90, 0, 0), smooth=50)
                lathe(p, "wheel", [(0, -.0100), (.0180, -.0100), (.0195, -.0080), (.0195, .0080), (.0180, .0100), (.0095, .0100)] if p.lod == 0 else [(.0195, -.01), (.0195, .01), (0, .01)], p.q(14, 7), "brass", (0, -.0890, AXLE), (-90, 0, 0), smooth=35)
                for i, y in enumerate((.0440, .1000)): box(p, f"bridge{i}", (.0620, .0120, .0165), (0, y, AXLE), mat="black", c=.002, skip="x- x+", share="bridge")
                for s in (-1, 1): lathe(p, f"stub{s}", [(.0100, 0), (.0100, .0220), (0, .0220)], p.q(9, 5), "iron", (s * .0890, 0, AXLE), (0, 90 * s, 0), share="stub", smooth=40)
    if p.lod == 0: box(p, "tag", (.050, .0022, .020), (0, -.0382, .780), mat="brass", c=.0006, skip="y+", dens=1.6)


def black(t):
    """black enamel on brass, gone where hands hold it"""
    P, L = t.pos, t.loc; n, m, f = t.noise(P, 16, 5), t.noise(L, 60, 5, .62), t.noise(L, 170, 3); ed, cav = t.edge(.004), t.cavity(.012)
    w = t.step(m * .62 + ed * .62 + n * .22, .66, .70); c = t.mix(n, hx("#17181A"), hx("#2A2C2D")); c = t.mix(t.step(cav + f * .2, .35, .9) * .7, c, hx("#0C0B0A")); c = t.mix(t.step(n + f * .3, .62, .9) * .35, c, hx("#4C4A44"))
    c = t.mix(w, c, t.mix(f, hx("#7A5F33"), hx("#B8925A"))); return Skin(color=c, metal=w * .95, rough=t.lerp(w, t.lerp(n, .34, .52), .34), h=w * -.0002 + f * .00012, bev=.0012)


def tube(t):
    """barrels wrapped in black grained leather between the metal rings"""
    k = black(t); y = t.xyz(t.pos)[1]; on = t.step(y, -.0095, -.0088) * t.step(y, .0112, .0106, 0.0, 1.0); wrap = t.step(y, .0535, .0545) * t.step(y, .1050, .1060, 1.0, 0.0); wrap = (wrap + t.step(y, -.0500, -.0490) * t.step(y, -.0130, -.0120, 1.0, 0.0)).sat()
    g = t.cells(t.loc, 520, "SMOOTH_F1"); n = t.noise(t.pos, 30, 5); c = t.mix(n, hx("#141312"), hx("#2C2723")); c = t.mix(t.step(n + t.edge(.004), .72, .95) * .7, c, hx("#5A4633")); k["color"] = t.mix(wrap, k["color"], c); k["metal"] = k["metal"] * wrap.inv(); k["rough"] = t.lerp(wrap, k["rough"], .70); k["h"] = k["h"] + wrap * (g * .0009 - .0003); return k


def glass(t):
    x = t.xyz(t.pos)[0]; n = t.noise(t.pos, 40, 5); c = t.mix(n, hx("#0A1214"), hx("#16222A")); c = t.mix(t.cavity(.02) * .5, c, hx("#050505")); return Skin(color=c, metal=0.0, rough=t.lerp(t.step(n, .5, .8), .06, .22), h=0.0, bev=.0004)


p = Prop("DH_BINOCULARS_V01"); p.ground = 0
p.mats = {"wood": lambda t: wood(t, "#8A6E4E", "#4C3B2D", "#7E7A6E", .48, (-.03, .10), 0, .8), "iron": lambda t: iron(t, ("#2A2E2F", "#464C4D"), .46, 0, .8, .40, 0, 1.4), "brass": lambda t: brass(t, .60), "black": black, "tube": tube, "glass": glass, "cord": plain("#54452E", 0, .92, .3, .0003)}
SHOTS = {"near day": dict(eye=(.42, -.78, 1.42), at=(0, .02, .98), fov=40), "whole day": dict(eye=(.75, -1.65, 1.55), at=(0, 0, .62), fov=48), "far side day": dict(eye=(-.55, .85, 1.25), at=(0, 0, 1.00), fov=38),
         "near torch": dict(eye=(.25, -.95, 1.62), at=(0, 0, .95), fov=46, light="torch"), "5m torch": dict(eye=(1.4, -4.7, 1.62), at=(0, 0, .6), fov=22, light="torch"), "5m day": dict(eye=(1.4, -4.7, 1.62), at=(0, 0, .6), fov=22),
         "tier1": dict(eye=(.75, -1.65, 1.55), at=(0, 0, .62), fov=48, lod=1), "tier2": dict(eye=(.75, -1.65, 1.55), at=(0, 0, .62), fov=48, lod=2)}
if __name__ == "__main__": run(p, build, "Binoculars", SHOTS)
