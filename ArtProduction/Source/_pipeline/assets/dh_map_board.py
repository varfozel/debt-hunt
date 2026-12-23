# DH_MAP_BOARD | MapBoard ranger notices (NEW). Target 1.14 x 0.76 x 0.048 (Unity). Pivot rear centre (wall plane).
# Framed cork/board with pinned abstract contour sheets and faded string - no readable route or seed-specific marks.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_MAP_BOARD'
NAME = 'MapBoard'
SEED = 353
TEX_SIZE = 1024
PIVOT = 'free'
PIVOT_NOTE = 'Rear centre: back face on local Z 0 (wall plane), centred in X and Y; board faces -Z.'
FIT = False
SLOTS = ['Paper', 'Oak', 'Brass']
FINISH_TO_SLOT = {'Paper': 'Paper', 'Contour': 'Paper', 'Cork': 'Oak', 'Oak': 'Oak', 'Brass': 'Brass', 'String': 'Paper'}
CAPS = {'LOD0': 740, 'LOD1': 255, 'LOD2': 58}
SPEC_DIMS_UNITY = [1.14, 0.76, 0.048]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.14, 0.048, 0.76)
COLLIDERS = []
ANCHORS = {'Hang_L': ((-0.45, 0.0, 0.33), 'hang point'), 'Hang_R': ((0.45, 0.0, 0.33), 'hang point')}
NOTES = ['Sheets carry abstract contour lines only (no world layout, no text).']
INTEGRATION = ['New placement by the integrator (Base): wall only.']


def materials():
    return {'Paper': DM.paper('SRC_Paper', '#d8ccb0', stripes=0.0),
            'Contour': DM.paper('SRC_Contour', '#cfc4a0', stripes=180.0),
            'Cork': DM.stone('SRC_Cork', base='#8a6a48', rough=(0.8, 0.95)),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.1),
            'String': DM.cloth('SRC_String', '#8a2a20', weave=900.0), 'Brass': DM.brass('SRC_Brass')}


def build(lod):
    r = random.Random(3)
    G.box('Back', (1.10, 0.02, 0.72), (0, -0.01, 0.0), 'Cork', 'x', drop=((0, 1, 0),))
    for s in (-1, 1):
        G.box(f'FrameH_{s}', (1.14, 0.048, 0.04), (0, -0.024, s * 0.36), 'Oak', 'x', bevel=0.005 if lod == 0 else 0, sel='x', drop=((0, 1, 0),))
        G.box(f'FrameV_{s}', (0.04, 0.048, 0.68), (s * 0.55, -0.024, 0), 'Oak', 'z', bevel=0.005 if lod == 0 else 0, sel='z', drop=((0, 1, 0),))
    if lod == 2:
        G.box('Sheets', (0.9, 0.003, 0.55), (0, -0.0215, 0), 'Paper', 'x', drop=((0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)))
        return
    sheets = [(-0.3, 0.08, 0.36, 0.42, 4, 'Contour'), (0.15, 0.12, 0.3, 0.38, -3, 'Contour'), (0.36, -0.15, 0.22, 0.28, 6, 'Paper'),
              (-0.2, -0.2, 0.3, 0.2, -2, 'Paper'), (0.0, -0.05, 0.18, 0.24, 9, 'Paper')]
    for k, (x, z, w, h, ang, fin) in enumerate(sheets):
        m = G.T(x, -0.0205 - 0.0008 * k, z) @ Matrix.Rotation(math.radians(ang), 4, 'Y')
        o = G.box(f'Sheet_{k}', (w, 0.001, h), (0, 0, 0), fin, 'x', mat=m, drop=((0, 1, 0),))
        if lod == 0:
            # curled corner
            for v in o.data.vertices:
                lv = m.inverted() @ v.co
                if lv.x > w / 2 - 0.01 and lv.z < -h / 2 + 0.01:
                    v.co.y -= 0.012
            G.lathe(f'Pin_{k}', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.004), (0.0, 0.006)], 8,
                    m @ G.T(0, -0.001, h / 2 - 0.02) @ G.RX90, 'Brass')
    if lod == 0:
        G.tube('String', [(-0.3, -0.026, 0.25), (0.15, -0.026, 0.28), (0.36, -0.026, -0.03), (0.0, -0.026, 0.05)], 0.0015, 3,
               finish='String')
