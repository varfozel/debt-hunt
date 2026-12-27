"""Takes models of the CC0 library (Poly Haven, glTF) and makes them small: three tiers, saved as arrays that plain Python can use.
  blender -b --factory-startup -t 2 -P pick.py -- OUT.npz MODEL[:object,object] TRIANGLES,TRIANGLES,TRIANGLES [MODEL ...]
Written per model and tier: corners, normals, places on its own picture; Unity's numbers (x right, y up, z ahead), meters, standing where the model stands."""
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy, os, sys
import numpy as np
LIB = os.environ.get("CC0", DH_LIBRARY) + "/polyhaven/models/"; a = sys.argv[sys.argv.index("--") + 1:]; out, jobs = a[0], list(zip(a[1::2], a[2::2])); keep = dict(np.load(out)) if os.path.exists(out) else {}
for what, want in jobs:
    name, _, parts = what.partition(":"); bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=LIB + name + "/" + next(f for f in os.listdir(LIB + name) if f.endswith(".gltf"))); obs = [o for o in bpy.data.objects if o.type == "MESH"]; print(name, [(o.name, len(o.data.polygons), [round(x, 3) for x in o.dimensions]) for o in obs])
    for part in parts.split(",") if parts else [None]:
        mine = [o for o in obs if part is None or part in o.name]; assert mine, (name, part); key = name + (":" + part if part else "")
        for k, n in enumerate(int(x) for x in want.split(",")):
            P, N, U = [], [], []; total = sum(len(o.data.polygons) for o in mine)
            for o in mine:
                q = o.copy(); q.data = o.data.copy(); bpy.context.collection.objects.link(q); m = q.modifiers.new("t", "TRIANGULATE"); w = q.modifiers.new("w", "WELD"); w.merge_threshold = 1e-4; d = q.modifiers.new("d", "DECIMATE"); d.ratio = min(1, n / total); d.use_collapse_triangulate = True; e = q.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = e.to_mesh(); me.calc_loop_triangles(); M = np.array(q.matrix_world); v = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; no = np.empty(len(me.loops) * 3); me.loops.foreach_get("normal", no) if hasattr(me.loops[0], "normal") else None; no = no.reshape(-1, 3) @ np.linalg.inv(M[:3, :3]); uv = np.empty(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2); T = np.array([t.loops[:] for t in me.loop_triangles]); L = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", L); P.append(v[L[T]]); N.append(no[T]); U.append(uv[T]); e.to_mesh_clear()
            P, N, U = (np.concatenate(x) for x in (P, N, U)); P, N = P[..., [0, 2, 1]], N[..., [0, 2, 1]]; N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-9); keep[f"{key}|{k}|p"], keep[f"{key}|{k}|n"], keep[f"{key}|{k}|u"] = P.astype(np.float32), N.astype(np.float32), U.astype(np.float32); print("  ", key, "tier", k, len(P), "triangles", P.reshape(-1, 3).min(0).round(3), P.reshape(-1, 3).max(0).round(3), "uv", U.reshape(-1, 2).min(0).round(3), U.reshape(-1, 2).max(0).round(3))
np.savez_compressed(out, **keep); print("written", out)
