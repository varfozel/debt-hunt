# DH_CABLE_REEL | CableReel utility drum (NEW). Target 1.02 x 1.16 x 1.16 (Unity), drum axis X through centre Y .58.
# Slatted plywood cheeks with iron bands and an axle bore, black rubber feeder winding, loose tail.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_CABLE_REEL'
NAME = 'CableReel'
SEED = 337
TEX_SIZE = 1024
SLOTS = ['Oak', 'Rubber', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Rubber': 'Rubber', 'Iron': 'Iron'}
CAPS = {'LOD0': 1800, 'LOD1': 580, 'LOD2': 110}
SPEC_DIMS_UNITY = [1.02, 1.16, 1.16]
FIT_MAX = 0.08
ORIGINAL_GLB = None
OVERLAY_BOX = (1.02, 1.16, 1.16)
COLLIDERS = []
ANCHORS = {'AxleBore': ((0.0, 0.0, 0.58), 'axle bore, drum axis X (fixed)')}
NOTES = ['New asset: no existing binding; slots Oak / Rubber / Iron.']
INTEGRATION = ['New placement by the integrator (Storage, Radio): under canopy, never on a loot socket.']
VARIANT_NOTES = {'V01': ['Full winding.'], 'V02': ['B: half unwound with a slack loop on the ground, split cheek slat.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.6),
            'Rubber': DM.rubber('SRC_Rubber', '#141515'), 'Iron': DM.iron('SRC_Iron')}


def build(lod):
    R = 0.58
    seg = (24, 12, 8)[lod]
    for s in (-1, 1):
        x = s * 0.47
        m = G.T(x, 0, R) @ G.RY90
        if lod < 2:
            # slatted cheek: vertical boards clipped to a circle
            nb = 7 if lod == 0 else 4
            w = 2 * R / nb
            for k in range(nb):
                y0, y1 = -R + k * w + 0.004, -R + (k + 1) * w - 0.004
                yc = max(abs(y0), abs(y1)) if y0 * y1 > 0 else 0.0
                hz = math.sqrt(max(0.0, R * R - yc * yc))
                if VAR == 'V02' and s > 0 and k == 2 and lod == 0:
                    hz *= 0.8
                G.box(f'Cheek_{s}{k}', (0.04, y1 - y0, 2 * hz), (x, (y0 + y1) / 2, R), 'Oak', 'z',
                      bevel=0.003 if lod == 0 else 0, sel='z')
            G.tube(f'Band_{s}', [(x + s * 0.024, R * 0.97 * math.cos(2 * math.pi * k / seg), R + R * 0.97 * math.sin(2 * math.pi * k / seg))
                                 for k in range(seg)], 0.008, 4, closed=True, finish='Iron')
            for k in range(2):
                G.box(f'Batten_{s}{k}', (0.03, 0.08, 1.0), (x + s * 0.035, -0.25 + k * 0.5, R), 'Oak', 'z', rot=None)
            G.lathe(f'Bore_{s}', [(0.06, -0.025), (0.12, -0.025), (0.12, 0.03), (0.06, 0.03)], (16, 8)[lod],
                    G.T(x + s * 0.03, 0, R) @ G.RY90 @ (Matrix() if s > 0 else Matrix.Rotation(math.pi, 4, 'X')), 'Iron')
        else:
            G.cyl(f'Cheek_{s}', R, 0.05, 8, m, 'Oak')
    # drum core + winding
    wr = 0.43 if VAR == 'V01' else 0.32
    G.cyl('Winding', wr, 0.88, seg, G.T(0, 0, R) @ G.RY90, 'Rubber', caps=(False, False))
    if lod == 0:
        n = 11      # 20-sided turns: keeps V02 (longer tail) under the LOD0 cap
        for k in range(n):
            x = -0.43 + (k + 0.5) * 0.86 / n
            G.cyl(f'Turn_{k}', wr + 0.012, 0.054, 20, G.T(x, 0, R) @ G.RY90, 'Rubber', caps=(False, False))
        tail = [(0.40, 0.0, R + wr), (0.45, -0.15, R + wr - 0.05), (0.45, -0.4, 0.25), (0.42, -0.55, 0.03), (0.3, -0.58, 0.03)]
        if VAR == 'V02':
            tail = [(0.30, 0.0, R + wr), (0.35, -0.2, R + wr - 0.1), (0.38, -0.45, 0.04), (0.1, -0.58, 0.04), (-0.3, -0.5, 0.04),
                    (-0.45, -0.3, 0.04)]
        G.tube('Tail', tail, 0.022, 8, radius=0.1, fsegs=3, finish='Rubber')
