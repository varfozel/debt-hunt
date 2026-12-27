"""The sheet of the split fences: spruce that has stood in the rain for years.   python paint.py OUT
Photos: CC0 library (polyhaven rough_wood, ambientcg Bark012, TreeEnd002, 003, 005). Lichen, damp, cracks and the twisted withies are computed."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots")]
from coat import *
from sheet import A, B, R
OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); S = Sheet(A, B, R, (.22, .19, .16)); bump = lambda x, w: np.exp(-(x / w) ** 2)
wood = np.rot90(ph("rough_wood"), axes=(0, 1)).copy(); bark, bh = np.rot90(cc("Bark012")).copy(), np.rot90(cc("Bark012", "Displacement", "L")).copy()                      # the ridges run along the wood
def gray(w, h, x0, y0, seed, sx=1.0, sy=1.15):
    """split spruce, weathered: color, height"""
    a = part(wood, w, h, sx, sy, x0, y0); l = lum(a); low = blur(l, 90, 30, False); d = l - low; d = np.clip(d / d.std(), -3, 2.6); N = lambda nu, nv, s, o=4, g=.5: clouds(w, h, nu, nv, s + seed * 50, o, g)
    c = V(.445, .415, .370) * (1 + .150 * d + .07 * N(5, 2, 1))[..., None]; c = mix(c, c * V(1.06, .94, .80), smooth(-.1, 1.1, N(6, 2, 2, 5))[..., None] * .75); c = mix(c, c * V(.60, .57, .54), smooth(.35, 1.4, N(8, 3, 3, 5, .6))[..., None] * .7); fibers = clouds(w, h, 14, 46, 4 + seed * 50, 3, .6); c = c * (1 + .06 * fibers)[..., None]; return c, .0007 * d + .0004 * fibers, d


BACK = 220
def loop(*maps):
    """the strip repeats along the wood without a seam: what follows after its end is blended into its beginning"""
    k = smooth(0, 1, np.arange(BACK, dtype=np.float32) / BACK); out = []
    for a in maps: q = k[None, :, None] if a.ndim == 3 else k[None]; a = a.copy(); a[:, :BACK] = a[:, -BACK:] * (1 - q) + a[:, :BACK] * q; out.append(a[:, :-BACK])
    return out


def lichen(c, h, r, seed, much, w, hh):
    """pale gray green crusts"""
    n = clouds(w, hh, 60, 8, 700 + seed, 5, .62); k = smooth(1.05 - much, 1.25 - much, n + .25 * clouds(w, hh, 9, 2, 710 + seed, 3)); s = clouds(w, hh, 240, 28, 720 + seed, 3); return mix(c, V(.500, .490, .385) * (1 + .16 * s)[..., None], (k * (.62 + .18 * s.clip(-1, 1)))[..., None]), h + .0005 * k * (1 + .4 * s), mix(r, .95, k)


for i, (name, x0, y0) in enumerate((("split0", 0, 60), ("split1", 700, 640), ("split2", 1300, 1240))):
    w, hh = R[name][2:4]; w += BACK; c, h, d = gray(w, hh, x0, y0, i + 1); mx, my = (np.mgrid[0:hh, 0:w][::-1].astype(np.float32) + .5) / 1400; g = np.random.default_rng(i); r = np.full((hh, w), .86, np.float32) - .03 * d
    for j in range(7):                                                                                                                                  # long cracks that follow the fibers
        xs, L, y1 = g.uniform(.12, 1.20), g.uniform(.10, .38), g.uniform(.01, .09); on = smooth(0, .03, mx - xs) * smooth(0, .05, xs + L - mx); line = my - y1 - .0022 * np.sin(mx * 21 + j * 2) - .0018 * clouds(w, hh, 26, 1, 40 + j + i * 10, 3); k = bump(line, .0007 + .0008 * on) * on; c = mix(c, V(.060, .046, .036), (k * .92)[..., None]); h -= .0022 * k; c = mix(c, c * 1.18, (bump(line - .0022, .0008) * on * .5)[..., None])
    c, h, r = lichen(c, h, r, i, .10 + .10 * (i == 1), w, hh); S.lay(name, *loop(c, h, r, np.clip(1 + .12 * np.minimum(d, 0), .55, 1)))
w, hh = R["bark"][2:4]; w += BACK; a, z = part(bark, w, hh, 1.0, 1.0, 100, 300), part(bh, w, hh, 1.0, 1.0, 100, 300)[..., 0]; l = lum(a)[..., None]; bc = mix(a, l * V(1.12, 1.0, .88), .45); bc = bc / lum(bc).mean() * V(.262, .226, .190).mean() * V(1.10, 1.0, .88); c, h = bc, .0045 * (z - z.mean()); c, h, r = lichen(c, h, np.full((hh, w), .93, np.float32), 5, .26, w, hh); S.lay("bark", *loop(c, h, r, np.clip(.62 + .9 * (z - z.min()) / np.ptp(z), .5, 1)))
w, hh = R["skin"][2:4]; w += BACK; c, h, d = gray(w, hh, 400, 1500, 6, 1.0, .85); c = mix(c, c * V(1.04, .93, .82), .6); a, z = part(bark, w, hh, 1.0, 1.0, 900, 1200), part(bh, w, hh, 1.0, 1.0, 900, 1200)[..., 0]; l = lum(a)[..., None]; bc = mix(a, l * V(1.12, 1.0, .88), .45); bc = bc / lum(bc).mean() * V(.262, .226, .190).mean() * V(1.10, 1.0, .88)
n = clouds(w, hh, 11, 3, 81, 5, .6) + .35 * clouds(w, hh, 70, 12, 82, 3); k = smooth(.42, .56, n); lip = np.clip(blur(k, 5, 5, False) - k, 0, 1); c = mix(c * (1 - .45 * lip)[..., None], bc, k[..., None]); h = h * (1 - k) + k * (.0040 + .0035 * (z - z.mean())); my = (np.mgrid[0:hh, 0:w][0].astype(np.float32) + .5) / 1400; g = np.random.default_rng(8)
for j in range(9):                                                                                                                                      # knots, where the branches were
    mx = (np.mgrid[0:hh, 0:w][1].astype(np.float32) + .5) / 1400; x0, y0, s_ = g.uniform(.18, 1.44), g.uniform(.02, .12), g.uniform(.006, .012); e = np.hypot((mx - x0) * .8, my - y0) / s_; q = smooth(1.15, .85, e); c = mix(c, V(.135, .095, .066) * (1 + .35 * np.sin(e * 9))[..., None], (q * .9)[..., None]); c = mix(c, c * .62, (bump(e - 1.1, .18) * .8)[..., None]); h = mix(h, .0025 * (1 - e * .4), q)
c, h, r = lichen(c, h, np.full((hh, w), .87, np.float32), 9, .30, w, hh); S.lay("skin", *loop(c, h, r, 1 - .5 * lip))
for i, n in enumerate(("TreeEnd002", "TreeEnd003", "TreeEnd005")):
    name = f"end{i}"; w, hh = R[name][2:4]; a = cc(n); q = a.shape[0]; a = shrink(a[int(q * .20):int(q * .80), int(q * .20):int(q * .80)], w, hh); l = lum(a); d = np.clip((l - blur(l, 14, 14, False)) / l.std(), -2.5, 2.5); c = V(.470, .425, .365) * (1 + .20 * d)[..., None]; yy, xx = np.mgrid[0:hh, 0:w]; xx, yy = (xx - w / 2) / w, (yy - hh / 2) / hh; an, rr = np.arctan2(yy, xx), np.hypot(xx, yy); k = np.zeros((hh, w), np.float32); g = np.random.default_rng(i + 20)
    for j in range(7): k = np.maximum(k, bump(((an - g.uniform(-np.pi, np.pi) + np.pi) % (2 * np.pi) - np.pi) * rr, .008) * smooth(.02, .10, rr) * smooth(.56, .30, rr * g.uniform(.8, 1.6)))
    c = mix(c, V(.055, .042, .034), (k * .85)[..., None]); S.lay(name, c * (1 - .25 * smooth(.3, .6, rr))[..., None], .0006 * d - .0015 * k, .9, 1 - .4 * k)
w, hh = R["cut"][2:4]; c, h, d = gray(w, hh, 900, 300, 12, 1.0, .9); c = mix(c, V(.545, .455, .340) * (1 + .14 * d)[..., None], .60); S.lay("cut", c, h, .84)
w, hh, mw, mh = R["withy"][2:]; mx, my = (np.mgrid[0:hh, 0:w][::-1].astype(np.float32) + .5) / 1400; tw = (mx / .034 + my / mh * .9) % 1; hump = np.sqrt(np.clip(1 - (2 * tw - 1) ** 2, 0, 1)); s = clouds(w, hh, 60, 3, 91, 4); c = V(.345, .295, .228) * (.55 + .52 * hump + .15 * s)[..., None]; c = mix(c, c * V(.72, .64, .55), smooth(.2, 1, clouds(w, hh, 16, 1, 92, 4))[..., None] * .7); S.lay("withy", c, .0035 * hump + .0003 * s, .80, .45 + .55 * hump); S.save(OUT, "DH_SPLIT_FENCE")
