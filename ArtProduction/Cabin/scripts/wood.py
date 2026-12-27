# Real boards out of the CC0 scans: cut between their seams, stacked into a field without grooves. Grain runs along x.
from tex_lib import *
SRC = {"old_planks_02": 1, "weathered_brown_planks": 0, "weathered_planks": 1, "brown_planks_03": 1, "hinoki_planks": 0,
    "wood_planks_grey": 1}

def seams(d, ppm, least=.085):
    """rows where one board ends and the next begins: dark, deep lines that go right through"""
    l = np.log(lum(d["col"]) + .004)
    h = l.shape[0]
    p = l.mean(1)
    q = np.quantile(l, .75, axis=1)
    w = int(least * ppm)
    pad = np.r_[p[-w:], p, p[:w]] + np.r_[q[-w:], q, q[:w]]
    k = pad - cv2.GaussianBlur(pad.reshape(-1, 1).astype(np.float32), (1, 0 or 2 * (w // 2) + 1), w / 5).ravel()
    k = k[w:-w]
    o = []
    for y in np.argsort(k):
        if k[y] > -1.2 * k.std(): break
        if all(min(abs(y - z), h - abs(y - z)) > w for z in o): o.append(int(y))
    return sorted(o)

class Boards:
    def __init__(s, ppm, names):
        s.ppm = ppm
        s.d = {}
        s.list = []
        for n in names:
            d = src(n, ppm)
            d = rot(d) if SRC[n] else d
            s.d[n] = d
            y = seams(d, ppm)
            H = d["col"].shape[0]
            for a, b in zip(y, y[1:] + [y[0] + H]):
                # a torn pale patch would come back on every wall
                q = blur(lum(crop(d, 0, a, d["col"].shape[1], b - a)["col"]), .012 * ppm)
                if .085 * ppm < b - a < .34 * ppm and np.quantile(q, .998) < 1.75 * np.median(q):
                    s.list.append((n, a, b - a))
            print(n, d["col"].shape, "seams", y)
    def cut(s, i, w, x, inset=.010, fx=False, fy=False):
        """one board, w texels long, without its edges"""
        n, y, h = s.list[i]
        e = int(inset * s.ppm)
        d = crop(s.d[n], x, y + e, w, h - 2 * e)
        d = flipx(d) if fx else d
        return flipy(d) if fy else d

def ring(d, w, ov, seed):
    """makes a strip of w + ov texels repeat after w texels"""
    h = d["col"].shape[0]
    t = np.linspace(0, 1, ov, dtype=np.float32)[None].repeat(h, 0)
    n = noise(h, ov, 60, seed, 3, 2.5, .12)
    m = smooth(level(t + (n - .5) * .9, .35, .65))
    o = {}
    for k in ("col", "nor", "rough", "ao", "metal", "disp"):
        a = d[k][:, :w].copy()
        a[:, :ov] = lerp(d[k][:, w:w + ov], d[k][:, :ov], m)
        o[k] = a
    return o

def field(B, w, h, seed, tone, names=None, vary=.16, warm=.10, keep=.95, sat=.35, lap=14, rough=(.66, 1.1)):
    """w texels of repeating length, h texels across; tone: linear mean colour"""
    r = np.random.default_rng(seed)
    ov = 260
    K = ("col", "nor", "rough", "ao", "metal", "disp")
    o = {k: np.zeros((h, w, 3) if k in ("col", "nor") else (h, w), np.float32) for k in K}
    y = 0
    pick = [i for i, b in enumerate(B.list) if names is None or b[0] in names]
    bag = []
    cuts = []
    while y < h:
        if not bag: bag = list(r.permutation(pick))
        i = int(bag.pop())
        d = B.cut(i, w + ov, int(r.integers(0, 4000)), fx=r.random() < .5, fy=r.random() < .5)
        q = d["col"]
        low = blur(lum(q), 90)
        q = q / (low / low.mean())[..., None] ** .5
        l = lum(q)
        top = np.quantile(l, .5) * 1.45
        d["col"] = q * np.where(l > top, (top + (l - top) * .22) / np.maximum(l, 1e-4), 1)[..., None]
        t = np.asarray(tone, np.float32) * (1 + r.uniform(-vary, vary)) * np.array([1 + (q := r.uniform(0, 1)) * warm * .5, 1,
            1 - q * warm], np.float32)
        d["col"] = tint(d["col"], t, keep, sat)
        g = d["rough"]
        d["rough"] = np.clip(rough[0] + r.uniform(-.04, .04) + (g - g.mean()) * rough[1], .4, .95)
        d = ring(d, w, ov, seed + y)
        n = d["col"].shape[0]
        m = np.ones((n, w), np.float32)
        if y:
            q = noise(lap, w, 40, seed + y + 1, 3, 3, .3)
            q = np.concatenate([q[:, :-120], lerp(q[:, -120:], q[:, :120],
                np.linspace(0, 1, 120, dtype=np.float32)[None].repeat(lap, 0))], 1)
            m[:lap] = smooth(level(np.linspace(0, 1, lap, dtype=np.float32)[:, None] + (q - .5) * .9, .3, .7))
        e = min(n, h - y)
        for k in K: o[k][y:y + e] = lerp(o[k][y:y + e], d[k][:e], m[:e])
        cuts.append(y)
        y += n - lap
    o["nor"] /= np.maximum(np.linalg.norm(o["nor"], axis=2, keepdims=True), 1e-6)
    return o, cuts

def endgrain(n, ppm, seed, tone):
    """sawn end of a board: rings of 2 to 5 mm, checks from the heart outwards, saw marks"""
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    c = r.uniform(-.25, 1.25, 2) * n
    wob = (noise(n, n, 90, seed, 3) - .5) * 16
    dx, dy = xx - c[0], yy - c[1]
    q = np.hypot(dx, dy) + wob
    step = ppm * r.uniform(.0042, .0072)
    j = q / step
    k = np.floor(j).astype(int)
    f = j - k
    wid = r.random(2000)[k % 2000]
    late = smooth(level(f, .45 + .25 * wid, 1.)) * (.5 + .5 * wid)
    a = np.arctan2(dy, dx)
    chk = np.zeros((n, n), np.float32)
    for i in range(int(r.integers(3, 8))):
        t = r.uniform(-math.pi, math.pi)
        da = np.abs(np.angle(np.exp(1j * (a - t)))) * q
        chk = np.maximum(chk, smooth(level(da, 1.6, .2)) * smooth(level(noise(n, n, 60, seed + i, 2), .35, .6)))
    saw = noise(n, n, 5, seed + 31, 2, 14, .5)
    big = noise(n, n, 110, seed + 40, 3)
    l = (.8 + .45 * big) * (1 - .46 * late) * (.9 + .2 * saw) * (1 - .75 * chk)
    col = np.asarray(tone, np.float32)[None, None] * l[..., None]
    H = -late * .5 - chk * 3 + saw * .8
    return dict(col=np.clip(col, 0, 1), nor=slope(blur(H.astype(np.float32), .5), 1.),
        rough=np.clip(.82 + .1 * big - .06 * late, .6, .95).astype(np.float32), ao=(1 - .6 * chk).astype(np.float32),
        metal=np.zeros((n, n), np.float32), disp=np.full((n, n), .5, np.float32))

import math
