# DH_DRY_GRASS | DryGrass clearing fringe -> Cover2. Matches the original AABB (offset + size), roots below Y 0.
import math, random
import dh_materials as DM
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_DRY_GRASS'
NAME = 'DryGrass'
SEED = 405
FINISH_TO_SLOT = {'Blade': 'Meadow', 'Split': 'Meadow'}
CAPS = {'LOD0': 84, 'LOD1': 42, 'LOD2': 14}
C, E = (-0.031350464, 0.19873607, 0.052518025), (0.39216748, 0.24073607, 0.46012557)
DIM_WITHIN = False
TARGET_BOUNDS_UNITY = (tuple(c - e for c, e in zip(C, E)), tuple(c + e for c, e in zip(C, E)))
SPEC_DIMS_UNITY = [2 * e for e in E]
ORIGINAL_GLB = None
OVERLAY_BOX = (2 * E[0], 2 * E[2], 2 * E[1])
COLLIDERS = []
ANCHORS = {}
NOTES = ['Ochre collapsed stems with darker seed heads (seed heads as small folded tips).']


def materials():
    return {'Blade': DM.leafmat('SRC_Blade', '#8a6a3a', '#a08048', back='#5a4428', spec_edge='#b89a60'),
            'Split': DM.leafmat('SRC_Split', '#4a3420', '#5a4028', back='#3a2818')}


def build(lod):
    r = random.Random(11)
    n, segs = {0: (16, 3), 1: (8, 3), 2: (4, 2)}[lod]
    CB.tuft(r, n, 0.3, 0.28, 0.44, 0.012, 0.022, segs, 0.7, -0.042, 'Blade')


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, DRY, max(0.0, min(1.0, (co.z + 0.04) / 0.12))) if co.z < 0.36 else lerp3(DRY, SOIL, 0.5),
                    height_alpha(0.0, 0.46))
