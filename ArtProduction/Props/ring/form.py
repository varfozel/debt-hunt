"""Puts the stones of the library around the fire: for every stone its triangles in the frame of the ring, near and far. Used by paint.py (where is the inner side) and ring.py."""
import os
import numpy as np
from sheet import STONES, AT
HERE = os.path.dirname(os.path.abspath(__file__)); ROCKS = os.environ.get("ROCKS", HERE + "/../rocks.npz"); TILE = 1 / 3


def stones(kind):
    """{number: (picture, tile in it, [(corners, normals, places in the tile) for every tier])}"""
    Z = np.load(ROCKS); out = {}
    for i, ((name, size, yaw, sunk), (x, z)) in enumerate(zip(STONES, AT[kind])):
        g = np.random.default_rng(31 * i + (5 if kind == "warm" else 8)); P0 = Z[f"{name}|0|p"].astype(float); q = P0.reshape(-1, 3); c = (q.min(0) + q.max(0)) / 2; ext = np.ptp(q, axis=0); k = size / max(ext[0], ext[2]); a = np.arctan2(z, x); f = np.pi / 2 - a + np.radians(yaw * .25 % 30 - 15 + (180 if yaw % 40 > 20 else 0) + (90 if ext[2] > ext[0] else 0)); f = -a + np.pi / 2 + (f - np.pi / 2 + a); Q = np.array([[np.cos(f), 0, np.sin(f)], [0, 1, 0], [-np.sin(f), 0, np.cos(f)]]); t = g.uniform(-.12, .12, 2); M = np.array([[1, -t[0], 0], [t[0], 1, -t[1]], [0, t[1], 1]]) @ Q
        q = (q - c) * k @ M.T; at = np.array([x, 0, z]) - (q.min(0) + q.max(0)) / 2; far = np.hypot(*(q + at)[:, [0, 2]].T).max(); at -= np.array([np.cos(a), 0, np.sin(a)]) * max(0, far - .672); at[1] = -q[:, 1].min() - min(sunk * np.ptp(q[:, 1]), .075); at[1] = min(at[1], .165 - q[:, 1].max()); u0 = Z[f"{name}|0|u"].reshape(-1, 2); m = np.floor(np.median(u0, 0) / TILE) * TILE
        out[i] = (name.split(":")[0], m, [((Z[f"{name}|{j}|p"] - c) * k @ M.T + at, Z[f"{name}|{j}|n"] @ M.T, np.clip((Z[f"{name}|{j}|u"] - m) / TILE, 0, 1)) for j in range(3)])
    return out


def height(x, z, seed=0):
    """of the ash above the ground"""
    x, z = np.asarray(x, float), np.asarray(z, float); g = np.random.default_rng(70 + seed); r = np.hypot(x, z); h = .020 + .040 * np.clip(1 - (np.hypot(x - .03, z + .02) / .36) ** 2, 0, 1) ** 1.3
    for _ in range(26): a, d, w, t = g.uniform(0, 6.28), .44 * np.sqrt(g.uniform(0, 1)), g.uniform(.035, .10), g.uniform(-.010, .015); h = h + t * np.exp(-((x - d * np.cos(a)) ** 2 + (z - d * np.sin(a)) ** 2) / w ** 2)
    return np.maximum(h * np.clip((.66 - r) / .20, 0, 1) ** .7 + .004, .004)
