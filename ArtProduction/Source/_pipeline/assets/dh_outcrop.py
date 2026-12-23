# DH_OUTCROP | Outcrop exposed granite spine (NEW). Target 3.6 x 1.9 x 2.45 (Unity). Parallel strata slabs with
# irregular fissures, dark splash line at the foot and moss on upper faces. V01 spine, V02 split with a fallen slab,
# V03 low weathered dome.
import math, random
import bmesh
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree
import dh_geo as G
import dh_materials as DM
import nature_common as N

ASSET_ID = 'DH_OUTCROP'
NAME = 'Outcrop'
SEED = 461
TEX_SIZE = 2048
FIT_MAX = 0.2
SLOTS = ['Granite', 'Moss']
FINISH_TO_SLOT = {'Granite': 'Granite', 'Moss': 'Moss'}
CAPS = {'LOD0': 1700, 'LOD1': 590, 'LOD2': 112}
SPEC_DIMS_UNITY = [3.6, 1.9, 2.45]
ORIGINAL_GLB = None
OVERLAY_BOX = (3.6, 2.45, 1.9)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Strata tilt ~14 deg along X; moss only on upward faces (separate moss cushions in the Moss slot).']
INTEGRATION = ['New placement by the integrator (Danger perimeter) with a rock proxy review; no collider supplied.']
VARIANT_NOTES = {'V01': ['Stepped spine.'], 'V02': ['Split spine with a fallen slab.'], 'V03': ['Low weathered dome, more moss.']}
VAR = 'V01'
DIM_WITHIN = False


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v == 'V03'


def materials():
    return {'Granite': DM.stone('SRC_Granite', base='#7f7c72'), 'Moss': DM.leafmat('SRC_Moss', '#4a6a24', '#6a7a34', rough=(0.7, 0.95))}


def slab(name, c, size, tilt, seed, sub):
    o = N.rock(name, (0, 0, 0), size, seed, sub=sub, flat_bottom=True)
    # flatten top and sides into strata planes
    for v in o.data.vertices:
        v.co.z = min(v.co.z, size[2] * 1.15)
        v.co.y = max(-size[1] * 1.05, min(size[1] * 1.05, v.co.y))
    base = [v.index for v in o.data.vertices if v.co.z < 1e-4]
    o.data.transform(Matrix.Translation(c) @ Matrix.Rotation(tilt, 4, 'Y'))
    # tilted strata still meet the ground: seat the whole base ring on z 0
    for i in base:
        o.data.vertices[i].co.z = 0.0
    for v in o.data.vertices:
        v.co.z = max(0.0, v.co.z)
    return o


def build(lod):
    r = random.Random(61 + int(VAR[1:]))
    sub = {0: 3, 1: 2, 2: 1}[lod]
    if VAR == 'V03':
        spec = [((0.0, 0.0, 0.0), (1.6, 1.1, 0.55), 0.05)]
    else:
        spec = [((-0.9, 0.0, 0.0), (1.0, 1.05, 0.75), 0.22), ((0.35, 0.05, 0.0), (0.95, 0.95, 0.95), 0.25),
                ((1.25, -0.1, 0.0), (0.6, 0.8, 0.5), 0.3)]
        if VAR == 'V02':
            spec[1] = ((0.45, 0.25, 0.0), (0.85, 0.7, 0.9), 0.4)
            spec.append(((0.3, -0.75, 0.0), (0.7, 0.35, 0.22), -0.1))
    if VAR != 'V03':
        spec = [(c, (s[0], s[1], s[2] * 1.55), t) for c, s, t in spec]      # reach the 1.9 m target above ground
    if lod == 2:
        spec = spec[:2]
    slabs = []
    for k, (c, s, t) in enumerate(spec):
        slabs.append(slab(f'Slab_{k}', Vector(c), s, t, k + int(VAR[1:]) * 7, sub))
    if lod == 0:
        trees = [BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons])
                 for o in slabs]
        nm = 6 if VAR != 'V03' else 9
        for k in range(nm):
            c, s, t = spec[k % len(spec)]
            x = c[0] + r.uniform(-s[0] * 0.5, s[0] * 0.5)
            y = c[1] + r.uniform(-s[1] * 0.4, s[1] * 0.4)
            # drop each cushion onto the actual rock surface
            hits = [h[0].z for h in (tr.ray_cast(Vector((x, y, 9.0)), Vector((0, 0, -1))) for tr in trees) if h[0]]
            zt = max(hits) - 0.02 if hits else 0.0
            N.rock(f'Moss_{k}', (x, y, max(0.0, zt)), (r.uniform(0.15, 0.3), r.uniform(0.12, 0.25), 0.05), 50 + k,
                   sub=1, fin='Moss')
