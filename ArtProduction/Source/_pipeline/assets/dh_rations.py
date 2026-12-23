# DH_RATIONS | Rations interrupted supper (NEW). Target 0.34 x 0.21 x 0.24 (Unity). Worn cloth, opened tin with a bent
# foil cap, collapsed packets, enamel mug, spoon. V01 tin + packets, V02 mess tin + bread, V03 scattered and tipped.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_RATIONS'
NAME = 'Rations'
SEED = 541
TEX_SIZE = 1024
FIT_MAX = 0.2
DIM_WITHIN = True
SLOTS = ['Paper', 'Iron', 'Linen']
FINISH_TO_SLOT = {'Paper': 'Paper', 'Foil': 'Iron', 'Iron': 'Iron', 'Tin': 'Iron', 'Enamel': 'Iron', 'Linen': 'Linen',
                  'Bread': 'Paper', 'Food': 'Paper', 'Bottle': 'Iron'}
CAPS = {'LOD0': 820, 'LOD1': 240, 'LOD2': 52}
SPEC_DIMS_UNITY = [0.34, 0.21, 0.24]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.34, 0.24, 0.21)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Sits in a table corner, clear of the centre socket.']
INTEGRATION = ['New placement by the integrator (Settlement tables).']
VARIANT_NOTES = {'V01': ['Opened tin, two packets, spoon.'], 'V02': ['Mess tin with spoon, bread heel, folded packet.'],
                 'V03': ['Tipped mug, scattered packets.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Paper': DM.paper('SRC_Paper', '#b8a888', stripes=0.0), 'Foil': DM.iron('SRC_Foil', '#9a9e9c', '#c0c4c2', rust_amt=0.2),
            'Tin': DM.iron('SRC_Tin', '#7a7e7c', '#9a9e9c', rust_amt=0.7),
            'Enamel': DM.paint('SRC_Enamel', '#3a4a5a', chip_to='#1e2224', chip_amt=1.6, rough=(0.3, 0.5)),
            'Linen': DM.cloth('SRC_Linen', '#9a8a6a', weave=400.0, wear=0.6), 'Bread': DM.fungus('SRC_Bread', '#a87a44', '#c89a5a'),
            'Food': DM.fungus('SRC_Food', '#6a4a2a', '#8a6a3a', rough=(0.3, 0.5)), 'Iron': DM.iron('SRC_Iron'),
            'Bottle': DM.glass('SRC_Bottle', '#1e3020')}


def build(lod):
    r = random.Random(11 + int(VAR[1:]))
    G.box('Cloth', (0.34, 0.24, 0.004), (0, 0, 0.002), 'Linen', 'x', drop=((0, 0, -1),),
          rot=Matrix.Rotation(0.05, 4, 'Z'))
    s = (16, 6, 4)[lod]
    if not (VAR == 'V03' and lod == 2):
        G.lathe('Bottle', [(0.0, 0.004), (0.032, 0.004), (0.034, 0.12), (0.014, 0.16), (0.012, 0.2), (0.014, 0.205), (0.0, 0.205)]
                if lod < 2 else [(0.032, 0.004), (0.034, 0.12), (0.012, 0.205)],
                s, G.T(0.13, 0.08, 0) if VAR != 'V03' else G.T(0.06, 0.08, 0.034) @ Matrix.Rotation(math.pi / 2, 4, 'Y') @ G.T(0, 0, -0.1),
                'Bottle')
    if VAR in ('V01', 'V03') and lod < 2:
        G.lathe('Tin', [(0.0, 0.004), (0.04, 0.004), (0.041, 0.01), (0.04, 0.085), (0.042, 0.09), (0.036, 0.09), (0.036, 0.075),
                        (0.0, 0.075)], s, G.T(-0.09, 0.03, 0), 'Tin')
        if lod < 2:
            G.cyl('FoilCap', 0.04, 0.002, s, G.T(-0.09, 0.03, 0.09) @ G.T(0.03, 0, 0.03) @ Matrix.Rotation(-1.1, 4, 'Y') @ G.T(-0.03, 0, 0),
                  'Foil')
        if VAR == 'V01':
            G.box('PacketA', (0.11, 0.07, 0.025), (0.06, -0.05, 0.016), 'Paper', 'x', bevel=0.008 if lod == 0 else 0, segs=1,
                  rot=Matrix.Rotation(0.3, 4, 'Z'))
            G.box('PacketB', (0.09, 0.06, 0.018), (0.09, 0.05, 0.013), 'Paper', 'x', bevel=0.006 if lod == 0 else 0, segs=1,
                  rot=Matrix.Rotation(-0.4, 4, 'Z'))
    if VAR == 'V02' and lod < 2:
        G.box('MessTin', (0.17, 0.11, 0.045), (-0.03, 0.0, 0.0265), 'Tin', 'x', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1)
        G.box('Food', (0.15, 0.09, 0.006), (-0.03, 0.0, 0.04), 'Food', 'x', drop=((0, 0, -1),))
        G.box('Bread', (0.08, 0.06, 0.05), (0.12, 0.05, 0.029), 'Bread', 'x', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    # mug (tipped in V03)
    m = G.T(0.11, -0.03, 0) if VAR != 'V03' else G.T(0.1, -0.02, 0.04) @ Matrix.Rotation(math.pi / 2, 4, 'Y') @ \
        Matrix.Rotation(math.radians(-108), 4, 'Z') @ G.T(0, 0, -0.04)      # handle rests clear of the table
    if VAR != 'V02' and lod < 2:
        G.lathe('Mug', [(0.0, 0.004), (0.038, 0.004), (0.04, 0.09), (0.036, 0.09), (0.034, 0.012), (0.0, 0.012)], s, m, 'Enamel')
        if lod == 0:
            G.tube('MugHandle', [Vector(m @ Vector(p)) for p in ((0.039, 0, 0.075), (0.06, 0, 0.07), (0.06, 0, 0.035), (0.039, 0, 0.03))],
                   0.005, 5, radius=0.01, fsegs=2, finish='Enamel')
    if lod == 0:
        # spoon
        G.cyl('SpoonHandle', 0.004, 0.13, 5, G.T(0.0, -0.08, 0.008) @ G.RY90 @ Matrix.Rotation(0.15, 4, 'X'), 'Iron')
        G.lathe('SpoonBowl', [(0.0, 0.0), (0.018, 0.004), (0.02, 0.01), (0.0, 0.006)], 8,
                G.T(-0.08, -0.08, 0.004) @ Matrix.Diagonal((1.0, 0.7, 1.0, 1.0)), 'Iron')
        if VAR == 'V03':
            for k in range(3):
                G.box(f'Scatter_{k}', (0.08, 0.05, 0.012), (r.uniform(-0.12, 0.05), r.uniform(-0.08, 0.08), 0.01), 'Paper', 'x',
                      bevel=0.004, rot=Matrix.Rotation(r.uniform(0, 3), 4, 'Z'))
