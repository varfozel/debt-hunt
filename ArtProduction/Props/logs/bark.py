"""What the painted logs have in common: clouds, photos from the CC0 library, relief. Arrays: rows run along the log, columns once around it."""
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import os
import numpy as np
from PIL import Image
LIB = os.environ.get("CC0", DH_LIBRARY)
mix = lambda a, b, t: a + (b - a) * t
rad = np.radians


def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def zoom(a, h, w, wrap=True):
    """resizes softly; wrap: the right edge goes on at the left one"""
    a = np.asarray(a, np.float32); n, m = a.shape; k = 6; a = np.pad(a, ((0, 0), (k, k)), mode="wrap" if wrap else "edge"); return np.asarray(Image.fromarray(a).resize((w, h), Image.BICUBIC, box=(k, 0, k + m, n)))


def field(nu, nv, seed, octaves, gain, h, w, wrap=True):
    """clouds, nu of them side by side and nv one above the other, about -1 to 1"""
    r = np.random.default_rng(seed); out = np.zeros((h, w), np.float32); amp, total = 1, 0
    for o in range(octaves):
        n, m = int(round(nu * 2 ** o)), int(round(nv * 2 ** o))
        if n > w // 2 or m > h // 2: break
        out += amp * zoom(r.random((max(m, 2), max(n, 2))) * 2 - 1, h, w, wrap); total += amp * amp; amp *= gain
    return out / np.sqrt(total) * 1.25


def blur(a, sx, sy=None, wrap=True):
    sy = sx if sy is None else sy; py, px = int(3 * sy) + 1, 0 if wrap else int(3 * sx) + 1; b = np.pad(a, ((py, py), (px, px)), mode="edge")
    g = np.exp(-2 * np.pi ** 2 * ((np.fft.fftfreq(b.shape[0])[:, None] * sy) ** 2 + (np.fft.rfftfreq(b.shape[1])[None] * sx) ** 2)); b = np.fft.irfft2(np.fft.rfft2(b) * g, b.shape); return b[py:py + a.shape[0], px:px + a.shape[1]].astype(np.float32)


def relief(h, mx, my, wrap=False):
    """a normal picture (up is up) from heights; mx, my: meters of one pixel to the right and down"""
    n = np.stack([-(np.roll(h, -1, 1) - np.roll(h, 1, 1)) / (2 * mx), (np.roll(h, -1, 0) - np.roll(h, 1, 0)) / (2 * my), np.ones_like(h)], -1); n[:, 0], n[:, -1] = n[:, 1], n[:, -2]
    if not wrap: n[0], n[-1] = n[1], n[-2]
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def hollow(h, mm, tall=1.0, wrap=True):
    """how much sky a point sees; mm: millimeters of one pixel around, tall: how many pixels along are as long as one around"""
    return np.clip(1 - sum(np.maximum(0, blur(h, r / mm, r / mm * tall, wrap) - h) / d for r, d in ((3, .006), (8, .012), (22, .026))), .2, 1)


def picture(name, kind, mode="RGB", size=None):
    im = Image.open(f"{LIB}/ambientcg/materials/{name}/{name}_2K-JPG_{kind}.jpg").convert(mode); im = im.resize(size, Image.LANCZOS) if size else im; a = np.asarray(im, np.float32) / 255; return a if a.ndim == 3 else a[..., None]


def laid(a, h, w, seed):
    """two copies of a tile in different places that change over in clouds, so that nothing repeats along the log"""
    g = np.random.default_rng(seed); n, m = a.shape[:2]; y, x = np.arange(h), np.arange(w); at = lambda dy, dx: a[(y + dy)[:, None] % n, (x + dx)[None] % m]; c = smooth(-.12, .12, field(3, 8, seed + 1, 3, .5, h, w))[..., None]; return mix(at(*g.integers(0, 999, 2)), at(*g.integers(0, 999, 2)), c)


def scattered(a, h, w, seed):
    """for a long log: every next copy of the tile sits turned around it and some are mirrored, so one knot never comes back in line. The tile goes once around"""
    g = np.random.default_rng(seed); n, m = a.shape[:2]; y, x = np.arange(h), np.arange(w); d = int(g.integers(0, n)); assert m == w
    def copy(start, g):
        q = y + start; at = q // n; many = at.max() + 1; shift, flip = g.integers(0, m, many)[at], (g.random(many) < .5)[at]; return a[(q % n)[:, None], (np.where(flip[:, None], -1 - x, x) + shift[:, None]) % m]
    c = smooth(-.12, .12, field(3, 8, seed + 1, 3, .5, h, w) + 1.6 * np.cos(2 * np.pi * (y + d) / n)[:, None])[..., None]; return mix(copy(d, g), copy(d + n // 2, g), c)      # where one copy ends the other one lies on top


level = lambda a, px, k: a / mix(1, blur(a.mean(-1), px) / a.mean(), k)[..., None]                                                          # takes away the large light and dark places of a photo


def disc(name, turn, px, reach, inner=1.0):
    """a real cut trunk, stretched to a round one. reach: its radius in pixels; inner: how much of it the wood of the photo fills"""
    on = picture(name, "Opacity", "L")[..., 0] > .5; ys, xs = np.nonzero(on); cx, cy = xs.mean(), ys.mean(); e = np.pad(on, 1); ys, xs = np.nonzero(on & ~(e[:-2, 1:-1] & e[2:, 1:-1] & e[1:-1, :-2] & e[1:-1, 2:])); a = np.degrees(np.arctan2(cy - ys, xs - cx)) % 360; r = np.hypot(xs - cx, ys - cy)
    far = [r[(np.abs((a - k + 180) % 360 - 180) < 3) & (r > .6 * r.max())] for k in range(360)]; edge = np.array([np.median(q) if len(q) else np.nan for q in far]); k = np.arange(360); no = np.isnan(edge); edge[no] = np.interp(k[no], k[~no], edge[~no], period=360); k = np.exp(-np.linspace(-2, 2, 13) ** 2); edge = np.convolve(np.r_[edge[-6:], edge, edge[:6]], k / k.sum(), "valid")
    q = np.arange(px) + .5 - px / 2; X, Y = np.meshgrid(q, -q); rho, th = np.hypot(X, Y) / reach, np.degrees(np.arctan2(Y, X)) % 360; t = (th + turn) % 360; R = np.minimum(rho / inner, 1) * .975 * np.interp(t, np.arange(361), np.r_[edge, edge[0]])
    c = picture(name, "Color"); f = max(1, round(edge.mean() / reach / 1.3)); n = c.shape[0] // f; c = c[:n * f, :n * f].reshape(n, f, n, f, 3).mean((1, 3)); x, y = (cx + R * np.cos(rad(t))) / f - .5, (cy - R * np.sin(rad(t))) / f - .5; i, j = np.clip(x.astype(int), 0, n - 2), np.clip(y.astype(int), 0, n - 2); fx, fy = (x - i)[..., None].clip(0, 1), (y - j)[..., None].clip(0, 1)
    return ((c[j, i] * (1 - fx) + c[j, i + 1] * fx) * (1 - fy) + (c[j + 1, i] * (1 - fx) + c[j + 1, i + 1] * fx) * fy).astype(np.float32), rho, th
