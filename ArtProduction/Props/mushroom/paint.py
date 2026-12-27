"""The sheets of the mushrooms: skin, gills, stems, moss.   python paint.py forest|swamp OUT
Photos: CC0 library (ambientcg Moss001, Moss003, Ground048). Skin, zones, gills, fibers, eaten spots, needles and leaves are computed."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../../spots/parts")]
from coat import *
from sheet import A, B, R, SPAN
from form import TOP, UNDER, FOREST, SWAMP, limit
KIND, OUT = sys.argv[1:3]; os.makedirs(OUT, exist_ok=True); wood = KIND == "forest"; S = Sheet(A, B, R, (.12, .11, .07)); glow = np.zeros((B, A, 3), np.float32); bump = lambda x, w: np.exp(-(x / w) ** 2); T2 = 2 * np.pi
SOIL = cc("Ground048"); SOILH = cc("Ground048", "Displacement", "L")


def disc(name): w = R[name][2]; q = (np.arange(w) + .5) / w * 2 - 1; X, Y = np.meshgrid(q, -q); return w, X, Y, np.hypot(X, Y), np.arctan2(Y, X) % T2
def around(nu, nv, seed, r, th, o=4, g=.5):
    """clouds that run around the middle: nu of them in the circle, nv from the middle to the rim"""
    f = field(nu, nv, seed, o, g, 256, 2048); y = np.clip(r, 0, 1) * 254.99; x = th / T2 * 2048; i, j = y.astype(int), x.astype(int); a, b = y - i, x - j; i1, j0, j1 = np.minimum(i + 1, 255), j % 2048, (j + 1) % 2048; return (f[i, j0] * (1 - b) + f[i, j1] * b) * (1 - a) + (f[i1, j0] * (1 - b) + f[i1, j1] * b) * a
def shine(name, c): x, y, w, h = R[name][:4]; at = np.s_[max(0, y - 3):y + h + 3, max(0, x - 3):x + w + 3]; glow[at] = np.pad(c, ((min(3, y), 3), (min(3, x), 3), (0, 0)), mode="edge")[:glow[at].shape[0], :glow[at].shape[1]]


# ---- skin of the caps
def cap(name, seed):
    w, X, Y, r, th = disc(name); N = lambda nu, s, o=4, g=.5: clouds(w, w, nu, nu, s + seed, o, g); P = lambda nu, nv, s, o=4, g=.5: around(nu, nv, s + seed, r, th, o, g); g = np.random.default_rng(seed); old = name == "cap"; soil = part(SOIL, w, w, 1.6, 1.6, 300, 100 * seed % 900); crumbs = part(SOILH, w, w, 1.6, 1.6, 300, 100 * seed % 900)[..., 0]; crumbs = (crumbs - crumbs.mean()) / crumbs.std()
    rr = r + .040 * N(5, 1) + .014 * N(15, 2); shape = dict(cap="old" if wood else "flat", cap2="young" if wood else "bell")[name]; rho = np.interp(r, np.linspace(0, 1, len(TOP[shape])), TOP[shape][:, 0]); fine = N(95, 3, 2, .7); fib = P(230, 7, 4, 3, .6)
    if wood:
        zone = np.sin(T2 * (rr * (6.4 if old else 4.6) + .35 * N(3, 5, 2))); zone = smooth(-.35, .95, zone + .35 * N(26, 6, 3)) * smooth(.16, .42, r) * (.30 + .70 * smooth(-.7, .5, N(4, 7)))
        c = mix(V(.640, .385, .205), V(.690, .465, .270), smooth(-.8, .8, N(6, 8))[..., None]) if old else mix(V(.560, .315, .165), V(.625, .385, .215), smooth(-.8, .8, N(6, 8))[..., None])
        c = mix(c, V(.430, .215, .105), (zone * (.62 if old else .42))[..., None]); c = mix(c, V(.385, .215, .125), (smooth(.36, .02, rr) * .62)[..., None]); c = mix(c, V(.730, .555, .375), (smooth(.84, .985, rr) * .60)[..., None])
        c = mix(c, V(.330, .335, .215), (smooth(.35, 1.25, N(5, 9, 5, .62) + .45 * smooth(.45, 1, r)) * .55)[..., None]); c = c * (1 + .070 * fib + .055 * fine + .075 * N(11, 10, 4))[..., None]
        k = smooth(.85, 1.35, N(60, 11, 2, .6)); c = mix(c, c * V(.62, .55, .50), (k * .6)[..., None]); h = .00012 * fine + .00010 * fib * smooth(.2, .8, r) + .0007 * N(8, 12, 3) - .00012 * k; ro = .56 + .06 * N(9, 13) + .04 * fine
    else:
        c = mix(V(.150, .330, .365), V(.245, .435, .455), smooth(-.8, .8, N(5, 8))[..., None]); c = mix(c, V(.085, .185, .225), (smooth(.55, .02, rr) * .75)[..., None]); c = mix(c, V(.480, .465, .270), (smooth(.55, 1.3, N(4, 9, 5, .62) + (.35 if old else -.1)) * .50)[..., None]); c = mix(c, V(.400, .560, .565), (smooth(.80, 1, rr) * .55)[..., None])
        line = .5 + .5 * np.cos(74 * th + 1.6 * P(14, 2, 5, 3)); st = line * smooth(.42, .92, r); c = mix(c, c * V(.60, .66, .70), (st * .55)[..., None]); c = c * (1 + .055 * fib + .035 * fine + .07 * N(12, 10, 4))[..., None]; h = -.00022 * st + .0005 * N(9, 12, 3) + .00004 * fine; ro = .30 + .05 * N(9, 13)
        for i in range(52 if old else 34):                                                                                                                # white shreds of the veil near the rim
            a0, r0, s_ = g.uniform(0, T2), np.clip(g.normal(.84, .10), .42, .985), g.uniform(.007, .021); d = np.hypot((r - r0) / (s_ * 1.7), ((th - a0 + np.pi) % T2 - np.pi) * r0 / s_) + .5 * N(48, 14, 2); m = smooth(1.05, .65, d); c = mix(c, V(.590, .655, .620) * (1 + .08 * fine)[..., None], (m * .85)[..., None]); h += .0005 * m; ro = mix(ro, .72, m)
    # eaten spots, their edges brown; the dark seam beside a bite; cracks in the rim
    for x0, y0, s_ in ([(.34, .40, .105), (-.52, .10, .070)] if old else [(-.36, .32, .075)]):
        d = np.hypot(X - x0, Y - y0) / s_ + .62 * N(9, 15, 4, .6) + .14 * N(48, 16, 2); m = smooth(1.0, .70, d); flesh = (V(.625, .455, .300) if wood else V(.430, .500, .465)) * (1 + .10 * N(80, 17, 2) + .08 * N(22, 18))[..., None]; c = mix(c, c * V(.55, .46, .40), (smooth(1.35, .90, d) * .75)[..., None]); c = mix(c, flesh, (m * .85)[..., None]); h = h - .0010 * m + .00025 * m * N(60, 19, 2); ro = mix(ro, .86, m)
    bites = [q for m in (FOREST if wood else SWAMP) if m[1] == name for q in m[7]]; L = limit(th, bites); near = (L < .995) * smooth(L - .075 - .03 * N(20, 20, 3), L - .008, rho); c = mix(c, V(.330, .185, .100) if wood else V(.130, .170, .170), (near * .85)[..., None])
    for i in range(9): a0, q0 = g.uniform(0, T2), g.uniform(.80, .93); d = np.abs((th - a0 + .05 * P(9, 3, 30 + i, 3) + np.pi) % T2 - np.pi) * r; m = bump(d, .0042) * smooth(q0, q0 + .05, r); c = mix(c, c * .34, (m * .85)[..., None]); h -= .0006 * m
    # earth in the hollow and in flakes, wet spots
    e = smooth(.80, 1.45, N(11, 21, 5, .66) + (.95 * smooth(.34, .04, r) if old else .25 * smooth(.3, 0, r)) + .32 * crumbs - (.15 if wood else .35)); c = mix(c, soil * (V(.95, .86, .76) if wood else V(.55, .52, .50)), (e * .90)[..., None]); h += .0005 * e * (.6 + .4 * crumbs); ro = mix(ro, .92, e)
    d = smooth(1.35, 1.75, N(52, 22, 2, .6) + .35 * smooth(.6, .2, r)); c = mix(c, V(.150, .105, .075), (d * .70)[..., None]); h += .00025 * d; ro = mix(ro, .9, d); k = 1 - .30 * e - .22 * smooth(.95, 1.0, r); S.lay(name, np.clip(c, 0, 1), h, np.clip(ro, .16, .97), k)
    if not wood: shine(name, V(.10, .55, .62) * ((.020 + .075 * smooth(.78, 1, r) + .020 * st) * (1 - e) * (1 - d))[..., None])
cap("cap", 3); cap("cap2", 8)

# ---- gills
w, X, Y, r, th = disc("gill"); N = lambda nu, s, o=4, g=.5: clouds(w, w, nu, nu, s, o, g); g = np.random.default_rng(4); n = 78 if wood else 58; a = th / T2 * n + .20 * around(24, 3, 41, r, th, 3) + .05 * around(90, 5, 42, r, th, 2); mm = R["gill"][4] * 1000; rim = r * mm / 2 * T2 / n; ridge = np.zeros_like(r)
for off, start in ((0, None), (.5, (.36, .62)), (.25, (.66, .86)), (.75, (.66, .86))):
    i = np.floor(a - off + .5).astype(int); d = np.abs(a - off - i) * rim; b = np.ones_like(r) if start is None else (lambda s_: smooth(s_ - .02, s_ + .03, r))(g.uniform(*start, n)[i % n]); ridge = np.maximum(ridge, bump(d, .34) * b)
fine = N(80, 43, 2, .6); hi, lo = (V(.735, .490, .275), V(.300, .150, .070)) if wood else (V(.500, .610, .615), V(.110, .165, .200)); c = mix(lo, hi, (.06 + .94 * ridge)[..., None]) * (1 + .10 * N(7, 44) + .05 * fine)[..., None]
stain = smooth(.35, 1.2, N(6, 45, 5, .62) + .4 * smooth(.6, 1, r)); c = mix(c, c * (V(.62, .74, .58) if wood else V(.60, .56, .66)), (stain * .7)[..., None]); lip = smooth(.935, .975, r); c = mix(c, (V(.640, .440, .280) if wood else V(.390, .540, .545)) * (1 + .06 * fine)[..., None], lip[..., None]); core = smooth(.24, .17, r); c = mix(c, (V(.700, .500, .325) if wood else V(.560, .650, .640)) * (.86 + .22 * ridge)[..., None], (core * .7)[..., None])
d = smooth(1.3, 1.7, N(40, 46, 2, .6)); c = mix(c, V(.15, .105, .075), (d * .7)[..., None]); S.lay("gill", c, .00042 * ridge * (1 - lip) - .0002 * d, mix(.80, .66, ridge) if wood else mix(.62, .42, ridge), mix(.38 + .62 * ridge, 1, lip) * (1 - .35 * smooth(.34, .16, r)))
if not wood: shine("gill", V(.12, .66, .74) * ((.05 + .42 * ridge) * (1 - .6 * stain) * (1 - d) * (1 - .6 * lip))[..., None])

# ---- stems, from the foot (left) to the gills (right); painted upright and laid down
for name, seed in (("stem", 51), ("stem2", 61)):
    W, H = R[name][3], R[name][2]; q, p = np.mgrid[0:H, 0:W].astype(np.float32); v = (q + .5) / H; F = lambda nu, nv, s, o=4, g_=.5: field(nu, nv, s + seed, o, g_, H, W); g = np.random.default_rng(seed); fib = F(42, 5, 1, 3, .6); fine = F(40, 60, 2, 2, .7); soil = np.asarray(part(SOIL, W, H, 1.5, 1.5, 500, seed * 10)); k = np.ones((H, W), np.float32)
    if wood:
        c = mix(V(.640, .455, .300), V(.700, .530, .365), smooth(-.8, .8, F(3, 5, 3))[..., None]) * (1 + .085 * fib + .05 * fine)[..., None]; h = .00022 * fib + .0005 * F(4, 5, 4)
        for i in range(26 if name == "stem" else 14): y0, x0, s_ = g.uniform(.12, .92), g.uniform(0, 1), g.uniform(.025, .060); d = np.hypot((v - y0) * 1.44 / s_, ((p / W - x0 + .5) % 1 - .5) / s_ * .9) + .16 * F(20, 30, 5, 3); m = smooth(1.05, .70, d); c = mix(c, V(.505, .270, .125) * (1 + .1 * fib)[..., None], (m * .72)[..., None]); h -= .0006 * m; k -= .22 * m
        c = mix(c, V(.335, .350, .230), (smooth(.7, 1.35, F(4, 6, 6, 5, .62)) * .55)[..., None]); c = mix(c, V(.755, .600, .430), (smooth(.86, 1, v) * .5)[..., None]); ro = .74 + .05 * fine
    else:
        c = mix(V(.350, .450, .455), V(.480, .565, .550), smooth(-.8, .8, F(3, 5, 3))[..., None]) * (1 + .08 * fib + .05 * fine)[..., None]; c = mix(c, V(.235, .330, .345), (smooth(.62, .05, v) * .55)[..., None]); h = .00014 * fib; ro = .48 + .06 * fine
        for i in range(70): y0, x0, s_ = g.uniform(.10, .80), g.uniform(0, 1), g.uniform(.014, .036); d = np.hypot((v - y0) * 2.2 / s_, ((p / W - x0 + .5) % 1 - .5) / s_) + .3 * F(24, 40, 5, 2); m = smooth(1.1, .6, d); c = mix(c, V(.610, .665, .635), (m * .75)[..., None]); h += .0004 * m; ro = mix(ro, .75, m)
    e = smooth(.05, .75, F(9, 13, 7, 5, .62) * .8 + 1.35 * smooth(.30, .02, v) - .28); c = mix(c, soil * (V(.95, .85, .74) if wood else V(.50, .48, .46)), (e * .88)[..., None]); ro = mix(ro, .93, e); h += .0004 * e * F(30, 40, 8, 2); web = smooth(.55, 1.2, F(14, 26, 9, 4, .65) + smooth(.24, .05, v) - .45); c = mix(c, V(.690, .660, .590) if wood else V(.560, .610, .590), (web * .42)[..., None]); k = np.clip(k - .30 * smooth(.16, 0, v) - .30 * smooth(.93, 1, v), .2, 1)
    S.lay(name, np.clip(c, 0, 1).transpose(1, 0, 2), h.T, np.clip(ro, .2, .97).T, k.T)
    if not wood: shine(name, (V(.10, .55, .62) * (.060 * smooth(.55, 1, v) * (1 - e))[..., None]).transpose(1, 0, 2))

# ---- moss, dark under the caps and around the stems
mx, my, w, hh = S.grid("moss"); X, Z = mx - SPAN / 2, my - SPAN / 2; N = lambda nu, s, o=4, g_=.5: clouds(w, w, nu, nu, s, o, g_); f = 2.9 if wood else 1.9; NAME = "Moss001"; a = part(cc(NAME), w, w, f, f, 250, 420); z = part(cc(NAME, "Displacement", "L"), w, w, f, f, 250, 420)[..., 0]; z = (z - z.mean()) / z.std(); l = lum(a)[..., None]; green = smooth(-.02, .055, a[..., 1] - np.maximum(a[..., 0], a[..., 2]) + .012)
litter = mix(l, a, .55) * V(.86, .64, .44); leafy = mix(l, a, .80) * (V(.80, .92, .52) if wood else V(.86, .82, .60)); c = mix(litter, leafy, green[..., None]); c = np.clip(c * .98 - .02, 0, 1) ** 1.10 * (.90 + .10 * N(5, 71))[..., None]; earth = smooth(.65, 1.25, N(6, 72, 5, .62)); c = mix(c, part(SOIL, w, w, 1.6, 1.6, 100, 100) * V(.9, .8, .7), (earth * .65)[..., None]); k = np.clip(.80 + .20 * np.clip(z, -1.6, 1), .35, 1)
if not wood: c = c * V(.70, .74, .66); c = mix(c, V(.300, .165, .130) * (.6 + 1.6 * l), (smooth(.5, 1.2, N(5, 73, 4)) * green * .55)[..., None])
for shape, _, rad_, (x, y), tall, lean, st, _, over in (FOREST if wood else SWAMP): d = np.hypot(X - x, Z - y); k = k * (1 - .50 * bump(d, st * 2.1)) * (1 - (.42 if over else .26) * bump(d, rad_ * .95))
c = mix(lum(c)[..., None], c, .86) * (.84 if wood else .90); S.lay("moss", np.clip(c, 0, 1), .0016 * z, .90 - (.0 if wood else .30) * smooth(.2, 1, N(5, 74)), k)

# ---- the rest: flesh, leaf, earth, moss that stands up, needles, twig, blade of grass
mx, my, w, hh = S.grid("flesh"); u, v = mx / R["flesh"][4], my / R["flesh"][5]; N = lambda nu, s, o=4: clouds(w, hh, nu, nu, s, o); c = (V(.740, .590, .425) if wood else V(.600, .660, .620)) * (1 + .10 * N(22, 81, 2) + .10 * N(7, 82))[..., None]; c = mix(c, V(.640, .375, .185) if wood else V(.230, .370, .400), (np.maximum(smooth(.80, 1, v), smooth(.22, 0, v)) * .8)[..., None]); c = mix(c, V(.360, .370, .240) if wood else V(.26, .30, .28), (smooth(.4, 1.2, N(4, 83, 5)) * .6)[..., None]); S.lay("flesh", c, .0005 * N(18, 84, 3), .85, .85)
mx, my, w, hh = S.grid("leaf"); u, v = mx / R["leaf"][4], my / R["leaf"][5]; N = lambda nu, s, o=4: clouds(w, hh, nu, nu, s, o); c = mix(V(.520, .365, .130), V(.330, .190, .085), smooth(-.4, .9, N(4, 91, 5))[..., None]) * (1 + .10 * N(30, 92, 2))[..., None]; x = np.abs(u - .5); vein = np.maximum(bump(x, .012), .75 * np.max([bump(np.abs(v - .10 - .115 * i - .62 * x), .0085) for i in range(8)], 0)); c = mix(c, c * V(1.45, 1.40, 1.25), (vein * .6)[..., None]); c = mix(c, V(.115, .075, .045), (smooth(.9, 1.3, N(9, 93, 4)) * .85)[..., None]); S.lay("leaf", np.clip(c, 0, 1), .0003 * vein + .0004 * N(5, 94), .72)
w, hh = R["soil"][2:4]; c = part(SOIL, w, hh, 1.6, 1.6, 700, 900) * (V(.80, .70, .60) if wood else V(.42, .40, .38)); S.lay("soil", c, .004 * (part(SOILH, w, hh, 1.6, 1.6, 700, 900)[..., 0] - .5), .95, .85)
mx, my, w, hh = S.grid("sprig"); u, v = mx / R["sprig"][4], my / R["sprig"][5]; N = lambda nu, nv, s, o=3: clouds(w, hh, nu, nv, s, o); tip = V(.430, .455, .165) if wood else V(.470, .480, .250); foot = V(.120, .125, .055) if wood else V(.150, .120, .070); c = mix(foot, tip, smooth(.02, .95, v + .10 * N(5, 5, 101))[..., None]); leafs = np.abs(((v * 15 - np.abs(u - .5) * 9) % 1) - .5) * 2; c = c * (.62 + .50 * leafs + .10 * N(30, 30, 102, 2))[..., None]; c = mix(c, V(.36, .21, .13), (smooth(.7, 1.3, N(4, 4, 103)) * (.35 if wood else .7))[..., None]); S.lay("sprig", np.clip(c, 0, 1), .0006 * leafs, .88, .45 + .55 * smooth(0, .6, v))
for name, a0, b0, ro in (("needle", V(.400, .235, .115), V(.250, .140, .075), .62), ("needle2", V(.255, .285, .110), V(.330, .240, .105), .55), ("twig", V(.250, .205, .165), V(.150, .115, .090), .9), ("blade", V(.330, .365, .150), V(.450, .385, .200), .62)):
    mx, my, w, hh = S.grid(name); u, v = mx / R[name][4], my / R[name][5]; N = lambda nu, nv, s, o=3: np.nan_to_num(field(min(nu, 3), nv, s, o, .5, hh, w, False)); c = mix(a0, b0, smooth(-.5, .9, N(1, 7, 111 + len(name)))[..., None]) * (1 + .12 * N(2, 60, 112, 2))[..., None]; c = c * (.72 + .5 * (1 - np.abs(u - .5) * 2))[..., None]; c = mix(c, V(.12, .075, .045), (smooth(.05, .02, v) * .7)[..., None]); S.lay(name, np.clip(c, 0, 1), .0002 * (1 - np.abs(u - .5) * 2), ro)
name = "DH_FOREST_MUSHROOM" if wood else "DH_SWAMP_MUSHROOM"; S.save(OUT, name)
if not wood: Image.fromarray((np.clip(glow, 0, 1) * 255 + .5).astype(np.uint8)).save(f"{OUT}/{name}_Emission.png", compress_level=6); print("glow mean", glow.mean((0, 1)).round(4), "most", glow.max((0, 1)).round(3))
