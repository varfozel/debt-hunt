# blender -b scene/base.blend --python bl_shot.py -- night,day inside,bench [samples] [WxH] [interior.blend|-] [tag]
# Linear EXR out; post.py turns it into what URP shows (bloom, neutral tone mapping, vignette, colour adjustments).
import sys, os, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_common import *
a = sys.argv[sys.argv.index("--") + 1:]; modes = a[0].split(","); shots = a[1].split(","); spp = int(a[2]) if len(a) > 2 else 24
size = tuple(map(int, a[3].split("x"))) if len(a) > 3 else (1280, 720); extra = a[4] if len(a) > 4 else "-"; tag = a[5] if len(a) > 5 else "base"
STAGE = os.environ.get("DH_STAGE", "")                       # prepare: load everything and save it for the card; render: the scene comes prepared
S = bpy.context.scene
if extra != "-" and STAGE != "render":
    with bpy.data.libraries.load(WORK + "/scene/" + extra, link=False) as (src, dst): dst.collections = [c for c in src.collections if c in ("DH_LOD0", "DH_OUT0")] or [c for c in src.collections if c.startswith("DH_")]      # the nearest tier only: all of them at once shadow each other
    for c in dst.collections:
        if c.name not in S.collection.children: S.collection.children.link(c)
    # the loaded file brings its own copy of the light group: without this the new pieces keep its dim default light at every hour
    for g in [g for g in bpy.data.node_groups if g.name.startswith("DH_Ambient.")]: g.user_remap(light_group()); print("LIGHT GROUP joined", g.name, g.users)
LOOK = json.load(open(WORK + "/source/look.json")); SHEET = json.load(open(WORK + "/scene/%s.json" % tag.split("_")[0])) if tag.startswith("sheet") else None      # finished props in a row, see bl_sheet.py
if SHEET: LOOK["cameras"].update(SHEET["cameras"])
import lamps as LP
HOURS, AIR = LP.look(); l2 = lambda c: np.array(lin(c))
def hour(mode):
    """a mode of the preview from the hours of CampaignLook.cs and the lamps of lamps.py: 'night', 'day', 'golden' ... inside; 'outday', 'outnight' ... outside"""
    out = mode.startswith("out"); n = mode[3:] if out else mode; h = dict(HOURS[n]); dark = n in ("blue", "night", "fullMoon", "stormNight", "mistNight"); lit = [] if not dark else [("Supper", (-2.26, 1.15 + LP.SUPPER["up"], -.75), LP.SUPPER), ("Workbench", (2.37, 1.37 + LP.BENCH["up"], -1.73), LP.BENCH), ("Hang", (-1.80, 1.835 + LP.HANG["up"], -.74), LP.HANG)]
    h["sky"] = LP.DAYSKY if n == "day" else h["sky"]; share = LP.INDOOR; warm = sum((l2(LP.WICK) * v["power"] * .96 for _, _, v in lit), np.zeros(3)) * AIR["hearth"] * (not out); k = 1 if out else share; amb = {a: l2(h[b]) * k + warm * c for a, b, c in (("Sky", "sky", 1.), ("Equator", "equator", .75), ("Ground", "ground", .5))}
    L = [dict(name=a, at=b, color=LP.WICK, power=v["power"] * .96, range=v["range"], shadow=False) for a, b, v in lit]; f = LP.FIRE; at = np.array((-1.93, .55, 1.04)); L.append(dict(name="Firebox", at=at.tolist(), to=(at + f["to"]).tolist(), spot=f["angle"], inner=f["inner"], color=f["color"], power=f["power"] * .96, range=f["range"]))
    for i, (a, b, w) in enumerate(LP.WINDOWS): L.append(dict(name="Window%d" % i, at=a, to=b, spot=LP.WINDOW["angle"], inner=LP.WINDOW["inner"], color=LP.skylight(h["sky"]), power=LP.WINDOW["gain"] * w, range=LP.WINDOW["range"]))
    if dark: L.append(dict(name="Porch", at=(-.99, 1.84 + .2, -3.5), color=(1, .66, .34), power=2.4 * .96, range=8, shadow=False))
    if SHEET: L = [dict(l, color=LP.WICK) for l in SHEET["lamps"]] if dark else []
    height = dict(day=44, golden=14, dawn=14, night=32, fullMoon=32).get(n, 30)
    return dict(ambient_linear=amb, reflect_linear=dict(Sky=l2(h["zenith"]) * h["mirror"] * k, Equator=l2(h["horizon"]) * h["mirror"] * k, Ground=l2(h["ground"]) * h["mirror"] * k), sun=dict(color=h["light"], power=h["power"], pitch=height, yaw=132 + (145 if dark else 0)), back=h["fog"], lights=L, window=list(LP.pane([float(c) for c in l2(h["fog"])])), amber=1. if dark else 0.)
if STAGE != "render" and "open" not in tag and os.path.exists(WORK + "/scene/door.json"):          # the game shuts the door at the start, the prefab holds it open
    from mathutils import Matrix
    D = Matrix((C @ np.array(json.load(open(WORK + "/scene/door.json"))) @ C.T).tolist())
    for o in bpy.data.objects:
        if "CabinDoor" in o.name: o.matrix_world = D @ o.matrix_world
# textures that I have made anew take the place of the project's own
if STAGE != "render" and "old" not in tag:
    for im in bpy.data.images:
        f = os.path.normpath(bpy.path.abspath(im.filepath)).replace("\\", "/"); k = f.find("/Assets/")
        if k >= 0 and "/work/" not in f and os.path.exists(WORK + f[k:]): im.filepath = WORK + f[k:]; im.reload(); print("SWAP", f[k + 8:])
# and nothing is shown sharper than the import settings leave it
def limit(f):
    m = f + ".meta"; k = f.find("/Assets/"); m = m if os.path.exists(m) else U.ROOT + f[k:] + ".meta"
    if "/cabin/tex/" in f or "/KIT_Shared/" in f: return 2048
    if k < 0 or not os.path.exists(m): return 4096
    t = open(m, encoding="utf-8").read(); d = t.split("buildTarget: Standalone")[-1].split("spriteSheet")[0]; g = lambda x, y: int(x.split(y + ": ")[1].split()[0]); own = "buildTarget: Standalone" in t and g(d, "overridden")
    return g(d, "maxTextureSize") if own else (1024 if "_BaseColor" in f or f.endswith("_Emission.png") else 512) if "/Art/Production/" in f else g(t.split("DefaultTexturePlatform")[-1], "maxTextureSize") if "DefaultTexturePlatform" in t else 2048
if STAGE != "render" and "full" not in tag:
    n = 0
    for im in bpy.data.images:
        f = os.path.normpath(bpy.path.abspath(im.filepath)).replace("\\", "/")
        if not im.filepath or not os.path.exists(f): continue
        q = limit(f)
        if max(im.size) > q: k = q / max(im.size); im.scale(max(1, int(im.size[0] * k)), max(1, int(im.size[1] * k))); n += 1
    print("SCALED", n, "pictures to their import size")
if STAGE == "prepare":
    for im in bpy.data.images:
        if im.source == "FILE" and im.filepath and im.users: im.pack()
    bpy.ops.wm.save_as_mainfile(filepath=WORK + "/scene/ready_%s.blend" % tag, compress=False); print("READY", tag, round(os.path.getsize(WORK + "/scene/ready_%s.blend" % tag) / 1e6), "MB"); sys.stdout.flush(); os._exit(0)
# --- cameras: (eye, target) in prefab space ---------------------------------------------------------
CAM = LOOK["cameras"]
def camera(name):
    from mathutils import Vector
    eye, at = CAM[name][:2]; fov = CAM[name][2] if len(CAM[name]) > 2 else 65
    c = bpy.data.objects.get("Eye") or bpy.data.objects.new("Eye", bpy.data.cameras.new("Eye"))
    if c.name not in S.collection.objects: S.collection.objects.link(c)
    e = Vector((eye[0], eye[2], eye[1])); t = Vector((at[0], at[2], at[1])); c.location = e; c.rotation_euler = (t - e).to_track_quat("-Z", "Y").to_euler()
    c.data.sensor_fit = "VERTICAL"; c.data.angle_y = math.radians(fov); c.data.clip_start = .03; c.data.clip_end = 600; S.camera = c
# --- lights: Unity numbers -> Blender watts (out = albedo * I / d2 in URP, albedo * P / (4 pi2 d2) here) ---
def point(name, at, color, power, rng, size=.02, shadow=True):
    d = bpy.data.lights.new(name, "POINT"); d.energy = power * 4 * math.pi ** 2; d.color = lin(color); d.shadow_soft_size = size; d.use_shadow = shadow; d.use_nodes = True
    # soft end of the range: (1-(d/r)^4)^2
    T = d.node_tree; T.nodes.clear(); e = T.nodes.new("ShaderNodeEmission"); o = T.nodes.new("ShaderNodeOutputLight"); lp = T.nodes.new("ShaderNodeLightPath"); T.links.new(e.outputs[0], o.inputs[0])
    def mth(op, x, y=0.):
        n = T.nodes.new("ShaderNodeMath"); n.operation = op; T.links.new(x, n.inputs[0]) if hasattr(x, "links") else setattr(n.inputs[0], "default_value", x); T.links.new(y, n.inputs[1]) if hasattr(y, "links") else setattr(n.inputs[1], "default_value", y); return n.outputs[0]
    k = mth("MAXIMUM", mth("SUBTRACT", 1., mth("POWER", mth("DIVIDE", lp.outputs["Ray Length"], rng), 4.)), 0.); T.links.new(mth("MULTIPLY", k, k), e.inputs[1])
    ob = bpy.data.objects.new("L_" + name, d); ob.location = (at[0], at[2], at[1]); S.collection.objects.link(ob)
def spot(l):
    """URP's cone: ((cos a - cos outer) / (cos inner - cos outer))^2 with an inner angle of 0, on a point light"""
    point(l["name"], l["at"], l["color"], l["power"], l["range"], l.get("size", .02), l.get("shadow", False)); from mathutils import Vector
    ob = bpy.data.objects["L_" + l["name"]]; a, b = l["at"], l["to"]; ob.rotation_euler = Vector((b[0] - a[0], b[2] - a[2], b[1] - a[1])).to_track_quat("-Z", "Y").to_euler(); T = ob.data.node_tree; N, L = T.nodes, T.links
    e = next(n for n in N if n.type == "EMISSION"); old = e.inputs[1].links[0].from_socket; c = N.new("ShaderNodeTexCoord"); x = N.new("ShaderNodeSeparateXYZ"); L.new(c.outputs["Normal"], x.inputs[0]); o = math.cos(math.radians(l["spot"] / 2)); inn = math.cos(math.radians(l.get("inner", 0) / 2))
    def mth(op, *v):
        n = N.new("ShaderNodeMath"); n.operation = op
        for k, q in enumerate(v): L.new(q, n.inputs[k]) if hasattr(q, "links") else setattr(n.inputs[k], "default_value", q)
        return n.outputs[0]
    s = mth("MINIMUM", mth("MAXIMUM", mth("DIVIDE", mth("SUBTRACT", mth("MULTIPLY", x.outputs[2], SIGN), o), max(inn - o, 1e-3)), 0.), 1.); L.new(mth("MULTIPLY", old, mth("MULTIPLY", s, s)), e.inputs[1])
SIGN = -1.                                                   # the lamp looks along its own -z
def lights(mode):
    for o in [o for o in bpy.data.objects if o.name.startswith("L_")]: bpy.data.objects.remove(o)
    M = hour(mode); g = light_group().nodes
    for k in ("Sky", "Equator", "Ground"):
        g["Ambient" + k].outputs[0].default_value = (*M["ambient_linear"][k], 1); g["Reflect" + k].outputs[0].default_value = (*M["reflect_linear"][k], 1)
    s = M["sun"]; d = bpy.data.lights.new("Sun", "SUN"); d.energy = s["power"] * math.pi; d.color = lin(s["color"]); d.angle = math.radians(.6); ob = bpy.data.objects.new("L_Sun", d); S.collection.objects.link(ob)
    from mathutils import Vector
    p, y = math.radians(s["pitch"]), math.radians(s["yaw"]); f = Vector((math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), -math.sin(p))); ob.rotation_euler = f.to_track_quat("-Z", "Y").to_euler()
    for m in bpy.data.materials:
        n = m.node_tree and m.node_tree.nodes.get("DayGlow")
        if n: n.outputs[0].default_value = (*M.get("window", (0, 0, 0)), 1)
    if "amber" in M:                                         # the panes that the game lights at dusk
        for m in bpy.data.materials:
            if m.name.startswith("U_GlazingAmber"):
                for n in m.node_tree.nodes:
                    if n.type == "MIX" and any(l_.from_node.type == "TEX_IMAGE" and "_Emission" in l_.from_node.image.filepath for l_ in m.node_tree.links if l_.to_node == n): n.inputs[7].default_value = (M["amber"],) * 3 + (1,)
    if mode.startswith("out") and not bpy.data.objects.get("Ground"):
        f = next(p for p in U.guids().values() if p.endswith("PH_ForestFloor_Albedo.jpg")); g = new_material("Ground"); shade(g, tex(g, f).outputs[0], 0., .95, 1., None); r = np.random.default_rng(1); k = np.linspace(-26, 26, 53); X, Z = np.meshgrid(k, k); near = np.clip((np.maximum(np.abs(X) - 3.4, np.abs(Z + .6) - 3.8)) / 4, 0, 1); Y = -.03 + r.normal(0, .05, X.shape) * near
        v = np.stack([X, Y, Z], -1).reshape(-1, 3); i = np.arange(52 * 53).reshape(52, 53)[:, :52].ravel(); t = np.concatenate([np.stack([i, i + 53, i + 1], 1), np.stack([i + 1, i + 53, i + 54], 1)]); o = bpy.data.objects.new("Ground", mesh_data("Ground", v, t, None, v[:, [0, 2]] / 2.2)); o.data.materials.append(g); S.collection.objects.link(o)
    for l in M["lights"]:
        if l.get("spot"): spot(l); continue
        point(l["name"], l["at"], l["color"], l["power"], l["range"], l.get("size", .02), l.get("shadow", True))
    w = S.world or bpy.data.worlds.new("W"); S.world = w; w.use_nodes = True; T = w.node_tree; T.nodes.clear(); b = T.nodes.new("ShaderNodeBackground"); o = T.nodes.new("ShaderNodeOutputWorld"); T.links.new(b.outputs[0], o.inputs[0]); b.inputs[0].default_value = (*lin(M["back"]), 1); b.inputs[1].default_value = 1
    v = w.cycles_visibility; v.diffuse = v.glossy = v.scatter = v.transmission = False
    for ob in bpy.data.objects:      # the plain cups of the project: mugs of the cabin stand in their place
        if ob.name.split(".")[0].split("/")[-1] in ("Cup", "Flue") and "old" not in " ".join(sys.argv): ob.hide_render = True
    for ob in bpy.data.objects:      # things that only burn at night
        if ob.get("night") is not None: ob.hide_render = (M["amber"] == 0) == bool(ob["night"])
S.render.engine = "CYCLES"; Y = S.cycles
CPU = os.environ.get("DH_CPU")                               # somebody plays on the graphics card: four idle threads do it
if CPU: S.render.threads_mode = "FIXED"; S.render.threads = int(os.environ.get("DH_THREADS", 3)); Y.device = "CPU"
else:
  try:
    P = bpy.context.preferences.addons["cycles"].preferences; P.compute_device_type = "OPTIX"; P.get_devices(); [setattr(d, "use", d.type == "OPTIX") for d in P.devices]; Y.device = "GPU"
  except Exception as e: print("CPU", e)
Y.samples = spp; Y.use_denoising = True; Y.denoiser = "OPENIMAGEDENOISE" if CPU else "OPTIX"; Y.max_bounces = 0 if "bounce" not in tag else 3; Y.diffuse_bounces = Y.glossy_bounces = Y.max_bounces; Y.transparent_max_bounces = 12; Y.use_adaptive_sampling = False; Y.use_light_tree = True
Y.sample_clamp_direct = 0; S.render.resolution_x, S.render.resolution_y = size; S.render.resolution_percentage = 100; S.render.use_persistent_data = True; S.view_settings.view_transform = "Raw"
S.render.image_settings.file_format = "OPEN_EXR"; S.render.image_settings.color_depth = "16"; S.render.image_settings.color_mode = "RGB"
os.makedirs(WORK + "/look/exr", exist_ok=True)
if "clay" in tag:                    # layout stage: shape only
    m = new_material("Clay"); shade(m, (.35, .33, .3, 1), 0., .8, 1., None, two_sided=True); bpy.context.view_layer.material_override = m
for md in modes:
    lights(md)
    for s in shots:
        if time.time() > float(os.environ.get("DH_UNTIL", 1e12)): print("LATE", tag, s, md); continue      # others wait for the card
        camera(s); S.render.filepath = WORK + "/look/exr/%s_%s_%s.exr" % (tag, s, md); bpy.ops.render.render(write_still=True); print("SHOT", S.render.filepath)
