# DH_WALL_FRONT_HEADER | Wall_Front_Header ranger entrance head. Source box 1.8 x 0.95 x 0.28, centred.
# Scarf-jointed lintel with bolts and old mounting scars; clapboard above on the exterior (+Z Unity, cabin front).
import random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K
from base_common import *

ASSET_ID = 'DH_WALL_FRONT_HEADER'
NAME = 'Wall_Front_Header'
SEED = 127
SPLASH = False
SLOTS = ['Oak', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
SPEC_DIMS_UNITY = [1.8, 0.95, 0.28]
OVERLAY_BOX = (1.8, 0.28, 0.95)
COLLIDERS = []
ANCHORS = {'SeamL': ((-0.9, 0, 0), 'box end plane'), 'SeamR': ((0.9, 0, 0), 'box end plane')}
NOTES = ['Exterior faces Unity +Z (cabin front). Lintel spans the 1.8 m door gap in two scarfed pieces.']


def materials():
    m = K.wood_mats('Oak', 'Heartwood')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def build(lod):
    r = random.Random(6)
    if lod == 2:
        G.box('Header', (1.8, 0.28, 0.95), (0, 0, 0), 'Oak', 'x')
        return
    zb, zt = -0.475, -0.205
    if lod == 0:
        G.prism('LintelL', [(-0.9, zb), (0.07, zb), (0.02, zb + 0.10), (-0.02, zt - 0.10), (-0.07, zt), (-0.9, zt)], 'y',
                -0.14, 0.14, 'Heartwood', 'x')
        G.prism('LintelR', [(0.07, zb), (0.9, zb), (0.9, zt), (-0.07, zt), (-0.02, zt - 0.10), (0.02, zb + 0.10)], 'y',
                -0.14, 0.14, 'Heartwood', 'x')
        for k, (x, z) in enumerate(((-0.04, -0.29), (0.04, -0.39))):
            G.cyl(f'ScarfBolt_{k}', 0.018, 0.01, 6, G.T(x, 0.135, z) @ G.RX90.inverted(), 'Iron', r2=0.013, caps=(False, True))
            G.cyl(f'ScarfWasher_{k}', 0.028, 0.004, 10, G.T(x, 0.142 - 0.006, z) @ G.RX90.inverted(), 'Iron', caps=(False, True))
        # old mounting scars: sawn-off bracket stubs and an empty plate
        G.box('ScarPlate', (0.09, 0.004, 0.12), (-0.55, 0.138, -0.34), 'Iron', 'z', bevel=0.0015)
        G.cyl('ScarStub', 0.012, 0.012, 6, G.T(-0.55, 0.136, -0.30) @ G.RX90.inverted(), 'Iron', caps=(False, True))
        G.box('ScarPlate2', (0.07, 0.004, 0.07), (0.6, 0.138, -0.30), 'Iron', 'z', bevel=0.0015)
    else:
        G.box('Lintel', (1.8, 0.28, 0.27), (0, 0, (zb + zt) / 2), 'Heartwood', 'x')
    G.box('Core', (1.8, 0.20, 0.475 - zt), (0, 0, (zt + 0.475) / 2), 'Oak', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    if lod == 0:
        K.lap_boards('Clap', -0.9, 0.9, zt, 0.475, 0.10, 1, 'Oak', lod, board_h=0.23, rng=r, th=(0.012, 0.03))
        K.vertical_boards('Int', -0.9, 0.9, zt, 0.475, -0.14, -0.10, 'Oak', lod, widths=(0.2, 0.28), rng=r,
                          drop=((0, 1, 0),))
    else:
        G.box('Clap', (1.8, 0.03, 0.475 - zt), (0, 0.115, (zt + 0.475) / 2), 'Oak', 'x', drop=((0, -1, 0),))
