# DH_CABIN_GLASS: what a window of the cabin shows from inside. 1024 texels for the .94 m opening, two rows of three
# panes.
from tex_lib import *
N = 1024
S = Sheet("DH_CABIN_GLASS", N)
R = np.random.default_rng(4)
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
vv = 1 - yy
# --- the forest outside, drowned in fog and blurred by the glass
sky = np.array([.62, .70, .74], np.float32)
img = np.ones((N, N, 3), np.float32) * sky
img *= (.86 + .2 * vv + .16 * (noise(N, N, 420, 1, 3) - .5))[..., None]
for layer, (dist, n) in enumerate(((.80, 26), (.62, 15), (.40, 7))):
    m = np.zeros((N, N), np.float32)
    base = .40 - .05 * layer
    for i in range(n):
        cx = R.uniform(-.05, 1.05)
        top = R.uniform(.55, .80) + .14 * layer
        w = R.uniform(.045, .075) * (1 + .75 * layer)
        t = np.clip((top - vv) / (top - base), 0, 1)
        saw = np.mod(t * R.uniform(9, 14) + .15 * np.sin(xx * 60 + i), 1)
        jag = noise(N, N, 14, 100 + i + 40 * layer, 2)
        half = w * (t ** .85) * (.55 + .45 * saw + .35 * (jag - .5))
        on = (vv < top) * smooth(level(half - np.abs(xx - cx), -.002, .004))
        m = np.maximum(m, on * (.75 + .35 * jag))
        m = np.maximum(m, smooth(level(.0045 * (1 + layer) - np.abs(xx - cx), 0, .003)) * (vv < top - .02))
    tree = np.array([.055, .070, .055], np.float32) * (1 - dist) + sky * dist * .92
    img = lerp(img, np.ones_like(img) * tree, np.clip(m, 0, 1))
g = smooth(level(.385 + .03 * noise(N, N, 300, 9, 3) - vv, -.01, .05))
grass = np.array([.165, .150, .105], np.float32) * (.7 + .7 * noise(N, N, 40, 8, 4))[..., None]
img = lerp(img, grass * .75 + sky * .13, g)
img = blur(img, 5.5)
# --- dirt on the pane: rims, runs, wiped middle, flies
mu = [(0, .319), (.348, .652), (.681, 1)]
mv = [(0, .481), (.519, 1)]
d = np.full((N, N), .0, np.float32)
for a, b in mu:
    for c, e in mv:
        k = np.minimum(np.minimum(xx - a, b - xx), np.minimum((vv - c) * 1.6, e - vv))
        inn = (xx >= a) & (xx <= b) & (vv >= c) & (vv <= e)
        d = np.where(inn, k, d)
n1, n2, n3 = noise(N, N, 210, 21, 5), noise(N, N, 60, 22, 4), noise(N, N, 9, 23, 3)
run = noise(N, N, 26, 24, 4, .55, 9.)
film = np.exp(-np.maximum(d - .012 * n2, 0) / (.018 + .030 * n1)) * (.55 + .7 * n2)
film = np.maximum(film, .42 * smooth(level(run, .52, .78)) * (.4 + .8 * n1))
film = np.maximum(film, .30 * smooth(level(n1, .5, .75)))
wipe = noise(N, N, 120, 25, 2, 3.2, .45)
film = np.clip(film + .10 * (n3 - .5) + .12 * smooth(level(wipe, .6, .75)), 0.03, 1)
spots = np.zeros((N, N), np.float32)
for i in range(130):
    x, y, r = R.integers(8, N - 8), R.integers(8, N - 8), R.uniform(.8, 2.4)
    cv2.circle(spots, (int(x), int(y)), int(round(r)), float(R.uniform(.4, 1)), -1, cv2.LINE_AA)
# breath of the room settles low on every pane
steam = smooth(level(.30 - np.where(vv > .5, vv - .519, vv) + .12 * (n1 - .5), 0, .22)) * .55
S.col = np.array([.010, .012, .013], np.float32) + film[..., None] * np.array([.082, .074, .058], np.float32) + steam[...,
    None] * np.array([.020, .023, .025], np.float32)
S.col *= (1 - .7 * spots)[..., None]
S.rough = np.clip(.10 + .55 * film + .30 * steam + .05 * n3 + .4 * spots, .06, .9)
S.nor = slope(blur(noise(N, N, 150, 31, 3) * 9 + noise(N, N, 40, 32, 2) * .7, 2) + film * .5, 1.)
S.ao = np.clip(d / .010, 0, 1) * .4 + .6
S.save()
dim = (1 - .66 * film - .22 * steam) * (1 - .8 * spots)
E = img * dim[..., None] + (film * .30 + steam * .16)[..., None] * sky * .55
E *= (.55 + .45 * np.clip(d / .012, 0, 1))[..., None]
cv2.imencode(".png", (np.clip(l2s(np.clip(E, 0, 1)), 0, 1) * 255 + .5).astype(np.uint8)[..., ::-1])[1].tofile(OUT
    + "DH_CABIN_GLASS_Emission.png")
show("../look/t_glass.jpg", np.hstack([S.col * 3, E])[::2, ::2])
