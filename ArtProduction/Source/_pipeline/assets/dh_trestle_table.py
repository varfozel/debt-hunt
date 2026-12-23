# DH_TRESTLE_TABLE | TrestleTable cabin debt table. Unity 1.55 x 0.766 x 0.83. Top plane Y .766 kept clear.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_TRESTLE_TABLE'
NAME = 'TrestleTable'
SEED = 107
TEX_SIZE = 2048
SLOTS = ['Oak', 'Heartwood', 'ShadowWood']
FINISH_TO_SLOT = {'OakTop': 'Oak', 'Oak': 'Oak', 'Heartwood': 'Heartwood', 'ShadowWood': 'ShadowWood', 'Iron': 'ShadowWood'}
CAPS = {'LOD0': 1650, 'LOD1': 510, 'LOD2': 88}
SPEC_DIMS_UNITY = [1.55, 0.766, 0.83]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/TrestleTable.glb'
COLLIDERS = [{'type': 'MeshCollider', 'note': 'existing MeshCollider keeps its own mesh asset; render mesh swap only'}]
TOP = 0.766
ANCHORS = {'TabletopCentre': ((0, 0, TOP), 'payment / lamp / book plane'),
           'TrestleFoot_L': ((-0.58, 0, 0), 'trestle foot'), 'TrestleFoot_R': ((0.58, 0, 0), 'trestle foot')}
NOTES = ['Top surface flat at Y .766 with nothing above it; candle stain and hand polish are surface-only.']
INTEGRATION = ['Swap TrestleTable render mesh only; the existing MeshCollider mesh asset must not be overwritten.',
               'World height 1.086 on .32 deck unchanged (top at .766).']
VARIANT_NOTES = {'V02': ['B: one trestle leg splinted with an iron strap, different board widths, a wedge missing.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'OakTop': DM.wood('SRC_OakTop', '#b08a5e', '#5a412d', '#8e8678', 12.0, rough=(0.38, 0.62), weather_amt=0.1),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.2),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.2),
            'ShadowWood': DM.wood('SRC_ShadowWood', '#4f3d31', '#221a15', '#5b5d5c', 7.0, (0.66, 0.86)),
            'Iron': DM.iron('SRC_Iron')}


def leg_box(name, p0, p1, w, d, fin, lod, y):
    """Splayed leg in the XZ... here legs splay in Y: p0/p1 are (y, z)."""
    v = Vector((p1[0] - p0[0], p1[1] - p0[1]))
    ang = math.atan2(v.x, v.y)
    m = G.T(y, (p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2) @ Matrix.Rotation(-ang, 4, 'X')
    return G.box(name, (w, d, v.length), (0, 0, 0), fin, 'z', mat=m, bevel=0.006 if lod == 0 else 0, sel='z')


def build(lod):
    r = random.Random(17 if VAR == 'V01' else 18)
    if lod == 2:
        G.box('Top', (1.55, 0.83, 0.045), (0, 0, TOP - 0.0225), 'OakTop', 'x')
        for sx in (-1, 1):
            for sy in (-1, 1):
                leg_box(f'Leg_{sx}{sy}', (sy * 0.33, 0.02), (sy * 0.14, 0.70), 0.06, 0.06, 'Heartwood', 1, sx * 0.58)
        G.box('Stretcher', (1.2, 0.05, 0.08), (0, 0, 0.30), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
        return
    # broad boards
    widths = [0.29, 0.25, 0.29] if VAR == 'V01' else [0.33, 0.22, 0.28]
    y = -0.415
    for k, w in enumerate(widths):
        G.box(f'Board_{k}', (1.55, w - 0.004, 0.045), (0, y + w / 2, TOP - 0.0225), 'OakTop', 'x',
              bevel=0.005 if lod == 0 else 0, segs=2 if lod == 0 else 1,
              sel=lambda e: e.verts[0].co.z > 0 and e.verts[1].co.z > 0)
        y += w
    for sx in (-1, 1):
        G.box(f'Cleat_{sx}', (0.07, 0.74, 0.035), (sx * 0.66, 0, TOP - 0.045 - 0.0175), 'Heartwood', 'y')
        x = sx * 0.58
        # trestle: bearer, splayed legs, foot, cross brace
        G.box(f'Bearer_{sx}', (0.07, 0.62, 0.07), (x, 0, TOP - 0.08 - 0.035), 'Heartwood', 'y',
              bevel=0.006 if lod == 0 else 0, sel='y')
        for sy in (-1, 1):
            leg_box(f'Leg_{sx}{sy}', (sy * 0.33, 0.045), (sy * 0.16, TOP - 0.1), 0.065, 0.06, 'Heartwood', lod, x)
        G.box(f'Foot_{sx}', (0.075, 0.80, 0.05), (x, 0, 0.025), 'Heartwood', 'y', bevel=0.006 if lod == 0 else 0,
              sel='y', drop=((0, 0, -1),))
        if lod == 0:
            # through-pins at leg/foot and leg/bearer joints
            for sy in (-1, 1):
                for (yy, zz) in ((sy * 0.32, 0.03), (sy * 0.17, TOP - 0.115)):
                    G.cyl(f'Pin_{sx}{sy}{zz:.2f}', 0.009, 0.08, 6, G.T(x, yy, zz) @ G.RY90, 'Oak', grain='z')
            if VAR == 'V02' and sx > 0:
                G.box('Splint', (0.072, 0.004, 0.22), (x, 0, 0), 'Iron', 'z',
                      mat=G.T(x, -0.255 - 0.034, 0.30) @ Matrix.Rotation(math.radians(14), 4, 'X'))
    # stretcher with through tenons and wedges
    G.box('Stretcher', (1.30, 0.05, 0.08), (0, 0, 0.30), 'Heartwood', 'x', bevel=0.006 if lod == 0 else 0, sel='x')
    if lod == 0:
        for sx in (-1, 1):
            if VAR == 'V02' and sx < 0:
                continue
            G.prism(f'Wedge_{sx}', [(-0.012, 0.25), (0.012, 0.25), (0.006, 0.36), (-0.006, 0.36)], 'y', -0.03, 0.03,
                    'Oak', 'z') if False else \
                G.prism(f'Wedge_{sx}', [(sx * 0.635 - 0.008, 0.25), (sx * 0.635 + 0.008, 0.25), (sx * 0.635 + 0.004, 0.35),
                                        (sx * 0.635 - 0.004, 0.35)], 'y', -0.032, 0.032, 'Oak', 'z')
