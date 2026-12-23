# DH_SEDGE | Sedge peat tussock (NEW cover patch). Target 0.68 x 0.38 x 0.66 (Unity). Dense folded blades over
# radially flattened old straw. V01 green tussock, V02 mostly straw.
import math, random
from mathutils import Matrix, Vector
import dh_materials as DM
import dh_geo as G
import veg_common as V
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_SEDGE'
NAME = 'Sedge'
SEED = 431
PIVOT = 'footprint'
FINISH_TO_SLOT = {'Blade': 'Meadow', 'Straw': 'Meadow'}
CAPS = {'LOD0': 98, 'LOD1': 42, 'LOD2': 14}
SPEC_DIMS_UNITY = [0.68, 0.38, 0.66]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.68, 0.66, 0.38)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Straw skirt lies flat (alpha 0); upright folded blades ramp to 1.']
VARIANT_NOTES = {'V01': ['Green tussock.'], 'V02': ['Mostly old straw, few new blades.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Blade': DM.leafmat('SRC_Blade', '#4a5a2a', '#6a6a34'),
            'Straw': DM.leafmat('SRC_Straw', '#9a8050', '#b09a64', back='#6a5434')}


def build(lod):
    r = random.Random(37 + int(VAR[1:]))
    nb, ns, segs = {0: (10, 6, 3), 1: (5, 3, 2), 2: (2, 2, 2)}[lod]
    if VAR == 'V02':
        nb, ns = max(1, nb // 3), ns + nb // 2
    CB.tuft(r, nb, 0.06, 0.28, 0.38, 0.02, 0.03, segs, 0.6, 0.0, 'Blade', fold=0.3)
    for k in range(ns):
        a = 2 * math.pi * k / ns + r.uniform(-0.2, 0.2)
        V.blade(f'Straw_{k}', (0.03 * math.cos(a), 0.03 * math.sin(a), 0.02), (math.cos(a), math.sin(a), 0), 0.08, 0.035, 'Straw',
                bend=3.5, segs=2, both=False)


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: DRY if co.z < 0.06 else lerp3(DRY, GREEN, max(0.0, min(1.0, (co.z - 0.05) / 0.15))),
                    lambda co, mn: 0.0 if co.z < 0.06 else max(0.0, min(1.0, (co.z - 0.06) / 0.32)) ** 1.3)
