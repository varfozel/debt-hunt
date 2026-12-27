"""The pair of boots in the camp: the shape of the boots from the finds, one standing, one fallen over, in black leather with dry mud.
  python boots.py PROJECT OUT
Written under the old names (DH_BOOT_PAIR_V02), so the ids stay and no prefab has to change."""
import os, shutil, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../../spots/parts"), os.environ.get("SPLIT", HERE + "/../../split")]
PROJECT, OUT = sys.argv[1:3]
import plain, split, keep
from coat import *
SRC, SET = "Assets/Campaign/Props/Finds/Boots/DH_LOOT_BOOTS_V01", "Assets/Art/Production/"; NAME = "DH_BOOT_PAIR_V02"


def turn(axis, deg): a = np.radians(deg); c, s = np.cos(a), np.sin(a); return np.array({"y": [[c, 0, s], [0, 1, 0], [-s, 0, c]], "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]], "x": [[1, 0, 0], [0, c, -s], [0, s, c]]}[axis])


def load(path):
    """corners, normals, places and the loose piece of every triangle"""
    g = next(iter(split.read(path)[0].values())); s = np.flatnonzero(np.r_[True, g.end[:-1]]); n = np.flatnonzero(g.end) - s + 1; t = np.concatenate([np.stack([s[n > k + 1], s[n > k + 1] + k, s[n > k + 1] + k + 1], 1) for k in range(1, n.max() - 1)])
    P, N, U = g.v[g.idx[t]], g.normal[t], g.uv[0][1][t]; up = np.arange(len(g.v))
    def root(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for a, b, c in g.idx[t]: up[root(a)] = root(b); up[root(b)] = root(c)
    return P, N, U, np.array([root(i) for i in g.idx[t][:, 0]])


tiers = [load(f"{PROJECT}/{SRC}{x}.fbx") for x in ("", "_LOD1", "_LOD2")]; P0 = tiers[0][0]; lo, hi = P0.reshape(-1, 3).min(0), P0.reshape(-1, 3).max(0); mid = (lo + hi) / 2; print("finds", lo.round(3), hi.round(3), [len(t[0]) for t in tiers])


def halves(t):
    """which triangles belong to the boot on the right"""
    P, _, _, piece = t; right = np.zeros(len(P), bool)
    for p in np.unique(piece): on = piece == p; right[on] = P[on].reshape(-1, 3)[:, 0].mean() > mid[0]
    return right


def pose():
    P, N, U, _ = tiers[0]; r = halves(tiers[0]); a, b = P[~r].reshape(-1, 3) - [mid[0], lo[1], mid[2]], P[r].reshape(-1, 3) - [mid[0], lo[1], mid[2]]
    A = turn("y", 9); p = a @ A.T; sa = np.array([-.205 - p[:, 0].min(), 0, -p[:, 2].mean() - .02]); edge = (p + sa)[:, 0].max()                        # the left one stands
    B = turn("y", -24) @ turn("z", -87) @ turn("y", 4); q = b @ B.T; sb = np.array([edge + .004 - q[:, 0].min(), -q[:, 1].min(), -q[:, 2].mean() + .015]); return A, sa, B, sb        # the right one lies on its outer side


A, sa, B, sb = pose(); shapes = []
for k, t in enumerate(tiers):
    P, N, U, _ = t; r = halves(t); P = P - [mid[0], lo[1], mid[2]]; p1, p2 = P[~r] @ A.T + sa, P[r] @ B.T + sb; p1[..., 1] = np.maximum(p1[..., 1], 0); p2[..., 1] = np.maximum(p2[..., 1], 0); shapes.append((np.concatenate([p1, p2]), np.concatenate([N[~r] @ A.T, N[r] @ B.T]), np.concatenate([U[~r], U[r]]))); print("tier", k, "left", int((~r).sum()), "right", int(r.sum()))
for k, tail in enumerate(("", "_LOD1", "_LOD2")): rel = f"{SET}Atlas/DH_BOOT_PAIR/{NAME}{tail}.fbx"; names = list(split.read(f"{PROJECT}/{rel}")[0]); assert len(names) == 1, names; keep.swap(split, PROJECT, OUT, rel, {names[0]: [shapes[k]]})

# the sheet: that of the finds, black instead of brown, with mud where the boot touched the ground
pic = lambda kind, mode="RGB": np.asarray(Image.open(f"{PROJECT}/{SRC}_{kind}.png").convert(mode), np.float32) / 255; c = pic("BaseColor"); h, w = c.shape[:2]; high = np.full((h, w), np.nan, np.float32); P, N, U, _ = tiers[0]; Y = P[..., 1] - lo[1]
for y, u in zip(Y, U):
    x, v = u[:, 0] * w, (1 - u[:, 1]) * h; x0, x1, y0, y1 = max(0, int(x.min()) - 1), min(w, int(x.max()) + 2), max(0, int(v.min()) - 1), min(h, int(v.max()) + 2); D = (x[1] - x[0]) * (v[2] - v[0]) - (x[2] - x[0]) * (v[1] - v[0])
    if abs(D) < 1e-9 or x1 <= x0 or y1 <= y0: continue
    yy, xx = np.mgrid[y0:y1, x0:x1] + .5; b1 = ((xx - x[0]) * (v[2] - v[0]) - (x[2] - x[0]) * (yy - v[0])) / D; b2 = ((x[1] - x[0]) * (yy - v[0]) - (xx - x[0]) * (v[1] - v[0])) / D; on = (b1 > -.1) & (b2 > -.1) & (b1 + b2 < 1.1); high[y0:y1, x0:x1][on] = (y[0] + (y[1] - y[0]) * b1 + (y[2] - y[0]) * b2)[on]
high = np.nan_to_num(high, nan=.2); l = lum(c); low = blur(l, 24, 24, False); pale = smooth(.42, .60, l)                                                # pale: laces, stitches, eyelets
leather = V(.066, .061, .058) * (.55 + 1.35 * np.clip(l / np.maximum(low, .02), .4, 1.9))[..., None] + V(.10, .092, .084) * np.clip(low - .20, 0, .5)[..., None]; new = mix(leather, c * V(.74, .72, .70), pale[..., None] * .85)
n = clouds(w, h, 26, 26, 5, 5, .6); fine = clouds(w, h, 120, 120, 6, 3); mud = smooth(.075, .012, high + .022 * n) * (.72 + .28 * smooth(-.6, .8, fine)); spat = smooth(1.35, 1.75, clouds(w, h, 70, 70, 7, 3)) * smooth(.20, .06, high); mud = np.clip(mud + .8 * spat, 0, 1)
new = mix(new, V(.235, .185, .135) * (1 + .20 * n + .16 * fine)[..., None], (mud * .88)[..., None]); s = pic("MetallicSmoothness", "RGBA"); s = np.concatenate([s[..., :3] * (1 - mud)[..., None], np.clip(s[..., 3:] + .06 * (1 - pale[..., None]), 0, .62) * (1 - .8 * mud[..., None])], -1)
os.makedirs(f"{OUT}/{SET}Textures/{NAME}", exist_ok=True); byte = lambda a: (np.clip(np.nan_to_num(a), 0, 1) * 255 + .5).astype(np.uint8)
for kind, a in (("BaseColor", byte(new)), ("MetallicSmoothness", byte(s)), ("Normal", None), ("Occlusion", None)):
    rel = f"{SET}Textures/{NAME}/{NAME}_{kind}.png"; shutil.copyfile(f"{PROJECT}/{SRC}_{kind}.png", f"{OUT}/{rel}") if a is None else Image.fromarray(a).save(f"{OUT}/{rel}", compress_level=6); shutil.copyfile(f"{PROJECT}/{rel}.meta", f"{OUT}/{rel}.meta"); print(kind, Image.open(f"{OUT}/{rel}").size, "before", Image.open(f"{PROJECT}/{rel}").size)
