# blender -b --factory-startup --python bl_base.py      writes scene/base.blend: the cabin as it is today
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_common import *
bpy.ops.wm.read_factory_settings(use_empty=True)
cabin = collection("Base_0"); o = prefab(U.ROOT + "/Assets/Art/WorldLocations/Base_0.prefab", cabin)
print("renderers", len(o), "materials", len(bpy.data.materials), "images", len(bpy.data.images))
os.makedirs(WORK + "/scene", exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=WORK + "/scene/base.blend", compress=True)
