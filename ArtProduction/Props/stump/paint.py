"""The stump beside the camp fire, first step: its shape and its paint, out of numbers.   python paint.py
A trunk with six roots, part of its bark gone, felled with a saw: two cuts and the torn fibers between them. The photos of bark come from the CC0 library.
Writes out/shape.npz (three meshes and the fine surface) and out/paint.npz. Meters, up is z. One sheet: the mantle once around, below it the cut, the torn strip, the inside of the bark."""
import os
import numpy as np
from PIL import Image, ImageDraw
LIB, OUT = os.environ.get("CC0", "library"), os.environ.get("STUMP_OUT", os.path.dirname(os.path.abspath(__file__)) + "/out")        # CC0: the folder with ambientcg/materials/...
BARK, TILES = os.environ.get("STUMP_BARK", "ambientcg/materials/Bark001/Bark001_2K-JPG_"), (2, .66)                                    # the photo, how often it goes around, how high one of them is
WOOD = "ambientcg/materials/TreeEnd005/TreeEnd005_2K-JPG_"                                                                                # the photo of a cut trunk
A = 2048; W, H, Y0 = 2048, 1216, 4; TOP, TX, TY, SPAN = 800, 8, 1236, .50; RW, RH, RX, RY = 640, 96, 824, 1236; IW, IH, IX, IY = 320, 480, 824, 1348
HT, R0, ZA, RA = .665, .21, .27, .25; L1, L2, L3 = HT - ZA, RA * np.pi / 2, .30; S = L1 + L2 + L3                                       # the guide: straight down, a quarter circle, flat along the ground
#          compass, reach, thick at the trunk and at the end, how high it leaves the trunk, how far it bends (degrees)
ROOTS = np.array([[14, .72, .080, .030, .27, 14], [66, .54, .060, .026, .20, -9], [121, .75, .086, .032, .29, 10], [178, .57, .060, .024, .19, 12], [236, .70, .082, .032, .28, -13], [300, .62, .068, .028, .23, -8.]])
CUT, CDIR = .112, 300.0                                                                                                                 # the lower cut lies beyond this line
ROWS = ([0, .031, .12, .22, .31, .39, .45, .51, .57, .63, .70, .78, .87, .97, 1.07], [0, .031, .20, .36, .47, .58, .70, .84, 1.0], [0, .031, .36, .56, .82])
COLS = ([-.80, -.52, -.26, 0, .26, .52, .80], [-.70, -.30, 0, .30, .70], [0])
rng = np.random.default_rng(7)
mix = lambda a, b, t: a + (b - a) * t
rad = np.radians


def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def zoom(a, h, w, wrap=True):
    """resizes softly; wrap: the right edge goes on at the left one"""
    a = np.asarray(a, np.float32); n, m = a.shape; k = 6; a = np.pad(a, ((0, 0), (k, k)), mode="wrap" if wrap else "edge")
    return np.asarray(Image.fromarray(a).resize((w, h), Image.BICUBIC, box=(k, 0, k + m, n)))


def field(nu, nv, seed, octaves=4, gain=.5, h=H, w=W, wrap=True):
    """clouds, nu of them side by side and nv one above the other, about -1 to 1"""
    r = np.random.default_rng(seed); out = np.zeros((h, w), np.float32); amp, total = 1, 0
    for o in range(octaves):
        n, m = int(round(nu * 2 ** o)), int(round(nv * 2 ** o))
        if n > w // 2 or m > h // 2: break
        out += amp * zoom(r.random((max(m, 2), max(n, 2))) * 2 - 1, h, w, wrap); total += amp * amp; amp *= gain
    return out / np.sqrt(total) * 1.25


def blur(a, sx, sy=None, wrap=True):
    sy = sx if sy is None else sy; py, px = int(3 * sy) + 1, 0 if wrap else int(3 * sx) + 1; b = np.pad(a, ((py, py), (px, px)), mode="edge")
    g = np.exp(-2 * np.pi ** 2 * ((np.fft.fftfreq(b.shape[0])[:, None] * sy) ** 2 + (np.fft.rfftfreq(b.shape[1])[None] * sx) ** 2)); b = np.fft.irfft2(np.fft.rfft2(b) * g, b.shape)
    return b[py:py + a.shape[0], px:px + a.shape[1]].astype(np.float32)


def photo(path, u, v, gray=False):
    """bilinear, u and v count tiles, v downwards"""
    im = np.asarray(Image.open(path).convert("L" if gray else "RGB"), np.float32) / 255; im = im[..., None] if gray else im; h, w = im.shape[:2]; x, y = u * w - .5, v * h - .5; i, j = np.floor(x).astype(int), np.floor(y).astype(int); fx, fy = (x - i)[..., None], (y - j)[..., None]; g = lambda a, b: im[a % h, b % w]
    out = (g(j, i) * (1 - fx) + g(j, i + 1) * fx) * (1 - fy) + (g(j + 1, i) * (1 - fx) + g(j + 1, i + 1) * fx) * fy; return out[..., 0].astype(np.float32) if gray else out.astype(np.float32)


# ---------------------------------------------------------------- shape

C = ROOTS[:, 0]; N = len(C); RIGHT = ((np.roll(C, -1) - C) % 360) / 2; LEFT = np.roll(RIGHT, 1)


def guide(s): a = np.clip((s - L1) / RA, 0, np.pi / 2); return R0 + RA * (1 - np.cos(a)) + np.maximum(0, s - L1 - L2), HT - np.minimum(s, L1) - RA * np.sin(a), np.cos(a), np.sin(a)


def sector(c):
    """the root that a column of the sheet belongs to, and where it lies between its neighbors, -1 to 1"""
    c = np.asarray(c, float) % 360; i, x = np.zeros(c.shape, int), np.zeros(c.shape)
    for k in range(N):
        d = (c - C[k] + 180) % 360 - 180; on = (d >= -LEFT[k]) & (d < RIGHT[k]); i[on] = k; x[on] = (d / np.where(d < 0, LEFT[k], RIGHT[k]))[on]
    return i, x


def compass(c, s):
    """where a column of the sheet really runs: the roots bend, and far out the columns crowd on the roots"""
    i, x = sector(c); k = 1 - .64 * smooth(L1 * .9, L1 + L2, s); a = np.abs(x); f = np.where(a < .82, k * a, k * .82 + (1 - k * .82) * (a - .82) / .18)
    return rad(C[i] + np.sign(x) * f * np.where(x < 0, LEFT[i], RIGHT[i]) + ROOTS[i, 5] * smooth(.22, .80, guide(s)[0]) * (1 - smooth(.82, 1, a))), i


def trunk(t, z): q = np.clip(z, -.02, HT); return .203 + .028 * (1 - q / HT) + .035 * np.exp(-np.maximum(q, 0) / .05) + .007 * np.sin(2 * t + .6) + .005 * np.sin(3 * t + 2.1) + .003 * np.sin(5 * t + .4)


def paths(m=10):
    Q = np.zeros((N, m + 1, 4))
    for k, (c, reach, a0, a1, z0, bend) in enumerate(ROOTS): q = np.linspace(0, 1, m + 1); r = .08 + (reach - .08) * q; t = rad(c + bend * smooth(.22, .80, r)); Q[k] = np.c_[r * np.cos(t), r * np.sin(t), z0 * (1 - q) ** 2.1 - .075 * q + .012 * np.sin(q * 7 + k) * q, a0 + (a1 - a0) * q]
    return Q


Q = paths()


def solid(p, t, i, K=.075):
    """distance to the surface, negative inside: the trunk and the three nearest roots, melted together"""
    d = (np.hypot(p[:, 0], p[:, 1]) - trunk(t, p[:, 2])) * .93
    for k in (-1, 0, 1):
        q = Q[(i + k) % N]; best = np.full(len(p), 1e9)
        for m in range(q.shape[1] - 1): a, ab = q[:, m], q[:, m + 1] - q[:, m]; ap = p - a[:, :3]; h = np.clip((ap * ab[:, :3]).sum(1) / (ab[:, :3] ** 2).sum(1), 0, 1); best = np.minimum(best, np.linalg.norm(ap - ab[:, :3] * h[:, None], axis=1) - a[:, 3] - h * ab[:, 3])
        h = np.clip(.5 + .5 * (d - best) / K, 0, 1); d = mix(d, best, h) - K * h * (1 - h)
    return d


def surface(nu=640, nv=400):
    """how far the surface lies above the guide: looked at from outside, straight onto it"""
    c, s = np.meshgrid((np.arange(nu) + .5) / nu * 360, (np.arange(nv) + .5) / nv * S); c, s = c.ravel(), s.ravel(); t, i = compass(c, s); r, z, nr, nz = guide(s); h = np.full(len(c), .19); least = np.maximum(-.32, np.where(nz > .05, (-.14 - z) / np.maximum(nz, .05), -9)); live = np.arange(len(c))
    for _ in range(60):
        R = r[live] + nr[live] * h[live]; p = np.c_[R * np.cos(t[live]), R * np.sin(t[live]), z[live] + nz[live] * h[live]]; d = solid(p, t[live], i[live]); h[live] = np.maximum(h[live] - d * .9, least[live]); live = live[(np.abs(d) > .0006) & (h[live] > least[live])]
        if not len(live): break
    return blur(h.reshape(nv, nu).astype(np.float32), 1.6)


u0 = (np.arange(W) + .5) / W * 360; s0 = (np.arange(H) + .5) / H * S; U, SS = np.meshgrid(u0, s0)
hh = zoom(surface(), H, W); tt, _ = compass(U, SS); gr, gz, nr, nz = guide(SS); RR = gr + nr * hh; P = np.stack([RR * np.cos(tt), RR * np.sin(tt), gz + nz * hh], -1).astype(np.float32)
du, dv = np.roll(P, -1, 1) - np.roll(P, 1, 1), np.gradient(P, axis=0); n = np.cross(dv, du); n /= np.maximum(1e-9, np.linalg.norm(n, axis=-1, keepdims=True)); NN = np.stack([blur(n[..., k], 5) for k in range(3)], -1); NN /= np.linalg.norm(NN, axis=-1, keepdims=True); Z = P[..., 2]
line = lambda x, y: x * np.cos(rad(CDIR)) + y * np.sin(rad(CDIR))
high, low = lambda x, y: .664 + .010 * x - .014 * y, lambda x, y: .633 + .006 * x - .010 * y

# ---------------------------------------------------------------- how the pictures lie on it

def halves(a, n=5):
    """smaller and smaller copies, for the places where one point of the sheet covers many of the picture"""
    a = a if a.ndim == 3 else a[..., None]; out = [a]
    for _ in range(n - 1): a = (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4; out.append(a)
    return out


def pick(L, u, v, lod, round_v):
    """bilinear in the two nearest copies"""
    lod = np.clip(lod, 0, len(L) - 1); out = np.zeros(u.shape + L[0].shape[2:], np.float32)
    for k, a in enumerate(L):
        w_ = 1 - np.abs(lod - k); on = w_ > 0
        if not on.any(): continue
        h, w = a.shape[:2]; x, y = u[on] * w - .5, v[on] * h - .5; i, j = np.floor(x).astype(int), np.floor(y).astype(int); fx, fy = (x - i)[:, None], (y - j)[:, None]; row = (lambda j: j % h) if round_v else (lambda j: np.clip(j, 0, h - 1))
        out[on] += (((a[row(j), i % w] * (1 - fx) + a[row(j), (i + 1) % w] * fx) * (1 - fy) + (a[row(j + 1), i % w] * (1 - fx) + a[row(j + 1), (i + 1) % w] * fx) * fy) * w_[on][:, None]).astype(np.float32)
    return out


def lines():
    """for every point its place around the trunk, in turns, as its own root sees it and as the next one does. Up on the trunk that is the column of the sheet; down where the roots spread it is
    the real way along the surface, so that the bark keeps its size and runs out along the roots. Between two roots both meet: near tells how much of the own one is seen"""
    run = np.cumsum(np.concatenate([np.linalg.norm(np.roll(P, -1, 1) - P, axis=-1)] * 3, 1), 1); way = lambda c: (lambda x: run[:, int(x)] * (1 - x % 1) + run[:, int(x) + 1] * (x % 1))(c / 360 * W - 1.5 + W); own, x = sector(u0); other = (own + np.where(x > 0, 1, -1)) % N; full = smooth(.26, .44, SS)
    def seen(k):
        out = np.empty((H, W), np.float32)
        for r in range(N):
            on = np.nonzero(k == r)[0]; d = (u0[on] - C[r] + 180) % 360 - 180; j = np.round((C[r] + d) / 360 * W - .5 + W).astype(int); arc = (run[:, j - 1] - way(C[r])[:, None]) / (2 * np.pi * R0) * 360; out[:, on] = (C[r] + mix(d, arc, full[:, on])) / 360
        return out
    a, b = seen(own), seen(other); edge = np.empty((H, W), np.float32)
    for r in range(N):
        for side_, far in ((1, C[r] + RIGHT[r]), (-1, C[r] - LEFT[r])): on = np.nonzero((own == r) & (np.sign(x) == side_))[0]; d = (u0[on] - C[r] + 180) % 360 - 180; j = np.round((C[r] + d) / 360 * W - .5 + W).astype(int); edge[:, on] = np.abs(run[:, j - 1] - way(far)[:, None])
    wide = lambda u: np.maximum(1, np.abs((np.roll(u, -1, 1) - np.roll(u, 1, 1) + .5) % 1 - .5) / 2 * W); return a, b, np.clip(.5 + edge / .050, .5, 1), wide(a).clip(1, 24), wide(b).clip(1, 24)


UA, UB, NEAR, WA, WB = lines()
def lies(a, tiles=(1, S), ground=0, share=None):
    """a picture (tiles: how often around, and its height in meters) or a cloud of the sheet, laid on the surface"""
    L = halves(a); own = tiles == (1, S); w = L[0].shape[1]; lod = lambda f: .75 * np.log2(f) if own else np.log2(np.sqrt(f) * tiles[0] * w / W) + ground
    p, q = pick(L, UA * tiles[0], SS / tiles[1], lod(WA), not own), pick(L, UB * tiles[0], SS / tiles[1], lod(WB), not own); out = q + (p - q) * (NEAR if share is None else share)[..., None]; return out[..., 0] if a.ndim == 2 else out


load = lambda kind, gray=False: np.asarray(Image.open(f"{LIB}/{BARK}{kind}.jpg").convert("L" if gray else "RGB"), np.float32) / 255
raw = load("Displacement", True); SHARE = np.clip(.5 + 3.0 * (NEAR - .5) + 1.1 * (lies(raw, TILES, -.4, np.ones_like(NEAR)) - lies(raw, TILES, -.4, np.zeros_like(NEAR))) * (NEAR < .999), 0, 1)                       # where two roots meet, the higher bark wins

# ---------------------------------------------------------------- the mantle

db = lies(raw, TILES, -.4, SHARE); db = np.clip((db - np.quantile(db[:500], .02)) / (np.quantile(db[:500], .98) - np.quantile(db[:500], .02)), 0, 1); soft = blur(db, 6)
def patch(c, w, most): return (w - np.abs((U - c + 180) % 360 - 180)) / most
bare = np.maximum.reduce([patch(245, 50 * (1 - (SS / .47) ** 2.6), 50), patch(72, 28 * (1 - (SS / .26) ** 2.2), 28), patch(152, 13 * (1 - (SS / .10) ** 1.5), 13)]) + .34 * field(9, 6, 11, 5) + .45 * (.5 - soft); gone = smooth(-.02, .02, bare)
chip = np.clip(field(26, 2, 12, 3)[4], 0, 1) * .013 * (1 - gone[4])                                                                     # the rim of the bark is broken
split = np.zeros((H, W), np.float32)
ragged = field(60, 26, 25, 4)
for c, a, b, w in ((33, 0, .33, .014), (174, 0, .26, .009), (324, .03, .45, .011)):
    k = np.random.default_rng(int(c)); q = np.clip((SS - a) / (b - a), 0, 1); wander = np.interp(s0, np.linspace(0, S, 24), np.cumsum(k.normal(0, 1.1, 24)))[:, None]; wander = wander - wander[int(a / S * H)] + 1.1 * ragged; dist = np.abs((U - c - wander + 180) % 360 - 180) * np.pi / 180 * R0
    half = w / 2 * np.where((SS > a) & (SS < b), np.sin(np.pi * np.clip(q, 0 if a else .5, 1)) ** .6 if a else np.cos(q * np.pi / 2) ** .7, 0) * np.clip(1.25 - .9 * db + .5 * ragged, .15, 2); split = np.maximum(split, np.where(half > .0004, 1 - smooth(half * .55, half + .0009, dist), 0))
split *= 1 - gone * .75
rg = field(70, 2.2, 21, 3); check = (1 - smooth(.02, .055, np.abs(rg))) * smooth(.15, .5, field(9, 3, 22, 3)) * gone                    # fine cracks in the bare wood
im = Image.new("L", (W, H), 0); d = ImageDraw.Draw(im); g = np.random.default_rng(5)                                                     # the galleries of the bark beetle: a mother gallery and what her children ate
for c, s, long in ((238, .12, .13), (262, .20, .10), (222, .10, .09), (75, .07, .08)):
    x, y0, y1 = c / 360 * W, s / S * H, (s + long) / S * H; d.line([(x + 2 * np.sin(q * 9), mix(y0, y1, q)) for q in np.linspace(0, 1, 20)], fill=255, width=4)
    for q in np.arange(.04, .97, .030):
        for side in (-1, 1):
            a, l, x_, y_ = side * g.uniform(4, 14), g.uniform(18, 60) * (.5 + .5 * np.sin(np.pi * q)), x, mix(y0, y1, q) + g.uniform(-2, 2); drop = (q - .5) * 40 + g.uniform(-4, 4); pts = [(x_ + side * l * f_, y_ + drop * f_ * f_ + a * .15 * np.sin(f_ * 5)) for f_ in np.linspace(0, 1, 9)]
            for m in range(8): d.line([pts[m], pts[m + 1]], fill=150, width=1 if m < 5 else 2)
eaten = blur(np.asarray(im, np.float32) / 255, .8) * smooth(.04, .12, bare); grain = field(150, 3, 23, 3); coarse = field(26, 2, 24, 3)
north = .5 + .5 * np.cos(rad(U - 150)); moss = smooth(.30, .62, .62 * np.exp(-(np.maximum(Z, 0) / .17) ** 2) + .30 * north + .30 * lies(field(16, 12, 31, 5)) + .22 * np.clip(NN[..., 2], 0, 1) - .22 * db) * (1 - split) * smooth(-.05, .02, Z + .02)
curl = .006 * np.exp(-np.clip(-bare, 0, 9) / .10) * (.4 + .6 * np.clip(field(12, 8, 32, 2) + .4, 0, 1))
height = mix((db - .55) * .015 + curl, -.0155 + .0007 * grain + .0010 * coarse - .004 * check - .0009 * eaten, gone); height = mix(height, -.017, split) + moss * .004 * (.7 + .5 * lies(field(180, 110, 33, 2)))
col = lies(load("Color"), TILES, -.4, SHARE); lum = col.mean(-1, keepdims=True); mean = col.mean((0, 1)); bark = np.clip(mix(lum * np.array([1.06, .98, .90]), col, .55) / mean.mean() * np.array([.290, .262, .228]), 0, 1); bark *= (.66 + .42 * db[..., None]) * (1 + .13 * field(5, 4, 34, 4)[..., None])
gray = np.array([.415, .380, .335]); tan = np.array([.455, .355, .250]); wood = mix(tan, gray, np.clip(.62 + .38 * field(5, 3, 35, 4), 0, 1)[..., None]) * (1 + .10 * grain + .13 * coarse)[..., None]; wood = mix(wood, wood * np.array([.62, .50, .40]), smooth(.25, .8, field(7, 2, 36, 4))[..., None] * .55)
wood = mix(wood, np.array([.30, .185, .115]), (np.exp(-np.clip(bare, 0, 9) / .055) * (.75 + .25 * grain))[..., None].clip(0, 1)); wood = mix(wood, wood * .42, check[..., None] * .9); wood = mix(wood, np.array([.215, .150, .105]), eaten[..., None] * .5)
edge = np.exp(-(bare / .022) ** 2)[..., None]; side = mix(mix(bark, wood, gone[..., None]), np.array([.255, .150, .095]), edge * .55); side = mix(side, np.array([.060, .043, .032]), split[..., None] * .92)
green = np.array([.185, .205, .085]) * (.75 + .45 * lies(field(120, 80, 37, 3)) + .25 * lies(field(14, 10, 38, 3)))[..., None]; side = mix(side, green.clip(.03, 1), moss[..., None] * .88)
side = mix(side, np.array([.155, .120, .085]) * (1 + .3 * lies(field(90, 60, 39, 3)))[..., None], (smooth(.075, -.01, Z + .035 * lies(field(20, 14, 40, 3))) * .8)[..., None])
side *= (1 - .16 * smooth(.45, .62, Z)[..., None] * (1 - gone[..., None])); rough = mix(mix(.94, .82, gone), .97, np.maximum(moss, split))


def hollow(h, px, wrap=True): return np.clip(1 - sum(np.maximum(0, blur(h, s_, wrap=wrap) - h) / d_ for s_, d_ in ((3, .012), (9, .022), (26, .040))), .18, 1)


cave = hollow(height, 1)

# ---------------------------------------------------------------- the cut

q = ((np.arange(TOP) + .5) / TOP - .5) * SPAN; X, Y = np.meshgrid(q, -q); th, rho = np.degrees(np.arctan2(Y, X)) % 360, np.hypot(X, Y); around = lambda a: np.interp(th, u0, a, period=360); F = lambda nu, nv, seed, o=4: field(nu, nv, seed, o, .5, TOP, TOP, False)
rim = np.hypot(P[2, :, 0], P[2, :, 1]); flesh = rim - .0155 + .0012 * field(40, 2, 41, 3)[0]; pith = np.array([-.022, .016]); a_, d_ = np.degrees(np.arctan2(flesh * np.sin(rad(u0)) - pith[1], flesh * np.cos(rad(u0)) - pith[0])) % 360, np.hypot(flesh * np.cos(rad(u0)) - pith[0], flesh * np.sin(rad(u0)) - pith[1]); o = np.argsort(a_)
ang, dist = np.degrees(np.arctan2(Y - pith[1], X - pith[0])) % 360, np.hypot(X - pith[0], Y - pith[1]); G = dist / np.interp(ang, a_[o], d_[o], period=360)                              # 0 at the heart, 1 under the bark
def slice_(turn=40):
    """color and relief of a real cut trunk, stretched to the outline of this one"""
    im = np.asarray(Image.open(f"{LIB}/{WOOD}Opacity.jpg").convert("L"), np.float32) / 255 > .5; ys, xs = np.nonzero(im); cx, cy = xs.mean(), ys.mean(); e = np.pad(im, 1); ys, xs = np.nonzero(im & ~(e[:-2, 1:-1] & e[2:, 1:-1] & e[1:-1, :-2] & e[1:-1, 2:])); a = np.degrees(np.arctan2(cy - ys, xs - cx)) % 360; r = np.hypot(xs - cx, ys - cy)
    edge = np.array([np.median(r[(np.abs((a - k + 180) % 360 - 180) < 4) & (r > .7 * r.max())]) for k in range(360)]); k = np.exp(-np.linspace(-2, 2, 17) ** 2); edge = np.convolve(np.r_[edge[-8:], edge, edge[:8]], k / k.sum(), "valid"); t = (th + turn) % 360; q = np.minimum(rho / around(flesh), 1.02) * .955 * np.interp(t, np.arange(361), np.r_[edge, edge[0]])
    size = im.shape[0]; u, v = (cx + q * np.cos(rad(t))) / size, (cy - q * np.sin(rad(t))) / size; c = photo(f"{LIB}/{WOOD}Color.jpg", u, v); h = c.mean(-1); h = h - blur(h, 14, wrap=False); return c * .45 + .55 * np.stack([blur(c[..., k_], 1.1, wrap=False) for k_ in range(3)], -1), h / max(.02, 2 * h.std())                    # what is dark in the wood lies deeper: cracks, late wood


top, plate = slice_(); lum2 = top.mean(-1, keepdims=True); top = top * (.86 + .14 * smooth(.95, .5, G))[..., None]; top = mix(top, lum2 * np.array([1.02, .97, .90]) * .86, np.clip(.58 + .30 * F(4, 4, 45), .2, .92)[..., None]) * np.array([.86, .83, .80])                            # it has stood in the rain for years
top = mix(top, top * np.array([.72, .74, .78]), (smooth(.55, .8, G) * smooth(.1, .7, F(3, 3, 46)))[..., None] * .5); late = 0
c_, s_ = np.cos(rad(25)), np.sin(rad(25)); across = X * c_ + Y * s_ + .35 * (Y * c_ - X * s_) ** 2; tooth = np.interp(across, np.linspace(-.4, .4, 700), np.convolve(rng.random(704) * 2 - 1, np.ones(5) / 5, "valid")); drag = np.interp(across, np.linspace(-.4, .4, 130), rng.random(130) * 2 - 1)
level = line(X, Y) > CUT; top *= (1 + .05 * tooth + .03 * drag)[..., None]; h2 = .0011 * np.clip(plate, -2.5, 1) + .00030 * tooth + .0003 * drag + .0009 * F(7, 7, 47); crack = np.zeros((TOP, TOP), np.float32); deep = np.zeros((TOP, TOP), np.float32)
fray = F(44, 44, 54, 4)
for c, a, b, w in ((33, .02, 1.2, .0100), (150, .05, .80, .0036), (208, .18, 1.2, .0052), (322, .04, 1.2, .0044)):
    bend = c + 4.5 * np.sin(3.1 * G + c) + 1.3 * np.sin(11 * G + 2 * c) + (1.6 * fray + .5 * np.sin(61 * G)) * np.minimum(1, .25 / np.maximum(G, .05)); off = np.abs((ang - bend + 180) % 360 - 180) * np.pi / 180 * dist; half = w / 2 * smooth(a, a + .22, G) * (1 - (b < 1) * smooth(b - .30, b, G)) * (.30 + .70 * G) * (1 + .45 * fray); m = np.where(half > .0002, 1 - smooth(half * .5, half + .0008, off), 0); crack = np.maximum(crack, m); deep = np.maximum(deep, m * np.minimum(.014, half * 5))
top = mix(top, np.array([.075, .052, .037]), crack[..., None] * .93); fresh = np.zeros((TOP, TOP), np.float32)
g = np.random.default_rng(21)
for i in range(13):                                                                                                                     # somebody split wood on it: thin straight cuts, crowded in the middle
    x, y = g.normal(0, .036, 2) + (.012, .004); a, l, w, old = g.normal(66, 24), g.uniform(.045, .098), g.uniform(.0016, .0030), g.uniform(.45, 1); ux, uy = np.cos(rad(a)), np.sin(rad(a)); al, ac = (X - x) * ux + (Y - y) * uy, -(X - x) * uy + (Y - y) * ux; half = w / 2 * np.clip(1 - np.abs(al / (l / 2)) ** 3, 0, 1) * (1 + .35 * F(70, 70, 70 + i, 3)); m = np.where(half > .0001, 1 - smooth(half * .6, half + .0005, np.abs(ac)), 0) * old
    lip = np.where(np.abs(al) < l / 2, np.exp(-np.maximum(0, ac - half) / .0016) * (ac > 0), 0) * (1 - m) * old; fresh = np.maximum(fresh, lip); deep = np.maximum(deep, .0050 * m); top = mix(mix(top, np.array([.560, .460, .335]), (lip * .38)[..., None]), np.array([.105, .074, .050]), (m * .90)[..., None]); h2 = h2 + .0005 * lip
ring = smooth(-.0006, .0006, rho - around(flesh)) * (1 - around(gone[2])); b_ = np.clip((rho - around(flesh)) / .017, 0, 1); skin = mix(np.array([.265, .170, .110]), np.array([.165, .128, .098]), smooth(.1, .6, b_ + .15 * F(40, 40, 48, 3))[..., None]) * (1 + .25 * F(90, 90, 49, 2))[..., None]; loose = np.exp(-((rho - around(flesh)) / .0011) ** 2) * smooth(-.1, .5, around(field(9, 2, 50, 3)[0])) * (1 - around(gone[2]))
top = mix(top, top * .70, (smooth(.86, 1, G) * .8)[..., None]); top = mix(top, np.array([.105, .077, .053]), (smooth(.0010, .0045, rho - around(flesh)) * around(gone[2]) * .92)[..., None]); top = mix(top, skin, ring[..., None]); top = mix(top, np.array([.06, .042, .03]), (loose * .9)[..., None]); h2 = h2 - deep - .004 * loose - ring * (around(chip) * .6 + .0015 * np.abs(F(70, 70, 51, 2))); top = mix(top, np.array([.165, .180, .090]) * (1 + .4 * F(60, 60, 52, 3))[..., None], (smooth(.30, .65, .75 * G * G + .4 * F(9, 9, 53, 4) - .28 - .5 * (np.cos(rad(ang - 150)) < 0)) * .55)[..., None])
rough2 = mix(.80, .95, np.maximum(crack, ring)); cave2 = np.clip(hollow(h2, 1, False) * (1 - .55 * crack) * (1 - .3 * loose), .15, 1)

# ---------------------------------------------------------------- the torn fibers, front above and back below, and the inside of the bark

f1 = field(150, 1.6, 61, 2, .6, RH, RW, False); f2 = field(36, 1.3, 62, 3, .5, RH, RW, False); gap_ = np.clip(1 - np.abs(field(80, 1.2, 65, 2, .5, RH, RW, False)) / .16, 0, 1); v_ = np.r_[np.linspace(1, 0, 64), np.linspace(1, 0, 32)][:, None]; torn = mix(np.array([.310, .245, .175]), np.array([.580, .485, .360]), np.clip(.5 + .40 * f1 + .28 * f2, 0, 1)[..., None]); torn = mix(torn, torn.mean(-1, keepdims=True) * np.array([1.06, .98, .86]), .4) * (1 - .62 * gap_ * (1 - .4 * v_))[..., None] * (.50 + .50 * smooth(0, .5, v_))[..., None]; h3 = .0010 * f1 + .0012 * f2 - .0016 * gap_
f3 = field(60, 3, 63, 4, .55, IH, IW, False); inner = mix(np.array([.170, .112, .078]), np.array([.290, .205, .145]), np.clip(.5 + .40 * f3 + .2 * field(5, 5, 64, 3, .5, IH, IW, False), 0, 1)[..., None]); h4 = .0006 * f3


def relief(h, mx, my):
    n = np.stack([-(np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * mx), (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * my), np.ones_like(h)], -1); n[0], n[-1], n[:, 0], n[:, -1] = n[1], n[-2], n[:, 1], n[:, -2]; return n / np.linalg.norm(n, axis=-1, keepdims=True)


sheet = np.empty((A, A, 3), np.float32); sheet[:] = (.26, .19, .13); ro = np.full((A, A), .9, np.float32); ca = np.ones((A, A), np.float32); nm = np.zeros((A, A, 3), np.float32); nm[..., 2] = 1; fine = np.zeros((A, A, 3), np.float32); fine[..., 2] = 1
def lay(x, y, c, r, k, m, grow=4):
    h, w = c.shape[:2]; g = grow; e = lambda a: np.pad(a, ((g, g), (g, g)) + ((0, 0),) * (a.ndim - 2), mode="edge"); at = np.s_[max(0, y - g):y + h + g, max(0, x - g):x + w + g]; t = lambda a: e(np.broadcast_to(a, c.shape[:2] + np.shape(a)[2:]).astype(np.float32))[max(0, g - y):, max(0, g - x):]; sheet[at], ro[at], ca[at], nm[at] = t(c), t(r), t(k), t(m)
lay(TX, TY, top, rough2, cave2, relief(h2, SPAN / TOP, SPAN / TOP)); lay(RX, RY, torn, .86, np.clip(.75 + .25 * f1, .4, 1), relief(h3, .00052, .00086)); lay(IX, IY, inner, .9, np.clip(.85 + .15 * f3, .5, 1), relief(h4, .0005, .0005))
sheet[Y0:Y0 + H], ro[Y0:Y0 + H], ca[Y0:Y0 + H] = side, rough, cave; sheet[:Y0], sheet[Y0 + H:Y0 + H + 6] = side[:1], side[-1:]

# ---------------------------------------------------------------- the three meshes

body = P + NN * blur(height, 9)[..., None]; body[..., 2] = np.where(SS < .20, np.minimum(body[..., 2], np.where(line(body[..., 0], body[..., 1]) > CUT, low(body[..., 0], body[..., 1]), high(body[..., 0], body[..., 1])) - blur(np.broadcast_to(chip, (H, W)).copy(), 9)), body[..., 2])


def at(c, s):
    x, y = np.asarray(c) % 360 / 360 * W - .5, np.clip(np.asarray(s) / S * H - .5, 0, H - 1.001); i, j = int(np.floor(x)), int(y); fx, fy = x - i, y - j; g = lambda b, a: body[b, a % W]; return (g(j, i) * (1 - fx) + g(j, i + 1) * fx) * (1 - fy) + (g(min(j + 1, H - 1), i) * (1 - fx) + g(min(j + 1, H - 1), i + 1) * fx) * fy


class Mesh:
    def __init__(m): m.v, m.f, m.uv, m.shell, m.now = [], [], [], [], 0
    def point(m, p): m.v.append(np.asarray(p, float)); return len(m.v) - 1
    def tri(m, ids, uv, want=None):
        a, b, c = (m.v[i] for i in ids); n_ = np.cross(b - a, c - a)
        if len(set(ids)) < 3 or np.linalg.norm(n_) < 1e-9: return
        if want is not None and n_ @ want < 0: ids, uv = ids[::-1], uv[::-1]
        m.f.append(tuple(ids)); m.uv.append([tuple(q) for q in uv]); m.shell.append(m.now)
    def quad(m, ids, uv, want=None):
        a, b, c, d = (m.v[i] for i in ids); k = ((0, 1, 2), (0, 2, 3)) if np.linalg.norm(a - c) <= np.linalg.norm(b - d) else ((0, 1, 3), (1, 2, 3))
        for t in k: m.tri([ids[i] for i in t], [uv[i] for i in t], want)


pix = lambda x, y: (x / A, 1 - y / A); mantle_uv = lambda c, s: pix(c / 360 * W, Y0 + s / S * H); cut_uv = lambda p: pix(TX + (p[0] / SPAN + .5) * TOP, TY + (.5 - p[1] / SPAN) * TOP)


def build(tier):
    m = Mesh(); near = lambda a, b: abs((a - b + 180) % 360 - 180); ends, longs = [], []
    for sign in (-1, 1):                                                                                                               # where the step between the cuts meets the bark
        wide_ = 55.0
        for _ in range(8): r_ = np.interp((CDIR + sign * wide_) % 360, u0, rim, period=360) - .006; wide_ = float(np.degrees(np.arccos(CUT / r_)))
        ends.append((CDIR + sign * wide_) % 360); longs.append(float(np.sqrt(r_ * r_ - CUT * CUT)))
    cols = [(C[k] + x * (RIGHT[k] if x > 0 else LEFT[k])) % 360 for k in range(N) for x in COLS[tier]] + [(C[k] + RIGHT[k]) % 360 for k in range(N)]; gap = (.7, .8, 1.5)[tier]; cols = sorted([c for c in cols if min(near(c, e) for e in ends) > (3, 4, 9)[tier] and near(c, 0) > (2.5, 4, 8)[tier]] + [(e + g) % 360 for e in ends for g in (-gap, gap)] + [0.0])      # a column on the seam: no face runs over the edge of the sheet
    rows = ROWS[tier]; down = [(c - ends[0]) % 360 < (ends[1] - ends[0]) % 360 for c in cols]; idx = np.zeros((len(rows), len(cols)), int)
    for j in range(len(rows) - 1, -1, -1):
        for i, c in enumerate(cols): idx[j, i] = idx[1, i] if j == 0 and down[i] else m.point(at(c, rows[j]))
    for j in range(len(rows) - 1):
        for i, c in enumerate(cols):
            k = (i + 1) % len(cols); c2 = cols[k] if k else 360.0; ids = [idx[j + 1, i], idx[j + 1, k], idx[j, k], idx[j, i]]
            if max(m.v[a][2] for a in ids) < -.045: continue
            v = lambda jj, ii: rows[1] if jj == 0 and down[ii] else rows[jj]; uv = [mantle_uv(c, rows[j + 1]), mantle_uv(c2, rows[j + 1]), mantle_uv(c2, v(j, k)), mantle_uv(c, v(j, i))]; m.quad(ids, uv)
    # the cut: two flat faces
    m.now = 1; start = next(i for i in range(len(cols)) if down[i - 1] and not down[i]); order = [(start + i) % len(cols) for i in range(len(cols))]
    def flat(edge, level):
        """a plane up to the bark, and the bark around it, a little broken off"""
        pts = []
        for p in edge: r = np.hypot(p[0], p[1]); k = min(1 - .003 / r, (np.interp(np.degrees(np.arctan2(p[1], p[0])) % 360, u0, flesh, period=360) + .001) / r); pts.append(np.array([p[0] * k, p[1] * k, level(p[0] * k, p[1] * k)]))
        a, b = [m.point(p) for p in edge], [m.point(p) for p in pts]
        for i in range(len(a) - 1): q_ = [a[i], a[i + 1], b[i + 1], b[i]]; m.quad(q_, [cut_uv(m.v[x]) for x in q_], np.array([0, 0, 1.]))
        ids = [m.point(p) for p in pts]
        def half(a, b):
            if b - a < 2: return
            c = (a + b) // 2; m.tri([ids[a], ids[c], ids[b]], [cut_uv(m.v[ids[x]]) for x in (a, c, b)], np.array([0, 0, 1.])); half(a, c); half(c, b)
        half(0, len(ids) - 1)
    flat([m.v[idx[0, i]].copy() for i in order if not down[i]], high); flat([m.v[idx[1, i]].copy() for i in order if down[i]], low)
    # the fibers that tore when it fell
    m.now = 2; K = (31, 9, 3)[tier]; g = np.random.default_rng(11); e = np.linspace(-1, 1, K); e[1:-1] += g.uniform(-.40, .40, K - 2) * 2 / (K - 1); peak = .001 + g.random(K) ** 2 * (.007 + .019 * np.exp(-((e + .34) / .15) ** 2) + .012 * np.exp(-((e - .47) / .10) ** 2)) * (1 - .6 * np.abs(e) ** 3); peak[0] = peak[-1] = .001; lean = np.r_[0, g.uniform(-.008, .008, K - 2), 0]; a, b = np.array([np.cos(rad(CDIR)), np.sin(rad(CDIR))]), np.array([-np.sin(rad(CDIR)), np.cos(rad(CDIR))]); wob = np.where(np.abs(e) < .99, g.uniform(-.004, .004, K), 0); strip = []
    for x, h_, w_, l_ in zip(e, peak, wob, lean): long = longs[int(x > 0)]; o_, i_, t_ = a * (CUT + w_ + .001) + b * x * long, a * (CUT + w_ - .013) + b * x * long, a * (CUT + w_ - .004 - .25 * h_) + b * (x * long + l_ * h_ / .02); strip.append((m.point([*o_, low(*o_) - .004]), m.point([*t_, high(*t_) + h_]), m.point([*t_, high(*t_) + h_]), m.point([*i_, high(*i_) - .003])))
    for i in range(K - 1):
        x1, x2 = (RX + 2 + (q_ + 1) / 2 * (RW - 4) for q_ in (e[i], e[i + 1])); p, q_ = strip[i], strip[i + 1]; m.quad([p[0], q_[0], q_[1], p[1]], [pix(x1, RY + 62), pix(x2, RY + 62), pix(x2, RY + 2), pix(x1, RY + 2)], np.array([*a, .2])); m.quad([p[3], q_[3], q_[2], p[2]], [pix(x1, RY + 94), pix(x2, RY + 94), pix(x2, RY + 67), pix(x1, RY + 67)], np.array([*-a, .2]))
    # two plates of bark that come off, bark outside and brown inside
    m.now = 3
    for c, wide, s1, s2, look, lift in (((292, -26, .13, .38, 330, .017), (196, 24, .06, .29, 108, .015)) if tier == 0 else ((292, -26, .13, .38, 330, .017),) if tier == 1 else ()):
        nx, ny = (4, 3) if tier == 0 else (2, 1); front, back = {}, {}
        for i in range(nx + 1):
            for j in range(ny + 1):
                x, y = i / nx, j / ny; s = s1 + (s2 - s1) * y + .012 * np.sin(x * 5 + y * 3 + c) + .011 * np.sin(x * 9 + c * 2) * (1 - y); c1 = c + wide * x; p = at(c1, s); r_ = np.array([p[0], p[1], 0]) / np.hypot(p[0], p[1]); off = .001 + .010 * float(smooth(0, .3, x)) + lift * x ** 1.7 * (1 - .45 * abs(y - .35)); front[i, j] = m.point(p + r_ * off - [0, 0, .010 * x]); back[i, j] = m.point(p + r_ * (off - .008) - [0, 0, .010 * x])
        fu, bu = lambda i, j: mantle_uv(look + wide * i / nx, s1 + (s2 - s1) * j / ny), lambda i, j: pix(IX + 6 + (IW - 12) * i / nx, IY + 6 + (IH - 12) * j / ny); out = np.array([np.cos(rad(c + wide / 2)), np.sin(rad(c + wide / 2)), 0]); cell = lambda i, j: ((i, j + 1), (i + 1, j + 1), (i + 1, j), (i, j))
        for i in range(nx):
            for j in range(ny): m.quad([front[k] for k in cell(i, j)], [fu(*k) for k in cell(i, j)], out); m.quad([back[k] for k in cell(i, j)], [bu(*k) for k in cell(i, j)], -out)
        rim_ = [((nx, j), (nx, j + 1)) for j in range(ny)] + [((i, 0), (i + 1, 0)) for i in range(nx)] + [((i, ny), (i + 1, ny)) for i in range(nx)]; mid = sum(m.v[front[k]] for k in front) / len(front); m.now = 4
        for k, l in rim_: p = [m.point(m.v[x]) for x in (front[k], front[l], back[l], back[k])]; m.quad(p, [bu(*k), bu(*l), tuple(np.add(bu(*l), (.004, 0))), tuple(np.add(bu(*k), (.004, 0)))], (m.v[p[0]] + m.v[p[1]]) / 2 - mid)
        m.now = 3
    return m


deep_z = np.where(SS < .20, np.where(line(P[..., 0], P[..., 1]) > CUT, low(P[..., 0], P[..., 1]), high(P[..., 0], P[..., 1])) - chip[None], 9); fine_ = P + NN * height[..., None]; fine_[..., 2] = np.minimum(fine_[..., 2], deep_z); shapes = {}
for tier in range(3):
    m = build(tier); shapes |= {f"v{tier}": np.array(m.v, np.float32), f"f{tier}": np.array(m.f, np.int32), f"uv{tier}": np.array(m.uv, np.float32), f"s{tier}": np.array(m.shell, np.int32)}; v = shapes[f"v{tier}"][np.unique(shapes[f"f{tier}"])]; print(f"tier {tier}: {len(m.f)} triangles {[m.shell.count(k) for k in range(5)]}, from {v.min(0).round(3)} to {v.max(0).round(3)}")
os.makedirs(OUT, exist_ok=True); np.savez(OUT + "/shape.npz", fine=np.stack([zoom(fine_[..., k], 912, 1536) for k in range(3)], -1), **shapes); np.savez(OUT + "/paint.npz", color=sheet, rough=ro, cave=ca, normal=nm)
Image.fromarray((np.clip(sheet, 0, 1) * 255).astype(np.uint8)).save(OUT + "/sheet.jpg", quality=90); print(f"bark gone {gone[:int(.45 / S * H)].mean():.0%} of the trunk, mean color {sheet[Y0:Y0 + H].mean((0, 1)).round(3)}")
