# DH_KIT_WINDOW | KitWindow rural divided light. Unity 3.0 x 3.0 x 0.32. Glass rectangle 1.53 x 1.29 at Y 1.70 kept.
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_KIT_WINDOW'
NAME = 'KitWindow'
SEED = 61
MODE = 'trim'
SPLASH = True
SLOTS = ['Heartwood', 'Oak', 'Glazing']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Glass': 'Glazing', 'Iron': 'Oak'}
CAPS = {'LOD0': 950, 'LOD1': 340, 'LOD2': 66}
SPEC_DIMS_UNITY = [3.0, 3.0, 0.32]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitWindow.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 3.0, 0.32], 'center': [0, 1.5, 0]}]
ANCHORS = {'Latch': ((0.0, -0.045, 1.70), 'lock at central rail (optional latch axis Z)'),
           'GlassCentre': ((0.0, -0.01, 1.70), 'glass rectangle centre 1.53 x 1.29')}
NOTES = ['Glass is its own slot (Glazing) as a closed thin pane; frame, sill and siding share Heartwood/Oak trim sheets.']
INTEGRATION = ['Swap KitWindow render mesh only; keep wall BoxCollider.', 'Glazing slot expects a transparent/translucent URP material.']
VARIANT_NOTES = {'V02': ['B: one pane boarded over, short replacement clapboard, chipped sill horn.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = K.wood_mats('Heartwood', 'Oak')
    m['Glass'] = DM.glass('SRC_Glass', '#22302f')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def build(lod):
    r = random.Random(21 if VAR == 'V01' else 22)
    if lod == 2:
        G.box('WallL', (0.64, 0.2, 3.0), (-1.18, 0, 1.5), 'Heartwood', 'z', drop=((0, 0, -1), (1, 0, 0)))
        G.box('WallR', (0.64, 0.2, 3.0), (1.18, 0, 1.5), 'Heartwood', 'z', drop=((0, 0, -1), (-1, 0, 0)))
        G.box('WallLow', (1.72, 0.2, 0.94), (0, 0, 0.47), 'Heartwood', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)))
        G.box('WallUp', (1.72, 0.2, 0.54), (0, 0, 2.73), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
        G.box('Sill', (1.84, 0.32, 0.12), (0, 0, 1.0), 'Oak', 'x', drop=((0, 0, -1),))
        G.box('Glass', (1.6, 0.006, 1.36), (0, -0.01, 1.70), 'Glass', 'x', drop=((0, 1, 0),))
        return
    # cores
    G.box('CoreL', (0.64, 0.2, 3.0), (-1.18, 0, 1.5), 'Heartwood', 'z', drop=((0, 0, -1),))
    G.box('CoreR', (0.64, 0.2, 3.0), (1.18, 0, 1.5), 'Heartwood', 'z', drop=((0, 0, -1),))
    G.box('CoreLow', (1.72, 0.2, 0.94), (0, 0, 0.47), 'Heartwood', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)))
    G.box('CoreUp', (1.72, 0.2, 0.54), (0, 0, 2.73), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    if lod == 0:
        K.lap_boards('LapLow', -1.5, 1.5, 0.0, 0.94, -0.10, -1, 'Heartwood', lod, board_h=0.19, rng=r, warp=0.002)
        K.lap_boards('LapL', -1.5, -0.86, 0.94, 2.46, -0.10, -1, 'Heartwood', lod, board_h=0.22, rng=r, warp=0.002)
        K.lap_boards('LapR', 0.86, 1.5 if VAR == 'V01' else 1.38, 0.94, 2.46, -0.10, -1, 'Heartwood', lod,
                     board_h=0.22, rng=r, warp=0.002)
        if VAR == 'V02':
            G.box('LapPatch', (0.12, 0.02, 0.22), (1.44, -0.11, 1.6), 'Oak', 'x', drop=((0, 1, 0),))
        K.lap_boards('LapUp', -1.5, 1.5, 2.46, 3.0, -0.10, -1, 'Heartwood', lod, board_h=0.18, rng=r, warp=0.002)
    # deep reveal liners
    for s in (-1, 1):
        G.box(f'Jamb_{s}', (0.06, 0.30, 1.52), (s * 0.83, 0, 1.70), 'Oak', 'z', drop=())
        G.box(f'Casing_{s}', (0.09, 0.025, 1.58), (s * 0.905, -0.1375 + (0.0 if lod == 0 else 0.0), 1.79), 'Oak', 'z',
              bevel=0.004 if lod == 0 else 0, sel='z', drop=((0, 1, 0),))
    G.box('HeadLiner', (1.60, 0.30, 0.06), (0, 0, 2.43), 'Oak', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    G.box('HeadCasing', (1.99, 0.025, 0.12), (0, -0.1375, 2.52), 'Oak', 'x', drop=((0, 1, 0),))
    if lod == 0:
        G.prism('DripCap', [(-0.15, 2.58), (-0.125, 2.58), (-0.125, 2.62), (-0.15, 2.595)], 'x', -1.02, 1.02, 'Oak', 'x')
    sill = [(-0.16, 0.995), (-0.16, 1.03), (-0.10, 1.06), (0.16, 1.06), (0.16, 0.94), (-0.13, 0.94)]
    if lod == 0:
        x0 = -0.92 if VAR == 'V01' else -0.86
        G.prism('Sill', sill, 'x', x0, 0.92, 'Oak', 'x')
        if VAR == 'V02':
            G.prism('SillChip', [(-0.05, 1.0), (0.16, 1.0), (0.16, 1.06), (-0.05, 1.06)], 'x', -0.92, -0.86, 'Oak', 'x')
    else:
        G.box('Sill', (1.84, 0.32, 0.12), (0, 0, 1.0), 'Oak', 'x')
    K.glazed_sash('Sash', 0.0, 1.70, 1.53, 1.29, -0.04, 0.05, 'Oak', 'Glass', lod, cols=3, rows=2, stile=0.035)
    if lod == 0:
        G.box('Latch', (0.06, 0.012, 0.03), (0, -0.046, 1.70), 'Iron', 'x', bevel=0.003)
        G.cyl('LatchPin', 0.007, 0.012, 6, G.T(0.02, -0.055, 1.70) @ G.RX90, 'Iron', caps=(False, True))
        if VAR == 'V02':
            ang = math.radians(28)
            G.box('BoardedPane', (0.62, 0.018, 0.12), (0, 0, 0), 'Oak', 'x', bevel=0.003,
                  mat=G.T(0.51, -0.06, 2.02) @ Matrix.Rotation(ang, 4, 'Y'))
            G.box('BoardedPane2', (0.52, 0.018, 0.11), (0, 0, 0), 'Oak', 'x', bevel=0.003,
                  mat=G.T(0.51, -0.075, 2.0) @ Matrix.Rotation(-ang, 4, 'Y'))
