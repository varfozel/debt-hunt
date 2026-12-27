"""The sheet of the scrap metal: old paint over rust, cast iron, zinc, a red hand wheel.   python paint.py OUT NAME
Photos: CC0 library (ambientcg PaintedMetal006, PaintedMetal014, Rust002 to 005; polyhaven rusty_metal_04). Wear, dirt, ribs and threads are computed."""
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots")]
from bark import *
from sheet import A, B, R
OUT, NAME = sys.argv[1:3]; os.makedirs(OUT, exist_ok=True); V = lambda *c: np.array(c, np.float32)
color, high = np.zeros((B, A, 3), np.float32), np.zeros((B, A, 3), np.float32); high[..., 2] = 1; rough, metal, cave = np.ones((B, A), np.float32) * .9, np.zeros((B, A), np.float32), np.ones((B, A), np.float32); color[:] = (.16, .10, .07)
lum = lambda c: c @ V(.30, .59, .11)
def shrink(a, w, h): a = a[..., None] if a.ndim < 3 else a; return np.stack([np.asarray(Image.fromarray(a[..., i]).resize((w, h), Image.LANCZOS)) for i in range(a.shape[2])], -1)
cc = lambda n, kind="Color", mode="RGB": np.asarray(Image.open(f"{LIB}/ambientcg/materials/{n}/{n}_2K-JPG_{kind}.jpg").convert(mode), np.float32) / 255
ph = lambda n: np.asarray(Image.open(f"{LIB}/polyhaven/textures/{n}/textures/{n}_diff_2k.jpg").convert("RGB"), np.float32) / 255


def lay(name, c, h=None, r=.9, k=None, m=0):
    """into the sheet, three pixels beyond its edge. h: heights in meters"""
    x, y, w, hh, mw, mh = R[name]; assert c.shape[:2] == (hh, w), (name, c.shape); h = np.zeros((hh, w), np.float32) if h is None else h; n = relief(h.astype(np.float32), mw / w, mh / hh, False); k = np.ones((hh, w), np.float32) if k is None else k; at = np.s_[max(0, y - 3):y + hh + 3, max(0, x - 3):x + w + 3]; cut = np.s_[max(0, 3 - y):, max(0, 3 - x):]
    def wide(a): a = np.asarray(a, np.float32); a = np.broadcast_to(a, (hh, w)) if a.ndim < 3 else a; return np.pad(a, ((3, 3), (3, 3)) + ((0, 0),) * (a.ndim - 2), mode="edge")[cut]
    for to, a in ((color, c), (high, n), (rough, r), (cave, k), (metal, m)): p = wide(a); to[at] = p[:to[at].shape[0], :to[at].shape[1]]


def grid(name): x, y, w, h, mw, mh = R[name]; q, p = np.mgrid[0:h, 0:w].astype(np.float32); return (p + .5) / w * mw, (q + .5) / h * mh, w, h, mw, mh
def F(name, nu, nv, seed, o=4, gain=.5):
    """clouds; nu, nv: how many over the piece, never finer than three pixels"""
    x, y, w, h, *_ = R[name]; return np.nan_to_num(field(min(nu, w / 6), min(nv, max(1, h / 6)), seed, o, gain, h, w, False))
def piece(a, name, scale, x0=0, y0=0): """a part of a photo, scale: photo pixels for one of the sheet"""; x, y, w, h, *_ = R[name]; b = np.take(np.take(a, np.arange(y0, y0 + int(h * scale)), 0, mode="wrap"), np.arange(x0, x0 + int(w * scale)), 1, mode="wrap"); return shrink(b, w, h)


rusts = {n: cc(n) for n in ("Rust002", "Rust003", "Rust004", "Rust005")}; depth = cc("Rust004", "Displacement", "L")
def rusty(name, seed, tone=1.0):
    """bare rust in three ages: dark scale, brown, a little fresh orange"""
    a = piece(rusts["Rust004"], name, 1.6, 311 * seed, 170 * seed) * 1.15; b = piece(rusts["Rust003"], name, 1.6, 97 * seed, 411 * seed); d = piece(rusts["Rust005"], name, 1.6, 211 * seed, 77 * seed); q, p = F(name, 6, 4, seed, 5, .6), F(name, 9, 6, seed + 1, 5, .65); c = mix(a, b, smooth(-.5, .7, q)[..., None] * .8); c = mix(c, d, smooth(.5, 1.2, p)[..., None] * .7); l = lum(c)[..., None]; c = mix(c, l * V(1.30, 1.0, .80), .38) * tone; h = piece(depth, name, 1.6, 311 * seed, 170 * seed)[..., 0] - .5
    return c * (1 + .12 * F(name, 40, 30, seed + 2, 3))[..., None], .0006 * h, np.clip(.93 - .10 * smooth(.2, 1, -q), .6, 1)


def painted(name, photo, tint, seed, scale, edge=.010, gray=.6, keep=.35):
    """old paint that comes off in flakes; what the photo shows as rust is rust here"""
    a = piece(cc(photo), name, scale, 137 * seed, 59 * seed); disp = piece(cc(photo, "Displacement", "L"), name, scale, 137 * seed, 59 * seed)[..., 0]; x, y, w, h, mw, mh = grid(name); red = smooth(.02, .12, a[..., 0] - np.maximum(a[..., 1], a[..., 2]) * 1.02); e = np.minimum(np.minimum(x, mw - x), np.minimum(y, mh - y)); red = np.maximum(red, smooth(edge, edge * .3, e + .006 * F(name, 24, 20, seed + 3, 4))); red = np.maximum(red, smooth(1.0 + keep, 1.25 + keep, F(name, 34, 28, seed + 4, 4) + .4)); c0, h0, r0 = rusty(name, seed + 5, 1.05)
    l = lum(a); p = mix(a, l[..., None], gray); p = p / max(.05, lum(p).mean()) * V(*tint); p = p * (1 + .14 * F(name, 5, 4, seed + 6, 4))[..., None]; stain = smooth(.1, 1.2, blur(red, 6, 14, False) * 2.2 + .5 * F(name, 14, 5, seed + 7, 4) - .1); p = mix(p, p * V(1.02, .80, .60), (stain * .7)[..., None]); lip = np.clip(blur(red, 1.6, 1.6, False) - red, 0, 1); p = p * (1 + .5 * lip)[..., None]
    scr = np.zeros((h, w), np.float32); g = np.random.default_rng(seed + 8)
    for i in range(26): x0, y0, an, L = g.uniform(0, mw), g.uniform(0, mh), g.normal(.2, .5), g.uniform(.01, .07); u, v = (x - x0) * np.cos(an) + (y - y0) * np.sin(an), -(x - x0) * np.sin(an) + (y - y0) * np.cos(an); scr = np.maximum(scr, np.exp(-(v / .00045) ** 2) * smooth(0, .004, u) * smooth(0, .004, L - u) * g.uniform(.3, 1))
    c = mix(p, c0, red[..., None]); c = mix(c, V(.33, .31, .29), (scr * .7 * (1 - red * .6))[..., None]); dirt = smooth(.3, 1.4, F(name, 7, 6, seed + 9, 5)) * .45; c = mix(c, V(.135, .105, .078), dirt[..., None]); return c, .00035 * (1 - red) + h0 * red + .0002 * (disp - .5) - .0002 * scr, np.clip(mix(.55 + .25 * dirt, r0, red), .3, 1), scr * .5 * (1 - red)


def steel(name, seed, wear=0): x, y, w, h, *_ = R[name]; return np.broadcast_to(V(.48, .47, .45), (h, w, 3)) * (1 + .10 * F(name, 30, 6, seed, 3) + .06 * F(name, 90, 20, seed + 1, 2))[..., None]


c, h, r, m = painted("panel", "PaintedMetal006", (.335, .405, .335), 11, 3.4, .010, .82); lay("panel", c, h, r, None, m)
c, h, r, m = painted("inner", "PaintedMetal014", (.470, .485, .415), 21, 3.0, .012, .8, .1); lay("inner", c, h, r, None, m)
# the wheel with teeth: cast iron, grease in the corners, teeth polished by work long ago
x, y, w, hh, mw, mh = grid("gear"); rr = np.hypot(x - mw / 2, y - mh / 2); an = np.arctan2(y - mh / 2, x - mw / 2); c, h, r = rusty("gear", 31, .95); iron = V(.190, .186, .182) * (1 + .16 * F("gear", 26, 26, 33, 4))[..., None]; q = smooth(-.5, .7, F("gear", 6, 6, 34, 5, .6)); c = mix(c, iron, (q * .75)[..., None]); r = mix(r, .62, q * .8); m = q * .25
work = np.clip(np.exp(-((rr - .083) / .0045) ** 2) * (.55 + .6 * F("gear", 18, 18, 35, 4)), 0, 1); grease = np.clip(np.exp(-((rr - .060) / .0045) ** 2) + np.exp(-((rr - .029) / .004) ** 2), 0, 1) * smooth(-.7, .5, F("gear", 9, 9, 36, 4)); c = mix(c, V(.56, .545, .52), (work * .8)[..., None]); c = mix(c, V(.030, .026, .022), (grease * .7)[..., None]); r = mix(mix(r, .38, work), .42, grease); lay("gear", c, h + .0004 * F("gear", 60, 60, 37, 3) + .0002 * np.sin(rr * 5200) * (rr < .027), r, 1 - .45 * grease, np.clip(m + work * .3, 0, 1) * (1 - grease))
x, y, w, hh, mw, mh = grid("teeth"); c, h, r = rusty("teeth", 41, .75); band = np.clip(np.exp(-((y - mh / 2) / (mh * .32)) ** 4) * (.35 + .6 * F("teeth", 40, 3, 42, 4)), 0, 1); c = mix(c, V(.52, .505, .48), (band * .8)[..., None]); lay("teeth", c, h, mix(r, .40, band), None, band * .5)
a = piece(ph("rusty_metal_04"), "pipe", 1.7, 0, 180); l = lum(a); sheen = smooth(.16, .36, l); c0, h0, r0 = rusty("pipe", 51, 1.1); zinc = V(.500, .510, .495) * (.80 + .35 * (l - l.mean()) / l.std() * .5 + .12 * F("pipe", 30, 8, 52, 4))[..., None]; c = mix(c0, zinc, (sheen * .92)[..., None]); lay("pipe", c, h0 * (1 - sheen) + .0002 * sheen, mix(r0, .52, sheen), None, sheen * .35)
a = piece(ph("rusty_metal_04"), "pipe2", 1.9, 900, 1300); l = lum(a); sheen = smooth(.14, .36, l); c0, h0, r0 = rusty("pipe2", 56, 1.15); zinc = V(.420, .430, .420) * (.85 + .15 * F("pipe2", 60, 6, 57, 4))[..., None]; c = mix(c0, zinc, (sheen * .85)[..., None]); lay("pipe2", c, h0 * (1 - sheen) + .0002 * sheen, mix(r0, .50, sheen), None, sheen * .35)
x, y, w, hh, mw, mh = grid("flange"); rr = np.hypot(x - mw / 2, y - mh / 2); an = np.arctan2(y - mh / 2, x - mw / 2); c, h, r = rusty("flange", 61, 1.2); ring = np.exp(-((rr - .0285) / .0035) ** 4); c = mix(c, V(.30, .285, .27), (ring * .55 * smooth(-.6, .5, F("flange", 9, 9, 62, 4)))[..., None]); holes = np.zeros((hh, w), np.float32)
for k in range(4): d = np.hypot(x - mw / 2 - .0375 * np.cos(np.pi / 4 + k * np.pi / 2), y - mh / 2 - .0375 * np.sin(np.pi / 4 + k * np.pi / 2)); holes = np.maximum(holes, smooth(.0062, .0052, d)); c = mix(c, c * 1.35, (np.exp(-((d - .0068) / .0009) ** 2) * .6)[..., None])
c = mix(c, V(.012, .010, .009), holes[..., None]); lay("flange", c, h + .0008 * ring - .003 * holes, mix(r, .95, holes), 1 - .8 * holes, ring * .4)
x, y, w, hh, mw, mh = grid("angle"); c, h, r = rusty("angle", 71, 1.25); e = np.exp(-(np.minimum(y, mh - y) / .0016) ** 2) * smooth(-.3, .6, F("angle", 26, 2, 72, 4)); c = mix(c, V(.48, .455, .43), (e * .75)[..., None]); lay("angle", c, h, mix(r, .5, e), None, e * .4)
x, y, w, hh, mw, mh = grid("rebar"); c, h, r = rusty("rebar", 81, 1.1); rib = np.clip(np.cos((x + y * .55) / .0068 * 2 * np.pi) * 3 - 1.4, 0, 1); keel = np.exp(-(np.minimum(y, mh - y) / .0012) ** 2); up_ = np.maximum(rib, keel); c = c * (.72 + .55 * up_)[..., None]; c = mix(c, V(.36, .33, .30), (up_ * .30 * smooth(0, 1, F("rebar", 20, 2, 82, 4)))[..., None]); lay("rebar", c, h * .5 + .0011 * up_, r, .55 + .45 * up_, up_ * .15)
x, y, w, hh, mw, mh = grid("spring"); c, h, r = rusty("spring", 91, .95); keep = smooth(.25, -.35, F("spring", 22, 3, 92, 5, .6)); c = mix(c, V(.036, .042, .050) * (1 + .3 * F("spring", 40, 5, 93, 3))[..., None], (keep * .95)[..., None]); lay("spring", c, h * (1 - keep) + .0002 * keep, mix(r, .38, keep), None, 0)
x, y, w, hh, mw, mh = grid("red"); a = piece(cc("PaintedMetal006"), "red", 3.0, 700, 300); off = np.maximum(smooth(.02, .12, a[..., 0] - np.maximum(a[..., 1], a[..., 2])), smooth(.55, .9, F("red", 40, 8, 95, 4))); c0, h0, r0 = rusty("red", 96, .85); c = mix(V(.430, .058, .040) * (1 + .18 * F("red", 18, 5, 97, 4))[..., None], c0, off[..., None]); lay("red", c, .0003 * (1 - off) + h0 * off, mix(.46, r0, off))
x, y, w, hh, mw, mh = grid("hub"); c, h, r = rusty("hub", 101, .8); turned = smooth(-.6, .4, F("hub", 8, 3, 102, 4)); c = mix(c, V(.46, .45, .43) * (1 + .10 * np.sin(y * 9000))[..., None], (turned * .7)[..., None]); lay("hub", c, h + .0001 * np.sin(y * 9000), mix(r, .42, turned), None, turned * .45)
x, y, w, hh, mw, mh = grid("nut"); rr = np.hypot(x - mw / 2, y - mh / 2); c, h, r = rusty("nut", 111, .95); face = smooth(.0215, .0195, rr); c = mix(c, V(.31, .295, .275), (face * .35)[..., None]); hole = smooth(.0125, .0115, rr); ring = np.exp(-((rr - .0135) / .0010) ** 2); c = mix(c * (1 + .5 * ring)[..., None], V(.014, .012, .010), hole[..., None]); lay("nut", c, h + .0006 * face - .004 * hole, r, 1 - .8 * hole, face * .3)
c = steel("steel", 121); lay("steel", mix(c, rusty("steel", 122)[0], .55), None, .55, None, .4); x, y, w, hh, *_ = R["dark"]; lay("dark", np.broadcast_to(V(.020, .015, .012), (hh, w, 3)).copy(), None, .95, .25)
x, y, w, hh, mw, mh = grid("wire"); tw = (x / .011 + y / mh * 1.0) % 1; hump = np.sqrt(np.clip(1 - (2 * tw - 1) ** 2, 0, 1)); q = smooth(-.2, .9, F("wire", 26, 2, 131, 4)); c = mix(V(.400, .388, .365), rusty("wire", 132, 1.3)[0], (q * .55)[..., None]) * (.50 + .55 * hump)[..., None]; lay("wire", c, .0018 * hump, mix(.45, .9, q), .5 + .5 * hump, (1 - q) * .4)

byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); high /= np.linalg.norm(high, axis=-1, keepdims=True); pack = np.concatenate([np.repeat(np.clip(metal, 0, 1)[..., None], 3, -1), 1 - np.clip(rough, 0, 1)[..., None]], -1)
for kind, a in (("BaseColor", color), ("Normal", high * .5 + .5), ("MetallicSmoothness", pack), ("Occlusion", np.repeat(cave[..., None], 3, -1))): Image.fromarray(byte(a)).save(f"{OUT}/{NAME}_{kind}.png", compress_level=6)
Image.fromarray(byte(color)).save(f"{OUT}/sheet.jpg", quality=90); print("sheet done")
