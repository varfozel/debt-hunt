"""Where everything lies on the sheet of the scrap metal. name: x, y, width, height in pixels of 1024 x 1024, and the size in meters that the piece has in the world."""
import numpy as np
A = B = 1024; M = 1500.
R = dict(panel=(4, 4, 500, 440), inner=(512, 4, 508, 440), gear=(4, 452, 280, 280), pipe=(292, 452, 728, 118), flange=(292, 578, 150, 150), angle=(450, 578, 570, 60), rebar=(450, 646, 570, 34), spring=(450, 688, 570, 40), teeth=(4, 740, 600, 46), wire=(612, 740, 408, 20), dark=(612, 768, 60, 60), nut=(680, 768, 90, 90), hub=(4, 794, 420, 60), steel=(432, 794, 60, 60), red=(4, 862, 600, 80), pipe2=(4, 950, 1016, 68))
R = {k: (*v, v[2] / M, v[3] / M) for k, v in R.items()}


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
