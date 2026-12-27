# DH_CABIN_CLOTH: textiles, paper and dried plants. Alpha is the outline. Every readable word is English.
from tex_lib import *
from atlas import CLOTH as A
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import math
S = Sheet("DH_CABIN_CLOTH", alpha=True, base=(.12, .10, .08))
R = np.random.default_rng(8)
FD = "C:/Windows/Fonts/"

def font(n, s):
    if not os.path.exists(FD + n): raise SystemExit("The font %s is missing in %s" % (n, FD))
    return ImageFont.truetype(FD + n, int(s))

def base(h, w, col, rough=.9):
    return dict(col=np.ones((h, w, 3), np.float32) * np.asarray(col, np.float32),
        nor=np.dstack([np.zeros((h, w)), np.zeros((h, w)), np.ones((h, w))]).astype(np.float32),
        rough=np.full((h, w), rough, np.float32), ao=np.ones((h, w), np.float32), metal=np.zeros((h, w), np.float32),
        alpha=np.ones((h, w), np.float32))

def cloth(name, w, h, ppm, size=None, col=None, keep=.9, sat=.2):
    d = src(name, ppm, size)
    d = crop(d, int(R.integers(0, 3000)), int(R.integers(0, 3000)), w, h)
    d = {k: v for k, v in d.items() if k in ("col", "nor", "rough", "ao", "metal")}
    d["alpha"] = np.ones((h, w), np.float32)
    if col is not None: d["col"] = tint(d["col"], col, keep, sat)
    return d

def frayed(h, w, r=3., seed=0, sides=(1, 1, 1, 1)):
    """left right top bottom: ragged outline with threads"""
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    n = (noise(h, w, 7, seed, 2) - .3) * r + (noise(h, w, 60, seed + 1, 2) - .5) * r * 1.6
    a = np.ones((h, w), np.float32)
    for on, d in zip(sides, (xx, w - 1 - xx, yy, h - 1 - yy)):
        if on: a = np.minimum(a, level(d - n - 1.5, -.5, .5))
    return a

def bump(d, H, k=1.):
    d["nor"] = add_normal(d["nor"], slope(H.astype(np.float32), k))
    return d

def stain(d, seed, col=(.62, .48, .30), k=.6, scale=110, lo=.54, hi=.7):
    h, w = d["col"].shape[:2]
    n = noise(h, w, scale, seed, 4)
    m = smooth(level(n, lo, hi))
    rim = np.exp(-((n - lo - .02) / .012) ** 2)
    d["col"] = d["col"] * lerp(np.ones((h, w, 3), np.float32), np.ones((h, w, 3), np.float32) * np.array(col, np.float32),
        np.clip(m * k * .7 + rim * k * .6, 0, 1))
    return d

def put(name, d):
    x, y, w, h = A[name]
    d["col"] = np.clip(d["col"], 0, 1)
    S.put({k: v for k, v in d.items() if k != "alpha"}, x, y, 4, d["alpha"])

def ink(w, h, draw, k=3):
    """draws with PIL on a big canvas, returns coverage 0..1"""
    im = Image.new("L", (w * k, h * k), 0)
    draw(ImageDraw.Draw(im), k, im)
    return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255

def paper(w, h, tone, seed, fold=((), ()), edge=2.2, rough=.86, crease=1.):
    p = src("Paper003")
    q = crop(p, int(R.integers(0, 900)), int(R.integers(0, 900)), w, h)
    d = base(h, w, tone, rough)
    l = lum(q["col"])
    d["col"] *= (1 + (l / l.mean() - 1) * .8)[..., None]
    n = noise(h, w, 90, seed, 4)
    d["col"] *= (.86 + .28 * n)[..., None]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy))
    y = np.exp(-e / (22 + 30 * n))
    d["col"] = d["col"] * (1 - y[..., None] * np.array([.20, .32, .50], np.float32) * (.5 + n[..., None]))
    H = noise(h, w, 34, seed + 3, 3) * 5 * crease
    r = np.abs(noise(h, w, 70, seed + 4, 3) - .5)
    H -= 3.5 * crease * np.exp(-(r / .018) ** 2)
    for x in fold[0]:
        k = np.exp(-((xx - x * w) / 1.3) ** 2)
        H -= 2.2 * k
        d["col"] *= (1 - .16 * k * (.4 + n))[..., None]
    for v in fold[1]:
        k = np.exp(-((yy - v * h) / 1.3) ** 2)
        H -= 2.2 * k
        d["col"] *= (1 - .16 * k * (.4 + n))[..., None]
    bump(d, blur(H.astype(np.float32), .8), .8)
    d["alpha"] = frayed(h, w, edge, seed)
    return d

def write(d, m, col, k=1.):
    d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array(col, np.float32), np.clip(m * k, 0, 1))
    return d

BLACK, BLUE, RED = (.022, .020, .020), (.030, .045, .16), (.40, .035, .030)

# --- textiles ---------------------------------------------------------------------------------------------
def rug():
    x, y, w, h = A["rug"]
    d = base(h, w, (.2, .18, .15), .93)
    pal = [(.115, .040, .034), (.205, .180, .135), (.060, .075, .085), (.150, .098, .046), (.060, .052, .046), (.085, .092, .060),
        (.235, .215, .175), (.110, .062, .058)]
    wide = 7.0
    col = np.zeros((h, w, 3), np.float32)
    H = np.zeros((h, w), np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    wav = xx + (noise(h, w, 110, 3, 2) - .5) * 9
    k = np.floor(wav / wide).astype(int)
    f = wav / wide - k
    seq = []
    c = 0
    while len(seq) < 400:
        seq += [c] * int(R.integers(1, 7))
        c = int(R.integers(0, len(pal)))
    seq = np.array(seq[:400])
    P_ = np.array(pal, np.float32)
    col = P_[seq[np.clip(k + 5, 0, 399)]]
    hue = np.random.default_rng(3).uniform(.75, 1.25, (400, 1)).astype(np.float32)
    col = col * hue[np.clip(k + 5, 0, 399)]
    warp = (yy / 11.0) % 1
    over = np.where((k % 2 == 0), np.abs(warp - .5), np.abs((warp + .5) % 1 - .5)) * 2
    bulge = np.sin(np.clip(f, 0, 1) * math.pi) ** .6 * (.45 + .55 * over)
    H = bulge * 3.0 + noise(h, w, 4, 5, 2, 2, .7) * .8
    pr = noise(h, w, 5, 9, 2, .8, 2.5)
    col = col * (.55 + .55 * bulge)[..., None] * (.8 + .4 * pr)[..., None]
    thread = smooth(level(np.where(over < .22, 1 - over / .22, 0), .2, .8)) * (np.abs(f - .5) < .34)
    col = lerp(col, np.ones_like(col) * np.array([.20, .18, .145], np.float32), thread * .55)
    d["col"] = col * (.72 + .5 * noise(h, w, 240, 11, 4))[..., None]
    d["ao"] = np.clip(.45 + .6 * bulge, 0, 1)
    bump(d, blur(H, .5), 1.1)
    stain(d, 71, (.42, .36, .30), .8, 180)
    d["alpha"] = np.minimum(level(yy + 0 - 2 - 2.5 * (bulge < .3), 0, 1),
        level(h - 3 - yy - 2.5 * (bulge < .3), 0, 1)).astype(np.float32)
    put("rug", d)

def wool(name, col, stripes, seed, holes=3, ppm=450, worn=1.):
    x, y, w, h = A[name]
    d = cloth("Fabric034", w, h, ppm, .6, col, .8, .1)
    d["rough"][:] = .95
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    v = 1 - yy / h
    n = noise(h, w, 170, seed, 4)
    f = noise(h, w, 3, seed + 1, 2)
    for a, b, c in stripes:
        m = smooth(level((b - a) / 2 * h - np.abs(v - (a + b) / 2) * h + (f - .5) * 2, -1, 1))
        d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array(c, np.float32) * (.7 + .6 * f)[..., None], m * .9)
    bald = smooth(level(noise(h, w, 80, seed + 5, 4), .60, .78)) * worn
    weave = (.5 + .5 * np.sin(xx * 1.45) * np.sin(yy * 1.45))
    d["col"] = d["col"] * (.72 + .5 * n)[..., None] * (1 + .35 * bald)[..., None] * (1 - .25 * bald * weave)[..., None]
    bump(d, blur(noise(h, w, 9, seed + 7, 3) * 2.6 + f * 1. + bald * weave * .6, .5), 1.)
    stain(d, seed + 9, (.55, .50, .44), .6)
    a = frayed(h, w, 3.4, seed)
    for i in range(holes):
        c = R.uniform(.1, .9, 2) * (w, h)
        r = R.uniform(4, 13)
        q = np.hypot(xx - c[0], (yy - c[1]) * R.uniform(.6, 1.6)) + (noise(h, w, 6, seed + 20 + i, 2) - .5) * 9
        a = np.minimum(a, level(q - r, -.5, .5))
        d["col"] *= (1 - .45 * np.exp(-np.maximum(q - r, 0) / 4))[..., None]
    d["alpha"] = a
    put(name, d)

def curtain():
    x, y, w, h = A["curtain"]
    ppm = w / .8
    d = cloth("fabric_pattern_05", w, h, ppm, .55, (.40, .36, .28), .55, .5)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    v = 1 - yy / h
    def flowers(D, k, im):
        q = np.random.default_rng(12)
        g = 62
        for j in range(-1, h // g + 2):
            for i in range(-1, w // g + 2):
                cx, cy = (i + .5 * (j % 2)) * g + q.uniform(-5, 5), j * g + q.uniform(-5, 5)
                a0 = q.uniform(0, 6.28)
                r = q.uniform(5.5, 7.5)
                for p in range(5):
                    a = a0 + p * 2 * math.pi / 5
                    u, z = cx + math.cos(a) * r * .75, cy + math.sin(a) * r * .75
                    D.ellipse([(u - r * .48) * k, (z - r * .48) * k, (u + r * .48) * k, (z + r * .48) * k], fill=235)
                for s in (-1, 1):
                    D.line([(cx * k, cy * k), ((cx + s * 7) * k, (cy + 13) * k), ((cx + s * 9) * k, (cy + 20) * k)], fill=150,
                        width=int(1.6 * k))
                    D.ellipse([(cx + s * 9 - 3) * k, (cy + 12) * k, (cx + s * 9 + 3) * k, (cy + 20) * k], fill=170)
    f = ink(w, h, flowers)
    fade = .30 + .5 * noise(h, w, 130, 14, 3)
    d["col"] = lerp(d["col"], d["col"] * np.array([.40, .46, .62], np.float32), f * fade)
    d["col"] = lerp(d["col"], d["col"] * np.array([1.12, 1.02, .82], np.float32), smooth(level(noise(h, w, 260, 15, 3), .4, .7)))
    hem = smooth(level(.10 - v, 0, .02)) * .25 + np.exp(-((v - .062) * h / 1.) ** 2) * .5
    d["col"] *= (1 - hem * .5)[..., None]
    stain(d, 17, (.60, .47, .30), .75, 130, .55, .7)
    low = np.exp(-v / .10)
    d["col"] = d["col"] * (1 - low[..., None] * np.array([.35, .42, .5], np.float32) * (.3 + noise(h, w, 50, 18, 4)[..., None]))
    bump(d, noise(h, w, 3, 19, 2, 2, .5) * .6, 1)
    d["rough"][:] = .92
    d["alpha"] = frayed(h, w, 2.2, 20)
    put("curtain", d)

def coat():
    """half of a quilted jacket, mirrored: u = distance from the middle / .72 m, v = height / .87 m"""
    x, y, w, h = A["coat"]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    X, Y = xx / w * .72, (1 - yy / h) * .89 - .02
    d = cloth("Fabric066", w, h, 700, .4, (.088, .088, .066), .8, .2)
    n, f = noise(h, w, 120, 31, 4), noise(h, w, 4, 32, 2)
    q = np.abs((X / .047 + .5) % 1 - .5) * .047 * w / .72
    seam = np.exp(-(q / 1.6) ** 2) * (X < .30)
    st = (np.sin(yy * 1.05) > -.2)
    H = -4.4 * np.exp(-(q / 6.5)) * (X < .30) + noise(h, w, 16, 33, 3, .6, 1.8) * 4
    d["col"] *= (.62 + .7 * n)[..., None] * (1 - .30 * seam * st)[..., None] * (1 + .24 * (H / 4 - .3))[..., None]
    line = lambda dist, r=1.2: np.exp(-(dist / r) ** 2)
    m = np.zeros((h, w), np.float32)
    for a, b, c, e in ((.10, .23, .24, .40),):
        box_ = np.maximum(np.maximum(a - X, X - c), np.maximum(b - Y, Y - e)) * w / .72
        m = np.maximum(m, line(box_) * .9)
        H = H + 2.2 * smooth(level(-box_, -1, 2))
        d["col"] *= (1 - .3 * np.exp(-np.maximum(box_, 0) / 5) * (box_ > 0))[..., None]
    for yb in (.12, .27, .42, .57, .70):
        q2 = np.hypot((X - .006) * w / .72, (Y - yb) * h / .89)
        k = smooth(level(8.5 - q2, -.6, .6))
        d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.030, .026, .022], np.float32), k)
        d["rough"] = lerp(d["rough"], np.full((h, w), .42, np.float32), k)
        H = H + 2.5 * k
        d["col"] *= (1 - .5 * np.exp(-np.maximum(q2 - 8.5, 0) / 3) * (1 - k))[..., None]
    m = np.maximum(m, line((X - .034) * w / .72))
    d["col"] *= (1 - .5 * m)[..., None]
    H = H - 2.5 * m
    hem = np.exp(-np.maximum(Y, 0) / .05) + np.exp(-np.maximum(.70 - X, 0) / .045)
    d["col"] = d["col"] * (1 - np.clip(hem, 0, 1)[..., None] * np.array([.30, .36, .42], np.float32) * (.4 + n[..., None]))
    shine = smooth(level(noise(h, w, 60, 35, 3), .55, .8)) * .22
    d["rough"] = np.clip(.88 - shine, .4, 1)
    wh = smooth(level(noise(h, w, 34, 36, 4), .80, .87))
    d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.36, .33, .27], np.float32) * (.7 + .6 * f)[..., None], wh * .85)
    bump(d, blur(H.astype(np.float32), .7), 1.)
    stain(d, 37, (.45, .42, .38), .7)
    d["alpha"][:] = 1
    put("coat", d)

def pack():
    """canvas of the rucksack: upper two thirds plain cloth with seams, lower third leather and webbing"""
    x, y, w, h = A["pack"]
    d = cloth("Fabric066", w, h, 900, .4, (.120, .108, .064), .9, .25)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    n = noise(h, w, 90, 41, 4)
    e = np.minimum(np.minimum(xx, w - xx), yy)
    H = noise(h, w, 20, 42, 3) * 5
    m = np.exp(-((e - 13) / 1.2) ** 2) * (np.sin((xx + yy) * .9) > -.3)
    d["col"] *= (.66 + .66 * n)[..., None] * (1 - .4 * m)[..., None]
    H -= 3 * np.exp(-((e - 13) / 2.) ** 2)
    H += 2.4 * smooth(level(e, 6, 9))
    rub = np.exp(-e / 5.) * smooth(level(noise(h, w, 40, 43, 3), .4, .7))
    d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.24, .22, .16], np.float32), rub * .7)
    stain(d, 44, (.40, .36, .30), .8, 90)
    cut = int(h * .70)
    l = src("brown_leather", 900)
    L = base(h - cut, w, (.062, .036, .021), .55)
    nn = noise(h - cut, w, 26, 45, 4)
    fine = noise(h - cut, w, 3, 46, 2)
    q = crop(l, 50, 80, w, h - cut)
    L = {k: v for k, v in q.items() if k in ("col", "nor", "rough", "ao", "metal")}
    L["col"] = tint(L["col"], (.066, .040, .024), .9, .2)
    L["col"] = L["col"] * (.6 + .8 * nn)[..., None]
    bump(L, nn * 3 + fine, .8)
    L["rough"] = np.clip(.62 + .2 * (nn - .5), .3, 1)
    for k in ("col", "nor", "rough", "ao", "metal"): d[k][cut:] = L[k]
    bump(d, blur(H.astype(np.float32), .7) * (yy < cut), 1.)
    d["alpha"][:] = 1
    put("pack", d)

def sock():
    x, y, w, h = A["sock"]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = base(h, w, (.17, .16, .145), .96)
    v = 1 - yy / h
    rib = v > .80
    p = np.where(rib, 7.6, 6.4)
    a = (xx / p) % 1
    k = np.where(rib, np.abs(np.sin(xx / 7.6 * math.pi)), 0)
    sl = (yy / 5. + np.abs(a - .5) * 1.3) % 1
    loop = np.sin(sl * math.pi) ** .7 * np.clip(1.25 - np.abs(np.abs(a - .5) - .25) * 4.2, 0, 1)
    loop = np.where(rib, loop * .4 + k * .8, loop)
    d["col"] *= (.45 + .75 * loop)[..., None] * (.75 + .5 * noise(h, w, 60, 51, 3))[..., None]
    for a_, b_, c in ((.86, .90, (.20, .038, .032)), (.93, .955, (.20, .038, .032)), (.0, .16, (.080, .070, .060))):
        m = smooth(level((b_ - a_) / 2 * h - np.abs(v - (a_ + b_) / 2) * h, -1, 1))
        d["col"] = lerp(d["col"], np.array(c, np.float32) * (.45 + .75 * loop)[..., None], m)
    dn = np.hypot(xx - w * .55, (yy - h * .55) * .8) + (noise(h, w, 14, 52, 2) - .5) * 14
    m = smooth(level(24 - dn, -1, 1))
    g = ((np.sin(xx * 1.1) > 0) ^ (np.sin(yy * 1.1) > 0)).astype(np.float32)
    d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.075, .095, .12], np.float32) * (.6 + .6 * g)[..., None], m)
    wet = smooth(level(.52 - v + .2 * (noise(h, w, 50, 53, 3) - .5), 0, .25))
    d["col"] *= (1 - .45 * wet)[..., None]
    d["rough"] = .95 - .28 * wet
    fz = noise(h, w, 2.4, 54, 1)
    bump(d, loop * 2.2 + fz * .8, 1.)
    d["ao"] = np.clip(.55 + .5 * loop, 0, 1)
    put("sock", d)

def towel():
    """one half of an embroidered towel, mirrored at the top"""
    x, y, w, h = A["towel"]
    d = cloth("rough_linen", w, h, 900, .5, (.50, .46, .37), .5, .3)
    st = 4
    W, H_ = w // st, h // st
    g = np.zeros((H_, W), np.uint8)
    def star(cx, cy, r, c):
        for j in range(-r, r + 1):
            for i in range(-r, r + 1):
                a, b = abs(i), abs(j)
                if 0 <= cy + j < H_ and 0 <= cx + i < W and ((a + b == r) or (a == b and a <= r * .72) or (a + b == r - 3)
                        or (a + b < r * .34)):
                    g[cy + j, cx + i] = c
    bot = H_ - 8
    for band, (yc, r, c) in enumerate(((bot - 16, 13, 1), (bot - 46, 9, 2), (bot - 66, 6, 1))):
        for i in range(-1, W // (2 * r) + 2):
            star(i * 2 * r + W // 2 % (2 * r), yc, r, c)
            star(i * 2 * r + r + W // 2 % (2 * r), yc, max(r // 3, 2), 3 - c)
    for yc in (bot, bot - 32, bot - 58, bot - 76):
        g[max(yc, 0):yc + 1] = 1
        g[yc + 2:yc + 3, ::2] = 2
        for i in range(W): g[yc - 2 - (i % 6 if i % 12 < 6 else 5 - i % 6) // 2, i] = 1
    z = np.kron(g, np.ones((st, st), np.uint8))[:h, :w]
    z = np.pad(z, ((0, h - z.shape[0]), (0, w - z.shape[1])))
    yy, xx = np.mgrid[0:h, 0:w]
    u, v = xx % st - st / 2 + .5, yy % st - st / 2 + .5
    cr = np.clip(1.5 - np.minimum(np.abs(u - v), np.abs(u + v)), 0, 1)
    fade = .55 + .4 * noise(h, w, 120, 61, 3)
    for c, q in ((1, (.235, .022, .022)), (2, (.028, .024, .026))):
        d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array(q, np.float32) * (.7 + .5 * cr)[..., None],
            (z == c) * (.45 + .55 * cr) * fade)
    bump(d, ((z > 0) * cr * 1.4).astype(np.float32), 1.)
    stain(d, 62, (.70, .58, .38), .6, 200)
    yv = noise(h, w, 260, 63, 3)
    d["col"] = d["col"] * (.80 + .3 * yv)[..., None]
    a = frayed(h, w, 1.6, 64, (1, 1, 0, 1))
    fr = (yy > h - 16) & (xx % 5 > 2)
    a = np.where((yy > h - 16), fr * 1., a).astype(np.float32)
    d["alpha"] = a
    put("towel", d)

def mat():
    x, y, w, h = A["mat"]
    d = cloth("hessian_230", w, h, 620, None, (.115, .088, .055), 1., .3)
    n = noise(h, w, 100, 71, 4)
    d["col"] *= (.55 + .8 * n)[..., None]
    stain(d, 72, (.35, .30, .25), 1., 90, .45, .65)
    d["rough"][:] = .95
    d["alpha"] = frayed(h, w, 5, 73)
    put("mat", d)

def fringe():
    x, y, w, h = A["fringe"]
    d = base(h, w, (.21, .19, .15), .95)
    def dr(D, k, im):
        q = np.random.default_rng(5)
        for i in range(0, w, 9):
            x0 = i + 4 + q.uniform(-1.5, 1.5)
            for j in range(4):
                p = [(x0 + q.uniform(-1, 1), 0)]
                [p.append((p[-1][0] + q.uniform(-1.7, 1.7), (z + 1) * h * q.uniform(.17, .20))) for z in range(5)]
                D.line([(a * k, b * k) for a, b in p], fill=255, width=int(1.7 * k))
    a = ink(w, h, dr)
    d["col"] *= (.6 + .7 * noise(h, w, 5, 6, 2))[..., None]
    d["alpha"] = level(a, .25, .75).astype(np.float32)
    put("fringe", d)

def tuft():
    x, y, w, h = A["tuft0"]
    d = base(h, w, (.300, .245, .155), .97)
    def dr(D, k, im):
        q = np.random.default_rng(15)
        for i in range(2600):
            x0, y0 = q.uniform(0, w), h * .5 + q.normal(0, 5)
            a = q.uniform(-.5, .5) + (math.pi if q.random() < .5 else 0)
            p = [(x0, y0)]
            l = q.uniform(5, 20)
            for z in range(4):
                a += q.uniform(-.7, .7)
                p.append((p[-1][0] + math.cos(a) * l / 4, p[-1][1] + math.sin(a) * l / 4))
            D.line([(a_ * k, b_ * k) for a_, b_ in p], fill=int(q.uniform(120, 255)), width=int(1.5 * k))
    a = ink(w, h, dr)
    f = noise(h, w, 3, 16, 2, 2.5, .7)
    n = noise(h, w, 70, 17, 3)
    d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.110, .112, .052], np.float32),
        smooth(level(n, .50, .70)) * .7) * (.4 + .8 * f)[..., None] * (.5 + .7 * a)[..., None]
    bump(d, blur(a, 1.) * 5 + f * 2, 1.)
    yy = np.abs(np.mgrid[0:h, 0:w][0] - h / 2)
    d["alpha"] = np.maximum(level(a, .3, .6), level(9 + 7 * n - yy, -1, 1)).astype(np.float32)
    put("tuft0", d)

# --- paper ------------------------------------------------------------------------------------------------
def lines(D, k, x0, y0, x1, y1, step, q, fill=120, wmin=2, last=.6):
    """set type too small to read"""
    y = y0
    while y < y1:
        e = x1 if q.random() < .86 else x0 + (x1 - x0) * q.uniform(.3, .9)
        x = x0
        while x < e:
            a = q.uniform(wmin, wmin * 4)
            b = min(x + a, e)
            D.rectangle([x * k, y * k, b * k, (y + step * .42) * k], fill=int(fill * q.uniform(.7, 1.15)))
            x = b + wmin * .55
        y += step

def news(name, heads, seed):
    x, y, w, h = A[name]
    d = paper(w, h, (.50, .425, .295), seed, ((.5,), (.5,)), 6, .9, 1.4)
    def dr(D, k, im):
        q = np.random.default_rng(seed)
        y = 14
        f1, f2, f3 = font("timesbd.ttf", 27 * k), font("timesbd.ttf", 15 * k), font("times.ttf", 11 * k)
        def wrap(t, f, wmax):
            o, c = [], ""
            for s in t.split():
                c2 = (c + " " + s).strip()
                (o.append(c), c := s)[1] if D.textlength(c2, font=f) > wmax * k and c else (c := c2)
            return o + [c]
        D.line([(12 * k, y * k), ((w - 12) * k, y * k)], fill=170, width=k)
        y += 6
        for l in wrap(heads[0], f1, w - 26):
            D.text((13 * k, y * k), l, font=f1, fill=235)
            y += 28
        y += 6
        cols = 3
        cw = (w - 26 - 8 * (cols - 1)) / cols
        top = y
        ys = [top] * cols
        pic = (1, 2)
        # a halftone picture: hills and firs
        px0, py0, px1, py1 = 13 + cw + 8, top, w - 13, top + 118
        D.rectangle([px0 * k, py0 * k, px1 * k, py1 * k], fill=165)
        for i in range(26):
            cx = q.uniform(px0 + 4, px1 - 4)
            hh = q.uniform(26, 78)
            D.polygon([(cx * k, (py1 - hh) * k), ((cx - hh * .17) * k, py1 * k), ((cx + hh * .17) * k, py1 * k)],
                fill=int(q.uniform(185, 235)))
        D.rectangle([px0 * k, py0 * k, px1 * k, (py0 + 22) * k], fill=95)
        ys[1] = ys[2] = py1 + 8
        hi = 1
        for c in range(cols):
            xa = 13 + c * (cw + 8)
            y = ys[c]
            while y < h - 26:
                if hi < len(heads) and q.random() < .8:
                    for l in wrap(heads[hi], f2, cw):
                        D.text((xa * k, y * k), l, font=f2, fill=225)
                        y += 16
                    y += 3
                    hi += 1
                e = min(y + q.uniform(60, 120), h - 14)
                lines(D, k, xa, y, xa + cw, e, 4.1, q, 150, 2.2)
                y = e + 9
                D.line([(xa * k, (y - 5) * k), ((xa + cw) * k, (y - 5) * k)], fill=120, width=k)
    m = ink(w, h, dr)
    write(d, m, (.055, .050, .045), .86 * 1.)
    d["col"] = d["col"] * (1 - .0 * m)[..., None]
    stain(d, seed + 5, (.60, .44, .26), .9, 120, .5, .68)
    a = d["alpha"]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t = noise(h, w, 50, seed + 8, 4)
    a = np.minimum(a, level((xx + yy * .8) - 46 - 40 * t, -.6, .6)) if name == "news0" else np.minimum(a,
        level((w - xx) * 1. + (h - yy) * .7 - 60 - 60 * t, -.6, .6))
    d["alpha"] = a
    put(name, d)

def note(name, seed, title, body, stamp, hand=None):
    x, y, w, h = A[name]
    d = paper(w, h, (.56, .53, .45) if name != "note2" else (.50, .45, .33), seed, ((), (.34, .67)), 1.0, .84, .9)
    def dr(D, k, im):
        q = np.random.default_rng(seed)
        f0, f1, f2 = font("timesbd.ttf", 21 * k), font("courbd.ttf", 11.5 * k), font("cour.ttf", 10.5 * k)
        D.text((w * k / 2, 16 * k), title, font=f0, fill=245, anchor="ma")
        D.line([(14 * k, 44 * k), ((w - 14) * k, 44 * k)], fill=200, width=k)
        y = 54
        for l in body:
            if l == "-":
                lines(D, k, 16, y, w - 16, y + 24, 6, q, 150, 2.4)
                y += 28
            else:
                D.text((16 * k, (y + q.uniform(-.4, .4)) * k), l, font=f1 if ":" in l else f2, fill=225)
                y += 15
        D.line([(w * .52 * k, (h - 34) * k), ((w - 16) * k, (h - 34) * k)], fill=170, width=k)
        p = [(w * .56 + i * 4.2, h - 40 + 8 * math.sin(i * 1.9) * (1 if i % 3 else .4)) for i in range(17)]
        D.line([(a * k, b * k) for a, b in p], fill=235, width=int(1.4 * k))
    write(d, ink(w, h, dr), BLACK, .9)
    if stamp:
        def st(D, k, im):
            f = font("arialbd.ttf", 27 * k)
            L = Image.new("L", (int(D.textlength(stamp, font=f)) + 30 * k, 46 * k), 0)
            G = ImageDraw.Draw(L)
            G.rounded_rectangle([2 * k, 2 * k, L.width - 3 * k, L.height - 3 * k], 5 * k, outline=255, width=int(2.6 * k))
            G.text((L.width / 2, L.height / 2), stamp, font=f, fill=255, anchor="mm")
            L = L.rotate(17 + 6 * (seed % 3), expand=True, resample=Image.BICUBIC)
            im.paste(L, (int(w * k / 2 - L.width / 2), int(h * k * .60 - L.height / 2)), L)
        m = ink(w, h, st)
        worn = smooth(level(noise(h, w, 9, seed + 2, 3), .30, .52)) * (.55 + .5 * noise(h, w, 50, seed + 3, 2))
        write(d, m * worn, RED, 1.05)
    if hand: write(d, ink(w, h, hand), BLUE, .9)
    stain(d, seed + 6, (.72, .58, .38), .55, 130, .58, .7)
    put(name, d)

def calendar():
    x, y, w, h = A["calendar"]
    d = paper(w, h, (.52, .47, .36), 91, ((), ()), 1.2, .82, .8)
    G = {}
    def dr(D, k, im):
        q = np.random.default_rng(9)
        D.rectangle([10 * k, 12 * k, (w - 10) * k, 118 * k], fill=150)
        for i in range(30):
            cx = q.uniform(14, w - 14)
            hh = q.uniform(26, 84)
            D.polygon([(cx * k, (116 - hh) * k), ((cx - hh * .18) * k, 117 * k), ((cx + hh * .18) * k, 117 * k)],
                fill=int(q.uniform(170, 225)))
        D.rectangle([10 * k, 12 * k, (w - 10) * k, 40 * k], fill=70)
        f0, f1, f2 = font("georgiab.ttf", 27 * k), font("georgia.ttf", 12 * k), font("georgiab.ttf", 17 * k)
        D.text((w * k / 2, 124 * k), "OCTOBER", font=f0, fill=240, anchor="ma")
        cw = (w - 24) / 7
        for i, t in enumerate(("Mo", "Tu", "We", "Th", "Fr", "Sa", "Su")):
            D.text(((12 + cw * (i + .5)) * k, 158 * k), t, font=f1, fill=220, anchor="ma")
        D.line([(12 * k, 175 * k), ((w - 12) * k, 175 * k)], fill=190, width=k)
        for n in range(1, 32):
            c = (n + 1) % 7
            r = (n + 1) // 7
            X_, Y_ = 12 + cw * (c + .5), 196 + r * 33.5
            G[n] = (X_, Y_)
            D.text((X_ * k, Y_ * k), str(n), font=f2, fill=235, anchor="mm")
    write(d, ink(w, h, dr), (.05, .045, .045), .85)
    def pen(D, k, im):
        q = np.random.default_rng(19)
        # Thursday the 16th is the last day he crossed off
        for n in range(1, 17):
            X_, Y_ = G[n]
            a = q.uniform(8.5, 11.5)
            for s in (-1, 1):
                D.line([((X_ - a + q.uniform(-1.5, 1.5)) * k, (Y_ - s * a * .8 + q.uniform(-1.5, 1.5)) * k),
                    ((X_ + q.uniform(-1, 1)) * k, (Y_ + q.uniform(-1, 1)) * k),
                    ((X_ + a + q.uniform(-1.5, 1.5)) * k, (Y_ + s * a * .8 + q.uniform(-1.5, 1.5)) * k)], fill=235,
                    width=int(1.7 * k))
    write(d, ink(w, h, pen), BLUE, .95)
    def red(D, k, im):
        q = np.random.default_rng(29)
        f = font("segoeprb.ttf", 13 * k)
        # days 3, 5 and 7: he comes for the money
        for n in (19, 21, 23):
            X_, Y_ = G[n]
            for j in range(2):
                p = [(X_ + (14 + j + q.uniform(-1, 1)) * math.cos(t), Y_ + (12 + j + q.uniform(-1, 1)) * math.sin(t))
                    for t in np.linspace(.3 + j, 6.7 + j, 26)]
                D.line([(a * k, b * k) for a, b in p], fill=225, width=int(1.7 * k))
            D.text(((X_ + 13) * k, (Y_ + 6) * k), "$", font=f, fill=240, anchor="mm")
    write(d, ink(w, h, red), RED, 1.)
    stain(d, 95, (.70, .56, .36), .5, 160, .55, .7)
    put("calendar", d)

def scrap():
    x, y, w, h = A["scrap"]
    d = paper(w, h, (.47, .41, .29), 97, ((), (.5,)), 4.5, .88, 1.3)
    def dr(D, k, im):
        q = np.random.default_rng(3)
        f = font("segoeprb.ttf", 15.5 * k)
        for i in range(9):
            D.line([(4 * k, (20 + i * 19) * k), ((w - 4) * k, (20 + i * 19) * k)], fill=46, width=k)
        for i, t in enumerate(("The bite:", "3 mushrooms,", "boil, drink", "it hot.", "Before night.")):
            L = Image.new("L", (w * k, 30 * k), 0)
            ImageDraw.Draw(L).text((10 * k, 2 * k), t, font=f, fill=250)
            L = L.rotate(q.uniform(-1.5, 2.2), resample=Image.BICUBIC)
            im.paste(L, (int(q.uniform(0, 4) * k), int((22 + i * 27) * k)), L)
        D.text(((w - 34) * k, (h - 34) * k), "S.", font=f, fill=250)
        for j, cx in enumerate((22, 42, 62)):
            cy = h - 24
            D.pieslice([(cx - 9) * k, (cy - 9) * k, (cx + 9) * k, (cy + 7) * k], 180, 360, outline=240, width=int(1.4 * k))
            D.line([((cx - 2) * k, (cy - 1) * k), ((cx - 3) * k, (cy + 12) * k), ((cx + 4) * k, (cy + 12) * k),
                ((cx + 2) * k, (cy - 1) * k)], fill=240, width=int(1.4 * k))
    write(d, ink(w, h, dr), (.035, .035, .06), .92)
    stain(d, 98, (.55, .42, .25), .9, 70, .52, .66)
    put("scrap", d)

def map_():
    x, y, w, h = A["map"]
    d = paper(w, h, (.46, .41, .30), 101, ((.25, .5, .75), (.5,)), 2.5, .86, 1.)
    n = noise(h, w, 150, 102, 3)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    c = np.abs((n * 13) % 1 - .5)
    gy, gx = np.gradient(n * 13)
    g = np.hypot(gx, gy) + 1e-4
    con = np.clip(1.2 - np.abs(c) / g, 0, 1) * .45
    write(d, con, (.20, .12, .06), 1.)
    wood = smooth(level(noise(h, w, 120, 103, 3), .48, .54))
    d["col"] = lerp(d["col"], d["col"] * np.array([.72, .86, .62], np.float32), wood * .7)
    def riv(D, k, im):
        D.line([(a * k, b * k) for a, b in [(0, h * .62), (w * .14, h * .60), (w * .25, h * .70), (w * .40, h * .66),
            (w * .52, h * .78), (w * .70, h * .74), (w * .83, h * .86), (w, h * .84)]], fill=230, width=int(3.4 * k),
            joint="curve")
    write(d, ink(w, h, riv), (.10, .17, .22), .8)
    def road(D, k, im):
        p = [(w * .08, 0), (w * .16, h * .22), (w * .30, h * .33), (w * .46, h * .30), (w * .60, h * .42), (w * .80, h * .40),
            (w, h * .52)]
        for a, b in zip(p[:-1], p[1:]):
            for t in np.arange(0, 1, .16):
                D.line([((a[0] + (b[0] - a[0]) * t) * k, (a[1] + (b[1] - a[1]) * t) * k),
                    ((a[0] + (b[0] - a[0]) * (t + .1)) * k, (a[1] + (b[1] - a[1]) * (t + .1)) * k)], fill=230, width=int(1.9 * k))
        f = font("segoeprb.ttf", 14 * k)
        for t, u, v in (("old road", .40, .16), ("swamp", .30, .84), ("tracks", .70, .23), ("den?", .86, .62)):
            D.text((w * u * k, h * v * k), t, font=f, fill=245, anchor="mm")
        for u, v in ((.13, .44), (.42, .46), (.66, .56)):
            D.rectangle([(w * u - 4) * k, (h * v - 3) * k, (w * u + 4) * k, (h * v + 3) * k], fill=230)
    write(d, ink(w, h, road), (.05, .05, .07), .92)
    def red(D, k, im):
        for u, v in ((.62, .28), (.74, .33), (.79, .47), (.86, .74)):
            X_, Y_ = w * u, h * v
            [D.line([((X_ - 6) * k, (Y_ - s * 6) * k), ((X_ + 6) * k, (Y_ + s * 6) * k)], fill=240, width=int(2 * k))
                for s in (-1, 1)]
        D.ellipse([(w * .80) * k, (h * .55) * k, (w * .945) * k, (h * .84) * k], outline=235, width=int(2 * k))
    write(d, ink(w, h, red), RED, .95)
    stain(d, 106, (.68, .54, .34), .7, 120, .55, .69)
    put("map", d)

def tar():
    x, y, w, h = A["tar"]
    d = cloth("bitumen", w, h, 460, None, (.022, .021, .022), 1.2, .2)
    n = noise(h, w, 120, 111, 4)
    cr = np.abs(noise(h, w, 80, 112, 4) - .5)
    c = np.exp(-(cr / .012) ** 2)
    d["col"] = d["col"] * (.7 + .7 * n)[..., None] + (c * .05 * n)[..., None]
    bump(d, blur(noise(h, w, 60, 113, 3) * 8 - c * 4, .8), .9)
    d["rough"] = np.clip(.62 + .3 * n, .3, .95)
    d["alpha"] = frayed(h, w, 5, 114)
    put("tar", d)

# --- bunches of dried plants, head down -----------------------------------------------------------------------
def herb(name, kind, seed):
    x, y, w, h = A[name]
    k = 3
    q = np.random.default_rng(seed)
    C = Image.new("RGB", (w * k, h * k), (70, 62, 40))
    M = Image.new("L", (w * k, h * k), 0)
    DC, DM = ImageDraw.Draw(C), ImageDraw.Draw(M)
    Hh = Image.new("L", (w * k, h * k), 0)
    DH = ImageDraw.Draw(Hh)
    pal = dict(wort=((104, 92, 52), (86, 78, 44), (150, 112, 40)), mint=((84, 88, 58), (70, 76, 50), (96, 92, 66)),
        yarrow=((112, 98, 62), (92, 84, 54), (168, 150, 112)))[kind]
    def line(p, wd, c, z):
        p = [(a * k, b * k) for a, b in p]
        DC.line(p, fill=c, width=max(1, int(wd * k)))
        DM.line(p, fill=255, width=max(1, int(wd * k)))
        DH.line(p, fill=z, width=max(1, int(wd * k)))
    def leaf(cx, cy, a, l, wd, c, z):
        p = [(cx + math.cos(a) * l * t + math.cos(a + 1.57) * wd * math.sin(math.pi * t) * s,
            cy + math.sin(a) * l * t + math.sin(a + 1.57) * wd * math.sin(math.pi * t) * s)
            for s, ts in ((1, np.linspace(0, 1, 7)), (-1, np.linspace(1, 0, 7))) for t in ts]
        p = [(a_ * k, b_ * k) for a_, b_ in p]
        DC.polygon(p, fill=c)
        DM.polygon(p, fill=255)
        DH.polygon(p, fill=z)
        DC.line([(cx * k, cy * k), ((cx + math.cos(a) * l) * k, (cy + math.sin(a) * l) * k)], fill=tuple(int(v * .7) for v in c),
            width=k)
    v = lambda c, s: tuple(int(min(255, max(0, t * s))) for t in c)
    for n in range(30):
        s = q.uniform(.55, 1.15)
        z = int(q.uniform(70, 250))
        L = h * q.uniform(.62, .95)
        spread = q.normal(0, .23)
        p = [(w * .5 + q.uniform(-7, 7), 0)]
        bend = q.uniform(-.1, .1)
        m = 14
        for i in range(1, m + 1):
            t = i / m
            p.append((w * .5 + p[0][0] - w * .5 + w * (spread * t ** 1.4 + bend * t * t) * 1.05, L * t))
        line(p, q.uniform(1.6, 2.6), v(pal[0], s), z)
        for i in range(3, m + 1):
            cx, cy = p[i]
            dirn = math.atan2(p[i][1] - p[i - 1][1], p[i][0] - p[i - 1][0])
            if kind in ("wort", "mint") and i < m - 1:
                for sd in (-1, 1):
                    if q.random() < (.85 if kind == "mint" else .6):
                        leaf(cx, cy, dirn + sd * q.uniform(.5, 1.15), q.uniform(13, 27) * (1.25 if kind == "mint" else .8),
                            q.uniform(3.5, 6.5) * (1.3 if kind == "mint" else .55), v(pal[1], s * q.uniform(.75, 1.25)),
                            min(255, z + int(q.uniform(-30, 30))))
            if kind == "wort" and i > m * .62:
                for j in range(3):
                    r = q.uniform(2.4, 4.6)
                    a, b = cx + q.normal(0, 8), cy + q.normal(0, 8)
                    line([(cx, cy), (a, b)], 1, v(pal[0], s), z)
                    DC.ellipse([(a - r) * k, (b - r) * k, (a + r) * k, (b + r) * k], fill=v(pal[2], s * q.uniform(.6, 1.2)))
                    DM.ellipse([(a - r) * k, (b - r) * k, (a + r) * k, (b + r) * k], fill=255)
                    DH.ellipse([(a - r) * k, (b - r) * k, (a + r) * k, (b + r) * k], fill=min(255, z + 20))
            if kind == "yarrow" and i == m:
                for j in range(26):
                    a = q.uniform(-1.05, 1.05)
                    e = (cx + math.sin(a) * 24 + spread * 10, cy + 5 + math.cos(a) * 13)
                    line([p[-3], e], .9, v(pal[0], s), z)
                    r = q.uniform(2, 3.8)
                    DC.ellipse([(e[0] - r) * k, (e[1] - r) * k, (e[0] + r) * k, (e[1] + r) * k],
                        fill=v(pal[2], s * q.uniform(.55, 1.15)))
                    DM.ellipse([(e[0] - r) * k, (e[1] - r) * k, (e[0] + r) * k, (e[1] + r) * k], fill=255)
                    DH.ellipse([(e[0] - r) * k, (e[1] - r) * k, (e[0] + r) * k, (e[1] + r) * k], fill=min(255, z + 20))
            if kind == "yarrow" and i < m - 2 and q.random() < .6:
                leaf(cx, cy, dirn + q.choice([-1, 1]) * q.uniform(.4, .9), q.uniform(16, 30), 2.4, v(pal[1], s), z)
    c = np.asarray(C.resize((w, h), Image.LANCZOS), np.float32) / 255
    a = np.asarray(M.resize((w, h), Image.LANCZOS), np.float32) / 255
    z = np.asarray(Hh.resize((w, h), Image.LANCZOS), np.float32) / 255
    d = base(h, w, (.1, .1, .1), .93)
    d["col"] = s2l(c) * .62 * (.45 + .75 * z)[..., None] * (.75 + .5 * noise(h, w, 6, seed, 2))[..., None]
    bump(d, blur(z, .8) * 6, .9)
    d["ao"] = np.clip(.35 + .8 * z, 0, 1)
    d["alpha"] = level(a, .3, .7).astype(np.float32)
    put(name, d)
if __name__ == "__main__":
    rug()
    wool("blanket", (.135, .118, .096), ((.045, .085, (.150, .036, .030)), (.105, .125, (.150, .036, .030)),
        (.90, .93, (.150, .036, .030))), 131, 0, 390)
    curtain()
    coat()
    pack()
    sock()
    towel()
    mat()
    fringe()
    tuft()
    # the blanket of the bunk: a plaid, two repeats each way
    x, y, w, h = A["bed"]
    d = cloth("Fabric034", w, h, 700, .6, (.10, .085, .07), .8, .1)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    f = noise(h, w, 3, 141, 2)
    def bars(t, n):
        c = np.ones(t.shape + (3,), np.float32) * np.array([.105, .088, .066], np.float32)
        z = (t * n) % 1
        for a, b, q in ((.0, .34, (.085, .026, .024)), (.40, .46, (.030, .034, .036)), (.62, .92, (.040, .050, .040)),
                (.75, .79, (.22, .175, .085))):
            m = smooth(level((b - a) / 2 - np.abs(z - (a + b) / 2), -.006, .006))
            c = lerp(c, np.ones_like(c) * np.array(q, np.float32), m)
        return c
    tw = ((xx + yy) % 5 < 2.5).astype(np.float32)
    c = lerp(bars(xx / w, 2), bars(yy / h, 1.5385), tw)
    d["col"] = c * (.62 + .7 * f)[..., None] * (.8 + .4 * noise(h, w, 170, 142, 3))[..., None] * .9
    d["rough"][:] = .96
    bump(d, blur(f * 1.6 + tw * .7 + noise(h, w, 10, 143, 2) * 2, .5), 1.)
    d["alpha"][:] = 1
    put("bed", d)
    news("news0", ["Wolves near the villages again", "Rain until the weekend", "Cash today. Loans against collateral", "NOTICES",
        "Firewood for sale"], 151)
    news("news1", ["Sawmill closes its doors", "The old road is washed out", "Two hikers still missing", "Weather", "NOTICES"],
        161)
    note("note0", 171, "FINAL NOTICE", ["To: Stepan Huk", "Debt: $480", "Paid: $0", "", "-", "Next visit: day 3", "-"], "OVERDUE")
    note("note1", 172, "REMINDER", ["To: Stepan Huk", "Debt: $350", "Paid: $40", "", "-", "-", "Next visit: day 5"], "OVERDUE")
    note("note2", 173, "LOAN AGREEMENT", ["Name: Stepan Huk", "Work: ranger", "Sum: $300", "", "-", "-", "-"], None)
    calendar()
    scrap()
    map_()
    tar()
    herb("herb0", "wort", 181)
    herb("herb1", "mint", 182)
    herb("herb2", "yarrow", 183)
    S.save()
    q = S.col * (S.alpha[..., None] * .9 + .1)
    show("../look/t_cloth.jpg", cv2.resize(q, (1400, 1400), interpolation=cv2.INTER_AREA), 90)
