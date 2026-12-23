# DH_FIREWEED | Fireweed regrowth (NEW cover patch). Target 0.58 x 0.85 x 0.63 (Unity). Muted spires with narrow
# alternate leaves; V01 late flower (muted magenta tips), V02 dried seed tufts.
import math, random
from mathutils import Matrix, Vector
import dh_materials as DM
import dh_geo as G
import veg_common as V
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_FIREWEED'
NAME = 'Fireweed'
SEED = 421
PIVOT = 'footprint'
FINISH_TO_SLOT = {'Stem': 'Meadow', 'Leaf': 'Meadow', 'Flower': 'Meadow'}
CAPS = {'LOD0': 175, 'LOD1': 72, 'LOD2': 24}
SPEC_DIMS_UNITY = [0.58, 0.85, 0.63]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.58, 0.63, 0.85)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Sparse spires below eye line; flower colour kept muted.']
VARIANT_NOTES = {'V01': ['Late flowering spires.'], 'V02': ['Dried seed tufts, browner leaves.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Stem': DM.leafmat('SRC_Stem', '#5a4a30', '#6a5a36'),
            'Leaf': DM.leafmat('SRC_Leaf', '#3e5a2a' if VAR == 'V01' else '#6a5a34', '#5a6a32'),
            'Flower': DM.leafmat('SRC_Flower', '#8a4a6a' if VAR == 'V01' else '#c8c0b0', '#6a3a5a' if VAR == 'V01' else '#a8a090')}


def build(lod):
    r = random.Random(29)
    ns, nl = {0: (4, 4), 1: (3, 2), 2: (2, 0)}[lod]
    for k in range(ns):
        a = 2 * math.pi * k / ns + r.uniform(-0.4, 0.4)
        x, y = 0.12 * math.cos(a), 0.12 * math.sin(a)
        h = r.uniform(0.65, 0.85)
        lean = Vector((r.uniform(-0.08, 0.08), r.uniform(-0.08, 0.08), 0))
        sp = [Vector((x, y, 0.0)), Vector((x, y, h * 0.6)) + lean * 0.5, Vector((x, y, h)) + lean]
        G.tube(f'Stem_{k}', sp if lod < 2 else [sp[0], sp[2]], 0.005, 3, finish='Stem', caps=False)
        for j in range(nl):
            z = 0.12 + j * (h * 0.55 / max(1, nl))
            aa = a + j * 2.4
            CB.diamond_leaf(f'Leaf_{k}{j}', (x, y, z), (math.cos(aa), math.sin(aa), 0.4), 0.14, 0.035, 'Leaf')
        G.lathe(f'Spire_{k}', [(0.0, h * 0.7), (0.025, h * 0.78), (0.0, h)], 3,
                Matrix.Translation(Vector((x, y, 0)) + lean), 'Flower')


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, GREEN if VAR == 'V01' else DRY, max(0.0, min(1.0, co.z / 0.2))),
                    height_alpha(0.05, 0.85, 1.4))
