# DH_SWAMP_MUSHROOM | SwampMushroom bioluminescent bog fungus (pickup Visual). Keeps the forest mesh envelope
# 0.36 x 0.2133 x 0.2822. Fluted blue caps with glowing ridges (restrained ColdGlow emission), clustered taper stems.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_SWAMP_MUSHROOM'
NAME = 'SwampMushroom'
SEED = 307
TEX_SIZE = 1024
EMISSION = True
SLOTS = ['Mat_SwampMushroom_Stem', 'Mat_SwampMushroom_Cap']
FINISH_TO_SLOT = {'Stem': 'Mat_SwampMushroom_Stem', 'Peat': 'Mat_SwampMushroom_Stem', 'Cap': 'Mat_SwampMushroom_Cap',
                  'Ridge': 'Mat_SwampMushroom_Cap'}
CAPS = {'LOD0': 1450, 'LOD1': 410, 'LOD2': 80}
SPEC_DIMS_UNITY = [0.36, 0.21331, 0.28223]
FIT_MAX = 0.2
ORIGINAL_GLB = None
OVERLAY_BOX = (0.36, 0.28223, 0.21331)
COLLIDERS = [{'type': 'SphereCollider', 'center': [0, 0.16, 0], 'radius': 0.24}]
ANCHORS = {'StemBundle': ((0.0, 0.0, 0.0), 'stem bundle base'), 'Grip': ((0.0, 0.0, 0.06), 'grip metadata only')}
NOTES = ['Cold glow limited to the gill ridges (Emission map); silhouette reads with emission off.',
         'Codex: check Unity import axes against the Visual child (forest OBJ envelope).']
INTEGRATION = ['Replace the Visual mesh only; no lights, scripts or physics.']


def materials():
    return {'Stem': DM.fungus('SRC_Stem', '#8a9a9a', '#5a6a70', rough=(0.3, 0.6)),
            'Peat': DM.stone('SRC_Peat', base='#2a2018', rough=(0.6, 0.85)),
            'Cap': DM.fungus('SRC_Cap', '#2a4a6a', '#4a7a9a', rough=(0.25, 0.5)),
            'Ridge': DM.fungus('SRC_Ridge', '#6ab0c8', '#8ad0e0', rough=(0.2, 0.4), emit='#5ac8e0')}


def fluted(prefix, x, y, h, cr, lod, tilt, r):
    seg = (18, 9, 5)[lod]
    m = G.T(x, y, 0) @ Matrix.Rotation(tilt, 4, 'Y') @ Matrix.Rotation(r.uniform(0, 6.28), 4, 'Z')
    G.lathe(f'{prefix}Stem', [(0.0, 0.0), (cr * 0.3, 0.0), (cr * 0.22, h * 0.5), (cr * 0.14, h * 0.95), (0.0, h * 0.95)],
            (8, 6, 4)[lod], m, 'Stem')
    o = G.lathe(f'{prefix}Cap', [(0.0, h * 0.9), (cr * 0.9, h * 0.86), (cr, h * 0.9), (cr * 0.8, h * 1.0), (cr * 0.45, h * 1.1),
                                 (0.0, h * 1.14)], seg, m, 'Cap')
    if lod == 0:
        # flutes: radial undulation of the cap rim
        c = m @ Vector((0, 0, h))
        for v in o.data.vertices:
            rel = v.co - c
            a = math.atan2(rel.y, rel.x)
            v.co.z += 0.006 * math.sin(a * 9) * min(1.0, rel.xy.length / cr)
        for k in range(6):
            a = 2 * math.pi * (k + 0.25) / 6
            G.box(f'{prefix}Ridge{k}', (cr * 0.8, 0.003, 0.004), (0, 0, 0), 'Ridge', 'x',
                  mat=m @ G.T(0, 0, h * 0.87) @ Matrix.Rotation(a, 4, 'Z') @ G.T(cr * 0.45, 0, 0))


def build(lod):
    r = random.Random(7)
    G.cyl('Peat', 0.132, 0.025, (12, 6, 4)[lod], G.T(0, 0, 0.0075), 'Peat', r2=0.115, caps=(False, True))
    spec = [(0.0, 0.0, 0.18, 0.07, -0.05), (0.085, 0.06, 0.13, 0.055, 0.25), (-0.085, 0.07, 0.11, 0.05, -0.3),
            (0.02, -0.09, 0.08, 0.04, 0.2), (-0.045, -0.075, 0.06, 0.03, -0.25)]
    n = (5, 3, 1)[lod]
    for k, (x, y, h, cr, t) in enumerate(spec[:n]):
        fluted(f'M{k}_', x, y, h, cr, lod, t, r)
