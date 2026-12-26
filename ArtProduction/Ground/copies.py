"""The needle cards with small copies that are drawn anew instead of being averaged.   python copies.py [OUT] [NAME ...]

A needle is a millimetre thick. Three metres away it is a quarter of a pixel wide: averaged, the needles of a twig run together and the
twig becomes a smooth lobe, as if cut out of paper. So every small copy gets fewer and thicker needles, never thinner than a texel and a
half. The twigs are the same in all copies, and so is the area that they cover.
"""
import sys, os
import numpy as np
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import gaussian_filter
from kit import linear, srgb
import needles as N

CUT = .46
LEVELS = 4                                     # 1024, 512, 256, 128 are drawn, the rest is averaged
TEXELS = (1.45, 1.55, 1.60, 1.75)              # how thick a needle is at least
LONGER = (1.0, 1.06, 1.18, 1.32)               # and how much longer, or it would be a dot
TIPS = (.55, .50, .36, .22)                    # how much of the light green of young needles, in small copies a tip would be a bright dot
WOOD = (1., .85, .45, .0)                      # how much of the bark is seen between them
CALM = (0, 0, .25, .5)                         # how much neighbouring texels are made alike


def fill(rng, twig, kind, level, dense):
    """One copy, drawn at 2048 and brought down to its own size."""
    S = 2048
    size = 1024 >> level
    spruce = kind['spruce']
    colour = Image.new('RGB', (S, S), (60, 70, 48))
    alpha = Image.new('L', (S, S), 0)
    on_c, on_a = ImageDraw.Draw(colour), ImageDraw.Draw(alpha)
    any_ = lambda a, b: rng.uniform(a, b)
    base = .00135 if spruce else .00150
    wide = max(base, TEXELS[level] / size)
    fat = wide / base
    pix = lambda x, y: ((x / N.ASPECT + .5) * S, (1 - y) * S)
    tone = lambda c: tuple(int(v) for v in np.clip(srgb(np.array(c)), 0, 1) * 255)

    def line(p, q, width, c):
        ends = [pix(*p), pix(*q)]
        w = max(1, int(round(width * S)))
        on_c.line(ends, fill=tone(c), width=w)
        on_a.line(ends, fill=255, width=w)

    old, middle, young = np.array((.040, .058, .034)), np.array((.078, .105, .058)), np.array((.165, .195, .088))
    if not spruce:
        old, middle, young = np.array((.040, .056, .038)), np.array((.085, .108, .066)), np.array((.120, .142, .080))
    low, high = kind['needle']
    for points, thick, order, height in sorted(twig.shoots, key=lambda z: (z[3], -z[2])):
        length = np.linalg.norm(np.diff(points, axis=0), axis=1).sum()
        shade = .22 + .96 * height ** 1.15
        reach = (low + high) * .5 * LONGER[level]
        # What lies higher throws its shadow on what lies below. So each twig stands out from the one behind it.
        if order > 0 and height > .15:
            shadow(colour, [pix(*(p + np.array((.004, -.006)))) for p in points[::2]], reach * (1.5 if spruce else .8) * S / N.ASPECT, .42 + .25 * height)
            on_c = ImageDraw.Draw(colour)
        bark = np.array(kind['bark'])
        for layer in (0, 1, 2):
            gap = kind['gaps'][layer] * fat ** (.92, .92, .86, .80)[level] / (dense if layer < 2 else max(dense, .8))
            n = max(3, int(length / gap))
            if layer == 1:
                for i in range(len(points) - 1):
                    thin = 1 - .7 * i / len(points)
                    b = WOOD[level] * bark + (1 - WOOD[level]) * old * 1.1
                    line(points[i], points[i + 1], max(thick * thin, wide * (.9, .8, .7, .6)[level]), b * (.55 + .5 * height) * any_(.8, 1.2))
            for i in range(n):
                t = (i + any_(0, 1)) / n
                p, a = twig.at(points, t)
                if spruce:
                    if order == 0 and t < .10 and any_(0, 1) < .6:
                        continue
                    for k in (1, -1):
                        if any_(0, 1) < .06:
                            continue
                        spread = np.radians(any_(*((48, 72), (38, 64), (8, 42))[layer])) * (1 - .45 * max(0, (t - .85) / .15))
                        far = any_(low, high) * (1, 1, .72)[layer] * LONGER[level]
                        # a twig ends in a point. In the small copies nothing else tells it from the lobe of a leaf
                        far *= 1 - (.40, .52, .62, .66)[level] * max(0, (t - (.75, .62, .52, .45)[level]) / (1 - (.75, .62, .52, .45)[level])) ** 1.25
                        fresh = max(0, (t - .62) / .38) * (order > 0) * height
                        c = (old, old * .45 + middle * .55, middle * 1.05)[layer] * shade * any_(.62, 1.42)
                        c = c * (1 - TIPS[level] * fresh) + young * (TIPS[level] * fresh) * shade * any_(.8, 1.2)
                        if any_(0, 1) < (.006, .005, .002, 0)[level]:
                            c = np.array((.17, .095, .04)) * shade
                        q = (p[0] + np.sin(a + spread * k) * far, p[1] + np.cos(a + spread * k) * far)
                        m = (p[0] * .5 + q[0] * .5, p[1] * .5 + q[1] * .5)
                        # dark at the wood, light at the tip: that is what makes a round twig out of it
                        line(p, m, wide, c * (.42 if layer < 2 else .70))
                        line(m, q, wide * .88, c * 1.32)
                else:
                    bare = .55 if order == 0 else .25
                    if any_(0, 1) > (.10 if order == 0 else .30) + .95 * max(0, (t - bare) / .45):
                        continue
                    k = 1 if any_(0, 1) < .5 else -1
                    spread = np.radians(any_(*((34, 78), (22, 66), (4, 46))[layer])) * (1 - .35 * t)
                    far = any_(low, high) * (1, 1, .8)[layer] * min(LONGER[level], 1.12)
                    c = (old, old * .4 + middle * .6, middle)[layer] * shade * any_(.6, 1.4)
                    c = c * (1 - .3 * t) + young * .3 * t * shade
                    if any_(0, 1) < (.03, .025, .012, 0)[level]:
                        c = np.array((.20, .115, .045)) * shade
                    for d in (0, np.radians(any_(4, 11))) if level < 2 else (0,):
                        b, bow = a + spread * k + d, any_(-.12, .12)
                        m = (p[0] + np.sin(b) * far * .5, p[1] + np.cos(b) * far * .5)
                        q = (m[0] + np.sin(b + bow) * far * .5, m[1] + np.cos(b + bow) * far * .5)
                        line(p, m, wide, c * .62)
                        line(m, q, wide * .85, c * 1.2)
    f = S // size
    a = np.asarray(alpha, np.float32) / 255
    c = linear(np.asarray(colour, np.float32) / 255)
    half = lambda v: v.reshape(size, f, size, f, -1).mean((1, 3))
    cover = half(a[..., None])[..., 0]
    c = half(c * a[..., None]) / np.maximum(cover, 1e-4)[..., None]
    if CALM[level]:
        # In the smallest drawn copies neighbours differ too much, that would flicker while one walks.
        w = gaussian_filter(cover, .8)
        soft = np.stack([gaussian_filter(c[..., i] * cover, .8) for i in range(3)], -1) / np.maximum(w, 1e-4)[..., None]
        c = c * (1 - CALM[level]) + soft * CALM[level]
    cover[0] = cover[-1] = cover[:, 0] = cover[:, -1] = 0
    return c, cover


def shadow(colour, points, width, dark):
    """A soft dark band under a shoot, only over what is already there."""
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    r = int(width)
    box = (max(0, int(min(xs)) - r), max(0, int(min(ys)) - r), min(colour.width, int(max(xs)) + r), min(colour.height, int(max(ys)) + r))
    if box[2] - box[0] < 4 or box[3] - box[1] < 4 or len(points) < 2:
        return
    mask = Image.new('L', ((box[2] - box[0]) // 4 + 1, (box[3] - box[1]) // 4 + 1), 0)
    ImageDraw.Draw(mask).line([((x - box[0]) / 4, (y - box[1]) / 4) for x, y in points], fill=int(255 * dark), width=max(1, r // 4))
    mask = mask.filter(ImageFilter.GaussianBlur(max(1, r / 16))).resize((box[2] - box[0], box[3] - box[1]), Image.BILINEAR)
    colour.paste(Image.new('RGB', (box[2] - box[0], box[3] - box[1]), (14, 17, 11)), box[:2], mask)


def spread_colour(c, cover, mean):
    """Colour under the empty places. Without it the edges get grey rims."""
    k = cover.shape[0] / 1024
    total, weight = c * cover[..., None], cover.copy()
    for r in (2, 6, 18, 60):
        r = max(.6, r * k)
        g = np.stack([gaussian_filter(c[..., i] * cover, r) for i in range(3)], -1)
        h = gaussian_filter(cover, r)
        f = np.clip(h / .02, 0, 1)[..., None] * (1 - np.clip(weight / .05, 0, 1))[..., None]
        total += f * g / np.maximum(h, 1e-5)[..., None]
        weight += f[..., 0]
    return np.where(weight[..., None] < .01, mean, total / np.maximum(weight, 1e-4)[..., None])


def make(name, out):
    kind = N.KINDS[name]
    twig = N.Twig(kind['seed'])
    twig.spruce() if kind['spruce'] else twig.pine()
    twig.fit(kind['rim'])
    mean = np.array(kind['colour'])
    first = None
    levels = []
    for level in range(LEVELS):
        dense = 1.
        for _ in range(5):          # as much of the card as the largest one covers
            c, cover = fill(np.random.default_rng(100 + level), twig, kind, level, dense)
            share = (cover > CUT).mean()
            if first is None:
                first = share
            if abs(share / first - 1) < .025:
                break
            dense *= min(1.6, max(.6, (first / share) ** 1.6))
        c = c * (mean / c[cover > CUT].mean(0))
        print('%s %4d: covers %.3f, density %.2f' % (name, 1024 >> level, share, dense), flush=True)
        levels.append(np.concatenate([spread_colour(np.clip(c, 0, 1), cover, mean), cover[..., None]], -1).astype(np.float32))
    while levels[-1].shape[0] > 1:  # from here on they are averaged, and as much of them stays opaque
        a = levels[-1]
        n = a.shape[0] // 2
        a = a.reshape(n, 2, n, 2, 4)
        w = a[..., 3:].mean((1, 3))
        rgb = (a[..., :3] * a[..., 3:]).mean((1, 3)) / np.maximum(w, 1e-4)
        rgb = np.where(w < .02, a[..., :3].mean((1, 3)), rgb)
        levels.append(np.concatenate([rgb, w], -1))
    for i, a in enumerate(levels):
        al = a[..., 3]
        if i >= LEVELS:
            x = np.sort(al.ravel())
            t = x[min(len(x) - 1, int((1 - first) * len(x)))]
            al = np.clip(al * min(4, CUT / max(t, .02)), 0, 1)
        px = np.concatenate([np.clip(srgb(np.clip(a[..., :3], 0, 1)), 0, 1), al[..., None]], -1)
        Image.fromarray((px * 255 + .5).astype(np.uint8)).save(Path(out) / f'{name}_{i:02d}.png')
    return levels


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else Path(__file__).parent / 'copies'
    os.makedirs(out, exist_ok=True)
    from multiprocessing import Process
    jobs = [Process(target=make, args=(n, out)) for n in (sys.argv[2:] or ['SpruceSpray', 'PineSpray'])]
    [j.start() for j in jobs]
    [j.join() for j in jobs]
