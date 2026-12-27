"""tarp.py NAME...   canvas that has been outside for years: folds of a real simulated cloth (bl_cloth.py: tentA, tentB), sewn seams, a patch, eyelets, sun, tide marks, mildew, mud at the hem.
Runs after remetal.py: ropes, poles and pegs stay as that left them. Same meshes, same UVs."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
from place import *
from scipy.interpolate import griddata
from remetal import CANVAS
# cloth: colour where it is new and where the sun has been at it; find: which texels of the old sheet are canvas
TENT = ((CANVAS, (90, 85, 65)), (CANVAS, (116, 110, 89)), ("rope", (150, 140, 112)), ("bark", (63, 54, 45)), ("bark", (87, 75, 62)), ("steel", (82, 90, 92)), ("steel", (100, 106, 108)))
STACK = ((CANVAS, (172, 166, 140)), (CANVAS, (157, 150, 126)), ("inside", (103, 101, 77)), ("inside", (88, 86, 65)), ("bag", (150, 136, 100)), ("bag", (164, 148, 108)), ("rope", (109, 99, 75)), ("steel", (104, 109, 111)))
JOBS = {
    "DH_TARP_TENT": dict(find=TENT, new=(110, 104, 80), sun=(154, 147, 121), sim="tentA", side="tent", seam=.88, seed=1),
    "DH_TARP_TENT_V02": dict(find=TENT, new=(204, 124, 70), sun=(228, 186, 146), sim="tentA", side="tent", seam=.88, seed=2, fade=1.25),
    "DH_TARP_STACK": dict(find=STACK, new=(146, 138, 112), sun=(180, 172, 146), sim="tentB", side="stack", seam=.60, seed=3),
    "DH_TARP_STACK_V02": dict(find=STACK, new=(96, 112, 118), sun=(150, 160, 158), sim="tentB", side="stack", seam=.60, seed=4),
    "DH_TRAILER": dict(find=((CANVAS, (104, 100, 76)), (CANVAS, (82, 79, 64)), ("cloth", (150, 141, 118)), ("green", (89, 102, 85)), ("grey", (64, 67, 63)), ("rust", (105, 78, 60)), ("rust", (82, 65, 55)), ("rubber", (27, 28, 28)), ("steel", (95, 97, 96))), new=(104, 98, 74), sun=(142, 135, 108), sim="tentB", side="cover", seam=.9, seed=5, need={CANVAS: .95}),
}
@functools.lru_cache(4)
def folds(sim):
    """height in metres over the taut cloth on a grid of 5 mm, larger waves taken out: the mesh is flat and stays so"""
    z = np.load((DH_WORK + "/work/cabin/scene/cloth_%s.npz") % sim); v = z["v"]; W, H = (2.64, 1.75) if sim == "tentA" else (1.15, .95); X, Y = np.meshgrid(np.arange(-W / 2, W / 2, .005), np.arange(0, H, .005)); h = griddata(v[:, :2], -v[:, 2], (X, Y), method="linear"); q = griddata(v[:, :2], -v[:, 2], (X, Y), method="nearest"); h = np.where(np.isfinite(h), h, q).astype(np.float32); s = 34 if sim == "tentA" else 26
    big = blur(cv2.copyMakeBorder(h, 200, 200, 200, 200, cv2.BORDER_REFLECT), s)[200:-200, 200:-200]; h = h - big; print("folds of", sim, "up to %.1f mm, half of it within %.1f mm" % (np.abs(h).max() * 1000, np.percentile(np.abs(h), 50) * 1000)); return blur(h, .8), W, H
def pick(F, fx, fy):
    """values of a grid at a list of places (remap takes no row longer than 32767)"""
    n = len(fx); k = -n % 1024; q = lambda v: np.pad(np.asarray(v, np.float32), (0, k)).reshape(-1, 1024); return cv2.remap(F, q(fx), q(fy), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE).ravel()[:n]
def paint(name):
    J = JOBS[name]; P = Place(name); d = kept(name); O = NEW + name + "/" + name
    b = {k: read(d + name + k) for k in SHEETS}; bc, bn, bm = s2l(b["_BaseColor.png"][..., :3]), b["_Normal.png"][..., :3] * 2 - 1, b["_MetallicSmoothness.png"]; G = P.kinds(J["find"], J.get("need")); N = P.N; print("   ", {k: "%.1f %%" % (100 * v[P.on].mean()) for k, v in G.items()}); tarp = G[CANVAS] | G.get("inside", np.zeros((N, N), bool)); R = np.random.default_rng(J["seed"]); side = J["side"]
    # light: cloth lets some through, the old sheet has black holes under it. Things below a cover get their share as well
    mean = np.array([1.] + [float(P.o0[P.ids == i + 1].mean()) if (P.ids == i + 1).any() else 1. for i in range(len(P.C))])[P.wide]; occ = np.clip(P.o0, 0, 1).copy()
    J_lift = lambda a, k: k + (1 - k) * a
    occ = np.where(tarp & (side == "cover"), J_lift(occ, .66), np.where(mean < .30, J_lift(occ, dict(tent=.50, cover=.32, stack=.12)[side]), occ)).astype(np.float32); P.o0 = occ
    # coordinates of the cloth: a along it, b down from its upper edge (metres)
    a, b_ = np.zeros((N, N), np.float32), np.zeros((N, N), np.float32); out = np.ones((N, N), bool); flat = np.zeros((N, N), np.float32); hgt = np.zeros((N, N), np.float32); F, W, H = folds(J["sim"]); top = P.hi[1]; slim = np.zeros((N, N), bool)
    for i, c in enumerate(P.C):
        w = (P.wide == i + 1) & tarp
        if not w.any(): continue
        if min(np.ptp(c["X"].reshape(-1, 2), axis=0)) < 26: slim |= w
        n = c["n"]; p = c["P"].reshape(-1, 3); lo, hi = p.min(0), p.max(0)
        if side == "tent":
            sl = math.hypot(*(np.abs(n[[1, 2]]))) or 1; o = n[1] > 0 if abs(n[0]) < .6 else n[0] * p[:, 0].mean() > 0; k = np.hypot(n[1], n[2]); lean = max(abs(n[2]) / max(k, 1e-6), .35); aa = P.x[w] if abs(n[0]) < .6 else P.z[w]; bb = (top - P.y[w]) / (lean if abs(n[0]) < .6 else 1); L = 1.9; u, v = aa / 2.64 * (1 if o else 1) + .5, 1 - bb / L; out[w] = o
        else:
            o = side == "cover" or (n * (p.mean(0) - (P.lo + P.hi) / 2 * [1, .9, 1])).sum() > 0; out[w] = o      # the cover has one side only, it is seen from without as well
            if abs(n[1]) > .7: aa, bb = P.x[w], P.z[w]; u, v = (aa - lo[0]) / max(hi[0] - lo[0], .1), (bb - lo[2]) / max(hi[2] - lo[2], .1); flat[w] = 1
            elif abs(n[2]) >= abs(n[0]): aa, bb = P.x[w], top - P.y[w]; u, v = (aa - lo[0]) / max(hi[0] - lo[0], .1), (P.y[w] - lo[1]) / max(hi[1] - lo[1], .1)
            else: aa, bb = P.z[w] + 3, top - P.y[w]; u, v = (P.z[w] - lo[2]) / max(hi[2] - lo[2], .1), (P.y[w] - lo[1]) / max(hi[1] - lo[1], .1)
            if i % 2: u = 1 - u
        a[w], b_[w] = aa, bb; gh = pick(F, np.clip(u, 0, 1) * (F.shape[1] - 1), np.clip(v, 0, 1) * (F.shape[0] - 1)); hgt[w] = gh * (1 if o else -1) * (.9 if side == "tent" else 1.1)
    n2 = lambda w, s, o=4, t=1.: P.n2(a, b_, w, s + 10 * J["seed"], o, t); big, mid, sml, fine = n2(.55, 1), n2(.13, 2), n2(.035, 3), n2(.012, 4, 3); rain = n2(.020, 5, 3, 16.); y = P.y; sg = np.where(out, 1., -1.)
    # the cloth remembers how it lay folded: sharp straight creases, broken here and there
    cr = np.zeros((N, N), np.float32)
    for k, (co, st, of) in enumerate(((a, .53, .21), (b_, .47, .30))): dd = np.abs((co + of + .010 * (mid - .5)) % st - st / 2); up_ = np.where(np.floor((co + of) / st) % 2 > 0, 1, -1); cr += up_ * np.exp(-(dd / .006) ** 2) * S(n2(.30, 7 + k, 3), .30, .62)
    hgt = hgt + sg * cr * .0011 + sg * (n2(.060, 9, 4, 1.) - .5) * .0040 * S(big + .5 * mid, .55, 1.1) + (sml - .5) * .0005
    # seams: two cloths laid over each other, two rows of thread, puckered
    sd = np.abs((a + 40 * J["seam"]) % J["seam"] - J["seam"] / 2) if side != "stack" else np.abs((a + .11 + 40 * J["seam"]) % J["seam"] - J["seam"] / 2); on = tarp & (flat < 2); lap = S(.015 - sd, -.0015, .0015) * on; row = np.minimum(np.abs(sd - .0035), np.abs(sd - .0125)); st = S(.0021 - row, -.0012, .0012) * on; gap = (((b_ + .003 * fine) / .011) % 1 < .62); puck = np.exp(-(sd / .030) ** 2) * (n2(.026, 12, 2, .45) - .5) * .0032; hgt = hgt + .0009 * lap * sg - .0007 * st + puck * on
    # the patch
    px, pb = J.get("patch", (float(a[on & out].mean()) + (.36 if side == "tent" else -.18), float(np.median(b_[on & out])) + (.25 if side == "tent" else .02))); du, dv = np.abs(a - px - .06 * (b_ - pb)), np.abs(b_ - pb + .05 * (a - px)); pw, ph = .115, .085; inp = np.maximum(du - pw, dv - ph); here = on & out & (P.nz <= 0 if side == "tent" else True); pt = S(-inp, -.0015, .0015) * here; pst = S(.0020 - np.abs(inp + .010), -.0012, .0012) * here * (((a + b_) / .012) % 1 < .6); hgt = hgt + .0011 * pt
    # --- colour -----------------------------------------------------------------------------------------
    one = lambda c: np.ones((N, N, 3), np.float32) * s2l(np.array(c, np.float32) / 255); high = np.clip(1 - b_ / (1.9 if side == "tent" else .9), 0, 1); bleach = np.clip((.18 + .55 * high + .75 * (big - .5) + .35 * (mid - .5) + .30 * flat) * out + .04, 0, .95); ridge = np.clip(hgt * sg * 1000 / 7, -1, 1); bleach = np.clip((bleach + .22 * ridge * out) * J.get("fade", 1), 0, 1)
    t = P.take("rough_linen", .30, a, b_); l = lum(t["col"]); weave = np.clip(l / np.maximum(blur(l, 12), 1e-3), .6, 1.5); col = K(lerp(one(J["new"]), one(J["sun"]), bleach), (.90 + .14 * big + .10 * mid) * weave ** .8); col = lerp(col, K(col, .72), S(-ridge, .25, 1.) * .45); col = lerp(col, K(col, 1.) * np.array([.94, .98, 1.06], np.float32), .5 * bleach)
    col = lerp(col, K(col, .70), lap * .30); shade = np.exp(-np.maximum(sd - .015, 0) / .010) * (sd > .015) * on; col = K(col, 1 - .20 * shade); thread = K(lerp(one(J["sun"]), one((176, 164, 134)), .6), .75 + .4 * fine); col = lerp(col, thread, st * gap * .75); col = lerp(col, K(one(J["sun"]) * np.array([1.04, .98, .86], np.float32), .92 + .2 * sml), pt * .85); col = K(col, 1 - .35 * np.exp(-np.maximum(inp, 0) / .006) * (inp > 0) * here); col = lerp(col, thread * .9, pst * .8)
    # water: every shower leaves the rim of its puddle, darkest at the edge
    tide = np.zeros((N, N), np.float32)
    for k, (w, th) in enumerate(((.62, .60), (.34, .64), (.80, .66))): q = n2(w, 20 + k, 5) + .10 * (1 - high) * (1 - flat); ed = q - th; tide = np.maximum(tide, np.exp(-(ed / .010) ** 2) * (.25 + .75 * S(n2(.09, 40 + k, 3), .35, .7)) * .8 + .34 * S(ed, -.01, .03) * (1 - .5 * S(ed, .03, .2)))
    tide *= np.where(out, 1, .55); col = lerp(col, col * np.array([.62, .55, .44], np.float32), tide * .52)
    run = S(rain + .35 * (mid - .5), .55, .95) * np.clip(1.15 - high, .25, 1) * (1 - flat); col = lerp(col, col * np.array([.70, .66, .58], np.float32), run * .45)
    # mildew in the damp lower part and along the seams: small dark dots in clouds
    cloud = S(n2(.24, 30, 4) + .22 * (1 - high) * (1 - flat) + .10 * np.exp(-sd / .05) - .10 * out, .66, .90); mil = P.specks(a, b_, np.clip(cloud * .75 + .10 * S(mid, .45, .8) * (1 - high), 0, 1), J["seed"]); col = lerp(col, col * np.array([.70, .73, .62], np.float32), cloud * (.30 + .25 * sml)); col = lerp(col, K(one((62, 60, 50)), .8 + .4 * mid), mil * .55)
    foot = P.lo[1]; mud = S(.40 * sml + .45 * mid + .15 * fine + 3.2 * (.115 - (y - foot)), .50, 1.02) * (1 - flat); spl = P.specks(a * 1.3, b_ * 1.3, np.clip((.32 - (y - foot)) / .32, 0, 1) ** 1.5 * (.30 + .70 * S(mid, .3, .7)) * .85, J['seed'] + 3) * (1 - flat); col = lerp(col, K(one((84, 70, 54)), .60 + .6 * sml), np.clip(mud * .85 + spl * .6, 0, .92)); wet = S(.20 + .12 * (mid - .5) - (y - foot), -.05, .09) * (1 - flat); col = K(col, 1 - .28 * wet)
    # needles and dust where it lies flat or in the bag of the cloth
    if (flat > 0).any():
        im = np.zeros((N, N), np.uint8); ys, xs = np.nonzero((flat > 0) & P.on & out)
        for k in R.choice(len(ys), min(420, len(ys)), replace=False): q = R.uniform(0, 2 * math.pi); ln = R.uniform(.012, .030) * P.sc[ys[k], xs[k]]; cv2.line(im, (int(xs[k] * 16), int(ys[k] * 16)), (int((xs[k] + ln * math.cos(q)) * 16), int((ys[k] + ln * math.sin(q)) * 16)), int(R.uniform(120, 255)), 1, cv2.LINE_AA, 4)
        nd = (im / 255.).astype(np.float32) * (flat > 0) * tarp; col = lerp(col, K(one((104, 72, 42)), .7 + .6 * fine), nd * .8); du = S(big + .5 * sml, .5, 1.1) * flat * out; col = lerp(col, one((128, 118, 98)), du * .35)
    col = np.where(slim[..., None], lerp(K(one(J['new']), .55 + .35 * mid), col, .35), col).astype(np.float32); ao = np.clip(P.o0, 0, 1); col = K(col, (.52 + .48 * ao) * np.where(out, 1., .74)); rough = np.clip(.88 - .10 * wet + .05 * (mid - .5), .6, .97); w = (tarp & (P.wide > 0)).astype(np.float32)
    # eyelets in the hem of the tent, with a tear of rust
    if side == "tent":
        for ex in (-1.26, -.37, .47, 1.26):
            for eb in (1.9 - .045,):
                r = np.hypot(a - ex, b_ - eb); r = np.where(tarp & (np.abs(P.nx) < .6), r, 9.); ring = S(.013 - np.abs(r - .010) * 2.6, 0, .006); hole = S(.0062 - r, -.001, .001); col = lerp(col, K(one((150, 118, 72)), .6 + .5 * sml), ring); col = lerp(col, one((16, 14, 11)), hole); hgt = hgt + .0012 * ring; rough = lerp(rough, np.full_like(rough, .5), ring); tr = S(.006 + .010 * rain - np.abs(a - ex), 0, .005) * (b_ > eb) * (b_ < eb + .05) * tarp; col = lerp(col, col * np.array([.62, .42, .28], np.float32), tr * .7)
    # sacks and ropes: coarse jute with dents, laid rope with strands
    bag = G.get("bag", np.zeros((N, N), bool)) & (P.wide > 0); wide_ = np.array([True] + [min(np.ptp(c["X"].reshape(-1, 2), axis=0)) >= 34 for c in P.C])[P.wide]; bag &= wide_; rk = np.array([False] + [P.names[P.kind[i + 1]] in ("rope", "bag") and min(np.ptp(c["X"].reshape(-1, 2), axis=0)) < 34 for i, c in enumerate(P.C)]); rs, rw = P.rope(rk)
    xa = np.where(np.abs(P.nx) > .6, P.z, P.x); xb = np.where(np.abs(P.ny) > .6, P.z, P.y); j = P.take("hessian_230", .55, xa, xb); jl = lum(j["col"]); jl = np.clip(jl / np.maximum(blur(jl, 10), 1e-3), .5, 1.6); d1, d2, d3 = P.n2(xa, xb, .16, 60), P.n2(xa, xb, .05, 61), P.n2(xa, xb, .012, 62, 3)
    bc_ = K(lerp(one((128, 106, 74)), one((158, 138, 102)), .6 * d1), (.72 + .36 * d2) * jl ** .8); bc_ = lerp(bc_, bc_ * np.array([.52, .46, .40], np.float32), S(d1 * .6 + d2 * .4 + 1.6 * (.16 - (y - foot)), .55, .95) * .6); bc_ = K(bc_, .45 + .55 * ao); col = np.where(bag[..., None], bc_, col).astype(np.float32); hgt = np.where(bag, (d1 - .5) * .010 + (d2 - .5) * .0035, hgt); rough = np.where(bag, .95, rough)
    rc = K(lerp(one((92, 78, 56)), one((150, 132, 98)), rs), .70 + .45 * d2); rc = K(rc, .5 + .5 * ao); col = np.where(rw[..., None], rc, col).astype(np.float32); hgt = np.where(rw, rs * .0022, hgt); rough = np.where(rw, .93, rough); w = np.maximum(w, (bag | rw).astype(np.float32)); tn = np.where(bag[..., None], j["nor"] * [.8, .8, 1], np.where(rw[..., None], np.array([0, 0, 1.]), t["nor"] * [.55, .55, 1])).astype(np.float32)
    nor = add_normal(P.relief(hgt * w), tn, 1.); m = w[..., None]
    if side == "cover":
        P.strips([bc, bm], np.array([False] + [P.names[P.kind[i + 1]] not in (CANVAS, "cloth", "rubber") for i in range(len(P.C))])); bc = bc * 1.; bc *= (.86 + .28 * P.n2(np.where(np.abs(P.nx) > .6, P.z, P.x), np.where(np.abs(P.ny) > .6, P.z, P.y), .03, 77))[..., None]
        # paint of the body: chipped to rust along rims and joints, brown runs below them, and nowhere else
        u, v = np.where(np.abs(P.nx) > .6, P.z, P.x), np.where(np.abs(P.ny) > .6, P.z + .7, P.y); f1, f2, f3, dr = P.n2(u, v, .24, 71), P.n2(u, v, .070, 72), P.n2(u, v, .026, 73, 3), P.n2(u, v, .034, 74, 3, 9.); rim, nook = np.exp(-P.rub / 14.), np.exp(-P.nook / 24.); steel = ~(G["rubber"] | G["cloth"] | tarp) & (P.wide > 0)
        chip = S(.42 * f2 + .34 * f3 + .42 * rim + .22 * nook + .16 * (f1 - .5), .74, .85) * steel; halo = np.clip(blur(chip.astype(np.float32), 3.) * 1.3, 0, 1) * steel; run = S(dr + .5 * (f1 - .5), .60, .88) * S(nook + rim, .04, .5) * steel; rust = K(lerp(np.ones_like(bc) * np.array([.118, .060, .034], np.float32), np.ones_like(bc) * np.array([.058, .034, .023], np.float32), f3), .72 + .5 * f2)
        bc = lerp(bc, bc * np.array([.82, .63, .48], np.float32), np.clip(halo * .6 + run * .55, 0, .85)); bc = lerp(bc, rust * (.45 + .55 * P.o0)[..., None], chip * .92); bm = bm.copy(); bm[..., 3] = lerp(bm[..., 3], np.full_like(chip, .12), chip); bm[..., 0] *= 1 - chip; print("    chipped %.1f %% of the body" % (100 * chip[steel & P.on].mean()))
    C_ = lerp(bc, col, w); N_ = bn * (1 - m) + nor * m; ro = lerp(1 - bm[..., 3], rough, w); me = bm[..., 0] * (1 - w); P.save(C_, ro, me, N_, keep=(P.wide == 0) & ~(P.dist < 40)); q_ = P.was("_Occlusion.png"); write(O + "_Occlusion.png", q8(occ if q_.ndim == 2 else np.dstack([occ] * 3 + ([q_[..., 3:]] if q_.shape[2] == 4 else [])))); print("   folds: slope %.3f, tide %.2f, mildew %.2f" % (np.abs(nor[tarp & P.on][:, :2]).mean(), tide[tarp & P.on].mean(), mil[tarp & P.on].mean()))
if __name__ == "__main__":
    for q in sys.argv[1:]: paint(q)
