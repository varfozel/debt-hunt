"""The sheet of the handcart: weathered boards, ash, iron, rope.   python paint.py OUT
Photos: CC0 library (polyhaven old_planks_02, rough_wood, weathered_planks; ambientcg Rust004, TreeEnd002 to 005). Dirt, wear, nails and rope are computed."""
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots")]
from bark import *
from sheet import A, B, R
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); V = lambda *c: np.array(c, np.float32)
color, high = np.zeros((B, A, 3), np.float32), np.zeros((B, A, 3), np.float32); high[..., 2] = 1; rough, metal, cave = np.ones((B, A), np.float32) * .9, np.zeros((B, A), np.float32), np.ones((B, A), np.float32); color[:] = (.24, .20, .16)
photo = lambda name: np.asarray(Image.open(f"{LIB}/polyhaven/textures/{name}/textures/{name}_diff_2k.jpg").convert("RGB"), np.float32) / 255
lum = lambda c: c @ V(.30, .59, .11)


def lay(name, c, h=None, r=.9, k=None, m=0):
    """into the sheet, three pixels beyond its edge. h: heights in meters"""
    x, y, w, hh, mw, mh = R[name]; assert c.shape[:2] == (hh, w), (name, c.shape); h = np.zeros((hh, w), np.float32) if h is None else h; n = relief(h, mw / w, mh / hh, False); k = np.ones((hh, w), np.float32) if k is None else k; at = np.s_[max(0, y - 3):y + hh + 3, max(0, x - 3):x + w + 3]; cut = np.s_[max(0, 3 - y):, max(0, 3 - x):]
    def wide(a): a = np.asarray(a, np.float32); a = np.broadcast_to(a, (hh, w)) if a.ndim < 3 else a; return np.pad(a, ((3, 3), (3, 3)) + ((0, 0),) * (a.ndim - 2), mode="edge")[cut]
    for to, a in ((color, c), (high, n), (rough, r), (cave, k), (metal, m)): p = wide(a); to[at] = p[:to[at].shape[0], :to[at].shape[1]]


def gaps(name, a, n):
    """the dark lines between the boards of a photo whose boards stand upright"""
    c = lum(a).mean(0); c = c - np.convolve(np.pad(c, 60, mode="wrap"), np.ones(121) / 121, "valid"); out = []
    for i in np.argsort(c):
        if all(min(abs(i - j), len(c) - abs(i - j)) > .6 * len(c) / n for j in out): out.append(int(i))
        if len(out) == n: break
    return sorted(out)


def along(a, x0, x1, h, w, start, pull=1.0):
    """a board of a photo laid flat: h pixels across, w along; the photo repeats without a seam"""
    b = np.take(a, np.arange(x0, x1), 1, mode="wrap").transpose(1, 0, 2); n = int(a.shape[0] * h / (x1 - x0) * pull); b = np.stack([np.asarray(Image.fromarray(b[..., i]).resize((n, h), Image.LANCZOS)) for i in range(b.shape[2])], -1); return b[:, (np.arange(w) + start) % n]


def grid(name): x, y, w, h, mw, mh = R[name]; q, p = np.mgrid[0:h, 0:w].astype(np.float32); return (p + .5) / w * mw, (q + .5) / h * mh, w, h, mw, mh
def F(name, nu, nv, seed, o=4, gain=.5): x, y, w, h, *_ = R[name]; return field(nu, nv, seed, o, gain, h, w, False)


def wood(name, a, tint, seed, light=1.0, dirt=.35, wear=.0, gray=.25, deep=.0012, base=None):
    """tint and grime over a board from a photo; heights from its light: cracks are dark"""
    x, y, w, h, mw, mh = grid(name); l = lum(a); fine = l - blur(l, 14, 5, False); c = mix(a, l[..., None] * V(1.02, 1.0, .96), gray) * V(*tint) * light; c = c * (1 + .55 * fine)[..., None]
    c = c * (1 + .10 * F(name, 5, 1, seed, 4))[..., None]; edge = np.minimum(y, mh - y); rub = np.zeros((h, w), np.float32)
    if wear: rub = smooth(-.2, .9, F(name, 7, 1.2, seed + 1, 4) + 1.1 * np.exp(-((y - mh / 2) / (mh * .30)) ** 2) - .35) * wear; c = mix(c, np.clip(c * 1.16 + V(.045, .036, .024), 0, 1), rub[..., None])
    grime = np.clip(smooth(.012, .0, edge + .004 * F(name, 60, 3, seed + 2, 3)) * .85 + smooth(.35, 1.3, F(name, 9, 1.6, seed + 3, 5) + .35 * F(name, 70, 7, seed + 4, 3)) * .8, 0, 1) * dirt; c = mix(c, V(.150, .118, .086) * (1 + .25 * F(name, 90, 9, seed + 5, 3))[..., None], grime[..., None])
    hh = deep * np.clip(fine * 5, -1, .5) + .0004 * F(name, 3, 1, seed + 6, 3); return c, hh, np.clip(.86 - .20 * rub - .35 * fine + .06 * grime, .4, 1), np.clip(1 - np.maximum(0, -fine) * 2.6, .45, 1), rub


def calm(a):
    """the photo without its pale nicks and without its broad stains; fine grain and dark cracks stay"""
    l = lum(a); low = blur(l, 40, 3, False); up_ = np.maximum(0, l - blur(l, 30, 2, False) - .015); wide = blur(up_, 6, 6, False); k = np.clip((l - up_ * .9 - wide * 1.6) / np.maximum(l, .02), .4, 1); c = a * k[..., None]; return c * (.35 * low.mean() / np.maximum(low, .05) + .65)[..., None]


old, raw, dark = photo("old_planks_02"), photo("rough_wood"), photo("weathered_planks"); g1, g2 = gaps("old", old, 7), gaps("dark", dark, 9); print("boards:", g1, g2)
pick = lambda g, i, n=2048: (g[i] + 9, (g[i + 1] if i + 1 < len(g) else g[0] + n) - 9)
for i, (k, light, gray) in enumerate(((0, 1.04, .45), (2, .84, .30), (4, .97, .60), (5, 1.10, .38))): n = f"floor{i}"; _, _, w, h, *_ = grid(n); c, hh, r, k_, rub = wood(n, along(old, *pick(g1, k), h, w, 310 * i), (1.03, .98, .90), 10 + 10 * i, light, .42, .85, gray); lay(n, c, hh, r, k_)
for i, (k, light, gray) in enumerate(((1, .88, .32), (3, 1.10, .50), (6, .80, .25), (0, 1.0, .62))): n = f"side{i}"; _, _, w, h, *_ = grid(n); c, hh, r, k_, rub = wood(n, along(old, *pick(g1, k), h, w, 700 + 410 * i), (1.05, .98, .88), 60 + 10 * i, light, .50, .22, gray); lay(n, c, hh, r, k_)
for n, x0, x1, tint, light, seed, wear in (("beam", 60, 560, (1.05, .96, .86), .78, 100, .1), ("post", 900, 1500, (1.08, .97, .84), .88, 110, .25), ("ash", 1420, 1900, (1.16, 1.0, .80), .98, 120, .5), ("rim", 1500, 1800, (1.08, .97, .84), .82, 130, .2)):
    x, y, w, h, mw, mh = grid(n); a = along(raw, x0, x1, h, w, 137 * seed)
    if n == "ash": a = calm(a)
    c, hh, r, k_, rub = wood(n, a, tint, seed, light, .45, wear, dict(ash=.30, beam=.30).get(n, .22), .0009)
    if n == "ash": hand = smooth(.27, .10, x + .03 * F(n, 20, 2, 125, 3)); c = mix(c, np.clip(c * V(1.22, 1.12, .98) + V(.05, .035, .015), 0, 1), (hand * .8)[..., None]); r = mix(r, .46, hand * .8)                                 # where the hands have held it for years
    if n == "rim":                                                                                                                                       # three sections of .6 m: at the start of each one felloe meets the next; mud climbs up from the tire (v = 1)
        for s in (0, .3, .6): d = np.abs(x - s * mw - .002); c = c * (1 - .75 * np.exp(-(d / .0016) ** 2))[..., None]; hh = hh - .001 * np.exp(-(d / .0016) ** 2)
        m = smooth(.030, .004, y + .012 * F(n, 40, 2, 131, 4)); c = mix(c, V(.265, .205, .145) * (1 + .22 * F(n, 160, 6, 132, 3))[..., None], (m * .85)[..., None]); hh = hh + .0008 * m; r = mix(r, .95, m)
    lay(n, c, hh, r, k_)
rust = picture("Rust004", "Color"); rusth = picture("Rust004", "Displacement", "L")[..., 0]
def iron(name, seed, wear, old_=.55, bare=(.235, .230, .225)):
    x, y, w, h, mw, mh = grid(name); a = rust[(np.arange(h) + 37 * seed)[:, None] % 2048, (np.arange(w) + 11 * seed)[None] % 2048]; q = .8 * F(name, max(3, w / 120), max(1, h / 60), seed, 5, .62) + .45 * F(name, max(4, w / 26), max(2, h / 16), seed + 4, 3); m = np.clip(smooth(old_ + .45, old_ - .55, q), 0, 1); a = mix(a, lum(a)[..., None] * V(1.55, 1.05, .74), .55); c = mix(a * .82, V(*bare) * (1 + .10 * F(name, max(4, w / 30), 6, seed + 1, 3))[..., None], (m * .9)[..., None]); edge = np.minimum(y, mh - y)
    bright = np.clip(wear * (.5 + .8 * F(name, max(4, w / 60), 2, seed + 2, 4)), 0, 1); c = mix(c, V(.46, .45, .43), bright[..., None]); return c, .0005 * (rusth[(np.arange(h) + 37 * seed)[:, None] % 2048, (np.arange(w) + 11 * seed)[None] % 2048] - .5) * (1 - m), np.clip(.92 - .45 * m - .20 * bright, .3, 1), np.clip(m * .75 + bright, 0, .95), x, y, mw, mh
c, hh, r, m, x, y, mw, mh = iron("iron", 200, 0); e = np.exp(-(np.minimum(y, mh - y) / .0035) ** 2); c = mix(c, V(.42, .40, .37), (e * .45 * smooth(-.4, .6, F("iron", 50, 2, 205, 3)))[..., None]); lay("iron", c, hh, r, None, m)
x, y, w, h, mw, mh = grid("tread"); band = np.exp(-((y - mh / 2) / (mh * .26)) ** 4); c, hh, r, m, *_ = iron("tread", 210, band * .8, .45); scr = F("tread", 9, 26, 215, 3) * band; c = c * (1 + .16 * scr)[..., None]; mu = smooth(.25, 1.0, F("tread", 16, 2, 216, 5) + .9 * (1 - band)); c = mix(c, V(.255, .198, .140) * (1 + .25 * F("tread", 150, 6, 217, 3))[..., None], (mu * .85)[..., None]); lay("tread", c, hh + .0012 * mu * (1 + .4 * F("tread", 120, 5, 218, 3)), np.clip(mix(r, .95, mu), .5, 1), None, m * (1 - mu) * .8)
c, hh, r, m, *_ = iron("plate", 220, 0, .35); lay("plate", c, hh, r, None, m)
for i, t in enumerate(("TreeEnd002", "TreeEnd003", "TreeEnd004", "TreeEnd005")):                                                                        # end grain: a piece out of a real trunk beside its heart
    n = f"end{i}"; x, y, w, h, mw, mh = grid(n); a, rho, th = disc(t, 40 * i, 620, 306, .97); a = a[310 - 210:310 - 60, 330:480]; l = lum(a); c = mix(a, l[..., None] * V(1, .97, .92), .45) * V(.55, .525, .49) * (1 + .15 * F(n, 5, 5, 230 + i, 4))[..., None]; crack = np.zeros((h, w), np.float32); g = np.random.default_rng(240 + i)
    for j in range(4): u0, a0 = g.uniform(.1, .9) * mw, g.uniform(-.3, .3); d = np.abs(x - u0 - (y - mh / 2) * a0 - .002 * F(n, 9, 9, 250 + j, 3)); crack = np.maximum(crack, np.exp(-(d / g.uniform(.0005, .0011)) ** 2) * smooth(.0, .02, y - g.uniform(0, .06)) * smooth(.0, .02, g.uniform(.07, .14) - y))
    c = mix(c, V(.13, .10, .075), (np.clip(crack * .9 + .35 * smooth(.2, 1.2, F(n, 6, 6, 260 + i, 4)), 0, 1))[..., None]); lay(n, c, .0005 * (l - blur(l, 4, 4, False)) - .0012 * crack, .9, 1 - .5 * crack)
x, y, w, h, mw, mh = grid("spoke"); c, hh, r, k_, rub = wood("spoke", along(raw, 200, 1100, h, w, 90), (1.10, .98, .83), 270, .90, .35, .3, .12, .0007); m = smooth(.24, .37, x + .05 * F("spoke", 8, 4, 275, 4)); c = mix(c, V(.262, .204, .146) * (1 + .2 * F("spoke", 50, 20, 276, 3))[..., None], (m * .8)[..., None]); gre = smooth(.05, .0, x); c = c * (1 - .5 * gre)[..., None]; lay("spoke", c, hh + .0006 * m, mix(r, .95, m), k_)
x, y, w, h, mw, mh = grid("hub"); a = np.asarray(Image.fromarray((raw[300:900, 100:1700] * 255).astype(np.uint8)).resize((w, h), Image.LANCZOS), np.float32) / 255; c, hh, r, k_, rub = wood("hub", a, (1.02, .94, .84), 280, .78, .3, 0, .12, .0009); crack = np.zeros((h, w), np.float32); g = np.random.default_rng(281)
for j in range(9): d = np.abs(x - g.uniform(0, mw) - .003 * F("hub", 5, 9, 282 + j, 3)); crack = np.maximum(crack, np.exp(-(d / g.uniform(.0005, .0014)) ** 2) * smooth(.0, .03, y - g.uniform(0, .06)) * smooth(.0, .03, g.uniform(.09, .146) - y))
gre = smooth(.030, .0, np.minimum(y, mh - y) + .010 * F("hub", 12, 4, 290, 4)); c = mix(c, V(.060, .050, .042), np.clip(gre * .85 + crack * .9, 0, 1)[..., None]); lay("hub", c, hh - .0014 * crack, mix(r, .42, gre * .8), 1 - .5 * crack)
for n, c0, r0 in (("black", (.040, .036, .033), .45), ("mud", (.250, .194, .138), .97)): x, y, w, h, mw, mh = grid(n); q = F(n, 5, 5, 300, 5); c = np.broadcast_to(V(*c0), (h, w, 3)) * (1 + .25 * q)[..., None]; lay(n, c, .002 * q if n == "mud" else None, r0)
x, y, w, h, mw, mh = grid("rope"); n = round(w / 21); p = (np.arange(w)[None] / w * n + np.arange(h)[:, None] / h * 3) % 1; hump = np.sqrt(np.clip(1 - (2 * p - 1) ** 2, 0, 1)); hair = F("rope", 300, 9, 310, 2); c = mix(V(.560, .465, .335), V(.400, .318, .222), smooth(-.3, .8, F("rope", 40, 2, 311, 4))[..., None]) * (.42 + .66 * hump + .14 * hair)[..., None]; lay("rope", c, .0030 * hump, .95, .45 + .55 * hump)

byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); half = lambda a: a.reshape(B // 2, 2, A // 2, 2, -1).mean((1, 3)); pack = np.concatenate([np.repeat(metal[..., None], 3, -1), 1 - rough[..., None]], -1); high /= np.linalg.norm(high, axis=-1, keepdims=True); N = "DH_CART"
Image.fromarray(byte(color)).save(f"{OUT}/{N}_BaseColor.png", compress_level=6); Image.fromarray(byte(high * .5 + .5)).save(f"{OUT}/{N}_Normal.png", compress_level=6); Image.fromarray(byte(half(pack))).save(f"{OUT}/{N}_MetallicSmoothness.png", compress_level=6); Image.fromarray(byte(half(np.repeat(cave[..., None], 3, -1)))).save(f"{OUT}/{N}_Occlusion.png", compress_level=6); Image.fromarray(byte(half(color))).save(f"{OUT}/sheet.jpg", quality=90); print("sheet done")
