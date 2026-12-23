# DH_FLOOR_VISUAL | Floor_Visual ranger room floor. Source box 6.8 x 0.02 x 5.4 (Unity), centred.
# Broad boards along X with staggered butt joints, dark seams (under-layer visible through 3 mm gaps).
import random
import dh_geo as G
import kit_common as K
from base_common import *

ASSET_ID = 'DH_FLOOR_VISUAL'
NAME = 'Floor_Visual'
SEED = 131
SPLASH = False
SLOTS = ['Oak', 'ShadowWood']
FINISH_TO_SLOT = {'Oak': 'Oak', 'ShadowWood': 'ShadowWood'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
SPEC_DIMS_UNITY = [6.8, 0.02, 5.4]
OVERLAY_BOX = (6.8, 5.4, 0.02)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Boards 0.3 m broad along X; heel wear and dark seams from the Oak trim sheet and the ShadowWood under-layer.',
         'Thickness kept at 0.02 inside the source box.']


def materials():
    return K.wood_mats('Oak', 'ShadowWood')


def build(lod):
    r = random.Random(8)
    if lod == 2:
        G.box('Floor', (6.8, 5.4, 0.02), (0, 0, 0), 'Oak', 'x', drop=((0, 0, -1),))
        return
    G.box('Under', (6.8, 5.4, 0.002), (0, 0, -0.009), 'ShadowWood', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0),
                                                                              (0, 1, 0), (0, -1, 0)))
    rows = 18
    w = 5.4 / rows
    for k in range(rows):
        y = -2.7 + k * w + w / 2
        if lod == 0 and r.random() < 0.8:
            cut = r.uniform(-2.4, 2.4)
            G.box(f'Board_{k}a', (cut + 3.4 - 0.0015, w - 0.003, 0.018), ((-3.4 + cut) / 2 - 0.00075, y, 0.001), 'Oak', 'x',
                  drop=((0, 0, -1),))
            G.box(f'Board_{k}b', (3.4 - cut - 0.0015, w - 0.003, 0.018), ((3.4 + cut) / 2 + 0.00075, y, 0.001), 'Oak', 'x',
                  drop=((0, 0, -1),))
        else:
            G.box(f'Board_{k}', (6.8, w - 0.003, 0.018), (0, y, 0.001), 'Oak', 'x', drop=((0, 0, -1),))
