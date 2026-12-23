# DH_CABIN_JOINERY | CabinJoinery reusable chamfered timber. Example crossbeam 7.4 x 0.23 x 0.24 (Unity), unit-box
# centre pivot. Long grain follows the longest dimension. Delivers the unit adapter plus world-scale meshes for every
# existing size (Exports/DH_CABIN_JOINERY/Sizes) so trim UVs stay at 683 px/m instead of stretching per instance.
import math, os
from mathutils import Matrix
import dh_geo as G
import kit_common as K
from base_common import *

ASSET_ID = 'DH_CABIN_JOINERY'
NAME = 'CabinJoinery'
SEED = 167
SPLASH = False
SLOTS = ['Oak', 'ShadowWood']
FINISH_TO_SLOT = {'Oak': 'Oak', 'ShadowWood': 'ShadowWood'}
CAPS = {'LOD0': 108, 'LOD1': 48, 'LOD2': 12}
SPEC_DIMS_UNITY = [7.4, 0.23, 0.24]
OVERLAY_BOX = (7.4, 0.24, 0.23)
COLLIDERS = []
ANCHORS = {'EndA': ((-3.7, 0, 0), 'end flush'), 'EndB': ((3.7, 0, 0), 'end flush')}
SIZES = [([0.103, 0.524, 0.243], 10), ([0.056, 0.85, 0.07], 8), ([0.86, 0.122, 0.136], 10), ([7.4, 0.23, 0.24], 1),
         ([2.54, 0.34, 0.135], 2), ([0.053, 0.84, 0.053], 8), ([0.229, 0.215, 5.79], 2), ([3.6, 0.24, 0.11], 1),
         ([4.3, 0.17, 0.16], 4), ([0.211, 3.41, 0.244], 2), ([3.55, 0.119, 0.175], 9), ([0.177, 0.278, 5.91], 2),
         ([0.14, 2.4, 0.22], 2), ([0.2, 0.35, 0.2], 2), ([0.16, 2.68, 0.16], 2), ([0.026, 0.586, 0.026], 1),
         ([0.115, 0.107, 1.203], 2), ([0.161, 0.202, 6.97], 2), ([7.02, 0.325, 0.184], 1), ([3.89, 0.13, 1.84], 1),
         ([3.48, 0.083, 0.344], 1), ([0.31, 0.095, 7.095], 1), ([0.87, 0.105, 0.12], 2), ([0.2, 3.4, 0.23], 2),
         ([6.785, 0.165, 0.171], 1), ([3.66, 0.17, 0.2], 1), ([2.13, 0.14, 0.22], 1)]
NOTES = ['Unit adapter UVs stretch under non-uniform instance scale (trim mapping mismatch reported); use the per-size '
         'meshes in Exports/DH_CABIN_JOINERY/Sizes (world-scale trim UV, same slots) for exact texel density.']


def materials():
    return K.wood_mats('Oak', 'ShadowWood')


def timber(prefix, sx, sy, sz, lod, split=True):
    """Chamfered timber centred at origin, model dims (sx, sy, sz); grain along the longest axis."""
    dims = (sx, sy, sz)
    g = 'xyz'[max(range(3), key=lambda i: dims[i])]
    ch = min(0.012, 0.18 * min(dims))
    if lod == 2 or min(dims) < 0.03:
        G.box(prefix, dims, (0, 0, 0), 'Oak', g)
        return
    o = G.box(prefix, dims, (0, 0, 0), 'Oak', g, bevel=ch, segs=1, sel=g)
    if split and lod == 0 and max(dims) > 0.5:
        # split end: open a shallow check on one end face by pulling two verts inward along the grain
        gi = 'xyz'.index(g)
        end = max(v.co[gi] for v in o.data.vertices)
        cands = [v for v in o.data.vertices if abs(v.co[gi] - end) < 1e-6]
        cands.sort(key=lambda v: v.co[(gi + 1) % 3])
        if cands:
            cands[0].co[gi] -= min(0.04, 0.1 * max(dims))
    if lod == 0 and max(dims) > 0.4:
        # corner pegs near both ends on the front face
        gi = 'xyz'.index(g)
        for s in (-1, 1):
            p = [0.0, 0.0, 0.0]
            p[gi] = s * (max(dims) / 2 - min(0.12, max(dims) * 0.1))
            if g == 'y':
                continue
            p[1] = -sy / 2 - 0.002
            G.cyl(f'{prefix}_Peg{s}', min(0.014, min(dims) * 0.2), 0.004, 6, G.T(*p) @ G.RX90, 'ShadowWood',
                  caps=(False, True), grain='y')


def build(lod):
    timber('Beam', 7.4, 0.24, 0.23, lod)


def extra_exports(PP, G_, src, game, edir, vid):
    import bpy
    out = []
    sdir = os.path.join(edir, 'Sizes')
    os.makedirs(sdir, exist_ok=True)
    for i, (u, cnt) in enumerate(SIZES):
        mx, my, mz = u[0], u[2], u[1]          # Unity (x, y, z) -> model (x, z->y, y->z)
        col = G_.begin(f'SIZE_{i}', SEED + i)
        timber('Beam', mx, my, mz, 0)
        o = PP.join_parts(col, f'CabinJoinery_{i:02d}', src)
        PP.trim_uv(o, FINISH_TO_SLOT)
        PP.uv_unwrap(o, 'UV1', margin=0.01, angle=66)
        o.data.uv_layers.active = o.data.uv_layers['UV0']
        PP.assign_slots(o, SLOTS, FINISH_TO_SLOT, game)
        tag = f'{u[0]:.3f}x{u[1]:.3f}x{u[2]:.3f}'
        p = os.path.join(sdir, f'{vid}_Size{i:02d}_{tag}.fbx')
        PP.export_fbx(o, p, f'CabinJoinery_{tag}')
        out.append(p)
        bpy.data.objects.remove(o, do_unlink=True)
    return out
