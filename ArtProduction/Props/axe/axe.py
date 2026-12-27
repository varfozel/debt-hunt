"""The axe, new: a forged head with eye, ears, beard and ground edge, on a curved haft of ash with a slanted foot. The same frame as the delivered one: the haft stands on +Y, the edge looks along +X, the hand
closes at (-.045, .2, 0) round 33 mm (CampaignBodies.cs), so that nothing else has to change: prefabs, box, pose and ids stay.
  python axe.py PROJECT SHEET OUT"""
import os, shutil, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots"), os.environ.get("SPLIT", HERE + "/../split")]
PROJECT, SHEET, OUT = sys.argv[1:4]
import plain, split, keep
from shape import *
from sheet import HAFT, HALF, X0, X1, Y0, Y1
from form import soft, plane, ST, HOLLOW, Q
MODEL, PICS = "Assets/Art/Production/Atlas/DH_AXE/DH_AXE_V01", "Assets/Art/Production/Textures/DH_AXE/DH_AXE"; T = np.array; s = Shape("Axe")


# --- the haft: x of its middle, half its width along x and along z, at every height
TOP = .7012                                                                                                                                             # 6 mm above the eye
Y = [0, .012, .030, .060, .110, .160, .200, .280, .360, .440, .520, .580, .625, .660, TOP]
MID = [-.0590, -.0585, -.0560, -.0520, -.0470, -.0452, -.0450, -.0455, -.0470, -.0490, -.0515, -.0535, -.0548, -.0550, -.0550]
WA = [.0205, .0232, .0225, .0190, .0172, .0174, .0177, .0178, .0180, .0184, .0192, .0205, .0218, .0216, .0205]
WB = [.0120, .0146, .0148, .0139, .0135, .0139, .0142, .0142, .0140, .0137, .0130, .0122, .0110, .0104, .0098]
LEAN = .30                                                                                                                                              # the foot is cut at a slant, its toe looks to the side of the edge
def haft(k, ys, n):
    a = np.linspace(0, 2 * np.pi, n + 1); grow = 1 / np.cos(np.pi / n) ** .5; c, d = np.cos(a), np.sin(a); e = 2 / 2.35; cx, cz = np.sign(c) * np.abs(c) ** e, np.sign(d) * np.abs(d) ** e; y = T(ys, float); m, w, b = soft(y, Y, MID), soft(y, Y, WA), soft(y, Y, WB)
    P = np.stack([m[:, None] + w[:, None] * cx * grow, np.broadcast_to(y[:, None], (len(y), n + 1)), b[:, None] * cz * grow], -1); low = np.clip(1 - y / .05, 0, 1)[:, None]; P[..., 1] += low * (P[..., 0].max(1, keepdims=True) - P[..., 0]) * LEAN; P[..., 1] -= P[..., 1].min()
    e2 = .004; dy = (soft(np.minimum(y + e2, TOP), Y, MID) - soft(np.maximum(y - e2, 0), Y, MID)) / (np.minimum(y + e2, TOP) - np.maximum(y - e2, 0)); dw = (soft(np.minimum(y + e2, TOP), Y, WA) - soft(np.maximum(y - e2, 0), Y, WA)) / (np.minimum(y + e2, TOP) - np.maximum(y - e2, 0))
    q = 2.35 - 1; nx, nz = np.sign(cx) * np.abs(cx) ** q / w[:, None], np.sign(cz) * np.abs(cz) ** q / b[:, None]; L = np.hypot(nx, nz); nx, nz = nx / L, nz / L; N = unit(np.stack([nx, -(dw[:, None] * np.abs(nx) + dy[:, None] * nx), nz], -1)); row = np.abs(a / np.pi % 2 - 1)     # 1 in front, 0 at the back
    split_ = int(np.argmin(np.abs(y - HALF)))
    for piece, i0, i1, off in (("haft", 0, split_, 0), ("haft2", split_, len(y) - 1, HALF)): u = np.clip((P[i0:i1 + 1, :, 1] - off) / HALF, 0, 1); s.net(k, P[i0:i1 + 1], uv(piece, u, np.broadcast_to(row, u.shape)), N[i0:i1 + 1])
    for j, sg, piece in ((0, -1, "foot"), (-1, 1, "top")): r = P[j]; mid = r[:-1].mean(0); nn = unit(np.cross(r[n // 3] - r[0], r[2 * n // 3] - r[0])); nn = nn * np.sign(nn[1]) * sg; w_, b_ = (.026, .0165) if j == 0 else (.025, .013); s.fan(k, mid, r, nn, uv(piece, .5, .5), uv(piece, .5 + (r[:, 0] - mid[0]) / (2 * w_), .5 + r[:, 2] / (2 * b_)))
haft(0, [0, .005, .014, .026, .042, .062, .088, .118, .155, .200, .245, .300, .364, .420, .475, .525, .565, .598, .622, .640, .690, .6990, TOP], 14); haft(1, [0, .014, .045, .100, .200, .364, .500, .600, TOP], 7); haft(2, [0, .06, .364, TOP], 4)

# --- the head
def head(st, t):
    """the side of the head that looks to +z, at the station st (0 the poll, 13 the edge) and the height t from below to above"""
    st, t = np.broadcast_arrays(T(st, float), T(t, float)); r = np.abs(2 * t - 1); x, y = plane(st, t); h = np.maximum(soft(st, Q, ST[:, 4]) * (1 - soft(st, Q, HOLLOW) * r ** 2.4), .00025); edge = np.clip(np.minimum(t, 1 - t) / .035, 0, 1); return np.stack([x, y, h * (.74 + .26 * edge)], -1)
def slope(st, t, d=.02):
    lo, hi = np.maximum(st - d, 0), np.minimum(st + d, 13); a = head(hi, t) - head(lo, t); t0, t1 = np.clip(t, .04, .96) - .01, np.clip(t, .04, .96) + .01; b = head(st, t1) - head(st, t0); n = np.cross(a, b); return unit(n * np.sign(n[..., 2:]))
place = lambda P: ((P[..., 0] - X0) / (X1 - X0), (P[..., 1] - Y0) / (Y1 - Y0))
def cheeks(k, st, t, bevel=True):
    st, t = T(st, float), T(t, float); S, H = np.meshgrid(st, t, indexing="ij"); P = head(S, H); N = slope(S, H); last = int(np.argmin(np.abs(st - 12))) if bevel else len(st) - 1
    for sg, piece in ((1, "left"), (-1, "right")):
        F = T([1, 1, sg]); W = uv(piece, *place(P)); e0, e1 = (1, len(t) - 2) if k == 0 else (0, len(t) - 1)
        s.net(k, P[:last + 1, e0:e1 + 1] * F, W[:last + 1, e0:e1 + 1], N[:last + 1, e0:e1 + 1] * F)
        if bevel: q = P[last:]; g_ = unit(np.cross(q[1] - q[0], np.gradient(q[0], axis=0))); g_ = g_ * np.sign(g_[:, 2:]); s.net(k, q * F, W[last:], np.stack([g_, g_]) * F)
        if k == 0:                                                                                                                                       # the broken edges above and below catch the light
            for i, j in ((0, 1), (len(t) - 2, len(t) - 1)): q = P[:last + 1, i:j + 1]; g_ = unit(np.cross(np.gradient(q, axis=0)[:, 0], q[:, 1] - q[:, 0])); g_ = g_ * np.sign(g_[:, 2:]); s.net(k, q * F, W[:last + 1, i:j + 1], np.repeat(g_[:, None], 2, 1) * F)
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[:, 0, :2], axis=0), axis=1))]
    for j, up_ in ((0, -1), (-1, 1)):                                                                                                                     # above and below
        q = P[:, j]; d = np.gradient(q, axis=0); n = unit(np.stack([-d[:, 1], d[:, 0], 0 * d[:, 0]], -1)); n = n * np.sign(n[:, 1:2]) * up_; u = np.clip(run / .27, 0, 1); row = .26 if j == 0 else .76; s.net(k, np.stack([q * [1, 1, -1], q], 1), uv("rim", np.stack([u, u], 1), np.stack([row - q[:, 2] / .036 * .5, row + q[:, 2] / .036 * .5], 1)), np.repeat(n[:, None], 2, 1))
    q = P[0]; m = q.copy(); m[:, 0] -= .0030; m[:, 2] *= .84; c = q[:, 1].mean(); m[:, 1] = c + (m[:, 1] - c) * .93                                     # the poll with its beaten rim
    for sg in (1, -1): F = T([1, 1, sg]); s.net(k, np.stack([q, m]) * F, uv("poll", np.stack([(x[:, 1] - c) / .062 + .5 for x in (q, m)]), np.stack([.5 + x[:, 2] * sg / .032 for x in (q, m)])), np.broadcast_to(unit(T([-.75, 0, .66])) * F, (2, len(q), 3)))
    for j, up_ in ((0, -1), (-1, 1)): s.net(k, [[q[j] * [1, 1, -1], q[j]], [m[j] * [1, 1, -1], m[j]]], uv("poll", [[(x[j, 1] - c) / .062 + .5] * 2 for x in (q, m)], [[.5 - x[j, 2] / .032, .5 + x[j, 2] / .032] for x in (q, m)]), np.broadcast_to(unit(T([-.75, .66 * up_, 0])), (2, 2, 3)))
    s.net(k, np.stack([m * [1, 1, -1], m], 1), uv("poll", np.repeat(((m[:, 1] - c) / .062 + .5)[:, None], 2, 1), np.stack([.5 - m[:, 2] / .032, .5 + m[:, 2] / .032], 1)), np.broadcast_to(T([-1., 0, 0]), (len(m), 2, 3)))
cheeks(0, [0, .5, 1, 1.5, 2, 2.5, 3, 3.5, 4, 4.5, 5, 5.5, 6, 7, 8, 9, 10, 11, 12, 13], [0, .035, .12, .25, .4, .55, .7, .84, .965, 1]); cheeks(1, [0, 2, 3, 4, 6, 9, 12, 13], [0, .3, .7, 1]); cheeks(2, [0, 3, 6, 13], [0, 1], False)

print(s.tris()); NAMES = {"": "Axe", "_LOD1": "Axe_LOD1", "_LOD2": "Axe_LOD2"}
for k, (tail, name) in enumerate(NAMES.items()): print(keep.swap(split, PROJECT, OUT, f"{MODEL}{tail}.fbx", {name: s.t[k]}))
os.makedirs(os.path.dirname(f"{OUT}/{PICS}"), exist_ok=True)
for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"): shutil.copyfile(f"{SHEET}/DH_AXE_{kind}.png", f"{OUT}/{PICS}_{kind}.png"); shutil.copyfile(f"{PROJECT}/{PICS}_{kind}.png.meta", f"{OUT}/{PICS}_{kind}.png.meta")
