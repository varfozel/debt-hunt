# DH_FERN_FINE | FernFine wood fern -> Cover3. Long arcing rachises with fine tapering paired pinnae. Original AABB kept.
import math, random
import dh_materials as DM
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_FERN_FINE'
NAME = 'FernFine'
SEED = 407
FINISH_TO_SLOT = {'Frond': 'Meadow', 'Pinna': 'Meadow'}
CAPS = {'LOD0': 380, 'LOD1': 190, 'LOD2': 63}
C, E = (0.052340195, 0.2700806, 0.018034935), (0.52886355, 0.2976977, 0.65106285)
DIM_WITHIN = False
TARGET_BOUNDS_UNITY = (tuple(c - e for c, e in zip(C, E)), tuple(c + e for c, e in zip(C, E)))
SPEC_DIMS_UNITY = [2 * e for e in E]
ORIGINAL_GLB = None
OVERLAY_BOX = (2 * E[0], 2 * E[2], 2 * E[1])
COLLIDERS = []
ANCHORS = {}
NOTES = ['Seven fronds arch from a crown just below ground; pinnae are single triangles (two-sided shader), tips ramp to alpha 1.']


def materials():
    return {'Frond': DM.leafmat('SRC_Frond', '#3a5a22', '#4a6a2a'), 'Pinna': DM.leafmat('SRC_Pinna', '#4a6e2a', '#6a7e34')}


def build(lod):
    r = random.Random(13)
    nf, pairs, segs = {0: (7, 14, 6), 1: (5, 9, 4), 2: (3, 4, 3)}[lod]
    for k in range(nf):
        az = 2 * math.pi * k / nf + r.uniform(-0.3, 0.3)
        CB.frond(f'F{k}', r, (0.0, 0.0, -0.025), az, r.uniform(0.68, 0.8), 0.18, pairs, math.radians(r.uniform(66, 76)), 0.25,
                 'Frond', 'Pinna', rachis_w=0.01, segs=segs, pinna_segs=0)


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, GREEN, max(0.0, min(1.0, (co.z + 0.03) / 0.12))),
                    lambda co, mn: max(0.0, min(1.0, math.hypot(co.x, co.y) / 0.55)) ** 1.5)
