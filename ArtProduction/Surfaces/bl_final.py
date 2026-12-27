# blender -b --factory-startup --python bl_final.py -- [tier]    the finished prefab as a scene for bl_shot.py: scene/final.blend. Closes the circle: what is shown is what Unity gets.
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_common import *
import final
bpy.ops.wm.read_factory_settings(use_empty=True)
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "bl_build.py"), encoding="utf-8").read(); exec(src[src.index('TEX = WORK'):src.index("stats = {}")])      # own() only
tier = int(sys.argv[-1]) if sys.argv[-1].isdigit() else 0; col = collection("DH_FINAL"); from mathutils import Matrix; R, raw = final.renderers()
last = {g: max(r["tier"] for r in R if r["group"] == g) for g in {r["group"] for r in R}}
for r in R:
    if r["tier"] != min(tier, last[r["group"]]): continue
    m = U.unity_mesh(r["file"], r["mesh"]); me = mesh_data(r["mesh"], m["v"], m["t"], m["n"], m["uv"], np.zeros(len(m["t"]), int), m["vi"]); o = bpy.data.objects.new(r["path"].split("/", 1)[1], me); col.objects.link(o); o.matrix_world = Matrix((C @ r["W"] @ C.T).tolist())
    f = r["mats"][0]; n = os.path.basename(f)[:-4]; me.materials.append(own(n) if n.startswith("DH_CABIN_") else urp(f)); o.visible_shadow = bool(r["shadow"])
prefab(U.ROOT + "/Assets/Art/Production/Variants/DH_RADIO_RECEIVER_V01.prefab", col, np.array([[math.cos(math.radians(8)), 0, math.sin(math.radians(8)), .72], [0, 1, 0, 1.7235], [-math.sin(math.radians(8)), 0, math.cos(math.radians(8)), 2.1], [0, 0, 0, 1]]))
bpy.ops.wm.save_as_mainfile(filepath=WORK + "/scene/final.blend", compress=True); print("FINAL", len(col.objects), "objects, tier", tier)
