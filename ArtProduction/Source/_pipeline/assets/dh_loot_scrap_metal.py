# DH_LOOT_SCRAP_METAL | Loot_ScrapMetal settlement salvage. Envelope 0.36 x 0.24 x 0.36, centred pivot. Nested cut
# angle iron, crushed pipe and a wire-bound punched plate: compact angular silhouette with negative spaces.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_LOOT_SCRAP_METAL'
NAME = 'Loot_ScrapMetal'
SEED = 619
TEX_SIZE = 1024
SLOTS = ['Mat_Loot_ScrapMetal', 'Mat_Loot_ScrapMetal_2']
FINISH_TO_SLOT = {'Iron': 'Mat_Loot_ScrapMetal', 'Galv': 'Mat_Loot_ScrapMetal', 'Oxide': 'Mat_Loot_ScrapMetal_2',
                  'Paint': 'Mat_Loot_ScrapMetal_2', 'Wire': 'Mat_Loot_ScrapMetal'}
CAPS = {'LOD0': 1300, 'LOD1': 420, 'LOD2': 88}
SPEC_DIMS_UNITY = [0.36, 0.24, 0.36]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.36, 0.36, 0.24)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.36, 0.24, 0.36], 'center': [0, 0, 0]}]
ANCHORS = {'TieLoop': ((0.0, 0.0, 0.11), 'loop on the wire tie (metadata grip)')}
NOTES = ['Mixed rusty / painted / galvanised pieces in two slots of the existing binding.']


def materials():
    return {'Iron': DM.iron('SRC_Iron', rust_amt=1.6), 'Galv': DM.iron('SRC_Galv', '#7c8486', '#949c9e', rust_amt=0.8),
            'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.8), 'Paint': DM.paint('SRC_Paint', '#3e5a52', chip_to='#824D36', chip_amt=2.2),
            'Wire': DM.iron('SRC_Wire', '#5a5650', '#6a645c', rust_amt=1.6)}


def angle(name, L, w, t, m, fin):
    prof = [(0, 0), (w, 0), (w, t), (t, t), (t, w), (0, w)]
    return G.prism(name, [(a - w / 2, b - w / 2) for a, b in prof], 'x', -L / 2, L / 2, fin, 'x', mat=m)


def build(lod):
    r = random.Random(5)
    # punched plate at the bottom (slightly bent)
    o = G.box('Plate', (0.32, 0.3, 0.008), (0, 0, -0.1), 'Paint', 'x', bevel=0.003 if lod == 0 else 0)
    for v in o.data.vertices:
        v.co.z += 0.02 * (v.co.x / 0.16) ** 2
    if lod == 0:
        for i in range(4):
            for j in range(3):
                G.cyl(f'Hole_{i}{j}', 0.012, 0.0012, 8, G.T(-0.12 + i * 0.08, -0.08 + j * 0.08, -0.0955 + 0.02 * ((-0.12 + i * 0.08) / 0.16) ** 2),
                      'Iron', caps=(False, True))
    # nested cut angles crossing
    angle('AngleA', 0.34, 0.05, 0.006, G.T(0, -0.04, -0.06) @ Matrix.Rotation(0.25, 4, 'Z'), 'Oxide')
    angle('AngleB', 0.3, 0.04, 0.005, G.T(0.02, 0.05, -0.05) @ Matrix.Rotation(-0.4, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'X'),
          'Iron')
    if lod < 2:
        angle('AngleC', 0.22, 0.035, 0.005, G.T(-0.04, 0.0, 0.0) @ Matrix.Rotation(1.2, 4, 'Z') @ Matrix.Rotation(0.3, 4, 'Y'), 'Galv')
    # crushed pipe on top
    seg = {0: 12, 1: 8, 2: 6}[lod]
    o = G.cyl('Pipe', 0.035, 0.3, seg, G.T(0.0, 0.0, 0.035) @ Matrix.Rotation(0.6, 4, 'Z') @ G.RY90, 'Galv', caps=(False, False))
    for v in o.data.vertices:
        loc = Matrix.Rotation(-0.6, 4, 'Z') @ Vector((v.co.x, v.co.y, v.co.z - 0.035))
        crush = max(0.0, 1 - abs(loc.x) / 0.08)
        v.co.z = 0.035 + (v.co.z - 0.035) * (1 - 0.6 * crush)
    if lod < 2:
        G.cyl('PipeInner', 0.031, 0.3, seg, G.T(0.0, 0.0, 0.035) @ Matrix.Rotation(0.6, 4, 'Z') @ G.RY90, 'Iron', caps=(False, False))
    # wire binding around the bundle with a loop on top
    if lod < 2:
        for k, x in enumerate((-0.08, 0.08) if lod == 0 else (0.0,)):
            pts = [(x, 0.15 * math.cos(a), -0.02 + 0.1 * math.sin(a)) for a in [2 * math.pi * j / 12 for j in range(12)]]
            G.tube(f'Wire_{k}', pts, 0.0025, 4 if lod == 0 else 3, closed=True, finish='Wire')
        G.tube('Loop', [(0.0, 0.0, 0.08), (-0.02, 0.0, 0.11), (0.02, 0.0, 0.11), (0.0, 0.0, 0.08)], 0.003, 4, radius=0.01, fsegs=2,
               finish='Wire')
