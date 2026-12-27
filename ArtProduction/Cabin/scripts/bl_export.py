# blender -b scene/interior.blend --python bl_export.py
#   one FBX per tier; pieces of a group with the same texture set and shadow flag become one mesh
import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import paths
WORK = paths.BUILD
EXT = "exterior" in os.path.basename(bpy.data.filepath)
NAME = "DH_CABIN_EXTERIOR_V01" if EXT else "DH_CABIN_INTERIOR_V01"
OUT = paths.NEW + "Interior/"
os.makedirs(OUT, exist_ok=True)
info = {}

def grab(o):
    m = (o.evaluated_get(bpy.context.evaluated_depsgraph_get()) if o.modifiers else o).data
    m.calc_loop_triangles()
    v = np.empty(len(m.vertices) * 3, np.float32)
    m.vertices.foreach_get("co", v)
    t = np.empty(len(m.loop_triangles) * 3, np.int32)
    m.loop_triangles.foreach_get("loops", t)
    vi = np.empty(len(m.loops), np.int32)
    m.loops.foreach_get("vertex_index", vi)
    n = np.empty(len(m.loops) * 3, np.float32)
    m.corner_normals.foreach_get("vector", n)
    q = np.empty(len(m.loops) * 2, np.float32)
    m.uv_layers[0].data.foreach_get("uv", q)
    v = v.reshape(-1, 3)
    t = t.reshape(-1, 3)
    n = n.reshape(-1, 3)
    M = np.array(o.matrix_world, np.float32)
    R = M[:3, :3]
    if not np.array_equal(M, np.eye(4)):                       # moved, turned or scaled by hand
        v = v @ R.T + M[:3, 3]
        n = n @ np.linalg.inv(R)
        n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        if np.linalg.det(R) < 0: t = t[:, ::-1]
    a = np.linalg.norm(np.cross(v[vi[t[:, 1]]] - v[vi[t[:, 0]]], v[vi[t[:, 2]]] - v[vi[t[:, 0]]]), axis=1) / 2
    t = t[a > 2e-9].ravel()
    return v, vi[t], n[t], q.reshape(-1, 2)[t]

def joined(name, obs, col):
    V, I, N, Q, k = [], [], [], [], 0
    for o in obs:
        v, i, n, q = grab(o)
        used, i = np.unique(i, return_inverse=True)
        V.append(v[used])
        I.append(i + k)
        N.append(n)
        Q.append(q)
        k += len(used)
    # half round: the importer of the project turns every delivery back
    V, I, N, Q = np.concatenate(V), np.concatenate(I), np.concatenate(N), np.concatenate(Q)
    H = np.array([-1, -1, 1], np.float32)
    l = np.linalg.norm(N, axis=1, keepdims=True)
    N = np.where(l > .5, N / np.maximum(l, 1e-6), (0, 0, 1))
    V, N = V * H, N * H
    me = bpy.data.meshes.new(name)
    c = len(I)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.ravel())
    me.loops.add(c)
    me.loops.foreach_set("vertex_index", I.astype(np.int32))
    me.polygons.add(c // 3)
    me.polygons.foreach_set("loop_start", np.arange(0, c, 3, dtype=np.int32))
    me.polygons.foreach_set("loop_total", np.full(c // 3, 3, np.int32))
    l = me.uv_layers.new(name="UVMap")
    l.data.foreach_set("uv", Q.astype(np.float32).ravel())
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(c // 3, bool))
    me.normals_split_custom_set(N)
    o = bpy.data.objects.new(name, me)
    col.objects.link(o)
    U = V[:, [0, 2, 1]] * np.array([-1, 1, -1])
    return o, dict(tris=c // 3, verts=len(V), min=U.min(0).round(4).tolist(), max=U.max(0).round(4).tolist())

TIER = "DH_OUT%d" if EXT else "DH_LOD%d"

def refuse():
    """an object that would be missing in the game without a word"""
    home = {o.name for d in (0, 1, 2) if bpy.data.collections.get(TIER % d) for o in bpy.data.collections[TIER % d].objects}
    for o in bpy.context.scene.objects:
        # prop: finished model of the game, only there to look at
        if o.type != "MESH" or "prop" in o.keys(): continue
        if o.name not in home:
            yield "%s lies in none of the collections %s" % (o.name, ", ".join(TIER % d for d in (0, 1, 2)))
        elif not {"group", "set", "shadow"} <= set(o.keys()):
            yield "%s has no custom properties group, set and shadow. Copy them from a neighbour" % o.name
        elif not o.data.uv_layers: yield "%s has no UV map" % o.name

wrong = list(refuse())
if wrong: raise SystemExit("\n".join(wrong))
for d in (0, 1, 2):
    src = bpy.data.collections.get(TIER % d)
    groups = {}
    if src is None:
        info[d] = {}
        continue
    for o in src.objects:
        if o.type == "MESH" and "set" in o.keys():
            groups.setdefault((o["group"], o["set"], int(o["shadow"])), []).append(o)
    col = bpy.data.collections.new("OUT%d" % d)
    bpy.context.scene.collection.children.link(col)
    info[d] = {}
    bpy.ops.object.select_all(action="DESELECT")
    for (g, s, sh), obs in sorted(groups.items()):
        name = "%s_%s%s" % (g.replace(" ", ""), s, "_S" if sh else "")
        o, i = joined(name, sorted(obs, key=lambda o: o.name), col)
        o.select_set(True)
        i.update(group=g, set=s, shadow=sh, pieces=len(obs))
        info[d][name] = i
    f = OUT + NAME + ("_LOD%d" % d if d else "") + ".fbx"
    bpy.ops.export_scene.fbx(filepath=f, use_selection=True, object_types={"MESH"}, global_scale=1., apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=False,
        mesh_smooth_type="OFF", use_tspace=False, use_custom_props=False, add_leaf_bones=False, bake_anim=False,
        path_mode="STRIP", embed_textures=False)
    print("FBX", f, os.path.getsize(f), len(info[d]), "meshes", sum(i["tris"] for i in info[d].values()), "triangles")
    # the next tier needs the same names
    for o in list(col.objects):
        assert o.name in info[d], o.name + " got another name"
        m = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(m)

json.dump(info, open(WORK + "/scene/export%s.json" % ("_out" if EXT else ""), "w"), indent=1)
