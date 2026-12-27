"""gen.py: the generator in the yard. Same meshes, UVs and file names; only the paint is new. Every layer knows where on the machine it lies (position of each texel in metres):
faded paint, stencil, chips down to primer and steel, rust round bolts and in the lower seam, soot at the exhaust, fuel under the filler cap, grease on the panel, mud and dust."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import remetal as M, time
M.cv2.setNumThreads(3)
T0 = time.time(); tick_ = lambda s: print('%5.1f s  %s' % (time.time() - T0, s), flush=True)
from remetal import *
from PIL import Image, ImageDraw, ImageFont
NAME = "DH_BASE_GENERATOR"; T_ = "Assets/Art/Production/Textures/" + NAME + "/" + NAME; was = lambda k: read(before(T_ + k)); c0, n0, m0, o0 = (was(k) for k in ("_BaseColor.png", "_Normal.png", "_MetallicSmoothness.png", "_Occlusion.png")); o0 = o0 if o0.ndim == 2 else o0[..., 0]; N = c0.shape[0]
files = sorted(glob.glob(A + "Atlas/" + NAME + "/*.fbx")) + [(DH_PROJECT + "/Assets/Campaign/Props/DH_BASE_GENERATOR_V01/DH_BASE_GENERATOR_V01_SPLIT.fbx")]; C = [c for f in files for c in charts(f, N)]
ids = np.zeros((N, N), np.int32)
for i, c in enumerate(C):
    for q in c["X"]: cv2.fillConvexPoly(ids, np.round(q * 16).astype(np.int32), i + 1, cv2.LINE_8, 4)
dist, (iy, ix) = edt(ids == 0, return_indices=True); wide = np.where(dist < 40, ids[iy, ix], 0); near = lambda a: a[iy, ix]
pos = np.zeros((N, N, 3), np.float32); nrm = np.concatenate([[[0, 0, 1]], [c["n"] for c in C]]).astype(np.float32)[wide]; sc = np.concatenate([[260.], [c["D"] for c in C]]).astype(np.float32)[wide]
for c in C:
    for q, p in zip(c["X"], c["P"]):
        a0 = np.maximum(np.floor(q.min(0)).astype(int) - 1, 0); a1 = np.minimum(np.ceil(q.max(0)).astype(int) + 2, N)
        if (a1 <= a0).any(): continue
        e = np.linalg.lstsq(np.c_[q, np.ones(3)], p, rcond=None)[0]; m = np.zeros((a1[1] - a0[1], a1[0] - a0[0]), np.uint8); cv2.fillConvexPoly(m, np.round((q - a0) * 16).astype(np.int32), 1, cv2.LINE_8, 4); m = m > 0; Y, X = np.mgrid[a0[1]:a1[1], a0[0]:a1[0]]; pos[a0[1]:a1[1], a0[0]:a1[0]][m] = (X[..., None] * e[0] + Y[..., None] * e[1] + e[2])[m]
pos = near(pos); x, y, z = (pos[..., i] for i in range(3)); nx, ny, nz = (nrm[..., i] for i in range(3)); up = ny > .7; wall = np.abs(ny) < .5; h = np.where(np.abs(nx) > np.abs(nz), z + 3, x); a_, b_ = np.where(wall, h, x + 6).astype(np.float32), np.where(wall, y, z + 2).astype(np.float32)
lines = [M.edges(q, N) for q in files]; far = []
for i in (0, 1): m = np.zeros((N, N), np.uint8); cv2.polylines(m, [np.round(q * 16).astype(np.int32) for e in lines for q in e[i]], False, 1, 1, cv2.LINE_8, 4); far.append(edt(m == 0).astype(np.float32) / sc * 1000)
rub, nook = far
tri = lambda t: np.where(t % 2046 > 1023, 2046 - t % 2046, t % 2046).astype(np.float32); tri2 = lambda t: np.where(t % 4094 > 2047, 4094 - t % 4094, t % 4094).astype(np.float32); NO = functools.lru_cache(40)(lambda s, o: level(noise(2048, 2048, 26., 900 + s, o), .2, .8).astype(np.float32))
def nz_(w, s, o=4, tall=1.): return cv2.remap(NO(s, o), tri2(a_ / w * 26 + s * 131), tri2(b_ / (w * tall) * 26 + s * 77), cv2.INTER_LINEAR)
big, mid, sml, fine, rain, rain2 = nz_(.34, 1), nz_(.07, 2), nz_(.022, 3), nz_(.009, 4, 2), nz_(.016, 5, 3, 22.), nz_(.05, 6, 3, 14.); S = lambda v, a, b: smooth(level(v, a, b)); one = lambda c: np.ones((N, N, 3), np.float32) * np.asarray(c, np.float32); K = lambda a, k: a * k[..., None]
tick_('places')
# what a chart is made of: the colour most of it had
P = dict(green=(88, 102, 81), red=(112, 72, 62), grey=(74, 78, 75), steel=(91, 100, 99), brass=(176, 141, 87), dark=(45, 43, 39), rust=(128, 80, 58)); lab = lambda c: cv2.cvtColor(np.asarray(c, np.float32).reshape(-1, 1, 3), cv2.COLOR_RGB2LAB)[:, 0]; kinds = list(P); D = np.stack([((lab(c0[..., :3]) - p) ** 2).sum(1) for p in lab(np.array(list(P.values()), np.float32) / 255)], 1).argmin(1).reshape(N, N); kind = np.zeros(len(C) + 1, int); emi = was("_Emission.png")[..., :3].max(2) > .08
for i, c in enumerate(C):
    m = ids == i + 1
    if not m.any(): continue
    k = np.bincount(D[m], minlength=len(P)).astype(float); k[kinds.index("rust")] *= .45; kind[i + 1] = k.argmax(); p = c["P"].reshape(-1, 3).mean(0)
    if .5 < p[0] < .74 and .24 < p[2] < .5 and p[1] > 1.0: kind[i + 1] = len(P)      # the exhaust
kinds.append("pipe"); G = {k: near((kind[ids] == i).astype(np.float32)) * (dist < 40) for i, k in enumerate(kinds)}; print({k: "%.1f %%" % (100 * G[k][ids > 0].mean()) for k in kinds})
is_ = lambda *k: sum(G[q] for q in k); paint = is_("green", "red", "grey", "steel"); upf = np.where(G["red"] > .5, S(y + .03 * (mid - .5), 1.30, 1.45), up).astype(np.float32)
ext_ = [0.] + [min(np.ptp(c["X"].reshape(-1, 2), axis=0)) for c in C]; slim = np.array(ext_, np.float32)[wide] < 42                  # slats and rails: a rim everywhere
# --- paint: old, uneven, chalky where the sun gets at it, washed by rain
t = M.FIT("PaintedMetal012", 1024); wear = cv2.remap(lum(t["col"]).astype(np.float32), tri(a_ / .55 * 1024), tri(b_ / .55 * 1024), cv2.INTER_LINEAR); wear = np.clip(wear / wear[ids > 0].mean(), .55, 1.35)
base = K(one(L8(66, 77, 56)), G["green"]) + K(one(L8(92, 43, 34)), G["red"]) + K(one(L8(57, 60, 56)), G["grey"]) + K(one(L8(44, 45, 42)), G["steel"]); pale = K(one(L8(96, 101, 80)), G["green"]) + K(one(L8(112, 71, 58)), G["red"]) + K(one(L8(84, 86, 79)), G["grey"]) + K(one(L8(66, 67, 63)), G["steel"])
fade = np.where(up, .45 + .45 * big, np.clip(.14 + .55 * (y - .25), 0, .5) * (.4 + 1.2 * mid)) * (.7 + .6 * sml); fade = np.clip(np.where(G["red"] > .5, np.clip((y - 1.17) * 3.2, 0, .85) * (.5 + big), fade), 0, .9)
col = lerp(base, pale, fade); col = K(col, (.76 + .30 * big + .18 * mid) * wear ** .55 * (.95 + .10 * fine)); rough = .47 + .22 * fade + .10 * (1 - np.clip(wear, .7, 1.2)) + .08 * (mid - .5); met = np.zeros((N, N), np.float32); hgt = .22 * fine + .3 * (wear - 1)
r_ = S(rain, .52, .95) * np.where(G["red"] > .5, 1 - upf, wall) * np.clip(1.15 - .5 * y, .3, 1); col = K(col, 1 - .30 * r_); col = lerp(col, col * np.array([1.12, 1., .82], np.float32), .5 * r_ + .4 * S(rain2, .5, .9) * wall)
# --- stencil, put on with a brush years ago
def letters(text, high, size=(1400, 260)):
    f = ImageFont.truetype("C:/Windows/Fonts/ariblk.ttf", 200); im = Image.new("L", (2600, 300), 0); d = ImageDraw.Draw(im); u = 20
    for ch in text: d.text((u, 150), ch, 255, font=f, anchor="lm"); w = d.textlength(ch, font=f); [d.rectangle((u + w * .5 - 5, 0, u + w * .5 + 5, 300), fill=0) for _ in (0,) if ch in "DOEB068"]; u += w + 16
    a = np.asarray(im)[:, :int(u) + 20]; ys = np.nonzero(a.any(1))[0]; a = a[ys[0]:ys[-1] + 1]; k = 4 * 262 * high / a.shape[0]; a = cv2.resize(a, None, fx=k, fy=k, interpolation=cv2.INTER_AREA); return a.astype(np.float32) / 255, 4 * 262.
def stencil(text, high, u, v, u0, v0, on, alpha):
    a, ppm = letters(text, high); s = cv2.remap(a, ((u - u0) * ppm).astype(np.float32), ((v0 - v) * ppm).astype(np.float32), cv2.INTER_AREA, borderMode=cv2.BORDER_CONSTANT, borderValue=0); s = blur(s.astype(np.float32), .45); return s * on * alpha * np.clip(1.35 - 1.1 * S(sml * .5 + mid * .5, .42, .72), .12, 1)
front, back = (nz < -.9) & (G["green"] > .5), (nz > .9) & (G["green"] > .5); mark = stencil("DIESEL", .094, x, y, .045, .955, front & (z < -.40), .74) + stencil("6 kW 230 V", .070, -x, y, -.56, .960, back & (z > .5), .66); mark = np.clip(mark, 0, 1); col = lerp(col, one(L8(188, 176, 140)) * (.75 + .4 * mid)[..., None], mark); rough = lerp(rough, np.full_like(rough, .66), mark)
tick_('paint')
# --- damage: how deep it goes at this place (mm from the rim for edges, noise for scars)
handled = np.clip(.55 + .9 * S(1.25 - y, 0, 1.0) + .5 * (z < -.40), 0, 1.6); amp = 23 * S(.50 * mid + .50 * sml, .46, .82) * handled * (.65 + .7 * big); amp = np.where(G["steel"] > .5, amp * .7 + 2, amp); amp = np.where(slim, amp * .28, amp); d_ = amp - rub - 2.5 * (fine - .5)
scar = .50 * mid + .34 * sml + .16 * fine + .035 * (y < .42); ed = np.maximum(S(d_, 0, 4), S(scar, .765, .79) * wall); prim = np.maximum(S(d_ + np.where(slim, 1., 5.), 0, 4), S(scar, .735, .757) * wall) * paint; ed = ed * paint
# rust that creeps up from the lower seam and lifts the paint
seam = .20 * S(mid * .6 + big * .4, .36, .84) * (.5 + .9 * sml) - (y - .150); low = S(seam, 0, .02) * wall * is_("green", "grey"); lift = S(seam + .013, 0, .012) * wall * is_("green", "grey")
# round every bolt, and a tear below it
l = blur(lum(s2l(c0[..., :3])), .6); bh = (cv2.morphologyEx(l, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (15, 15))) - l) / np.maximum(l, .02); q = ((bh > .30) & (dist < 1) & (is_("green", "red", "grey") > .5)).astype(np.uint8); n_, lb, st, ce = cv2.connectedComponentsWithStats(q); bolt = np.zeros((N, N), np.float32); tear = np.zeros((N, N), np.float32); R = np.random.default_rng(8); B = []; box = {}
for i in range(1, n_):
    w, hh, ar = st[i, 2], st[i, 3], st[i, 4]
    if not (9 <= ar <= 190 and .55 < w / hh < 1.8 and ar > .5 * w * hh): continue
    cx, cy = ce[i]; cx, cy = int(cx), int(cy); k = wide[cy, cx]; bx = box.get(k)
    if bx is None: v_, u_ = np.nonzero(ids == k); bx = box[k] = (np.ptp(u_), np.ptp(v_)) if len(u_) else (0, 0)
    if min(bx) < 44: continue                                  # slats and rails have no bolts, only specks
    p = pos[cy, cx]; r0 = float(math.sqrt(ar / math.pi) / sc[cy, cx]); B.append((p.round(2).tolist(), round(r0 * 1000))); s_ = np.s_[max(cy - 90, 0):cy + 90, max(cx - 90, 0):cx + 90]; me = wide[s_] == k; dd = np.sqrt(((pos[s_] - p) ** 2).sum(2)); bolt[s_] = np.maximum(bolt[s_], me * S(r0 * (1.5 + 1.5 * sml[s_]) - dd, -.002, .006))
    L_ = float(R.uniform(.06, .20)); v = (float(p[1]) - y[s_]) / L_; hz = np.abs(h[s_] - h[cy, cx]); tear[s_] = np.maximum(tear[s_], me * wall[s_] * (v > 0) * np.clip(1 - v, 0, 1) ** .7 * S(r0 * (.95 - .5 * v) * (.7 + .6 * rain[s_]) - hz, -.002, .005))
print(len(B), "bolts", B[:14])
# tears below chips at the upper rims and below the louvres
below = np.maximum(np.exp(-np.maximum(1.062 - y, 0) / .16) * is_("green"), np.exp(-np.maximum(.365 - y, 0) / .10) * (y < .366) * (x > .03) * (x < .57) * (np.abs(nz) > .9) * G["green"] * 1.15); run = S(rain * .8 + sml * .2 + .26 * below, .80, .98) * wall * np.clip(below * 1.5, 0, 1) * (dist < 40)
rst = np.clip(np.maximum.reduce([low, .85 * bolt, .62 * tear, .55 * run]), 0, 1); film = np.clip(np.maximum(.75 * tear, .7 * run), 0, 1) * (1 - low)
prim_c = K(one(L8(103, 60, 44)), 1 - G["red"]) + K(one(L8(104, 101, 92)), G["red"]); prim = np.maximum(prim, lift); col = lerp(col, K(prim_c, .72 + .5 * mid), prim * .92); rough = lerp(rough, np.full_like(rough, .72), prim); hgt = hgt - .5 * prim
s1 = M.FIT("Metal021", 1024); ln = lum(s1["col"]); ln = cv2.remap(ln.astype(np.float32), tri(a_ / .5 * 1024), tri(b_ / .5 * 1024), cv2.INTER_LINEAR); ln = ln / ln.mean(); r4 = M.FIT("Rust004", 1024); rc = cv2.remap(r4["col"].astype(np.float32), tri(a_ / .42 * 1024), tri(b_ / .42 * 1024), cv2.INTER_LINEAR); rc = rc / np.maximum(lum(rc)[ids > 0].mean(), 1e-4); rcol = lerp(one((.050, .026, .015)), np.clip(rc, 0, 3) * .031, np.full((N, N), .55, np.float32)); rcol = K(rcol, .55 + .9 * sml * (.5 + big))
bare = S(.45 * sml + .3 * fine + .5 * np.exp(-rub / 5.), .50, .74); chip = lerp(rcol, K(one((.150, .142, .130)), .6 + .4 * ln), bare); col = lerp(col, chip, ed); rough = lerp(rough, .84 - .44 * bare, ed); met = lerp(met, .88 * bare, ed); hgt = hgt - .9 * ed
col = lerp(col, lerp(rcol, col * np.array([.62, .36, .22], np.float32), film), rst); rough = lerp(rough, np.full_like(rough, .88), rst * .9); met = met * (1 - rst); hgt = hgt + (.5 * sml - .2) * low
tick_('damage')
# --- parts without paint
br = G["brass"]; p_ = S(.5 * mid + .5 * sml, .35, .9) * .8; col = lerp(col, lerp(one((.200, .128, .058)), one((.056, .040, .024)), p_), br); rough = lerp(rough, .36 + .28 * p_, br); met = lerp(met, .9 - .5 * p_, br)
dk = G["dark"]; col = lerp(col, K(one((.021, .019, .016)), .6 + .8 * sml), dk); rough = lerp(rough, np.full_like(rough, .86), dk); met = met * (1 - dk); ru = G["rust"]; col = lerp(col, lerp(rcol * .9, K(one((.060, .056, .050)), .6 + .4 * ln), S(sml, .45, .8) * .7), ru); rough = lerp(rough, .80 - .25 * S(sml, .45, .8), ru); met = lerp(met, .5 * S(sml, .45, .8), ru)
pp = G["pipe"]; hot = S(y, 1.05, 1.5); pc = lerp(rcol * 1.1, K(one((.050, .044, .042)), .7 + .5 * mid), S(.6 * mid + .4 * sml, .40, .75)); col = lerp(col, pc, pp); rough = lerp(rough, .70 + .1 * mid, pp); met = lerp(met, .25 * (1 - hot), pp)
# --- dials on the panel, black lever
for cx_ in (-.32, -.22):
    r = np.hypot(x - cx_, y - 1.04); on = (nz < -.8) & (z < -.560) & (r < .047) & (dist < 6); an = np.arctan2(y - 1.04, x - cx_); f_ = on * S(.0315 - r, -.002, .002); tick = np.abs((an * 8 / (1.5 * math.pi) - .333) % 1 - .5) < .16; tick = tick & (r > .020) & (r < .029) & ~((an < -.9) & (an > -2.25)); aim = 2.1 if cx_ < -.27 else .7; nd = (np.abs((x - cx_) * math.sin(aim) - (y - 1.04) * math.cos(aim)) < .0022) & ((x - cx_) * math.cos(aim) + (y - 1.04) * math.sin(aim) > -.006) & (r < .025); rimc = on * (1 - f_)
    col = lerp(col, one((.030, .029, .027)), rimc.astype(np.float32)); met = np.where(on, 0, met); col = lerp(col, K(one((.44, .40, .30)), .75 + .35 * mid), f_); col = lerp(col, one((.02, .018, .016)), (np.maximum(tick, nd) * f_).astype(np.float32) * .85); rough = np.where(on, .34 + .3 * S(sml, .5, .9), rough)
# --- what the work leaves: soot, fuel, grease, mud, dust
gone = np.hypot(x - .62, z - .36); soot = np.where(pp > .5, S(y + .22 * (mid - .5) + .10 * (sml - .5), 1.30, 1.56) * .95, 0) + (pp < .5) * up * (y > 1.0) * S(.30 * (.55 + .9 * mid) - gone, 0, .20) * .85 + (pp < .5) * (G["red"] > .5) * S(.34 - np.hypot(x - .62, z - .02) + .12 * (mid - .5), 0, .30) * .5; soot = np.clip(soot, 0, .95); col = lerp(col, K(one((.013, .012, .011)), .7 + .6 * sml), soot); rough = lerp(rough, np.full_like(rough, .93), soot); met = met * (1 - soot)
wob = .014 * (rain2 - .5) + .010 * (sml - .5); xf = np.abs(x - .55 + wob); reach = S(y, 1.02, 1.30); wet = (G["red"] > .5) * S(.034 + .024 * reach + .050 * S(y, 1.36, 1.44) + .022 * (rain - .5) - xf, -.004, .010) * np.where(z < -.295, 1, .8); down = (G["green"] > .5) * (nz < -.9) * S(.012 + .030 * S(y, .70, 1.05) - np.abs(x - .565 + wob * 1.4), -.004, .010) * S(y + .25 * (rain - .5), .52, .80); drip = (G["green"] > .5) * (nz < -.9) * S(.010 - np.abs(x - .470 + wob), -.002, .006) * S(y, .80, .98); wet = np.clip(np.maximum.reduce([wet * (.78 + .22 * S(sml * .5 + rain2 * .5, .3, .6)), .8 * down, .7 * drip]), 0, 1)
col = lerp(col, col * np.array([.26, .22, .17], np.float32) + np.array([.005, .004, .002], np.float32), wet); rough = lerp(rough, .20 + .12 * sml, wet * .9); hgt = hgt * (1 - .6 * wet)
panel = (z < -.50) * (x < -.12) * (y > .72) * (y < 1.15); hand = panel * np.clip(S(.17 * (.45 + .9 * mid) - np.hypot((x + .455) * .9, (y - .87) * .8), 0, .07) + .75 * S(.055 * (.3 + 1.1 * sml) - np.abs(y - .765), 0, .03) + .5 * S(.05 * mid - np.abs(x + .17), 0, .03), 0, 1); col = lerp(col, col * np.array([.50, .45, .38], np.float32), hand * .85); rough = lerp(rough, .27 + .2 * fine, hand * .85)
gr = np.exp(-(nook / 9.) ** 2) * (.5 + .5 * mid); col = K(col, 1 - .45 * gr); rough = rough + .12 * gr; ao = np.clip(o0, 0, 1); col = K(col, .48 + .52 * ao)
mud = S(.55 * sml + .45 * mid + 2.6 * (.135 - y), .56, .80) * np.where(y < .5, 1, 0) * np.where(up, .8, 1) * .9; col = lerp(col, K(one((.066, .049, .033)), .65 + .7 * sml), mud * .85); rough = lerp(rough, np.full_like(rough, .94), mud); met = met * (1 - mud)
du = upf * (.30 + .45 * S(big + .4 * (sml - .5), .3, .75)) * (1 - wet) * (1 - .6 * soot); col = lerp(col, K(one((.135, .120, .098)), .75 + .5 * sml), du * .55); rough = lerp(rough, np.full_like(rough, .92), du * .7); met = met * (1 - .8 * du)
tick_('dirt')
# --- out
keep = (wide == 0) | cv2.dilate(emi.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool); old = s2l(c0[..., :3]); col = np.where(keep[..., None], old, np.clip(col, 0, 1)).astype(np.float32); smo = np.where(keep, m0[..., 3], np.clip(1 - rough, .04, .85)); met = np.where(keep, m0[..., 0], np.clip(met, 0, 1)); nn = add_normal(n0[..., :3] * 2 - 1, slope(blur(hgt.astype(np.float32), .5), .20), 1.); nn[keep] = (n0[..., :3] * 2 - 1)[keep]
rest = (wide == 0) & (lum(old) > .002); col[rest] = col[rest] * .72; O = NEW + NAME + "/" + NAME; al = [c0[..., 3:]] if c0.shape[2] == 4 else []
write(O + "_BaseColor.png", q8(np.dstack([l2s(np.clip(col, 0, 1))[..., ::-1]] + al))); write(O + "_Normal.png", q8(np.dstack([(nn * .5 + .5)[..., ::-1]] + ([n0[..., 3:]] if n0.shape[2] == 4 else [])))); write(O + "_MetallicSmoothness.png", q8(np.dstack([m0[..., 2], m0[..., 1], met, smo])))
print("mean", (l2s(old[ids > 0].mean(0)) * 255).round(), "->", (l2s(col[ids > 0].mean(0)) * 255).round()); show("../look/m_%s.jpg" % NAME, cv2.resize(np.hstack([old, col]).astype(np.float32), (2048, 1024), interpolation=cv2.INTER_AREA)); credits((DH_WORK + "/work/cabin/tex/credits.json"))
tick_('written')
