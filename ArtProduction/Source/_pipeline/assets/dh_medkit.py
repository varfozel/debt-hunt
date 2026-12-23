# DH_MEDKIT | Medkit folded dressing bag (pickup Visual). Envelope 0.27187 x 0.22 x 0.12878, centred. Padded pale rescue
# pouch, short vertical profile, red field band with a readable white cross, zip with pulls, top carry strap.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_MEDKIT'
NAME = 'Medkit'
SEED = 643
TEX_SIZE = 1024
DIM_WITHIN = False
FIT_MAX = 0.1
SLOTS = ['Mat_MedkitCrossRed', 'Mat_MedkitWhite']
FINISH_TO_SLOT = {'Red': 'Mat_MedkitCrossRed', 'Cross': 'Mat_MedkitWhite', 'Canvas': 'Mat_MedkitWhite', 'Zip': 'Mat_MedkitWhite',
                  'Iron': 'Mat_MedkitWhite', 'Web': 'Mat_MedkitCrossRed'}
CAPS = {'LOD0': 2200, 'LOD1': 640, 'LOD2': 110}
SPEC_DIMS_UNITY = [0.27187, 0.22, 0.12878]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.27187, 0.12878, 0.22)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.38, 0.22, 0.3], 'center': [0, 0, 0]}]
ANCHORS = {'TopStrap': ((0.0, 0.0, 0.105), 'top strap (metadata grip)')}
NOTES = ['Rescue mark readable on both broad faces (white cross on the red band).']


def materials():
    return {'Canvas': DM.cloth('SRC_Canvas', '#d8d0b8', weave=320.0, wear=0.7, dirt='#5a5040'),
            'Red': DM.cloth('SRC_Red', '#a82418', weave=320.0, wear=0.5), 'Cross': DM.cloth('SRC_Cross', '#ece6d6', weave=320.0, wear=0.3),
            'Zip': DM.iron('SRC_Zip', '#5a5e5c', '#70746f', rust_amt=0.3), 'Iron': DM.iron('SRC_Iron'),
            'Web': DM.cloth('SRC_Web', '#3a3a2c', weave=500.0)}


def build(lod):
    o = G.box('Body', (0.25, 0.115, 0.19), (0, 0, -0.01), 'Canvas', 'x', bevel=0.035 if lod == 0 else 0.02, segs=3 if lod == 0 else 1)
    if lod == 0:
        for v in o.data.vertices:
            # padded bulge on the faces
            u, w = v.co.x / 0.125, (v.co.z + 0.01) / 0.095
            v.co.y *= 1.0 + 0.12 * max(0.0, 1 - u * u) * max(0.0, 1 - w * w)
    if lod == 2:
        G.box('Band', (0.252, 0.12, 0.05), (0, 0, -0.01), 'Red', 'x', drop=((0, 0, 1), (0, 0, -1)))
        return
    G.box('Band', (0.254, 0.124, 0.06), (0, 0, -0.01), 'Red', 'x', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1,
          drop=((0, 0, 1), (0, 0, -1)))
    for s in (-1, 1):
        y = s * 0.063
        G.box(f'CrossV_{s}', (0.016, 0.003, 0.05), (0, y + s * 0.0015, -0.01), 'Cross', 'x', drop=((0, -s, 0),))
        G.box(f'CrossH_{s}', (0.05, 0.003, 0.016), (0, y + s * 0.0016, -0.01), 'Cross', 'x', drop=((0, -s, 0),))
    # zip along the top seam with two pulls
    G.box('Zip', (0.22, 0.012, 0.006), (0, 0, 0.087), 'Zip', 'x')
    if lod == 0:
        for k, x in enumerate((-0.05, 0.03)):
            G.box(f'ZipPull_{k}', (0.008, 0.004, 0.025), (x, -0.008, 0.08), 'Zip', 'z', bevel=0.002)
            G.tube(f'PullCord_{k}', [(x, -0.008, 0.068), (x + 0.004, -0.012, 0.055)], 0.0025, 3, finish='Web')
    # top carry strap
    G.tube('Strap', [(-0.08, 0, 0.085), (-0.06, 0, 0.108), (0.06, 0, 0.108), (0.08, 0, 0.085)], 0.007, (6, 4)[lod],
           radius=0.015 if lod == 0 else 0.0, fsegs=2, finish='Web')
    for s in (-1, 1):
        G.box(f'StrapTab_{s}', (0.03, 0.03, 0.01), (s * 0.08, 0, 0.083), 'Web', 'x')
