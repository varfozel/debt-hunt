# DH_BERRY_CLUSTER | BerryCluster picked berry sprig (pickup Visual). Unity 0.28 x 0.1479 x 0.1954. Rigid, lying on
# its side: short forked woody stem, dusty-bloom fruit with star calyx, a few leaves. Fruit hue matches the bush.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import veg_common as V

ASSET_ID = 'DH_BERRY_CLUSTER'
NAME = 'BerryCluster'
SEED = 283
TEX_SIZE = 1024
SLOTS = ['Mat_BerryBushLeaf', 'Mat_BerryRed', 'Mat_BerryBushLeaf_2']
FINISH_TO_SLOT = {'Leaf': 'Mat_BerryBushLeaf', 'Berry': 'Mat_BerryRed', 'Calyx': 'Mat_BerryRed', 'Bark': 'Mat_BerryBushLeaf_2'}
CAPS = {'LOD0': 1050, 'LOD1': 310, 'LOD2': 70}
SPEC_DIMS_UNITY = [0.28, 0.14788, 0.1954]
FIT_MAX = 0.15
ORIGINAL_GLB = None
OVERLAY_BOX = (0.28, 0.1954, 0.14788)
COLLIDERS = [{'type': 'SphereCollider', 'center': [0, 0.1, 0], 'radius': 0.2}]
ANCHORS = {'CutStem': ((-0.14, 0.0, 0.004), 'cut stem end'),
           'Grip': ((-0.06, 0.0, 0.05), 'grip metadata only: balanced grasp, +Z along use')}
NOTES = ['Three existing bindings (leaf, berry, leaf) kept as three slots; the third holds the woody stem.',
         'Codex: check Unity import axes against the Visual child (OBJ source) and the prefab child scale 1.1394.']
INTEGRATION = ['Replace the Visual mesh only; no pickup scripts or physics in the render asset.']


def materials():
    return {'Leaf': DM.leafmat('SRC_Leaf', '#3f5a24', '#5c6e2c'), 'Berry': DM.berrymat('SRC_Berry'),
            'Calyx': DM.leafmat('SRC_Calyx', '#4a3a20', '#5a4a2a'),
            'Bark': DM.wood('SRC_Bark', '#6a4a36', '#2e1f16', '#5a5248', 40.0, rough=(0.7, 0.9), weather_amt=0.1)}


def _closest(p, a, b):
    d = b - a
    return a + d * max(0.0, min(1.0, (p - a).dot(d) / d.length_squared))


def build(lod):
    r = random.Random(3)
    seg = (10, 5, 4)[lod]
    # main stem lying along X, forking into two
    G.tube('Stem', [(-0.14, 0, 0.004), (-0.06, 0.0, 0.035), (0.0, 0.0, 0.05)], 0.004, (6, 4, 3)[lod], finish='Bark')
    forks = [((0.0, 0.0, 0.05), (0.06, -0.04, 0.06), (0.1, -0.06, 0.07)), ((0.0, 0.0, 0.05), (0.06, 0.04, 0.055), (0.11, 0.05, 0.06))]
    for i, f in enumerate(forks if lod < 2 else []):
        G.tube(f'Fork_{i}', list(f), 0.003, (5, 3, 3)[lod], finish='Bark')
    # berries along the forks
    spots = [(0.1, -0.06, 0.07), (0.075, -0.035, 0.09), (0.12, -0.025, 0.022), (0.11, 0.05, 0.06), (0.085, 0.07, 0.085),
             (0.13, 0.03, 0.09), (0.05, 0.0, 0.1), (0.135, -0.065, 0.11)]
    nb = (8, 5, 2)[lod]
    for k, sp in enumerate(spots[:nb]):
        rr = r.uniform(0.019, 0.024)
        c = Vector(sp)
        G.lathe(f'Berry_{k}', [(0.0, -rr), (rr * 0.7, -rr * 0.75), (rr, 0.0), (rr * 0.75, rr * 0.7), (rr * 0.3, rr * 0.95),
                                (0.0, rr * 0.9)] if lod < 2 else [(0.0, -rr), (rr, 0.0), (0.0, rr)], seg, Matrix.Translation(c) @ Matrix.Rotation(r.uniform(-0.6, 0.6), 4, 'X'),
                'Berry')
        if lod < 2:
            # stalk from the closest point of the forks, so no fruit floats free
            near = min((_closest(c, Vector(a), Vector(b)) for f in forks for a, b in zip(f, f[1:])), key=lambda q: (q - c).length)
            if (near - c).length > rr:
                G.tube(f'Stalk_{k}', [near, c + (near - c).normalized() * rr * 0.6], 0.0018, 3, finish='Bark')
        if lod == 0:
            G.cyl(f'Calyx_{k}', rr * 0.35, rr * 0.25, 5, Matrix.Translation(c + Vector((0, 0, rr * 0.92))), 'Calyx',
                  r2=rr * 0.1, caps=(False, True))
    if lod < 2:
        for k, (p, d) in enumerate((((-0.04, 0.0, 0.046), (-0.3, -1, 0.2)), ((-0.02, 0.0, 0.048), (0.2, 1, 0.3)),
                                    ((0.02, -0.02, 0.052), (0.5, -1, 0.5)), ((0.03, 0.02, 0.05), (0.3, 1, 0.2)))):
            if lod == 1 and k > 1:
                continue
            V.leaf(f'Leaf_{k}', p, d, 0.06, 0.028, 'Leaf', segs=2 if lod == 0 else 1, curl=0.2)
    else:
        pass
