"""quick.py OUT [WxH] NAME[:TURN[:NEAR]]...   finished props with their sheets, no Blender, no graphics card, a few seconds each.
Upper row by day, lower row in a lamp at night. Shadows, normal maps, metal and roughness are there; bounced light is not. The overlay goes before the project, OLD:NAME takes the project's own sheets."""
import sys, math, os, glob, time, numpy as np, cv2
cv2.setNumThreads(2)
from rewood import *
unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-9); SS = 2; FINE = float(os.environ.get("DH_DETAIL", 0)); FINE_N = float(os.environ.get("DH_DETAIL_N", 1))
class Eye:
    def __init__(s, at, to, fov, w, h):
        s.at = np.asarray(at, float); s.f = unit(np.asarray(to, float) - s.at); s.r = unit(np.cross([0, 1, 0], s.f)); s.u = np.cross(s.f, s.r); s.w, s.h = w, h; s.fl = h / 2 / math.tan(math.radians(fov) / 2)
    def see(s, P): d = P - s.at; z = d @ s.f; return s.w / 2 + d @ s.r / np.maximum(z, 1e-6) * s.fl, s.h / 2 - d @ s.u / np.maximum(z, 1e-6) * s.fl, z
def raster(eye, P, cull=True):
    """nearest triangle of every pixel and where in it, seen in perspective"""
    X, Y, Z = eye.see(P); n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); ok = (Z > .03).all(1) & (X.max(1) > 0) & (Y.max(1) > 0) & (X.min(1) < eye.w) & (Y.min(1) < eye.h)
    if cull: ok &= ((P[:, 0] - eye.at) * n).sum(1) < 0
    depth = np.full((eye.h, eye.w), 1e9, np.float32); who = np.full((eye.h, eye.w), -1, np.int32); where = np.zeros((eye.h, eye.w, 2), np.float32); x0 = np.maximum(np.floor(X.min(1)), 0).astype(int); x1 = np.minimum(np.ceil(X.max(1)), eye.w - 1).astype(int); y0 = np.maximum(np.floor(Y.min(1)), 0).astype(int); y1 = np.minimum(np.ceil(Y.max(1)), eye.h - 1).astype(int)
    for i in np.nonzero(ok)[0]:
        (ax, bx, cx), (ay, by, cy), (za, zb, zc) = X[i], Y[i], Z[i]; ar = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax)
        if abs(ar) < 1e-9: continue
        gx = np.arange(x0[i], x1[i] + 1) + .5; gy = (np.arange(y0[i], y1[i] + 1) + .5)[:, None]; b = ((gx - ax) * (cy - ay) - (gy - ay) * (cx - ax)) / ar; c = ((bx - ax) * (gy - ay) - (by - ay) * (gx - ax)) / ar; a = 1 - b - c; m = (a >= 0) & (b >= 0) & (c >= 0)
        if not m.any(): continue
        iz = a / za + b / zb + c / zc; z = (1 / np.maximum(iz, 1e-9)).astype(np.float32); s = np.s_[y0[i]:y1[i] + 1, x0[i]:x1[i] + 1]; m &= z < depth[s]
        if m.any(): depth[s][m] = z[m]; who[s][m] = i; where[s][m] = np.stack([b / zb * z, c / zc * z], -1)[m]
    return depth, who, where
def lit(eye, light, P, depth, pos, bias):
    """1 where the light reaches: compared with what the light itself sees"""
    sx, sy, z = light.see(pos); s = np.zeros(len(z), np.float32); h, w = depth.shape
    for dx, dy in ((-.7, -.7), (.7, -.7), (-.7, .7), (.7, .7)): i, j = np.floor(sx + dx).astype(int), np.floor(sy + dy).astype(int); inn = (i >= 0) & (j >= 0) & (i < w) & (j < h); s += np.where(inn, depth[np.clip(j, 0, h - 1), np.clip(i, 0, w - 1)] > z - bias, True)
    return s / 4
def ggx(N, V, L, rough, f0):
    H = unit(V + L); nl, nv, nh, vh = (np.clip((a * b).sum(-1), 1e-3, 1) for a, b in ((N, L), (N, V), (N, H), (V, H))); a2 = np.maximum(rough, .06)[:] ** 4; d = a2 / (math.pi * (nh * nh * (a2 - 1) + 1) ** 2); k = (rough + 1) ** 2 / 8; g = 1 / ((nl * (1 - k) + k) * (nv * (1 - k) + k)); return (f0 + (1 - f0) * ((1 - vh) ** 5)[:, None]) * (d * g / 4 * nl)[:, None]
over = lambda a, b, m: a + (b - a) * np.asarray(m)[:, None]
def picture(name, turn, near, w, h):
    old = name.startswith("OLD:"); name = name.replace("OLD:", ""); base = name.split("_V0")[0]; v = "V0" + name.split("_V0")[1] if "_V0" in name else "V01"; F = A + "Atlas/" + base + "/" + base + "_" + v; F = next(f for f in (F + ".fbx", F + "_LOD0.fbx", *sorted(glob.glob(A + "Atlas/" + base + "/*.fbx"), key=lambda f: ("_LOD" in f, f))) if os.path.exists(f)); m = U.unity_mesh(F); t = m["t"]; P = np.asarray(m["v"], float)[m["vi"][t]]; UV = np.asarray(m["uv"], float)[t]; VN = unit(np.asarray(m["n"], float)[t])
    sheet = lambda k: read((NEW if not old and os.path.exists(NEW + name + "/" + name + k) else A + "Textures/") + name + "/" + name + k); c, n, q = sheet("_BaseColor.png")[..., :3], sheet("_Normal.png")[..., :3], sheet("_MetallicSmoothness.png"); fe = A + "Textures/" + name + "/" + name + "_Emission.png"; e = read(fe)[..., :3] if os.path.exists(fe) else np.zeros_like(c); e = e if e.shape == c.shape else np.zeros_like(c)
    N0 = c.shape[0]; pyr = [np.dstack([s2l(c), n, q[..., [0, 1, 3]], s2l(e)]).astype(np.float32)]
    while pyr[-1].shape[0] > 8: pyr.append(np.dstack([cv2.resize(pyr[-1][..., i:i + 3], None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA) for i in range(0, 12, 3)]))
    lo, hi = np.percentile(P.reshape(-1, 3), .2, 0), np.percentile(P.reshape(-1, 3), 99.8, 0); mid = (lo + hi) / 2; d = hi - lo; r = max(np.hypot(d[0], d[2]) * .62, d[1] * .78, .10); dist = r / math.tan(math.radians(19)) * 1.05 * near; y, p = math.radians(turn), math.radians(14); eye = Eye(mid + dist * np.array([math.sin(y) * math.cos(p), math.sin(p), -math.cos(y) * math.cos(p)]), mid, 38, w * SS, h * SS)
    ext = max(np.linalg.norm(d), .2) * 2.2; g = lo[1] - .001; G = np.array([[-ext, 0, -ext], [-ext, 0, ext], [ext, 0, ext], [ext, 0, -ext]]) + [mid[0], g, mid[2]]; ground = np.array([G[[0, 1, 2]], G[[0, 2, 3]]]); K = len(P); P = np.concatenate([P, ground]); UV = np.concatenate([UV, np.zeros((2, 3, 2))]); VN = np.concatenate([VN, np.tile([0., 1, 0], (2, 3, 1))])
    depth, who, where = raster(eye, P); s = who >= 0; i = who[s]; b = where[s]; b = np.c_[1 - b.sum(1), b]; pos = (P[i] * b[..., None]).sum(1); nr = unit((VN[i] * b[..., None]).sum(1)); uv = (UV[i] * b[..., None]).sum(1); z = depth[s]
    e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]; u1, u2 = UV[:, 1] - UV[:, 0], UV[:, 2] - UV[:, 0]; de = u1[:, 0] * u2[:, 1] - u1[:, 1] * u2[:, 0]; de = np.where(np.abs(de) < 1e-12, 1e-12, de); T = unit((e1 * u2[:, 1:] - e2 * u1[:, 1:]) / de[:, None])[i]; B = unit((e2 * u1[:, :1] - e1 * u2[:, :1]) / de[:, None])[i]; T = unit(T - nr * (T * nr).sum(1, keepdims=True)); B = unit(B - nr * (B * nr).sum(1, keepdims=True))
    dens = np.sqrt(np.abs(de) / np.maximum(np.linalg.norm(np.cross(e1, e2), axis=1), 1e-12)) * N0; lev = np.clip(np.round(np.log2(np.maximum(dens[i] * z / eye.fl, 1e-3)) - .3), 0, len(pyr) - 1).astype(int); tx = np.zeros((len(i), 12), np.float32)
    for l in np.unique(lev):
        k = np.nonzero(lev == l)[0]; S_ = pyr[l].shape[0]; mx = ((uv[k, 0] % 1) * S_ - .5).astype(np.float32); my = ((1 - uv[k, 1] % 1) * S_ - .5).astype(np.float32); pad = -len(k) % 1024; mx, my = (np.pad(a, (0, pad)).reshape(-1, 1024) for a in (mx, my))
        for j in range(0, 12, 3): tx[k, j:j + 3] = cv2.remap(pyr[l][..., j:j + 3], mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE).reshape(-1, 3)[:len(k)]
    if FINE:                                                   # the detail inputs of URP Lit: the same tile over every prop, as large on each of them
        de_ = np.sqrt(np.abs(de) / np.maximum(np.linalg.norm(np.cross(e1, e2), axis=1), 1e-12)); wa = np.linalg.norm(np.cross(e1, e2), axis=1)[:K]; o_ = np.argsort(de_[:K]); mid_ = de_[:K][o_][np.searchsorted(np.cumsum(wa[o_]), wa.sum() / 2)]; rep_ = max(1, round(1 / mid_ / FINE, 1)); dt = [np.dstack([cv2.imdecode(np.fromfile("../tex/detail_%s.png" % k, np.uint8), 1)[..., ::-1] / 255. for k in ("albedo", "normal")]).astype(np.float32)]
        while dt[-1].shape[0] > 8: dt.append(np.dstack([cv2.resize(dt[-1][..., i:i + 3], None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA) for i in (0, 3)]))
        ld_ = np.clip(np.round(np.log2(np.maximum(de_[i] * rep_ * 1024 * z / eye.fl, 1e-3)) - .3), 0, len(dt) - 1).astype(int); fd = np.zeros((len(i), 6), np.float32)
        for l in np.unique(ld_):
            k = np.nonzero(ld_ == l)[0]; S_ = dt[l].shape[0]; fd[k] = dt[l][(((1 - uv[k, 1]) * rep_ % 1) * S_).astype(int) % S_, ((uv[k, 0] * rep_ % 1) * S_).astype(int) % S_]
        fd[i >= K] = (.5, .5, .5, .5, .5, 1); print("    tile repeats %.1f times over the sheet" % rep_)
    al = tx[:, :3]; nm = tx[:, 3:6] * 2 - 1; me, oc, sm = tx[:, 6], tx[:, 7], tx[:, 8]; em = tx[:, 9:]; fl_ = i >= K; al[fl_] = (.085, .072, .050); nm[fl_] = (0, 0, 1); me[fl_] = 0; oc[fl_] = 1; sm[fl_] = .1; em[fl_] = 0; 
    if FINE: al = al * 2 * fd[:, :3]; q_ = fd[:, 3:] * 2 - 1; nm = unit(np.c_[nm[:, :2] + q_[:, :2] * FINE_N, nm[:, 2] * q_[:, 2]])
    Nn = unit(T * nm[:, :1] + B * nm[:, 1:2] + nr * np.maximum(nm[:, 2:], .05)); Nn[fl_] = (0, 1, 0); V = unit(eye.at - pos); ro = 1 - sm; f0 = over(np.full_like(al, .04), al, me); di = al * (1 - me)[:, None]; R_ = 2 * (Nn * V).sum(1, keepdims=True) * Nn - V; out = []
    for night in (0, 1):
        if night: k = dist * .62; a = y + .75; Lp = Eye(mid + k * np.array([math.sin(a), .55, -math.cos(a)]), mid, 100, 1024, 1024); col = np.array([1., .60, .28]) * .95 * k * k * 3.4; sky, hor, gr = np.array([.010, .014, .024]), np.array([.012, .016, .026]), np.array([.006, .006, .006]); ev = 1.15
        else: Lp = Eye(mid + 30 * unit(-eye.r * .75 + np.array([0, 1.05, 0]) - eye.f * .55), mid, math.degrees(2 * math.atan(ext * .8 / 30)), 1024, 1024); col = np.array([1., .93, .80]) * 3.6 * 900; sky, hor, gr = np.array([.34, .44, .62]), np.array([.62, .66, .70]), np.array([.13, .105, .07]); ev = .62
        dl = Lp.at - pos; d2 = (dl * dl).sum(1); L = dl / np.sqrt(d2)[:, None]; ld = raster(Lp, P, False)[0]; sh = lit(eye, Lp, P, ld, pos + nr * .004, .012 if night else .03 + ext * .004) * ((nr * L).sum(1) > 0); E = col * (sh / d2)[:, None]; nl = np.clip((Nn * L).sum(1), 0, 1)
        hem = lambda q: np.where((q > 0)[:, None], over(np.tile(hor, (len(q), 1)), np.tile(sky, (len(q), 1)), np.clip(q, 0, 1) ** .5), over(np.tile(hor, (len(q), 1)), np.tile(gr, (len(q), 1)), np.clip(-q * 3, 0, 1))); env = over(hem(R_[:, 1]), hem(Nn[:, 1]), ro); fr = f0 + np.maximum(sm[:, None] - f0, 0) * ((1 - np.clip((Nn * V).sum(1), 0, 1)) ** 5)[:, None]
        c_ = di / math.pi * nl[:, None] * E + ggx(Nn, V, L, ro, f0) * E + di * hem(Nn[:, 1]) * .8 * oc[:, None] + env * fr * (1 - .5 * ro[:, None]) * oc[:, None] + em * (1.6 if night else 1.); im = np.zeros((eye.h, eye.w, 3), np.float32) + (np.array([.012, .017, .030]) if night else np.array([.50, .56, .62])); im[s] = c_; im = im * ev; im = np.clip(im * (2.51 * im + .03) / (im * (2.43 * im + .59) + .14), 0, 1); out.append(cv2.resize(l2s(im).astype(np.float32), (w, h), interpolation=cv2.INTER_AREA))
    return out
if __name__ == "__main__":
    a = sys.argv[1:]; out = a.pop(0); w, h = (int(q) for q in a.pop(0).split("x")) if "x" in a[0] and a[0][0].isdigit() else (480, 300); cols = []
    for q in a:
        o = "OLD:" if q.startswith("OLD:") else ""; n, *k = q.replace("OLD:", "").split(":"); T0 = time.time(); cols.append(picture(o + n, float(k[0]) if k else 28., float(k[1]) if len(k) > 1 else 1., w, h)); print("%-34s %.0f s" % (q, time.time() - T0), flush=True)
        for j in (0, 1): cv2.putText(cols[-1][j], q, (6, 16), cv2.FONT_HERSHEY_SIMPLEX, .42, (1, 1, 1) if j else (.05, .05, .05), 1, cv2.LINE_AA)
    n = min(len(cols), 5); z = np.zeros((h, w, 3), np.float32); rows = []
    for b in range(0, len(cols), n): g = cols[b:b + n]; [rows.append(np.hstack([c[j] for c in g] + [z] * (n - len(g)))) for j in (0, 1)]
    cv2.imencode(".jpg", (np.vstack(rows)[..., ::-1] * 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 88])[1].tofile("../look/" + out + ".jpg"); print("wrote", out)
