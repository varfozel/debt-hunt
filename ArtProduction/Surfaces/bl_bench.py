"""bl_bench.py   a study for the plan, nothing of it is in the game: the workbench in four stages, and the room after a bad night.
CPU:   blender -b --factory-startup --python bl_bench.py -- prepare        opens the prepared room, brings models of the library and own shapes (bench_geo.py), saves scene/ready_bench3.blend
Card:  blender -b --factory-startup --python bl_bench.py -- render [SPP] [WxH] [1,2,3,4,hurt]"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import sys, os, json, math, time
here = os.path.dirname(os.path.abspath(__file__)) + "/"; sys.path.insert(0, here); import bpy; a = sys.argv[sys.argv.index("--") + 1:]; SC = (DH_WORK + "/work/cabin/scene/"); LIB = (DH_LIBRARY + "/polyhaven/models/")
bpy.ops.wm.open_mainfile(filepath=SC + ("ready_r8.blend" if a[0] == "prepare" else "ready_bench3.blend"))
from bl_common import *
from mathutils import Matrix, Vector
V = lambda *q: np.array(q, float); S3 = V((1, 0, 0), (0, 0, 1), (0, 1, 0)); KI = np.linalg.inv(V((1, 0, 0), (0, 0, -1), (0, 1, 0))); unit = lambda v: np.asarray(v, float) / np.linalg.norm(v)
def turn(a=None, b=None, c=None):
    """where the model's right, up and front point in the room; one may be left out"""
    a, b, c = (None if q is None else unit(q) for q in (a, b, c)); a = -np.cross(b, c) if a is None else a; b = -np.cross(c, a) if b is None else b; c = -np.cross(a, b) if c is None else c; return np.stack([unit(a), unit(b), unit(c)], 1)
FACE = turn(b=(0, 1, 0), c=(-1, 0, 0)); LABEL = []
def yaw(d, M=FACE): d = math.radians(d); c, s = math.cos(d), math.sin(d); return V((c, 0, s), (0, 1, 0), (-s, 0, c)) @ M
def skin(old, hue=None, dim=1.):
    """a library material shaded like the game's"""
    n = "S_%s_%s_%s" % (old.name, hue, dim); m = bpy.data.materials.get(n)
    if m: return m
    f = {}
    for q in old.node_tree.nodes:
        if q.type == "TEX_IMAGE" and q.image: p = bpy.path.abspath(q.image.filepath).replace("\\", "/"); f["diff" if "_diff" in p else "arm" if "_arm" in p else "nor" if "_nor" in p else "rough" if "_rough" in p else "x"] = p
    b = next((q for q in old.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None); glass = b and b.inputs["Transmission Weight"].default_value > .4; m = new_material(n); N, L = m.node_tree.nodes, m.node_tree.links
    if glass or "diff" not in f: return shade(m, (.10, .12, .115, 1), 0., .06, 1., None, .25)
    c = tex(m, f["diff"]).outputs[0]
    if hue is not None: h = N.new("ShaderNodeHueSaturation"); h.inputs["Hue"].default_value, h.inputs["Saturation"].default_value, h.inputs["Value"].default_value = hue[0], hue[1], dim; L.new(c, h.inputs["Color"]); c = h.outputs[0]
    me, ro, oc = 0., .6, 1.
    if "arm" in f: s = N.new("ShaderNodeSeparateColor"); L.new(tex(m, f["arm"], True).outputs[0], s.inputs[0]); oc, ro, me = s.outputs[0], s.outputs[1], s.outputs[2]
    n_ = None
    if "nor" in f: k = N.new("ShaderNodeNormalMap"); L.new(tex(m, f["nor"], True).outputs[0], k.inputs[1]); n_ = k.outputs[0]
    return shade(m, c, me, ro, oc, n_)
def sign(obs, frm, to):
    for o in obs: o["frm"], o["to"] = frm, to
def note(obs, text, frm):
    p = np.concatenate([np.array([o.matrix_world @ Vector(c) for c in o.bound_box]) for o in obs if o.type == "MESH"])[:, [0, 2, 1]]; lo, hi = p.min(0), p.max(0); LABEL.append(dict(text=text, frm=frm, at=[float(v) for v in ((lo + hi) / 2 * [1, 0, 1] + [0, hi[1], 0])], mid=[float(v) for v in (lo + hi) / 2])); print("BROUGHT", text, lo.round(3), hi.round(3))
def bring(name, at, M=FACE, k=1., frm=1, to=4, only=None, hue=None, dim=1., text=None):
    old = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=LIB + name + "/" + next(f for f in os.listdir(LIB + name) if f.endswith(".gltf"))); new = [o for o in bpy.data.objects if o not in old]; T = np.eye(4); T[:3, :3] = S3 @ (M * k) @ KI; T[:3, 3] = S3 @ V(*at); bpy.context.view_layer.update(); W_ = {o: Matrix(T.tolist()) @ o.matrix_world for o in new}
    for o in new: o.parent = None
    for o in new: o.matrix_world = W_[o]
    keep = [o for o in new if o.type == "MESH" and "Icosphere" not in o.name and (only is None or any(q in o.name for q in only))]; [bpy.data.objects.remove(o) for o in new if o not in keep]
    for o in keep:
        for i, s in enumerate(o.material_slots): s.material = skin(s.material, hue, dim) if s.material and not s.material.name.startswith("S_") else s.material
    bpy.context.view_layer.update(); sign(keep, frm, to); note(keep, text or name, frm) if text != "" else None; return keep
OWN = dict(np.load(SC + "bench_own.npz"))
def own(name, at, M=None, frm=1, to=4, text=None):
    M = np.eye(3) if M is None else M; o = []
    for i in range(1, 99):
        q = "%s|%d|" % (name, i)
        if q + "P" not in OWN: break
        c = OWN[q + "c"]; mt = bpy.data.materials.get("O_%s" % c.round(3).tolist()) or shade(new_material("O_%s" % c.round(3).tolist()), (*c[:3], 1), float(c[3]), float(c[4]), 1., None, two_sided=True); P, N, T = OWN[q + "P"] @ M.T + V(*at), OWN[q + "N"] @ M.T, OWN[q + "T"]; me = mesh_data("own_" + q, P, T, N[T.ravel()], None, None, T.ravel()) if False else mesh_data("own_" + q, P[T].reshape(-1, 3), np.arange(T.size).reshape(-1, 3), N[T].reshape(-1, 3)); me.materials.append(mt); x = bpy.data.objects.new("own_%s_%d" % (name, i), me); bpy.context.scene.collection.objects.link(x); o.append(x)
    bpy.context.view_layer.update(); sign(o, frm, to); note(o, text or name, frm) if text != "" else None; return o
ROOM = lambda front: turn(b=(0, 1, 0), c=(-np.asarray(front, float)))      # own shapes look along -z
def lathe_yaw(d): d = math.radians(d); c, s = math.cos(d), math.sin(d); return V((c, 0, s), (0, 1, 0), (-s, 0, c))
if a[0] == "prepare":
    B = bpy.data.objects["Ranger quarters/RepairBench"]; import bmesh; b = bmesh.new(); B.data = B.data.copy(); b.from_mesh(B.data); M = np.array(B.matrix_world); seen = set(); gone = []; co = {}
    bmesh.ops.remove_doubles(b, verts=b.verts, dist=1e-5); b.verts.ensure_lookup_table()
    for v in b.verts:                                         # the plain old vice and the small things on the top leave
        if v in seen: continue
        st, grp = [v], []; seen.add(v)
        while st:
            q = st.pop(); grp.append(q)
            for e in q.link_edges:
                w = e.other_vert(q)
                if w not in seen: seen.add(w); st.append(w)
        p = (M[:3, :3] @ np.array([q.co for q in grp]).T).T + M[:3, 3]; p = p[:, [0, 2, 1]]; lo, hi = p.min(0), p.max(0)
        if hi[0] < 2.45 and lo[2] > -1.95 and hi[2] < -1.70 and lo[1] > .67 or lo[1] > .835 and hi[2] - lo[2] < .20 and hi[0] < 2.75: gone += grp
    bmesh.ops.delete(b, geom=gone, context="VERTS"); b.to_mesh(B.data); print("GONE", len(gone), "points of the old vice")
    T = .868; ob = bpy.data.objects; sign([ob["Ranger quarters/ToolBoard"]], 9, 9); sign([ob["Ranger quarters/StormLamp"]], 1, 1); sign([o for o in ob if o.name.startswith("twineball")], 9, 9); LABEL.append(dict(text="DH_REPAIR_BENCH_V01 (is there)", frm=1, at=[2.36, .80, -1.00], mid=[2.36, .80, -1.0])); note([ob["Ranger quarters/StormLamp"]], "DH_STORM_LAMP_V01 (is there)", 1)
    UP = turn(b=(-1, 0, 0), c=(0, 1, 0)); DOWN = turn(b=(0, -1, 0), c=(-1, 0, 0)); wx = 3.055; flat = lambda d: turn(b=(math.cos(math.radians(d)), 0, math.sin(math.radians(d))), c=(0, 1, 0))
    # 1: a bench, a vice, a hammer, an oil can
    bring("bench_vice_01", (2.405, T, -1.84), FACE, frm=1); bring("cross_pein_hammer", (2.66, T + .012, -1.52), flat(118), frm=1, to=1); bring("small_oil_can_01", (2.86, T, -1.24), yaw(200), frm=1, to=2); bring("can_rusted", (2.90, T, -.74), yaw(30), .8, frm=1, to=1)
    # 2: the first machine, a drill press for metal; its tools on the wall and a lamp that reaches the bench
    own("battens", (3.088, 1.08, -1.39), ROOM((-1, 0, 0)), 2, 4, "battens (own)"); bring("rusted_hacksaw", (wx, 1.60, -1.70), FACE, frm=2); y = 1.335
    bring("adjustable_wrench", (wx, y - .19, -.93), FACE, frm=2); bring("combination_wrench", (wx, y - .145, -1.03), UP, frm=2); bring("combination_wrench", (wx, y - .145, -1.09), UP, .82, frm=2, text=""); bring("cross_pein_hammer", (wx, y - .16, -1.21), FACE, frm=2, text=""); bring("tongue_groove_pliers", (wx, y - .19, -1.34), UP, frm=2); bring("flathead_screwdriver", (wx, y - .045, -1.45), DOWN, frm=2); bring("screwdriver", (wx, y - .072, -1.51), DOWN, frm=2, text=""); bring("vintage_hand_drill", (wx - .02, y - .23, -1.66), FACE, frm=2); bring("clipboard", (wx + .015, y - .14, -1.93), UP, .8, frm=2); bring("handsaw_wood", (wx, 1.605, -.82), turn(a=(1, 0, 0), b=(0, 1, 0)), frm=2)
    bring("hanging_industrial_lamp", (2.66, 1.70 + .83, -1.42), yaw(0), .62, frm=2); bring("metal_toolbox", (2.66, .222, -.84), yaw(0), frm=2); bring("drill_press_01", (2.70, T, -.64), yaw(-10), frm=2, text="MACHINE 1: drill_press_01")
    # 3: the second machine, a soldering set for electric things
    bring("vintage_spacecraft_instrument", (2.92, T + .135, -1.09), yaw(4), frm=3, text="MACHINE 2: vintage_spacecraft_instrument (tester)"); own("solder", (2.56, T, -1.13), ROOM(unit((-1, 0, .08))), 3, 4, "soldering iron, reel, flux (own)"); own("tubes", (2.74, T, -1.08), ROOM(unit((-1, 0, .10))), 3, 4, "radio tubes (own)"); bring("brass_blowtorch", (2.90, T, -1.42), yaw(35), frm=3); bring("retro_multimeter", (2.70, T, -1.36), yaw(-14), .8, frm=3)
    # 4: the third machine, a jeweller's case for fine things
    own("drawers", (2.95, T, -1.68), ROOM((-1, 0, 0)), 4, 4, "MACHINE 3: chest of small drawers (own)"); own("scales", (2.74, T, -1.66), ROOM(unit((-1, 0, .22))), 4, 4, "balance scales (own)"); own("wheel", (2.80, T, -1.97), ROOM(unit((-1, 0, .30))), 4, 4, "polishing wheel (own)"); own("mat", (2.52, T, -1.50), ROOM(unit((-1, 0, .06))), 4, 4, "felt mat (own)"); own("stand", (2.60, T + .003, -1.40), ROOM(unit((-.75, 0, -.66))), 4, 4, ""); lens = unit((-.75, 0, -.66)); c = V(2.60, T + .003 + .222, -1.40) + lens * .065
    bring("magnifying_glass_01", tuple(c), turn(b=tuple(lens), c=(0, 1, 0)), .80, frm=4); bring("pocket_watch", (2.47, T + .012, -1.52), turn(b=unit((1, 0, .5)), c=(0, 1, 0)), 1.15, frm=4); bring("brass_goblets", (2.52, T, -1.68), yaw(0), .75, frm=4, only=["goblet_02"], text="brass_goblets"); bring("industrial_wall_lamp", (3.085, 1.66, -.52), FACE, .75, frm=4)
    # --- the room after a bad night (stage 9 = only there)
    m = new_material("Claws"); t = tex(m, (DH_WORK + "/work/cabin/tex/claws4.png")); k = m.node_tree.nodes.new("ShaderNodeNormalMap"); m.node_tree.links.new(tex(m, (DH_WORK + "/work/cabin/tex/claws4_n.png"), True).outputs[0], k.inputs[1]); shade(m, t.outputs[0], 0., .8, 1., k.outputs[0], t.outputs[1], two_sided=True)
    def claw(at, right, up, w, h):
        r, u = unit(right) * w / 2, unit(up) * h / 2; P = np.stack([V(*at) - r - u, V(*at) + r - u, V(*at) + r + u, V(*at) - r + u]); n = np.cross(unit(up), unit(right)); me = mesh_data("claw", P[[0, 2, 1, 0, 3, 2]], np.arange(6).reshape(2, 3), np.repeat([n], 6, 0), V((0, 0), (1, 0), (1, 1), (0, 1))[[0, 2, 1, 0, 3, 2]]); me.materials.append(m); o = bpy.data.objects.new("claw", me); bpy.context.scene.collection.objects.link(o); sign([o], 9, 9)
    claw((1.13, 1.42, -2.442), (-1, 0, .0), (.22, 1, 0), .34, .78); claw((-1.02, .95, -2.442), (-1, 0, 0), (-.18, 1, 0), .30, .62); claw((.05, .0235, -1.45), (1, 0, .12), (.10, 0, -1), .42, 1.05); claw((.62, .0235, -.35), (1, 0, -.5), (-.5, 0, -1), .36, .85)
    D = bpy.data.objects["Ranger quarters/CabinDoor"]; X = lambda o, h: (o.__setitem__("hurt", [float(v) for r in h for v in r]))
    def pose(o, pivot, rx=0, ry=0, rz=0, shift=(0, 0, 0)): p = Vector((pivot[0], pivot[2], pivot[1])); R = Matrix.Rotation(math.radians(-ry), 4, "Z") @ Matrix.Rotation(math.radians(rx), 4, "X") @ Matrix.Rotation(math.radians(rz), 4, "Y"); X(o, (Matrix.Translation(p + Vector((shift[0], shift[2], shift[1]))) @ R @ Matrix.Translation(-p) @ o.matrix_world))
    pose(D, (-.76, .10, -2.55), ry=-38, rz=7, shift=(0, -.05, .02)); pose(ob["Ranger quarters/SpindleChair.001"], (-1.57, .02, -1.42), rx=0, ry=35, rz=88, shift=(1.95, .23, .75)); pose(ob["Ranger quarters/WoodenCrate"], (2.66, .24, -1.38), ry=30, rz=0, shift=(-1.35, -.215, .85))
    s_ = bring("wooden_stool_02", (.10, .30, -.55), turn(b=unit((1, .08, .3)), c=(0, 1, 0)), 2.2, frm=9, to=9, text="")
    own("boards", (2.02, 1.70, -2.425), ROOM((0, 0, 1)), 9, 9, ""); r = np.random.default_rng(6); gl = bpy.data.materials.get("Shards") or shade(new_material("Shards"), (.42, .50, .49, 1), 0., .05, 1., None, .42, two_sided=True); P = []
    for _ in range(34): c = V(2.02 + r.normal(0, .42), .024, -2.10 + abs(r.normal(0, .36)) - .2); z = r.uniform(.02, .085); g = r.uniform(0, 6.3); P += [c + z * V(math.cos(g + q) * r.uniform(.5, 1), r.uniform(0, .05), math.sin(g + q) * r.uniform(.5, 1)) for q in (0, 2.1, 4.2)]
    for x0, y0, dx, dy in [(1.56, 1.24, .30, .34), (2.49, 1.24, -.22, .44), (1.56, 2.17, .24, -.26), (2.49, 2.17, -.34, -.20), (1.90, 1.24, .20, .16), (2.2, 2.17, .10, -.24)]: P += [V(x0, y0, -2.55), V(x0 + dx, y0, -2.55), V(x0, y0 + dy, -2.55)]
    P = np.array(P); me = mesh_data("shards", P, np.arange(len(P)).reshape(-1, 3), np.tile([0, 1., 0], (len(P), 1))); me.materials.append(gl); o = bpy.data.objects.new("shards", me); bpy.context.scene.collection.objects.link(o); sign([o], 9, 9)
    for n in ("glass_fright", "curtain_f"): ob[n]["whole"] = 1
    json.dump(LABEL, open(SC + "bench_labels3.json", "w"), indent=1)
    for im in bpy.data.images:
        if im.source == "FILE" and im.filepath and im.users and max(im.size) > 1024 and "/polyhaven/models/" in im.filepath.replace("\\", "/"): im.scale(1024, 1024)
    [im.pack() for im in bpy.data.images if im.source == "FILE" and im.filepath and im.users and not im.packed_file]; bpy.ops.wm.save_as_mainfile(filepath=SC + "ready_bench3.blend", compress=False); print("READY", round(os.path.getsize(SC + "ready_bench3.blend") / 1e6), "MB"); sys.stdout.flush(); os._exit(0)
# --- render
from bpy_extras.object_utils import world_to_camera_view as see
spp, size, what = (a + ["24", "1200x800", "1,2,3,4,hurt"][len(a) - 1:])[1:4]; os.environ["DH_STAGE"] = "render"; src = open(here + "bl_shot.py", encoding="utf-8").read().replace("CAM = LOOK[\"cameras\"]", "CAM = LOOK[\"cameras\"]; CAM.update(MORE)").replace("camera(s); S.render.filepath", "more_light(md); camera(s); S.render.filepath"); src = compile(src, here + "bl_shot.py", "exec"); LAMP = json.load(open(SC + "bench_lamp.json")) if os.path.exists(SC + "bench_lamp.json") else [2.66, 1.66, -1.42]; MORE = dict(study=[[1.20, 1.68, -1.02], [2.86, 1.13, -1.27], 62], hurt=[[-1.35, 1.68, 1.45], [.95, .98, -2.1], 66]); INFO = json.load(open(SC + "bench_labels3.json")); out = {}
for w in what.split(","):
    k = 9 if w == "hurt" else int(w)
    for o in bpy.data.objects:
        if o.get("frm") is not None: o.hide_render = not (o["frm"] <= k <= o["to"]) and not (k == 9 and o["frm"] == 1 and "own" not in o.name and "S_" not in "".join(s.material.name for s in o.material_slots if s.material))
        if o.get("whole"): o.hide_render = k == 9
        if o.get("hurt") is not None:
            if o.get("was") is None: o["was"] = [v for r in o.matrix_world for v in r]
            q = list(o["hurt"] if k == 9 else o["was"]); o.matrix_world = Matrix([q[i:i + 4] for i in range(0, 16, 4)])
    def more_light(md):
        if k in (2, 3, 4): g = globals(); L = bpy.data.objects.get("L_Workbench"); bpy.data.objects.remove(L) if L else None; X_ = env["point"]; X_("Arm", LAMP, (1, .84, .62), 2.3, 5.5, .03); 
        if k == 4: env["point"]("Wall", (2.93, 1.66, -.52), (1, .84, .62), .9, 4., .03)
    env = {"__name__": "__main__", "__file__": here + "bl_shot.py", "MORE": MORE, "more_light": more_light}; shot = "hurt" if k == 9 else "study"; tag = "bench%s" % w; sys.argv = ["blender", "--", "night", shot, spp, size, "-", tag]; exec(src, env); cam = bpy.data.objects["Eye"]; bpy.context.view_layer.update(); out[w] = [dict(text=l["text"], frm=l["frm"], at=list(see(bpy.context.scene, cam, Vector((l["at"][0], l["at"][2], l["at"][1]))))[:3], mid=list(see(bpy.context.scene, cam, Vector((l["mid"][0], l["mid"][2], l["mid"][1]))))[:3]) for l in INFO]
json.dump(out, open(SC + "bench_seen.json", "w"), indent=1); print("DONE", list(out))
