# DH_JERRY_CAN | JerryCan camp fuel tin (world prop, muted paint vs. the pickup). Unity 0.35 x 0.5025 x 0.173.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_JERRY_CAN'
NAME = 'JerryCan'
SEED = 241
TEX_SIZE = 1024
SLOTS = ['Iron', 'Enamel']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Enamel': 'Enamel', 'Rubber': 'Iron'}
CAPS = {'LOD0': 1500, 'LOD1': 460, 'LOD2': 92}
SPEC_DIMS_UNITY = [0.35, 0.5025, 0.173]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/JerryCan.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.35, 0.5025, 0.173], 'center': [0, 0.25125, 0]}]
ANCHORS = {'HandleCentre': ((0.049, 0.0, 0.48), 'centre handle bridge'),
           'CapLatch': ((-0.114, 0.0, 0.445), 'parked: latch axis across the cap')}
NOTES = ['Pressed X ribs, three grip bridges, cam clasp spout, welded seam with chipped paint.']
INTEGRATION = ['Swap JerryCan render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V01': ['Muted olive paint.'], 'V02': ['Faded rust-red paint, dented lower corner, heavier chipping.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    col = '#4a5340' if VAR == 'V01' else '#6e3a2a'
    return {'Enamel': DM.paint('SRC_Enamel', col, chip_amt=1.2 if VAR == 'V01' else 2.0, rough=(0.5, 0.72)),
            'Iron': DM.iron('SRC_Iron'), 'Rubber': DM.rubber('SRC_Rubber')}


def build(lod):
    if lod == 2:
        G.box('Tank', (0.34, 0.16, 0.42), (0, 0, 0.21), 'Enamel', 'z', drop=((0, 0, -1),))
        G.box('Handles', (0.21, 0.06, 0.07), (0.049, 0, 0.455), 'Enamel', 'x')
        G.cyl('Spout', 0.038, 0.05, 6, G.T(-0.114, 0, 0.44), 'Iron')
        return
    o = G.box('Tank', (0.338, 0.161, 0.395), (0, 0, 0.215), 'Enamel', 'z', bevel=0.03 if lod == 0 else 0.02,
              segs=3 if lod == 0 else 1)
    if VAR == 'V02' and lod == 0:
        for v in o.data.vertices:
            d = (Vector((v.co.x, v.co.y, v.co.z)) - Vector((0.17, -0.08, 0.06))).length
            if d < 0.09:
                v.co.y += 0.012 * (1 - d / 0.09)
    # side recess panels with pressed X
    if lod == 0:
        for s in (-1, 1):
            for d in (-1, 1):
                ang = math.radians(42 * d)
                G.box(f'Stamp_{s}{d}', (0.021, 0.008, 0.33), (0, 0, 0), 'Enamel', 'z', bevel=0.003,
                      mat=G.T(0, s * 0.0805, 0.212) @ Matrix.Rotation(ang, 4, 'Y'))
            G.box(f'Bead_{s}', (0.30, 0.006, 0.012), (0, s * 0.081, 0.40), 'Enamel', 'x', bevel=0.002)
    G.box('Seam', (0.346, 0.168, 0.014), (0, 0, 0.215), 'Enamel', 'x', bevel=0.006 if lod == 0 else 0, segs=1,
          drop=((0, 0, 1), (0, 0, -1)) if lod else ()) if False else \
        G.box('SeamTop', (0.346, 0.17, 0.023), (0, 0, 0.39), 'Enamel', 'x', bevel=0.008 if lod == 0 else 0, segs=1)
    G.box('Foot', (0.35, 0.167, 0.016), (0, 0, 0.008), 'Enamel', 'x', bevel=0.008 if lod == 0 else 0, drop=((0, 0, -1),))
    # three handle bridges + grip
    for k, x in enumerate((-0.042, 0.049, 0.14)):
        G.box(f'Bridge_{k}', (0.026, 0.07, 0.073), (x, 0, 0.4515), 'Enamel', 'y', bevel=0.008 if lod == 0 else 0, segs=1)
    G.box('Grip', (0.211, 0.076, 0.023), (0.049, 0, 0.491), 'Enamel', 'x', bevel=0.01 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    # spout with cam clasp
    G.cyl('Spout', 0.032, 0.035, (14, 8)[lod], G.T(-0.114, 0, 0.42), 'Iron')
    G.lathe('Cap', [(0.0, 0.0), (0.038, 0.0), (0.038, 0.018), (0.03, 0.026), (0.0, 0.028)], (14, 8)[lod],
            G.T(-0.114, 0, 0.437), 'Iron')
    if lod == 0:
        G.box('Clasp', (0.02, 0.05, 0.05), (-0.07, 0, 0.45), 'Iron', 'x', bevel=0.004)
        G.tube('ClaspLever', [(-0.065, 0, 0.47), (-0.09, 0, 0.475), (-0.12, 0, 0.468)], 0.005, 6, radius=0.01, fsegs=2,
               finish='Iron')
        G.cyl('ClaspPin', 0.006, 0.06, 6, G.T(-0.07, 0, 0.47) @ G.RX90, 'Iron')
        G.box('Breather', (0.012, 0.04, 0.03), (-0.155, 0, 0.43), 'Rubber', 'x', bevel=0.003)
