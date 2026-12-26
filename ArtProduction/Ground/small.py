"""Two small pictures: the noise that breaks up the repeat of the ground, and the crown of a rain drop."""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from kit import OUT


def cloud(n, seed, steep, low, high):
    """Noise that tiles, with every brightness equally common. low, high: waves per tile. steep: how much the large ones prevail."""
    f = np.fft.fftfreq(n) * n
    wave = np.sqrt(f[:, None] ** 2 + (np.fft.rfftfreq(n) * n)[None] ** 2)
    s = np.fft.rfft2(np.random.default_rng(seed).standard_normal((n, n)))
    a = np.where((wave >= low) & (wave <= high), np.maximum(wave, 1e-6) ** (-steep / 2), 0) * np.exp(-(wave / high) ** 2)
    a = np.fft.irfft2(s * a, s=(n, n))
    even = np.empty(n * n)
    even[np.argsort(a.ravel())] = np.linspace(0, 1, n * n)
    return even.reshape(n, n)


def breakup():
    a = np.stack([cloud(512, 1, 2.6, 2, 90), cloud(512, 2, 2.2, 3, 128), cloud(512, 3, 2.0, 4, 160)], -1)
    Image.fromarray((a * 255 + .5).astype(np.uint8)).save(OUT / 'Breakup.png', optimize=True)
    return ['Breakup.png']


def splash():
    """Only the upper half stands above the ground, the lower one is hidden by it."""
    size, k = 128, 8
    n, rng = size * k, np.random.default_rng(5)
    image = Image.new('L', (n, n), 0)
    draw = ImageDraw.Draw(image)
    c, reach = n / 2, n / 2 * .93

    def blob(x, y, r, v):
        draw.ellipse((x - r, y - r, x + r, y + r), fill=int(v))
    for i in range(260):                                                # the rim, seen from the side
        a = i / 260 * 2 * np.pi
        x, y = c + np.cos(a) * reach * .40, c - reach * .035 + np.sin(a) * reach * .07
        blob(x, y, n * .0045 * (1 + .5 * np.sin(a * 5)), 150 if np.sin(a) > 0 else 95)
    jets = ((-1.05, .44, .8), (-.74, .66, 1), (-.43, .60, .9), (-.16, .84, 1.15), (.13, .63, .85), (.36, .77, 1.05), (.66, .58, .9), (.98, .48, .8))
    for a, length, w in jets:                                           # thrown outwards and bent by their own weight
        a += rng.uniform(-.06, .06)
        length *= rng.uniform(.92, 1.06)
        for i in range(61):
            t = i / 60
            x = c + np.sin(a) * reach * (.18 + length * t * .82)
            y = c - reach * .03 - np.cos(a * .8) * reach * length * (t - .17 * t * t)
            blob(x, y, n * .0088 * w * (1 - .62 * t), 215 - 60 * t)
        blob(x, y, n * .0135 * w, 255)
        if length > .55:
            q = rng.uniform(.06, .13)
            blob(x + np.sin(a) * reach * q, y - reach * q * .7, n * .0085 * w, 230)
    for i in range(9):
        a, r = rng.uniform(-1.2, 1.2), rng.uniform(.35, .86)
        blob(c + np.sin(a) * reach * r, c - np.cos(a) * reach * r * .86 - reach * .04, n * rng.uniform(.003, .0065), rng.uniform(130, 230))
    image = image.filter(ImageFilter.GaussianBlur(k * .55)).resize((size, size), Image.LANCZOS)
    a = np.asarray(image)
    Image.fromarray(np.dstack([np.full_like(a, 255)] * 3 + [a]), 'RGBA').save(OUT / 'Splash.png')
    return ['Splash.png']


def make(name):
    return breakup() if name == 'Breakup' else splash()
