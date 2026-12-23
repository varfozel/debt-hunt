# DH_LOOT_MILITARY_CASE | Loot_MilitaryCase field issue hard case. Envelope 0.48 x 0.22 x 0.34, centred pivot.
# Squat reinforced instrument case: ribbed shell halves, clipped corners, gasket seam, twin clasps, folded handle.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_LOOT_MILITARY_CASE'
NAME = 'Loot_MilitaryCase'
SEED = 607
TEX_SIZE = 1024
SLOTS = ['Mat_Loot_MilitaryCase']
FINISH_TO_SLOT = {k: 'Mat_Loot_MilitaryCase' for k in ('Shell', 'Rubber', 'Iron', 'Label')}
CAPS = {'LOD0': 2200, 'LOD1': 680, 'LOD2': 124}
SPEC_DIMS_UNITY = [0.48, 0.22, 0.34]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.48, 0.34, 0.22)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.48, 0.22, 0.34], 'center': [0, 0, 0]}]
ANCHORS = {'Handle': ((0.0, -0.0, 0.11), 'folded handle centre (metadata grip)'),
           'LidSeam': ((0.0, 0.17, 0.01), 'parked: lid hinge X at the upper rear seam')}
NOTES = ['Olive drab shell with stencil-free plate; distinct squat case silhouette.']


def materials():
    return {'Shell': DM.paint('SRC_Shell', '#4a5236', chip_to='#2a2c2a', chip_amt=1.4, rough=(0.45, 0.7)),
            'Rubber': DM.rubber('SRC_Rubber'), 'Iron': DM.iron('SRC_Iron', '#5a5e5c', '#70746f', rust_amt=0.8),
            'Label': DM.paint('SRC_Label', '#b8b098', chip_amt=0.4)}


def half(name, z0, z1, lod):
    return G.box(name, (0.46, 0.32, z1 - z0), (0, 0, (z0 + z1) / 2), 'Shell', 'x', bevel=0.03 if lod == 0 else 0.015,
                 segs=3 if lod == 0 else 1, sel=lambda e: True)


def build(lod):
    half('Base', -0.11, 0.0, lod)
    half('Lid', 0.004, 0.09, lod)
    if lod == 2:
        G.box('Handle', (0.12, 0.03, 0.02), (0, 0, 0.1), 'Rubber', 'x')
        return
    G.box('Gasket', (0.455, 0.315, 0.008), (0, 0, 0.002), 'Rubber', 'x', drop=((0, 0, 1), (0, 0, -1)))
    if lod == 0:
        # moulded ribs on the lid and sides
        for k, x in enumerate((-0.12, 0.0, 0.12)):
            G.box(f'LidRib_{k}', (0.03, 0.28, 0.012), (x, 0, 0.096), 'Shell', 'y', bevel=0.005)
        for s in (-1, 1):
            G.box(f'SideRib_{s}', (0.4, 0.012, 0.03), (0, s * 0.163, -0.06), 'Shell', 'x', bevel=0.005)
        # clipped corner guards
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.box(f'Corner_{sx}{sy}', (0.035, 0.035, 0.2), (sx * 0.22, sy * 0.15, -0.01), 'Iron', 'z', bevel=0.008, segs=1)
        G.box('Plate', (0.1, 0.002, 0.04), (0.12, -0.161, -0.05), 'Label', 'x', drop=((0, 1, 0),))
    # twin clasps on the front (-Y)
    for s in (-1, 1):
        x = s * 0.13
        G.box(f'ClaspBase_{s}', (0.05, 0.012, 0.05), (x, -0.165, -0.015), 'Iron', 'x', bevel=0.004 if lod == 0 else 0)
        G.box(f'ClaspLever_{s}', (0.04, 0.012, 0.06), (x, -0.172, 0.015), 'Iron', 'z', bevel=0.004 if lod == 0 else 0)
    # folded handle on the lid
    G.tube('Handle', [(-0.07, 0, 0.096), (-0.06, -0.03, 0.105), (0.06, -0.03, 0.105), (0.07, 0, 0.096)], 0.009, (8, 5)[lod],
           radius=0.015 if lod == 0 else 0.0, fsegs=2, finish='Rubber')
    for s in (-1, 1):
        G.box(f'HandleMount_{s}', (0.025, 0.03, 0.012), (s * 0.075, 0, 0.096), 'Iron', 'x', bevel=0.003 if lod == 0 else 0)
    # rear hinges
    for s in (-1, 1):
        G.cyl(f'Hinge_{s}', 0.008, 0.06, (8, 5)[lod], G.T(s * 0.12, 0.163, 0.002) @ G.RY90, 'Iron')
