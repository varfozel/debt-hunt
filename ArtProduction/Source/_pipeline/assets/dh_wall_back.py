# DH_WALL_BACK | Wall_Back rear cabin wall. Source box 7.0 x 3.4 x 0.28 (Unity), centred pivot.
# Exterior clapboard on -Z (Unity, rear of cabin), interior boarding on +Z. Lapped corners alternate at the ends.
import random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K
from base_common import *

ASSET_ID = 'DH_WALL_BACK'
NAME = 'Wall_Back'
SEED = 113
DAMP_Z = -1.2
SLOTS = ['Oak', 'ShadowWood']
FINISH_TO_SLOT = {'Oak': 'Oak', 'ShadowWood': 'ShadowWood', 'Heartwood': 'ShadowWood'}
CAPS = {'LOD0': 850, 'LOD1': 270, 'LOD2': 60}
SPEC_DIMS_UNITY = [7.0, 3.4, 0.28]
OVERLAY_BOX = (7.0, 0.28, 3.4)
COLLIDERS = []
ANCHORS = {'SeamL': ((-3.5, 0, 0), 'box end plane'), 'SeamR': ((3.5, 0, 0), 'box end plane')}
NOTES = ['Warped clapboard (+-0.2 deg bow per board), lapped corners alternate 6 cm at the box end planes, water line at the foot.']


def materials():
    return K.wood_mats('Oak', 'ShadowWood', 'Heartwood')


def build(lod):
    r = random.Random(4)
    hz = 1.7
    if lod == 2:
        G.box('Wall', (7.0, 0.28, 3.4), (0, 0, 0), 'ShadowWood', 'x')
        return
    G.box('Core', (6.88, 0.20, 3.4), (0, 0, 0), 'Heartwood', 'x', drop=((1, 0, 0), (-1, 0, 0)) if lod else ())
    if lod == 0:
        n = 17
        h = 3.4 / n
        for k in range(n):
            ext = 3.5 if k % 2 == 0 else 3.44
            zb = -hz + k * h
            zt = zb + h + (0.025 if k < n - 1 else 0)
            prof = [(-0.10, zb), (-0.138, zb), (-0.112, zt), (-0.10, zt)]
            o = G.prism(f'Clap_{k}', prof, 'x', -ext, ext, 'ShadowWood', 'x')
            ang = r.uniform(-0.0012, 0.0012) if 0 < k < n - 1 else 0.0
            o.data.transform(Matrix.Translation((0, -0.1, zb)) @ Matrix.Rotation(ang, 4, 'Y') @ Matrix.Translation((0, 0.1, -zb)))
        K.vertical_boards('Int', -3.44, 3.44, -hz, hz, 0.10, 0.14, 'Oak', lod, widths=(0.22, 0.3), rng=r,
                          drop=((0, -1, 0),))
    else:
        n = 17
        h = 3.4 / n
        for k in range(n):
            ext = 3.5 if k % 2 == 0 else 3.44
            zb = -hz + k * h
            G.box(f'Clap_{k}', (2 * ext, 0.03, h), (0, -0.115, zb + h / 2), 'ShadowWood', 'x', drop=((0, 1, 0),))
        G.box('Int', (6.88, 0.04, 3.4), (0, 0.12, 0), 'Oak', 'x', drop=((0, -1, 0),))
