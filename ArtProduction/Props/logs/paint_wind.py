"""The fallen trunks at the lair, first step: their paint.   python paint_wind.py OUT
One sheet for both: the trunk once around and all along it (the top of the lying trunk is the middle of the strip, so the moss knows where up is), the earth and the forest floor that the roots tore up, bark of the roots, dead limbs, broken wood, loose soil."""
import glob, os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bark import *
OUT = sys.argv[1]; AX, AY = 4096, 2048; os.makedirs(OUT, exist_ok=True)
LONG, ROUND = 5.2, 1.5; H, W = 4080, 816; PY, PX = H / LONG, W / ROUND                                                                  # rows along the trunk, columns around it
#        along the trunk, around it (.5 is the top), thick, long, leans to the tip (degrees), bends down
LIMBS = [(.62, .60, .030, .34, 22, .10), (.95, .33, .024, .55, 30, .16), (1.42, .50, .036, .62, 18, .06), (1.78, .70, .022, .28, 35, .05), (2.18, .40, .031, .44, 26, .10), (2.52, .58, .020, .22, 20, .02), (3.34, .47, .029, .52, 28, .12), (3.70, .66, .023, .36, 24, .12), (3.92, .30, .020, .60, 38, .20), (4.30, .53, .026, .30, 16, .03), (4.62, .42, .017, .42, 34, .10)]
color, normal = np.zeros((AY, AX, 3), np.float32), np.zeros((AY, AX, 3), np.float32); normal[..., 2] = 1; rough, cave = np.full((AY, AX), .92, np.float32), np.ones((AY, AX), np.float32); color[:] = (.17, .135, .10)


def poly(name, kind, mode="RGB", size=None):
    f = sorted(glob.glob(f"{LIB}/polyhaven/textures/{name}/**/*_{kind}*_2k.*", recursive=True), key=len)[0]; im = Image.open(f); im = Image.fromarray((np.asarray(im, np.float32) / 257).astype(np.uint8)) if im.mode.startswith("I") else im; im = im.convert(mode); im = im.resize(size, Image.LANCZOS) if size else im; a = np.asarray(im, np.float32) / 255; return a if a.ndim == 3 else a[..., None]


def lay(x, y, c, n, r, k, grow=8, round_=False):
    h, w = c.shape[:2]; at = np.s_[max(0, y - grow):y + h + grow, max(0, x - grow):x + w + grow]; cut = np.s_[max(0, grow - y):, max(0, grow - x):]
    for to, a in ((color, c), (normal, n), (rough, np.broadcast_to(np.float32(r), (h, w))), (cave, np.broadcast_to(np.float32(k), (h, w)))): t = ((0, 0),) * (a.ndim - 2); p = np.pad(np.pad(a, ((grow, grow), (0, 0)) + t, mode="wrap" if round_ else "edge"), ((0, 0), (grow, grow)) + t, mode="edge")[cut]; to[at] = p[:to[at].shape[0], :to[at].shape[1]]


tint = lambda a, mean, keep=.8: mix(a.mean(-1, keepdims=True) / a.mean(), a / a.mean((0, 1)), keep) * np.array(mean); evened = lambda d: np.clip(.5 + (d - d.mean()) / (4.2 * d.std()), 0, 1)

# ---------------------------------------------------------------- the trunk

F = lambda nu, nv, seed, o=4, gain=.5: field(nu, nv, 500 + seed, o, gain, H, W); g = np.random.default_rng(5); size = (W, round(ROUND * PY)); y, x = np.mgrid[0:H, 0:W].astype(np.float32); y, x = (y + .5) / PY, (x + .5) / W; up = np.cos(2 * np.pi * (x - .5)); round_ = lambda d: (d + .5) % 1 - .5
col, db = level(scattered(poly("bark_brown_02", "diff", size=size), H, W, 9), 70, .8), evened(scattered(poly("bark_brown_02", "disp", "L", size), H, W, 9)[..., 0])
def spiral(a): s = y[:, 0] / LONG * .22 * W; i = np.floor(s).astype(int); f = (s - i)[:, None]; j = np.arange(W)[None] + i[:, None]; r = np.arange(H)[:, None]; return (a[r, j % W] * (1 - f) + a[r, (j + 1) % W] * f).astype(np.float32)      # wood grows in a slight screw, and so it cracks
def tunnels(n, seed):
    """what beetles ate under the bark: one gallery along the wood, those of the grubs to both sides"""
    im = Image.new("L", (W * 2, H * 2)); d = ImageDraw.Draw(im); r = np.random.default_rng(seed)
    def line(p, w): [d.line([(2 * (x + o), 2 * y) for x, y in p], fill=255, width=w, joint="curve") for o in (-W, 0, W)]
    for _ in range(n):
        cx, cy, l, lean = r.uniform(0, W), r.uniform(.08, .95) * H, r.uniform(.05, .11) * PY, r.normal(0, .15); line([(cx + lean * q * l, cy + q * l) for q in np.linspace(-.5, .5, 6)], 5)
        for q in np.arange(-.47, .48, .05):
            for side in (-1, 1):
                if r.random() < .2: continue
                px, py, a, step = cx + lean * q * l, cy + q * l, 1.5 * q + r.normal(0, .15), r.uniform(.018, .055) / 6; p = [(px, py)]
                for _ in range(6): px, py, a = px + side * np.cos(a) * step * PX, py + np.sin(a) * step * PY, a + r.normal(0, .16); p.append((px, py))
                line(p, int(r.integers(2, 4)))
    return np.asarray(im.resize((W, H), Image.LANCZOS), np.float32) / 255
b = .66 * F(4, 6, 1) + .30 * F(13, 24, 2, 3) + .20 * np.abs(up) - .22 * np.exp(-y / .30) + .85 * np.exp(-np.abs(y - 3.0) / .10) + .7 * np.exp(-(LONG - .20 - np.minimum(y, LONG - .20)) / .08); bare = b - np.percentile(b, 67) + .40 * (.5 - db); gone = smooth(-.03, .03, bare); grain, coarse = spiral(F(190, 26, 3, 2)), spiral(F(40, 7, 4, 3)); lines = np.clip(1 - np.abs(spiral(F(110, 9, 30, 2))) / .17, 0, 1); speck = F(400, 1300, 31, 1); eaten = tunnels(46, 77) * gone
thin = np.clip(1 - np.abs(spiral(F(46, 3.2, 5, 3))) / .050, 0, 1) * smooth(-.35, .3, F(6, 9, 6, 3)); bark = tint(col, (.300, .262, .216), .42) * (.45 + 1.05 * db[..., None]) * (1 + .22 * F(4, 9, 7)[..., None])
wood = mix(np.array([.455, .425, .380]), np.array([.400, .305, .215]), smooth(-.3, .7, F(4, 8, 8) - .35 * up)[..., None]) * ((1 + .11 * grain + .06 * coarse + .07 * speck) * (1 - .26 * lines))[..., None]; wood = mix(wood, np.array([.105, .078, .056]), (thin * .85)[..., None]); wood = mix(wood, np.array([.190, .125, .080]) * (1 + .2 * speck[..., None]), (eaten * .72)[..., None]); wood = mix(wood, np.array([.245, .160, .105]) * (1 + .2 * grain[..., None]), (np.exp(-np.maximum(bare, 0) / .07) * .8)[..., None])
c = mix(bark, wood, gone[..., None]); c = mix(c, np.array([.12, .080, .056]), (np.exp(-((bare + .02) / .035) ** 2) * .65)[..., None]); h = mix((db - .5) * .017, -.0105 + .0006 * grain + .0006 * coarse - .0007 * lines - .0034 * thin - .0013 * eaten, gone)
for s_, t_, r_, *_ in LIMBS + [(g.uniform(.4, 4.9), g.random(), g.uniform(.009, .019), 0) for _ in range(30)]:                                 # around every limb the bark swells; the small ones broke off long ago
    d = np.hypot(round_(x - t_) * ROUND, (y - s_) * .85) + .004 * F(22, 60, 10, 2); collar = np.exp(-((d - r_ * 1.35) / (.42 * r_)) ** 2); hole = smooth(r_ * 1.02, r_ * .80, d); c = mix(c, c * np.array([.62, .56, .50]), (collar * .8)[..., None]); c = mix(c, np.array([.10, .075, .055]), (hole * .9)[..., None]); h = h + .008 * collar - .010 * hole
soil = smooth(-.55, -.95, up + .25 * F(8, 22, 11)) * .85 + .5 * smooth(.45, .05, y + .15 * F(5, 20, 12)); c = mix(c, np.array([.150, .115, .082]) * (1 + .35 * F(60, 200, 13, 3))[..., None], soil.clip(0, .9)[..., None])
m = laid(picture("Moss003", "Color", size=(round(.45 * PX), round(.45 * PY))), H, W, 21); lum = m.mean(-1); fur = evened(lum); moss = smooth(.42, .80, 1.02 * up + .30 * F(5, 13, 14) + .26 * F(18, 52, 15, 3) - .30 * gone - .16 + .22 * F(2, 5, 16, 2)) * (1 - smooth(-.02, .05, np.maximum(0, .06 - np.abs(y - 3.0))))
green = mix(np.array([.205, .215, .092]), np.array([.300, .275, .128]), smooth(-.2, .8, F(6, 16, 17))[..., None]); green = mix(green, np.array([.200, .150, .085]), (smooth(.3, .9, F(11, 30, 18)) * .7)[..., None]); c = mix(c, green * (.45 + 1.1 * fur[..., None]), (moss * .94)[..., None]); h = h + moss * (.0055 + .0050 * (fur - .5) + .003 * F(30, 90, 19, 3)); a = hollow(h, 1000 / PX, PY / PX) * (1 - .25 * smooth(-.3, -1, up))
lay(8, 8, c.transpose(1, 0, 2), relief(h.T, 1 / PY, 1 / PX, True), mix(mix(.92, .80, gone), .97, moss).T, a.T, round_=True); print(f"trunk: {gone.mean():.0%} bare, {moss.mean():.0%} moss, mean color {c.mean((0, 1)).round(3)}")

# ---------------------------------------------------------------- what the roots tore up: earth behind, forest floor in front

N, REACH = 984, 484; mm = 1.18 / REACH; G = lambda nu, seed, o=4, n=N, w=None: field(nu, nu, 700 + seed, o, .5, n, w or n, False); q = np.arange(N) + .5 - N / 2; X, Y = np.meshgrid(q, q); rho, th = np.hypot(X, Y) / REACH, np.arctan2(Y, X)
def cover(name, meters, n=N, w=None, seed=1): s = round(meters / mm); return laid(poly(name, "diff", size=(s, s)), n, w or n, seed), evened(laid(poly(name, "disp", "L", (s, s)), n, w or n, seed)[..., 0])
def hairs(n, thick, seed, start=(.1, .9)):
    """fine roots, from the middle outward"""
    im = Image.new("L", (N * 2, N * 2)); d = ImageDraw.Draw(im); r = np.random.default_rng(seed)
    for _ in range(n):
        a, p = r.uniform(0, 2 * np.pi), r.uniform(*start) * REACH; x, y, w = N / 2 + p * np.cos(a), N / 2 + p * np.sin(a), r.uniform(*thick); a += r.normal(0, .5)
        for k in range(r.integers(8, 30)): x1, y1 = x + 11 * np.cos(a), y + 11 * np.sin(a); d.line([(2 * x, 2 * y), (2 * x1, 2 * y1)], fill=255, width=max(1, round(2 * w))); d.ellipse([2 * x1 - w, 2 * y1 - w, 2 * x1 + w, 2 * y1 + w], fill=255); x, y, a, w = x1, y1, a + r.normal(0, .22), w * .955
    return np.asarray(im.resize((N, N), Image.LANCZOS), np.float32) / 255
c, d = cover("brown_mud_dry", .9); c2, d2 = cover("brown_mud_rocks_01", 1.0, seed=3); t = smooth(-.1, .5, G(3, 1))[..., None]; earth = mix(tint(c, (.255, .190, .130)), tint(c2, (.205, .165, .125)), t) * (.55 + .85 * mix(d, d2, t[..., 0]))[..., None] * (1 + .25 * G(4, 2))[..., None]; h = .020 * mix(d, d2, t[..., 0]) + .018 * G(7, 3)
thick, fine = hairs(90, (2.4, 5.5), 1), hairs(420, (.7, 1.6), 2); for_ = lambda m, col: np.array(col) * (1 + .3 * G(60, 4, 2))[..., None]; earth = mix(earth, earth * .45, np.clip(blur(thick, 5, wrap=False) * 1.2, 0, 1)[..., None] * .8); earth = mix(earth, for_(0, (.330, .245, .165)), (thick * .95)[..., None]); earth = mix(earth, for_(0, (.375, .290, .200)), (fine * .75)[..., None]); h = h + .010 * blur(thick, 1.2, wrap=False) + .002 * fine; earth = mix(earth, earth * np.array([.62, .58, .55]), smooth(.7, 1.0, rho + .1 * G(6, 5))[..., None])
lay(8, 848, earth.astype(np.float32), relief(h, mm, mm), .95, hollow(h, 1000 * mm, 1, False)); c, d = cover("forest_leaves_02", 1.1, seed=5); m = laid(picture("Moss003", "Color", size=(190, 190)), N, N, 6); f = evened(m.mean(-1)); on = smooth(-.05, .55, .75 * G(4, 6, 6) + .55 * G(19, 7, 5) - .22)[..., None]
floor = mix(tint(c, (.235, .185, .125)) * (.6 + .8 * d[..., None]), np.array([.190, .198, .088]) * (.5 + 1.0 * f[..., None]) * (1 + .3 * G(9, 12))[..., None], on); roots = hairs(46, (2.6, 6), 8, (.1, .5)); floor = mix(floor, np.array([.235, .185, .135]) * (1 + .3 * G(60, 9, 2))[..., None], (roots * .9)[..., None]); floor = mix(floor, earth, smooth(.80, .98, rho + .12 * G(7, 10))[..., None]); h = .012 * d + on[..., 0] * .008 * f + .010 * blur(roots, 1.5, wrap=False) + .012 * G(6, 11); lay(1008, 848, floor.astype(np.float32), relief(h, mm, mm), .95, hollow(h, 1000 * mm, 1, False))

# ---------------------------------------------------------------- bark of the roots, dead limbs, broken wood, loose soil

def tube(y0, rows, long, girth, seed, bark_, wood_, share, dirt):
    """rows once around, long meters along the sheet"""
    w = 2072; F = lambda nu, nv, s, o=4: field(nu, nv, seed + s, o, .5, w, rows); m = w / long; size = (max(8, round(.5 * rows / girth)), round(.5 * m)); c, d = laid(poly("bark_brown_02", "diff", size=size), w, rows, seed), evened(laid(poly("bark_brown_02", "disp", "L", size), w, rows, seed)[..., 0]); b = .7 * F(2, 8, 1) + .4 * F(6, 30, 2); b = b - np.percentile(b, 100 - share) + .3 * (.5 - d); on = smooth(-.04, .04, b); gr = F(26, 14, 3, 3)
    a = mix(tint(level(c, 40, .8), bark_, .25) * (.55 + .9 * d[..., None]), np.array(wood_) * (1 + .20 * gr + .12 * F(8, 20, 4))[..., None], on[..., None]); a = mix(a, np.array([.175, .135, .095]) * (1 + .3 * F(30, 160, 5, 2))[..., None], (smooth(.1, .8, F(3, 9, 6) + dirt) * .85)[..., None]); h = mix(.004 * d, -.001 + .0006 * gr, on); lay(2016, y0, a.transpose(1, 0, 2).astype(np.float32), relief(h.T, 1 / m, girth / rows, True), .92, hollow(h, 1000 * girth / rows, m * girth / rows).T, round_=True)
tube(848, 240, 2.1, .34, 800, (.235, .172, .122), (.335, .255, .180), 16, .42); tube(1112, 180, 2.1, .17, 900, (.262, .238, .205), (.425, .398, .352), 55, -.6)
w, n = 1024, 712; F = lambda nu, nv, s, o=4: field(nu, nv, 950 + s, o, .5, n, w); f1, f2 = F(150, 2.0, 1, 3), F(38, 1.4, 2, 3); gap = np.clip(1 - np.abs(F(70, 1.3, 3, 3)) / .10, 0, 1); torn = mix(np.array([.420, .330, .235]), np.array([.640, .530, .385]), np.clip(.5 + .36 * f1 + .30 * f2, 0, 1)[..., None]); torn = mix(torn, np.array([.420, .385, .330]) * (1 + .15 * f1)[..., None], smooth(-.2, .9, F(4, 3, 4))[..., None] * .7); torn = mix(torn, np.array([.12, .085, .06]), (gap * .75)[..., None]); lay(2016, 1320, torn.astype(np.float32), relief(.0014 * f1 + .0016 * f2 - .003 * gap, .0006, .0008), .84, np.clip(1 - .6 * gap, 0, 1))
c, d = cover("brown_mud_dry", .8, 712, 1024, 31); loose = tint(c, (.215, .165, .115)) * (.5 + .95 * d[..., None]); h = .022 * d; lay(3064, 1320, loose.astype(np.float32), relief(h, mm, mm), .95, hollow(h, 1000 * mm, 1, False))

byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); zero = np.zeros((AY, AX), np.float32)
for kind, a in (("BaseColor", color), ("Normal", normal * .5 + .5), ("MetallicSmoothness", np.stack([zero, zero, zero, 1 - rough], -1)), ("Occlusion", np.repeat(cave[..., None], 3, -1))): Image.fromarray(byte(a)).save(f"{OUT}/DH_WINDTHROW_BARK_{kind}.png", compress_level=6)
Image.fromarray(byte(color)).resize((2048, 1024), Image.LANCZOS).save(OUT + "/sheet.jpg", quality=90)
