# DH_FUEL_CANISTER | FuelCanister field petrol can (gameplay pickup Visual). Envelope 0.33925 x 0.50035 x 0.22, centred.
# Red oxide pressed tin, recessed cross, rolled seam, three-bridge handle on top, locking spout clamp. Broad side along X.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_FUEL_CANISTER'
NAME = 'FuelCanister'
SEED = 641
TEX_SIZE = 2048
DIM_WITHIN = False
FIT_MAX = 0.1
SLOTS = ['Mat_FuelCanister', 'Mat_MetalDark', 'Mat_MetalDark_2']
FINISH_TO_SLOT = {'Enamel': 'Mat_FuelCanister', 'Iron': 'Mat_MetalDark', 'Rubber': 'Mat_MetalDark_2', 'Steel': 'Mat_MetalDark'}
CAPS = {'LOD0': 3100, 'LOD1': 940, 'LOD2': 176}
SPEC_DIMS_UNITY = [0.33925, 0.50035, 0.22]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.33925, 0.22, 0.50035)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.36, 0.55, 0.22], 'center': [0, 0, 0]}]
ANCHORS = {'BridgeMid': ((0.04, 0.0, 0.225), 'handle bridge midpoint (CanisterHoldPoint reference)'),
           'Mouth': ((-0.11, 0.0, 0.215), 'spout mouth'), 'SpoutClamp': ((-0.07, 0.0, 0.22), 'parked: clamp about X at the neck')}
NOTES = ['Pickup red oxide (brighter than the world JerryCan prop); bridge on top along X.']


def materials():
    return {'Enamel': DM.paint('SRC_Enamel', '#8a2a1a', chip_to='#4f585a', chip_amt=1.1, rough=(0.4, 0.62)),
            'Iron': DM.iron('SRC_Iron', '#3a3e3e', '#4a4e4e', rust_amt=0.7), 'Steel': DM.iron('SRC_Steel', '#6e7578', '#8c9396', rust_amt=0.4),
            'Rubber': DM.rubber('SRC_Rubber')}


def build(lod):
    zc = -0.25
    if lod == 2:
        G.box('Tank', (0.33, 0.21, 0.42), (0, 0, zc + 0.21), 'Enamel', 'z')
        G.box('Handles', (0.21, 0.06, 0.07), (0.04, 0, zc + 0.455), 'Iron', 'x')
        G.cyl('Spout', 0.035, 0.05, 6, G.T(-0.11, 0, zc + 0.44), 'Iron')
        return
    G.box('Tank', (0.33, 0.205, 0.40), (0, 0, zc + 0.215), 'Enamel', 'z', bevel=0.03 if lod == 0 else 0.02, segs=3 if lod == 0 else 1)
    if lod == 0:
        for s in (-1, 1):
            # recessed cross: raised rim frame + X ribs pressed inward
            G.box(f'Frame_{s}', (0.28, 0.006, 0.33), (0, s * 0.1045, zc + 0.215), 'Enamel', 'x', bevel=0.004,
                  drop=((0, -s, 0),))
            for d in (-1, 1):
                G.box(f'Cross_{s}{d}', (0.022, 0.008, 0.38), (0, 0, 0), 'Enamel', 'z', bevel=0.003,
                      mat=G.T(0, s * 0.1, zc + 0.215) @ Matrix.Rotation(math.radians(38 * d), 4, 'Y'))
    G.box('Seam', (0.336, 0.212, 0.022), (0, 0, zc + 0.405), 'Enamel', 'x', bevel=0.008 if lod == 0 else 0, segs=1)
    G.box('Foot', (0.338, 0.21, 0.016), (0, 0, zc + 0.008), 'Iron', 'x', bevel=0.006 if lod == 0 else 0)
    for k, x in enumerate((-0.03, 0.05, 0.13)):
        G.box(f'Bridge_{k}', (0.026, 0.07, 0.07), (x, 0, zc + 0.45), 'Enamel', 'y', bevel=0.008 if lod == 0 else 0, segs=1)
    G.box('Grip', (0.2, 0.075, 0.024), (0.05, 0, zc + 0.488), 'Iron', 'x', bevel=0.01 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.cyl('Neck', 0.03, 0.03, (14, 8)[lod], G.T(-0.115, 0, zc + 0.43), 'Steel')
    G.lathe('Cap', [(0.0, 0.0), (0.037, 0.0), (0.037, 0.02), (0.03, 0.028), (0.0, 0.03)], (14, 8)[lod], G.T(-0.115, 0, zc + 0.445),
            'Iron')
    if lod == 0:
        G.box('ClampArm', (0.05, 0.02, 0.012), (-0.08, 0, zc + 0.47), 'Steel', 'x', bevel=0.003)
        G.cyl('ClampPin', 0.006, 0.06, 6, G.T(-0.065, 0, zc + 0.465) @ G.RX90, 'Steel')
        G.cyl('Gasket', 0.032, 0.006, 14, G.T(-0.115, 0, zc + 0.444), 'Rubber')
        G.box('Vent', (0.014, 0.04, 0.025), (-0.15, 0, zc + 0.43), 'Rubber', 'x', bevel=0.003)
