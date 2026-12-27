"""Where everything lies on the sheet of the handcart. name: x, y, width, height in pixels of 2048 x 2048, and the size in meters that the piece has in the world."""
import numpy as np
A = B = 2048; M = 1024.
R = {}
for i in range(4): R[f"floor{i}"] = (0, 4 + 160 * i, 2048, 154)
for i in range(4): R[f"side{i}"] = (0, 644 + 150 * i, 2048, 144)
R.update(beam=(0, 1244, 2048, 116), ash=(0, 1366, 2048, 104), rim=(0, 1476, 2048, 64), iron=(0, 1546, 2048, 64), tread=(0, 1616, 2048, 64), end0=(4, 1686, 150, 150), end1=(160, 1686, 150, 150), end2=(316, 1686, 150, 150), end3=(472, 1686, 150, 150), spoke=(628, 1686, 400, 150), hub=(1034, 1686, 400, 150),
         plate=(1440, 1686, 150, 150), black=(1596, 1686, 150, 150), mud=(1752, 1686, 292, 150), rope=(0, 1842, 2048, 40), post=(0, 1890, 2048, 150))
R = {k: (*v, v[2] / M, v[3] / M) for k, v in R.items()}; R["rope"] = (*R["rope"][:4], 1.5, .06)


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
