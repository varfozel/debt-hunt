"""Lets split.py read and write FBX files with plain Python: of Blender's FBX add-on only the three files are loaded that do not need Blender to run. Import this before split.
The add-on is looked for beside the program named in BLENDER, then in the usual folders; FBX_IO may name its folder."""
import glob, os, sys, types


def find():
    tries = [os.environ.get("FBX_IO", "")]; program = os.environ.get("BLENDER", ""); tail = "/*/scripts/addons_core/io_scene_fbx"
    for folder in ([os.path.dirname(program)] if program else []) + ["C:/Program Files/Blender Foundation/Blender*", "/Applications/Blender.app/Contents/Resources", "/usr/share/blender"]: tries += sorted(glob.glob(folder + tail), reverse=True)
    for t in tries:
        if t and os.path.exists(t + "/parse_fbx.py"): return t
    sys.exit("Blender's FBX add-on was not found. Set the variable BLENDER to the path of the program.")


if "bpy" not in sys.modules and "io_scene_fbx" not in sys.modules: m = types.ModuleType("io_scene_fbx"); m.__path__ = [find()]; sys.modules["io_scene_fbx"] = m
