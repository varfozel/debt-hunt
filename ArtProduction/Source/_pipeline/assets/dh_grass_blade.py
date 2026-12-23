# DH_GRASS_BLADE | GrassBlade shaded meadow tuft -> Cover0. Matches the original AABB (offset + size), roots below Y 0.
import math, random
import dh_materials as DM
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_GRASS_BLADE'
NAME = 'GrassBlade'
SEED = 401
FINISH_TO_SLOT = {'Blade': 'Meadow', 'Split': 'Meadow'}
CAPS = {'LOD0': 84, 'LOD1': 42, 'LOD2': 14}
C, E = (-0.021490723, 0.2111765, -0.0072663724), (0.39560717, 0.2531765, 0.43558568)
DIM_WITHIN = False
TARGET_BOUNDS_UNITY = (tuple(c - e for c, e in zip(C, E)), tuple(c + e for c, e in zip(C, E)))
SPEC_DIMS_UNITY = [2 * e for e in E]
ORIGINAL_GLB = None
OVERLAY_BOX = (2 * E[0], 2 * E[2], 2 * E[1])
COLLIDERS = []
ANCHORS = {}
NOTES = ['Green narrow tuft with split spear tips; soil-dark roots embedded to Y -0.042 like the original Cover0.']


def materials():
    return {'Blade': DM.leafmat('SRC_Blade', '#4a6a2a', '#6a7a34'), 'Split': DM.leafmat('SRC_Split', '#5a6a2a', '#8a8a44')}


def build(lod):
    r = random.Random(11)
    n, segs = {0: (16, 3), 1: (8, 3), 2: (4, 2)}[lod]
    CB.tuft(r, n, 0.3, 0.30, 0.46, 0.025, 0.04, segs, 0.45, -0.042, 'Blade')


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, GREEN, max(0.0, min(1.0, (co.z + 0.04) / 0.15))),
                    height_alpha(0.0, 0.46))
