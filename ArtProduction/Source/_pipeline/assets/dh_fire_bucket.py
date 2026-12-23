# DH_FIRE_BUCKET | FireBucket yard pail (NEW). Target 0.34 x 0.39 x 0.34 (Unity). Rolled steel pail with beaded rim,
# wire bail folded down, old water line. V01 painted red with "FIRE" band ghost (no text), V02 rusted, dented, empty.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_FIRE_BUCKET'
NAME = 'FireBucket'
SEED = 563
TEX_SIZE = 1024
FIT_MAX = 0.12
SLOTS = ['Oxide', 'Iron']
FINISH_TO_SLOT = {'Paint': 'Oxide', 'Oxide': 'Oxide', 'Water': 'Oxide', 'Iron': 'Iron', 'Wood': 'Iron'}
CAPS = {'LOD0': 830, 'LOD1': 240, 'LOD2': 50}
SPEC_DIMS_UNITY = [0.34, 0.39, 0.34]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.34, 0.34, 0.39)
COLLIDERS = []
ANCHORS = {'Bail': ((0.0, 0.0, 0.3), 'bail ears (bail about X, folded)')}
NOTES = ['Bail folded to the side; bail ears at the rim. Water line as a dark band inside.']
INTEGRATION = ['New placement by the integrator (Shed, Well: under the crank).']
VARIANT_NOTES = {'V01': ['Red fire pail with dark water inside.'], 'V02': ['Rusted, dented side, empty.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Paint': DM.paint('SRC_Paint', '#8a2418' if VAR == 'V01' else '#6a3a2a', chip_to='#824D36', chip_amt=1.2 if VAR == 'V01' else 2.6),
            'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.6), 'Iron': DM.iron('SRC_Iron', rust_amt=1.0 if VAR == 'V01' else 1.8),
            'Water': DM.glass('SRC_Water', '#1a2224'), 'Wood': DM.wood('SRC_Wood', '#8a6a4c', '#4a3626', '#7b7a74', 30.0)}


def build(lod):
    s = (24, 10, 6)[lod]
    o = G.lathe('Pail', [(0.0, 0.004), (0.12, 0.004), (0.125, 0.0), (0.13, 0.012), (0.165, 0.3), (0.17, 0.305), (0.165, 0.31),
                         (0.155, 0.302), (0.118, 0.016), (0.0, 0.016)] if lod < 2 else
                [(0.0, 0.0), (0.125, 0.0), (0.168, 0.31), (0.155, 0.3), (0.0, 0.016)], s, Matrix(), 'Paint')
    if VAR == 'V02' and lod == 0:
        for v in o.data.vertices:
            d = (Vector((v.co.x, v.co.y, v.co.z)) - Vector((0.16, 0.0, 0.18))).length
            if d < 0.08:
                v.co.x -= 0.02 * (1 - d / 0.08)
    if lod == 0:
        for k, z in enumerate((0.08, 0.2)):
            G.cyl(f'Rib_{k}', 0.133 + 0.033 * z / 0.3 + 0.002, 0.008, 16, G.T(0, 0, z), 'Paint', caps=(False, False))
        if VAR == 'V01':
            G.cyl('Water', 0.155, 0.002, 24, G.T(0, 0, 0.25), 'Water', caps=(False, True))
    for sx in ((-1, 1) if lod < 2 else ()):
        G.box(f'Ear_{sx}', (0.012, 0.03, 0.04), (sx * 0.172, 0, 0.285), 'Iron', 'z', bevel=0.003 if lod == 0 else 0)
    if lod < 2:
        bail = [(-0.175, 0, 0.29), (-0.17, 0.08, 0.34), (-0.08, 0.14, 0.375), (0.08, 0.14, 0.375), (0.17, 0.08, 0.34), (0.175, 0, 0.29)]
        G.tube('Bail', bail, 0.0035, (5, 3)[lod], radius=0.04 if lod == 0 else 0.0, fsegs=3, finish='Iron')
        G.cyl('BailGrip', 0.012, 0.09, (8, 5)[lod], G.T(0, 0.14, 0.375) @ G.RY90, 'Wood')
