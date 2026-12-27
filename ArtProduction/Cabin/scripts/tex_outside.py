# DH_CABIN_OUTSIDE: what the weather made of the cabin. Standing boards 3.1 m high with their real height painted in:
# brown and dry under the eaves,
# silver in the middle, dark and green at the foot. Painted window trim, shutters, foot beam, stones, a tin patch. 658
# texels = 1 m.
import brushes
from brushes import *
from wood import Boards
from atlas import OUTSIDE as A
S = Sheet("DH_CABIN_OUTSIDE", base=(.13, .12, .10))
PX = 658
R = brushes.R = np.random.default_rng(77)
B = Boards(PX, ["weathered_brown_planks", "old_planks_02", "weathered_planks", "wood_planks_grey"])
wide = sorted(range(len(B.list)), key=lambda i: -B.list[i][2])
print("boards", [(B.list[i][0], B.list[i][2]) for i in wide])
RAMP = [(0., rgb(74, 74, 58)), (.22, rgb(88, 86, 68)), (.62, rgb(116, 111, 99)), (1.3, rgb(139, 134, 124)),
    (2.2, rgb(137, 130, 117)), (2.62, rgb(131, 114, 93)), (3.1, rgb(112, 90, 68))]

def ramp(y):
    k = np.array([a for a, _ in RAMP], np.float32)
    c = np.stack([b for _, b in RAMP])
    return np.stack([np.interp(y, k, c[:, j]) for j in range(3)], -1).astype(np.float32)

MOS = src("Moss002", 1200, .9)
print("moss", MOS["col"].shape)

def moss(d, m, seed, tone=rgb(74, 80, 43)):
    """cushions over whatever is there; m: 0..1 how much of it is covered"""
    # dry tips
    h, w = m.shape
    t = crop(MOS, int(R.integers(0, 900)), int(R.integers(0, 900)), w, h)
    n = noise(h, w, 22, seed, 4)
    k = smooth(level(m - n * .8, -.02, .10))
    c = tint(t["col"], tone, 1.05, .22) * (.55 + .9 * noise(h, w, 60, seed + 1, 3))[..., None]
    c = lerp(c, c * np.array([1.25, 1.02, .72], np.float32), smooth(level(noise(h, w, 34, seed + 2, 3), .55, .75)) * .7)
    hgt = blur(k, 3.) * 5 + k * lum(t["col"]) * 9
    q = dict(col=c, nor=add_normal(t["nor"], slope(hgt.astype(np.float32), 1.), .8), rough=np.full((h, w), .94, np.float32),
        ao=np.clip(t["ao"] * (.55 + .45 * blur(k, 4)), 0, 1), metal=np.zeros((h, w), np.float32))
    rim = smooth(level(blur(k, 5), .02, .4)) * (1 - k)
    d["col"] = d["col"] * (1 - .45 * rim)[..., None]
    return mixd(d, q, k)

def standing(i, w, h, seed, order):
    """one weathered board, h texels = 3.1 m"""
    n, y, bw = B.list[order]
    d = rot(B.cut(order, h, int(R.integers(0, 4000)), fx=R.random() < .5, fy=R.random() < .5))
    d = fit(d, w, h)
    q = d["col"]
    low = blur(lum(q), 120)
    q = q / (low / low.mean())[..., None] ** .6
    l = lum(q)
    top = np.quantile(l, .5) * 1.5
    q = q * np.where(l > top, (top + (l - top) * .25) / np.maximum(l, 1e-4), 1)[..., None]
    Y = 3.1 * (1 - (np.arange(h, dtype=np.float32) + .5) / h)[:, None].repeat(w, 1)
    a, b = noise(h, w, 300, seed, 4, .6, 1.6), noise(h, w, 70, seed + 1, 4, .35, 2.4)
    tone = ramp(Y + (a - .5) * .9 + (b - .5) * .35) * R.uniform(.84,
        1.13) * np.array([1 + R.uniform(-.03, .05), 1, 1 + R.uniform(-.08, .04)], np.float32)
    base = tint(q, np.array([.2, .2, .2], np.float32), 1.05, .30)
    d["col"] = np.clip(base * (tone / .2), 0, 1)
    d["rough"] = np.clip(.80 + (d["rough"] - d["rough"].mean()) * .6 + .05 * (b - .5), .6, .96)
    # rain has carried the dirt down
    run = smooth(level(noise(h, w, 10, seed + 2, 3, 1., 34), .56, .80)) * smooth(level(noise(h, w, 260, seed + 3, 2), .35,
        .7)) * smooth(level(Y, .2, 1.2))
    d["col"] = d["col"] * (1 - .34 * run)[..., None]
    fur = noise(h, w, 2.4, seed + 4, 2, .8, 16)
    d["nor"] = add_normal(d["nor"], slope((fur - .5) * 1.5, 1.), 1.)
    d["col"] = d["col"] * (.90 + .20 * fur)[..., None]
    alg = smooth(level(.50 * noise(h, w, 90, seed + 5, 4) + .16 - Y * .62, -.05, .16))
    alg = alg * (.35 + .65 * smooth(level(noise(h, w, 16, seed + 7, 3, .8, 9), .35, .65)))
    d["col"] = lerp(d["col"], d["col"] * np.array([.70, .78, .54], np.float32), alg * .75)
    splash = smooth(level(.30 * noise(h, w, 40, seed + 6, 4) - (Y - .30), -.06, .12))
    d = dirt(d, .52 * splash, (.046, .038, .025), .93)
    return d, Y

order = [wide[k % len(wide)] for k in (0, 3, 1, 5, 2, 7, 4, 9, 6, 8, 10)]
for i in range(9):
    x, y, w, h = A["out%d" % i]
    d, Y = standing(i, w, h, 400 + 20 * i, order[i])
    row = lambda m: h * (1 - m / 3.1)
    j = lambda s: R.uniform(-s, s)
    d = nails(d, [(w * (.24 + j(.05)), row(m) + j(9), 0, 1) for m in (.44, 1.60, 2.84)]
        + [(w * (.76 + j(.05)), row(m) + j(9), 0, 1) for m in (.45, 1.61, 2.85)][: 3 if i % 4 else 2], 3.1, 1.)
    S.put(edges(d, 5, sides=(1, 1, 0, 0)), x, y, 4)

for i in range(2):
    x, y, w, h = A["obatt%d" % i]
    d, Y = standing(i, w, h, 700 + 20 * i, order[9 + i % 2])
    d = nails(d, [(w / 2 + R.uniform(-3, 3), h * (1 - m / 3.1), 0, 1) for m in (.46, .98, 1.58, 2.2, 2.82)], 3., 1.)
    S.put(edges(d, 4, sides=(1, 1, 0, 0)), x, y, 4)
# --- paint: window trim once white, shutters once blue
# ---------------------------------------------------------------------
UNDER = brushes.UNDER = rgb(150, 141, 120)

def coat(name, color, T, seed, k, nail):
    x, y, w, h = A[name]
    wd = rot(B.cut(order[k], h, int(R.integers(0, 4000))))
    wd = fit(wd, w, h)
    wd["col"] = tint(wd["col"], rgb(124, 115, 101) * R.uniform(.85, 1.1), 1., .4)
    s = FLK if seed % 3 else TIM
    sd = crop(dict(col=s["sd"][..., None], nor=np.zeros((*s["sd"].shape, 3), np.float32)), int(R.integers(0, 700)),
        int(R.integers(0, 700)), w, h)["col"][..., 0]
    Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    n = noise(h, w, 130, seed, 4)
    T = T + (n - .5) * 9 - 5 * smooth(level(Y, .82, 1.02)) * (.4 + n) - 2.5 * smooth(level(Y, .08, 0))
    d, m = paint(wd, sd, T, seed + 1, color * R.uniform(.92, 1.06), .6, .9)
    run = smooth(level(noise(h, w, 9, seed + 2, 3, 1., 26), .58, .82))
    d["col"] = d["col"] * (1 - .28 * run)[..., None]
    d = dirt(d, np.clip(.22 * smooth(level(noise(h, w, 60, seed + 3, 4), .5, .9)) + .45 * smooth(level(Y, .88, 1.)) * n, 0, .7))
    S.put(edges(nails(d, nail(w, h), 3., .9), 5, sides=(1, 1, 0, 0)), x, y, 4)

four = lambda w, h: [(w * .3, 26, 0, 1), (w * .7, 28, 0, 1), (w * .3, h - 40, 0, 1), (w * .72, h - 38, 0, 1)]
for i in range(4):
    coat("trim%d" % i, rgb(176, 170, 153), [5.5, 1.6, 7., 3.][i], 810 + 7 * i, i, four)

for i in range(4):
    coat("shut%d" % i, rgb(88, 100, 97), [4.5, 6.5, 1.8, 5.5][i], 870 + 7 * i, i + 3,
        lambda w, h: [(w * .3, h * .14, 0, 1), (w * .7, h * .145, 0, 1), (w * .3, h * .85, 0, 1), (w * .7, h * .855, 0, 1)])
# --- beam at the foot: wet, dirt from below, moss from above
# ---------------------------------------------------------------------
for i in range(2):
    x, y, w, h = A["foot%d" % i]
    k = wide[i]
    d = fit(B.cut(k, w, int(R.integers(0, 3000)), fy=i == 1), w, h)
    Y = np.linspace(1, 0, h, dtype=np.float32)[:, None].repeat(w, 1)
    n = noise(h, w, 120, 930 + i, 4)
    d["col"] = tint(d["col"], rgb(97, 90, 76), 1.05, .3) * (.8 + .4 * n)[..., None]
    d["rough"] = np.clip(d["rough"] * .4 + .5, .5, .95)
    d = dirt(d, .72 * smooth(level(.55 * noise(h, w, 46, 940 + i, 4) - Y * .9, -.10, .18)), (.045, .036, .024), .94)
    d = moss(edges(d, 6, sides=(0, 0, 1, 1)), np.clip((Y - .62) * 1.5 + (noise(h, w, 170, 950 + i, 3) - .5) * 1.7 + .12, 0, 1),
        960 + i)
    S.put(d, x, y, 4)
# --- stones: earth below, granite, lichen, moss on top
# -------------------------------------------------------------------------------
for i, (name, tone) in enumerate((("rock_pitted_mossy", rgb(122, 120, 112)), ("lichen_rock", rgb(130, 125, 114)))):
    x, y, w, h = A["ston%d" % i]
    d = src(name, 760)
    d = crop(d, int(R.integers(0, 400)), int(R.integers(0, 400)), w, h)
    d["col"] = tint(d["col"], tone, (.85, .42)[i], .45)
    d["metal"] = np.zeros((h, w), np.float32)
    Y = np.linspace(1, 0, h, dtype=np.float32)[:, None].repeat(w, 1)
    d = dirt(d, .85 * smooth(level(.30 * noise(h, w, 60, 970 + i, 4) - (Y - .10), -.06, .10)), (.050, .040, .026), .95)
    d = moss(d, np.clip((Y - .72) * 2.4 + (noise(h, w, 120, 980 + i, 3) - .5) * 1.5, 0, 1), 990 + i)
    S.put(d, x, y, 4)

x, y, w, h = A["mossy"]
d = crop(MOS, 100, 100, w, h)
d = moss(dict(col=np.ones((h, w, 3), np.float32) * np.array((.05, .04, .026), np.float32),
    nor=slope(noise(h, w, 8, 1, 3) * 3, 1.), rough=np.full((h, w), .95, np.float32), ao=np.ones((h, w), np.float32),
    metal=np.zeros((h, w), np.float32)), np.full((h, w), .92, np.float32), 1000)

S.put(d, x, y, 4)
# --- tin sheet nailed over a hole, sawn ends
# ---------------------------------------------------------------------------------------------
x, y, w, h = A["tinpat"]
d = src("rusty_metal_02", 700)
d = crop(d, 200, 100, w, h)
n = noise(h, w, 130, 1010, 5)
r_ = smooth(level(n, .42, .66))
base = tint(d["col"], rgb(112, 116, 114), .8, .2)
rust = tint(d["col"], rgb(104, 66, 42), 1., .6)
d["col"] = lerp(base, rust, r_)
d["metal"] = (.75 * (1 - r_)).astype(np.float32)
d["rough"] = np.clip(.52 + .34 * r_ + .1 * (d["rough"] - .5), .35, .95)
run = smooth(level(noise(h, w, 10, 1012, 3, 1., 26), .55, .8))
d["col"] = d["col"] * (1 - .35 * run[..., None] * np.array([.6, .9, 1.], np.float32))
S.put(edges(nails(d, [(a, b, 0, 1) for a in (14, w * .5, w - 14) for b in (14, h - 14)], 3.4, 1.), 4), x, y, 4)
x, y, w, h = A["oedge"]
d = fit(B.cut(wide[2], w, 500), w, h)
d["col"] = tint(d["col"], rgb(92, 84, 72), 1.1, .3)
S.put(d, x, y, 3)
S.save()
show("../look/t_outside.jpg", cv2.resize(S.col, (1024, 1024), interpolation=cv2.INTER_AREA))
show("../look/t_outside_a.jpg", np.hstack([S.col[1100:2044, 0:640], S.col[0:944, 1264:1664 + 380]]))
