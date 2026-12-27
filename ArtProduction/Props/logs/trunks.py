"""The fallen trunks at the lair, second step: their shape.   blender -b --factory-startup --python-exit-code 1 --python trunks.py -- PROJECT PAINT OUT
Two spruces that the wind tore out with their roots; the second one broke when it fell. Writes the six delivered models in their place, with the names and ids that the prefabs know, and points their two materials to the new sheet. Unity's numbers: y up, the trunk along z, the roots at the low end."""
import os, re, shutil, sys
import numpy as np
PROJECT, PAINT, OUT = sys.argv[sys.argv.index("--") + 1:][:3]; HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.environ.get("SPLIT", HERE + "/../split"), os.environ.get("PROPS", HERE + "/..")]
import split, fbxids
os.environ["PROPS_PROJECT"], os.environ["PROPS_OUT"] = PROJECT, OUT; import unity
SET, HOME = "Assets/Art/Production/", "Assets/Campaign/Props/DH_WINDTHROW_BARK"; rad = np.radians; Y = np.array([0, 1, 0.]); unit = lambda v: v / np.linalg.norm(v); mix = lambda a, b, t: a + (b - a) * t
LIMBS = eval(re.search(r"^LIMBS = (\[.*\])$", open(HERE + "/paint_wind.py").read(), re.M)[1])                                                                                       # the same places as in the paint
pix = lambda x, y: (x / 4096, 1 - y / 2048)


class Mesh:
    """faces in groups; inside of a group the light runs softly over the edges"""
    def __init__(s): s.p, s.t, s.f, s.g, s.now = [], [], [], [], 0
    def group(s): s.now += 1
    def tri(s, p, t, want):
        p = np.array(p, float); n = np.cross(p[1] - p[0], p[2] - p[0])
        if np.linalg.norm(n) < 1e-8: return
        s.p.append(p); s.t.append(np.array(t, float)); s.f.append(n if n @ want > 0 else -n); s.g.append(s.now)
    def quad(s, p, t, want): k = ((0, 1, 2), (0, 2, 3)) if np.linalg.norm(np.subtract(p[0], p[2])) <= np.linalg.norm(np.subtract(p[1], p[3])) else ((0, 1, 3), (1, 2, 3)); [s.tri([p[i] for i in q], [t[i] for i in q], want) for q in k]
    def done(s, wind):
        P, T, F = np.array(s.p), np.array(s.t), np.array(s.f); key = np.c_[np.repeat(s.g, 3), np.round(P.reshape(-1, 3), 5)]; _, at = np.unique(key, axis=0, return_inverse=True); at = at.ravel(); N = np.zeros((at.max() + 1, 3)); np.add.at(N, at, np.repeat(F, 3, 0)); N = N[at]; N /= np.maximum(1e-12, np.linalg.norm(N, axis=1, keepdims=True)); N = N.reshape(-1, 3, 3)
        wrong = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * F).sum(1) * wind < 0; P[wrong], N[wrong], T[wrong] = P[wrong][:, ::-1], N[wrong][:, ::-1], T[wrong][:, ::-1]; g = split.Geo(); g.v, idx = np.unique(np.round(P.reshape(-1, 3), 6), axis=0, return_inverse=True); g.idx = idx.ravel(); g.end = np.arange(len(g.idx)) % 3 == 2; g.normal = N.reshape(-1, 3); return g, T.reshape(-1, 2)


def tube(m, path, r, n, uv, end=None, turn=0.0):
    """along points; uv(k, j): in the sheet for ring k, side j; end: None if it ends in the earth or as a thread, or (random numbers, splinters) if it is torn off"""
    path, r = np.asarray(path, float), np.asarray(r, float); d = np.gradient(path, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True); e = unit(np.cross(d[0], Y if abs(d[0][1]) < .9 else [1, 0, 0])); R = []
    for k in range(len(path)): e = unit(e - d[k] * (e @ d[k])); f = np.cross(d[k], e); a = turn + np.arange(n + 1) / n * 2 * np.pi; R.append(path[k] + r[k] * (np.cos(a)[:, None] * e + np.sin(a)[:, None] * f)); last = (e, f)
    m.group()
    for k in range(len(path) - 1):
        for j in range(n): p = [R[k][j], R[k + 1][j], R[k + 1][j + 1], R[k][j + 1]]; m.quad(p, [uv(k, j), uv(k + 1, j), uv(k + 1, j + 1), uv(k, j + 1)], np.mean(p, 0) - (path[k] + path[k + 1]) / 2)
    if end is None: return
    g, splinters = end; c, ax, big = path[-1], d[-1], r[-1]; mid = c + ax * big * g.uniform(-.3, .4) + last[0] * big * g.uniform(-.3, .3); x0 = g.random() * .8; m.group()
    for j in range(n): m.tri([R[-1][j], R[-1][j + 1], mid], [torn(x0 + .06 * j / n, .45), torn(x0 + .06 * (j + 1) / n, .45), torn(x0 + .06 * (j + .5) / n, .6)], ax)
    for _ in range(splinters):
        b = g.uniform(0, 2 * np.pi); o = np.cos(b) * last[0] + np.sin(b) * last[1]; side = np.cross(ax, o); q = c + o * big * g.uniform(.4, .75) - ax * big * .4; w = big * g.uniform(.25, .45); top = q + ax * big * g.uniform(1.0, 3.6) + o * big * g.uniform(-.3, .5); B = [q + o * w * .6, q + side * w - o * w * .4, q - side * w - o * w * .4]; m.group(); x0 = g.random() * .9
        for j in range(3): m.tri([B[j], B[(j + 1) % 3], top], [torn(x0 + .02 * j, .95), torn(x0 + .02 * (j + 1), .95), torn(x0 + .02 * (j + .5), .1)], (B[j] + B[(j + 1) % 3]) / 2 - q)


torn = lambda x, y: pix(2024 + 1008 * (x % 1.0001), 1326 + 700 * np.clip(y, 0, 1)); loose = lambda x, z: pix(3064 + 512 + 440 * np.clip(x, -1, 1), 1320 + 356 + 320 * np.clip(z, -1, 1)); disc = lambda x, y, front: pix(500 + 1000 * front + 478 * np.clip(x, -1, 1), 1340 - 478 * np.clip(y, -1, 1))


def stray(g, n=8):
    """how something that grows leaves the straight line, about 1 at the end"""
    a, out = g.normal(0, 1, 3), [np.zeros(3)]
    for _ in range(n): a = .6 * a + .8 * g.normal(0, 1, 3); out.append(out[-1] + a * .6 / n ** .5)
    return np.array(out)


def tree(variant, tier):
    rng = lambda *part: np.random.default_rng([40 + variant, *part]); m = Mesh(); LOW = -.05; Z0 = -2.42; second = variant == 2; phase = rng(0).uniform(0, 6.3, 4)      # every part has its own numbers, so all tiers show the same tree
    # ---------------- the trunk: it hangs in its roots and lies down on the ground
    thick = lambda s: .238 - .013 * s + .045 * np.exp(-s / .9) + .10 * np.exp(-s / .20)
    def middle(s): return np.array([.05 * np.sin(s * 1.1 + phase[0]) + .022 * s, thick(s) + LOW + .58 * np.clip(1 - s / 4.3, 0, 1) ** 1.45 + .012 * np.sin(2.3 * s + phase[1]), Z0 + s])
    lump = lambda s, a: 1 + .030 * np.sin(2 * a + phase[2] + .5 * s) + .022 * np.sin(3 * a + phase[3] - .8 * s) + .16 * np.exp(-s / .22) * np.cos(5 * a + phase[1]) + .018 * np.sin(7 * s + 2 * a)
    def swell(s, a): return sum(.55 * l[2] * np.exp(-(((s - l[0]) / (2.0 * l[2])) ** 2 + ((((a + 90) / 360 - l[1] + .5) % 1 - .5) * 1.5 / (2.0 * l[2])) ** 2)) for l in LIMBS)
    yaw, move = (rad(7), np.array([.17, 0, .02])) if second else (0, np.zeros(3)); turn = np.array([[np.cos(yaw), 0, np.sin(yaw)], [0, 1, 0], [-np.sin(yaw), 0, np.cos(yaw)]]); BREAK = 3.05
    def skin(s, a, piece, k=1.0):
        p = middle(s); r = (thick(s) * lump(s, rad(a)) + swell(s, a)) * k; q = p + np.array([np.cos(rad(a)) * r, np.sin(rad(a)) * r, 0]); return place(q, piece)
    def place(q, piece): c = middle(BREAK); return (turn @ (q - c)) + c + move - [0, .035, 0] if piece else np.asarray(q)
    n = (18, 10, 6)[tier]; a = np.arange(n + 1) / n * 360 - 90; bark = lambda s, x: pix(8 + 4080 * np.clip(s, 0, 5.2) / 5.2, 8 + 816 * x)
    def ends(piece): return ((0, 2.86), (3.12, 4.98))[piece] if second else (0, 5.02)
    def ragged(piece, end): p = rng(1, piece, end).uniform(0, 6.3, 4); b = rad(a); return (.030 * np.sin(3 * b + p[0]) + .024 * np.sin(5 * b + p[1]) + .020 * np.sin(8 * b + p[2]) + .012 * np.sin(13 * b + p[3])) * (1, .8, .4)[tier]
    for piece in range(2 if second else 1):
        s0, s1 = ends(piece); count = max(2, int(round((s1 - s0) / (.27, .75, 2.6)[tier])) + 1); S = s0 + (s1 - s0) * np.linspace(0, 1, count) ** (1.25 if piece == 0 else 1); first, last = (ragged(piece, 0) if piece else np.zeros(n + 1)), ragged(piece, 1); m.group(); full = (1.0, 1.015, 1.06)[tier]
        at = lambda k, j: S[k] + (first[j] if k == 0 else last[j] if k == count - 1 else 0); R = [[skin(at(k, j), a[j], piece, full) for j in range(n + 1)] for k in range(count)]; C = [place(middle(s), piece) for s in S]
        for k in range(count - 1):
            for j in range(n): p = [R[k][j], R[k + 1][j], R[k + 1][j + 1], R[k][j + 1]]; m.quad(p, [bark(at(k_, j_), j_ / n) for k_, j_ in ((k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1))], np.mean(p, 0) - (C[k] + C[k + 1]) / 2)
        for k, sgn in ((0, -1), (count - 1, 1)):                                                                                                                    # broken: the wood stands out in long splinters
            if k == 0 and not piece: continue
            g = rng(2, piece, int(k > 0)); side = g.uniform(0, 360); c, rim = C[k], R[k]; ax = turn @ np.array([0, 0, sgn]) if piece else np.array([0, 0, sgn * 1.]); m.group(); inner = [c + (p - c) * .90 - ax * .012 for p in rim]; hollow = [c + (p - c) * .52 + ax * (g.uniform(-.10, .06) if tier < 2 else 0) for p in rim[:-1]]; hollow.append(hollow[0]); mid = c + ax * g.uniform(-.08, .02)
            for j in range(n):
                m.quad([rim[j], rim[j + 1], inner[j + 1], inner[j]], [torn(j / n, .0), torn((j + 1) / n, .0), torn((j + 1) / n, .04), torn(j / n, .04)], ax)
                if tier == 2: m.tri([inner[j], inner[j + 1], mid], [torn(j / n, .1), torn((j + 1) / n, .1), torn((j + .5) / n, .4)], ax); continue
                m.quad([inner[j], inner[j + 1], hollow[j + 1], hollow[j]], [torn(j / n, .05), torn((j + 1) / n, .05), torn((j + 1) / n, .30), torn(j / n, .30)], ax); m.tri([hollow[j], hollow[j + 1], mid], [torn(j / n, .3), torn((j + 1) / n, .3), torn((j + .5) / n, .5)], ax)
            for i in range((13, 5, 0)[tier]):
                g = rng(3, piece, int(k > 0), i); b = rad(side + g.normal(0, 70)); q = g.uniform(.25, .82); r = thick(S[k]); e1 = np.array([np.cos(b), np.sin(b), 0.]); e1 = turn @ e1 if piece else e1; e2 = np.cross(ax, e1); o = c + e1 * r * q - ax * .06; w, high, flat = g.uniform(.022, .052), g.uniform(.10, .36) * (1.25 - .5 * q) + .05, g.uniform(.25, .5); top = o + ax * high + e1 * g.uniform(-.02, .05) + e2 * g.uniform(-.03, .03); base = [o + e2 * w, o + e1 * w * flat, o - e2 * w, o - e1 * w * flat]; half = [mix(z, top, .55) + e1 * .3 * w * np.sin(i) + (z - o) * .22 for z in base]; m.group(); x0 = g.random() * .9
                for j in range(4): z = (j + 1) % 4; p = [base[j], base[z], half[z], half[j]]; m.quad(p, [torn(x0 + .024 * j, .95), torn(x0 + .024 * (j + 1), .95), torn(x0 + .024 * (j + 1), .5), torn(x0 + .024 * j, .5)], np.mean(p, 0) - mix(o, top, .3)); m.tri([half[j], half[z], top], [torn(x0 + .024 * j, .5), torn(x0 + .024 * (j + 1), .5), torn(x0 + .024 * (j + .5), .05)], np.mean([half[j], half[z]], 0) - mix(o, top, .55))
        # ---------------- its dead limbs, broken off at different lengths
        for i, (s, t, r, long, lean, bend) in enumerate(LIMBS):
            if not s0 + .12 < s < s1 - .10 or (tier == 2 and long < .5): continue
            g = rng(4, i); b = 360 * t - 90 + g.uniform(-4, 4); o = skin(s, b, piece); c = place(middle(s), piece); out = unit(o - c); along = turn @ np.array([0, 0, 1.]) if piece else np.array([0, 0, 1.]); long = long * g.uniform(.85, 1.2); d = unit(out * np.cos(rad(lean)) + along * np.sin(rad(lean))); wob = unit(np.cross(d, out) + .001); k = np.linspace(0, 1, (6, 3, 2)[tier]); path = [o - out * .035 + d * (long + .035) * q - Y * bend * q ** 2.2 + wob * (.030 * long * np.sin(q * 5 + i) + .010 * np.sin(q * 13 + 2 * i)) for q in k]; rr = r * (1.25 * np.exp(-k * long / .05) * .45 + 1 - .50 * k)
            sides, u0, v0 = (7, 4, 3)[tier], g.uniform(0, .6), g.integers(0, 3); uv = lambda k_, j_: pix(2024 + 2056 * (u0 + .40 * k[k_] * long / .7), 1112 + 180 * (v0 + j_ / sides) / 3); tube(m, path, rr, sides, uv, None if tier == 2 else (rng(5, i), (3, 0)[tier]), g.uniform(0, 6))
            if tier: continue
            for z in range(1 + (long > .4)):                                                                                                                       # what is left of the twigs
                q = g.uniform(.35, .85); h = int(q * 5); p0 = mix(path[h], path[h + 1], q * 5 - h); d2 = unit(d + .9 * wob * (-1) ** (z + i) + out * g.uniform(-.2, .5)); l2 = g.uniform(.07, .24); tube(m, [p0, p0 + d2 * l2 * .5 + Y * .01, p0 + d2 * l2 - Y * .02 * l2 / .2], [r * .34, r * .25, r * .10], 3, lambda k_, j_: pix(2024 + 2056 * (.75 + .05 * k_), 1112 + 180 * (.4 + j_ / 9)))
    # ---------------- the plate of earth and roots: the forest floor in front, the soil behind, a ragged edge of clods between them
    CY, steps, rings = .905, (36, 18, 9)[tier], ((.30, .56, .80, .94), (.45, .85), ())[tier]; g = rng(6); w = [(k, g.uniform(.02, .055) * (1.2 if k < 5 else .7), g.uniform(0, 6.3)) for k in (2, 3, 5, 7, 11)]; fi = np.arange(steps + 1) / steps * 2 * np.pi; wide = lambda f: .96 * (1 + sum(q * np.sin(k * f + p) for k, q, p in w)); clod = [(g.uniform(0, 6.3), g.uniform(.2, .88), g.uniform(.09, .20), g.uniform(.03, .085)) for _ in range(18)]; core = middle(0.0); rag = g.uniform(-1, 1, 36)[::36 // steps]; rag = np.r_[rag, rag[0]] * (1, .7, 0)[tier]
    def bump(x, y): return sum(h * np.exp(-((x - q * np.cos(f)) ** 2 + (y - q * np.sin(f)) ** 2) / s ** 2) for f, q, s, h in clod)
    def spot(f, q, front):
        r = wide(f) * q * (1 if front else .96); x, y = r * np.cos(f), r * np.sin(f); z = Z0 - .02 - .06 * q * q + .08 * np.exp(-(r / .42) ** 2) + .4 * bump(-x, y) * (q < 1) if front else Z0 - .42 + .12 * q ** 4 - 1.1 * bump(x, y) * (q < 1); return np.array([x * 1.04 + core[0], max(y + CY, -.12), z])
    def beyond(j, k): f = fi[j]; r = wide(f) * (1.025 + .030 * rag[j] * k); z = mix(spot(f, 1, 1)[2], spot(f, 1, 0)[2], .5 + .22 * rag[(j * 5 + 3) % steps]); return np.array([r * np.cos(f) * 1.04 + core[0], max(r * np.sin(f) + CY, -.12), z])
    face = lambda q, f, front: disc(np.cos(f) * q, np.sin(f) * q, front); Q = [0, *rings, 1]; edges = []
    for front in (1, 0):
        m.group(); P = [[spot(f, q, front) for f in fi] for q in Q]; want = np.array([0, 0, 1. if front else -1.]); edges.append(P[-1])
        for k in range(len(Q) - 1):
            for j in range(steps): m.quad([P[k][j], P[k + 1][j], P[k + 1][j + 1], P[k][j + 1]], [face(.97 * Q[k_], fi[j_], front) for k_, j_ in ((k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1))], want)
    band = [(edges[1], .97), (edges[0], .84)] if tier == 2 else [(edges[1], .97), ([beyond(j % steps, 1) for j in range(steps + 1)], .90), (edges[0], .82)]      # goes on in the group of the soil: the light runs softly around the edge
    for (P, q0), (P1, q1) in zip(band, band[1:]):
        for j in range(steps): p = [P[j], P1[j], P1[j + 1], P[j + 1]]; o = np.mean(p, 0) - [core[0], CY, 0]; o[2] = 0; m.quad(p, [face(q0, fi[j], 0), face(q1, fi[j], 0), face(q1, fi[j + 1], 0), face(q0, fi[j + 1], 0)], o)
    # ---------------- the roots
    def root(path, rr, sides, g, broken, step=1):
        low = path[:, 1] < -.13; stop = len(path) if not low.any() else max(2, int(np.argmax(low)) + 1); path = path[:stop].copy(); path[:, 1] = np.maximum(path[:, 1], -.13); pick = sorted({*range(0, stop, step), stop - 1}); P, R = path[pick], rr[pick]; far = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; u0, v0, turn_ = g.uniform(0, .45), g.integers(0, 2), g.uniform(0, 6)
        if P[:, 1].max() < -.02: return
        tube(m, P, R, sides, lambda k, j: pix(2024 + 2056 * min(1, u0 + far[k] / 2.1), 848 + 240 * (v0 + j / sides) / 2), (g, (3, 0, 0)[tier]) if broken and tier < 2 and not low.any() else None, turn_)
    def lane(f, rho, out, r, front, lift, sway, back, droop, g, thin):
        """runs in the plate and leaves it at the edge; lift: how high it lies there at first and at the edge, in its own thickness"""
        t, v, path = np.linspace(0, 1, 9), stray(g), []; rr = r * (1 - (.84 if thin else .48) * t ** .9) * (1 + .10 * np.sin(11 * t + g.uniform(0, 6))); end = wide(f + sway) + out
        for k, q in enumerate(t):
            R = mix(rho, end, q); f2 = f + sway * q ** 1.3 + .16 * v[k, 0]; e = R / wide(f2); free = max(0, R - .95 * wide(f2)); p = spot(f2, min(e, .95), front); path.append(np.array([core[0] + 1.04 * R * np.cos(f2), CY + R * np.sin(f2) - droop * free ** 1.5, p[2] + (1 if front else -1) * rr[k] * mix(lift[0], lift[1], min(1, (R - rho) / max(.05, .95 * wide(f2) - rho))) + back * free]) + .11 * v[k] * min(1, free / .15))
        return np.array(path), rr
    skip, sides = (1, 2, 4)[tier], (6, 4, 3)[tier]
    for i in range((6, 5, 3)[tier]):                                                                                                                                # thick ones leave the trunk and dive under the moss
        g = rng(7, i); f = (2 * np.pi * i - phase[1]) / 5 + g.uniform(-.15, .15) if i < 5 else g.uniform(0, 6.3); r = g.uniform(.070, .100); reach, sway = g.uniform(.50, .84), g.uniform(-.4, .4); t = np.linspace(0, 1, 9); rr = r * (1 - .50 * t) + .45 * r * np.exp(-t / .12); v = stray(g); path = []
        for k, q in enumerate(t): R = mix(.10, reach, q); f2 = f + sway * q ** 1.4 + .12 * v[k, 0]; p = spot(f2, min(.99, R / wide(f2)), 1); path.append([core[0] + 1.04 * R * np.cos(f2), CY + R * np.sin(f2), p[2] + rr[k] * mix(.55, -1.15, q ** 1.5)])
        root(np.array(path), rr, (7, 5, 3)[tier], g, False, 2 * skip)
    many = 13; twist = rng(8).uniform(0, 6.3)
    for i in range(0, many, (1, 2, 3)[tier]):                                                                                                                       # torn off: they run through the soil behind and stand out all around
        g = rng(9, i); thin = g.random() < .35; r = g.uniform(.022, .034) if thin else g.uniform(.032, .062); path, rr = lane(twist + (i + g.uniform(-.35, .35)) / many * 2 * np.pi, g.uniform(.10, .42), g.uniform(.16, .46) if thin else g.uniform(.05, .34), r, 0, (-.7, .15), g.uniform(-.35, .35), g.uniform(-.35, .75), g.uniform(.6, 1.6) if thin else g.uniform(.1, .6), g, thin); root(path, rr, sides, g, not thin, skip)
    for i in range((7, 3, 0)[tier]):                                                                                                                                # others come up through the moss in front
        g = rng(10, i); path, rr = lane(twist + (i * 1.7 + g.uniform(-.4, .4)) / 7 * 2 * np.pi, g.uniform(.45, .72), g.uniform(.04, .28), g.uniform(.024, .046), 1, (-1.2, .35), g.uniform(-.3, .3), g.uniform(-.9, -.1), g.uniform(.2, .9), g, False); root(path, rr, (5, 4, 3)[tier], g, True, skip)
    for i in range((8, 4, 0)[tier]):                                                                                                                                # short stumps of those that went down into the ground
        g = rng(11, i); f, q, r, l = g.uniform(0, 6.3), g.uniform(.10, .72), g.uniform(.024, .054), g.uniform(.07, .22); o = spot(f, q, 0); d = unit(np.array([.55 * np.cos(f), .55 * np.sin(f) - .15, -1.]) + g.normal(0, .22, 3)); t = np.linspace(0, 1, 5); path = o + [0, 0, .06] + d * (l + .06) * t[:, None] + .07 * stray(g, 4) - Y * .12 * l * t[:, None] ** 2; root(path, r * (1 - .32 * t) * (1 + .08 * np.sin(9 * t + i)), sides, g, True, skip)
    for i in range((28, 0, 0)[tier]):                                                                                                                               # fine ones hang from the edge and from the soil
        g = rng(12, i); f, q, l = g.uniform(0, 6.3), (1.0 if i % 2 else g.uniform(.35, .95)), g.uniform(.10, .34); o = spot(f, q, 0) if i % 2 == 0 else (spot(f, 1, 0) + spot(f, 1, 1)) / 2; d = unit(np.array([np.cos(f), np.sin(f), -.2 if i % 2 else -1.1]) + g.normal(0, .3, 3)); p, path = o - d * .03, []; v = g.normal(0, 1, 3)
        for k in range(5): path.append(p); v = .5 * v + .87 * g.normal(0, 1, 3); d = unit(d + .30 * v - Y * .55); p = p + d * l / 4
        root(np.array(path), g.uniform(.0055, .0105) * np.array([1, .85, .7, .5, .2]), 3, g, False)
    # ---------------- the earth that fell from it: two heaps and some clods
    if tier < 2:
        for i, (x0, z0, rx, rz, high) in enumerate(((core[0], Z0 - .36, .92, .46, .24), (core[0] + .30, Z0 + .16, .60, .30, .11))):
            g = rng(13, i); p = g.uniform(0, 6.3, 6); ns, nr = ((20, 5) if i == 0 else (14, 3)) if tier == 0 else (10, 2); f = np.arange(ns + 1) / ns * 2 * np.pi; f[-1] = 0; lumps = [(g.uniform(-.7, .7) * rx, g.uniform(-.7, .7) * rz, g.uniform(.07, .15), g.uniform(.02, .06)) for _ in range(9)]; m.group(); P = []
            for q in np.linspace(0, 1, nr + 1):
                row = []
                for b in f: k = 1 + .07 * np.sin(2 * b + p[0]) + .06 * np.sin(3 * b + p[1]) + .05 * np.sin(5 * b + p[2]); x, z = rx * q * k * np.cos(b), rz * q * k * np.sin(b); row.append(np.array([x0 + x, -.10 + (high + .10) * (1 - q * q) ** 1.2 + (sum(h * np.exp(-((x - u) ** 2 + (z - v) ** 2) / s ** 2) for u, v, s, h in lumps) if q < 1 else 0), z0 + z]))
                P.append(row)
            for k in range(nr):
                for j in range(ns): q = [P[k][j], P[k + 1][j], P[k + 1][j + 1], P[k][j + 1]]; m.quad(q, [loose(.9 * (v[0] - x0) / rx, .9 * (v[2] - z0) / rx) for v in q], Y)
        for i in range((9, 0)[tier]):
            g = rng(14, i); size = g.uniform(.030, .085); c = np.array([core[0] + g.uniform(-1.0, 1.0), size * .2, Z0 + g.choice([-1, 1]) * g.uniform(.45, .85) - .2]); sq = g.uniform(.6, 1.0, 3) * size; R = [[c + sq * np.array([np.cos(b + k) * np.cos(h), np.sin(h), np.sin(b + k) * np.cos(h)]) * g.uniform(.82, 1.15) for b in np.arange(5) / 5 * 2 * np.pi] for k, h in ((0, -.5), (.6, .55))]; top = c + sq * [0, 1, 0]; u, v = g.uniform(-.8, .8, 2); m.group()
            for j in range(5): z = (j + 1) % 5; p = [R[0][j], R[0][z], R[1][z], R[1][j]]; m.quad(p, [loose(u + .05 * j, v), loose(u + .05 * (j + 1), v), loose(u + .05 * (j + 1), v + .12), loose(u + .05 * j, v + .12)], np.mean(p, 0) - c); m.tri([R[1][j], R[1][z], top], [loose(u + .05 * j, v + .12), loose(u + .05 * (j + 1), v + .12), loose(u + .05 * (j + .5), v + .2)], np.mean([R[1][j], R[1][z], top], 0) - c)
    return m


for variant, mat in ((1, "DH_WINDTHROW"), (2, "DH_WINDTHROW_V02")):
    for tier in range(3):
        rel = f"{SET}Atlas/DH_WINDTHROW/DH_WINDTHROW_V0{variant}{('', '_LOD1', '_LOD2')[tier]}.fbx"; got, sample = split.read(f"{PROJECT}/{rel}"); (name, G), = got.items(); v = G.v[G.idx].reshape(-1, 3, 3); wind = np.sign(np.sign((np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * G.normal.reshape(-1, 3, 3).sum(1)).sum(1)).mean())
        out, uv = tree(variant, tier).done(wind); out.uv = [(G.uv[0][0], uv), (G.uv[1][0], uv * .98 + .01)]; split.write(f"{OUT}/{rel}", sample, [(name, out)]); a, b = ({x: i for i, (kind, x) in fbxids.ids(p).items() if kind == "Mesh"} for p in (f"{PROJECT}/{rel}", f"{OUT}/{rel}")); assert a == b, (a, b); shutil.copyfile(f"{PROJECT}/{rel}.meta", f"{OUT}/{rel}.meta")
        print(f"V0{variant} tier {tier}: {G.n} triangles before, {out.end.sum()} now, {out.v.min(0).round(3)} to {out.v.max(0).round(3)}, before {G.v.min(0).round(3)} to {G.v.max(0).round(3)}, uv {uv.min(0).round(3)} to {uv.max(0).round(3)}")
unity.folder(HOME); tex = {}; os.makedirs(f"{OUT}/{HOME}", exist_ok=True); guid = lambda p: re.search(r"^guid: (\w+)", open(p).read(), re.M)[1]
for kind, size in (("BaseColor", 4096), ("Normal", 2048), ("MetallicSmoothness", 1024), ("Occlusion", 1024)): rel = tex[kind] = f"{HOME}/DH_WINDTHROW_BARK_{kind}.png"; shutil.copyfile(f"{PAINT}/DH_WINDTHROW_BARK_{kind}.png", f"{OUT}/{rel}"); unity.picture_meta(rel, kind, size)
for mat in ("DH_WINDTHROW", "DH_WINDTHROW_V02"):
    p = f"{SET}Materials/{mat}.mat"; text = open(f"{PROJECT}/{p}", encoding="utf-8", newline="").read(); n = 0
    for kind in tex: a, b = guid(f"{PROJECT}/{SET}Textures/{mat}/{mat}_{kind}.png.meta"), guid(f"{OUT}/{tex[kind]}.meta"); n += text.count(a); text = text.replace(a, b)
    n = n or text.count(guid(f"{OUT}/{tex['BaseColor']}.meta")) + 3; assert n == 5, (mat, n); os.makedirs(os.path.dirname(f"{OUT}/{p}"), exist_ok=True); open(f"{OUT}/{p}", "w", encoding="utf-8", newline="").write(text); shutil.copyfile(f"{PROJECT}/{p}.meta", f"{OUT}/{p}.meta"); print(mat, "shows the new sheet in 5 places")
