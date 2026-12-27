"""tex_detail.py: one small tile of fine wear, half a metre wide, that repeats over finished props (URP Lit, detail inputs). Close up a sheet of 250 to 450 texels per metre is soft and reads as clay;
this gives grain, hairlines and pits of a millimetre. From a few metres away it fades to neutral grey by itself."""
from tex_lib import *
N = 1024; R = np.random.default_rng(12); OUT = "../tex/"
def wrapped(draw):
    im = np.zeros((3 * N, 3 * N), np.uint8); draw(im); a = im.astype(np.float32) / 255; return np.maximum.reduce([a[i * N:(i + 1) * N, j * N:(j + 1) * N] for i in range(3) for j in range(3)])
def hairs(n, lo, hi, w):
    def f(im):
        for _ in range(n):
            p = R.uniform(N, 2 * N, 2); a = R.uniform(0, math.pi) if R.random() < .55 else R.normal(.35, .22); l = R.uniform(lo, hi); b = R.normal(0, .12); q = np.array([p + l * t * np.array([math.cos(a + b * t), math.sin(a + b * t)]) for t in np.linspace(0, 1, 9)]); cv2.polylines(im, [np.round(q * 16).astype(np.int32)], False, int(R.uniform(90, 255)), w, cv2.LINE_AA, 4)
    return wrapped(f)
def pits(n, lo, hi):
    def f(im):
        for _ in range(n): p = R.uniform(N, 2 * N, 2); cv2.circle(im, tuple(int(v * 16) for v in p), int(R.uniform(lo, hi) * 16), int(R.uniform(110, 255)), -1, cv2.LINE_AA, 4)
    return wrapped(f)
import math
soft, grain, dust = tiled(N, N, 70, 1, 4) - .5, tiled(N, N, 9, 2, 3) - .5, tiled(N, N, 3, 3, 2) - .5; sc, lg, pt = hairs(150, 20, 110, 1), hairs(34, 90, 330, 1), pits(620, .7, 2.3); shallow = np.clip(sc * .8 + lg, 0, 1)
m = 1 + .22 * soft + .30 * grain + .16 * dust + .16 * shallow - .24 * pt; m = m / m.mean(); hgt = .8 * grain + .35 * dust - .8 * shallow - 1.3 * cv2.GaussianBlur(pt, (0, 0), .8); n = slope(hgt.astype(np.float32), 1.1)
q = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); cv2.imencode(".png", q(np.repeat((m * .5)[..., None], 3, 2)))[1].tofile(OUT + "detail_albedo.png"); cv2.imencode(".png", q(n * .5 + .5)[..., ::-1])[1].tofile(OUT + "detail_normal.png"); show("../look/detail.jpg", np.hstack([np.repeat((m * .25)[..., None], 3, 2), s2l(n * .5 + .5)])); print("detail", m.min().round(2), m.max().round(2), "spread", m.std().round(3), "slope", np.abs(n[..., :2]).mean().round(3))
