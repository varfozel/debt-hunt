"""DH_LOOT_COPPER_COIL_V01: a coil of bare stranded copper cable, 32 cm across, tied with two bits of iron wire and a strip of rag. The cable was cut off
with an axe: there its strands stand apart and shine. The way of the cable comes from coil_sim.py."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *
from small import *
Q = np.load(OUT + "/out/coil_pose.npz"); m, D, N = int(Q["m"]), float(Q["D"]), int(Q["N"]); RC = D / 2; Tn, Rn, Zn, An, Fn = [Q[k] for k in ("t", "r", "z", "a", "face")]; P3 = np.stack([Rn * np.cos(An), Rn * np.sin(An), Zn], 1)
LEN, STR = .25, 16; TAN = np.gradient(P3, axis=0); TAN /= np.linalg.norm(TAN, axis=1, keepdims=True)
KN, KW = 10, 6          # different stretches of cable in the picture: narrow ones (sides), wide ones (top, bottom, loose turn)


def frame(k):
    er = np.array([cos(An[k]), sin(An[k]), 0]); f = cos(Fn[k]) * er + sin(Fn[k]) * np.array([0, 0, 1.]); f -= TAN[k] * f.dot(TAN[k]); f /= np.linalg.norm(f); return f, np.cross(f, TAN[k])


def stretch(p, name, share, ks, cover, quads, fat=1.05):
    """one stretch of cable: only the side that can be seen"""
    s = p.part(name, "flat cable", share, 80, 1.0, False); s.vn = []; rows = []; W = radians(cover); n = len(ks) - 1
    for i, k in enumerate(ks):
        f, g = frame(k); row = []
        for j in range(quads + 1):
            w = -W + 2 * W * j / quads; e = cos(w) * f + sin(w) * g; row.append(s.vert(P3[k] + RC * fat * e, (LEN * i / n, w * RC, 0))); s.vn.append(e.tolist())
        rows.append(row)
    for i in range(n):
        for j in range(quads): x0, x1, y0, y1 = LEN * i / n, LEN * (i + 1) / n, RC * (-W + 2 * W * j / quads), RC * (-W + 2 * W * (j + 1) / quads); s.quad((rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1]), ((x0, y0), (x1, y0), (x1, y1), (x0, y1)), 0)
    return s


def build(p):
    p.near = (.012, .034); a = 0; nn = nw = 0
    if p.lod == 0:
        while a < len(Tn) - 1:
            t = Tn[min(len(Tn) - 1, a + 14)]; kind, step, n, cover, quads = ("W", 4, 7, 124, 4) if t < .02 else ("W", 4, 7, 124, 3) if t < 1 else ("N", 4, 7, 93, 3) if t < N - 1.05 else ("W", 3, 9, 124, 4) if t < N + 1.08 else ("W", 4, 7, 124, 3) if t < N + 2.05 else ("I", 6, 5, 93, 2) if t < 2 * N + .1 else ("V", 6, 5, 124, 3)
            ks = [min(len(Tn) - 1, a + step * i) for i in range(n + 1)]
            if ks[-1] == ks[-2]: break
            if kind in "WV": share = f"wide{(nw * 5 + nw // 6) % KW}"; nw += 1
            else: share = f"side{(nn * 3 + nn // 10) % KN}"; nn += 1
            stretch(p, f"c{a}", share, ks, cover, quads, 1.10 if kind == "I" else 1.04); a = ks[-1]
        core(p, 14, .0050); print("stretches", nn, nw)
        end(p)
        tie_wire(p, 1); tie_wire(p, 2); rag(p, 0)
    else:
        zb, zt = float(Q["Z0"]) - RC, float(Q["top"]) + RC; Ro, Ri = .1455, .1055
        if p.lod == 1:
            lathe(p, "drum", [(Ri, zb), (Ro - .005, zb), (Ro, zb + .008), (Ro - .001, (zb + zt) / 2), (Ro, zt - .007), (Ro - .006, zt + .001), (.1257, zt + .009), (Ri + .006, zt + .001), (Ri, zt - .007), (Ri, zb)], 24, "flat core", own=True, dens=.17, smooth=60)
            for b in range(0, 96, 28): stretch(p, f"d{b}", f"wide{b // 28}", [min(b + q, 96) for q in (0, 9, 18, 28)], 124, 3, 1.05)
        else: lathe(p, "drum", [(Ri, zb), (Ro + .002, zb), (Ro + .002, zt), (Ri, zt + .004), (Ri, zb)], 14, "flat core", own=True, dens=.11, smooth=40)


def core(p, n, w):
    R, zb, zt = float(Q["RM"]), float(Q["Z0"]) - .002, float(Q["top"]) + .002
    lathe(p, "core", [(R - w, zb), (R + w, zb), (R + w, zt), (R - w, zt), (R - w, zb)], n, "flat core", dens=.09, smooth=60)


def end(p):
    f, g = frame(0); b = -TAN[0]; up = np.array([0, 0, 1.]); er = np.array([cos(An[0]), sin(An[0]), 0]); way = lambda s: P3[0] + b * s + up * 5.2 * s * s * (1 if s > 0 else 0) + er * 1.2 * s * s
    s = p.part("tail", "flat cable", None, 80, 1.0, False); s.vn = []; S = [0, .010, .020, .028, .034]; k = 8; rows = []; pts = [way(x) for x in S]
    for i, x in enumerate(S):
        T_ = way(x + .002) - way(x - .002 if x else 0); T_ /= np.linalg.norm(T_); T_ = -T_; ff = f - T_ * f.dot(T_); ff /= np.linalg.norm(ff); gg = np.cross(ff, T_); row = []; tight = 1.0 + (.10 if i == 4 else 0)
        for j in range(k + 1): w = -pi + tau * j / k; e = cos(w) * ff + sin(w) * gg; row.append(s.vert(pts[i] + RC * 1.03 * tight * e, (-x, w * RC, 0), max(0, (x - .008) / .026))); s.vn.append(e.tolist())
        rows.append(row)
    for i in range(len(S) - 1):
        for j in range(k): x0, x1, y0, y1 = -S[i], -S[i + 1], RC * (-pi + tau * j / k), RC * (-pi + tau * (j + 1) / k); s.quad((rows[i + 1][j], rows[i][j], rows[i][j + 1], rows[i + 1][j + 1]), ((x1, y0), (x0, y0), (x0, y1), (x1, y1)), 0)
    T_ = way(.034) - way(.030); T_ /= np.linalg.norm(T_); e0 = way(.034); ff = f - T_ * f.dot(T_); ff /= np.linalg.norm(ff); gg = np.cross(T_, ff)
    c = p.part("cut", "flat cut", None, 60, 1.6, False); R = RC * 1.05; mid = c.vert(e0 + T_ * .0012, (0, 0, 0)); ring = [c.vert(s.v[q], (cos(tau * j / k), sin(tau * j / k), 0)) for j, q in enumerate(rows[-1][:k])]      # nineteen strands, cut through
    for j in range(k): i2 = (j + 1) % k; c.tri(ring[j], mid, ring[i2], (cos(tau * j / k) * R, -sin(tau * j / k) * R), (0, 0), (cos(tau * i2 / k) * R, -sin(tau * i2 / k) * R), 0)
    rng = random.Random(4)
    for q, (a, L, sp, tw) in enumerate(((.3, .020, .75, .5), (1.5, .013, .50, -.3), (2.5, .024, .55, .7), (4.1, .016, .95, .4), (5.2, .021, .40, -.6))):      # strands that sprang out under the axe
        d = cos(a) * ff + sin(a) * gg; side_ = -sin(a) * ff + cos(a) * gg; pts = [e0 + d * .0050 - T_ * .005, e0 + d * (.0066 + sp * L * .10) + T_ * L * .35 + side_ * tw * L * .06, e0 + d * (.0066 + sp * L * .42) + T_ * L * .72 + side_ * tw * L * .22, e0 + d * (.0066 + sp * L) + T_ * L * .95 + side_ * tw * L * .5]
        sweep(p, f"strand{q}", [tuple(x) for x in pts], round_(.00150, 4, twist=.4), "strand", caps=(0, 1), share=f"strand{q % 3}", smooth=100, aux=lambda u: u, dens=1.2)


def hull(k, kind, n_, tol):
    """the way of a tight tie round the wall of the coil, thinned out to the corners it needs"""
    h = Q[f"{kind}{k}"]; keep = [True] * len(h); h = [np.array(q) for q in h]
    while len(h) > n_:
        e = [abs((lambda u, v: u[0] * v[1] - u[1] * v[0])(h[(i + 1) % len(h)] - h[i - 1], h[i] - h[i - 1])) / max(1e-9, np.linalg.norm(h[(i + 1) % len(h)] - h[i - 1])) for i in range(len(h))]; i = int(np.argmin(e))
        if e[i] > tol: break
        h.pop(i)
    return h


def tie_wire(p, k):
    a = float(Q["ties"][k]); h = hull(k, "wire", 10, .0020); c = np.mean(h, 0)
    for q, (da, sk) in enumerate(((-.0085, .010), (.0085, -.012))):
        pts = []
        for r, z in h: w = a + da + sk * (z - c[1]) / .1 * (1 if r > c[0] else -1); o = (np.array([r, z]) - c); o = np.array([r, z]) + o / np.linalg.norm(o) * .0007 * q; pts.append((o[0] * cos(w), o[0] * sin(w), o[1]))
        sweep(p, f"wire{k}{q}", pts, round_(.00125, 3, twist=.5 + q), "wire", closed=True, share="wire", smooth=130, dens=.9).late = 1
    # the ends, twisted together with pliers and bent down
    i = int(np.argmax([r + z * .55 for r, z in h])); r, z = h[i]; e = lambda r, w, z: (r * cos(a + w), r * sin(a + w), z); pts = [e(r - .002, 0, z - .001), e(r + .0045, .012, z + .0020), e(r + .0075, .040, z - .0010), e(r + .0072, .075, z - .0085), e(r + .0058, .105, z - .0185)]
    U = [V((0, 0, 1)).lerp(V((cos(a), sin(a), 0)), .5) for _ in pts]; ax = V((-sin(a), cos(a), 0))
    sweep(p, f"twist{k}", pts, [(.0021, 0), (0, .0012), (-.0021, 0), (0, -.0012)], "wire", up=lambda u: M.Rotation(u * 5.5, 3, ax) @ V((cos(a), sin(a), .4)), share="twist", smooth=130, dens=1.0, caps=(0, 1)).late = 1


def rag(p, k):
    a = float(Q["ties"][k]); h = hull(k, "cloth", 11, .0012); et = V((-sin(a), cos(a), 0)); er = V((cos(a), sin(a), 0)); rng = random.Random(8)
    if ConvexHullOrder(h) < 0: h = h[::-1]
    out_ = [i for i in range(len(h)) if min(h[i][0], h[(i + 1) % len(h)][0]) > .128]; i = max(out_, key=lambda i: abs(h[i][1] - h[(i + 1) % len(h)][1])); A_, B_ = h[i], h[(i + 1) % len(h)]; at = lambda z: A_ + (B_ - A_) * ((z - A_[1]) / (B_[1] - A_[1])); sg = 1 if B_[1] > A_[1] else -1
    lo, hi = sorted((A_[1], B_[1])); z0 = lo + (hi - lo) * .60; print("knot between", round(lo, 3), round(hi, 3)); assert hi - lo > .075
    extra = [(at(z0 + sg * d), sc) for d, sc in ((-.030, (1.0, 1.0)), (-.0135, (2.2, .72)), (0, (3.0, .42)), (.0135, (2.2, .74)), (.027, (1.0, 1.0)))]
    row = [(q, (rng.uniform(.9, 1.3), rng.uniform(.90, 1.08))) for q in h[:i + 1]] + extra + [(q, (rng.uniform(.9, 1.3), rng.uniform(.90, 1.08))) for q in h[i + 1:]]
    pts = [tuple(er * float(q[0]) + et * (.0022 * sin(q[1] * 31 + (2 if q[0] < .12 else 0))) + V((0, 0, float(q[1])))) for q, _ in row]
    sweep(p, "rag", pts, [(.0001, -.0118), (.0020, -.0060), (.0013, .0005), (.0022, .0068), (.0001, .0122)], "rag", up=tuple(et), closed=True, smooth=75, dens=.85, scale=[q for _, q in row]).late = 1
    r = float(at(z0)[0]) + .0006; Bx = lambda x, y, w: tuple(er * (r + w) + et * x + V((0, 0, z0 + y)))
    # the knot: one end lies across the other and both come out below
    sweep(p, "knot", [Bx(-.0118, -.0030, .0005), Bx(-.0085, -.0010, .0062), Bx(-.0010, .0012, .0088), Bx(.0070, .0006, .0072), Bx(.0112, -.0022, .0008)], [(.0030, 0), (.0018, .0058), (-.0016, .0062), (-.0030, .0010), (-.0014, -.0056), (.0022, -.0050)], "rag", up=(0, 0, 1), smooth=85, dens=1.1, scale=[(.8, .62), (1, .95), (1.1, 1.08), (1, .98), (.8, .6)], caps=(0, 0)).late = 1
    for q, (way, w) in enumerate((([(-.0040, -.0010, .0036), (-.0062, -.0110, .0066), (-.0120, -.0240, .0052), (-.0135, -.0395, .0026), (-.0185, -.0530, .0040)], 1.0), ([(.0040, -.0010, .0036), (.0070, -.0100, .0072), (.0098, -.0215, .0060), (.0165, -.0330, .0032)], .86))):
        n = len(way); sweep(p, f"tail_rag{q}", [Bx(*x) for x in way], [(.0010, -.0088), (.0003, -.0030), (.0014, .0030), (0, .0092), (-.0008, .0030), (-.0014, -.0030)], "rag", up=lambda u, q=q: et * 1.0 + V((0, 0, .5 if q else -.35)) * u + er * (.55 * sin(u * 4 + q)), smooth=75, dens=.95, caps=(0, 1), scale=[(1.6, .52), (1.2, .86), (1, 1), (1, 1.05), (1, .98)][:n] if n == 5 else [(1.6, .52), (1.2, .9), (1, 1), (1, .97)]).late = 1


def ConvexHullOrder(h): h = np.array(h); return np.sign((h[:, 0] * np.roll(h[:, 1], -1) - np.roll(h[:, 0], -1) * h[:, 1]).sum())


# ---------------------------------------------------------------- the paints

def cable(t):
    """twelve strands around, a lay of 19 cm. Both ends of a stretch look the same, so any stretch fits behind any other"""
    x, y, w = t.xyz(t.loc); per, wid = LEN / STR, tau * RC / 12; xc = ((x / LEN + .5).fract() - .5) * LEN; win = t.step(x, 0.0, .035) * t.step(LEN - x, 0.0, .035); own = x + t.rnd * 40.0
    A, B = t.join(xc, y, 0.0), t.join(own, y, 3.0)
    def n(scale, detail=4.0, rough=.55): return t.lerp(win, t.noise(A, scale, detail, rough), t.noise(B, scale, detail, rough))
    q = y / wid + x / per; a = ((q.fract() - .5) * 2.0).abs(); round_h = ((1.0 - (a * .985) ** 2.0).hi(0.0)) ** .5; idc = t.math("FLOOR", y / wid + xc / per); ido = t.math("FLOOR", q) + t.rnd * 97.0
    tone = lambda i, k: ((i * k).sin() * 43758.5).fract(); one = t.lerp(win, tone(idc, 12.9898), tone(ido, 12.9898))
    big, mid, fine, spot = n(26, 4), n(95, 5), n(420, 4), n(55, 6, .65); along = t.lerp(win, t.noise(A, (60, 900, 900), 3), t.noise(B, (60, 900, 900), 3)); cav = t.cavity(.014); groove = t.step(a, .62, .97); crown = t.step(a, .60, .10)
    # brown skin of old copper; the crowns of the strands are rubbed bare
    old = t.step(big * .62 + mid * .38 + one * .16 - crown * .13 + cav * .16, .40, .66); bare = t.step(crown * .55 + mid * .55 + fine * .25 - big * .45 - cav * .35 + t.aux * .55, .36, .74)
    c = t.mix(old, hx("#B06A45"), hx("#6E3F2B")); c = t.mix(t.step(spot * .7 + mid * .3, .50, .68) * .55, c, hx("#4A2C22")); c = t.mix(one * .30, c, hx("#8E4E36")); c = t.mix(bare * .85, c, hx("#E0A078"))
    c = t.mix(groove * .88, c, hx("#24150F")); c = t.mix(t.step(cav, .45, .95) * .72, c, hx("#21150F"))
    # verdigris where water stayed: first in the grooves
    g = t.step(spot * .50 + big * .60 + groove * .13 + cav * .06 - crown * .05 - t.aux * .4, .640, .715); c = t.mix(g * .80, c, t.mix(fine, hx("#456F5F"), hx("#86AC95")))
    scr = t.step(along, .66, .72) * t.step(mid, .42, .58) * t.lerp(t.aux, .45, 1.0); c = t.mix(scr * .8 * t.step(g, .5, 0.0), c, hx("#F0B890"))
    metal = 1.0 - g * .92 - groove * .25 - t.step(cav, .5, 1.0) * .25; rough = .33 + old * .20 + groove * .22 + g * .40 + (fine - .5) * .22 - bare * .07
    return Skin(color=c, metal=metal.sat(), rough=rough.sat(), h=round_h * .00135 + g * .00016 * fine + mid * .00006 - scr * .00005, bev=.0)


def cut_paint(t):
    """the cut: nineteen bright discs, smeared by the blade"""
    x, y, z = t.xyz(t.loc); a = t.image(OUT + "/masks/coil_cut.png", x * .5 + .5, y * .5 + .5)[0]; n, f = t.noise(t.loc, 6, 4), t.noise(t.loc, (3, 60, 1), 2); c = t.mix(n, hx("#C98560"), hx("#F0B68F")); c = t.mix(t.step(f, .58, .66) * .5, c, hx("#FFD9BC")); c = t.mix(a.inv(), c, hx("#2A160E"))
    return Skin(color=c, metal=1.0, rough=.30 + n * .14, h=a * .0007 + f * .00006, bev=0.0)


def core_paint(t):
    x, y, z = t.xyz(t.loc); a = (((z + 1.0) / D).fract() - .5).abs() * 2.0; r = ((1.0 - (a * .98) ** 2.0).hi(0.0)) ** .5; b = t.noise(t.pos, 60, 4)
    return Skin(color=t.mix(t.step(a, .3, .95), t.mix(b, hx("#6E4230"), hx("#3E271D")), hx("#140D0A")), metal=.7, rough=.55, h=r * .006, bev=0.0)


def strand_paint(t):
    n, f = t.noise(t.loc, 300, 3), t.noise(t.loc, (200, 2500, 2500), 2); w = t.step(t.aux + n * .5, .30, .85); c = t.mix(w, hx("#7A4731"), hx("#E3A47C")); c = t.mix(t.step(f, .56, .66) * .5, c, hx("#FFD3B0")); c = t.mix(t.step(n, .60, .70) * t.step(t.aux, .7, .2) * .6, c, hx("#5C8E79"))
    return Skin(color=c, metal=.97, rough=.40 - w * .10 + n * .10, h=n * .00005, bev=.0004)


def wire_paint(t):
    b, n, f = t.noise(t.pos, 90, 4), t.noise(t.pos, 420, 4), t.noise(t.loc, 1500, 2); rust = t.step(b * .6 + n * .5, .50, .66); c = t.mix(n, hx("#6C6F6E"), hx("#8D908C")); c = t.mix(rust * .9, c, t.mix(f, hx("#5A2F1A"), hx("#8A4C26"))); return Skin(color=c, metal=t.lerp(rust, .95, .30), rough=t.lerp(rust, .42, .82), h=n * .00012, bev=.0004)


def rag_paint(t):
    """a torn strip of old bed linen: threads both ways, creases along the pull, copper green and rust soaked in"""
    L, P = t.loc, t.pos; big, mid, fine = t.noise(P, 38, 4), t.noise(P, 170, 5), t.noise(P, 900, 3); X, Y, Z_ = t.xyz(P); u = X * 1.0 + Y * 1.0; cr = t.noise(L, (28, 420, 420), 4); wv = ((u * 5200.0).sin() * .5 + .5) * .5 + ((Z_ * 5200.0).sin() * .5 + .5) * .5; cav = t.cavity(.007)
    c = t.mix(mid, hx("#8E8570"), hx("#B9B09A")); c = t.mix(t.step(big, .46, .66) * .75, c, hx("#6B5C45")); c = t.mix(t.step(cr, .52, .34) * .45, c, hx("#4E4435")); c = t.mix(t.step(big * .6 + mid * .4, .44, .30) * .55, c, hx("#6F8A78")); c = t.mix(t.step(mid * .6 + cav * .5, .52, .85) * .7, c, hx("#33291E")); c = t.mix(wv * .22, c, hx("#3E3628"))
    return Skin(color=c, metal=0.0, rough=.92, h=cr * .0011 + wv * .00016 + mid * .0002 + fine * .00005, bev=.0004)


p = Prop("DH_LOOT_COPPER_COIL_V01"); p.names = [("Loot_CopperCoil", "Loot_CopperCoil_LOD0.003"), ("Loot_CopperCoil_LOD1", "Loot_CopperCoil_LOD1.002"), ("Loot_CopperCoil_LOD2", "Loot_CopperCoil_LOD2.002")]; p.slots = ["Mat_Loot_CopperCoil"]
p.mats = {"flat cable": cable, "flat core": core_paint, "flat cut": cut_paint, "strand": strand_paint, "wire": wire_paint, "rag": rag_paint}
SHOTS = {"front day": dict(eye=(.16, -.50, .34), at=(0, 0, -.005), fov=40, floor=-.11)}
if __name__ == "__main__": run(p, build, "Loot_CopperCoil", SHOTS, pad=3, spp=(9, 6, 14))
