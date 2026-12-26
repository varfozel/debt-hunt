"""The needle cards: twigs of spruce and pine, drawn needle by needle. No photograph.

A card shows a piece of branch, about .60 by .78 m. The stem starts in the middle of the lower edge and grows upwards.
Transparent places decide how dense the forest is: a card that covers more than about .32 of its area looks like a broad leaf.
"""
import numpy as np
from PIL import Image, ImageDraw
from kit import OUT, linear, srgb

ASPECT = .78            # width of a card over its length
SIZE = 2048             # drawn twice as large as it is saved
KINDS = {
    # another seed gives another twig of the same kind
    'SpruceSpray': dict(seed=12, spruce=True, needle=(.0170, .0245), gaps=(.0030, .0021, .0030), rim=.024,
                        bark=(.080, .058, .036), colour=(.100, .126, .070)),
    'PineSpray': dict(seed=7, spruce=False, needle=(.058, .088), gaps=(.0040, .0032, .0050), rim=.075,
                      bark=(.105, .068, .040), colour=(.104, .126, .074)),
}


class Twig:
    """Shoots as lines in card lengths: x to the side, y along the stem."""

    def __init__(self, seed):
        self.rng = np.random.default_rng(seed)
        self.shoots = []        # points, thickness, order (0 stem, 1 side shoot, 2 twig), height above the card

    def any(self, a, b):
        return self.rng.uniform(a, b)

    def grow(self, p, angle, length, order, height, bend=0, thick=.0045):
        n = max(6, int(length / .012))
        points, step = [p], length / n
        for _ in range(n):
            angle += bend / n + self.any(-.035, .035)
            p = (p[0] + np.sin(angle) * step, p[1] + np.cos(angle) * step)
            points.append(p)
        points = np.array(points)
        self.shoots.append((points, thick, order, height))
        return points

    @staticmethod
    def at(points, s):
        f = s * (len(points) - 1)
        i = min(int(f), len(points) - 2)
        d = points[i + 1] - points[i]
        return points[i] + d * (f - i), np.arctan2(d[0], d[1])

    def spruce(self):
        """Side shoots stand apart, so that the sky shows between them. Every one carries a few short twigs, longer near the stem."""
        any_ = self.any
        lean = any_(-.03, .03)
        stem = self.grow((0, 0), lean, .90, 0, .5, any_(-.12, .12), .0060)
        s, side = .07, 1
        while s < .95:
            for k in (1, -1) if any_(0, 1) < .60 else (side,):
                if any_(0, 1) < .10:
                    continue
                q, a = self.at(stem, np.clip(s + any_(-.014, .014), 0, .97))
                length = (.07 + .44 * (1 - s) ** .8) * min(1, .45 + s * 4.2) * any_(.70, 1.15)
                angle = np.radians(any_(48, 64) - 14 * s) * k
                height = any_(.2, .9)
                shoot = self.grow(tuple(q), a + angle, length, 1, height, -k * any_(.05, .42), .0033)
                t, m = .22 + any_(0, .10), k
                while t < .86:
                    if any_(0, 1) < .80:
                        u, c = self.at(shoot, t)
                        short = (.022 + .27 * length * (1 - t) ** .9) * any_(.65, 1.2)
                        turn, height = np.radians(any_(38, 56)) * m, any_(0, 1)
                        self.grow(tuple(u), c + turn, short, 2, height, -m * any_(.05, .35), .0020)
                    t += any_(.026, .048) / max(length, .1)
                    m = -m
            s += any_(.050, .076) * (1 - .35 * s)
            side = -side

    def pine(self):
        any_ = self.any
        lean = any_(-.05, .05)
        stem = self.grow((0, 0), lean, .86, 0, .5, any_(-.22, .22), .0088)
        s, side = .16, 1
        while s < .9:
            for k in (1, -1) if any_(0, 1) < .55 else (side,):
                q, a = self.at(stem, s)
                length = (.13 + .40 * (1 - s) ** .8) * min(1, .5 + s * 2.4) * any_(.75, 1.1)
                turn, height = np.radians(any_(42, 66)) * k, any_(.2, .9)
                shoot = self.grow(tuple(q), a + turn, length, 1, height, -k * any_(.35, .9), .0056)
                for t in (any_(.42, .58), any_(.68, .8)):
                    for j in (1, -1):
                        if any_(0, 1) < .28:
                            continue
                        u, c = self.at(shoot, t)
                        turn = np.radians(any_(34, 58)) * j
                        short, height = (.055 + .22 * length) * any_(.7, 1.1), any_(0, 1)
                        self.grow(tuple(u), c + turn, short, 2, height, -j * any_(.2, .6), .0036)
            s += any_(.10, .15)
            side = -side

    def fit(self, rim):
        """The whole branch stands free of the edges, needles included. What an edge cuts off looks like a sawn board."""
        points = np.concatenate([z[0] for z in self.shoots])
        wide = max(points[:, 0].max(), -points[:, 0].min()) + rim
        high = points[:, 1].max() + rim
        scale = np.array([min(1.06, .488 * ASPECT / wide), min(1.06, .985 / high)])
        self.shoots = [(z[0] * scale,) + z[1:] for z in self.shoots]


def draw(twig, spruce, needle, gaps, bark):
    """From the lowest shoot to the highest, in three layers: needles of the under side, wood with needles, needles on top."""
    any_ = twig.any
    colour, alpha = Image.new('RGB', (SIZE, SIZE), (60, 70, 48)), Image.new('L', (SIZE, SIZE), 0)
    on_colour, on_alpha = ImageDraw.Draw(colour), ImageDraw.Draw(alpha)

    def line(p, q, width, c):
        ends = [((x / ASPECT + .5) * SIZE, (1 - y) * SIZE) for x, y in (p, q)]
        width = max(1, int(round(width * SIZE)))
        on_colour.line(ends, fill=tuple(int(v) for v in np.clip(srgb(np.array(c)), 0, 1) * 255), width=width)
        on_alpha.line(ends, fill=255, width=width)

    for layer in (0, 1, 2):
        for points, thick, order, height in sorted(twig.shoots, key=lambda z: (z[3], -z[2])):
            length = np.linalg.norm(np.diff(points, axis=0), axis=1).sum()
            n = int(length / gaps[layer])
            shade = .42 + .62 * height
            if layer == 1:
                wood = np.array(bark) * (.7 + .5 * height)
                for i in range(len(points) - 1):
                    thin = 1 - .7 * i / len(points)
                    line(points[i], points[i + 1], thick * thin * (1. if order else 1.15), wood * any_(.8, 1.2))
            for i in range(n):
                t = (i + any_(0, 1)) / n
                p, a = twig.at(points, t)
                if spruce:
                    spruce_needles(any_, line, layer, order, height, shade, needle, t, p, a)
                else:
                    pine_needles(any_, line, layer, order, shade, needle, t, p, a)
    return colour, alpha


def spruce_needles(any_, line, layer, order, height, shade, needle, t, p, a):
    if order == 0 and t < .10 and any_(0, 1) < .6:
        return
    for k in (1, -1):
        if any_(0, 1) < .06:
            continue
        # All three ranges are drawn every time. The chance goes on in the same way whatever the layer is.
        spread = np.radians((any_(48, 72), any_(38, 64), any_(8, 42))[layer]) * (1 - .45 * max(0, (t - .85) / .15))
        length = any_(*needle) * (1, 1, .72)[layer] * (1 - .35 * max(0, (t - .8) / .2))
        fresh = max(0, (t - .62) / .38) * (order > 0) * height          # young needles at the tips are lighter
        old, middle, young = np.array((.040, .058, .034)), np.array((.078, .105, .058)), np.array((.155, .185, .085))
        c = (old, old * .45 + middle * .55, middle)[layer] * shade * any_(.72, 1.28)
        c = c * (1 - .55 * fresh) + young * (.55 * fresh) * shade * any_(.8, 1.2)
        if any_(0, 1) < .006:
            c = np.array((.17, .095, .04)) * shade                      # a dead one now and then
        q = (p[0] + np.sin(a + spread * k) * length, p[1] + np.cos(a + spread * k) * length)
        m = (p[0] * .55 + q[0] * .45, p[1] * .55 + q[1] * .45)
        line(p, m, .00135, c * .72)
        line(m, q, .00115, c * 1.08)


def pine_needles(any_, line, layer, order, shade, needle, t, p, a):
    """Two needles from one place, thick towards the end of the shoot, bare wood behind them."""
    bare = .55 if order == 0 else .25
    if any_(0, 1) > (.10 if order == 0 else .30) + .95 * max(0, (t - bare) / .45):
        return
    k = 1 if any_(0, 1) < .5 else -1
    spread = np.radians((any_(34, 78), any_(22, 66), any_(4, 46))[layer]) * (1 - .35 * t)
    length = any_(*needle) * (1, 1, .8)[layer]
    old, middle = np.array((.040, .056, .038)), np.array((.085, .108, .066))
    c = (old, old * .4 + middle * .6, middle)[layer] * shade * any_(.7, 1.3)
    if any_(0, 1) < .03:
        c = np.array((.20, .115, .045)) * shade
    for d in (0, np.radians(any_(4, 11))):
        b, bow = a + spread * k + d, any_(-.12, .12)
        m = (p[0] + np.sin(b) * length * .5, p[1] + np.cos(b) * length * .5)
        q = (m[0] + np.sin(b + bow) * length * .5, m[1] + np.cos(b + bow) * length * .5)
        line(p, m, .00150, c * .78)
        line(m, q, .00120, c * 1.06)


def finish(colour, alpha, mean):
    """Half size, the wanted mean colour, and colour under the empty places. Without it the small mip levels get grey rims."""
    from scipy.ndimage import gaussian_filter
    k = SIZE // 1024
    half = lambda v: v.reshape(1024, k, 1024, k, -1).mean((1, 3))
    a = np.asarray(alpha, np.float32) / 255
    c = linear(np.asarray(colour, np.float32) / 255)
    cover = half(a)[..., 0]
    c = half(c * a[..., None]) / np.maximum(cover, 1e-4)[..., None]
    cover[0] = cover[:, 0] = cover[:, -1] = 0
    mean = np.array(mean)
    c = c * (mean / c[cover > .46].mean(0))
    total, weight = c * cover[..., None], cover.copy()
    for r in (2, 6, 18, 60):
        g = np.stack([gaussian_filter(c[..., i] * cover, r) for i in range(3)], -1)
        h = gaussian_filter(cover, r)
        f = np.clip(h / .02, 0, 1)[..., None] * (1 - np.clip(weight / .05, 0, 1))[..., None]
        total += f * g / np.maximum(h, 1e-5)[..., None]
        weight += f[..., 0]
    c_all = np.where(weight[..., None] < .01, mean, total / np.maximum(weight, 1e-4)[..., None])
    print('  covers %.3f of the card' % (cover > .46).mean())
    return np.concatenate([np.clip(srgb(np.clip(c_all, 0, 1)), 0, 1), cover[..., None]], -1)


def make(name):
    k = KINDS[name]
    twig = Twig(k['seed'])
    twig.spruce() if k['spruce'] else twig.pine()
    twig.fit(k['rim'])
    card = finish(*draw(twig, k['spruce'], k['needle'], k['gaps'], k['bark']), k['colour'])
    Image.fromarray((card * 255 + .5).astype(np.uint8)).save(OUT / f'{name}.png')
    return [f'{name}.png']
