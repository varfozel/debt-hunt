# DH_BASE_GENERATOR | BaseGenerator fixed power plant (legacy). Fit box 1.85 x 1.65 x 1.25 (Unity). Skid, enclosure
# with finned radiator + fan grille, fuel filter, guard rails, control panel with indicator and lever, exhaust stack.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from legacy_common import *

ASSET_ID = 'DH_BASE_GENERATOR'
NAME = 'BaseGenerator'
SEED = 711
TEX_SIZE = 2048
EMISSION = True
SLOTS = ['Frame', 'Engine', 'FuelTank', 'Panel', 'Exhaust']
FINISH_TO_SLOT = {'Skid': 'Frame', 'Iron': 'Frame', 'Enamel': 'Engine', 'Cast': 'Engine', 'Rubber': 'Engine', 'Tank': 'FuelTank',
                  'Brass': 'FuelTank', 'Dark': 'Panel', 'Lens': 'Panel', 'Glass': 'Panel', 'Oxide': 'Exhaust'}
CAPS = {'LOD0': 3600, 'LOD1': 1120, 'LOD2': 190}
SPEC_DIMS_UNITY = [1.85, 1.65, 1.25]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.85, 1.25, 1.65)
COLLIDERS = []
ANCHORS = {'Exhaust': ((0.62, 0.3, 1.65), 'exhaust outlet'), 'StatusLens': ((-0.6, -0.56, 1.05), 'status LED (isolated)'),
           'FuelInlet': ((0.55, -0.3, 0.98), 'fuel inlet'), 'FanShaft': ((-0.9, 0.0, 0.7), 'fan shaft normal to grille'),
           'Lever': ((-0.45, -0.58, 0.9), 'parked: lever about X at the switch boss')}
NOTES = ['Slots follow the OBJ groups Frame / Engine / FuelTank / Panel / Exhaust.']


def materials():
    return {'Skid': DM.paint('SRC_Skid', '#1e2120', chip_to='#824D36', chip_amt=1.6), 'Iron': DM.iron('SRC_Iron'),
            'Enamel': DM.paint('SRC_Enamel', '#4a5a3e', chip_to='#5b6466', chip_amt=1.3), 'Cast': DM.paint('SRC_Cast', '#3a3e3c', chip_amt=1.0),
            'Rubber': DM.rubber('SRC_Rubber'), 'Tank': DM.paint('SRC_Tank', '#6a2a1c', chip_to='#4f585a', chip_amt=1.6),
            'Brass': DM.brass('SRC_Brass'), 'Dark': DM.paint('SRC_Dark', '#1a1c1c', chip_amt=0.4),
            'Lens': DM.glass('SRC_Lens', '#1a3a1a', '#3aff6a'), 'Glass': DM.glass('SRC_Glass', '#2a3030'),
            'Oxide': DM.paint('SRC_Oxide', '#5a3a2a', chip_to='#2a2422', chip_amt=1.8)}


def build(lod):
    s = (16, 8, 6)[lod]
    # skid
    for sy in (-1, 1):
        G.box(f'SkidRail_{sy}', (1.85, 0.12, 0.14), (0, sy * 0.5, 0.07), 'Skid', 'x', bevel=0.01 if lod == 0 else 0, drop=((0, 0, -1),))
    if lod < 2:
        for k, x in enumerate((-0.8, 0.0, 0.8)):
            G.box(f'SkidCross_{k}', (0.1, 0.9, 0.08), (x, 0, 0.1), 'Skid', 'y')
    # enclosure + radiator end
    G.box('Enclosure', (1.4, 1.0, 0.95), (0.1, 0, 0.62), 'Enamel', 'x', bevel=0.03 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('Radiator', (0.22, 1.05, 1.05), (-0.71, 0, 0.67), 'Cast', 'y', bevel=0.02 if lod == 0 else 0)
    if lod < 2:
        nf = 14 if lod == 0 else 5
        for k in range(nf):
            z = 0.22 + k * (0.86 / (nf - 1))
            G.box(f'Fin_{k}', (0.03, 0.95, 0.018), (-0.83, 0, z), 'Cast', 'y')
        G.cyl('FanGrille', 0.36, 0.02, (24, 12)[lod], G.T(-0.84, 0, 0.7) @ G.RY90, 'Iron', caps=(False, True))
        if lod == 0:
            for k in range(6):
                G.box(f'FanBlade_{k}', (0.01, 0.06, 0.3), (0, 0, 0), 'Rubber', 'z',
                      mat=G.T(-0.83, 0, 0.7) @ Matrix.Rotation(k * math.pi / 3, 4, 'X') @ G.T(0, 0, 0.15) @ Matrix.Rotation(0.4, 4, 'Z'))
            for k in range(4):
                G.cyl(f'GrilleRing_{k}', 0.09 * (k + 1), 0.012, 24, G.T(-0.855, 0, 0.7) @ G.RY90, 'Iron', caps=(False, False))
    # louvres on the enclosure sides
    if lod == 0:
        for sy in (-1, 1):
            for k in range(6):
                G.box(f'Louvre_{sy}{k}', (0.5, 0.02, 0.03), (0, 0, 0), 'Enamel', 'x',
                      mat=G.T(0.3, sy * 0.505, 0.4 + k * 0.08) @ Matrix.Rotation(sy * math.radians(35), 4, 'X'))
    # fuel tank under/side and filter
    G.cyl('Tank', 0.22, 0.9, s, G.T(0.35, -0.35, 1.25) @ G.RY90, 'Tank', caps=(True, True))
    if lod < 2:
        for k, x in enumerate((0.0, 0.7)):
            G.box(f'TankStrap_{k}', (0.04, 0.46, 0.04), (x, -0.35, 1.25), 'Iron', 'y')
            G.box(f'TankCradle_{k}', (0.06, 0.08, 0.12), (x, -0.35, 1.06), 'Iron', 'z')
        G.lathe('FuelInlet', [(0.0, 0.0), (0.04, 0.0), (0.04, 0.05), (0.05, 0.06), (0.0, 0.07)], (12, 8)[lod],
                G.T(0.55, -0.35, 1.46), 'Brass')
        G.cyl('Filter', 0.05, 0.16, (12, 8)[lod], G.T(0.45, 0.35, 1.18), 'Brass')
        G.tube('FuelLine', [(0.45, 0.35, 1.1), (0.45, 0.2, 1.08), (0.3, 0.0, 1.08)], 0.01, 6, radius=0.05, fsegs=2, finish='Rubber')
    # control panel on the front (-Y)
    G.box('PanelBox', (0.5, 0.12, 0.4), (-0.4, -0.56, 0.95), 'Dark', 'x', bevel=0.012 if lod == 0 else 0)
    G.lathe('StatusLens', [(0.0, 0.0), (0.025, 0.0), (0.022, 0.012), (0.0, 0.016)], (12, 6, 4)[lod],
            G.T(-0.6, -0.62, 1.05) @ G.RX90, 'Lens')
    if lod < 2:
        G.box('Lever', (0.03, 0.03, 0.14), (-0.45, -0.64, 0.9), 'Iron', 'z', bevel=0.006 if lod == 0 else 0,
              rot=Matrix.Rotation(0.4, 4, 'X'))
        for k in range(2):
            G.lathe(f'Gauge_{k}', [(0.0, 0.0), (0.04, 0.0), (0.04, 0.012), (0.0, 0.012)], (14, 8)[lod],
                    G.T(-0.32 + k * 0.1, -0.62, 1.06) @ G.RX90, 'Glass')
    # guard rail along the top + exhaust stack with rain cap
    if lod < 2:
        G.tube('Guard', [(-0.55, -0.45, 1.1), (-0.55, -0.45, 1.5), (0.75, -0.45, 1.5), (0.75, -0.45, 1.1)], 0.02, (8, 5)[lod],
               radius=0.08 if lod == 0 else 0.0, fsegs=3, finish='Iron')
    G.cyl('Stack', 0.06, 0.6, s, G.T(0.62, 0.3, 1.35), 'Oxide')
    G.box('RainCap', (0.16, 0.16, 0.012), (0.62, 0.3, 1.648), 'Oxide', 'x', rot=Matrix.Rotation(0.35, 4, 'X'))
