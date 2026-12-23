# DH_KIT_DECK | KitDeck mill loading floor. Model frame: Z up, front -Y. Unity 2.997 x 0.32 x 3.0.
# Walking plane Z .32, 12 cupped planks on three bearers and two sleepers, flush countersunk dogs.
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_DECK'
NAME = 'KitDeck'
SEED = 41
MODE = 'trim'
SPLASH = True
SLOTS = ['Oak', 'Heartwood', 'ShadowWood']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Heartwood', 'ShadowWood': 'ShadowWood', 'Iron': 'ShadowWood'}
CAPS = {'LOD0': 420, 'LOD1': 180, 'LOD2': 24}
SPEC_DIMS_UNITY = [2.997, 0.32, 3.0]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitDeck.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [2.997, 0.32, 3.0], 'center': [0, 0.16, 0]}]
ANCHORS = {f'EdgeCentre_{k}': (p, 'snap: edge centre on walking plane') for k, p in
           {'N': (0, 1.5, 0.32), 'S': (0, -1.5, 0.32), 'E': (1.4985, 0, 0.32), 'W': (-1.4985, 0, 0.32)}.items()}
NOTES = ['Walking plane at Y .32 held by plank edges; plank centres cup 3 mm. No raised fasteners on the walk surface.',
         'Planks run along Unity Z so the 3 m pitch repeats grain phase across seams.']
INTEGRATION = ['Swap KitDeck render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: asymmetric wear - two narrow replacement boards, one corner plank broken short, split rear sleeper.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0),
            'ShadowWood': DM.wood('SRC_ShadowWood', '#4f3d31', '#221a15', '#5b5d5c', 7.0, (0.66, 0.86)),
            'Iron': DM.iron('SRC_Iron')}


def plank(name, x0, x1, y0, y1, lod, cup=0.003, top=0.32, th=0.06):
    if lod == 0:
        w = x1 - x0
        prof = [(x0, top - th), (x1, top - th), (x1, top), (x0 + w * 0.5, top - cup), (x0, top)]
        return G.prism(name, prof, 'y', y0, y1, 'Oak', 'y')
    return G.box(name, (x1 - x0, y1 - y0, th), ((x0 + x1) / 2, (y0 + y1) / 2, top - th / 2), 'Oak', 'y',
                 drop=((0, 0, -1),))


def build(lod):
    r = random.Random(7)
    W = 2.997
    if lod == 2:
        G.box('Slab', (W, 3.0, 0.06), (0, 0, 0.29), 'Oak', 'y', drop=((0, 0, -1),))
        for s in (-1, 1):
            G.box(f'Bearer_{s}', (0.14, 3.0, 0.26), (s * 1.30, 0, 0.13), 'ShadowWood', 'y',
                  drop=((0, 0, -1), (0, 0, 1), (-s, 0, 0)))
        return
    pitch = 0.25
    for k in range(12):
        xc = -1.375 + k * pitch
        x0, x1 = xc - 0.1235, xc + 0.1235
        if VAR == 'V02' and k == 4:
            plank(f'Plank_{k}a', x0, x0 + 0.12, -1.5, 1.5, lod)
            plank(f'Plank_{k}b', x0 + 0.1235, x1, -1.5, 1.5, lod)
            continue
        if VAR == 'V02' and k == 11 and lod == 0:
            # broken corner: short plank with ragged end plus loose stub
            plank(f'Plank_{k}', x0, x1, -1.5, 1.12, lod)
            G.prism(f'PlankBreak_{k}', [(x0, 1.12), (x1, 1.12), (x1, 1.17), (x0 + 0.17, 1.15), (x0 + 0.09, 1.2), (x0 + 0.03, 1.14)],
                    'z', 0.26, 0.317, 'Oak', 'y')
            continue
        plank(f'Plank_{k}', x0, x1, -1.5, 1.5, lod)
    for i, x in enumerate((-1.30, 0.0, 1.30)):
        G.box(f'Bearer_{i}', (0.14, 3.0, 0.20), (x, 0, 0.16), 'ShadowWood', 'y',
              bevel=0.01 if lod == 0 else 0, sel='y', drop=((0, 0, 1),) if lod == 0 else ((0, 0, 1), (0, 0, -1)))
    for i, y in enumerate((-1.32, 1.32)):
        if VAR == 'V02' and i == 1:
            for j, (xa, xb) in enumerate(((-1.47, -0.08), (0.02, 1.47))):
                G.box(f'Sleeper_{i}{j}', (xb - xa, 0.17, 0.058), ((xa + xb) / 2, y + 0.01 * j, 0.029), 'Heartwood', 'x',
                      drop=((0, 0, -1),) if lod else ())
            continue
        G.box(f'Sleeper_{i}', (2.94, 0.18, 0.06), (0, y, 0.03), 'Heartwood', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)) if lod else ())
    if lod == 0:
        # iron dog cramps tying outer bearers to sleepers (sides only, nothing on the walk plane)
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.prism(f'Dog_{sx}{sy}', [(sy * 1.32 - 0.02, 0.02), (sy * 1.32 + 0.02, 0.02), (sy * 1.32 + 0.02, 0.10),
                                          (sy * 1.32 - 0.02, 0.10)], 'x', sx * 1.37, sx * 1.378, 'Iron', 'z')
