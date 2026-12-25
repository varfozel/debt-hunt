"""Textures of the campaign effects, made from noise alone (numpy, Pillow). No outside sources.

  Puff.png       one small cloud, lit from six sides: RG which side answers to light, B how much light gets in, A density
  Grain.png      two independent layers of tileable cloud noise (R, G) for flames and smoke
  PaperBump.png  normal map of a sheet that was folded, carried in a pocket and got wet

  python campaign_effects.py OUT_FOLDER [--look LOOK.png]
"""
import sys
import numpy as np
from PIL import Image


def smooth(t):
    return t * t * (3 - 2 * t)


def lattice(rng, shape, cells):
    """Smooth value noise that repeats after `cells` cells along every axis."""
    out = rng.random(cells).astype(np.float32)
    for axis, (n, c) in enumerate(zip(shape, cells)):
        x = np.arange(n) * c / n
        i = np.floor(x).astype(int)
        f = smooth(x - i).astype(np.float32).reshape([-1 if k == axis else 1 for k in range(len(shape))])
        a = np.take(out, i % c, axis)
        out = a + (np.take(out, (i + 1) % c, axis) - a) * f
    return out


def clouds(rng, shape, cells, octaves, fade=.52):
    total, weight = 0, 0
    for o in range(octaves):
        c = [k * 2 ** o for k in cells]
        if any(2 * k > n for k, n in zip(c, shape)):
            break
        w = fade ** o
        total = total + w * lattice(rng, shape, c)
        weight += w
    return total / weight


def spread(a):
    """Even histogram, so that a threshold of .3 really cuts 30 % away."""
    order = np.argsort(a.ravel(), kind="stable")
    out = np.empty(a.size)
    out[order] = np.linspace(0, 1, a.size)
    return out.reshape(a.shape)


def grain(size=256):
    rng = np.random.default_rng(71)
    a = spread(clouds(rng, (size, size), (4, 4), 6))
    b = spread(clouds(rng, (size, size), (6, 6), 6, .6))
    return np.stack([a, b, np.zeros_like(a)], -1)


def blur(a, r):
    k = np.exp(-.5 * (np.arange(-3 * r, 3 * r + 1) / r) ** 2)
    k /= k.sum()
    for axis in (0, 1):
        pad = [(3 * r, 3 * r) if i == axis else (0, 0) for i in range(a.ndim)]
        wide = np.pad(a, pad, "edge")
        a = sum(w * np.take(wide, np.arange(a.shape[axis]) + i, axis) for i, w in enumerate(k))
    return a


def puff(size=256, n=128):
    """A cloud of n^3 cells. Light walks in from six sides, then the picture is put together along the view."""
    rng = np.random.default_rng(9)
    axis = ((np.arange(n) + .5) / n * 2 - 1).astype(np.float32)
    y, x, z = np.meshgrid(-axis, axis, axis, indexing="ij")          # row 0 is the top, z runs away from the eye
    wx, wy, wz = (c + .17 * (clouds(rng, (n, n, n), (3, 3, 3), 3) * 2 - 1) for c in (x, y, z))
    radius = np.sqrt(wx ** 2 + wy ** 2 + wz ** 2)
    noise = clouds(rng, (n, n, n), (4, 4, 4), 5, .58)
    noise = (noise - noise.mean()) / noise.std()
    body = np.clip((.8 - radius) * 2.1 + noise * .3, 0, 1) * np.clip((.97 - np.sqrt(x ** 2 + y ** 2 + z ** 2)) * 5, 0, 1)
    dens = smooth(body) * 6.4 / n                                     # optical depth of one cell

    def reach(axis_, back):                                          # light left after the way from one side
        a = np.flip(dens, axis_) if back else dens
        t = np.cumsum(a, axis_) - a * .5
        t = np.flip(t, axis_) if back else t
        # Scattered light gets further in than a straight ray: a second, softer term.
        return .62 * np.exp(-t) + .38 * np.exp(-t * .25)

    seen = np.exp(-(np.cumsum(dens, 2) - dens * .5))                  # from the eye into the cloud
    share = seen * (1 - np.exp(-dens))
    alpha = share.sum(2)
    safe = np.maximum(alpha, 1e-4)
    six = {k: (share * reach(a, b)).sum(2) / safe for k, (a, b) in dict(
        top=(0, False), bottom=(0, True), left=(1, False), right=(1, True), front=(2, False), behind=(2, True)).items()}
    # Outside of the cloud the ratios mean nothing: carry the values of its rim outwards.
    w = np.clip(alpha * 4, 0, 1) ** 2
    keep = np.clip(alpha * 12, 0, 1)
    for k, a in six.items():
        usual = (a * w).sum() / w.sum()
        six[k] = a * keep + (blur(a * w, 6) + 1e-3 * usual) / (blur(w, 6) + 1e-3) * (1 - keep)
    # The noise pushed the cloud aside, bring it back to the middle of the sprite.
    row, col = (np.average(np.arange(n), weights=alpha.sum(k)) for k in (1, 0))
    move = (int(round(n / 2 - row)), int(round(n / 2 - col)))
    alpha, six = np.roll(alpha, move, (0, 1)), {k: np.roll(a, move, (0, 1)) for k, a in six.items()}
    mean = sum(six.values()) / 6
    side = (six["right"] - six["left"]) / 2
    rise = (six["top"] - six["bottom"]) / 2
    print("puff: alpha max %.2f, mean light %.2f..%.2f, side +-%.2f, rise +-%.2f, front minus behind %.2f" % (
        alpha.max(), mean.min(), mean.max(), abs(side).max(), abs(rise).max(), ((six["front"] - six["behind"]) / 2 * alpha).sum() / alpha.sum()))
    out = np.stack([side * .5 + .5, rise * .5 + .5, mean, alpha / alpha.max()], -1)
    # Channel by channel: resizing a picture with alpha would wipe the values where nothing is seen.
    return np.stack([np.asarray(Image.fromarray(out[..., k].astype(np.float32)).resize((size, size), Image.BICUBIC)) for k in range(4)], -1)


def paper(size=512):
    rng = np.random.default_rng(23)
    u, v = np.meshgrid((np.arange(size) + .5) / size, (np.arange(size) + .5) / size)
    height = 3.2 * clouds(rng, (size, size), (3, 3), 3) + .5 * clouds(rng, (size, size), (9, 9), 3)
    # Long creases: the sheet bends a little at each of them, the fibres along the line stand up.
    for depth, reach, count in ((1.2, .5, 9), (.5, .22, 34)):
        for _ in range(count):
            a, (cx, cy) = rng.uniform(0, np.pi), rng.random(2)
            along = (u - cx) * np.cos(a) + (v - cy) * np.sin(a)
            wave = .012 * np.sin(along * rng.uniform(6, 16) + rng.uniform(0, 6))
            across = (v - cy) * np.cos(a) - (u - cx) * np.sin(a) + wave
            fade = np.exp(-(along / reach) ** 4) * np.exp(-(across / (reach * .7)) ** 2)
            height += rng.normal(0, depth) * (np.sqrt(across ** 2 + .003 ** 2) + .012 * np.exp(-(across / .004) ** 2)) * fade
    height += .05 * clouds(rng, (size, size), (128, 128), 2)            # fibres
    height = blur(height, 1)
    k = size / 512 * 6.5
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * k
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * k
    gx[:, [0, -1]] = 0
    gy[[0, -1], :] = 0
    n = np.stack([-gx, gy, np.ones_like(gx)], -1)                      # row 0 is the top, green points up
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * .5 + .5


def save(path, a):
    a = (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
    Image.fromarray(a).save(path, optimize=True)


if __name__ == "__main__":
    out = sys.argv[1]
    made = dict(Puff=puff(), Grain=grain(), PaperBump=paper())
    for name, a in made.items():
        save(out + "/" + name + ".png", a)
    if "--look" in sys.argv:
        p, g, b = made["Puff"], made["Grain"], made["PaperBump"]
        cells = [np.repeat(p[..., k:k + 1], 3, -1) for k in range(4)] + [np.repeat(g[..., k:k + 1], 3, -1) for k in range(2)] + [b[::2, ::2]]
        save(sys.argv[sys.argv.index("--look") + 1], np.concatenate(cells, 1))
