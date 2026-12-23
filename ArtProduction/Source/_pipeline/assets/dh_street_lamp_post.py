# DH_STREET_LAMP_POST | StreetLampPost legacy perimeter lamp. 0.567 x 4.15 x 1.385 (Unity). Stone plinth, leaning
# timber post with an iron gooseneck arm and an amber-glazed shade over the lamp. No light exported.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from legacy_common import *

ASSET_ID = 'DH_STREET_LAMP_POST'
NAME = 'StreetLampPost'
SEED = 727
TEX_SIZE = 2048
EMISSION = True
SLOTS = ['StonePlinth', 'WoodPost', 'IronMetal', 'LanternGlass']
FINISH_TO_SLOT = {'Stone': 'StonePlinth', 'Wood': 'WoodPost', 'Iron': 'IronMetal', 'Glass': 'LanternGlass'}
CAPS = {'LOD0': 3600, 'LOD1': 1120, 'LOD2': 190}
SPEC_DIMS_UNITY = [0.567, 4.15, 1.385]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.567, 1.385, 4.15)
COLLIDERS = []
ANCHORS = {'LampCentre': ((0.0, -0.95, 3.7), 'lamp centre')}
NOTES = ['Slots follow the OBJ groups StonePlinth / WoodPost / IronMetal / LanternGlass; glass has a small amber emission mask.']


def materials():
    return {'Stone': DM.stone('SRC_Stone', base='#7a776e'), 'Wood': DM.wood('SRC_Wood', '#6a5a48', '#3a2e24', '#6a6660', 9.0, weather_amt=0.7),
            'Iron': DM.iron('SRC_Iron', rust_amt=1.2), 'Glass': DM.glass('SRC_Glass', '#7a4a16', '#FF8A24')}


def build(lod):
    s = (16, 8, 6)[lod]
    G.box('Plinth', (0.567, 0.567, 0.45), (0, 0.2, 0.225), 'Stone', 'z', bevel=0.03 if lod == 0 else 0, segs=1, drop=((0, 0, -1),))
    if lod == 0:
        G.box('PlinthCap', (0.6, 0.6, 0.06), (0, 0.2, 0.48), 'Stone', 'x', bevel=0.012)
    # leaning post
    lean = math.radians(3.5)
    m = G.T(0, 0.2, 0.45) @ Matrix.Rotation(-lean, 4, 'X')
    G.box('Post', (0.16, 0.16, 3.4), (0, 0, 0), 'Wood', 'z', mat=m @ G.T(0, 0, 1.7), bevel=0.015 if lod == 0 else 0, sel='z')
    top = m @ Vector((0, 0, 3.4))
    # iron bands
    if lod < 2:
        for k, z in enumerate((0.2, 3.2)):
            G.box(f'Band_{k}', (0.17, 0.17, 0.05), (0, 0, 0), 'Iron', 'z', mat=m @ G.T(0, 0, z), drop=((0, 0, 1), (0, 0, -1)))
    # gooseneck arm toward -Y
    arm = [top + Vector((0, 0.0, -0.1)), top + Vector((0, -0.25, 0.15)), top + Vector((0, -0.7, 0.2)), top + Vector((0, -0.95, 0.05))]
    G.tube('Arm', arm, 0.025, (8, 6, 4)[lod], radius=0.15 if lod == 0 else 0.0, fsegs=3, finish='Iron')
    if lod < 2:
        G.tube('Brace', [top + Vector((0, 0.0, -0.6)), top + Vector((0, -0.4, 0.05))], 0.015, (6, 4)[lod], finish='Iron')
    # shade + glazed lamp
    lamp = top + Vector((0, -0.95, -0.03))
    G.lathe('Shade', [(0.0, 0.08), (0.08, 0.06), (0.2, -0.05), (0.21, -0.06), (0.19, -0.06), (0.07, 0.04), (0.0, 0.05)] if lod < 2 else
            [(0.0, 0.08), (0.21, -0.06), (0.0, 0.0)], s, Matrix.Translation(lamp), 'Iron')
    G.lathe('Lamp', [(0.0, -0.04), (0.06, -0.06), (0.08, -0.12), (0.06, -0.2), (0.0, -0.22)], (12, 8, 6)[lod],
            Matrix.Translation(lamp), 'Glass')
