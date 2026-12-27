"""old.py: sheets of the project as they were before the cabin was furnished. Mine lie in their place now, and a sheet that is painted twice gets darker."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import os, subprocess
PROJECT = DH_PROJECT; BEFORE = "868d9b3"; FOLDER = (DH_WORK + "/work/cabin/before/")
# things that stand at arm's length everywhere in the forest: their sheets go from 1024 to 2048, so that real grain has room. Same UVs
TWICE = ("DH_PALLET", "DH_PALLET_V02", "DH_SPLIT_FENCE", "DH_SPLIT_FENCE_V02", "DH_SPLIT_FENCE_V03", "DH_WAYPOST", "DH_WAYPOST_V02", "DH_WAYPOST_V03")
def before(rel):
    p = FOLDER + rel
    if not os.path.exists(p):
        r = subprocess.run(["git", "-C", PROJECT, "show", BEFORE + ":" + rel], capture_output=True)
        if r.returncode: raise SystemExit("git cannot give %s of commit %s: %s" % (rel, BEFORE, r.stderr.decode(errors="replace")))
        os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "wb").write(r.stdout)
    if rel.endswith(".png") and rel.split("/")[-2] in TWICE:
        import cv2, numpy as np
        big = FOLDER + "twice/" + rel
        if not os.path.exists(big):
            a = cv2.imdecode(np.fromfile(p, np.uint8), cv2.IMREAD_UNCHANGED); os.makedirs(os.path.dirname(big), exist_ok=True); cv2.imencode(".png", cv2.resize(a, None, fx=2, fy=2, interpolation=cv2.INTER_LINEAR))[1].tofile(big)
        return big
    return p
