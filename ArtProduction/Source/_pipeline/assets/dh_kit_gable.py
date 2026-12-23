# DH_KIT_GABLE | KitGable triangular loft wall. Unity 8.996 x 2.12 x 0.25. Chord 8.996, 24 deg rake (0.445 rise/run).
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_KIT_GABLE'
NAME = 'KitGable'
SEED = 71
MODE = 'trim'
SLOTS = ['Heartwood', 'Oak']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Iron': 'Oak'}
CAPS = {'LOD0': 610, 'LOD1': 225, 'LOD2': 42}
SPEC_DIMS_UNITY = [8.996, 2.12, 0.25]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitGable.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [8.996, 2.12, 0.25], 'center': [0, 1.06, 0]}]
HALF = 4.498
SLOPE = 0.445
ANCHORS = {'Peak': ((0, 0, 2.12), 'peak (king post top)'), 'Bearing_L': ((-HALF, 0, 0), 'bearing end'),
           'Bearing_R': ((HALF, 0, 0), 'bearing end')}
NOTES = ['Board tops follow the 0.445 rake exactly (tapered ends) so KitRoof sits on the same section.']
INTEGRATION = ['Swap KitGable render mesh only; keep BoxCollider.']


def materials():
    m = K.wood_mats('Heartwood', 'Oak')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def top(x):
    return 2.10 - abs(x) * SLOPE


def build(lod):
    r = random.Random(9)
    if lod == 2:
        G.prism('Gable', [(-HALF, 0), (HALF, 0), (HALF, top(HALF)), (0, 2.10), (-HALF, top(HALF))], 'y', -0.09, 0.09,
                'Heartwood', 'z')
        G.box('KingPost', (0.16, 0.25, 2.12), (0, 0, 1.06), 'Oak', 'z', drop=((0, 0, -1),))
        return
    bw = 0.30 if lod == 0 else 0.6
    n = int(round(2 * HALF / bw))
    bw = 2 * HALF / n
    for k in range(n):
        x0 = -HALF + k * bw + 0.003
        x1 = x0 + bw - 0.006
        if abs((x0 + x1) / 2) < 0.12:
            continue
        zb = r.uniform(0.0, 0.02) if lod == 0 else 0.0
        if x1 <= 0:
            prof = [(x0, zb), (x1, zb), (x1, top(x1)), (x0, top(x0))]
        elif x0 >= 0:
            prof = [(x0, zb), (x1, zb), (x1, top(x1)), (x0, top(x0))]
        else:
            prof = [(x0, zb), (x1, zb), (x1, top(x1)), (0, 2.10), (x0, top(x0))]
        if lod == 0 and r.random() < 0.3:
            # split / tapered end: knock a small chamfer off the rake corner
            prof[-1] = (prof[-1][0], prof[-1][1] - 0.03)
        G.prism(f'Board_{k}', prof, 'y', -0.09, 0.09 if lod else 0.07, 'Heartwood', 'z', caps=(True, True))
    G.box('KingPost', (0.16, 0.25, 2.12), (0, 0, 1.06), 'Oak', 'z', bevel=0.01 if lod == 0 else 0, sel='z',
          drop=((0, 0, -1),))
    G.box('TieBeam', (2 * HALF, 0.2, 0.14), (0, 0.0, 0.07), 'Oak', 'x', drop=((0, 0, -1),))
    if lod == 0:
        # rake boards along both slopes on the front
        L = HALF / math.cos(math.atan(SLOPE))
        for s in (-1, 1):
            ang = math.atan(SLOPE) * (-s)
            m = G.T(s * HALF / 2, -0.105, (top(HALF) + 2.10) / 2 - 0.06) @ Matrix.Rotation(-ang, 4, 'Y')
            G.box(f'Rake_{s}', (L - 0.1, 0.03, 0.10), (0, 0, 0), 'Oak', 'x', mat=m, drop=((0, 1, 0),))
        # louvred vent near the peak
        vz0, vz1 = 1.30, 1.72
        for s in (-1, 1):
            G.box(f'VentStile_{s}', (0.05, 0.04, vz1 - vz0), (s * 0.20, -0.105, (vz0 + vz1) / 2), 'Oak', 'z',
                  drop=((0, 1, 0),))
        G.box('VentSill', (0.45, 0.05, 0.04), (0, -0.10, vz0 - 0.02), 'Oak', 'x', drop=((0, 1, 0),))
        G.box('VentHead', (0.45, 0.04, 0.04), (0, -0.105, vz1 + 0.02), 'Oak', 'x', drop=((0, 1, 0),))
        G.box('VentBack', (0.35, 0.01, vz1 - vz0), (0, -0.092, (vz0 + vz1) / 2), 'Iron', 'x', drop=((0, 1, 0),))
        for j in range(5):
            z = vz0 + 0.05 + j * 0.08
            G.box(f'Louvre_{j}', (0.35, 0.05, 0.012), (0, 0, 0), 'Oak', 'x',
                  mat=G.T(0, -0.10, z) @ Matrix.Rotation(math.radians(-40), 4, 'X'))
