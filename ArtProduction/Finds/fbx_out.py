"""Blender: out/ID.npz -> fbx/ID.fbx, ID_LOD1.fbx, ID_LOD2.fbx and ID.json, with the settings of Props/propkit.py, so unity.py of the props can build the prefab.   fbx_out.py -- ID SHORT"""
import bpy, sys, os, json, numpy as np
from math import pi
from mathutils import Matrix as M
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"; ID, SHORT = sys.argv[sys.argv.index("--") + 1:][:2]; g = np.load(HERE + "out/%s.npz" % ID); os.makedirs(HERE + "fbx", exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True)
def mesh(name, l, flip=True):
    v, n, uv, t = [g[k + str(l)] for k in ("v", "n", "uv", "t")]; s = np.array([-1, -1, 1.]) if flip else np.ones(3); me = bpy.data.meshes.new(name); me.from_pydata((v * s).tolist(), [], t.tolist()); me.uv_layers.new(name="UV0").data.foreach_set("uv", uv[t].astype(np.float32).ravel()); me.polygons.foreach_set("use_smooth", np.ones(len(t), dtype=bool)); me.normals_split_custom_set((n * s)[t].reshape(-1, 3).tolist()); me.update(); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o
if __name__ == "__main__":
    info = dict(id=ID, px=1024, scale=0, tiers=[], groups=dict(Body=dict(pivot=[0, 0, 0], parent=None)), notes=[])
    for l in range(3):
        bpy.ops.object.select_all(action="DESELECT"); name = "%s_Body_LOD%d" % (SHORT, l); o = mesh(name, l); o.select_set(True); co = np.array([v.co[:] for v in o.data.vertices]); lo, hi = co.min(0), co.max(0); path = "%sfbx/%s%s.fbx" % (HERE, ID, "_LOD%d" % l if l else "")
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, bake_anim=False, add_leaf_bones=False, axis_forward="-Z", axis_up="Y", bake_space_transform=True, global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS")
        info["tiers"].append(dict(file=os.path.basename(path), tris=len(o.data.polygons), parts=dict(Body=dict(mesh=name, tris=len(o.data.polygons), verts=len(co), min=[-hi[0], lo[2], -hi[1]], max=[-lo[0], hi[2], -lo[1]])))); bpy.data.objects.remove(o)
    json.dump(info, open("%sfbx/%s.json" % (HERE, ID), "w"), indent=1); print("fbx", [x["tris"] for x in info["tiers"]])
