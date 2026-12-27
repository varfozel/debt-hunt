# DH_CABIN_GRIME: what years left on walls and floor. Alpha blended shells, so alpha is how much of it lies there.
from tex_lib import *
from atlas import GRIME as A
from PIL import Image, ImageDraw
import math
S = Sheet("DH_CABIN_GRIME", alpha=True, base=(.05, .045, .04))
def base(h, w, col, rough=.9): return dict(col=np.ones((h, w, 3), np.float32) * np.asarray(col, np.float32), nor=np.dstack([np.zeros((h, w)), np.zeros((h, w)), np.ones((h, w))]).astype(np.float32), rough=np.full((h, w), rough, np.float32), ao=np.ones((h, w), np.float32), metal=np.zeros((h, w), np.float32))
def bump(d, H, k=1.): d["nor"] = add_normal(d["nor"], slope(np.asarray(H, np.float32), k)); return d
def put(name, d, a): x, y, w, h = A[name]; S.put(d, x, y, 0, np.clip(a, 0, 1).astype(np.float32)); X0, Y0, X1, Y1 = x - 4, y - 4, x + w + 4, y + h + 4; m = d["col"].mean((0, 1)); r = S.col[max(Y0, 0):Y1, max(X0, 0):X1]; k = np.ones(r.shape[:2], bool); k[min(y, 4):min(y, 4) + h, min(x, 4):min(x, 4) + w] = False; r[k] = m
def grid(name): x, y, w, h = A[name]; yy, xx = np.mgrid[0:h, 0:w].astype(np.float32); return w, h, xx, yy, xx / w, 1 - yy / h
def soft(u, v, a=.12, b=.12): return smooth(np.clip(np.minimum(u, 1 - u) / a, 0, 1)) * smooth(np.clip(np.minimum(v, 1 - v) / b, 0, 1))
def ink(w, h, draw, k=4): im = Image.new("L", (w * k, h * k), 0); draw(ImageDraw.Draw(im), k); return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255
# old whitewash: thick below the roof, worn through where hands and furniture went, cracked, with runs
def frame_(name, k=4):
    """edge pixels go on outside of the cell, so that two cells can meet"""
    x, y, w, h = A[name]
    for f in (S.col, S.nor, S.alpha, S.mask) if hasattr(S, "mask") else [v for v in vars(S).values() if isinstance(v, np.ndarray) and v.shape[:2] == S.col.shape[:2]]:
        f[y:y + h, x - k:x] = f[y:y + h, x:x + 1]; f[y:y + h, x + w:x + w + k] = f[y:y + h, x + w - 1:x + w]; f[y - k:y, x - k:x + w + k] = f[y:y + 1, x - k:x + w + k]; f[y + h:y + h + k, x - k:x + w + k] = f[y + h - 1:y + h, x - k:x + w + k]
w, h, *_ = grid("white0"); w *= 2; yy, xx = np.mgrid[0:h, 0:w].astype(np.float32); u, v = xx / w, 1 - yy / h
n1, n2, n3, n4 = noise(h, w, 330, 1, 5), noise(h, w, 100, 2, 5), noise(h, w, 20, 3, 4), noise(h, w, 3, 4, 2); d = base(h, w, (.43, .415, .365), .93); d["col"] *= (.72 + .34 * n1 + .22 * (n2 - .5) + .10 * (n4 - .5))[..., None]
run = noise(h, w, 28, 5, 4, .6, 12.); d["col"] = lerp(d["col"], d["col"] * np.array([.70, .58, .42], np.float32), smooth(level(run, .55, .75)) * .55); brush = noise(h, w, 5, 6, 2, .7, 7); worn = noise(h, w, 24, 9, 4, .7, 8.)
c = .36 * n1 + .26 * n2 + .20 * n3 + .18 * worn + .36 * (v - .42) - .46 * (1 - smooth(level(u + .05 * (n1 - .5), .0, .085))); grain = noise(h, w, 4.5, 7, 3, .55, 26.)
# lime breaks into small plates along the grain; the thinner the coat, the more of them are gone, and the wood shows through the brush strokes first
p1, e1 = plates(h, w, 13, 46, 8); p2, e2 = plates(h, w, 5, 13, 9); hold = level(c, .36, .60); on = smooth(level(hold * 1.5 - .78 * p1 - .20 * p2 + .10, -.03, .03)); rim = on * (1 - smooth(level(e1, .3, 1.6))); thin = smooth(level(grain + .55 * hold, .38, .84))
cr = (1 - smooth(level(e1, .05, .75))) * smooth(level(noise(h, w, 34, 10, 3, .7, 2.) + .55 * (1 - hold) - .25 * hold, .52, .80)); al = on * (.42 + .58 * thin) * (.74 + .26 * smooth(level(n2, .3, .6))) * (1 - .38 * cr)
al = np.maximum(al, .20 * smooth(level(c, .28, .44)) * (.4 + brush) * smooth(level(u, .02, .10))); bump(d, blur(on * (1.5 + .8 * (p1 - .5)) - cr * .35, .55) + brush * .7 + rim * .25, 1.); d["col"] *= (1 + .10 * (p1 - .5) * on)[..., None]; al = np.clip(al * .93, 0, 1)
for i in (0, 1): put("white%d" % i, {k: x[:, i * w // 2:(i + 1) * w // 2] for k, x in d.items()}, al[:, i * w // 2:(i + 1) * w // 2]); frame_("white%d" % i)
# soot: rises, spreads, thins out
w, h, xx, yy, u, v = grid("soot"); n1, n2 = noise(h, w, 170, 11, 5), noise(h, w, 34, 12, 4, .8, 2.2); wd = .17 + .27 * v ** .8; k = np.exp(-(np.abs(u - .5 - .06 * (n1 - .5)) / wd) ** 2.2) * smooth(level(v, 0, .10)) * (1 - smooth(level(v, .52, 1.))); a = np.clip(k * (.62 + .75 * (n1 - .3) + .35 * (n2 - .5)), 0, 1) * soft(u, v, .1, .03); d = base(h, w, (.0105, .0092, .0082), .97); put("soot", d, a * .93)
w, h, xx, yy, u, v = grid("sootring"); q = np.hypot(u - .5, v - .5) * 2; n1 = noise(h, w, 80, 21, 4); put("sootring", base(h, w, (.011, .010, .009), .97), np.clip((1 - smooth(level(q + .35 * (n1 - .5), .30, .95))) * .92, 0, 1) * (q < 1))
# greasy dark patches where hands reach
for c, sd in (("hand0", 31), ("hand1", 37)):
    w, h, xx, yy, u, v = grid(c); R = np.random.default_rng(sd); n1, n2 = noise(h, w, 120, sd, 4), noise(h, w, 24, sd + 1, 4); q = np.hypot((u - .5) * 1.9, (v - .5) * 1.7); a = (1 - smooth(level(q + .7 * (n1 - .5), .25, .95))) * (.42 + .4 * n2)
    def pr(D, k):
        for i in range(8):
            cx, cy, t = R.uniform(.2, .8) * w, R.uniform(.25, .75) * h, R.uniform(-.5, .5) - 1.57; D.ellipse([(cx - 14) * k, (cy - 16) * k, (cx + 14) * k, (cy + 16) * k], fill=int(R.uniform(60, 130)))
            for j in range(4): b = t + (j - 1.5) * .23; x1, y1 = cx + math.cos(b) * 20, cy + math.sin(b) * 20; l = R.uniform(24, 36); D.line([(x1 * k, y1 * k), ((x1 + math.cos(b) * l) * k, (y1 + math.sin(b) * l) * k)], fill=int(R.uniform(80, 170)), width=8 * k)
    p = blur(ink(w, h, pr, 2), 2.2) * (.35 + .8 * noise(h, w, 5, sd + 5, 2)); d = base(h, w, (.030, .023, .016), .55); d["rough"] = .50 + .3 * n2; put(c, d, np.maximum(a * .85, p * .75) * soft(u, v, .08, .08))
# floor: worn pale, scratched along the boards
# the way from the door: pale in the middle, dirt trodden in at the sides, open ends fade
w, h, xx, yy, u, v = grid("path"); n1, n2, n3, st = noise(h, w, 230, 51, 5), noise(h, w, 60, 52, 4, 2., .7), noise(h, w, 7, 53, 3), noise(h, w, 3, 54, 2, 30, .7); m = 1 - smooth(level(np.abs(v - .5) * 2 + .55 * (n1 - .5), .28, .80)); a1 = m * (.26 + .42 * n2 + .32 * smooth(level(st, .58, .8))); s_ = smooth(level(np.abs(v - .5) * 2 + .5 * (n1 - .5), .42, .66)) * (1 - smooth(level(np.abs(v - .5) * 2 + .4 * (n1 - .5), .70, .98))); mud = np.maximum(s_ * .34 * (.5 + n2), smooth(level(noise(h, w, 46, 55, 4), .60, .74)) * .5 * (1 - smooth(level(np.abs(v - .5) * 2, .5, .95)))); d = base(h, w, (.185, .152, .112), .74); d["col"] *= (.7 + .6 * n2)[..., None]; d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.038, .030, .021], np.float32) * (.6 + .8 * n3)[..., None], np.clip(mud / np.maximum(mud + a1, 1e-3), 0, 1)); d["rough"] = np.clip(.68 + .24 * mud + .1 * n3, .4, 1); bump(d, mud * n3 * 5, .8); put("path", d, np.clip(np.maximum(a1, mud), 0, .86) * soft(u, v, .16, .05))
# ash: pale drift with coals and splinters
w, h, xx, yy, u, v = grid("ash"); R = np.random.default_rng(61); n1, n2, n3 = noise(h, w, 100, 61, 5), noise(h, w, 16, 62, 4), noise(h, w, 2.5, 63, 2); q = np.hypot((u - .5) * 1.8, (v - .5) * 2.) + .75 * (n1 - .5); a = (1 - smooth(level(q, .18, .86))) * (.4 + .8 * n2); d = base(h, w, (.235, .228, .215), .96); d["col"] *= (.6 + .7 * n2)[..., None] * (.8 + .4 * n3)[..., None]; co = np.zeros((h, w), np.float32)
for i in range(120): r = abs(R.normal(0, .22)); t = R.uniform(0, 6.28); cv2.circle(co, (int((.5 + r * math.cos(t)) * w), int((.5 + r * math.sin(t)) * h)), int(R.integers(1, 4)), float(R.uniform(.5, 1)), -1, cv2.LINE_AA)
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.012, .011, .010], np.float32), co); a = np.maximum(a, co * .95); burn = (1 - smooth(level(q, .3, 1.05))) * .28; d["col"] = lerp(d["col"], np.ones_like(d["col"]) * .02, np.clip(burn / np.maximum(a + burn, 1e-3) * .55, 0, 1)); bump(d, n2 * 3 + co * 3, 1.); put("ash", d, np.clip(a + burn * .7, 0, .95) * soft(u, v, .05, .05))
# cobwebs for a corner: the corner is the lower left of the cell
def web(c, seed):
    w, h, xx, yy, u, v = grid(c); R = np.random.default_rng(seed); n = 9; ang = np.sort(np.r_[0.02, R.uniform(.12, 1.45, n - 2), 1.55]); L = R.uniform(.62, .98, n)
    def dr(D, k):
        for a, l in zip(ang, L): D.line([(0, h * k), (math.cos(a) * l * w * k, (h - math.sin(a) * l * h) * k)], fill=130, width=int(1.0 * k))
        for j in range(1, 17):
            t = (j / 17) ** .85
            for i in range(n - 1):
                if t > min(L[i], L[i + 1]) or R.random() < .10: continue
                p0 = np.array([math.cos(ang[i]), math.sin(ang[i])]) * t; p1 = np.array([math.cos(ang[i + 1]), math.sin(ang[i + 1])]) * t; pm = (p0 + p1) / 2 * R.uniform(.84, .92); p = [(1 - s) ** 2 * p0 + 2 * s * (1 - s) * pm + s * s * p1 for s in np.linspace(0, 1, 7)]; D.line([(x * w * k, (h - y * h) * k) for x, y in p], fill=int(R.uniform(60, 120)), width=max(1, int(.7 * k)))
        for i in range(26): x, y = R.uniform(0, .8, 2); x0, y0 = x * w, h - y * h; D.line([(x0 * k, y0 * k), ((x0 + R.uniform(-16, 16)) * k, (y0 + R.uniform(8, 34)) * k)], fill=int(R.uniform(50, 110)), width=max(1, int(.8 * k)))
    a = ink(w, h, dr, 3); q = np.hypot(u, v); dust = smooth(level(noise(h, w, 26, seed + 1, 4), .5, .8)) * np.exp(-q / .32) * .55; put(c, base(h, w, (.33, .32, .29), .95), np.clip(a * 1.0 * (1.1 - .6 * q) + dust * .7, 0, .85) * soft(u, v, .01, .01) if False else np.clip(a * (1.1 - .6 * q) + dust * .7, 0, .85))
web("web0", 71); web("web1", 77)
# water that ran down, dark with a pale rim
w, h, xx, yy, u, v = grid("streak"); R = np.random.default_rng(81); a = np.zeros((h, w), np.float32); n2 = noise(h, w, 40, 82, 4); n3 = noise(h, w, 14, 83, 3, .6, 6.)
for i in range(9):
    c = R.uniform(.16, .84); t0, t1 = R.uniform(.80, .97), R.uniform(.05, .55); wd = R.uniform(.010, .034); q = u - c - .018 * np.sin(v * R.uniform(3, 7) + i) - .02 * (n2 - .5); k = smooth(level(v, t1, t1 + .35)) * smooth(level(1 - v, 1 - t0, 1 - t0 + .14)); a = np.maximum(a, np.exp(-(q / (wd * (1.5 - .6 * v))) ** 2) * k * R.uniform(.25, .62) * (.5 + n3))
put("streak", base(h, w, (.040, .033, .024), .6), np.clip(a * soft(u, v, .14, .06), 0, .6))
# rings of cups and a spill
w, h, xx, yy, u, v = grid("rings"); a = np.zeros((h, w), np.float32); n = noise(h, w, 30, 91, 3)
for cx, cy, r, k in ((.36, .60, .185, .95), (.60, .42, .180, .6), (.68, .72, .150, .45), (.30, .28, .185, .35)): q = np.hypot(u - cx, v - cy) + (noise(h, w, 40, int(cx * 100), 2) - .5) * .010; a = np.maximum(a, np.exp(-((q - r) / .008) ** 2) * k * smooth(level(n, .25, .55)) + (q < r) * .07 * k)
sp = smooth(level(noise(h, w, 90, 95, 3) + .5 * np.exp(-(np.hypot(u - .74, v - .22) / .16) ** 2), .82, .9)); a = np.maximum(a, sp * .35); put("rings", base(h, w, (.030, .019, .011), .45), np.clip(a, 0, .8))
# contact shade along an edge (v 0 = at the edge) and round
w, h, xx, yy, u, v = grid("shade"); n = noise(h, w, 50, 101, 4); put("shade", base(h, w, (.016, .013, .010), .95), np.clip(np.exp(-v / .20) * (.80 + .35 * (n - .5)) - .02, 0, .86) * smooth(np.clip(np.minimum(u, 1 - u) / .14, 0, 1)))
w, h, xx, yy, u, v = grid("blob"); q = np.hypot(u - .5, v - .5) * 2; n = noise(h, w, 60, 102, 4); put("blob", base(h, w, (.016, .013, .010), .95), np.clip((1 - smooth(level(q + .2 * (n - .5), .15, .97))) * .82, 0, .82))
# where a picture hung: the wood stayed pale, dust drew its outline
w, h, xx, yy, u, v = grid("ghost"); e = np.minimum(np.minimum(xx, w - xx), np.minimum(yy, h - yy)); n1, n2, n3 = noise(h, w, 80, 121, 4), noise(h, w, 9, 122, 3), noise(h, w, 30, 123, 4, 6., .6); ins = smooth(level(e + 3 * (n2 - .5), 22, 27)); d = base(h, w, (.250, .205, .150), .82); d["col"] *= (.8 + .4 * n1)[..., None]
top = np.exp(-((yy - 24) / 3.2) ** 2) * smooth(level(np.minimum(xx, w - xx), 20, 30)) * (.2 + .8 * n1); hole = np.exp(-(np.hypot(xx - w * .5, yy - 40) / 2.6) ** 2); rust = np.exp(-((xx - w * .5 - 2 * np.sin(yy * .1)) / 2.4) ** 2) * smooth(level(yy, 40, 46)) * (1 - smooth(level(yy, 60, 104))) * .5; dk = np.clip(top * .5 + hole + rust, 0, 1)
d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.030, .021, .014], np.float32), dk); put("ghost", d, np.clip(np.maximum(ins * (.30 + .22 * n1 + .14 * (n3 - .5)), dk * .8), 0, .8))
# knife marks
w, h, xx, yy, u, v = grid("cuts"); R = np.random.default_rng(131)
def cu(D, k):
    for i in range(70): c = R.normal(.5, .16, 2) * (w, h); a = R.normal(.35, .28) + (1.5 if R.random() < .16 else 0); l = R.uniform(12, 62); D.line([((c[0] - math.cos(a) * l) * k, (c[1] - math.sin(a) * l) * k), ((c[0] + math.cos(a) * l) * k, (c[1] + math.sin(a) * l) * k)], fill=int(R.uniform(90, 255)), width=max(1, int(R.uniform(.5, 1.3) * k)))
m = ink(w, h, cu); d = base(h, w, (.050, .034, .022), .8); n = noise(h, w, 40, 132, 2); d["col"] = lerp(d["col"], np.ones_like(d["col"]) * np.array([.26, .20, .135], np.float32), smooth(level(n, .45, .6))); bump(d, -blur(m, .5) * 2.4, 1.); put("cuts", d, m * .85)
S.save(); show("../look/t_grime.jpg", cv2.resize(lerp(np.ones_like(S.col) * np.array([.10, .075, .05], np.float32), S.col, S.alpha), (1300, 1300), interpolation=cv2.INTER_AREA), 90)
