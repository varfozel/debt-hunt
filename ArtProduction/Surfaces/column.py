"""column.py: the post of the open sheds (KitColumn): an old timber post in a steel shoe on a concrete foot, a timber head under the roof.
The old one was a plain square stick with the first, red and shiny metal material. Same place, height (3 m), collider and guid; wood, iron and concrete are the shared sheets."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys, os, re, math, shutil, numpy as np
import dh_unity as U, meshasset
OV = (DH_WORK + "/work/cabin/"); P_ = "Assets/Art/ProceduralProps/"; S = 1 / 2.76; R = np.random.default_rng(41)
unit = lambda v: np.asarray(v, float) / max(np.linalg.norm(v), 1e-9)
class Mesh:
    def __init__(s): s.p, s.n, s.q, s.t = {}, {}, {}, {}
    def quad(s, m, p, uv, n):
        """four corners in order round the edge; n: one normal or one for each; turned towards the normal"""
        p = np.asarray(p, float); n = np.asarray(n, float); n = np.tile(n, (len(p), 1)) if n.ndim == 1 else n; k = sum(len(a) for a in s.p.get(m, [])); c = np.cross(p[1] - p[0], p[2] - p[0]); i = list(range(len(p))); i = i if np.dot(c, n.mean(0)) > 0 else i[::-1]      # clockwise seen from outside in Unity's left handed axes
        s.p.setdefault(m, []).append(p); s.n.setdefault(m, []).append(n); s.q.setdefault(m, []).append(np.asarray(uv, float)); s.t.setdefault(m, []).append(np.array([(i[0] + k, i[j] + k, i[j + 1] + k) for j in range(1, len(p) - 1)]))
    def out(s, order):
        P, N, Q, T, k = [], [], [], [], 0
        for m in order: a = np.concatenate(s.p[m]); P.append(a); N.append(np.concatenate(s.n[m])); Q.append(np.concatenate(s.q[m])); T.append(np.concatenate(s.t[m]) + k); k += len(a)
        return np.concatenate(P), np.concatenate(N), np.concatenate(Q), T
def bar(M, mat, a, b, X, Y, hx, hy, c, v, u0, rings=2, wob=0., ends=(1, 1), endv=.1875):
    """a squared timber from a to b, half widths hx hy along X Y, corners cut by c. v: where on the sheet the middle of each of the four sides lies; the grain runs along it"""
    a, b = np.asarray(a, float), np.asarray(b, float); L = np.linalg.norm(b - a); D = (b - a) / L; X, Y = unit(X), unit(Y); side = [(X, Y, hx, hy), (Y, -X, hy, hx), (-X, -Y, hx, hy), (-Y, X, hy, hx)]; ts = np.linspace(0, 1, rings); W = R.normal(0, wob, (rings, 4, 2)); W = np.cumsum(W, 0) * .6 + W * .4; W -= W.mean(0)
    def corner(i, t, k):                                       # k: 0 the end of side i, 1 the beginning of side i+1
        (n, w, h, g), (n2, w2, h2, g2) = side[i], side[(i + 1) % 4]; o = W[t, i]; base = a + D * (ts[t] * L) + n * o[0] + n2 * o[1]; return base + n * h + n2 * (h2 - c) if k == 0 else base + n * (h - c) + n2 * h2
    for i in range(4):
        n, w, h, g = side[i]; n2 = side[(i + 1) % 4][0]
        for t in range(rings - 1):
            q = [corner((i + 3) % 4, t, 1), corner(i, t, 0), corner(i, t + 1, 0), corner((i + 3) % 4, t + 1, 1)]; u = [u0[i] + ts[t] * L * S, u0[i] + ts[t + 1] * L * S]; r = (g - c) * S; M.quad(mat, q, [(u[0], v[i] - r), (u[0], v[i] + r), (u[1], v[i] + r), (u[1], v[i] - r)], n)
            q = [corner(i, t, 0), corner(i, t, 1), corner(i, t + 1, 1), corner(i, t + 1, 0)]; e = c * 1.41 * S; M.quad(mat, q, [(u[0], v[i] + r), (u[0], v[i] + r + e), (u[1], v[i] + r + e), (u[1], v[i] + r)], [n, n2, n2, n])
    for t, d, on in ((0, -D, ends[0]), (rings - 1, D, ends[1])):
        if on: q = [corner(i, t, k) for i in range(4) for k in (0, 1)]; z = np.array(q) - np.mean(q, 0); uv = np.c_[z @ X * S + .06 + .125 * R.integers(0, 7), z @ Y * S + endv]; M.quad(mat, q, uv, d)
def block(M, mat, lo, hi, c, uv0, top=True, bottom=False, scale=S):
    """a block with cut edges, the sheet laid on each side as it is"""
    lo, hi = np.asarray(lo, float), np.asarray(hi, float); m = (lo + hi) / 2; h = (hi - lo) / 2; E = np.eye(3); F = [(k, sg) for k in range(3) for sg in (1, -1)]
    def pt(k, sg, i, si, j, sj): p = m.copy(); p[k] += sg * h[k]; p[i] += si * (h[i] - c); p[j] += sj * (h[j] - c); return p
    for k, sg in F:
        if k == 1 and not (top if sg > 0 else bottom): continue
        i, j = [x for x in range(3) if x != k]; q = [pt(k, sg, i, -1, j, -1), pt(k, sg, i, 1, j, -1), pt(k, sg, i, 1, j, 1), pt(k, sg, i, -1, j, 1)]; M.quad(mat, q, [((p[i] - m[i]) * scale + uv0[0] + .13 * k, (p[j] - m[j]) * scale + uv0[1] + .09 * sg) for p in q], E[k] * sg)
    if c > 0:
        for a, b in ((0, 1), (0, 2), (1, 2)):
            for sa in (1, -1):
                for sb in (1, -1):
                    if (a == 1 and sa < 0 or b == 1 and sb < 0) and not bottom: continue
                    o = 3 - a - b; q = [pt(a, sa, b, sb, o, -1), pt(a, sa, b, sb, o, 1), pt(b, sb, a, sa, o, 1), pt(b, sb, a, sa, o, -1)]; w = np.linalg.norm(q[0] - q[3]); M.quad(mat, q, [(uv0[0] + (p[o] - m[o]) * scale, uv0[1] + (w * scale if x > 1 else 0)) for x, p in enumerate(q)], [E[a] * sa, E[a] * sa, E[b] * sb, E[b] * sb])
        for sx in (1, -1):
            for sy in ((1, -1) if bottom else (1,)):
                for sz in (1, -1): q = [pt(0, sx, 1, sy, 2, sz), pt(1, sy, 0, sx, 2, sz), pt(2, sz, 0, sx, 1, sy)]; M.quad(mat, q, [uv0, (uv0[0] + c * scale, uv0[1]), (uv0[0], uv0[1] + c * scale)], [E[0] * sx, E[1] * sy, E[2] * sz])
def bolt(M, mat, at, n, r=.013, h=.010, uv0=(.3, .3)):
    n = unit(n); X = unit(np.cross(n, [0, 1, 0]) if abs(n[1]) < .9 else [1, 0, 0]); Y = np.cross(n, X); a0 = R.uniform(0, 1); g = [math.cos(a0 + k * math.pi / 3) * X + math.sin(a0 + k * math.pi / 3) * Y for k in range(6)]; at = np.asarray(at, float)
    for k in range(6): u, w = g[k], g[(k + 1) % 6]; M.quad(mat, [at + u * r, at + w * r, at + w * r + n * h, at + u * r + n * h], [(uv0[0], uv0[1]), (uv0[0] + r * S, uv0[1]), (uv0[0] + r * S, uv0[1] + h * S), (uv0[0], uv0[1] + h * S)], unit(u + w))
    M.quad(mat, [at + u * r * .92 + n * h for u in g], [(uv0[0] + .02 + u @ X * r * S, uv0[1] + .02 + u @ Y * r * S) for u in g], n)
def column():
    M = Mesh(); W, F, G = "ShadowWood", "Iron", "Granite"; hx = .086
    block(M, G, (-.17, -.28, -.17), (.17, .10, .17), .016, (.22, .34)); block(M, F, (-.12, .10, -.12), (.12, .109, .12), .002, (.52, .61))
    for sx in (1, -1):
        x = sx * hx; block(M, F, (min(x, x + sx * .007), .109, -.055), (max(x, x + sx * .007), .43, .055), .0015, (.13 + .3 * (sx > 0), .27), bottom=True)
        for y in (.23, .37): bolt(M, F, (x + sx * .007, y, .0), (sx, 0, 0), uv0=(.71, .42))
    for sx, sz in ((.095, .095), (-.095, .095), (.095, -.095), (-.095, -.095)): bolt(M, F, (sx, .109, sz), (0, 1, 0), .011, .012, (.40, .18))
    bar(M, W, (0, .128, 0), (.004, 2.85, .003), (1, 0, 0), (0, 0, 1), hx, hx, .011, (.459, .627, .837, .317), (.05, .37, .62, .21), rings=6, wob=.0016, ends=(1, 0))
    # the head: a short timber under the beam, its lower ends cut off
    a, h, z = .225, .155, .080; y1 = 3.; y0 = y1 - h; c = .085; out = [(-a, y0 + c), (-a + c, y0), (a - c, y0), (a, y0 + c), (a, y1), (-a, y1)]; g = .008; v0 = .627
    for sz in (1, -1): M.quad(W, [(x, y, sz * z) for x, y in [(p[0] * (1 - g / a), p[1] + (g if p[1] < y1 else 0)) for p in out]], [(x * S + .33 + .3 * (sz > 0), (y - y0 - h / 2) * S + v0) for x, y in out], (0, 0, sz))
    for k in range(6):
        p, q = np.array(out[k]), np.array(out[(k + 1) % 6]); t = unit(q - p); n = np.array([t[1], -t[0]]); n = n if n @ ((p + q) / 2 - [0, y0 + h / 2]) > 0 else -n; l = np.linalg.norm(q - p); top = k == 4; end = k in (3, 5); hv = .1875 if end else .46; m = np.array([n[0], n[1], 0])
        M.quad(W, [(*p, z - g), (*q, z - g), (*q, -z + g), (*p, -z + g)], [(k * .125 + .02, hv - z * S), (k * .125 + .02 + l * S, hv - z * S), (k * .125 + .02 + l * S, hv + z * S), (k * .125 + .02, hv + z * S)], m)
        if not top:
            for sz in (1, -1):
                f = lambda w: (w[0] * (1 - g / a), w[1] + (g if w[1] < y1 else 0), sz * z); zf = np.array([0, 0, sz]); M.quad(W, [(*p, sz * (z - g)), (*q, sz * (z - g)), f(q), f(p)], [(.1, v0), (.1 + l * S, v0), (.1 + l * S, v0 + g * S), (.1, v0 + g * S)], [m, m, zf, zf])
    for sz in (1, -1):                                          # flat irons hold the head on the post
        zf = sz * hx; block(M, F, (-.028, 2.60, min(zf, zf + sz * .005)), (.028, 2.955, max(zf, zf + sz * .005)), .0012, (.83, .55 + .1 * sz), bottom=True)
        for y in (2.66, 2.90): bolt(M, F, (0, y, zf + sz * .005), (0, 0, sz), uv0=(.71, .22))
    return M, [W, F, G]
if __name__ == "__main__":
    M, order = column(); P, N, Q, T = M.out(order); d = OV + P_; os.makedirs(d, exist_ok=True); print(meshasset.write(U.ROOT + "/" + P_ + "KitColumn.asset", d + "KitColumn.asset", P, N, Q, T), "corners, triangles")
    g = {n: re.search(r"guid: (\w+)", open(U.ROOT + "/Assets/Art/Production/Materials/%s.mat.meta" % n, encoding="utf8").read()).group(1) for n in order}; t = open(U.ROOT + "/" + P_ + "KitColumn.prefab", encoding="utf8").read(); a = re.search(r"  m_Materials:\n((?:  - .*\n)+)", t); t = t[:a.start(1)] + "".join("  - {fileID: 2100000, guid: %s, type: 2}\n" % g[n] for n in order) + t[a.end(1):]; open(d + "KitColumn.prefab", "w", encoding="utf8", newline="\n").write(t)
