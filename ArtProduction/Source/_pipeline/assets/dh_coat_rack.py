# DH_COAT_RACK | CoatRack entry hooks (NEW). Target 0.92 x 0.92 x 0.25 (Unity). Pivot back centre (wall plane).
# Peg strip with iron hooks, heavy oilskin coat with uneven shoulder folds, a hat on a peg. V02: coat + rope + bag.
import math, random
import bmesh
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_COAT_RACK'
NAME = 'CoatRack'
SEED = 523
TEX_SIZE = 1024
PIVOT = 'free'
PIVOT_NOTE = 'Back centre: wall plane at local Z 0, X centred, Y 0 at the bottom of the hanging garments; rack faces -Z.'
FIT = False
DIM_WITHIN = True
SLOTS = ['Oak', 'Canvas', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Oilskin': 'Canvas', 'Canvas': 'Canvas', 'Felt': 'Canvas', 'Rope': 'Canvas', 'Iron': 'Iron'}
CAPS = {'LOD0': 1200, 'LOD1': 380, 'LOD2': 75}
SPEC_DIMS_UNITY = [0.92, 0.92, 0.25]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.92, 0.25, 0.92)
COLLIDERS = []
ANCHORS = {'PegRail': ((0.0, 0.0, 0.84), 'peg rail centre on the wall')}
NOTES = ['Kept outside the leaf sweep (depth 0.25).']
INTEGRATION = ['New placement by the integrator (Base, Settlement entries).']
VARIANT_NOTES = {'V01': ['Oilskin coat and felt hat.'], 'V02': ['Coat moved to the right peg, coiled rope and a canvas bag.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.1),
            'Oilskin': DM.cloth('SRC_Oilskin', '#5a5232', weave=200.0, rough=(0.3, 0.55), wear=0.7, dirt='#2a2418'),
            'Canvas': DM.cloth('SRC_Canvas', '#736F51', weave=260.0), 'Felt': DM.cloth('SRC_Felt', '#3a3028', weave=80.0, rough=(0.85, 0.98)),
            'Rope': DM.cloth('SRC_Rope', '#8a7a58', weave=200.0), 'Iron': DM.iron('SRC_Iron')}


def coat(name, x, lod, r):
    """Coat hanging from a peg: tapered draped sheet (front + back), shoulders and a collar fold."""
    bm = bmesh.new()
    nu, nv = (8, 8) if lod == 0 else (4, 3) if lod == 1 else (2, 1)
    top, bot = 0.82, 0.0
    grids = []
    for side in (-1, 1):
        grid = []
        for i in range(nu + 1):
            row = []
            for j in range(nv + 1):
                u, v = i / nu, j / nv
                z = top - (top - bot) * v
                halfw = 0.09 + 0.17 * min(1.0, v * 3.0) - 0.02 * v
                xx = x + (u - 0.5) * 2 * halfw
                fold = 0.025 * math.sin(u * math.pi * 3 + r.uniform(0, 0.5)) * v if lod == 0 else 0.0
                depth = 0.07 * math.sin(math.pi * u) * (0.4 + 0.6 * min(1, v * 2))
                y = -0.03 - (depth + fold) * (1 if side < 0 else 0.25) - 0.02 * v
                if side > 0:
                    y = -0.025 + 0.01 * math.sin(u * 5)
                row.append(bm.verts.new((xx, y, z - (0.03 * math.cos(u * math.pi) if v < 0.2 else 0))))
            grid.append(row)
        grids.append(grid)
    for gi, grid in enumerate(grids):
        for i in range(nu):
            for j in range(nv):
                f = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
                bm.faces.new(f if gi == 0 else f[::-1])
    # close the sides
    for i in (0, nu):
        for j in range(nv):
            a, b = grids[0][i][j], grids[0][i][j + 1]
            c, d = grids[1][i][j + 1], grids[1][i][j]
            f = [a, b, c, d]
            bm.faces.new(f if i == 0 else f[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return G._finalize(name, bm, 'Oilskin', 'z')


def build(lod):
    r = random.Random(7 + int(VAR[1:]))
    G.box('Rail', (0.92, 0.03, 0.1), (0, -0.015, 0.84), 'Oak', 'x', bevel=0.006 if lod == 0 else 0, segs=1)
    pegs = (-0.32, -0.11, 0.11, 0.32)
    for k, x in enumerate(pegs):
        if lod < 2:
            G.lathe(f'Peg_{k}', [(0.0, 0.0), (0.012, 0.0), (0.01, 0.06), (0.016, 0.07), (0.0, 0.074)], (8, 5)[lod],
                    G.T(x, -0.03, 0.84) @ G.RX90, 'Oak')
        if lod == 0:
            G.tube(f'Hook_{k}', [(x, -0.03, 0.8), (x, -0.07, 0.8), (x, -0.08, 0.83)], 0.004, 5, radius=0.01, fsegs=2, finish='Iron')
            for s in (-1, 1):
                G.cyl(f'Screw_{k}{s}', 0.006, 0.003, 5, G.T(x + s * 0.03, -0.0315, 0.86) @ G.RX90, 'Iron', caps=(False, True))
    cx = -0.11 if VAR == 'V01' else 0.11
    coat('Coat', cx, lod, r)
    if VAR == 'V01':
        G.lathe('Hat', [(0.0, 0.0), (0.12, 0.0), (0.125, 0.008), (0.07, 0.012), (0.065, 0.09), (0.04, 0.1), (0.0, 0.1)],
                (16, 8, 5)[lod], G.T(0.32, -0.11, 0.78) @ Matrix.Rotation(math.radians(80), 4, 'X'), 'Felt')
    else:
        if lod < 2:
            for k in range(3 if lod == 0 else 2):
                pts = [(-0.32 + 0.07 * math.cos(a), -0.05 - 0.015 * k, 0.72 + 0.1 * math.sin(a) - 0.02 * k)
                       for a in [2 * math.pi * j / 10 for j in range(10)]]
                G.tube(f'Rope_{k}', pts, 0.008, 4 if lod == 0 else 3, closed=True, finish='Rope')
        G.box('Bag', (0.22, 0.12, 0.3), (0.32, -0.08, 0.62), 'Canvas', 'z', bevel=0.04 if lod == 0 else 0, segs=2 if lod == 0 else 1)
        if lod == 0:
            G.tube('BagStrap', [(0.25, -0.06, 0.77), (0.32, -0.04, 0.83), (0.39, -0.06, 0.77)], 0.006, 4, radius=0.03, fsegs=2,
                   finish='Canvas')
