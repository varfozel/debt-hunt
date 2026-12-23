# DH_DEFIBRILLATOR | Defibrillator rescue case (pickup Visual). Unity 0.4 x 0.2333 x 0.1996, pivot = collider centre.
# Impact shell with paddle recesses, two paddles clipped in, coiled lead tucked, green status slit (ColdGlow).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_DEFIBRILLATOR'
NAME = 'Defibrillator'
SEED = 313
TEX_SIZE = 2048
EMISSION = True
PIVOT = 'centre'
FIT_MAX = 0.1
SLOTS = ['Mat_DefibBody', 'Mat_GearDark', 'Mat_DefibPads']
FINISH_TO_SLOT = {'Shell': 'Mat_DefibBody', 'Rubber': 'Mat_GearDark', 'Dark': 'Mat_GearDark', 'Iron': 'Mat_GearDark',
                  'Pads': 'Mat_DefibPads', 'Glow': 'Mat_DefibPads', 'Label': 'Mat_DefibBody'}
CAPS = {'LOD0': 3800, 'LOD1': 1140, 'LOD2': 196}
SPEC_DIMS_UNITY = [0.4, 0.23333, 0.19963]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.4, 0.19963, 0.23333)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.4, 0.24, 0.3], 'center': [0, 0, 0]}]
ANCHORS = {'PaddleGrip_L': ((-0.1, -0.02, 0.105), 'paddle grip'), 'PaddleGrip_R': ((0.1, -0.02, 0.105), 'paddle grip'),
           'ChargeLED': ((0.12, -0.1, 0.04), 'charge LED / status slit'), 'Grip': ((0.0, 0.0, 0.11), 'carry handle (metadata)')}
NOTES = ['Paddles parked in their clips, leads tucked; status slit is a small green emission mask (no light).',
         'Codex: check import axes against the Visual child (OBJ source, child scale 0.7407).']
INTEGRATION = ['Replace the Visual mesh only; keep BoxCollider.']


def materials():
    return {'Shell': DM.paint('SRC_Shell', '#c8bfa0', chip_to='#5a5a50', chip_amt=0.8, rough=(0.4, 0.6), dirt='#3a3428'),
            'Label': DM.paint('SRC_Label', '#a82a20', chip_amt=0.5, rough=(0.4, 0.6)),
            'Rubber': DM.rubber('SRC_Rubber', '#1e1f1e'), 'Dark': DM.paint('SRC_Dark', '#232624', chip_amt=0.3),
            'Iron': DM.iron('SRC_Iron', '#7c8486', '#949c9e', rust_amt=0.3),
            'Pads': DM.paint('SRC_Pads', '#d8d0b8', chip_amt=0.2, rough=(0.6, 0.8)),
            'Glow': DM.glass('SRC_Glow', '#1a4a2a', '#3aff7a')}


def build(lod):
    s = (16, 8, 6)[lod]
    hx, hy, hz = 0.2, 0.0998, 0.11667
    # shell: lower tub + lid, rubber bumpers at the corners
    G.box('Tub', (0.38, 0.19, 0.12), (0, 0, -0.045), 'Shell', 'x', bevel=0.02 if lod == 0 else 0.01, segs=3 if lod == 0 else 1)
    G.box('Lid', (0.37, 0.18, 0.05), (0, 0, 0.04), 'Shell', 'x', bevel=0.018 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    if lod == 2:
        G.box('Handle', (0.16, 0.03, 0.04), (0, 0, 0.09), 'Dark', 'x')
        return
    for sx in (-1, 1):
        for sy in (-1, 1):
            G.box(f'Bumper_{sx}{sy}', (0.04, 0.04, 0.17), (sx * 0.18, sy * 0.0798, -0.0167), 'Rubber', 'z',
                  bevel=0.012 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('Seam', (0.384, 0.194, 0.008), (0, 0, 0.012), 'Dark', 'x', bevel=0.004 if lod == 0 else 0)
    # paddle recesses with paddles
    for sx in (-1, 1):
        x = sx * 0.1
        G.box(f'Recess_{sx}', (0.13, 0.11, 0.006), (x, -0.01, 0.063), 'Dark', 'x', drop=((0, 0, -1),))
        G.lathe(f'PaddlePad_{sx}', [(0.0, 0.0), (0.045, 0.0), (0.048, 0.006), (0.044, 0.012), (0.0, 0.012)], s,
                G.T(x, -0.01, 0.064), 'Pads')
        G.lathe(f'PaddleBody_{sx}', [(0.0, 0.0), (0.04, 0.0), (0.03, 0.02), (0.018, 0.03), (0.0, 0.032)], s,
                G.T(x, -0.01, 0.075), 'Dark')
        G.box(f'PaddleGrip_{sx}', (0.075, 0.03, 0.025), (x, -0.01, 0.104), 'Rubber', 'x', bevel=0.01 if lod == 0 else 0, segs=2 if lod == 0 else 1)
        if lod == 0:
            G.box(f'Clip_{sx}', (0.012, 0.03, 0.03), (x + sx * 0.055, -0.01, 0.08), 'Iron', 'z', bevel=0.003)
            G.box(f'Trigger_{sx}', (0.012, 0.012, 0.01), (x + 0.02, -0.01, 0.12), 'Label', 'x', bevel=0.002)
    # carry handle
    G.tube('Handle', [(-0.07, 0.065, 0.066), (-0.06, 0.065, 0.1), (0.06, 0.065, 0.1), (0.07, 0.065, 0.066)], 0.011,
           (8, 5)[lod], radius=0.02, fsegs=2, finish='Dark')
    # front panel: status slit, button, label
    G.box('Panel', (0.2, 0.004, 0.06), (0.05, -0.0975, -0.05), 'Dark', 'x', drop=((0, 1, 0),))
    G.box('StatusSlit', (0.06, 0.003, 0.008), (0.12, -0.1, -0.03), 'Glow', 'x', drop=((0, 1, 0),))
    G.lathe('Button', [(0.0, 0.0), (0.016, 0.0), (0.016, 0.006), (0.012, 0.008), (0.0, 0.008)], (12, 6)[lod],
            G.T(0.0, -0.0995, -0.055) @ G.RX90, 'Label')
    if lod == 0:
        G.box('LabelCross', (0.05, 0.002, 0.012), (-0.12, -0.097, -0.05), 'Label', 'x', drop=((0, 1, 0),))
        G.box('LabelCross2', (0.012, 0.002, 0.05), (-0.12, -0.097, -0.05), 'Label', 'x', drop=((0, 1, 0),))
        # coiled lead tucked along the back
        pts = []
        for k in range(25):
            a = k / 24 * 2 * math.pi * 3
            pts.append((-0.15 + k * 0.0125, 0.082 + 0.008 * math.sin(a), 0.07 + 0.008 * math.cos(a)))
        G.tube('Lead', pts, 0.0035, 5, finish='Rubber')
        for sx in (-1, 1):
            G.box(f'Latch_{sx}', (0.03, 0.012, 0.035), (sx * 0.12, -0.099, 0.012), 'Iron', 'x', bevel=0.003)
