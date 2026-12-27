# rewood.py [NAME...]
#   real wood for finished props: same meshes, same UVs, same file names. Only what the old map showed as
# painted stripes is rewritten; the shading, dirt and tone of the old map stay. "info" as first word prints the charts
# only.
from wood import *
import sys, glob
import dh_unity as U
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components as cc
from scipy.ndimage import distance_transform_edt as edt
A = paths.PRODUCTION
NEW = paths.NEW + "Textures/"
PROPS = ("DH_TRESTLE_TABLE", "DH_WOODEN_CABINET", "DH_WOODEN_CRATE", "DH_WOODEN_CRATE_V02", "DH_SPINDLE_CHAIR",
    "DH_SPINDLE_CHAIR_V02", "DH_REPAIR_BENCH", "DH_BUNK", "DH_SUPPLY_RACK", "DH_TOOL_BOARD", "DH_MAP_BOARD")
q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)

def write(p, a):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    cv2.imencode(".png", a, [cv2.IMWRITE_PNG_COMPRESSION, 9])[1].tofile(p)
# tone: how much of the old hue stays; polish: roughness of the big flat faces; cloth: colours for the soft parts of
# the bunk
OPT = {"DH_TRESTLE_TABLE": dict(polish=.56), "DH_BUNK": dict(polish=.62, cloth=True), "DH_BUNK_V02": dict(polish=.62, cloth=True),
    "DH_MAP_BOARD": dict(least=.24), "DH_MAP_BOARD_V02": dict(least=.24)}

def label(a, b, n): return cc(coo_matrix((np.ones(len(a)), (a, b)), (n, n)), directed=False)[1]

def charts(f, N):
    m = U.unity_mesh(f)
    v, vi, t, uv = m["v"], m["vi"], m["t"], m["uv"]
    c = vi[t]
    q = uv[t]
    k = np.unique(np.round(v * 2e4).astype(int), axis=0, return_inverse=True)[1].ravel()
    piece = label(np.r_[k[c[:, 0]], k[c[:, 1]]], np.r_[k[c[:, 1]], k[c[:, 2]]], k.max() + 1)[k[c[:, 0]]]
    key = np.c_[k[c].ravel(), np.round(q.reshape(-1, 2) * 16384).astype(int)]
    w = np.unique(key, axis=0, return_inverse=True)[1].ravel().reshape(-1, 3)
    ch = label(np.r_[w[:, 0], w[:, 1]], np.r_[w[:, 1], w[:, 2]], w.max() + 1)[w[:, 0]]
    P = v[c]
    X = np.stack([q[..., 0] % 1 * N if q.min() < 0 or q.max() > 1.0001 else q[..., 0] * N, (1 - q[..., 1]) * N], -1)
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    a = np.linalg.norm(n, axis=1) / 2
    o = []
    ax = {}
    for p in np.unique(piece):
        s = piece == p
        pts = P[s].reshape(-1, 3)
        wt = np.repeat(a[s], 3) + 1e-9
        mu = np.average(pts, axis=0, weights=wt)
        C = np.cov((pts - mu).T, aweights=wt)
        e, E = np.linalg.eigh(C)
        g = np.array([np.ptp(pts @ E[:, i]) for i in range(3)])
        i = int(np.argmax(g))
        ax[p] = (E[:, i], np.sort(g)[-1] / max(np.sort(g)[-2], 1e-6), g[i])
    for h in np.unique(ch):
        s = ch == h
        ua = np.abs((X[s, 1, 0] - X[s, 0, 0]) * (X[s, 2, 1] - X[s, 0, 1]) - (X[s, 1, 1] - X[s, 0, 1])
            * (X[s, 2, 0] - X[s, 0, 0])).sum() / 2
        ar = a[s].sum()
        if ua < 2 or ar < 1e-8: continue
        p = piece[s][0]
        L, el, ln = ax[p]
        nn = n[s].sum(0) / max(np.linalg.norm(n[s].sum(0)), 1e-9)
        flat = np.linalg.norm(n[s].sum(0)) / 2 / ar
        o.append(dict(X=X[s], P=P[s], piece=(os.path.basename(f), int(p)), D=math.sqrt(ua / ar), L=L, el=el, ln=ln, n=nn,
            flat=flat, w=a[s]))
    return o

def orient(l, mask):
    """direction of the old stripes and how clear it is"""
    gx, gy = cv2.Sobel(l, cv2.CV_32F, 1, 0), cv2.Sobel(l, cv2.CV_32F, 0, 1)
    m = cv2.erode(mask.astype(np.uint8), np.ones((5, 5))) > 0
    m = m if m.sum() > 30 else mask
    a, b, c = (gx[m] ** 2).sum(), (gx[m] * gy[m]).sum(), (gy[m] ** 2).sum()
    t = .5 * math.atan2(2 * b, a - c)
    return np.array([-math.sin(t), math.cos(t)]), math.hypot(a - c, 2 * b) / max(a + c, 1e-9)

def run(name, info=False):
    opt = OPT.get(name, {})
    base = name.split("_V0")[0]
    v = "V0" + name.split("_V0")[1] if "_V0" in name else "V01"
    was = lambda k: read(paths.before("Assets/Art/Production/Textures/%s/%s_%s.png" % (name, name, k)))
    c0, n0, m0, o0 = was("BaseColor"), was("Normal"), was("MetallicSmoothness"), was("Occlusion")
    o0 = o0 if o0.ndim == 2 else o0[..., 0]
    N = c0.shape[0]
    old = s2l(c0[..., :3])
    l0 = lum(old)
    C = [c for f in sorted(glob.glob(A + "Atlas/" + base + "/" + base + "_" + v + "*.fbx")) for c in charts(f, N)]
    R = np.random.default_rng(sum(map(ord, name)))
    ids = np.zeros((N, N), np.int32)
    for i, c in enumerate(C):
        for q in c["X"]:
            cv2.fillConvexPoly(ids, np.round(q * 16).astype(np.int32), i + 1, cv2.LINE_8, 4)
    dist, (iy, ix) = edt(ids == 0, return_indices=True)
    wide = np.where(dist < 14, ids[iy, ix], 0)
    dd = np.array([c["D"] for c in C])
    wa = np.array([c["w"].sum() * c["D"] ** 2 for c in C])
    od = np.argsort(dd)
    ppm = float(dd[od][np.searchsorted(np.cumsum(wa[od]), wa.sum() * .6)])
    ppm = max(ppm, 300)
    print(name, N, "charts", len(C), "px/m", round(ppm))
    B = Boards(max(ppm, 300), ["old_planks_02", "weathered_brown_planks", "weathered_planks",
        "brown_planks_03"]) if not info else None
    col, nor, met, smo = old.copy(), n0[..., :3] * 2 - 1, m0[..., 0].copy(), m0[..., 3].copy()
    bag = {}
    done = 0
    F = None
    boxes = cv2.connectedComponents((wide > 0).astype(np.uint8))[0]
    from scipy.ndimage import find_objects
    box = find_objects(wide, len(C))
    for i, c in enumerate(C):
        b = box[i]
        if b is None: continue
        m = ids[b] == i + 1
        w = wide[b] == i + 1
        if m.sum() < 6: m = w
        mean = old[b][m].mean(0)
        me, sm = np.median(met[b][m]), np.median(m0[b][m][..., 3]) if m0[b][m].ndim > 1 else 0
        rb = mean[0] / max(mean[2], 1e-4)
        lu = lum(mean)
        c["kind"] = "wood" if me < .3 and rb > 2.4 and mean[0] > mean[1] * 1.08 > mean[2] and lu > .006 and sm >= opt.get("least",
            .2) else "cloth" if me < .3 and rb > 1.4 and sm < .3 and opt.get("cloth") else "-"
        if info:
            print("%-10s %4dx%-4d D %4.0f el %5.1f sm %.2f me %.2f rb %.2f rgb %s piece %s" % (c["kind"], m.shape[1], m.shape[0],
                c["D"], c["el"], sm, me, rb, (l2s(mean) * 255).round().astype(int), c["piece"])) if m.sum() > 2500 else None
            continue
        if c["kind"] == "-": continue
        yy, xx = np.mgrid[b[0].start:b[0].stop, b[1].start:b[1].stop].astype(np.float32)
        x = c["X"].reshape(-1, 2)
        y = c["P"].reshape(-1, 3) @ c["L"]
        ww = np.sqrt(np.repeat(c["w"], 3))
        M = np.c_[x, np.ones(len(x))] * ww[:, None]
        g = np.linalg.lstsq(M, y * ww, rcond=None)[0]
        st = np.hypot(g[0], g[1]) * c["D"]
        end = False
        if c["el"] > 1.25 and st > .55:
            gd = g[:2] / np.hypot(*g[:2])
            s0 = g[2]
            sc = 1 / np.hypot(*g[:2])
        else:
            gd, co = orient(blur(l0[b], 1.5), m)
            sc = c["D"]
            s0 = 0
            end = c["el"] > 1.25 and st < .3 and abs(c["n"] @ c["L"]) > .8
        for a in ((1, 0), (0, 1), (-1, 0), (0, -1)):
            if gd @ np.array(a) > .995: gd = np.array(a, float)
        pd = np.array([-gd[1], gd[0]])
        px = np.stack([xx, yy], -1) + .5
        S = (px @ gd + s0 * sc) * (ppm / sc)
        T = px @ pd * (ppm / c["D"])
        T0, T1 = T[m].min(), T[m].max()
        need = T1 - T0
        big_face = c["flat"] > .97 and need > .1 * ppm
        if c["kind"] == "cloth":
            h1, w1 = m.shape
            k3 = c["D"] / 311
            sd = i * 17
            wool = rb > 1.9
            r1 = noise(h1, w1, 150 * k3, sd, 4)
            r2 = noise(h1, w1, 46 * k3, sd + 1, 3, 2.2, .8)
            r3 = noise(h1, w1, 60 * k3, sd + 2, 3, .7, 1.8)
            fold = (1 - np.abs(r2 * 2 - 1)) ** 3 * 1.2 + (1 - np.abs(r3 * 2 - 1)) ** 4 + r1 * 1.4
            fuzz = noise(h1, w1, 2.6, sd + 3, 2)
            weave = noise(h1, w1, 2.2, sd + 4, 1, 4, .6)
            H_ = fold * (3.4 if wool else 4.6) * k3 + (fuzz * .5 if wool else weave * .3)
            nn = slope(blur(H_.astype(np.float32), .5), 1.)
            f = blur((l0[b] * m).astype(np.float32), 5.) / np.maximum(blur(m.astype(np.float32), 5.), 1e-3) / max(lu, 1e-5)
            f = np.clip(f, .4, 1.25)[..., None]
            ao = np.clip(o0[b], 0, 1)
            stain = smooth(level(noise(h1, w1, 120 * k3, sd + 6, 4), .56, .74))
            if wool:
                t_ = np.array([.040, .034, .029], np.float32) * (1 + .5 * (r1 - .5) + .5 * (fuzz - .5))[..., None]
            else:
                t_ = np.array([.36, .33, .27], np.float32) * (1 + .22 * (r1 - .5) + .1 * (weave - .5))[...,
                    None] * lerp(np.ones((h1, w1, 3), np.float32), np.ones((h1, w1, 3), np.float32)
                    * np.array([.72, .58, .36], np.float32), stain * .5)
                ln = np.abs(((np.mgrid[0:h1, 0:w1][1 if h1 > w1 else 0] / k3) % 17) - 8.5)
                t_ = lerp(t_, t_ * np.array([.42, .47, .58], np.float32), smooth(level(1.9 - ln, 0, 1.)) * .75)
            out = t_ * f * (.5 + .5 * ao)[..., None]
            for k2, a in ((col, out), (nor, nn), (smo, np.full((h1, w1), .1, np.float32) + .06 * fuzz),
                    (met, np.zeros((h1, w1), np.float32))):
                k2[b][w] = a[w].astype(np.float32)
            done += 1
            continue
        if end:
            e = endgrain(int(max(need, np.ptp(S[m])) + 60), ppm, int(R.integers(1e6)), np.ones(3))
            X1, Y1 = S - S[m].min() + 20, T - T0 + 20
            D = e
        else:
            pc = c["piece"]
            if pc not in bag:
                bag[pc] = (int(R.integers(len(B.list))), int(R.integers(0, 4000)), R.uniform(-.13, .13), R.uniform(0, 1))
            k, off, dt, wm = bag[pc]
            n_, y_, h_ = B.list[k]
            e_ = int(.011 * ppm)
            # look for a wider board, else lay several without grooves
            if need > h_ - 2 * e_:
                fit_ = [j for j, q in enumerate(B.list) if q[2] - 2 * e_ >= need]
                if fit_:
                    k = fit_[int(R.integers(len(fit_)))]
                    n_, y_, h_ = B.list[k]
            if need <= h_ - 2 * e_:
                D = B.d[n_]
                Y1 = T - T0 + y_ + e_ + R.uniform(0, h_ - 2 * e_ - need)
                X1 = S + off
            else:
                if F is None:
                    F = field(B, 2048, int(max(1.0 * ppm, 900)), 5, np.array([.2, .2, .2]), vary=.05, warm=0, rough=(.66, 1.))[0]
                D = F
                Y1 = T - T0 + R.uniform(0, max(1, F["col"].shape[0] - need - 2))
                X1 = S + off
            if gd[0] in (0, 1, -1):
                X1 = np.round(X1 - .5)
                Y1 = np.round(Y1 - .5) if abs(ppm / c["D"] - 1) < .02 else Y1
        H, W = D["col"].shape[:2]
        G = {k2: cv2.remap(D[k2], (X1 % W).astype(np.float32), (Y1 % H).astype(np.float32), cv2.INTER_LINEAR,
            borderMode=cv2.BORDER_WRAP) for k2 in ("col", "nor", "rough", "ao")}
        # tone and soft shading of the old map, without its stripes
        g_ = lu * .75 * np.array([1.05, 1., .93]) / 1.
        tone = mean * .72 + g_ * .28 / .75
        ex = {} if end else None
        dt = 0 if end else dt
        wm = 0 if end else wm
        q = G["col"]
        ql = lum(q)
        lo = blur(ql * w, 60) / np.maximum(blur(w.astype(np.float32), 60), 1e-3)
        q = q / np.maximum(lo, 1e-4)[..., None] ** .6
        ql = lum(q)
        top = np.median(ql[m]) * 1.5
        q = q * np.where(ql > top, (top + (ql - top) * .25) / np.maximum(ql, 1e-4), 1)[..., None]
        z = q / np.maximum(lum(q)[m].mean(), 1e-5)
        hue = z / np.maximum(lum(z)[..., None], 1e-4)
        hue = hue / hue[m].mean(0)
        z = lum(z)[..., None] * (1 + (hue - 1) * .4)
        r_ = 22.
        f = blur((l0[b] * m).astype(np.float32), r_) / np.maximum(blur(m.astype(np.float32), r_), 1e-3) / max(lu, 1e-5)
        f = np.clip(f, .55, 1.3)[..., None] ** .8
        ao = np.clip(o0[b], 0, 1)
        out = tone * (1 + dt) * np.array([1 + .06 * wm, 1, 1 - .10 * wm]) * z * f * (.66 + .34 * smooth(np.clip(ao, 0, 1)))[...,
            None]
        rg = opt.get("polish", .64) if big_face else .68
        rg = np.clip(rg + (G["rough"] - G["rough"][m].mean()) * 1.1, .38, .92)
        nn = G["nor"]
        vx, vy = nn[..., 0], -nn[..., 1]
        ax_, ay_ = vx * gd[0] + vy * pd[0], vx * gd[1] + vy * pd[1]
        nn = np.stack([ax_, -ay_, nn[..., 2]], -1)
        # worn edges: every rim of a flat face is an edge of the board
        if c["flat"] > .97 and min(m.shape) > 8:
            e = edt(np.pad(m, 1))[1:-1, 1:-1].astype(np.float32)
            k3 = ppm / 620
            nz = noise(*m.shape, 34, i + 7, 3)
            fz = noise(*m.shape, 5, i + 9, 2)
            sm_ = min(1, min(m.shape) / (60 * k3))
            wr = smooth(level((.4 + 7.5 * smooth(level(nz, .46, .84)) + 2. * (fz - .5)) * k3 * sm_ - e, 0, 2.2 * k3))
            out = lerp(out, out * 1.4 + .008, wr * .55)
            rg = rg + .05 * wr
            hgt = -np.exp(-e / (1.5 * k3)) * 1.25 * k3 - wr * .5
            nn = add_normal(nn, slope(blur(hgt.astype(np.float32), .6), 1.), 1.)
        for k2, a in ((col, out), (nor, nn), (smo, 1 - rg), (met, np.zeros_like(rg))):
            k2[b][w] = a[w].astype(np.float32)
        done += 1
    if info: return
    nor /= np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6)
    P = NEW + name + "/" + name
    al = [c0[..., 3:]] if c0.shape[2] == 4 else []
    write(P + "_BaseColor.png", q8(np.dstack([l2s(np.clip(col, 0, 1))[..., ::-1]] + al)))
    write(P + "_Normal.png", q8(np.dstack([(nor * .5 + .5)[..., ::-1]] + ([n0[..., 3:]] if n0.shape[2] == 4 else []))))
    write(P + "_MetallicSmoothness.png", q8(np.dstack([m0[..., 2], m0[..., 1], met, smo])))
    print(name, "charts of wood", done, "mean", (l2s(old[ids > 0].mean(0)) * 255).round(), "->",
        (l2s(np.clip(col[ids > 0], 0, 1).mean(0)) * 255).round())
    show("../look/r_" + name + ".jpg", cv2.resize(np.hstack([old, col]).astype(np.float32), (2048, 1024),
        interpolation=cv2.INTER_AREA))
if __name__ == "__main__":
    a = sys.argv[1:] or PROPS
    inf = a[0] == "info"
    for n in a[inf:]: run(n, inf)
