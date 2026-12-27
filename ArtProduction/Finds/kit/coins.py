"""DH_LOOT_COINS_V01: a jar of saved coins, 15 cm high, a slot cut into its red lid, on the label the strokes of somebody who counted.
Children: Body, Glass (transparent, its own material). The coins lie as they fell (coins_sim.py)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
from mathutils.bvhtree import BVHTree
D = np.load(HERE + "/coins_pose.npz"); FACES_ = OUT + "/masks/coin_faces.png"


def seen():
    """how much of each coin can be seen from outside: (score, upper side, lower side)"""
    vs, ts, own = [], [], []
    for i, (k, m) in enumerate(zip(D["kind"], D["M"])):
        r, h = D["kinds"][k]; h /= 2; n0 = len(vs); m = M(m.tolist()); vs += [m @ V((r * cos(tau * a / 12), r * sin(tau * a / 12), z)) for z in (-h, h) for a in range(12)]
        ts += [(n0, n0 + a, n0 + a + 1) for a in range(1, 11)] + [(n0 + 12, n0 + 12 + a, n0 + 13 + a) for a in range(1, 11)] + [q for a in range(12) for q in ((n0 + a, n0 + (a + 1) % 12, n0 + 12 + a), (n0 + (a + 1) % 12, n0 + 12 + (a + 1) % 12, n0 + 12 + a))]; own += [i] * 44
    tree = BVHTree.FromPolygons(vs, ts); out = []
    dirs = [V((cos(a) * cos(e), sin(a) * cos(e), sin(e))) for e in (.05, .5, 1.1) for a in [tau * q / 10 for q in range(10)]] + [V((0, 0, 1))]
    for i, (k, m) in enumerate(zip(D["kind"], D["M"])):
        r, h = D["kinds"][k]; h /= 2; m = M(m.tolist()); score = [0, 0]
        for s, z in ((0, h), (1, -h)):
            for a in range(7):
                q = m @ V((0 if a == 6 else r * .78 * cos(tau * a / 6), 0 if a == 6 else r * .78 * sin(tau * a / 6), z * 1.02)); nn = (m.to_3x3() @ V((0, 0, 1 if z > 0 else -1))).normalized()
                score[s] += sum(d.dot(nn) for d in dirs if d.dot(nn) > .05 and tree.ray_cast(q + nn * .0004, d)[0] is None)
        out.append((max(score) + .3 * min(score), score[0] > .6, score[1] > .6))
    return out


SEEN = seen(); ORDER = sorted(range(len(SEEN)), key=lambda i: -SEEN[i][0]); print("coins that can be seen:", sum(s[0] > .6 for s in SEEN))


def build(p):
    n = p.q(20, 14, 8); p.near = (.010, .030)
    if p.lod == 0: p.had = set()
    if p.lod < 2:
        for j, i in enumerate(ORDER[:p.q(46, 9)] if p.lod == 0 else [i for i in ORDER if D["M"][i][2, 3] > .058][:9]):
            k = int(D["kind"][i]); r, h = D["kinds"][k]; h /= 2; _, a, b = SEEN[i]; g = 8 if p.lod == 0 else 6; old = p.M; p.M = M(D["M"][i].tolist())
            coin(p, i, k, r, h, a, b, g); p.M = old
        if p.lod == 0: lathe(p, "core", [(.030, .0085), (.031, .050), (.024, .060), (0, .062)], 9, "dark", dens=.35, smooth=80)
        else: lathe(p, "heap", [(.0415, .0085), (.0415, .062), (.030, .067), (0, .069)], n, "dark", own=True, dens=.9, smooth=60)
    # glass that is thick enough to be seen: the foot and the thread
    if p.lod == 0:
        lathe(p, "foot", [(0, .0008), (.0395, .0008), (.0450, .0040), (.0455, .0082), (0, .0086)], n, "bottle", smooth=50, dens=.6)
        lathe(p, "thread", [(.0372, .1235), (.0392, .1245), (.0392, .1262), (.0372, .1272)], n, "bottle", smooth=60, dens=.6)
    elif p.lod == 1: lathe(p, "foot", [(0, .0008), (.0445, .0020), (.0455, .0086)], n, "bottle", smooth=50, share="foot")
    else: lathe(p, "jar", [(.0400, 0), (.0460, .008), (.0460, .098), (.0380, .122), (.0380, .130)], n, "dark", own=True, dens=.9, smooth=60)
    # the lid, red enamel, with a slot
    L = [(.0412, .1275), (.0418, .1300), (.0410, .1325), (.0412, .1425), (.0392, .1458), (.0340, .1466), (0, .1466)] if p.lod == 0 else [(.0410, .1280), (.0412, .1425), (.0385, .1464), (0, .1466)] if p.lod == 1 else [(.041, .128), (.041, .1455), (0, .1466)]
    lathe(p, "lid", L, n, "lid", smooth=35, dens=1.25)
    if p.lod < 2: box(p, "slot", (.0330, .0052, .0030), (.0015, 0, .1456), (0, 0, 8), "slot", c=0, skip="z-", dens=1.1)
    if p.lod == 0:
        for s in (-1, 1): box(p, f"lip{s}", (.0325, .0030, .0010), (.0015 - s * .0007, s * .0036, .1475), (s * 28, 0, 8), "bare", c=0, skip="z-", dens=1.0, share="lip")
    # the label
    a0, a1, m = radians(-90 - 39), radians(-90 + 39), p.q(8, 5, 3); R = .0464; z0, z1 = .030, .0705
    s = p.part("label", "label", None, 80, 1.5, False); rows = [[s.vert((R * cos(a0 + (a1 - a0) * j / m), R * sin(a0 + (a1 - a0) * j / m), z), (j / m, (z - z0) / (z1 - z0), 0)) for j in range(m + 1)] for z in (z0, z1)]; w = R * (a1 - a0)
    for q in range(len(s.loc)): s.loc[q] = s.loc[q] - s.off
    for j in range(m): u0, u1 = j / m * w, (j + 1) / m * w; s.quad((rows[0][j], rows[0][j + 1], rows[1][j + 1], rows[1][j]), ((u0, 0), (u1, 0), (u1, z1 - z0), (u0, z1 - z0)), 0)
    # the glass around everything
    if p.lod < 2:
        with p.group("Glass", ghost=True):
            G = [(.0400, 0), (.0450, .0035), (.0460, .0090), (.0460, .0980), (.0450, .1080), (.0405, .1185), (.0380, .1230), (.0380, .1290)] if p.lod == 0 else [(.040, 0), (.046, .008), (.046, .100), (.038, .123), (.038, .129)]
            s = lathe(p, "glass", G, n, "bottle", share="foot", smooth=60); s.ti = [0] * len(s.ti); s.tu = [((0, 0), (0, 0), (0, 0))] * len(s.tu); s.exact = True


def coin(p, i, k, r, h, a, b, g):
    """two faces and the edge; which of the painted coins it takes depends on where it lies"""
    deep = p.M.translation.z < .040; name = f"coin{k}{'d' if deep else 'u'}"; s = p.part(f"piece{i}", f"flat coin{k}", name, 35, 1.15, False)
    lo = [s.vert((r * cos(tau * q / g), r * sin(tau * q / g), -h)) for q in range(g)]; up = [s.vert((r * cos(tau * q / g), r * sin(tau * q / g), h)) for q in range(g)]; U = [(r * cos(tau * q / g), r * sin(tau * q / g)) for q in range(g)]
    first = not p.lod and name not in p.had; p.had.add(name)                    # the first of its kind is the one that gets painted: it needs both faces
    if a or first: s.poly(up, U, 0)
    if b or first: s.poly(lo[::-1], [(-x, y) for x, y in U][::-1], 1)
    for q in range(g): w = (q + 1) % g; s.quad((lo[q], lo[w], up[w], up[q]), ((q / g * r * 6.283, 0), ((q + 1) / g * r * 6.283, 0), ((q + 1) / g * r * 6.283, 2 * h), (q / g * r * 6.283, 2 * h)), 2)
    s.exact = True


COLORS = [("#C98256", "#5B3626", .5), ("#C2A264", "#5E4A2A", .2), ("#B9B6AB", "#5F5C54", 0), ("#D09064", "#6B3D2A", .7), ("#CDCAC0", "#4C4844", 0), ("#C9A95E", "#6A5228", .1)]
def coin_paint(k):
    def make(t):
        x, y, z = t.xyz(t.loc); r = float(D["kinds"][k][0]); u, v = x / (2 * r) + .5, y / (2 * r) + .5; i = 2 * k; f = t.step(z, -.0001, .0001, 0.0, 1.0)
        def face(j, mirror): c, w = j % 4, 2 - j // 4; q = t.image(FACES_, ((1.0 - u if mirror else u) + float(c)) / 4.0, (v + float(w)) / 3.0)[0]; return q
        rel = t.lerp(f, face(i + 1, True), face(i, False)); light, dark, green = COLORS[k]
        return metal(t, light, dark, tarnish=.42, relief=rel, deep=.00030, green=green, shine=.32, bev=.0004)
    return make


def lid(t):
    x, y, z = t.xyz(t.pos); m = t.image(OUT + "/masks/coin_lid.png", x / .084 + .5, y / .084 + .5)[0] * t.step(z, .1455, .1462); zero = m * 0.0; k = paint(t, "#8C1D15", "#8A8578", chips=.62, rust=.50, grime=.55, rough=.34, scale=5.0, marks=(m, zero), fade=.10)
    a = t.math("ARCTAN2", y, x); side = t.step(z, .1335, .1345) * t.step(z, .1415, .1425, 1.0, 0.0); k["h"] = (a * 46.0).sin() * side * .00035 + t.noise(t.pos, 420, 2) * .00004 + m * -.0001; k["bev"] = .0008; return k


def label(t):
    x, y, _ = t.xyz(t.loc); k, _g = paper(t, OUT + "/masks/coin_label.png", x, y, base="#D2C4A0", stain=.80); return k


p = Prop("DH_LOOT_COINS_V01")
p.mats = {**{f"flat coin{k}": coin_paint(k) for k in range(6)}, "dark": plain("#241A10", .3, .7, .5, .0002, .001, 200), "bottle": plain("#22302A", 0, .10, .25, .0001, .001, 60), "lid": lid, "slot": plain("#060504", 0, .95, .2, 0, .0003), "bare": lambda t: metal(t, "#A9A9A4", "#5B5148", tarnish=.45), "label": label}
SHOTS = {"near day": dict(eye=(.10, -.34, .20), at=(0, 0, .07), fov=34)}
if __name__ == "__main__": run(p, build, "Coins", SHOTS)
