"""The sheet of the axe: ash that hands have polished, red paint on its foot, forged steel with a ground edge.   python paint.py OUT
Photos: CC0 library (ambientcg Wood022, Metal021, Rust003 to 005). Wear, scars, hammer marks, scratches and the maker's mark are computed."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots")]
from PIL import ImageDraw
from coat import *
from sheet import A, B, R, HAFT, HALF, X0, X1, Y0, Y1
from form import plane
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); S = Sheet(A, B, R); bump = lambda x, w: np.exp(-(x / w) ** 2)

# ---- the haft in one long strip: from the foot to the head, below the back of it, above the front
W, H = 2 * R["haft"][2], R["haft"][3]; q, p = np.mgrid[0:H, 0:W].astype(np.float32); y, v = (p + .5) / W * HAFT, (H - q - .5) / H; N = lambda nu, nv, s, o=4, g=.5: clouds(W, H, nu, nv, s, o, g); g = np.random.default_rng(5)
a = part(cc("Wood022"), W, H, .95, 1.9, 200, 900); l = lum(a); l = (l - l.mean()) / l.std(); fine = blur(l, .8, .6, False); c = V(.565, .435, .285) * (1 + .115 * np.clip(fine, -2.6, 2.2) + .05 * N(5, 2, 1))[..., None]; c = mix(c, lum(c)[..., None] * V(1.02, 1.0, .95), .30 * smooth(-.2, 1, N(7, 2, 2))[..., None]); h = .00012 * fine; r = .66 + .05 * N(60, 12, 3, 3)
grip = np.clip(smooth(.045, .11, y) * smooth(.35, .25, y) + .62 * smooth(.41, .47, y) * smooth(.61, .54, y), 0, 1) * (.80 + .30 * N(9, 3, 4)); c = mix(c, c * V(.62, .53, .43), np.clip(grip, 0, 1)[..., None] * .85); r = r - .22 * np.clip(grip, 0, 1); h = h * (1 - .6 * np.clip(grip, 0, 1))
soot = smooth(.560, .640, y + .012 * N(9, 4, 6)); c = mix(c, V(.175, .125, .088) * (1 + .15 * fine)[..., None], (soot * .80)[..., None]); r = mix(r, .55, soot * .6); damp = smooth(.6, 1.5, N(12, 3, 7, 5, .6)); c = mix(c, c * V(.70, .66, .62), damp[..., None] * .7)
for i in range(11):                                                                                                                                     # cracks along the grain
    x0, L, v0 = g.uniform(.02, .60), g.uniform(.03, .10), g.uniform(.08, .92); w = smooth(0, .008, y - x0) * smooth(0, .012, x0 + L - y); line = np.abs((v - v0) * .0525 + .0006 * np.sin(y * 90 + i) + .0009 * N(30, 1, 20 + i, 3)); m = bump(line, .00030 + .0002 * w) * w; c = mix(c, V(.085, .058, .038), (m * .85)[..., None]); h -= .0006 * m
for i in range(34):                                                                                                                                     # dents
    x0, v0, s_ = g.uniform(.01, .60), g.uniform(0, 1), g.uniform(.0012, .0034); d = np.hypot((y - x0) * g.uniform(.5, 1), (v - v0) * .0525); m = smooth(s_, s_ * .2, d); h -= .00045 * m; c = mix(c, c * .72, (m * .6)[..., None])
for i in range(12):                                                                                                                                     # where the haft hit the log instead of the edge
    x0, an, L = g.normal(.598, .017), g.normal(0, .25), g.uniform(.004, .011); u, t = (y - x0) * np.cos(an) + (1 - v) * .0525 * np.sin(an), (1 - v) * .0525 * np.cos(an) - (y - x0) * np.sin(an); m = bump(u, .0007) * smooth(L, L * .5, t); c = mix(c, V(.07, .048, .032), (m * .8)[..., None]); c = mix(c, V(.62, .48, .32), (bump(u - .0016, .0007) * smooth(L, L * .5, t) * .35)[..., None]); h -= .0010 * m
line = .0520 + .0016 * N(3, 5, 8, 3); keep = smooth(line, line - .0012, y) * smooth(-.95, -.55, N(34, 9, 9, 5, .62) - 1.1 * smooth(.010, .002, y) - .55 * smooth(.85, 1., v)); c = mix(c, V(.475, .072, .048) * (1 + .13 * N(12, 5, 10) + .05 * fine)[..., None], (keep * .96)[..., None]); r = mix(r, .50 + .08 * N(20, 6, 11), keep); h = h * (1 - .6 * keep) + .00016 * keep
for i, name in enumerate(("haft", "haft2")): k = np.s_[:, i * W // 2:(i + 1) * W // 2]; S.lay(name, c[k], h[k], r[k], 1 - .45 * soot[k] * smooth(.632, .646, y[k]))

# ---- both cheeks of the head
t_ = np.linspace(0, 1, 60)
def edges(X, Y, st): x_, y_ = plane(np.full(60, float(st)), t_); return np.interp(Y, y_, x_)
st_ = np.linspace(0, 13, 200); (xb, yb), (xt, yt) = plane(st_, 0 * st_), plane(st_, 0 * st_ + 1)
def scale_(w, h, seed): """the black skin of forged iron"""; a = part(cc("Metal021"), w, h, 2.0, 2.0, 173 * seed % 1900, 91 * seed % 1900); l = lum(a); l = (l - l.mean()) / l.std(); c = V(.255, .252, .248) * (1 + .20 * np.clip(l, -2, 2.2) + .10 * clouds(w, h, 7, 6, seed, 4))[..., None]; return c, l
def mark(X, Y, x0, y0, tall):
    """a fir in an oval, pressed into the steel"""
    n = 8; w, h = X.shape[1] * n // 2, X.shape[0] * n // 2; sx, sy = w / (X1 - X0), h / (Y1 - Y0); im = Image.new("L", (w, h)); d = ImageDraw.Draw(im); P = lambda a, b: ((x0 + a * tall - X0) * sx, (Y1 - y0 - b * tall) * sy); d.ellipse([*P(-.42, .56), *P(.42, -.56)], outline=255, width=max(1, int(.055 * tall * sx)))
    for k, (b, a) in enumerate(((.42, .13), (.20, .19), (-.03, .25))): d.polygon([P(0, b), P(a, b - .27), P(-a, b - .27)], fill=255)
    d.rectangle([*P(-.035, -.28), *P(.035, -.40)], fill=255); return np.asarray(im.resize((X.shape[1], X.shape[0]), Image.LANCZOS), np.float32) / 255
for name, seed in (("left", 3), ("right", 8)):
    mx, my, w, hh = S.grid(name); X, Y = X0 + mx, Y0 + my; N = lambda nu, nv, s, o=4, g_=.5: clouds(w, hh, nu, nv, s + seed * 100, o, g_); rnd = np.random.default_rng(seed); c, l = scale_(w, hh, seed); h = .00032 * N(8, 6, 1, 3) + .00006 * l; r = .60 + .07 * N(20, 16, 2); m = np.full((hh, w), .34, np.float32)
    for i in range(46): x0, y0, s_ = rnd.uniform(X0, .07), rnd.uniform(.59, .70), rnd.uniform(.003, .0065); d = np.hypot(X - x0, Y - y0); h -= rnd.uniform(.00006, .00022) * smooth(s_, s_ * .35, d)                                    # blows of the hammer
    far, begin, top, low = edges(X, Y, 13) - X, edges(X, Y, 12) - X, np.interp(X, xt, yt) - Y, Y - np.interp(X, xb, yb)
    ang = .32; along = np.sin(ang) * X + np.cos(ang) * Y; across = np.cos(ang) * X - np.sin(ang) * Y; scr = np.zeros((hh, w), np.float32)
    for f_, s_, am in ((900, 21, .5), (1900, 22, .35), (3300, 23, .3)): k = rnd.normal(size=4096); z = (across * .25 + along) * f_; i0 = np.floor(z).astype(int); scr += am * (k[i0 % 4096] + (k[(i0 + 1) % 4096] - k[i0 % 4096]) * (z - i0)) * (.6 + .5 * N(9, 5, s_))
    old, ho, ro = rusty(w, hh, seed + 1, .82); spots = smooth(.55, 1.15, N(16, 12, 30, 5, .62) + .35 * smooth(.02, -.06, X) + .30 * smooth(.006, 0, np.minimum(top, low)))
    ground = smooth(.020, .052, X + .010 * N(5, 6, 31, 4) + .05 * np.abs((Y - .66) / .05) * .1) * (1 - .65 * smooth(.35, 1.1, N(12, 9, 32, 5, .6))); c = mix(c, V(.43, .425, .412) * (1 + .07 * scr + .06 * N(6, 5, 33))[..., None], (ground * .86)[..., None]); r = mix(r, .535 + .04 * N(12, 9, 34), ground); m = mix(m, .62, ground); h = h * (1 - .7 * ground) + .000012 * scr * ground
    c = mix(c, old, (spots * (1 - .45 * ground))[..., None]); h += ho * spots * .5; r = mix(r, ro, spots); m = m * (1 - spots)
    tea = smooth(.2, 1.2, N(7, 6, 35, 5, .6)) * (1 - .3 * ground); c = mix(c, c * V(1.02, .82, .62), (tea * .55)[..., None])
    worn = bump(np.minimum(top, low), .0011) * smooth(-.7, .4, N(16, 12, 36, 4)); c = mix(c, V(.50, .49, .475), (worn * .65)[..., None]); m = np.maximum(m, worn * .7); r = mix(r, .50, worn * .7)
    bev = smooth(.0004, -.0004, begin + .0003 * N(26, 20, 37, 3)); shine = V(.560, .555, .542) * (1 + .055 * scr + .05 * N(6, 10, 38))[..., None]; frec = smooth(.95, 1.35, N(42, 34, 39, 3, .6)); shine = mix(shine, V(.30, .19, .12), (frec * .75)[..., None]); c = mix(c, shine, bev[..., None]); r = mix(r, .43 + .04 * scr.clip(-1, 1) + .30 * frec, bev); m = mix(m, .88 * (1 - .8 * frec), bev); h = mix(h, .000010 * scr, bev)
    lip = smooth(.0012, .0004, far); c = mix(c, V(.70, .695, .68), (lip * .8)[..., None]); r = mix(r, .36, lip); m = mix(m, .92, lip)
    for i in range(6): y0, s_ = rnd.uniform(.585, .70), rnd.uniform(.0006, .0016); k = smooth(s_, s_ * .3, np.hypot(far, Y - y0)); c = mix(c, V(.10, .08, .07), (k * .9)[..., None]); r = mix(r, .7, k)                          # nicks
    st = mark(X, Y, .0135, .6660, .0200); c = mix(c, V(.080, .062, .050), (st * .80)[..., None]); h -= .00030 * blur(st, .8, .8, False); r = mix(r, .85, st); m = m * (1 - .85 * st)
    gl = bump(X + .055, .020) * (np.maximum(smooth(.006, 0, low), smooth(.004, 0, top))); c = mix(c, V(.055, .042, .034), (gl * .55)[..., None]); S.lay(name, c, h, r, 1 - .35 * st - .25 * gl, m)

# ---- above and below, the poll, both ends of the haft
mx, my, w, hh = S.grid("rim"); N = lambda nu, nv, s, o=4, g_=.5: clouds(w, hh, nu, nv, s, o, g_); c, l = scale_(w, hh, 14); old, ho, ro = rusty(w, hh, 15, .82); k = smooth(.2, 1.0, N(16, 4, 51, 5, .6)); c = mix(c, old, k[..., None]); m = .42 * (1 - k); r = mix(np.full_like(k, .62), ro, k); end = smooth(.150, .205, mx + .01 * N(12, 3, 52)); c = mix(c, V(.45, .445, .43), (end * .8 * (1 - .5 * k))[..., None]); m = mix(m, .8, end * (1 - k)); r = mix(r, .54, end * (1 - k))
gap = np.zeros((hh, w), np.float32)
for row in (.26, .76): d = np.sqrt(((mx - .038) / .0232) ** 2 + ((my / .036 - row) * .072 / .0118) ** 2); gap = np.maximum(gap, smooth(1.35, 1.02, d))
c = mix(c, V(.030, .024, .020), (gap * .9)[..., None]); S.lay("rim", c, ho * k + .0003 * N(30, 5, 53, 3), mix(r, .9, gap), 1 - .6 * gap, m * (1 - gap))
mx, my, w, hh = S.grid("poll"); N = lambda nu, nv, s, o=4, g_=.5: clouds(w, hh, nu, nv, s, o, g_); c, l = scale_(w, hh, 16); old, ho, ro = rusty(w, hh, 17, .82); k = smooth(.3, 1.1, N(6, 4, 61, 5, .6)); c = mix(c, old, k[..., None]); d = np.sqrt(((mx - .031) / .027) ** 2 + ((my - .016) / .0125) ** 2); beat = smooth(1.05, .55, d + .25 * N(6, 4, 62)); c = mix(c, V(.44, .43, .415) * (1 + .1 * N(16, 9, 63))[..., None], (beat * .75)[..., None]); h = .0003 * N(9, 5, 64, 3)
rnd = np.random.default_rng(9)
for i in range(16): z = np.hypot(mx - rnd.uniform(.008, .054), my - rnd.uniform(.006, .026)); s_ = rnd.uniform(.0015, .0035); h -= .0003 * smooth(s_, s_ * .3, z)
S.lay("poll", c, h, mix(.62, .52, beat), None if 0 else 1., mix(.42 * (1 - k), .75, beat))
for name, rx, rz, seed in (("top", .0215, .0104, 71), ("foot", .0225, .0142, 81)):
    mx, my, w, hh = S.grid(name); N = lambda nu, nv, s, o=4, g_=.5: clouds(w, hh, nu, nv, s + seed, o, g_); X, Z = mx - mx.mean(), my - my.mean(); ring = np.hypot(X * .55 + .004, Z + .034); c = V(.50, .375, .235) * (1 + .13 * np.sin(ring * 2 * np.pi / .0021 + 1.1 * N(3, 3, 1)) + .08 * N(26, 20, 2, 3))[..., None]; e = np.sqrt((X / rx) ** 2 + (Z / rz) ** 2); c = mix(c, c * V(.45, .40, .36), (smooth(.75, 1.05, e) * .8)[..., None]); c = mix(c, c * V(.62, .58, .54), smooth(-.2, 1, N(5, 4, 3))[..., None] * .8); r, m, h = np.full((hh, w), .80, np.float32), np.zeros((hh, w), np.float32), .00012 * np.sin(ring * 2 * np.pi / .0021)
    if name == "top": kerf = bump(Z, .0014) * smooth(.0205, .0190, np.abs(X)); c = mix(c, V(.05, .036, .026), (kerf * .9)[..., None]); iron = smooth(.0014, .0010, np.abs(Z + .0002)) * smooth(.0160, .0152, np.abs(X)); c = mix(c, rusty(w, hh, 19, 1.0)[0] * .8 + .10, iron[..., None]); m = iron * .4; r = mix(r, .6, iron); h -= .0006 * kerf * (1 - iron)
    else: keep = smooth(-.35, .1, N(9, 7, 4, 5, .6) - 1.4 * smooth(.55, 1.05, e) + .35); c = mix(c, V(.45, .068, .046), (keep * .9)[..., None]); r = mix(r, .55, keep)
    S.lay(name, c, h, r, 1 - .3 * smooth(.85, 1.1, e), m)
x, yy, w, hh = R["steel"][:4]; S.lay("steel", scale_(w, hh, 18)[0], None, .6, 1., .4); S.save(OUT, "DH_AXE")
