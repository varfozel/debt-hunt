"""The rations: V01 a meal that somebody left (roll and half roll on a board, knife, onion, open tin, mug, bottle), V02 what was put away (closed tins, sardines, roll, onions, bottle on a cloth).
  python rations.py PROJECT OUT PICTURES        both variants use one set of pictures (paint.py). Unity's numbers: x to the right, y up, z ahead; meters"""
import hashlib, os, re, shutil, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ["SPLIT"], os.environ.get("SHAPES", HERE + "/../../spots/parts")]
import numpy as np, plain, split, keep
from shape import turn
from sheet import uv, CROP
PROJECT, OUT, PICS = sys.argv[1:4]; A = "Assets/Art/Production/"; D = "Assets/Campaign/Props/DH_RATIONS"; food = np.load(HERE + "/../food.npz"); PI = np.pi; I3 = np.eye(3); unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


# ---- tools: every piece is (corners, normals, places on the sheet)
def grid(P, N, U, hole=None):
    m, k = P.shape[0] - 1, P.shape[1] - 1; T = np.array([[(i, j), (i + 1, j), (i + 1, j + 1)] for i in range(m) for j in range(k)] + [[(i, j), (i + 1, j + 1), (i, j + 1)] for i in range(m) for j in range(k)]); i, j = T[..., 0], T[..., 1]; p, n, u = P[i, j], N[i, j], U[i, j]; ok = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=-1) > 1e-10; return p[ok], n[ok], u[ok]
def slope(y, r):
    d = np.stack([np.diff(y), -np.diff(r)], -1); d = unit(d); n = np.zeros((len(y), 2)); n[:-1] += d; n[1:] += d; return unit(n)
def rev(rings, k, piece, v=None, inside=False, arc=(0, 2 * PI)):
    """a wall that turns round the axis. v: where its rings lie on the piece"""
    y, r = np.array(rings, float).T; s = np.r_[0, np.cumsum(np.hypot(np.diff(y), np.diff(r)))]; v = s / s[-1] if v is None else np.array(v, float); a = np.linspace(*arc, k + 1); n = slope(y, r) * (-1 if inside else 1); c, z = np.cos(a), np.sin(a); full = lambda q: np.broadcast_to(q[:, None], (len(y), k + 1))
    return grid(np.stack([r[:, None] * c, full(y), r[:, None] * z], -1), np.stack([n[:, :1] * c, full(n[:, 1]), n[:, :1] * z], -1), uv(piece, np.broadcast_to(np.linspace(0, 1, k + 1), (len(y), k + 1)), full(v)))
def disc(rings, k, piece, up=1, flat=False):
    """a round picture. rings: height, radius, radius in the picture, from the edge to the middle"""
    y, r, q = np.array(rings, float).T; a = np.linspace(0, 2 * PI, k + 1); c, z = np.cos(a), np.sin(a); n = slope(y, r); n = n * np.sign(n[:, 1:].sum() or 1) * up if not flat else np.tile([0., up], (len(y), 1)); full = lambda w: np.broadcast_to(w[:, None], (len(y), k + 1)); return grid(np.stack([r[:, None] * c, full(y), r[:, None] * z], -1), np.stack([n[:, :1] * c, full(n[:, 1]), n[:, :1] * z], -1), uv(piece, .5 + .5 * q[:, None] * c, .5 + .5 * q[:, None] * z))
def pipe(path, wide, thick, k, piece, side):
    path = np.array(path, float); t = unit(np.gradient(path, axis=0)); side = np.broadcast_to(np.array(side, float), path.shape); b = np.cross(t, side); a = np.linspace(0, 2 * PI, k + 1); c, s = np.cos(a)[None, :, None], np.sin(a)[None, :, None]; P = path[:, None] + side[:, None] * c * wide + b[:, None] * s * thick; N = unit(side[:, None] * c * thick + b[:, None] * s * wide); return grid(P, N, uv(piece, np.broadcast_to(np.linspace(0, 1, len(path))[:, None], P.shape[:2]), np.broadcast_to(np.linspace(0, 1, k + 1), P.shape[:2])))
def lib(key, tier, piece):
    P, N, U = (food[f"{key}|{tier}|{x}"].astype(float) for x in "pnu"); u0, u1, v0, v1 = CROP[piece]; u, v = (U[..., 0] - u0) / (u1 - u0), (U[..., 1] - v0) / (v1 - v0); ok = ((u > -.02) & (u < 1.02) & (v > -.02) & (v < 1.02)).all(1); return P[ok], N[ok], uv(piece, u[ok].clip(0, 1), v[ok].clip(0, 1))
def put(parts, at=(0, 0, 0), M=I3, k=1.):
    k = np.broadcast_to(np.array(k, float), 3); return [((p * k) @ M.T + np.array(at, float), unit((n / k) @ M.T), u) for p, n, u in (parts if isinstance(parts, list) else [parts])]
def centered(part, low=True): p, n, u = part; q = p.reshape(-1, 3); lo, hi = q.min(0), q.max(0); return p - np.array([(lo[0] + hi[0]) / 2, lo[1] if low else (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2]), n, u
def half(part, at, piece):
    """what lies at x < at, and the cut: a face with the crumb on it"""
    p, n, u = part; out = []; edge = []
    for a, b, c in zip(p, n, u):
        d = a[:, 0] - at; keep_ = d < 0
        if not keep_.any(): continue
        poly, cut = [], []
        for i in range(3):
            j = (i + 1) % 3
            if keep_[i]: poly.append((a[i], b[i], c[i]))
            if keep_[i] != keep_[j]: t = d[i] / (d[i] - d[j]); x = tuple(q[i] + (q[j] - q[i]) * t for q in (a, b, c)); poly.append(x); cut.append(x[0])
        out += [(poly[0], poly[i], poly[i + 1]) for i in range(1, len(poly) - 1)]; edge += cut
    P, N, U = (np.array([[c[k] for c in t] for t in out]) for k in range(3)); e = np.array(edge); lo, hi = e.min(0), e.max(0); mid = np.array([at, lo[1], (lo[2] + hi[2]) / 2]); q = sorted({(round(-z, 5), round(y, 5)) for _, y, z in e}); side = lambda o, a, b: (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    def chain(q):
        h = []
        for x in q:
            while len(h) > 1 and side(h[-2], h[-1], x) <= 1e-9: h.pop()
            h.append(x)
        return h[:-1]
    e = np.array([(at, y, -z) for z, y in chain(q) + chain(q[::-1])]); e = np.concatenate([e, e[:1]])
    pic = lambda q: uv(piece, .5 - .5 * .97 * (q[:, 2] - mid[2]) / (hi[2] - lo[2]) * 2, .97 * (q[:, 1] - mid[1]) / (hi[1] - lo[1])); T = np.array([[mid, e[i], e[i + 1]] for i in range(len(e) - 1)]); return [(P, unit(N), U), (T, np.broadcast_to([1., 0, 0], T.shape), pic(T.reshape(-1, 3)).reshape(-1, 3, 2))]


# ---- things
def tin(tier, label, open_=False, seed=1, foot=False):
    """7.4 cm wide, 10.5 cm high; its label looks to both sides"""
    r, h = .0368, .105; k = (22, 10, 5)[tier]
    if tier == 2: return [rev([(0, r), (h, r)], k, label, (.04, .97)), disc([(h, r, .98), (h, 0, 0)], k, "stew" if open_ else "lid", flat=True)]
    o = [rev([(.0115, r), (.0935, r)], k, label, (0, 1))]
    if tier == 0: o += [rev([(0, r + .0009), (.0042, r + .0011), (.0056, r - .0002), (.0118, r - .0003)], k, "metal"), rev([(.0932, r - .0003), (.0994, r - .0002), (.1008, r + .0011), (.1042, r + .0009), (.1048, r - .0012)], k, "metal")]
    else: o += [rev([(0, r), (.0115, r)], k, "metal"), rev([(.0935, r), (h, r + .0008), (h, r - .0012)], k, "metal")]
    if not open_: return o + ([rev([(.1048, r - .0012), (.1022, r - .0018)], k, "metal", inside=True), disc([(.1022, r - .0018, .99), (.1028, r * .76, .76), (.1022, 0, 0)], k, "lid")] if tier == 0 else [disc([(.1035, r - .0012, .98), (.1035, 0, 0)], k, "lid", flat=True)]) + ([disc([(.0016, r, .99), (.0016, 0, 0)], k, "lid", up=-1, flat=True)] if foot else [])
    o += [rev([(.1048, r - .0012), (.0850, r - .0014)], k, "inner", (1, .28), inside=True), disc([(.0850, r - .0014, .99), (.0872, r * .70, .70), (.0880, r * .36, .36), (.0874, 0, 0)] if tier == 0 else [(.0860, r - .0014, .99), (.0870, 0, 0)], k, "stew")]
    # the lid: cut with a knife, bent up and back at the hinge
    rng = np.random.default_rng(seed); k2, qs = ((24, (0, .4, .75, 1)) if tier == 0 else (9, (0, 1))); a = np.linspace(0, 2 * PI, k2 + 1); q = np.array(qs)[:, None]; tooth = 1 + (np.r_[np.where(np.arange(k2) % 2, -.030, .022) + rng.uniform(-.012, .012, k2), 0] if tier == 0 else np.zeros(k2 + 1)); tooth[-1] = tooth[0]; rad = q * (r - .0022) * np.where(q == 1, tooth, 1); x, z = rad * np.cos(a), rad * np.sin(a); R_ = r - .0022; HINGE = .80; L = (1 + HINGE) * R_; t = (x + HINGE * R_) / L; flat_ = np.minimum(t, 0) * L; t = t.clip(0); th0, th1 = np.radians(66), np.radians(58); th = th0 + th1 * t; X = flat_ + L / th1 * (np.sin(th) - np.sin(th0)); Y = L / th1 * (np.cos(th0) - np.cos(th)); wave = .0012 * np.sin(3 * a + 1) * q ** 2; P = np.stack([X - wave * np.sin(th), Y + wave * np.cos(th), z * (1 - .06 * t)], -1); th = np.where(flat_ < 0, 0, th); N = np.stack([-np.sin(th), np.cos(th), 0 * th], -1); U = uv("lid", .5 + .49 * q * np.cos(a), .5 + .49 * q * np.sin(a)); back = N * .0005; lid = [grid(P + back, N, U), grid(P - back, -N, U)]
    return o + put(lid, (-HINGE * R_, .1040, 0))
def mug(tier, turn_=0.):
    k = (22, 9, 5)[tier]; h, r = .078, .0395
    if tier == 2: return [rev([(0, r - .002), (h, r)], k, "mug", (.02, 1)), disc([(h - .012, r, .72), (h - .012, 0, 0)], k, "mugin", flat=True)]
    o = [rev([(0, r - .0040), (.0022, r - .0018), (.008, r - .0012), (h * .5, r - .0006), (h - .0012, r), (h, r - .0004), (h, r - .0014)] if tier == 0 else [(0, r - .003), (h, r)], k, "mug", (0, .02, .07, .5, .97, .99, 1) if tier == 0 else (0, 1)), disc([(h, r - .0014, .985), (h - .004, r - .0020, .93), (.0555, r - .0026, .672)] if tier == 0 else [(h, r - .0008, .985), (.0555, r - .003, .672)], k, "mugin"), disc([(.0556, r - .0024, .65), (.0556, 0, 0)], k, "mugin", flat=True)]; p, n, u = o[1]; o[1] = (p, unit(np.stack([-p[..., 0], 0 * p[..., 1] + .004, -p[..., 2]], -1)), u)
    ways = [(r - .002, .0645), (r + .010, .0665), (r + .0205, .0610), (r + .0245, .0480), (r + .0215, .0340), (r + .012, .0235), (r - .0025, .0185)]; ways = ways if tier == 0 else ways[::3]; return o + put(pipe([(x, y, 0) for x, y in ways], .0056, .0024, 7 if tier == 0 else 3, "handle", (0, 0, 1)), M=turn(turn_))
def bottle(tier, paper, face=-90., cork=True):
    k = (20, 8, 5)[tier]; prof = [(.0010, .0320), (.0070, .0357), (.1080, .0358), (.1200, .0342), (.1310, .0288), (.1400, .0205), (.1490, .0150), (.1620, .0131), (.1800, .0128)]; prof = prof if tier == 0 else [prof[i] for i in ((0, 2, 4, 6, 8) if tier == 1 else (0, 2, 6))] + ([(.196, .0135)] if tier == 2 else []); o = [rev(prof, k, "glass", [y / .205 for y, _ in prof])]; a0 = np.radians(face)
    if tier < 2:
        lip = [(.1800, .0128), (.1812, .0152), (.1880, .0156), (.1960, .0150), (.1966, .0100)] if tier == 0 else [(.180, .015), (.1964, .015), (.1964, .009)]; o.append(rev(lip, (16, 7)[tier], "glass", [y / .205 for y, _ in lip])); o.append(rev([(.0240, .0364), (.0960, .0364)], (12, 4)[tier], paper, (0, 1), arc=(a0 - .96, a0 + .96))); q = [(.1955, .0094), (.2040, .0098), (.2050, .0090)]; o += [rev(q if tier == 0 else [q[0], q[2]], (12, 5)[tier], "cork", (.05, .5, .6) if tier == 0 else (.05, .6)), disc([(.2050, .0090, .55), (.2050, 0, 0)], (12, 5)[tier], "cork", flat=True)]
    else: o += [rev([(.0240, .0366), (.0960, .0366)], 2, paper, (0, 1), arc=(a0 - .8, a0 + .8))]
    return o
def sardines(tier):
    """10.4 x 6 cm, 2.3 cm high, with a rolled rim"""
    w, d, h, c = .052, .030, .023, .0165; k = (5, 1, 0)[tier]; a = [np.linspace(q * PI / 2, (q + 1) * PI / 2, k + 1) if k else np.array([(q + .5) * PI / 2]) for q in range(4)]; o = np.concatenate([np.stack([(w - c) * sx + (c if k else 1.2 * c) * np.cos(t), (d - c) * sz + (c if k else 1.2 * c) * np.sin(t)], -1) for t, (sx, sz) in zip(a, ((1, 1), (-1, 1), (-1, -1), (1, -1)))]); o = np.concatenate([o, o[:1]]); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))]; s = s / s[-1]; e = np.gradient(o, axis=0); e[0] = e[-1] = o[1] - o[-2]; n = unit(np.stack([e[:, 1], -e[:, 0]], -1))
    def wall(rings, piece, v): y, g = np.array(rings, float).T; m = slope(y, g); P = np.stack([np.stack([o[:, 0] + n[:, 0] * gi, np.full(len(o), yi), o[:, 1] + n[:, 1] * gi], -1) for yi, gi in zip(y, g)]); N = np.stack([np.stack([n[:, 0] * mi[0], np.full(len(o), mi[1]), n[:, 1] * mi[0]], -1) for mi in m]); return grid(P, N, uv(piece, np.broadcast_to(s, P.shape[:2]), np.broadcast_to(np.array(v, float)[:, None], P.shape[:2])))
    def plate(y, g, up=1): q = o + n * g; f = np.stack([np.broadcast_to([0., 0.], q.shape), q]); P = np.stack([f[..., 0], np.full(f.shape[:2], y), f[..., 1]], -1); return grid(P, np.broadcast_to([0., up, 0.], P.shape), uv("top", (.5 + .5 * P[..., 0] / w).clip(0, 1), (.5 + .5 * P[..., 2] / d).clip(0, 1)))
    if tier == 0: return [wall([(0, -.002), (.0016, 0), (h - .0040, 0)], "side", (0, .08, .82)), wall([(h - .0042, .0002), (h - .0034, .0016), (h - .0008, .0016), (h, .0004), (h - .0014, -.0012)], "side", (.80, .84, .94, .97, 1)), plate(h - .0014, -.0012)]
    return [wall([(0, 0), (h, .0008)], "side", (0, 1)), plate(h, .0008)]
def crumbs(at, n, seed, spread):
    rng = np.random.default_rng(seed); o = []
    for i in range(n): r = rng.uniform(.0009, .0024); c = np.array(at) + [rng.normal(0, spread[0]), 0, rng.normal(0, spread[1])]; a = rng.uniform(0, 6.3); q = np.array([[np.cos(a + t) * r, 0, np.sin(a + t) * r] for t in (0, 2.1, 4.2)] + [[0, r * 1.2, 0]]); T = np.array([[q[0], q[1], q[3]], [q[1], q[2], q[3]], [q[2], q[0], q[3]]]) + c; m = unit(T.mean(1) - c + [0, r * .2, 0]); o.append((T, np.repeat(m[:, None], 3, 1), uv("crumb", np.full((3, 3), .5) + rng.uniform(-.2, .2) + np.array([0, .04, .02]), np.full((3, 3), .35) + np.array([0, .02, .05]))))
    return o
def linen(tier, size, seed=4):
    m, k = ((9, 13), (2, 3), (1, 1))[tier]; x, z = np.meshgrid(np.linspace(-1, 1, k + 1), np.linspace(-1, 1, m + 1)); wave = .0019 + .0016 * np.sin(4.1 * x + 1.7 * z + 1) * np.cos(2.3 * z - 1.1 * x) if tier == 0 else .0024 + 0 * x; e = np.maximum(np.abs(x), np.abs(z)); y = np.where(e > .99, .0005, wave) if tier < 2 else 0 * x + .003; X = size[0] / 2 * x * (1 + (.018 * np.sin(5 * z + 2) if tier == 0 else 0)); Z = size[1] / 2 * z * (1 + (.024 * np.sin(4 * x + 1) if tier == 0 else 0)); P = np.stack([X, y, Z], -1); gz, gx = np.gradient(y); N = unit(np.stack([-gx / (size[0] / k), np.ones_like(x), -gz / (size[1] / m)], -1)); return [grid(P, N, uv("cloth", (x + 1) / 2, (z + 1) / 2))]
def knife(tier):
    if tier == 0: p, n, u = lib("fish_knife", 0, "knife"); q = lambda v: v[..., [1, 2, 0]]; return [(q(p), q(n), u)]
    s = lambda x0, x1, z0, z1, piece, a: (np.array([[[x0, .004, z0], [x1, .004, z0], [x1, .004, z1]], [[x0, .004, z0], [x1, .004, z1], [x0, .004, z1]]], float), np.broadcast_to([0., 1, 0], (2, 3, 3)), uv(piece, *a)); return [s(-.111, -.01, -.007, .007, "knife", (np.array([[.1, .7, .7], [.1, .7, .1]]), np.array([[.40, .40, .52], [.40, .52, .52]]))), s(-.01, .105, -.010, .009, "steel", (np.array([[0, 1, 1], [0, 1, 0]]), np.array([[.2, .2, .8], [.2, .8, .8]])))]
roll = lambda tier, which="01": centered(lib("hamburger_buns:" + which, tier, "bun")); onion = lambda tier: centered(lib("yellow_onion", tier, "onion")) if tier < 2 else (lambda g: (g[0], g[1], uv("onion", .24 + .10 * np.abs(g[2][..., 0] * 0 + np.cos(np.arctan2(g[0][..., 2], g[0][..., 0]))), .34 + 2 * g[0][..., 1])))(rev([(0, .016), (.032, .036), (.060, .020), (.085, .002)], 6, "metal")); BOARD = .0135
def board(tier): p, n, u = centered(lib("wooden_cutting_board", tier, "board")); return [(p, n, u)]


# ---- the two variants
def meal(tier):
    o = put(board(tier), (-.0420, 0, .0340), turn(6), (.53, BOARD / .0412, .53)); b = BOARD - .0012; o += put(roll(tier), (-.1040, b, .0560), turn(35), .74)
    if tier < 2: o += put(half(roll(min(tier, 1), "02"), .004, "crumb"), (-.0110, b, .0560), turn(62), .74); o += put(knife(tier), (-.0330, b + (.0062 if tier == 0 else .001), -.0030), turn(-9) @ turn(0, 0, -2.6 if tier == 0 else 0), .98)
    if tier == 0: o += crumbs((-.030, b, .022), 11, 5, (.030, .016))
    return o + put(onion(tier), (-.1310, -.0010, -.0760), turn(20) @ turn(0, 0, 9), .82) + put(tin(tier, "labela", True), (.1260, 0, .0560), turn(38)) + put(mug(tier, 205), (.0420, 0, -.0740), turn(0)) + put(bottle(tier, "paper", -104), (.1290, 0, -.0590))
def store(tier):
    c = .0026; o = linen(tier, (.332, .232)); o += put(tin(tier, "labela"), (-.1080, c, .0580), turn(24)) + put(tin(tier, "labelb"), (-.0230, c, .0660), turn(-31)); side = turn(24) @ turn(0, 0, 90) @ turn(118); lying = put(tin(tier, "labela", foot=True), M=side); low = min(p[..., 1].min() for p, _, _ in lying); o += put(lying, (-.0360, c - low, -.0660))
    o += put(sardines(tier), (.0560, c, .0830), turn(5)) + put(sardines(tier), (.0580, c + .0231, .0810), turn(-9)); o += put(onion(tier), (.0470, c - .001, .0060), turn(60) @ turn(0, 0, 14), .78) + put(roll(tier), (.0960, c - .001, -.0660), turn(-20), .74)
    if tier < 2: o += put(onion(tier), (-.1330, c - .001, -.0280), turn(200) @ turn(0, 0, -11), .70)
    return o + put(bottle(tier, "paper2", -75), (.1310, c - .0026, .0190))
for what, build in (("V01", meal), ("V02", store)):
    for tier in range(3):
        rel = f"{A}Atlas/DH_RATIONS/DH_RATIONS_{what}{('', '_LOD1', '_LOD2')[tier]}.fbx"; name = list(split.read(f"{PROJECT}/{rel}")[0])[0]; keep.swap(split, PROJECT, OUT, rel, {name: [q for q in build(tier) if len(q[0])]})

# ---- pictures, their settings and both materials
guid = lambda path: hashlib.md5(("DebtHunt/" + path).encode()).hexdigest(); CART = f"{PROJECT}/Assets/Campaign/Props/DH_HANDCART_V01"
def sub(t, a_, b_, n=1): r_, k_ = re.subn(a_, b_, t); assert k_ >= n, (a_, k_); return r_
def text(path, t): os.makedirs(os.path.dirname(f"{OUT}/{path}"), exist_ok=True); open(f"{OUT}/{path}", "w", encoding="utf-8", newline="\n").write(t)
text(D + ".meta", sub(open(CART + ".meta", encoding="utf-8").read(), r"guid: \w+", "guid: " + guid(D))); ids = {}
for kind in ("BaseColor", "MetallicSmoothness", "Normal", "Occlusion"):
    f = f"{D}/DH_RATIONS_{kind}.png"; ids[kind] = guid(f); t = open(f"{CART}/DH_CART_{kind}.png.meta", encoding="utf-8").read(); text(f + ".meta", sub(sub(t, r"(?m)^guid: \w+", "guid: " + ids[kind]), r"maxTextureSize: \d+", f"maxTextureSize: {512 if kind == 'Occlusion' else 1024}")); shutil.copy(f"{PICS}/DH_RATIONS_{kind}.png", f"{OUT}/{f}")
for m in ("DH_RATIONS", "DH_RATIONS_V02"):
    f = f"{A}Materials/{m}.mat"; t = open(f"{PROJECT}/{f}", encoding="utf-8").read()
    for slot, kind in (("_BaseMap", "BaseColor"), ("_MainTex", "BaseColor"), ("_BumpMap", "Normal"), ("_MetallicGlossMap", "MetallicSmoothness"), ("_OcclusionMap", "Occlusion")): t = sub(t, rf"(- {slot}:\n        m_Texture: {{fileID: 2800000, guid: )\w+", rf"\g<1>{ids[kind]}")
    text(f, t); shutil.copy(f"{PROJECT}/{f}.meta", f"{OUT}/{f}.meta"); print(m, re.findall(r"(?<=  - )_[A-Z_0-9]+(?=\n)", t.split("m_InvalidKeywords")[0]), re.findall(r"- (_Smoothness|_BumpScale|_OcclusionStrength|_Metallic): (\S+)", t))
