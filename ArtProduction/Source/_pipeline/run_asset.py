# Usage: blender -b --factory-startup --python run_asset.py -- <asset_module> [--force] [--variant V01]
# Module contract: ASSET_ID, NAME, SEED, SLOTS, FINISH_TO_SLOT, CAPS, SPEC_DIMS_UNITY, COLLIDERS, ANCHORS, NOTES,
# INTEGRATION, materials(), build(lod); optional: MODE ('bake'|'trim'), TEX_SIZE, EMISSION, ORIGINAL_GLB,
# PIVOT ('footprint'|'centre'), ADAPTER, SPLASH, set_variant(v), extra_checks(obj), VARIANT_NOTES.
import sys, os, importlib, json, math, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, 'assets'))
import bpy
from mathutils import Vector, Matrix
import numpy as np
import dh_geo as G, dh_materials as DM, dh_pipe as PP

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
modname = argv[0]
force = '--force' in argv
variant = argv[argv.index('--variant') + 1] if '--variant' in argv else 'V01'
A = importlib.import_module(modname)
AID = A.ASSET_ID
VID = f'{AID}_{variant}'
MODE = getattr(A, 'MODE', 'bake')
PIVOT = getattr(A, 'PIVOT', 'footprint')
st = PP.load_status()
if st['assets'][AID]['variants'][variant]['status'] == 'COMPLETED' and not force:
    print('SKIP completed', VID)
    sys.exit(0)
PP.update_status(AID, variant, status='IN_PROGRESS')
t0 = time.time()
PP.clear_scene()
PP.setup_cycles()
if hasattr(A, 'set_variant'):
    A.set_variant(variant)
src = A.materials()
# alias finish keys whose material name differs (e.g. 'Canvas': DM.cloth('SRC_Grille')) so assign_slots resolves them
_fts = dict(A.FINISH_TO_SLOT)
for _k, _m in src.items():
    _n = _m.name.replace('SRC_', '') if _m else ''
    if _n and _n not in _fts and _k in _fts:
        _fts[_n] = _fts[_k]
A.FINISH_TO_SLOT = _fts
objs = {}
cols = {}
for lod in (0, 1, 2):
    cols[lod] = G.begin(f'LOD{lod}', seed=A.SEED + (int(variant[1:]) - 1) * 101)
    A.build(lod)
# envelope fit: snap LOD0 bounds onto the spec box (only small corrections, <= FIT_MAX per axis)
fit_note = None
FITM = Matrix()
if getattr(A, 'FIT', True):
    pts = np.concatenate([np.array([o.matrix_world @ v.co for v in o.data.vertices]) for o in cols[0].objects
                          if o.type == 'MESH' and len(o.data.vertices)])
    lo0, hi0 = pts.min(0), pts.max(0)
    sp = A.SPEC_DIMS_UNITY
    tgt = np.array([sp[0], sp[2], sp[1]])
    cur = hi0 - lo0
    sc = tgt / np.maximum(cur, 1e-9)
    if getattr(A, 'DIM_WITHIN', False):
        sc = np.minimum(sc, 1.0)
        tgt = cur * sc
    if np.all(np.abs(sc - 1) <= getattr(A, 'FIT_MAX', 0.03)) and np.any(np.abs(sc - 1) > 1e-5) or \
            np.all(np.abs(sc - 1) <= getattr(A, 'FIT_MAX', 0.03)):
        if getattr(A, 'TARGET_BOUNDS_UNITY', None):
            ulo, uhi = A.TARGET_BOUNDS_UNITY
            tlo = np.array([ulo[0], ulo[2], ulo[1]])
        elif PIVOT == 'centre':
            tlo = -tgt / 2
        elif PIVOT == 'free':
            tlo = lo0 * sc
        else:
            tlo = np.array([-tgt[0] / 2, -tgt[1] / 2, 0.0])
        off = tlo - lo0 * sc
        M = Matrix.Translation(Vector(off.tolist())) @ Matrix.Diagonal((sc[0], sc[1], sc[2], 1.0))
        if np.any(np.abs(sc - 1) > 1e-6) or np.any(np.abs(off) > 1e-6):
            for lod in (0, 1, 2):
                for o in cols[lod].objects:
                    if o.type == 'MESH':
                        o.data.transform(M)
            FITM = M
            fit_note = {'scale_xyz_model': [round(float(x), 5) for x in sc], 'offset_model': [round(float(x), 5) for x in off]}
    else:
        fit_note = {'skipped': True, 'scale_needed': [round(float(x), 4) for x in sc]}
for lod in (0, 1, 2):
    objs[lod] = PP.join_parts(cols[lod], f'{A.NAME}_LOD{lod}', src)
lod0 = objs[0]
lo, hi = PP.bounds(lod0)
print('LOD0 bounds', lo, hi, 'tris', {k: PP.tri_count(o) for k, o in objs.items()})

if MODE == 'trim':
    for lod in (0, 1, 2):
        PP.trim_uv(objs[lod], A.FINISH_TO_SLOT, splash=getattr(A, 'SPLASH', False), damp_z=getattr(A, 'DAMP_Z', 0.5),
                   sheets=getattr(A, 'SHEETS', {}))
    tex_by_slot = {s: PP.kit_textures(getattr(A, 'SHEETS', {}).get(s, s)) for s in A.SLOTS}
    tex = {f'{s}_{k}': v for s in A.SLOTS for k, v in tex_by_slot[s].items()
           if k in ('BaseColor', 'Normal', 'MetallicSmoothness', 'Occlusion', 'Emission')}
else:
    PP.tier_uv_layout(objs, exclude=getattr(A, 'UV_EXCLUDE', ()))
for lod in (0, 1, 2):
    PP.uv_unwrap(objs[lod], 'UV1', margin=0.01, angle=66)
    me = objs[lod].data
    me.uv_layers.active = me.uv_layers['UV0']
    me.uv_layers['UV0'].active_render = True
if MODE != 'trim':
    tex = PP.bake_all(lod0, VID if variant != 'V01' else AID, size=getattr(A, 'TEX_SIZE', 2048),
                      emission=getattr(A, 'EMISSION', False), extra=(objs[1], objs[2]))

hcol = bpy.data.collections.new('HIGH_Procedural_Source')
bpy.context.scene.collection.children.link(hcol)
high = lod0.copy()
high.data = lod0.data.copy()
high.name = f'{A.NAME}_HIGH_procedural'
hcol.objects.link(high)
high.hide_render = True
hcol.hide_render = True
if MODE == 'trim':
    game = {s: PP.game_material(s, tex_by_slot[s], emission='Emission' in tex_by_slot[s]) for s in A.SLOTS}
else:
    game = {s: PP.game_material(s, tex, emission=getattr(A, 'EMISSION', False)) for s in A.SLOTS}
used = {}
for lod in (0, 1, 2):
    used[lod] = PP.assign_slots(objs[lod], A.SLOTS, A.FINISH_TO_SLOT, game)

if hasattr(A, 'post_bake'):
    A.post_bake(PP, G, objs, game, tex)

acol = bpy.data.collections.new('ANCHORS_helpers')
bpy.context.scene.collection.children.link(acol)
anchors = {}
for nm, (loc, note) in A.ANCHORS.items():
    loc = tuple(FITM @ Vector(loc))
    e = bpy.data.objects.new(nm, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.08
    e.location = loc
    acol.objects.link(e)
    anchors[nm] = {'position_unity': [round(x, 4) for x in PP.model_to_unity(loc)], 'kind': note}

# ---------------- exports
edir = os.path.join(PP.AP, 'Exports', AID)
os.makedirs(edir, exist_ok=True)
exports, checks = [], []
dims_model = (hi - lo).tolist()
for lod in (0, 1, 2):
    suffix = '' if lod == 0 else f'_LOD{lod}'
    node = A.NODE_NAMES[lod] if hasattr(A, 'NODE_NAMES') else (A.NAME if lod == 0 else f'{A.NAME}_LOD{lod}')
    p = os.path.join(edir, f'{VID}{suffix}.fbx')
    PP.export_fbx(objs[lod], p, node)
    exports.append(p)
    l2, h2 = PP.bounds(objs[lod])
    checks.append(PP.reimport_check(p, PP.tri_count(objs[lod]), (h2 - l2).tolist()))
    if getattr(A, 'ADAPTER', False):
        ad = PP.unit_adapter(objs[lod], dims_model)
        pa = os.path.join(edir, f'{VID}{suffix}_UnitAdapter.fbx')
        PP.export_fbx(ad, pa, node + '_UnitAdapter')
        exports.append(pa)
        me = ad.data
        bpy.data.objects.remove(ad, do_unlink=True)
        bpy.data.meshes.remove(me)

if hasattr(A, 'extra_exports'):
    exports += A.extra_exports(PP, G, src, game, edir, VID)

# ---------------- previews -> one contact sheet
pdir = os.path.join(PP.AP, 'Previews', AID)
os.makedirs(pdir, exist_ok=True)
pre = os.path.join(pdir, f'_{VID}')
for o in (objs[1], objs[2]):
    o.hide_render = True
lod0.hide_render = False
size = hi - lo
c = (lo + hi) / 2
tgt = Vector(c)
ground_z = lo[2]
PP.preview_stage('neutral')
bpy.data.objects['PV_Ground'].location.z = ground_z
rul = PP.ruler(lo[0] - 0.12 - 0.05 * max(size), hi[1] + 0.1)
for o in rul:
    o.location.z += ground_z
RES = 420
tiles = []
cam = PP.camera()
cam.data.type = 'ORTHO'
cam.data.ortho_scale = max(size[0], size[1], size[2]) * 1.25 + 0.12
for nm, eye in (('front', (c[0], -40, c[2])), ('right', (40, c[1], c[2])), ('back', (c[0], 40, c[2]))):
    PP.aim(cam, eye, tgt)
    cam.data.clip_end = 200
    tiles.append(PP.render(f'{pre}_{nm}.png', res=RES, samples=24))
cam.data.type = 'PERSP'
cam.data.lens = 50
d = Vector((0.75, -1.25, 0.65)).normalized()
dist = max(size) * 1.75 + 0.45
PP.aim(cam, tgt + d * dist, tgt)
tiles.append(PP.render(f'{pre}_tq.png', res=RES, samples=32))
PP.preview_stage('dusk')
bpy.data.objects['PV_Ground'].location.z = ground_z
wl = bpy.data.lights.new('PV_Warm', 'POINT')
wl.color = DM.srgb('#FF8C2A')[:3]
wl.shadow_soft_size = 0.1
wo = bpy.data.objects.new('PV_Warm', wl)
bpy.context.scene.collection.objects.link(wo)
wo.location = (lo[0] - 0.25 - 0.3 * max(size), lo[1] - 0.2 - 0.3 * max(size), c[2] + size[2] * 0.2)
wl.energy = 9.0 * (Vector(wo.location) - tgt).length ** 2
PP.aim(cam, tgt + d * dist, tgt)
tiles.append(PP.render(f'{pre}_dusk.png', res=RES, samples=32))
PP.preview_stage('neutral')
bpy.data.objects['PV_Ground'].location.z = ground_z
wm, clay, origm = PP.wire_material()
lod0.hide_render = True
wobjs = PP.wire_copy(lod0, wm, clay, thickness=0.0010 + 0.0006 * max(size))
for o in wobjs:
    o.hide_render = False
tiles.append(PP.render(f'{pre}_wire.png', res=RES, samples=16))
for o in wobjs:
    bpy.data.objects.remove(o, do_unlink=True)
for lod in (1, 2):
    for k in objs:
        objs[k].hide_render = k != lod
    tiles.append(PP.render(f'{pre}_lod{lod}.png', res=RES, samples=16))
objs[1].hide_render = objs[2].hide_render = True
lod0.hide_render = False
ref = None
ref_dims = None
if getattr(A, 'ORIGINAL_GLB', None) and os.path.exists(os.path.join(PP.REPO, A.ORIGINAL_GLB)):
    ref = PP.import_original(os.path.join(PP.REPO, A.ORIGINAL_GLB))
    if PIVOT == 'centre':
        rl, rh = PP.bounds(ref)
        ref.data.transform(Matrix.Translation((0, 0, -(rh[2] - rl[2]) / 2)))
    if getattr(A, 'REF_TRANSFORM', None) is not None:
        ref.data.transform(A.REF_TRANSFORM)
    ref.hide_render = True
    ow = PP.wire_copy(ref, origm, None, thickness=0.0015 + 0.001 * max(size))
    for o in ow:
        o.hide_render = False
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = max(size[0], size[2]) * 1.25 + 0.12
    PP.aim(cam, (c[0], -40, c[2]), tgt)
    tiles.append(PP.render(f'{pre}_overlay.png', res=RES, samples=16))
    for o in ow:
        bpy.data.objects.remove(o, do_unlink=True)
    rl, rh = PP.bounds(ref)
    ref_dims = [round(x, 4) for x in PP.model_to_unity((rh - rl).tolist())]
    rcol = bpy.data.collections.new('REFERENCE_overlay_noexport')
    bpy.context.scene.collection.children.link(rcol)
    for cc in list(ref.users_collection):
        cc.objects.unlink(ref)
    rcol.objects.link(ref)
elif getattr(A, 'OVERLAY_BOX', None):
    # primitive original: wire box of the source dimensions
    bx, by, bz = A.OVERLAY_BOX
    bpy.ops.mesh.primitive_cube_add(size=1)
    ob = bpy.context.active_object
    ob.name = 'REF_PrimitiveBox'
    ob.scale = (bx, by, bz)
    bpy.ops.object.transform_apply(scale=True)
    if PIVOT != 'centre':
        ob.data.transform(Matrix.Translation((0, 0, bz / 2)))
    ob.hide_render = True
    ow = PP.wire_copy(ob, origm, None, thickness=0.0015 + 0.001 * max(size))
    for o in ow:
        o.hide_render = False
    PP.aim(cam, tgt + d * dist, tgt)
    tiles.append(PP.render(f'{pre}_overlay.png', res=RES, samples=16))
    for o in ow:
        bpy.data.objects.remove(o, do_unlink=True)
    ref_dims = [bx, bz, by]
sheet = PP.contact_sheet(tiles, os.path.join(pdir, f'{VID}_sheet.png'), cols=3, tile=RES)
for p in tiles:
    try:
        os.remove(p)
    except OSError:
        pass
for o in rul:
    bpy.data.objects.remove(o, do_unlink=True)

# ---------------- save source
sdir = os.path.join(PP.AP, 'Source', AID)
os.makedirs(sdir, exist_ok=True)
blend = os.path.join(sdir, f'{VID}.blend')
for o in [o for o in bpy.data.objects if o.name.startswith('PV_')]:
    bpy.data.objects.remove(o, do_unlink=True)
for lod in (1, 2):
    objs[lod].hide_render = False
bpy.ops.wm.save_as_mainfile(filepath=blend, relative_remap=True, compress=True)
bpy.ops.file.make_paths_relative()
bpy.ops.wm.save_mainfile(compress=True)
try:
    os.remove(blend + '1')
except OSError:
    pass

# ---------------- report
tris = {f'LOD{k}': PP.tri_count(o) for k, o in objs.items()}
caps = A.CAPS
spec = A.SPEC_DIMS_UNITY
dims_u = PP.model_to_unity(dims_model)
lo_u = PP.model_to_unity(lo.tolist())
hi_u = PP.model_to_unity(hi.tolist())
cen = [(a + b) / 2 for a, b in zip(lo_u, hi_u)]
if PIVOT == 'centre':
    piv = {'bounds_centre': [round(x, 4) for x in cen], 'pass': all(abs(x) < 0.002 for x in cen)}
elif PIVOT == 'free':
    piv = {'note': getattr(A, 'PIVOT_NOTE', 'asset-specific pivot'), 'pass': True}
else:
    piv = {'bounds_centre_xz': [round(cen[0], 4), round(cen[2], 4)], 'min_y': round(lo_u[1], 4),
           'pass': abs(cen[0]) < 0.002 and abs(cen[2]) < 0.002 and abs(lo_u[1]) < 0.001}
tol = getattr(A, 'DIM_TOL', 0.01)
val = {
    'triangle_caps': {k: {'actual': tris[k], 'cap': caps[k], 'pass': tris[k] <= caps[k]} for k in caps},
    'dimensions': {'spec_xyz': spec, 'actual_xyz': [round(x, 4) for x in dims_u],
                   'mode': 'within envelope' if getattr(A, 'DIM_WITHIN', False) else 'match',
                   'pass': all((a <= b + max(0.002, tol * b)) if getattr(A, 'DIM_WITHIN', False) else abs(a - b) <= max(0.002, tol * b)
                               for a, b in zip(dims_u, spec))},
    'pivot': piv,
    'fbx_reimport': checks,
    'slots_order': A.SLOTS,
    'slots_used_lod0': used[0],
    'envelope_fit': fit_note,
}
val.update(A.extra_checks(lod0) if hasattr(A, 'extra_checks') else {})
ok = all(v['pass'] for v in val['triangle_caps'].values()) and val['dimensions']['pass'] and piv['pass'] and \
    all(c.get('tris_match') and c.get('dims_match') for c in checks) and \
    all(v.get('pass', True) for k, v in val.items() if isinstance(v, dict) and k not in ('triangle_caps',))
report = {
    'asset_id': AID, 'variant': variant, 'variant_id': VID, 'name': A.NAME,
    'source_paths': [PP.rel(blend), PP.rel(os.path.join(HERE, 'assets', modname + '.py'))],
    'export_paths': [PP.rel(p) for p in exports],
    'dimensions_m_xyz': [round(x, 4) for x in dims_u],
    'bounds_min': [round(x, 4) for x in lo_u], 'bounds_max': [round(x, 4) for x in hi_u],
    'pivot': {'footprint': 'Centre of footprint on support plane Y=0 (origin)', 'centre': 'Original primitive centre (origin at bounds centre)',
              'free': getattr(A, 'PIVOT_NOTE', '')}[PIVOT],
    'forward': getattr(A, 'FORWARD', 'presentation face -Z, +Y up, width X'),
    'export_settings': 'FBX -Z Forward, Y Up, scale 1, Apply Unit + FBX Units Scale, Apply Transform, triangulated, tangent space; 180deg about up baked into export copy so modelling front (-Y) maps to Unity -Z' +
                       ('; *_UnitAdapter.fbx = same mesh divided by its dimensions for retained primitive Transforms (normals pre-compensated)' if getattr(A, 'ADAPTER', False) else ''),
    'attachments': anchors,
    'slot_order': A.SLOTS, 'finish_to_slot': A.FINISH_TO_SLOT,
    'uv_channels': ({'UV0': 'shared kit sheets: timber trim (U along grain in object metres, 3 m period, phase-matched at module seams; bands long/damp/end/iron/moss) or metre box projection on tiling sheets', 'UV1': 'unique 0-1 lightmap per LOD'}
                    if MODE == 'trim' else
                    {'UV0': 'shared atlas: LOD0 islands in [0,0.84]^2, LOD1 in the 0.16 cell at u .84 v 0, LOD2 at u .84 v .16 (each tier baked from its own procedural surface)', 'UV1': 'unique 0-1 lightmap per LOD'}),
    'textures': {k: PP.rel(v) for k, v in tex.items()},
    'texture_size_px': 2048 if MODE == 'trim' else getattr(A, 'TEX_SIZE', 2048),
    'texel_density_px_per_m': 683 if MODE == 'trim' else None,
    'texture_convention': 'BaseColor/Emission sRGB; Normal tangent +Y (OpenGL); MetallicSmoothness R=metal A=1-roughness; Occlusion G (RGB equal); Roughness_master kept',
    'triangles_per_lod': tris, 'triangle_caps': caps,
    'collider_overlay': A.COLLIDERS, 'collider_note': 'Existing colliders preserved; no collider geometry exported.',
    'rig_profile': getattr(A, 'RIG', None),
    'original_reference': getattr(A, 'ORIGINAL_GLB', None) or getattr(A, 'ORIGINAL_NOTE', None), 'original_dims_unity': ref_dims,
    'source_licences': 'Original procedural work, no third-party assets.',
    'contact_sheet': PP.rel(sheet),
    'contact_sheet_tiles': ['front', 'right', 'back', 'three-quarter neutral', 'dusk + warm practical', 'wireframe LOD0', 'LOD1', 'LOD2', 'original overlay'],
    'validation': val,
    'review_status': 'COMPLETED (auto-validated)' if ok else 'NEEDS_REVIEW (validation issues)',
    'notes': list(getattr(A, 'NOTES', [])) + list(getattr(A, 'VARIANT_NOTES', {}).get(variant, [])),
    'unresolved_integration_steps': list(getattr(A, 'INTEGRATION', [])) + ['Codex: verify hinge positions and export orientation (+Y up, -Z front) on import.'],
    'pending_unity_checklist': ['Import FBX, confirm +Y up and -Z presentation face', 'Remap material slots in listed order on existing renderer',
                                'Confirm colliders untouched', 'Check LODGroup thresholds with POI shell/detail', 'Lightmap UV1 import (Generate Lightmap UVs off)'],
    'build_seconds': round(time.time() - t0, 1),
}
rp = os.path.join(PP.AP, 'Reports', AID, f'{variant}.json')
os.makedirs(os.path.dirname(rp), exist_ok=True)
json.dump(report, open(rp, 'w', encoding='utf-8'), indent=1)
PP.update_status(AID, variant, status='COMPLETED' if ok else 'NEEDS_REVIEW', source=PP.rel(blend),
                 exports=[PP.rel(p) for p in exports], textures=sorted(set(PP.rel(v) for v in tex.values())),
                 previews=[PP.rel(sheet)], triangles=tris,
                 validation={'auto_checks_pass': ok, 'report': PP.rel(rp)},
                 notes=report['notes'][:3])
print('DONE', VID, tris, 'ok' if ok else 'CHECK', round(time.time() - t0, 1), 's')
