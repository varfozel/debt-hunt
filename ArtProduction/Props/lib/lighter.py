"""Makes a delivered model lighter: takes the object of an FBX, collapses edges, saves corners, normals and places on the sheet.
  blender -b --factory-startup -t 2 -P lighter.py -- OUT.npz NAME FILE.fbx TRIANGLES[,TRIANGLES ...] [NAME FILE TRIANGLES ...]      env SPLIT: folder of split.py. Unity's numbers go in and out."""
import bpy, os, sys
import numpy as np
sys.path[:0] = [os.environ["SPLIT"]]; import plain, split
a = sys.argv[sys.argv.index("--") + 1:]; out = a[0]; keep = dict(np.load(out)) if os.path.exists(out) else {}
for name, path, want in zip(a[1::3], a[2::3], a[3::3]):
    G = list(split.read(path)[0].values())[0]; idx, end = np.asarray(G.idx), np.flatnonzero(G.end); s = np.r_[0, end[:-1] + 1]; tri = np.array([[p, p + j, p + j + 1] for p, q in zip(s, end) for j in range(1, q - p)]); P, N, U = G.v[idx[tri]], G.normal[tri], G.uv[0][1][tri]
    v, w = np.unique(np.round(P.reshape(-1, 3), 5), axis=0, return_inverse=True); w = np.ravel(w).reshape(-1, 3); ok = (w[:, 0] != w[:, 1]) & (w[:, 1] != w[:, 2]) & (w[:, 0] != w[:, 2]); w, N, U = w[ok], N[ok], U[ok]; bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], w.tolist()); print(name, len(w), "triangles,", len(me.polygons), "taken"); me.uv_layers.new(name="u").data.foreach_set("uv", U.reshape(-1)); me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool)); me.normals_split_custom_set(N.reshape(-1, 3).tolist()); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    for k, n in enumerate(int(x) for x in want.split(",")):
        d = o.modifiers.new("d", "DECIMATE"); d.ratio = min(1, n / len(w)); d.use_collapse_triangulate = True; e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); m.calc_loop_triangles(); L = np.empty(len(m.loop_triangles) * 3, int); m.loop_triangles.foreach_get("loops", L); L = L.reshape(-1, 3); c = np.empty(len(m.vertices) * 3); m.vertices.foreach_get("co", c); c = c.reshape(-1, 3); vi = np.empty(len(m.loops), int); m.loops.foreach_get("vertex_index", vi); nn = np.array([x.vector[:] for x in m.corner_normals]); uu = np.empty(len(m.loops) * 2); m.uv_layers[0].data.foreach_get("uv", uu); uu = uu.reshape(-1, 2)
        keep[f"{name}|{k}|p"], keep[f"{name}|{k}|n"], keep[f"{name}|{k}|u"] = c[vi[L]].astype(np.float32), nn[L].astype(np.float32), uu[L].clip(0, 1).astype(np.float32); print("  tier", k, len(L), "triangles", c.min(0).round(4), c.max(0).round(4)); e.to_mesh_clear(); o.modifiers.remove(d)
np.savez_compressed(out, **keep); print("written", out)
