# DH_CABIN_PROPS: small things. CC0 scans keep their own uv square, scaled into a cell; the rest is painted here.
from tex_lib import *
from atlas import PROPS as A
from PIL import Image, ImageDraw
import math
S = Sheet("DH_CABIN_PROPS")

def base(h, w, col, rough=.8, metal=0.):
    return dict(col=np.ones((h, w, 3), np.float32) * np.asarray(col, np.float32),
        nor=np.dstack([np.zeros((h, w)), np.zeros((h, w)), np.ones((h, w))]).astype(np.float32),
        rough=np.full((h, w), rough, np.float32), ao=np.ones((h, w), np.float32), metal=np.full((h, w), metal, np.float32))

def bump(d, H, k=1.):
    d["nor"] = add_normal(d["nor"], slope(np.asarray(H, np.float32), k))
    return d

def put(name, d):
    x, y, w, h = A[name]
    d["col"] = np.clip(d["col"], 0, 1)
    S.put(d, x, y, 4)

def grid(name):
    x, y, w, h = A[name]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    return w, h, xx, yy

def ink(w, h, draw, k=4):
    im = Image.new("L", (w * k, h * k), 0)
    draw(ImageDraw.Draw(im), k)
    return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255

def scan(cell, model, key, dark=1., sat=1., grime=.35, rough=0.):
    x, y, w, h = A[cell]
    b = paths.source(model)["path"] + "/textures/" + key
    c = s2l(read(b + "_diff_2k.jpg")[..., :3])
    a = read(b + "_arm_2k.jpg")
    n = read(b + "_nor_gl_2k.jpg")[..., :3] * 2 - 1
    q = lambda i: cv2.resize(i, (w, h), interpolation=cv2.INTER_AREA)
    c, a, n = q(c), q(a), q(n)
    l = lum(c)[..., None]
    c = l + (c - l) * sat
    g = noise(h, w, w * .35, len(cell), 4)
    c = c * dark * (1 - grime * smooth(level(g, .42, .75)) - grime * .5 * (1 - a[..., 0]))[..., None]
    put(cell, dict(col=np.clip(c, 0, 1), nor=n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-5),
        rough=np.clip(a[..., 1] + rough + .1 * (g - .5), .08, 1), ao=a[..., 0], metal=a[..., 2]))

for c, m, k, d, s, g, r in (("suitcase", "vintage_suitcase", "vintage_suitcase_01", .8, .8, .45, .1),
        ("boots", "rubber_boots", "rubber_boots_dirty", .9, .8, .3, .05),
        ("hat", "fishermans_hat", "fishermans_hat", .62, .55, .4, .05),
        ("oval", "hanging_picture_frame_03", "hanging_picture_frame_03", .62, .8, .35, .12),
        ("bucket", "wooden_bucket_01", "wooden_bucket_01", .72, .5, .35, .05),
        ("basket", "wicker_basket_01", "wicker_basket_01", .7, .8, .3, 0),
        ("bowl", "wooden_bowl_01", "wooden_bowl_01", .7, .75, .4, .05), ("jug", "metal_jug", "metal_jug", .75, .9, .4, .1),
        ("dustpan", "dustpan", "dustpan", .75, .8, .5, .1), ("clock", "alarm_clock_01", "alarm_clock_01", .7, .8, .4, .1),
        ("cutting", "wooden_cutting_board", "wooden_cutting_board", .72, .75, .35, .1),
        ("bark", "bark_debris_01", "bark_debris_01", .85, .9, .2, 0), ("spoon", "wooden_spoon", "wooden_spoon", .75, .8, .4, .05),
        ("onion", "yellow_onion", "yellow_onion", .85, .95, .2, .05), ("specs", "round_spectacles", "round_spectacles", .8, 1, .2,
        .05), ("stool", "wooden_stool_02", "wooden_stool_02", .62, .6, .4, .08)):
    scan(c, m, k, d, s, g, r)
# --- zinc sheet: spangle, dents, rust along the hem, burnt middle
w, h, xx, yy = grid("tin")
R = np.random.default_rng(2)
P = np.ones((h, w), np.uint8)
n_ = 5200
P[R.integers(0, h, n_), R.integers(0, w, n_)] = 0
_, lab = cv2.distanceTransformWithLabels(P, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
sp = R.random(lab.max() + 1).astype(np.float32)[lab]
sp = blur(sp, .8)
n1, n2, n3 = noise(h, w, 260, 3, 4), noise(h, w, 60, 4, 4), noise(h, w, 6, 5, 3)
d = base(h, w, (.165, .165, .160), .5, .85)
d["col"] *= (.72 + .30 * sp + .35 * (n1 - .5))[..., None]
e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy))
rust = smooth(level(n2 + .20 * np.exp(-e / 26) + .25 * smooth(level(yy / h, .75, 1)), .60, .74))
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.080, .043, .027], np.float32) * (.5 + .9 * n3)[..., None], rust)
d["metal"] = .85 * (1 - rust)
sm = smooth(level(n1, .35, .8))
d["col"] *= (1 - .45 * sm)[..., None]
d["rough"] = np.clip(.40 + .10 * sp + .4 * rust + .2 * sm, .2, .95)
bump(d, blur(noise(h, w, 150, 6, 3) * 16 + n2 * 4, 1.5) + rust * n3 * 1.5)
d["ao"] = 1 - .2 * sm
put("tin", d)

# --- enamel plates
def enamel(cell, rim, seed):
    w, h, xx, yy = grid(cell)
    q = np.hypot(xx - w / 2 + .5, yy - h / 2 + .5) / (w / 2)
    d = base(h, w, (.56, .545, .49), .16)
    n, f = noise(h, w, 70, seed, 4), noise(h, w, 5, seed + 1, 2)
    d["col"] *= (.86 + .22 * n)[..., None]
    b = smooth(level(q, rim - .012, rim + .012))
    d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.020, .034, .088], np.float32) * (.7 + .5 * n)[..., None], b)
    H = np.zeros((h, w), np.float32)
    r = np.random.default_rng(seed)
    for i in range(16):
        a, t = r.uniform(0, 6.28), (r.uniform(.90, 1.0) if i < 10 else r.uniform(.1, .85))
        cx, cy = w / 2 + math.cos(a) * t * w / 2, h / 2 + math.sin(a) * t * w / 2
        rr = r.uniform(2.5, 9 if i < 10 else 5)
        z = np.hypot(xx - cx, yy - cy) + (noise(h, w, 6, seed + i, 2) - .5) * 5
        m = smooth(level(rr - z, -.6, .6))
        ru = np.exp(-np.maximum(z - rr, 0) / 3) * .5
        d["col"] = lerp(d["col"], d["col"] * np.array([.6, .38, .22], np.float32), ru * (1 - m))
        d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.030, .017, .012], np.float32) * (.5 + f)[..., None], m)
        d["rough"] = lerp(d["rough"], np.full((h, w), .7, np.float32), m)
        H -= m * 1.4
    sc = smooth(level(noise(h, w, 3, seed + 60, 2, 9, .5), .74, .85)) * .3
    d["rough"] = d["rough"] + sc * .4 + .22 * smooth(level(n, .5, .8))
    d["col"] = lerp(d["col"], d["col"] * np.array([.72, .60, .42], np.float32),
        smooth(level(noise(h, w, 50, seed + 61, 4), .56, .74)) * .6)
    bump(d, H, 1.)
    put(cell, d)

enamel("plate", .925, 11)
enamel("plateback", 1.2, 31)
# --- bottle, wrapped once round: base, belly, shoulder, neck; scraps of a paper label; wax that ran down
w, h, xx, yy = grid("bottle")
v = 1 - yy / h
n, f = noise(h, w, 50, 41, 4), noise(h, w, 4, 42, 2)
d = base(h, w, (.010, .017, .008), .10)
d["col"] *= (.7 + .6 * n)[..., None]
dust = smooth(level(n + .3 * (1 - v), .55, .85))
d["col"] += (dust * .035)[..., None] * np.array([1, .92, .75], np.float32)
d["rough"] = .08 + .45 * dust
u = xx / w
lb = smooth(level(np.minimum(np.minimum(u - .12, .62 - u) * w, np.minimum(v - .16, .47 - v) * h) - 12 * noise(h, w, 24, 43, 3)
    + 3, 0, 1.))

d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.30, .25, .165], np.float32) * (.6 + .6 * n)[..., None], lb)
d["rough"] = lerp(d["rough"], np.full((h, w), .85, np.float32), lb)
col_ = noise(1, w, 22, 44, 2)[0][None].repeat(h, 0)
wx = smooth(level(v - (1.02 - .42 * smooth(level(col_, .3, .85))), 0, .012))
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.46, .41, .30], np.float32) * (.8 + .3 * f)[..., None], wx)
d["rough"] = lerp(d["rough"], np.full((h, w), .42, np.float32), wx)
bump(d, lb * .8 + blur(wx, 1.6) * 5, 1.)
put("bottle", d)
for c, k in (("candle", 51), ("wax", 52)):
    w, h, xx, yy = grid(c)
    n = noise(h, w, 30, k, 4)
    d = base(h, w, (.47, .42, .31), .40)
    d["col"] *= (.72 + .5 * n)[..., None]
    bump(d, noise(h, w, 18, k + 5, 2, .5, 2.4) * 4, 1.)
    put(c, d)
# --- cracked mirror
w, h, xx, yy = grid("mirror")
R = np.random.default_rng(61)
n = noise(h, w, 60, 62, 4)
e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy))
d = base(h, w, (.50, .52, .52), .05, 1.)
c0 = np.array([w * .66, h * .30])
CR = []

def crack(D, k):
    for i in range(9):
        a = i * .72 + R.uniform(-.25, .25)
        p = [tuple(c0)]
        while 0 < p[-1][0] < w and 0 < p[-1][1] < h:
            a += R.uniform(-.16, .16)
            s = R.uniform(8, 20)
            p.append((p[-1][0] + math.cos(a) * s, p[-1][1] + math.sin(a) * s))
        D.line([(x * k, y * k) for x, y in p], fill=255, width=max(1, int(.9 * k)))
        CR.append(p)

m = ink(w, h, crack)
foxed = smooth(level(n + .55 * np.exp(-e / 14), .66, .84))
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.030, .026, .022], np.float32), np.maximum(foxed, m * .9))
d["metal"] = 1 - np.maximum(foxed, m)
d["rough"] = np.clip(.05 + .55 * foxed + .3 * m + .16 * smooth(level(noise(h, w, 80, 63, 4), .5, .75)), .04, .9)
an = np.arctan2(yy - c0[1], xx - c0[0])
sec = np.floor((an + math.pi) / .72).astype(int)
tilt = np.random.default_rng(5).normal(0, .022, (12, 2)).astype(np.float32)
d["nor"][..., 0] += tilt[sec % 12, 0]
d["nor"][..., 1] += tilt[sec % 12, 1]
bump(d, -m * 1.2, 1.)
put("mirror", d)

# --- photographs: sun and damp took the faces
def photo(cell, seed, people, house):
    w, h, xx, yy = grid(cell)
    k = 4
    im = Image.new("L", (w * k, h * k), 150)
    D = ImageDraw.Draw(im)
    R = np.random.default_rng(seed)
    D.rectangle([0, 0, w * k, h * .5 * k], fill=178)
    for i in range(18):
        cx = R.uniform(0, w)
        hh = R.uniform(.25, .5) * h
        D.polygon([(cx * k, (h * .62 - hh) * k), ((cx - hh * .2) * k, h * .66 * k), ((cx + hh * .2) * k, h * .66 * k)],
            fill=int(R.uniform(105, 140)))
    if house:
        D.rectangle([w * .08 * k, h * .34 * k, w * .62 * k, h * .66 * k], fill=112)
        D.polygon([(w * .02 * k, h * .35 * k), (w * .35 * k, h * .17 * k), (w * .68 * k, h * .35 * k)], fill=92)
        D.rectangle([w * .18 * k, h * .42 * k, w * .28 * k, h * .53 * k], fill=60)
    for cx, s, t in people:
        H = h * s
        y0 = h * .93
        x = w * cx
        D.ellipse([(x - H * .075) * k, (y0 - H) * k, (x + H * .075) * k, (y0 - H * .80) * k], fill=196)
        D.polygon([((x - H * .15) * k, (y0 - H * .76) * k), ((x + H * .15) * k, (y0 - H * .76) * k),
            ((x + H * .17) * k, (y0 - H * .3) * k), ((x - H * .17) * k, (y0 - H * .3) * k)], fill=t)
        D.rectangle([(x - H * .11) * k, (y0 - H * .34) * k, (x - H * .015) * k, y0 * k], fill=t - 14)
        D.rectangle([(x + H * .015) * k, (y0 - H * .34) * k, (x + H * .11) * k, y0 * k], fill=t - 14)
        D.rectangle([(x - H * .1) * k, (y0 - H * 1.02) * k, (x + H * .1) * k, (y0 - H * .955) * k], fill=t)
    l = blur(np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255, 1.5)
    n = noise(h, w, 80, seed + 1, 4)
    l = .60 + (l - .60) * (.46 - .22 * n)
    l += (noise(h, w, 1.6, seed + 2, 1) - .5) * .035
    bl = np.zeros((h, w), np.float32)
    for cx, s, t in people:
        bl = np.maximum(bl, np.exp(-(np.hypot(xx - w * cx - 3, yy - (h * .93 - h * s * .89)) / (h * .066)) ** 2))
    l = lerp(l, np.full((h, w), .73, np.float32), np.clip(bl * 1.1, 0, 1))
    da = smooth(level(noise(h, w, 100, seed + 4, 4), .55, .68))
    l = lerp(l, l * .5 + .37, da)
    c = s2l(np.dstack([l * 1.02, l * .92, l * .74])) * .82
    e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy))
    bo = smooth(level(9 - e, -.6, .6))
    c = lerp(c, np.ones_like(c) * np.array([.42, .37, .27], np.float32) * (.8 + .3 * n)[..., None], bo)
    d = base(h, w, (1, 1, 1), .42)
    d["col"] = c.astype(np.float32)
    d["rough"] = np.clip(.34 + .4 * da + .1 * n, .2, .9)
    cr = np.exp(-((xx * .5 + yy - h * .75 + (noise(h, w, 60, seed + 9, 2) - .5) * 10) / 1.) ** 2)
    d["col"] *= (1 - .3 * cr)[..., None]
    bump(d, blur(noise(h, w, 90, seed + 7, 2) * 9 - cr * 2, 1.), 1.)
    put(cell, d)

photo("photo1", 71, ((.40, .56, 62), (.62, .52, 84)), True)
photo("photo2", 81, ((.34, .58, 58), (.52, .60, 66), (.71, .46, 90)), False)
# --- wood strips and turned things
OLD = src("old_planks_02", 1024)
OLD = rot(OLD)
BR = src("weathered_brown_planks", 1024)

def wood(cell, tone, yo, dark=0., rough=.62):
    w, h, xx, yy = grid(cell)
    d = crop(BR if cell == "frame2" else OLD, 300, yo, w, h)
    d = {k: v.copy() for k, v in d.items() if k in ("col", "nor", "rough", "ao", "metal")}
    d["col"] = tint(d["col"], tone, .9, .3) * (1 - dark * noise(h, w, 60, yo, 3))[..., None]
    d["rough"] = np.clip(rough + (d["rough"] - d["rough"].mean()), .3, .95)
    return d, w, h, xx, yy

d, w, h, xx, yy = wood("rail", (.130, .096, .066), 210, .4)
put("rail", d)
d, w, h, xx, yy = wood("frame2", (.045, .026, .015), 60, .4, .42)
g = np.exp(-((yy / h - .80) / .05) ** 2)
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.22, .15, .06], np.float32),
    g * smooth(level(noise(h, w, 20, 5, 3), .35, .6)))

put("frame2", d)
# --- dried slices: a cut mushroom, skin outside, gills inside
w, h, xx, yy = grid("slice")
n, f = noise(h, w, 40, 91, 4), noise(h, w, 4, 92, 2)
d = base(h, w, (.34, .26, .15), .86)
d["col"] *= (.55 + .8 * n)[..., None] * (.85 + .3 * f)[..., None]
q = np.hypot(xx - w / 2, yy - h / 2) / (w / 2)
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.10, .058, .030], np.float32), smooth(level(q, .74, .95)))
bump(d, blur(noise(h, w, 22, 93, 3) * 9, 1.), 1.)
put("slice", d)
w, h, xx, yy = grid("shroom")
n, f = noise(h, w, 60, 95, 4), noise(h, w, 4, 96, 2)
d = base(h, w, (.12, .060, .028), .6)
lo = yy > h * .5
d["col"] = np.where(lo[..., None], np.array([.36, .30, .20], np.float32),
    np.array([.115, .058, .028], np.float32)) * (.55 + .9 * n)[..., None]

bump(d, noise(h, w, 18, 97, 3, 1, 2) * 5, 1.)
put("shroom", d)

# --- ropes: twisted strands running along u
def rope(cell, turns, tone, fuzz, seed):
    w, h, xx, yy = grid(cell)
    t = (yy + .5) / h
    ph = xx / w * turns + t * 1.0
    s = np.abs(np.sin(ph * math.pi)) ** .55
    fi = noise(h, w, 2.2, seed, 2, 5, .8)
    n = noise(h, w, 80, seed + 1, 3)
    d = base(h, w, tone, .93)
    d["col"] *= (.30 + .85 * s)[..., None] * (.72 + .55 * fi)[..., None] * (.75 + .5 * n)[..., None]
    bump(d, s * h * .13 + fi * fuzz, 1.)
    d["ao"] = np.clip(.35 + .75 * s, 0, 1)
    put(cell, d)

rope("rope", 30, (.255, .195, .115), 1.0, 101)
rope("twine", 74, (.29, .235, .15), .5, 103)
rope("redline", 90, (.30, .020, .016), .4, 105)
w, h, xx, yy = grid("nail")
q = np.hypot(xx - w / 2, yy - h / 2) / (w / 2)
n = noise(h, w, 9, 111, 3)
d = base(h, w, (.060, .040, .030), .62, .55)
d["col"] *= (.5 + n)[..., None]
bump(d, np.sqrt(np.clip(1 - q * q, 0, 1)) * 4 + n * 2, 1.)
put("nail", d)
w, h, xx, yy = grid("iron")
n, f = noise(h, w, 60, 121, 4), noise(h, w, 7, 122, 3)
d = base(h, w, (.040, .038, .036), .52, .75)
ru = smooth(level(n, .52, .72))
d["col"] = lerp(d["col"] * (.6 + .8 * f)[..., None], np.ones_like(d["col"]) * np.array([.066, .036, .023], np.float32)
    * (.5 + f)[..., None], ru)

d["metal"] = .75 * (1 - ru)
d["rough"] = .46 + .34 * ru + .1 * f
bump(d, blur(noise(h, w, 20, 123, 3) * 5 + f * 1.4, .6), 1.)
put("iron", d)
w, h, xx, yy = grid("bristle")
st = noise(h, w, 3, 131, 2, 40, .7)
n = noise(h, w, 70, 132, 3)
d = base(h, w, (.235, .165, .075), .82)
d["col"] *= (.35 + .95 * st)[..., None] * (.65 + .7 * n)[..., None]
bump(d, st * 3.2, 1.)
d["ao"] = np.clip(.4 + .8 * st, 0, 1)
put("bristle", d)
L = src("brown_leather", 1100)
w, h, xx, yy = grid("strap")
d = crop(L, 40, 90, w, h)
d = {k: v.copy() for k, v in d.items() if k in ("col", "nor", "rough", "ao", "metal")}
n = noise(h, w, 60, 141, 3)
d["col"] = tint(d["col"], (.060, .036, .022), .9, .2) * (.6 + .8 * n)[..., None]
e = np.minimum(yy, h - 1 - yy)
sti = np.exp(-((e - 5) / 1.) ** 2) * (np.sin(xx * .75) > -.2)
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.20, .16, .10], np.float32), sti * .6)
d["rough"] = np.clip(.5 + .3 * n, .3, .9)
bump(d, 2.4 * smooth(level(e, 0, 4)) + sti * .6, 1.)
put("strap", d)
S.save()
show("../look/t_props.jpg", cv2.resize(S.col, (1300, 1300), interpolation=cv2.INTER_AREA), 90)
