"""mach_info.py NAME...   what a prop is made of: pieces of the first tier with their place, size, old colour and how much sheet they have"""
import sys
from place import *
for name in sys.argv[1:]:
    P = Place(name); lab = [(i + 1, c) for i, c in enumerate(P.C) if c["piece"][0].endswith("V01.fbx") or c["piece"][0].count("_LOD") == 0]; by = {}
    for i, c in lab: by.setdefault(c["piece"], []).append((i, c))
    rows = []
    for k, l in by.items():
        p = np.concatenate([c["P"].reshape(-1, 3) for _, c in l]); m = np.isin(P.ids, [i for i, _ in l])
        if not m.any(): continue
        rows.append((m.sum(), k[1], len(l), p.min(0).round(3).tolist(), p.max(0).round(3).tolist(), (P.c0[..., :3][m].mean(0) * 255).round().astype(int).tolist(), round(float(P.m0[..., 0][m].mean()), 2), round(float(P.m0[..., 3][m].mean()), 2), round(float(np.median(P.sc[m])))))
    print(name, "sheet", P.N, "pieces", len(rows), "covered %.0f %%" % (100 * P.on.mean()))
    for r in sorted(rows, reverse=True)[:70]: print("%6d texels piece %3d charts %3d from %s to %s old %s metal %s smooth %s px/m %s" % r)
