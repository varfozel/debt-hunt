"""Library models made light: exact objects, without their panes of glass.
  blender -b --factory-startup -t 3 -P pickit.py -- OUT.npz [KEY ...]
key|tier|p n u : corners, normals, places on the own picture of the model; Unity's numbers, front to -z, meters"""
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy, os, sys
import numpy as np
LIB = (DH_LIBRARY + "/polyhaven/models/"); a = sys.argv[sys.argv.index("--") + 1:]
D = "drill_press_01"; W = "vintage_wooden_drawer_01"
JOBS = {
    "press": (D, [D, D + "_plate", D + "_catch", D + "_handle", D + "_button_a", D + "_button_b", D + "_limiter", D + "_bit"], (4000, 1100, 260)),
    "lid": (D, [D + "_lid"], (560, 170, 44)),
    "tester": ("vintage_spacecraft_instrument", None, (2600, 700, 150)),
    "case": (W, [W + "_body"] + [W + "_drawer0%d" % i for i in (1, 2, 3, 4, 5)], (2200, 620, 120)),
    "drawer": (W, [W + "_drawer06"], (420, 120, 24)),
    "watch": ("pocket_watch", None, (1400, 380, 80)),
    "hammer": ("cross_pein_hammer", None, (560, 170, 50)),
    "driver": ("screwdrivers_02", ["screwdrivers_02_a"], (420, 130, 40)),
}
out = a[0]; keep = dict(np.load(out)) if os.path.exists(out) else {}
for key in a[1:] or JOBS:
    model, names, want = JOBS[key]; bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=LIB + model + "/" + next(f for f in os.listdir(LIB + model) if f.endswith(".gltf")))
    obs = [o for o in bpy.data.objects if o.type == "MESH" and (names is None or o.name in names)]; assert obs and (names is None or len(obs) == len(names)), [o.name for o in bpy.data.objects]
    bpy.context.view_layer.update()
    for k, n in enumerate(want):
        P, N, U = [], [], []; total = sum(len(o.data.polygons) for o in obs)
        for o in obs:
            q = o.copy(); q.data = o.data.copy(); bpy.context.collection.objects.link(q)
            glass = [i for i, s in enumerate(o.material_slots) if s.material and ("glass" in s.material.name or "lens" in s.material.name)] if key == "watch" else []
            q.modifiers.new("t", "TRIANGULATE"); w = q.modifiers.new("w", "WELD"); w.merge_threshold = 1e-5 if key == "watch" else 1e-4
            d = q.modifiers.new("d", "DECIMATE"); d.ratio = min(1, max(n / total, 10 / len(o.data.polygons))); d.use_collapse_triangulate = True
            e = q.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = e.to_mesh(); me.calc_loop_triangles(); M = np.array(q.matrix_world)
            v = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
            no = np.empty(len(me.loops) * 3); me.loops.foreach_get("normal", no); no = no.reshape(-1, 3) @ np.linalg.inv(M[:3, :3])
            uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
            T = np.array([t.loops[:] for t in me.loop_triangles if t.material_index not in glass], int).reshape(-1, 3); L = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", L)
            P.append(v[L[T]]); N.append(no[T]); U.append(uv[T]); e.to_mesh_clear()
        P, N, U = (np.concatenate(x) for x in (P, N, U)); P, N = P[..., [0, 2, 1]], N[..., [0, 2, 1]]; N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9)
        for c, x in zip("pnu", (P, N, U)): keep[f"{key}|{k}|{c}"] = x.astype(np.float32)
        print("PICK", key, "tier", k, len(P), P.reshape(-1, 3).min(0).round(3), P.reshape(-1, 3).max(0).round(3), "uv", U.min().round(3), U.max().round(3))
np.savez_compressed(out, **keep); print("written", out)
