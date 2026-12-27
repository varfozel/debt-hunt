"""out/NAME.npz -> work/heavy1_in: pictures, material, FBX with three tiers, Loot_NAME.prefab, KIT.txt, SEEN.txt (step 1: no dirt).   python goods.py OVERLAY [NAME ...]
Borrows the file functions of work/bench/parts/make.py: everything above its list of things."""
import os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); PARTS = HERE + "/../bench/parts"; OV, WANT = sys.argv[1], sys.argv[2:]; sys.path[:0] = [PARTS]
src = open(PARTS + "/make.py", encoding="utf-8").read().split("NETS = []; ROOM_")[0]; sys.argv = ["make.py", OV]; g = {"__file__": PARTS + "/make.py", "__name__": "make"}; exec(compile(src, "make.py", "exec"), g)
g.update(NETS=[], ONLY=[], PNG=HERE + "/png", HOME="Assets/Campaign/Props/DH_HEAVY"); os.makedirs(HERE + "/png", exist_ok=True); Mesh = g["Mesh"]
#            called, value as found (the rules of the game decide, this is only what the prefab says)
THINGS = dict(Generator=("Generator", 35), ToolChest=("Tool chest", 35), Pump=("Pump", 35), Television=("Television", 45), Stove=("Stove", 45), Projector=("Projector", 45), Register=("Cash register", 60), Clock=("Clock", 60), Bust=("Marble bust", 60), Strongbox=("Strongbox", 600))
byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
for name, (called, value) in THINGS.items():
    if WANT and name not in WANT: continue
    if not os.path.exists(f"{HERE}/out/{name}.npz"): print(name, "is not baked yet"); continue
    b = dict(np.load(f"{HERE}/out/{name}.npz")); base = "DH_LOOT_" + name.upper(); key = name.lower(); g["MATS"][key] = base; g["SIZES"][key] = 1024
    if not os.path.exists(f"{HERE}/png/{base}_Occlusion.png") or os.environ.get("AGAIN"):
        x = {k[2:]: v.astype(np.float32) for k, v in b.items() if k[:2] == "b_"}; arm = x["arm"]; rough, metal, cave = arm[..., 1], arm[..., 2], arm[..., 0]
        if name == "Bust": metal, cave = np.zeros_like(rough), np.ones_like(rough)
        n = x["normal"] * 2 - 1; n = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6); n[~np.isfinite(n).all(-1) | (x["ink"] < .5)] = (0, 0, 1); cave = cave * (.35 + .65 * np.clip(x["shade"] * 1.15, 0, 1))
        for kind, a in (("BaseColor", x["color"]), ("Normal", n * .5 + .5), ("MetallicSmoothness", np.concatenate([np.repeat(metal[..., None], 3, -1), 1 - rough[..., None]], -1)), ("Occlusion", np.repeat(cave[..., None], 3, -1))): Image.fromarray(byte(np.nan_to_num(a))).save(f"{HERE}/png/{base}_{kind}.png", compress_level=6)
    if name == "Strongbox": b.update({f"p{t}": b[f"p{t}"] * .83 for t in range(3)})                # baked .96 long, wanted .80
    lo, hi = b["p0"].reshape(-1, 3).min(0), b["p0"].reshape(-1, 3).max(0)
    if name in ("Generator", "Pump", "Projector", "ToolChest", "Stove"):                                # loose pieces do not survive 250 triangles: tier 1 stays to the end
        for c in "pnu": b[c + "2"] = b[c + "1"]
    if name == "Pump":
        for c in "pnu": b[c + "2"] = b[c + "1"] = b[c + "0"]                                      # hundreds of small pieces: it is only there three or four times
    if name == "Register":                                                                      # open from below in the library: a plate, colored like its white housing
        w = b['p0'].reshape(-1, 3); w = w[(w[:, 1] > lo[1] + .035) & (w[:, 1] < lo[1] + .09)]; x0, z0, x1, z1 = *(w.min(0)[[0, 2]] + .004), *(w.max(0)[[0, 2]] - .004); y = lo[1] + .030; A, B, C, D_ = (x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1); u0 = b["u0"][np.argmax(np.linalg.norm(np.cross(b["p0"][:, 1] - b["p0"][:, 0], b["p0"][:, 2] - b["p0"][:, 0]), axis=1))].mean(0)
        for t in range(3): b[f"p{t}"] = np.concatenate([b[f"p{t}"], [(A, B, C), (A, C, D_)]]); b[f"n{t}"] = np.concatenate([b[f"n{t}"], np.tile([0, -1., 0], (2, 3, 1))]); b[f"u{t}"] = np.concatenate([b[f"u{t}"], np.tile(u0, (2, 3, 1)) + np.array([[0, 0], [.004, 0], [0, .004]])])
    def fn(t, b=b, key=key, lo=lo, hi=hi):
        P, N, U = (b[f"{c}{t}"].astype(float) for c in "pnu"); ok = ((P > lo - .03) & (P < hi + .03)).all((1, 2)); return Mesh().add(key, np.clip(P[ok], lo - .004, hi + .004), N[ok], U[ok])      # what sticks out of the box of tier 0 is a fault of the reduction
    # the shared function knows Radio's prefab as pattern and writes value 0
    before = g["unity"].put; g["unity"].put = lambda rel, text: before(rel, text.replace("\n  value: 0", f"\n  value: {value}") if rel.endswith(f"Loot_{name}.prefab") else text)
    g["loot"]("Loot_" + name, called, fn); g["unity"].put = before
    g["ROWS"].append((name, hi - lo, int(g["SEEN"][-1].split("[")[1].split(",")[0])))
if not WANT:
    open(f"{g['OUT']}/SEEN.txt", "w").write("\n".join(g["SEEN"]) + "\n")
    open(f"{g['OUT']}/KIT.txt", "w").write("CampaignKit.asset: nothing. These ten are loot, not props of the kit.\n\nBorealCoop.asset, list identities (add below the last entry, each time prefab and guid):\n" + "\n".join(g["NETS"]) + "\n\nPropsCheck.cs, table of the props (whole path, child, pivot, box, triangles of tier 0):\n" + "\n".join(f'            ("Assets/Prefabs/Loot/Loot_{n}","Visual",new(0,0,0),new({-w[0]/2:.4f}f,{-w[1]/2:.4f}f,{-w[2]/2:.4f}f),new({w[0]/2:.4f}f,{w[1]/2:.4f}f,{w[2]/2:.4f}f),{t}),' for n, w, t in g["ROWS"]) + "\n")
