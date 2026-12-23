# DH_KIT_CABLE | KitCable low feeder loom. Unity 3.0 x 0.075 x 0.18. Three insulated conductors wandering between
# three iron saddle clips, end ferrules at X +-1.5, one cloth-taped repair.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_CABLE'
NAME = 'KitCable'
SEED = 191
TEX_SIZE = 1024
SLOTS = ['Iron', 'Oxide']
FINISH_TO_SLOT = {'Rubber': 'Iron', 'Iron': 'Iron', 'Oxide': 'Oxide', 'Cloth': 'Oxide'}
CAPS = {'LOD0': 530, 'LOD1': 180, 'LOD2': 36}
SPEC_DIMS_UNITY = [3.0, 0.075, 0.18]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitCable.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 0.075, 0.18], 'center': [0, 0.0375, 0]}]
ANCHORS = {'End_L': ((-1.5, 0, 0.024), 'end connector X -1.5'), 'End_R': ((1.5, 0, 0.024), 'end connector X +1.5')}
NOTES = ['Rubber jackets ride the Iron slot region of the baked atlas; clips and cloth repair the Oxide slot.']
INTEGRATION = ['Swap KitCable render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: one conductor lifted in a loose loop between clips, a clip missing, frayed tape.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Rubber': DM.rubber('SRC_Rubber', '#191a1a'), 'Iron': DM.iron('SRC_Iron'),
            'Oxide': DM.paint('SRC_Oxide', '#5a5f58', chip_to='#824D36', chip_amt=1.5),
            'Cloth': DM.cloth('SRC_Cloth', '#6b604a', weave=500.0)}


def build(lod):
    r = random.Random(3 if VAR == 'V01' else 4)
    segs = (6, 5, 4)[lod]
    rr = 0.022
    for i, y0 in enumerate((-0.05, 0.0, 0.05)):
        if lod == 2:
            G.box(f'Cond_{i}', (3.0, 0.044, 0.044), (0, y0, 0.022), 'Rubber', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)))
            continue
        pts = []
        n = 9 if lod == 0 else 5
        for k in range(n):
            x = -1.5 + 3.0 * k / (n - 1)
            pinned = min(abs(x - c) for c in (-1.0, 0.0, 1.0, -1.5, 1.5)) < 0.05
            dy = 0.0 if pinned else r.uniform(-0.012, 0.012)
            z = rr
            if VAR == 'V02' and i == 2 and 0.2 < x < 0.8 and lod == 0:
                z = rr + 0.018 * math.sin((x - 0.2) / 0.6 * math.pi)
            pts.append((x, y0 + dy, z))
        G.tube(f'Cond_{i}', pts, rr, segs, finish='Rubber', caps=False)
    if lod == 2:
        return
    for k, x in enumerate((-1.0, 0.0, 1.0)):
        if VAR == 'V02' and k == 2:
            continue
        prof = [(-0.09, 0.0), (-0.09, 0.006), (-0.075, 0.006), (-0.075, 0.05), (-0.06, 0.068), (0.06, 0.068),
                (0.075, 0.05), (0.075, 0.006), (0.09, 0.006), (0.09, 0.0), (0.081, 0.0), (0.069, 0.0)]
        prof = [(-0.09, 0.0), (0.09, 0.0), (0.09, 0.006), (0.075, 0.006), (0.075, 0.05), (0.06, 0.07), (-0.06, 0.07),
                (-0.075, 0.05), (-0.075, 0.006), (-0.09, 0.006)]
        if lod == 1:
            prof = [(-0.09, 0.0), (0.09, 0.0), (0.075, 0.07), (-0.075, 0.07)]
        G.prism(f'Clip_{k}', prof, 'x', x - 0.03, x + 0.03, 'Oxide', 'y')
        if lod == 0:
            for s in ():
                G.cyl(f'ClipPin_{k}{s}', 0.008, 0.006, 6, G.T(x, s * 0.082, 0.009), 'Iron', caps=(False, True))
    if lod == 0:
        for s in (-1, 1):
            for i, y0 in enumerate((-0.05, 0.0, 0.05)):
                G.cyl(f'Ferrule_{s}{i}', 0.0245, 0.05, 6, G.T(s * 1.475, y0, rr) @ G.RY90, 'Iron', caps=(False, True))
        G.cyl('Repair', 0.025, 0.12 if VAR == 'V01' else 0.09, 8, G.T(-0.45, 0.0, rr) @ G.RY90, 'Cloth', caps=(True, True))
