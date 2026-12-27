"""The place Fuel shows the canister four times. This gives it lighter ones of its own, so that the near tier stays below 22,000 triangles.
  python light_fuel.py PROJECT OUT CANISTER.npz        CANISTER.npz comes from lib/lighter.py (tier 0: 1500, tier 2: 700 triangles); the farthest tier is the delivered one"""
import json, os, re, shutil, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SPLIT", HERE + "/../../split")]
import numpy as np, plain, split
PROJECT, OUT, NPZ = sys.argv[1:4]; F = "Assets/Campaign/Props/Spots/Parts/SPOT_FUEL.fbx"; J = "Assets/Editor/Campaign/Spots.json"; CAN = "Assets/Art/Production/Atlas/DH_FUEL_CANISTER/DH_FUEL_CANISTER_V01"
box = np.load(NPZ); old, frame = split.read(f"{PROJECT}/{F}"); parts = [(k, g) for k, g in old.items() if not k.startswith("Canister_")]; some = next(iter(old.values()))
def geo(P, N, U):
    q = split.Geo(); q.v, idx = np.unique(np.round(P.reshape(-1, 3), 5), axis=0, return_inverse=True); q.idx = np.ravel(idx); q.end = np.arange(len(q.idx)) % 3 == 2; q.normal = np.round(N.reshape(-1, 3) / np.linalg.norm(N.reshape(-1, 3), axis=1, keepdims=True), 4); q.uv = [(some.uv[0][0], np.round(U.reshape(-1, 2), 5))]
    for k, v in vars(some).items():
        if k not in vars(q): setattr(q, k, np.zeros(len(P), int) if isinstance(v, np.ndarray) and len(v) == int(some.end.sum()) else v)
    return q
far = list(split.read(f"{PROJECT}/{CAN}_LOD2.fbx")[0].values())[0]; far = (far.v[far.idx].reshape(-1, 3, 3), far.normal.reshape(-1, 3, 3), far.uv[0][1].reshape(-1, 3, 2))
def wind(P, N, sign): bad = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) * sign < 0; o = np.arange(3 * len(P)).reshape(-1, 3); o[bad] = o[bad][:, ::-1]; return o.ravel()
v = some.v[some.idx]; first = np.flatnonzero(np.r_[True, some.end[:-1]]); sign = np.sign((np.cross(v[first + 1] - v[first], v[first + 2] - v[first]) * some.normal[first]).sum(1).mean())
for t, (P, N, U) in enumerate([tuple(box[f"Canister|{k}|{x}"].astype(float) for x in "pnu") for k in (0, 2)] + [far]):
    ok = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-10; P, N, U = P[ok], N[ok], U[ok]; o = wind(P, N, sign); parts.append((f"Canister_{t}", geo(P.reshape(-1, 3)[o].reshape(-1, 3, 3), N.reshape(-1, 3)[o], U.reshape(-1, 2)[o]))); print(f"Canister_{t}", len(P), "triangles")
os.makedirs(os.path.dirname(f"{OUT}/{F}"), exist_ok=True); split.write(f"{OUT}/{F}", frame, parts); shutil.copyfile(f"{PROJECT}/{F}.meta", f"{OUT}/{F}.meta")
text = open(f"{PROJECT}/{J}", encoding="utf-8", newline="").read(); a = re.search(r'"name"\s*:\s*"Fuel"', text).start(); b = re.search(r'"name"\s*:\s*"(Cart|Rock|Pole|Tent)"', text[a:]); b = a + b.start() if b else len(text)
part, n = re.subn(r'("model"\s*:\s*)"DH_FUEL_CANISTER_V01"(\s*,\s*"name"\s*:\s*""\s*,\s*"mat"\s*:\s*)""', r'\1"Canister"\2"DH_FUEL_CANISTER"', text[a:b]); assert n == 4, n
text = text[:a] + part + text[b:]; json.loads(text); os.makedirs(os.path.dirname(f"{OUT}/{J}"), exist_ok=True); open(f"{OUT}/{J}", "w", encoding="utf-8", newline="").write(text); shutil.copyfile(f"{PROJECT}/{J}.meta", f"{OUT}/{J}.meta"); print("Spots.json: 4 canisters changed")
if len(sys.argv) > 4: split.write(sys.argv[4], frame, [parts[-3]])
