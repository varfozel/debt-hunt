"""The load of the timber truck, second step: six logs and two wire ropes into the three delivered models of the truck, in their place, so that no prefab changes.
  blender -b --factory-startup --python-exit-code 1 --python load_truck.py -- PROJECT PAINT OUT
Takes out the old logs and the straps that ran through them, moves the UVs of everything else to the left half of the new sheet, and points the material of the truck to that sheet. Unity's numbers: x to the right, y up, z ahead."""
import os, re, shutil, sys
import numpy as np
PROJECT, PAINT, OUT = sys.argv[sys.argv.index("--") + 1:][:3]; HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.environ.get("SPLIT", HERE + "/../split"), os.environ.get("PROPS", HERE + "/..")]
import split, fbxids
os.environ["PROPS_PROJECT"], os.environ["PROPS_OUT"] = PROJECT, OUT; import unity
MODEL, HOME, MAT = "Assets/Art/Production/Atlas/DH_KIT_TRUCK/DH_KIT_TRUCK_V01", "Assets/Campaign/Props/DH_KIT_TRUCK_LOAD", "Assets/Art/Production/Materials/DH_KIT_TRUCK.mat"; BED, A = .792, 2048; rad = np.radians; knots = np.load(PAINT + "/knots.npy")
#       bark, seam (degrees), turned end for end, from x to x, radius at the front and at the back, bend up and aside, picture of the front and back end
LOGS = [(0, 200, 0, -.448, 2.262, .172, .194, .006, .004, 1, 0), (1, 330, 1, -.492, 2.288, .199, .178, .004, -.006, 2, 3), (2, 80, 0, -.410, 2.214, .170, .188, .007, -.005, 3, 1), (1, 120, 0, -.470, 2.330, .176, .196, .012, .008, 0, 2), (0, 20, 1, -.402, 2.246, .188, .168, .010, -.010, 3, 0), (2, 250, 1, -.436, 2.312, .180, .160, .016, .006, 1, 2)]
REST = [None, None, None, (0, 1), (1, 2), (3, 4)]; ACROSS = (-.412, .0, .410)                                                             # the lower three stand on the bed, the others lie on two of them
SIDES, RINGS, FULL = (16, 10, 6), (7, 4, 2), (1.004, 1.012, 1.045)


def stack():
    """the middle of both ends of every log, so that they lie on each other"""
    M = np.zeros((6, 2, 2))
    for e in range(2):
        r = [l[5 + e] for l in LOGS]; M[1, e] = (0, BED + r[1])
        for i, s in ((0, -1), (2, 1)): M[i, e] = (s * max(abs(ACROSS[i]), r[1] + r[i] + .012), BED + r[i])
        for i in (3, 4, 5):
            a, b = (M[j, e] for j in REST[i]); ra, rb = (r[j] + r[i] for j in REST[i]); d = np.linalg.norm(b - a); x = (ra * ra - rb * rb + d * d) / (2 * d); u = (b - a) / d; up = np.array([-u[1], u[0]]) * np.sign(u[0]); M[i, e] = a + u * x + up * np.sqrt(ra * ra - x * x)
        gap = np.linalg.norm(M[4, e] - M[3, e]) - r[3] - r[4]; assert gap > -.004, gap
    return M


M = stack(); g = np.random.default_rng(3); LUMPS = [[(k, g.uniform(.008, .016) / k, g.uniform(0, 6.3), g.uniform(-.5, .5)) for k in (2, 3)] + [(g.integers(1, 5), g.uniform(.006, .012), g.uniform(0, 6.3), g.uniform(2, 6)) for _ in range(4)] for _ in LOGS]


def radius(i, x, a):
    l = LOGS[i]; q = (x - l[3]) / (l[4] - l[3]); r = l[5] + (l[6] - l[5]) * q; thick = np.where(l[6] > l[5], 1 - q, q); return r * (1 + sum(w * np.sin(k * a + p + f * x) for k, w, p, f in LUMPS[i])) + .010 * np.exp(-thick / .055)


def point(i, x, a, k=1.0):
    l = LOGS[i]; q = (x - l[3]) / (l[4] - l[3]); z, y = M[i, 0] + (M[i, 1] - M[i, 0]) * q; s = np.sin(np.pi * q); r = radius(i, x, a) * k; return np.array([x, y + l[7] * s * (1 if i > 2 else .4) + r * np.sin(a), z + l[8] * s + r * np.cos(a)])


def normal(i, x, a):
    u, v = point(i, x, a + .02) - point(i, x, a - .02), point(i, x + .01, a) - point(i, x - .01, a); w = np.cross(v, u); w /= np.linalg.norm(w); return w * np.sign(w[1] * np.sin(a) + w[2] * np.cos(a))


pix = lambda x, y: ((A + x) / (2 * A), 1 - y / A)
def bark_uv(i, q, t): return pix(8 + 2032 * (1 - q if LOGS[i][2] else q), LOGS[i][0] * 496 + 8 + 480 * t)
def end_uv(k, a, r=1.0): return pix(k * 512 + 256 + 238 * r * np.cos(a), 1488 + 256 - 238 * r * np.sin(a))


class Mesh:
    def __init__(s): s.v, s.n, s.t, s.w = [], [], [], []
    def tri(s, p, n, t, w): s.v += [np.asarray(x, float) for x in p]; s.n += [np.asarray(x, float) for x in n]; s.t += list(t); s.w += list(w)
    def quad(s, p, n, t, w):
        for k in ((0, 1, 2), (0, 2, 3)): s.tri(*([q[i] for i in k] for q in (p, n, t, w)))


def log(m, i, tier, place):
    """place: where the second layer of UVs puts it"""
    _, seam, turned, x0, x1, *_, front, back = LOGS[i]; n, rings = SIDES[tier], RINGS[tier]; seam = rad(seam); a = seam + np.arange(n + 1) / n * 2 * np.pi; long = x1 - x0; q = np.r_[0, np.linspace(0, 1, rings)[1:-1] + g.uniform(-.03, .03, rings - 2), 1]; (lo, hi), full = place, FULL[tier]
    lean = lambda j, b: x0 + long * q[j] + (.012 * np.sin(b + i) if j == 0 else .015 * np.sin(b + 2 * i + 1) if j == rings - 1 else 0)                    # no saw cuts quite square
    P = [[point(i, lean(j, b), b, full) for b in a] for j in range(rings)]; N = [[normal(i, x0 + long * np.clip(q[j], .01, .99), b) for b in a] for j in range(rings)]; T = [[bark_uv(i, q[j], k / n) for k in range(n + 1)] for j in range(rings)]; S = [[lo + (hi - lo) * (.02 + .80 * q[j], .02 + .96 * k / n) for k in range(n + 1)] for j in range(rings)]
    for j in range(rings - 1):
        for k in range(n): c = ((j, k), (j + 1, k), (j + 1, k + 1), (j, k + 1)); m.quad(*([X[e][f] for e, f in c] for X in (P, N, T, S)))
    for j, face, sgn in ((0, front, -1), (rings - 1, back, 1)):
        p = P[j]; d = np.cross(p[n // 3] - p[0], p[2 * n // 3] - p[0]); d = d / np.linalg.norm(d) * np.sign(d[0]) * sgn; t = [end_uv(face, b * -sgn) for b in a]; s = [lo + (hi - lo) * (.84 + .06 * (1 + np.cos(b)) , .25 + .24 * np.sin(b) + (.5 if sgn > 0 else 0)) for b in a]; mid, tm, sm = np.mean(p[:-1], 0), end_uv(face, 0, 0), lo + (hi - lo) * (.90, .25 + (.5 if sgn > 0 else 0))
        if tier < 2:
            for k in range(n): m.tri([mid, p[k], p[k + 1]], [d] * 3, [tm, t[k], t[k + 1]], [sm, s[k], s[k + 1]])
        else:
            for k in range(1, n - 1): m.tri([p[0], p[k], p[k + 1]], [d] * 3, [t[0], t[k], t[k + 1]], [s[0], s[k], s[k + 1]])
    if tier: return
    for w in STUBS[i]:                                                                                                                                      # the branches were cut off, some a little longer than others
        s, t, r = knots[LOGS[i][0], w]; x, b = x0 + long * (1 - s if turned else s), seam + t * 2 * np.pi; o, up = point(i, x, b), normal(i, x, b); e = np.array([1, 0, 0]) - up * up[0]; e /= np.linalg.norm(e); f = np.cross(up, e); ring = np.arange(8) / 7 * 2 * np.pi; r *= 1.12; high = .012 + .9 * r
        foot, top = [o - up * .008 + (e * np.cos(h) + f * np.sin(h)) * r * 1.30 for h in ring], [o + up * (high + .25 * r * np.cos(h)) + (e * np.cos(h) + f * np.sin(h)) * r for h in ring]; side = [(e * np.cos(h) + f * np.sin(h)) * .85 + up * .4 for h in ring]; side = [z / np.linalg.norm(z) for z in side]; sp = lo + (hi - lo) * (.5, .5)
        for k in range(7): u = [bark_uv(i, (.30 + (k + z) * .006), .3 + y) for z, y in ((0, 0), (1, 0), (1, .05), (0, .05))]; m.quad([foot[k], foot[k + 1], top[k + 1], top[k]], [side[k], side[k + 1], side[k + 1], side[k]], u, [sp] * 4); m.tri([np.mean(top[:-1], 0), top[k], top[k + 1]], [up] * 3, [end_uv(back, 0, 0), end_uv(back, ring[k], .55), end_uv(back, ring[k + 1], .55)], [sp] * 3)


def seen(i, w):
    """a knot that shows: not between the logs"""
    s, t, r = knots[LOGS[i][0], w]; x = LOGS[i][3] + (LOGS[i][4] - LOGS[i][3]) * (1 - s if LOGS[i][2] else s); p = point(i, x, rad(LOGS[i][1]) + t * 2 * np.pi, 1.12); far = min(np.linalg.norm(p[1:] - point(k, x, 0, 0)[1:]) - LOGS[k][5] for k in range(6) if k != i); return p[1] > BED + .10 and far > .05 and min(abs(x - .28), abs(x - 1.61)) > .06


STUBS = [[w for w in range(18) if seen(i, w)][i % 2::3][:4] for i in range(6)]


def rope(m, x, place):
    """over the pile and down to the bed on both sides, tight"""
    pts = np.array([point(i, x, b)[[2, 1]] for i in range(6) for b in np.arange(48) / 48 * 2 * np.pi] + [(-.842, BED + .004), (.842, BED + .004)]); c = pts.mean(0); o = pts[np.argsort(pts[:, 0] + 1e-6 * pts[:, 1])]; hull = []
    for p in o:                                                                                                                                             # the upper half of the outline around everything
        while len(hull) > 1 and (hull[-1][0] - hull[-2][0]) * (p[1] - hull[-2][1]) - (hull[-1][1] - hull[-2][1]) * (p[0] - hull[-2][0]) >= 0: hull.pop()
        hull.append(p)
    hull = np.array(hull); keep = [0]
    for k in range(1, len(hull) - 1):
        a, b = hull[k] - hull[keep[-1]], hull[k + 1] - hull[k]
        if np.linalg.norm(a) > .045 or np.linalg.norm(b) > .10: keep.append(k)
    path = hull[keep + [len(hull) - 1]]; d = np.gradient(path, axis=0); d /= np.linalg.norm(d, axis=1, keepdims=True); out = np.c_[-d[:, 1], d[:, 0]]; out *= np.sign((out * (path - c)).sum(1))[:, None]; path = path + out * .005; run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]; r, sides = .0085, 6; lo, hi = place
    ring = lambda k, j: (lambda h: (np.array([x + r * np.cos(h), path[k, 1] + r * np.sin(h) * out[k, 1], path[k, 0] + r * np.sin(h) * out[k, 0]]), np.array([np.cos(h), np.sin(h) * out[k, 1], np.sin(h) * out[k, 0]]), pix(8 + run[k] / 3.3 * 2032, 2008 + 32 * j / sides), lo + (hi - lo) * (run[k] / 3.3, j / sides)))(j / sides * 2 * np.pi)
    for k in range(len(path) - 1):
        for j in range(sides): m.quad(*zip(ring(k, j), ring(k + 1, j), ring(k + 1, j + 1), ring(k, j + 1)))
    print(f"  rope at x {x}: {len(path) - 1} pieces, {run[-1]:.2f} m long, highest at {path[:, 1].max():.3f}"); assert run[-1] < 3.3


guid = lambda p: re.search(r"^guid: (\w+)", open(p).read(), re.M)[1]; old = lambda kind: guid(f"{PROJECT}/Assets/Art/Production/Textures/DH_KIT_TRUCK/DH_KIT_TRUCK_{kind}.png.meta"); text = open(f"{PROJECT}/{MAT}", encoding="utf-8", newline="").read()
if old("BaseColor") not in text: sys.exit("This truck has its new load already. The script needs the delivered models and the delivered material: take those five files from the commit before it.")
names = {0: "KitTruck", 1: "KitTruck_LOD1", 2: "KitTruck_LOD2"}
for tier in range(3):
    rel = MODEL + ("", "_LOD1", "_LOD2")[tier] + ".fbx"; got, sample = split.read(f"{PROJECT}/{rel}"); (name, G), = got.items(); assert name == names[tier], name
    is_log = lambda lo, hi: lo[1] > .775 and hi[1] < 1.81 and max(abs(lo[2]), abs(hi[2])) < .66 and lo[0] > -.52 and hi[0] < 2.3005 and (hi[0] - lo[0] > 2.5 or hi[0] - lo[0] < .006) and hi[1] - lo[1] > .28
    strap = lambda lo, hi: hi[2] - lo[2] > 1.8 and hi[0] - lo[0] < .03 and hi[1] - lo[1] > .8
    logs, straps = split.belongs(G, is_log), split.belongs(G, strap); rest = split.cut(G, ~(logs | straps)); boxes = []
    for p in np.unique(G.piece[logs]):
        c = ((G.piece == p) & logs)[G.poly]; q = G.v[G.idx[c]]
        if np.ptp(q[:, 0]) > 2.5: u = G.uv[1][1][c]; boxes.append((u.min(0), u.max(0)))
    v = rest.v[rest.idx].reshape(-1, 3, 3); wind = np.sign((np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]) * rest.normal.reshape(-1, 3, 3).sum(1)).sum(1)); wind = np.sign(wind.mean()); m = Mesh()
    for i in range(6): log(m, i, tier, boxes[i % len(boxes)])
    if tier == 0:
        for x in (.2795, 1.612): rope(m, x, boxes[0])
    V, N, T, S = (np.array(x, float) for x in (m.v, m.n, m.t, m.w)); N /= np.linalg.norm(N, axis=1, keepdims=True); flat = np.cross(V[1::3] - V[0::3], V[2::3] - V[0::3]); assert np.linalg.norm(flat, axis=1).min() > 1e-9; wrong = (flat * N.reshape(-1, 3, 3).sum(1)).sum(1) * wind < 0; o = np.arange(len(V)).reshape(-1, 3); o[wrong] = o[wrong][:, ::-1]; o = o.ravel(); V, N, T, S = V[o], N[o], T[o], S[o]; low, idx = np.unique(np.round(V, 6), axis=0, return_inverse=True)
    out = split.Geo(); out.v = np.concatenate([rest.v, low]); out.idx = np.r_[rest.idx, len(rest.v) + idx.ravel()]; out.end = np.r_[rest.end, np.arange(len(V)) % 3 == 2]; out.normal = np.concatenate([rest.normal, N]); (n0, u0), (n1, u1) = rest.uv; out.uv = [(n0, np.concatenate([u0 * (.5, 1), T])), (n1, np.concatenate([u1, S]))]
    split.write(f"{OUT}/{rel}", sample, [(name, out)]); a, b = ({n: i for i, (kind, n) in fbxids.ids(p).items() if kind == "Mesh"} for p in (f"{PROJECT}/{rel}", f"{OUT}/{rel}")); assert a == b, (a, b); shutil.copyfile(f"{PROJECT}/{rel}.meta", f"{OUT}/{rel}.meta")
    print(f"tier {tier}: {G.n} triangles before, {out.end.sum()} now; logs {logs.sum()} -> {len(V) // 3}, straps {straps.sum()}; new part x {V[:, 0].min():.3f} to {V[:, 0].max():.3f}, y {V[:, 1].min():.3f} to {V[:, 1].max():.3f}, z {V[:, 2].min():.3f} to {V[:, 2].max():.3f}; whole {out.v.min(0).round(3)} to {out.v.max(0).round(3)}, before {G.v.min(0).round(3)} to {G.v.max(0).round(3)}; mesh {b}")
unity.folder(HOME); tex = {}
for kind, size in (("BaseColor", 4096), ("Normal", 2048), ("MetallicSmoothness", 2048), ("Occlusion", 1024)): rel = tex[kind] = f"{HOME}/DH_KIT_TRUCK_LOAD_{kind}.png"; os.makedirs(f"{OUT}/{HOME}", exist_ok=True); shutil.copyfile(f"{PAINT}/DH_KIT_TRUCK_LOAD_{kind}.png", f"{OUT}/{rel}"); unity.picture_meta(rel, kind, size)
n = 0
for kind in tex: a, b = old(kind), guid(f"{OUT}/{tex[kind]}.meta"); n += text.count(a); text = text.replace(a, b)
assert n == 5, n; os.makedirs(os.path.dirname(f"{OUT}/{MAT}"), exist_ok=True); open(f"{OUT}/{MAT}", "w", encoding="utf-8", newline="").write(text); shutil.copyfile(f"{PROJECT}/{MAT}.meta", f"{OUT}/{MAT}.meta"); print("material: 5 places show the new sheet")
