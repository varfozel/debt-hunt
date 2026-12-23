# DH_SPADE | Spade yard spade (NEW). Target 0.26 x 1.12 x 0.105 (Unity). Mud-caked steel blade with tread, socket and
# rivets, ash shaft, D grip with split varnish. Upright resting pose inside the box. V02 bent blade, cracked D grip.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_SPADE'
NAME = 'Spade'
SEED = 599
TEX_SIZE = 1024
FIT_MAX = 0.12
SLOTS = ['Iron', 'Oak']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Mud': 'Iron', 'Oak': 'Oak', 'Varnish': 'Oak'}
CAPS = {'LOD0': 880, 'LOD1': 270, 'LOD2': 58}
SPEC_DIMS_UNITY = [0.26, 1.12, 0.105]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.26, 0.105, 1.12)
COLLIDERS = []
ANCHORS = {'TopGrip': ((0.0, 0.0, 1.08), 'D grip')}
NOTES = ['Leaning is left to placement; asset authored upright (blade down) within the target box.']
INTEGRATION = ['New placement by the integrator (Shed, Well), outside the interaction lane.']
VARIANT_NOTES = {'V01': ['Clean varnished grip, mud on the blade.'], 'V02': ['Bent blade corner, cracked D grip bound with wire.']}
VAR = 'V01'
CRANK = 0.2      # blade leans forward from the socket (gives the 0.105 m depth)


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Iron': DM.iron('SRC_Iron', '#4a5052', '#5e6466', rust_amt=1.0 if VAR == 'V01' else 1.6),
            'Mud': DM.stone('SRC_Mud', base='#3a2a1a', rough=(0.5, 0.8)),
            'Oak': DM.wood('SRC_Ash', '#c8a878', '#8a6a44', '#9a9284', 30.0, rough=(0.35, 0.6), weather_amt=0.1),
            'Varnish': DM.wood('SRC_Varnish', '#9a6a3a', '#5a3a1a', '#8a7a64', 30.0, rough=(0.25, 0.5), weather_amt=0.05)}


def build(lod):
    # blade (slightly dished) in XZ, thickness along Y
    pts = [(-0.11, 0.0), (0.11, 0.0), (0.125, 0.27), (0.03, 0.29), (-0.03, 0.29), (-0.125, 0.27)]
    o = G.prism('Blade', pts, 'y', -0.003, 0.003, 'Iron', 'x')
    for v in o.data.vertices:
        v.co.y -= 0.03 * (1 - (v.co.x / 0.125) ** 2) + CRANK * max(0.0, 0.27 - v.co.z)
        if VAR == 'V02' and v.co.x > 0.05 and v.co.z < 0.1:
            v.co.y -= 0.03 * (v.co.x - 0.05) / 0.07 * (1 - v.co.z / 0.1)
    if lod < 2:
        for s in (-1, 1):
            G.box(f'Tread_{s}', (0.09, 0.02, 0.008), (s * 0.075, -0.012, 0.274), 'Iron', 'x', bevel=0.003 if lod == 0 else 0)
        G.lathe('Socket', [(0.022, 0.24), (0.017, 0.42), (0.0175, 0.44)], (10, 6)[lod], G.T(0, -0.01, 0), 'Iron')
    if lod == 0:
        G.box('Mud', (0.2, 0.012, 0.12), (0.0, -0.032 - CRANK * 0.2, 0.07), 'Mud', 'x', bevel=0.006, segs=1,
              rot=Matrix.Rotation(-math.atan(CRANK), 4, 'X'))
        for k, z in enumerate((0.34, 0.4)):
            G.cyl(f'Rivet_{k}', 0.005, 0.04, 6, G.T(0, -0.01, z) @ G.RX90, 'Iron')
    # shaft
    G.cyl('Shaft', 0.017, 0.62, (8, 6, 4)[lod], G.T(0, -0.01, 0.42 + 0.31), 'Oak')
    # D grip
    if lod < 2:
        d = [(0.0, -0.01, 1.03), (-0.06, -0.01, 1.05), (-0.065, -0.01, 1.11), (0.065, -0.01, 1.11), (0.06, -0.01, 1.05), (0.0, -0.01, 1.03)]
        G.tube('DGrip', d, 0.013, (6, 4)[lod], radius=0.02 if lod == 0 else 0.0, fsegs=2, finish='Varnish', closed=False)
        G.cyl('DGripBar', 0.016, 0.12, (8, 5)[lod], G.T(0, -0.01, 1.105) @ G.RY90, 'Varnish')
        if VAR == 'V02' and lod == 0:
            for k in range(5):
                G.cyl(f'Wire_{k}', 0.0145, 0.003, 6, G.T(-0.062, -0.01, 1.06 + k * 0.006), 'Iron', caps=(False, False))
    else:
        G.box('DGrip', (0.13, 0.03, 0.1), (0, -0.01, 1.07), 'Varnish', 'x', drop=((0, 0, -1),))
