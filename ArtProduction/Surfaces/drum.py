"""drum.py [look]   the rusty drum of the sheds, the yard and the fuel places: 200 litres, two rolled hoops, rims, dents, two bungs, a sheet of its own.
The old one wore three first materials (Iron, Oxide, Brass: red and shiny) and had no sheet. Same file, id and place of the mesh, same collider, three submeshes in the same order.
Writes into the overlay: ProceduralProps/RustyBarrel.asset, RustyBarrel.prefab, Production/Textures/DH_RUSTY_BARREL, Production/Materials/DH_RUSTY_BARREL.mat. Unity axes, metres."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re, shutil
from findpaint import *
import meshasset, secrets
from scipy.interpolate import RectBivariateSpline
GF = os.path.dirname(os.path.abspath(__file__)) + "/guids.json"
def guid(rel):
    """drawn once, kept in guids.json"""
    g = json.load(open(GF))
    if rel not in g: g[rel] = secrets.token_hex(16); json.dump(g, open(GF, "w"), indent=1, sort_keys=True)
    return g[rel]
PRJ = (DH_PROJECT + "/"); OV = (DH_WORK + "/work/cabin/"); NAME = "DH_RUSTY_BARREL"; TX = "Assets/Art/Production/Textures/%s/%s" % (NAME, NAME); MT = "Assets/Art/Production/Materials/%s.mat" % NAME; PP = "Assets/Art/ProceduralProps/RustyBarrel"
N = 2048; R0 = .287; C = 2 * pi * R0; H = 1096; LID, FLOOR_ = .878, .017; HOOPS = (.602, .302)
# section of the shell from the lid to the bottom, centimetres; rows: the points the mesh keeps
SEC = [(28.05, 87.8), (28.15, 88.9), (28.45, 89.4), (28.95, 89.5), (29.4, 89.2), (29.45, 88.4), (29.1, 87.8), (28.7, 87.2), (28.7, 84), (28.7, 78), (28.7, 70), (28.7, 63.2), (28.8, 62.4), (29.35, 61.4), (29.85, 60.6), (29.85, 59.8), (29.35, 59.0), (28.8, 58.0), (28.7, 57.2), (28.7, 50), (28.7, 42), (28.7, 33.2), (28.8, 32.4), (29.35, 31.4), (29.85, 30.6), (29.85, 29.8), (29.35, 29.0), (28.8, 28.0), (28.7, 27.2), (28.7, 19), (28.7, 10), (28.7, 2.5), (29.1, 1.75), (29.45, 1.15), (29.4, .35), (28.95, 0), (28.45, .1), (28.15, .6), (28.05, 1.7)]
KEEP = [0, 2, 4, 5, 7, 9, 10, 12, 14, 15, 17, 19, 20, 22, 24, 25, 27, 29, 30, 31, 33, 35, 38]; SIDES = 36
DENTS = ((.95, .455, .030, .105, .085, .3), (3.70, .765, .015, .070, .050, -.5), (2.45, .305, .011, .055, .034, 0), (5.25, .150, .017, .085, .055, .6), (4.45, .520, .008, .050, .070, 0))
def section():
    q = np.array(SEC) * .01; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]; return q, l
def shell(th, w):
    """points of the shell at the angles th and at the ways w along the section, metres; pushed in where it was hit"""
    q, l = section(); r, y = np.interp(w, l, q[:, 0]), np.interp(w, l, q[:, 1]); th, r, y = np.broadcast_arrays(th, r, y); hoop = sum(np.exp(-((y - k) / .012) ** 2) for k in HOOPS); d = np.zeros(th.shape)
    for t0, y0, deep, wa, wy, lean in DENTS: da = ((th - t0 + pi) % (2 * pi) - pi) * R0; dy = y - y0; da = da + lean * dy; e = np.sqrt((da / wa) ** 2 + (dy / wy) ** 2); d += deep * (np.exp(-e ** 2.5) - .10 * np.exp(-((e - 1.55) / .35) ** 2) + .10 * np.exp(-e ** 2) * np.exp(-((da * .8 + dy * .5) / .012) ** 2)) * (1 - .55 * hoop)
    d += .0016 * np.cos(2 * th + .6) + .0009 * np.cos(5 * th + 9 * y); rim = np.clip((y - .872) / .02, 0, 1); d += rim * (.0035 * np.exp(-(((th - 5.6 + pi) % (2 * pi) - pi) / .16) ** 2)); y = y - rim * .0050 * np.exp(-(((th - 5.6 + pi) % (2 * pi) - pi) / .13) ** 2); return np.stack([(r - d) * np.cos(th), y, (r - d) * np.sin(th)], -1)
def normals(P):
    """outside is where the radius grows; the first axis is the way down, the second goes round"""
    a = np.concatenate([P[:, -3:-1], P, P[:, 1:3]], 1); dt = np.gradient(a, axis=1)[:, 2:-2]; dw = np.gradient(P, axis=0); n = np.cross(dt, dw); n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-12); m = len(P) // 2; s = np.sign((n[m] * P[m] * [1, 0, 1]).sum(1).mean()); return n * s
class Drum(Thing):
    """where every texel lies: the shell as a strip as wide as the sheet, lid and bottom as round pieces, the bungs small beside them"""
    def __init__(s):
        s.N, s.name, s.key = N, NAME, "Drum"; s.pos = np.zeros((N, N, 3), np.float32); s.nrm = np.zeros((N, N, 3), np.float32); s.part = np.full((N, N), -1, np.int32); s.names = ["shell", "lid", "floor", "bung", "vent"]; q, l = section(); s.long = l[-1]; k = 4; hh, ww = H // k, N // k
        th = (np.arange(ww) + .5) / ww * 2 * pi; w = np.linspace(0, l[-1], hh); s.fine = shell(np.append(th, th[0] + 2 * pi)[None], w[:, None]); s.fn = normals(s.fine)[:, :-1]; up = lambda a: np.stack([cv2.resize(np.hstack([a[:, -4:], a, a[:, :4]])[..., i].astype(np.float32), (N + 8 * k, H), interpolation=cv2.INTER_CUBIC)[:, 4 * k:-4 * k] for i in range(3)], 2)
        s.pos[:H], s.nrm[:H], s.part[:H] = up(s.fine[:, :-1]), up(s.fn), 0; s.th = np.arctan2(s.pos[..., 2], s.pos[..., 0]); s.ppm = 1100.; Y, X = np.mgrid[:N, :N].astype(np.float32); s.at = dict(lid=(326, H + 330), floor=(982, H + 330), bung=(1390, H + 80), vent=(1390, H + 200)); s.rad = dict(lid=.2805, floor=.2805, bung=.044, vent=.024)
        for i, n in enumerate(s.names[1:], 1): (cx, cy), r = s.at[n], s.rad[n]; m = np.hypot(X - cx, Y - cy) < (r + .009) * s.ppm; g = -1 if n == "floor" else 1; s.part[m] = i; s.pos[m] = np.stack([(X - cx) / s.ppm * g, np.full_like(X, dict(lid=LID, floor=FLOOR_).get(n, LID + .012)), -(Y - cy) / s.ppm], 2)[m]; s.nrm[m] = (0, g, 0)
        for n, at, i in (("bung", BUNG, 3), ("vent", VENT, 4)): m = s.part == i; s.pos[m] += np.array([at[0], 0, at[1]], np.float32)
        s.sel = s.part >= 0; s.on = s.sel; s.wide = s.sel.astype(np.int32); s.sc = np.full((N, N), s.ppm, np.float32); s.nrm /= np.maximum(np.linalg.norm(s.nrm, axis=2, keepdims=True), 1e-6); s.x, s.y, s.z = (s.pos[..., i] for i in range(3)); s.nx, s.ny, s.nz = (s.nrm[..., i] for i in range(3)); s.o0 = np.ones((N, N), np.float32)
BUNG, VENT = (.185, .055), (-.200, -.050)
def mesh(s):
    """what the game draws: 36 sides, fewer rows where the section is straight; the hoops and rims keep theirs"""
    q, l = section(); th = np.linspace(0, 2 * pi, SIDES + 1); w = l[KEEP]; P = shell(th[None], w[:, None]); hh, ww = s.fn.shape[:2]; F = np.concatenate([s.fn[:, -8:], s.fn, s.fn[:, :8]], 1); n = np.stack([RectBivariateSpline(np.linspace(0, l[-1], hh), (np.arange(-8, ww + 8) + .5) / ww * 2 * pi, F[..., i], kx=1, ky=1)(w, th) for i in range(3)], 2); n /= np.linalg.norm(n, axis=2, keepdims=True); s.low = (th, w, n)
    Q = np.stack(np.broadcast_arrays(th[None] / 2 / pi, 1 - (w[:, None] / l[-1] * (H - 1) + .5) / N), 2); V, Nn, U, T = [P.reshape(-1, 3)], [n.reshape(-1, 3)], [Q.reshape(-1, 2)], [G.grid(SIDES + 1, len(w))]; k = [P.shape[0] * P.shape[1]]
    def disc(name, ring, up, middle=None):
        """a flat round piece; middle: height and radius of an inner ring, so that lids are a little hollow"""
        (cx, cy), g = s.at[name], -1 if name == "floor" else 1; c = np.array([0, ring[0, 1], 0]) if name in ("lid", "floor") else np.array([dict(bung=BUNG, vent=VENT)[name][0], ring[0, 1], dict(bung=BUNG, vent=VENT)[name][1]]); rows = [ring] + ([c + (ring - c) * [middle[1], 1, middle[1]] + [0, middle[0], 0]] if middle else []); m = len(ring); c1 = c + [0, middle[0] if middle else 0, 0]; p = np.concatenate(rows + [c1[None]]); o = p - [c[0], 0, c[2]]; uv = np.c_[(cx + .5 + o[:, 0] * g * s.ppm) / N, 1 - (cy + .5 - o[:, 2] * s.ppm) / N]; t = []
        for j in range(len(rows) - 1): a = np.arange(m) + j * m; b = np.roll(np.arange(m), -1) + j * m; t += [np.c_[a, b, b + m], np.c_[a, b + m, a + m]]
        a = np.arange(m) + (len(rows) - 1) * m; t.append(np.c_[a, np.roll(a, -1), np.full(m, len(p) - 1)]); return p, np.tile([0., g, 0], (len(p), 1)), uv, np.concatenate(t)
    def add(p, n_, uv, t): V.append(p); Nn.append(n_); U.append(uv); T.append(t + k[0]); k[0] += len(p); return len(T) - 1
    lid = P[0, :-1] * [1, 0, 1] + [0, LID, 0]; add(*disc("lid", lid, 1, (-.004, .55))); bot = P[-1, :-1] * [1, 0, 1] + [0, FLOOR_, 0]; add(*disc("floor", bot, -1, (.004, .55))); parts = [list(range(3))]
    for name, at, r, hi, m in (("bung", BUNG, .036, .013, 12), ("vent", VENT, .017, .010, 9)):
        a = np.linspace(0, 2 * pi, m, endpoint=False); ring = lambda rr, y: np.c_[at[0] + rr * np.cos(a), np.full(m, y), at[1] + rr * np.sin(a)]; low, top = ring(r * 1.16, LID - .004), ring(r, LID - .004 + hi); (cx, cy) = s.at[name]; uv = lambda p, f: np.c_[(cx + .5 + (p[:, 0] - at[0]) * f * s.ppm) / N, 1 - (cy + .5 - (p[:, 2] - at[1]) * f * s.ppm) / N]
        n_ = np.c_[np.cos(a), np.full(m, .45), np.sin(a)]; n_ /= np.linalg.norm(n_, axis=1, keepdims=True); i = np.arange(m); j = np.roll(i, -1); side = add(np.r_[low, top], np.r_[n_, n_], np.r_[uv(low, 1.05), uv(top, 1.)], np.r_[np.c_[i, j, j + m], np.c_[i, j + m, i + m]]); face = add(*disc(name, top, 1)); parts.append([side, face])
    V, Nn, U = np.concatenate(V), np.concatenate(Nn), np.concatenate(U); subs = []
    for g in parts: t = np.concatenate([T[i] for i in g]); c = np.cross(V[t[:, 1]] - V[t[:, 0]], V[t[:, 2]] - V[t[:, 0]]); bad = (c * Nn[t].sum(1)).sum(1) < 0; t = np.where(bad[:, None], t[:, [0, 2, 1]], t); subs.append(t[np.linalg.norm(c, axis=1) > 1e-10])
    return V, Nn, U, subs
def wrap(f, a, *k):
    """a filter over the strip that knows that left and right belong together"""
    m = 96; b = a.astype(np.float32).copy(); b[:H] = f(np.hstack([a[:H, -m:], a[:H], a[:H, :m]]).astype(np.float32), *k)[:, m:-m]; b[H:] = f(a[H:].astype(np.float32), *k); return b
def paint(s):
    P = s; sh, lid, flo, bg, vt = (P.part == i for i in range(5)); bung = bg | vt; flat = lid | flo; a = np.where(sh, (np.arange(N)[None] + .5) / N * C, P.x + 2.).astype(np.float32); b = np.where(sh, 3. - P.y, 3. - P.z).astype(np.float32); y = P.y; big, mid, sml, fin, ff = P.n3(.26, 1), P.n3(.070, 2), P.n3(.020, 3), P.n3(.0062, 4), P.n3(.0024, 5, 2); streak = P.n3(.011, 6, 3, (1, .05, 1)); broad = P.n3(.045, 7, 3, (1, .12, 1)); hoop = sum(np.exp(-((y - k) / .0085) ** 2) for k in HOOPS) * sh; under = sum(np.where(y < k, np.exp(-(k - .010 - y).clip(0) / .035), 0) for k in HOOPS + (.875,)) * sh; q, l = section(); w = np.zeros((N, N), np.float32); w[:H] = np.linspace(0, l[-1], H)[:, None]; rim = np.clip(S(.050 - w, 0, .012) + S(w - (l[-1] - .046), 0, .012), 0, 1) * sh; foot = np.clip(1 - y / .14, 0, 1) * sh
    # where it was hit the paint sprang off along the edge of the dent; the welded seam runs from rim to rim
    hit = np.zeros((N, N), np.float32); core = hit.copy()
    for t0, y0, deep, wa, wy, lean in DENTS: da = ((a / R0 - t0 + pi) % (2 * pi) - pi) * R0 + lean * (y - y0); e = np.hypot(da / wa, (y - y0) / wy); hit = np.maximum(hit, np.exp(-((e - .95) / .22) ** 2) * min(1, deep / .02) * sh); core = np.maximum(core, S(1.1 - e, 0, .6) * sh)
    seam_ = np.abs(a - 1.31 + .0016 * (mid - .5)); seam = S(.0042 - seam_, -.0012, .0016) * sh * (y < .872) * (y > .022); near = np.exp(-(seam_ / .012) ** 2) * sh; r = np.hypot(P.x, P.z)
    f = .40 * big + .30 * mid + .20 * sml + .10 * fin + .30 * hoop + .42 * rim + .30 * foot ** 1.3 + .20 * hit + .16 * near + .12 * under * (streak - .2) + .20 * S(broad, .62, .85) - .02; f = np.where(lid, .44 * big + .28 * mid + .18 * sml + .10 * fin + .10 + .30 * S(r, .245, .277) + .16 * np.exp(-((r - .200) / .010) ** 2), f); f = np.where(flo | bung, .80, f); M_ = S(f, .575, .635); M_ = np.where(sh | lid, M_, 1.).astype(np.float32); rim_ = np.clip(wrap(blur, M_, 2.2) - M_, 0, 1); halo = np.clip(wrap(blur, M_, 9.) * 1.25, 0, 1)
    # rust that ran down: every bare place feeds the lines below it
    feed = M_[:H] * S(streak[:H], .50, .74); run = np.zeros_like(feed); acc = np.zeros(N, np.float32)
    for i in range(H): acc = np.maximum(acc * .9915, feed[i]); run[i] = acc
    runs = np.zeros((N, N), np.float32); runs[:H] = cv2.GaussianBlur(np.hstack([run[:, -16:], run, run[:, :16]]), (0, 0), 1.3)[:, 16:-16] * (.35 + .65 * S(streak[:H], .38, .7)); runs = runs * (1 - M_)
    # colours: photographs of rust turned to an even dark brown, paint that has gone chalky
    A, B = P.take("Rust004", C / 2, a, b), P.take("Rust002", C / 3, a, b); tone = lambda t, c: np.clip(t["col"] / np.maximum(t["col"][P.sel].mean(0), 1e-4), .25, 2.6) * rgb(*c); pick = S(.6 * mid + .4 * sml, .42, .60); rust = mix(tone(A, (.086, .048, .030)), pick, tone(B, (.106, .057, .034))); rust = lerp(rust, K(np.ones_like(rust) * rgb(1.42, .92, .66), lum(rust)), .38 + .30 * S(rust[..., 0], .12, .26)); rust = K(rust, .74 + .52 * big); rust = mix(rust, S(.6 * fin + .4 * sml, .62, .82) * .55, on3(P, (.060, .034, .023))); old = np.clip(.10 + .55 * S(y, .15, .88) * sh + .8 * (big - .5) + .30 * (mid - .5) + .15 * lid, 0, 1)
    pa = mix(on3(P, (.070, .118, .148)), old, on3(P, (.190, .232, .240))); pa = K(pa, .84 + .20 * mid + .14 * (ff - .5) + .10 * (broad - .5)); scr = P.scratch(260, .030, 31); pa = mix(pa, S(P.n3(.0050, 21, 2), .70, .82) * .5, on3(P, (.105, .080, .060)), halo * (1 - M_) * .46, pa * rgb(.80, .60, .45), np.clip(runs, 0, 1) * .80, K(on3(P, (.105, .054, .030)), .8 + .5 * streak), scr * .6, on3(P, (.255, .250, .235)))
    # a label was torn off between the hoops: the paint below it kept its colour, some paper stayed
    lx, ly = np.abs(a - .56 + .02 * (y - .45)), np.abs(y - .452 - .015 * (a - .56)); inl = np.maximum(lx - .105, ly - .074); ghost = S(-inl, -.0008, .0008) * sh; paper = ghost * S(.50 * P.n3(.030, 24, 3) + .22 * sml + .55 * np.exp(-np.abs(inl) / .016), .52, .56); pa = mix(pa, ghost * .55, pa * rgb(.62, .72, .80)); paper = paper * (1 - M_); pap = K(mix(on3(P, (.40, .355, .265)), S(mid, .4, .7) * .6, on3(P, (.24, .185, .120))), .80 + .30 * ff); pa = mix(pa, paper, pap)
    col = mix(pa, M_, rust, rim_ * .55, on3(P, (.045, .030, .022))); bare = S(.62 * fin + .30 * sml + .30 * hoop + .16 * rim, .74, .92) * np.clip(hoop * 1.2 + rim * .8 + bung * .6, 0, 1); steel = K(on3(P, (.150, .130, .112)), .7 + .6 * ff); col = mix(col, bare * .8, steel); col = mix(col, seam * .30 * (1 - M_), pa * .7)
    # the lid holds water and needles, the foot stands in mud
    pud = S(.62 * big + .38 * mid + .22 * S(r, .17, .27), .50, .62) * lid; edge = np.exp(-((.62 * big + .38 * mid + .22 * S(r, .17, .27) - .51) / .014) ** 2) * lid; col = mix(col, pud * .45, on3(P, (.050, .040, .029)), edge * .55, on3(P, (.034, .024, .018)))
    im = np.zeros((N, N), np.uint8); rg = np.random.default_rng(3); cx, cy = P.at["lid"]
    for _ in range(150): t, d = rg.uniform(0, 2 * pi), .275 * rg.uniform() ** .28 * P.ppm; q_ = rg.uniform(0, 2 * pi); n_ = rg.uniform(.012, .034) * P.ppm; X, Y = cx + d * math.cos(t), cy + d * math.sin(t); cv2.line(im, (int(X * 16), int(Y * 16)), (int((X + n_ * math.cos(q_)) * 16), int((Y + n_ * math.sin(q_)) * 16)), int(rg.uniform(110, 255)), 2, cv2.LINE_AA, 4)
    nd = im.astype(np.float32) / 255 * lid; col = mix(col, nd * .85, K(on3(P, (.150, .082, .040)), .6 + .8 * sml))
    mud = S(.42 * mid + .30 * sml + .10 * fin + 4.2 * (.055 - y), .42, .62) * sh; spl = Place.specks(P, a * 1.6 / C, y + .3, np.clip((.26 - y) / .26, 0, 1) ** 1.7 * (.35 + .65 * S(big, .3, .7)) * .8, 5) * sh; film = np.clip(foot * .5 * (.5 + mid), 0, .6); dry = K(on3(P, (.150, .112, .074)), .70 + .55 * sml); col = mix(col, film, col * .35 + on3(P, (.135, .102, .069)) * .65, np.clip(mud * .9 + spl * .7, 0, .95), dry)
    ao = np.where(sh, 1 - .55 * np.exp(-np.abs(w - .050) / .010) * (w > .044) - .30 * sum(np.exp(-np.abs(y - k + .015) / .010) for k in HOOPS) - .30 * np.exp(-y / .06), 1.); ao = np.where(lid, .92 - .50 * np.exp(-(.2805 - r).clip(0) / .016), ao); ao = np.where(flo, .25, np.where(bung, .85, ao)).astype(np.float32); ao = np.clip(ao, .15, 1); col = K(col, .60 + .40 * ao)
    rough = .60 + .10 * (mid - .5) - .10 * core * .3; rough = rough + (.88 + .06 * (ff - .5) - rough) * M_; rough = rough + (.92 - rough) * paper; rough = rough + (.46 - rough) * bare * .8; rough = rough + (.62 - rough) * pud * .5; rough = rough + (.95 - rough) * np.clip(mud + spl * .7, 0, 1); met = np.clip(bare * .75, 0, 1) * (1 - np.clip(mud + spl, 0, 1))
    h = (1 - M_) * .00030 + .00022 * paper + seam * .0011 + .0010 * (P.n3(.050, 26, 2) - .5) + .00050 * nd + .0011 * np.clip(mud, 0, 1) * (.6 + .4 * sml) + M_ * .00028 * (P.n3(.0036, 27, 3) - .5) * 2 + np.where(lid, .0022 * np.exp(-((r - .200) / .007) ** 2) + .0012 * np.exp(-((r - .120) / .006) ** 2), 0); h = np.where(bg, .004 * S(.034 - np.hypot(P.x - BUNG[0], P.z - BUNG[1]), -.002, .002) - .0045 * S(.022 - np.hypot(P.x - BUNG[0], P.z - BUNG[1]), -.001, .001) * (np.abs(P.x - BUNG[0]) > .0032), h); h = np.where(vt, .002 * S(.015 - np.hypot(P.x - VENT[0], P.z - VENT[1]), -.002, .002), h)
    # finer shape than the mesh has: hoops, rims and dents go into the normal map
    n = np.zeros((N, N, 3), np.float32) + rgb(0, 0, 1); th, wv, ln = P.low; Wn = np.clip((np.arange(H)) / (H - 1) * l[-1], 0, l[-1]); Tn = (np.arange(N) + .5) / N * 2 * pi; low = np.stack([RectBivariateSpline(wv, th, ln[..., i], kx=1, ky=1)(Wn, Tn) for i in range(3)], 2); low /= np.linalg.norm(low, axis=2, keepdims=True); t_ = np.stack([-np.sin(Tn), np.zeros(N), np.cos(Tn)], 1)[None]; t_ = t_ - low * (t_ * low).sum(2, keepdims=True); t_ /= np.linalg.norm(t_, axis=2, keepdims=True); bt = np.cross(low, t_); bt *= np.sign(-(bt * np.gradient(P.pos[:H], axis=0)).sum(2, keepdims=True).mean()); g = np.stack([(P.nrm[:H] * v).sum(2) for v in (t_, bt, low)], 2); n[:H] = g / np.linalg.norm(g, axis=2, keepdims=True); photo = (A["nor"] * (1 - pick)[..., None] + B["nor"] * pick[..., None]); photo = photo * [.75, .75, 1]; photo = np.where((M_ > .02)[..., None], photo * [1, 1, 1] * np.dstack([M_, M_, np.ones_like(M_)]), rgb(0, 0, 1)); hs = P.relief(h.astype(np.float32)); n = add_normal(add_normal(n, hs, 1.), (photo / np.linalg.norm(photo, axis=2, keepdims=True)).astype(np.float32), 1.)
    # beyond the pieces: the nearest texel
    iy, ix = edt(~P.sel, return_distances=False, return_indices=True); pad = lambda v: np.asarray(v, np.float32)[iy, ix]; col, n, rough, met, ao = pad(np.clip(col, 0, 1)), pad(n), pad(rough), pad(met), pad(ao); n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6); O = OV + TX; os.makedirs(os.path.dirname(O), exist_ok=True); write(O + "_BaseColor.png", q8(l2s(col))[..., ::-1]); write(O + "_Normal.png", q8(n * .5 + .5)[..., ::-1]); half = lambda v: cv2.resize(v, (1024, 1024), interpolation=cv2.INTER_AREA); me, sm, o_ = half(met), half(1 - np.clip(rough, .08, .97)), half(ao); write(O + "_MetallicSmoothness.png", q8(np.dstack([me, me, me, sm]))); write(O + "_Occlusion.png", q8(np.dstack([o_] * 3)))
    print("mean colour", (l2s(col[P.sel].mean(0)) * 255).round(), "rust %.0f %%, runs %.0f %%, paper %.1f %%" % (100 * M_[sh].mean(), 100 * (runs[sh] > .2).mean(), 100 * paper[sh].mean()), flush=True); show("../look/m_%s.jpg" % NAME, np.hstack([half(col[..., i]) for i in range(0)] + [cv2.resize(col, (1024, 1024), interpolation=cv2.INTER_AREA), cv2.resize((n * .5 + .5) ** 2.2, (1024, 1024), interpolation=cv2.INTER_AREA)]))
def files(V, Nn, U, subs):
    """mesh, prefab, material and the .meta files of the overlay"""
    os.makedirs(OV + os.path.dirname(PP), exist_ok=True); os.makedirs(OV + os.path.dirname(TX), exist_ok=True); print("mesh: %d points, %d triangles" % meshasset.write(PRJ + PP + ".asset", OV + PP + ".asset", V, Nn, U, subs)); shutil.copyfile(PRJ + PP + ".asset.meta", OV + PP + ".asset.meta"); shutil.copyfile(PRJ + PP + ".prefab.meta", OV + PP + ".prefab.meta")
    like = "DH_FIRE_BUCKET"; T1 = "Assets/Art/Production/Textures/%s/%s" % (like, like); ids = {}
    for k in ("_BaseColor.png", "_Normal.png", "_MetallicSmoothness.png", "_Occlusion.png"):
        m = open(PRJ + T1 + k + ".meta", encoding="utf-8").read(); old = re.search(r"guid: (\w+)", m).group(1); ids[old] = guid(TX + k); a, z = m.split("    buildTarget: Standalone\n"); e = z.index("  spriteSheet:"); p = z[:e]; size = 1024 if k[1] in "MO" else 2048
        for q, v in (("maxTextureSize", size), ("textureFormat", 27 if "Normal" in k else 25), ("compressionQuality", 100), ("overridden", 1)): p = re.sub(r"^(\s*)%s: .*$" % q, r"\g<1>%s: %d" % (q, v), p, count=1, flags=re.M)
        open(OV + TX + k + ".meta", "w", encoding="utf-8", newline="\n").write((a + "    buildTarget: Standalone\n" + p + z[e:]).replace(old, ids[old]))
    d = os.path.dirname(TX) + ".meta"; m = open(PRJ + os.path.dirname(T1) + ".meta", encoding="utf-8").read(); open(OV + d, "w", encoding="utf-8", newline="\n").write(re.sub(r"guid: \w+", "guid: " + guid(d), m)); os.makedirs(OV + os.path.dirname(MT), exist_ok=True)
    m = open(PRJ + "Assets/Art/Production/Materials/%s.mat" % like, encoding="utf-8").read(); miss = [k for k in ids if k not in m]; assert not miss, miss
    for k, v in ids.items(): m = m.replace(k, v)
    open(OV + MT, "w", encoding="utf-8", newline="\n").write(m.replace("m_Name: " + like, "m_Name: " + NAME)); g = guid(MT); q = open(PRJ + "Assets/Art/Production/Materials/%s.mat.meta" % like, encoding="utf-8").read(); open(OV + MT + ".meta", "w", encoding="utf-8", newline="\n").write(re.sub(r"guid: \w+", "guid: " + g, q))
    f = open(PRJ + PP + ".prefab", encoding="utf-8").read(); n = 0
    for k in ("a96ebad6653d4d7438c595fd2025173a", "5f5c6e4133aa91d4199a25ebce63c198", "24ef3e077d2eb50479c4e32a2318a56c"): n += f.count(k); f = f.replace(k, g)
    assert n == 3, n; open(OV + PP + ".prefab", "w", encoding="utf-8", newline="\n").write(f); print("material", g)
if __name__ == "__main__":
    D = Drum(); X = mesh(D); lo, hi = X[0].min(0), X[0].max(0); print("from", lo.round(4), "to", hi.round(4), "triangles", [len(t) for t in X[3]]); files(*X); paint(D)
