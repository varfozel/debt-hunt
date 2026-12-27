# blender -b --factory-startup --python bl_build.py -- all [outside]
#   builds three tiers of the interior or the exterior: scene/interior.blend, scene/exterior.blend
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from bl_common import *
from walls import *
import atlas
PIECES = []

def piece(name, group, **k):
    p = Piece(name, group, DET, **k)
    PIECES.append(p)
    return p

OUTSIDE = "outside" in sys.argv
FILE = "exterior" if OUTSIDE else "interior"
for part in ("part_outside.py",) if OUTSIDE else ("part_walls.py", "part_windows.py", "part_things.py"):
    f = os.path.join(os.path.dirname(os.path.abspath(__file__)), part)
    if os.path.exists(f): exec(compile(open(f, encoding="utf-8").read(), f, "exec"))

bpy.ops.wm.read_factory_settings(use_empty=True)
TEX = paths.TEX

def own(name):
    if name[9:] in atlas.PROJECT:
        return urp(U.ROOT + "/Assets/Art/Production/Materials/%s.mat" % atlas.PROJECT[name[9:]])
    m = bpy.data.materials.get(name)
    if m: return m
    m = new_material(name)
    N, L = m.node_tree.nodes, m.node_tree.links
    T = TEX if os.path.exists(TEX + name + "_Normal.png") else paths.PRODUCTION + "Interior/KIT_Shared/"
    cut = os.path.exists(T + name + "_BaseColor_Cutout.png")
    b = T + name + ("_BaseColor_Cutout.png" if cut else "_BaseColor.png")
    if not os.path.exists(b):
        shade(m, (.35, .33, .3, 1), 0., .8, 1., None, two_sided=True)
        return m
    c = tex(m, b)
    k = tex(m, T + name + "_MetallicSmoothness.png", True)
    s = N.new("ShaderNodeSeparateColor")
    L.new(k.outputs[0], s.inputs[0])
    r = N.new("ShaderNodeMath")
    r.operation = "SUBTRACT"
    r.inputs[0].default_value = 1
    L.new(k.outputs[1], r.inputs[1])
    n = N.new("ShaderNodeNormalMap")
    q = tex(m, T + name + "_Normal.png", True)
    L.new(q.outputs[0], n.inputs[1])
    a = None
    if cut:
        a = c.outputs[1]
        if "CLOTH" in name:
            g = N.new("ShaderNodeMath")
            g.operation = "GREATER_THAN"
            g.inputs[1].default_value = .4
            L.new(a, g.inputs[0])
            a = g.outputs[0]
    e = None
    # daylight behind the glass, CabinDaylight.cs sets its strength in the game
    if os.path.exists(T + name + "_Emission.png"):
        q = tex(m, T + name + "_Emission.png")
        v = N.new("ShaderNodeRGB")
        v.name = "DayGlow"
        v.outputs[0].default_value = (0, 0, 0, 1)
        x = N.new("ShaderNodeMix")
        x.data_type = "RGBA"
        x.blend_type = "MULTIPLY"
        x.inputs[0].default_value = 1
        L.new(q.outputs[0], x.inputs[6])
        L.new(v.outputs[0], x.inputs[7])
        e = x.outputs[2]
    return shade(m, c.outputs[0], s.outputs[0], r.outputs[0], s.outputs[1], n.outputs[0], a, e, "CLOTH" in name)

stats = {}
for DET in (0, 1, 2) if "all" in sys.argv else (0,):
    PIECES.clear()
    SHARED.clear()
    outside() if OUTSIDE else interior()
    col = collection(("DH_OUT%d" if OUTSIDE else "DH_LOD%d") % DET)
    groups = {}
    for p in PIECES:
        if p.k == 0 or p.far < DET: continue
        groups.setdefault((p.group, p.set), []).append(p)
    for (g, s), ps in groups.items():
        obs = []
        for p in ps:
            v, t, n, uv = p.arrays()
            me = mesh_data(p.name, v, t, None, uv, None)
            # weld what shares place, uv and wish for smoothing; own normals win
            me.set_sharp_from_angle(angle=math.radians(p.angle))
            o = bpy.data.objects.new(p.name, me)
            col.objects.link(o)
            w = o.modifiers.new("w", "WELD")
            w.merge_threshold = 1e-5
            dg = bpy.context.evaluated_depsgraph_get()
            m2 = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
            o.modifiers.clear()
            has = ~np.isnan(n[:, 0])
            if has.all():
                m2 = me
                m2.normals_split_custom_set(n[t][:, [0, 2, 1]].reshape(-1, 3)[:, [0, 2, 1]])
            else: m2.set_sharp_from_angle(angle=math.radians(p.angle))
            o["group"], o["set"], o["shadow"], o["far"] = g, s, int(p.shadow), p.far
            o.data = m2
            o.data.materials.clear()
            o.data.materials.append(own("DH_CABIN_" + s))
            obs.append(o)
            stats[(DET, g, s)] = stats.get((DET, g, s), 0) + len(m2.polygons)
            print("PIECE %d %-14s %-22s %s %5d" % (DET, g, p.name, s, len(m2.polygons)))
    if DET == 0:                                         # finished props of the project, only for the picture
        json.dump([dict(prefab=a, matrix=W4.tolist(), group=g, name=n, far=far) for a, W4, g, n, far in SHARED],
            open(WORK + "/scene/shared%s.json" % ("_out" if OUTSIDE else ""), "w"), indent=1)
        if not OUTSIDE: share("DH_RADIO_RECEIVER_V01", (.72, 1.7235, 2.1), 8, "PREVIEW")
        for name, W4, g, n, far in SHARED:
            for o in prefab(U.ROOT + "/Assets/Art/Production/Variants/" + name + ".prefab", col, W4):
                o["prop"] = name
print("TOTAL", {d: sum(v for k, v in stats.items() if k[0] == d) for d in (0, 1, 2)})
bpy.ops.wm.save_as_mainfile(filepath=WORK + "/scene/%s.blend" % FILE, compress=True)
