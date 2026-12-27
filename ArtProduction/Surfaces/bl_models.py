# What is inside the library models: objects, triangles, size, uv box, pictures.
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy, sys, os, glob, numpy as np
for n in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    f = glob.glob((DH_LIBRARY + "/polyhaven/models/%s/*.gltf") % n)
    if not f: print("MISSING", n); continue
    bpy.ops.import_scene.gltf(filepath=f[0])
    for o in bpy.data.objects:
        if o.type != "MESH": continue
        m = o.data; m.calc_loop_triangles(); co = np.array([o.matrix_world @ v.co for v in m.vertices]); uv = np.empty(len(m.loops) * 2); m.uv_layers[0].data.foreach_get("uv", uv) if m.uv_layers else None; uv = uv.reshape(-1, 2)
        im = sorted({x.image.name for s in o.material_slots if s.material and s.material.use_nodes for x in s.material.node_tree.nodes if x.type == "TEX_IMAGE" and x.image})
        a = 0
        g = np.zeros((128, 128), bool)
        for t in m.loop_triangles:
            u = uv[list(t.loops)].mean(0); g[int(np.clip(u[1], 0, .999) * 128), int(np.clip(u[0], 0, .999) * 128)] = True
        print("%s | %s | tris %d | size %s min %s | uv %s %s fill %.2f | mats %d %s | %s" % (n, o.name, len(m.loop_triangles), np.round(co.max(0) - co.min(0), 3), np.round(co.min(0), 2), np.round(uv.min(0), 2), np.round(uv.max(0), 2), g.mean(), len(o.material_slots), [s.material.blend_method if s.material else None for s in o.material_slots], im))
