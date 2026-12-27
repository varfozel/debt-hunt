"""Blender: the finished files on a forest floor, as the game would light them. Writes look/raw/*.exr, look_post.py makes the pictures.
  look.py -- ID view,view,.. [size=960x640] [spp=24] [gpu=1] [glow=4]
A view: name@day|night|lamp@eye x,y,z@aim x,y,z@fov[@tier][@pose]   metres, Z up, the front of a find looks to -Y; pose: turns in degrees x,y,z and height"""
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy, sys, os, json, math, time, numpy as np
from mathutils import Vector as V, Matrix as M, Euler
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"; a = sys.argv[sys.argv.index("--") + 1:]; opt = dict(x.split("=", 1) for x in a if "=" in x and "@" not in x); a = [x for x in a if "@" in x or "=" not in x]; ID = a[0]; LIB = (DH_LIBRARY + "/")
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.render.threads_mode = "FIXED"; sc.render.threads = int(opt.get("thr", 4)); sc.cycles.device = "CPU"
if opt.get("gpu") == "1":
    c = bpy.context.preferences.addons["cycles"].preferences; c.compute_device_type = "OPTIX"; c.refresh_devices()
    for d in c.devices: d.use = d.type == "OPTIX"
    sc.cycles.device = "GPU"
sc.cycles.samples = int(opt.get("spp", 24)); sc.cycles.use_denoising = True; sc.cycles.max_bounces = 4; sc.render.resolution_x, sc.render.resolution_y = [int(x) for x in opt.get("size", "960x640").split("x")]; sc.render.image_settings.file_format = "OPEN_EXR"; sc.render.image_settings.color_depth = "16"; sc.view_settings.view_transform = "Raw"
def tex(nt, path, srgb): n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(path, check_existing=True); n.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"; n.image.alpha_mode = "CHANNEL_PACKED"; return n
def lit(name, base, normal=None, ms=None, ao=None, em=None, rough=None, scale=1, glow=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; L = nt.links.new; c = tex(nt, base, True); col = c.outputs[0]
    if ao: q = tex(nt, ao, False); mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MULTIPLY"; I = {i.identifier: i for i in mx.inputs}; I["Factor_Float"].default_value = .55; L(col, I["A_Color"]); L(q.outputs[0], I["B_Color"]); col = next(o for o in mx.outputs if o.identifier == "Result_Color")
    L(col, b.inputs["Base Color"])
    if normal: n = tex(nt, normal, False); nn = nt.nodes.new("ShaderNodeNormalMap"); L(n.outputs[0], nn.inputs["Color"]); L(nn.outputs[0], b.inputs["Normal"])
    if ms: q = tex(nt, ms, False); s = nt.nodes.new("ShaderNodeSeparateColor"); L(q.outputs[0], s.inputs[0]); L(s.outputs[0], b.inputs["Metallic"]); i = nt.nodes.new("ShaderNodeMath"); i.operation = "SUBTRACT"; i.inputs[0].default_value = 1; L(q.outputs[1], i.inputs[1]); L(i.outputs[0], b.inputs["Roughness"])
    if rough: q = tex(nt, rough, False); L(q.outputs[0], b.inputs["Roughness"])
    if em: q = tex(nt, em, True); L(q.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = glow; b.name = "GLOW"
    if scale != 1:
        co = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (scale,) * 3; L(co.outputs["UV"], mp.inputs[0])
        for n in nt.nodes:
            if n.type == "TEX_IMAGE": L(mp.outputs[0], n.inputs[0])
    return m
# the floor: leaves of the kind the game uses, with real height
F = LIB + "polyhaven/textures/forest_leaves_02/"; fs = {k: next((os.path.join(r, f) for r, _, x in os.walk(F) for f in x if k in f.lower() and f.lower().endswith((".jpg", ".png"))), None) for k in ("diff", "nor_gl", "rough", "disp")}
def ground():
    n = 420; w = 9.; g = bpy.data.meshes.new("floor"); u = np.linspace(-1, 1, n); u = np.sign(u) * np.abs(u) ** 2.2 * w; x, y = np.meshgrid(u, u); im = bpy.data.images.load(fs["disp"]); iw, ih = im.size; px = np.empty(iw * ih * im.channels, np.float32); im.pixels.foreach_get(px); d = px.reshape(ih, iw, -1)[..., 0]; s = .62; h = d[(((y * s) % 1) * ih).astype(int) % ih, (((x * s) % 1) * iw).astype(int) % iw]; h = (h - np.median(d)) * .045 + .02 * np.sin(x * .9 + 1) * np.sin(y * .7); r = np.hypot(x, y); h -= .0
    v = np.stack([x, y, h], -1).reshape(-1, 3); q = np.arange(n * n).reshape(n, n); f = np.stack([q[:-1, :-1], q[:-1, 1:], q[1:, 1:], q[1:, :-1]], -1).reshape(-1, 4); g.from_pydata(v.tolist(), [], f.tolist()); uv = g.uv_layers.new(name="u"); li = np.empty(len(g.loops), np.int32); g.loops.foreach_get("vertex_index", li); uv.data.foreach_set("uv", (v[li][:, :2] * s).astype(np.float32).ravel()); g.polygons.foreach_set("use_smooth", np.ones(len(g.polygons), dtype=bool)); g.materials.append(lit("floor", fs["diff"], fs["nor_gl"], rough=fs["rough"])); o = bpy.data.objects.new("floor", g); bpy.context.collection.objects.link(o); return lambda X, Y: float(np.sort(h[(np.abs(x - X) < .10) & (np.abs(y - Y) < .10)])[-40:].mean()) if ((np.abs(x - X) < .10) & (np.abs(y - Y) < .10)).any() else 0.
H = ground()
def trunk(x, y, r):
    m = bpy.data.materials.get("bark") or lit("bark", LIB + "ambientcg/materials/Bark012/Bark012_2K-JPG_Color.jpg", LIB + "ambientcg/materials/Bark012/Bark012_2K-JPG_NormalGL.jpg", rough=LIB + "ambientcg/materials/Bark012/Bark012_2K-JPG_Roughness.jpg"); m.name = "bark"; n = 20; g = bpy.data.meshes.new("t"); v = [(x + r * math.cos(k / n * 6.2832) * (1.25 if z == 0 else 1), y + r * math.sin(k / n * 6.2832) * (1.25 if z == 0 else 1), zz) for z, zz in enumerate((-.1, .5, 5)) for k in range(n + 1)]; f = [(j * (n + 1) + k, j * (n + 1) + k + 1, (j + 1) * (n + 1) + k + 1, (j + 1) * (n + 1) + k) for j in range(2) for k in range(n)]; g.from_pydata(v, [], f); uv = g.uv_layers.new(name="u")
    for p in g.polygons:
        for l in p.loop_indices: i = g.loops[l].vertex_index; uv.data[l].uv = ((i % (n + 1)) / n * 2, v[i][2] * 1.1)
        p.use_smooth = True
    g.materials.append(m); o = bpy.data.objects.new("t", g); bpy.context.collection.objects.link(o)
for q in ((-1.9, 2.6, .17), (1.7, 3.4, .21), (.5, 6.2, .24), (-3.4, 5.4, .19), (3.6, 1.2, .16), (-2.8, .2, .15), (2.7, 6.9, .22), (-.9, 8.2, .2)): trunk(*q)
P = HERE + "png/" + ID; have = lambda k: P + "_%s.png" % k if os.path.exists(P + "_%s.png" % k) else None; mat = lit(ID, have("BaseColor"), have("Normal"), have("MetallicSmoothness"), have("Occlusion"), have("Emission"), glow=float(opt.get("glow", 4))); mat.use_backface_culling = True; obs = {}
GL = [float(x) for x in opt.get("glass", ".75,.82,.78,.16").split(",")]
def glass(o):
    g = bpy.data.materials.new("glass"); g.use_nodes = True; b = g.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = .06; b.inputs["Transmission Weight"].default_value = .0; b.inputs["Alpha"].default_value = GL[3]; b.inputs["Base Color"].default_value = (*GL[:3], 1); o.data.materials.clear(); o.data.materials.append(g)
def tier(l):
    if l not in obs:
        before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=HERE + "fbx/%s%s.fbx" % (ID, "_LOD%d" % l if l else ""), use_custom_normals=True); new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]; root = bpy.data.objects.new("root%d" % l, None); bpy.context.collection.objects.link(root); obs[l] = (root, new)
        for o in new: o.data.materials.clear(); o.data.materials.append(mat); o.parent = root; o.matrix_parent_inverse = M(); o["rest"] = 1
        for o in new:
            if "Glass" in o.name: glass(o)
        # the file is turned half round for Unity: turn it back
        for o in new: o.matrix_world = M.Rotation(math.pi, 4, "Z") @ o.matrix_world
        print("tier", l, sum(len(o.data.polygons) for o in new), "faces", [tuple(round(x, 4) for x in o.matrix_world.to_euler()) for o in new][:2])
    return obs[l]
# others beside it: with=ID:x:y:turn;ID:x:y:turn  (wt=TIER)
GLASS = {"DH_LOOT_BRANDY_V01": (.035, .075, .035, .62)}
for q in [x for x in opt.get("with", "").split(";") if x]:
    i2, x2, y2, t2 = q.split(":")[:4]; x2, y2, t2 = float(x2), float(y2), float(t2); wt = int(opt.get("wt", 0)); P2 = HERE + "png/" + i2; h2 = lambda k: P2 + "_%s.png" % k if os.path.exists(P2 + "_%s.png" % k) else None; m2 = lit(i2, h2("BaseColor"), h2("Normal"), h2("MetallicSmoothness"), h2("Occlusion")); m2.use_backface_culling = True
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=HERE + "fbx/%s%s.fbx" % (i2, "_LOD%d" % wt if wt else ""), use_custom_normals=True)
    for o in [o for o in bpy.data.objects if o not in before and o.type == "MESH"]:
        o.data.materials.clear(); o.data.materials.append(m2); o.matrix_world = M.Translation((x2, y2, H(x2, y2))) @ M.Rotation(math.pi + math.radians(t2), 4, "Z") @ o.matrix_world
        if "Glass" in o.name: old = GL; GL = GLASS.get(i2, (.75, .82, .78, .16)); glass(o); GL = old
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.sensor_fit = "VERTICAL"; cam.data.clip_start = .01
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); bpy.context.collection.objects.link(sun); sun.rotation_euler = Euler((math.radians(46), 0, math.radians(40))); sun.data.angle = math.radians(9); sun.data.color = (1, .93, .82)
lamp = bpy.data.objects.new("lamp", bpy.data.lights.new("lamp", "SPOT")); bpy.context.collection.objects.link(lamp); lamp.data.spot_size = math.radians(48); lamp.data.spot_blend = .8; lamp.data.shadow_soft_size = .02; lamp.data.color = (.90, .96, 1)
ember = bpy.data.objects.new("ember", bpy.data.lights.new("ember", "POINT")); bpy.context.collection.objects.link(ember); ember.data.energy = 166 * float(opt.get("power", 1)); ember.data.color = (.42, 1, .72); ember.data.shadow_soft_size = .02; EM = float(opt.get("ember", 0))
w = bpy.data.worlds.new("sky"); sc.world = w; w.use_nodes = True; bg = w.node_tree.nodes.get("Background") or w.node_tree.nodes.new("ShaderNodeBackground"); os.makedirs(HERE + "look/raw", exist_ok=True)
for q in a[1:]:
    p = q.split("@"); name, light, eye, aim, fov = p[0], p[1], V([float(x) for x in p[2].split(",")]), V([float(x) for x in p[3].split(",")]), float(p[4]); l = int(p[5]) if len(p) > 5 and p[5] else 0; ps = [float(x) for x in p[6].split(",")] if len(p) > 6 else [0, 0, 0, 0]; root, new = tier(l)
    for k, (r, n) in obs.items():
        for o in n: o.hide_render = k != l
    g0 = H(0, 0); root.matrix_world = M.Translation((0, 0, g0 + ps[3])) @ Euler([math.radians(x) for x in ps[:3]]).to_matrix().to_4x4(); eye = eye + V((0, 0, g0)); aim = aim + V((0, 0, g0)); cam.location = eye; cam.rotation_euler = (aim - eye).to_track_quat("-Z", "Y").to_euler(); cam.data.angle = math.radians(fov); day = light == "day"
    ember.hide_render = day or not EM; ember.location = (0, 0, g0 + ps[3] + EM)
    if "GLOW" in mat.node_tree.nodes: mat.node_tree.nodes["GLOW"].inputs["Emission Strength"].default_value = .02 if day else float(opt.get("glow", 4))
    sun.data.energy = 2.3 if day else 0; sun.hide_render = not day; lamp.hide_render = light != "lamp"; bg.inputs[0].default_value = (.62, .72, .84, 1) if day else (.045, .075, .11, 1); bg.inputs[1].default_value = .85 if day else .30; d = (aim - eye).length; lamp.location = eye + V((.16, 0, -.18)); lamp.rotation_euler = (aim - lamp.location).to_track_quat("-Z", "Y").to_euler(); lamp.data.energy = 60 * max(.6, d) ** 1.1
    sc.render.filepath = HERE + "look/raw/%s_%s.exr" % (ID, name); t = time.time(); bpy.ops.render.render(write_still=True); print("view", name, round(time.time() - t, 1), "s", flush=True)
