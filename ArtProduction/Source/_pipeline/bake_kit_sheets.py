# Bakes the shared modular-kit surface library: tiling timber trim sheets + 2D tiling sheets.
# blender -b --factory-startup --python bake_kit_sheets.py [-- SheetName ...]
# Texel density: 2048 px per 3.0 m (683 px/m) on every sheet, so the 3 m module grid repeats in phase.
import sys, os, math
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy, bmesh
import numpy as np
import dh_materials as DM, dh_pipe as PP

PERIOD = 3.0
N = 2048
EXT = int(round(N * 3.5 / 3.0))     # baked width incl. 0.5 m cross-fade overlap
XF = EXT - N
OUT = os.path.join(PP.AP, 'Textures', 'KIT_Shared')
os.makedirs(OUT, exist_ok=True)

WOOD = {
    'Heartwood': dict(light='#8a6a4c', dark='#4a3626', weather='#7b7a74', ring=8.0),
    'Oak': dict(light='#a17d54', dark='#5e4532', weather='#8a8880', ring=11.0),
    'ShadowWood': dict(light='#4f3d31', dark='#221a15', weather='#5b5d5c', ring=7.0, rough=(0.66, 0.86)),
}
TILE = ['Granite', 'Iron', 'Oxide', 'Glazing', 'Brass', 'GlazingAmber']
# band name -> (v0, v1) in 0..1 of the final sheet; must match dh_pipe.TRIM_BANDS
BANDS = PP.TRIM_BANDS


def quad(bm, uv_layer, lp_layer, rect_px, corners3d, lpos4, mat_index, W, H):
    (x0, y0, x1, y1) = rect_px
    quad.n = getattr(quad, 'n', 0) + 1
    corners3d = [(c[0], c[1] + 3.0 * quad.n, c[2]) for c in corners3d]   # keep bands apart for AO rays
    uvs = [(x0 / W, y0 / H), (x1 / W, y0 / H), (x1 / W, y1 / H), (x0 / W, y1 / H)]
    vs = [bm.verts.new(c) for c in corners3d]
    for v, l in zip(vs, lpos4):
        v[lp_layer] = l
    f = bm.faces.new(vs)
    f.material_index = mat_index
    for loop, uv in zip(f.loops, uvs):
        loop[uv_layer].uv = uv
    return f


def build_plane(name, quads, mats, W, H):
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new('UV0')
    lpl = bm.verts.layers.float_vector.new('lpos')
    sdl = bm.verts.layers.float.new('seed')
    for q in quads:
        quad(bm, uvl, lpl, *q, W=W, H=H)
    for v in bm.verts:
        v[sdl] = 0.37
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    for m in mats:
        me.materials.append(m)
    return o


def bake_plane(o, W, H, emission=False):
    sc = bpy.context.scene
    PP.activate(o)
    mats = [s.material for s in o.material_slots]
    res = {}

    def img(nm, data):
        old = bpy.data.images.get(nm)
        if old:
            bpy.data.images.remove(old)
        im = bpy.data.images.new(nm, W, H, alpha=True, float_buffer=data)
        im.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
        return im
    for chan, data in (('R_BASE', False), ('R_ROUGH', True), ('R_METAL', True)) + ((('R_EMIT', False),) if emission else ()):
        im = img('K_' + chan, data)
        PP._bake_target(mats, im)
        sv = PP._emit_rewire(mats, chan)
        sc.cycles.samples = 16
        bpy.ops.object.bake(type='EMIT', margin=0, use_clear=True)
        PP._restore(sv)
        res[chan] = PP._px(im).copy()
    im = img('K_N', True)
    PP._bake_target(mats, im)
    sc.cycles.samples = 4
    bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', margin=0, use_clear=True)
    res['N'] = PP._px(im).copy()
    return res


def xfade_u(a, rows=None):
    """Make columns periodic over N using the XF overlap. rows: slice of rows to treat (None = all)."""
    out = a[:, :N].copy()
    t = (np.arange(XF, dtype=np.float32) / XF)[None, :, None]
    sl = slice(None) if rows is None else rows
    out[sl, :XF] = a[sl, N:N + XF] * (1 - t) + a[sl, :XF] * t
    return out


def xfade_v(a):
    out = a[:N].copy()
    t = (np.arange(XF, dtype=np.float32) / XF)[:, None, None]
    out[:XF] = a[N:N + XF] * (1 - t) + a[:XF] * t
    return out


def fix_normal(n):
    v = n[..., :3] * 2 - 1
    v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-6)
    n[..., :3] = v * 0.5 + 0.5
    n[..., 3] = 1
    return n


def save_set(sheet, res):
    b = res['R_BASE']
    r = res['R_ROUGH'][..., 0]
    m = res['R_METAL'][..., 0]
    h, w = b.shape[:2]
    paths = {}
    def sv(arr, key, data):
        p = os.path.join(OUT, f'{sheet}_{key}.png')
        PP._save_png(arr, p, f'S_{sheet}_{key}', data)
        paths[key] = p
    bb = b.copy(); bb[..., 3] = 1
    # base colour was baked into an sRGB image: pixels are scene-linear floats -> save via sRGB image
    sv(bb, 'BaseColor', False)
    ms = np.zeros((h, w, 4), np.float32); ms[..., 0] = m; ms[..., 1] = m; ms[..., 2] = m; ms[..., 3] = 1 - r
    sv(ms, 'MetallicSmoothness', True)
    rr = np.ones((h, w, 4), np.float32); rr[..., 0] = rr[..., 1] = rr[..., 2] = r
    sv(rr, 'Roughness_master', True)
    mm = np.ones((h, w, 4), np.float32); mm[..., 0] = mm[..., 1] = mm[..., 2] = m
    sv(mm, 'Metallic_master', True)
    oc = np.ones((h, w, 4), np.float32)
    sv(oc, 'Occlusion', True)
    sv(fix_normal(res['N']), 'Normal', True)
    if 'R_EMIT' in res:
        e = res['R_EMIT'].copy(); e[..., 3] = 1
        sv(e, 'Emission', False)
    return paths


def wood_sheet(sheet):
    p = WOOD[sheet]
    kw = dict(rough=p.get('rough', (0.62, 0.82)))
    mats = [DM.wood(f'SRC_{sheet}', p['light'], p['dark'], p['weather'], p['ring'], **kw),
            DM.iron(f'SRC_{sheet}_Iron'),
            DM.wood(f'SRC_{sheet}_Moss', p['light'], p['dark'], p['weather'], p['ring'], moss=0.45, **kw)]
    W, H = EXT, N
    um = PERIOD * EXT / N          # metres across baked width
    q = []
    def band(name):
        v0, v1 = BANDS[name]
        return v0 * H, v1 * H, (v1 - v0) * PERIOD
    # long grain (clean): flat-sawn arches around off-centre pith
    y0, y1, hm = band('long')
    q.append(((0, y0, W, y1), [(0, 0, 1.0), (um, 0, 1.0), (um, 0, 1.0 + hm), (0, 0, 1.0 + hm)],
              [(0, -0.75, 0.35), (um, -0.75, 0.35), (um, 0.75, 0.35), (0, 0.75, 0.35)], 0))
    # damp / splash long grain: bottom of the band sits at ground level
    y0, y1, hm = band('damp')
    q.append(((0, y0, W, y1), [(0, 0, 0.0), (um, 0, 0.0), (um, 0, 0.6), (0, 0, 0.6)],
              [(0, 1.3, 0.5), (um, 1.3, 0.5), (um, 1.3 + hm, 0.5), (0, 1.3 + hm, 0.5)], 0))
    # end grain cells: 8 x 0.375 m, varied pith
    y0, y1, hm = band('end')
    cw = N / 8.0
    import random
    rg = random.Random(5)
    for k in range(9):
        oy, oz = rg.uniform(-0.3, 0.3), rg.uniform(-0.3, 0.3)
        x0, x1 = k * cw, min(W, (k + 1) * cw)
        cm = (x1 - x0) / cw * hm
        q.append(((x0, y0, x1, y1), [(k, 0, 1.0), (k + cm, 0, 1.0), (k + cm, 0, 1.0 + hm), (k, 0, 1.0 + hm)],
                  [(0.3, oy - 0.19, oz - 0.19), (0.3, oy - 0.19 + cm, oz - 0.19), (0.3, oy - 0.19 + cm, oz + 0.19),
                   (0.3, oy - 0.19, oz + 0.19)], 0))
    # iron strap band
    y0, y1, hm = band('iron')
    q.append(((0, y0, W, y1), [(0, 0, 1.0), (um, 0, 1.0), (um, 0, 1.0 + hm), (0, 0, 1.0 + hm)],
              [(0, 0, 0)] * 4, 1))
    # moss covered long grain
    y0, y1, hm = band('moss')
    q.append(((0, y0, W, y1), [(0, 0, 1.0), (um, 0, 1.0), (um, 0, 1.0 + hm), (0, 0, 1.0 + hm)],
              [(0, 2.0, 0.4), (um, 2.0, 0.4), (um, 2.0 + hm, 0.4), (0, 2.0 + hm, 0.4)], 2))
    o = build_plane('KIT_' + sheet, q, mats, W, H)
    res = bake_plane(o, W, H)
    ey0, ey1 = int(BANDS['end'][0] * H), int(BANDS['end'][1] * H)
    for k in res:
        a = res[k]
        endpart = a[ey0:ey1, :N].copy()
        a = xfade_u(a)
        a[ey0:ey1] = endpart
        res[k] = a
    bpy.data.objects.remove(o, do_unlink=True)
    return save_set(sheet, res)


def tile_sheet(sheet):
    if sheet == 'Granite':
        mat = DM.stone('SRC_Granite')
    elif sheet == 'Iron':
        mat = DM.iron('SRC_IronTile')
    elif sheet == 'Oxide':
        mat = DM.paint('SRC_OxideTile', '#7a3a24', chip_to='#4f585a', chip_amt=1.6, rough=(0.55, 0.85))
    elif sheet == 'GlazingAmber':
        mat = DM.glass('SRC_GlazingAmberTile', '#5a3610', '#FF8A24')
    elif sheet == 'Brass':
        mat = DM.brass('SRC_BrassTile')
    else:
        mat = DM.glass('SRC_GlazingTile', '#22302f')
    W = H = EXT
    um = PERIOD * EXT / N
    q = [((0, 0, W, H), [(0, 0, 1.0), (um, 0, 1.0), (um, 0, 1.0 + um), (0, 0, 1.0 + um)],
          [(0, 0, 0), (um, 0, 0), (um, um, 0), (0, um, 0)], 0)]
    o = build_plane('KIT_' + sheet, q, [mat], W, H)
    res = bake_plane(o, W, H, emission=(sheet == 'GlazingAmber'))
    for k in res:
        res[k] = xfade_v(xfade_u(res[k]))
    bpy.data.objects.remove(o, do_unlink=True)
    return save_set(sheet, res)


if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    PP.clear_scene()
    PP.setup_cycles()
    todo = argv or (list(WOOD) + TILE)
    for s in todo:
        print('SHEET', s, wood_sheet(s) if s in WOOD else tile_sheet(s))
