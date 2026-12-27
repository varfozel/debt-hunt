"""DH_BERRY_CLUSTER_V01: a sprig of rowan as it was broken off: a grey twig, three feathered leaves that begin to turn, a heavy head of forty berries.
Every berry has a place of its own in the picture. The bare end of the twig lies where the fist holds it: (-.139, 0, .004) to (-.064, 0, .039)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
vec = lambda *a: np.array(a, float); unit = lambda a: a / np.linalg.norm(a); rng = np.random.default_rng(21); YT = -.0018
P0, C, RAD, NB = vec(.036, YT, .0600), vec(.0900, 0, .0490), vec(.0335, .0500, .0360), 48


def head():
    """where the berries sit: on a flat dome that looks away from the twig, none inside another"""
    F = unit(vec(.80, -.10, .30)); q = []
    while len(q) < NB:
        d = unit(rng.standard_normal(3))
        if d.dot(F) > -.42: q.append(d * (1 if len(q) % 10 < 8 else .55))
    q = np.array(q); home = C + q * RAD; p = home.copy(); R = rng.uniform(.0060, .0072, NB); R[[5, 17, 30]] *= .84
    for _ in range(500):
        d = p[:, None] - p[None]; l = np.linalg.norm(d, axis=2) + 1e-9; np.fill_diagonal(l, 9); o = np.maximum(R[:, None] + R[None] + .0002 - l, 0); p += (d / l[..., None] * o[..., None]).sum(1) * .45 + (home - p) * .03
        e = p - P0; l = np.linalg.norm(e, axis=1); far = np.maximum(.021 - l, 0); p += e / l[:, None] * far[:, None]; p = np.clip(p, vec(-.2, -.0905, .0066), vec(.1335, .0905, .1410))
    k = p[rng.choice(NB, 8, False)]                                                      # eight branches
    for _ in range(30): g = np.linalg.norm(p[:, None] - k[None], axis=2).argmin(1); k = np.array([p[g == j].mean(0) if (g == j).any() else k[j] for j in range(8)])
    node = P0 + (k - P0) * .46 + vec(0, 0, -.002); axis = np.array([unit(p[i] - (node[g[i]] * .75 + P0 * .25) + vec(0, 0, -.010)) for i in range(NB)]); return p, R, g, node, axis


BER, RB, GR, NODE, AX = head(); gap = np.linalg.norm(BER[:, None] - BER[None], axis=2) - RB[:, None] - RB[None]; np.fill_diagonal(gap, 9); print("berries", NB, "deepest one in another %.1f mm" % (-1000 * min(0, gap.min())), "box", BER.min(0).round(3), BER.max(0).round(3))
OUTER = np.argsort([-(BER[i] - P0).dot(unit(vec(.8, -.1, .4))) - .6 * np.linalg.norm((BER[i] - C) / RAD) * .05 for i in range(NB)])


def basis(z, spin):
    x = unit(np.cross(z, vec(0, 0, 1) if abs(z[2]) < .9 else vec(1, 0, 0))); y = np.cross(z, x); c, s = cos(spin), sin(spin); return x * c + y * s, y * c - x * s


def build(p):
    p.near = (.004, .012); l = p.lod
    # the twig, broken off at its end
    way = [(-.1395, YT, .0040), (-.1330, YT + .0004, .0072), (-.1010, YT - .0008, .0212), (-.0640, YT, .0384), (-.0310, YT + .0012, .0492), (.0010, YT - .0006, .0570), tuple(P0)]; rad = [.0040, .0046, .0044, .0043, .0038, .0034, .0024]
    if l: way, rad = [way[i] for i in ((0, 3, 6) if l == 1 else (0, 6))], [rad[i] for i in ((0, 3, 6) if l == 1 else (0, 6))]
    sweep(p, "twig", way, round_(1, p.q(8, 5, 3)), "bark", up=(0, 1, 0), scale=rad, smooth=80, dens=.8, aux=(lambda u: 1.0 if u < .01 else 0.0), caps=(1, 0) if l == 0 else (0, 0))
    if l == 0:
        s = p.part("splinter", "pith", None, 40, 1.0, False); a, d, c = [s.vert(q) for q in ((-.1385, YT - .0030, .0052), (-.1385, YT + .0004, .0066), (-.1462, YT - .0016, .0052))]; b = s.vert((-.1378, YT - .0012, .0024)); s.tri(a, d, c, (0, 0), (.003, 0), (.0015, .008), 0); s.tri(b, a, c, (0, 0), (.003, 0), (.0015, .008), 1); s.tri(d, b, c, (0, 0), (.003, 0), (.0015, .008), 2)
        for n, (x, z, sy) in enumerate(((-.0470, .0440, 1), (-.0200, .0522, -1), (.0080, .0580, 1))):       # buds in the forks of the leaves
            lathe(p, f"bud{n}", [(.0021, 0), (.0026, .0022), (.0014, .0056), (0, .0082)], 5, "bud", at=(x, YT + sy * .0030, z + .0014), rot=(-sy * 46, 24, 0), smooth=80, share="bud")
    leaf(p, "la", vec(-.0420, YT + .002, .0456), vec(.26, .84, .40), 5, .098, -.44)
    leaf(p, "lb", vec(-.0160, YT - .002, .0532), vec(.20, -.90, .24), 5, .094, -.36)
    leaf(p, "lc", vec(.0110, YT + .001, .0584), vec(-.36, .20, .86), 4, .082, -.38)
    # the head
    if l == 0:
        for j in range(8): a = P0; b = NODE[j]; m = (a + b) / 2 + vec(0, 0, .0035); sweep(p, f"branch{j}", [tuple(a - unit(b - a) * .002), tuple(m), tuple(b)], round_(1, 4), "stalk", scale=[.0016, .0013, .0011], caps=(0, 0), smooth=100, dens=.55, aux=lambda u: .5 * u)
    for i in range(NB):
        rank = int(np.where(OUTER == i)[0][0])
        if l == 2 and rank % 2: continue
        k = RB[i] / .0055 * (1.22 if l == 2 else 1); z = AX[i]; x, y = basis(z, i * 2.4); old = p.M; p.M = old @ M(((x[0] * k, y[0] * k, z[0] * k, BER[i][0]), (x[1] * k, y[1] * k, z[1] * k, BER[i][1]), (x[2] * k, y[2] * k, z[2] * k, BER[i][2]), (0, 0, 0, 1)))
        prof = [(0, -.0052), (.0036, -.0043), (.0055, -.0006), (.0046, .0033), (.0017, .0050), (0, .0045)] if l == 0 else [(0, -.0052), (.0042, -.0038), (.0050, .0026), (0, .0050)]
        lathe(p, f"berry{i}", prof, (8 if rank < 30 else 6) if l == 0 else 5 if l == 1 else 3, "flat berry", smooth=100, dens=1.0 if rank < 30 else .7, flat=.62, share=f"berry{i}"); p.M = old
        if l == 0:
            e = BER[i] - z * RB[i] * .93; s0 = NODE[GR[i]]; d = np.linalg.norm(e - s0); m = (s0 + e) / 2 - z * d * .10 + vec(0, 0, .0022 * rng.uniform(.2, 1.4)); far = d > .020
            sweep(p, f"stalk{i}", [tuple(s0)] + ([tuple(m)] if far else []) + [tuple(e)], round_(1, 3, twist=i), "stalk", scale=[.0010, .00075, .00095] if far else [.0010, .00095], caps=(0, 0), smooth=130, share=f"stalk{i % 9}{far}", dens=.5, aux=lambda u: .5 + .5 * u)


def leaf(p, name, base, d, pairs, L, droop):
    """a feathered leaf: a thin rib and narrow leaflets, folded along the middle, each hanging a little differently"""
    g = np.random.default_rng(seed(name)); d = unit(d); side = unit(np.cross(d, vec(0, 0, 1))); up = np.cross(side, d); at = lambda u: base + d * L * u * (1 - .10 * u) + vec(0, 0, 1) * droop * L * u * u * .62 + side * .006 * sin(u * 3.0)
    if p.lod == 0: sweep(p, name + "rib", [tuple(at(u)) for u in (0, .16, .36, .58, .84)], round_(1, 3), "stalk", scale=[.0014, .0011, .0010, .0008, .0006], caps=(0, 0), smooth=130, dens=.5, aux=lambda u: 0.0)
    slots = [(u_, s) for u_ in np.linspace(.30, .80, pairs) for s in (-1, 1)] + [(.84, 0)]
    for k, (u_, sg) in enumerate(slots):
        o = at(u_ + (.012 * sg if sg else 0)); T_ = unit(at(u_ + .02) - at(u_ - .02)); S_ = unit(np.cross(T_, up)); N_ = np.cross(S_, T_); a = radians(g.uniform(54, 66)) * (1 - .22 * (u_ - .3)) if sg else 0; D_ = T_ * cos(a) + S_ * sg * sin(a); size = (.78 + .32 * sin((u_ - .1) * 3.0)) if sg else .98; l_ = .040 * size * g.uniform(.94, 1.07); w = .0072 * size * g.uniform(.94, 1.06)
        E_ = unit(np.cross(D_, N_)); tip_ = g.uniform(-.34, .10); fold = g.uniform(.25, .62); tw = g.uniform(-.55, .55); q = lambda x, v: o + D_ * l_ * x + (E_ * cos(tw * x) + N_ * sin(tw * x)) * w * v + N_ * (abs(v) * w * fold + tip_ * l_ * x * x)
        s = p.part(f"{name}{k}", "flat leaf", None, 75, 1.0, False); s.weak = {1: .55}
        for b in (0, 1):      # upper and lower side
            pt = lambda x, v, e: s.vert(q(x, v) - N_ * .00025 * b, (x * .040, v * .0072, e), b); uv = lambda x, v: ((x * l_, v * w) if not b else (x * l_, -v * w))
            X = [(0, 0), (.32, 0), (.66, 0), (1, 0)]; O = [(.13, .66), (.40, 1.0), (.74, .74)]; tri = lambda A_, B_, C_: s.tri(*[I[z_] for z_ in ((A_, B_, C_) if not b else (A_, C_, B_))], *[uv(*z_) for z_ in ((A_, B_, C_) if not b else (A_, C_, B_))], b)
            if p.lod: X, O = [(0, 0), (1, 0)], [(.42, 1.0)]
            I = {}
            for x, v in X: I[(x, v)] = pt(x, v, .0072 * max(0, sin(pi * min(1, x * .9 + .08))) if p.lod == 0 else .005)
            for x, v in O:
                for h in (-1, 1): I[(x, v * h)] = pt(x, v * h, 0)
            for h in (-1, 1):
                OO = [(x, v * h) for x, v in O]; f = [(X[0], OO[0], X[1]), (OO[0], OO[1], X[1]), (X[1], OO[1], X[2]), (OO[1], OO[2], X[2]), (X[2], OO[2], X[3])] if p.lod == 0 else [(X[0], OO[0], X[1])]
                for A_, B_, C_ in f: tri(A_, C_, B_) if h > 0 else tri(A_, B_, C_)


# ---------------------------------------------------------------- the paints

def berry(t):
    """thin tight skin: orange where it grew in the shade of the stalk, deep red at the star; fine pale dots, a breath of bloom"""
    x, y, z = t.xyz(t.loc); own = t.join(x + t.rnd * 9.0, y + t.rnd * 5.0, z); r = (x * x + y * y) ** .5; a = t.math("ARCTAN2", y, x); big, mid, fine = t.noise(own, 130, 3), t.noise(own, 420, 4), t.noise(own, 1700, 2); end = t.step(z, .0010, .0030); ripe = t.lerp(t.rnd, -.20, .24)
    c = t.mix((big + ripe).sat(), hx("#D9481A"), hx("#A5130C")); c = t.mix(t.step(z, -.0018, -.0050) * .60, c, hx("#E07A2C")); c = t.mix(t.step(z, .0005, .0042) * .35, c, hx("#8E0F0B")); c = t.mix(t.step(t.cells(own, 1150), .24, .10) * .40, c, hx("#F0A35C")); c = t.mix(t.step(big * .5 + mid * .6, .66, .76) * .55, c, hx("#5A120C"))
    ray = t.math("COSINE", a * 2.5 + t.rnd * 6.0).abs(); star = t.step(r - ray ** 1.6 * .00165, .00085, .00055) * end; rim = t.step(r, .0030, .0014) * end
    c = t.mix(rim * .55, c, hx("#6E150C")); c = t.mix(star, c, t.mix(t.step(r, .0004, .0020), hx("#120A07"), hx("#4A2C1A"))); c = t.mix(t.cavity(.006) * .55, c, hx("#3A0906"))
    return Skin(color=c, metal=0.0, rough=(.27 + mid * .16 + t.step(big, .50, .68) * .16 + star * .45 + (fine - .5) * .06).sat(), h=mid * .00010 - star * .00022 + rim * ray * .00022 + fine * .00001, bev=0.0, reach=.030)


def leaf_paint(t):
    """x along the middle rib, y across, z how far from the edge; aux 1 on the lower side"""
    x, y, e = t.xyz(t.loc); own = t.join(x + t.rnd * 7.0, y, t.rnd * 3.0); m = y.abs(); big, mid, fine = t.noise(own, 70, 4), t.noise(own, 330, 4), t.noise(own, 1500, 3); q = ((x - m * 1.05 + (mid - .5) * .0008) / .0030).fract(); vein = t.step((q - .5).abs() * 2.0, .78, .97) * t.step(e, .0002, .0014); rib = t.step(m, .00065, .00025); tooth = (x / .0019).fract(); gapy = t.step(e - tooth * .0012, .00025, -.00005)
    turn_ = t.step(big * .8 + mid * .25 + t.step(e, .0030, .0002) * .16 + t.lerp(t.rnd, -.10, .12), .56, .74); c = t.mix(mid, hx("#4B6426"), hx("#7E9340")); c = t.mix(t.lerp(t.rnd, 0.0, .45), c, hx("#8A8C35")); c = t.mix(turn_ * .85, c, t.mix(fine, hx("#A07A2A"), hx("#C09A3C"))); c = t.mix(t.step(big * .6 + mid * .5 + t.step(e, .0022, .0) * .12, .66, .74) * .85, c, hx("#7A3318")); c = t.mix(t.step(t.cells(own, 260), .16, .08) * t.step(big, .44, .56) * .8, c, hx("#3B2413")); c = t.mix((vein * .38 + rib * .75).sat(), c, hx("#A3A55C")); c = t.mix(t.aux * .50, c, hx("#8E9A72")); c = t.mix(gapy * .92, c, hx("#15140B")); c = t.mix(t.cavity(.010) * .30, c, hx("#14160B"))
    return Skin(color=c, metal=0.0, rough=(.52 + mid * .12 + turn_ * .14 + t.aux * .20 + gapy * .2).sat(), h=(vein * -.00010 - rib * .00018) * t.lerp(t.aux, 1.0, -1.0) + mid * .00010 - gapy * .0003, bev=0.0, reach=.05)


def bark(t):
    L, P = t.loc, t.pos; big, mid, fine = t.noise(P, 60, 4), t.noise(P, 300, 5), t.noise(P, 1200, 3); len_ = t.step(t.cells(L, (190, 420, 420)), .16, .09); line_ = t.noise(L, (40, 700, 700), 3); c = t.mix(mid, hx("#4A3B30"), hx("#76675A")); c = t.mix(t.step(line_, .55, .70) * .5, c, hx("#2E221A")); c = t.mix(t.step(big, .52, .66) * .5, c, hx("#6E3F2A")); c = t.mix(len_ * .7, c, hx("#A79A85")); c = t.mix(t.step(big * .6 + mid * .5, .70, .80) * .55, c, hx("#6F7A4E")); c = t.mix(t.cavity(.006) * .5, c, hx("#1D1510"))
    broken = t.step(t.aux + (fine - .5) * .5, .55, .75); c = t.mix(broken, c, t.mix(fine, hx("#C2A06C"), hx("#E0C794")))
    return Skin(color=c, metal=0.0, rough=.72 + mid * .16, h=mid * .00034 - t.step(line_, .55, .70) * .00026 + len_ * .00030, bev=.0004, reach=.05)


def stalk(t):
    n, f = t.noise(t.pos, 240, 4), t.noise(t.pos, 1100, 2); c = t.mix(n, hx("#6B6A32"), hx("#7A3E22")); c = t.mix(t.step(t.aux, .55, 1.0) * .55, c, hx("#8A2C16")); c = t.mix(t.step(f, .62, .72) * .5, c, hx("#3A2416")); c = t.mix(t.cavity(.006) * .6, c, hx("#1E120A")); return Skin(color=c, metal=0.0, rough=.66, h=n * .00006, bev=.0002, reach=.04)


def pith(t): f = t.noise(t.pos, (300, 2600, 2600), 3); return Skin(color=t.mix(f, hx("#9C7A4C"), hx("#E2C998")), metal=0.0, rough=.85, h=f * .0002, bev=.0002)
def bud(t): n = t.noise(t.pos, 500, 4); return Skin(color=t.mix(n, hx("#3B2520"), hx("#8B7A6C")), metal=0.0, rough=.7, h=n * .0002, bev=.0003)


p = Prop("DH_BERRY_CLUSTER_V01"); p.names = [("BerryCluster", "BerryCluster_LOD0.003"), ("BerryCluster_LOD1", "BerryCluster_LOD1.002"), ("BerryCluster_LOD2", "BerryCluster_LOD2.002")]; p.slots = ["Mat_BerryBushLeaf", "Mat_BerryBushLeaf_2", "Mat_BerryRed"]
p.mats = {"flat berry": berry, "flat leaf": leaf_paint, "bark": bark, "stalk": stalk, "pith": pith, "bud": bud}
if __name__ == "__main__": run(p, build, "BerryCluster", {}, pad=3, spp=(12, 6, 20))
