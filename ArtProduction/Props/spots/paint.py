"""The sheet of the small places in the forest: cloth, firewood, earth, rope and small things.   python paint.py OUT
Photos: CC0 library (ambientcg Fabric032, Fabric035, Fabric043, Bark012, TreeEnd002 to 005; polyhaven farm_soil). Everything else is computed."""
import os, sys
import numpy as np
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bark import *
from sheet import A, B, R, SWATCH
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True)
color, normal = np.zeros((B, A, 3), np.float32), np.zeros((B, A, 3), np.float32); normal[..., 2] = 1; rough, metal, cave = np.ones((B, A), np.float32) * .9, np.zeros((B, A), np.float32), np.ones((B, A), np.float32); color[:] = (.22, .19, .16)
V = lambda *c: np.array(c, np.float32)


def lay(name, c, h=None, r=.9, k=None, m=0, grow=4, round_=False):
    """into the sheet, a little beyond its edge so that the smaller copies do not mix it with its neighbors. h: heights in meters"""
    x, y, w, hh, mw, mh = R[name]; assert c.shape[:2] == (hh, w), (name, c.shape); h = np.zeros((hh, w), np.float32) if h is None else h; n = relief(h, mw / w, mh / hh, round_); k = np.ones((hh, w), np.float32) if k is None else k; at = np.s_[max(0, y - grow):y + hh + grow, max(0, x - grow):x + w + grow]; cut = np.s_[max(0, grow - y):, max(0, grow - x):]
    def wide(a): a = np.asarray(a, np.float32); a = np.broadcast_to(a, (hh, w)) if a.ndim < 3 else a; t = ((0, 0),) * (a.ndim - 2); return np.pad(a, ((grow, grow), (grow, grow)) + t, mode="edge")[cut]
    for to, a in ((color, c), (normal, n), (rough, r), (cave, k), (metal, m)): p = wide(a); to[at] = p[:to[at].shape[0], :to[at].shape[1]]


def tiled(a, h, w, seed=0):
    g = np.random.default_rng(seed); y, x = np.arange(h) + g.integers(0, 999), np.arange(w) + g.integers(0, 999); return a[y[:, None] % a.shape[0], x[None] % a.shape[1]]


def grid(name):
    x, y, w, h, mw, mh = R[name]; q, p = np.mgrid[0:h, 0:w].astype(np.float32); return (p + .5) / w * mw, (q + .5) / h * mh, w, h, mw, mh                                       # meters from the left and from the top


def F(name, nu, nv, seed, o=4, gain=.5): x, y, w, h, *_ = R[name]; return field(nu, nv, seed, o, gain, h, w, False)


def stitch(x, y, at, along, hem):
    """a seam: a groove with threads in it"""
    d = np.abs(at); t = (along / .009) % 1; return np.exp(-(d / .0016) ** 2), np.exp(-(d / .0013) ** 2) * smooth(.12, .3, t) * smooth(.95, .8, t)


# ---------------------------------------------------------------- a faded khaki cover, 3 m by 2 m, sewn from three strips; it has lain under trees for years
x, y, w, h, mw, mh = grid("tarp"); f = lambda *a, **k: F("tarp", *a, **k); edge = np.minimum(np.minimum(x, mw - x), np.minimum(y, mh - y)); weave = tiled(picture("Fabric035", "Displacement", "L", (512, 512))[..., 0], h, w, 1); weave = (weave - weave.mean()) / (weave.std() + 1e-6)
sun = np.clip(.5 + .42 * f(2, 2, 1, 5) + .25 * f(9, 6, 2, 4), 0, 1); c = mix(V(.440, .405, .285), V(.585, .545, .410), smooth(.10, .90, sun)[..., None]) * (1 + .050 * weave + .05 * f(60, 40, 4, 3))[..., None]
fold = np.zeros((h, w), np.float32)
for i, (a, at, b) in enumerate([(x, mw * k / 3, y) for k in (1, 2)] + [(y, mh * .5, x)]): d = np.abs(a - at - .010 * np.sin(b * 4 + i)); fold = np.maximum(fold, np.exp(-(d / .006) ** 2) * (.4 + .6 * smooth(-.6, .4, field(1, 9, 30 + i, 3, .5, h, w, False) if a is x else field(9, 1, 30 + i, 3, .5, h, w, False))))
c = mix(c, V(.66, .625, .50), (fold * .22)[..., None]); runs = smooth(.1, 1.2, f(8, 1.1, 5, 4, .6) + .5 * f(3, 2, 6, 3)); c = mix(c, c * V(.74, .70, .62), (runs * .5)[..., None])
for s, (nu, nv, lo) in enumerate(((3.2, 2.4, .15), (5, 3.6, .55))): pool = f(nu, nv, 7 + s * 200, 5); inside = smooth(lo - .5, lo, pool); c = mix(c, c * V(.86, .82, .72), (inside * .55)[..., None]); c = mix(c, V(.300, .245, .160), (np.exp(-((pool - lo) / .026) ** 2) * smooth(-.4, .4, f(4, 3, 8 + s)) * .36)[..., None])          # water stood here and dried up
film = smooth(-.5, 1.0, f(4, 3, 100, 5) + .5 * f(22, 14, 101, 3)); c = mix(c, V(.300, .275, .190), (film * .24)[..., None]); wet = smooth(.35, 1.2, f(3, 2.4, 102, 4) + .45 * f(30, 20, 103, 3)); c = mix(c, V(.225, .240, .125), (wet * .42)[..., None]); mould = smooth(.5, 1.4, f(26, 18, 9, 4) + .60 * f(4, 3, 10, 4)); c = mix(c, c * V(.66, .64, .58), (mould * .35)[..., None])
low = smooth(.42, .0, mh - y + .12 * f(7, 5, 11)) * (.55 + .45 * smooth(-.5, .6, f(40, 26, 12, 4))); c = mix(c, V(.235, .185, .125), (low * .70)[..., None])                                                         # mud along the lower edge
hem = smooth(.036, .034, edge); seam = np.zeros((h, w), np.float32); thread = seam.copy()
for a, b in ((x, y), (mw - x, y), (y, x), (mh - y, x)): s, t = stitch(x, y, a - .031, b, 0); on = smooth(.029, .031, edge); seam = np.maximum(seam, s * on); thread = np.maximum(thread, t * on)
for at in (mh / 3, mh * 2 / 3):                                                                                                                                         # the strips overlap by 2 cm
    for q in (-.009, .009): s, t = stitch(x, y, y - at - q, x, 0); seam = np.maximum(seam, s); thread = np.maximum(thread, t)
    lap = np.exp(-((y - at) / .012) ** 4); hem = np.maximum(hem, lap)
c = c * (1 - .09 * hem - .34 * seam)[..., None]; c = mix(c, V(.60, .56, .43), (thread * .6)[..., None]); px, py = (.86, 1.16); dx, dy = np.abs(x - px) - .16, np.abs(y - py) - .12; patch = smooth(.002, -.002, np.maximum(dx, dy)); pe = np.abs(np.maximum(dx, dy) + .010); pt = np.exp(-(pe / .0016) ** 2) * smooth(.2, .4, ((x + y) / .010) % 1); c = mix(c, V(.300, .305, .205) * (1 + .05 * weave + .10 * f(70, 60, 13, 3))[..., None], (patch * .92)[..., None]); c = mix(c, V(.50, .47, .36), (pt * patch)[..., None])          # an old patch, sewn on
g = np.random.default_rng(104); litter = np.zeros((h, w), np.float32)                                                                                                  # leaves and needles that stick to it
for i in range(150):
    cx, cy, t, long, wide = g.uniform(0, mw), g.uniform(0, mh), g.uniform(0, np.pi), *((g.uniform(.012, .022), g.uniform(.005, .009)) if i < 46 else (g.uniform(.014, .030), .0011)); x0, x1, y0, y1 = (int(np.clip(v, 0, m)) for v, m in ((( cx - .03) / mw * w, w), ((cx + .03) / mw * w, w), ((cy - .03) / mh * h, h), ((cy + .03) / mh * h, h))); at = np.s_[y0:y1, x0:x1]
    if x1 - x0 < 2 or y1 - y0 < 2: continue
    a, b = (x[at] - cx) * np.cos(t) + (y[at] - cy) * np.sin(t), (y[at] - cy) * np.cos(t) - (x[at] - cx) * np.sin(t); m = smooth(1.05, .80, np.hypot(a / long, b / wide)); col = V(*[(.235, .150, .080), (.345, .235, .105), (.165, .120, .080), (.270, .215, .105)][g.integers(4)]); c[at] = mix(c[at], col, (m * .85)[..., None]); litter[at] = np.maximum(litter[at], m)
hh = .0022 * f(16, 11, 14, 4, .6) + .0050 * f(7, 2.2, 17, 3, .45) + .0036 * f(2.4, 8, 18, 3, .45) + .0012 * fold + .0011 * hem - .0012 * seam + .0009 * patch + .0008 * litter + .00020 * weave; brass = np.zeros((h, w), np.float32); hole = brass.copy()
for ex, ey in [(i * (mw - .036) / 6 + .018, j) for i in range(7) for j in (.018, mh - .018)] + [(i, .018 + j * (mh - .036) / 4) for i in (.018, mw - .018) for j in range(1, 4)]: d = np.hypot(x - ex, y - ey); hole = np.maximum(hole, smooth(.0066, .0054, d)); brass = np.maximum(brass, smooth(.0135, .0125, d)); hh = hh + .0015 * np.exp(-((d - .0095) / .0028) ** 2)
c = mix(c, V(.40, .36, .29) * (1 + .3 * f(90, 70, 15, 2))[..., None], brass[..., None]); c = mix(c, V(.035, .030, .028), hole[..., None]); lay("tarp", c, hh, mix(.80 + .10 * sun, .45, brass) + .06 * low, np.clip(1 - .35 * seam, 0, 1), brass * (1 - hole) * .8)

# ---------------------------------------------------------------- green canvas: one of the strips that a cover is sewn from, a seam along both sides
x, y, w, h, mw, mh = grid("canvas"); f = lambda *a, **k: F("canvas", *a, **k); weave = tiled(picture("Fabric032", "Displacement", "L", (420, 420))[..., 0], h, w, 4); weave = (weave - weave.mean()) / (weave.std() + 1e-6); c = mix(V(.285, .290, .190), V(.430, .420, .305), np.clip(.45 + .40 * f(4, 2, 90, 5) + .20 * f(14, 5, 91, 4), 0, 1)[..., None]) * (1 + .045 * weave)[..., None]
c = mix(c, c * V(.72, .70, .62), (smooth(.2, 1.1, f(50, 1.3, 92, 4, .6)) * .5)[..., None]); c = mix(c, V(.17, .165, .12), (smooth(.7, 1.3, f(80, 24, 93, 3) + .5 * f(5, 2, 94)) * .45)[..., None]); pool = f(6, 2, 95, 5); c = mix(c, V(.47, .45, .34), (np.exp(-((pool - .3) / .035) ** 2) * smooth(-.2, .4, f(4, 2, 96)) * .35)[..., None]); edge = np.minimum(y, mh - y); hem = smooth(.026, .024, edge); (s1, t1), (s2, t2) = stitch(x, y, edge - .022, x, 0), stitch(x, y, edge - .006, x, 0); seam, thread = np.maximum(s1, s2), np.maximum(t1, t2)
c = c * (1 - .10 * hem - .35 * seam)[..., None]; c = mix(c, V(.55, .52, .40), (thread * .7)[..., None]); lay("canvas", c, .0016 * f(18, 5, 97, 4, .6) + .0036 * f(6, 1.3, 98, 3, .45) + .0009 * hem - .0010 * seam + .00016 * weave, .86, 1 - .30 * seam)

# ---------------------------------------------------------------- white linen with red cross stitch at both ends
x, y, w, h, mw, mh = grid("linen"); f = lambda *a, **k: F("linen", *a, **k); weave = tiled(picture("Fabric032", "Displacement", "L", (700, 700))[..., 0], h, w, 2); weave = (weave - weave.mean()) / (weave.std() + 1e-6); c = mix(V(.560, .530, .465), V(.660, .640, .585), np.clip(.5 + .4 * f(3, 2, 20, 5), 0, 1)[..., None]) * (1 + .030 * weave)[..., None]
u = np.minimum(x, mw - x); s = .0044; ix, iy = np.floor(u / s).astype(int), np.floor(y / s).astype(int); q = (iy + 0) % 16; star = np.abs(q - 8)                                                                      # one stitch is 4.4 mm; rows of diamonds between narrow bands
def band(lo, kind): k = ix - lo; return ((k >= 0) & (k < 15) & ((np.abs(k - 7) + star == 7) | (np.abs(k - 7) + star == 4) | (np.abs(k - 7) + star <= 1) | ((np.abs(k - 7) == 7) & (star >= 6)))) if kind == "diamond" else ((k == 0) | ((k == 2) & (iy % 4 < 2)) | (k == 4)) if kind == "line" else ((k >= 0) & (k < 7) & (np.abs(k - 3) + np.abs(iy % 8 - 4) == 3))
red = band(9, "line") | band(16, "zigzag") | band(26, "line") | band(33, "diamond") | band(51, "line") | band(58, "zigzag") | band(68, "line"); cell = np.minimum(np.abs((u / s) % 1 - .5), np.abs((y / s) % 1 - .5)); cross = red * smooth(.55, .40, np.maximum(np.abs((u / s) % 1 - .5), np.abs((y / s) % 1 - .5))) * (.75 + .25 * smooth(-.6, .2, f(80, 60, 21, 3))); c = mix(c, mix(V(.450, .085, .070), V(.530, .205, .170), np.clip(.5 + .5 * f(5, 4, 22, 4), 0, 1)[..., None]), (cross * .90)[..., None])
c = mix(c, V(.340, .300, .225), (smooth(-.4, 1.3, f(5, 4, 110, 5) + .4 * f(26, 18, 111, 3)) * .36)[..., None]); stain = f(4, 3, 23, 5); c = mix(c, c * V(.78, .69, .54), (smooth(.1, .9, stain) * .85)[..., None]); c = mix(c, c * V(.66, .54, .40), (np.exp(-((stain - .28) / .03) ** 2) * .5)[..., None]); spots = smooth(.80, 1.40, f(70, 50, 24, 3) + .55 * f(5, 4, 25)); c = mix(c, V(.40, .38, .31), (spots * .42)[..., None]); edge = np.minimum(np.minimum(x, mw - x), np.minimum(y, mh - y)); se, th = stitch(x, y, edge - .012, x + y, 0); c = c * (1 - .16 * se - .05 * smooth(.012, .010, edge))[..., None]
low = smooth(.16, 0, mh - y + .05 * f(9, 6, 26)) * (.5 + .5 * smooth(-.4, .5, f(50, 34, 27, 3))); c = mix(c, V(.30, .235, .165), (low * .55)[..., None]); lay("linen", c, .00018 * weave + .0014 * f(20, 14, 28, 4, .6) + .0024 * f(3, 11, 29, 3, .45) + .0006 * smooth(.012, .010, edge) + .0005 * cross, .93, 1 - .25 * se)

# ---------------------------------------------------------------- a gray army blanket
x, y, w, h, mw, mh = grid("wool"); f = lambda *a, **k: F("wool", *a, **k); photo = tiled(picture("Fabric043", "Color", size=(760, 760)), h, w, 3); bump = tiled(picture("Fabric043", "Displacement", "L", (760, 760))[..., 0], h, w, 3); bump = (bump - bump.mean()) / (bump.std() + 1e-6); lum = photo.mean(-1, keepdims=True); c = mix(lum / lum.mean(), photo / photo.mean((0, 1)), .8) * V(.405, .395, .360) * (1 + .10 * f(3, 2, 40, 5))[..., None]; u = np.minimum(x, mw - x)
for lo, hi, col in ((.17, .235, V(.660, .630, .560)), (.255, .27, V(.660, .630, .560)), (.135, .15, V(.660, .630, .560))): on = smooth(lo - .003, lo + .003, u + .0015 * f(60, 90, 41, 2)) * smooth(hi + .003, hi - .003, u + .0015 * f(60, 90, 42, 2)); c = mix(c, col * (lum / lum.mean()) ** .7, (on * .85)[..., None])
dirt = smooth(.0, 1.0, f(5, 4, 43, 5)); c = mix(c, c * V(.66, .58, .48), (dirt * .7)[..., None]); edge = np.minimum(np.minimum(x, mw - x), np.minimum(y, mh - y)); loops = smooth(.012, .009, edge) * (.55 + .45 * np.sin((x + y) / .011 * 2 * np.pi)); c = mix(c, V(.30, .285, .25), (loops * .7)[..., None]); lay("wool", c, .0006 * bump + .0011 * f(40, 28, 44, 3) + .001 * loops, .97, np.clip(1 + .10 * bump, .6, 1))

# ---------------------------------------------------------------- firewood: bark, birch bark, fresh and gray split wood, cut ends. u runs along the piece
x, y, w, h, mw, mh = grid("spruce"); f = lambda *a, **k: F("spruce", *a, **k); size = (round(.60 / mw * w), round(.60 / mw * w)); col = np.rot90(picture("Bark012", "Color", size=size)); db = np.rot90(picture("Bark012", "Displacement", "L", size)[..., 0]); col, db = tiled(col, h, w, 5), tiled(db, h, w, 5); db = np.clip(.5 + (db - db.mean()) / (4.2 * db.std()), 0, 1); lum = col.mean(-1, keepdims=True); c = mix(lum / lum.mean(), col / col.mean((0, 1)), .75) * V(.375, .325, .272) * (.52 + .92 * db[..., None]) * (1 + .20 * f(6, 4, 50))[..., None]; lichen = smooth(.6, .95, f(44, 20, 51, 3) + .45 * f(6, 3, 52)) * smooth(.4, .7, db); c = mix(c, V(.42, .43, .35) * (.8 + .4 * db[..., None]), (lichen * .55)[..., None]); lay("spruce", c, .008 * db, .93, hollow(.008 * db, 1000 * mw / w, 1, False))

x, y, w, h, mw, mh = grid("birch"); f = lambda *a, **k: F("birch", *a, **k); c = mix(V(.800, .780, .735), V(.690, .655, .600), np.clip(.45 + .5 * f(5, 3, 60, 5), 0, 1)[..., None]); c = mix(c, V(.720, .560, .455), (smooth(.2, 1.1, f(7, 5, 61)) * .45)[..., None]); g = np.random.default_rng(62); dark, lift = np.zeros((h, w), np.float32), np.zeros((h, w), np.float32)
for i in range(330):                                                                                                                                                    # the short dark lines that run around the trunk
    cx, cy, long, wide = g.uniform(0, mw), g.uniform(0, mh), g.uniform(.008, .055) * (2.2 if i % 17 == 0 else 1), g.uniform(.0010, .0030); dy = np.abs((y - cy + mh / 2) % mh - mh / 2); q = dy / long; b = smooth(1, .3, np.abs(x - cx + .004 * np.sin(y * 40 + i)) / (wide * np.sqrt(np.clip(1 - q * q, .001, 1)))) * (q < 1); dark = np.maximum(dark, b * g.uniform(.45, 1)); lift = np.maximum(lift, b)
for i in range(7): cx, cy, r = g.uniform(.05, mw - .05), g.uniform(0, mh), g.uniform(.018, .042); dy = np.abs((y - cy + mh / 2) % mh - mh / 2); d = np.hypot((x - cx) * 1.5, dy) / r + .22 * f(26, 12, 63 + i, 3); scar = smooth(1.05, .75, d); dark = np.maximum(dark, scar); wing = smooth(.030, .0, np.abs(x - cx - .5 * np.abs(dy)) * 1.4) * smooth(3.2, 1, dy / r); dark = np.maximum(dark, wing * .8 * smooth(-.4, .3, f(40, 20, 71, 3)))   # where branches were, with the dark mustache
crack = smooth(.80, 1.10, f(9, 5, 72, 5) + .25 * f(70, 30, 73, 3)); dark = np.maximum(dark, crack); c = mix(c, V(.125, .110, .098) * (1 + .4 * f(80, 40, 74, 3))[..., None], (dark * .92)[..., None]); peel = np.abs(f(7, 2.2, 75, 4)); pe = np.exp(-(peel / .012) ** 2) * smooth(.1, .7, f(5, 4, 76)); c = mix(c, V(.64, .45, .33), (pe * .8)[..., None]); lay("birch", c, .0009 * f(26, 12, 77, 4) - .0016 * dark + .0010 * smooth(0, .03, f(7, 2.2, 75, 4)), mix(.62, .92, dark), 1 - .45 * dark)

def wood(name, seed, pale, deep, line, cracks, worn):
    x, y, w, h, mw, mh = grid(name); f = lambda *a, **k: F(name, *a, **k); bend = (f(3, 2, seed, 3) * .010 + y); g1 = zoom(field(1, 150, seed + 1, 2, .5, h * 2, 64, False), h * 2, w, False); at = np.clip((bend / mh * .9 + .05) * h * 2, 0, h * 2 - 1).astype(int); fine = g1[at, np.arange(w)[None]]; broad = zoom(field(1, 26, seed + 2, 3, .5, h * 2, 64, False), h * 2, w, False)[at, np.arange(w)[None]]; fib = f(5, 120, seed + 3, 3); c = mix(V(*pale), V(*deep), np.clip(.45 + .26 * fine + .30 * broad, 0, 1)[..., None]) * (1 + line * fib)[..., None]
    gap = np.clip(1 - np.abs(f(2.2, 34, seed + 4, 3)) / cracks, 0, 1) * smooth(-.1, .5, f(5, 6, seed + 5, 3)); c = mix(c, V(*deep) * .34, (gap * .8)[..., None]); rays = smooth(.35, 1.0, f(26, 60, seed + 6, 2)); c = mix(c, c * 1.10, (rays * .5)[..., None]); c = mix(c, V(.33, .30, .25), (smooth(.3, 1.2, f(5, 4, seed + 7, 5)) * worn)[..., None]); height = .0011 * fib + .0009 * fine + .0014 * broad - .003 * gap; lay(name, c, height, .84, np.clip(1 - .6 * gap, 0, 1))
wood("split", 100, (.735, .635, .490), (.560, .440, .305), .12, .030, .22); wood("gray", 120, (.520, .490, .440), (.375, .345, .305), .16, .060, .35)
for k, (name, turn, inner, tone) in enumerate((("TreeEnd002", 20, 1.0, (.690, .580, .435)), ("TreeEnd005", 0, .935, (.660, .540, .385)), ("TreeEnd003", 200, 1.0, (.620, .495, .360)), ("TreeEnd004", 90, .930, (.650, .520, .375)))):
    n = 248; rw = R[f"end{k}"][2]; c, rho, th = disc(name, turn, n, 122, inner); heart = rho < .8; lum = c.mean(-1, keepdims=True); c = mix(lum * V(1.10, 1.0, .84), c, .6); c = c * (V(*tone) / c[heart].mean(0)); fl = c.mean(-1); d = fl - blur(fl, 8, wrap=False); q = field(4, 4, 150 + k, 5, .5, n, n, False); c = mix(c, V(.34, .28, .20), (smooth(-.1, 1.4, q + .3 * rho) * .30)[..., None])
    if inner < 1: on = smooth(inner - .006, inner + .006, rho); c = mix(c, V(.215, .150, .110), on[..., None])
    c = c[:, (n - rw) // 2:(n - rw) // 2 + rw]; d = d[:, (n - rw) // 2:(n - rw) // 2 + rw]; lay(f"end{k}", c.astype(np.float32), .0009 * np.clip(d / (2 * d.std() + 1e-6), -2.5, 1), .78)

# ---------------------------------------------------------------- dug up earth
x, y, w, h, mw, mh = grid("earth"); f = lambda *a, **k: F("earth", *a, **k); P = f"{LIB}/polyhaven/textures/farm_soil"; files = [os.path.join(r, n) for r, _, ns in os.walk(P) for n in ns]; pick = lambda *k: next(p for p in files if any(q in os.path.basename(p) for q in k) and p.lower().endswith((".jpg", ".png")) and "thumb" not in p)
c = np.asarray(Image.open(pick("diff", "_col")).convert("RGB").resize((w, h), Image.LANCZOS), np.float32) / 255; d = np.asarray(Image.open(pick("disp", "height")).convert("I").resize((w, h), Image.BICUBIC), np.float32); d = np.clip(.5 + (d - d.mean()) / (4 * d.std() + 1e-6), 0, 1); lum = c.mean(-1, keepdims=True); c = mix(lum / lum.mean(), c / c.mean((0, 1)), .7) * V(.232, .182, .136) * (.66 + .62 * d[..., None]); c = mix(c, V(.310, .252, .188) * (.75 + .4 * d[..., None]), (smooth(-.2, 1.3, f(5, 5, 160, 5)) * .40)[..., None])
g = np.random.default_rng(161); lift = d * .022
for i in range(150):                                                                                                                                                    # gravel and cut roots in it
    cx, cy, r = g.uniform(.02, 1.48), g.uniform(.02, 1.48), g.uniform(.004, .015) ** 1; a = g.uniform(0, 3.1); X, Y = (x - cx) * np.cos(a) + (y - cy) * np.sin(a), -(x - cx) * np.sin(a) + (y - cy) * np.cos(a); q = np.hypot(X / r, Y / (r * g.uniform(.55, .9))); near = q < 1.3
    if i % 6: s = smooth(1.08, .9, q[near]); c[near] = mix(c[near], (V(.40, .385, .36) * g.uniform(.55, 1.15) * (1.15 - .45 * q[near])[..., None]), s[..., None]); lift[near] = np.maximum(lift[near], .012 + r * .8 * np.sqrt(np.clip(1 - q[near] ** 2, 0, 1)))
    else: q = np.abs(Y + .012 * np.sin(X * 50 + i)) / .0024; near = (q < 1.5) & (np.abs(X) < r * 8); s = smooth(1.2, .7, q[near]); c[near] = mix(c[near], V(.46, .335, .215) * g.uniform(.7, 1.1), s[..., None]); lift[near] += s * .003
lay("earth", c, lift, .96, hollow(lift, 1000 * mw / w, 1, False))
wet = c[300:432] * V(.36, .33, .31); lay("deep", wet, lift[300:432] * .7, .72, hollow(lift, 1000 * mw / w, 1, False)[300:432])

# ---------------------------------------------------------------- small things
def big(name, draw, k=4): x, y, w, h, *_ = R[name]; im = Image.new("RGB", (w * k, h * k)); draw(ImageDraw.Draw(im), w * k, h * k); return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255
def flash(d, w, h):
    d.rectangle((0, 0, w, h), fill=(196, 150, 34)); q = lambda *p: [(a * w, b * h) for a, b in p]; d.polygon(q((.5, .07), (.955, .90), (.045, .90)), fill=(26, 24, 22)); d.polygon(q((.5, .175), (.870, .850), (.130, .850)), fill=(204, 160, 40)); d.polygon(q((.545, .300), (.400, .585), (.495, .585), (.425, .800), (.625, .510), (.525, .510), (.610, .345)), fill=(26, 24, 22))
c = big("sign", flash); x, y, w, h, mw, mh = grid("sign"); q = F("sign", 5, 5, 170, 5); edge = np.minimum(np.minimum(x, mw - x), np.minimum(y, mh - y)); chip = smooth(.62, .70, q + .9 * np.exp(-edge / .012) + .12 * F("sign", 40, 40, 171, 2)); c = c * (1 + .10 * F("sign", 3, 3, 172))[..., None]; c = mix(c, V(.30, .165, .09) * (1 + .35 * F("sign", 40, 40, 173, 3))[..., None], chip[..., None]); runs = smooth(.3, 1.1, F("sign", 24, 1.5, 174, 3) + .5 * q); c = mix(c, V(.36, .21, .12), (runs * .35)[..., None]); lay("sign", c, -.0006 * chip, mix(.42, .9, chip), None, chip * .2)
x, y, w, h, mw, mh = grid("cap"); r = np.hypot(x - mw / 2, y - mh / 2) / (mw / 2); g = np.random.default_rng(180); c = mix(V(.640, .085, .045), V(.700, .250, .080), smooth(.45, 1.0, r + .15 * F("cap", 6, 6, 181))[..., None]) * (1 + .12 * F("cap", 30, 30, 182, 3))[..., None]; up = np.zeros((h, w), np.float32)
for i in range(46): a, s = g.uniform(0, 6.3), np.sqrt(g.uniform(0, .92)); k = g.uniform(.0014, .0042) * (1.15 - .5 * s); q = np.hypot(x - mw / 2 - s * mw / 2 * np.cos(a), y - mh / 2 - s * mh / 2 * np.sin(a)) / k + .3 * F("cap", 40, 40, 183, 2); m = smooth(1.1, .8, q); c = mix(c, V(.86, .82, .72), m[..., None]); up = np.maximum(up, m)
lay("cap", c, .0009 * up, mix(.35, .8, up))
x, y, w, h, mw, mh = grid("knit"); row = np.sin(x / .0042 * 2 * np.pi) * .5 + .5; loop = np.sin((y / .0052 + np.abs((x / .0042) % 1 - .5) * 1.1) * 2 * np.pi) * .5 + .5; k = row * (.55 + .45 * loop); c = V(.470, .130, .095) * (.55 + .62 * k)[..., None] * (1 + .12 * F("knit", 4, 4, 190))[..., None]; c = mix(c, V(.24, .19, .14), (smooth(.0, 1.1, F("knit", 5, 5, 191, 5)) * .6)[..., None]); lay("knit", c, .0009 * k, .95, .6 + .4 * k)
x, y, w, h, mw, mh = grid("leather"); q = F("leather", 60, 60, 200, 3); cr = np.clip(1 - np.abs(F("leather", 12, 12, 201, 4)) / .08, 0, 1); c = mix(V(.205, .130, .085), V(.330, .220, .145), np.clip(.4 + .4 * F("leather", 4, 4, 202, 4) + .15 * q, 0, 1)[..., None]) * (1 - .35 * cr)[..., None]; lay("leather", c, .0004 * q - .0006 * cr, .62, 1 - .3 * cr)
x, y, w, h, mw, mh = grid("strip"); q = ((x + y) / .10) % 1; on = smooth(.0, .02, q) * smooth(.52, .50, q); c = mix(V(.800, .790, .760), V(.660, .085, .070), on[..., None]) * (1 + .06 * F("strip", 60, 6, 210, 3))[..., None]; hexa = .5 + .5 * np.sin(x / .0034 * 6.283) * np.sin(y / .0034 * 6.283); c = c * (.94 + .08 * hexa)[..., None]; c = mix(c, V(.34, .27, .19), (smooth(.2, 1.1, F("strip", 14, 3, 211, 5)) * .5)[..., None]); lay("strip", c, .00012 * hexa, .30)
def line(name, period, turns, c0, c1, depth, r, m, seed, fray=0):
    x, y, w, h, mw, mh = grid(name); n = max(1, round(w / period)); p = (np.arange(w)[None] / w * n + np.arange(h)[:, None] / h * turns) % 1; hump = np.sqrt(np.clip(1 - (2 * p - 1) ** 2, 0, 1)); hair = F(name, 300, 9, seed, 2); worn = F(name, 40, 2, seed + 1, 4); c = mix(V(*c0), V(*c1), smooth(-.3, .8, worn)[..., None]) * (.42 + .66 * hump + fray * hair)[..., None]; lay(name, c, depth * hump + depth * .2 * fray * hair, r, .45 + .55 * hump, m, 4, True)
line("rope", 21, 3, (.600, .500, .365), (.445, .355, .250), .0030, .95, 0, 220, .14); line("wire", 9, 3, (.42, .415, .40), (.305, .200, .130), .0014, .55, .7, 224); x, y, w, h, mw, mh = grid("cable"); c = V(.060, .058, .056) * (1 + .30 * F("cable", 90, 2, 226, 4))[..., None]; c = mix(c, V(.20, .165, .125), (smooth(.1, 1.0, F("cable", 40, 2, 227, 4)) * .45)[..., None]); lay("cable", c, None, .62)
x, y, w, h, mw, mh = grid("strap"); rib = .5 + .5 * np.sin((x / .0046 + np.abs(y / mh - .5) * 3) * 6.283); c = mix(V(.720, .345, .095), V(.780, .510, .280), np.clip(.5 + .5 * F("strap", 12, 2, 230, 4), 0, 1)[..., None]) * (.80 + .24 * rib)[..., None]; e = np.abs(y / mh - .5); c = mix(c, V(.10, .09, .085), (smooth(.29, .31, e) * smooth(.37, .35, e) * .85)[..., None]); c = mix(c, V(.25, .19, .135), (smooth(.1, 1.1, F("strap", 30, 2, 231, 5)) * .6)[..., None]); lay("strap", c, .0004 * rib, .85)
LOOK = dict(wax=((.850, .800, .670), .38, 0), porcelain=((.800, .805, .785), .16, 0), iron=((.200, .195, .190), .55, .75), rust=((.330, .175, .095), .88, .1), enamel=((.780, .775, .745), .22, 0), black=((.018, .018, .018), .55, 0), water=((.026, .020, .013), .10, 0), tin=((.560, .555, .535), .38, .85),
            bone=((.770, .725, .620), .60, 0), red=((.470, .080, .058), .46, 0), blue=((.215, .300, .390), .85, 0), glaze=((.330, .165, .080), .20, 0), amber=((.300, .135, .040), .12, 0), paper=((.720, .665, .535), .92, 0), coal=((.040, .037, .035), .90, 0), moss=((.215, .260, .095), .97, 0))
for i, name in enumerate(SWATCH):
    (c0, r, m), q = LOOK[name], F(name, 4, 4, 240 + i, 5); c = np.broadcast_to(V(*c0), (116, 116, 3)) * (1 + (.03 if name in ("water", "black") else .13) * q)[..., None]
    if name in ("porcelain", "enamel", "wax", "bone"): c = mix(c, V(.42, .35, .26), (smooth(.4, 1.3, F(name, 6, 6, 260 + i, 4)) * .45)[..., None])
    if name in ("iron", "tin", "red"): c = mix(c, V(.30, .165, .095), (smooth(.35, .9, F(name, 7, 7, 280 + i, 4)) * .75)[..., None])
    lay(name, c.astype(np.float32), .0004 * F(name, 30, 30, 300 + i, 2) if name in ("rust", "coal", "moss", "wax") else None, r, np.full(c.shape[:2], .45, np.float32) if name == "water" else None, m)

byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); pack = np.concatenate([np.repeat(metal[..., None], 3, -1), 1 - rough[..., None]], -1)
half = lambda a: a.reshape(B // 2, 2, A // 2, 2, -1).mean((1, 3)); n = half(normal); n /= np.linalg.norm(n, axis=-1, keepdims=True)
Image.fromarray(byte(color)).save(f"{OUT}/DH_SPOT_BaseColor.png", compress_level=6); Image.fromarray(byte(n * .5 + .5)).save(f"{OUT}/DH_SPOT_Normal.png", compress_level=6); Image.fromarray(byte(half(pack))).save(f"{OUT}/DH_SPOT_MetallicSmoothness.png", compress_level=6); Image.fromarray(byte(half(np.repeat(cave[..., None], 3, -1)))).save(f"{OUT}/DH_SPOT_Occlusion.png", compress_level=6)
Image.fromarray(byte(half(color))).save(f"{OUT}/sheet.jpg", quality=90); Image.fromarray(byte(n * .5 + .5)).save(f"{OUT}/relief.jpg", quality=85); print("sheet done")
