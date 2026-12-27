"""The sheet of the rations.   python paint.py OUT
From the CC0 library (Poly Haven models): skins of the rolls, the onion, the knife and the board. Labels, enamel, glass, stew, tin and linen are painted here. The lettering uses the game's own fonts."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../../spots/parts")]
from PIL import ImageDraw, ImageFont
from coat import *
from sheet import A, B, R, CROP, MODEL
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); S = Sheet(A, B, R, (.14, .11, .08)); bump = lambda x, w: np.exp(-(x / w) ** 2); FONT = os.environ.get("FONTS", (DH_PROJECT + "/Assets/Campaign/Resources/Fonts")) + "/DebtHunt-"
def noise(name): w, h = R[name][2:4]; return w, h, (lambda nu, s, o=4, g=.5, nv=None: clouds(w, h, nu, nv or max(2, int(round(nu * h / w))), s, o, g))


def take(name, tint=1., rough=(0., 1.)):
    x, y, w, h = R[name][:4]; u0, u1, v0, v1 = CROP[name]; f = f"{LIB}/polyhaven/models/{MODEL[name]}/textures/{MODEL[name]}_"; out = []
    for kind in ("diff", "arm", "nor_gl"): im = Image.open(f"{f}{kind}_2k.jpg").convert("RGB"); W, H = im.size; out.append(np.asarray(im.resize((w, h), Image.LANCZOS, box=(u0 * W, (1 - v1) * H, u1 * W, (1 - v0) * H)), np.float32) / 255)
    c, arm, n = out; n = n * 2 - 1; S.lay(name, np.clip(c * tint, 0, 1), None, np.clip(rough[0] + arm[..., 1] * rough[1], .05, 1), arm[..., 0], arm[..., 2]); S.high[y:y + h, x:x + w] = n / np.linalg.norm(n, axis=-1, keepdims=True)
take("bun", V(.80, .66, .52)); take("onion", V(.92, .90, .92)); take("knife", .92); take("board", V(.80, .76, .74), (.12, .88))


def print_(name, items, k=4):
    """lettering, 1 where there is ink. items: (font, size in parts of the height, x, y, text)"""
    w, h = R[name][2:4]; im = Image.new("L", (w * k, h * k)); d = ImageDraw.Draw(im)
    for font, size, x, y, text in items: d.text((x * w * k, y * h * k), text, 255, ImageFont.truetype(FONT + font + ".ttf", int(size * h * k)), anchor="mm")
    return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255
def shape(name, draw, k=4): w, h = R[name][2:4]; im = Image.new("L", (w * k, h * k)); draw(ImageDraw.Draw(im), w * k, h * k); return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255
def aged(name, c, seed, stain=.7):
    """old paper: yellow, rubbed, spotted, torn at the edges"""
    w, h, N = noise(name); q, p = np.mgrid[0:h, 0:w]; e = np.minimum(q, h - 1 - q) / h if name[:5] == "label" else np.minimum(np.minimum(p, w - 1 - p), np.minimum(q, h - 1 - q)) / h; fine = N(90, seed, 2); c = mix(c, lum(c)[..., None] * V(1.10, .98, .74) + .02, .30); c = c * (1 + .05 * fine + .06 * N(6, seed + 1))[..., None]
    rub = smooth(.75, 1.25, N(30, seed + 2, 4, .65) + .9 * smooth(.10, 0, e)); c = mix(c, V(.66, .60, .47) * (1 + .06 * fine)[..., None], (rub * .75)[..., None]); wet = smooth(.35, .75, N(4, seed + 3, 5, .6)); ring = bump(wet - .5, .22); c = mix(c, c * V(.74, .62, .46), np.clip(wet * .42 * stain + ring * .35 * stain, 0, 1)[..., None]); fox = smooth(1.15, 1.5, N(40, seed + 4, 2)); c = mix(c, V(.36, .22, .12), (fox * .45)[..., None]); return np.clip(c, 0, 1), rub
def can(name, seed, ground, band, title, small, sign, size=.205):
    w, h, N = noise(name); q, p = np.mgrid[0:h, 0:w].astype(np.float32); u, v = p / w, q / h; c = np.broadcast_to(ground, (h, w, 3)).copy(); b = smooth(.60, .62, v) * smooth(.90, .88, v); c = mix(c, band, b[..., None]); line = np.maximum(bump(v - .56, .010), bump(v - .94, .010)) + bump(v - .06, .010); c = mix(c, band, np.clip(line, 0, 1)[..., None]); ink = np.zeros((h, w), np.float32); white = np.zeros((h, w), np.float32)
    for x in (.25, .75): ink = np.maximum(ink, print_(name, [("Strong", size, x, .335, title)])); white = np.maximum(white, print_(name, [("Text", .115, x, .755, small)]))
    c = mix(c, V(.13, .095, .075), (ink * .92)[..., None]); c = mix(c, V(.86, .80, .64), (white * .92)[..., None]); c = mix(c, band * .9, (shape(name, sign) * .85)[..., None]); seam = bump(u - .5, .0025); ribs = np.sin(v * 2 * np.pi * 9) * smooth(.12, .2, v) * smooth(.88, .8, v); c, rub = aged(name, c, seed); c = c * (1 + .035 * ribs)[..., None]
    rust, hr, rr = rusty(w, h, seed, 1.0); r_ = smooth(.55, 1.1, N(9, seed + 7, 5, .65) + 1.25 * smooth(.09, 0, np.minimum(v, 1 - v)) - .25); c = mix(c, rust, (r_ * .8)[..., None]); S.lay(name, np.clip(c, 0, 1), .00035 * ribs + .00012 * N(50, seed + 8, 2) - .0003 * seam + hr * r_, .66 + .10 * rub + .12 * r_, 1, 0)
def cow(d, w, h):
    for x in (.0, .5, 1.): d.ellipse([x * w - .036 * w, .20 * h, x * w + .036 * w, .44 * h], outline=255, width=int(.012 * h)); d.line([(x * w - .020 * w, .32 * h), (x * w + .020 * w, .32 * h)], 255, int(.03 * h)); d.line([(x * w, .25 * h), (x * w, .39 * h)], 255, int(.03 * h))
def pea(d, w, h):
    for x in (.0, .5, 1.):
        for o in (-.027, 0, .027): d.ellipse([(x + o) * w - .0125 * w, .27 * h, (x + o) * w + .0125 * w, .27 * h + .025 * w], fill=255)
can("labela", 11, V(.72, .62, .43), V(.42, .10, .075), "Beef stew", "Heat well and serve", cow); can("labelb", 31, V(.70, .68, .52), V(.16, .29, .15), "Green peas", "Rinse before use", pea, .180)

# ---- tin: the rims, the lid with its rings, the stew, the inside
w, h, N = noise("metal"); gray = V(.55, .545, .52); rust, hr, rr = rusty(w, h, 5, 1.0); k = smooth(.45, 1.1, N(24, 41, 5, .65)); S.lay("metal", mix(gray * (1 + .08 * N(60, 42, 2))[..., None], rust, k[..., None]), hr * k, mix(.44, .92, k), 1, .55 * (1 - k))
w, h, N = noise("lid"); q = (np.arange(w) + .5) / w * 2 - 1; X, Y = np.meshgrid(q, -q); r, th = np.hypot(X, Y), np.arctan2(Y, X); rings = sum(bump(r - x, .022) for x in (.86, .74, .62)); k = smooth(.75, 1.3, N(9, 43, 5, .62)); rust, hr, rr = rusty(w, h, 7, .9); smear = smooth(.35, .95, N(5, 44, 5, .6)); c = gray * (1.02 + .05 * N(60, 45, 2) + .04 * np.sin(th * 40 + 9 * r))[..., None]; c = mix(c, V(.34, .165, .075), (smear * .62)[..., None]); S.lay("lid", np.clip(mix(c, rust, (k * .7)[..., None]), 0, 1), .0005 * rings + .0002 * smear, .40 + .22 * smear + .3 * k, 1 - .2 * bump(rings - .5, .4), .55 * (1 - k) * (1 - .8 * smear))
w, h, N = noise("stew"); g = np.random.default_rng(12); c = V(.225, .105, .050) * (1 + .18 * N(9, 51, 4) + .08 * N(40, 52, 2))[..., None]; z = .0012 * N(7, 53, 3); ro = np.full((h, w), .30, np.float32)
for i in range(30): a, d_, s_, sq = g.uniform(0, 6.3), np.sqrt(g.uniform(0, .86)), g.uniform(.07, .17), g.uniform(.55, 1); x0, y0, t = d_ * np.cos(a), d_ * np.sin(a), g.uniform(0, 3.1); u1, v1 = (X - x0) * np.cos(t) + (Y - y0) * np.sin(t), (Y - y0) * np.cos(t) - (X - x0) * np.sin(t); d = (np.abs(u1 / s_) ** 3 + np.abs(v1 / (s_ * sq)) ** 3) ** (1 / 3) + .10 * N(16, 54 + i % 5, 2); m = smooth(1.05, .82, d); col = (V(.300, .150, .085), V(.330, .185, .110), V(.520, .235, .060), V(.500, .385, .200))[int(g.choice(4, p=(.42, .26, .16, .16)))]; c = mix(c, col * (1 + .14 * N(30, 60 + i % 4, 2) + .35 * (1 - d.clip(0, 1)))[..., None], (m * .92)[..., None]); z = np.maximum(z, .0032 * np.sqrt(np.clip(1.05 - d, 0, 1)) * m); ro = mix(ro, .46, m)
fat = smooth(.75, 1.05, N(8, 66, 4)); c = mix(c, V(.560, .440, .280), (fat * .5)[..., None]); S.lay("stew", np.clip(c * mix(1, .55, smooth(.80, 1, r))[..., None], 0, 1), z, ro, 1 - .45 * smooth(.82, 1, r))
w, h, N = noise("inner"); v = 1 - (np.mgrid[0:h, 0:w][0] + .5) / h; c = gray * .80 * (1 + .05 * N(50, 71, 2))[..., None]; m = smooth(.55, .15, v + .18 * N(26, 72, 4)); c = mix(c, V(.235, .110, .055), (m * .9)[..., None]); S.lay("inner", np.clip(c, 0, 1), .0002 * m, .42 + .2 * m, .45 + .55 * v, .55 * (1 - m))
# ---- sardines
w, h, N = noise("top"); q, p = np.mgrid[0:h, 0:w].astype(np.float32); u, v = (p + .5) / w, (q + .5) / h
def fish(d, w, h):
    for y, x in ((.60, .33), (.60, .67), (.79, .5)): L, t = .150 * w, .052 * h; d.ellipse([x * w - L * .8, y * h - t, x * w + L * .62, y * h + t], fill=255); d.polygon([(x * w + L * .50, y * h), (x * w + L, y * h - t * 1.1), (x * w + L * .82, y * h), (x * w + L, y * h + t * 1.1)], fill=255); d.ellipse([x * w - L * .60, y * h - t * .35, x * w - L * .52, y * h + t * .05], fill=0)
c = np.broadcast_to(V(.135, .235, .275), (h, w, 3)).copy(); f = np.sqrt(((u - .5) / .475) ** 4 + ((v - .5) / .455) ** 4); c = mix(c, V(.68, .58, .36), (bump(f - .92, .035))[..., None]); c = mix(c, V(.62, .625, .57), (shape("top", fish) * .92)[..., None]); c = mix(c, V(.76, .68, .48), (print_("top", [("Strong", .205, .5, .285, "Sardines"), ("Text", .085, .5, .925, "In oil")]) * .95)[..., None]); c = c * (1 + .05 * N(70, 81, 2) + .06 * N(5, 82))[..., None]
rust, hr, rr = rusty(w, h, 9, 1.0); k = smooth(.75, 1.2, N(13, 83, 5, .65) + .55 * smooth(.84, 1.02, f)); bare = smooth(.62, .74, N(13, 83, 5, .65) + .55 * smooth(.84, 1.02, f)); g = np.random.default_rng(3); scr = np.zeros((h, w), np.float32)
for i in range(26): x0, y0, a, L = g.uniform(0, w), g.uniform(0, h), g.normal(.3, .5), g.uniform(10, 60); U = (p - x0) * np.cos(a) + (q - y0) * np.sin(a); scr = np.maximum(scr, bump((q - y0) * np.cos(a) - (p - x0) * np.sin(a), .8) * smooth(L, L * .7, np.abs(U)) * g.uniform(.3, 1))
c = mix(c, gray, np.maximum(bare * .8, scr * .7)[..., None]); c = mix(c, rust, k[..., None]); S.lay("top", np.clip(c, 0, 1), hr * k - .0001 * scr + .0004 * bump(f - .80, .03), mix(mix(.40, .45, bare), .92, k), 1, mix(0, .8, np.maximum(bare, scr * .6)) * (1 - k))
w, h, N = noise("side"); v = 1 - (np.mgrid[0:h, 0:w][0] + .5) / h; c = V(.135, .235, .275) * (1 + .07 * N(60, 86, 3))[..., None]; c = mix(c, V(.68, .58, .36), (bump(v - .5, .05) * .8)[..., None]); rust, hr, rr = rusty(w, h, 13, 1.0); k = smooth(.55, 1.05, N(24, 87, 5, .65) + .9 * smooth(.25, 0, np.minimum(v, 1 - v))); c = mix(c, rust, k[..., None]); S.lay("side", np.clip(c, 0, 1), hr * k, mix(.42, .92, k), .6 + .4 * smooth(0, .25, v), 0)
# ---- enamel: white, a blue edge, chips down to the black iron, tea inside
def enamel(name, seed, edge, chips):
    w, h, N = noise(name); q, p = np.mgrid[0:h, 0:w].astype(np.float32); v = 1 - (q + .5) / h; c = V(.735, .725, .685) * (1 + .025 * N(8, seed) + .012 * N(80, seed + 1, 2))[..., None]; blue = edge(p / w, v, N); c = mix(c, V(.060, .105, .235), blue[..., None]); g = np.random.default_rng(seed); chip = np.zeros((h, w), np.float32); halo = np.zeros((h, w), np.float32); mm = R[name][4] / w * 1000
    for i in range(chips): x0, y0 = g.uniform(0, w), h * (g.choice([g.uniform(0, .10), g.uniform(.88, 1), g.uniform(.1, .9)], p=(.42, .33, .25))); s_ = g.uniform(.9, 3.6) / mm; d = np.hypot((p - x0 + w / 2) % w - w / 2, (q - y0) * g.uniform(.8, 1.3)) / s_ + .35 * N(40, seed + 3 + i % 4, 3); chip = np.maximum(chip, smooth(1.02, .88, d)); halo = np.maximum(halo, smooth(1.75, .9, d))
    c = mix(c, V(.44, .285, .165), ((halo - chip).clip(0, 1) * .45)[..., None]); iron = mix(V(.055, .050, .048), V(.235, .115, .060), smooth(-.2, .9, N(26, seed + 8, 4))[..., None]); c = mix(c, iron, chip[..., None]); grime = smooth(.2, 1.2, N(7, seed + 9, 5, .6)); c = mix(c, c * V(.80, .73, .62), (grime * .55)[..., None]); return w, h, N, v, np.clip(c, 0, 1), -.0004 * chip, mix(.20 + .12 * grime, .80, chip), 1 - .25 * bump(halo - .5, .4)
w, h, N, v, c, z, ro, k = enamel("mug", 91, lambda u, v, N: smooth(.900, .925, v + .012 * N(9, 95)), 26); S.lay("mug", c, z, ro, k * (.75 + .25 * smooth(0, .12, v)))
w, h, N, v, c, z, ro, k = enamel("handle", 101, lambda u, v, N: 0 * v + .96, 12); S.lay("handle", c, z, ro, k)
w, h, N, v, c, z, ro, k = enamel("mugin", 111, lambda u, v, N: 0 * v, 0); X, Y = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, -((np.arange(h) + .5) / h * 2 - 1)); r = np.hypot(X, Y); wall = smooth(.64, .66, r); line = bump(r - .72 - .02 * N(6, 113), .035) + .6 * bump(r - .80 - .02 * N(5, 114), .02); c = mix(c, V(.42, .27, .14), np.clip(line * .75 + .30 * smooth(.86, .66, r), 0, .85)[..., None]); c = mix(c, V(.060, .105, .235), (smooth(.955, .975, r))[..., None]); tea = V(.105, .045, .018) * (1 + .3 * smooth(.45, .66, r))[..., None]; c = mix(tea, c, wall[..., None]); S.lay("mugin", np.clip(c, 0, 1), None, mix(.06, ro, wall), mix(.62, .60 + .4 * smooth(.66, 1, r), wall))
# ---- crumb of the bread, cork, steel, glass, both bottle labels, linen
w, h, N = noise("crumb"); c = V(.640, .500, .325) * (1 + .09 * N(7, 121) + .05 * N(50, 122, 2))[..., None]; q, p = np.mgrid[0:h, 0:w]; X_, Y_ = (p + .5) / w * 2 - 1, 1 - (q + .5) / h; e = np.sqrt(X_ ** 2 + Y_ ** 2); hole = np.maximum(smooth(.62, 1.05, N(19, 123, 2)), .8 * smooth(.8, 1.2, N(40, 124, 2))); c = mix(c, c * V(.52, .44, .36), hole[..., None]); c = mix(c, V(.33, .19, .095), np.maximum(smooth(.88, .99, e), smooth(.06, .02, Y_))[..., None]); S.lay("crumb", np.clip(c, 0, 1), -.0016 * hole + .0003 * N(50, 125, 2), .93, 1 - .45 * hole)
w, h, N = noise("cork"); c = V(.520, .385, .245) * (1 + .10 * N(18, 131, 3))[..., None]; k = smooth(.7, 1.1, N(13, 132, 3)); S.lay("cork", mix(c, c * .45, k[..., None]), -.0006 * k, .9, 1 - .3 * k)
w, h, N = noise("steel"); c = V(.50, .495, .48) * (1 + .05 * clouds(w, h, 60, 6, 141, 2) + .06 * N(6, 142))[..., None]; k = smooth(.8, 1.3, N(16, 143, 4, .6)); S.lay("steel", mix(c, V(.24, .15, .10), (k * .7)[..., None]), .00006 * clouds(w, h, 60, 8, 144, 2), .30 + .08 * N(9, 145) + .4 * k, 1, .9 * (1 - .8 * k))
w, h, N = noise("glass"); v = 1 - (np.mgrid[0:h, 0:w][0] + .5) / h; c = V(.030, .058, .034) * (1 + .18 * N(4, 151, 3))[..., None]; c = mix(c, V(.052, .085, .040), (smooth(.55, .85, v) * .6)[..., None]); dust = smooth(.1, 1.3, N(5, 152, 5, .62) + .9 * smooth(.62, .72, v) * smooth(.85, .72, v) + .4 * smooth(.08, 0, v)); drip = smooth(.6, 1.2, clouds(w, h, 22, 5, 153, 3)); c = mix(c, V(.255, .225, .175), (dust * (.17 + .10 * drip))[..., None]); S.lay("glass", c, .0002 * N(5, 154, 2), .055 + .42 * dust * (.6 + .4 * drip), 1, 0)
for name, seed, col, a_, b_ in (("paper", 161, V(.30, .14, .075), "Birch sap", "Pressed in spring"), ("paper2", 181, V(.12, .22, .22), "Cider", "Dry and still")):
    w, h, N = noise(name); q, p = np.mgrid[0:h, 0:w].astype(np.float32); u, v = (p + .5) / w, (q + .5) / h; c = np.broadcast_to(V(.77, .70, .53), (h, w, 3)).copy(); f = np.maximum(np.abs(u - .5) / .5, np.abs(v - .5) / .5); c = mix(c, col, np.maximum(bump(f - .88, .016), bump(f - .82, .008))[..., None]); c = mix(c, col * .8, (print_(name, [("Strong", .185 if len(a_) < 8 else .125, .5, .30, a_), ("Text", .062, .5, .78, b_)]) * .93)[..., None])
    def sign(d, w, h):
        x, y = w * .5, h * .55; d.line([(x, y + .10 * h), (x, y - .09 * h)], 255, int(.014 * w))
        for i in range(4):
            for s_ in (-1, 1): d.line([(x, y + (.07 - .045 * i) * h), (x + s_ * (.115 - .02 * i) * w, y + (.02 - .045 * i) * h)], 255, int(.011 * w))
    c = mix(c, col, (shape(name, sign) * .9)[..., None]); c, rub = aged(name, c, seed, 1.0); S.lay(name, c, .00012 * N(30, seed + 9, 3), .78 + .08 * rub, 1, 0)
w, h, N = noise("cloth"); q, p = np.mgrid[0:h, 0:w].astype(np.float32); weave = np.sin(p * 2 * np.pi / 3.0) * np.sin(q * 2 * np.pi / 3.0); c = V(.430, .395, .325) * (1 + .05 * weave + .06 * clouds(w, h, 90, 6, 191, 3) + .06 * clouds(w, h, 6, 60, 192, 3) + .06 * N(4, 193))[..., None]
for x0, s_ in ((.10, .020), (.145, .007), (.90, .020), (.855, .007)): c = mix(c, V(.30, .085, .070) * (1 + .12 * weave)[..., None], ((np.abs((p + .5) / w - x0) < s_) * .80)[..., None])
st = smooth(.45, 1.0, N(4, 194, 5, .6)); c = mix(c, c * V(.70, .57, .42), (st * .6)[..., None]); S.lay("cloth", np.clip(c, 0, 1), .00022 * weave + .0008 * N(5, 195, 3), .95, 1); S.save(OUT, "DH_RATIONS")
