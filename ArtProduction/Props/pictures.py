"""Turns the baked numbers of one prop into its pictures: fills the gaps between the pieces, packs smoothness, writes PNG.
  python pictures.py ID [size of the finished picture]"""
import sys
import numpy as np
from PIL import Image
from place import OUT


def spread(a, known, steps):
    """grows every piece into the empty space around it, so that smaller mip levels do not pick up black"""
    a, known = a.copy(), known.copy()
    for _ in range(steps):
        s, n = np.zeros_like(a), np.zeros(known.shape, np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            k = np.roll(known, (dy, dx), (0, 1)); s += np.roll(a, (dy, dx), (0, 1)) * k[..., None]; n += k
        new = (~known) & (n > 0); a[new] = s[new] / n[new][:, None]; known |= new
        if known.all(): return a
    # the rest from ever coarser pictures
    w = known.astype(np.float32); rows = [(a * w[..., None], w)]
    while rows[-1][1].shape[0] > 1:
        c, k = rows[-1]; n = c.shape[0] // 2; c, k = c.reshape(n, 2, n, 2, -1).sum((1, 3)), k.reshape(n, 2, n, 2).sum((1, 3)); g = np.minimum(k, 1); rows.append((c / np.maximum(k, 1e-6)[..., None] * g[..., None], g))
    up = rows.pop()[0]
    for c, k in reversed(rows): up = c + up.repeat(2, 0).repeat(2, 1) * (1 - k)[..., None]
    return up


def small(a, size):
    k = a.shape[0] // size
    return a if k <= 1 else a.reshape(size, k, size, k, -1).mean((1, 3))


def srgb(x): x = np.clip(x, 0, 1); return np.where(x <= .0031308, 12.92 * x, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)


def save(a, kind, id): Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)[::-1]).save(f"{OUT}/png/{id}_{kind}.png", compress_level=7)


if __name__ == "__main__":
    import os
    os.makedirs(f"{OUT}/png", exist_ok=True)
    id = sys.argv[1]; z = np.load(f"{OUT}/bake/{id}.npz"); px = z["color"].shape[0]; size = min(px, int(sys.argv[2]) if len(sys.argv) > 2 else px); steps = 3 if px <= 1024 else 4
    know = z["color"][..., 3] > .5
    def get(k): return small(spread(z[k][..., :3], z[k][..., 3] > .5, steps), size)
    c = get("color"); save(srgb(c), "BaseColor", id)
    m = get("mr"); save(np.stack([m[..., 0], m[..., 0], m[..., 0], 1 - m[..., 1]], -1), "MetallicSmoothness", id)
    n = get("normal") * 2 - 1; n /= np.maximum(1e-6, np.linalg.norm(n, axis=-1, keepdims=True)); save(n * .5 + .5, "Normal", id)
    a = get("ao"); save(np.repeat(a[..., :1], 3, -1), "Occlusion", id)
    if "glow" in z: save(srgb(get("glow")), "Emission", id)
    v = srgb(z["color"][know][:, :3]); print(f"pictures: {size} px, covered {know.mean():.0%}, mean colour #{''.join('%02X' % int(x * 255) for x in v.mean(0))}, metal {z['mr'][know][:, 0].mean():.2f}, rough {z['mr'][know][:, 1].mean():.2f}, normal z {n[..., 2].mean():.3f}")
