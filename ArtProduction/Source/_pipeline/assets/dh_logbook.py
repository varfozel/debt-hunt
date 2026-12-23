# DH_LOGBOOK | Logbook ranger debt book. Unity 0.25 x 0.048 x 0.173, lying flat, spine on the left (-X).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_LOGBOOK'
NAME = 'Logbook'
SEED = 101
TEX_SIZE = 1024
FIT_MAX = 0.08
SLOTS = ['Canvas', 'Linen', 'Oak']
FINISH_TO_SLOT = {'Paper': 'Canvas', 'Linen': 'Linen', 'Ribbon': 'Linen', 'Brass': 'Oak', 'Board': 'Oak'}
CAPS = {'LOD0': 850, 'LOD1': 240, 'LOD2': 36}
SPEC_DIMS_UNITY = [0.25, 0.048, 0.173]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Logbook.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.25, 0.048, 0.173], 'center': [0, 0.024, 0]}]
ANCHORS = {'Spine': ((-0.125, 0.0, 0.024), 'spine / cover hinge along Unity Z at left edge (static)')}
NOTES = ['Closed ledger; no invented UI or totals. Bookcloth corners softened and lifted; ribbon bookmark tail on the front edge.']
INTEGRATION = ['Swap Logbook render mesh only; keep BoxCollider. Rests flat on TrestleTable (Y .766).']


def materials():
    return {'Linen': DM.cloth('SRC_Linen', '#4b5a52', weave=700.0, wear=0.8),
            'Paper': DM.paper('SRC_Paper'),
            'Ribbon': DM.cloth('SRC_Ribbon', '#7a2a22', weave=900.0, wear=0.2),
            'Brass': DM.brass('SRC_Brass')}


def cover(name, z0, z1, lod, lift):
    o = G.box(name, (0.238, 0.173, z1 - z0), (0.006, 0, (z0 + z1) / 2), 'Linen', 'x',
              bevel=0.003 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    if lift and lod == 0:
        # soft bent corners on the free edge
        for v in o.data.vertices:
            if v.co.x > 0.08:
                t = (v.co.x - 0.08) / 0.045
                cy = max(0.0, (abs(v.co.y) - 0.04) / 0.046)
                v.co.z += lift * t * t * cy
    return o


def build(lod):
    if lod == 2:
        G.box('Book', (0.25, 0.173, 0.048), (0, 0, 0.024), 'Linen', 'x', drop=((0, 0, -1),))
        return
    cover('CoverBottom', 0.0, 0.006, lod, 0.0)
    cover('CoverTop', 0.042, 0.0478, lod, -0.0015)
    G.box('Pages', (0.228, 0.165, 0.036), (0.004, 0, 0.024), 'Paper', 'x', bevel=0.0015 if lod == 0 else 0,
          drop=((0, 0, -1), (0, 0, 1)) if lod else ())
    # rounded spine
    segs = 12 if lod == 0 else 6
    prof = []
    for k in range(segs + 1):
        a = -math.pi / 2 + math.pi * k / segs
        prof.append((-0.113 - 0.012 * math.cos(a), 0.024 + 0.024 * math.sin(a)))
    inner = [(-0.110, 0.0478), (-0.110, 0.0)]
    G.prism('Spine', prof + inner, 'y', -0.0865, 0.0865, 'Linen', 'y')
    if lod == 0:
        for k, y in enumerate((-0.07, 0.07)):
            G.box(f'SpineBand_{k}', (0.004, 0.006, 0.05), (-0.124, y, 0.024), 'Linen', 'z')
        # brass corner guards on the free edge
        for sy in (-1, 1):
            for z0, z1 in ((0.0, 0.006), (0.042, 0.0478)):
                G.prism(f'Corner_{sy}{z0}', [(0.125, sy * 0.0865), (0.105, sy * 0.0865), (0.125, sy * 0.0665)], 'z',
                        z0 - 0.0002 + (0.0 if z0 < 0.01 else -0.0012), z1 + 0.0002 + (0.0 if z0 < 0.01 else -0.0012), 'Brass', 'z')
        # ribbon bookmark tail out of the front edge
        G.tube('Ribbon', [(0.02, -0.08, 0.03), (0.03, -0.0845, 0.028), (0.035, -0.0846, 0.012), (0.042, -0.0846, 0.0025)],
               0.0018, 4, radius=0.006, fsegs=2, finish='Ribbon')
