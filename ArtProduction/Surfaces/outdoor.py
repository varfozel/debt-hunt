"""outdoor.py NAME...   wood that has stood in the forest for years: runs after rewood.py and remetal.py. Same meshes, same UVs."""
from place import *
WOOD = "wood"
# find: which texels of the old sheet are wood and which are not; much: how grey; sign: pale boards are painted
JOBS = {
    "DH_SPLIT_FENCE": dict(much=.95), "DH_SPLIT_FENCE_V02": dict(much=.95), "DH_SPLIT_FENCE_V03": dict(much=1.),
    "DH_PALLET": dict(much=.85, algae=.6), "DH_PALLET_V02": dict(much=.95, algae=.8),
    "DH_WAYPOST": dict(much=.9, sign=True), "DH_WAYPOST_V02": dict(much=.9, sign=True), "DH_WAYPOST_V03": dict(much=.95, sign=True),
    "DH_SAW_WASTE_V02": dict(much=.45, algae=.3, chips=True), "DH_SAW_WASTE_V03": dict(much=.45, algae=.3, chips=True),
    "DH_WELL": dict(much=.95, find=((WOOD, (130, 104, 84)), (WOOD, (104, 82, 66)), (WOOD, (92, 72, 58)), (WOOD, (150, 122, 98)), ("moss", (91, 101, 49)), ("stone", (99, 99, 92)), ("stone", (89, 89, 84)), ("rope", (126, 121, 110)), ("rope", (150, 138, 104)), ("steel", (80, 88, 90)), ("rust", (128, 80, 58)))),
}
def signs(P, col, rough, nor):
    """old white paint on a board: cracked and peeled along the grain, bare at the rim, rust below the nails"""
    N = P.N; l = np.array([[0, 0, 0]] + [P.old[P.ids == i + 1].mean(0) if (P.ids == i + 1).any() else [0, 0, 0] for i in range(len(P.C))]); sg = ((l[:, 0] > .28) & (l[:, 1] > .24))[P.wide] & (P.wide > 0); a = np.where(np.abs(P.nx) > .7, P.z, P.x); b = np.where(np.abs(P.ny) > .7, P.z, P.y); one = lambda c: np.ones_like(col) * np.array(c, np.float32)
    t = P.take("PaintedWood007B", .62, a + .11 * np.sign(P.nz) + P.y.round(0) * .37, b); g = lum(t["col"]); bare0 = S(t["col"][..., 0] / np.maximum(t["col"][..., 2], 1e-3), 1.1, 2.4); n1, n2_, n3 = P.n2(b, a, .15, 11, 4, 2.6), P.n2(b, a, .026, 12, 4, 5.), P.n2(b, a, .007, 13, 3, 4.); rim = np.exp(-P.rub / 7.)
    bare = S(.62 * bare0 + .55 * (n1 - .42) + .22 * (n2_ - .5) + .5 * rim * (.4 + n2_), .34, .46); gl = np.clip(g / np.maximum(blur(g, 18), 1e-3), .45, 1.6); fibre = np.clip(.62 + .55 * n2_ + .35 * (n3 - .5), .3, 1.4)
    wood_ = K(one((.170, .150, .126)), fibre * gl * (.8 + .4 * n1)); paint_ = K(one((.50, .475, .395)), (.80 + .24 * n1) * (.88 + .12 * np.clip(gl, .5, 1.3)) * (1 - .10 * n3)); crack = S(np.abs(P.n2(b, a, .012, 14, 3, 7.) - .5), .035, .0); paint_ = K(paint_, 1 - .5 * crack); c = lerp(paint_, wood_, bare); lip = np.clip(blur(bare, 1.4) - bare, 0, 1); c = K(c, 1 - .5 * lip)
    old_l = lum(P.old); nail = np.clip((blur(old_l, 14 * N / 1024) - old_l) * P.on * sg, 0, 1); inner = cv2.erode((P.on & sg).astype(np.uint8), np.ones((int(9 * N / 1024) | 1,) * 2)) > 0; nail = S(nail, .09, .20) * inner; halo = np.clip(blur(nail.astype(np.float32), 8 * N / 1024) * 7, 0, 1) * S(n2_, .2, .7); c = lerp(c, c * np.array([.70, .42, .23], np.float32), halo * .8); c = lerp(c, one((.050, .030, .021)), np.clip(nail * 1.6, 0, 1))
    c = K(c, .5 + .5 * np.clip(P.o0, 0, 1)); film = S(P.n2(a, b, .22, 21) * .7 + .4 * P.n2(a, b, .05, 22), .60, .95); c = lerp(c, c * np.array([.62, .72, .44], np.float32), film * .6)
    h = ((1 - bare) * .0005 - crack * (1 - bare) * .0003 + (fibre - .8) * .0006 * (.25 + .75 * bare) + nail * .0008).astype(np.float32); m = sg[..., None]
    return np.where(m, c, col).astype(np.float32), np.where(sg, lerp(.60 + .12 * n1, .90, bare), rough).astype(np.float32), np.where(m, P.relief(np.where(sg, h, 0)), nor).astype(np.float32), sg
def chips(P, col, rough, nor):
    """the heap below the saw: sawdust and chips, grey where rain got at it, thin and earthy at its rim"""
    wide = np.array([False] + [max(np.ptp(c["P"].reshape(-1, 3)[:, 0]), np.ptp(c["P"].reshape(-1, 3)[:, 2])) > .45 for c in P.C])[P.wide] & (P.wide > 0); x, z = P.x + 3, P.z + 3; t, u, g = (P.take(k, m, x, z) for k, m in (("WoodChips003", .62), ("WoodChips002", .50), ("WoodChips001", .55))); n1, n2_, n3 = P.n2(x, z, .24, 91), P.n2(x, z, .060, 92), P.n2(x, z, .018, 93, 3); h = P.y - P.lo[1]
    k = S(.62 * n1 + .38 * n2_, .52, .64); c = lerp(t["col"] * .92, u["col"] * .80, k); nn = lerp(t["nor"], u["nor"], k); old = S(1.1 - n1 - .4 * (n2_ - .5), .56, .80); c = lerp(c, g["col"] * np.array([1.02, .93, .78], np.float32), old * .75); soil = K(np.ones_like(c) * np.array([.088, .064, .042], np.float32), .55 + .8 * n3); l = lum(t["col"]); l = l / np.maximum(blur(l, 14), 1e-3)
    thin = S(1 - (h + .014 * (n2_ - .5)) / .034, .05, .85); c = lerp(c, soil, thin * (1 - .75 * S(l - .55 * thin, .72, 1.0))); c = K(c, (.80 + .30 * n2_) * (.55 + .45 * np.clip(P.o0, 0, 1))); m = wide[..., None]
    return np.where(m, c, col).astype(np.float32), np.where(wide, .93, rough).astype(np.float32), np.where(m, nn * [1.1, 1.1, 1], nor).astype(np.float32), wide
def paint(name):
    J = JOBS[name]; P = Place(name); col, rough, met, nor = P.base(); on = np.ones((P.N, P.N), bool); G = {}
    if "find" in J: G = P.kinds(J["find"]); print("   ", {k: "%.1f %%" % (100 * v[P.on].mean()) for k, v in G.items()}); on = G[WOOD]
    on &= met < .3
    if "rope" in G:
        rs, rw = P.rope(np.array([False] + [P.names[P.kind[i + 1]] == "rope" for i in range(len(P.C))])); c = np.ones_like(col); c = K(lerp(c * np.array([.105, .078, .046], np.float32), c * np.array([.26, .205, .13], np.float32), rs), .55 + .45 * np.clip(P.o0, 0, 1)); col = np.where(rw[..., None], c, col).astype(np.float32); rough = np.where(rw, .93, rough); nor = np.where(rw[..., None], add_normal(np.zeros_like(nor) + [0, 0, 1], P.relief(np.where(rw, rs * .0022, 0).astype(np.float32)), 1.), nor).astype(np.float32)
    if J.get("chips"): col, rough, nor, heap = chips(P, col, rough, nor); on &= ~heap
    if J.get("sign"): col, rough, nor, sg = signs(P, col, rough, nor); on &= ~sg
    col, rough, nor = P.age(col, rough, nor, on, J.get("much", 1.), seed=sum(map(ord, name)) % 40, algae=J.get("algae", 1.), foot=P.lo[1] - .4 if J.get("chips") else None); P.save(col, rough, met, nor, keep=(P.wide == 0) & ~(P.dist < 40))
if __name__ == "__main__":
    for q in sys.argv[1:]: paint(q)
