# DH_WAYPOST | Waypost unmarked junction post (NEW). Target 0.97 x 2.15 x 0.21 (Unity). Split stake with blank
# arrow boards (faded, nail stains). Blank faces accept future seed-directed signage.
# V01 two boards, V02 three boards (one fallen askew), V03 one board + split top.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_WAYPOST'
NAME = 'Waypost'
SEED = 367
TEX_SIZE = 1024
FIT_MAX = 0.15
SLOTS = ['Oak', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Bark': 'Oak', 'Board': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 820, 'LOD1': 240, 'LOD2': 50}
SPEC_DIMS_UNITY = [0.97, 2.15, 0.21]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.97, 0.21, 2.15)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Arrow faces are blank (faded paint ghosts only) so later signage can be applied.']
INTEGRATION = ['New placement by the integrator (Roadside junctions).']
VARIANT_NOTES = {'V01': ['Two boards.'], 'V02': ['Three boards, lowest hanging askew on one nail.'], 'V03': ['One board, split weathered top.']}
VAR = 'V01'
DIM_WITHIN = False


def set_variant(v):
    global VAR, DIM_WITHIN, ANCHORS
    VAR = v
    DIM_WITHIN = v == 'V03'
    boards = {'V01': 2, 'V02': 3, 'V03': 1}[v]
    ANCHORS = {f'BoardCentre_{k}': ((0.0, -0.08, 1.85 - k * 0.32), 'blank board centre') for k in range(boards)}
    ANCHORS = {f'BoardCentre_{k}': ((0.0, -0.12, 1.85 - k * 0.32), 'blank board centre') for k in range(boards)}


set_variant('V01')


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#8a7058', '#4a3828', '#8a8880', 11.0, weather_amt=0.8),
            'Bark': DM.wood('SRC_Bark', '#4a3a2e', '#211a14', '#4e4a44', 30.0, rough=(0.8, 0.95), weather_amt=0.4),
            'Board': DM.paint('SRC_Board', '#b8b098', chip_to='#6a5a48', chip_amt=2.2, rough=(0.6, 0.85), dirt='#4a3e30'),
            'Iron': DM.iron('SRC_Iron', rust_amt=1.6)}


def arrow(name, z, side, ang, lod):
    L, h = 0.43, 0.17
    pts = [(0.0, -h / 2), (L - 0.1, -h / 2), (L, 0.0), (L - 0.1, h / 2), (0.0, h / 2)]
    if side < 0:
        pts = [(-x, y) for x, y in pts][::-1]
    m = G.T(side * 0.05, -0.12, z) @ Matrix.Rotation(math.radians(ang), 4, 'Y')
    G.box(name + 'Spacer', (0.06, 0.088, 0.08), (0.0, -0.064, z), 'Oak', 'y')
    G.prism(name, [(x, y) for x, y in pts], 'y', -0.012, 0.012, 'Board', 'x', mat=m)
    if lod == 0:
        for k, x in enumerate((0.04, 0.12)):
            G.cyl(f'{name}Nail{k}', 0.006, 0.004, 5, m @ G.T(side * x, -0.014, 0) @ G.RX90, 'Iron', caps=(False, True))


def build(lod):
    r = random.Random(5 + int(VAR[1:]))
    # split stake: half-round with bark back
    n = 7 if lod == 0 else 3
    pts = [(0.09 * math.cos(math.pi * k / n), 0.09 * math.sin(math.pi * k / n) - 0.02) for k in range(n + 1)]
    o = G.prism('Stake', pts, 'z', 0.0, 2.15 if VAR != 'V03' else 2.05, 'Bark', 'z')
    if lod == 0:
        for v in o.data.vertices:
            if v.co.z > 2.0:
                v.co.z -= 0.05 * abs(math.sin(v.co.x * 60))
    G.box('Face', (0.17, 0.004, 2.1 if VAR != 'V03' else 2.0), (0, 0.022, 1.05), 'Oak', 'z', drop=((0, -1, 0),)) if False else None
    boards = {'V01': [(1.85, 1, -3), (1.53, -1, 4)], 'V02': [(1.85, -1, 2), (1.53, 1, -4), (1.2, -1, -17)],
              'V03': [(1.7, 1, 5)]}[VAR]
    for k, (z, side, ang) in enumerate(boards):
        if lod == 2 and k > 0:
            break
        arrow(f'Arrow_{k}', z, side, ang, lod)
