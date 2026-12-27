"""The stump, second step, in Blender: presses the fine surface into a normal map, takes the shade of the thing itself, writes the models.
  blender -b --factory-startup --python bake.py -- bake,export        needs out/shape.npz of paint.py
  blender -b --factory-startup --python bake.py -- look [names]       pictures, needs the finished textures of finish.py"""
import math, os, sys, time
import bpy, numpy as np
from mathutils import Matrix as M, Vector as V
OUT = os.environ.get("STUMP_OUT", os.path.dirname(os.path.abspath(__file__)) + "/out").replace("\\", "/"); do, *names = sys.argv[sys.argv.index("--") + 1:]; do = do.split(","); A = 2048; Z = np.load(OUT + "/shape.npz")
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.render.threads_mode = "FIXED"; sc.render.threads = 4; sc.view_settings.view_transform = "Standard"
CPU = bool(os.environ.get("STUMP_CPU")); c = bpy.context.preferences.addons["cycles"].preferences            # STUMP_CPU=1: without the graphics card
for kind in () if CPU else ("OPTIX", "CUDA", "HIP", "METAL"):
    try: c.compute_device_type = kind; c.refresh_devices()
    except TypeError: continue
    for d in c.devices: d.use = d.type == kind
    if any(d.use for d in c.devices): sc.cycles.device = "GPU"; sc.cycles.denoiser = "OPTIX" if kind == "OPTIX" else "OPENIMAGEDENOISE"; break


def thing(name, v, f, uv=None):
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], f.tolist()); me.polygons.foreach_set("use_smooth", np.ones(len(f), bool))
    if uv is not None: me.uv_layers.new(name="UV0").data.foreach_set("uv", uv.astype(np.float32).ravel())
    me.update(); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); return o


def tier(k, shells=(0, 1, 2, 3, 4), name=None):
    on = np.isin(Z[f"s{k}"], shells); f, uv = Z[f"f{k}"][on], Z[f"uv{k}"][on]; used, at = np.unique(f, return_inverse=True); return thing(name or f"Stump_LOD{k}", Z[f"v{k}"][used], at.reshape(-1, 3), uv)


def bake(ob, kind, n, src=None):
    im = bpy.data.images.new("bake", A, A, alpha=True, float_buffer=True); im.colorspace_settings.name = "Non-Color"; im.pixels.foreach_set(np.full(A * A * 4, -7, np.float32)); m = bpy.data.materials.new("bake"); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im; t.select = True; m.node_tree.nodes.active = t; ob.data.materials.clear(); ob.data.materials.append(m)
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    if src: src.select_set(True)
    bpy.context.view_layer.objects.active = ob; sc.cycles.samples = n; t0 = time.time()
    bpy.ops.object.bake(type=kind, margin=0, use_clear=False, normal_space="TANGENT", use_selected_to_active=bool(src), cage_extrusion=.018 if src else 0, max_ray_distance=.045 if src else 0)
    a = np.empty(A * A * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(A, A, 4)[::-1]; print(f"  {kind}: {time.time() - t0:.0f} s, painted {(a[..., 0] > -1).mean():.0%}", flush=True); return a[..., :3].copy()


if "bake" in do:
    F = Z["fine"]; h, w = F.shape[:2]; i, j = np.meshgrid(np.arange(w), np.arange(h - 1)); q = np.stack([(j + 1) * w + i, (j + 1) * w + (i + 1) % w, j * w + (i + 1) % w, j * w + i], -1).reshape(-1, 4)
    me = bpy.data.meshes.new("fine"); me.vertices.add(h * w); me.vertices.foreach_set("co", F.astype(np.float32).ravel()); me.loops.add(q.size); me.loops.foreach_set("vertex_index", q.astype(np.int32).ravel()); me.polygons.add(len(q)); me.polygons.foreach_set("loop_start", np.arange(len(q), dtype=np.int32) * 4); me.polygons.foreach_set("use_smooth", np.ones(len(q), bool)); me.update(calc_edges=True)
    fine = bpy.data.objects.new("fine", me); sc.collection.objects.link(fine); side = tier(0, (0,), "side"); normal = bake(side, "NORMAL", 4, fine); bpy.data.objects.remove(fine); bpy.data.objects.remove(side)
    g = thing("ground", np.array([(-9, -9, -.03), (9, -9, -.03), (9, 9, -.03), (-9, 9, -.03)]), np.array([(0, 1, 2, 3)])); w_ = bpy.data.worlds.new("w"); sc.world = w_; w_.light_settings.distance = .4; whole = tier(0, (0, 1, 2), "whole"); plates = tier(0, (3, 4), "plates"); shade = bake(whole, "AO", 96 if CPU else 160)      # the loose plates borrow bark from another place of the sheet, they only throw shade
    np.savez(OUT + "/bake.npz", normal=normal, shade=shade); [bpy.data.objects.remove(x) for x in (whole, plates, g)]

if "export" in do:
    os.makedirs(OUT + "/fbx", exist_ok=True)
    for k in range(3):
        bpy.ops.object.select_all(action="DESELECT"); o = tier(k); o.data.transform(M.Rotation(math.pi, 4, "Z")); o.data.update(); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.export_scene.fbx(filepath=f"{OUT}/fbx/DH_STUMP_V01{'' if not k else f'_LOD{k}'}.fbx", use_selection=True, object_types={"MESH"}, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, bake_anim=False, add_leaf_bones=False,
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=True, global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS"); n = len(o.data.polygons); bpy.data.objects.remove(o)
        # read back: the game sees x to the right, y up, z ahead, that is (x, z, y) of the numbers in shape.npz
        from io_scene_fbx import parse_fbx
        one = lambda e, i: next(c for c in e.elems if c.id == i); g = one(one(parse_fbx.parse(f"{OUT}/fbx/DH_STUMP_V01{'' if not k else f'_LOD{k}'}.fbx")[0], b"Objects"), b"Geometry"); v = np.array(one(g, b"Vertices").props[0]).reshape(-1, 3) * (-1, 1, 1); q = np.array(one(g, b"PolygonVertexIndex").props[0]); q = np.where(q < 0, -q - 1, q).reshape(-1, 3); a, b = v[q].reshape(-1, 9), Z[f"v{k}"][Z[f"f{k}"]][..., [0, 2, 1]].reshape(-1, 9)
        off = min(np.abs(a - np.roll(b, 3 * r, 1)).max(1).max() for r in range(3)); e1, e2 = v[q[:, 1]] - v[q[:, 0]], v[q[:, 2]] - v[q[:, 0]]; mid = v[q].mean(1); up = (np.cross(e1, e2) * mid * (1, 0, 1)).sum(1); print(f"  model {k}: {n} triangles, farthest corner from the plan {off * 1000:.3f} mm, faces that look outward in the file {(up > 0).mean():.0%}", flush=True)

if "look" in do or "clay" in do:
    m = bpy.data.materials.new("stump"); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]
    if "look" in do:
        def tex(n, srgb=0): x = t.nodes.new("ShaderNodeTexImage"); x.image = bpy.data.images.load(f"{OUT}/png/DH_STUMP_{n}.png"); x.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; x.image.alpha_mode = "CHANNEL_PACKED"; return x
        mu = t.nodes.new("ShaderNodeMix"); mu.data_type = "RGBA"; mu.blend_type = "MULTIPLY"; mu.inputs[0].default_value = .6; t.links.new(tex("BaseColor", 1).outputs[0], mu.inputs[6]); t.links.new(tex("Occlusion").outputs[0], mu.inputs[7]); t.links.new(mu.outputs[2], b.inputs["Base Color"])
        inv = t.nodes.new("ShaderNodeInvert"); t.links.new(tex("MetallicSmoothness").outputs[1], inv.inputs[1]); t.links.new(inv.outputs[0], b.inputs["Roughness"]); nn = t.nodes.new("ShaderNodeNormalMap"); t.links.new(tex("Normal").outputs[0], nn.inputs[1]); t.links.new(nn.outputs[0], b.inputs["Normal"])
    else: b.inputs[0].default_value = (.35, .32, .28, 1); b.inputs["Roughness"].default_value = .7
    for x in ("Specular IOR Level",): b.inputs[x].default_value = .3
    fm = bpy.data.materials.new("floor"); fm.use_nodes = True; k = fm.node_tree; no = k.nodes.new("ShaderNodeTexNoise"); no.inputs["Scale"].default_value = 9; no.inputs["Detail"].default_value = 8; ra = k.nodes.new("ShaderNodeValToRGB"); ra.color_ramp.elements[0].color = (.030, .024, .015, 1); ra.color_ramp.elements[1].color = (.095, .075, .048, 1); ra.color_ramp.elements[0].position = .35; ra.color_ramp.elements[1].position = .7; k.links.new(no.outputs[0], ra.inputs[0]); k.links.new(ra.outputs[0], k.nodes["Principled BSDF"].inputs[0])
    n = 160; q = np.linspace(-5, 5, n); X, Y = np.meshgrid(q, q); g = thing("floor", np.c_[X.ravel(), Y.ravel(), (.010 * np.sin(X * 3 + 1) * np.cos(Y * 2.3) + .006 * np.sin(X * 11) * np.sin(Y * 9)).ravel()], np.array([(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(n - 1) for i in range(n - 1)])); g.data.materials.append(fm)
    w_ = bpy.data.worlds.new("w"); sc.world = w_; w_.use_nodes = True; bg = w_.node_tree.nodes["Background"]; sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.angle = .1; sc.collection.objects.link(sun); fire = bpy.data.objects.new("f", bpy.data.lights.new("f", "POINT")); fire.data.color = (1, .47, .16); fire.data.shadow_soft_size = .18; sc.collection.objects.link(fire); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.sensor_fit = "VERTICAL"
    made = [tier(k) for k in range(3)]
    for o in made: o.data.materials.append(m)
    def on(a, d, h): return V((d * math.cos(math.radians(a)), d * math.sin(math.radians(a)), h))
    SHOTS = {"a": (0, on(-50, 1.75, 1.35), (0, 0, .30), 40, "day"), "b": (0, on(70, 1.75, 1.35), (0, 0, .30), 40, "day"), "c": (0, on(190, 1.75, 1.35), (0, 0, .30), 40, "day"), "top": (0, on(-60, .55, 1.55), (0, 0, .62), 34, "day"), "low": (0, on(245, 1.35, .45), (0, 0, .30), 45, "day"), "fire": (0, on(152, 2.3, 1.62), (0, .1, .35), 45, "fire"), "torch": (0, on(20, 2.2, 1.62), (0, 0, .30), 40, "torch"), "tier1": (1, on(-50, 1.75, 1.35), (0, 0, .30), 40, "day"), "tier2": (2, on(-50, 1.75, 1.35), (0, 0, .30), 40, "day")}
    os.makedirs(OUT + "/look", exist_ok=True); sc.render.resolution_x, sc.render.resolution_y = 960, 720; sc.cycles.samples = 64; sc.cycles.use_denoising = True
    for name in names or SHOTS:
        k, eye, at, fov, light = SHOTS[name]
        for i, o in enumerate(made): o.hide_render = i != k
        cam.location = eye; cam.rotation_euler = (V(at) - eye).to_track_quat("-Z", "Y").to_euler(); cam.data.angle = math.radians(fov); sun.rotation_euler = (math.radians(50), 0, math.radians(20)); sun.data.energy = 3.4 if light == "day" else 0; bg.inputs[0].default_value = (.44, .52, .58, 1) if light == "day" else (.010, .016, .026, 1); fire.data.energy = {"day": 0, "fire": 55, "torch": 190}[light]
        fire.data.color = (1, .47, .16) if light == "fire" else (1, .93, .82); fire.location = (-.25, 1.15, .45) if light == "fire" else eye + V((.2, 0, -.2)); sc.render.filepath = f"{OUT}/look/{name}.png"; t0 = time.time(); bpy.ops.render.render(write_still=True); print(f"  look {name} {time.time() - t0:.0f} s", flush=True)
