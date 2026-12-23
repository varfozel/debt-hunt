# DH_KIT_ROOF | KitRoof steep wet outbuilding roof. Unity 9.46726 x 2.3101 x 3.0, 24 deg pitch matching KitGable.
# Repeats along Unity Z every 3 m; no end caps. Rafters + sheathing within the original 0.16 slab, lapped shake rows,
# folded ridge flashing, interrupted moss strips.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_KIT_ROOF'
NAME = 'KitRoof'
SEED = 67
MODE = 'trim'
SLOTS = ['ShadowWood', 'Oxide', 'Iron']
FINISH_TO_SLOT = {'ShadowWood': 'ShadowWood', 'ShadowWoodMoss': 'ShadowWood', 'Heartwood': 'ShadowWood',
                  'Oxide': 'Oxide', 'Iron': 'Iron'}
CAPS = {'LOD0': 1550, 'LOD1': 480, 'LOD2': 86}
SPEC_DIMS_UNITY = [9.46726, 2.310094, 3.0]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitRoof.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [9.46726, 2.31009, 3.0], 'center': [0, 1.15505, 0]}]
ZOFF = 0.0401
PITCH = math.radians(24)
ANCHORS = {'Ridge': ((0, 0, 2.27 + ZOFF - 0.0001), 'ridge centreline'),
           'Eave_L': ((-4.62, 0, 0.0 + ZOFF), 'left eave line'), 'Eave_R': ((4.62, 0, 0.0 + ZOFF), 'right eave line')}
NOTES = ['Section reproduces the original 24 deg slabs (centre +-2.31, 5.05 long, 0.16 thick) so KitGable seats unchanged.',
         'Moss rides the moss band of the ShadowWood trim sheet; flashing uses the Oxide tiling sheet.']
INTEGRATION = ['Swap KitRoof render mesh only; keep BoxCollider.', 'Overlay three bays: rows run full 3.0 m so seams align.']
VARIANT_NOTES = {'V02': ['B: heavier moss, one shake gap exposing sheathing, slipped shake at the eave.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = K.wood_mats('ShadowWood', 'Heartwood', moss=True)
    m['Oxide'] = DM.paint('SRC_Oxide', '#6f4a3a', chip_to='#4f585a', chip_amt=1.2)
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def slope_m(s, along, normal_off, y=0.0):
    """Frame on slope side s (-1 left, +1 right). local x up-slope toward ridge, local z outward normal."""
    # slab centre line
    c = Vector((-2.31, 0, 1.06 + ZOFF))
    u = Vector((math.cos(PITCH), 0, math.sin(PITCH)))
    n = Vector((-math.sin(PITCH), 0, math.cos(PITCH)))
    p = c + u * along + n * normal_off
    m = G.T(p.x, y, p.z) @ Matrix.Rotation(-PITCH, 4, 'Y')
    if s > 0:
        m = Matrix.Diagonal((-1, 1, 1, 1)) @ m
    return m


def build(lod):
    r = random.Random(31 if VAR == 'V01' else 32)
    if lod == 2:
        for s in (-1, 1):
            G.box(f'Slab_{s}', (5.05, 3.0, 0.16), (0, 0, 0), 'ShadowWood', 'x', mat=slope_m(s, 0, 0),
                  drop=((0, 1, 0), (0, -1, 0)))
        G.box('RidgeCap', (0.25, 3.0, 0.18), (0, 0, 2.18 + ZOFF), 'Oxide', 'y', drop=((0, 1, 0), (0, -1, 0), (0, 0, -1)))
        return
    for s in (-1, 1):
        # sheathing (top 0.03 of the slab) and rafters (lower 0.13)
        G.box(f'Sheathing_{s}', (5.05, 3.0, 0.03), (0, 0, 0), 'ShadowWood', 'y', mat=slope_m(s, 0, 0.065),
              drop=((0, 1, 0), (0, -1, 0)))
        if lod == 0:
            for j, y in enumerate((-1.0, 0.0, 1.0)):
                G.box(f'Rafter_{s}{j}', (5.05, 0.075, 0.13), (0, 0, 0), 'Heartwood', 'x', mat=slope_m(s, 0.0, -0.015, y),
                      bevel=0.008, sel='x', drop=((-1, 0, 0),) if False else ())
        else:
            G.box(f'Rafter_{s}', (5.05, 0.075, 0.13), (0, 0, 0), 'Heartwood', 'x', mat=slope_m(s, 0.0, -0.015, 0.0))
        # shake rows (10), lapped, butts down-slope
        for k in range(10):
            # row centre measured along slope from slab centre: original rows at x = -0.24 - 0.47k
            xr = -0.24 - 0.47 * k
            along = (xr + 2.31) / math.cos(PITCH)
            if lod == 1:
                G.box(f'Row_{s}{k}', (0.55, 3.0, 0.03), (0, 0, 0), 'ShadowWood', 'x',
                      mat=slope_m(s, along, 0.08 + 0.015 + 0.012) @ Matrix.Rotation(math.radians(2.5), 4, 'Y'),
                      drop=((0, 1, 0), (0, -1, 0), (0, 0, -1)))
                continue
            y = -1.5
            j = 0
            while y < 1.5 - 1e-4:
                w = min(r.uniform(0.42, 0.78), 1.5 - y)
                if 1.5 - (y + w) < 0.2:
                    w = 1.5 - y
                if VAR == 'V02' and s < 0 and k == 4 and j == 2:
                    y += w
                    j += 1
                    continue
                t = r.uniform(0.022, 0.032)
                ln = 0.55 + (r.uniform(-0.07, -0.04) if k == 9 else 0.0)
                slip = -0.06 if (VAR == 'V02' and s > 0 and k == 9 and j == 1) else 0.0
                moss_p = 0.12 if VAR == 'V01' else 0.3
                fin = 'ShadowWoodMoss' if (r.random() < moss_p and 3 <= k <= 8) else 'ShadowWood'
                m = slope_m(s, along + slip + (0.55 - ln) / 2, 0.08 + t / 2 + 0.006, y + w / 2) @ \
                    Matrix.Rotation(math.radians(2.5), 4, 'Y')
                G.box(f'Shake_{s}{k}_{j}', (ln, w - 0.006, t), (0, 0, 0), fin, 'x', mat=m,
                      drop=((0, 0, -1),))
                y += w
                j += 1
    # ridge: beam + folded flashing
    G.box('RidgeBeam', (0.20, 3.0, 0.14), (0, 0, 2.13 + ZOFF), 'ShadowWood', 'y', drop=((0, 1, 0), (0, -1, 0)))
    fl = [(-0.165, 2.19), (0.0, 2.27), (0.165, 2.19), (0.160, 2.183), (0.0, 2.262), (-0.160, 2.183)]
    G.prism('Flashing', [(x, z + ZOFF - 0.0001) for x, z in fl], 'y', -1.5, 1.5, 'Oxide', 'y', caps=(lod == 0, lod == 0))
    if lod == 0:
        for j, y in enumerate((-1.2, -0.4, 0.4, 1.2)):
            for s in (-1, 1):
                G.cyl(f'FlashNail_{j}{s}', 0.008, 0.004, 5, G.T(s * 0.12, y, 2.21 + ZOFF) @
                      Matrix.Rotation(s * PITCH, 4, 'Y'), 'Iron', caps=(False, True))
