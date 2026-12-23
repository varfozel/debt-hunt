# DH_BASE_TERMINAL | BaseTerminal legacy payment kiosk. Fit box 1.28 x 1.82 x 0.74 (Unity). Steel cabinet with hooded
# CRT, keypad shelf, aerial and cable gland; cold-glow screen slot (emission).
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from legacy_common import *

ASSET_ID = 'DH_BASE_TERMINAL'
NAME = 'BaseTerminal'
SEED = 713
TEX_SIZE = 2048
EMISSION = True
SLOTS = ['CabinetMetal', 'DarkTrim', 'Screen']
FINISH_TO_SLOT = {'Cabinet': 'CabinetMetal', 'Iron': 'CabinetMetal', 'Dark': 'DarkTrim', 'Rubber': 'DarkTrim', 'Key': 'DarkTrim',
                  'Screen': 'Screen', 'Glass': 'Screen'}
CAPS = {'LOD0': 3600, 'LOD1': 1120, 'LOD2': 190}
SPEC_DIMS_UNITY = [1.28, 1.82, 0.74]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.28, 0.74, 1.82)
COLLIDERS = []
ANCHORS = {'Screen': ((0.0, -0.32, 1.35), 'screen centre'), 'Keypad': ((0.0, -0.36, 1.0), 'keypad'),
           'Antenna': ((0.443, 0.1, 1.81), 'aerial tip (tilts about X at the base)')}
NOTES = ['Slots follow the OBJ groups CabinetMetal / DarkTrim / Screen.']


def materials():
    return {'Cabinet': DM.paint('SRC_Cabinet', '#5a6258', chip_to='#824D36', chip_amt=1.6), 'Iron': DM.iron('SRC_Iron'),
            'Dark': DM.paint('SRC_Dark', '#1a1c1c', chip_amt=0.4), 'Rubber': DM.rubber('SRC_Rubber'),
            'Key': DM.paint('SRC_Key', '#c8c0a8', chip_amt=0.3, rough=(0.4, 0.6)),
            'Screen': DM.glass('SRC_Screen', '#0e2a26', '#4ac8a8'), 'Glass': DM.glass('SRC_Glass', '#2a3030')}


def build(lod):
    s = (12, 8, 6)[lod]
    G.box('Plinth', (0.9, 0.6, 0.1), (0, 0, 0.05), 'Dark', 'x', drop=((0, 0, -1),))
    G.box('Cabinet', (0.8, 0.55, 1.0), (0, 0.02, 0.6), 'Cabinet', 'z', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('Head', (1.1, 0.6, 0.55), (0, 0.0, 1.38), 'Cabinet', 'x', bevel=0.03 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    # hood over the CRT
    G.box('Hood', (1.2, 0.3, 0.04), (0, -0.33, 1.67), 'Cabinet', 'x', bevel=0.008 if lod == 0 else 0, rot=Matrix.Rotation(0.15, 4, 'X'))
    for sx in (-1, 1):
        G.box(f'HoodSide_{sx}', (0.03, 0.3, 0.46), (sx * 0.58, -0.32, 1.42), 'Cabinet', 'y')
    G.box('Bezel', (0.62, 0.04, 0.42), (0, -0.31, 1.38), 'Dark', 'x', bevel=0.02 if lod == 0 else 0)
    G.box('Screen', (0.52, 0.02, 0.34), (0, -0.33, 1.38), 'Screen', 'x', bevel=0.03 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    # keypad shelf
    G.box('Shelf', (0.7, 0.22, 0.04), (0, -0.36, 1.0), 'Dark', 'x', bevel=0.008 if lod == 0 else 0, rot=Matrix.Rotation(-0.2, 4, 'X'))
    if lod == 0:
        for i in range(4):
            for j in range(3):
                G.box(f'Key_{i}{j}', (0.035, 0.035, 0.015), (0, 0, 0), 'Key', 'x', bevel=0.004,
                      mat=G.T(-0.08 + j * 0.05, -0.4 + i * 0.045, 1.03 + i * 0.009) @ Matrix.Rotation(-0.2, 4, 'X'))
        G.box('CardSlot', (0.12, 0.01, 0.02), (0.22, -0.27, 0.85), 'Dark', 'x')
        for k in range(5):
            G.box(f'Vent_{k}', (0.5, 0.01, 0.02), (0, -0.255, 0.35 + k * 0.05), 'Dark', 'x')
    # aerial + cable gland
    G.cyl('AerialBase', 0.03, 0.05, s, G.T(0.4, 0.1, 1.68), 'Iron')
    G.cyl('Aerial', 0.006, 0.12, (6, 4, 3)[lod], G.T(0.42, 0.1, 1.755) @ Matrix.Rotation(0.4, 4, 'Y'), 'Iron')
    if lod < 2:
        G.lathe('Gland', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.03), (0.02, 0.05), (0.0, 0.05)], (10, 6)[lod],
                G.T(0.25, 0.285, 0.2) @ G.RX90.inverted(), 'Iron')
        G.tube('Cable', [(0.25, 0.315, 0.2), (0.25, 0.33, 0.12), (0.25, 0.33, 0.02), (0.1, 0.33, 0.016)], 0.015, 6, radius=0.04, fsegs=2,
               finish='Rubber')
