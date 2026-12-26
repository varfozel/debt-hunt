"""DH_PACK_DEAD_V01: what is left of a debtor who did not pay: his sack against a short log, straps torn, a tin mug, one boot.
Pivot on the ground, the log behind (away from the viewer). Child Full: the things in the mouth of the sack, gone once somebody searched it.
The canvas comes from pack_sim.py (cloth calculated once), everything else is built here."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

Z = np.load(f"{HERE}/pack_cloth.npz"); BAG, LID, BACK = Z["bag"], Z["lid"], Z["back"]; R, C = BAG.shape[:2]
AROUND = float(np.linalg.norm(np.roll(BAG, -1, 1) - BAG, axis=2).sum(1).mean()); UP = float(np.linalg.norm(np.diff(BAG, axis=0), axis=2).sum(0).mean())
LW, LL = float(np.linalg.norm(np.diff(LID, axis=1), axis=2).sum(1).mean()), float(np.linalg.norm(np.diff(LID, axis=0), axis=2).sum(0).mean())


def normals(P, closed):
    du = np.roll(P, -1, 1) - np.roll(P, 1, 1) if closed else np.gradient(P, axis=1); n = np.cross(du, np.gradient(P, axis=0)); return n / np.maximum(1e-9, np.linalg.norm(n, axis=2, keepdims=True))


N = normals(BAG, True)
def skin(i, j, off=0.0): i = max(0, min(R - 1, i)); a = int(i); b = min(R - 1, a + 1); f = i - a; return V(BAG[a, j % C] * (1 - f) + BAG[b, j % C] * f) + V(N[a, j % C]) * off


def over(i, j, off):
    """a point that lies on the folds around it"""
    a = max(0, min(R - 1, int(round(i)))); I, J = range(max(0, a - 2), min(R, a + 3)), [(int(round(j)) + d) % C for d in range(-3, 4)]; q = BAG[I][:, J].reshape(-1, 3); n = N[I][:, J].reshape(-1, 3).mean(0); n /= np.linalg.norm(n); c = q.mean(0); return V(c + n * (((q - c) @ n).max() * .85 + off))


def ribbon(p, name, pts, w, mat="strap", th=.0036, up=(0, 0, 1), torn_end=True, share=None, dens=1.2, lods=(1, 2, 99)):
    """a strap through points; the last end is frayed"""
    k = lods[p.lod]; q = pts if p.lod == 0 else [pts[0]] + pts[k:-1:k] + [pts[-1]]; n = len(q)
    sweep(p, name, q, rect(w, th), mat, up=up, scale=None if p.lod else [(1, 1)] * (n - 1) + [(.86 if torn_end else 1, 1)], share=share, smooth=60, dens=dens, cut=(0, 0))
    if torn_end and p.lod == 0:
        d = (V(q[-1]) - V(q[-2])).normalized(); s = d.cross(V(up(1) if callable(up) else up)).normalized(); r = random.Random(seed(name))
        for i in range(5):
            a = V(q[-1]) + s * w * (i - 2) * .19; sweep(p, f"{name} thread{i}", [a - d * .004, a + d * r.uniform(.010, .022) + s * r.uniform(-.004, .004), a + d * r.uniform(.026, .048) + s * r.uniform(-.012, .012) + V((0, 0, -.003))], round_(.0014, 3), "thread", share="thread", caps=(0, 0), smooth=80, scale=[1.2, 1, .4])


def buckle(p, name, at, side, along, w=.030, h=.026, d=.0032):
    if p.lod: return
    a, s, u = V(at), V(side).normalized(), V(along).normalized(); o = [a + s * x * w / 2 + u * y * h / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    n = s.cross(u).normalized(); sweep(p, name, o, rect(d, d), "iron", up=n, closed=True, share="buckle", smooth=30, dens=1.4)
    sweep(p, name + " pin", [a - u * h * .52 + n * .003, a + u * h * .55 + n * .0035], round_(.0015, 4), "iron", share="buckle pin", caps=(0, 0), smooth=80)


def boot(p, at, rot):
    with p.at(at, rot):
        S = [(.028, .255, .047, .058), (.026, .215, .046, .057), (.022, .160, .0415, .052), (.017, .115, .0375, .047), (.003, .080, .0365, .052), (-.027, .055, .0385, .053), (-.070, .044, .0415, .042), (-.115, .037, .0465, .0345), (-.155, .033, .0455, .0305), (-.186, .031, .0370, .0265), (-.204, .030, .0205, .0180)]
        if p.lod == 1: S = [S[i] for i in (0, 2, 4, 6, 8, 10)]
        if p.lod == 2: S = [S[0], S[4], S[10]]
        crease = random.Random(3); n = p.q(12, 7, 4)
        sweep(p, "upper", [(.004 * sin(i * 1.7), y, z) for i, (y, z, _, _) in enumerate(S)], round_(1, n), "leather", up=(1, 0, 0), scale=[(b * (1 + crease.uniform(-.03, .03)), a_ * (1 + crease.uniform(-.03, .03))) for _, _, a_, b in S], caps=(0, 1), smooth=70, dens=1.1)
        ring_ = [(.0435 * cos(tau * i / 12), .028 + .0535 * sin(tau * i / 12), .2515) for i in range(12)] if p.lod == 0 else None
        if p.lod == 0:
            solid(p, "opening", ring_, [list(range(12))], "dark", dens=.5)
            sweep(p, "collar", [(.0460 * cos(tau * i / 14), .028 + .0570 * sin(tau * i / 14), .2525) for i in range(14)], rect(.006, .011, .0018), "leather", up=(0, 0, 1), closed=True, smooth=60)
        if p.lod < 2:
            lathe(p, "heel cup", [(0, -.036), (.022, -.032), (.0375, -.016), (.0425, .006), (.0395, .030), (.031, .050)] if p.lod == 0 else [(.030, -.03), (.0425, .004), (.031, .05)], p.q(12, 7), "leather", (0, .0200, .054), smooth=70)
        o = [(.030, .058), (0, .069), (-.030, .058), (-.0375, .026), (-.031, -.02), (-.037, -.07), (-.0505, -.12), (-.0495, -.165), (-.031, -.200), (0, -.214), (.031, -.200), (.0485, -.165), (.0475, -.12), (.033, -.07), (.029, -.02), (.0375, .026)]
        if p.lod: o = [o[i] for i in ((1, 3, 5, 7, 9, 11, 13, 15) if p.lod == 1 else (1, 3, 7, 9, 11, 15))]
        plate(p, "sole", o, .012, "sole", (0, 0, .0095), c=.002, smooth=40)
        if p.lod < 2: plate(p, "heel", [(.030, .057), (0, .068), (-.030, .057), (-.0365, .026), (-.0325, -.004), (.0315, -.004), (.0365, .026)], .020, "sole", (0, 0, -.0105), smooth=40)
        if p.lod == 0:
            for i in range(5):
                y, z = -.082 + i * .020, .0885 + i * .0125 + (i > 2) * .012 * (i - 2)
                for s in (-1, 1): nail(p, f"eye{i}{s}", (s * .0205, y - .003, z - .004), (62, 0, 0), .0040, .0015, "iron", "eye", 6)
                sweep(p, f"lace{i}", [(-.0205, y - .004, z - .003), (0, y - .009, z + .006), (.0205, y - .004 + (.018 if i < 4 else 0), z - .003 + (.012 if i < 4 else 0))], round_(.0019, 3), "lace", share="lace", caps=(0, 0), smooth=80)
            sweep(p, "tongue", [(0, -.016, .130), (0, -.0285, .165), (.002, -.0325, .205), (.004, -.0370, .247)], rect(.036, .0040, .0012), "leather", up=(0, -.8, .4), scale=[1, 1.05, 1.1, .85], smooth=60)


def mug(p, at, rot):
    with p.at(at, rot):
        prof = [(0, .0045), (.0355, .0045), (.0372, .008), (.0382, .074), (.0400, .0785), (.0418, .0770), (.0400, .0720), (.0390, .006), (.0365, 0), (0, .0012)] if p.lod == 0 else [(0, .006), (.038, .006), (.0405, .0785), (.0385, 0), (0, 0)]
        lathe(p, "mug", prof[::-1], p.q(16, 8, 5), "enamel", smooth=50, dens=1.4)
        if p.lod < 2:
            H = [(.0385, 0, .064), (.0530, 0, .0655), (.0640, 0, .054), (.0645, 0, .036), (.0540, 0, .0215), (.0385, 0, .019)]; sweep(p, "ear", H if p.lod == 0 else [H[0], H[2], H[3], H[5]], rect(.0100, .0036, .001), "enamel", up=(0, 1, 0) if False else None, smooth=60, caps=(0, 0), dens=1.4)


LOGY, LOGZ, LOGR = .215, .122, .128


def log(p):
    r = random.Random(6); n = p.q(9, 4, 2); m = p.q(13, 8, 5); pr = [(cos(tau * i / m) * r.uniform(.965, 1.03), sin(tau * i / m) * r.uniform(.965, 1.03)) for i in range(m)] if p.lod == 0 else round_(1, m)
    xs = [-.605 + 1.19 * i / (n - 1) for i in range(n)]
    sweep(p, "log", [(x, LOGY + .008 * sin(x * 4), LOGZ + .006 * cos(x * 5)) for x in xs], pr, "log", up=(0, 0, 1), scale=[(LOGR * (1.05 - .10 * i / (n - 1)) * r.uniform(.985, 1.015),) * 2 for i in range(n)], cut=(.10, -.16), smooth=50, dens=.80)
    if p.lod < 2:
        stub = [(-.395, .150, .205), (-.420, .100, .275), (-.432, .070, .325)]; sweep(p, "log stub", stub if p.lod == 0 else [stub[0], stub[2]], round_(1, p.q(7, 4)), "log", scale=[.034, .025, .019] if p.lod == 0 else [.034, .019], cut=(0, .5), smooth=60)


def build(p):
    log(p)
    grid(p, "sack", BAG, "canvas", (AROUND, UP), ((2, 4), (6, 8), (13, 16)), True, dens=1.05)
    if p.lod < 2:
        a = 17; grid(p, "sack inside", BAG[a:], "canvas dark", (AROUND, UP * (R - a) / R), ((6, 8), (11, 16)), True, dens=.45, flip=True, dense=False, off=-.0042)
        j = range(0, C, 8 if p.lod == 0 else 16); solid(p, "depth", [tuple(BAG[a + 1, k] - N[a + 1, k] * .005) for k in j], [list(range(len(j)))], "dark", dens=.25)
        grid(p, "lid", LID, "canvas", (LW, LL), ((2, 3), (6, 6)), dens=.95, flip=True, off=-.0020)
    if p.lod == 0: grid(p, "lid under", LID, "canvas", (LW, LL), ((3, 5),), dens=.4, dense=False, off=.0020)
    # patch pocket with its own small lid
    J = np.arange(-9, 10); I = slice(12, 28); P0, n0 = BAG[I][:, J % C], N[I][:, J % C]; h, w = P0.shape[:2]; vv, uu = np.meshgrid(np.linspace(0, 1, h), np.linspace(0, 1, w), indexing="ij")
    bulge = .0035 + .034 * (1 - np.abs(2 * uu - 1) ** 5) * (1 - np.abs(2 * vv - 1) ** 6) * (1.15 - .45 * vv) + .0022 * np.sin(uu * 17 + vv * 9) * (vv * (1 - vv) * 4)
    PW, PH = .205, .185
    if p.lod < 2: grid(p, "pocket", P0 + n0 * bulge[..., None], "canvas", (PW, PH), ((2, 2), (7, 9)), dens=1.1)
    if p.lod == 0:
        I2 = slice(24, 32); J2 = np.arange(-10, 11); P1, n1 = BAG[I2][:, J2 % C], N[I2][:, J2 % C]; t = np.linspace(0, 1, P1.shape[0])[:, None]; s = np.linspace(-1, 1, P1.shape[1])[None, :]
        off = .0065 + .0325 * np.clip(1 - t * 1.05, 0, 1) ** .55 * (1 - np.abs(s) ** 6 * .85) + .003 * np.sin(s * 6 + 1); grid(p, "pocket lid", P1 + n1 * off[..., None], "canvas", (.222, .080), ((2, 2),), dens=1.1)
        m = skin(24.0, 0, .0405); u = (skin(28, 0) - skin(22, 0)).normalized(); buckle(p, "buckle pocket", m, (1, 0, 0), u, .026, .022)
        ribbon(p, "tab", [skin(28.6, 0, .029), skin(26.4, 0, .0385), skin(24.0, 0, .0430), skin(20.6, 0, .0430), skin(18.6, 1, .0440)], .0165, "leather", .003, up=lambda t: tuple(N[24, 0]), torn_end=False)
    # leather straps on the front, the buckles nobody closed again
    if p.lod < 2:
        for k, j in ((0, 15), (1, -15)):
            rows = [1, 5, 9, 13, 17, 21, 25, 29, 32]; q = [over(i, j, .0030) for i in rows]; end = (skin(33, j, .030), skin(32, j + (2 if k else -1), .058), skin(29, j + (4 if k else -2), .070)); ribbon(p, f"strap{k}", q + list(end), .0235, "leather", .0036, up=lambda t, j=j: tuple(N[int(1 + 32 * min(1, t * 1.15)) if t < .86 else 30, j % C] + (V((0, 0, .8)) if t > .75 else V())), torn_end=False, lods=(1, 3, 99))
            buckle(p, f"buckle{k}", over(20, j, .0068), (1, 0, 0), skin(22, j) - skin(18, j), .034, .028)
    # the carrying straps: torn out at the lower end
    left = [(-.060, .100, .232), (-.112, .088, .272), (-.166, .058, .262), (-.206, .018, .170), (-.236, -.032, .070), (-.270, -.090, .018), (-.312, -.150, .0065), (-.372, -.196, .0075), (-.438, -.212, .0060), (-.498, -.242, .0055)]
    right = [(.158, -.020, .070), (.196, -.050, .042), (.232, -.096, .012), (.262, -.158, .0060), (.268, -.228, .0065), (.232, -.292, .0060), (.176, -.330, .0110), (.128, -.338, .0055)]
    if p.lod < 2:
        ribbon(p, "carry left", left, .046, "strap", .0050, up=lambda t: V((-.85, -.25, .45)).lerp(V((-.02, .05, 1)), min(1, max(0, (t - .30) * 2.6))), lods=(1, 2, 99))
        ribbon(p, "carry right", right, .046, "strap", .0050, up=lambda t: V((.35, -.55, .75)).lerp(V((.0, .02, 1)), min(1, t * 3)), lods=(1, 2, 99))
        buckle(p, "buckle carry", V(right[4]) + V((.002, .0, .0062)), (1, 0, 0), (0, 1, 0), .058, .040, .0046)
    if p.lod == 0:
        for k, j in ((0, -3), (1, 3)): sweep(p, f"cord{k}", [over(38, j, -.004), over(36, j, .0035), over(34, j * 1.4, .0032), over(31.6, j * 1.2 - 1, .0032), over(29.4 + 1.4 * k, j * 1.9, .0032)], round_(.0027, 4), "lace", caps=(0, 0), smooth=80, dens=1.1)
    mug(p, (-.205, -.325, .0425), (86, 0, 38)); boot(p, (.395, -.150, .049), (0, 84, 24))
    if p.lod < 2:
        for i, (x, y, a, b, h_, r_) in enumerate(((-.16, -.150, .070, .040, .020, 10), (.17, -.120, .060, .038, .018, -30), (.55, .100, .075, .060, .034, 50), (-.55, .095, .080, .060, .036, 20), (.02, -.185, .050, .030, .014, 0))): clod(p, f"clod{i}", (x, y, -.003), (a, b, h_), "soil", r_)
    if p.lod == 0:
        for i, (x, y, z, a, k, tip) in enumerate(((-.05, -.260, .003, 20, 1.2, 4), (.10, -.265, .003, 130, 1.0, -5), (-.34, -.06, .003, 75, 1.1, 5), (.29, .035, .004, -40, 1.15, 8), (-.02, -.40, .003, 200, 1.05, 4))):
            with p.at((x, y, z), (tip, -tip * .6, a), k): solid(p, "litter", [(-.021, 0, .001), (-.008, -.0125, .0035), (.008, -.0105, .003), (.024, 0, 0), (.008, .0105, .003), (-.008, .0125, .0035), (0, 0, .0005)], [[0, 1, 6], [1, 2, 6], [2, 3, 6], [3, 4, 6], [4, 5, 6], [5, 0, 6]], "litter", share="litter", smooth=80, flat=80)
    top = V(BAG[-1].mean(0))
    with p.group("Full", pivot=top): full(p, top)


def full(p, top):
    """what sticks out of the mouth"""
    with p.at((.022, .056, .352), (0, -5, 7)):
        n = p.q(5, 2, 2); sweep(p, "blanket", [(-.152 + .304 * i / (n - 1), .006 * sin(i * 2.0), .004 * cos(i * 1.4)) for i in range(n)], round_(1, p.q(13, 7, 4)), "wool", up=(0, 0, 1), scale=[(.058 * k, .052 * k) for k in ((.93, 1.03, .92, 1.02, .95) if n == 5 else (.95, .95))], smooth=70, dens=1.1)
        if p.lod < 2:
            for i, x in enumerate((-.090, .078)): m = p.q(12, 6); sweep(p, f"cord blanket{i}", [(x + .002 * sin(3 * k), .0590 * cos(tau * k / m), .0530 * sin(tau * k / m)) for k in range(m)], rect(.0080, .0042), "leather", up=(1, 0, 0), closed=True, share="cord blanket", smooth=70)
    if p.lod < 2:
        with p.at((.050, -.012, .345), (62, 6, 12)):
            for i, (dx, a, dz) in enumerate(((0, 0, 0), (.006, 5.5, .0022), (-.007, -4.5, .0044))[:p.q(3, 1)]): box(p, f"paper{i}", (.104, .146, .0016), (dx, .008 * i, dz), (0, 0, a), "paper", 0, "z-", "y", share=f"paper{i}", dens=1.25)
            if p.lod == 0: sweep(p, "string", [(-.0560, .010, -.0012), (.0560, .013, -.0012), (.0560, .013, .0072), (-.0560, .010, .0072)], round_(.0014, 3), "lace", up=(0, 1, 0), closed=True, smooth=80, share="string")
        with p.at((-.030, -.262, .0350), (0, 90, 28)):
            lathe(p, "tin", [(0, 0), (.0345, 0), (.0362, .0022), (.0350, .0045), (.0350, .0330), (.0342, .0345), (.0350, .0360), (.0350, .0905), (.0364, .0930), (.0350, .0952), (.0335, .0925), (0, .0925)] if p.lod == 0 else [(.0355, 0), (.0355, .095), (0, .0935)], p.q(14, 7), "tin", smooth=45, dens=1.1)


def canvas(t, dark=0.0):
    k = cloth(t, "#6A5F46", "#A0957C", "#2A251B", .75, .0032, (.0, .17)); u, v, _ = t.xyz(t.loc); P = t.pos; m, f = t.noise(P, 9, 5), t.noise(P, 60, 4)
    mould = t.step(m * .8 + t.noise(P, 30, 4) * .35, .62, .80); k["color"] = t.mix(mould * .55, k["color"], hx("#34382A")); z = t.xyz(P)[2]
    mud = t.step(z + (m - .5) * .12 - f * .03, .015, .085, 1.0, 0.0); k["color"] = t.mix(mud * .85, k["color"], t.mix(f, hx("#2B2116"), hx("#4A3826"))); k["rough"] = t.lerp(mud, k["rough"], .95); k["h"] = k["h"] * .8 + mud * f * .0012
    if dark: k["color"] = t.dim(k["color"], dark)
    return k


def eyelets(t):
    k = canvas(t); u, v, _ = t.xyz(t.loc); return k


def bark(t):
    """bark on the outside, year rings on the sawn ends, moss on what looks up"""
    L, P = t.loc, t.pos; x, y, z = t.xyz(L); n = K(t, t.new("ShaderNodeNewGeometry").outputs["Normal"]); end = t.step(t.xyz(n)[0].abs(), .72, .80); r = t.vec("LENGTH", t.join(0.0, y, z)); a = t.math("ARCTAN2", z, y)
    w, m, f = t.noise(P, 7, 5), t.noise(P, 26, 5), t.noise(P, 110, 3)
    q = t.join(x * 5.0 + w * 1.2, a * 5.2 + w * 1.6, 0.0); c1 = t.cells(q, 1.0, "DISTANCE_TO_EDGE"); crack = t.step(c1 + f * .06, .03, .20, 1.0, 0.0)
    b = t.mix(m, hx("#4B4238"), hx("#7C7262")); b = t.mix(crack * .9, b, hx("#1C1611")); b = t.mix(t.step(f * .6 + m * .5, .62, .80) * .5, b, hx("#9A9588"))
    ring_ = ((r + (w - .5) * .020) / .0075).fract(); late = t.step(ring_, .4, .9) * t.step(ring_, .92, 1.0, 1.0, 0.0); ray = t.step((t.noise(t.join(a * 3.0, r * 6.0, 0.0), 3.0, 4) - .5).abs(), .0, .03, 1.0, 0.0) * t.step(r, .01, .05)
    e = t.mix(late * .7, hx("#8E7A5C"), hx("#54422F")); e = t.mix(ray * .7, e, hx("#1B130D")); e = t.mix(t.step(w + m * .3, .5, .9) * .6, e, hx("#5F5E52")); e = t.mix(t.step(r, LOGR * .88, LOGR * .95), e, hx("#2A2018"))
    g = t.step(t.up() * .38 + w * .55 + m * .30, .60, .86) * (end * .85).inv(); c = t.mix(end, b, e); c = t.mix(g, c, t.mix(f, hx("#3A4A1E"), hx("#7E8C3E"))); d = t.step(t.xyz(P)[2] + (m - .5) * .05, .0, .05, 1.0, 0.0); c = t.mix(d * .8, c, hx("#2A2015"))
    h = t.lerp(end, crack * -.0075 + m * .0030 + f * .0010, late * -.0004 - ray * .0022 + f * .0006) + g * (f * .0045 + .0015)
    return Skin(color=c, metal=0.0, rough=t.lerp(g, .90, .96), h=h, bev=.004, reach=.10)


def enamel(t):
    P, L = t.pos, t.loc; x, y, z = t.xyz(L); n, f = t.noise(P, 34, 5), t.noise(P, 130, 3); ed = t.edge(.004); chip = t.step(n * .8 + ed * .7 + f * .12, .70, .725); ringed = t.step(n * .8 + ed * .7 + f * .12, .655, .72)
    c = t.mix(n, hx("#C9C5B4"), hx("#E2DECF")); c = t.mix(t.step(t.cavity(.03) + f * .3, .35, .9) * .6, c, hx("#6A5E48")); c = t.mix(ringed * .7, c, hx("#7A4A2C")); c = t.mix(chip, c, t.mix(f, hx("#1E1C1B"), hx("#5E3420")))
    return Skin(color=c, metal=0.0, rough=t.lerp(chip, .24, .8), h=chip * -.0004 + n * .0003, bev=.0012)


def wool(t):
    k = cloth(t, "#565C5E", "#8F9490", "#23262A", .15, .0052, (-.5, -.4)); x = t.xyz(t.loc)[0]; s = t.step(((x + 50.0) / .110).fract(), .70, .72) * t.step(((x + 50.0) / .110).fract(), .93, .95, 1.0, 0.0); f = t.noise(t.loc, 150, 3)
    k["color"] = t.mix(s * .85, k["color"], t.mix(f, hx("#8E8672"), hx("#B9B09A"))); k["h"] = k["h"] + f * .0012; k["rough"] = .97; return k


def paper(t):
    L, P = t.loc, t.pos; x, y, z = t.xyz(L); n, f = t.noise(P, 16, 5), t.noise(L, 90, 3); c = t.mix(n, hx("#B9AB88"), hx("#DDD3B6")); c = t.mix(t.step(t.edge(.012) + n * .5, .42, .85) * .55, c, hx("#7D6643"))
    row = (x / .0098).fract(); word = t.step(t.noise(t.join(y * 95.0, (x / .0098 - row) * 7.3, 0.0), 1.0, 2), .42, .50); line = t.step(row, .30, .36) * t.step(row, .62, .68, 1.0, 0.0) * word * t.step(t.edge(.016), .25, .10); c = t.mix(line * .78, c, hx("#2A2638"))
    return Skin(color=c, metal=0.0, rough=.88, h=n * .0010, bev=.0006)


def tin(t):
    x, y, z = t.xyz(t.pos); k = iron(t, ("#7E8280", "#A6A9A2"), .50, 0, .1, .30, 0, .6, .015); L = t.xyz(t.loc)[2]; return k


p = Prop("DH_PACK_DEAD_V01"); p.ground = 0
p.mats = {"canvas": canvas, "canvas dark": lambda t: canvas(t, .42), "dark": plain("#0C0A07", 0, .97, .2), "log": bark, "leather": leather, "strap": lambda t: cloth(t, "#5C5038", "#938769", "#231D13", .6, .0040, (.0, .06)), "thread": plain("#8A7E60", 0, .95, .3, .0002), "lace": plain("#3A3022", 0, .9, .3, .0002),
          "iron": lambda t: iron(t, ("#33393A", "#565E60"), .58, 0, .4, .36), "sole": plain("#241C16", 0, .82, .35, .0012), "enamel": enamel, "wool": wool, "paper": paper, "tin": tin, "soil": soil_skin, "litter": plain("#8A6A34", 0, .7, .4, .0006, .0006, 60)}
SHOTS = {"near day": dict(eye=(.62, -1.35, .95), at=(.02, 0, .20), fov=44), "front day": dict(eye=(.05, -.95, .62), at=(.0, 0, .22), fov=44), "empty day": dict(eye=(.25, -.85, 1.0), at=(0, .04, .28), fov=44, show=["Body"]),
         "near torch": dict(eye=(.35, -1.45, 1.35), at=(.02, 0, .20), fov=42, light="torch"), "5m torch": dict(eye=(1.5, -4.7, 1.62), at=(0, 0, .22), fov=18, light="torch"), "5m day": dict(eye=(1.5, -4.7, 1.62), at=(0, 0, .22), fov=18),
         "boot day": dict(eye=(.75, -.72, .42), at=(.37, -.16, .06), fov=34), "mug day": dict(eye=(-.45, -.75, .35), at=(-.20, -.30, .04), fov=30), "tier1": dict(eye=(.62, -1.35, .95), at=(.02, 0, .20), fov=44, lod=1), "tier2": dict(eye=(.62, -1.35, .95), at=(.02, 0, .20), fov=44, lod=2)}
if __name__ == "__main__": run(p, build, "DeadPack", SHOTS)
