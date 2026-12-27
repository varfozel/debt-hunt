"""lays the cable of the coil: 13 turns up on the outside, one across the top, 13 down on the inside, and before all that one loose turn
that somebody wound over the outside. Radius and height of every point settle under weight and tension, nothing may lie in anything else.
Writes out/coil_pose.npz: t, r, z, angle, facing, hulls of the three ties"""
import numpy as np, os
from scipy.interpolate import CubicSpline
from scipy.spatial import ConvexHull
from place import OUT
D, m = .0150, 96; rc = D / 2; RO, RM, RI = .1386, .1257, .1128; TIE = .0023; Z0 = -.110 + TIE + rc; UP = .0148; N = 13; TIES = (250, 335, 110); A0 = 318
t = np.arange(-m, (2 * N + 1) * m + 1) / m
def wave(corr, seed): g = np.random.default_rng(seed); k = np.arange(t.min() - 3, t.max() + 3, corr); return CubicSpline(k, g.standard_normal(len(k)))(t)
def ramp(x, a, b): x = np.clip((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x)
top = Z0 + (N - 1) * UP
R = np.where(t < 0, RO + .0140, RO); R = RO + .0140 * (1 - ramp(t, -.16, .04)); R = np.where(t > N, RO + (RM - RO) * ramp(t, N, N + .17), R); R = np.where(t > N + 1, RM + (RI - RM) * ramp(t, N + 1, N + 1.17), R)
Z = np.where(t < 0, .058 + (Z0 - .058) * ramp(t, -1.05, -.05) , Z0 + (t - .5).clip(0) * UP); Z = np.where(t > N, top + .009, Z); Z = np.where(t > N + 1, top - (t - N - 1.5).clip(0) * UP, Z)
loose = (.0014 * wave(.31, 3) + .0011 * wave(.12, 4)); loose = np.where(t < 0, .0010 * wave(.3, 9), loose)
for at, wide, k in ((2.35, .16, .0062), (4.8, .12, .0052), (6.55, .20, .0070), (8.1, .13, .0056), (9.62, .17, .0066), (10.9, .14, .0060), (16.2, .15, .0055), (17.7, .2, .0060), (20.1, .16, .0056), (22.4, .14, .0050)): loose += k * np.exp(-((t - at) / wide) ** 2)      # here a turn stands off
last = ramp(t, N - 2.4, N - .6) * (1 - ramp(t, N + 1.2, N + 3)); loose = loose * (1 + 1.1 * last)
side = np.where(t < N + 1, 1., -1.); mid = (t > N + .1) & (t < N + 1.05); target = R + np.where(mid, .0028 * wave(.23, 7), side * np.maximum(loose, -.0010))
ang = 2 * np.pi * (t % 1); high = ((Z - Z0) / (top - Z0)).clip(0, 1.1); Z = Z + np.where(t < 0, 0, high * (.0026 * np.sin(ang + .8) + .0016 * np.sin(2 * ang + 2.1))) + np.where(t < 0, 0, .0011 * wave(.19, 5)) * ramp(t, .4, 1.4)
r, z = target.copy(), Z.copy(); K = len(t) // m + 1
fixed = np.array([(RM, Z0 + (i + .5) * UP) for i in range(N - 1)])
idx = [np.arange(j, len(t), m) for j in range(m)]
for it in range(400):
    r += .10 * (target - r); z += np.where(mid, -.00025, np.where(t < 0, .10, .035) * (Z - z)); r = np.where((t >= .1) & (t < N), np.minimum(r, RO + .0075), r)
    for _ in range(3):
        for j in range(m):
            q = idx[j]; a = np.stack([r[q], z[q]], 1); d = a[:, None] - a[None]; l = np.hypot(d[..., 0], d[..., 1]) + 1e-9; np.fill_diagonal(l, 9); o = np.maximum(D * .985 - l, 0); a += (d / l[..., None] * o[..., None]).sum(1) * .42
            d = a[:, None] - fixed[None]; l = np.hypot(d[..., 0], d[..., 1]) + 1e-9; o = np.maximum(D * .97 - l, 0); a += (d / l[..., None] * o[..., None]).sum(1) * .8
            a[:, 1] = np.maximum(a[:, 1], Z0); r[q], z[q] = a.T
    for w in (r, z): w[1:-1] += .22 * ((w[2:] + w[:-2]) / 2 - w[1:-1])
gap = []
for j in range(m):
    a = np.stack([r[idx[j]], z[idx[j]]], 1); d = np.hypot(*(a[:, None] - a[None]).transpose(2, 0, 1)); np.fill_diagonal(d, 9); gap.append(d.min(1))
gap = np.concatenate(gap); print("nearest neighbour / diameter: least %.2f, median %.2f, most %.2f" % (gap.min() / D, np.median(gap) / D, gap.max() / D)); print("radius %.4f..%.4f  height %.4f..%.4f" % (r.min(), r.max(), z.min(), z.max()))
A = np.radians(A0) + 2 * np.pi * (t + 1)
face = np.interp(t, [-1, -.12, .02, .9, 1.1, N - 1.1, N - .9, N - .05, N + .16, N + 1, N + 1.2, N + 1.9, N + 2.2, 2 * N, 2 * N + .3, 2 * N + 1], [4, 0, -32, -32, 0, 0, 34, 42, 88, 92, 142, 148, 180, 180, 214, 214])
hulls = {}
for k, deg in enumerate(TIES):
    j = int(round(((deg - A0) % 360) / 360 * m)) % m; q = idx[j]; c = np.concatenate([np.stack([r[q], z[q]], 1), fixed]); g = np.linspace(0, 2 * np.pi, 48, endpoint=False)
    for name, e in (("wire", .0011), ("cloth", .0004)):
        p = (c[:, None] + (rc + e) * np.stack([np.cos(g), np.sin(g)], 1)[None]).reshape(-1, 2); h = p[ConvexHull(p).vertices]; hulls[f"{name}{k}"] = h
np.savez(OUT + "/out/coil_pose.npz", t=t, r=r, z=z, a=A, face=np.radians(face), ties=np.radians(TIES), m=m, D=D, N=N, RM=RM, Z0=Z0, top=top, **hulls)
if __name__ == "__main__":      # sections to look at
    import cv2
    im = np.full((520, 1560, 3), 30, np.uint8); S = 2100
    for n, deg in enumerate((250, 335, 110, 0, 45, 180, 290)):
        j = int(round(((deg - A0) % 360) / 360 * m)) % m; ox = 110 + n * 215
        for i, q in enumerate(idx[j]): c = (int(ox + (r[q] - RM) * S), int(260 - z[q] * S)); cv2.circle(im, c, int(rc * S), (90, 140, 220) if t[q] >= 0 else (90, 220, 120), 2, cv2.LINE_AA)
        for f in fixed: cv2.circle(im, (int(ox), int(260 - f[1] * S)), int(rc * S), (70, 70, 70), 1, cv2.LINE_AA)
        cv2.putText(im, str(deg), (ox - 20, 510), 0, .6, (220, 220, 220), 1, cv2.LINE_AA)
    cv2.imwrite(OUT + "/look/coil_sections.png", im)
