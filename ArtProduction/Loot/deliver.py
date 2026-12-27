"""hands a finished thing over: deliver.py ID   -> work/loot_in with the paths of the project and the metas byte for byte, then compares with the old files"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys, os, shutil, filecmp; sys.path[:0] = [(DH_WORK + "/tools"), (DH_WORK + "/wolf-pc/held/src")]
import fbxids, dh_unity as U, numpy as np
from PIL import Image
ID = sys.argv[1]; N = ID.rsplit("_V", 1)[0]; H = (DH_WORK + "/wolf-pc/loot/"); P = (DH_PROJECT + "/"); O = (DH_WORK + "/work/loot_in/"); A = "Assets/Art/Production/Atlas/%s/" % N; T = "Assets/Art/Production/Textures/%s/" % N
for d in (A, T): os.makedirs(O + d, exist_ok=True)
files = [(H + "fbx/%s%s.fbx" % (ID, t), A + ID + t + ".fbx") for t in ("", "_LOD1", "_LOD2")] + [(H + "png/%s_%s.png" % (ID, k), T + "%s_%s.png" % (N, k)) for k in ("BaseColor", "MetallicSmoothness", "Normal", "Occlusion")]
for a, b in files: assert os.path.exists(P + b), b; shutil.copyfile(a, O + b); shutil.copyfile(P + b + ".meta", O + b + ".meta"); assert filecmp.cmp(P + b + ".meta", O + b + ".meta", False)
for a, b in files[:3]:
    old, new = fbxids.ids(P + b), fbxids.ids(O + b); gone = {k: v for k, v in old.items() if k not in new}; more = {k: v for k, v in new.items() if k not in old}; print(os.path.basename(b), "ids", len(old), "the same" if not gone and not more else ("GONE", gone, "NEW", more))
    q = []
    for r in (P, O):
        m = U.unity_mesh(r + b); v, c = m["v"], m["vi"][m["t"]]; e = np.cross(v[c[:, 1]] - v[c[:, 0]], v[c[:, 2]] - v[c[:, 0]]); n = m["n"][m["t"]].mean(1); l = np.linalg.norm(e, axis=1); q.append((len(c), v.min(0).round(3).tolist(), v.max(0).round(3).tolist(), "turned %d empty %d" % (((e * n).sum(1) < -.05 * l).sum(), (l < 1e-11).sum()), "uv %.3f..%.3f" % (m["uv"].min(), m["uv"].max()), m["geo_name"], m["node_name"], [m["settings"][k][0] for k in ("UpAxis", "UpAxisSign", "FrontAxis", "FrontAxisSign", "CoordAxis", "CoordAxisSign", "UnitScaleFactor")], m["node"].get("Lcl Rotation"), m["node"].get("Lcl Scaling")))
    print("   old", *q[0]); print("   new", *q[1])
for a, b in files[3:]:
    i, j = Image.open(P + b), Image.open(O + b); print(os.path.basename(b), i.size, i.mode, "->", j.size, j.mode)
