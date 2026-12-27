"""The caps: how high and how wide they are from the middle over the rim to the gills, where something has bitten them, and where every mushroom of a clump stands. Heights and widths in radii of the cap."""
import numpy as np


def curve(pts, n=241):
    """a smooth line through the points, walked with even steps"""
    P = np.array(pts, float); d = np.r_[0, np.cumsum(np.hypot(*np.diff(P, axis=0).T))]; m = np.gradient(P, d, axis=0); t = np.linspace(0, d[-1], 8 * n); i = np.clip(np.searchsorted(d, t, side="right") - 1, 0, len(d) - 2); h = (d[i + 1] - d[i])[:, None]; s = ((t - d[i]) / (d[i + 1] - d[i]))[:, None]
    Q = (2 * s ** 3 - 3 * s ** 2 + 1) * P[i] + (s ** 3 - 2 * s ** 2 + s) * h * m[i] + (3 * s ** 2 - 2 * s ** 3) * P[i + 1] + (s ** 3 - s ** 2) * h * m[i + 1]; Q[:, 0] = np.clip(Q[:, 0], 0, 1); run = np.r_[0, np.cumsum(np.hypot(*np.diff(Q, axis=0).T))]; e = np.linspace(0, run[-1], n); return np.stack([np.interp(e, run, Q[:, j]) for j in (0, 1)], 1)


TOP = dict(old=curve([(0, .150), (.12, .165), (.27, .225), (.46, .275), (.65, .262), (.81, .190), (.925, .075), (.985, -.03), (1, -.085), (.975, -.120), (.93, -.118)]),       # sunken in the middle, rim rolled in
           young=curve([(0, .46), (.2, .445), (.4, .392), (.6, .290), (.78, .155), (.91, .01), (.985, -.13), (1, -.20), (.965, -.245), (.90, -.235)]),
           bell=curve([(0, .70), (.09, .68), (.22, .60), (.42, .46), (.62, .29), (.80, .08), (.93, -.12), (1, -.27), (.985, -.30)]), flat=curve([(0, .33), (.09, .325), (.22, .275), (.44, .225), (.66, .155), (.85, .045), (.96, -.05), (1, -.105), (.985, -.13)]))
UNDER = dict(old=curve([(.93, -.118), (.86, -.075), (.68, -.025), (.45, -.012), (.27, -.035), (.17, -.080)]), young=curve([(.90, -.235), (.82, -.16), (.62, -.06), (.40, -.02), (.18, -.04)]), bell=curve([(.985, -.30), (.84, -.10), (.58, .08), (.32, .17), (.12, .19)]), flat=curve([(.985, -.13), (.82, -.045), (.55, .01), (.30, .03), (.10, .02)]))


def limit(th, bites):
    """how far out the cap still reaches in every direction, 1 where nothing is missing. bites: direction, half its width, depth, seed"""
    th = np.asarray(th, float); L = np.ones_like(th)
    for a, w, d, seed in bites: u = ((th - a + np.pi) % (2 * np.pi) - np.pi) / w; on = np.abs(u) < 1; L = np.where(on, np.minimum(L, 1 - d * np.sqrt(np.clip(1 - u * u, 0, 1)) * (1 + .13 * np.sin(7 * u + seed) + .05 * np.sin(17 * u + 2 * seed))), L)
    return L


# one line for every mushroom (all on the sheet "cap" share its bite, painted there with a brown seam): shape, sheet, radius, where it stands (x, z), height of the gills above the moss, lean (yaw, degrees), radius of the stem, bites, turned over
FOREST = [("old", "cap", .068, (-.022, .012), .088, (205, 13), .0150, [(3.95, .50, .30, 1.0)], False), ("young", "cap2", .050, (.066, .052), .060, (52, 15), .0130, [], False),
          ("young", "cap2", .0245, (.026, -.062), .030, (150, 9), .0095, [], False), ("old", "cap", .053, (.088, -.040), 0, (118, 148), .0120, [(3.95, .50, .30, 1.0)], True)]
SWAMP = [("flat", "cap", .046, (-.012, .016), .128, (250, 10), .0052, [(4.4, .42, .28, 1.0)], False), ("bell", "cap2", .030, (.040, .034), .104, (40, 16), .0043, [], False), ("bell", "cap2", .022, (-.058, .044), .078, (300, 20), .0036, [], False), ("flat", "cap", .034, (.052, -.028), .074, (110, 19), .0044, [(4.4, .42, .28, 1.0)], False),
         ("bell", "cap2", .0165, (-.036, -.036), .052, (215, 22), .0031, [], False), ("bell", "cap2", .0125, (.010, -.052), .036, (170, 14), .0028, [], False), ("flat", "cap", .036, (-.082, -.018), 0, (240, 152), .0045, [(4.4, .42, .28, 1.0)], True)]
