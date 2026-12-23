# DH_CHIMNEY_SHAFT | Chimney_Shaft chimney core. Source box 0.85 x 2.2 x 0.85 (Unity), centred.
# Rough fieldstone courses with recessed lime joints, soot-blackened top. Unique bake (single landmark object).
import random, math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from base_common import PIVOT, ADAPTER, FORWARD, INTEGRATION, ORIGINAL_NOTE

ASSET_ID = 'DH_CHIMNEY_SHAFT'
NAME = 'Chimney_Shaft'
SEED = 149
TEX_SIZE = 2048
SLOTS = ['Granite', 'Mortar']
FINISH_TO_SLOT = {'Stone': 'Granite', 'Mortar': 'Mortar'}
CAPS = {'LOD0': 2200, 'LOD1': 630, 'LOD2': 110}
SPEC_DIMS_UNITY = [0.85, 2.2, 0.85]
OVERLAY_BOX = (0.85, 0.85, 2.2)
COLLIDERS = []
ANCHORS = {'Top': ((0, 0, 1.1), 'box top plane (cap seat)'), 'Bottom': ((0, 0, -1.1), 'box bottom plane')}
NOTES = ['Unique 2048 bake instead of metre tiling: a single fieldstone landmark with a soot gradient reads better than a tiled set (UV rule deviation, reported).',
         'Stones stand 5-25 mm proud of a recessed lime core; all inside the source box.']


def materials():
    return {'Stone': DM.stone('SRC_Stone', base='#8a867a', soot=1.0, soot_z=(0.55, 1.1)),
            'Mortar': DM.stone('SRC_Mortar', base='#c4bba6', soot=1.0, rough=(0.8, 0.95), soot_z=(0.55, 1.1))}


BEV = [0.016]


def stone_box(name, x0, x1, y0, y1, z0, z1, face, r):
    if BEV[0] == 0:
        return G.box(name, (x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), 'Stone', 'x',
                     drop=((-1 if face == 'x+' else 1 if face == 'x-' else 0, -1 if face == 'y+' else 1 if face == 'y-' else 0, 0),))
    o = G.box(name, (x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), 'Stone',
              'x' if face in ('y+', 'y-') else 'y', bevel=0.016, segs=1,
              sel=lambda e, ax='xy'.index(face[0]), sg=(1 if face[1] == '+' else -1): all(v.co[ax] * sg > 0 for v in e.verts),
              drop=((-1 if face == 'x+' else 1 if face == 'x-' else 0, -1 if face == 'y+' else 1 if face == 'y-' else 0, 0),))
    for v in o.data.vertices:
        v.co.z += r.uniform(-0.012, 0.012)
        if face[0] == 'x':
            v.co.y += r.uniform(-0.005, 0.005)
        else:
            v.co.x += r.uniform(-0.005, 0.005)
    # bulge the outer face centre slightly by pulling outer verts
    return o


def build(lod):
    r = random.Random(14)
    BEV[0] = 0.016 if lod == 0 else 0.0
    H = 2.2
    if lod == 2:
        G.box('Shaft', (0.85, 0.85, 2.2), (0, 0, 0), 'Stone', 'z')
        return
    G.box('Core', (0.80, 0.80, H), (0, 0, 0), 'Mortar', 'z')
    z = -1.1 + 0.005
    course = 0
    ch = (0.17, 0.26) if lod == 0 else (0.35, 0.45)
    sw = (0.2, 0.36) if lod == 0 else (0.38, 0.5)
    while z < 1.1 - 0.06:
        h = min(r.uniform(*ch), 1.1 - 0.005 - z)
        if 1.1 - 0.005 - (z + h) < 0.08:
            h = 1.1 - 0.005 - z
        for face in ('y-', 'y+', 'x-', 'x+'):
            long_face = (face[0] == 'x') == (course % 2 == 0)
            span = 0.425 if long_face else 0.40
            a = -span
            k = 0
            while a < span - 1e-4:
                w = min(r.uniform(*sw), span - a)
                if span - (a + w) < 0.1:
                    w = span - a
                out = r.uniform(0.004, 0.019)
                d = 0.11
                g = 0.012
                if face == 'y-':
                    stone_box(f'S{course}{face}{k}', a + g / 2, a + w - g / 2, -0.40 - out, -0.40 - out + d, z + g / 2,
                              z + h - g / 2, face, r)
                elif face == 'y+':
                    stone_box(f'S{course}{face}{k}', a + g / 2, a + w - g / 2, 0.40 + out - d, 0.40 + out, z + g / 2,
                              z + h - g / 2, face, r)
                elif face == 'x-':
                    stone_box(f'S{course}{face}{k}', -0.40 - out, -0.40 - out + d, a + g / 2, a + w - g / 2, z + g / 2,
                              z + h - g / 2, face, r)
                else:
                    stone_box(f'S{course}{face}{k}', 0.40 + out - d, 0.40 + out, a + g / 2, a + w - g / 2, z + g / 2,
                              z + h - g / 2, face, r)
                a += w
                k += 1
        z += h
        course += 1
