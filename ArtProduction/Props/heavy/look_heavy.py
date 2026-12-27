"""Heavy goods for the handcart, seen before anything is imported: straight from the CC0 library, beside and on the game's own cart.
  blender -b --factory-startup -P look_heavy.py -- OUT_FOLDER VIEW,VIEW...
Positions in Unity's numbers (x to the right, y up, z ahead). Every picture 16 samples."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import math, os, sys, glob
import bpy
from mathutils import Matrix as M, Vector as V, Euler
OUT, WHAT = sys.argv[sys.argv.index("--") + 1:][:2]; os.makedirs(OUT, exist_ok=True); L = (DH_LIBRARY + "/polyhaven/models/"); G = (DH_PROJECT + "/Assets/")
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; back = lambda p: V((-p[0], -p[2], p[1]))
sc.render.engine = "CYCLES"; c = bpy.context.preferences.addons["cycles"].preferences; c.compute_device_type = "OPTIX"; c.refresh_devices()
for d in c.devices: d.use = d.type == "OPTIX"
sc.cycles.device = "GPU"; sc.cycles.samples = 16; sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"; sc.view_settings.exposure = float(os.environ.get("EXPOSURE", -.35)); sc.render.threads_mode = "FIXED"; sc.render.threads = 4


def mat(name, path, tiles=0, rough=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]
    def tex(p, srgb):
        x = t.nodes.new("ShaderNodeTexImage"); x.image = bpy.data.images.load(p); x.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
        if tiles: q, s = t.nodes.new("ShaderNodeTexCoord"), t.nodes.new("ShaderNodeMapping"); s.inputs[3].default_value = (tiles, tiles, 1); t.links.new(q.outputs[0], s.inputs[0]); t.links.new(s.outputs[0], x.inputs[0])
        return x
    if rough is None:
        t.links.new(tex(path + "_BaseColor.png", 1).outputs[0], b.inputs["Base Color"]); ms = tex(path + "_MetallicSmoothness.png", 0); ms.image.alpha_mode = "CHANNEL_PACKED"; inv = t.nodes.new("ShaderNodeInvert"); t.links.new(ms.outputs[1], inv.inputs[1]); t.links.new(inv.outputs[0], b.inputs["Roughness"]); nm = tex(path + "_Normal.png", 0)
    else: t.links.new(tex(path + "_Albedo.jpg", 1).outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = rough; nm = tex(path + "_Normal.jpg", 0)
    nn = t.nodes.new("ShaderNodeNormalMap"); t.links.new(nm.outputs[0], nn.inputs[1]); t.links.new(nn.outputs[0], b.inputs["Normal"]); return m


def fresh(what):
    old = set(bpy.data.objects); what(); return [o for o in bpy.data.objects if o not in old]
bpy.ops.mesh.primitive_plane_add(size=80); ground = bpy.context.object; ground.data.materials.append(mat("ground", G + "Art/VisualPrototype/Canopy/Ground/ForestFloor", 28, .95))
# ---- the cart
cart = bpy.data.objects.new("cart", None); sc.collection.objects.link(cart); wood = mat("cart", G + "Campaign/Props/DH_HANDCART_V01/DH_CART")
for o in fresh(lambda: bpy.ops.import_scene.fbx(filepath=G + "Campaign/Props/DH_HANDCART_V01/DH_HANDCART_V01_SPLIT.fbx", use_custom_normals=True)):
    if not o.name.endswith("LOD0"): bpy.data.objects.remove(o); continue
    o.data.materials.clear(); o.data.materials.append(wood); w = o.matrix_world.copy(); o.parent = cart; o.matrix_world = M.Translation(back((-.611268, .5, .394251) if "WheelL" in o.name else (.611268, .5, .394251) if "WheelR" in o.name else (0, 0, 0))) @ w
bpy.context.view_layer.update(); cart.matrix_world = M.Translation((0, 0, 0)); PITCH = math.degrees(math.asin(.0))
# ---- the goods
def good(name, part, left_out=(), scale=1., after=None):
    e = bpy.data.objects.new(name, None); sc.collection.objects.link(e); new = fresh(lambda: bpy.ops.import_scene.gltf(filepath=glob.glob(f"{L}{part}/*.gltf")[0])); names = {o.name.split(".")[0]: o for o in new}
    if after: after(names)
    bpy.context.view_layer.update(); gone = [o for o in new if any(x in o.name for x in left_out)]
    for o in new:
        if o.parent is None: w = o.matrix_world.copy(); o.parent = e; o.matrix_world = w
    for o in gone: bpy.data.objects.remove(o)
    bpy.context.view_layer.update(); pts = [o.matrix_world @ V(k) for o in e.children_recursive if o.type == "MESH" for k in o.bound_box]; lo, hi = [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]; tri = sum(len(o.data.loop_triangles) or sum(len(q.vertices) - 2 for q in o.data.polygons) for o in e.children_recursive if o.type == "MESH")
    mid = V(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2])); e["mid"] = mid; e["k"] = scale; e.hide_render = True; print(f"{name}: {(hi[0] - lo[0]) * scale:.2f} wide {(hi[2] - lo[2]) * scale:.2f} high {(hi[1] - lo[1]) * scale:.2f} deep, {tri} triangles", flush=True); return e
def put(e, at, turn, tip=(0, 0)): e.matrix_world = M.Translation(back(at)) @ Euler((math.radians(tip[0]), math.radians(tip[1]), math.radians(turn))).to_matrix().to_4x4() @ M.Scale(e["k"], 4) @ M.Translation(-V(e["mid"]))
def away(e): put(e, (0, -50, 0), 0)
def shut(n):
    for k, a in (("treasure_chest_lid", None),):
        if k in n: n[k].rotation_mode = "XYZ"; n[k].rotation_euler = (0, 0, 0)
def closed(n):  # the lid of the red chest lies open to the back: turn it with its hinge until it lies on the chest
    for k in ("metal_tool_chest_lid", "metal_tool_chest_hinge_lid"):
        if k in n: print(k, tuple(round(x, 3) for x in n[k].location), [round(x, 3) for x in n[k].rotation_quaternion], [round(x, 2) for x in n[k].dimensions])
def drawer(n):
    for k in n:
        if "drawer" in k: n[k].location.y += .17 if n[k].location.y < 0 else -.17; print(k, tuple(n[k].location))
ALL = dict(generator=("portable_generator", (), 1), register=("CashRegister_01", (), 1, drawer), bust=("marble_bust_01", (), 1.15), television=("Television_01", (), 1), toolchest=("metal_tool_chest", (), 1, closed), drill=("drill_press_01", ("plug",), 1), wheel=("spinning_wheel_01", (), 1), stove=("electric_stove", (), 1), gas=("small_lpg_tank", (), 1), drum=("barrel_stove", (), 1), chest=("treasure_chest", (), .8, shut), olddrill=("old_drill_press", ("cable",), 1), radio=("vintage_radio_transceiver", ("antenna", "morse", "microphone", "cable"), 1.6), compressor=("old_military_compressor", (), 1), nightstand=("ClassicNightstand_01", (), 1), clock=("vintage_telephone_wall_clock", (), 1.2))
things = {k: good(k, *v) for k, v in ALL.items()}
# ---- light: a low sun between trees and a gray sky, as in the game; or night with the flashlight
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; sky = w.node_tree.nodes["Background"]; sky.inputs[0].default_value = (.40, .50, .55, 1); sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.color = (1, .90, .76); sun.data.angle = .02; sun.rotation_euler = (math.radians(52), 0, math.radians(140)); sc.collection.objects.link(sun)
lamp = bpy.data.objects.new("l", bpy.data.lights.new("l", "SPOT")); lamp.data.spot_size = math.radians(48); lamp.data.spot_blend = .7; lamp.data.color = (1, .95, .85); sc.collection.objects.link(lamp); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.sensor_fit = "VERTICAL"; cam.data.clip_start = .05
def draw(name, eye, aim, fov, size, light="day"):
    sun.data.energy = {"day": 2.6, "shade": 0, "night": 0}[light]; sky.inputs[1].default_value = {"day": .45, "shade": .42, "night": .004}[light]; lamp.data.energy = 260 if light == "night" else 0; cam.location = back(eye); cam.rotation_euler = (back(aim) - back(eye)).to_track_quat("-Z", "Y").to_euler(); lamp.location = back((eye[0] + .2, eye[1] - .3, eye[2])); lamp.rotation_euler = cam.rotation_euler; cam.data.angle = math.radians(fov); sc.render.resolution_x, sc.render.resolution_y = size; sc.render.filepath = f"{OUT}/{name}.png"; bpy.ops.render.render(write_still=True); print("drawn", name, flush=True)
WHAT = WHAT.split(",")
if "row" in WHAT:  # everybody in one line, near and as a piece of the full picture at 15 m
    put_cart = M.Translation(back((0, -30, 0))); cart.matrix_world = put_cart; names = list(ALL); n = len(names)
    for i, k in enumerate(names): put(things[k], ((i % 8 - 3.5) * 1.05, 0, 0 if i < 8 else -1.5), 180 + (18 if i % 2 else -14))
    draw("row_near", (0, 2.0, -7.0), (0, .25, -.6), 38, (1280, 420)); draw("row_15", (0, 1.65, -15.5), (0, .3, -.6), 21.8, (640, 360)); draw("row_15_shade", (0, 1.65, -15.5), (0, .3, -.6), 21.8, (640, 360), "shade"); draw("row_night", (0, 1.65, -9.5), (0, .3, -.6), 30, (853, 360), "night")
SIX = os.environ.get("SIX", "generator,register,bust,television,toolchest,drill").split(",")
if "cart" in WHAT:
    cart.matrix_world = M.Translation((0, 0, 0))
    for e in things.values(): away(e)
    F = .715; spots = [(-.02, F, .05), (-.02, F, .60), (0, F, 1.08)]
    for i, k in enumerate(SIX): put(things[k], ((-1.75, -1.05, 0)[i % 3] if i < 3 else (1.2, 1.85, 1.55)[i % 3], 0, (.2, .75, -.9)[i % 3] if i < 3 else (.1, .75, -.75)[i % 3]), 180 + (20, -25, 12, -20, 15, -30)[i])
    draw("beside", (-1.6, 1.75, -4.3), (0, .45, .2), 38, (854, 480)); draw("beside_15", (-4, 1.65, -14.5), (0, .5, .2), 21.8, (640, 360))
    for part, name in ((SIX[:3], "on_a"), (SIX[3:], "on_b")):
        for e in things.values(): away(e)
        for i, k in enumerate(part): put(things[k], spots[i], 180 + (8, -10, 14)[i])
        draw(name, (-1.9, 1.75, -2.6), (0, .75, .45), 38, (854, 480))
    draw("on_b_night", (-1.9, 1.75, -2.9), (0, .75, .45), 38, (640, 360), "night")
