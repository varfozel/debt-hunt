"""The canvas of the dead man's rucksack: an open sack that sank down over what is left in it, leaning against the log, its lid thrown back.
Blender's cloth on the processor, once; writes pack_cloth.npz (bag and lid as rows x columns of points), pack.py makes the prop from it."""
import bpy, math, os, sys, time
import numpy as np
from math import sin, cos, pi, tau
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from place import HERE, OUT
C, R, CAP, LID = 96, 40, 6, 26              # columns around, rows up the side, rings of the bottom, rows of the lid
WIDE, DEEP, TALL = .175, .092, .50          # half width, half depth, height of the sack
a = dict(x.split("=", 1) for x in sys.argv[sys.argv.index("--") + 1:]) if "--" in sys.argv else {}
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.gravity = (0, 0, -9.81)


def sup(t, a_, b_, n=.62):
    c, s = cos(t), sin(t); return math.copysign(abs(c) ** n, c) * a_, math.copysign(abs(s) ** n, s) * b_


lean = math.radians(17)
def place(x, y, z):                         # the sack leans back on the log
    return (x, -.075 + y * cos(lean) + z * sin(lean) * .92, .006 + z * cos(lean) - y * sin(lean) * .55 + .03 * (y > 0) * y)


V_, F = [], []
def ring(k, z, grow=1.0): V_.extend(place(*sup(-pi / 2 + tau * j / C, WIDE * k * grow, DEEP * k * grow), z) for j in range(C))
for i in range(CAP): ring((i + 1) / (CAP + 1), .004)
for i in range(R): t = i / (R - 1); ring(1, .006 + TALL * t, 1 + .05 * sin(pi * t) - .06 * max(0, t - .8))
rows = CAP + R
for i in range(rows - 1): F += [(i * C + j, i * C + (j + 1) % C, (i + 1) * C + (j + 1) % C, (i + 1) * C + j) for j in range(C)]
F.append(tuple(range(C))[::-1])
# the lid grows out of the back edge of the mouth
back = [j for j in range(C) if sin(-pi / 2 + tau * j / C) > .55]; n0 = (rows - 1) * C; base = len(V_)
for i in range(1, LID + 1):
    for j in back: x, y, z = V_[n0 + j]; q = i * .0138; V_.append((x * (1 + .05 * min(1, i / 6)), y + q * .80, z + q * .60))
w = len(back); at = lambda i, k: n0 + back[k] if i == 0 else base + (i - 1) * w + k
for i in range(LID): F += [(at(i, k), at(i, k + 1), at(i + 1, k + 1), at(i + 1, k)) for k in range(w - 1)]
me = bpy.data.meshes.new("cloth"); me.from_pydata(V_, [], F); me.update(); ob = bpy.data.objects.new("cloth", me); bpy.context.collection.objects.link(ob)


def solid(name, verts, faces, fr=22, out=.003):
    m = bpy.data.meshes.new(name); m.from_pydata(verts, [], faces); m.update(); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o); o.modifiers.new("Collision", "COLLISION"); o.collision.thickness_outer = out; o.collision.thickness_inner = .012; o.collision.cloth_friction = fr; return o


def lump(name, c, r, n=20, m=12, p=.8, tilt=0):
    v, f = [], []
    for i in range(m + 1):
        for j in range(n):
            t = pi * i / m; s = tau * j / n; q = [math.copysign(abs(x) ** p, x) for x in (sin(t) * cos(s), sin(t) * sin(s), -cos(t))]; y, z = q[1] * r[1], q[2] * r[2]
            v.append((c[0] + q[0] * r[0], c[1] + y * cos(tilt) + z * sin(tilt), c[2] - y * sin(tilt) + z * cos(tilt)))
    for i in range(m): f += [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for j in range(n)]
    return solid(name, v, f)


solid("ground", [(-2, -2, 0), (2, -2, 0), (2, 2, 0), (-2, 2, 0)], [(0, 1, 2, 3)], 40)
nl = 28; solid("log", [(x, .215 + .128 * cos(tau * j / nl), .122 + .128 * sin(tau * j / nl)) for x in (-.62, .62) for j in range(nl)], [(j, (j + 1) % nl, nl + (j + 1) % nl, nl + j) for j in range(nl)])
lump("inside", (.004, -.052, .150), (.146, .074, .140), tilt=.24); lump("can", (.062, .000, .285), (.050, .046, .060), 14, 8, .7); lump("rag", (-.070, -.010, .272), (.055, .044, .042), 14, 8, 1.0)

mod = ob.modifiers.new("Cloth", "CLOTH"); s, k = mod.settings, mod.collision_settings
s.quality = int(a.get("quality", 9)); s.mass = .34; s.air_damping = 1.4
for key, x in dict(tension_stiffness=22, compression_stiffness=16, shear_stiffness=7, bending_stiffness=float(a.get("bend", 1.1)), tension_damping=12, compression_damping=12, shear_damping=8, bending_damping=1.2).items(): setattr(s, key, x)
k.collision_quality = 4; k.distance_min = .0035; k.use_self_collision = True; k.self_distance_min = .0032; k.self_friction = 8
end = int(a.get("frames", 90)); mod.point_cache.frame_start, mod.point_cache.frame_end = 1, end; sc.frame_start, sc.frame_end = 1, end; t0 = time.time()
for f in range(1, end + 1):
    sc.frame_set(f)
    if f % 15 == 0: e = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).data; co = np.array([v.co[:] for v in e.vertices]); print(f"frame {f} {time.time() - t0:.0f} s  top {co[:, 2].max():.3f} low {co[:, 2].min():.3f}", flush=True)
bag = co[CAP * C:rows * C].reshape(R, C, 3); lid = np.array([[co[at(i, q)] for q in range(w)] for i in range(LID + 1)])
np.savez(HERE + "/pack_cloth.npz", bag=bag, lid=lid, bottom=co[:CAP * C].reshape(CAP, C, 3), back=np.array(back)); print("bag", bag.min((0, 1)).round(3), bag.max((0, 1)).round(3), "lid", lid.min((0, 1)).round(3), lid.max((0, 1)).round(3))
# a quick look without any paint: only when asked, a small clay picture on the processor
if "look" in a:
    sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 12; sc.render.threads_mode = "FIXED"; sc.render.threads = 3; sc.render.resolution_x, sc.render.resolution_y = 700, 620; sc.cycles.use_denoising = True
    cl = bpy.data.materials.new("clay"); cl.use_nodes = True; b = next((n for n in cl.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if b: b.inputs["Base Color"].default_value = (.35, .32, .25, 1)
    for o in list(bpy.data.objects):
        if o.type == "MESH":
            o.data.materials.append(cl); o.data.polygons.foreach_set("use_smooth", np.ones(len(o.data.polygons), bool))
            if o.name in ("inside", "can", "rag"): o.hide_render = True
    w_ = bpy.data.worlds.new("w"); sc.world = w_; w_.use_nodes = True
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.angle = math.radians(38)
    from mathutils import Vector
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); bpy.context.collection.objects.link(sun); sun.rotation_euler = (math.radians(50), 0, math.radians(40)); sun.data.energy = 3
    for i, e in enumerate(((.55, -1.05, .75), (-.5, -.75, 1.0))): cam.location = e; cam.rotation_euler = (Vector((0, .02, .22)) - cam.location).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = f"{OUT}/look/pack_clay{i}.png"; bpy.ops.render.render(write_still=True)
