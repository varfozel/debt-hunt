# DH_GABLE_FRONT_0 | Gable_Front_* loft infill strips. Source boxes W x 0.5794 x 0.28 (Unity), centred.
# V01 = 6.008333 (Gable_Front_0 / Gable_Back_0), V02 = 4.025 (_1), V03 = 2.0416667 (_2). Back gables reuse with
# their original transforms. Graduated vertical frieze planks with saw marks over a drip board.
import random
import dh_geo as G
import kit_common as K
from base_common import *

ASSET_ID = 'DH_GABLE_FRONT_0'
NAME = 'Gable_Front_0'
SEED = 163
SPLASH = False
SLOTS = ['Oak', 'ShadowWood']
FINISH_TO_SLOT = {'Oak': 'Oak', 'ShadowWood': 'ShadowWood', 'Heartwood': 'ShadowWood'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
WIDTHS = {'V01': 6.008333, 'V02': 4.025, 'V03': 2.0416667}
W = WIDTHS['V01']
H = 0.5794335
SPEC_DIMS_UNITY = [W, H, 0.28]
OVERLAY_BOX = (W, 0.28, H)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Exterior frieze on Unity +Z; same mesh serves Gable_Back_* through their original transforms.']
VARIANT_NOTES = {'V01': ['Width 6.008333 (Gable_Front_0, Gable_Back_0).'], 'V02': ['Width 4.025 (Gable_Front_1, Gable_Back_1).'],
                 'V03': ['Width 2.0416667 (Gable_Front_2, Gable_Back_2).']}


def set_variant(v):
    global W, SPEC_DIMS_UNITY, OVERLAY_BOX, NAME, ANCHORS
    W = WIDTHS[v]
    SPEC_DIMS_UNITY = [W, H, 0.28]
    OVERLAY_BOX = (W, 0.28, H)
    NAME = {'V01': 'Gable_Front_0', 'V02': 'Gable_Front_1', 'V03': 'Gable_Front_2'}[v]
    ANCHORS = {'SeamL': ((-W / 2, 0, 0), 'box end plane'), 'SeamR': ((W / 2, 0, 0), 'box end plane')}


def materials():
    return K.wood_mats('Oak', 'ShadowWood', 'Heartwood')


def build(lod):
    r = random.Random(18)
    hw, hh = W / 2, H / 2
    if lod == 2:
        G.box('Strip', (W, 0.28, H), (0, 0, 0), 'Oak', 'x')
        return
    G.box('Core', (W, 0.20, H), (0, 0, 0), 'Heartwood', 'x')
    # drip board along the bottom (exterior)
    G.prism('Drip', [(0.10, -hh), (0.14, -hh), (0.14, -hh + 0.07), (0.10, -hh + 0.09)], 'x', -hw, hw, 'ShadowWood', 'x')
    if lod == 0:
        # graduated frieze: narrow at the ends, broad toward the centre
        x = -hw
        k = 0
        while x < hw - 1e-4:
            t = 1.0 - abs(x) / hw
            w = min(0.12 + 0.16 * t + r.uniform(-0.015, 0.015), hw - x)
            if hw - (x + w) < 0.06:
                w = hw - x
            G.box(f'Frieze_{k}', (w - 0.006, 0.03, H - 0.09 - r.uniform(0, 0.012)), (x + w / 2, 0.115, 0.045 - 0.006),
                  'Oak', 'z', drop=((0, -1, 0),))
            x += w
            k += 1
        K.lap_boards('Int', -hw, hw, -hh, hh, -0.10, -1, 'Oak', lod, board_h=0.29, rng=r, th=(0.012, 0.02))
    else:
        G.box('Frieze', (W, 0.03, H - 0.09), (0, 0.115, 0.045), 'Oak', 'x', drop=((0, -1, 0),))
