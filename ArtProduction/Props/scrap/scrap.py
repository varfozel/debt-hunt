"""Scrap metal, new: a torn sheet as a cradle, in it a toothed wheel, two pipes, a spring, a red hand wheel, an angle iron, two reinforcing rods and a nut, slung in wire with a handle.
  python scrap.py PROJECT SHEET OUT
The hand holds the handle at (0, .11, 0), it runs along x: CampaignBodies.cs. Unity's numbers, meters."""
import os, shutil, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../spots"), os.environ.get("SPLIT", HERE + "/../split")]
PROJECT, SHEET, OUT = [a for a in sys.argv[1:] if a != "--"][:3]
import plain, split
from shape import *
from sheet import M as PX
HOME, NAME = "Assets/Campaign/Props/Finds/ScrapMetal", "DH_SCRAP_V01"; T = np.array; up, X, Z = T([0, 1., 0]), T([1., 0, 0]), T([0, 0, 1.]); g = np.random.default_rng(7); s = Shape("Scrap"); RHO, LOW = .17, -.1178


def curve(p, n):
    """a soft line through points"""
    p = T(p, float); p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]]); t = np.linspace(0, len(p) - 3 - 1e-6, n); i = t.astype(int); f = (t - i)[:, None]; a, b, c, d = (p[i + k] for k in range(4)); return .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f ** 2 + (3 * b - a - 3 * c + d) * f ** 3)


def basis(n, spin=0):
    """columns: across, the axis n, the other across"""
    n = unit(T(n, float)); a = unit(np.cross(n, Z if abs(n[2]) < .9 else X)); b = np.cross(a, n); c, d = np.cos(rad(spin)), np.sin(rad(spin)); return np.stack([a * c + b * d, n, b * c - a * d], 1)


def pole(s, path, r, piece, sides=(12, 6, 4), every=(1, 4, 12), tiers=(0, 1, 2), shift=0.0, row=(.03, .97)):
    """something round along a path; the picture goes up one half of it and down the other, so that no seam shows"""
    path = T(path, float); r = np.broadcast_to(np.asarray(r, float), len(path)); run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; d, e, f = frame(path)
    for k in tiers:
        i = np.unique(np.r_[np.arange(0, len(path), every[k]), len(path) - 1]); a = np.linspace(0, 2 * np.pi, sides[k] + 1); grow = 1 / np.cos(np.pi / sides[k]) ** .5; C = np.cos(a)[None, :, None] * e[i, None] + np.sin(a)[None, :, None] * f[i, None]; P = path[i, None] + C * r[i, None, None] * grow; u = 1 - np.abs((run[i] / PIECES[piece][4] + shift) % 2 - 1); v = np.abs((a / np.pi) % 2 - 1); s.net(k, P, uv(piece, np.broadcast_to(u[:, None], P.shape[:2]), np.broadcast_to(row[0] + (row[1] - row[0]) * v, P.shape[:2])), C)
    return d


def mouth(s, at, d, r, wall=.0035, deep=.03, tiers=(0,), sides=12):
    """the open end of a pipe: its sawn edge and the dark inside"""
    B = basis(d); lathe(s, [(r * .99, 0), (r - wall, .0002), (r - wall * 1.15, -deep), (0, -deep)], ["steel", "dark", "dark"], at, B, sides=(sides, 7, 4), tiers=tiers); s.fan(1, T(at) + d * .0005, T(at) + d * .0005 + np.stack([np.cos(q) * B[:, 0] + np.sin(q) * B[:, 2] for q in np.linspace(0, 2 * np.pi, 7)]) * r * 1.04, d, uv("dark", .5, .5), uv("dark", np.full(7, .5), np.full(7, .7)))


# the torn sheet: bent to a cradle, one corner folded down, dents
def sheet(u, v, side):
    """u along x, v along z; side: +1 the inside (above), -1 the outside"""
    q = (v - .5) * .345; m = 1.30 * np.tanh(q / RHO * .92) + .30 * np.tanh((q - .088) / .007) * smooth_(.25, .5, u); w = np.linspace(0, 1, 60).reshape((-1,) + (1,) * np.ndim(q)) * q; turn_ = 1.30 * np.tanh(w / RHO * .92) + .30 * np.tanh((w - .088) / .007) * smooth_(.25, .5, u); z = np.trapezoid(np.cos(turn_), w, axis=0); y = np.trapezoid(np.sin(turn_), w, axis=0)
    ends = .5 + (u - .5) * (1 - .055 * (u > .5) * jag(v)); x = (ends - .5) * .336 + .010 * (v - .5); fold = smooth_(.70, 1.0, u) * smooth_(.70, 1.0, v); y = y - .055 * fold ** 1.3; z = z + .012 * fold; y = y + .0035 * np.sin(u * 7 + 1.0) * np.sin(v * 9 + .4) + .0022 * np.sin(u * 17 + v * 5); return np.stack([x, LOW + .0045 + y, z], -1)
def smooth_(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
teeth_ = np.random.default_rng(3).uniform(0, 1, 40)
def jag(v): i = np.clip(v, 0, 1) * 21; return np.interp(i, np.arange(40), teeth_)
for k, (nu, nv) in enumerate(((16, 21), (6, 8), (2, 5))):
    U, W = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1), indexing="ij"); P = sheet(U, W, 1); N = unit(np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0))); N = N * np.sign(N[..., 1:2].mean()); a, b = P + N * .0009, P - N * .0009; s.net(k, a, uv("inner", U, W), N); s.net(k, b, uv("panel", 1 - U, W), -N)
    if k == 0:
        for A_, B_, u_, w_, out in ((a[0], b[0], U[0], W[0], -X), (a[-1], b[-1], U[-1], W[-1], X), (a[:, 0], b[:, 0], U[:, 0], W[:, 0], -Z), (a[:, -1], b[:, -1], U[:, -1], W[:, -1], Z)): s.net(0, np.stack([A_, B_]), np.stack([uv("inner", u_, w_)] * 2), np.broadcast_to(out, (2, len(A_), 3)))
base = lambda z, x=0.0: float(np.interp(z, *(lambda P: (P[:, 2], P[:, 1]))(sheet(np.full(61, .5 + x / .336), np.linspace(0, 1, 61), 1))))

# the big pipe with its flange
r = .0245; a, b = T([-.150, base(-.060) + r + .001, -.062]), T([.126, base(-.055) + .0475, -.055]); way = curve([a, a * .6 + b * .4 + [0, .001, 0], b], 7); d = pole(s, way, r * (1 + .02 * np.sin(np.arange(7) * 2.1)), "pipe", (14, 7, 4), (1, 3, 6)); mouth(s, way[0], -d[0], r, sides=14); B = basis(d[-1], 20); plan = lambda i, q: uv("flange", .5 + np.cos(q) * PR[i] / .1, .5 + np.sin(q) * PR[i] / .1); PR = [.0245, .0475, .0475, .0205]; rim = lambda i, q: uv("angle", .1 + .6 * np.abs((np.asarray(q) / np.pi) % 2 - 1), np.full(np.shape(q), .1 + .25 * i))
prof = [(.0245, -.0005), (.0475, -.0005), (.0475, .0105), (.0208, .0105), (.0200, -.030), (0, -.030)]
for (i, piece) in enumerate((plan, rim, plan, None, None)):
    PR = [p[0] for p in prof]; lathe(s, prof[i:i + 2], (lambda j, q, i=i, piece=piece: piece(i + j, q)) if piece else ["dark"], way[-1], B, sides=(20, 9, 5), tiers=(0, 1) if i != 2 else (0, 1, 2))
at = way[-1] + B @ T([.0375 * np.cos(np.pi / 4), 0, .0375 * np.sin(np.pi / 4)])                                                                       # one bolt is still in it
tube(s, [at - d[-1] * .016, at + d[-1] * .021], .0045, "wire", (6, 3, 3), tiers=(0,), ends=("steel", "steel"))
def hexa(at, B, r, h, hole=True, tiers=(0, 1)):
    """a hexagon, its axis is the second column of B"""
    q = np.arange(7) * np.pi / 3; ring = np.stack([np.cos(q), 0 * q, np.sin(q)], 1) * r
    for k in tiers:
        for i in range(6): n = B @ unit(ring[i] + ring[i + 1]); s.net(k, [[at + B @ (ring[i] - up * h / 2), at + B @ (ring[i + 1] - up * h / 2)], [at + B @ (ring[i] + up * h / 2), at + B @ (ring[i + 1] + up * h / 2)]], uv("hub", [[.1, .22], [.1, .22]], [[.05, .05], [.45, .45]]), np.broadcast_to(n, (2, 2, 3)))
        for sg in (-1, 1): t = uv("nut", .5 + np.cos(q) * (.49 if hole else .18), .5 + np.sin(q) * (.49 if hole else .18)) if hole else uv("flange", .5 + np.cos(q) * .1, .5 + np.sin(q) * .1); s.fan(k, at + B @ (up * h / 2 * sg), at + (ring + up * h / 2 * sg) @ B.T, B[:, 1] * sg, uv("nut", .5, .5) if hole else uv("flange", .5, .5), t)
hexa(at + d[-1] * .015, B, .0085, .008, False, (0,)); hexa(at - d[-1] * .006, basis(d[-1], 40), .0085, .008, False, (0,))

# the thin pipe with an elbow
r2 = .0140; way2 = curve([(.163, -.052, -.004), (.05, -.046, -.010), (-.075, -.038, -.016), (-.112, -.034, -.0175), (-.131, -.022, -.0180), (-.137, -.002, -.0185), (-.139, .040, -.0190)], 17); d2 = pole(s, way2, r2, "pipe2", (10, 5, 3), (1, 3, 8)); [mouth(s, way2[j], d2[j] * sg, r2, .0028, .022, sides=10) for j, sg in ((0, -1), (-1, 1))]
for j in (10, 14): tube(s, [way2[j] - d2[j] * .010, way2[j] + d2[j] * .010], .0168, "hub", (10, 4, 3), tiers=(0,)); lathe(s, [(.0168, 0), (.013, 0)], ["steel"], way2[j] + d2[j] * .010, basis(d2[j]), sides=(10, 4, 3), tiers=(0,)); lathe(s, [(.0168, 0), (.013, 0)], ["steel"], way2[j] - d2[j] * .010, basis(-d2[j]), sides=(10, 4, 3), tiers=(0,))

# the toothed wheel leans on it
def cog(at, n, spin):
    q = Shape("Cog"); face = lambda P: uv("gear", .5 + P[..., 0] / .1867, .5 + P[..., 2] / .1867); H = .012
    for k, (m, inner) in enumerate(((22, .0590), (11, .0590), (0, 0))):
        if k == 2: ring = np.linspace(0, 2 * np.pi, 9); o = np.stack([np.cos(ring), 0 * ring, np.sin(ring)], 1) * .086; [q.fan(2, up * H * sg, o + up * H * sg, up * sg, uv("gear", .5, .5), face(o)) for sg in (-1, 1)]; q.net(2, np.stack([o - up * H, o + up * H]), uv("teeth", np.stack([ring / 6.3] * 2), np.stack([0 * ring, 0 * ring + 1])), np.stack([unit(o)] * 2)); continue
        step = 2 * np.pi / m; off = T([-.30, -.17, .17, .30]) * step; rr = T([.0755, .0882, .0882, .0755]); ang = (np.arange(m)[:, None] * step + off).ravel(); ang = np.r_[ang, ang[0] + 2 * np.pi]; rad_ = np.r_[np.tile(rr, m), rr[0]]; o = np.stack([np.cos(ang) * rad_, 0 * ang, np.sin(ang) * rad_], 1); c = np.stack([np.cos(ang), 0 * ang, np.sin(ang)], 1)
        for sg in (-1, 1): q.net(k, np.stack([o, c * inner]) + up * H * sg, face(np.stack([o, c * inner])), np.broadcast_to(up * sg, (2, len(ang), 3)))
        for i in range(len(ang) - 1): e = o[i + 1] - o[i]; n_ = unit(T([e[2], 0, -e[0]])); n_ = n_ * np.sign(n_ @ (o[i] + o[i + 1])); u_ = (i % 40) / 40; q.net(k, [[o[i] - up * H, o[i + 1] - up * H], [o[i] + up * H, o[i + 1] + up * H]], uv("teeth", [[u_, u_ + .024]] * 2, [[0, 0], [1, 1]]), np.broadcast_to(n_, (2, 2, 3)))
        j = np.linspace(0, 2 * np.pi, (24, 10)[k] + 1); w = np.stack([np.cos(j), 0 * j, np.sin(j)], 1) * inner; q.net(k, np.stack([w - up * H, w + up * H]), uv("angle", np.stack([np.abs(j / np.pi % 2 - 1)] * 2), np.stack([0 * j + .1, 0 * j + .7])), np.stack([-unit(w)] * 2))
        for i in range(5):                                                                                                                                # spokes, thicker at the hub
            a_ = i * 2 * np.pi / 5 + .3; R_ = T([np.cos(a_), 0, np.sin(a_)]); S_ = T([-np.sin(a_), 0, np.cos(a_)]); p0, p1 = R_ * .020, R_ * .0605; w0, w1, h0, h1 = .0095, .0070, .0070, .0055
            for sg in (-1, 1): t = [[p0 - S_ * w0, p0 + S_ * w0], [p1 - S_ * w1, p1 + S_ * w1]]; P_ = T(t) + up * T([[h0], [h1]])[:, None] * sg; q.net(k, P_, face(P_), np.broadcast_to(up * sg, (2, 2, 3))); P_ = T([[p0 + S_ * w0 * sg - up * h0, p0 + S_ * w0 * sg + up * h0], [p1 + S_ * w1 * sg - up * h1, p1 + S_ * w1 * sg + up * h1]]); q.net(k, P_, uv("angle", [[.1, .1], [.2, .2]], [[.2, .5], [.2, .5]]), np.broadcast_to(S_ * sg, (2, 2, 3)))
        for (p_, m_) in (([(.0265, -.019), (.0265, .019)], "hub"), ([(.0265, .019), (.0115, .019)], None), ([(.0115, -.019), (.0265, -.019)], None), ([(.0115, .019), (.0115, -.019)], "dark")): lathe(q, p_, (lambda i, a, p_=p_: uv("gear", .5 + np.cos(a) * p_[i][0] / .1867, .5 + np.sin(a) * p_[i][0] / .1867)) if m_ is None else (lambda i, a: uv("hub", .05 + .5 * np.abs((np.asarray(a) / np.pi) % 2 - 1), np.full(np.shape(a), .1 + .8 * i))) if m_ == "hub" else ["dark"], sides=(18, 8, 5), tiers=(k,))
    s.join(q, basis(n, spin), at)
cog((-.052, -.0270, .0280), (-.13, .82, .56), 12)

# spring, hand wheel, angle iron, rods, a nut
at, n = T([.098, base(.034) + .030, .036]), unit(T([.96, .05, -.26])); B = basis(n); turns, L = 6.4, .118; q = np.linspace(0, 1, 66); a = q * turns * 2 * np.pi; h = (np.clip((q - .07) / .86, 0, 1) * .955 + .0225 + .0225 * (np.clip(q / .07, 0, 1) - 1) + .0225 * np.clip((q - .93) / .07, 0, 1) - .5) * L; way3 = at + (np.stack([np.cos(a) * .0250, h, np.sin(a) * .0250], 1)) @ B.T; pole(s, way3, .0050, "spring", (6, 4, 3), (1, 2, 9), tiers=(0, 1)); tube(s, [at - n * L / 2, at + n * L / 2], .028, "spring", (5, 5, 4), tiers=(2,), ends=("dark", "dark"))
at, B = T([.080, -.0235, -.040]), basis((.16, .95, -.26), 25); q = np.linspace(0, 2 * np.pi, 23); ring = np.stack([np.cos(q), 0 * q, np.sin(q)], 1); a = np.linspace(0, 2 * np.pi, 8)
for k, (iq, ia) in enumerate(((1, 1), (2, 2))):
    qq, aa = np.r_[np.arange(0, 22, iq), 22], np.r_[np.arange(0, 7, ia), 7]; C = ring[qq][:, None] * np.cos(a[aa])[None, :, None] + up * np.sin(a[aa])[None, :, None]; P = ring[qq][:, None] * .0455 + C * .0066; s.net(k, at + P @ B.T, uv("red", np.broadcast_to(np.abs(q[qq] / np.pi % 2 - 1)[:, None] * .7, P.shape[:2]), np.broadcast_to(np.abs(a[aa] / np.pi % 2 - 1), P.shape[:2])), C @ B.T)
    for i in range(4): e = T([np.cos(i * np.pi / 2), 0, np.sin(i * np.pi / 2)]); f = T([-e[2], 0, e[0]]); tube(s, at + T([e * .008 + up * .003, e * .022 + f * .004 + up * .0045, e * .036 + f * .002, e * .0455]) @ B.T, .0046, "red", (6, 3, 3), tiers=(k,), shift=.1 * i)
lathe(s, [(.0125, -.0075), (.0125, .0085), (.0105, .0105), (.0045, .0105)], (lambda i, a: uv("red", .8 + .06 * np.cos(a), .5 + .2 * np.sin(a) * (1 - .2 * i))), at, B, sides=(12, 6, 4), tiers=(0, 1)); lathe(s, [(.0048, .0106), (0, .0106)], ["dark"], at, B, sides=(4, 4, 4), tiers=(0,))
z = -.117; c0, c1 = T([-.166, base(z) + .003, z]), T([.160, base(z) + .009, z + .006]); axis = unit(c1 - c0); e1, e2 = unit(T([0, .80, .60])), unit(T([0, .62, -.785])); mid = lambda t: c0 + (c1 - c0) * t + up * .006 * np.sin(np.pi * t) * -.4; TT = np.linspace(0, 1, 5); W_, th = .034, .0042
for k, ts in ((0, TT), (1, TT[[0, 4]]), (2, TT[[0, 4]])):                                                                                                 # two legs, both sides, their edges
    C0 = np.stack([mid(t) for t in ts]); inn = unit(e1 + e2) * th * 1.3
    for i, (e, o_) in enumerate(((e1, e2), (e2, e1))): n_ = unit(o_ - e * (o_ @ e)); s.net(k, np.stack([C0, C0 + e * W_], 1), uv("angle", np.stack([ts * .86] * 2, 1), np.broadcast_to([.02, .84], (len(ts), 2))), np.broadcast_to(-n_, (len(ts), 2, 3))); s.net(k, np.stack([C0 + inn, C0 + e * W_ + n_ * th], 1), uv("angle", np.stack([1 - ts * .86] * 2, 1), np.broadcast_to([.12, .84], (len(ts), 2))), np.broadcast_to(n_, (len(ts), 2, 3))); s.net(k, np.stack([C0 + e * W_, C0 + e * W_ + n_ * th], 1), uv("angle", np.stack([ts * .86] * 2, 1), np.broadcast_to([.86, .97], (len(ts), 2))), np.broadcast_to(e, (len(ts), 2, 3)))
    if k == 0:
        for j, sg in ((0, -1), (-1, 1)): [s.net(0, [[C0[j], C0[j] + e * W_], [C0[j] + inn, C0[j] + e * W_ + unit(o_ - e * (o_ @ e)) * th]], uv("steel", [[.1, .8], [.1, .8]], [[.2, .2], [.5, .5]]), np.broadcast_to(axis * sg, (2, 2, 3))) for e, o_ in ((e1, e2), (e2, e1))]
rod1 = curve([(-.150, .020, .118), (-.158, -.030, .104), (-.150, base(.070) + .012, .078), (-.110, base(.058) + .0085, .060), (.02, base(.056) + .0085, .056), (.158, base(.060) + .009, .064)], 15); rod2 = curve([(-.163, base(.018) + .0085, .018), (0, base(.022) + .008, .022), (.150, base(.082) + .010, .086)], 9)
for i, (w, rr) in enumerate(((rod1, .0066), (rod2, .0058))): pole(s, w, rr, "rebar", (7, 4, 3), (1, 3, 7), shift=.3 * i); dd = frame(w)[0]; [s.fan(0, w[j], w[j] + np.stack([np.cos(q_) * basis(dd[j])[:, 0] + np.sin(q_) * basis(dd[j])[:, 2] for q_ in np.linspace(0, 2 * np.pi, 8)]) * rr * 1.05, dd[j] * sg, uv("steel", .5, .5), uv("steel", .5 + .4 * np.cos(np.linspace(0, 6.28, 8)), .5 + .4 * np.sin(np.linspace(0, 6.28, 8)))) for j, sg in ((0, -1), (-1, 1))]
hexa(T([.128, base(.108) + .020, .105]), basis((-.15, .80, -.58), 10), .0255, .020)

# slung in wire, with a handle: two slings from the handle round everything, one tight round the middle
DY = .0078                                                                                                                                     # so that the middle of everything is where the handle wants it
for k in range(3): s.t[k] = [(P + up * DY, t, n) for P, t, n in s.t[k]]
allP = np.concatenate([P.reshape(-1, 3) for P, _, _ in s.t[0]])
def hull(p):
    p = p[np.lexsort((p[:, 1], p[:, 0]))]
    def half(q):
        o = []
        for v in q:
            while len(o) > 1 and (o[-1][0] - o[-2][0]) * (v[1] - o[-2][1]) - (o[-1][1] - o[-2][1]) * (v[0] - o[-2][0]) <= 0: o.pop()
            o.append(v)
        return o
    a_, b_ = half(p), half(p[::-1]); return T(a_[:-1] + b_[:-1])
def sling(x, lean, top, r=.0021):
    """round everything near this place; top: the point of the handle it runs to"""
    near = allP[np.abs(allP[:, 0] - x - lean * allP[:, 2]) < .016][:, [2, 1]]; near = np.vstack([near, [[z_, base(z_) + DY] for z_ in np.linspace(-.12, .12, 13)]]); near = near + unit(near - near.mean(0)) * (r + .0006); h_ = hull(np.vstack([near, [top]]) if top is not None else near); h_ = np.vstack([h_, h_[:1]]); run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(h_, axis=0), axis=1))]; n_ = 26; t_ = np.unique(np.r_[np.linspace(0, run[-1], n_), run[[int(np.argmax(h_[:, 1]))]]]); w = np.stack([np.interp(t_, run, h_[:, i]) for i in (0, 1)], 1); w[:, 1] = np.maximum(w[:, 1], LOW + DY + r + .0002); full = T([[x + lean * z_, y_, z_] for z_, y_ in w])
    if top is not None: k_ = np.clip((full[:, 1:2] + .03) / (.100 + .03), 0, 1); full[:, :1] = full[:, :1] * (1 - k_) + np.sign(x) * .050 * k_
    tube(s, full, r, "wire", (4, 3, 3), (1, 3, 9), tiers=(0, 1)); return full
sling(-.072, .02, (0, .100)); sling(.070, -.03, (0, .100)); sling(.006, .05, None)
grip = curve([(-.0505, .088, .0), (-.0515, .099, .0), (-.046, .1085, .0), (-.03, .1105, .0), (.03, .1105, .0), (.046, .1085, .0), (.0515, .099, .0), (.0505, .088, .0)], 19); pole(s, grip, .0046, "wire", (7, 4, 3), (1, 3, 9)); [tube(s, T([sx * .0505, y, 0]) + np.stack([np.sin(np.linspace(0, 12.6, 9)) * .0040, np.linspace(0, .012, 9), np.cos(np.linspace(0, 12.6, 9)) * .0040], 1), .0017, "wire", (4, 3, 3), tiers=(0,)) for sx in (-1, 1) for y in (.082,)]

P = np.concatenate([p.reshape(-1, 3) for p, _, _ in s.t[0]]); lo, hi = P.min(0), P.max(0); mid_ = (lo + hi) / 2; print("box", lo.round(4), hi.round(4), "its middle", mid_.round(4), "the handle in the prefab:", (T([0, .1105, 0]) - mid_).round(4))
G = next(iter(split.read(f"{PROJECT}/Assets/Campaign/Props/DH_HANDCART_V01/DH_HANDCART_V01_SPLIT.fbx")[0].values()))
os.makedirs(f"{OUT}/{HOME}", exist_ok=True)
for k in range(3): one = Shape(NAME); one.t = [s.t[k], [], []]; print(NAME, "tier", k, write(f"{OUT}/{HOME}/{NAME}{'' if k == 0 else f'_LOD{k}'}.fbx", [one], f"{PROJECT}/Assets/Campaign/Props/DH_HANDCART_V01/DH_HANDCART_V01_SPLIT.fbx", split))
for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"): shutil.copyfile(f"{SHEET}/{NAME}_{kind}.png", f"{OUT}/{HOME}/{NAME}_{kind}.png")
