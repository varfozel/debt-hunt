# DH_DEATH_BACKPACK | DeathBackpack discarded hunter pack (ground drop). Unity 0.55 x 0.3737 x 0.2539, pivot at the
# existing collider centre (bounds centre). Modelled lying on its back, then stood upright
# to match the original OBJ (0.374 m along Unity Y, front toward -Z). Buckled flap, web cinches,
# shoulder straps splayed, grab loop, dirt under straps.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_DEATH_BACKPACK'
NAME = 'DeathBackpack'
SEED = 311
TEX_SIZE = 2048
PIVOT = 'centre'
SLOTS = ['Mat_DeathBackpack', 'Mat_DeathBackpackStrap']
FINISH_TO_SLOT = {'Canvas': 'Mat_DeathBackpack', 'Wax': 'Mat_DeathBackpack', 'Leather': 'Mat_DeathBackpackStrap',
                  'Web': 'Mat_DeathBackpackStrap', 'Brass': 'Mat_DeathBackpackStrap'}
CAPS = {'LOD0': 4200, 'LOD1': 1200, 'LOD2': 215}
SPEC_DIMS_UNITY = [0.55, 0.37372, 0.25385]
FIT_MAX = 0.15
ORIGINAL_GLB = None
OVERLAY_BOX = (0.55, 0.25385, 0.37372)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.55, 0.48, 0.36], 'center': [0, 0, 0]}]
ANCHORS = {'GrabLoop': ((0.0, -0.15, 0.20), 'grab loop'), 'FlapSeam': ((0.0, -0.17, 0.10), 'flap seam (parked closed)')}
NOTES = ['Ground drop only. Canvas body slumped with soft folds; leather straps and brass buckles in the strap slot.',
         'Codex: reproduce the current Visual seat after import (pivot = collider centre).']
INTEGRATION = ['Replace the Visual mesh only; keep BoxCollider 0.55 x 0.48 x 0.36 at [0,0,0].']


def materials():
    return {'Canvas': DM.cloth('SRC_Canvas', '#5e5a3e', weave=260.0, rough=(0.55, 0.85), wear=0.7),
            'Wax': DM.cloth('SRC_Wax', '#4a4a32', weave=260.0, rough=(0.35, 0.6), wear=0.5),
            'Leather': DM.cloth('SRC_Leather', '#4a2c1c', weave=40.0, rough=(0.4, 0.7), wear=0.9, dirt='#2a1a10'),
            'Web': DM.cloth('SRC_Web', '#3a3a2c', weave=500.0, rough=(0.7, 0.9)),
            'Brass': DM.brass('SRC_Brass')}


def soft(name, size, loc, fin, lod, sag=0.0, bulge=0.0, r=None, bevel=0.04, segs=3, rot=None):
    o = G.box(name, size, loc, fin, 'x', bevel=bevel if lod == 0 else bevel * 0.5, segs=segs if lod == 0 else 1)
    if lod == 0:
        c = Vector(loc)
        for v in o.data.vertices:
            rel = v.co - c
            u, w = rel.x / (size[0] / 2), rel.y / (size[1] / 2)
            if rel.z > 0:
                v.co.z += bulge * (1 - min(1, u * u)) * (1 - min(1, w * w)) - sag * (1 - min(1, w * w))
            if r:
                v.co += Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1))) * 0.003
    if rot:
        o.data.transform(Matrix.Translation(loc) @ rot @ Matrix.Translation(-Vector(loc)))
    return o


def strap(name, pts, w, lod):
    # flat strap: rectangular tube along points
    G.tube(name, pts, w, 4 if lod == 0 else 3, radius=0.02 if lod == 0 else 0.0, fsegs=2, finish='Leather', caps=True)


def buckle(name, c, lod):
    if lod == 0:
        G.tube(name, [(c[0] - 0.02, c[1], c[2]), (c[0] - 0.02, c[1] + 0.025, c[2]), (c[0] + 0.02, c[1] + 0.025, c[2]),
                      (c[0] + 0.02, c[1], c[2])], 0.0025, 4, finish='Brass', closed=True)


def build(lod):
    _build_flat(lod)
    up = Matrix.Rotation(math.radians(90), 4, 'X')      # pack top +Y -> up, pack front +Z -> -Y
    for o in G.STATE['col'].objects:
        o.data.transform(up)


def _build_flat(lod):
    r = random.Random(5)
    # body: lying on its back (back panel down), top toward +Y
    soft('Body', (0.42, 0.36, 0.17), (0, -0.01, 0.085), 'Canvas', lod, sag=0.02, bulge=0.025, r=r)
    if lod < 2:
        soft('SidePocketL', (0.07, 0.2, 0.11), (-0.235, -0.04, 0.065), 'Canvas', lod, bulge=0.01, r=r, bevel=0.025)
        soft('SidePocketR', (0.07, 0.2, 0.11), (0.235, -0.04, 0.065), 'Canvas', lod, bulge=0.01, r=r, bevel=0.025)
        soft('FrontPocket', (0.26, 0.16, 0.05), (0.0, -0.06, 0.185), 'Wax', lod, bulge=0.012, r=r, bevel=0.02)
    # flap over the top
    soft('Flap', (0.40, 0.17, 0.035), (0.0, 0.10, 0.17), 'Wax', lod, bulge=0.01, r=r, bevel=0.015,
         rot=Matrix.Rotation(math.radians(-12), 4, 'X'))
    if lod == 2:
        return
    # flap straps with buckles
    for s in (-1, 1):
        x = s * 0.11
        strap(f'FlapStrap_{s}', [(x, 0.17, 0.19), (x, 0.06, 0.205), (x, -0.06, 0.2)], 0.012, lod)
        buckle(f'Buckle_{s}', (x, -0.07, 0.205), lod)
    # web cinches across the body
    for k, y in enumerate((-0.12, 0.05)):
        strap(f'Cinch_{k}', [(-0.25, y, 0.03), (-0.22, y, 0.17), (0.0, y, 0.195), (0.22, y, 0.17), (0.25, y, 0.03)], 0.008, lod)
    # shoulder straps splayed out on the ground (under the pack)
    for s in (-1, 1):
        strap(f'Shoulder_{s}', [(s * 0.1, 0.16, 0.02), (s * 0.18, 0.2, 0.012), (s * 0.26, 0.1, 0.008), (s * 0.27, -0.1, 0.008),
                                (s * 0.18, -0.17, 0.012)], 0.014, lod)
    # grab loop
    G.tube('GrabLoop', [(-0.03, 0.17, 0.12), (-0.02, 0.2, 0.15), (0.02, 0.2, 0.15), (0.03, 0.17, 0.12)], 0.007, 4,
           radius=0.015, fsegs=2, finish='Web')
    if lod == 0:
        # drawcord, seams, toggles
        G.tube('Drawcord', [(-0.14, 0.15, 0.16), (-0.05, 0.175, 0.17), (0.05, 0.172, 0.168), (0.14, 0.15, 0.16)], 0.003, 4,
               radius=0.02, fsegs=2, finish='Web')
        G.lathe('Toggle', [(0.0, 0.0), (0.008, 0.0), (0.008, 0.02), (0.0, 0.02)], 6, G.T(0.16, 0.15, 0.155) @ G.RY90, 'Brass')
