# Depth of the inner wall faces, measured by rays from the middle of the room (walls only, no furniture).
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_common import *
from mathutils import Vector
from mathutils.bvhtree import BVHTree
V, F = [], []; k = 0; who = []
for o in bpy.data.objects:
    if o.type != "MESH": continue
    n = o.name
    if not any(w in n for w in ("SideBay", "FrontBay", "Wall_", "Gable", "Floor", "Roof", "CabinDoor", "Joinery")): continue
    me = o.data; co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3); M = np.array(o.matrix_world); co = co @ M[:3, :3].T + M[:3, 3]
    vi = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", vi); V.append(co); F.append(vi.reshape(-1, 3) + k); who += [n] * len(me.polygons); k += len(co)
V = np.concatenate(V); F = np.concatenate(F); T = BVHTree.FromPolygons(V.tolist(), F.tolist())
def cast(o, d):
    h = T.ray_cast(Vector((o[0], o[2], o[1])), Vector((d[0], d[2], d[1])), 12)
    return (h[3], who[h[2]]) if h[0] is not None else (12, "")
out = {}
step = .02
ys = np.arange(.05, 3.1, step)
for name, axis, sign, rng in (("left", 0, -1, (-2.35, 2.42)), ("right", 0, 1, (-2.35, 2.42)), ("rear", 2, 1, (-3.0, 3.0)), ("front", 2, -1, (-3.0, 3.0))):
    us = np.arange(rng[0], rng[1], step); D = np.zeros((len(ys), len(us)))
    for i, y in enumerate(ys):
        for j, u in enumerate(us):
            o = [0, y, 0]; d = [0, 0, 0]; d[axis] = sign; o[2 - axis] = u
            o[axis] = 1.9 * sign if axis == 2 else 2.0 * sign
            D[i, j] = abs(o[axis]) + cast(o, d)[0]
    out[name] = D; out[name + "_u"] = us
    v, c = np.unique(np.round(D[(D < 4)], 3), return_counts=True); s = np.argsort(-c)[:14]
    print(name, "depths", [(float(v[k]), int(c[k])) for k in s])
    hole = D > 3.35 if axis == 0 else D > 2.75
    if hole.any(): print("   open: u %.2f..%.2f y %.2f..%.2f" % (us[hole.any(0)].min(), us[hole.any(0)].max(), ys[hole.any(1)].min(), ys[hole.any(1)].max()))
np.savez(WORK + "/look/walls.npz", ys=ys, **out)
