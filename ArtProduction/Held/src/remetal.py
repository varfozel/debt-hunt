# remetal.py NAME...   real iron, tin, enamel and cork for finished props: same meshes, same UVs, same file names. The old sheets are a handful of flat colours with orange
# outlines; every colour becomes a material, the outlines become worn places. "info" as first word prints which colours a sheet has.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
from rewood import *
FIT = functools.lru_cache(40)(lambda n, k: {a: b for a, b in fit(src(n), k, k).items()})
L8 = lambda *c: s2l(np.array(c, np.float32) / 255)
# class of the old sheet: its colour, the material that takes its place
CAST, STEEL, RUST, BRASS, GLOW, ASH, TIN, ENAMEL, WHITE, SOOT, CORK, CARD = "cast steel rust brass glow ash tin enamel white soot cork card".split()
STONE, LEATHER, PAPER, RUBBER, CLOTH, BARK, CHIPS, BAKELITE, CANVAS, ROPE = "stone leather paper rubber cloth bark chips bakelite canvas rope".split()
# what grows or is woven keeps the hue of the old sheet and takes the surface of a real one: library name, metres for one repeat, roughness, contrast, share of its own hue
NATURAL = {STONE: ("rock_pitted_mossy", 1.1, .88, 1., .3), LEATHER: ("brown_leather", .32, .54, .8, .4), PAPER: ("Paper003", .30, .90, .8, .3), RUBBER: ("Rubber004", .20, .74, .5, 0.), CLOTH: ("hessian_230", .16, .93, .6, .2), BARK: ("bark_brown_02", .55, .92, 1., .6), CHIPS: ("WoodChips001", .8, .93, 1., .5), CANVAS: ("rough_linen", .42, .84, .7, .15), ROPE: ("hessian_230", .12, .95, .8, .3)}
# find: material, colour in the old sheet, and where two materials share a colour also its old metal and smoothness. GLOW stays as it was.
JOB = {
    "DH_IRON_STOVE": dict(find=((CAST, (45, 51, 50)), (CAST, (78, 76, 90)), (CAST, (66, 66, 74)), (STEEL, (112, 120, 122)), (STEEL, (124, 112, 112)), (RUST, (134, 80, 56)), (RUST, (112, 72, 56)), (BRASS, (206, 166, 96)), (GLOW, (255, 110, 30)), (ASH, (112, 110, 102))), dust=.24, edge=.8),
    "DH_PANTRY_SET": dict(find=((ENAMEL, (214, 198, 160)), (ENAMEL, (182, 170, 140)), (CARD, (182, 160, 112)), ("lacquer", (104, 34, 26)), ("lacquer", (84, 28, 22)), (TIN, (134, 142, 145)), (TIN, (126, 118, 118)), (RUST, (136, 78, 56)), (WHITE, (226, 224, 214)), (SOOT, (38, 42, 41)), (BRASS, (206, 166, 96)), (CORK, (72, 62, 36))), lacquer=(66, 70, 50), dust=.45, edge=.6),
    "DH_PANTRY_SET_V02": dict(find=((ENAMEL, (214, 198, 160)), (ENAMEL, (182, 170, 140)), (CARD, (182, 160, 112)), ("lacquer", (104, 34, 26)), ("lacquer", (84, 28, 22)), (TIN, (134, 142, 145)), (TIN, (126, 118, 118)), (RUST, (136, 78, 56)), (WHITE, (226, 224, 214)), (SOOT, (38, 42, 41)), (BRASS, (206, 166, 96)), (CORK, (72, 62, 36))), lacquer=(88, 46, 36), dust=.45, edge=.6),
    "DH_KETTLE": dict(find=(("lacquer", (72, 91, 101)), ("lacquer", (56, 65, 69)), ("char", (62, 65, 61)), (STEEL, (110, 117, 119)), (STEEL, (89, 90, 91)), (STEEL, (42, 42, 41)), (STEEL, (172, 172, 168)), (RUST, (127, 114, 111)), (RUST, (128, 84, 70)), (RUST, (165, 108, 92))), lacquer=(40, 61, 80), gloss=.25, dust=.12, edge=.6, chips=1., soot=.21, wood=True),
    "DH_WASHSTAND": dict(find=((WHITE, (212, 209, 194)), (WHITE, (196, 189, 167)), (WHITE, (144, 140, 128)), (SOOT, (31, 35, 37)), (STEEL, (93, 93, 88))), dust=.25, edge=.5, wood=True),
    "DH_STORM_LAMP": dict(find=(("lacquer", (69, 76, 72)), ("lacquer", (75, 82, 79)), ("lacquer", (59, 62, 57)), ("lacquer", (90, 96, 98)), (STEEL, (120, 123, 124)), (RUST, (70, 62, 55)), (RUST, (88, 68, 50)), (BRASS, (176, 141, 87)), (BRASS, (133, 113, 74)), (GLOW, (122, 74, 22)), (GLOW, (255, 140, 42))), lacquer=(62, 68, 56), dust=.35, edge=.7, chips=1.),
    "DH_TOOL_BOARD": dict(find=((STEEL, (121, 126, 128)), (BRASS, (179, 145, 91)), (RUST, (125, 113, 110)), ("char", (35, 35, 33))), dust=.2, edge=.5, wood=True),
    "DH_REPAIR_BENCH": dict(find=((STEEL, (88, 91, 92)), (RUST, (116, 98, 91)), (RUST, (130, 77, 55)), (BRASS, (196, 163, 108))), dust=.25, edge=.5, wood=True),
    "DH_SUPPLY_RACK": dict(find=(("lacquer", (134, 142, 145)), ("lacquer", (104, 114, 112)), ("lacquer", (84, 92, 96)), (STEEL, (62, 70, 70)), (RUST, (134, 90, 76)), (RUST, (112, 84, 74))), lacquer=(84, 87, 76), dust=.5, edge=.6, wood=True, chips=1.),
    "DH_KIT_FENCE": dict(find=((TIN, (134, 142, 145)), (TIN, (122, 126, 128)), ("lacquer", (106, 116, 112)), ("lacquer", (92, 100, 98)), (RUST, (134, 80, 60)), (RUST, (120, 98, 92))), lacquer=(78, 82, 74), dust=.35, edge=.7, wire=(62, 57, 51), calm=.34),
    "DH_CHIMNEY_CAP": dict(find=((STONE, (92, 91, 84)), (STONE, (76, 76, 70)), (STONE, (63, 62, 57)), ("char", (42, 41, 38)), ("char", (27, 26, 24)), (TIN, (110, 117, 119)), (RUST, (124, 113, 111)), (RUST, (128, 102, 94))), dust=.3, edge=.6, natural={STONE: ("rock_pitted_mossy", 2.2, .92, .8, .25)}, tone={STONE: (88, 83, 74)}),
    "DH_JERRY_CAN": dict(find=(("lacquer", (88, 97, 82)), ("lacquer", (80, 86, 73)), ("lacquer", (67, 70, 59)), (STEEL, (79, 88, 90)), (STEEL, (80, 87, 86)), (RUST, (92, 72, 57)), (RUST, (122, 114, 111)), (RUST, (128, 101, 93)), (RUST, (130, 78, 56)), (RUBBER, (39, 37, 35))), lacquer=(66, 72, 54), dust=.35, edge=.7, chips=1., painted=.35),
    "DH_JERRY_CAN_V02": dict(find=(("lacquer", (116, 80, 69)), ("lacquer", (101, 68, 57)), ("lacquer", (83, 61, 52)), (STEEL, (79, 88, 90)), (STEEL, (88, 83, 81)), (RUST, (124, 113, 111)), (RUST, (130, 77, 55)), (RUBBER, (40, 39, 36))), lacquer=(88, 42, 32), dust=.35, edge=.7, chips=1., painted=.35),
    "DH_FIRE_RING": dict(find=((STONE, (91, 91, 84)), (STONE, (82, 83, 77)), (STONE, (97, 96, 91)), (STONE, (65, 63, 58)), ("char", (28, 25, 23)), ("char", (36, 32, 29)), ("char", (45, 38, 33)), ("char", (54, 45, 38)), (GLOW, (255, 106, 26)), (GLOW, (166, 95, 50))), dust=.3, edge=.6),
    "DH_LOGBOOK": dict(find=((LEATHER, (91, 100, 90)), (LEATHER, (83, 84, 73)), (LEATHER, (113, 115, 101)), (PAPER, (212, 202, 174)), (PAPER, (198, 186, 158)), (PAPER, (169, 162, 139)), (PAPER, (146, 143, 123)), (BRASS, (206, 171, 113)), (LEATHER, (119, 99, 84))), dust=.2, edge=.6, tone={LEATHER: (62, 66, 52), PAPER: (194, 182, 152)}),
    "DH_BOOT_PAIR_V02": dict(find=((LEATHER, (90, 72, 58)), (LEATHER, (81, 64, 50)), (LEATHER, (67, 51, 40)), (RUBBER, (63, 61, 54)), (RUBBER, (30, 28, 26)), (RUBBER, (46, 43, 39)), (CLOTH, (148, 137, 114)), (CLOTH, (176, 167, 143)), (CLOTH, (130, 119, 101)), (CLOTH, (107, 95, 79)), (STEEL, (112, 114, 110))), dust=.4, edge=.6),
    "DH_RADIO_RECEIVER": dict(find=(("lacquer", (81, 91, 84), 0, .47), ("lacquer", (63, 66, 62), 0, .47), ("lacquer", (51, 51, 48), 0, .47), (BAKELITE, (58, 53, 47), 0, .64), (BAKELITE, (68, 64, 58), 0, .63), (BRASS, (189, 158, 105), .87, .51), (STEEL, (107, 115, 117), .9, .56), (LEATHER, (88, 66, 54), 0, .37), (PAPER, (128, 119, 99), 0, .23), (PAPER, (211, 195, 151), 0, .16), (RUBBER, (29, 29, 29), 0, .16)), lacquer=(70, 77, 64), dust=.3, edge=.6, chips=.7, wear=.6),
    "DH_FIRE_BUCKET": dict(find=(("lacquer", (140, 69, 61), 0, .47), ("lacquer", (104, 56, 49), 0, .46), (GLOW, (26, 34, 36), 0, .80), (RUST, (131, 77, 55), .75, .55), (STEEL, (107, 114, 116), .9, .64), (STEEL, (84, 90, 91), .9, .56), (LEATHER, (93, 77, 64), 0, .34), (RUST, (127, 110, 105), 0, .27)), lacquer=(112, 38, 29), dust=.25, edge=.7, chips=1., painted=.35),
    "DH_FIRE_BUCKET_V02": dict(find=(("lacquer", (112, 79, 67), 0, .47), ("lacquer", (96, 68, 58), 0, .45), ("lacquer", (85, 62, 53), 0, .46), (RUST, (130, 77, 54), .89, .56), (RUST, (122, 79, 62), .42, .51), (STEEL, (107, 114, 116), .9, .64), (STEEL, (86, 90, 91), .89, .55), (RUST, (127, 111, 107), 0, .27), (LEATHER, (100, 83, 68), 0, .33)), lacquer=(96, 48, 36), dust=.35, edge=.7, chips=1.3, painted=.35),
    "DH_AXE": dict(find=((STEEL, (62, 66, 66), .9, .53), (STEEL, (96, 101, 102), .9, .63), (STEEL, (141, 148, 150), .9, .70), (RUST, (116, 107, 104), .42, .49), (RUST, (116, 74, 58), .13, .24)), dust=.1, edge=.6, wood=True),
    **{"DH_SPLIT_FENCE" + v: dict(find=((BARK, (60, 52, 44), 0, .16), (BARK, (77, 64, 53), 0, .15), (STEEL, (115, 117, 117), .86, .67), (RUST, (127, 114, 111), 0, .31)), dust=.2, edge=.4, wood=True) for v in ("", "_V02", "_V03")},
    **{"DH_SAW_WASTE" + v: dict(find=((CHIPS, (138, 113, 81), 0, .26), (CHIPS, (154, 128, 93), 0, .24), (CHIPS, (122, 99, 71), 0, .29), (BARK, (40, 35, 30), 0, .29), (BARK, (51, 43, 36), 0, .29)), dust=0., edge=0., wood=True, tone={CHIPS: (150, 122, 86)}) for v in ("_V02", "_V03")},
    "DH_TARP_STACK": dict(find=((CANVAS, (157, 150, 126), 0, .39), (CANVAS, (139, 132, 109), 0, .34), (CANVAS, (103, 101, 77), 0, .30), (CANVAS, (88, 86, 65), 0, .31), (ROPE, (152, 138, 104), 0, .13), (ROPE, (109, 99, 75), 0, .13), (CLOTH, (148, 136, 107), 0, .22), (STEEL, (104, 109, 111), .9, .62), (RUST, (126, 107, 102), .07, .27)), dust=.5, edge=.5, tone={CANVAS: (103, 101, 80), CLOTH: (112, 104, 82)}),
    "DH_TARP_TENT": dict(find=((CANVAS, (90, 85, 65), 0, .25), (CANVAS, (116, 110, 89), 0, .25), (ROPE, (145, 137, 115), 0, .26), (ROPE, (147, 135, 106), 0, .21), (BARK, (63, 54, 45), 0, .29), (BARK, (87, 75, 62), 0, .29), (STEEL, (82, 90, 92), .9, .56), (STEEL, (100, 106, 108), .9, .61)), dust=.3, edge=.4, tone={CANVAS: (88, 84, 62)}),
}
def edges(f, N):
    """edges of the mesh in sheet space: where two faces meet at a corner that is hard in the shading too, or the sheet ends (hands and tools rub there), and inner corners (dirt stays there). A round wire of eight sides has none."""
    m = U.unity_mesh(f); v, vi, t, uv = m["v"], m["vi"], m["t"], m["uv"]; c = vi[t]; q = uv[t]; k = np.unique(np.round(v * 2e4).astype(int), axis=0, return_inverse=True)[1].ravel()[c]; P = v[c]; X = np.stack([q[..., 0] % 1 * N if q.min() < 0 or q.max() > 1.0001 else q[..., 0] * N, (1 - q[..., 1]) * N], -1); vn = np.asarray(m["n"], float)[t]; vn = vn / np.maximum(np.linalg.norm(vn, axis=2, keepdims=True), 1e-9); n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); l = np.linalg.norm(n, axis=1); n = n / np.maximum(l, 1e-15)[:, None]; T = np.arange(len(t))
    r = np.concatenate([np.stack([T, np.full_like(T, s), np.minimum(k[:, s], k[:, (s + 1) % 3]), np.maximum(k[:, s], k[:, (s + 1) % 3])], 1) for s in range(3)]); r = r[(l[r[:, 0]] > 1e-12) & (r[:, 2] != r[:, 3])]; r = r[np.lexsort((r[:, 3], r[:, 2]))]; out = np.zeros(len(r), bool); inn = np.zeros(len(r), bool); alone = np.ones(len(r), bool)
    for d in (1, 2, 3):
        i = np.nonzero((r[:-d, 2:] == r[d:, 2:]).all(1))[0]; j = i + d
        if not len(i): break
        alone[i] = alone[j] = False; a, b = n[r[i, 0]], n[r[j, 0]]; dot = (a * b).sum(1); ti, ci, tj = r[i, 0], r[i, 1], r[j, 0]; cj = np.where(k[tj, r[j, 1]] == k[ti, ci], r[j, 1], (r[j, 1] + 1) % 3); soft = (vn[ti, ci] * vn[tj, cj]).sum(1) > .9; s = (dot < .70) & (dot > -.95) & ~soft; o = P[r[j, 0], (r[j, 1] + 2) % 3] - P[r[i, 0], r[i, 1]]; high = (o * a).sum(1) > 0; out[i] |= s & ~high; out[j] |= s & ~high; inn[i] |= s & high; inn[j] |= s & high
    seg = lambda m_: np.stack([X[r[m_, 0], r[m_, 1]], X[r[m_, 0], (r[m_, 1] + 1) % 3]], 1); return seg(out | alone), seg(inn)
def redness(c): return np.log(np.maximum(c[..., 0], 1e-3) / np.maximum(c[..., 2], 1e-3))
def material(kind, take, n, opt):
    """take(name, metres) = the source as it lies on the prop; n = dict of noises. Returns colour, height (texels), roughness, metal, normal of the source"""
    one = lambda *c: np.ones(n["g"].shape + (3,), np.float32) * np.array(c, np.float32); g, s, f = n["g"], n["s"], n["f"]; dot = lambda a, k: a * k[..., None]
    if kind == CAST: a = take("Metal025", .9); b = take("Rust002", .7); l = lum(a["col"]); r = smooth(level(redness(a["col"]) * .5 + g * .8, .98, 1.35)); c = dot(one(.0225, .0212, .0198), (.84 + .32 * g) * (.72 + .28 * l / l.mean())); return lerp(c, dot(one(.046, .027, .018), .6 + .8 * f), r * .6), (f - .5) * .4 - r * .3, .54 + .16 * r - .10 * (g - .5), .45 * (1 - r), b["nor"] * [.6, .6, 1]
    if kind == STEEL: a = take("Metal021", .8); l = lum(a["col"]); p = smooth(level(.45 * g + .35 * s + .40 * f, .42, .98)) * .85; return lerp(dot(one(.185, .177, .163), (.78 + .3 * g) * (.62 + .38 * l / l.mean())), dot(one(.050, .042, .034), .7 + .6 * f), p), (f - .5) * .3 + p * .3, .36 + .10 * g + .30 * p, .90 * (1 - .8 * p), a["nor"]
    if kind == RUST: a = take("Rust004", .8); b = take("Metal021", .8); m = smooth(level(g * .7 + s * .6, .52, .78)); return lerp(tint(b["col"], (.036, .033, .030), .9, .1), dot(tint(a["col"], (.056, .030, .018), 1., .2), .6 + .8 * f), m), m * .8 + (f - .5) * .6, .62 + .2 * m, .35 * (1 - m), a["nor"]
    if kind == BRASS: p = smooth(level(.5 * g + .35 * s + .25 * f, .36, .98)) * .8; return dot(lerp(one(.205, .132, .060), one(.058, .042, .025), p), .93 + .14 * f), (f - .5) * .15, .36 + .26 * p, .90 - .55 * p, None
    if kind == ASH: return dot(one(.13, .122, .108), .6 + .8 * s), (f - .5) * 1.2, np.full_like(g, .93), np.zeros_like(g), None
    if kind == TIN: a = take("Metal024", .6); l = lum(a["col"]); r = smooth(level(redness(a["col"]) * .9 + s * .6, .62, .95)); return lerp(dot(one(.260, .253, .238), (.70 + .34 * s) * (.5 + .5 * l / l.mean())), dot(one(.095, .050, .028), .6 + .8 * f), r * .8), r * .5 + (f - .5) * .3, .42 + .10 * g + .30 * r, .85 * (1 - r), a["nor"]
    if kind in (ENAMEL, WHITE, "lacquer"):
        k = take("PaintedMetal012", .55); l = lum(k["col"]); fine = np.clip(l / np.maximum(blur(l, 40), 1e-3), .5, 1.4); base = {ENAMEL: (.47, .405, .285), WHITE: (.52, .50, .44)}.get(kind) or tuple(L8(*opt["lacquer"])); glaze = kind != "lacquer" or "gloss" in opt; d = smooth(level(g * .6 + s * .5 + (0 if glaze else (1 - fine) * .5), .45 if glaze else .50, 1. if glaze else .80)); c = dot(one(*base), (.86 + .2 * g) * fine ** .15 if glaze else (.80 + .3 * g) * fine ** .7); return lerp(c, c * np.array([.66, .55, .40], np.float32), d * (.40 if glaze else .35)), (fine - 1) * (.1 if glaze else .5), (opt.get("gloss", .42) if kind == "lacquer" else .30) + .26 * d + .1 * (1 - fine), np.zeros_like(g), None
    if kind == SOOT: return dot(one(.026, .023, .020), .6 + .8 * f), (f - .5) * .8, np.full_like(g, .55), .3 * np.ones_like(g), None
    if kind == CORK: return dot(one(.105, .070, .040), .45 + 1.1 * f * (.6 + .8 * s)), (f - .5) * 2.4, np.full_like(g, .9), np.zeros_like(g), None
    if kind == BAKELITE: return dot(one(.021, .016, .013), .85 + .3 * g), (f - .5) * .1, .27 + .14 * g + .08 * f, np.zeros_like(g), None
    if kind == "char": return dot(one(.020, .018, .016), .6 + .8 * f), (f - .5) * .9, np.full_like(g, .9), np.zeros_like(g), None
    if kind in NATURAL:
        nm, metres, ro, con, own = {**NATURAL, **opt.get("natural", {})}[kind]; a = take(nm, metres); l = np.maximum(lum(a["col"]), 1e-4); rel = np.clip(l / l.mean(), .22, 2.4) ** con; hue = a["col"] / l[..., None]; hue = 1 + (hue / hue.mean((0, 1)) - 1) * own; m = L8(*opt["tone"][kind]) if kind in opt.get("tone", {}) else opt["mean"][kind]
        c = dot(one(*m) * hue, rel * (.84 + .32 * g)); return c, (rel - 1) * .5 + (f - .5) * .2, ro + .10 * (g - .5) - (.06 * (rel - 1) if kind == LEATHER else 0), np.zeros_like(g), a["nor"]
    a = take("Cardboard004", .5); return dot(tint(a["col"], (.245, .180, .108), 1., .3), .75 + .5 * g), (f - .5) * .5, np.full_like(g, .88), np.zeros_like(g), a["nor"]
def run_(name, info=False):
    opt = JOB[name]; base = name.split("_V0")[0]; v = "V0" + name.split("_V0")[1] if "_V0" in name else "V01"; was = lambda k: read(before("Assets/Art/Production/Textures/" + name + "/" + name + k)); c0, n0, m0 = was("_BaseColor.png"), was("_Normal.png"), was("_MetallicSmoothness.png"); o0 = was("_Occlusion.png") if os.path.exists(A + "Textures/" + name + "/" + name + "_Occlusion.png") else m0[..., 1]; o0 = o0 if o0.ndim == 2 else o0[..., 0]; N = c0.shape[0]
    files = sorted(glob.glob(A + "Atlas/" + base + "/" + base + "_" + v + "*.fbx")); C = [c for f in files for c in charts(f, N)]; ids = np.zeros((N, N), np.int32)
    for i, c in enumerate(C):
        for q in c["X"]: cv2.fillConvexPoly(ids, np.round(q * 16).astype(np.int32), i + 1, cv2.LINE_8, 4)
    dist, (iy, ix) = edt(ids == 0, return_indices=True); wide = np.where(dist < 40, ids[iy, ix], 0); dd = np.array([c["D"] for c in C]); print(name, N, "files", len(files), "charts", len(C), "px/m %.0f to %.0f" % (dd.min(), dd.max()))
    lab = lambda c: cv2.cvtColor(np.asarray(c, np.float32).reshape(-1, 1, 3), cv2.COLOR_RGB2LAB)[:, 0]; keys = [q[0] for q in opt["find"]]; P = lab(np.array([q[1] for q in opt["find"]], np.float32) / 255); X = lab(c0[..., :3]); D = np.stack([((X - p) ** 2 * [.35, 1, 1]).sum(1) for p in P], 1)
    if len(opt["find"][0]) > 2: D = D + np.stack([((m0[..., 0].ravel() - q[2]) * 40) ** 2 + ((m0[..., 3].ravel() - q[3]) * 90) ** 2 for q in opt["find"]], 1)
    if info:
        k = np.bincount(D[(ids > 0).ravel()].argmin(1), minlength=len(P)); print("   ", {i: "%s %.1f%%" % (keys[i], 100 * x / k.sum()) for i, x in enumerate(k)}); far = D.min(1).reshape(N, N) * (ids > 0); print("    texels far from every class: %.1f%%" % (100 * (far > 260).mean() / max((ids > 0).mean(), 1e-6))); return
    W = np.exp(-D / 70.); W /= np.maximum(W.sum(1, keepdims=True), 1e-9); kinds = list(dict.fromkeys(keys)); W = {k: W[:, [i for i, x in enumerate(keys) if x == k]].sum(1).reshape(N, N).astype(np.float32) for k in kinds}
    wa = np.array([c["w"].sum() * c["D"] ** 2 for c in C]); od = np.argsort(dd); ppm = float(dd[od][np.searchsorted(np.cumsum(wa[od]), wa.sum() * .6)]); g = [noise(N, N, a * ppm, sum(map(ord, name)) + i, o) for i, (a, o) in enumerate(((.16, 5), (.045, 4)))]; f = noise(N, N, 9., 9, 4); n = dict(g=level(g[0], .2, .8), s=level(g[1], .2, .8), f=level(f, .15, .85))
    # how far the next rim of the piece is, and which way it looks: worn rims, dust on what lies flat
    rim = np.zeros((N, N), np.float32); up = np.zeros((N, N), np.float32); off = np.zeros((N, N, 2), np.float32); sc = np.ones((N, N), np.float32); R = np.random.default_rng(5)
    from scipy.ndimage import find_objects
    for i, b in enumerate(find_objects(wide, len(C))):
        if b is None: continue
        w = wide[b] == i + 1; m = ids[b] == i + 1; e = edt(np.pad(m, 1))[1:-1, 1:-1].astype(np.float32) / max(C[i]["D"], 1) * 1000; rim[b][w] = e[w]; up[b][w] = max(0., float(C[i]["n"][1])) * (C[i]["flat"] > .7); off[b][w] = R.integers(0, 2048, 2); sc[b][w] = C[i]["D"]
    lines = [edges(q, N) for q in files]; far = []
    for i in (0, 1): m = np.zeros((N, N), np.uint8); cv2.polylines(m, [np.round(q * 16).astype(np.int32) for e in lines for q in e[i]], False, 1, 1, cv2.LINE_8, 4); far.append(edt(m == 0).astype(np.float32) / sc * 1000 if m.any() else np.full((N, N), 1e3, np.float32))
    rub, nook = far; yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    def take(nm, metres):
        q = FIT(nm, 1024); mx = ((xx / sc / metres * 1024 + off[..., 0]) % 1024).astype(np.float32); my = ((yy / sc / metres * 1024 + off[..., 1]) % 1024).astype(np.float32); return {k: cv2.remap(q[k], mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP) for k in ("col", "nor")}
    if opt.get("painted"):                                     # pieces that are painted: the metal specks of the old sheet were noise, wear and chips are made anew below
        pc = {p: i + 1 for i, p in enumerate(dict.fromkeys(c["piece"] for c in C))}; lut = np.array([0] + [pc[c["piece"]] for c in C]); who = lut[wide]; mine = lut[ids]; n_ = np.maximum(np.bincount(mine.ravel(), minlength=len(pc) + 1), 1); share = np.bincount(mine.ravel(), weights=(W["lacquer"] / np.maximum(sum(W.values()), 1e-6)).ravel(), minlength=len(pc) + 1) / n_; share[0] = 0; on = (share > opt["painted"])[who]
        for k in (STEEL, RUST):
            if k in W: gone = W[k] * on; W["lacquer"] = W["lacquer"] + gone; W[k] = W[k] - gone
    # outlines of the old sheet break up: bare metal and rust stay where hands and heat rub, not along every edge
    brk = smooth(level(n["s"] * .7 + n["g"] * .5, .42, .72)); cut = opt["edge"]
    for k in (STEEL, RUST) if name == "DH_IRON_STOVE" else (RUST,):
        if k in W: small = np.clip(W[k] - blur(W[k], .012 * ppm) * 1.35, 0, 1); W[k] = W[k] * (1 - cut * (1 - brk) * smooth(level(rim, 9, 3)))
    if SOOT in W:                                              # white enamel: the black camouflage goes, chips stay at the rims; the grey seam between black and white belongs to it
        z = cv2.morphologyEx(((W[SOOT] + W[WHITE]) > .5).astype(np.uint8), cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11))).astype(np.float32); near = cv2.dilate(((W[SOOT] > .3) | (W[WHITE] > .3)).astype(np.uint8), np.ones((9, 9), np.uint8)).astype(np.float32) * (ids > 0); z = np.maximum(z, near * (np.abs(cv2.cvtColor(c0[..., :3], cv2.COLOR_RGB2HSV)[..., 1]) < .16)); rest = W[SOOT] + W[WHITE]
        for k in W: W[k] = W[k] * (1 - z)
        W[WHITE] = W[WHITE] + z; chip = smooth(level(n["s"] * .55 + n["f"] * .30 + .62 * np.exp(-rub / 3.) - .24, .62, .74)) * (dist < 1.5); W[SOOT], W[WHITE] = (W[SOOT] + W[WHITE]) * chip, (W[SOOT] + W[WHITE]) * (1 - chip)
    if opt.get("chips"):                                       # paint that came off at the rims and in a few scars
        chip = smooth(level(n["s"] * .60 + n["f"] * .30 + .85 * np.exp(-rub / 3.2) - .30, .60, .72)) * (dist < 1.5) * opt["chips"]; chip = np.minimum(chip, 1); W[RUST] = W.get(RUST, 0) + W["lacquer"] * chip; W["lacquer"] = W["lacquer"] * (1 - chip)
    t = sum(W.values()); fill = next(k for k in (CAST, ENAMEL, TIN, "lacquer", WHITE, STEEL, STONE, LEATHER, CLOTH, CANVAS, BARK, CHIPS) if k in W); W[fill] = W[fill] + np.clip(1 - t, 0, 1); t = np.maximum(sum(W.values()), 1e-6); col = np.zeros((N, N, 3), np.float32); hgt = np.zeros((N, N), np.float32); rough = np.zeros((N, N), np.float32); met = np.zeros((N, N), np.float32); nor = np.zeros((N, N, 3), np.float32)
    opt = dict(opt, mean={k: np.average(s2l(c0[..., :3])[ids > 0], axis=0, weights=W[k][ids > 0] + 1e-9) for k in kinds})
    for k in kinds:
        w = W[k] / t
        if k == GLOW: col += s2l(c0[..., :3]) * w[..., None]; rough += .8 * w; nor += np.array([0, 0, 1], np.float32) * w[..., None]; continue
        c, h, r, m, nn = material(k, take, n, opt); col += c * w[..., None]; hgt += h * w; rough += r * w; met += m * w; nor += (np.array([0, 0, 1], np.float32) if nn is None else np.asarray(nn, np.float32)) * w[..., None]
    old = s2l(c0[..., :3]); lo = lum(old); ref = sum((W[k] / t) * float(np.average(lo[ids > 0], weights=W[k][ids > 0] + 1e-9)) for k in kinds); glow = W.get(GLOW, np.zeros((N, N), np.float32)) / t
    sh = np.clip(blur((lo * (ids > 0)).astype(np.float32), 5) / np.maximum(blur((ids > 0).astype(np.float32), 5), 1e-3) / np.maximum(ref, 1e-4), .62, 1.2); ao = np.clip(o0, 0, 1); col = lerp(col * (sh ** .5)[..., None] * (.55 + .45 * ao)[..., None], col, glow)
    # worn rims, grease where it is shaded, dust and ash on top
    hard = sum(W[k] for k in W if k in (CAST, STEEL, TIN, "lacquer", RUST)) / t; px = 1000 / ppm; wr = smooth(level(max(1.3, .9 * px) * np.clip(1.8 * n["g"] + 1.8 * n["s"] - 1.40 + .7 * (n["f"] - .5), 0, 2) - rub, 0, .8 * px)) * (1 - glow) * hard * (dist < 1.5) * opt.get("wear", .8); bare = np.array([.115, .110, .102] if CAST in W else [.150, .142, .130], np.float32)
    if LEATHER in W: sc_ = smooth(level(max(3., px) * (.4 + 1.4 * n["s"]) - rub, 0, 2.5)) * W[LEATHER] / t * (dist < 1.5); col = lerp(col, col * 1.9 + .012, sc_ * .7); rough = rough + .16 * sc_
    dirt = np.exp(-(nook / 6.) ** 2) * (.45 + .55 * n["g"]) * (1 - glow); col = col * (1 - .42 * dirt)[..., None]; rough = rough + .12 * dirt; met = met * (1 - .5 * dirt); col = lerp(col, np.ones_like(col) * bare * (.8 + .4 * n["f"])[..., None], wr); rough = lerp(rough, np.full_like(rough, .36), wr); met = lerp(met, np.full_like(met, .88), wr)
    dust = up * (.35 + .65 * smooth(level(n["g"] + .35 * (n["f"] - .5), .30, .75))) * opt["dust"] * (1 - glow); col = lerp(col, np.ones_like(col) * np.array([.140, .128, .108], np.float32) * (.8 + .4 * n["f"])[..., None], dust * .6); rough = lerp(rough, np.full_like(rough, .92), dust * .7); met = met * (1 - dust * .8)
    if opt.get("soot"):                                        # it stands over the fire: black below, licked up the sides
        ys = np.concatenate([c["P"][..., 1].ravel() for c in C]); y0, y1 = ys.min(), ys.max(); hy = np.ones((N, N), np.float32)
        for c in C:
            for q, p3 in zip(c["X"], c["P"]):
                a0, b0 = np.maximum(np.floor(q.min(0)).astype(int) - 2, 0); a1, b1 = np.minimum(np.ceil(q.max(0)).astype(int) + 3, N)
                if a1 <= a0 or b1 <= b0: continue
                e = np.linalg.lstsq(np.c_[q, np.ones(3)], (p3[:, 1] - y0) / (y1 - y0), rcond=None)[0]; m = np.zeros((b1 - b0, a1 - a0), np.uint8); cv2.fillConvexPoly(m, np.round((q - (a0, b0)) * 16).astype(np.int32), 1, cv2.LINE_8, 4); m = cv2.dilate(m, np.ones((3, 3), np.uint8)) > 0; Y_, X_ = np.mgrid[b0:b1, a0:a1]; hy[b0:b1, a0:a1][m] = (X_ * e[0] + Y_ * e[1] + e[2])[m]
        k = smooth(level(opt["soot"] - hy + .12 * (n["g"] - .5) + .07 * (n["s"] - .5) + .05 * (n["f"] - .5), -.10, .26)) * (1 - glow) * .94; col = lerp(col, np.ones_like(col) * np.array([.017, .015, .013], np.float32) * (.6 + .8 * n["f"])[..., None], k); rough = lerp(rough, np.full_like(rough, .9), k); met = met * (1 - k)
    nn = add_normal(n0[..., :3] * 2 - 1, nor / np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-6), .55); nn = add_normal(nn, slope(blur(hgt.astype(np.float32), .5), .7), 1.); O = NEW + name + "/" + name; al = [c0[..., 3:]] if c0.shape[2] == 4 else []
    if opt.get("wood"):                                        # boards of the piece: they come from rewood.py, only the metal is new
        P_ = (NEW if os.path.exists(NEW + name + "/" + name + "_BaseColor.png") else A + "Textures/") + name + "/" + name; mm = m0[..., 0]; c0, n0, m0 = read(P_ + "_BaseColor.png"), read(P_ + "_Normal.png"), read(P_ + "_MetallicSmoothness.png"); w_ = [0]
        for i in range(len(C)): m = ids == i + 1; a = old[m].mean(0) if m.any() else np.zeros(3); w_.append(bool(m.any() and a[0] / max(a[2], 1e-4) > 2.0 and a[0] / max(a[1], 1e-4) < 2.03 and (mm[m] > .25).mean() < .05))
        glow = np.where(np.array(w_, bool)[wide], 1, glow); old = s2l(c0[..., :3])
    keep = (wide == 0) | (glow > .5); col[keep] = old[keep]; smo = np.where(keep, m0[..., 3], np.clip(1 - rough, .02, .9)); met = np.where(keep, m0[..., 0], np.clip(met, 0, 1)); nn[keep] = (n0[..., :3] * 2 - 1)[keep]
    if opt.get("calm"): smo = np.minimum(smo, opt["calm"] + np.maximum(smo - opt["calm"], 0) * .25)      # it stands right under lamps
    if opt.get("wire"):                                        # strips a few millimetres wide: seen along the fence a lamp turned them into white dashes. Dull, dark and flat they fade instead
        pts = {}; [pts.setdefault(c["piece"], []).append(c["P"].reshape(-1, 3)) for c in C]; span = lambda p: np.sort(np.ptp((p - p.mean(0)) @ np.linalg.svd(p - p.mean(0), full_matrices=False)[2].T, axis=0))[1]; thin = {k for k, p in pts.items() if span(np.concatenate(p)) < .012}
        w = np.isin(wide, [i + 1 for i, c in enumerate(C) if c["piece"] in thin]); print("    wire: %d of %d pieces, %.1f %% of the sheet" % (len(thin), len(pts), 100 * w.mean())); col[w] = (L8(*opt["wire"]) * (.75 + .5 * n["g"])[..., None])[w]; met[w] = 0; smo[w] = .08; nn[w] = (0, 0, 1)
    # crumbs that are too small to have a direction of their own: the mean of their material
    rest = (wide == 0) & (redness(old) < math.log(2.)) & (lum(old) > .002); inside = ids > 0
    if rest.any():
        for arr in (col, met, smo): m_ = sum((W[k] / t)[rest].reshape((-1,) + (1,) * (arr.ndim - 2)) * np.average(arr[inside], axis=0, weights=W[k][inside] + 1e-9) for k in kinds if k != GLOW); arr[rest] = m_ if arr is not col else m_ * np.clip(lum(old)[rest] / max(float(np.median(lum(old)[rest])), 1e-4), .5, 1.6)[:, None] ** .5
    write(O + "_BaseColor.png", q8(np.dstack([l2s(np.clip(col, 0, 1))[..., ::-1]] + al))); write(O + "_Normal.png", q8(np.dstack([(nn * .5 + .5)[..., ::-1]] + ([n0[..., 3:]] if n0.shape[2] == 4 else [])))); write(O + "_MetallicSmoothness.png", q8(np.dstack([m0[..., 2], m0[..., 1], met, smo])))
    print("    mean", (l2s(old[ids > 0].mean(0)) * 255).round(), "->", (l2s(np.clip(col[ids > 0], 0, 1).mean(0)) * 255).round()); show((DH_WORK + "/wolf-pc/held/look/m_") + name + ".jpg", cv2.resize(np.hstack([old, col]).astype(np.float32), (2048, 1024), interpolation=cv2.INTER_AREA))
if __name__ == "__main__":
    a = sys.argv[1:]; inf = a[0] == "info"
    for n in a[inf:]: run_(n, inf)
    if not inf: credits((DH_WORK + "/wolf-pc/held/tex/credits.json"))
