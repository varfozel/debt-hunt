"""The relic of the night: a disc of black bog oak in tarnished silver, a wolf's head cut deep into it, a ring of worn signs, a split with a cold light.
Everything is a height over the disc, drawn stroke by stroke like a carver would do it. No picture and no scan is used.
  relic.py [size]        -> out/relic.npz (heights, masks, light) and look/relic.jpg (a quick look, no renderer)
Lengths: 1 = the radius of the disc (15 cm). x to the right, y up, the height comes towards the eye."""
import numpy as np, cv2, sys, time, os
f4 = np.float32; HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"; cv2.setNumThreads(2)
N = int(sys.argv[1]) if len(sys.argv) > 1 and sys.argv[1].isdigit() else 1024; R = 1.06; PX = 2 * R / N
_x = ((np.arange(N) + .5) * PX - R).astype(f4); X = np.broadcast_to(_x, (N, N)); Y = -X.T; RR = np.hypot(X, Y); TH = np.degrees(np.arctan2(Y, X))
rng = np.random.default_rng(7)


def S(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def blur(a, s): s = s / PX; return cv2.GaussianBlur(a, (0, 0), max(.3, s)) if s < 40 else cv2.resize(cv2.GaussianBlur(cv2.resize(a, None, fx=.25, fy=.25, interpolation=cv2.INTER_AREA), (0, 0), s / 4), (a.shape[1], a.shape[0]), interpolation=cv2.INTER_LINEAR)


def noise(cx, cy, seed, octaves=4, gain=.5):
    """soft noise with cells of cx by cy, about -1 to 1"""
    out = np.zeros((N, N), f4); a = 1.; tot = 0.; g = np.random.default_rng(seed)
    for o in range(octaves):
        w, h = int(2 * R / cx) + 3, int(2 * R / cy) + 3
        if max(w, h) > N: break
        out += a * cv2.resize(g.uniform(-1, 1, (h, w)).astype(f4), (N, N), interpolation=cv2.INTER_CUBIC); tot += a; a *= gain; cx /= 2; cy /= 2
    return out / max(tot, 1e-6)


def bezier(P, n=26):
    P = np.array(P, float); t = np.linspace(0, 1, n)[:, None]
    while len(P.shape) == 2: P = np.repeat(P[:, None], n, 1)
    while len(P) > 1: P = P[:-1] * (1 - t) + P[1:] * t
    return P[0]


def line(P, n=60):
    """a smooth line through the points"""
    P = np.array(P, float); s = np.r_[0, np.cumsum(np.hypot(*np.diff(P, axis=0).T))]; t = np.linspace(0, s[-1], n)
    from scipy.interpolate import PchipInterpolator, CubicSpline
    return np.stack([CubicSpline(s, P[:, k], bc_type="natural")(t) if len(P) > 2 else np.interp(t, s, P[:, k]) for k in (0, 1)], 1)


def near(C, pad):
    """for the pixels around a curve: slice, distance, side, place along it"""
    lo, hi = C.min(0) - pad, C.max(0) + pad; j0, j1 = max(0, int((lo[0] + R) / PX)), min(N, int((hi[0] + R) / PX) + 2); i0, i1 = max(0, int((R - hi[1]) / PX)), min(N, int((R - lo[1]) / PX) + 2)
    k = np.s_[i0:i1, j0:j1]; x, y = X[k], Y[k]; A, D = C[:-1], np.diff(C, axis=0); L2 = (D ** 2).sum(1) + 1e-12; s = np.r_[0, np.cumsum(np.sqrt(L2))]; best = np.full(x.shape, 1e9, f4); T = np.zeros(x.shape, f4); E = np.zeros(x.shape, f4)
    for a, d, l, s0, s1 in zip(A, D, L2, s[:-1], s[1:]):
        px, py = x - f4(a[0]), y - f4(a[1]); u = np.clip((px * f4(d[0]) + py * f4(d[1])) / f4(l), 0, 1); q = (px - u * f4(d[0])) ** 2 + (py - u * f4(d[1])) ** 2; m = q < best
        best[m] = q[m]; T[m] = s0 + (s1 - s0) * u[m]; E[m] = np.sign(d[0] * py - d[1] * px)[m]
    return k, np.sqrt(best), E, np.clip(T / f4(s[-1]), 0, 1)


def bump(cx, cy, rx, ry, rot=0, p=2., q=.5):
    c, s = np.cos(np.radians(rot)), np.sin(np.radians(rot)); u, v = (X - cx) * c + (Y - cy) * s, -(X - cx) * s + (Y - cy) * c
    return np.clip(1 - np.abs(u / rx) ** p - np.abs(v / ry) ** p, 0, 1).astype(f4) ** q


def area(P, soft=.004, smooth=True):
    """1 inside a closed shape; also the distance to its edge (inside positive)"""
    P = line(list(P) + [P[0]], 200) if smooth else np.array(list(P) + [P[0]], float); q = np.stack([(P[:, 0] + R) / PX - .5, (R - P[:, 1]) / PX - .5], 1); m = np.zeros((N, N), np.uint8); cv2.fillPoly(m, [np.round(q * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)
    d = (cv2.distanceTransform((m > 127).astype(np.uint8), cv2.DIST_L2, 5) - cv2.distanceTransform((m <= 127).astype(np.uint8), cv2.DIST_L2, 5)) * PX; return S(-soft, soft, d), d.astype(f4)


def smax(a, b, k): h = np.clip(.5 + .5 * (a - b) / k, 0, 1); return b + (a - b) * h + k * h * (1 - h)


# ---------------------------------------------------------------- the wolf, right half; the left one is its mirror image, drawn a little differently

class Head:
    def __init__(s): s.H = np.full((N, N), -9., f4); s.B = None

    def lock(s, P, w, h, lift=(.0, .03), hairs=3, tip=.8, deep=.32):
        """one lock of fur: a leaf with a round back, thin lines cut along it; its tip stands off the ground"""
        C = bezier(P); k, d, e, t = near(C, w * 1.2); W = w * np.clip((t * 3.0) ** .55, 0, 1) * np.clip(1.06 - t, 0, 1) ** tip * 1.12 + 1e-4; q = d / W; m = q < 1
        z = s.B[k] + lift[0] + (lift[1] - lift[0]) * t + h * np.sqrt(np.clip(1 - q * q, 0, 1)) * (.35 + .65 * np.sin(np.pi * np.clip(t * .78 + .12, 0, 1)))
        for i in range(hairs):
            o = (i + .5) / hairs * 2 - 1; z -= deep * h * np.exp(-((e * q - o * .82) / .085) ** 2) * S(0, .2, t) * S(1.0, .72, t)
        H = s.H[k]; H[m] = np.maximum(H[m], z[m])

    def ridge(s, P, w, h, taper=(.3, .3), p=.8, smooth=True):
        C = line(P) if smooth else bezier(P); k, d, e, t = near(C, np.max(w)); W = np.interp(t, np.linspace(0, 1, np.size(w)), np.atleast_1d(w)) if np.size(w) > 1 else w
        z = h * np.clip(1 - (d / W) ** 2, 0, 1) ** p * S(0, taper[0] + 1e-3, t) * S(1, 1 - taper[1] - 1e-3, t); s.H[k] += z.astype(f4)

    def cut(s, P, w, h, taper=(.25, .35), one=0.):
        """a cut with the knife; one: how much steeper one side is"""
        C = bezier(P, 30) if len(P) < 5 else line(P); k, d, e, t = near(C, w * 1.5); f = S(0, taper[0] + 1e-3, t) * S(1, 1 - taper[1] - 1e-3, t); W = w * (.35 + .65 * f) * (1 + one * e)
        s.H[k] -= (h * f * np.clip(1 - d / W, 0, 1) ** .9).astype(f4)


def wolf():
    h = Head(); ax = np.abs(X)
    # the large forms: skull, cheekbones, muzzle that comes towards the eye
    B = .115 * bump(0, -.02, .64, .66, q=.75) + .045 * bump(.30, -.02, .26, .25, 20, q=1.1) + .040 * bump(0, .36, .32, .22, q=1.1)
    wy = np.interp(Y, [-.44, -.30, -.15, .02, .20, .34], [.19, .185, .135, .098, .092, .11]).astype(f4); up = np.interp(Y, [-.46, -.36, -.24, -.05, .12, .24, .40], [.0, .115, .150, .118, .078, .030, .0]).astype(f4); up = blur(np.broadcast_to(up, (N, N)).copy(), .03)
    B = B + up * np.clip(1 - (ax / (wy * 1.75)) ** 3.2, 0, 1) ** .8
    B = B + .050 * bump(.115, -.335, .135, .105, -12, q=.8)                                     # the pads of the upper lip
    B = B - .060 * bump(.215, .125, .155, .105, 32, q=1.0)                                      # the sockets
    h.B = blur(B.astype(f4), .012); h.H = h.B.copy(); r = np.random.default_rng(3)
    # the ears stand behind everything else and reach into the ring of signs
    ear, d = area([(.115, .45), (.165, .600), (.240, .722), (.318, .800), (.350, .820), (.385, .765), (.455, .620), (.510, .460), (.520, .340), (.40, .26), (.22, .30)], .003); z = .050 + .060 * S(0, .035, d) - .135 * S(.030, .070, d) * S(.22, .36, Y + .25 * X); h.ear = d
    h.H = np.where(d > 0, np.maximum(h.H * S(.62, .40, Y), z - .02 * S(.5, .9, Y)), h.H)
    keep = h.B; h.B = np.where(d > 0, np.minimum(h.H, .02), h.B).astype(f4)
    for x, y, tx, ty, w in ((.455, .36, .450, .58, .030), (.405, .34, .415, .66, .032), (.225, .40, .275, .64, .030), (.270, .37, .312, .70, .033), (.340, .34, .358, .68, .034)): h.lock([(x, y), (x + (tx - x) * .15, y + (ty - y) * .4), (x + (tx - x) * .5, y + (ty - y) * .75), (tx, ty)], w, .040, (.030, .045), 3, .9)
    h.B = keep
    # the ruff: three rows of locks, from the outside inwards, each lies over the next
    def row(n, a0, a1, r0, r1, w, hh, lift, seed, bend, c=(0, .06), hairs=3, jit=.05):
        g = np.random.default_rng(seed)
        for i in range(n):
            a = np.radians(a0 + (a1 - a0) * (i + .5) / n + g.uniform(-2, 2)); L = r1 * (1 + g.uniform(-jit, jit)); u = np.array([np.cos(a), np.sin(a)]); v = np.array([-u[1], u[0]]); b = bend * (1 + g.uniform(-.3, .3)); c_ = np.array(c); e = np.array([1.0, 1.06])
            h.lock([c_ + u * r0 * e, c_ + (u * (r0 + (L - r0) * .4) + v * b * .55) * e, c_ + (u * (r0 + (L - r0) * .75) + v * b * .75) * e, c_ + (u * L - v * b * .35) * e], w * (1 + g.uniform(-.12, .12)), hh, lift, hairs)
    row(13, 27, -80, .43, .735, .062, .042, (-.030, .050), 11, .035)
    row(12, 34, -74, .37, .630, .058, .040, (-.005, .075), 12, .032)
    row(8, 40, -42, .315, .515, .052, .036, (.010, .090), 13, .028)
    # the chin
    for x, y, l in ((.225, -.585, .15), (.165, -.625, .17), (.100, -.655, .175), (.040, -.670, .18)): h.lock([(x, y), (x * 1.04, y - l * .35), (x * .86, y - l * .7), (x * .66, y - l)], .046, .036, (.0, .080), 3)
    # the forehead: locks run up between the ears
    for n, y0, l, w, k, li in ((6, .475, .215, .044, .55, (-.01, .055)), (7, .385, .205, .042, .62, (.0, .070)), (6, .290, .190, .040, .70, (.010, .085))):
        for i in range(n):
            x = (i + (.5 if n == 7 else 0.)) * .0535; y = y0 - 1.05 * x * x - .012 * (i % 2); L = l * (1 - .35 * x) * (1 + .10 * np.sin(5.1 * i + n)); q = k * x / .3
            h.lock([(x, y), (x + q * L * .42, y + L * .4), (x + q * L * .72, y + L * .72), (x + q * L * .80, y + L)], w, .036, li, 3)
    # brow: heavy, low at the nose, rising outwards; under it the eye
    h.lock([(.020, .150), (.085, .190), (.185, .285), (.300, .400)], .040, .036, (.045, .085), 2, .8); h.lock([(.022, .070), (.110, .120), (.250, .270), (.455, .330)], .066, .052, (.055, .075), 3, .7, .26)
    eye, d = area([(.100, .073), (.150, .118), (.215, .165), (.305, .206), (.300, .162), (.245, .098), (.165, .062)], .0025); h.eye = d
    h.H = h.H * (1 - eye) + eye * (h.B - .022 + .050 * np.sqrt(np.clip(d / .045, 0, 1))); rim = np.exp(-((d + .013) / .010) ** 2) * (d < .004); h.H += .024 * rim * S(.30, .20, Y - .25 * X + .02)
    for i in range(3): o = i * .030; h.cut([(.135 + o * .6, .030 - o), (.205 + o * .6, .038 - o), (.275 + o * .7, .085 - o), (.315 + o, .130 - o)], .012, .018, (.3, .5))
    # snarl: folds across the bridge of the nose and beside it
    for i in range(5): y = .105 - i * .056; h.cut([(0, y - .012), (.045, y + .002), (.085, y - .020 - .004 * i), (.120 + .012 * i, y - .072 - .006 * i)], .0125, .024 - .001 * i, (.0, .45), .35)
    for i in range(3): h.cut([(.175 + .03 * i, -.115 - .035 * i), (.225 + .03 * i, -.120 - .05 * i), (.285 + .02 * i, -.160 - .055 * i), (.325 + .012 * i, -.235 - .050 * i)], .013, .022, (.35, .3), .3)
    # the nose
    nose, d = area([(0, -.168), (.060, -.166), (.096, -.196), (.084, -.236), (.045, -.268), (0, -.282), (-.045, -.268), (-.084, -.236), (-.096, -.196), (-.060, -.166)], .003); top = h.B + .020 + .040 * np.sqrt(np.clip(d / .05, 0, 1)); h.H = h.H * (1 - nose) + nose * top
    h.cut([(.030, -.222), (.055, -.205), (.082, -.212), (.090, -.238)], .017, .060, (.15, .25)); h.cut([(0, -.225), (0, -.26), (0, -.30), (0, -.375)], .011, .030, (.1, .1))
    for i in range(3): h.cut([(.075 + .022 * i, -.300 - .010 * i), (.095 + .022 * i, -.318 - .006 * i), (.112 + .022 * i, -.330), (.130 + .020 * i, -.335)], .008, .014, (.3, .5))
    # the open mouth
    up = [(0, -.392), (.045, -.402), (.095, -.380), (.140, -.352), (.190, -.352), (.240, -.392), (.278, -.462)]; lo = [(.278, -.462), (.268, -.545), (.222, -.612), (.150, -.650), (.075, -.664), (0, -.668)]
    P = up + lo[1:]; Q = P + [(-x, y) for x, y in P[-2:0:-1]]; mouth, d = area(Q, .003); h.mouth = d
    lip = np.exp(-((d + .020) / .017) ** 2) * (d < .006); h.H += .040 * lip
    h.H = h.H * (1 - mouth) + mouth * (h.B - .165 + .075 * S(.05, .0, d))
    tongue, dt = area([(0, -.520), (.055, -.522), (.105, -.545), (.110, -.600), (.065, -.642), (0, -.650), (-.065, -.642), (-.110, -.600), (-.105, -.545), (-.055, -.522)], .003); h.H = np.maximum(h.H, tongue * (h.B - .115 + .050 * np.sqrt(np.clip(dt / .04, 0, 1)) - .025 * np.exp(-(X / .010) ** 2)) - 9 * (1 - tongue))
    # teeth: fangs above and below, small ones between and behind
    h.teeth = np.zeros((N, N), f4)
    def tooth(x, y, tx, ty, w, hh):
        C = bezier([(x, y), (x + (tx - x) * .3, y + (ty - y) * .5), (tx, ty)], 14); k, d, e, t = near(C, w * 1.3); W = w * np.clip(1.02 - t, 0, 1) ** .62 + 1e-4; q = d / W; m = q < 1; z = h.B[k] + hh * (1 - .35 * t) + .032 * np.sqrt(np.clip(1 - q * q, 0, 1)) * (w / .025)
        g = h.H[k]; m &= z > g; g[m] = z[m]; h.teeth[k][m] = 1
    for x, y, tx, ty, w, z in ((.018, -.398, .017, -.436, .0155, -.050), (.050, -.402, .050, -.446, .0165, -.046), (.083, -.388, .086, -.440, .0170, -.042), (.178, -.352, .184, -.420, .0190, -.055), (.212, -.364, .222, -.432, .0190, -.062), (.243, -.394, .252, -.452, .0175, -.068),
                             (.020, -.662, .020, -.626, .0150, -.062), (.050, -.660, .050, -.622, .0155, -.060), (.152, -.646, .156, -.600, .0170, -.070), (.188, -.626, .196, -.574, .0175, -.074), (.224, -.596, .232, -.546, .0165, -.078)): tooth(x, y, tx, ty, w, z)
    tooth(.098, -.655, .116, -.520, .0270, -.030); tooth(.128, -.352, .142, -.530, .0330, -.006)
    for a, b in ((.105, -.318), (.140, -.300), (.175, -.305), (.120, -.285), (.158, -.272)): h.H -= .030 * np.exp(-((X - a) ** 2 + (Y - b) ** 2) / .0062 ** 2)
    return h



def warp(a, seed, big, small, fill=None):
    """no line is quite where its mirror image is"""
    dx = big * noise(.42, .42, seed, 2) + small * noise(.09, .09, seed + 1, 2); dy = big * noise(.42, .42, seed + 2, 2) + small * noise(.09, .09, seed + 3, 2); m = np.arange(N, dtype=f4)
    return cv2.remap(a.astype(f4), m[None] + dx / PX, m[:, None] + dy / PX, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)


# ---------------------------------------------------------------- the ring of signs: the moon through its month, between the moons what the people of the bog knew

RING, HIGH = .800, .056
def signs():
    """list of (degrees, name, strokes in units of the height of a sign, discs to hollow out, how much light is left)"""
    c = lambda x, y, r, a=0, b=360, n=30: [(x + r * np.cos(np.radians(a + (b - a) * i / n)), y + r * np.sin(np.radians(a + (b - a) * i / n))) for i in range(n + 1)]
    out = []
    for k, (deg, lit) in enumerate(((90, 1.), (45, .75), (0, .5), (-45, .25), (-90, .0), (-135, -.25), (180, -.5), (135, -.75))): out.append((deg, "moon", [c(0, 0, .86)], lit))
    out += [(22.5, "claws", [[(-.62, .85), (-.42, .2), (-.70, -.85)], [(.02, .95), (.20, .2), (-.06, -.95)], [(.66, .85), (.82, .2), (.58, -.80)]], None),
            (-22.5, "eye", [[(-1, 0), (-.5, .46), (0, .60), (.5, .46), (1, 0)], [(-1, 0), (-.5, -.46), (0, -.60), (.5, -.46), (1, 0)], c(0, 0, .17)], None),
            (-67.5, "water", [[(-1, y), (-.62, y + .26), (-.25, y), (.12, y - .26), (.5, y), (.9, y + .26)] for y in (.62, .0, -.62)], None),
            (-112.5, "paw", [c(0, -.38, .30), c(-.62, .12, .10), c(-.24, .52, .10), c(.24, .52, .10), c(.62, .12, .10)], None),
            (-157.5, "snail", [[(r_ * np.cos(a), r_ * np.sin(a)) for a, r_ in zip(np.linspace(0, 4.4 * np.pi, 60), np.linspace(.06, .92, 60))]], None),
            (157.5, "berries", [[(-.05, -.98), (.10, -.3), (-.08, .30), (.05, .85)], [(.06, -.45), (.45, -.2), (.62, .1)], [(-.0, .02), (-.42, .2), (-.60, .50)], c(.66, .28, .13), c(-.64, .68, .13), c(.07, .98, .10)], None)]
    return out


def compose():
    """heights, masks and light of the face"""
    t0 = time.time(); h = wolf(); m2 = lambda a: np.where(X < 0, a[:, ::-1], a)
    head = warp(m2(h.H), 21, .0065, .0016); teeth = warp(np.maximum(h.teeth, h.teeth[:, ::-1]), 21, .0065, .0016); eyes = warp(m2(h.eye), 21, .0065, .0016); mouth = warp(m2(h.mouth), 21, .0065, .0016); ears = warp(m2(h.ear), 21, .0065, .0016)
    r = RR * (1 + .010 * noise(.6, .6, 31, 2) + .0022 * noise(.09, .09, 32, 2)); o = {}
    # the ground around the head, hit with a round punch
    g = max(2, int(2 * R / .021)); q = np.random.default_rng(5); jx, jy = q.uniform(.15, .85, (2, g + 1, g + 1)); cx, cy = (X + R) / .021, (Y + R) / .021; best = np.full((N, N), 9., f4)
    for a in (-1, 0, 1):
        for b in (-1, 0, 1): i_, j_ = np.clip(np.floor(cx).astype(int) + a, 0, g), np.clip(np.floor(cy).astype(int) + b, 0, g); best = np.minimum(best, np.hypot(cx - i_ - jx[j_, i_], cy - j_ - jy[j_, i_]).astype(f4))
    punch = -np.clip(1 - (best / .46) ** 2, 0, 1) ** .6; ground = -.034 * S(.700, .655, r) + .006 * punch * S(.70, .68, r)
    ground = np.where(mouth > -.004, -9., ground); H = np.where((r < .70) | (ears > 0), np.maximum(head, ground), ground).astype(f4); on = (head > ground + .004)
    silver = teeth * 1.; o["teeth"] = teeth
    # the band with the signs, slightly hollow, between two wires of silver
    band = S(.712, .722, r) * S(.890, .880, r) * (1 - (ears > 0) * (r < .905)); H += band * (-.016 + .004 * noise(.10, .035, 41, 3))
    cut = np.zeros((N, N), f4); light = np.zeros((N, N), f4)
    away = lambda deg: min(abs((deg - 78 + 180) % 360 - 180), abs((deg + 80 + 180) % 360 - 180))
    wob = noise(.045, .045, 45, 2); wid = 1 + .34 * noise(.030, .030, 46, 2); vein = S(-.75, .25, noise(.028, .028, 47, 3))
    for k, (deg, name, strokes, lit) in enumerate(signs()):
        a = np.radians(deg + (0, 1.6, -1.2, .8, -1.5, 1.1, -.6, 1.4)[k % 8]); u, v = np.array([np.sin(a), -np.cos(a)]), np.array([np.cos(a), np.sin(a)]); at = v * RING; power = (.24 + .76 * np.exp(-(away(deg) / 62) ** 2)) * (1, .85, 1, .7, 1, .9)[k % 6]
        if name == "moon": u, v = np.array([1., 0]), np.array([0, 1.])
        for st in strokes:
            C = np.array([at + u * x * HIGH + v * y * HIGH for x, y in (line(st, 48) if len(st) < 20 else st)]); K, d, e, t = near(C, .024); w = (.0100 if name == "moon" else .0125) * wid[K]; f = np.clip(1 - np.abs(d + .0022 * wob[K] * e) / w, 0, 1); f *= 1 if name == "moon" or len(st) > 28 else S(0, .10, t) * S(1, .86, t)
            cut[K] = np.maximum(cut[K], f ** .75 * .032); light[K] = np.maximum(light[K], power * (.40 if name == "moon" and lit == 0 else 1) * S(.30, 1.0, f) * (.45 + .55 * vein[K]))
        if name == "moon" and lit:
            x, y = (X - at[0]) * u[0] + (Y - at[1]) * u[1], (X - at[0]) * v[0] + (Y - at[1]) * v[1]; q_ = HIGH * .66; rr = np.hypot(x, y) / q_ + .05 * wob; side = x / q_ * (1 if lit > 0 else -1); half = np.sqrt(np.clip(1 - (y / q_) ** 2, 0, 1)); edge = (1 - 2 * abs(lit)) * half
            inside = S(1.0, .86, rr) * S(-.10, .10, side - edge); cut = np.maximum(cut, inside * (.016 + .020 * (1 - rr ** 2).clip(0, 1))); light = np.maximum(light, power * inside * (.30 + .55 * (1 - rr ** 2).clip(0, 1) ** .7) * (.55 + .45 * vein))
    for k in range(32):                                                                        # a drilled dot between two signs
        if k % 2: a = np.radians(k * 11.25); d = np.hypot(X - np.cos(a) * .803, Y - np.sin(a) * .803); f = S(.0085, .003, d); cut = np.maximum(cut, f * .026); light = np.maximum(light, f * .55 * (.22 + .78 * np.exp(-(away(k * 11.25) / 62) ** 2)))
    worn = S(-.60, .10, noise(.22, .22, 51, 3)); cut *= band * (.35 + .65 * worn); light *= band * (.12 + .88 * worn) * S(.006, .022, cut); H -= cut
    for rad, w, hh in ((.706, .0125, .019), (.895, .0125, .021)):
        f = np.sqrt(np.clip(1 - ((r - rad) / w) ** 2, 0, 1)); f *= ~((ears > .001) & (rad < .8)); tw = 1 + .22 * np.sin(np.radians(TH) * (150 if rad < .8 else 190) + (r - rad) / w * 1.4); m = f > .05; H = np.where(m, np.maximum(H, hh * f * tw), H); silver = np.maximum(silver, m * 1.)
    # the band of silver round the edge: hammered, rivets, a piece of it is gone
    torn = S(.0, .02, 13.5 + 2.2 * noise(.05, .05, 61, 2) - np.abs((TH + 131 + 180) % 360 - 180)) ; rim = S(.905, .913, r); q = (r - .952) / .052; ham = noise(.050, .050, 63, 1); dent = S(.30, .75, noise(.16, .16, 65, 1))
    z = .034 * np.clip(1 - np.abs(q) ** 3, 0, 1) ** .7 + .0034 * ham - .010 * dent - .012 * S(1.0, 1.05, r); rope = np.exp(-((r - .921) / .0062) ** 2); z += -.0065 * np.exp(-((r - .931) / .0035) ** 2) + rope * (.0045 * np.sin(np.radians(TH) * 170 + (r - .921) * 420))
    bare = -.012 + .003 * noise(.03, .03, 64, 2); H = np.where(rim > .5, z * (1 - torn) + bare * torn, H); silver = np.where(rim > .5, 1 - torn, silver)
    for k in range(12):
        a = np.radians(15 + 30 * k); d = np.hypot(X - np.cos(a) * .957, Y - np.sin(a) * .957); inside = abs((np.degrees(a) + 131 + 180) % 360 - 180) < 14
        H = H - .03 * S(.009, .005, d) if inside else H + .015 * np.sqrt(np.clip(1 - (d / .0175) ** 2, 0, 1)) - .006 * np.exp(-((d - .0195) / .003) ** 2)
    # the moon on his forehead
    d1, d2 = np.hypot(X, Y - .238), np.hypot(X, Y - .272); c = np.minimum(.060 - d1, d2 - .052); f = S(-.001, .0015, c); H = H * (1 - f) + f * (np.maximum(H, h.B + .040) + .020 * np.sqrt(np.clip(c / .012, 0, 1))); H -= .012 * np.exp(-((c + .0045) / .003) ** 2); silver = np.maximum(silver, f)
    # his left eye is silver, the right one is where the split runs
    left = X < 0; f = S(0, .003, eyes) * left; dp = np.hypot((X + .212) / 1.0, (Y - .142) / 1.0); pupil = np.exp(-((X + .212 + .30 * (Y - .142)) / .0075) ** 4) * S(.050, .036, dp); ball = blur(np.where(eyes > 0, H, blur(H, .03)), .008) + .016 * np.sqrt(np.clip(1 - (dp / .075) ** 2, 0, 1)); H = H * (1 - f) + f * (ball - .034 * pupil - .007 * np.exp(-((dp - .043) / .0040) ** 2)); silver = np.maximum(silver, f * (1 - pupil)); light = np.maximum(light, f * pupil * .30); o["ball"] = f * (1 - pupil)
    o["fur"] = on; low = blur(H, .035)
    # wear: what stands out is rounded and polished, some of it broken off
    k = H - blur(H, .010); H -= .42 * np.clip(k, 0, 1) * (1 - silver * .7) * S(-.4, .5, noise(.25, .25, 71, 2)); chip = S(.42, .50, noise(.035, .05, 72, 3) + 9 * np.clip(H - blur(H, .02), -.05, .05)) * (1 - silver) * S(.012, .02, H - blur(H, .03)); H -= .012 * chip; o["chip"] = chip
    # the wood: fibres run from top to bottom, so does every crack in it
    wood = 1 - silver; fib = noise(.0085, .30, 81, 3, .6); year = np.sin((X * 26 + 2.4 * noise(.5, 1.6, 82, 2) + 4 * X * Y * Y) * 2 * np.pi); H += wood * (.0016 * fib + .0010 * year * (fib * .5 + .5)); o["fib"], o["year"] = fib, year
    q = np.random.default_rng(91); checks = np.zeros((N, N), f4)
    for i in range(26):
        a = q.uniform(0, 2 * np.pi); rr = q.uniform(.45, .90); x0, y0 = np.cos(a) * rr, np.sin(a) * rr; l = q.uniform(.06, .22); C = np.array([(x0 + .006 * np.sin(9 * t + i) + .010 * t, y0 + l * (t - .5)) for t in np.linspace(0, 1, 14)]); K, d, e, t = near(C, .012); w = q.uniform(.0018, .0042) * np.sin(np.pi * np.clip(t, .02, .98)); checks[K] = np.maximum(checks[K], np.clip(1.15 - d / np.maximum(w, 1e-4), 0, 1))
    checks *= wood; H -= .022 * checks
    # the split: from the rim down through his eye to the other rim
    yk = np.array([1.06, .92, .74, .56, .40, .27, .15, .02, -.12, -.28, -.44, -.60, -.78, -.92, -1.06]); xk = np.array([.146, .150, .163, .168, .184, .198, .212, .214, .213, .206, .200, .190, .170, .160, .156]); wk = np.array([.044, .038, .030, .026, .023, .024, .027, .021, .0185, .0165, .0150, .0130, .0110, .0105, .0125])
    q = np.random.default_rng(97); y1 = Y[:, 0]
    def ragged(seed, a): g_ = np.random.default_rng(seed); n1 = np.interp(y1[::-1], np.linspace(-R, R, 46), g_.uniform(-1, 1, 46))[::-1]; ks = np.sort(g_.uniform(-R, R, 74)); st = g_.uniform(-1, 1, 75)[np.searchsorted(ks, y1)]; return a * (.55 * n1 + .60 * cv2.GaussianBlur(np.repeat(st.astype(f4)[:, None], 3, 1), (0, 0), max(.6, .0025 / PX))[:, 1])
    mid = np.interp(y1[::-1], yk[::-1], xk[::-1])[::-1]; hw = np.interp(y1[::-1], yk[::-1], wk[::-1])[::-1]; xl, xr = mid - hw + ragged(1, .0085), mid + hw + ragged(2, .0085); xr = np.maximum(xr, xl + .009); d = np.minimum(X - xl[:, None], xr[:, None] - X).astype(f4); o["split"] = d
    deep = np.clip(d / np.maximum((xr - xl)[:, None] * .5, .004), 0, 1).astype(f4); fibre = noise(.0065, .11, 98, 2); prof = np.clip(d / .012, 0, 1) ** .7; bed = -.180 + .020 * fibre; H0 = H.copy(); H = np.where(d > 0, np.minimum(H, H * (1 - prof) + (bed + .02) * prof - .012), H); H -= .010 * np.exp(-np.clip(-d, 0, 1) / .006) * (d <= 0)
    depth = np.clip((H0 - H) / .14, 0, 1.2); fl = np.interp(y1, [-1.06, -.6, -.2, .15, .5, 1.06], [.62, .66, .78, 1.0, .90, .95])[:, None]; pulse = .80 + .20 * noise(.6, .11, 99, 2)
    core = (d > 0) * (.10 * S(.0, .35, deep) + .90 * S(.22, .95, deep + .22 * fibre) ** 1.3) * S(.2, .8, depth) * fl * pulse
    q = np.random.default_rng(17)
    for y0 in (.86, .79, .52, .47, .33, -.02, -.20, -.36, -.72):                                # fibres that did not tear
        a_, b_ = np.interp(y0, y1[::-1], xl[::-1]), np.interp(y0 - .07, y1[::-1], xr[::-1]); a_, b_ = (a_ - .006, b_ + .006) if q.random() < .5 else (np.interp(y0, y1[::-1], xr[::-1]) + .006, np.interp(y0 - .07, y1[::-1], xl[::-1]) - .006); K, dd, e, t = near(np.array([(a_ + (b_ - a_) * t ** 1.3, y0 - .07 * t) for t in np.linspace(0, 1, 10)]), .010); f = np.clip(1 - dd / (.0026 + .0022 * q.random()), 0, 1) ** .5 * (d[K] > 0); H[K] = np.maximum(H[K], f * (-.050 + .055 * np.abs(2 * t - 1)) - 9 * (f <= 0)); core[K] *= 1 - .92 * (f > .15)
    # the hole of his right eye: the split is its pupil
    socket = S(0, .010, eyes) * (X > 0); ey, ex = Y - .142, X - .212; iris = np.hypot(ex, ey); ray = .72 + .28 * np.sin(np.arctan2(ey, ex) * 23 + 3 * noise(.05, .05, 18, 1)); H -= socket * (.030 + .045 * S(.075, .0, iris)) * (d < .002); core = np.maximum(core, socket * (d <= 0) * (.10 + .50 * S(.085, .012, iris) * ray)); silver *= (d < 0) * (1 - socket); light = np.maximum(light * (d < 0), core)
    # side cracks that start from it
    for x0, y0, x1, y1_, w in ((.172, .66, .118, .30, .0042), (.236, -.10, .305, .16, .0036), (.262, -.32, .205, -.62, .0038), (.262, -.80, .318, -.55, .0034)):
        C = np.array([(x0 + (x1 - x0) * t ** .8 + .004 * np.sin(17 * t + x0 * 90), y0 + (y1_ - y0) * t) for t in np.linspace(0, 1, 22)]); K, dd, e, t = near(C, .014); ww = w * (1 - t) ** .6 + 1e-4; f = np.clip(1.2 - dd / ww, 0, 1) * (1 - t) ** .3; H[K] -= .040 * f; light[K] = np.maximum(light[K], f * (.62 * (1 - t) ** 1.2)); silver[K] *= f < .3
    # three clamps of silver that somebody drove in to keep it shut; the lowest has given way
    q = np.random.default_rng(5); o["clamp"] = np.zeros((N, N), f4)
    for i, (cy, tilt, half, whole) in enumerate(((.655, 7, .098, 1), (-.075, -9, .100, 1), (-.700, 6, .094, 0))):
        cx = float(np.interp(cy, yk[::-1], xk[::-1])); c_, s_ = np.cos(np.radians(tilt)), np.sin(np.radians(tilt)); u, v = (X - cx) * c_ + (Y - cy) * s_, -(X - cx) * s_ + (Y - cy) * c_; un = np.abs(u)
        base = float(np.median(H0[(np.abs(v) < .02) & (un < half) & (un > half * .5)])) ; top = np.maximum(blur(H0, .022), base * .5 + .5 * blur(H0, .022)) + .020 + .012 * np.clip(1 - (u / (half * .7)) ** 2, 0, 1); w = .0165 + .0085 * S(half * .55, half * .80, un) + .0012 * noise(.03, .03, 111 + i, 1)
        end = half + .010 * np.sqrt(np.clip(1 - (v / .026) ** 2, 0, 1)); sd = np.minimum(w - np.abs(v), end - un); 
        if not whole: sd = np.minimum(sd, -u - .004 + .012 * noise(.012, .012, 120, 2)); hole = np.hypot(u - half * .80, v) ; H -= .035 * S(.0085, .005, hole); H -= .010 * S(.004, -.004, np.maximum(np.abs(v) - .020, np.abs(u - half * .80) - .026)) * (d < 0)
        m = S(0, .003, sd); H = H * (1 - m) + m * (top + .010 * np.sqrt(np.clip(sd / .010, 0, 1)) + .0022 * noise(.02, .02, 130 + i, 1))
        for sgn in ((-1, 1) if whole else (-1,)): dn = np.hypot(u - sgn * half * .80, v); H += .011 * np.sqrt(np.clip(1 - (dn / .0125) ** 2, 0, 1)) - .005 * np.exp(-((dn - .0145) / .0028) ** 2) * m
        silver = np.maximum(silver, m); o["clamp"] = np.maximum(o["clamp"], m); light *= 1 - m
    # peat that dried in the deep places
    cav = np.clip(blur(H, .028) - H, 0, 1); mud = S(.30, .75, cav * 26 + .55 * noise(.12, .12, 141, 4) + .10) * (1 - S(.02, .25, light)) * (mouth < .004) * (1 - .5 * silver); mud = mud * (1 - S(0, .02, np.where(d > 0, .02, 0))); H += mud * (.38 * cav + .0016 * noise(.012, .012, 142, 3)); o.update(H=H, silver=np.clip(silver, 0, 1), light=np.clip(light, 0, 1), mud=mud, checks=checks, mouth=mouth, eyes=eyes, H0=low, xl=xl, xr=xr); print("carved", round(time.time() - t0, 1), "s"); return o


# ---------------------------------------------------------------- paint

def lin(*c): c = np.array(c, f4) / 255; return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4).astype(f4)
def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, 12.92 * x, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
def mix(a, b, t): return a + (b - a) * t[..., None]
def normal(H, k=1.): gy, gx = np.gradient(H * k, PX); n = np.stack([-gx, gy, np.ones_like(H)], -1); return n / np.linalg.norm(n, axis=-1, keepdims=True)


def occlusion(H, reach=(.010, .022, .05, .11)):
    ao = np.ones_like(H)
    for s in reach: ao *= np.clip(1 - 1.15 * np.clip(blur(H, s) - H, 0, 1) / (s * 1.25), .22, 1)
    return ao


def paint(o):
    for k in ("teeth", "clamp", "ball", "chip", "mud", "checks"): o.setdefault(k, np.zeros((N, N), f4))
    H, si, li = o["H"], o["silver"], o["light"]; n = normal(H); ao = occlusion(H); edge = np.clip((H - blur(H, .012)) * 55, 0, 1); cav = 1 - ao; big, mid, fine = noise(.5, .5, 201, 3), noise(.10, .10, 202, 4), noise(.012, .012, 203, 3)
    # black bog oak: nearly black, brown where hands polished it
    streak = np.clip(.5 + .30 * o["fib"] + .22 * o["year"] + .15 * mid, 0, 1); c = mix(np.broadcast_to(lin(20, 18, 17), (N, N, 3)), lin(49, 41, 35), streak * .85); c = mix(c, lin(58, 40, 30), np.clip(.30 * big + .10, 0, .35)); touched = np.clip(edge * 1.2 + S(.05, .20, H) * .45 + .15 * mid, 0, 1) * (1 - cav * .8); c = mix(c, lin(88, 74, 61), touched * .55)
    c = mix(c, lin(13, 11, 10), np.clip(cav * 1.35 - .15, 0, 1)); c = mix(c, lin(92, 70, 50), o["chip"] * .6); c = mix(c, lin(8, 7, 6), o["checks"] * .9); ro = .60 - .22 * touched + .05 * fine + .22 * cav; me = np.zeros((N, N), f4)
    # silver: bright only where something rubs on it
    rub = np.clip(edge * 1.5 + .30 * mid + .18 + .50 * o["teeth"] + .16 * o["clamp"] + .75 * o["ball"], 0, 1) * (1 - np.clip(cav * 1.5, 0, 1) * (1 - .8 * o["ball"])); sc = mix(np.broadcast_to(lin(62, 56, 54), (N, N, 3)), lin(92, 84, 90), np.clip(.5 + big + .4 * mid, 0, 1)); sc = mix(sc, lin(216, 206, 190), S(.16, .95, rub)); black = np.clip(cav * 1.8 - .20 + .15 * mid, 0, 1) * (1 - .85 * o["ball"]); sc = mix(sc, lin(24, 21, 20), black)
    sr = .52 - .22 * S(.1, .9, rub) + .30 * black + .05 * fine; sm = 1 - .75 * black; c = mix(c, sc, si); ro = ro * (1 - si) + sr * si; me = si * sm
    m = o["mud"]; c = mix(c, mix(np.broadcast_to(lin(50, 42, 33), (N, N, 3)), lin(98, 86, 68), np.clip(.5 + .5 * fine + .3 * mid, 0, 1)), m * .92); ro = ro * (1 - m) + .93 * m; me = me * (1 - m)
    # the light: white-green in the depth, then blue-green, gone after a few millimetres
    e = li ** 1.15; spill = np.zeros_like(e)
    for s, k in ((.010, .40), (.028, .34), (.075, .30), (.17, .20)):
        b = blur(li, s); gy, gx = np.gradient(b, PX); l = np.stack([gx, -gy, .10 / s * .10 * np.ones_like(b) * .8], -1); l /= np.linalg.norm(l, axis=-1, keepdims=True) + 1e-6; spill += k * b * np.clip(.06 + 1.05 * (n * l).sum(-1), 0, 1.1)
    e = np.clip(np.maximum(e, spill * (1 - .4 * o["clamp"]) * (.25 + .75 * ao)), 0, 1); glow = ramp(e)
    c = mix(c, lin(50, 60, 53), li * .55); ro = ro * (1 - li) + .8 * li; me = me * (1 - li); return dict(color=c, rough=np.clip(ro, .05, 1), metal=np.clip(me, 0, 1), ao=np.clip(ao, 0, 1), glow=glow, n=n)


def show(m, night, size=900):
    """a quick look without a renderer: one lamp, a sky, the glow"""
    n, c, ro, me, ao = m["n"], m["color"], m["rough"], m["metal"], m["ao"]; v = np.array([0, 0, 1.], f4); out = np.zeros((N, N, 3), f4); f0 = .04 * (1 - me)[..., None] + c * me[..., None]; dif = c * (1 - me)[..., None]
    for l, col in ((((-.5, .62, .60), (2.9, 2.75, 2.5)),) if not night else (((-.5, .7, .5), (.060, .080, .11)),)):
        l = np.array(l, f4); l /= np.linalg.norm(l); hv = l + v; hv /= np.linalg.norm(hv); nl = np.clip(n @ l, 0, 1); nh = np.clip(n @ hv, 0, 1); a2 = np.maximum(ro, .08) ** 4; D = a2 / (np.pi * (nh ** 2 * (a2 - 1) + 1) ** 2); out += (dif / np.pi + f0 * (D / np.maximum(4 * (.5 + .5 * nl) ** 2, .2))[..., None]) * (nl * (.35 + .65 * ao))[..., None] * np.array(col, f4) * 1.0
    up = .5 + .5 * n[..., 1]; sky = np.array((.55, .62, .72) if not night else (.006, .009, .013), f4); soil = np.array((.20, .17, .12) if not night else (.002, .002, .002), f4); amb = sky * up[..., None] + soil * (1 - up)[..., None]; out += (dif * .9 + f0 * (1 - .55 * ro)[..., None]) * amb * ao[..., None]
    e = m["glow"] * (.8 if not night else 2.2); out += e; back = RR > 1.0; out[back] = np.array((.105, .095, .070) if not night else (.0022, .0026, .0028), f4)
    if night: out += .10 * np.stack([blur(e[..., k], .03) for k in range(3)], -1) + .07 * np.stack([blur(e[..., k], .12) for k in range(3)], -1)
    out = np.clip(out * (1.0 if not night else 1.35), 0, None); out = out * (1 + out / 6) / (1 + out); return cv2.resize((srgb(out) * 255).astype(np.uint8), (size, size), interpolation=cv2.INTER_AREA)[..., ::-1]



def compose_back():
    """the side that lies in the hand: plain wood, turned with the knife, four strokes of a claw, the split, the ends of the clamps. x runs to the right as one looks at it"""
    r = RR * (1 + .008 * noise(.6, .6, 331, 2)); H = .010 * np.sin(r * 58 + .7 * noise(.4, .4, 332, 2)) * S(.10, .22, r) * S(.88, .84, r) * (.6 + .4 * noise(.2, .2, 333, 2)); fac = noise(.055, .055, 334, 1); H += .0055 * fac; silver = np.zeros((N, N), f4); light = np.zeros((N, N), f4); o = {}
    q = np.random.default_rng(12); gouge = np.zeros((N, N), f4)
    for k, (x0, y0, x1, y1_, w) in enumerate(((-.50, .44, .10, -.62, .020), (-.36, .56, .26, -.58, .026), (-.20, .62, .40, -.48, .025), (-.03, .60, .50, -.30, .019))):
        K, d, e, t = near(bezier([(x0, y0), (x0 + (x1 - x0) * .3 - .05, y0 + (y1_ - y0) * .4), (x0 + (x1 - x0) * .7 + .03, y0 + (y1_ - y0) * .7), (x1, y1_)], 40), .06); W = w * (.30 + .70 * np.sin(np.pi * np.clip(t * .86 + .10, 0, 1)) ** .8) * (1 + .10 * np.sin(t * 61 + k)); f = np.clip(1 - d / W, 0, 1) * S(0, .05, t) * S(1, .9, t); gouge[K] = np.maximum(gouge[K], f ** .8); H[K] += .008 * np.exp(-((d - W * 1.15) / .008) ** 2) * S(0, .1, t) * S(1, .8, t)
    H -= .055 * gouge; fib = noise(.0085, .30, 381, 3, .6); year = np.sin((X * 24 + 2.2 * noise(.5, 1.6, 382, 2) + 3 * X * Y * Y) * 2 * np.pi); H += .0020 * fib + .0010 * year; o["fib"], o["year"] = fib, year
    rim = S(.900, .908, r); q_ = (r - .952) / .056; ham = noise(.050, .050, 363, 1); torn = S(0, .02, 13.5 + 2.2 * noise(.05, .05, 361, 2) - np.abs(((180 - TH) + 131 + 180) % 360 - 180)); H = np.where(rim > .5, (.020 * np.clip(1 - np.abs(q_) ** 3, 0, 1) ** .7 + .0034 * ham - .012 * S(1., 1.05, r)) * (1 - torn) - .012 * torn, H); silver = np.where(rim > .5, 1 - torn, silver)
    yk = np.array([1.06, .92, .74, .56, .40, .27, .15, .02, -.12, -.28, -.44, -.60, -.78, -.92, -1.06]); xk = -np.array([.146, .150, .163, .168, .184, .198, .212, .214, .213, .206, .200, .190, .170, .160, .156]); y1 = Y[:, 0]; mid = np.interp(y1[::-1], yk[::-1], xk[::-1])[::-1]; g = np.random.default_rng(371); jag = np.interp(y1[::-1], np.linspace(-R, R, 60), g.uniform(-1, 1, 60))[::-1] * .008; hw = np.interp(y1, [-1.06, -.7, 0, .7, 1.06], [.013, .008, .007, .015, .040])
    d = (hw[:, None] - np.abs(X - (mid + jag)[:, None])).astype(f4); H0 = H.copy(); H = np.where(d > 0, H - .12 * np.clip(d / .010, 0, 1) ** .7, H); H -= .008 * np.exp(-np.clip(-d, 0, 1) / .006) * (d <= 0); silver *= d < 0; light = np.maximum(light, (d > 0) * S(.25, 1., np.clip(d / hw[:, None], 0, 1) + .2 * noise(.0065, .11, 372, 2)) * .85)
    for y, tl in ((.655, 1), (-.075, 1), (-.700, 0)):                                            # where the clamps come through they are bent over
        cx = float(np.interp(y, yk[::-1], xk[::-1]))
        for sgn in ((-1, 1) if tl else (1,)):
            a = np.array([cx + sgn * .082, y + sgn * .01]); K, dd, e, t = near(np.array([a, a + [sgn * .022, -.012], a + [sgn * .044, -.040]]), .02); f = np.sqrt(np.clip(1 - (dd / (.0105 * (1.05 - .55 * t))) ** 2, 0, 1)); H[K] = np.where(f > 0, np.maximum(H[K], blur(H0, .03)[K] + .018 * f), H[K]); silver[K] = np.maximum(silver[K], f > .1)
    cav = np.clip(blur(H, .028) - H, 0, 1); mud = S(.30, .75, cav * 26 + .60 * noise(.14, .14, 341, 4) + .18) * (1 - S(.02, .25, light)) * (1 - .5 * silver) * (d < 0); H += mud * (.38 * cav + .0016 * noise(.012, .012, 342, 3)); o.update(H=H, silver=silver, light=light, mud=mud, split=d); return o


def compose_side(w=2208, h=96, k=2):
    """the edge, unrolled: once round (degrees from 0 to 360 as on the face) by 4 cm. Returns paint of its own size"""
    global N, X, Y, RR, TH, PX, R
    keep = N, X, Y, RR, TH, PX, R; W, Q = w * k, h * k; per = 2 * np.pi / W; N = W; PX = per; g = lambda cx, cy, sd, o_=3: _wide(cx, cy, W, Q, per, sd, o_)
    u = (np.arange(W) + .5) / W * 360; v = (np.arange(Q) + .5) / Q; U, V = np.meshgrid(u.astype(f4), v.astype(f4)); dist = lambda a: np.abs((U - a + 180) % 360 - 180) * np.pi / 180
    torn = S(0, .012, .236 + .035 * g(.05, .05, 461, 2) - dist(229)); z = .018 * np.clip(1 - np.abs(V * 2 - 1) ** 3.5, 0, 1) ** .7 + .0036 * g(.05, .05, 463, 1) - .008 * S(.3, .75, g(.16, .16, 465, 1)); rope = np.exp(-((np.abs(V - .5) - .34) / .035) ** 2); z += rope * (.004 + .004 * np.sin(np.radians(U) * 150 + (V - .5) * 9)); H = z * (1 - torn) + (-.012 + .004 * g(.30, .006, 464, 3)) * torn; silver = 1 - torn
    for a in range(0, 360, 30): d = np.hypot(dist(a + 15), (V - .5) * h * per * k); ok = abs((a + 15 - 229 + 180) % 360 - 180) > 14; H += (.013 * np.sqrt(np.clip(1 - (d / .0175) ** 2, 0, 1)) - .005 * np.exp(-((d - .0195) / .003) ** 2)) * (1 if ok else 0) - (0 if ok else .02 * S(.009, .005, d))
    light = np.zeros((Q, W), f4); D = np.full((Q, W), -1., f4)
    for a, hw in ((81.6, .040), (278.8, .012)): jag = .010 * _wide(9, .02, W, Q, per, 471 + int(a), 2)[:, :1]; s_ = (U - a) * np.pi / 180; d = hw - np.abs(s_ + jag); D = np.maximum(D, d); H = np.where(d > 0, H - .10 * np.clip(d / .012, 0, 1) ** .7, H); H += .010 * np.exp(-np.clip(-d, 0, 1) / .012) * (d <= 0) * silver; light = np.maximum(light, (d > 0) * S(.2, 1., np.clip(d / hw, 0, 1) + .2 * _wide(.0065, .11, W, Q, per, 473, 2)) * .85)
    silver = silver * (D < 0); bl = lambda a, s: cv2.GaussianBlur(a.astype(f4), (0, 0), s / per); gy, gx = np.gradient(H, per); n = np.stack([-gx, gy, np.ones_like(H)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True); ao = np.ones_like(H)
    for s in (.010, .03): ao *= np.clip(1 - 1.15 * np.clip(bl(H, s) - H, 0, 1) / (s * 1.25), .22, 1)
    cav = 1 - ao; edge = np.clip((H - bl(H, .012)) * 55, 0, 1); mid, fine = g(.10, .10, 481, 3), g(.012, .012, 482, 2); fib = g(.35, .006, 483, 3); c = mix(np.broadcast_to(lin(20, 18, 17), (Q, W, 3)), lin(56, 46, 38), np.clip(.5 + .5 * fib, 0, 1)); c = mix(c, lin(13, 11, 10), np.clip(cav * 1.3, 0, 1))
    rub = np.clip(edge * 1.5 + .35 * mid + .22, 0, 1) * (1 - np.clip(cav * 1.5, 0, 1)); sc = mix(np.broadcast_to(lin(62, 56, 54), (Q, W, 3)), lin(92, 84, 90), np.clip(.5 + mid, 0, 1)); sc = mix(sc, lin(216, 206, 190), S(.16, .95, rub)); black = np.clip(cav * 1.8 - .1 + .15 * mid, 0, 1); sc = mix(sc, lin(24, 21, 20), black); c = mix(c, sc, silver); ro = (.62 + .05 * fine) * (1 - silver) + (.52 - .22 * S(.1, .9, rub) + .30 * black) * silver; me = silver * (1 - .75 * black)
    m = S(.42, .85, cav * 1.4 + .6 * g(.14, .14, 484, 3)) * (D < 0); c = mix(c, mix(np.broadcast_to(lin(50, 42, 33), (Q, W, 3)), lin(98, 86, 68), np.clip(.5 + .5 * fine, 0, 1)), m * .9); ro = ro * (1 - m) + .93 * m; me = me * (1 - m); e = np.maximum(light ** 1.15, .35 * bl(light, .02) * (D < 0) * ao); glow = ramp(e); c = mix(c, lin(50, 60, 53), light * .55); me = me * (1 - light); N, X, Y, RR, TH, PX, R = keep
    f = lambda a: cv2.resize(a.astype(f4), (w, h), interpolation=cv2.INTER_AREA); return dict(color=f(c), rough=f(ro), metal=f(me), ao=f(ao), glow=f(glow), n=f(n))


def _wide(cx, cy, W, Q, per, seed, octaves=3):
    """noise on the unrolled edge; it closes after one turn"""
    out = np.zeros((Q, W), f4); a = 1.; tot = 0.; g = np.random.default_rng(seed)
    for o in range(octaves):
        w, h = max(3, int(round(W * per / cx))), max(4, int(Q * per / cy) + 3)
        if w > W: break
        q = g.uniform(-1, 1, (h, w)).astype(f4); q = np.concatenate([q[:, -2:], q, q[:, :2]], 1); big = cv2.resize(q, (int(round(W * (w + 4) / w)), max(Q, 8)), interpolation=cv2.INTER_CUBIC); x0 = int(round(2 / w * W)); out += a * big[:Q, x0:x0 + W]; tot += a; a *= .5; cx /= 2; cy /= 2
    return out / max(tot, 1e-6)


def ramp(e): T = np.array([[0, 0, 0], [.0075, .0215, .0150], [.043, .118, .083], [.200, .460, .335], [.720, 1.000, .860]]); return np.stack([np.interp(e, [0, .12, .36, .70, 1], T[:, k]) for k in range(3)], -1).astype(f4)


if __name__ == "__main__":
    os.makedirs(HERE + "look", exist_ok=True); os.makedirs(HERE + "out", exist_ok=True); part = [a for a in sys.argv[1:] if a in ("face", "back", "side")] or ["face"]
    if "face" in part:
        o = compose(); m = paint(o); print("height from %.3f to %.3f" % (o["H"].min(), o["H"].max())); cv2.imwrite(HERE + "look/relic.jpg", np.concatenate([show(m, False), show(m, True)], 1), [1, 88]); np.savez(HERE + "out/face.npz", H=o["H"], light=o["light"], xl=o["xl"], xr=o["xr"], **{k: v.astype(np.float16) for k, v in m.items()})
    if "back" in part:
        o = compose_back(); m = paint(o); print("back from %.3f to %.3f" % (o["H"].min(), o["H"].max())); cv2.imwrite(HERE + "look/relic_back.jpg", np.concatenate([show(m, False), show(m, True)], 1), [1, 88]); np.savez(HERE + "out/back.npz", H=o["H"], split=o["split"], **{k: v.astype(np.float16) for k, v in m.items()})
    if "side" in part:
        m = compose_side(); np.savez(HERE + "out/side.npz", **m); a = srgb(np.concatenate([m["color"] + m["glow"], m["n"] * .5 + .5], 0)); cv2.imwrite(HERE + "look/relic_side.jpg", (np.clip(a, 0, 1) * 255).astype(np.uint8)[..., ::-1], [1, 90])
