# DH_VICE | Vice garage bench vice (NEW, loose prop). Target 0.33 x 0.22 x 0.19 (Unity). Cast body on a swivel base
# plate, fixed and sliding jaws with knurled steel plates, screw and sliding tommy bar (parked).
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_VICE'
NAME = 'Vice'
SEED = 593
TEX_SIZE = 1024
FIT_MAX = 0.12
SLOTS = ['Iron', 'Enamel']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Steel': 'Iron', 'Enamel': 'Enamel', 'Cast': 'Enamel'}
CAPS = {'LOD0': 1350, 'LOD1': 420, 'LOD2': 92}
SPEC_DIMS_UNITY = [0.33, 0.22, 0.19]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.33, 0.19, 0.22)
COLLIDERS = []
ANCHORS = {'BasePlate': ((0.0, 0.03, 0.0), 'base plate (bolt pattern)'), 'Screw': ((0.0, -0.05, 0.12), 'parked: screw along X')}
NOTES = ['Jaws open along model X (screw axis), tommy bar parked hanging.']
INTEGRATION = ['New loose prop for spare work surfaces (Storage).']


def materials():
    return {'Cast': DM.paint('SRC_Cast', '#2f4a5a', chip_to='#6a7274', chip_amt=1.5), 'Enamel': DM.paint('SRC_Enamel', '#2f4a5a', chip_amt=1.0),
            'Iron': DM.iron('SRC_Iron'), 'Steel': DM.iron('SRC_Steel', '#6e7578', '#8c9396', rust_amt=0.5)}


def build(lod):
    s = (16, 8, 6)[lod]
    if lod < 2:
        G.cyl('Swivel', 0.075, 0.02, s, G.T(0.02, 0.02, 0.01), 'Cast', caps=(False, True))
    G.box('BasePlate', (0.16, 0.14, 0.012), (0.02, 0.02, 0.006), 'Cast', 'x', bevel=0.01 if lod == 0 else 0, drop=((0, 0, -1),) if lod < 2 else ((0, 0, -1), (0, 0, 1)))
    G.box('Body', (0.2, 0.09, 0.07), (0.04, 0.0, 0.06), 'Cast', 'x', bevel=0.012 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('FixedJaw', (0.04, 0.152, 0.08), (0.12, 0.0, 0.13), 'Cast', 'y', bevel=0.008 if lod == 0 else 0)
    G.box('SlideBar', (0.22, 0.05, 0.045), (-0.04, 0.0, 0.08), 'Cast', 'x', bevel=0.006 if lod == 0 else 0)
    G.box('MovingJaw', (0.045, 0.152, 0.1), (-0.1, 0.0, 0.13), 'Cast', 'y', bevel=0.008 if lod == 0 else 0)
    for k, x in enumerate((0.098, -0.0765)):
        G.box(f'JawPlate_{k}', (0.004, 0.152, 0.035), (x, 0.0, 0.165), 'Steel', 'y')
        if lod == 0:
            for j in range(8):
                G.box(f'Knurl_{k}{j}', (0.0015, 0.003, 0.035), (x + (0.0025 if k == 0 else -0.0025), -0.063 + j * 0.018, 0.165), 'Steel', 'z')
    G.cyl('Screw', 0.012, 0.11, (10, 6, 4)[lod], G.T(-0.16, 0.0, 0.12) @ G.RY90, 'Steel')
    if lod < 2:
        G.cyl('ScrewBoss', 0.024, 0.03, (12, 6, 4)[lod], G.T(-0.135, 0.0, 0.12) @ G.RY90, 'Cast')
    if lod < 2:
        G.cyl('TommyBar', 0.007, 0.18, (8, 5)[lod], G.T(-0.20, 0.0, 0.105), 'Steel')
        for z in (0.015, 0.195):      # parked clear of the bench
            G.lathe(f'BarKnob_{z}', [(0.0, -0.01), (0.011, -0.006), (0.011, 0.006), (0.0, 0.01)], (8, 5)[lod],
                    G.T(-0.20, 0.0, z), 'Steel')
    if lod == 0:
        for i, (x, y) in enumerate(((-0.04, -0.03), (0.08, -0.03), (-0.04, 0.07), (0.08, 0.07))):
            G.cyl(f'BoltHole_{i}', 0.008, 0.002, 6, G.T(x, y, 0.0125), 'Iron', caps=(False, True))
