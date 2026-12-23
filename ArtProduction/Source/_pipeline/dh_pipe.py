# Debt Hunt asset finishing: join -> normals -> UV -> bake -> game materials -> LOD UV -> export -> previews -> report.
import bpy, bmesh, math, os, json, time, datetime
import numpy as np
from mathutils import Vector, Matrix

AP = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
REPO = os.path.dirname(AP)


def P(*a):
    p = os.path.join(AP, *a)
    os.makedirs(os.path.dirname(p), exist_ok=True)
    return p


# ---------------------------------------------------------------- scene / devices
def setup_cycles(samples=48):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    try:
        pr = bpy.context.preferences.addons['cycles'].preferences
        for dev in ('OPTIX', 'CUDA'):
            try:
                pr.compute_device_type = dev
                pr.get_devices()
                if any(d.type == dev for d in pr.devices):
                    break
            except Exception:
                pass
        for d in pr.devices:
            d.use = d.type != 'CPU'
        sc.cycles.device = 'GPU'
    except Exception as e:
        print('GPU setup failed', e)
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def activate(o):
    bpy.context.view_layer.update()
    for x in bpy.context.scene.objects:
        if x is not None and x.name in bpy.context.view_layer.objects:
            x.select_set(False)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)


# ---------------------------------------------------------------- join / clean
def join_parts(col, name, src_mats):
    """Join all part objects of a collection into one mesh. Materials = finishes (procedural)."""
    parts = [o for o in col.objects if o.type == 'MESH']
    finishes = []
    for o in parts:
        f = o['finish']
        if f not in finishes:
            finishes.append(f)
    for o in parts:
        o.data.materials.clear()
        o.data.materials.append(src_mats[o['finish']])
    activate(parts[0])
    for o in parts:
        o.select_set(True)
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = name
    obj.data.name = name
    # weld coincident verts inside each part only within 0.05 mm, triangulate, normals
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00005)
    bmesh.ops.triangulate(bm, faces=bm.faces, quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.normal_update()
    for e in bm.edges:
        e.smooth = not (len(e.link_faces) != 2 or e.calc_face_angle(0) > math.radians(48))
    for f in bm.faces:
        f.smooth = True
    bm.to_mesh(obj.data)
    bm.free()
    wn = obj.modifiers.new('WN', 'WEIGHTED_NORMAL')
    wn.keep_sharp = True
    wn.weight = 50
    activate(obj)
    bpy.ops.object.modifier_apply(modifier='WN')
    return obj


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


# ---------------------------------------------------------------- UV
def uv_unwrap(obj, layer='UV0', margin=0.004, angle=60, exclude=()):
    me = obj.data
    if layer not in me.uv_layers:
        me.uv_layers.new(name=layer)
    me.uv_layers.active = me.uv_layers[layer]
    activate(obj)
    mnames = [s.material.name.replace('SRC_', '') if s.material else '' for s in obj.material_slots]
    for p in me.polygons:
        p.select = mnames[p.material_index] not in exclude if exclude else True
    bpy.ops.object.mode_set(mode='EDIT')
    if not exclude:
        bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=0.0, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=margin, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')


def ensure_uv_names(obj):
    me = obj.data
    for i, l in enumerate(list(me.uv_layers)):
        pass


def transfer_uv0(dst, src):
    me = dst.data
    if 'UV0' not in me.uv_layers:
        me.uv_layers.new(name='UV0')
    m = dst.modifiers.new('DT', 'DATA_TRANSFER')
    m.object = src
    m.use_loop_data = True
    m.data_types_loops = {'UV'}
    m.loop_mapping = 'POLYINTERP_NEAREST'
    m.layers_uv_select_src = 'UV0'
    m.layers_uv_select_dst = 'UV0'
    activate(dst)
    try:
        bpy.ops.object.modifier_apply(modifier='DT')
    except Exception as e:
        print('DT apply', e)
        m.layers_uv_select_src = 'ALL'
        m.layers_uv_select_dst = 'NAME'
        bpy.ops.object.modifier_apply(modifier='DT')


# ---------------------------------------------------------------- bake
def _bake_target(mats, img):
    for m in mats:
        nt = m.node_tree
        n = nt.nodes.get('BAKE_TARGET') or nt.nodes.new('ShaderNodeTexImage')
        n.name = 'BAKE_TARGET'
        n.image = img
        nt.nodes.active = n


def _emit_rewire(mats, chan):
    saved = []
    for m in mats:
        nt = m.node_tree
        out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
        prev = out.inputs['Surface'].links[0].from_socket
        em = nt.nodes.get('BAKE_EMIT') or nt.nodes.new('ShaderNodeEmission')
        em.name = 'BAKE_EMIT'
        r = nt.nodes.get(chan)
        if r is None:
            em.inputs['Color'].default_value = (0, 0, 0, 1)
            for l in list(em.inputs['Color'].links):
                nt.links.remove(l)
        else:
            nt.links.new(r.outputs[0], em.inputs['Color'])
        nt.links.new(em.outputs[0], out.inputs['Surface'])
        saved.append((nt, prev, out))
    return saved


def _restore(saved):
    for nt, prev, out in saved:
        nt.links.new(prev, out.inputs['Surface'])


def _img(name, size, data=False):
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    im = bpy.data.images.new(name, size, size, alpha=True, float_buffer=data)
    im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
    return im


def _px(im):
    a = np.empty(len(im.pixels), dtype=np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(im.size[1], im.size[0], 4)


def _save_png(arr, path, name, data):
    h, w = arr.shape[:2]
    im = bpy.data.images.get(name) or bpy.data.images.new(name, w, h, alpha=True)
    if tuple(im.size) != (w, h):
        im.scale(w, h)
    im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
    im.pixels.foreach_set(np.ascontiguousarray(arr, dtype=np.float32).ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    return im


def bake_all(obj, asset_id, size=2048, margin=16, emission=False, extra=()):
    sc = bpy.context.scene
    mats = []
    for o in (obj,) + tuple(extra):
        for s in o.material_slots:
            if s.material and s.material not in mats:
                mats.append(s.material)
    activate(obj)
    obj.data.uv_layers.active = obj.data.uv_layers['UV0']
    for k, o in enumerate(extra):
        o.hide_render = False
        o.location = (60.0 * (k + 1), 0.0, 0.0)      # keep bake rays from hitting overlapping tiers
        o.data.uv_layers.active = o.data.uv_layers['UV0']
        o.select_set(True)
    bk = sc.render.bake
    bk.margin = margin
    bk.margin_type = 'EXTEND'
    bk.use_selected_to_active = False
    tdir = os.path.join(AP, 'Textures', asset_id)
    os.makedirs(tdir, exist_ok=True)
    out = {}
    t0 = time.time()

    def bake_emit(chan, data, samples=24):
        im = _img(f'{asset_id}_{chan}', size, data)
        _bake_target(mats, im)
        sv = _emit_rewire(mats, chan)
        sc.cycles.samples = samples
        bpy.ops.object.bake(type='EMIT', margin=margin, use_clear=True)
        _restore(sv)
        return im
    base = bake_emit('R_BASE', False)
    rough = bake_emit('R_ROUGH', True)
    metal = bake_emit('R_METAL', True)
    emit = bake_emit('R_EMIT', False, 4) if emission else None
    # normal (tangent, OpenGL +Y) carries procedural bump
    nim = _img(f'{asset_id}_N', size, True)
    _bake_target(mats, nim)
    sc.cycles.samples = 8
    bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', margin=margin, use_clear=True)
    aim = _img(f'{asset_id}_AO', size, True)
    _bake_target(mats, aim)
    sc.cycles.samples = 64
    bpy.ops.object.bake(type='AO', margin=margin, use_clear=True)
    print('bake time', round(time.time() - t0, 1))
    for o in extra:
        o.location = (0.0, 0.0, 0.0)
    # save maps (Unity URP packing)
    b = _px(base)
    out['BaseColor'] = os.path.join(tdir, f'{asset_id}_BaseColor.png')
    base.filepath_raw = out['BaseColor']; base.file_format = 'PNG'; base.save()
    r = _px(rough)[..., 0]
    m = _px(metal)[..., 0]
    a = _px(aim)[..., 0]
    ms = np.zeros(b.shape, np.float32)
    ms[..., 0] = m; ms[..., 1] = m; ms[..., 2] = m; ms[..., 3] = 1.0 - r
    out['MetallicSmoothness'] = os.path.join(tdir, f'{asset_id}_MetallicSmoothness.png')
    _save_png(ms, out['MetallicSmoothness'], f'{asset_id}_MS', True)
    rr = np.ones(b.shape, np.float32); rr[..., 0] = r; rr[..., 1] = r; rr[..., 2] = r
    out['Roughness'] = os.path.join(tdir, f'{asset_id}_Roughness_master.png')
    _save_png(rr, out['Roughness'], f'{asset_id}_R', True)
    oc = np.ones(b.shape, np.float32); oc[..., 0] = a; oc[..., 1] = a; oc[..., 2] = a
    out['Occlusion'] = os.path.join(tdir, f'{asset_id}_Occlusion.png')
    _save_png(oc, out['Occlusion'], f'{asset_id}_O', True)
    out['Normal'] = os.path.join(tdir, f'{asset_id}_Normal.png')
    nim.filepath_raw = out['Normal']; nim.file_format = 'PNG'; nim.save()
    if emit is not None:
        out['Emission'] = os.path.join(tdir, f'{asset_id}_Emission.png')
        emit.filepath_raw = out['Emission']; emit.file_format = 'PNG'; emit.save()
    # metal map image for preview shader
    mm = np.ones(b.shape, np.float32); mm[..., 0] = m; mm[..., 1] = m; mm[..., 2] = m
    _save_png(mm, os.path.join(tdir, f'{asset_id}_Metallic_master.png'), f'{asset_id}_M', True)
    out['Metallic_master'] = os.path.join(tdir, f'{asset_id}_Metallic_master.png')
    return out


def game_material(name, tex, emission=False):
    """Blender-side preview of the URP/Lit material using the baked maps (relative paths)."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    bs = nt.nodes.new('ShaderNodeBsdfPrincipled')
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(bs.outputs[0], out.inputs['Surface'])

    def tx(path, data):
        n = nt.nodes.new('ShaderNodeTexImage')
        im = bpy.data.images.load(path, check_existing=True)
        im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
        n.image = im
        return n
    nt.links.new(tx(tex['BaseColor'], False).outputs[0], bs.inputs['Base Color'])
    nt.links.new(tx(tex['Roughness'], True).outputs[0], bs.inputs['Roughness'])
    nt.links.new(tx(tex['Metallic_master'], True).outputs[0], bs.inputs['Metallic'])
    nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(tx(tex['Normal'], True).outputs[0], nm.inputs['Color'])
    nt.links.new(nm.outputs[0], bs.inputs['Normal'])
    if emission and 'Emission' in tex:
        nt.links.new(tx(tex['Emission'], False).outputs[0], bs.inputs['Emission Color'])
        bs.inputs['Emission Strength'].default_value = 3.0
    return m


def assign_slots(obj, slots, finish_to_slot, game_mats):
    """Remap finish materials to the existing Unity slot order."""
    me = obj.data
    fin_names = [s.material.name.replace('SRC_', '') if s.material else '' for s in obj.material_slots]
    idx = [slots.index(finish_to_slot[f]) for f in fin_names]
    remap = np.array(idx, dtype=np.int32)
    mi = np.zeros(len(me.polygons), dtype=np.int32)
    me.polygons.foreach_get('material_index', mi)
    mi = remap[mi]
    me.materials.clear()
    for s in slots:
        me.materials.append(game_mats[s])
    me.polygons.foreach_set('material_index', mi)
    me.update()
    used = sorted(set(mi.tolist()))
    return [slots[i] for i in used]


# ---------------------------------------------------------------- export / validate
def model_to_unity(v):
    """Model frame (Blender, Z up, front -Y) -> Unity local (Y up, front -Z)."""
    return (v[0], v[2], v[1])


def bounds(obj):
    a = np.empty(len(obj.data.vertices) * 3, np.float32)
    obj.data.vertices.foreach_get('co', a)
    a = a.reshape(-1, 3)
    return a.min(0), a.max(0)


def export_fbx(obj, path, node_name):
    old = obj.name
    obj.name = node_name + '__src'
    tmp = obj.copy()
    tmp.data = obj.data.copy()
    tmp.name = node_name
    bpy.context.scene.collection.objects.link(tmp)
    # 180 deg about up so model -Y front lands on Unity -Z with -Z Forward / Y Up export
    tmp.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))
    tmp.matrix_world = Matrix()
    activate(tmp)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'},
                             axis_forward='-Z', axis_up='Y', global_scale=1.0, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
                             use_mesh_modifiers=False, mesh_smooth_type='FACE', use_tspace=True,
                             use_triangles=True, use_custom_props=False, add_leaf_bones=False,
                             bake_anim=False, path_mode='STRIP', embed_textures=False, colors_type='LINEAR')
    me = tmp.data
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.meshes.remove(me)
    obj.name = old
    return path


def reimport_check(path, expect_tris, expect_dims):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    res = {'file': os.path.relpath(path, REPO).replace('\\', '/')}
    ms = [o for o in new if o.type == 'MESH']
    if ms:
        o = ms[0]
        dg = bpy.context.evaluated_depsgraph_get()
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        co = np.array([(o.matrix_world @ v.co)[:] for v in me.vertices])
        dims = (co.max(0) - co.min(0)).tolist()
        tris = sum(len(p.vertices) - 2 for p in me.polygons)
        res.update(objects=len(new), mesh_name=o.name, tris=tris, uv_layers=[l.name for l in me.uv_layers],
                   slots=[s.material.name if s.material else None for s in o.material_slots],
                   dims_blender=[round(x, 4) for x in dims],
                   tris_match=tris == expect_tris,
                   dims_match=all(abs(a - b) < 0.002 for a, b in zip(sorted(dims), sorted(expect_dims))))
        ev.to_mesh_clear()
    for o in new:
        d = o.data if o.type == 'MESH' else None
        bpy.data.objects.remove(o, do_unlink=True)
        if d:
            bpy.data.meshes.remove(d)
    return res


# ---------------------------------------------------------------- previews
def _hex(h):
    from dh_materials import srgb
    return srgb(h)


def preview_stage(kind='neutral'):
    sc = bpy.context.scene
    w = bpy.data.worlds.get('DH_Preview') or bpy.data.worlds.new('DH_Preview')
    sc.world = w
    w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND')
    for o in [o for o in bpy.data.objects if o.name.startswith('PV_')]:
        bpy.data.objects.remove(o, do_unlink=True)
    def light(name, t, energy, color, rot=None, loc=None, size=0.3):
        l = bpy.data.lights.new(name, t)
        l.energy = energy
        l.color = color
        if t == 'SUN':
            l.angle = size
        else:
            l.shadow_soft_size = size
        o = bpy.data.objects.new(name, l)
        sc.collection.objects.link(o)
        if rot:
            o.rotation_euler = rot
        if loc:
            o.location = loc
        return o
    if kind == 'neutral':
        bg.inputs[0].default_value = _hex('#5E7882')
        bg.inputs[1].default_value = 0.9
        light('PV_Key', 'SUN', 2.6, _hex('#C8DCE3')[:3], rot=(math.radians(50), 0, math.radians(-35)), size=0.4)
        light('PV_Rim', 'SUN', 1.0, _hex('#C8DCE3')[:3], rot=(math.radians(70), 0, math.radians(150)), size=0.6)
    else:
        bg.inputs[0].default_value = _hex('#27414B')
        bg.inputs[1].default_value = 0.8
        light('PV_Key', 'SUN', 1.1, _hex('#4A6973')[:3], rot=(math.radians(80), 0, math.radians(120)), size=1.0)
    # ground
    g = bpy.data.objects.get('PV_Ground')
    if g is None:
        bpy.ops.mesh.primitive_plane_add(size=40)
        g = bpy.context.active_object
        g.name = 'PV_Ground'
        m = bpy.data.materials.new('PV_GroundMat')
        m.use_nodes = True
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        b.inputs['Base Color'].default_value = _hex('#2b3b40')
        b.inputs['Roughness'].default_value = 0.9
        g.data.materials.append(m)


def ruler(x, y, height=1.0):
    from dh_materials import srgb
    objs = []
    for i in range(10):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, height * (i + 0.5) / 10))
        o = bpy.context.active_object
        o.name = f'RUL_{i}'
        o.scale = (0.03, 0.03, height / 10)
        mn = 'PV_RulerA' if i % 2 == 0 else 'PV_RulerB'
        m = bpy.data.materials.get(mn)
        if m is None:
            m = bpy.data.materials.new(mn)
            m.use_nodes = True
            b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
            b.inputs['Base Color'].default_value = srgb('#e8e2d0' if i % 2 == 0 else '#b8261e')
        o.data.materials.append(m)
        objs.append(o)
    return objs


def camera(name='CAM_Preview'):
    sc = bpy.context.scene
    c = bpy.data.objects.get(name)
    if c is None:
        cd = bpy.data.cameras.new(name)
        c = bpy.data.objects.new(name, cd)
        sc.collection.objects.link(c)
    sc.camera = c
    return c


def aim(cam, eye, target):
    cam.location = eye
    cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()


def render(path, res=640, samples=48):
    sc = bpy.context.scene
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.image_settings.file_format = 'PNG'
    sc.render.filepath = path
    sc.view_settings.view_transform = 'AgX'
    bpy.ops.render.render(write_still=True)
    return path


def shoot_views(obj, outdir, prefix, lo, hi, extra_hide=()):
    """front/right/back ortho, three-quarter persp. Returns dict of paths."""
    cam = camera()
    c = (lo + hi) / 2
    size = hi - lo
    span = max(size[0], size[2], size[1]) * 1.3 + 0.15
    paths = {}
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = span
    D = 12
    tgt = Vector((c[0], c[1], c[2]))
    for nm, eye in (('front', (c[0], -D, c[2])), ('right', (D, c[1], c[2])), ('back', (c[0], D, c[2]))):
        aim(cam, eye, tgt)
        paths[nm] = render(os.path.join(outdir, f'{prefix}_{nm}.png'))
    cam.data.type = 'PERSP'
    cam.data.lens = 50
    d = Vector((0.75, -1.25, 0.65)).normalized()
    dist = max(size) * 1.75 + 0.45
    aim(cam, tgt + d * dist, tgt)
    paths['threequarter'] = render(os.path.join(outdir, f'{prefix}_threequarter.png'))
    return paths


def contact_sheet(paths, out, cols=3, tile=360):
    imgs = []
    for p in paths:
        im = bpy.data.images.load(p, check_existing=False)
        im.scale(tile, tile)
        a = _px(im).copy()
        imgs.append(a)
        bpy.data.images.remove(im)
    rows = (len(imgs) + cols - 1) // cols
    sheet = np.zeros((rows * tile, cols * tile, 4), np.float32)
    sheet[..., 3] = 1
    for i, a in enumerate(imgs):
        r = rows - 1 - i // cols
        cc = i % cols
        sheet[r * tile:(r + 1) * tile, cc * tile:(cc + 1) * tile] = a
    # pixel data from loaded PNGs is already display-referred; store as Non-Color to avoid double transform
    _save_png(sheet, out, 'PV_sheet', True)
    return out


def wire_material():
    m = bpy.data.materials.get('PV_Wire') or bpy.data.materials.new('PV_Wire')
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (0.02, 0.03, 0.035, 1)
    g = bpy.data.materials.get('PV_Clay') or bpy.data.materials.new('PV_Clay')
    g.use_nodes = True
    b = next(n for n in g.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (0.55, 0.55, 0.52, 1)
    b.inputs['Roughness'].default_value = 0.8
    o = bpy.data.materials.get('PV_Orig') or bpy.data.materials.new('PV_Orig')
    o.use_nodes = True
    b = next(n for n in o.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (1.0, 0.35, 0.05, 1)
    b.inputs['Emission Color'].default_value = (1.0, 0.35, 0.05, 1)
    b.inputs['Emission Strength'].default_value = 2.0
    return m, g, o


def wire_copy(obj, mat_line, mat_fill=None, thickness=0.003):
    objs = []
    if mat_fill is not None:
        f = obj.copy()
        f.data = obj.data.copy()
        f.name = 'PV_fill'
        f.data.materials.clear()
        f.data.materials.append(mat_fill)
        bpy.context.scene.collection.objects.link(f)
        objs.append(f)
    w = obj.copy()
    w.data = obj.data.copy()
    w.name = 'PV_wire'
    w.data.materials.clear()
    w.data.materials.append(mat_line)
    bpy.context.scene.collection.objects.link(w)
    md = w.modifiers.new('W', 'WIREFRAME')
    md.thickness = thickness
    md.use_replace = True
    md.use_even_offset = True
    objs.append(w)
    return objs


def import_original(glb_path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    new = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for o in [o for o in bpy.data.objects if o not in before and o.type != 'MESH']:
        pass
    activate(new[0])
    for o in new:
        o.select_set(True)
    if len(new) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    lo, hi = bounds(o)
    c = (lo + hi) / 2
    o.data.transform(Matrix.Translation((-c[0], -c[1], -lo[2])))
    o.name = 'REF_Original'
    for x in [x for x in bpy.data.objects if x not in before and x is not o]:
        bpy.data.objects.remove(x, do_unlink=True)
    return o


# ---------------------------------------------------------------- status
STATUS = os.path.join(AP, 'Reports', 'ProductionStatus.json')


LOCK = STATUS + '.lock'


class _Lock:
    """Cross-process lock (exclusive create of a lock file) so parallel Blender jobs never interleave status writes."""
    def __enter__(self):
        t0 = time.time()
        while True:
            try:
                self.fd = os.open(LOCK, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
                return self
            except FileExistsError:
                if time.time() - t0 > 30:
                    try:
                        os.remove(LOCK)       # stale lock
                    except OSError:
                        pass
                time.sleep(0.05)

    def __exit__(self, *a):
        os.close(self.fd)
        try:
            os.remove(LOCK)
        except OSError:
            pass


def load_status():
    for _ in range(50):
        try:
            with open(STATUS, 'r', encoding='utf-8') as f:
                return json.load(f)
        except (json.JSONDecodeError, PermissionError):
            time.sleep(0.1)
    with open(STATUS, 'r', encoding='utf-8') as f:
        return json.load(f)


def update_status(asset_id, variant_id, **fields):
    with _Lock():
        _update_status(asset_id, variant_id, **fields)


def _update_status(asset_id, variant_id, **fields):
    st = load_status()
    a = st['assets'][asset_id]
    v = a['variants'][variant_id]
    v.update(fields)
    v['updated'] = datetime.datetime.now().isoformat(timespec='seconds')
    vs = [x['status'] for x in a['variants'].values()]
    a['status'] = ('COMPLETED' if all(s == 'COMPLETED' for s in vs) else
                   'NEEDS_REVIEW' if all(s in ('COMPLETED', 'NEEDS_REVIEW') for s in vs) else
                   'BLOCKED' if 'BLOCKED' in vs else 'IN_PROGRESS' if any(s != 'PENDING' for s in vs) else 'PENDING')
    st['updated'] = v['updated']
    tmp = STATUS + '.%d.tmp' % os.getpid()
    with open(tmp, 'w', encoding='utf-8') as f:
        json.dump(st, f, indent=1)
    os.replace(tmp, STATUS)


def rel(p):
    return os.path.relpath(p, REPO).replace('\\', '/')


# ---------------------------------------------------------------- shared kit surfaces (trim sheets)
TRIM_PERIOD = 3.0
TRIM_BANDS = {'long': (0.5, 1.0), 'damp': (0.25, 0.5), 'end': (0.125, 0.25), 'iron': (0.0625, 0.125), 'moss': (0.0, 0.0625)}
SHEET_KIND = {'Heartwood': 'trim', 'Oak': 'trim', 'ShadowWood': 'trim', 'Granite': 'tile', 'Iron': 'tile',
              'Oxide': 'tile', 'Glazing': 'tile', 'Brass': 'tile', 'GlazingAmber': 'tile'}


def finish_kind(f):
    fl = f.lower()
    if 'moss' in fl:
        return 'moss'
    if any(k in fl for k in ('iron', 'oxide', 'tin', 'steel')):
        return 'iron'
    if any(k in fl for k in ('granite', 'stone', 'concrete', 'mortar', 'soot')):
        return 'stone'
    if 'glass' in fl or 'glaz' in fl:
        return 'glass'
    return 'wood'


def kit_textures(sheet):
    d = os.path.join(AP, 'Textures', 'KIT_Shared')
    t = {k: os.path.join(d, f'{sheet}_{k}.png') for k in ('BaseColor', 'Normal', 'MetallicSmoothness', 'Occlusion',
                                                          'Roughness_master', 'Metallic_master')}
    t['Roughness'] = t['Roughness_master']
    if os.path.exists(os.path.join(d, f'{sheet}_Emission.png')):
        t['Emission'] = os.path.join(d, f'{sheet}_Emission.png')
    return t


def trim_uv(obj, finish_to_slot, splash=False, damp_z=0.5, sheets=None):
    """UV0 for shared kit sheets. Long grain U follows the grain in object metres (phase-matched at 3 m seams);
    across-grain V packs each board face into its band; end grain uses 0.375 m cells; iron uses the strap band;
    tile sheets use metre box projection."""
    me = obj.data
    if 'UV0' not in me.uv_layers:
        me.uv_layers.new(name='UV0')
    uv = me.uv_layers['UV0'].data
    nv = len(me.vertices)
    co = np.empty(nv * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    lp = np.empty(nv * 3, np.float32); me.attributes['lpos'].data.foreach_get('vector', lp); lp = lp.reshape(-1, 3)
    sd = np.empty(nv, np.float32); me.attributes['seed'].data.foreach_get('value', sd)
    pid = np.zeros(nv, np.int32)
    if 'pid' in me.attributes:
        me.attributes['pid'].data.foreach_get('value', pid)
    fin = [s.material.name.replace('SRC_', '') for s in obj.material_slots]
    P = TRIM_PERIOD
    polys = list(me.polygons)
    info = []
    groups = {}
    for p in polys:
        vi = list(p.vertices)
        f = fin[p.material_index]
        slot = finish_to_slot[f]
        sk = SHEET_KIND.get((sheets or {}).get(slot, slot), 'tile')
        kind = finish_kind(f)
        n = Vector(p.normal)
        if sk == 'tile' or kind in ('stone', 'glass'):
            ax = int(np.argmax(np.abs(n)))
            info.append(('tile', ax, vi))
            continue
        if kind == 'iron':
            a = [Vector(co[i]) for i in vi]
            e = [(a[(k + 1) % len(a)] - a[k]) for k in range(len(a))]
            key = (int(pid[vi[0]]), 'iron', tuple(np.round(np.array(n[:]), 1)))
            info.append(('iron', key, vi))
            groups.setdefault(key, []).append(p.index)
            continue
        l = [Vector(lp[i]) for i in vi]
        nl = (l[1] - l[0]).cross(l[2] - l[0])
        nl = nl.normalized() if nl.length > 1e-12 else Vector((0, 0, 1))
        if abs(nl.x) > 0.6:
            mode = 'end'
            sgn = 1 if nl.x > 0 else -1
        else:
            mode = 'long_z' if abs(nl.y) >= abs(nl.z) else 'long_y'
            sgn = 1 if (nl.y if mode == 'long_z' else nl.z) > 0 else -1
        key = (int(pid[vi[0]]), mode, sgn, kind)
        info.append((mode, key, vi))
        groups.setdefault(key, []).append(p.index)
    # per group extents
    gx = {}
    for key, pl in groups.items():
        vs = sorted(set(i for pi in pl for i in me.polygons[pi].vertices))
        if key[1] == 'iron':
            pts = co[vs]
            # strap basis: longest bbox axis in plane
            n = np.array(me.polygons[pl[0]].normal)
            ext = pts.max(0) - pts.min(0)
            ext[int(np.argmax(np.abs(n)))] = -1
            ua = int(np.argmax(ext))
            ext2 = ext.copy(); ext2[ua] = -1
            va = int(np.argmax(ext2))
            gx[key] = ('iron', ua, va, pts[:, va].min(), max(1e-6, pts[:, va].max() - pts[:, va].min()))
            continue
        L = lp[vs]
        seed = float(sd[vs[0]])
        if key[1] == 'end':
            a, b = L[:, 1], L[:, 2]
            gx[key] = ('end', a.min(), b.min(), max(a.max() - a.min(), b.max() - b.min(), 1e-6), seed)
        else:
            ac = L[:, 2] if key[1] == 'long_z' else L[:, 1]
            zmin = co[vs][:, 2].min()
            band = 'moss' if key[3] == 'moss' else ('damp' if splash and zmin < damp_z else 'long')
            gx[key] = (band, ac.min(), max(ac.max() - ac.min(), 1e-6), seed)
    for p, (mode, key, vi) in zip(polys, info):
        for li, vidx in zip(p.loop_indices, p.vertices):
            if mode == 'tile':
                c = co[vidx]
                ax = key
                if ax == 0:
                    u, v = c[1], c[2]
                elif ax == 1:
                    u, v = c[0], c[2]
                else:
                    u, v = c[0], c[1]
                uv[li].uv = (u / P, v / P)
                continue
            g = gx[key]
            if g[0] == 'iron':
                _, ua, va, vmin, vext = g
                b0, b1 = TRIM_BANDS['iron']
                bh = (b1 - b0) * P
                s = min(1.0, bh * 0.9 / vext)
                uv[li].uv = (co[vidx][ua] / P, b0 + ((co[vidx][va] - vmin) * s + 0.05 * bh) / P)
            elif g[0] == 'end':
                _, amin, bmin, ext, seed = g
                b0, b1 = TRIM_BANDS['end']
                bh = (b1 - b0) * P
                s = min(1.0, bh * 0.94 / ext)
                cell = int(seed * 997) % 8
                L = lp[vidx]
                uv[li].uv = ((cell * bh + 0.03 * bh + (L[1] - amin) * s) / P, b0 + (0.03 * bh + (L[2] - bmin) * s) / P)
            else:
                band, amin, ext, seed = g
                b0, b1 = TRIM_BANDS[band]
                bh = (b1 - b0) * P
                s = min(1.0, bh * 0.96 / ext)
                off = ((seed * 13.7) % 1.0) * max(0.0, bh * 0.96 - ext * s) + 0.02 * bh
                L = lp[vidx]
                ac = L[2] if mode == 'long_z' else L[1]
                along = L[0] - 31.0 * seed
                uv[li].uv = (along / P, b0 + (off + (ac - amin) * s) / P)


def unit_adapter(obj, dims_model):
    """Copy of obj scaled into a unit box (for retained primitive Transforms); normals pre-compensated."""
    a = obj.copy()
    a.data = obj.data.copy()
    me = a.data
    d = Vector(dims_model)
    loopn = [Vector(l.normal) for l in me.loops] if hasattr(me.loops[0], 'normal') else None
    me.transform(Matrix.Diagonal((1 / d[0], 1 / d[1], 1 / d[2], 1)))
    if loopn:
        cn = [Vector((n[0] * d[0], n[1] * d[1], n[2] * d[2])).normalized() for n in loopn]
        try:
            me.normals_split_custom_set(cn)
        except Exception as e:
            print('adapter normals', e)
    bpy.context.scene.collection.objects.link(a)
    return a


def tier_uv_layout(objs, exclude=()):
    """UV0 atlas shared by all tiers: LOD0 packed into [0,0.84]^2, LOD1 and LOD2 into 0.16 cells in the right column."""
    place = {0: (0.84, 0.0, 0.0), 1: (0.16, 0.84, 0.0), 2: (0.16, 0.84, 0.16)}
    for lod, o in objs.items():
        uv_unwrap(o, 'UV0', margin=0.006 if lod == 0 else 0.02, exclude=exclude)
        s, ox, oy = place[lod]
        d = o.data.uv_layers['UV0'].data
        a = np.empty(len(d) * 2, np.float32)
        d.foreach_get('uv', a)
        a = a.reshape(-1, 2) * s + np.array([ox, oy], np.float32)
        d.foreach_set('uv', a.ravel())