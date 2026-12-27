"""Where everything lies on the sheet of the axe. name: x, y, width, height in pixels of 1024 x 1024."""
import numpy as np
A = B = 1024
R = dict(haft=(4, 4, 1016, 150), haft2=(4, 162, 1016, 150), left=(4, 320, 505, 353), right=(515, 320, 505, 353), rim=(4, 681, 660, 84), poll=(672, 681, 150, 84), top=(830, 681, 130, 84), foot=(4, 773, 150, 96), steel=(162, 773, 96, 96))
HAFT, HALF = .7280, .3640                    # the haft in two pieces, one above the other
X0, X1, Y0, Y1 = -.0980, .1120, .5665, .7133     # what the two cheeks show of the plane of the axe
SIZE = dict(haft=(HALF, .0525), haft2=(HALF, .0525), left=(X1 - X0, Y1 - Y0), right=(X1 - X0, Y1 - Y0), rim=(.270, .036), poll=(.062, .032), top=(.050, .026), foot=(.052, .033), steel=(.04, .04))
R = {k: (*v, *SIZE[k]) for k, v in R.items()}


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
