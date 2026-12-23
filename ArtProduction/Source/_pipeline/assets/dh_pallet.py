# DH_PALLET | Pallet reuse timber skid. Unity 1.194 x 0.136 x 0.898. Top at Y .136 (box bottom .456 on .32 deck).
import math, random
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_PALLET'
NAME = 'Pallet'
SEED = 233
TEX_SIZE = 1024
SLOTS = ['Oak', 'Heartwood']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Heartwood', 'Iron': 'Heartwood'}
CAPS = {'LOD0': 470, 'LOD1': 150, 'LOD2': 36}
SPEC_DIMS_UNITY = [1.194, 0.136, 0.898]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Pallet.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.194, 0.136, 0.898], 'center': [0, 0.068, 0]}]
ANCHORS = {f'StackContact_{i}': ((sx * 0.468, sy * 0.39, 0.136), 'stack contact on the top deck') for i, (sx, sy) in
           enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)])}
NOTES = ['Seven staggered top slats, three runners with fork tunnels, blackened nail heads flush on the deck.']
INTEGRATION = ['Swap Pallet render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: one slat replaced by a narrower board, one slat split short at a corner, darker weathering.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    wa = 0.4 if VAR == 'V01' else 0.75
    return {'Oak': DM.wood('SRC_Oak', '#b39066', '#6a4f38', '#8e8a80', 11.0, weather_amt=wa),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=wa),
            'Iron': DM.iron('SRC_Iron', '#2a2c2c', '#383a3a')}


def build(lod):
    r = random.Random(3 if VAR == 'V01' else 4)
    if lod == 2:
        G.box('Deck', (1.194, 0.898, 0.032), (0, 0, 0.12), 'Oak', 'x')
        for k, x in enumerate((-0.468, 0.468)):
            G.box(f'Runner_{k}', (0.111, 0.895, 0.104), (x, 0, 0.052), 'Heartwood', 'y', drop=((0, 0, -1), (0, 0, 1)))
        return
    for k, x in enumerate((-0.468, 0.0, 0.468)):
        if lod == 0:
            # runner with two fork-tunnel notches
            prof = [(-0.449, 0.0), (-0.28, 0.0), (-0.28, 0.035), (-0.12, 0.035), (-0.12, 0.0), (0.12, 0.0), (0.12, 0.035),
                    (0.28, 0.035), (0.28, 0.0), (0.449, 0.0), (0.449, 0.104), (-0.449, 0.104)]
            G.prism(f'Runner_{k}', prof, 'x', x - 0.0555, x + 0.0555, 'Heartwood', 'y')
        else:
            G.box(f'Runner_{k}', (0.111, 0.895, 0.104), (x, 0, 0.052), 'Heartwood', 'y', drop=((0, 0, -1),))
    for k in range(7):
        y = -0.393 + k * 0.131
        w = 0.112 if not (VAR == 'V02' and k == 2) else 0.09
        ln = 1.194 if not (VAR == 'V02' and k == 6) else 0.95
        xo = 0.0 if ln == 1.194 else -(1.194 - ln) / 2
        G.box(f'Slat_{k}', (ln, w, 0.032), (xo, y, 0.12), 'Oak', 'x', drop=((0, 0, -1),) if lod else ())
        if lod == 0:
            for j, x in enumerate((-0.468, 0.0, 0.468)):
                if xo - ln / 2 <= x <= xo + ln / 2:
                    for dy in ((-0.028,) if (k + j) % 2 else (0.028,)):
                        G.cyl(f'Nail_{k}{j}{dy}', 0.006, 0.002, 4, G.T(x + r.uniform(-0.02, 0.02), y + dy, 0.1365), 'Iron',
                              caps=(False, True))
    if lod == 0:
        for k, y in enumerate((-0.393, 0.0, 0.393)):
            G.box(f'Bottom_{k}', (1.05, 0.10, 0.018), (0, y, 0.009), 'Oak', 'x') if False else None
