"""Blender: lets coins fall into a jar and writes where they came to rest -> coins_pose.npz (kind, 4x4 in metres, z up).   blender -b --factory-startup --python coins_sim.py"""
import bpy, os, math, random, numpy as np
from mathutils import Matrix as M, Euler, Vector as V
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/"); K = 20.0; IN = .0425; r = random.Random(4)
KINDS = [(.0140, .0023), (.0122, .0021), (.0131, .0024), (.0106, .0019), (.0146, .0025), (.0114, .0020)]      # radius, thickness
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; bpy.ops.rigidbody.world_add(); w = sc.rigidbody_world; w.substeps_per_frame = 24; w.solver_iterations = 24; w.point_cache.frame_end = 420; sc.frame_end = 420; sc.gravity = (0, 0, -55); sc.render.fps = 60
def body(o, kind, shape, mass=1, fr=.42, bounce=.12, margin=.004):
    bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.rigidbody.object_add(type=kind); b = o.rigid_body; b.collision_shape = shape; b.friction = fr; b.restitution = bounce; b.use_margin = True; b.collision_margin = margin; b.mass = mass; o.select_set(False)
    if kind == "ACTIVE": b.linear_damping = .06; b.angular_damping = .16
def block(size, at, rot=0): bpy.ops.mesh.primitive_cube_add(size=1, location=[x * K for x in at], rotation=(0, 0, rot)); o = bpy.context.object; o.scale = [x * K for x in size]; bpy.ops.object.transform_apply(location=False, rotation=False, scale=True); body(o, "PASSIVE", "BOX", fr=.30); return o
n = 28
for i in range(n): a = 2 * math.pi * i / n; block((.020, 2 * (IN + .010) * math.tan(math.pi / n) * 1.05, 1.4), ((IN + .010) * math.cos(a), (IN + .010) * math.sin(a), .69), a)
block((.12, .12, .02), (0, 0, .0085 - .01))
bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=.023 * K, radius2=.012 * K, depth=.040 * K, location=(0, 0, (.0085 + .020) * K)); body(bpy.context.object, "PASSIVE", "CONVEX_HULL")
coins = []
for i in range(128):
    k = r.choices(range(6), (3, 4, 3, 3, 2, 3))[0]; R, T = KINDS[k]; a = r.uniform(0, 6.283); d = r.uniform(.4, 1) * (IN - R - .002); bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=R * K, depth=T * K, location=(d * math.cos(a) * K, d * math.sin(a) * K, (.075 + .0094 * i) * K), rotation=(r.gauss(0, .9), r.gauss(0, .9), r.uniform(0, 6.283))); o = bpy.context.object; body(o, "ACTIVE", "CONVEX_HULL", mass=(R / .012) ** 2); coins.append((k, o))
for f in range(1, 421): sc.frame_set(f)
dg = bpy.context.evaluated_depsgraph_get(); out = []
for k, o in coins:
    m = o.evaluated_get(dg).matrix_world.copy(); m.translation = m.translation / K; out.append(np.array(m))
out = np.array(out); kind = np.array([k for k, _ in coins]); z = out[:, 2, 3]; rad = np.hypot(out[:, 0, 3], out[:, 1, 3]); ok = (z > 0) & (z < .11) & (rad < IN); print("coins", len(kind), "inside", int(ok.sum()), "highest", round(float(z[ok].max()), 4), "flat ones", round(float((np.abs(out[:, 2, 2]) > .8).mean()), 2)); np.savez(HERE + "/coins_pose.npz", kind=kind[ok], M=out[ok], kinds=np.array(KINDS))
