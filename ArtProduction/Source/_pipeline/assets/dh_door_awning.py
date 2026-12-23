# DH_DOOR_AWNING | DoorAwning entry canopy. Source box 2.7 x 0.14 x 1.2 (Unity), centred.
# Short planked hood on two bearers, folded tin rim on the outer edge and ends, tin wall flashing at the back.
import random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K
from base_common import *

ASSET_ID = 'DH_DOOR_AWNING'
NAME = 'DoorAwning'
SEED = 157
SPLASH = False
SLOTS = ['Oak', 'Oxide']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Oak', 'Oxide': 'Oxide'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
SPEC_DIMS_UNITY = [2.7, 0.14, 1.2]
OVERLAY_BOX = (2.7, 1.2, 0.14)
COLLIDERS = []
ANCHORS = {'WallEdge': ((0, -0.6, 0), 'wall side (assumed local -Z)'), 'OuterEdge': ((0, 0.6, 0), 'drip edge')}
NOTES = ['Wall side assumed at local -Z (model -Y) with tin flashing; outer drip edge at +Z.']


def materials():
    m = K.wood_mats('Oak', 'Heartwood')
    m['Oxide'] = DM.paint('SRC_Oxide', '#6f4a3a', chip_to='#4f585a', chip_amt=1.3)
    return m


def build(lod):
    r = random.Random(16)
    if lod == 2:
        G.box('Hood', (2.7, 1.2, 0.09), (0, 0, -0.025), 'Oak', 'y')
        G.box('Flash', (2.7, 0.01, 0.14), (0, -0.595, 0), 'Oxide', 'x', drop=((0, -1, 0),))
        return
    for k, x in enumerate((-1.05, 0.0, 1.05) if lod == 0 else (-1.05, 1.05)):
        G.box(f'Bearer_{k}', (0.07, 1.16, 0.05), (x, -0.01, -0.045), 'Heartwood', 'y', bevel=0.005 if lod == 0 else 0,
              sel='y')
    n = 14 if lod == 0 else 8
    w = 2.66 / n
    for k in range(n):
        x = -1.33 + k * w + w / 2
        ln = 1.16 - (r.uniform(0, 0.02) if lod == 0 else 0)
        G.box(f'Plank_{k}', (w - 0.004, ln, 0.028), (x, -0.02 + (1.16 - ln) / 2 * 0, 0.0 - 0.006), 'Oak', 'y',
              bevel=0.003 if lod == 0 else 0, sel='y')
    # folded tin rim: outer edge + ends
    rim = [(0.56, -0.07), (0.60, -0.07), (0.60, 0.02), (0.54, 0.02), (0.54, 0.016), (0.596, 0.016), (0.596, -0.066),
           (0.56, -0.066)]
    G.prism('RimFront', rim, 'x', -1.35, 1.35, 'Oxide', 'x', caps=(True, True))
    for s in (-1, 1):
        prof = [(s * 1.31, -0.07), (s * 1.35, -0.07), (s * 1.35, 0.02), (s * 1.30, 0.02), (s * 1.30, 0.016),
                (s * 1.346, 0.016), (s * 1.346, -0.066), (s * 1.31, -0.066)]
        if s < 0:
            prof = prof[::-1]
        G.prism(f'RimEnd_{s}', prof, 'y', -0.6, 0.56, 'Oxide', 'y', caps=(True, True))
    G.prism('WallFlash', [(-0.6, -0.01), (-0.596, -0.01), (-0.596, 0.066), (-0.52, 0.01), (-0.52, 0.014), (-0.6, 0.07)],
            'x', -1.35, 1.35, 'Oxide', 'x')
