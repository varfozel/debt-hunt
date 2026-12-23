# DH_WOODEN_CRATE | WoodenCrate searchable shipping box. Unity 1.0 x 0.9 x 0.812, closed, top .9 clear.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_WOODEN_CRATE'
NAME = 'WoodenCrate'
SEED = 97
TEX_SIZE = 2048
SLOTS = ['Heartwood', 'Oak', 'ShadowWood', 'Iron']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'OakTop': 'Oak', 'ShadowWood': 'ShadowWood', 'Iron': 'Iron'}
CAPS = {'LOD0': 1650, 'LOD1': 510, 'LOD2': 84}
SPEC_DIMS_UNITY = [1.0, 0.9, 0.812]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/WoodenCrate.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.0, 0.9, 0.812], 'center': [0, 0.45, 0]}]
ANCHORS = {'LidPivot': ((0.0, 0.406, 0.9), 'parked: lid pivots along X at rear top (Unity Z +0.406)'),
           'Latch': ((0.0, -0.406, 0.82), 'parked: hasp rotates around X on front'),
           'HandleRecess_L': ((-0.5, 0.0, 0.48), 'carrying slot'), 'HandleRecess_R': ((0.5, 0.0, 0.48), 'carrying slot'),
           'RearSeam': ((0.0, 0.406, 0.86), 'lid / carcass seam')}
NOTES = ['Closed mesh; search state only. Lid top flat at Y .9 for loot landing (no hardware above the top plane).']
INTEGRATION = ['Swap WoodenCrate render mesh only; keep BoxCollider. Base boxes stay distinct from searchable copies.']
VARIANT_NOTES = {'V02': ['B: split front board, lost cross cleat on the back, re-nailed batten, darker water-stained lid.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.35),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.3),
            'OakTop': DM.wood('SRC_OakTop', '#b08a5e', '#5a412d', '#8e8678', 12.0, rough=(0.45, 0.7),
                              weather_amt=0.2 if VAR == 'V01' else 0.5),
            'ShadowWood': DM.wood('SRC_ShadowWood', '#4f3d31', '#221a15', '#5b5d5c', 7.0, (0.66, 0.86)),
            'Iron': DM.iron('SRC_Iron')}


def bx(name, size, loc, fin, grain, lod, bev=0.0, **kw):
    return G.box(name, size, loc, fin, grain, bevel=bev if lod == 0 else 0, segs=1, **kw)


def nails(prefix, pts, normal_axis, sign, lod):
    if lod:
        return
    for i, p in enumerate(pts):
        if normal_axis == 'y':
            m = G.T(*p) @ (G.RX90 if sign < 0 else G.RX90.inverted())
        else:
            m = G.T(*p) @ (G.RY90 if sign > 0 else G.RY90.inverted())
        G.cyl(f'{prefix}{i}', 0.0065, 0.003, 4, m, 'Iron', caps=(False, True))


def build(lod):
    r = random.Random(13 if VAR == 'V01' else 14)
    X, Yh, Z = 0.5, 0.406, 0.9
    if lod == 2:
        G.box('Body', (0.96, 0.75, 0.82), (0, 0, 0.45), 'Oak', 'x', drop=((0, 0, -1), (0, 0, 1)))
        G.box('Lid', (1.0, 0.812, 0.04), (0, 0, 0.88), 'OakTop', 'x', drop=((0, 0, -1),))
        for s in (-1, 1):
            G.box(f'Skid_{s}', (1.0, 0.08, 0.04), (0, s * 0.3, 0.02), 'Heartwood', 'x', drop=((0, 0, -1), (0, 0, 1)))
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.box(f'Corner_{sx}{sy}', (0.06, 0.03, 0.80), (sx * 0.47, sy * 0.391, 0.46), 'Heartwood', 'z',
                      drop=((0, 0, -1), (0, 0, 1), (0, -sy, 0)))
        return
    G.box('Core', (0.94, 0.72, 0.80), (0, 0, 0.46), 'ShadowWood', 'x', drop=((0, 0, -1),))
    # skids
    for s in (-1, 1):
        bx(f'Skid_{s}', (1.0, 0.09, 0.05), (0, s * 0.30, 0.025), 'Heartwood', 'x', lod, bev=0.004, sel='x', drop=((0, 0, -1),))
    # front / back boards (3 each)
    zs = [(0.05, 0.315), (0.32, 0.585), (0.59, 0.86)]
    for sy in (-1, 1):
        for k, (z0, z1) in enumerate(zs):
            y = sy * 0.365
            if VAR == 'V02' and sy < 0 and k == 1 and lod == 0:
                bx(f'FB_{sy}{k}a', (0.40, 0.022, z1 - z0), (-0.26, y, (z0 + z1) / 2), 'Oak', 'x', lod)
                bx(f'FB_{sy}{k}b', (0.47, 0.022, z1 - z0 - 0.01), (0.225, y - 0.002, (z0 + z1) / 2 - 0.004), 'Oak', 'x', lod)
                continue
            bx(f'FB_{sy}{k}', (0.88, 0.022, z1 - z0), (0, y, (z0 + z1) / 2), 'Oak', 'x', lod)
        # corner battens on front/back faces
        for sx in (-1, 1):
            bx(f'CornerFB_{sx}{sy}', (0.07, 0.03, 0.81), (sx * 0.465, sy * 0.391, 0.455), 'Heartwood', 'z', lod, bev=0.004, sel='z')
        # cross cleats (X) between battens
        if not (VAR == 'V02' and sy > 0):
            for d in (-1, 1):
                L = math.hypot(0.86, 0.74)
                ang = math.atan2(0.74, 0.86) * d
                m = G.T(0, sy * 0.391, 0.455) @ Matrix.Rotation(-ang, 4, 'Y')
                bx(f'Cleat_{sy}{d}', (L - 0.08, 0.026 if d > 0 else 0.022, 0.07), (0, 0, 0), 'Heartwood', 'x', lod,
                   mat=m @ G.T(0, (0.002 if d > 0 else -0.002) * sy, 0))
        nails(f'NailFB{sy}_', [(sx * 0.465, sy * 0.407, z) for sx in (-1, 1) for z in (0.12, 0.45, 0.78)], 'y', sy, lod)
    # side boards with carrying slot in the middle board
    for sx in (-1, 1):
        x = sx * 0.479
        for k, (z0, z1) in enumerate(zs):
            if k == 1:
                bx(f'SB_{sx}{k}a', (0.022, 0.28, z1 - z0), (x, -0.22, (z0 + z1) / 2), 'Oak', 'y', lod)
                bx(f'SB_{sx}{k}b', (0.022, 0.28, z1 - z0), (x, 0.22, (z0 + z1) / 2), 'Oak', 'y', lod)
                bx(f'SB_{sx}{k}c', (0.022, 0.16, 0.08), (x, 0.0, z0 + 0.04), 'Oak', 'y', lod)
                bx(f'SB_{sx}{k}d', (0.022, 0.16, 0.08), (x, 0.0, z1 - 0.04), 'Oak', 'y', lod)
                G.box(f'Recess_{sx}', (0.01, 0.16, 0.105), (x - sx * 0.03, 0.0, (z0 + z1) / 2), 'ShadowWood', 'y',
                      drop=((-sx, 0, 0),))
            else:
                bx(f'SB_{sx}{k}', (0.022, 0.72, z1 - z0), (x, 0, (z0 + z1) / 2), 'Oak', 'y', lod)
        for sy in (-1, 1):
            bx(f'CornerS_{sx}{sy}', (0.03, 0.07, 0.81), (sx * 0.485, sy * 0.341, 0.455), 'Heartwood', 'z', lod)
        nails(f'NailS{sx}_', [(sx * 0.5, sy * 0.341, z) for sy in (-1, 1) for z in (0.12, 0.45, 0.78)], 'x', sx, lod)
    # lid: three boards across Y, battens at the ends below the top plane
    for k in range(3):
        y0 = -0.406 + k * 0.2707
        bx(f'Lid_{k}', (1.0, 0.2687, 0.04), (0, y0 + 0.1353, 0.88), 'OakTop', 'x', lod, bev=0.005)
    for sx in (-1, 1):
        bx(f'LidBatten_{sx}', (0.05, 0.78, 0.03), (sx * 0.43, 0, 0.845), 'Heartwood', 'y', lod)
    if lod == 0:
        nails('NailLid_', [(sx * 0.43, y, 0.9) for sx in (-1, 1) for y in (-0.27, 0.0, 0.27)], 'z', 1, lod) if False else None
        # iron: corner brackets, rear hinges, front hasp
        for sx in (-1, 1):
            G.prism(f'Bracket_{sx}', [(sx * 0.5, 0.70), (sx * 0.5, 0.86), (sx * 0.42, 0.86), (sx * 0.42, 0.835),
                                      (sx * 0.475, 0.835), (sx * 0.475, 0.70)], 'y', -0.406, -0.4105 + 0.0005, 'Iron', 'x')
        for sx in (-1, 1):
            G.box(f'Hinge_{sx}', (0.07, 0.004, 0.16), (sx * 0.30, 0.408, 0.82), 'Iron', 'z', bevel=0.001)
            G.cyl(f'HingeKnuckle_{sx}', 0.009, 0.08, 8, G.T(sx * 0.30, 0.402, 0.861) @ G.RY90, 'Iron')
        G.box('HaspPlate', (0.06, 0.004, 0.13), (0, -0.408, 0.82), 'Iron', 'z', bevel=0.001)
        G.tube('HaspStaple', [(-0.018, -0.406, 0.76), (-0.018, -0.425 + 0.019, 0.745), (0.018, -0.406, 0.745),
                              (0.018, -0.406, 0.76)], 0.004, 5, finish='Iron', caps=False) if False else \
            G.box('HaspStaple', (0.04, 0.004, 0.02), (0, -0.4095, 0.74), 'Iron', 'x')
