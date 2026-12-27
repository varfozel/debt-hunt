# Shared Blender helpers: project meshes and materials the way URP would shade them.
# Unity (x right, y up, z forward, left handed) -> Blender (x, z, y); the winding is turned round once.
import bpy, sys, os, math
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dh_unity as U, paths

WORK = paths.BUILD
C = np.array([[1, 0, 0, 0], [0, 0, 1, 0], [0, 1, 0, 0], [0, 0, 0, 1.0]])
lin = lambda c: [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c[:3]]

def image(path, data=False):
    im = bpy.data.images.load(path, check_existing=True)
    if data: im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    return im

def light_group():
    """One node group for everything that is not a direct light: ambient trilight and the sky as reflection. Nothing occludes it, as in the game."""
    g = bpy.data.node_groups.get("DH_Ambient")
    if g: return g
    g = bpy.data.node_groups.new("DH_Ambient", "ShaderNodeTree")
    I = g.interface
    for n, t in (("Albedo", "NodeSocketColor"), ("Metallic", "NodeSocketFloat"), ("Roughness", "NodeSocketFloat"),
            ("Occlusion", "NodeSocketFloat"), ("Normal", "NodeSocketVector")):
        I.new_socket(n, in_out="INPUT", socket_type=t)
    I.new_socket("Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    N = g.nodes
    L = g.links
    a = N.new("NodeGroupInput")
    z = N.new("NodeGroupOutput")
    def rgb(name, c):
        n = N.new("ShaderNodeRGB")
        n.name = name
        n.outputs[0].default_value = (*c, 1)
        return n.outputs[0]
    def mix(f, x, y, mode="MIX", clamp=False):
        n = N.new("ShaderNodeMix")
        n.data_type = "RGBA"
        n.blend_type = mode
        n.clamp_result = clamp
        for k, v in ((0, f), (6, x), (7, y)):
            if hasattr(v, "links"): L.new(v, n.inputs[k])
            else: n.inputs[k].default_value = v
        return n.outputs[2]
    def mth(op, *v):
        n = N.new("ShaderNodeMath")
        n.operation = op
        for k, x in enumerate(v):
            if hasattr(x, "links"): L.new(x, n.inputs[k])
            else: n.inputs[k].default_value = x
        return n.outputs[0]
    def updown(vec, prefix):
        s = N.new("ShaderNodeSeparateXYZ")
        L.new(vec, s.inputs[0])
        up = s.outputs[2]
        eq = rgb(prefix + "Equator", (.02, .02, .02))
        a1 = mix(mth("MAXIMUM", up, 0.), eq, rgb(prefix + "Sky", (.05, .05, .05)))
        return mix(mth("MAXIMUM", mth("MULTIPLY", up, -1.), 0.), a1, rgb(prefix + "Ground", (.01, .01, .01)))
    ao = N.new("ShaderNodeAmbientOcclusion")
    ao.samples = 6
    ao.inputs["Distance"].default_value = .3
    L.new(a.outputs["Normal"], ao.inputs["Normal"])
    occ = mth("MULTIPLY", a.outputs["Occlusion"], mth("ADD", .45, mth("MULTIPLY", ao.outputs["AO"], .55)))
    amb = updown(a.outputs["Normal"], "Ambient")
    dif = mix(1., a.outputs["Albedo"], amb, "MULTIPLY")
    one = mth("MULTIPLY", mth("SUBTRACT", 1., a.outputs["Metallic"]), .96)
    dif = mix(1., dif, combine(N, L, one), "MULTIPLY")
    # reflection of the sky, URP's EnvironmentBRDF
    geo = N.new("ShaderNodeNewGeometry")
    r = N.new("ShaderNodeVectorMath")
    r.operation = "REFLECT"
    neg = N.new("ShaderNodeVectorMath")
    neg.operation = "SCALE"
    neg.inputs[3].default_value = -1
    L.new(geo.outputs["Incoming"], neg.inputs[0])
    L.new(neg.outputs[0], r.inputs[0])
    L.new(a.outputs["Normal"], r.inputs[1])
    refl = updown(r.outputs[0], "Reflect")
    dot = N.new("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    L.new(geo.outputs["Incoming"], dot.inputs[0])
    L.new(a.outputs["Normal"], dot.inputs[1])
    fre = mth("POWER", mth("SUBTRACT", 1., mth("MAXIMUM", dot.outputs["Value"], 0.)), 4.)
    f0 = mix(a.outputs["Metallic"], (.04, .04, .04, 1), a.outputs["Albedo"])
    refz = mth("ADD", .04, mth("MULTIPLY", a.outputs["Metallic"], .96))
    graz = mth("MINIMUM", 1., mth("ADD", mth("SUBTRACT", 1., a.outputs["Roughness"]), refz))
    sp = mix(fre, f0, combine(N, L, graz))
    r4 = mth("POWER", a.outputs["Roughness"], 4.)
    red = mth("DIVIDE", 1., mth("ADD", 1., r4))
    sp = mix(1., mix(1., sp, refl, "MULTIPLY"), combine(N, L, red), "MULTIPLY")
    tot = mix(1., mix(1., dif, sp, "ADD"), combine(N, L, occ), "MULTIPLY")
    L.new(tot, z.inputs[0])
    return g

def combine(N, L, v):
    n = N.new("ShaderNodeCombineColor")
    for k in range(3): L.new(v, n.inputs[k])
    return n.outputs[0]

def shade(m, albedo, metal, rough, occ, normal, alpha=None, emission=None, two_sided=False):
    """Connects sockets or plain values to the game-like shader."""
    T = m.node_tree
    N = T.nodes
    L = T.links
    def put(v, s):
        if v is None: return
        if hasattr(v, "links"): L.new(v, s)
        else: s.default_value = v
    b = N.new("ShaderNodeBsdfPrincipled")
    g = N.new("ShaderNodeGroup")
    g.node_tree = light_group()
    e = N.new("ShaderNodeEmission")
    ad = N.new("ShaderNodeAddShader")
    o = N.new("ShaderNodeOutputMaterial")
    b.inputs["IOR"].default_value = 1.5
    for s in (b.inputs["Base Color"], g.inputs["Albedo"]): put(albedo, s)
    for s in (b.inputs["Metallic"], g.inputs["Metallic"]): put(metal, s)
    for s in (b.inputs["Roughness"], g.inputs["Roughness"]): put(rough, s)
    put(occ, g.inputs["Occlusion"])
    if normal is None: normal = N.new("ShaderNodeNewGeometry").outputs["Normal"]
    put(normal, b.inputs["Normal"])
    put(normal, g.inputs["Normal"])
    L.new(g.outputs[0], e.inputs[0])
    L.new(b.outputs[0], ad.inputs[0])
    L.new(e.outputs[0], ad.inputs[1])
    out = ad.outputs[0]
    if emission is not None:
        e2 = N.new("ShaderNodeEmission")
        put(emission, e2.inputs[0])
        a2 = N.new("ShaderNodeAddShader")
        L.new(out, a2.inputs[0])
        L.new(e2.outputs[0], a2.inputs[1])
        out = a2.outputs[0]
    if alpha is not None:
        tr = N.new("ShaderNodeBsdfTransparent")
        mx = N.new("ShaderNodeMixShader")
        put(alpha, mx.inputs[0])
        L.new(tr.outputs[0], mx.inputs[1])
        L.new(out, mx.inputs[2])
        out = mx.outputs[0]
    L.new(out, o.inputs[0])
    m.use_backface_culling = not two_sided
    return m

def tex(m, path, data=False, st=((1, 1), (0, 0)), vec=None):
    T = m.node_tree
    n = T.nodes.new("ShaderNodeTexImage")
    n.image = image(path, data)
    if st != ((1, 1), (0, 0)):
        uv = T.nodes.new("ShaderNodeUVMap")
        mp = T.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (*st[0], 1)
        mp.inputs["Location"].default_value = (*st[1], 0)
        T.links.new(uv.outputs[0], mp.inputs[0])
        T.links.new(mp.outputs[0], n.inputs[0])
    elif vec is not None: T.links.new(vec, n.inputs[0])
    return n

def new_material(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes.clear()
    return m

def urp(path):
    """A project material (.mat) as a Blender material."""
    name = "U_" + os.path.basename(path)[:-4] + ("" if "/Production/" in path else "_old")
    m = bpy.data.materials.get(name)
    if m: return m
    d = U.material(path)
    m = new_material(name)
    N = m.node_tree.nodes
    L = m.node_tree.links
    col = d["col"].get("_BaseColor", (1, 1, 1, 1))
    num = d["num"]
    t = d["tex"]
    def st(k): return (t[k][1], t[k][2])
    alpha = None
    if "_BaseMap" in t:
        b = tex(m, t["_BaseMap"][0], st=st("_BaseMap"))
        mu = N.new("ShaderNodeMix")
        mu.data_type = "RGBA"
        mu.blend_type = "MULTIPLY"
        mu.inputs[0].default_value = 1
        L.new(b.outputs[0], mu.inputs[6])
        mu.inputs[7].default_value = (*lin(col), 1)
        alb = mu.outputs[2]
        if num.get("_Surface", 0) or num.get("_AlphaClip", 0): alpha = b.outputs[1]
    else:
        alb = (*lin(col), 1)
        if num.get("_Surface", 0): alpha = col[3]
    metal, rough, occ, nrm, emi = num.get("_Metallic", 0), 1 - num.get("_Smoothness", .5), 1., None, None
    def mth(op, x, y):
        n = N.new("ShaderNodeMath")
        n.operation = op
        L.new(x, n.inputs[0]) if hasattr(x, "links") else setattr(n.inputs[0], "default_value", x)
        L.new(y, n.inputs[1]) if hasattr(y, "links") else setattr(n.inputs[1], "default_value", y)
        return n.outputs[0]
    if "_MetallicGlossMap" in t:
        k = tex(m, t["_MetallicGlossMap"][0], True, st("_BaseMap") if "_BaseMap" in t else ((1, 1), (0, 0)))
        s = N.new("ShaderNodeSeparateColor")
        L.new(k.outputs[0], s.inputs[0])
        metal = s.outputs[0]
        rough = mth("SUBTRACT", 1., mth("MULTIPLY", k.outputs[1], num.get("_Smoothness", 1)))
    if "_OcclusionMap" in t:
        k = tex(m, t["_OcclusionMap"][0], True, st("_BaseMap") if "_BaseMap" in t else ((1, 1), (0, 0)))
        s = N.new("ShaderNodeSeparateColor")
        L.new(k.outputs[0], s.inputs[0])
        o = num.get("_OcclusionStrength", 1)
        occ = mth("ADD", 1 - o, mth("MULTIPLY", s.outputs[1], o))
    if "_BumpMap" in t:
        k = tex(m, t["_BumpMap"][0], True, st("_BaseMap") if "_BaseMap" in t else ((1, 1), (0, 0)))
        n = N.new("ShaderNodeNormalMap")
        n.inputs[0].default_value = num.get("_BumpScale", 1)
        L.new(k.outputs[0], n.inputs[1])
        nrm = n.outputs[0]
    if "_EmissionMap" in t and "_EMISSION" in d["keys"]:
        k = tex(m, t["_EmissionMap"][0], st=st("_BaseMap"))
        mu = N.new("ShaderNodeMix")
        mu.data_type = "RGBA"
        mu.blend_type = "MULTIPLY"
        mu.inputs[0].default_value = 1
        L.new(k.outputs[0], mu.inputs[6])
        mu.inputs[7].default_value = (*d["col"].get("_EmissionColor", (1, 1, 1, 1))[:3], 1)
        emi = mu.outputs[2]
    elif "_EMISSION" in d["keys"]: emi = (*d["col"].get("_EmissionColor", (0, 0, 0, 1))[:3], 1)
    return shade(m, alb, metal, rough, occ, nrm, alpha, emi, num.get("_Cull", 2) == 0)

def mesh_data(name, v, t, n=None, uv=None, mat=None, vi=None):
    """Unity arrays (v positions, t corner triples, vi corner -> vertex, n and uv per corner) to a Blender mesh."""
    me = bpy.data.meshes.new(name)
    vi = np.arange(len(v)) if vi is None else vi
    P = np.asarray(v, float)[:, [0, 2, 1]]
    T = np.asarray(t)[:, [0, 2, 1]]
    loops = T.ravel()
    faces = vi[loops].reshape(-1, 3)
    keep = (faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 0] != faces[:, 2])
    faces = faces[keep]
    loops = loops.reshape(-1, 3)[keep].ravel()
    me.vertices.add(len(P))
    me.vertices.foreach_set("co", P.ravel())
    me.loops.add(len(loops))
    me.loops.foreach_set("vertex_index", faces.ravel().astype(np.int32))
    me.polygons.add(len(faces))
    me.polygons.foreach_set("loop_start", np.arange(0, len(loops), 3, dtype=np.int32))
    me.polygons.foreach_set("loop_total", np.full(len(faces), 3, np.int32))
    if mat is not None:
        me.polygons.foreach_set("material_index", np.asarray(mat)[keep].astype(np.int32))
    if uv is not None:
        l = me.uv_layers.new(name="UVMap")
        l.data.foreach_set("uv", np.asarray(uv, float)[loops].ravel())
    me.update(calc_edges=True)
    me.polygons.foreach_set("use_smooth", np.ones(len(faces), bool))
    if n is not None: me.normals_split_custom_set(np.asarray(n, float)[loops][:, [0, 2, 1]])
    return me

def project_mesh(path):
    name = "M_" + os.path.basename(path)
    me = bpy.data.meshes.get(name)
    if me: return me
    m = U.unity_mesh(path)
    return mesh_data(name, m["v"], m["t"], m["n"], m["uv"], m["mat"], m["vi"])

def place(name, W, path, mats, coll):
    """A renderer of a prefab. The same mesh with other materials gets its slots on the object."""
    me = project_mesh(path)
    o = bpy.data.objects.new(name, me)
    coll.objects.link(o)
    M = C @ W @ C.T
    from mathutils import Matrix
    o.matrix_world = Matrix(M.tolist())
    while len(me.materials) < max(len(mats), 1): me.materials.append(None)
    for i, p in enumerate(mats):
        o.material_slots[i].link = "OBJECT"
        o.material_slots[i].material = urp(p) if p else None
    return o

def prefab(path, coll, W=np.eye(4), only=None):
    out = []
    for p, name, M, mesh, mats in U.parts(path):
        if only and not only(p): continue
        try: out.append(place(p.split("/", 2)[-1], W @ M, mesh, mats, coll))
        except Exception as e: print("!! skipped", p, repr(e)[:300])
    return out

def collection(name, parent=None):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in [x.name for x in (parent or bpy.context.scene.collection).children]:
        (parent or bpy.context.scene.collection).children.link(c)
    return c
