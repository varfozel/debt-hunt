# Blender side helpers: thins out scans and cloth, reads library models. Arrays stay in Unity axes.
import bpy, os, glob, math, hashlib
import numpy as np
import paths
W = paths.BUILD + "/"

def thin(v, t, uv, target, mat=None):
    """collapse decimation; uv per vertex or per corner; returns v, t, uv (one vertex per corner uv), mat"""
    me = bpy.data.meshes.new("t")
    vi = t.reshape(-1)
    per = len(uv) == len(v)
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", np.asarray(v, np.float32).ravel())
    me.loops.add(len(vi))
    me.loops.foreach_set("vertex_index", vi.astype(np.int32))
    me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(0, len(vi), 3, dtype=np.int32))
    me.polygons.foreach_set("loop_total", np.full(len(t), 3, np.int32))
    if mat is not None:
        [me.materials.append(bpy.data.materials.new("x%d" % i)) for i in range(int(mat.max()) + 1)]
        me.polygons.foreach_set("material_index", mat.astype(np.int32))
    l = me.uv_layers.new(name="u")
    l.data.foreach_set("uv", (uv[vi] if per else uv).astype(np.float32).ravel())
    me.update(calc_edges=True)
    o = bpy.data.objects.new("t", me)
    bpy.context.scene.collection.objects.link(o)
    if target and target < len(t):
        m = o.modifiers.new("d", "DECIMATE")
        m.ratio = target / len(t)
        m.use_collapse_triangulate = True
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    e.calc_loop_triangles()
    V = np.empty(len(e.vertices) * 3, np.float32)
    e.vertices.foreach_get("co", V)
    V = V.reshape(-1, 3)
    L = np.empty(len(e.loops), np.int32)
    e.loops.foreach_get("vertex_index", L)
    Q = np.empty(len(e.loops) * 2, np.float32)
    e.uv_layers[0].data.foreach_get("uv", Q)
    Q = Q.reshape(-1, 2)
    T = np.empty(len(e.loop_triangles) * 3, np.int32)
    e.loop_triangles.foreach_get("loops", T)
    M = np.empty(len(e.loop_triangles), np.int32)
    e.loop_triangles.foreach_get("material_index", M)
    key = np.c_[L, np.round(Q * 8192).astype(int)]
    _, i, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.ravel()
    r = V[L[i]].astype(float), inv[T].reshape(-1, 3), Q[i].astype(float), M
    bpy.data.objects.remove(o)
    bpy.data.meshes.remove(me)
    return r

def cached(key, make):
    f = W + "scene/m_" + hashlib.md5(repr(key).encode()).hexdigest()[:16] + ".npz"
    if os.path.exists(f):
        z = np.load(f, allow_pickle=True)
        return [z["a%d" % i] for i in range(len(z.files))]
    r = make()
    np.savez(f, **{"a%d" % i: x for i, x in enumerate(r)})
    return r

def kept(key, make):
    """shapes/KEY.npz: a model of the library with as few triangles as the cabin needs. A new one is made from the library and stays there"""
    f = paths.SHAPES + key + ".npz"
    if not os.path.exists(f):
        os.makedirs(paths.SHAPES, exist_ok=True)
        v, t, uv, mi, names = make()
        np.savez_compressed(f, v=v.astype(np.float32), t=t.astype(np.int32), uv=uv.astype(np.float32), mi=mi.astype(np.int32),
            names=names)
    z = np.load(f)
    return z["v"].astype(float), z["t"].astype(int), z["uv"].astype(float), z["mi"], z["names"]

def cloth(name, target):
    """a draped piece from bl_cloth.py: v, t, uv"""
    p = paths.SHAPES + "cloth_" + name + ".npz"
    def make():
        z = np.load(p)
        f = z["f"]
        t = [f[:, :3]]
        q = f[f[:, 3] >= 0]
        t += [q[:, [0, 2, 3]]] if len(q) else []
        return thin(z["v"], np.concatenate(t), z["uv"], target)[:3]
    return cached(("cloth", name, target, os.path.getmtime(p)), make)

def model(name, target, pick=None):
    """library model by object names; v in metres with the model's own origin, y up; t; uv 0..1; material index per triangle and the names"""
    def make():
        old = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=glob.glob(paths.source(name)["path"] + "/*.gltf")[0])
        bpy.context.view_layer.update()
        new = [o for o in bpy.data.objects if o not in old]
        V, T, Q, M, names, k = [], [], [], [], [], 0
        for o in sorted(new, key=lambda o: o.name):
            if o.type != "MESH" or (pick and o.name not in pick): continue
            m = o.data
            m.calc_loop_triangles()
            a = np.empty(len(m.vertices) * 3, np.float32)
            m.vertices.foreach_get("co", a)
            W4 = np.array(o.matrix_world)
            a = a.reshape(-1, 3) @ W4[:3, :3].T + W4[:3, 3]
            t = np.empty(len(m.loop_triangles) * 3, np.int32)
            m.loop_triangles.foreach_get("loops", t)
            vi = np.empty(len(m.loops), np.int32)
            m.loops.foreach_get("vertex_index", vi)
            q = np.empty(len(m.loops) * 2, np.float32)
            m.uv_layers[0].data.foreach_get("uv", q)
            q = q.reshape(-1, 2)
            mi = np.empty(len(m.loop_triangles), np.int32)
            m.loop_triangles.foreach_get("material_index", mi)
            ids = []
            for n in [s.material.name if s.material else "" for s in o.material_slots] or [""]:
                if n not in names: names.append(n)
                ids.append(names.index(n))
            t = t.reshape(-1, 3)
            V.append(a)
            T.append(vi[t] + k)
            Q.append(q[t.ravel()])
            M.append(np.array(ids)[np.clip(mi, 0, len(ids) - 1)])
            k += len(a)
        for o in new: bpy.data.objects.remove(o)
        v, t, uv, mi = thin(np.concatenate(V), np.concatenate(T), np.concatenate(Q), target, np.concatenate(M))
        v = v[:, [0, 2, 1]]
        t = t[:, [0, 2, 1]]
        print("MODEL", name, len(t), v.min(0).round(3), v.max(0).round(3), names)
        return v, t, uv, mi, np.array(names)
    # another choice of objects is another file
    only = "-" + hashlib.md5(" ".join(sorted(pick)).encode()).hexdigest()[:4] if pick else ""
    return kept("%s-%d%s" % (name, target, only), make)

def keep(v, t, uv, sel):
    """the triangles sel with only their own vertices"""
    t = t[sel]
    u, i = np.unique(t, return_inverse=True)
    return v[u], i.reshape(-1, 3), uv[u]
