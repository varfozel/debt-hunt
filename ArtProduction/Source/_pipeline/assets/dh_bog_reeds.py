# DH_BOG_REEDS | BogReeds marsh rushes (NEW cover patch). Target 1.2 x 1.35 x 1.1 (Unity). Stem bundles, folded
# ribbon leaves, brown cattail spikes. V01 dense clump, V02 split clump with lodged stems, V03 sparse winter-brown.
import math, random
from mathutils import Matrix, Vector
import dh_materials as DM
import dh_geo as G
import veg_common as V
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_BOG_REEDS'
NAME = 'BogReeds'
SEED = 413
PIVOT = 'footprint'
FINISH_TO_SLOT = {'Blade': 'Meadow', 'Spike': 'Meadow', 'Stem': 'Meadow'}
CAPS = {'LOD0': 165, 'LOD1': 70, 'LOD2': 25}
SPEC_DIMS_UNITY = [1.2, 1.35, 1.1]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.2, 1.1, 1.35)
COLLIDERS = []
ANCHORS = {'RootMat': ((0, 0, 0), 'root mat centre')}
NOTES = ['Below standing eye line; spikes and stems rigid-ish (alpha 0.3), ribbon tips alpha 1.']
VARIANT_NOTES = {'V01': ['Dense clump.'], 'V02': ['Split clump, several stems lodged over.'], 'V03': ['Sparse, winter-brown.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    brown = VAR == 'V03'
    return {'Blade': DM.leafmat('SRC_Blade', '#6a6a34' if not brown else '#8a7044', '#7a7a3c' if not brown else '#9a8050'),
            'Spike': DM.fungus('SRC_Spike', '#4a2c1a', '#5a3a22', rough=(0.6, 0.85)),
            'Stem': DM.leafmat('SRC_Stem', '#5a6a30', '#6a7a3a')}


def build(lod):
    r = random.Random(19 + int(VAR[1:]))
    nb, segs = {0: (12, 3), 1: (6, 2), 2: (3, 2)}[lod]
    if VAR == 'V03':
        nb = max(2, nb * 2 // 3)
    if VAR == 'V02':
        CB.tuft(r, nb // 2, 0.12, 0.8, 1.2, 0.03, 0.05, segs, 0.35, 0.0, 'Blade', centre=(-0.22, 0.0))
        CB.tuft(r, nb - nb // 2, 0.12, 0.6, 1.1, 0.03, 0.05, segs, 0.9, 0.0, 'Blade', centre=(0.25, 0.05))
    else:
        CB.tuft(r, nb, 0.18, 0.8, 1.25, 0.03, 0.05, segs, 0.4, 0.0, 'Blade')
    ns = {0: 3, 1: 2, 2: 1}[lod]
    for k in range(ns):
        a = 2 * math.pi * k / ns + 0.4
        x, y = 0.08 * math.cos(a), 0.08 * math.sin(a)
        lean = math.radians(r.uniform(3, 10) if VAR != 'V02' else r.uniform(10, 30))
        m = G.T(x, y, 0) @ Matrix.Rotation(lean, 4, 'Y' if k % 2 else 'X')
        h = r.uniform(1.15, 1.32)
        G.lathe(f'Stem_{k}', [(0.006, 0.0), (0.004, h - 0.18)], 3, m, 'Stem')
        G.lathe(f'Spike_{k}', [(0.0, h - 0.2), (0.016, h - 0.19), (0.016, h - 0.04), (0.0, h - 0.03)] if lod == 0 else
                [(0.016, h - 0.19), (0.016, h - 0.04)], 4 if lod == 0 else 3, m, 'Spike')


def post_bake(PP, G_, objs, game, tex):
    base = DRY if VAR == 'V03' else lerp3(GREEN, DRY, 0.35)
    cover_post_bake(objs, lambda co, mn: (0.12, 0.06, 0.03) if mn == 'Meadow' and co.z > 1.0 and math.hypot(co.x, co.y) < 0.25
                    else lerp3(SOIL, base, max(0.0, min(1.0, co.z / 0.2))), height_alpha(0.05, 1.2, 1.3))
