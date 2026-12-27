"""The outline of the head of the axe: shapes and painter need the same one."""
import numpy as np


def soft(x, xs, ys):
    """a smooth line through points, with uneven steps"""
    xs, ys = np.array(xs, float), np.array(ys, float); m = np.gradient(ys, xs); i = np.clip(np.searchsorted(xs, x, "right") - 1, 0, len(xs) - 2); h = xs[i + 1] - xs[i]; t = (x - xs[i]) / h; return (2 * t ** 3 - 3 * t ** 2 + 1) * ys[i] + (t ** 3 - 2 * t ** 2 + t) * h * m[i] + (-2 * t ** 3 + 3 * t ** 2) * ys[i + 1] + (t ** 3 - t ** 2) * h * m[i + 1]


# stations from the poll to the edge: x below, y below, x above, y above, half the thickness
ST = np.array([(-.0930, .6365, -.0930, .6925, .0138), (-.0800, .6335, -.0800, .6945, .0150), (-.0670, .6285, -.0670, .6950, .0172), (-.0550, .6215, -.0550, .6950, .0181), (-.0430, .6285, -.0430, .6945, .0173), (-.0300, .6370, -.0300, .6935, .0147), (-.0160, .6412, -.0160, .6922, .0118),
               (.0020, .6405, .0020, .6908, .0097), (.0200, .6335, .0200, .6908, .0083), (.0400, .6215, .0400, .6928, .0069), (.0600, .6070, .0600, .6965, .0056), (.0780, .5920, .0785, .7012, .0044), (.0900, .5812, .0908, .7050, .0034), (.1000, .5722, .1006, .7085, .0003)])
BULGE = [0, 0, 0, 0, 0, 0, 0, 0, 0, .0010, .0030, .0056, .0078, .0095]; HOLLOW = [.05, .05, .06, .06, .06, .08, .12, .18, .24, .30, .34, .34, .30, .0]; Q = np.arange(14.)


def plane(st, t):
    """x and y at the station st (0 the poll, 13 the edge) and the height t from below to above"""
    f = lambda col: soft(st, Q, col); x0, y0, x1, y1 = (f(ST[:, i]) for i in range(4)); return x0 + (x1 - x0) * t + np.maximum(f(BULGE), 0) * (1 - np.abs(2 * t - 1) ** 2.1), y0 + (y1 - y0) * t
