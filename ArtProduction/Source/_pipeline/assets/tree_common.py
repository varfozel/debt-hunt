# Tree builders (birch family): tapered trunk/branch tubes, card crowns, tier names, cutout leaf atlas wiring.
import math, os, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import veg_common as V
import dh_pipe as PP


def birch_bark(name='SRC_BirchBark', young=False):
    """Silver birch: chalk-white with dark horizontal lenticels / scars (bands across the grain), darker base."""
    if young:
        return DM.wood(name, '#9a5a3a', '#5a3020', '#b8a898', 60.0, rough=(0.35, 0.6), weather_amt=0.3)
    mat = DM._mat(name)
    b = DM.NB(mat)
    lp = b.attr('lpos').outputs['Vector']
    p = b.objpos()
    sep = b.sep(lp)
    # horizontal dark lenticel scars: thin stretched noise bands across the trunk axis (lpos.x = along trunk)
    band = b.noise(b.vm('MULTIPLY', lp, (18.0, 0.8, 0.8)), 1.0, 3.0, 0.6)
    scars = b.mr(band, 0.62, 0.72)
    blotch = b.noise(b.vm('MULTIPLY', lp, (2.0, 3.0, 3.0)), 1.0, 4.0, 0.6)
    col = b.mix(b.m('MULTIPLY', blotch, 0.3), DM.srgb('#e4e0d4'), DM.srgb('#bdb8aa'))
    col = b.mix(scars, col, DM.srgb('#2a2622'))
    op = b.sep(p)
    base = b.mr(op[2], 0.0, 1.4, 1.0, 0.0)
    rough_bark = b.m('MULTIPLY', base, b.mr(blotch, 0.3, 0.7))
    col = b.mix(b.m('MULTIPLY', rough_bark, 0.9), col, DM.srgb('#3a3430'))
    r = b.m('ADD', 0.55, b.m('MULTIPLY', rough_bark, 0.35))
    h = b.m('ADD', b.m('MULTIPLY', scars, -0.6), b.m('MULTIPLY', rough_bark, 0.8))
    DM.finish_out(b, col, r, 0.0, h, 0.35, 0.002)
    return mat


def limb(name, pts, r0, r1, segs, fin='Bark'):
    n = len(pts)
    G.tube(name, pts, [r0 + (r1 - r0) * i / (n - 1) for i in range(n)], segs, finish=fin, caps=True)


def bent_path(p0, d, length, n, up_bias=0.0, droop=0.0, wobble=0.0, r=None):
    pts = [Vector(p0)]
    d = Vector(d).normalized()
    for k in range(1, n):
        t = k / (n - 1)
        dd = (d + Vector((0, 0, up_bias * (1 - t) - droop * t))).normalized()
        step = dd * (length / (n - 1))
        if r and wobble:
            step += Vector((r.uniform(-1, 1), r.uniform(-1, 1), 0)) * wobble
        pts.append(pts[-1] + step)
    return pts


def leaf_maps(asset_id, **kw):
    pref = os.path.join(PP.AP, 'Textures', asset_id, f'{asset_id}_Cards_')
    return V.leaf_atlas(pref, **kw)


def wire_cards(objs, game, tex, asset_id, slot='Leaves', **kw):
    maps = leaf_maps(asset_id, **kw)
    for o in objs.values():
        V.apply_card_uvs(o, (slot,))
        V.set_wind_colors(o, lambda co, mn: 1.0)
    V.cutout_material(game[slot], maps)
    for k, p in maps.items():
        tex[f'Cards_{k}'] = p
    return maps
