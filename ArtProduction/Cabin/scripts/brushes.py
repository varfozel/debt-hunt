"""Brushes for old boards: paint that flakes, rusty nails, dirt, worn edges. For tex_boards.py and tex_outside.py."""
from tex_lib import *
from scipy.ndimage import distance_transform_edt as edt
R = np.random.default_rng(11)
OLD = src("old_planks_02", 1024)
FLK = rot(src("wood_peeling_paint_weathered", 1024))
DIS = src("distressed_painted_planks", 1024)
TIM = src("weathered_peeling_timber", 1024)
GREEN = rgb(121, 124, 101)
WOOD = rgb(112, 97, 80)
UNDER = rgb(160, 153, 130)

# signed distance to the edge of the paint, positive on bare wood; taken from two real peeling boards
def field(d, bare):
    b = bare > .5
    t = np.pad(b, 64, mode="wrap")
    f = (edt(t) - edt(~t))[64:-64, 64:-64]
    return f.astype(np.float32)

c = FLK["col"]
FLK["sd"] = field(FLK, smooth(level(np.log2(c[..., 0] / np.maximum(c[..., 2], 1e-3)), .55, 1.35)))
c = TIM["col"]
warm = np.log2(c[..., 0] / np.maximum(c[..., 2], 1e-3))
TIM["sd"] = field(TIM, ((warm > .75) & (lum(c) < .2)).astype(np.float32))

def paint(wood, sd, T, seed, color=GREEN, gloss=.52, thick=1., under=.75, lie=False):
    """lays old oil paint over wood; bare where sd > T (texels)"""
    # 1 = paint left
    h, w = wood["col"].shape[:2]
    e = sd - T + (noise(h, w, 5, seed + 5, 2) - .5) * 2.2
    m = smooth(level(-e, -.55, .55))
    n1, n2, n3 = noise(h, w, 260, seed, 5), noise(h, w, 40, seed + 1, 4, *((2., .5) if lie else (.5, 2.))), noise(h, w, 3,
        seed + 2, 2, *((6, 1) if lie else (1, 6)))
    y0, x0 = R.integers(0, 1600, 2)
    det = crop(rot(DIS) if lie else DIS, *((y0, 0, w, 60) if lie else (0, y0, 60, h)))
    fine = lum(det["col"])
    fine = cv2.resize(fine / blur(fine, 9), (w, h))
    fine = np.clip(fine, .8, 1.2)
    col = np.asarray(color)[None, None] * (.72 + .5 * n1 + .22 * (n2 - .5) + .10 * (n3 - .5))[..., None] * fine[..., None]
    # yellowed and bleached patches
    col = col * (1 + (n2[..., None] - .5) * np.array([.20, .04, -.20], np.float32))
    # older coat shows along the breaks
    rw = 5.5 * smooth(level(noise(h, w, 26, seed + 8, 3), .42, .78))
    rim = smooth(level(-e, 0, .9)) * (1 - smooth(level(-e, rw * .5, rw + .4))) * (rw > .25)
    col = lerp(col, np.asarray(UNDER)[None, None] * (.7 + .5 * n1)[..., None], rim * under)
    pr = blur(m, .6) * thick
    nor = slope(pr + (n3 - .5) * .1, 1.7)
    nor = add_normal(nor, wood["nor"], .45)
    # dirt that sits against the edge of the coat
    sh = smooth(level(e, -.2, .8)) * (1 - smooth(level(e, .8, 3.6)))
    wc = wood["col"] * (1 - .42 * sh)[..., None]
    crack = smooth(level(n3, .74, .86)) * smooth(level(n1, .35, .6))
    col = col * (1 - .35 * crack)[..., None]
    p = dict(col=col, nor=nor, rough=np.clip(gloss + .16 * n2 + .12 * n1 + .12 * crack, .3, .95), ao=wood["ao"] * .3 + .7,
        metal=np.zeros((h, w), np.float32))
    b = dict(col=wc, nor=add_normal(wood["nor"], slope(pr, 1.7), 1.), rough=np.clip(wood["rough"] * .5 + .45, .6, 1),
        ao=np.clip(wood["ao"] * (1 - .25 * sh), 0, 1), metal=np.zeros((h, w), np.float32))
    return mixd(b, p, m), m

def dirt(d, m, color=(.035, .027, .018), rough=.9):
    d["col"] = lerp(d["col"], np.array(color, np.float32)[None, None] * np.ones_like(d["col"]), m)
    d["rough"] = lerp(d["rough"], np.full_like(d["rough"], rough), m)
    return d

def nails(d, pts, r=3.6, rust=1.):
    """old round heads with a rust stain that ran down (or along the grain)"""
    h, w = d["col"].shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    for x, y, dx, dy in pts:
        q = np.hypot(xx - x, yy - y)
        a = (xx - x) * dx + (yy - y) * dy
        s = np.abs((xx - x) * dy - (yy - y) * dx)
        st = np.exp(-np.maximum(a, 0) / 34) * (a > -4) * np.exp(-(s / (3.2 + .02 * np.maximum(a, 0))) ** 2) * rust * .75
        st = np.maximum(st, np.exp(-(q / 8) ** 2) * .7)
        d["col"] = lerp(d["col"], d["col"] * np.array([.42, .24, .13], np.float32), st)
        k = 1 - smooth(level(q, r - .8, r + .5))
        H = np.sqrt(np.maximum(1 - (q / r) ** 2, 0)) * 1.3
        nn = slope(H.astype(np.float32), 1.6)
        n1 = noise(h, w, 4, int(x * 7 + y), 2)
        ring = smooth(level(q, r + 2.4, r)) * (1 - k)
        d["ao"] = d["ao"] * (1 - .55 * ring)
        d["col"] = d["col"] * (1 - .5 * ring)[..., None]
        d["col"] = lerp(d["col"], np.array([.075, .043, .028], np.float32)[None, None] * (.6 + .9 * n1)[..., None], k)
        d["nor"] = lerp(d["nor"], nn, k)
        d["rough"] = lerp(d["rough"], .62 + .2 * n1, k)
        d["metal"] = lerp(d["metal"], np.full_like(q, .35), k)
    return d

def edges(d, r=5., up=True, sides=(1, 1, 1, 1)):
    """worn arris: rounds the normal and darkens the last texels"""
    h, w = d["col"].shape[:2]
    H = np.ones((h, w), np.float32)
    x, y = np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32)
    f = lambda a: 1 - np.clip(1 - a / r, 0, 1) ** 2
    if sides[0]: H = np.minimum(H, f(x)[None])
    if sides[1]: H = np.minimum(H, f(w - 1 - x)[None])
    if sides[2]: H = np.minimum(H, f(y)[:, None])
    if sides[3]: H = np.minimum(H, f(h - 1 - y)[:, None])
    d["nor"] = add_normal(d["nor"], slope(H * r * .5, 1.))
    d["col"] = d["col"] * (.62 + .38 * H)[..., None]
    return d

# seams of the planks in old_planks_02, so that every crop stays inside one plank
def planks(d, axis, least):
    p = (d["ao"] * (.3 + lum(d["col"]))).mean(1 - axis)
    q = p - cv2.GaussianBlur(np.r_[p, p, p][None], (0, 0), 25)[0][len(p):2 * len(p)]
    k = []
    for i in np.argsort(q):
        if q[i] > -.004: break
        if all(min(abs(i - j), len(p) - abs(i - j)) > least for j in k): k.append(int(i))
    return sorted(k)

seam = planks(OLD, 1, 150)
print("old planks seams", seam)

def old_piece(w, h, i):
    """a stretch of one old plank; i picks which"""
    k = i % len(seam)
    a, b = seam[k], seam[(k + 1) % len(seam)]
    b += OLD["col"].shape[1] if b <= a else 0
    room = b - a - 24 - w
    x = a + 12 + (R.integers(0, room) if room > 0 else 0)
    d = crop(OLD, x, int(R.integers(0, 2048)), w, h)
    if R.random() < .5: d = flipx(d)
    if R.random() < .5: d = flipy(d)
    d["col"] = tint(d["col"], WOOD * (.8 + .5 * R.random()), 1.1, .6)
    return d
