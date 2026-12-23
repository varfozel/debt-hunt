# DH_FLARE | Flare signal tube (pickup Visual). Envelope 0.12847 x 0.52 x 0.12847, centred, vertical Y with the hot
# end up. Wax-paper grip below the middle, red knurled cap on top, perforated striker band, sooted crown. Effects stay
# separate (none exported).
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_FLARE'
NAME = 'Flare'
SEED = 647
TEX_SIZE = 1024
DIM_WITHIN = True
FIT_MAX = 0.1
SLOTS = ['Mat_FlareCap', 'Mat_FlareBody']
FINISH_TO_SLOT = {'Cap': 'Mat_FlareCap', 'Soot': 'Mat_FlareCap', 'Body': 'Mat_FlareBody', 'Paper': 'Mat_FlareBody',
                  'Striker': 'Mat_FlareBody', 'Brass': 'Mat_FlareCap'}
CAPS = {'LOD0': 1350, 'LOD1': 400, 'LOD2': 68}
SPEC_DIMS_UNITY = [0.12847, 0.52, 0.12847]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.12847, 0.12847, 0.52)
COLLIDERS = [{'type': 'CapsuleCollider', 'center': [0, 0, 0], 'radius': 0.07, 'height': 0.56, 'direction': 'Y'}]
ANCHORS = {'Ignition': ((0.0, 0.0, 0.26), 'ignition end (+Y)'), 'Grip': ((0.0, 0.0, -0.09), 'grip below the middle (metadata)')}
NOTES = ['Hot end at Unity +Y; the cap is parked on (slides +Y when used).']


def materials():
    return {'Body': DM.paint('SRC_Body', '#b8301c', chip_to='#3a2a20', chip_amt=0.8, rough=(0.45, 0.65)),
            'Paper': DM.cloth('SRC_Paper', '#c8b88a', weave=400.0, rough=(0.35, 0.55), wear=0.6),
            'Cap': DM.paint('SRC_Cap', '#8a1a12', chip_amt=0.6, rough=(0.4, 0.6)),
            'Soot': DM.paint('SRC_Soot', '#1a1614', chip_amt=0.2, rough=(0.8, 0.95)),
            'Striker': DM.stone('SRC_Striker', base='#3a3430', rough=(0.8, 0.95)), 'Brass': DM.brass('SRC_Brass')}


def build(lod):
    s = (20, 10, 6)[lod]
    r = 0.022
    G.cyl('Tube', r, 0.42, s, G.T(0, 0, -0.04), 'Body', caps=(True, False))
    G.cyl('Grip', r + 0.004, 0.17, s, G.T(0, 0, -0.165), 'Paper', caps=(True, True) if lod < 2 else (True, False))
    if lod < 2:
        G.cyl('Striker', r + 0.002, 0.03, s, G.T(0, 0, 0.13), 'Striker', caps=(False, False))
        G.lathe('Crown', [(r, 0.17), (r * 0.95, 0.18), (r * 0.5, 0.19), (0.0, 0.192)], s, Matrix(), 'Soot')
    # knurled cap over the crown, parked on
    G.lathe('Cap', [(0.0, 0.26), (r + 0.006, 0.26), (r + 0.007, 0.25), (r + 0.007, 0.16), (r + 0.004, 0.155), (r + 0.002, 0.155)]
            if lod < 2 else [(0.0, 0.26), (r + 0.007, 0.25), (r + 0.007, 0.16)], s, Matrix(), 'Cap')
    if lod == 0:
        for k in range(16):
            a = 2 * math.pi * k / 16
            G.box(f'Knurl_{k}', (0.003, 0.004, 0.08), (0, 0, 0), 'Cap', 'z',
                  mat=G.T((r + 0.008) * math.cos(a), (r + 0.008) * math.sin(a), 0.2) @ Matrix.Rotation(a, 4, 'Z'))
        G.cyl('Band', r + 0.0045, 0.01, s, G.T(0, 0, -0.07), 'Brass', caps=(False, False))
        G.cyl('Lanyard', r + 0.0045, 0.006, s, G.T(0, 0, -0.24), 'Brass', caps=(False, False))
