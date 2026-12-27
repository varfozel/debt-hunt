"""The load of the timber truck, first step: its paint.   python paint_truck.py PROJECT OUT
The sheet of the truck becomes twice as wide: on the left the delivered one, pixel by pixel, on the right three barks (once around the log and all along it), four cut ends and a wire rope."""
import os, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bark import *
PROJECT, OUT = sys.argv[1:3]; A = 2048; L, C = 2.80, 1.162; H, W = 2032, 480; PY, PX = H / L, W / C; ROW, EY, RY, REACH = 496, 1488, 2008, 240
color, normal = np.zeros((A, A, 3), np.float32), np.zeros((A, A, 3), np.float32); normal[..., 2] = 1; rough, metal, cave = np.ones((A, A), np.float32) * .9, np.zeros((A, A), np.float32), np.ones((A, A), np.float32); color[:] = (.25, .20, .16); knots = np.zeros((3, 18, 3))


def lay(x, y, c, n, r, k, m=0, grow=8, round_=False):
    """into the sheet, with some more around it so that the smaller copies do not mix it with its neighbors"""
    h, w = c.shape[:2]; at = np.s_[max(0, y - grow):y + h + grow, max(0, x - grow):x + w + grow]; cut = np.s_[max(0, grow - y):, max(0, grow - x):]
    def wide(a): a = np.broadcast_to(np.asarray(a, np.float32), (h, w) + np.shape(c if np.ndim(a) == 3 else r if np.ndim(a) else 0)[2:]); t = ((0, 0),) * (a.ndim - 2); a = np.pad(a, ((grow, grow), (0, 0)) + t, mode="wrap" if round_ else "edge"); return np.pad(a, ((0, 0), (grow, grow)) + t, mode="edge")[cut]
    for to, a in ((color, c), (normal, n), (rough, r), (cave, k), (metal, m)): p = wide(a); to[at] = p[:to[at].shape[0], :to[at].shape[1]]


def strip(k, tint, share):
    s = 100 * (k + 1); g = np.random.default_rng(s); F = lambda nu, nv, seed, o=4, gain=.5: field(nu, nv, s + seed, o, gain, H, W); size = (W // 2, round(C / 2 * PY))
    col, db = laid(picture("Bark012", "Color", size=size), H, W, s), laid(picture("Bark012", "Displacement", "L", size), H, W, s)[..., 0]; db = np.clip(.5 + (db - db.mean()) / (4.2 * db.std()), 0, 1); y, x = np.mgrid[0:H, 0:W].astype(np.float32); y, x = (y + .5) / PY, (x + .5) / PX; near = np.minimum(y, L - y); round_ = lambda d: (d + C / 2) % C - C / 2
    # where the bark is gone: torn off in long patches, chipped at the saw cuts, and scratched by the claws that loaded it
    b = .70 * F(5, 5, 1) + .32 * F(15, 24, 2, 3); bare = b - np.percentile(b, 100 - share) + .42 * (.5 - db) + .9 * np.exp(-near / .012) * (F(9, 2, 3, 3) > -.1)
    for _ in range(5): x0, y0, long, wide = g.uniform(0, C), g.uniform(.3, 2.5), g.uniform(.18, .5), g.uniform(.004, .009); q = (y - y0) / long; bare = np.maximum(bare, .35 * (1 - np.abs(round_(x - x0 - .05 * q + .006 * np.sin(q * 9))) / (wide * np.clip(1 - q * q, .01, 1))) * (np.abs(q) < 1) - .02)
    gone = smooth(-.035, .035, bare); grain, coarse = F(110, 5, 4, 3), F(30, 3, 5, 3)
    lum = col.mean(-1, keepdims=True); bark = mix(lum / lum.mean(), col / col.mean((0, 1)), .75) * tint; bark = bark * (.50 + .95 * db[..., None]) * (1 + .22 * F(4, 6, 6, 4)[..., None]); bark = mix(bark, bark * np.array([1.12, .96, .84]), smooth(0, 1, F(5, 9, 13, 4))[..., None]); lichen = smooth(.62, .95, F(22, 48, 7, 3) + .5 * F(4, 5, 8, 3) - .15) * smooth(.45, .7, db); bark = mix(bark, np.array([.40, .41, .33]) * (.8 + .4 * db[..., None]), lichen[..., None] * .6)
    thin = np.clip(1 - np.abs(F(70, 2.2, 14, 3)) / .07, 0, 1) * smooth(-.2, .5, F(6, 7, 15, 3)); wood = mix(np.array([.640, .505, .345]), np.array([.520, .430, .330]), np.clip(.45 + .5 * F(4, 5, 9), 0, 1)[..., None]) * (1 + .13 * grain + .10 * coarse + .07 * F(200, 40, 16, 2))[..., None]; wood = mix(wood, wood * np.array([.42, .36, .30]), (thin * .8)[..., None]); wood = mix(wood, np.array([.405, .245, .140]) * (1 + .12 * grain[..., None]), (np.exp(-np.maximum(bare, 0) / .10) * .85 + .45 * smooth(.1, .8, F(9, 9, 10, 4)))[..., None].clip(0, .92))
    c = mix(bark, wood, gone[..., None]); c = mix(c, np.array([.17, .105, .068]), (np.exp(-((bare + .02) / .035) ** 2) * .6)[..., None]); h = mix((db - .5) * .0105, -.0068 + .0005 * grain + .0006 * coarse - .0014 * thin, gone); r = mix(.93, .74, gone)
    for i in range(18):                                                                                                                 # spruces have their branches in whorls; here they are cut off
        w, j = divmod(i, 3); y0, x0, q = .22 + w * .465 + g.uniform(-.03, .03), (j / 3 + g.uniform(-.07, .07) + w * .11) % 1 * C, g.uniform(.0095, .0195); d = np.hypot(round_(x - x0), (y - y0) * .82); knots[k, i] = y0 / L, x0 / C, q; d = d + .0016 * F(40, 90, 11, 2); face = smooth(q + .0012, q - .0012, d); collar = np.exp(-((d - q * 1.22) / (.30 * q)) ** 2)
        c = mix(c, np.array([.155, .110, .080]), (collar * .75)[..., None]); f = np.array([.600, .440, .275]) * (1 - .22 * np.sin(d / .0030 * 2 * np.pi) * smooth(.002, .006, d) - .35 * np.exp(-(d / .0022) ** 2))[..., None]; c = mix(c, f, face[..., None]); h = mix(h + collar * .0042, .0022, face); r = mix(r, .72, face)
    c = c * (1 - .28 * smooth(.55, 1, F(3, 4, 12)) * (1 - gone))[..., None]; a = hollow(h, 1000 / PX, PY / PX); print(f"bark {k}: {gone.mean():.0%} bare, mean color {c.mean((0, 1)).round(3)}")
    lay(8, k * ROW + 8, c.transpose(1, 0, 2), relief(h.T, 1 / PY, 1 / PX, True), r.T, a.T, round_=True)


for k, (tint, share) in enumerate((((.385, .338, .288), 13), ((.350, .305, .258), 7), ((.410, .356, .300), 20))): strip(k, np.array(tint), share)
G = lambda nu, seed, o=4: field(nu, nu, seed, o, .5, 512, 512, False)
for k, (name, turn, inner, tone) in enumerate((("TreeEnd002", 20, 1.0, (.600, .495, .360)), ("TreeEnd005", 0, .935, (.610, .490, .330)), ("TreeEnd003", 200, 1.0, (.560, .430, .300)), ("TreeEnd004", 90, .930, (.585, .455, .315)))):
    c, rho, th = disc(name, turn, 512, REACH, inner); heart = rho < .8; lum = c.mean(-1, keepdims=True); c = mix(lum * np.array([1.10, 1.0, .84]), c, .6); c = c * (np.array(tone) / c[heart].mean(0)); flat = c.mean(-1); f = flat - blur(flat, 12, wrap=False); h = .0009 * np.clip(f / (2 * f[heart].std()), -2.5, 1)
    c = c * (1 + .10 * G(3, 40 + k) - .10 * smooth(.6, 1, rho))[..., None]; c = mix(c, np.array([.30, .24, .17]), (smooth(-.2, 1.3, G(4, 50 + k, 6) + .35 * rho) * .42)[..., None])                                                   # mud and rain
    if inner < 1: q = np.clip((rho - inner) / (1 - inner), 0, 1); skin = mix(np.array([.300, .185, .115]), np.array([.190, .145, .110]), smooth(.1, .6, q)[..., None]) * (1 + .35 * G(70, 60 + k, 2))[..., None]; on = smooth(inner - .004, inner + .004, rho); c = mix(c, skin, on[..., None]); h = h * (1 - on) - on * (.0012 + .0012 * np.abs(G(60, 70 + k, 2))); c = mix(c, np.array([.10, .065, .045]), (np.exp(-((rho - inner) / .006) ** 2) * .7)[..., None])
    s = .19 / REACH; lay(k * 512 + 8, EY + 8, c[8:-8, 8:-8], relief(h, s, s)[8:-8, 8:-8], np.where(rho > inner - .004, .9, .72)[8:-8, 8:-8], np.clip(1 + h / .004, .45, 1)[8:-8, 8:-8]); print(name, "mean color", c[heart].mean(0).round(3))
n = 6; y, x = np.mgrid[0:32, 0:A].astype(np.float32); p = (x / 9.0 + y / 32 * 3) % 1; hump = np.sqrt(np.clip(1 - (2 * p - 1) ** 2, 0, 1)); worn = field(60, 2, 80, 4, .5, 32, A); c = mix(np.array([.40, .395, .385]), np.array([.285, .180, .115]), smooth(-.1, .5, worn)[..., None]) * (.45 + .62 * hump)[..., None]; lay(0, RY, c, relief(hump * .0016, .0016, .0014, True), .52 + .25 * smooth(-.1, .5, worn), .5 + .5 * hump, .75 - .55 * smooth(-.1, .5, worn), 8, True)

old = lambda kind: Image.open(f"{PROJECT}/Assets/Art/Production/Textures/DH_KIT_TRUCK/DH_KIT_TRUCK_{kind}.png").convert("RGBA"); byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); os.makedirs(OUT, exist_ok=True)
for kind, new in (("BaseColor", byte(color)), ("Normal", byte(normal * .5 + .5)), ("MetallicSmoothness", byte(np.stack([metal] * 3 + [1 - rough], -1))), ("Occlusion", byte(np.repeat(cave[..., None], 3, -1)))):
    o = np.asarray(old(kind)); assert o.shape[:2] == (A, A); o = o if kind == "MetallicSmoothness" else o[..., :3]; Image.fromarray(np.concatenate([o, new], 1)).save(f"{OUT}/DH_KIT_TRUCK_LOAD_{kind}.png", compress_level=6)
np.save(f"{OUT}/knots.npy", knots); Image.fromarray(byte(color)).save(f"{OUT}/sheet.jpg", quality=90); Image.fromarray(byte(normal * .5 + .5)).save(f"{OUT}/relief.jpg", quality=90)
