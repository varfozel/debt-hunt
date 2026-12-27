# Window glass seen from outside. GlazingAmber: the four windows of the cabin and the lit windows of the villages (the
# game drives its emission with the night),
# Glazing: all other windows. Same file names and UVs as before; the old sheets were one flat colour each.
# A pane of the cabin covers u -.17 .. .17, v .446 .. .787 of the sheet, a kit window u -.255 .. .255, v .352 .. .782.
from tex_lib import *
NEW = paths.NEW + "Textures/KIT_Shared/"
os.makedirs(NEW, exist_ok=True)
N = 1024

def write(p, a): cv2.imencode(".png", a, [cv2.IMWRITE_PNG_COMPRESSION, 9])[1].tofile(p)

q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)

# drawn with u = 0 in the middle, stored with u = 0 at the left edge
def roll(a): return np.roll(a, N // 2, 1)

U = ((np.arange(N, dtype=np.float32) + .5) / N - .5)[None].repeat(N, 0)
Vv = (1 - (np.arange(N, dtype=np.float32) + .5) / N)[:, None].repeat(N, 1)
p, q = U / .17, (Vv - .6165) / .1705                         # -1 .. 1 over a pane of the cabin

def grime(seed, hx, lo, hi):
    """dust that the rain left: corners, lower edge, runs; hx, lo, hi: the opening"""
    d = np.minimum(np.minimum(hx - np.abs(U), Vv - lo), (hi - Vv) * 1.6)
    n, f = noise(N, N, 150, seed, 5), noise(N, N, 14, seed + 1, 3)
    c = noise(N, N, 60, seed + 2, 4)
    edge = smooth(level(.040 * (.35 + 1.3 * n) - d, -.012, .030))
    low = smooth(level(.07 * n - (Vv - lo), -.035, .03))
    run = smooth(level(noise(N, N, 11, seed + 3, 3, 1, 22), .60, .82)) * smooth(level(n, .38, .7))
    film = .10 + .16 * smooth(level(c, .35, .75))
    wipe = smooth(level(noise(N, N, 200, seed + 4, 2), .55, .75)) * .10
    return np.clip(film + .62 * edge + .30 * low + .30 * run + .10 * (f - .5) - wipe, .02, .92)

def finish(name, col, dust, emi=None, seed=1):
    # drawn glass is never flat
    wave = noise(N, N, 210, seed + 50, 2) * 7 + noise(N, N, 70, seed + 51, 2) * 1.1
    nor = slope(wave.astype(np.float32), 1.)
    f = noise(N, N, 3, seed + 52, 2)
    nor = add_normal(nor, slope((f * dust * .8).astype(np.float32), 1.))
    rough = np.clip(.07 + .62 * dust + .05 * (f - .5), .05, .9)
    write(NEW + name + "_BaseColor.png", q8(np.dstack([roll(l2s(np.clip(col, 0, 1)))[..., ::-1], np.ones((N, N), np.float32)])))
    write(NEW + name + "_Normal.png", q8(roll(nor * .5 + .5)[..., ::-1]))
    write(NEW + name + "_MetallicSmoothness.png", q8(np.dstack([np.zeros((N, N), np.float32), np.ones((N, N), np.float32),
        np.zeros((N, N), np.float32), 1 - roll(rough)])))
    if emi is not None:
        write(NEW + name + "_Emission.png", q8(np.dstack([roll(l2s(np.clip(emi, 0, 1)))[..., ::-1],
            np.ones((N, N), np.float32)])))
    print(name, "colour", (l2s(col.mean((0, 1))) * 255).round(), "rough", rough.mean().round(3),
        "" if emi is None else "emission in the pane %s" % emi[(np.abs(p) < 1) & (np.abs(q) < 1)].mean(0).round(3))

DUST = rgb(104, 98, 86)
if __name__ == "__main__":
    # --- the cabin: thin curtains drawn aside, a lamp somewhere behind, a jar and a bottle on the sill
    # ----------------------
    d = grime(3, .172, .446, .787)
    r = np.random.default_rng(4)
    def curtain(side, seed):
        """0..1 cloth, fold brightness"""
        x = p * side
        hem = .30 + .10 * np.sin(q * 2.2 + seed) + .16 * smooth(level(-q, -.1, 1.0)) * (1 if side > 0
            else .55) + (noise(N, N, 60, seed, 3) - .5) * .10
        m = smooth(level(x - hem, -.012, .016))
        w = x * 21 + 1.3 * np.sin(x * 7 + seed) + q * .5 * side + (noise(N, N, 120, seed + 5, 2, .7, 3) - .5) * 5
        k = .5 + .5 * np.sin(w)
        k = k ** .8 * .75 + .25 * noise(N, N, 10, seed + 6, 2, .6, 8)
        return m, k * smooth(level(x - hem, -.02, .06)) + (1 - smooth(level(x - hem, -.02, .06))) * .9
    m1, k1 = curtain(-1, 11)
    m2, k2 = curtain(1, 23)
    m = np.maximum(m1, m2)
    k = np.where(m1 > m2, k1, k2)
    def blob(cx, cy, w, h, neck=0.):
        a = np.abs(p - cx) / w
        y = (q - cy) / h
        body = (a < 1) & (y > 0) & (y < 1)
        nk = (a < neck) & (y >= 1) & (y < 1.55) if neck else False
        return blur((body | nk).astype(np.float32), 2.2)
    sill = np.maximum.reduce([blob(-.10, -1.02, .085, .40), blob(.13, -1.02, .055, .44, .42), blob(-.24, -1.02, .05, .16)])
    sill = np.maximum(sill, smooth(level(-q, .985, 1.02)))
    room = 1.05 * np.exp(-(((p - .02) / .55) ** 2 + ((q - .30) / .62) ** 2)) + .20 + .10 * noise(N, N, 160, 40, 3)
    hot = np.exp(-(((p - .06) / .10) ** 2 + ((q - .42) / .13) ** 2))
    glow = rgb(255, 196, 118)[None, None] * room[..., None] * .62 + rgb(255, 226, 170)[None, None] * hot[..., None] * .55
    cloth = rgb(255, 176, 92)[None, None] * ((.30 + .62 * k) * (.38 + .62 * np.exp(-((np.abs(p) - .25) / .75) ** 2))
        * (.62 + .38 * smooth(level(q, -1.1, .4))))[..., None] * .52
    e = lerp(glow, cloth, m)
    e = e * (1 - .93 * sill * (1 - m * .8))[..., None]
    e = e * (.55 + .45 * smooth(level(1.02 - np.abs(q), 0, .16)))[..., None]
    e = blur(e, 1.6)
    s = blur(e, 22)
    e = lerp(e, s * .8, np.clip(d * .75, 0, .8))
    back = np.array([.0085, .0090, .0088], np.float32)
    c = lerp(np.ones((N, N, 3), np.float32) * back, rgb(118, 112, 98)[None, None] * (.20 + .45 * k)[..., None] * .55, m)
    c = lerp(c, np.ones_like(c) * DUST, d * .55)
    finish("GlazingAmber", c, d, e, 3)
    # --- empty houses: nothing behind the glass but the dark
    # ---------------------------------------------------------------------
    d2 = np.clip(grime(71, .258, .352, .782) * 1.15, 0, .92)
    c2 = np.ones((N, N, 3), np.float32) * np.array([.0080, .0092, .0092], np.float32)
    c2 = lerp(c2, np.ones_like(c2) * DUST * .9, d2 * .55)
    finish("Glazing", c2, d2, None, 71)
    ex = l2s(np.clip(e, 0, 1))
    y0, y1, x0, x1 = [int(v) for v in ((1 - .80) * N, (1 - .34) * N, (.5 - .27) * N, (.5 + .27) * N)]
    show("../look/t_amber.jpg", np.hstack([e[y0:y1, x0:x1], c[y0:y1, x0:x1] * 3, np.repeat(d[y0:y1, x0:x1, None], 3, 2) ** 2.2,
        c2[y0:y1, x0:x1] * 3]))
