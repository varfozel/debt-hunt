"""Where everything lies on the one sheet of the three split fences. name: x, y, width, height in pixels of 2048 x 1024, and the size in meters."""
import numpy as np
A, B = 2048, 1024; M = 1400.
R = dict(skin=(4, 4, 2040, 200), bark=(4, 212, 2040, 232), split0=(4, 452, 2040, 140), split1=(4, 600, 2040, 140), split2=(4, 748, 2040, 140), end0=(4, 896, 122, 122), end1=(134, 896, 122, 122), end2=(264, 896, 122, 122), cut=(394, 896, 700, 60), withy=(394, 964, 1000, 40))
R = {k: (*v, v[2] / M, v[3] / M) for k, v in R.items()}


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
