# DH_ROOF_RIDGE | RoofRidge ridge cap. Source box 0.26 x 0.24 x 7.0 (Unity), centred.
# Split ridge boards in short lapped runs over a round ridge pole, iron spikes.
import random, math
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K
from base_common import *

ASSET_ID = 'DH_ROOF_RIDGE'
NAME = 'RoofRidge'
SEED = 139
SPLASH = False
SLOTS = ['Oak', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
SPEC_DIMS_UNITY = [0.26, 0.24, 7.0]
OVERLAY_BOX = (0.26, 7.0, 0.24)
COLLIDERS = []
ANCHORS = {'EndA': ((0, -3.5, 0), 'box end plane'), 'EndB': ((0, 3.5, 0), 'box end plane')}
NOTES = ['Ridge boards pitched at the roof angle (24 deg), 6 runs per side with 4-6 cm laps, ridge pole below.']
P = math.radians(24)


def materials():
    m = K.wood_mats('Oak', 'Heartwood')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def build(lod):
    r = random.Random(12)
    if lod == 2:
        G.prism('Ridge', [(-0.13, -0.12), (0.13, -0.12), (0.13, 0.06), (0.0, 0.12), (-0.13, 0.06)], 'y', -3.5, 3.5, 'Oak', 'y')
        return
    G.cyl('Pole', 0.075, 7.0, 10 if lod == 0 else 6, G.T(0, 0, -0.045) @ G.RX90, 'Heartwood', caps=(True, True), grain='z')
    runs = 6 if lod == 0 else 1
    seg = 7.0 / runs
    for s in (-1, 1):
        for k in range(runs):
            y0 = -3.5 + k * seg - (0.03 if k > 0 else 0)
            y1 = -3.5 + (k + 1) * seg + (0.02 if k < runs - 1 else 0)
            lift = 0.004 * (k % 2)
            w = 0.142
            m = G.T(s * (w / 2 * math.cos(P) - 0.01), (y0 + y1) / 2, 0.12 - w / 2 * math.sin(P) - 0.012 + lift) @ \
                Matrix.Rotation(-s * P, 4, 'Y')
            G.box(f'Board_{s}{k}', (w, y1 - y0, 0.024), (0, 0, 0), 'Oak', 'y', mat=m,
                  bevel=0.003 if lod == 0 else 0, sel='y')
            if lod == 0:
                for j, yy in enumerate((y0 + 0.15, y1 - 0.15)):
                    G.cyl(f'Spike_{s}{k}{j}', 0.008, 0.006, 6, m @ G.T(0.02 * s, yy - (y0 + y1) / 2, 0.012),
                          'Iron', caps=(False, True))
