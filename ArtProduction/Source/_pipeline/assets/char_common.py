# Character helpers: skin-modifier bodies, garment shells, armature build, auto-weight binding, rig FBX export.
import math, os
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector
import dh_geo as G


def skin_body(name, verts, edges, radii, finish, subdiv=2, smooth=1.0, grain='z'):
    """verts: list of xyz; edges: list of (i, j); radii: list of (rx, ry). Returns applied mesh object."""
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(v) for v in verts], edges, [])
    o = bpy.data.objects.new(name, me)
    G.STATE['col'].objects.link(o)
    sk = o.modifiers.new('Skin', 'SKIN')
    sk.branch_smoothing = smooth
    sk.use_smooth_shade = True
    for i, rr in enumerate(radii):
        me.skin_vertices[0].data[i].radius = rr
    me.skin_vertices[0].data[0].use_root = True
    if subdiv:
        sd = o.modifiers.new('Sub', 'SUBSURF')
        sd.levels = subdiv
        sd.render_levels = subdiv
    bpy.context.view_layer.update()
    for x in bpy.context.scene.objects:
        if x.name in bpy.context.view_layer.objects:
            x.select_set(False)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.modifier_apply(modifier='Skin')
    if subdiv:
        bpy.ops.object.modifier_apply(modifier='Sub')
    o['finish'] = finish
    G.tag_grain(o, grain)
    G.STATE['pid'] += 1
    pa = me.attributes.new('pid', 'INT', 'POINT')
    for d in pa.data:
        d.value = G.STATE['pid']
    return o


def shell(src, name, finish, offset, keep=None, subdiv=0):
    """Garment shell: copy of a body part offset along normals, optionally clipped to vertices where keep(co) is True."""
    me = src.data.copy()
    o = bpy.data.objects.new(name, me)
    G.STATE['col'].objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    if keep:
        kill = [f for f in bm.faces if not all(keep(v.co) for v in f.verts)]
        bmesh.ops.delete(bm, geom=kill, context='FACES')
    for v in bm.verts:
        v.co += v.normal * offset
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(me)
    bm.free()
    o['finish'] = finish
    G.tag_grain(o, 'z')
    G.STATE['pid'] += 1
    pa = me.attributes.new('pid', 'INT', 'POINT')
    for d in pa.data:
        d.value = G.STATE['pid']
    return o


def make_armature(name, bones, col=None):
    """bones: list of (name, head, tail, parent_name or None, roll)."""
    arm = bpy.data.armatures.new(name)
    ob = bpy.data.objects.new(name, arm)
    (col or bpy.context.scene.collection).objects.link(ob)
    bpy.context.view_layer.update()
    for x in bpy.context.scene.objects:
        if x.name in bpy.context.view_layer.objects:
            x.select_set(False)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.edit_bones
    for nm, h, t, parent, roll in bones:
        b = eb.new(nm)
        b.head = Vector(h)
        b.tail = Vector(t)
        b.roll = roll
        if parent:
            b.parent = eb[parent]
            b.use_connect = False
        if nm == 'Root':
            b.use_deform = False
    bpy.ops.object.mode_set(mode='OBJECT')
    return ob


def bind(mesh_obj, arm_obj, max_influences=4):
    bpy.context.view_layer.update()
    for x in bpy.context.scene.objects:
        if x.name in bpy.context.view_layer.objects:
            x.select_set(False)
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    try:
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
        ok = True
    except Exception as e:
        print('auto weights failed', e)
        bpy.ops.object.parent_set(type='ARMATURE_ENVELOPE')
        ok = False
    # fall back for unweighted verts: envelope from nearest bone
    bpy.context.view_layer.objects.active = mesh_obj
    for x in bpy.context.scene.objects:
        if x.name in bpy.context.view_layer.objects:
            x.select_set(x is mesh_obj)
    if mesh_obj.vertex_groups:
        bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=max_influences)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    unweighted = sum(1 for v in mesh_obj.data.vertices if not any(g.weight > 1e-4 for g in v.groups))
    return ok, unweighted


def nearest_bone_fill(mesh_obj, arm_obj):
    """Assign any vertex without weights to the nearest deform bone segment (weight 1)."""
    bones = [(b.name, arm_obj.matrix_world @ b.head_local, arm_obj.matrix_world @ b.tail_local) for b in arm_obj.data.bones
             if b.use_deform]
    groups = {g.name: g for g in mesh_obj.vertex_groups}
    fixed = 0
    for v in mesh_obj.data.vertices:
        if any(g.weight > 1e-4 for g in v.groups):
            continue
        p = mesh_obj.matrix_world @ v.co
        best, bd = None, 1e9
        for nm, h, t in bones:
            ab = t - h
            tt = max(0.0, min(1.0, (p - h).dot(ab) / max(1e-9, ab.length_squared)))
            d = (h + ab * tt - p).length
            if d < bd:
                best, bd = nm, d
        g = groups.get(best) or mesh_obj.vertex_groups.new(name=best)
        groups[best] = g
        g.add([v.index], 1.0, 'REPLACE')
        fixed += 1
    return fixed


def export_rig(PP, arm, meshes, path):
    """Armature + skinned meshes; deform bones only, no leaf bones, no animation; same axis setup as statics."""
    bpy.context.view_layer.update()
    for x in bpy.context.scene.objects:
        if x.name in bpy.context.view_layer.objects:
            x.select_set(False)
    arm.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
                             axis_forward='Z', axis_up='Y', global_scale=1.0, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False,
                             use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=True, use_triangles=True,
                             add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False, path_mode='STRIP',
                             primary_bone_axis='Y', secondary_bone_axis='X')
    return path


def weight_report(meshes):
    out = {}
    for m in meshes:
        mx = max((sum(1 for g in v.groups if g.weight > 1e-4) for v in m.data.vertices), default=0)
        uw = sum(1 for v in m.data.vertices if not any(g.weight > 1e-4 for g in v.groups))
        out[m.name] = {'max_influences': mx, 'unweighted_verts': uw, 'vertex_groups': len(m.vertex_groups)}
    return out


def head_mesh(name, centre, size=(0.095, 0.11, 0.125), finish='Skin', segs=(28, 20), muzzle=0.0, brow=0.012, nose=0.022,
              jaw=0.8, forward=Vector((0, 1, 0))):
    """Stylised realistic head from a deformed UV sphere (faces +Y). size = half extents (x, y, z)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs[0], v_segments=segs[1], radius=1.0)
    sx, sy, sz = size
    for v in bm.verts:
        x, y, z = v.co
        # base ellipsoid
        p = Vector((x * sx, y * sy, z * sz))
        # jaw taper toward the bottom, narrower chin
        if z < 0:
            k = 1.0 - (1.0 - jaw) * (-z) ** 1.4
            p.x *= k
            p.y *= 0.92 + 0.08 * k
        # flatten the face plane, cranium bulge at the back/top
        if y > 0.2:
            p.y -= sy * 0.08 * (y - 0.2)
        if y < -0.1 and z > -0.2:
            p.y -= sy * 0.06 * (-y)
        # brow ridge
        if y > 0.6 and 0.15 < z < 0.4:
            p.y += brow * (1 - abs(z - 0.27) / 0.13)
        # eye sockets
        for ex in (-0.38, 0.38):
            d = math.hypot(x - ex, (z - 0.12) * 1.4)
            if y > 0.6 and d < 0.25:
                p.y -= 0.012 * (1 - d / 0.25)
        # nose
        dn = math.hypot(x * 2.2, (z + 0.05) * 1.1)
        if y > 0.7 and dn < 0.35 and -0.35 < z < 0.2:
            p.y += nose * (1 - dn / 0.35) ** 1.3
        # muzzle (for snouts): push the lower front forward
        if muzzle and y > 0.0 and z < 0.25:
            p.y += muzzle * y * (1 - max(0.0, z + 0.2))
        # cheekbones
        for ex in (-0.6, 0.6):
            d = math.hypot(x - ex, z + 0.05)
            if y > 0.3 and d < 0.3:
                p.x += 0.006 * (1 - d / 0.3) * (1 if ex > 0 else -1)
        v.co = p
    rot = Vector((0, 1, 0)).rotation_difference(Vector(forward).normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(centre) @ rot, verts=bm.verts)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    G.STATE['col'].objects.link(o)
    o['finish'] = finish
    for p in me.polygons:
        p.use_smooth = True
    G.tag_grain(o, 'z')
    G.STATE['pid'] += 1
    pa = me.attributes.new('pid', 'INT', 'POINT')
    for d in pa.data:
        d.value = G.STATE['pid']
    return o


def hand_mesh(prefix, wrist, forward, side, palm_up, scale=1.0, finish='Glove', seg=8, curl=(0.25, 0.45, 0.4), lod=0):
    """Hand with palm + 4 fingers + thumb. forward: wrist->knuckle direction; side: unit +X of the hand (towards little
    finger for a right hand); palm_up: dorsal normal."""
    f = Vector(forward).normalized()
    sd = Vector(side).normalized()
    up = Vector(palm_up).normalized()
    w = Vector(wrist)
    M = Matrix((sd, f, up)).transposed().to_4x4()
    M.translation = w
    o = G.box(prefix + 'Palm', (0.085 * scale, 0.09 * scale, 0.03 * scale), (0, 0, 0), finish, 'y',
              bevel=0.012 * scale if lod < 2 else 0.006 * scale, segs=2 if lod == 0 else 1,
              mat=M @ Matrix.Translation((0, 0.045 * scale, 0)))
    if lod == 2:
        G.box(prefix + 'Fingers', (0.08 * scale, 0.07 * scale, 0.025 * scale), (0, 0, 0), finish, 'y',
              mat=M @ Matrix.Translation((0, 0.12 * scale, -0.01 * scale)) @ Matrix.Rotation(-0.5, 4, 'X'))
        return
    fx = [(-0.03, 0.046, 0.0095), (-0.01, 0.05, 0.01), (0.011, 0.047, 0.0095), (0.03, 0.038, 0.0085)]
    for k, (x, L, r) in enumerate(fx):
        base = M @ Vector((x * scale, 0.09 * scale, 0.0))
        d = f.copy()
        pts = [base]
        for i, Ls in enumerate((L, L * 0.65, L * 0.5)):
            d = Matrix.Rotation(-curl[i], 3, sd) @ d
            pts.append(pts[-1] + d * Ls * scale)
        G.tube(f'{prefix}F{k}', pts, [r * scale, r * 0.92 * scale, r * 0.85 * scale, r * 0.75 * scale], seg, finish=finish, caps=True)
    tb = M @ Vector((-0.042 * scale, 0.03 * scale, -0.005 * scale))
    d = (f * 0.7 - sd * 0.6 - up * 0.3).normalized()
    pts = [tb]
    for i, Ls in enumerate((0.035, 0.03, 0.024)):
        d = Matrix.Rotation(-0.25, 3, up) @ d
        pts.append(pts[-1] + d * Ls * scale)
    G.tube(prefix + 'Thumb', pts, [0.012 * scale, 0.011 * scale, 0.0105 * scale, 0.009 * scale], seg, finish=finish, caps=True)


def boot_mesh(prefix, ankle, forward, finish='Boots', sole='Leather', scale=1.0, lod=0):
    """Laced work boot from the ankle down (faces `forward`)."""
    f = Vector(forward).normalized()
    up = Vector((0, 0, 1))
    sd = f.cross(up).normalized()
    a = Vector(ankle)
    seg = {0: 12, 1: 8, 2: 6}[lod]
    rings = []
    bm = bmesh.new()
    prof = [(-0.07, 0.0, 0.045, 0.05), (-0.04, 0.0, 0.05, 0.075), (0.0, 0.0, 0.05, 0.085), (0.06, 0.0, 0.048, 0.07),
            (0.12, 0.0, 0.046, 0.05), (0.17, 0.0, 0.04, 0.035), (0.2, 0.0, 0.026, 0.022)]
    if lod == 2:
        prof = prof[::2]
    for (u, _, hw, hh) in prof:
        c = a + f * u * scale + Vector((0, 0, -a.z + hh * scale * 0.5 + 0.012 * scale))
        ring = []
        for k in range(seg):
            t = 2 * math.pi * k / seg
            x = math.cos(t) * hw * scale
            z = math.sin(t) * hh * 0.5 * scale
            if z < -hh * 0.25 * scale:
                z = -hh * 0.25 * scale
            ring.append(bm.verts.new(c + sd * x + up * z))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(seg):
            bm.faces.new([r0[k], r0[(k + 1) % seg], r1[(k + 1) % seg], r1[k]])
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    G._finalize(prefix + 'Foot', bm, finish, 'y')
    # shaft up the ankle
    G.tube(prefix + 'Shaft', [a + Vector((0, 0, -a.z + 0.06 * scale)), a + Vector((0, 0, 0.11 * scale))],
           [0.052 * scale, 0.048 * scale], seg, finish=finish, caps=False)
    G.box(prefix + 'Sole', (0.1 * scale, 0.29 * scale, 0.022 * scale), (0, 0, 0), sole, 'y',
          bevel=0.015 * scale if lod == 0 else 0, segs=2 if lod == 0 else 1, sel='z',
          mat=Matrix.Translation(a + f * 0.065 * scale + Vector((0, 0, -a.z + 0.011 * scale))) @
          Vector((0, 1, 0)).rotation_difference(f).to_matrix().to_4x4())


def skin_chains(name, chains, finish, subdiv=2, smooth=1.0):
    """chains: list of lists of (key, xyz, (rx, ry)); identical keys are welded (shared joints)."""
    verts, radii, idx, edges = [], [], {}, []
    for ch in chains:
        prev = None
        for key, p, rr in ch:
            if key not in idx:
                idx[key] = len(verts)
                verts.append(p)
                radii.append(rr)
            if prev is not None:
                edges.append((idx[prev], idx[key]))
            prev = key
    return skin_body(name, verts, edges, radii, finish, subdiv=subdiv, smooth=smooth)


def lerp(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def transfer_weights(dst, src, arm, max_influences=4):
    """Copy skin weights from the bound LOD0 to a lower tier, then parent + limit + normalize."""
    for g in list(dst.vertex_groups):
        dst.vertex_groups.remove(g)
    for g in src.vertex_groups:
        dst.vertex_groups.new(name=g.name)
    m = dst.modifiers.new('DTW', 'DATA_TRANSFER')
    m.object = src
    m.use_vert_data = True
    m.data_types_verts = {'VGROUP_WEIGHTS'}
    m.vert_mapping = 'POLYINTERP_NEAREST'
    m.layers_vgroup_select_src = 'ALL'
    m.layers_vgroup_select_dst = 'NAME'
    bpy.context.view_layer.update()
    for x in bpy.context.scene.objects:
        if x.name in bpy.context.view_layer.objects:
            x.select_set(x is dst)
    bpy.context.view_layer.objects.active = dst
    bpy.ops.object.modifier_apply(modifier='DTW')
    dst.parent = arm
    am = dst.modifiers.new('Armature', 'ARMATURE')
    am.object = arm
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=max_influences)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)


def pose_test(PP, arm, meshes, out, poses, eye_dir=(0.8, 1.2, 0.5)):
    """Apply test rotations {bone: (axis, degrees)}, render the skinned meshes, then reset the pose."""
    import numpy as np
    for x in bpy.data.objects:
        if x.type == 'MESH':
            x.hide_render = x not in meshes
    for b, rots in poses.items():
        pb = arm.pose.bones.get(b)
        if not pb:
            continue
        pb.rotation_mode = 'XYZ'
        for axis, deg in rots:
            pb.rotation_euler['XYZ'.index(axis)] = math.radians(deg)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        pts.append(np.array([m.matrix_world @ v.co for v in me.vertices]))
        ev.to_mesh_clear()
    pts = np.concatenate(pts)
    lo, hi = pts.min(0), pts.max(0)
    c = Vector(((lo + hi) / 2).tolist())
    size = float(max(hi - lo))
    PP.preview_stage('neutral')
    bpy.data.objects['PV_Ground'].location.z = 0.0
    cam = PP.camera()
    cam.data.type = 'PERSP'
    cam.data.lens = 50
    PP.aim(cam, c + Vector(eye_dir).normalized() * (size * 1.8 + 0.4), c)
    PP.render(out, res=520, samples=24)
    for pb in arm.pose.bones:
        pb.rotation_euler = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
    bpy.context.view_layer.update()
