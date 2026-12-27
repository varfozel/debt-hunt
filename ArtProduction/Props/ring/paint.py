"""The sheet of a fire ring.   python paint.py cold|warm OUT
From the CC0 library (Poly Haven): stones with moss (rock_moss_set_01, _02), burned_ground_01, bark. Soot on the inner side of every stone, ash, charring, embers and the ragged rim are computed here."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SHAPES", HERE + "/../../spots/parts")]
from coat import *
from sheet import A, B, R, REACH
from form import stones, TILE
KIND, OUT = sys.argv[1:3]; os.makedirs(OUT, exist_ok=True); warm = KIND == "warm"; S = Sheet(A, B, R, (.10, .09, .08)); glow = np.zeros((B, A, 3), np.float32); alpha = np.ones((B, A), np.float32); bump = lambda x, w: np.exp(-(x / w) ** 2); M = LIB + "/polyhaven/"
def pic(f, size=None, box=None): im = Image.open(f).convert("RGB"); return np.asarray(im if size is None else im.resize(size, Image.LANCZOS, box=box), np.float32) / 255


def baked(P, N, U, w, h):
    """where in the world every pixel of a piece lies, and which way it looks; the holes are filled from their neighbors"""
    p, n = np.full((h, w, 3), np.nan, np.float32), np.full((h, w, 3), np.nan, np.float32)
    for q, m, u in zip(P, N, U):
        x, y = u[:, 0] * w, (1 - u[:, 1]) * h; x0, x1, y0, y1 = max(0, int(x.min())), min(w, int(x.max()) + 2), max(0, int(y.min())), min(h, int(y.max()) + 2); D = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
        if abs(D) < 1e-9 or x1 <= x0 or y1 <= y0: continue
        yy, xx = np.mgrid[y0:y1, x0:x1] + .5; b = ((xx - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (yy - y[0])) / D; c = ((x[1] - x[0]) * (yy - y[0]) - (xx - x[0]) * (y[1] - y[0])) / D; on = (b > -.02) & (c > -.02) & (b + c < 1.02); f = np.stack([1 - b - c, b, c], -1)[on]; p[y0:y1, x0:x1][on] = f @ q; n[y0:y1, x0:x1][on] = f @ m
    for _ in range(40):
        no = np.isnan(p[..., 0])
        if not no.any(): break
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)): s, t = np.roll(p, (dy, dx), (0, 1)), np.roll(n, (dy, dx), (0, 1)); ok = no & ~np.isnan(s[..., 0]); p[ok], n[ok] = s[ok], t[ok]; no = no & ~ok
    return np.nan_to_num(p), np.nan_to_num(n)


# ---- stones
for i, (model, m, tiers) in stones(KIND).items():
    x, y, w, h = R[f"stone{i}"][:4]; f = f"{M}models/{model}/textures/{model}_"; box = tuple(float(np.clip(t, 0, 2048)) for t in (m[0] * 2048, (1 - m[1] - TILE) * 2048, (m[0] + TILE) * 2048, (1 - m[1]) * 2048)); c, n, ro = (pic(f + k + "_2k.jpg", (w, h), box) for k in ("diff", "nor_gl", "rough")); ro = ro[..., 1]; first = model.endswith("01"); l = lum(c)[..., None]; c = mix(l, c, .55 if first else .80) * (V(.98, .98, .96) if first else V(1.12, 1.10, 1.08)); p, no = baked(*tiers[0], w, h); N = lambda nu, s, o=4, g=.5: clouds(w, h, nu, nu, 17 * i + s, o, g)
    r = np.maximum(np.hypot(p[..., 0], p[..., 2]), .01)[..., None]; inn = (no * np.concatenate([-p[..., :1] / r, np.full_like(r, .15), -p[..., 2:] / r], -1)).sum(-1) / np.maximum(np.linalg.norm(no, axis=-1), 1e-6); soot = smooth(-.12, .62, inn + .20 * N(7, 1) + .10 * N(28, 2, 3) - 1.3 * np.clip(p[..., 1] - .12, 0, 1)); soot = np.clip(soot * 1.05, 0, 1); lick = smooth(-.45, .15, inn + .25 * N(9, 3)) * smooth(.03, .10, p[..., 1])
    c = c * mix(1, V(.62, .56, .50), (lick * .8)[..., None]); black = V(.052, .048, .046) * (1 + .5 * (l / max(l.mean(), .05) - 1) + .15 * N(40, 4, 2)[..., None]); c = mix(c, black, (soot * .92)[..., None]); burn = smooth(.35, .95, inn) * smooth(.065, .02, p[..., 1] + .012 * N(16, 5)); c = mix(c, V(.40, .33, .28) * (.7 + .6 * l), (burn * .55)[..., None]); dust = smooth(.040, .008, p[..., 1] + .010 * N(20, 6)) * smooth(-.3, .5, inn); c = mix(c, V(.46, .45, .43), (dust * .7)[..., None]); damp = smooth(.045, .0, p[..., 1] + .012 * N(12, 7)) * (1 - smooth(-.3, .3, inn)); c = c * (1 - .45 * damp)[..., None]
    S.lay(f"stone{i}", np.clip(c, 0, 1), None, np.clip(ro + .10 * soot, .35, .97), 1 - .45 * smooth(.05, 0, p[..., 1])); n = n * 2 - 1; S.high[y:y + h, x:x + w] = n / np.linalg.norm(n, axis=-1, keepdims=True)

# ---- the ash: half of it, the other half is the same turned round; near the seam both sides look alike
x, y, w, h = R["ash"][:4]; q = (np.arange(w) + .5) / w * 2 * REACH - REACH; X, Z = np.meshgrid(q, REACH - (np.arange(h) + .5) / h * REACH); r, th = np.hypot(X, Z), np.arctan2(Z, X); N = lambda nu, s, o=4, g=.5: clouds(w, h, nu * 2, nu, s + (50 if warm else 0), o, g)
g = pic(f"{M}textures/burned_ground_01/textures/burned_ground_01_diff_2k.jpg"); a = part(g, w, h, 1.15, 1.15, 200, 700); l = lum(a); flat_ = l / np.maximum(blur(l, 30, 30, False), .04); straw = smooth(.05, .16, a[..., 0] - a[..., 2]) * smooth(.30, .45, l)
soil = a * V(.62, .60, .58); ash = V(.335, .325, .310) * (.70 + .30 * np.clip(flat_, .3, 1.9) + .10 * N(60, 1, 3) + .13 * N(9, 2, 5, .6))[..., None]; white = V(.520, .510, .495) * (.78 + .24 * np.clip(flat_, .3, 1.8) + .06 * N(40, 1, 3))[..., None]
heap = smooth(.50, .22, r + .085 * N(5, 3, 5, .6) + .02 * N(26, 4, 3)); c = mix(soil, ash, (heap * .92)[..., None]); c = mix(c, white, (heap * smooth(.10, 1.25, N(6, 5, 6, .66) + .25 * smooth(.3, 0, r)) * .85)[..., None])
bits = smooth(.86, 1.06, .72 * N(40, 6, 4, .66) + .62 * N(5, 7, 3, .6) - .35 * smooth(.25, .5, r)); c = mix(c, V(.042, .040, .040) * (1 + .5 * np.clip(flat_ - 1, -.6, 1))[..., None], (bits * .92)[..., None]); tiny = smooth(1.0, 1.5, .85 * N(110, 8, 2) + .55 * N(6, 18, 3)); c = mix(c, V(.05, .048, .047), (tiny * .7)[..., None]); red = smooth(.55, 1.2, N(5, 9, 5, .6)) * bump(r - .40, .09); gray = smooth(.2, 1.0, N(11, 19, 5, .62)) * heap; c = mix(c, V(.165, .158, .150) * (.6 + .5 * flat_)[..., None], (gray * .55)[..., None]); c = mix(c, V(.33, .20, .135) * (.6 + .5 * flat_)[..., None], (red * .45)[..., None])
black = bump(r - .47, .10) * smooth(-.5, .6, N(7, 10, 4)); c = mix(c, c * .42, (black * .85)[..., None])
edge = .555 + .060 * N(3, 11, 2) * 1.0 + .050 * N(9, 12, 4, .6); fine = N(75, 13, 3, .7); away = r - edge; see = smooth(.030, -.030, away + .030 * fine); crumbs = smooth(.92, 1.02, N(70, 14, 2, .6) + .70 * smooth(.13, -.02, away)) * smooth(.150, .02, away); keep = np.maximum(see, crumbs) * smooth(REACH - .006, REACH - .02, r); c = mix(c, c * .75, smooth(-.05, .03, away)[..., None]); z = .004 * np.clip(flat_ - 1, -1, 1) + .0035 * bits + .0012 * tiny + .003 * N(30, 15, 3) * heap
s_ = (.5 * smooth(.05, 0, Z))[..., None]; alike = lambda f: (lambda k: k[..., 0] if f.ndim < 3 else k)((f if f.ndim > 2 else f[..., None]) * (1 - s_) + (f if f.ndim > 2 else f[..., None])[:, ::-1] * s_); c, z, keep, bits = alike(c), alike(z), alike(keep), alike(bits)
S.lay("ash", np.clip(c, 0, 1), z, .95 - .10 * bits, 1 - .35 * bits * .5 - .25 * bump(r - .50, .10)); alpha[max(0, y - 3):y + h + 3, max(0, x - 3):x + w + 3] = np.pad(keep, 3, mode="edge")
if warm: e = smooth(.30, 1.05, N(24, 21, 4, .62) + .75 * smooth(.26, .04, r) - .25) * smooth(.30, .10, r); e = alike(e); glow[y:y + h, x:x + w] = (V(1., .26, .035) * e[..., None] + V(.5, .35, .10) * (e ** 4)[..., None]) * .85

# ---- sticks: bark, wood where it has gone, the burnt half black and split into small blocks, gray ash at its end
bark = pic(f"{M}textures/pine_bark/textures/pine_bark_diff_2k.jpg") if os.path.exists(f"{M}textures/pine_bark/textures/pine_bark_diff_2k.jpg") else pic(f"{M}textures/bark_brown_02/textures/bark_brown_02_diff_2k.jpg")
for i in range(3):
    x, y, w, h = R[f"stick{i}"][:4]; F = lambda nu, nv, s, o=4, g_=.5: field(nv, nu, s + 40 * i + (300 if warm else 0), o, g_, w, h).T; q, p = np.mgrid[0:h, 0:w].astype(np.float32); u, v = (p + .5) / w, (q + .5) / h; a = np.rot90(part(bark, h, w, 1.7, 1.7, 300 * i, 500 * i)).copy(); l = lum(a); turn_ = smooth(0, .12, np.minimum(v, 1 - v)); a = a * turn_[..., None] + (a[::-1] * (1 - turn_)[..., None]); l = lum(a); l = l / max(l.mean(), .05); c = V(.255, .205, .160) * (.35 + .70 * np.clip(l, 0, 2.2))[..., None]; bare = smooth(.55, .85, F(5, 3, 1, 5, .6) + (.25 if i == 1 else 0)); wood = V(.43, .345, .245) * (1 + .14 * F(6, 26, 2, 3) + .08 * F(40, 60, 3, 2))[..., None]; c = mix(c, wood, bare[..., None]); z = .0011 * (l - 1) * (1 - bare)
    char = smooth(-.045, .045, u - (.46, .56, .38)[i] + .070 * F(4, 4, 4, 4, .6) + .015 * F(22, 14, 5, 3)); near = bump(u - (.44, .54, .36)[i] + .07 * F(4, 4, 4, 4, .6), .07); c = mix(c, c * V(.50, .36, .26), (near * .8)[..., None]); g_ = np.random.default_rng(90 + i); P = g_.uniform(0, 1, (260, 2)) * [w * 1.0, h]; d1, d2 = np.full((h, w), 1e9, np.float32), np.full((h, w), 1e9, np.float32)
    for x0, y0 in P: d = np.hypot((p - x0) / 1.25, (q - y0 + h / 2) % h - h / 2); d2 = np.where(d < d1, d1, np.minimum(d2, d)); d1 = np.minimum(d1, d)
    crack = smooth(4.2, 1.0, (d2 - d1) + 1.3 * F(60, 30, 6, 2)); black = V(.040, .038, .038) * (1 + .35 * F(40, 26, 7, 3))[..., None]; black = mix(black, V(.105, .105, .11), (smooth(.4, 1.1, F(12, 9, 8, 4)) * .6)[..., None]); black = mix(black, V(.012, .011, .011), (crack * .9)[..., None]); c = mix(c, black, char[..., None]); z = mix(z, .0022 * smooth(0, 9, d2 - d1), char); tip = smooth(.80, .98, u + .06 * F(9, 8, 9, 4)) * (1 - crack * .8); c = mix(c, V(.50, .49, .475) * (1 + .1 * F(50, 30, 10, 2))[..., None], (tip * .75)[..., None]); S.lay(f"stick{i}", np.clip(c, 0, 1), z, mix(.90, .74, char) + .2 * tip, 1 - .5 * crack * char)
    if warm: e = (crack * .85 + .25) * smooth(.66, .90, u + .10 * F(6, 5, 11, 4)) * (1 - tip * .55); glow[y:y + h, x:x + w] = V(1., .27, .035) * np.clip(e, 0, 1)[..., None] + V(.4, .3, .08) * (np.clip(e, 0, 1) ** 4)[..., None]
for name, c0 in (("end", V(.42, .33, .23)), ("burnt", V(.050, .047, .046))): w, h = R[name][2:4]; X, Y = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, (np.arange(h) + .5) / h * 2 - 1); r = np.hypot(X, Y); N = lambda nu, s, o=4: clouds(w, h, nu, nu, s, o); c = c0 * (1 + .18 * np.sin(r * 34 + 1.4 * N(3, 31)) + .16 * N(26, 32, 2))[..., None]; c = mix(c, V(.10, .075, .055), smooth(.82, .95, r)[..., None]); S.lay(name, c, .0006 * N(20, 33, 3), .9, .85)
x, y, w, h = R["coal"][:4]; N = lambda nu, s, o=4, g=.5: clouds(w, h, nu, nu, s, o, g); q, p = np.mgrid[0:h, 0:w].astype(np.float32); P = np.random.default_rng(6).uniform(-10, w + 10, (130, 2)); d = np.sort(np.stack([np.hypot(p - a, q - b) for a, b in P]), 0)[:2]; crack = smooth(4.5, 1, d[1] - d[0] + 1.5 * N(40, 41, 2)); c = V(.046, .044, .045) * (1 + .4 * N(12, 42))[..., None]; c = mix(c, V(.012, .012, .012), (crack * .85)[..., None]); c = mix(c, V(.46, .45, .44), (smooth(.35, 1.1, N(9, 43, 5, .6)) * (1 - crack) * .75)[..., None]); S.lay("coal", c, .0016 * smooth(0, 10, d[1] - d[0]), .80, 1 - .4 * crack)
if warm: e = crack * smooth(-.3, .8, N(5, 44)); glow[y:y + h, x:x + w] = V(1., .27, .035) * e[..., None]
w, h = R["needle"][2:4]; S.lay("needle", np.broadcast_to(V(.42, .27, .13), (h, w, 3)) * (1 + .15 * np.random.default_rng(2).normal(size=(h, 1, 1))).astype(np.float32), None, .7)
name = "DH_FIRE_RING" if warm else "DH_FIRE_RING_V02"; S.save(OUT, name); c = np.concatenate([np.clip(S.color, 0, 1), alpha[..., None]], -1); Image.fromarray((c * 255 + .5).astype(np.uint8)).save(f"{OUT}/{name}_BaseColor.png", compress_level=6)
if warm: print("glow mean", glow.mean((0, 1)).round(4), "lit", (glow.max(-1) > .05).mean().round(4)); Image.fromarray((np.clip(glow, 0, 1) * 255 + .5).astype(np.uint8)).save(f"{OUT}/{name}_Emission.png", compress_level=6)
