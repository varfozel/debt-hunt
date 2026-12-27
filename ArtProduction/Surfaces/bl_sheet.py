# blender -b --factory-startup --python bl_sheet.py -- NAME PREFAB,PREFAB,...      writes scene/NAME.blend and scene/NAME.json (NAME begins with "sheet"):
# finished props one by one, 12 m apart, each with a camera and a lamp of its own. visit.sh renders them, sheet.py lays before and after side by side.
import sys, os, json, glob
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_common import *
a = sys.argv[sys.argv.index("--") + 1:]; NAME = a[0]; names = a[1].split(","); bpy.ops.wm.read_factory_settings(use_empty=True); coll = collection("Sheet"); cams, lamps = {}, []
for i, n in enumerate(names):
    n, *turn = n.split(":"); near = float(turn[1]) if len(turn) > 1 else 1.; turn = float(turn[0]) if turn else 28.; at = np.array([(i % 5 - 2) * 12., 0., (0, 12, -14)[i // 5]]); W = np.eye(4); W[:3, 3] = at; f = n if "/" in n else U.ROOT + "/Assets/Art/Production/Variants/" + n + ".prefab"
    obs = prefab(f, coll, W); P = np.array([o.matrix_world @ v.co for o in obs for v in o.data.vertices])[:, [0, 2, 1]]; lo, hi = np.percentile(P, .2, 0), np.percentile(P, 99.8, 0); mid = (lo + hi) / 2; d = hi - lo
    r = max(np.hypot(d[0], d[2]) * .62, d[1] * .78, .10); dist = r / math.tan(math.radians(19)) * 1.05 * near; y, p = math.radians(turn), math.radians(14); eye = mid + dist * np.array([math.sin(y) * math.cos(p), math.sin(p), -math.cos(y) * math.cos(p)]); cams["s%d" % i] = [eye.tolist(), mid.tolist(), 38]
    k = dist * .62; y += .75; lamps.append(dict(name="Sheet%d" % i, at=(mid + k * np.array([math.sin(y), .55, -math.cos(y)])).tolist(), power=float(.95 * k * k), range=float(max(4 * k, 3)))); print("SHEET", i, n, "size", d.round(2), "camera at %.2f m" % dist)
json.dump(dict(cameras=cams, lamps=lamps, names=names), open(WORK + "/scene/%s.json" % NAME, "w"), indent=1); bpy.ops.wm.save_as_mainfile(filepath=WORK + "/scene/%s.blend" % NAME, compress=True)
