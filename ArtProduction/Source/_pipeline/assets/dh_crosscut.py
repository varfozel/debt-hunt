# DH_CROSSCUT | Crosscut two-man crosscut saw (NEW). Target 1.31 x 0.26 x 0.075 (Unity). Bellied blade with M-tooth
# and raker pattern, discoloured steel, a vertical wooden grip at each end (hanging pose in the toolboard plane).
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_CROSSCUT'
NAME = 'Crosscut'
SEED = 587
TEX_SIZE = 1024
FIT_MAX = 0.12
SLOTS = ['Iron', 'Oak']
FINISH_TO_SLOT = {'Steel': 'Iron', 'Iron': 'Iron', 'Oak': 'Oak'}
CAPS = {'LOD0': 1350, 'LOD1': 390, 'LOD2': 66}
SPEC_DIMS_UNITY = [1.31, 0.26, 0.075]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.31, 0.075, 0.26)
COLLIDERS = []
ANCHORS = {'Grip_L': ((-0.634, 0.0, 0.17), 'handle'), 'Grip_R': ((0.634, 0.0, 0.17), 'handle')}
NOTES = ['Flat in the wall plane so it hangs within the 1.56 m toolboard width.']
INTEGRATION = ['New placement by the integrator (Sawmill toolboard).']


def materials():
    return {'Steel': DM.iron('SRC_Steel', '#5a6062', '#7a8284', rust_amt=1.1), 'Iron': DM.iron('SRC_Iron'),
            'Oak': DM.wood('SRC_Oak', '#b08a5e', '#5a412d', '#8e8678', 22.0, rough=(0.4, 0.65), weather_amt=0.05)}


def build(lod):
    # blade outline in XZ: straight back at the top, bellied toothed edge below
    n = {0: 44, 1: 16, 2: 6}[lod]
    L = 1.228
    top = 0.2
    pts = [(-L / 2, top), (L / 2, top)]
    edge = []
    for k in range(n + 1):
        t = k / n
        x = L / 2 - L * t
        belly = 0.13 * math.sin(math.pi * t) + 0.02
        z = top - 0.06 - belly
        edge.append((x, z))
        if lod == 0 and k < n:
            xm = x - L / n / 2
            tooth = 0.018 if (k % 5) != 4 else 0.01        # raker every 5th
            edge.append((xm, z - tooth))
    G.prism('Blade', pts + edge, 'y', -0.0012, 0.0012, 'Steel', 'x')
    # handles: vertical turned grips with ferrule and bolt at each end
    for s in (-1, 1):
        x = s * (L / 2 + 0.02)
        G.lathe(f'Grip_{s}', [(0.0, 0.0), (0.016, 0.0), (0.019, 0.03), (0.017, 0.15), (0.021, 0.2), (0.0, 0.205)] if lod < 2 else
                [(0.018, 0.0), (0.018, 0.2)], (10, 6, 4)[lod], G.T(x, 0, 0.055), 'Oak')
        if lod < 2:
            G.box(f'Bracket_{s}', (0.06, 0.012, 0.05), (s * (L / 2 - 0.01), 0, top - 0.03), 'Iron', 'x', bevel=0.003 if lod == 0 else 0)
        if lod == 0:
            G.cyl(f'Bolt_{s}', 0.008, 0.068, 6, G.T(s * (L / 2 - 0.015), 0, top - 0.03) @ G.RX90, 'Iron')
            G.box(f'WingNut_{s}', (0.044, 0.008, 0.014), (s * (L / 2 - 0.015), -0.024, top - 0.03), 'Iron', 'x', bevel=0.003)
