# DH_BUNK | Bunk narrow ranger cot. Unity 0.968 x 0.85 x 1.986, long axis Unity Z (model Y), head at +Y.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_BUNK'
NAME = 'Bunk'
SEED = 251
TEX_SIZE = 2048
SLOTS = ['Linen', 'Oak', 'Canvas', 'Heartwood']
FINISH_TO_SLOT = {'Ticking': 'Linen', 'Linen': 'Linen', 'Oak': 'Oak', 'Wool': 'Canvas', 'Canvas': 'Canvas',
                  'Heartwood': 'Heartwood', 'Iron': 'Heartwood'}
CAPS = {'LOD0': 2600, 'LOD1': 790, 'LOD2': 145}
SPEC_DIMS_UNITY = [0.968, 0.85, 1.986]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Bunk.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.968, 0.85, 1.986], 'center': [0, 0.425, 0]}]
ANCHORS = {'HeadRail': ((0, 0.952, 0.82), 'head rail top'), 'BlanketFold': ((0, 0.27, 0.66), 'folded wool')}
NOTES = ['Loose ticking mattress sags between slats, compressed pillow, folded wool blanket with three bands; wedged rail tenons.']
INTEGRATION = ['Swap Bunk render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: blanket thrown back and slumped over the side, pillow pushed to the wall, a rail wedge missing.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Ticking': DM.cloth('SRC_Ticking', '#a8a28a', weave=500.0, wear=0.6),
            'Linen': DM.cloth('SRC_Linen', '#c8c0a8', weave=600.0, wear=0.4),
            'Wool': DM.cloth('SRC_Wool', '#5a3a30', weave=160.0, rough=(0.85, 0.98), wear=0.3),
            'Canvas': DM.cloth('SRC_Canvas', '#736F51', weave=300.0),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.15),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.15),
            'Iron': DM.iron('SRC_Iron')}


def soft_box(name, size, loc, fin, lod, sag=0.0, puff=0.0, bevel=0.03, segs=3, r=None):
    o = G.box(name, size, loc, fin, 'y', bevel=bevel if lod == 0 else min(bevel, 0.015), segs=segs if lod == 0 else 1)
    if lod == 0:
        # subdivide-free shaping: sag towards the centre, puff the top
        cx, cy, cz = loc
        for v in o.data.vertices:
            u = (v.co.x - cx) / (size[0] / 2)
            w = (v.co.y - cy) / (size[1] / 2)
            top = v.co.z > cz
            v.co.z -= sag * (1 - min(1, u * u)) * (1 - min(1, w * w))
            if top:
                v.co.z += puff * (1 - min(1, u * u)) * (1 - min(1, w * w) ** 2)
            if r:
                v.co.x += r.uniform(-0.003, 0.003)
    return o


def build(lod):
    r = random.Random(5 if VAR == 'V01' else 6)
    if lod == 2:
        for sx in (-1, 1):
            G.box(f'Rail_{sx}', (0.07, 1.986, 0.42), (sx * 0.449, 0, 0.21), 'Heartwood', 'y', drop=((0, 0, -1), (-sx, 0, 0)))
        G.box('Headboard', (0.968, 0.07, 0.85), (0, 0.958, 0.425), 'Oak', 'x', drop=((0, 0, -1),))
        G.box('Mattress', (0.87, 1.81, 0.2), (0, 0, 0.46), 'Ticking', 'y', drop=((0, 0, -1),))
        G.box('Quilt', (0.905, 1.25, 0.1), (0, -0.233, 0.58), 'Wool', 'y', drop=((0, 0, -1),))
        G.box('Pillow', (0.65, 0.36, 0.1), (0, 0.66, 0.61), 'Linen', 'y', drop=((0, 0, -1),))
        return
    # frame
    for sx in (-1, 1):
        for sy in (-1, 1):
            h = 0.42 if sy < 0 else 0.85
            G.box(f'Leg_{sx}{sy}', (0.082, 0.082, h), (sx * 0.443, sy * 0.952, h / 2), 'Heartwood', 'z',
                  bevel=0.008 if lod == 0 else 0, sel='z', drop=((0, 0, -1),))
        G.box(f'Rail_{sx}', (0.062, 1.84, 0.154), (sx * 0.442, 0, 0.33), 'Heartwood', 'y', bevel=0.006 if lod == 0 else 0, sel='y')
        if lod == 0:
            for sy in (-1, 1):
                if VAR == 'V02' and sx > 0 and sy > 0:
                    continue
                G.prism(f'Wedge_{sx}{sy}', [(-0.01, 0.27), (0.01, 0.27), (0.006, 0.39), (-0.006, 0.39)], 'x',
                        sx * 0.4, sx * 0.4 + sx * 0.012, 'Oak', 'z') if False else \
                    G.box(f'Wedge_{sx}{sy}', (0.014, 0.022, 0.11), (sx * 0.484, sy * 0.88, 0.33), 'Oak', 'z',
                          rot=Matrix.Rotation(math.radians(5 * sy), 4, 'X'))
    G.box('EndRail', (0.842, 0.061, 0.21), (0, -0.949, 0.317), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    G.box('HeadRail', (0.842, 0.061, 0.21), (0, 0.949, 0.317), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    G.box('Headboard', (0.803, 0.052, 0.32), (0, 0.953, 0.66), 'Oak', 'x', bevel=0.008 if lod == 0 else 0, sel='x')
    if lod == 0:
        G.box('HeadCap', (0.96, 0.08, 0.035), (0, 0.952, 0.8325), 'Heartwood', 'x', bevel=0.008)
        for k in range(7):
            y = -0.78 + k * 0.26
            G.box(f'Slat_{k}', (0.82, 0.08, 0.02), (0, y, 0.40), 'Oak', 'x')
    # mattress, quilt, fold, pillow
    soft_box('Mattress', (0.87, 1.81, 0.147), (0, 0, 0.4805), 'Ticking', lod, sag=0.025, puff=0.01, bevel=0.05, r=r)
    if VAR == 'V01':
        soft_box('Quilt', (0.905, 1.25, 0.06), (0, -0.233, 0.57), 'Wool', lod, sag=0.01, puff=0.01, bevel=0.03, r=r)
        soft_box('Fold', (0.92, 0.254, 0.047), (0, 0.268, 0.6), 'Wool', lod, puff=0.012, bevel=0.022, r=r)
        if lod == 0:
            for k, y in enumerate((-0.71, -0.67, -0.63)):
                G.box(f'Band_{k}', (0.906, 0.016, 0.004), (0, y, 0.6015), 'Linen', 'x')
    else:
        o = soft_box('Quilt', (0.905, 0.9, 0.06), (0.06, -0.55, 0.57), 'Wool', lod, sag=0.0, puff=0.02, bevel=0.03, r=r)
        # slump over the side
        if lod == 0:
            for v in o.data.vertices:
                if v.co.x > 0.38:
                    v.co.z -= (v.co.x - 0.38) * 1.6
                    v.co.x = 0.38 + (v.co.x - 0.38) * 0.4
        soft_box('Fold', (0.6, 0.35, 0.09), (-0.12, 0.15, 0.6), 'Wool', lod, puff=0.03, bevel=0.03, r=r)
    py = 0.659 if VAR == 'V01' else 0.72
    o = soft_box('Pillow', (0.657, 0.38, 0.11), (0.023, py, 0.61), 'Linen', lod, puff=0.03, bevel=0.05, segs=3, r=r)
    o.data.transform(G.T(0.023, py, 0.61) @ Matrix.Rotation(math.radians(4), 4, 'Z') @ G.T(-0.023, -py, -0.61))
