# DH_CHIMNEY_CAP | Chimney_Cap rain cap. Source box 1.04 x 0.16 x 1.04 (Unity), centred.
# Canted drip slab with flue opening, drip groove underneath, soot rim and an iron binding strap. Unique bake.
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
from base_common import PIVOT, ADAPTER, FORWARD, INTEGRATION, ORIGINAL_NOTE

ASSET_ID = 'DH_CHIMNEY_CAP'
NAME = 'Chimney_Cap'
SEED = 151
TEX_SIZE = 1024
SLOTS = ['Granite', 'Iron']
FINISH_TO_SLOT = {'Stone': 'Granite', 'Iron': 'Iron'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
SPEC_DIMS_UNITY = [1.04, 0.16, 1.04]
OVERLAY_BOX = (1.04, 1.04, 0.16)
COLLIDERS = []
ANCHORS = {'FlueCentre': ((0, 0, 0.08), 'flue opening centre, top plane')}
NOTES = ['Square section built as a 4-sided lathe rotated 45 deg; soot rim from the stone soot gradient. Unique bake.']
R2 = math.sqrt(2)
ROT = Matrix.Rotation(math.pi / 4, 4, 'Z')


def materials():
    return {'Stone': DM.stone('SRC_Stone', base='#8a867a', soot=1.2, soot_z=(-0.02, 0.09)), 'Iron': DM.iron('SRC_Iron')}


def ring(name, prof, fin, segs=4):
    # closed profile (r, z) around the axis, square section
    p = [(rr * R2, z) for rr, z in prof] + [(prof[0][0] * R2, prof[0][1])]
    o = G.lathe(name, p, segs, ROT, fin)
    return o


def build(lod):
    if lod == 2:
        ring('Cap', [(0.52, -0.08), (0.52, -0.03), (0.30, 0.08), (0.16, 0.08), (0.16, -0.08)], 'Stone')
        return
    if lod == 0:
        prof = [(0.52, -0.08), (0.52, -0.035), (0.505, -0.028), (0.30, 0.075), (0.29, 0.08), (0.17, 0.08),
                (0.16, 0.07), (0.16, -0.08), (0.44, -0.08), (0.44, -0.068), (0.46, -0.068), (0.46, -0.08)]
    else:
        prof = [(0.52, -0.08), (0.52, -0.03), (0.30, 0.08), (0.16, 0.08), (0.16, -0.08)]
    o = ring('Slab', prof, 'Stone')
    if lod == 0:
        r = random.Random(3)
        for v in o.data.vertices:
            if v.co.z > -0.07:
                v.co.x += r.uniform(-0.003, 0.003)
                v.co.y += r.uniform(-0.003, 0.003)
        ring('Strap', [(0.5205, -0.075), (0.5205, -0.045), (0.5195, -0.045), (0.5195, -0.075)], 'Iron') if False else None
        # iron binding strap around the drip edge (4 plates)
        for k in range(4):
            a = k * math.pi / 2
            m = Matrix.Rotation(a, 4, 'Z') @ G.T(0, -0.5205, -0.058)
            G.box(f'Strap_{k}', (1.04, 0.004, 0.03), (0, 0, 0), 'Iron', 'x', mat=m, drop=((0, 1, 0),))
