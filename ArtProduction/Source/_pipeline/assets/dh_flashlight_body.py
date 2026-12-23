# DH_FLASHLIGHT_BODY | FlashlightBody shoulder search torch housing (NEW, render-only). Envelope 0.055 x 0.055 x 0.165,
# pivot at the front lens centre, beam +Z (model +Y), body extends to -Z. Black ribbed alloy tube, asymmetric rubber
# switch, recessed reflector behind a narrow bezel, shoulder clip. No lamp or light exported.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_FLASHLIGHT_BODY'
NAME = 'FlashlightBody'
SEED = 661
TEX_SIZE = 1024
PIVOT = 'free'
PIVOT_NOTE = 'Front lens centre at the origin (beam origin); housing extends to Unity -Z.'
FIT = False
DIM_WITHIN = True
SLOTS = ['Iron', 'Rubber', 'Glass']
FINISH_TO_SLOT = {'Alloy': 'Iron', 'Iron': 'Iron', 'Reflector': 'Iron', 'Rubber': 'Rubber', 'Glass': 'Glass'}
CAPS = {'LOD0': 1800, 'LOD1': 510, 'LOD2': 110}
SPEC_DIMS_UNITY = [0.055, 0.055, 0.165]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.055, 0.165, 0.055)
COLLIDERS = []
ANCHORS = {'LensCentre': ((0, 0, 0), 'beam origin'), 'Clip': ((0.0, -0.09, -0.022), 'shoulder clip')}
NOTES = ['Glass is its own slot; reflector is a recessed metallic cone (no emission).']
INTEGRATION = ['Codex: parent under the existing FPS / remote mounts at the beam origin; check near-clip in first person and that the housing never blocks its own beam.']


def materials():
    return {'Alloy': DM.paint('SRC_Alloy', '#1c1e1e', chip_to='#8a9294', chip_amt=1.2, rough=(0.35, 0.55)),
            'Iron': DM.iron('SRC_Iron', '#6e7578', '#8c9396', rust_amt=0.2),
            'Reflector': DM.iron('SRC_Reflector', '#c8ccce', '#e0e4e6', rust_amt=0.0),
            'Rubber': DM.rubber('SRC_Rubber'), 'Glass': DM.glass('SRC_Glass', '#3a4448')}


def build(lod):
    s = {0: 20, 1: 12, 2: 8}[lod]
    R = 0.0215
    # head (wider) + body tube, front at y = 0
    G.lathe('Head', [(0.0225, -0.0), (0.0235, -0.004), (0.0235, -0.03), (0.019, -0.045), (0.016, -0.05)][::-1], s,
            G.RX90.inverted(), 'Alloy') if False else \
        G.tube('Head', [(0, -0.002, 0), (0, -0.032, 0), (0, -0.048, 0)], [0.0255, 0.0255, 0.0185], s, finish='Alloy', caps=False)
    G.tube('Body', [(0, -0.048, 0), (0, -0.165, 0)], [0.0175, 0.0175], s, finish='Alloy', caps=True)
    if lod < 2:
        # bezel ring, glass, recessed reflector
        G.tube('Bezel', [(0, 0.0, 0), (0, -0.004, 0)], [0.0275, 0.0275], s, finish='Iron', caps=False)
        G.lathe('BezelFace', [(0.0215, 0.0), (0.0275, 0.0)], s, Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Iron')
        G.lathe('Reflector', [(0.004, -0.02), (0.021, -0.003)], s, Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Reflector')
        G.cyl('Lens', 0.0213, 0.001, s, G.T(0, -0.0015, 0) @ G.RX90.inverted(), 'Glass', caps=(False, True))
    else:
        G.cyl('Lens', 0.0255, 0.001, s, G.T(0, -0.0005, 0) @ G.RX90.inverted(), 'Glass', caps=(False, True))
    if lod == 0:
        # grip ribs along the body
        for k in range(8):
            G.cyl(f'Rib_{k}', 0.0185, 0.004, s, G.T(0, -0.07 - k * 0.011, 0) @ G.RX90, 'Alloy', caps=(False, False))
        # tail cap knurl
        G.tube('Tail', [(0, -0.155, 0), (0, -0.165, 0)], [0.0185, 0.018], s, finish='Iron', caps=True)
    # asymmetric switch boot on the +Z (top) side
    G.box('SwitchBase', (0.016, 0.022, 0.006), (0.004, -0.06, 0.0185), 'Alloy', 'y', bevel=0.002 if lod == 0 else 0)
    G.box('Switch', (0.011, 0.014, 0.006), (0.006, -0.06, 0.0225), 'Rubber', 'y', bevel=0.003 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    # shoulder clip on the -Z side
    if lod < 2:
        G.box('ClipBand', (0.006, 0.012, 0.006), (0, -0.09, -0.0185), 'Iron', 'y')
        G.box('Clip', (0.012, 0.05, 0.002), (0, -0.11, -0.0235), 'Iron', 'y', bevel=0.0008 if lod == 0 else 0)
