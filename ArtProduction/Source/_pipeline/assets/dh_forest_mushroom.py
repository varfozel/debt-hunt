# DH_FOREST_MUSHROOM | ForestMushroom bolete cluster (pickup Visual). Unity 0.36 x 0.2133 x 0.2822. Off-centre cluster
# rooted on a soil plug: chestnut bun caps, cream pores, split stout stems. V02: older, insect-nibbled, tilted cap.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_FOREST_MUSHROOM'
NAME = 'ForestMushroom'
SEED = 293
TEX_SIZE = 1024
SLOTS = ['Mat_ForestMushroom_Stem', 'Mat_ForestMushroom_Cap']
FINISH_TO_SLOT = {'Stem': 'Mat_ForestMushroom_Stem', 'Soil': 'Mat_ForestMushroom_Stem', 'Cap': 'Mat_ForestMushroom_Cap',
                  'Pores': 'Mat_ForestMushroom_Cap'}
CAPS = {'LOD0': 1250, 'LOD1': 380, 'LOD2': 74}
SPEC_DIMS_UNITY = [0.36, 0.21331, 0.28223]
FIT_MAX = 0.2
ORIGINAL_GLB = None
OVERLAY_BOX = (0.36, 0.28223, 0.21331)
COLLIDERS = [{'type': 'SphereCollider', 'center': [0, 0.16, 0], 'radius': 0.24}]
ANCHORS = {'StemAtSoil': ((-0.075, 0.0, 0.0), 'stem base at soil'),
           'Grip': ((-0.075, 0.0, 0.07), 'grip metadata only')}
NOTES = ['Edible bolete silhouette (broad bun caps on stout stems) distinct from Cover6 caps.',
         'Codex: check Unity import axes against the Visual child (OBJ source, child scale 0.8803).']
INTEGRATION = ['Replace the Visual mesh only; no pickup scripts or physics in the render asset.']
VARIANT_NOTES = {'V01': ['Fresh pair plus button.'], 'V02': ['Older: nibbled cap rim, tilted secondary cap, darker pores.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Stem': DM.fungus('SRC_Stem', '#d8cbb0', '#b8a07a', rough=(0.5, 0.8)),
            'Soil': DM.stone('SRC_Soil', base='#3a2a1e', rough=(0.8, 0.95)),
            'Cap': DM.fungus('SRC_Cap', '#7a4a26' if VAR == 'V01' else '#5e3a20', '#a06a3a', rough=(0.35, 0.65)),
            'Pores': DM.fungus('SRC_Pores', '#d8c890' if VAR == 'V01' else '#a89a5a', '#c0b070', rough=(0.6, 0.85))}


def bolete(prefix, x, y, h, cr, lod, tilt=0.0, nib=False, r=None):
    seg = (16, 8, 6)[lod]
    if lod == 2:
        m = G.T(x, y, 0) @ Matrix.Rotation(tilt, 4, 'Y')
        G.lathe(f'{prefix}Stem', [(cr * 0.4, 0.0), (cr * 0.4, h * 0.95)], 5, m, 'Stem')
        G.lathe(f'{prefix}Cap', [(0.0, h * 0.9), (cr, h * 0.95), (cr * 0.6, h * 1.25), (0.0, h * 1.3)], 6, m, 'Cap')
        return
    m = G.T(x, y, 0) @ Matrix.Rotation(tilt, 4, 'Y')
    sr = cr * 0.42
    G.lathe(f'{prefix}Stem', [(0.0, 0.0), (sr * 0.8, 0.0), (sr * 1.15, h * 0.2), (sr, h * 0.6), (sr * 0.8, h * 0.95),
                              (0.0, h * 0.95)], seg, m, 'Stem')
    o = G.lathe(f'{prefix}Cap', [(0.0, h * 0.92), (cr * 0.85, h * 0.9), (cr, h * 0.98), (cr * 0.95, h * 1.08),
                                 (cr * 0.75, h * 1.2), (cr * 0.4, h * 1.28), (0.0, h * 1.3)], (20, 10, 6)[lod], m, 'Cap')
    if lod == 0:
        G.lathe(f'{prefix}Pores', [(0.0, h * 0.9 - 0.001), (cr * 0.86, h * 0.9 - 0.002), (cr * 0.82, h * 0.905), (0.0, h * 0.905)],
                16, m, 'Pores')
        if nib and r:
            for v in o.data.vertices:
                if (v.co - Vector((x + cr, y, h))).length < cr * 0.5:
                    v.co.z -= 0.006


def build(lod):
    r = random.Random(5 if VAR == 'V01' else 6)
    G.cyl('SoilPlug', 0.14, 0.029, (12, 6, 4)[lod], G.T(0.0, 0.0, 0.0055), 'Soil', r2=0.12, caps=(False, True))
    bolete('A_', -0.075, 0.0, 0.16, 0.085, lod, tilt=math.radians(-6), nib=VAR == 'V02', r=r)
    if lod < 2:
        bolete('B_', 0.10, 0.075, 0.10, 0.06, lod, tilt=math.radians(14 if VAR == 'V01' else 26))
    if lod == 0:
        bolete('C_', 0.02, -0.105, 0.05, 0.028, lod, tilt=math.radians(-10))
