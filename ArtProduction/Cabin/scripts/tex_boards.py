# DH_CABIN_BOARDS: wainscot paint, newer boards, rail, skirting, clawed casing, battens.
from brushes import *
from atlas import BOARDS as A
from claws import marks
S = Sheet("DH_CABIN_BOARDS")
# --- painted boards ----------------------------------------------------------------------------------
# how much of the coat is left: high = nearly whole
kinds = [6.5, 1.0, 5.0, -.6, 7.5, 2.2, 6.0, -1.6, 4.2, 9.0, .4, 5.6, 3.0, -.2, 7.0, 1.6]
for i in range(16):
    x, y, w, h = A["wain%d" % i]
    wd = old_piece(w, h, i)
    s = FLK if i % 4 != 2 else TIM
    sd = crop(dict(col=s["sd"][..., None], nor=np.zeros((*s["sd"].shape, 3), np.float32)), int(R.integers(0, 700)),
        int(R.integers(0, 700)), w, h)["col"][..., 0]
    if i % 2: sd = sd[:, ::-1]
    Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    low = noise(h, w, 170, 50 + i, 3)
    T = kinds[i] + (low - .5) * 9 - 7 * smooth(level(Y, .72, 1.02)) * (.5 + low) - 3 * smooth(level(Y, .10, -.02))
    X = np.minimum(np.arange(w), np.arange(w)[::-1]).astype(np.float32)[None]
    T = T - 5 * (1 - smooth(level(X, 0, 7))) * noise(h, 1, 30, 90 + i, 3, 1, 1)
    d, m = paint(wd, sd, T, 100 + 10 * i, GREEN * (.86 + .28 * R.random())
        * np.array([1 + .06 * (R.random() - .5), 1, 1 + .1 * (R.random() - .5)], np.float32))
    n = noise(h, w, 120, 300 + i, 4)
    d = dirt(d, np.clip(.62 * smooth(level(Y, .82, 1.0)) * (.45 + n) + .20 * smooth(level(n, .5, .85)) + .25
        * smooth(level(Y, .07, 0)), 0, .8))
    q = w // 2 + int(R.integers(-14, 14))
    d = nails(d, [(q - 26, 34, 0, 1), (q + 27, 36, 0, 1), (q - 25, h - 60, 0, 1), (q + 26, h - 57, 0, 1)][:: 1 if i % 3 else 2],
        3.4, .8)
    S.put(edges(d, 6, sides=(1, 1, 0, 0)), x, y, 6)
# --- newer boards ------------------------------------------------------------------------------------
HIN = src("hinoki_planks", 1024)
hs = planks(HIN, 0, 100)
print("new planks seams", hs)
for i in range(4):
    x, y, w, h = A["pale%d" % i]
    k = [1, 4, 8, 10][i] % len(hs)
    a, b = hs[k], hs[(k + 1) % len(hs)]
    b += HIN["col"].shape[0] if b <= a else 0
    g = b - a - 12
    d = crop(HIN, int(R.integers(0, 1900)), a + 6, w, g)
    d = fit(d, w, h)
    d["col"] = tint(d["col"], rgb(176, 152, 118) * (.86 + .24 * R.random()), 1.15, .7)
    # saw marks across the board
    n, n2 = noise(h, w, 420, 500 + i, 5, 2., .5), noise(h, w, 3, 520 + i, 2, .6, 14)
    d["nor"] = add_normal(d["nor"], slope((n2 - .5) * .7, 1.), 1.)
    d = dirt(d, .40 * smooth(level(n, .5, .9)), (.10, .075, .05), .85)
    d["rough"] = np.clip(d["rough"] * .3 + .6, 0, 1)
    pts = [(xx + int(R.integers(-6, 6)), yy + int(R.integers(-6, 6)), 1, 0) for xx in (34, 700, 1360, 2012)
        for yy in (32, h - 34)]
    d = nails(d, pts, 3.4, .55)
    S.put(edges(d, 5), x, y, 4)

# --- rail and skirting -------------------------------------------------------------------------------
def lying(w, h, seed, keep):
    wd = rot(old_piece(h, w, seed))
    s = np.rot90(FLK["sd"])
    H, W = s.shape
    sd = s[(np.arange(h) + int(R.integers(0, H))) % H][:, (np.arange(w) + int(R.integers(0, W))) % W]
    Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    T = keep + (noise(h, w, 300, seed, 4, 1.5, .4) - .5) * 9 - 5 * smooth(level(np.minimum(Y, 1 - Y), .12, 0))
    return paint(wd, sd, T, seed + 700, lie=True)

x, y, w, h = A["cap"]
d, m = lying(w, h, 3, 2.4)
n = noise(h, w, 260, 33, 4, 1.4, .6)
d = dirt(d, .5 * smooth(level(n, .45, .8)), (.05, .037, .024), .7)
S.put(edges(d, 7), x, y, 4)
x, y, w, h = A["skirt"]
d, m = lying(w, h, 5, .8)
n = noise(h, w, 200, 35, 4, 1.4, .6)
Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
d = dirt(d, np.clip(.35 * smooth(level(n, .4, .8)) + .75 * smooth(level(Y, .45, 1.0)) * (.5 + n), 0, .88))
S.put(edges(d, 7), x, y, 4)
# --- casing: four claws went through paint and wood, twice -----------------------------------------------
x, y, w, h = A["casing"]
wd = rot(old_piece(h, w, 9))
s = np.rot90(FLK["sd"])[: , :]
H, W = s.shape
sd = s[(np.arange(h) + 100) % H][:, (np.arange(w) + 50) % W]
T = 6.0 + (noise(h, w, 260, 61, 4, 1.4, .6) - .5) * 9
d, m = paint(wd, sd, T, 777, lie=True)
X = np.tile(np.arange(w, dtype=np.float32), (h, 1))
dep, tear = marks(w, h)
raw = fit(crop(HIN, 300, hs[2] + 8, w, 130), w, h)
raw["col"] = tint(raw["col"], rgb(164, 142, 112), 1.2, .45)
inn = smooth(level(dep, .12, .7))
fib = noise(h, w, 3, 71, 2, 16, .6)
rc = raw["col"] * (.55 + .8 * fib)[..., None] * (1 - .72 * smooth(level(dep, 1.6, 6.5)))[..., None]
gd = dict(col=rc, nor=add_normal(slope(-blur(dep, .5) + (fib - .5) * 1.3, 1.), raw["nor"], .5),
    rough=np.full((h, w), .9, np.float32), ao=np.clip(1 - dep * .11, .3, 1), metal=np.zeros((h, w), np.float32))

tr = tear * (1 - inn)
d["col"] = lerp(d["col"], raw["col"] * (.6 + .7 * fib)[..., None], tr * .85)
d["nor"] = add_normal(d["nor"], slope(-blur(dep, .8), .6))
d["rough"] = lerp(d["rough"], np.full((h, w), .9, np.float32), tr)
d = mixd(d, gd, inn)
n = noise(h, w, 220, 63, 4, 1.4, .8)
hand = np.exp(-((X - 1130) / 260) ** 2) * (1 - inn)
d = dirt(d, np.clip(.30 * smooth(level(n, .5, .85)) + .42 * hand * (.4 + n), 0, .7), (.045, .032, .02), .62)
d = nails(d, [(40, 34, 1, 0), (44, 96, 1, 0), (700, 62, 1, 0), (1700, 40, 1, 0), (1996, 88, 1, 0)], 3.4, .7)
S.put(edges(d, 6, sides=(0, 0, 1, 1)), x, y, 4)
# --- battens and edges ---------------------------------------------------------------------------------
x, y, w, h = A["batten"]
d = rot(old_piece(h, w, 12))
d["col"] = d["col"] * .8
d = nails(d, [(xx, h // 2 + int(R.integers(-4, 5)), 1, 0) for xx in range(60, 2000, 236)], 3.2, .8)
S.put(edges(d, 5), x, y, 4)
x, y, w, h = A["edge"]
d = rot(old_piece(h, w, 13))
d["col"] = d["col"] * .62
S.put(d, x, y, 3)
S.save()
show("../look/t_boards.jpg", cv2.resize(S.col, (1024, 1024), interpolation=cv2.INTER_AREA))
show("../look/t_boards_a.jpg", S.col[40:760, 0:1160])
show("../look/t_boards_b.jpg", np.vstack([S.col[1056:1500, 0:1160], S.col[1640:2048, 700:1860]]))
