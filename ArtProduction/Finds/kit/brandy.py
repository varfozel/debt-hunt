"""DH_LOOT_BRANDY_V01: a dark bottle, 27 cm, a third still in it, gold foil torn at the neck, the cork pushed back in, the label with one corner gone.
Children: Body, Glass (dark green, transparent, its own material)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
R0 = .0410


def build(p):
    n = p.q(22, 14, 8); K = p.lod; p.near = (.008, .024); r = random.Random(5)
    G = [(.0360, 0), (.0400, .0030), (R0, .0100), (R0, .1220), (.0392, .1375), (.0335, .1540), (.0240, .1690), (.0172, .1830), (.0152, .1980), (.0146, .2350), (.0168, .2375), (.0168, .2450), (.0146, .2475)] if K == 0 else [(.0385, 0), (R0, .0090), (R0, .1220), (.0370, .1470), (.0220, .1720), (.0155, .1950), (.0148, .2360), (.0164, .2470)] if K == 1 else [(.0395, 0), (R0, .010), (R0, .123), (.0350, .1520), (.0160, .1930), (.0155, .2470)]
    if K < 2:
        with p.group("Glass", ghost=True):
            s = lathe(p, "glass", G, n, "bottle", share="foot", smooth=60); s.ti = [0] * len(s.ti); s.tu = [((0, 0), (0, 0), (0, 0))] * len(s.tu); s.exact = True
        lathe(p, "foot", [(0, .0068), (.0200, .0060), (.0375, .0008), (.0402, .0045), (.0404, .0120), (0, .0124)] if K == 0 else [(0, .0010), (.0390, .0010), (.0404, .0120)], n, "bottle", smooth=50, dens=.7)
        lathe(p, "drink", [(.0398, .0118), (.0398, .0905), (0, .0905)] if K == 0 else [(.0398, .0118), (.0398, .0905), (0, .0905)], n, "drink", smooth=30, dens=.55, own=False)
    else: lathe(p, "bottle", G, n, "bottle", own=True, dens=.9, smooth=60)
    # foil: lower edge torn
    F = [(.0161, .2060), (.0155, .2200), (.0156, .2345), (.0178, .2372), (.0178, .2452), (.0156, .2478)] if K == 0 else [(.0162, .2065), (.0158, .2350), (.0176, .2380), (.0170, .2475)] if K == 1 else [(.0180, .2060), (.0180, .2480)]
    s = lathe(p, "foil", F, n, "foil", smooth=50, dens=1.0)
    if K == 0:
        cut = [r.uniform(-.0065, .0070) + (.013 if i in (15, 16) else 0) for i in range(n)]
        for j in range(n): s.v[j] = s.v[j] + V((0, 0, cut[j]))
    # cork
    lathe(p, "cork", [(.0118, .2440), (.0124, .2560), (.0121, .2672), (.0104, .2692), (0, .2696)] if K == 0 else [(.0122, .2440), (.0122, .2690), (0, .2696)], p.q(14, 9, 6), "cork", smooth=45, dens=1.1)
    # the label: columns, the upper right corner is gone
    R = .0415; a0, a1, m = radians(-90 - 62), radians(-90 + 62), p.q(12, 7, 4); z0, z1 = .0300, .1100; w = R * (a1 - a0)
    top = [z1] * (m + 1); right = 1.0
    if K == 0:
        for j, z in ((9, .1085), (10, .0935), (11, .0840), (12, .0660)): top[j] = z
    elif K == 1: top[6], top[7] = .0960, .0680
    else: top[4] = .0700
    s = p.part("label", "label", None, 80, 1.35, False); lo, up = [], []
    for j in range(m + 1):
        a = a0 + (a1 - a0) * j / m; u = j / m
        for z, L in ((z0, lo), (top[j], up)): L.append(s.vert((R * cos(a), R * sin(a), z), (u, (z - z0) / (z1 - z0), 0)))
    for q in range(len(s.loc)): s.loc[q] = s.loc[q] - s.off
    for j in range(m): u0, u1 = j / m * w, (j + 1) / m * w; s.quad((lo[j], lo[j + 1], up[j + 1], up[j]), ((u0, 0), (u1, 0), (u1, top[j + 1] - z0), (u0, top[j] - z0)), 0)


def foil(t):
    P, L = t.pos, t.loc; big, mid, fine = t.noise(P, 90, 3), t.noise(P, 300, 4), t.noise(L, 900, 2); f = (t.noise(P, 130, 3, .5, .8) - .5).abs(); g = (t.noise(P, 210, 2, .5, .5) - .5).abs(); crease = (t.step(f, .045, .0) + t.step(g, .030, .0) * .7).sat(); k = metal(t, "#D9AE5C", "#7A5A26", tarnish=.40, shine=.24, bev=.0004); k["h"] = mid * .0005 + crease * -.0003 + big * .0006
    k["color"] = t.mix(crease * .30, k["color"], hx("#5E431C")); return k


def drink(t):
    x, y, z = t.xyz(t.pos); c = t.mix(t.step(z, .012, .090), hx("#4A1B08"), hx("#A4500F")); return Skin(color=c, metal=0.0, rough=.10, h=t.noise(t.pos, 20, 2) * .0001, bev=.0004)


def label(t):
    x, y, _ = t.xyz(t.loc); k, g = paper(t, OUT + "/masks/brandy_label.png", x, y, base="#DCCFA8", ink="#1E2A22", second="#8C2A1C", stain=.75); return k


p = Prop("DH_LOOT_BRANDY_V01")
p.mats = {"bottle": plain("#16200F", 0, .10, .30, .0001, .001, 60), "drink": drink, "foil": foil, "cork": plain("#A5794B", 0, .86, .40, .0006, .0008, 260), "label": label}
if __name__ == "__main__": run(p, build, "Brandy", {}, spp=(6, 4, 8))
