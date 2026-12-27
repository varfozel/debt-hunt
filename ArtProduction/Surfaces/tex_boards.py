# DH_CABIN_BOARDS: wainscot paint, newer boards, rail, skirting, clawed casing, battens.
from tex_lib import *
from atlas import BOARDS as A
from scipy.ndimage import distance_transform_edt as edt
S = Sheet("DH_CABIN_BOARDS")
R = np.random.default_rng(11)
OLD = src("old_planks_02", 1024); FLK = rot(src("wood_peeling_paint_weathered", 1024)); DIS = src("distressed_painted_planks", 1024); TIM = src("weathered_peeling_timber", 1024)
GREEN = rgb(121, 124, 101); WOOD = rgb(112, 97, 80); UNDER = rgb(160, 153, 130)
# signed distance to the edge of the paint, positive on bare wood; taken from two real peeling boards
def field(d, bare):
    b = bare > .5; t = np.pad(b, 64, mode="wrap"); f = (edt(t) - edt(~t))[64:-64, 64:-64]; return f.astype(np.float32)
c = FLK["col"]; FLK["sd"] = field(FLK, smooth(level(np.log2(c[..., 0] / np.maximum(c[..., 2], 1e-3)), .55, 1.35)))
c = TIM["col"]; warm = np.log2(c[..., 0] / np.maximum(c[..., 2], 1e-3)); TIM["sd"] = field(TIM, ((warm > .75) & (lum(c) < .2)).astype(np.float32))
def paint(wood, sd, T, seed, color=GREEN, gloss=.52, thick=1., under=.48, lie=False):
    """lays old oil paint over wood; bare where sd > T (texels)"""
    h, w = wood["col"].shape[:2]; e = sd - T + (noise(h, w, 5, seed + 5, 2) - .5) * 2.2; m = smooth(level(-e, -.55, .55))          # 1 = paint left
    n1, n2, n3 = noise(h, w, 260, seed, 5), noise(h, w, 40, seed + 1, 4, *((2., .5) if lie else (.5, 2.))), noise(h, w, 3, seed + 2, 2, *((6, 1) if lie else (1, 6)))
    y0, x0 = R.integers(0, 1600, 2); det = crop(rot(DIS) if lie else DIS, *((y0, 0, w, 60) if lie else (0, y0, 60, h))); fine = lum(det["col"]); fine = cv2.resize(fine / blur(fine, 9), (w, h)); fine = np.clip(fine, .8, 1.2)
    col = np.asarray(color)[None, None] * (.72 + .5 * n1 + .22 * (n2 - .5) + .10 * (n3 - .5))[..., None] * fine[..., None]
    col = col * (1 + (n2[..., None] - .5) * np.array([.20, .04, -.20], np.float32))                                             # yellowed and bleached patches
    rw = 4.5 * smooth(level(noise(h, w, 26, seed + 8, 3), .50, .80)); rim = smooth(level(-e, 0, .9)) * (1 - smooth(level(-e, rw * .5, rw + .4))) * (rw > .25); col = lerp(col, np.asarray(UNDER)[None, None] * (.7 + .5 * n1)[..., None], rim * under)      # older coat shows along the breaks
    pr = blur(m, .6) * thick; nor = slope(pr + (n3 - .5) * .1, .62); nor = add_normal(nor, wood["nor"], .45)
    sh = smooth(level(e, -.2, .8)) * (1 - smooth(level(e, .8, 3.6)))                                                            # dirt that sits against the edge of the coat
    wc = wood["col"] * (1 - .42 * sh)[..., None]; crack = smooth(level(n3, .74, .86)) * smooth(level(n1, .35, .6)); col = col * (1 - .35 * crack)[..., None]
    p = dict(col=col, nor=nor, rough=np.clip(gloss + .16 * n2 + .12 * n1 + .12 * crack, .3, .95), ao=wood["ao"] * .3 + .7, metal=np.zeros((h, w), np.float32))
    b = dict(col=wc, nor=add_normal(wood["nor"], slope(pr, .62), 1.), rough=np.clip(wood["rough"] * .5 + .45, .6, 1), ao=np.clip(wood["ao"] * (1 - .25 * sh), 0, 1), metal=np.zeros((h, w), np.float32))
    return mixd(b, p, m), m
def dirt(d, m, color=(.035, .027, .018), rough=.9):
    d["col"] = lerp(d["col"], np.array(color, np.float32)[None, None] * np.ones_like(d["col"]), m); d["rough"] = lerp(d["rough"], np.full_like(d["rough"], rough), m); return d
def nails(d, pts, r=3.6, rust=1.):
    """old round heads with a rust stain that ran down (or along the grain)"""
    h, w = d["col"].shape[:2]; yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    for x, y, dx, dy in pts:
        q = np.hypot(xx - x, yy - y); a = (xx - x) * dx + (yy - y) * dy; s = np.abs((xx - x) * dy - (yy - y) * dx); st = np.exp(-np.maximum(a, 0) / 34) * (a > -4) * np.exp(-(s / (3.2 + .02 * np.maximum(a, 0))) ** 2) * rust * .75
        st = np.maximum(st, np.exp(-(q / 8) ** 2) * .7); d["col"] = lerp(d["col"], d["col"] * np.array([.42, .24, .13], np.float32), st)
        k = 1 - smooth(level(q, r - .8, r + .5)); H = np.sqrt(np.maximum(1 - (q / r) ** 2, 0)) * 1.3; nn = slope(H.astype(np.float32), 1.6); n1 = noise(h, w, 4, int(x * 7 + y), 2)
        ring = smooth(level(q, r + 2.4, r)) * (1 - k); d["ao"] = d["ao"] * (1 - .55 * ring); d["col"] = d["col"] * (1 - .5 * ring)[..., None]
        d["col"] = lerp(d["col"], np.array([.075, .043, .028], np.float32)[None, None] * (.6 + .9 * n1)[..., None], k); d["nor"] = lerp(d["nor"], nn, k); d["rough"] = lerp(d["rough"], .62 + .2 * n1, k); d["metal"] = lerp(d["metal"], np.full_like(q, .35), k)
    return d
def edges(d, r=5., up=True, sides=(1, 1, 1, 1)):
    """worn arris: rounds the normal and darkens the last texels"""
    h, w = d["col"].shape[:2]; H = np.ones((h, w), np.float32)
    x, y = np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32); f = lambda a: 1 - np.clip(1 - a / r, 0, 1) ** 2
    if sides[0]: H = np.minimum(H, f(x)[None])
    if sides[1]: H = np.minimum(H, f(w - 1 - x)[None])
    if sides[2]: H = np.minimum(H, f(y)[:, None])
    if sides[3]: H = np.minimum(H, f(h - 1 - y)[:, None])
    d["nor"] = add_normal(d["nor"], slope(H * r * .5, 1.)); d["col"] = d["col"] * (.62 + .38 * H)[..., None]; return d
# seams of the planks in old_planks_02, so that every crop stays inside one plank
def planks(d, axis, least):
    p = (d["ao"] * (.3 + lum(d["col"]))).mean(1 - axis); q = p - cv2.GaussianBlur(np.r_[p, p, p][None], (0, 0), 25)[0][len(p):2 * len(p)]; k = []
    for i in np.argsort(q):
        if q[i] > -.004: break
        if all(min(abs(i - j), len(p) - abs(i - j)) > least for j in k): k.append(int(i))
    return sorted(k)
seam = planks(OLD, 1, 150); print("old planks seams", seam)
def old_piece(w, h, i):
    """a stretch of one old plank; i picks which"""
    k = i % len(seam); a, b = seam[k], seam[(k + 1) % len(seam)]; b += OLD["col"].shape[1] if b <= a else 0; room = b - a - 24 - w; x = a + 12 + (R.integers(0, room) if room > 0 else 0); d = crop(OLD, x, int(R.integers(0, 2048)), w, h)
    if R.random() < .5: d = flipx(d)
    if R.random() < .5: d = flipy(d)
    d["col"] = tint(d["col"], WOOD * (.8 + .5 * R.random()), 1.1, .6); return d
# --- painted boards ----------------------------------------------------------------------------------
kinds = [6.5, 1.0, 5.0, -.6, 7.5, 2.2, 6.0, -1.6, 4.2, 9.0, .4, 5.6, 3.0, -.2, 7.0, 1.6]           # how much of the coat is left: high = nearly whole
for i in range(16):
    x, y, w, h = A["wain%d" % i]; wd = old_piece(w, h, i); s = FLK if i % 4 != 2 else TIM; sd = crop(dict(col=s["sd"][..., None], nor=np.zeros((*s["sd"].shape, 3), np.float32)), int(R.integers(0, 700)), int(R.integers(0, 700)), w, h)["col"][..., 0]
    if i % 2: sd = sd[:, ::-1]
    Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]; low = noise(h, w, 170, 50 + i, 3)
    T = kinds[i] + (low - .5) * 9 - 7 * smooth(level(Y, .72, 1.02)) * (.5 + low) - 3 * smooth(level(Y, .10, -.02)); X = np.minimum(np.arange(w), np.arange(w)[::-1]).astype(np.float32)[None]; T = T - 5 * (1 - smooth(level(X, 0, 7))) * noise(h, 1, 30, 90 + i, 3, 1, 1)
    d, m = paint(wd, sd, T, 100 + 10 * i, GREEN * (.86 + .28 * R.random()) * np.array([1 + .06 * (R.random() - .5), 1, 1 + .1 * (R.random() - .5)], np.float32))
    n = noise(h, w, 120, 300 + i, 4); d = dirt(d, np.clip(.62 * smooth(level(Y, .82, 1.0)) * (.45 + n) + .20 * smooth(level(n, .5, .85)) + .25 * smooth(level(Y, .07, 0)), 0, .8))
    q = w // 2 + int(R.integers(-14, 14)); d = nails(d, [(q - 26, 34, 0, 1), (q + 27, 36, 0, 1), (q - 25, h - 60, 0, 1), (q + 26, h - 57, 0, 1)][:: 1 if i % 3 else 2], 3.4, .8); S.put(edges(d, 6, sides=(1, 1, 0, 0)), x, y, 6)
# --- newer boards ------------------------------------------------------------------------------------
HIN = src("hinoki_planks", 1024); hs = planks(HIN, 0, 100); print("new planks seams", hs)
for i in range(4):
    x, y, w, h = A["pale%d" % i]; k = [1, 4, 8, 10][i] % len(hs); a, b = hs[k], hs[(k + 1) % len(hs)]; b += HIN["col"].shape[0] if b <= a else 0; g = b - a - 12
    d = crop(HIN, int(R.integers(0, 1900)), a + 6, w, g); d = fit(d, w, h); d["col"] = tint(d["col"], rgb(176, 152, 118) * (.86 + .24 * R.random()), 1.15, .7)
    n, n2 = noise(h, w, 420, 500 + i, 5, 2., .5), noise(h, w, 3, 520 + i, 2, .6, 14); d["nor"] = add_normal(d["nor"], slope((n2 - .5) * .7, 1.), 1.)                   # saw marks across the board
    d = dirt(d, .40 * smooth(level(n, .5, .9)), (.10, .075, .05), .85); d["rough"] = np.clip(d["rough"] * .3 + .6, 0, 1)
    pts = [(xx + int(R.integers(-6, 6)), yy + int(R.integers(-6, 6)), 1, 0) for xx in (34, 700, 1360, 2012) for yy in (32, h - 34)]; d = nails(d, pts, 3.4, .55); S.put(edges(d, 5), x, y, 4)
# --- rail and skirting -------------------------------------------------------------------------------
def lying(w, h, seed, keep):
    wd = rot(old_piece(h, w, seed)); s = np.rot90(FLK["sd"]); H, W = s.shape; sd = s[(np.arange(h) + int(R.integers(0, H))) % H][:, (np.arange(w) + int(R.integers(0, W))) % W]; Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    T = keep + (noise(h, w, 300, seed, 4, 1.5, .4) - .5) * 9 - 5 * smooth(level(np.minimum(Y, 1 - Y), .12, 0)); return paint(wd, sd, T, seed + 700, lie=True)
x, y, w, h = A["cap"]; d, m = lying(w, h, 3, 2.4); n = noise(h, w, 260, 33, 4, 1.4, .6); d = dirt(d, .5 * smooth(level(n, .45, .8)), (.05, .037, .024), .7); S.put(edges(d, 7), x, y, 4)
x, y, w, h = A["skirt"]; d, m = lying(w, h, 5, .8); n = noise(h, w, 200, 35, 4, 1.4, .6); Y = np.linspace(0, 1, h, dtype=np.float32)[:, None]; d = dirt(d, np.clip(.35 * smooth(level(n, .4, .8)) + .75 * smooth(level(Y, .45, 1.0)) * (.5 + n), 0, .88)); S.put(edges(d, 7), x, y, 4)
# --- casing: four claws went through paint and wood, twice -----------------------------------------------
x, y, w, h = A["casing"]; wd = rot(old_piece(h, w, 9)); s = np.rot90(FLK["sd"])[: , :]; H, W = s.shape; sd = s[(np.arange(h) + 100) % H][:, (np.arange(w) + 50) % W]
T = 6.0 + (noise(h, w, 260, 61, 4, 1.4, .6) - .5) * 9; d, m = paint(wd, sd, T, 777, lie=True); X, Yy = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32)); dep = np.zeros((h, w), np.float32); tear = np.zeros((h, w), np.float32)
raw = fit(crop(HIN, 300, hs[2] + 8, w, 130), w, h); raw["col"] = tint(raw["col"], rgb(164, 142, 112), 1.2, .45)
def gouge(x0, y0, L, dy, W0, D, seed):
    """along +x (down the board): bites in at once, runs out slowly"""
    global dep, tear
    t = (X - x0) / L; c = y0 + dy * t + 5 * np.sin(t * 2.6 + seed) + (noise(1, w, 40, seed, 3)[0] - .5)[None] * 5; j = (noise(h, w, 5, seed + 1, 3, 7, .8) - .5); ww = W0 * np.clip(1.15 - .75 * np.clip(t, 0, 1), .15, 2) * smooth(level(t, -.012, .03)) * (1 - smooth(level(t, .82, 1.))) * (1 + .9 * j)
    q = np.abs(Yy - c) / np.maximum(ww, 1e-3); k = np.where((t > -.02) & (t < 1) & (ww > .4), np.clip(1 - q, 0, 1), 0); prof = (1 - (1 - k) ** 1.7) * D * np.clip(1.25 - t, .25, 1) * (.72 + .56 * noise(h, w, 9, seed + 2, 3, 9, .5)); dep = np.maximum(dep, prof)
    tear = np.maximum(tear, np.where((t > -.03) & (t < 1.02), smooth(level(q, 2.1 + 1.6 * j, 1.0)), 0) * (noise(h, w, 4, seed + 3, 2, 10, .7) > .47))
for k in range(4): gouge(905 + [0, -26, -14, 30][k], 20 + k * 28, [470, 610, 560, 380][k], 7 + 2 * k, [7.5, 9.6, 9.0, 7.0][k], [4.6, 7.4, 6.6, 4.2][k], 900 + 10 * k)
for k in range(3): gouge(1250 + [0, -20, 22][k], 34 + k * 27, [300, 390, 260][k], -13, [5, 6.6, 4.6][k], [3.2, 4.8, 3.0][k], 960 + 10 * k)
for k in range(4): gouge(560 + 8 * k, 30 + k * 23, 90 + 30 * k, 5, 3.4, 1.4, 990 + 10 * k)
inn = smooth(level(dep, .12, .7)); fib = noise(h, w, 3, 71, 2, 16, .6); rc = raw["col"] * (.55 + .8 * fib)[..., None] * (1 - .72 * smooth(level(dep, 1.6, 6.5)))[..., None]; gd = dict(col=rc, nor=add_normal(slope(-blur(dep, .5) + (fib - .5) * 1.3, 1.), raw["nor"], .5), rough=np.full((h, w), .9, np.float32), ao=np.clip(1 - dep * .11, .3, 1), metal=np.zeros((h, w), np.float32))
tr = tear * (1 - inn); d["col"] = lerp(d["col"], raw["col"] * (.6 + .7 * fib)[..., None], tr * .85); d["nor"] = add_normal(d["nor"], slope(-blur(dep, .8), .6)); d["rough"] = lerp(d["rough"], np.full((h, w), .9, np.float32), tr); d = mixd(d, gd, inn)
n = noise(h, w, 220, 63, 4, 1.4, .8); hand = np.exp(-((X - 1130) / 260) ** 2) * (1 - inn); d = dirt(d, np.clip(.30 * smooth(level(n, .5, .85)) + .42 * hand * (.4 + n), 0, .7), (.045, .032, .02), .62); d = nails(d, [(40, 34, 1, 0), (44, 96, 1, 0), (700, 62, 1, 0), (1700, 40, 1, 0), (1996, 88, 1, 0)], 3.4, .7); S.put(edges(d, 6, sides=(0, 0, 1, 1)), x, y, 4); np.save(OUT + "claws.npy", np.clip(dep, 0, 9) / 1024)          # metres, for the mesh
# --- battens and edges ---------------------------------------------------------------------------------
x, y, w, h = A["batten"]; d = rot(old_piece(h, w, 12)); d["col"] = d["col"] * .8; d = nails(d, [(xx, h // 2 + int(R.integers(-4, 5)), 1, 0) for xx in range(60, 2000, 236)], 3.2, .8); S.put(edges(d, 5), x, y, 4)
x, y, w, h = A["edge"]; d = rot(old_piece(h, w, 13)); d["col"] = d["col"] * .62; S.put(d, x, y, 3)
S.save(); credits(OUT + "credits.json")
show("../look/t_boards.jpg", cv2.resize(S.col, (1024, 1024), interpolation=cv2.INTER_AREA)); show("../look/t_boards_a.jpg", S.col[40:760, 0:1160]); show("../look/t_boards_b.jpg", np.vstack([S.col[1056:1500, 0:1160], S.col[1640:2048, 700:1860]]))
