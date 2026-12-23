# DH_LOOT_OLD_TOOLS | Loot_OldTools abandoned mechanic roll. Envelope 0.45 x 0.22 x 0.28 (collider), centred pivot.
# Tied canvas tool roll lying on its side, offset spanner jaws and pliers sticking out of the ends, leather strap + buckle.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_LOOT_OLD_TOOLS'
NAME = 'Loot_OldTools'
SEED = 601
TEX_SIZE = 1024
SLOTS = ['Mat_Loot_OldTools']
FINISH_TO_SLOT = {'Canvas': 'Mat_Loot_OldTools', 'Iron': 'Mat_Loot_OldTools', 'Steel': 'Mat_Loot_OldTools',
                  'Leather': 'Mat_Loot_OldTools', 'Brass': 'Mat_Loot_OldTools', 'Oxide': 'Mat_Loot_OldTools'}
CAPS = {'LOD0': 1800, 'LOD1': 540, 'LOD2': 100}
SPEC_DIMS_UNITY = [0.45, 0.22, 0.28]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.45, 0.28, 0.22)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.45, 0.22, 0.28], 'center': [0, 0, 0]}]
ANCHORS = {'GripStrap': ((0.0, -0.02, 0.09), 'grip on strap (metadata)')}
NOTES = ['Single existing material (three slots of the same material collapse to one); distinct "tool roll" silhouette for the trade lineup.']


def materials():
    return {'Canvas': DM.cloth('SRC_Canvas', '#736F51', weave=260.0, wear=0.8, dirt='#2a2418'),
            'Iron': DM.iron('SRC_Iron'), 'Steel': DM.iron('SRC_Steel', '#6e7578', '#8c9396', rust_amt=0.6),
            'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.5),
            'Leather': DM.cloth('SRC_Leather', '#4a2c1c', weave=40.0, rough=(0.4, 0.7), wear=0.9), 'Brass': DM.brass('SRC_Brass')}


def build(lod):
    seg = {0: 16, 1: 10, 2: 6}[lod]
    R = 0.075
    o = G.cyl('Roll', R, 0.34, seg, G.T(0, 0, -0.11 + R) @ G.RY90, 'Canvas', caps=(True, True))
    for v in o.data.vertices:
        v.co.y *= 1.25
        v.co.z = -0.11 + R + (v.co.z + 0.11 - R) * 0.9
    if lod < 2:
        # rolled flap edge spiralling on the ends
        for s in (-1, 1):
            G.cyl(f'Flap_{s}', R * 0.9, 0.01, seg, G.T(s * 0.172, 0, -0.11 + R) @ G.RY90, 'Canvas')
        # tools sticking out of the ends
        G.box('SpannerShaft', (0.1, 0.02, 0.006), (0.21, 0.02, -0.03), 'Steel', 'x', bevel=0.002 if lod == 0 else 0)
        jaw = [(0, -0.02), (0.03, -0.03), (0.045, -0.012), (0.02, -0.006), (0.02, 0.006), (0.045, 0.012), (0.03, 0.03), (0, 0.02)]
        G.prism('SpannerJaw', [(0.255 - 0.03 + a, 0.02 + b) for a, b in jaw], 'z', -0.033, -0.027, 'Steel', 'x')
        for k, a in enumerate((-0.15, 0.15)):
            G.box(f'Plier_{k}', (0.09, 0.012, 0.012), (0, 0, 0), 'Oxide', 'x',
                  mat=G.T(-0.21, -0.02 + 0.012 * k, -0.04) @ Matrix.Rotation(a, 4, 'Z'))
        G.box('PlierHead', (0.04, 0.02, 0.014), (-0.255, -0.015, -0.04), 'Iron', 'x', bevel=0.003 if lod == 0 else 0)
        G.cyl('ScrewdriverHandle', 0.012, 0.06, (8, 6)[lod], G.T(0.19, -0.05, -0.06) @ G.RY90, 'Oxide')
    # strap + buckle around the roll
    for k, x in enumerate((-0.09, 0.09) if lod < 2 else (0.0,)):
        n = (14, 8, 6)[lod]
        pts = [(x, (R * 1.25 + 0.006) * math.cos(2 * math.pi * j / n), -0.11 + R + (R * 0.9 + 0.006) * math.sin(2 * math.pi * j / n))
               for j in range(n)]
        G.tube(f'Strap_{k}', pts, 0.008, 4 if lod == 0 else 3, closed=True, finish='Leather')
        if lod == 0:
            G.box(f'Buckle_{k}', (0.028, 0.006, 0.026), (x, -(R * 1.25 + 0.012), -0.11 + R + 0.02), 'Brass', 'x', bevel=0.003)
    if lod == 0:
        G.tube('StrapTail', [(0.09, -(R * 1.25 + 0.014), -0.11 + R + 0.005), (0.11, -0.12, -0.08), (0.13, -0.13, -0.105)], 0.007, 4,
               radius=0.02, fsegs=2, finish='Leather')
