# DH_FERN_BROAD | FernBroad bracken -> Cover4. Wide asymmetric fronds, torn leaflet gaps, an unfurling crozier.
import math, random
import dh_materials as DM
import dh_geo as G
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_FERN_BROAD'
NAME = 'FernBroad'
SEED = 409
FINISH_TO_SLOT = {'Frond': 'Meadow', 'Pinna': 'Meadow', 'Crozier': 'Meadow'}
CAPS = {'LOD0': 560, 'LOD1': 280, 'LOD2': 93}
C, E = (0.008839786, 0.29130295, -0.06623766), (0.6122344, 0.3194355, 0.57331336)
DIM_WITHIN = False
TARGET_BOUNDS_UNITY = (tuple(c - e for c, e in zip(C, E)), tuple(c + e for c, e in zip(C, E)))
SPEC_DIMS_UNITY = [2 * e for e in E]
ORIGINAL_GLB = None
OVERLAY_BOX = (2 * E[0], 2 * E[2], 2 * E[1])
COLLIDERS = []
ANCHORS = {}
NOTES = ['Broad bracken pinnae with torn gaps (~15% missing), one unfurling crozier at the centre.']


def materials():
    return {'Frond': DM.leafmat('SRC_Frond', '#4a5a22', '#5a6a2a'), 'Pinna': DM.leafmat('SRC_Pinna', '#5a6e2a', '#7a7e34'),
            'Crozier': DM.leafmat('SRC_Crozier', '#6a6a30', '#8a7a40')}


def build(lod):
    r = random.Random(17)
    nf, pairs, segs, ps = {0: (7, 17, 6, 0), 1: (4, 8, 4, 0), 2: (3, 4, 3, 0)}[lod]
    for k in range(nf):
        az = 2 * math.pi * k / nf + r.uniform(-0.4, 0.4)
        CB.frond(f'F{k}', r, (0.0, 0.0, -0.03), az, r.uniform(0.68, 0.82), 0.28, pairs, math.radians(r.uniform(62, 74)), 0.25,
                 'Frond', 'Pinna', tear=0.15 if lod == 0 else 0.0, rachis_w=0.014, segs=segs, pinna_segs=ps)
    if lod == 0:
        pts = []
        for k in range(10):
            a = k / 9 * 1.6 * math.pi
            rr = 0.06 * (1 - k / 12)
            pts.append((0.02 + rr * math.cos(a) * 0.3, 0.0, 0.35 + rr * math.sin(a)))
        G.tube('Crozier', [(0.02, 0.0, -0.03), (0.02, 0.0, 0.3)] + pts[1:], 0.007, 3, finish='Crozier', caps=False)


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, lerp3(GREEN, DRY, 0.25), max(0.0, min(1.0, (co.z + 0.03) / 0.12))),
                    lambda co, mn: max(0.0, min(1.0, math.hypot(co.x, co.y) / 0.6)) ** 1.5)
