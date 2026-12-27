# blender -b --python bl_run.py -- "TAG MODES SHOTS SPP WxH" ...      one visit to the graphics card: scenes that were prepared before (DH_STAGE=prepare), all in one process
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys, os, time, bpy
here = os.path.dirname(os.path.abspath(__file__)) + "/"; sys.path.insert(0, here); os.environ["DH_STAGE"] = "render"; jobs = sys.argv[sys.argv.index("--") + 1:]; os.environ["DH_UNTIL"] = str(time.time() + float(os.environ.get("DH_LIMIT", 75))); src = compile(open(here + "bl_shot.py", encoding="utf-8").read(), here + "bl_shot.py", "exec"); t0 = time.time()
for j in jobs:
    if time.time() > float(os.environ["DH_UNTIL"]): print("LATE, not opened:", j); continue
    tag, modes, shots, spp, size = j.split(); bpy.ops.wm.open_mainfile(filepath=(DH_WORK + "/work/cabin/scene/ready_%s.blend") % tag); t = time.time(); sys.argv = ["blender", "--", modes, shots, spp, size, "-", tag]; exec(src, {"__name__": "__main__", "__file__": here + "bl_shot.py"}); print("VISIT", tag, "opened after %.0f s, rendered in %.0f s" % (t - t0, time.time() - t)); sys.stdout.flush()
