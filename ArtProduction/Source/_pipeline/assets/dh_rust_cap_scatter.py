# DH_RUST_CAP_SCATTER | RustCapScatter non-loot forest cap trio -> Cover6 (distinct from the bolete pickup).
import math, random
from mathutils import Matrix
import dh_materials as DM
import dh_geo as G
from cover_common import *

ASSET_ID = 'DH_RUST_CAP_SCATTER'
NAME = 'RustCapScatter'
SEED = 411
FINISH_TO_SLOT = {'Cap': 'Meadow', 'Stem': 'Meadow', 'Mulch': 'Meadow'}
CAPS = {'LOD0': 72, 'LOD1': 36, 'LOD2': 12}
C, E = (0.06673856, 0.0700589, -0.069333114), (0.19421722, 0.11108385, 0.19088927)
DIM_WITHIN = False
TARGET_BOUNDS_UNITY = (tuple(c - e for c, e in zip(C, E)), tuple(c + e for c, e in zip(C, E)))
SPEC_DIMS_UNITY = [2 * e for e in E]
ORIGINAL_GLB = None
OVERLAY_BOX = (2 * E[0], 2 * E[2], 2 * E[1])
COLLIDERS = []
ANCHORS = {}
NOTES = ['Three small umber conical caps tucked low (slim stems, no bun shape) so they never read as the edible bolete. Alpha 0 (rigid).']


def materials():
    return {'Cap': DM.fungus('SRC_Cap', '#6a3a1c', '#8a4a24', rough=(0.35, 0.6)), 'Stem': DM.fungus('SRC_Stem', '#b8a07a', '#8a7050'),
            'Mulch': DM.stone('SRC_Mulch', base='#3a2a1e')}


def build(lod):
    spec = [(0.0, 0.0, 0.16, 0.05), (0.12, -0.09, 0.11, 0.04), (-0.1, -0.12, 0.08, 0.035)]
    n = {0: 3, 1: 2, 2: 1}[lod]
    seg = {0: 6, 1: 4, 2: 4}[lod]
    for k, (x, y, h, cr) in enumerate(spec[:n]):
        m = G.T(x, y, -0.04) @ Matrix.Rotation(0.15 * (k - 1), 4, 'Y')
        if lod < 2:
            G.lathe(f'Stem_{k}', [(cr * 0.18, 0.0), (cr * 0.15, h)], seg, m, 'Stem')
        G.lathe(f'Cap_{k}', [(0.0, h - 0.005), (cr, h - 0.01), (0.0, h + cr * 0.9)] if lod < 2 else
                [(cr, h - 0.01), (0.0, h + cr * 0.9)], seg, m, 'Cap')


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: (0.18, 0.08, 0.035) if co.z > 0.06 else (0.3, 0.24, 0.16), lambda co, mn: 0.0)
