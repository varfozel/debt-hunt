# DH_RADIO_RECEIVER | RadioReceiver ageing shortwave set (NEW). Target 0.46 x 0.26 x 0.29 (Unity).
# Enamel steel case, dial window, speaker cloth, ridged knobs, handset on a side cradle, rear cable.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_RADIO_RECEIVER'
NAME = 'RadioReceiver'
SEED = 349
TEX_SIZE = 1024
SLOTS = ['Enamel', 'Canvas', 'Brass']
FINISH_TO_SLOT = {'Enamel': 'Enamel', 'Dark': 'Enamel', 'Bakelite': 'Enamel', 'Rubber': 'Enamel', 'Canvas': 'Canvas',
                  'Dial': 'Canvas', 'Glass': 'Canvas', 'Brass': 'Brass'}
CAPS = {'LOD0': 2100, 'LOD1': 670, 'LOD2': 135}
SPEC_DIMS_UNITY = [0.46, 0.26, 0.29]
FIT_MAX = 0.1
ORIGINAL_GLB = None
OVERLAY_BOX = (0.46, 0.29, 0.26)
COLLIDERS = []
ANCHORS = {'RearCable': ((0.15, 0.145, 0.04), 'rear cable exit')}
NOTES = ['Dials parked (rotate about Unity Z at their bosses); handset fixed on its cradle.']
INTEGRATION = ['New placement by the integrator (Radio): shelf prop clear of trade and loot surface.']


def materials():
    return {'Enamel': DM.paint('SRC_Enamel', '#3e4a44', chip_to='#6b7375', chip_amt=1.2),
            'Dark': DM.paint('SRC_Dark', '#1e201f', chip_amt=0.4), 'Bakelite': DM.paint('SRC_Bakelite', '#2a1a10', chip_amt=0.2,
                                                                                         rough=(0.25, 0.45)),
            'Rubber': DM.rubber('SRC_Rubber'), 'Canvas': DM.cloth('SRC_Grille', '#6a5e44', weave=900.0, wear=0.3),
            'Dial': DM.paper('SRC_Dial', '#d8c89a', stripes=0.0), 'Glass': DM.glass('SRC_Glass', '#2a3030'),
            'Brass': DM.brass('SRC_Brass')}


def knob(name, x, z, r_, lod):
    seg = (14, 8, 6)[lod]
    G.lathe(name, [(0.0, 0.0), (r_, 0.0), (r_, r_ * 0.8), (r_ * 0.7, r_ * 1.1), (0.0, r_ * 1.15)], seg,
            G.T(x, -0.1175, z) @ G.RX90, 'Bakelite')
    if lod == 0:
        for k in range(10):
            a = 2 * math.pi * k / 10
            G.box(f'{name}R{k}', (0.003, r_ * 0.75, 0.003), (0, 0, 0), 'Bakelite', 'x',
                  mat=G.T(x + r_ * math.cos(a), -0.1175 - r_ * 0.4, z + r_ * math.sin(a)) @ Matrix.Rotation(a, 4, 'Y'))


def build(lod):
    G.box('Case', (0.40, 0.235, 0.24), (0, 0.0, 0.13), 'Enamel', 'x', bevel=0.012 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('Base', (0.41, 0.245, 0.012), (0, 0, 0.006), 'Dark', 'x', drop=((0, 0, -1),))
    if lod == 2:
        G.box('Front', (0.38, 0.01, 0.2), (0, -0.1225, 0.14), 'Dark', 'x', drop=((0, 1, 0),))
        G.box('Handset', (0.05, 0.22, 0.05), (0.225, 0, 0.17), 'Bakelite', 'y')
        return
    G.box('FrontPanel', (0.38, 0.006, 0.22), (0, -0.1205, 0.135), 'Dark', 'x', drop=((0, 1, 0),))
    # dial window + scale
    G.box('DialFace', (0.2, 0.003, 0.06), (-0.07, -0.1235, 0.195), 'Dial', 'x', drop=((0, 1, 0),))
    G.box('DialGlass', (0.21, 0.004, 0.07), (-0.07, -0.1255, 0.195), 'Glass', 'x', drop=((0, 1, 0),))
    if lod == 0:
        G.box('DialBezelT', (0.22, 0.008, 0.008), (-0.07, -0.124, 0.234), 'Brass', 'x')
        G.box('DialBezelB', (0.22, 0.008, 0.008), (-0.07, -0.124, 0.156), 'Brass', 'x')
        G.box('Needle', (0.002, 0.002, 0.05), (-0.02, -0.1265, 0.195), 'Dark', 'z')
    # speaker grille cloth with slats
    G.box('Grille', (0.11, 0.004, 0.16), (0.12, -0.1235, 0.14), 'Canvas', 'x', drop=((0, 1, 0),))
    if lod == 0:
        for k in range(5):
            G.box(f'GrilleBar_{k}', (0.11, 0.006, 0.006), (0.12, -0.1255, 0.08 + k * 0.03), 'Brass', 'x')
    # knobs
    for k, (x, z) in enumerate(((-0.14, 0.09), (-0.07, 0.09), (0.0, 0.09))):
        knob(f'Knob_{k}', x, z, 0.018 if k != 1 else 0.024, lod)
    # handles on top, feet
    if lod == 0:
        G.tube('CarryHandle', [(-0.12, 0.0, 0.25), (-0.11, 0.0, 0.275), (0.11, 0.0, 0.275), (0.12, 0.0, 0.25)], 0.006, 6,
               radius=0.015, fsegs=2, finish='Brass')
    # handset on side cradle (+X)
    G.box('Cradle', (0.02, 0.16, 0.06), (0.21, 0.0, 0.16), 'Dark', 'y')
    G.cyl('Handset', 0.016, 0.16, (10, 6)[lod], G.T(0.235, 0, 0.19) @ G.RX90, 'Bakelite')
    for s in (-1, 1):
        G.lathe(f'Cup_{s}', [(0.0, 0.0), (0.03, 0.0), (0.032, 0.012), (0.026, 0.03), (0.0, 0.03)], (10, 6)[lod],
                G.T(0.235, s * 0.09, 0.19) @ Matrix.Rotation(math.radians(-90), 4, 'Y'), 'Bakelite')
    if lod == 0:
        pts = [(0.235, 0.1, 0.17), (0.23, 0.12, 0.12), (0.215, 0.11, 0.08), (0.205, 0.1, 0.05)]
        for k in range(len(pts) - 1):
            pass
        G.tube('Cord', [(0.235, 0.09, 0.165), (0.235, 0.11, 0.12), (0.22, 0.1, 0.07), (0.205, 0.08, 0.05)], 0.004, 5,
               radius=0.02, fsegs=2, finish='Rubber')
        G.tube('RearCable', [(0.15, 0.117, 0.05), (0.15, 0.135, 0.04), (0.15, 0.145, 0.012), (0.1, 0.145, 0.006)], 0.005, 5,
               radius=0.015, fsegs=2, finish='Rubber')
