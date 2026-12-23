# DH_KIT_TIMBER | KitTimber settlement shed siding. Unity 3.0 x 3.0 x 0.26. Board-and-batten front, rails inside.
import random
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_KIT_TIMBER'
NAME = 'KitTimber'
SEED = 53
MODE = 'trim'
SPLASH = True
DAMP_Z = 0.5
SLOTS = ['ShadowWood', 'Heartwood', 'Oak']
FINISH_TO_SLOT = {'ShadowWood': 'ShadowWood', 'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Iron': 'ShadowWood'}
CAPS = {'LOD0': 650, 'LOD1': 230, 'LOD2': 32}
SPEC_DIMS_UNITY = [3.0, 3.0, 0.26]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitTimber.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 3.0, 0.26], 'center': [0, 1.5, 0]}]
ANCHORS = {'Sill': ((0, 0, 0.0), 'sill plate on support plane'), 'TopPlate': ((0, 0, 3.0), 'top plate, Y 3 cap')}
NOTES = ['Splash strip: lower 0.42 m of every board is a separate piece mapped to the damp band of the ShadowWood sheet.']
INTEGRATION = ['Swap KitTimber render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V01': ['Dry variant.'], 'V02': ['Rain-darkened variant: damp band rises to 1.4 m, one pale replacement board, one batten lost.']}
VAR = 'V01'


def set_variant(v):
    global VAR, DAMP_Z
    VAR = v
    DAMP_Z = 0.5 if v == 'V01' else 1.6


def materials():
    m = K.wood_mats('ShadowWood', 'Heartwood', 'Oak')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def build(lod):
    r = random.Random(11 if VAR == 'V01' else 12)
    if lod == 2:
        G.box('Wall', (3.0, 0.26, 3.0), (0, 0, 1.5), 'ShadowWood', 'z', drop=((0, 0, -1),))
        return
    for s in (-1, 1):
        G.box(f'Post_{s}', (0.16, 0.26, 3.0), (s * 1.42, 0, 1.5), 'Heartwood', 'z', bevel=0.012 if lod == 0 else 0,
              sel='z', drop=((0, 0, -1),))
    G.box('Sill', (2.68, 0.20, 0.12), (0, 0.03, 0.06), 'Heartwood', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)))
    G.box('TopPlate', (2.68, 0.22, 0.12), (0, 0.02, 2.94), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    for k, z in enumerate((1.0, 2.0)):
        G.box(f'Rail_{k}', (2.68, 0.10, 0.12), (0, 0.08, z), 'Oak', 'x', bevel=0.008 if lod == 0 else 0, sel='x',
              drop=((1, 0, 0), (-1, 0, 0)))
    split = 0.42 if VAR == 'V01' else 1.4
    # boards (behind battens) with uneven bottoms
    x = -1.34
    k = 0
    xs = []
    while x < 1.34 - 0.01:
        w = min(r.uniform(0.17, 0.24), 1.34 - x)
        if 1.34 - (x + w) < 0.08:
            w = 1.34 - x
        zb = r.uniform(0.0, 0.035)
        fin = 'Oak' if (VAR == 'V02' and k == 5) else 'ShadowWood'
        a, b = x + 0.002, x + w - 0.002
        if lod == 0:
            G.box(f'Board_{k}L', (b - a, 0.025, split - zb), ((a + b) / 2, -0.0925, (zb + split) / 2), fin, 'z',
                  drop=((0, 1, 0),))
            G.box(f'Board_{k}U', (b - a, 0.025, 2.97 - split), ((a + b) / 2, -0.0925, (split + 2.97) / 2), fin, 'z',
                  drop=((0, 1, 0), (0, 0, -1)))
        else:
            G.box(f'Board_{k}', (b - a, 0.025, 2.97 - zb), ((a + b) / 2, -0.0925, (zb + 2.97) / 2), fin, 'z',
                  drop=((0, 1, 0),))
        xs.append(x + w)
        x += w
        k += 1
    if lod == 0:
        for j, xb in enumerate(xs[:-1]):
            if VAR == 'V02' and j == 2:
                continue
            zb = r.uniform(0.02, 0.06)
            G.box(f'BattenL_{j}', (0.055, 0.025, split - zb), (xb, -0.1175, (zb + split) / 2), 'ShadowWood', 'z',
                  drop=((0, 1, 0),))
            G.box(f'BattenU_{j}', (0.055, 0.025, 2.96 - split), (xb, -0.1175, (split + 2.96) / 2), 'ShadowWood', 'z',
                  drop=((0, 1, 0), (0, 0, -1)))
