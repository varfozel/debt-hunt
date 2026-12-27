"""The ten heavy goods: a library model (CC0, Poly Haven) becomes a shut, light prop with a sheet of its own.
  blender -b --factory-startup -t 4 -P heavy.py -- OUT_FOLDER NAME[,NAME...]       PX=1024
1 the parts that are wanted, posed (lids shut, drawer in) and scaled; 2 faces nobody can see go; 3 one reduction over the whole thing; 4 new places on a sheet;
5 color, occlusion/roughness/metal, relief, position and shade baked from the full model. Written: NAME.npz, read by sheet.py. Numbers in the npz are Unity's: x right, y up, z ahead, front to -z.
Pictures from src/MODEL_diff.png (signs painted out) are taken instead of the library's when they exist."""
import os as _os; DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import bpy, bmesh, glob, math, os, sys, time
import numpy as np
from mathutils import Matrix as M, Vector as V, bvhtree
HERE = os.path.dirname(os.path.abspath(__file__)); L = (DH_LIBRARY + "/polyhaven/models/"); OUT, NAMES = sys.argv[sys.argv.index("--") + 1:][:2]; PX = int(os.environ.get("PX", 1024)); os.makedirs(OUT, exist_ok=True)
rx, rz = (lambda d: M.Rotation(math.radians(d), 4, "X")), (lambda d: M.Rotation(math.radians(d), 4, "Z"))
# Blender's numbers from here on: x right, y to the back, z up. The front of a library model looks to -y.
def chest_shut(o):
    n = o.name
    if "hinge" in n: return None
    if "lid" in n: h = M.Translation(o.matrix_world.translation); return h @ rx(LID) @ h.inverted()
    return M()
LID = 90
def register(o): return M.Translation((0, .17, 0)) if "drawer" in o.name else M()
def projector(o): return None if any(k in o.name for k in ("cable", "connector", "schuko")) else M()
# pieces: which loose pieces stay, by their lowest and highest corner (Blender's numbers) and object
PUMP = lambda n, lo, hi: lo[2] > .58 and hi[1] - lo[1] < .84 and hi[0] - lo[0] < .55
def clock(n, lo, hi): return "Hand" in n or lo[2] > 1.43 or hi[2] < .031
THINGS = dict(                                             # model, scale, turn about the upright, triangles, more
    Generator=dict(src="portable_generator", k=.80, tri=(4800, 1100, 260)),
    ToolChest=dict(src="metal_tool_chest", k=.93, tri=(3800, 900, 200), pose=chest_shut),
    Pump=dict(src="old_military_compressor", k=.75, turn=-90, tri=(5000, 1200, 300), only=PUMP, small=.012),
    Television=dict(src="Television_01", k=.90, tri=(1800, 700, 160)),
    Stove=dict(src="electric_stove", k=.80, tri=(3800, 900, 200)),
    Projector=dict(src="filmstrip_projector_8mm", k=1.6, turn=90, tri=(4800, 1100, 260), pose=projector, glass=True),
    Register=dict(src="CashRegister_01", k=.90, tri=(4800, 1000, 240), pose=register),
    Clock=dict(src="vintage_grandfather_clock_01", k=.74, tri=(4300, 1000, 220), only=clock),
    Bust=dict(src="marble_bust_01", k=1.15, tri=(4500, 900, 200)),
    Strongbox=dict(src="treasure_chest", k=.98, tri=(5000, 1100, 220)))


def pieces(P):
    """number of the loose piece of every triangle; P: triangles x 3 x 3"""
    key = np.unique(np.round(P.reshape(-1, 3), 4), axis=0, return_inverse=True)[1].reshape(-1, 3); lab = np.arange(key.max() + 1)
    while True:
        m = lab[key].min(1); new = lab.copy()
        for i in range(3): np.minimum.at(new, key[:, i], m)
        if (new == lab).all(): return np.unique(lab[key[:, 0]], return_inverse=True)[1].ravel()
        lab = new


def tris(me):
    me.calc_loop_triangles(); n = len(me.loop_triangles); T = np.empty(n * 3, np.int32); me.loop_triangles.foreach_get("loops", T); T = T.reshape(-1, 3); vi = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", vi)
    v = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", v); nn = np.empty(len(me.loops) * 3, np.float32); me.corner_normals.foreach_get("vector", nn); uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get("uv", uv); return v.reshape(-1, 3)[vi[T]], nn.reshape(-1, 3)[T], uv.reshape(-1, 2)[T]


def build(name, P, N, U, mat=None):
    """a mesh out of loose triangles: corners at one place are one corner, the normals are given"""
    v, idx = np.unique(np.round(P.reshape(-1, 3), 5), axis=0, return_inverse=True); idx = idx.reshape(-1, 3); ok = (idx[:, 0] != idx[:, 1]) & (idx[:, 1] != idx[:, 2]) & (idx[:, 0] != idx[:, 2]); idx, N, U = idx[ok], N[ok], U[ok]
    me = bpy.data.meshes.new(name); me.from_pydata(v.tolist(), [], idx.tolist()); me.uv_layers.new(name="UVMap").data.foreach_set("uv", U.reshape(-1).astype(np.float32)); me.polygons.foreach_set("use_smooth", np.ones(len(idx), bool)); assert len(me.polygons) == len(idx)
    me.normals_split_custom_set((N.reshape(-1, 3) / np.maximum(np.linalg.norm(N.reshape(-1, 3), axis=1, keepdims=True), 1e-9)).tolist()); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    if mat: me.materials.append(mat)
    return o


def whole(want):
    """the full model, posed, turned, scaled, on the ground around the middle"""
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=glob.glob(f"{L}{want['src']}/*.gltf")[0]); bpy.context.view_layer.update(); pose, only = want.get("pose", lambda o: M()), want.get("only"); A = [[], [], []]
    for o in [o for o in bpy.data.objects if o.type == "MESH"]:
        t = pose(o)
        if t is None: continue
        w = np.array(t @ o.matrix_world); me = o.data; P, N, U = tris(me); mi = np.empty(len(me.loop_triangles), np.int32); me.loop_triangles.foreach_get("material_index", mi); mats = [s.material.name if s.material else "" for s in o.material_slots]; clear = np.array([("glass" in m or "film" in m.replace("filmstrip", "")) for m in mats])[mi]
        P = P @ w[:3, :3].T + w[:3, 3]; N = N @ np.linalg.inv(w[:3, :3]); keep = ~clear if not want.get("glass") else np.ones(len(P), bool)
        if want["src"] in ("portable_generator", "electric_stove"): keep[:] = True                # their glass uses the same picture and is dark: it becomes solid
        if only:
            q = pieces(P)
            for i in range(q.max() + 1):
                c = P[q == i].reshape(-1, 3); keep[q == i] &= only(o.name, c.min(0), c.max(0))
        for a, b in zip(A, (P, N, U)): a.append(b[keep])
    P, N, U = (np.concatenate(a) for a in A)
    if want["src"].startswith("vintage_grandfather"):                                             # the head of a tall clock on the feet of the tall clock: a bracket clock. The hole below gets a board
        low = P[..., 2].max(1) < .031; P[low, :, 2] += 1.411; P[low, :, 0] *= .90; P[low, :, 1] = (P[low, :, 1] - .02) * .90 + .01
        c = np.array([[-.27, .16, 1.441], [.27, .16, 1.441], [.27, -.18, 1.441], [-.27, -.18, 1.441]]); side = np.abs(P[..., 0]).mean(1) > .235; side &= (P[..., 2].mean(1) > 1.6) & (P[..., 2].mean(1) < 1.9); j = np.argmax(side * np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)); a = U[j]
        P = np.concatenate([P, c[[0, 1, 2]][None], c[[0, 2, 3]][None]]); N = np.concatenate([N, np.tile([0, 0, -1.], (2, 3, 1))]); U = np.concatenate([U, a[None], a[None]])
    r = np.array(rz(want.get("turn", 0)))[:3, :3]; P, N = P @ r.T * want["k"], N @ r.T; lo, hi = P.reshape(-1, 3).min(0), P.reshape(-1, 3).max(0); return P - [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]], N, U


def seen(P, N):
    """which triangles can be seen from outside at all"""
    n = len(P); tree = bvhtree.BVHTree.FromPolygons(P.reshape(-1, 3).tolist(), np.arange(3 * n).reshape(-1, 3).tolist()); g = (1 + 5 ** .5) / 2; i = np.arange(40) + .5; z = 1 - 2 * i / 40; D = np.stack([np.sqrt(1 - z * z) * np.cos(2 * np.pi * i / g), np.sqrt(1 - z * z) * np.sin(2 * np.pi * i / g), z], 1); F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); F /= np.maximum(np.linalg.norm(F, axis=1, keepdims=True), 1e-12); F *= np.sign((F * N.sum(1)).sum(1))[:, None] + 1e-9; out = np.zeros(n, bool); ray = tree.ray_cast
    spots = np.concatenate([P.mean(1)[:, None], P * .8 + P.mean(1)[:, None] * .2], 1)
    if n > 30000: D, spots = D[::2], spots[:, :2]
    for t in range(n):
        if t % 20000 == 0: print("  seen", t, "of", n, flush=True)
        up = D[D @ F[t] > .08]
        for s in spots[t]:
            at = V(s + F[t] * 4e-4)
            if any(ray(at, V(d))[0] is None for d in up): out[t] = True; break
    return out


def lighter(o, n):
    d = o.modifiers.new("d", "DECIMATE"); have = len(o.data.polygons); d.ratio = min(1, n / have); d.use_collapse_triangulate = True; me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); o.modifiers.clear(); return me


def normals(P, tree, SP, SN):
    """the normal of the full model beside every corner, taken a little inside of the triangle so that sharp edges stay sharp"""
    F = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); F /= np.maximum(np.linalg.norm(F, axis=1, keepdims=True), 1e-12); mid = P.mean(1, keepdims=True); q = P * .88 + mid * .12; out = np.empty_like(P)
    for t in range(len(P)):
        for c in range(3):
            at, _, i, _ = tree.find_nearest(V(q[t, c])); a, b, d = SP[i]; e, f, g = b - a, d - a, np.array(at) - a; ee, ef, ff, ge, gf = e @ e, e @ f, f @ f, g @ e, g @ f; det = max(ee * ff - ef * ef, 1e-18); v, w = (ff * ge - ef * gf) / det, (ee * gf - ef * ge) / det; n = SN[i][0] * (1 - v - w) + SN[i][1] * v + SN[i][2] * w; n = n / max(np.linalg.norm(n), 1e-9); k = n @ F[t]; out[t, c] = n if k > .5 else F[t] * (1 if k > -.3 else 1)
    return out


def bake(low, high, src):
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.render.threads_mode = "FIXED"; sc.render.threads = int(os.environ.get("T", 2)); sc.cycles.use_denoising = False; sc.view_settings.view_transform = "Standard"; f = glob.glob(f"{L}{src}/textures/*_nor_gl_2k.jpg"); f = [x for x in f if "accessories" not in x and "_glass_" not in x][0].replace("nor_gl_2k.jpg", "{}"); own = f"{HERE}/src/{src}_diff.png"
    pics = {"color": own if os.path.exists(own) else f.format("diff_2k.jpg"), "arm": f.format("arm_2k.jpg"), "normal": f.format("nor_gl_2k.jpg")}
    if not os.path.exists(pics["arm"]): pics["arm"] = f.format("rough_2k.jpg")
    if os.path.exists(f"{HERE}/src/{src}_nor.png"): pics["normal"] = f"{HERE}/src/{src}_nor.png"
    m = bpy.data.materials.new("high"); m.use_nodes = True; t = m.node_tree; b = t.nodes["Principled BSDF"]; end = t.nodes["Material Output"]; em = t.nodes.new("ShaderNodeEmission"); geo = t.nodes.new("ShaderNodeNewGeometry"); tex = {}
    for k, p in pics.items(): x = t.nodes.new("ShaderNodeTexImage"); x.image = bpy.data.images.load(p); x.image.colorspace_settings.name = "Non-Color"; tex[k] = x
    nm = t.nodes.new("ShaderNodeNormalMap"); t.links.new(tex["normal"].outputs[0], nm.inputs[1]); t.links.new(nm.outputs[0], b.inputs["Normal"]); high.data.materials.clear(); high.data.materials.append(m)
    lm = bpy.data.materials.new("low"); lm.use_nodes = True; im = bpy.data.images.new("bake", PX, PX, float_buffer=True, alpha=True); im.colorspace_settings.name = "Non-Color"; ti = lm.node_tree.nodes.new("ShaderNodeTexImage"); ti.image = im; lm.node_tree.nodes.active = ti; low.data.materials.clear(); low.data.materials.append(lm); out = {}
    def run(kind, samples, both=True, **more):
        sc.cycles.samples = samples; im.pixels.foreach_set(np.zeros(PX * PX * 4, np.float32)); bpy.ops.object.select_all(action="DESELECT"); high.select_set(both); high.hide_render = not both; low.select_set(True); bpy.context.view_layer.objects.active = low; bpy.ops.object.bake(type=kind, use_selected_to_active=both, cage_extrusion=.008 if both else 0, max_ray_distance=.02 if both else 0, margin=6, margin_type="EXTEND", **more); a = np.empty(PX * PX * 4, np.float32); im.pixels.foreach_get(a); return a.reshape(PX, PX, 4)[::-1].copy()
    for k, s in (("color", tex["color"].outputs[0]), ("arm", tex["arm"].outputs[0]), ("at", geo.outputs["Position"])):
        t.links.new(s, em.inputs[0]); t.links.new(em.outputs[0], end.inputs[0]); a = run("EMIT", 6 if k != "at" else 1); out[k] = a[..., :3]
    t.links.new(b.outputs[0], end.inputs[0]); a = run("NORMAL", 6, normal_space="TANGENT"); out["normal"] = a[..., :3]; out["ink"] = a[..., 3]; out["world"] = run("NORMAL", 2, normal_space="OBJECT")[..., :3]
    w = bpy.data.worlds.new("w"); sc.world = w; sc.world.light_settings.distance = .25; bpy.ops.mesh.primitive_plane_add(size=6); floor = bpy.context.object; out["shade"] = run("AO", 48, False)[..., 0]; bpy.data.objects.remove(floor); return out


def far(P, N, U, n):
    """the far tier: only the big pieces of tier 1, reduced until n is reached, held inside the box of tier 1"""
    lo, hi = P.reshape(-1, 3).min(0), P.reshape(-1, 3).max(0); q = pieces(P); area = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1); a = np.bincount(q, area); order = np.argsort(-a); many = int(np.searchsorted(np.cumsum(a[order]) / a.sum(), .97)) + 1; take = np.zeros(len(a), bool); take[order[:min(many, max(1, n // 14))]] = True
    for i in order[:60]:                                                                          # never lose what makes the outline
        c = P[q == i].reshape(-1, 3)
        if (c.min(0) < lo + .01).any() or (c.max(0) > hi - .01).any(): take[i] |= np.linalg.norm(np.ptp(c, axis=0)) > .12
    k = take[q]; o = build("farsrc", P[k], N[k], U[k]); me = lighter(o, n); p, nn, u = tris(me); p = np.clip(p, lo, hi); area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1); ok = area > 1e-9; return p[ok], nn[ok], u[ok]


if os.environ.get("ONLYFAR"):
    for name in NAMES.split(","):
        b = dict(np.load(f"{OUT}/{name}.npz")); f = [0, 2, 1]; bpy.ops.wm.read_factory_settings(use_empty=True); p, n, u = far(b["p1"][..., f], b["n1"][..., f], b["u1"], THINGS[name]["tri"][2]); b["p2"], b["n2"], b["u2"] = p[..., f], n[..., f], u; np.savez(f"{OUT}/{name}.npz", **b)
        for k in range(3): c = b[f"p{k}"].reshape(-1, 3); print(name, k, len(c) // 3, c.min(0).round(3), c.max(0).round(3), flush=True)
    sys.exit()
for name in NAMES.split(","):
    t0 = time.time(); want = THINGS[name]; P, N, U = whole(want); say = lambda *x: print(name, *x, f"{time.time() - t0:.0f} s", flush=True); say("read", len(P)); high = build("high", P, N, U); SP, SN, _ = tris(high.data); say("built"); vis = seen(SP, SN); say("rays done")
    q = pieces(SP); size = np.array([np.linalg.norm(np.ptp(SP[q == i].reshape(-1, 3), axis=0)) for i in range(q.max() + 1)]); share = np.bincount(q, vis * 1.) / np.bincount(q); keep = vis & (size > want.get("small", .006))[q]; say(len(SP), "triangles,", int(vis.sum()), "to be seen,", int(keep.sum()), "kept")
    _, _, UU = tris(high.data); red = build("red", SP[keep], SN[keep], UU[keep]); tree = bvhtree.BVHTree.FromPolygons(SP.reshape(-1, 3).tolist(), np.arange(3 * len(SP)).reshape(-1, 3).tolist()); made = {}; last = red
    for k, n in enumerate(want["tri"]):
        me = lighter(last, n); o = bpy.data.objects.new(f"t{k}", me); bpy.context.collection.objects.link(o); me.materials.clear()
        if k == 0:
            bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=.003, area_weight=.3, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT")
        p, _, u = tris(me); area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1); p, u = p[area > 1e-9], u[area > 1e-9]; nn = normals(p, tree, SP, SN); o2 = build(f"T{k}", p, nn, u); made[k] = o2; last = o2; bpy.data.objects.remove(o)
    x, y, z = far(*tris(made[1].data), want["tri"][2]); made[2] = build("T2b", x, y, z)
    say([len(o.data.polygons) for o in made.values()], "reduced"); keep_ = {}
    for k, o in made.items(): p, n, u = tris(o.data); keep_[f"p{k}"], keep_[f"n{k}"], keep_[f"u{k}"] = p[..., [0, 2, 1]], n[..., [0, 2, 1]], u; print("  tier", k, len(p), p[..., [0, 2, 1]].reshape(-1, 3).min(0).round(3), p[..., [0, 2, 1]].reshape(-1, 3).max(0).round(3))
    for k in (1, 2): made[k].hide_render = True
    red.hide_render = True; out = bake(made[0], high, want["src"]); u = keep_["u0"]; say("baked, the sheet is used to", round(float(np.abs(np.cross(u[:, 1] - u[:, 0], u[:, 2] - u[:, 0])).sum() / 2), 2)); np.savez(f"{OUT}/{name}.npz", **keep_, **{"b_" + k: v.astype(np.float16) for k, v in out.items()}); say("written")
