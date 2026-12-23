# DH_GRASS_ARCH | GrassArch path-shoulder sweep -> Cover1. Matches the original AABB (offset + size), roots below Y 0.
import math, random
import dh_materials as DM
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_GRASS_ARCH'
NAME = 'GrassArch'
SEED = 403
FINISH_TO_SLOT = {'Blade': 'Meadow', 'Split': 'Meadow'}
CAPS = {'LOD0': 84, 'LOD1': 42, 'LOD2': 14}
C, E = (0.020438433, 0.22960114, -0.0026053786), (0.47189122, 0.27160114, 0.34149545)
DIM_WITHIN = False
TARGET_BOUNDS_UNITY = (tuple(c - e for c, e in zip(C, E)), tuple(c + e for c, e in zip(C, E)))
SPEC_DIMS_UNITY = [2 * e for e in E]
ORIGINAL_GLB = None
OVERLAY_BOX = (2 * E[0], 2 * E[2], 2 * E[1])
COLLIDERS = []
ANCHORS = {}
NOTES = ['Sweeping bent blades arching one way (path shoulder), dew streaks as lighter value bands in the pigment.']


def materials():
    return {'Blade': DM.leafmat('SRC_Blade', '#4a6a2a', '#6a7a34'), 'Split': DM.leafmat('SRC_Split', '#5a6a2a', '#8a8a44')}


def build(lod):
    r = random.Random(11)
    n, segs = {0: (16, 3), 1: (8, 3), 2: (4, 2)}[lod]
    CB.tuft(r, n, 0.2, 0.34, 0.55, 0.03, 0.045, segs, 0.6, -0.042, 'Blade', lean=0.8)


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(lerp3(SOIL, GREEN, max(0.0, min(1.0, (co.z + 0.04) / 0.15))), (0.14, 0.2, 0.1), 0.35 * (0.5 + 0.5 * math.sin(co.x * 40))),
                    height_alpha(0.0, 0.5))
