"""The log on the carriage of the sawmills, and the concrete blocks that bring the carriage up to the height of the saw.
  python mill_log.py paint LIBRARY PROJECT OUT      the picture of its two ends, from the photos TreeEnd002 and TreeEnd003 of ambientCG (CC0)
split.py asks for the shapes: extra(PROJECT, OUT). The bark is the material of the wood piles (Bark.mat), the concrete that of the saw.
Numbers of Unity, seen from the carriage: x along the rails (the saw stands at -2.74), y up from the foot of the ties, z across."""
import os, sys
import numpy as np

UP = .2135                                                       # the carriage stands so much higher than before
FRONT, REAR, RF, RR = -2.158, 1.045, .112, .131                  # both ends, and how thick the log is there
SLIT, DEEP = .004, .058                                          # half the width of the cut that the blade has begun, and its depth
WAIST, FLANK = .702, .2104                                       # the rollers of the carriage: the height of their waist, how steep they rise to the sides
ENDS = (("TreeEnd003", 0, 25), ("TreeEnd002", 1, 200))           # photo, its square in the picture, turned by (front, rear)
KNOTS = ((-1.52, 58, .031), (-.42, 121, .036), (.52, 66, .028), (.17, 163, .024))      # x, degrees around the log (90 is up), radius
PX = 512
rad = np.radians


def paint(lib, out):
    from PIL import Image
    A = {k: np.zeros((PX, 2 * PX, n), np.float32) for k, n in (("BaseColor", 3), ("Normal", 3), ("Rough", 1), ("Occlusion", 1))}; rims = np.zeros((2, 360))
    for name, square, _ in ENDS:
        at = lambda kind: f"{lib}/ambientcg/materials/{name}/{name}_2K-JPG_{kind}.jpg"; load = lambda kind, mode: np.asarray(Image.open(at(kind)).convert(mode), np.float32) / 255
        on = load("Opacity", "L") > .5; ys, xs = np.nonzero(on); cx, cy = xs.mean(), ys.mean(); q = np.pad(on, 1); ys, xs = np.nonzero(on & ~(q[:-2, 1:-1] & q[2:, 1:-1] & q[1:-1, :-2] & q[1:-1, 2:])); a = np.degrees(np.arctan2(cy - ys, xs - cx)) % 360; r = np.hypot(xs - cx, ys - cy)
        rim = np.array([np.median(r[(np.abs((a - k + 180) % 360 - 180) < 2.5) & (r > .6 * r.max())]) for k in range(360)]); k = np.exp(-np.linspace(-2, 2, 13) ** 2); rim = np.convolve(np.r_[rim[-6:], rim, rim[:6]], k / k.sum(), "valid"); half = rim.max() * 1.05
        yy, xx = np.mgrid[0:PX, 0:PX]; ang = np.degrees(np.arctan2(PX / 2 - yy - .5, xx + .5 - PX / 2)) % 360; rr = np.hypot(xx + .5 - PX / 2, yy + .5 - PX / 2) / (PX / 2) * half; edge = np.interp(ang, np.arange(361), np.r_[rim, rim[0]]); rr = np.minimum(rr, edge * .985)      # beyond the rim the last wood goes on
        x, y = cx + rr * np.cos(rad(ang)), cy - rr * np.sin(rad(ang)); step = 2 * half / PX
        def get(kind, mode):
            im = Image.open(at(kind)).convert(mode); w, h = im.size; im = im.resize((round(w / step), round(h / step)), Image.LANCZOS); p = np.asarray(im, np.float32) / 255; p = p[..., None] if p.ndim == 2 else p; X, Y = np.clip(x / step - .5, 0, p.shape[1] - 1.001), np.clip(y / step - .5, 0, p.shape[0] - 1.001); i, j = X.astype(int), Y.astype(int); f, g = (X - i)[..., None], (Y - j)[..., None]
            return (p[j, i] * (1 - f) + p[j, i + 1] * f) * (1 - g) + (p[j + 1, i] * (1 - f) + p[j + 1, i + 1] * f) * g
        s = np.s_[:, square * PX:(square + 1) * PX]; c = get("Color", "RGB"); gray = c.mean(-1, keepdims=True); A["BaseColor"][s] = np.clip((c * .90 + gray * .10) * np.array([.86, .85, .84]), 0, 1)       # a day in the hall: a little darker and grayer than fresh
        n = get("NormalGL", "RGB") * 2 - 1; n[..., :2] *= .8; A["Normal"][s] = n / np.linalg.norm(n, axis=-1, keepdims=True); A["Rough"][s] = get("Roughness", "L"); A["Occlusion"][s] = get("AmbientOcclusion", "L") if os.path.exists(at("AmbientOcclusion")) else 1
        rims[square] = rim / half * .5; print(name, "middle", round(cx), round(cy), "rim", rim.min().round(), "to", rim.max().round(), "color", A["BaseColor"][s].mean((0, 1)).round(3), "rough", A["Rough"][s].mean().round(3))
    os.makedirs(out, exist_ok=True); save = lambda a, kind: Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(f"{out}/DH_MILL_LOG_{kind}.png", compress_level=7); zero = np.zeros((PX, 2 * PX, 1), np.float32)
    save(A["BaseColor"], "BaseColor"); save(A["Normal"] * .5 + .5, "Normal"); save(np.concatenate([zero, zero, zero, np.clip(1 - A["Rough"], .04, .30)], -1), "MetallicSmoothness"); save(np.repeat(A["Occlusion"], 3, -1), "Occlusion"); np.save(f"{out}/rims.npy", rims)


class Geo: pass


class Mesh:
    """triangles with a normal and a UV at every corner"""
    def __init__(s): s.v, s.n, s.t = [], [], []
    def tri(s, p, n, t): s.v += p; s.n += n; s.t += t
    def quad(s, p, n, t):
        for k in ((0, 1, 2), (0, 2, 3)): s.tri([p[i] for i in k], [n[i] for i in k], [t[i] for i in k])
    def geo(s):
        g = Geo(); v, n, t = np.array(s.v, float), np.array(s.n, float), np.array(s.t, float); n /= np.linalg.norm(n, axis=1, keepdims=True); flat = np.cross(v[1::3] - v[0::3], v[2::3] - v[0::3]); wrong = (flat * n.reshape(-1, 3, 3).sum(1)).sum(1) * WIND < 0
        order = np.arange(len(v)).reshape(-1, 3); order[wrong] = order[wrong][:, ::-1]; order = order.ravel(); v, n, t = v[order], n[order], t[order]; g.v, idx = np.unique(np.round(v, 6), axis=0, return_inverse=True); g.idx = idx.ravel(); g.normal, g.uv = n, [(b"UVMap", t)]; g.end = np.arange(len(v)) % 3 == 2; return g


WIND = -1                                                        # which way around the corners of a face run in the delivered files, split.py sets it


def around(rims, end, a):
    """how far the wood of a photo reaches in a direction of the log, 1 on the average; 60 percent of what it has"""
    r = rims[ENDS[end][1]]; b = (np.asarray(a) + ENDS[end][2]) % 360; return 1 + .6 * (np.interp(b, np.arange(361), np.r_[r, r[0]]) / r.mean() - 1)


def corner(rims, end, a, k=1.0):
    """where the rim of the log lies in the picture"""
    _, square, t = ENDS[end]; r = rims[square]; b = (a + t) % 360; q = np.interp(b, np.arange(361), np.r_[r, r[0]]) * k; return ((square + .5 + q * np.cos(rad(b))) / 2, .5 + q * np.sin(rad(b)))


def shape(rims, tier):
    n, xs = ((24, 25), (12, 8), (8, 3))[tier]; rng = np.random.default_rng(4); lump = [(rng.integers(1, 5), rng.uniform(1.5, 7), rng.uniform(0, 6.3), rng.uniform(0, 6.3)) for _ in range(9)]
    def R(x, a): q = (x - FRONT) / (REAR - FRONT); return (RF + (RR - RF) * q) * ((1 - q) * around(rims, 0, a) + q * around(rims, 1, a)) + .0011 * sum(np.sin(k * rad(a) + p) * np.sin(f * x + s) for k, f, p, s in lump)
    side = lambda x: .009 * np.sin((x - FRONT) * 1.35 + .5) - .006                                                             # it is not quite straight
    A = np.arange(360.); need = lambda x: (WAIST + FLANK * np.abs(R(x, A) * np.cos(rad(A)) + side(x)) - R(x, A) * np.sin(rad(A)))[180:].max()          # how high its middle lies when it rests in the waist of a roller
    X = np.array([-.8, 0, .8]); high = [need(x) for x in X]; slope, level = np.polyfit(X, high, 1); mid = lambda x: slope * x + level
    point = lambda x, a: np.array([x, mid(x) + R(x, a) * np.sin(rad(a)), side(x) + R(x, a) * np.cos(rad(a))])
    def normal(x, a): d, e = 1.0, .01; u, v = point(x, a + d) - point(x, a - d), point(x + e, a) - point(x - e, a); w = np.cross(v, u); return w / np.linalg.norm(w) * np.sign(w @ np.array([0, np.sin(rad(a)), np.cos(rad(a))]))
    lean = lambda end, a, x: x + (.020 if end == 0 else -.034) * np.sin(rad(a + (0 if end == 0 else 70)))                       # nobody cuts quite square
    bark, wood = Mesh(), Mesh(); tex = lambda x, a: (a / 360, x / .75); ring = np.arange(n + 1) * 360 / n + 90; cuts = np.linspace(FRONT, REAR, xs)
    s = np.degrees(SLIT / RF); slit = np.sort(np.r_[ring[1:-1], 90 + s, 450 - s, 270 - s, 270 + s]); slit = slit[slit != 270] if tier == 0 else ring
    def band(xa, Aa, xb, Ab, skip=()):
        """between two rings that may have different numbers of points"""
        i = j = 0
        while i < len(Aa) - 1 or j < len(Ab) - 1:
            if j == len(Ab) - 1 or (i < len(Aa) - 1 and Aa[i + 1] - Ab[j] <= Ab[j + 1] - Aa[i]): c = [(xa, Aa[i]), (xa, Aa[i + 1]), (xb, Ab[j])]; i += 1
            else: c = [(xa, Aa[i]), (xb, Ab[j + 1]), (xb, Ab[j])]; j += 1
            if any(lo < np.mean([a for _, a in c]) < hi for lo, hi in skip): continue
            c = [(x(a) if callable(x) else x, a) for x, a in c]; bark.tri([point(x, a) for x, a in c], [normal(x, a) for x, a in c], [tex(x, a) for x, a in c])
    front, rear = (lambda a: lean(0, a, FRONT)), (lambda a: lean(1, a, REAR))
    if tier == 0:
        close = np.r_[90, slit, 450]; hole = ((270 - s, 270 + s),); deep = lambda a: front(a) + DEEP
        band(front, slit, deep, slit, hole); cuts = np.r_[FRONT + .15, cuts[2:]]; band(deep, close, cuts[0], ring)
        for sgn, part in ((1, slit[slit > 270]), (-1, slit[slit < 270])):                                                      # two halves of the end, and between them what the blade has cut
            at = lambda x, a: np.r_[point(x, a)[:2], sgn * SLIT] if a in (part[0], part[-1]) else point(x, a); rim = [at(front(a), a) for a in part]; c = np.mean([rim[0], rim[-1]], 0); uv = [corner(rims, 0, a) for a in part]; m_ = tuple(np.mean([uv[0], uv[-1]], 0))
            for i in range(len(part) - 1): wood.tri([c, rim[i], rim[i + 1]], [(-1, 0, 0)] * 3, [m_, uv[i], uv[i + 1]])
            p = [rim[0], rim[-1], rim[-1] + (DEEP, 0, 0), rim[0] + (DEEP, 0, 0)]; u0, u1 = uv[0], uv[-1]; wood.quad(p, [(0, 0, -sgn)] * 4, [u0, u1, (u1[0] + sgn * .055, u1[1]), (u0[0] + sgn * .055, u0[1])])
            if sgn == 1: q = [p[3], p[2], p[2] * (1, 1, -1), p[3] * (1, 1, -1)]; wood.quad(q, [(-1, 0, 0)] * 4, [(.245, .30), (.245, .62), (.250, .62), (.250, .30)])
    else: cuts = cuts[1:]; band(front, ring, cuts[0], ring)
    for a, b in zip(cuts[:-1], cuts[1:]): band(a, ring, rear if b == REAR else b, ring)
    for end, face, sgn in ((0, front, -1), (1, rear, 1)):
        if end == 0 and tier == 0: continue
        p = [point(face(a), a) for a in ring]; c = np.mean(p[:-1], 0); sq = ENDS[end][1]
        for i in range(n): wood.tri([c, p[i], p[i + 1]], [(sgn, 0, 0)] * 3, [((sq + .5) / 2, .5), corner(rims, end, ring[i]), corner(rims, end, ring[i + 1])])
    for x, a, r in KNOTS if tier == 0 else ():                                                                                # branches that were sawn off
        o, w = point(x, a), normal(x, a); u = np.array([1, 0, 0.]); u -= w * (u @ w); u /= np.linalg.norm(u); v = np.cross(w, u); q = np.arange(9) * 45.; d = [u * np.cos(rad(b)) + v * np.sin(rad(b)) for b in q]
        foot, top = [o - w * .010 + e * r * 1.45 for e in d], [o + w * (.017 + .004 * (e @ u)) + e * r for e in d]; c = np.mean(top[:-1], 0)
        for i in range(8): bark.quad([foot[i], foot[i + 1], top[i + 1], top[i]], [d[i] * .8 + w * .6, d[i + 1] * .8 + w * .6, d[i + 1] * .9 + w * .3, d[i] * .9 + w * .3], [(i / 24, x), ((i + 1) / 24, x), ((i + 1) / 24, x + .045), (i / 24, x + .045)]); wood.tri([c, top[i], top[i + 1]], [w] * 3, [(.25, .5), corner(rims, 0, q[i]), corner(rims, 0, q[i + 1])])
    bark, wood = bark.geo(), wood.geo(); low = bark.v[bark.v[:, 0] < -1.2][:, 1].min(); return bark, wood, low


def blocks(v, n, t):
    """eight blocks of concrete under the ties, out of the block that carries the motor of the saw"""
    out = Mesh(); lo, hi = v.min((0, 1)), v.max((0, 1)); size = np.array([.30, UP + .003, .27]); k = 0
    for x in (-1.1, -.3667, .3667, 1.1):
        for z in (-.315, .315):
            s = np.array([(1, 1, 1), (-1, 1, -1)][k % 2]); k += 1; p = ((v - (lo + hi) / 2) / (hi - lo)) * size * s + (x, .003 - size[1] / 2, z); q = n * (hi - lo) / size * s
            for a, b, c in zip(p, q, t): out.tri(list(a), list(b), list(c))
    return out.geo()


def extra(split, PROJECT, OUT):
    """what split.py puts under the carriage: name -> tiers, material, the part that carries it"""
    global WIND
    rims = np.load(f"{OUT}/png/rims.npy"); saw = next(iter(split.read(f"{PROJECT}/Assets/Art/Production/Atlas/DH_KIT_MILL_SAW/DH_KIT_MILL_SAW_V01.fbx")[0].values())); v = saw.v[saw.idx].reshape(-1, 3, 3); WIND = np.sign((np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * saw.normal.reshape(-1, 3, 3).sum(1)).sum(1).mean()); logs = [shape(rims, k) for k in range(3)]
    on = split.belongs(saw, lambda lo, hi: np.abs((lo + hi) / 2 - (.93, .17, -.398)).max() < .004 and hi[1] - lo[1] > .3); c = on[saw.poly]; assert on.sum() == 10, on.sum(); B = blocks(v[on], saw.normal[c].reshape(-1, 3, 3), saw.uv[0][1][c].reshape(-1, 3, 2))
    for k, (b, w, low) in enumerate(logs): print(f"  log, tier {k}: bark {b.end.sum()}, ends {w.end.sum()} triangles, x {b.v[:, 0].min():.3f} to {b.v[:, 0].max():.3f}, y {b.v[:, 1].min() + UP:.4f} to {b.v[:, 1].max() + UP:.4f} above the floor, over the rollers of the saw {low + UP:.4f}, z {b.v[:, 2].min():.3f} to {b.v[:, 2].max():.3f}")
    return {"Log": ([b for b, _, _ in logs], "Assets/Art/ProceduralProps/Bark.mat", "Carriage"), "LogEnds": ([w for _, w, _ in logs], "Assets/Campaign/Props/DH_LOG_CARRIAGE_V01/DH_MILL_LOG.mat", "Carriage"), "Blocks": ([B] * 3, "Assets/Art/Production/Materials/DH_KIT_MILL_SAW.mat", None)}


def files(PROJECT, OUT):
    """pictures and material for Unity, with the tools of the small props (the folder PROPS)"""
    import shutil
    os.environ["PROPS_PROJECT"], os.environ["PROPS_OUT"] = PROJECT, OUT; sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); import unity
    home = "Assets/Campaign/Props/DH_LOG_CARRIAGE_V01"; unity.folder(home); tex = {}
    for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"): rel = tex[kind] = f"{home}/DH_MILL_LOG_{kind}.png"; os.makedirs(f"{OUT}/{home}", exist_ok=True); shutil.copyfile(f"{OUT}/png/DH_MILL_LOG_{kind}.png", f"{OUT}/{rel}"); unity.picture_meta(rel, kind, 1024 if kind != "Occlusion" else 512)
    unity.material(f"{home}/DH_MILL_LOG.mat", "DH_MILL_LOG", tex, False)


if __name__ == "__main__": paint(sys.argv[2], sys.argv[4] + "/png"); files(sys.argv[3], sys.argv[4])
