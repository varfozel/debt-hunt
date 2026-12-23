# DH_AIR_COMPRESSOR | AirCompressor garage pump (NEW). Target 1.18 x 1.05 x 0.57 (Unity). Horizontal pressure tank on
# two wheels + front foot, belt-guard mesh, twin-cylinder pump, motor, cracked gauge, hose nipple and coiled hose.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_AIR_COMPRESSOR'
NAME = 'AirCompressor'
SEED = 509
TEX_SIZE = 2048
FIT_MAX = 0.12
SLOTS = ['Enamel', 'Rubber', 'Iron']
FINISH_TO_SLOT = {'Enamel': 'Enamel', 'Tank': 'Enamel', 'Rubber': 'Rubber', 'Iron': 'Iron', 'Cast': 'Iron', 'Mesh': 'Iron',
                  'Brass': 'Iron', 'Glass': 'Iron', 'Dial': 'Iron'}
CAPS = {'LOD0': 3200, 'LOD1': 920, 'LOD2': 150}
SPEC_DIMS_UNITY = [1.18, 1.05, 0.57]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.18, 0.57, 1.05)
COLLIDERS = []
ANCHORS = {'HoseNipple': ((0.45, -0.2, 0.42), 'hose nipple'), 'WheelHub_L': ((-0.45, -0.25, 0.12), 'wheel hub (Z axis)'),
           'WheelHub_R': ((-0.45, 0.25, 0.12), 'wheel hub (Z axis)')}
NOTES = ['Gauge glass cracked (dark crack decal); guard mesh as a perforated plate.']
INTEGRATION = ['New placement by the integrator (Storage garage wall bay beside the bench).']


def materials():
    return {'Tank': DM.paint('SRC_Tank', '#8a2a1e', chip_to='#4f585a', chip_amt=1.5, rough=(0.4, 0.65)),
            'Enamel': DM.paint('SRC_Enamel', '#2e3a36', chip_amt=1.0), 'Rubber': DM.rubber('SRC_Rubber'),
            'Iron': DM.iron('SRC_Iron'), 'Cast': DM.paint('SRC_Cast', '#3a3e3c', chip_to='#7a8284', chip_amt=1.0),
            'Mesh': DM.iron('SRC_Mesh', '#2a2c2c', '#3a3c3c'), 'Brass': DM.brass('SRC_Brass'),
            'Glass': DM.glass('SRC_Glass', '#2a3030'), 'Dial': DM.paper('SRC_Dial', '#d8d0b8', stripes=0.0)}


def build(lod):
    s = (24, 12, 8)[lod]
    # tank
    G.lathe('Tank', [(0.0, -0.45), (0.12, -0.45), (0.19, -0.42), (0.21, -0.36), (0.21, 0.36), (0.19, 0.42), (0.12, 0.45),
                     (0.0, 0.45)] if lod < 2 else [(0.0, -0.45), (0.21, -0.4), (0.21, 0.4), (0.0, 0.45)], s,
            G.T(0.0, 0, 0.36) @ G.RY90, 'Tank')
    if lod == 2:
        G.box('Pump', (0.5, 0.36, 0.3), (0.0, 0, 0.72), 'Enamel', 'x', drop=((0, 0, -1),))
        for sy in (-1, 1):
            G.cyl(f'Wheel_{sy}', 0.12, 0.06, 6, G.T(-0.45, sy * 0.25, 0.12) @ G.RX90, 'Rubber')
        return
    if lod == 0:
        for k, x in enumerate((-0.36, 0.36)):
            G.cyl(f'TankSeam_{k}', 0.213, 0.012, 24, G.T(x, 0, 0.36) @ G.RY90, 'Tank')
        G.lathe('Drain', [(0.0, 0.0), (0.015, 0.0), (0.012, 0.03), (0.0, 0.032)], 8, G.T(0.1, 0, 0.15) @ Matrix.Rotation(math.pi, 4, 'X'), 'Brass')
    # wheels, axle and front foot
    G.cyl('Axle', 0.015, 0.56, 8, G.T(-0.45, 0, 0.12) @ G.RX90, 'Iron')
    for sy in (-1, 1):
        G.lathe(f'Wheel_{sy}', [(0.03, -0.03), (0.1, -0.03), (0.12, -0.02), (0.12, 0.02), (0.1, 0.03), (0.03, 0.03)], (16, 8)[lod],
                G.T(-0.45, sy * 0.255, 0.12) @ G.RX90, 'Rubber')
        G.cyl(f'Hub_{sy}', 0.04, 0.07, (10, 6)[lod], G.T(-0.45, sy * 0.255, 0.12) @ G.RX90, 'Iron')
        G.box(f'WheelBracket_{sy}', (0.04, 0.012, 0.2), (-0.42, sy * 0.21, 0.2), 'Iron', 'z',
              rot=Matrix.Rotation(math.radians(-12), 4, 'Y'))
    G.box('Foot', (0.05, 0.3, 0.16), (0.4, 0, 0.08), 'Iron', 'y', drop=((0, 0, -1),))
    G.tube('Handle', [(-0.42, -0.2, 0.42), (-0.55, -0.2, 1.03), (-0.55, 0.2, 1.03), (-0.42, 0.2, 0.42)], 0.013, (8, 5)[lod],
           radius=0.05 if lod == 0 else 0.0, fsegs=3, finish='Iron')
    # base plate, motor, pump, belt guard
    G.box('Plate', (0.62, 0.36, 0.012), (0.0, 0, 0.576), 'Iron', 'x', bevel=0.004 if lod == 0 else 0)
    G.cyl('Motor', 0.1, 0.24, (16, 8)[lod], G.T(-0.18, 0.04, 0.69) @ G.RY90, 'Enamel', caps=(True, True))
    if lod == 0:
        for k in range(5):
            G.cyl(f'MotorFin_{k}', 0.104, 0.01, 16, G.T(-0.26 + k * 0.04, 0.04, 0.69) @ G.RY90, 'Enamel')
    G.box('Crankcase', (0.18, 0.2, 0.12), (0.12, 0.04, 0.65), 'Cast', 'x', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    for k, x in enumerate((0.07, 0.17)):
        G.cyl(f'Cyl_{k}', 0.045, 0.14, (14, 8)[lod], G.T(x, 0.04, 0.78), 'Cast')
        if lod == 0:
            for j in range(4):
                G.cyl(f'CylFin_{k}{j}', 0.058, 0.008, 14, G.T(x, 0.04, 0.74 + j * 0.028), 'Cast')
        G.box(f'Head_{k}', (0.1, 0.1, 0.03), (x, 0.04, 0.865), 'Cast', 'x', bevel=0.008 if lod == 0 else 0)
    G.box('BeltGuard', (0.42, 0.03, 0.22), (-0.03, -0.11, 0.7), 'Mesh', 'x', bevel=0.03 if lod == 0 else 0, segs=2 if lod == 0 else 1,
          sel='y')
    if lod == 0:
        for k in range(8):
            for j in range(2):
                G.box(f'Perf_{k}{j}', (0.025, 0.001, 0.025), (-0.2 + k * 0.048, -0.1265, 0.64 + j * 0.06), 'Rubber', 'x',
                      drop=((0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)))
        # air filters, gauge, valve, hose nipple, coiled hose
        for k, x in enumerate((0.07, 0.17)):
            G.cyl(f'Filter_{k}', 0.03, 0.04, 10, G.T(x, 0.04, 0.9), 'Iron')
        G.tube('Line', [(0.17, 0.04, 0.85), (0.25, 0.04, 0.85), (0.3, 0.0, 0.62), (0.32, 0.0, 0.55)], 0.009, 6, radius=0.04,
               fsegs=2, finish='Brass')
        G.lathe('GaugeBody', [(0.0, 0.0), (0.04, 0.0), (0.042, 0.02), (0.035, 0.025), (0.0, 0.025)], 16,
                G.T(0.36, -0.12, 0.55) @ G.RX90, 'Brass')
        G.cyl('GaugeFace', 0.034, 0.002, 16, G.T(0.36, -0.141, 0.55) @ G.RX90, 'Dial', caps=(False, True))
        G.cyl('GaugeGlass', 0.035, 0.002, 16, G.T(0.36, -0.144, 0.55) @ G.RX90, 'Glass', caps=(False, True))
        G.box('Crack', (0.05, 0.001, 0.002), (0.365, -0.1455, 0.555), 'Rubber', 'x', rot=Matrix.Rotation(0.6, 4, 'Y'))
        G.cyl('Nipple', 0.008, 0.04, 6, G.T(0.45, -0.2, 0.42) @ G.RY90, 'Brass')
        pts = []
        for k in range(30):
            a = k / 29 * 2 * math.pi * 2.5
            pts.append((0.32 + 0.12 * math.cos(a), -0.2 + 0.12 * math.sin(a), 0.585 + k * 0.004))
        G.tube('Hose', [(0.45, -0.2, 0.42), (0.5, -0.24, 0.5), (0.44, -0.24, 0.58)] + pts, 0.01, 6, finish='Rubber')
        G.tube('Cord', [(-0.3, 0.12, 0.69), (-0.4, 0.2, 0.5), (-0.5, 0.25, 0.1), (-0.55, 0.15, 0.012), (-0.3, 0.1, 0.012)], 0.006, 5,
               radius=0.05, fsegs=2, finish='Rubber')
