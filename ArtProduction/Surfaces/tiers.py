"""tiers.py NAME...   the coarser tiers of a finished prop as items for view.py: look/tiers/NAME_k/NAME_k.fbx with its sheets beside it"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys, os, shutil
A = (DH_WORK + "/work/cabin/Assets/Art/Production/"); L = (DH_WORK + "/work/cabin/look/tiers/")
for n in sys.argv[1:]:
    base, v = (n.split("_V0")[0], "V0" + n.split("_V0")[1]) if "_V0" in n else (n, "V01"); t = base if v == "V01" else n
    for k in (1, 2):
        d = L + "%s_%d/" % (n, k); os.makedirs(d, exist_ok=True); shutil.copy(A + "Atlas/%s/%s_%s_LOD%d.fbx" % (base, base, v, k), d + "%s_%d.fbx" % (n, k))
        for s in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"): shutil.copy(A + "Textures/%s/%s_%s.png" % (t, t, s), d + "%s_%d_%s.png" % (n, k, s))
        print(d + "%s_%d.fbx" % (n, k))
