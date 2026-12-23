# DH_WOODEN_CABINET | WoodenCabinet ranger wardrobe. Unity 1.06 x 1.85 x 0.59. Closed, against the wall.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_WOODEN_CABINET'
NAME = 'WoodenCabinet'
SEED = 277
TEX_SIZE = 2048
SLOTS = ['Heartwood', 'Oak', 'Brass']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Patch': 'Oak', 'Brass': 'Brass', 'Iron': 'Brass'}
CAPS = {'LOD0': 2300, 'LOD1': 720, 'LOD2': 128}
SPEC_DIMS_UNITY = [1.06, 1.85, 0.59]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/WoodenCabinet.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.06, 1.85, 0.59], 'center': [0, 0.925, 0]}]
ANCHORS = {'PullL': ((-0.041, -0.2785, 1.074), 'door knob'), 'PullR': ((0.041, -0.2785, 1.074), 'door knob'),
           'DoorHingeL': ((-0.47, -0.23, 1.12), 'parked: door Y at outside stile'),
           'DoorHingeR': ((0.47, -0.23, 1.12), 'parked: door Y at outside stile'),
           'Drawer': ((0.0, -0.245, 0.325), 'parked: drawer slides toward -Z')}
NOTES = ['Inset frame-and-panel doors, tarnished brass knobs and cup pulls, cornice with a slight sag, one patched side.']
INTEGRATION = ['Swap WoodenCabinet render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: right door warped proud 6 mm at the top, drawer pull replaced with an iron ring, patch on the left side.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#7a5a40', '#3e2c20', '#7b7a74', 9.0, rough=(0.45, 0.7), weather_amt=0.08),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, rough=(0.45, 0.7), weather_amt=0.08),
            'Patch': DM.wood('SRC_Patch', '#c2a37a', '#7a5e44', '#8a8880', 13.0, weather_amt=0.05),
            'Brass': DM.brass('SRC_Brass'), 'Iron': DM.iron('SRC_Iron')}


def door(prefix, cx, lod, warp=0.0):
    w, h, z0 = 0.479, 1.274, 1.12
    y = -0.227
    if lod == 0:
        for s in (-1, 1):
            G.box(f'{prefix}Stile{s}', (0.07, 0.037, h), (cx + s * (w / 2 - 0.035), y, z0), 'Oak', 'z', bevel=0.004, sel='z')
        for k, z in enumerate((z0 - h / 2 + 0.05, z0, z0 + h / 2 - 0.05)):
            G.box(f'{prefix}Rail{k}', (w - 0.14, 0.035, 0.1 if k != 1 else 0.07), (cx, y, z), 'Oak', 'x', bevel=0.004, sel='x')
        for k, (za, zb) in enumerate(((z0 - h / 2 + 0.1, z0 - 0.035), (z0 + 0.035, z0 + h / 2 - 0.1))):
            G.box(f'{prefix}Panel{k}', (w - 0.14, 0.018, zb - za), (cx, y + 0.008, (za + zb) / 2), 'Heartwood', 'z',
                  bevel=0.012, segs=1)
        if warp:
            pass
    else:
        G.box(f'{prefix}', (w, 0.037, h), (cx, y, z0), 'Oak', 'z')


def build(lod):
    if lod < 2:
        for i, (fx, fy) in enumerate([(-0.414, -0.181), (0.414, -0.181), (-0.414, 0.181), (0.414, 0.181)]):
            if lod == 0:
                G.lathe(f'Foot_{i}', [(0.0, 0.0), (0.035, 0.0), (0.046, 0.03), (0.04, 0.07), (0.046, 0.095), (0.0, 0.095)],
                        10, G.T(fx, fy, 0), 'Heartwood')
            else:
                G.box(f'Foot_{i}', (0.092, 0.092, 0.095), (fx, fy, 0.0475), 'Heartwood', 'z', drop=((0, 0, -1),))
    G.box('Plinth', (1.032, 0.553, 0.072), (0, 0, 0.131), 'Heartwood', 'x', bevel=0.008 if lod == 0 else 0, segs=1)
    G.box('Case', (0.984, 0.465, 1.604), (0, 0.025, 0.969), 'Heartwood', 'z', drop=((0, 1, 0), (0, 0, 1), (0, 0, -1)) if lod == 2 else ())
    if lod == 0:
        # sagging cornice: centre drops 5 mm
        o = G.box('Cornice', (1.02, 0.542, 0.035), (0, 0, 1.7885), 'Heartwood', 'x', bevel=0.008, segs=2)
        for v in o.data.vertices:
            v.co.z -= 0.005 * (1 - (v.co.x / 0.51) ** 2)
        G.prism('Crown', [(-0.295, 1.806), (0.295, 1.806), (0.295, 1.83), (0.28, 1.85), (-0.28, 1.85), (-0.295, 1.83)], 'x',
                -0.53, 0.53, 'Oak', 'x')
        G.prism('CrownEndL', [(-0.53, 1.806), (-0.51, 1.806), (-0.51, 1.85), (-0.53, 1.83)], 'y', -0.295, 0.295, 'Oak', 'y') if False else None
        if True:
            side = 'Patch' if VAR == 'V02' else 'Heartwood'
            G.box('SidePatch', (0.006, 0.18, 0.3), (-0.495, 0.05, 0.75), 'Patch', 'y', drop=((1, 0, 0),)) if VAR == 'V02' else \
                G.box('SidePatch', (0.006, 0.2, 0.26), (0.495, 0.0, 1.4), 'Patch', 'y', drop=((-1, 0, 0),))
    else:
        G.box('Cornice', (1.02, 0.542, 0.035), (0, 0, 1.7885), 'Heartwood', 'x')
        G.box('Crown', (1.06, 0.59, 0.044), (0, 0, 1.828), 'Oak', 'x')
    # face frame
    if lod < 2:
        for k, x in enumerate((-0.47, 0.0, 0.47)):
            G.box(f'Upright_{k}', (0.043 if k != 1 else 0.08, 0.017, 1.237 + 0.31), (x, -0.254 + 0.0085, 1.0), 'Heartwood',
                  'z', drop=((0, 1, 0),))
        for k, z in enumerate((0.48, 0.17, 1.76)):
            G.box(f'FrameRail_{k}', (0.98, 0.017, 0.05), (0, -0.254 + 0.0085, z), 'Heartwood', 'x', drop=((0, 1, 0),))
    door('DoorL', -0.244, lod)
    door('DoorR', 0.244, lod)
    if VAR == 'V02' and lod == 0:
        for o in G.STATE['col'].objects:
            if o.name.startswith('DoorR'):
                for v in o.data.vertices:
                    v.co.y -= 0.006 * max(0.0, (v.co.z - 0.6) / 1.15)
    G.box('Drawer', (0.92, 0.037, 0.26), (0, -0.227, 0.325), 'Oak', 'x', bevel=0.006 if lod == 0 else 0, segs=1)
    # knobs and pulls
    for k, x in enumerate((-0.041, 0.041) if lod < 2 else ()):
        G.lathe(f'Knob_{k}', [(0.0, 0.0), (0.012, 0.0), (0.009, 0.012), (0.021, 0.022), (0.018, 0.032), (0.0, 0.034)],
                (12, 6, 4)[lod], G.T(x, -0.2455, 1.074) @ G.RX90, 'Brass')
    for k, x in enumerate((-0.242, 0.242) if lod < 2 else ()):
        if VAR == 'V02' and k == 1:
            if lod == 0:
                G.tube('PullRing', [(x + 0.025 * math.cos(a), -0.262, 0.31 + 0.025 * math.sin(a)) for a in
                                    [2 * math.pi * j / 10 for j in range(10)]], 0.004, 5, closed=True, finish='Iron')
            continue
        G.lathe(f'Pull_{k}', [(0.0, 0.0), (0.024, 0.0), (0.024, 0.008), (0.018, 0.03), (0.012, 0.042), (0.0, 0.042)],
                (12, 6, 4)[lod], G.T(x, -0.2455, 0.325) @ G.RX90, 'Brass')
    if lod == 0:
        for s in (-1, 1):
            for z in (0.62, 1.62):
                G.cyl(f'Hinge_{s}{z}', 0.007, 0.07, 8, G.T(s * 0.468, -0.248, z), 'Brass')
        G.lathe('Escutcheon', [(0.0, 0.0), (0.014, 0.0), (0.012, 0.004), (0.0, 0.005)], 8,
                G.T(-0.041, -0.2455, 1.12) @ G.RX90, 'Brass')
