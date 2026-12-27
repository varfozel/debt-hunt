# blender -t 4 -b --factory-startup --python bl_finds.py -- NAME...    finds to FBX, three tiers, and the shade of the first tier (scene/find_NAME_ao.png)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import bpy, sys, os, math, json, time
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
W = (DH_WORK + "/work/cabin/"); OUT = (DH_WORK + "/work/finds_in/"); V = lambda *a: np.array(a, float); T0 = time.time(); say = lambda *a: print("%5.1f s" % (time.time() - T0), *a, flush=True)
from findlines import curve, limbs, HOLES
def lattice(P, scale, seed):
    """soft random field -1..1 with bumps as large as scale"""
    q = P / scale + 40; i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); r = np.random.default_rng(seed).uniform(-1, 1, 4099); h = lambda a, b, c: r[(a * 73 + b * 1931 + c * 3571) % 4099]; o = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): o = o + h(i[..., 0] + a, i[..., 1] + b, i[..., 2] + c) * (f[..., 0] if a else 1 - f[..., 0]) * (f[..., 1] if b else 1 - f[..., 1]) * (f[..., 2] if c else 1 - f[..., 2])
    return o
def antlers():
    h = .0016; lo, hi = V(-.285, -.050, -.135), V(.285, .565, .185); dim = np.ceil((hi - lo) / h).astype(int); F = np.full(dim, .02, np.float32); say("grid", dim)
    ax = [lo[k] + h * np.arange(dim[k]) for k in range(3)]
    def block(a, b): i = np.maximum(((a - lo) / h).astype(int), 0); j = np.minimum(((b - lo) / h).astype(int) + 2, dim); return tuple(slice(x, y) for x, y in zip(i, j))
    def pts(s): return np.stack(np.meshgrid(*(ax[k][s[k]] for k in range(3)), indexing="ij"), -1)
    def join(D, s, k):
        a = F[s]; q = np.maximum(k - np.abs(a - D), 0) / k; F[s] = np.minimum(a, D) - q * q * k / 4
    def limb(P, k=.010, rough=0., seed=1, n=16):
        C = curve(P, n); m = .021; s = block((C[:, :3] - C[:, 3:]).min(0) - m, (C[:, :3] + C[:, 3:]).max(0) + m); D = np.full([q.stop - q.start for q in s], .02, np.float32)
        for a, b in zip(C[:-1], C[1:]):
            q = block(np.minimum(a[:3], b[:3]) - max(a[3], b[3]) - m, np.maximum(a[:3], b[:3]) + max(a[3], b[3]) + m); q = tuple(slice(max(i.start, j.start), min(i.stop, j.stop)) for i, j in zip(q, s)); X = pts(q); d = b[:3] - a[:3]; t = np.clip(((X - a[:3]) @ d) / (d @ d), 0, 1); e = np.linalg.norm(X - a[:3] - t[..., None] * d, axis=-1) - (a[3] + (b[3] - a[3]) * t); w = tuple(slice(q[i].start - s[i].start, q[i].stop - s[i].start) for i in range(3)); D[w] = np.minimum(D[w], e)
        if rough: X = pts(s); D = D - rough * np.maximum(lattice(X, .0065, seed), 0) * np.clip((.150 - X[..., 1]) / .10, 0, 1) - rough * .5 * lattice(X, .022, seed + 1)
        join(D, s, k)
    # skull: the cap with the rims of the eye sockets and a stump of the nose, sawn flat, hollow below
    s = block(V(-.075, -.045, -.10), V(.075, .06, .13)); X = pts(s); ell = lambda c, r: (np.linalg.norm((X - V(*c)) / V(*r), axis=-1) - 1) * min(r)
    smin = lambda a, b, k: np.minimum(a, b) - (np.maximum(k - np.abs(a - b), 0) / k) ** 2 * k / 4; out = smin(ell((0, -.014, -.022), (.050, .043, .062)), ell((0, -.016, .045), (.036, .033, .066)), .02); out = smin(out, ell((.036, .004, .012), (.020, .013, .024)), .012); out = smin(out, ell((-.036, .004, .012), (.020, .013, .024)), .012); inner = smin(ell((0, -.018, -.022), (.043, .037, .055)), ell((0, -.020, .045), (.029, .027, .072)), .02); eye = np.minimum(ell((.049, -.012, .030), (.021, .020, .024)), ell((-.049, -.012, .030), (.021, .020, .024)))
    ro = np.maximum(np.maximum(out + .0007 * lattice(X, .012, 5), -inner), -eye); ro = np.maximum(ro, -(X[..., 1] + .021)); ro = np.maximum(ro, X[..., 2] - .092 + .010 * lattice(X, .011, 6) + .25 * np.abs(X[..., 0]))
    for x, z in HOLES: ro = np.maximum(ro, .0031 - np.hypot(X[..., 0] - x, X[..., 2] - z))
    F[s] = np.minimum(F[s], ro.astype(np.float32)); say("skull")
    line = {(n, g): P for n, g, P in limbs()}
    for g in (1, -1):
        limb([(g * .026, .004, -.010, .0165), (g * .030, .024, -.014, .0150), (g * .034, .043, -.019, .0152)], .008); limb(line["beam", g], .004, .0016, 11 + g); limb(line["brow", g], .012, .0012, 21 + g); limb(line["mid", g], .014, .0004, 31 + g)
        c = V(g * .036, .0475, -.0215); n = V(g * .33, .86, -.40); n /= np.linalg.norm(n); u = np.cross(n, V(0, 0, 1)); u /= np.linalg.norm(u); w = np.cross(n, u); limb([(*(c + (u * math.cos(a) + w * math.sin(a)) * (.0195 + .0014 * math.sin(5 * a + g))), .0052 + .0014 * math.sin(9 * a)) for a in np.linspace(0, 2 * math.pi, 25)], .004, .0022, 41 + g, 4)
    say("limbs"); import openvdb; G = openvdb.FloatGrid(.02); G.copyFromArray(F); P, q = G.convertToQuads(0.); P = np.asarray(P, float) * h + lo; q = np.asarray(q, int); q = q[:, ::-1] if np.einsum("ij,ij->i", P[q[:, 0]], np.cross(P[q[:, 1]], P[q[:, 2]])).sum() < 0 else q; T = np.r_[q[:, [0, 1, 2]], q[:, [0, 2, 3]]]; say("skin", len(P), len(T)); return P, T
def mesh(name, P, T, N=None, Q=None):
    """Unity axes in, Blender axes out: x, z, y and the winding turned"""
    me = bpy.data.meshes.new(name); B = P[:, [0, 2, 1]].astype(np.float32); I = T[:, ::-1].ravel().astype(np.int32); c = len(I); me.vertices.add(len(B)); me.vertices.foreach_set("co", B.ravel()); me.loops.add(c); me.loops.foreach_set("vertex_index", I); me.polygons.add(c // 3); me.polygons.foreach_set("loop_start", np.arange(0, c, 3, dtype=np.int32)); me.polygons.foreach_set("loop_total", np.full(c // 3, 3, np.int32))
    if Q is not None: me.uv_layers.new(name="UVMap").data.foreach_set("uv", Q[I].astype(np.float32).ravel())
    me.update(calc_edges=True); me.polygons.foreach_set("use_smooth", np.ones(c // 3, bool)); me.normals_split_custom_set(N[I][:, [0, 2, 1]].astype(np.float32)) if N is not None else None; o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o
def back(o):
    """Blender mesh to arrays in Unity axes, one point per corner that differs"""
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); e.calc_loop_triangles(); get = lambda c, k, n, t: (lambda a: (c.foreach_get(k, a), a)[1])(np.empty(len(c) * n, t)); P = get(e.vertices, "co", 3, np.float32).reshape(-1, 3).astype(float)[:, [0, 2, 1]]; L = get(e.loops, "vertex_index", 1, np.int32); T = get(e.loop_triangles, "loops", 3, np.int32); Q = get(e.uv_layers[0].data, "uv", 2, np.float32).reshape(-1, 2) if e.uv_layers else np.zeros((len(L), 2)); k = np.unique(np.c_[L, np.round(Q * 16384)].astype(int), axis=0, return_index=True, return_inverse=True); return P, P[L[k[1]]], Q[k[1]].astype(float), k[2].ravel()[T].reshape(-1, 3)[:, ::-1]
def wild(name):
    """a shape grown from fields: fine skin, thinned out, laid out on the sheet by Blender, then laid down as it would come to rest"""
    from mathutils.kdtree import KDTree
    P, T = antlers(); hi_ = mesh("hi", P, T); m = hi_.modifiers.new("s", "SMOOTH"); m.factor = .5; m.iterations = 3; e = hi_.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); a = np.empty(len(P) * 3, np.float32); e.vertices.foreach_get("co", a); n = np.empty(len(P) * 3, np.float32); e.vertices.foreach_get("normal", n); P = a.reshape(-1, 3).astype(float)[:, [0, 2, 1]]; Nh = n.reshape(-1, 3).astype(float)[:, [0, 2, 1]]; bpy.data.objects.remove(hi_); hi_ = mesh("hi", P, T)
    d = hi_.modifiers.new("d", "DECIMATE"); d.ratio = 7900 / len(T); d.use_collapse_triangulate = True; p0, p, q, t = back(hi_); say("thinned", len(t)); low = mesh("low", p0, t if len(p0) == len(p) else t); bpy.context.view_layer.objects.active = low; low.select_set(True); low.data.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(74), island_margin=.004); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(margin=.004, rotate=True); bpy.ops.object.mode_set(mode="OBJECT"); say("laid out")
    kd = KDTree(len(P)); [kd.insert(x, i) for i, x in enumerate(P)]; kd.balance(); tiers = []
    for ratio in (1, 2480 / len(t), 600 / len(t)):
        if ratio < 1: m = low.modifiers.new("d", "DECIMATE"); m.ratio = ratio; m.use_collapse_triangulate = True
        _, p, q, tt = back(low); low.modifiers.clear(); n = np.array([np.mean([Nh[i] for _, i, _ in kd.find_n(x, 9 if ratio == 1 else 20)], 0) for x in p]); tiers.append((p, n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9), q, tt))
    # how it can lie: faces of the hull that have the middle of the weight above them
    import bmesh; p = tiers[0][0]; bm = bmesh.new(); [bm.verts.new(x) for x in p[:: 2]]; r = bmesh.ops.convex_hull(bm, input=bm.verts); bm.normal_update(); tri = P[T]; w = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1); com = (tri.mean(1) * w[:, None]).sum(0) / w.sum(); com = .75 * com + .25 * V(0, .02, 0); F = {}
    for f in bm.faces:
        n = np.array(f.normal); c = np.array([v.co[:] for v in f.verts]); n = -n if n @ (c[0] - com) < 0 else n; x = com + n * ((c[0] - com) @ n); s = [np.cross(c[(i + 1) % 3] - c[i], x - c[i]) @ n for i in range(3)]
        if min(s) >= 0 or max(s) <= 0: k = tuple(np.round(n, 1)); F.setdefault(k, [n, 0, (c[0] - com) @ n]); F[k][1] += np.linalg.norm(np.cross(c[1] - c[0], c[2] - c[0])) / 2
    rest = sorted(F.values(), key=lambda f: -f[1]); [say("rests on side", f[0].round(2), "area %.0f cm2, middle %.1f cm up, height %.1f cm" % (f[1] * 1e4, f[2] * 100, np.ptp(p @ f[0]) * 100)) for f in rest[:6]]; return tiers, rest
def lay(tiers, down, turn=0.):
    """turns the thing so that down points to the ground"""
    y = -np.asarray(down, float); x = np.cross(y, V(0, 0, 1)) if abs(y[2]) < .9 else np.cross(y, V(0, 1, 0)); x /= np.linalg.norm(x); R = np.stack([x, y, np.cross(x, y)]); c, s = math.cos(turn), math.sin(turn); R = V([c, 0, s], [0, 1, 0], [-s, 0, c]) @ R; o = []; p = tiers[0][0] @ R.T; m = (p.min(0) + p.max(0)) / 2; m[1] = np.sort(p[:, 1])[6] + .0015
    return [(p @ R.T - m, n @ R.T, q, t) for p, n, q, t in tiers], R, m
def shade(name, o, N=1024, far=.10, samples=int(os.environ.get("SAMPLES", 32))):
    S = bpy.context.scene; S.render.engine = "CYCLES"; S.cycles.device = "CPU"; S.cycles.samples = samples; S.world = S.world or bpy.data.worlds.new("w"); S.world.light_settings.distance = far; im = bpy.data.images.new("ao", N, N, alpha=False, float_buffer=True); im.colorspace_settings.name = "Non-Color"; m = bpy.data.materials.new("m"); m.use_nodes = True; n = m.node_tree.nodes.new("ShaderNodeTexImage"); n.image = im; m.node_tree.nodes.active = n; o.data.materials.append(m); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; S.render.bake.margin = 0; S.render.bake.use_clear = True; bpy.ops.object.bake(type="AO"); a = np.empty(N * N * 4, np.float32); im.pixels.foreach_get(a); np.save(W + "scene/find_%s_ao.npy" % name, a.reshape(N, N, 4)[::-1, :, 0].astype(np.float32)); say("shade", name)
def export(o, f):
    M = o.data; a = np.empty(len(M.vertices) * 3, np.float32); M.vertices.foreach_get("co", a); H = np.array([-1, -1, 1], np.float32); n = np.empty(len(M.loops) * 3, np.float32); M.corner_normals.foreach_get("vector", n); M.vertices.foreach_set("co", (a.reshape(-1, 3) * H).ravel()); M.update(); M.normals_split_custom_set(n.reshape(-1, 3) * H); bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=f, use_selection=True, object_types={"MESH"}, global_scale=1., apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, use_custom_props=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP", embed_textures=False)
# a thing that takes the place of an older one keeps its file and the name of its mesh, so that every prefab finds it again
AS = dict(Can=("FuelCanister%s", W + "Assets/Art/Production/Atlas/DH_FUEL_CANISTER/DH_FUEL_CANISTER_V01%s.fbx"), Reel=("CableReel%s", W + "Assets/Art/Production/Atlas/DH_CABLE_REEL/DH_CABLE_REEL_V01%s.fbx"), Reel2=("CableReel%s", W + "Assets/Art/Production/Atlas/DH_CABLE_REEL/DH_CABLE_REEL_V02%s.fbx"),
    Jerry=("JerryCan%s", W + "Assets/Art/Production/Atlas/DH_JERRY_CAN/DH_JERRY_CAN_V01%s.fbx"), Jerry2=("JerryCan%s", W + "Assets/Art/Production/Atlas/DH_JERRY_CAN/DH_JERRY_CAN_V02%s.fbx"),
    Rack=("CoatRack%s", W + "Assets/Art/Production/Atlas/DH_COAT_RACK/DH_COAT_RACK_V01%s.fbx"), Rack2=("CoatRack%s", W + "Assets/Art/Production/Atlas/DH_COAT_RACK/DH_COAT_RACK_V02%s.fbx"),
    Board=("MapBoard%s", W + "Assets/Art/Production/Atlas/DH_MAP_BOARD/DH_MAP_BOARD_V01%s.fbx"),
    Shelf=("WallShelf%s", W + "Assets/Art/Production/Atlas/DH_WALL_SHELF/DH_WALL_SHELF_V01%s.fbx"), Shelf2=("WallShelf%s", W + "Assets/Art/Production/Atlas/DH_WALL_SHELF/DH_WALL_SHELF_V02%s.fbx"), Pantry=("PantrySet%s", W + "Assets/Art/Production/Atlas/DH_PANTRY_SET/DH_PANTRY_SET_V01%s.fbx"), Pantry2=("PantrySet%s", W + "Assets/Art/Production/Atlas/DH_PANTRY_SET/DH_PANTRY_SET_V02%s.fbx"))
FAR = dict(Reel=.35, Reel2=.35, Jerry=.12, Jerry2=.12, Rack=.14, Rack2=.14, Board=.06, Shelf=.10, Shelf2=.10, Pantry=.08, Pantry2=.08)                               # how far away a thing still throws shade, metres
for name in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); npz = W + "scene/find_%s.npz" % name
    if name == "Antlers":
        tiers, rest = wild(name); k = int(os.environ.get("POSE", 0)); tiers, R, m = lay(tiers, rest[k][0], float(os.environ.get("TURN", 0))); np.savez(npz, R=R, m=m, **{a + str(d): x for d, t in enumerate(tiers) for a, x in zip("PNQT", t)})
    z = np.load(npz); code = "DH_LOOT_" + name.upper(); what, where = AS.get(name, (code + "_V01%s", OUT + name + "/" + code + "_V01%s.fbx")); os.makedirs(os.path.dirname(where), exist_ok=True)
    for d in range(3):
        o = mesh(what % ("_LOD%d" % d if d else ""), z["P%d" % d], z["T%d" % d], z["N%d" % d], z["Q%d" % d]); p = z["P%d" % d]
        if d == 0 and int(z["one"] if "one" in z else 0):          # a pair shares its sheet: shade falls on the first, the second only stands beside it
            k = int(z["one"]); a_ = mesh("one", z["P0"], z["T0"][:k], z["N0"], z["Q0"]); b_ = mesh("two", z["P0"], z["T0"][k:], z["N0"], z["Q0"]); o.hide_render = True; shade(name, a_); os.makedirs(W + "scene/one", exist_ok=True); export(a_, W + "scene/one/%s_V01.fbx" % code); bpy.data.objects.remove(a_); bpy.data.objects.remove(b_); o.hide_render = False
        elif d == 0: shade(name, o, far=FAR.get(name, .10))
        export(o, where % ("_LOD%d" % d if d else "")); say(name, "tier", d, len(z["T%d" % d]), "triangles", ((p.max(0) - p.min(0)) * 100).round(1), "cm"); bpy.data.objects.remove(o)
