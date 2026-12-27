"""old.py: sheets of the project as they were before the cabin was furnished. Mine lie in their place now, and a sheet that is painted twice gets darker."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import os, subprocess
PROJECT = DH_PROJECT; BEFORE = "868d9b3"; FOLDER = (DH_WORK + "/work/cabin/before/")
def before(rel):
    p = FOLDER + rel
    if not os.path.exists(p):
        r = subprocess.run(["git", "-C", PROJECT, "show", BEFORE + ":" + rel], capture_output=True)
        if r.returncode: raise SystemExit("git cannot give %s of commit %s: %s" % (rel, BEFORE, r.stderr.decode(errors="replace")))
        os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "wb").write(r.stdout)
    return p
