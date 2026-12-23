# DH_WALL_SHELF | WallShelf pantry shelf (NEW). Target 1.16 x 0.42 x 0.26 (Unity). Pivot: rear mounting plane centre
# (model y = 0 is the wall plane, shelf projects toward -Y = Unity -Z outward; Z 0 = vertical centre of the brackets).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_WALL_SHELF'
NAME = 'WallShelf'
SEED = 347
TEX_SIZE = 1024
PIVOT = 'free'
PIVOT_NOTE = 'Rear mounting plane centre: wall plane at local Z 0 (back face), vertical centre of the bracket span; shelf projects to -Z.'
FIT = False
SLOTS = ['Oak', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Ring': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 590, 'LOD1': 205, 'LOD2': 54}
SPEC_DIMS_UNITY = [1.16, 0.42, 0.26]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.16, 0.26, 0.42)
COLLIDERS = []
ANCHORS = {'BracketHole_L': ((-0.4, 0.0, 0.1), 'rear bracket screw hole'), 'BracketHole_R': ((0.4, 0.0, 0.1), 'rear bracket screw hole'),
           'Surface': ((0.0, -0.13, 0.22), 'shelf top (support plane, level)')}
NOTES = ['Plank sags ~4 mm between brackets but the support plane stays level at the brackets; dark jar rings baked into the top.']
INTEGRATION = ['New placement by the integrator (Settlement): fit PantrySet, avoid window bay.']
VARIANT_NOTES = {'V01': ['Single sagging plank on two iron brackets.'], 'V02': ['B: plank cracked at one end with a patch nailed underneath, one bracket bent down.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.2),
            'Ring': DM.wood('SRC_Ring', '#4a3626', '#2a1e16', '#5a5650', 11.0, weather_amt=0.1),
            'Iron': DM.iron('SRC_Iron')}


def build(lod):
    top = 0.22
    o = G.box('Plank', (1.16, 0.26, 0.032), (0, -0.13, top - 0.016), 'Oak', 'x', bevel=0.004 if lod == 0 else 0, segs=1,
              drop=((0, 1, 0),) if lod == 2 else ())
    if lod == 0:
        for v in o.data.vertices:
            v.co.z -= 0.004 * max(0.0, 1 - (v.co.x / 0.4) ** 2) if abs(v.co.x) < 0.4 else 0.0
        for k, (x, y) in enumerate(((-0.25, -0.12), (0.05, -0.15), (0.3, -0.1))):
            G.cyl(f'JarRing_{k}', 0.045, 0.0008, 16, G.T(x, y, top + 0.0004), 'Ring', caps=(False, True))
        if VAR == 'V02':
            # patch is nailed underneath so the support plane stays level and inside the envelope
            G.box('Patch', (0.12, 0.2, 0.012), (0.49, -0.13, top - 0.038), 'Oak', 'x', bevel=0.002)
    for s in (-1, 1):
        x = s * 0.4
        bend = math.radians(-6) if (VAR == 'V02' and s > 0) else 0.0
        m = G.T(x, 0, top - 0.032) @ Matrix.Rotation(bend, 4, 'X')
        # L bracket with diagonal brace (flat bar)
        G.box(f'BracketV_{s}', (0.03, 0.006, 0.40), (0, 0, 0), 'Iron', 'z', mat=G.T(x, -0.003, 0.0), drop=((0, 1, 0),))
        G.box(f'BracketH_{s}', (0.03, 0.24, 0.006), (0, 0, 0), 'Iron', 'y', mat=m @ G.T(0, -0.12, -0.003))
        if lod < 2:
            L = math.hypot(0.2, 0.26)
            G.box(f'BracketD_{s}', (0.02, L, 0.006), (0, 0, 0), 'Iron', 'y',
                  mat=G.T(x, -0.1, -0.06) @ Matrix.Rotation(math.atan2(0.26, 0.2), 4, 'X'))
        if lod == 0:
            for k, z in enumerate((0.1, -0.12)):
                G.cyl(f'Screw_{s}{k}', 0.008, 0.004, 6, G.T(x, -0.008, z) @ G.RX90, 'Iron', caps=(False, True))
