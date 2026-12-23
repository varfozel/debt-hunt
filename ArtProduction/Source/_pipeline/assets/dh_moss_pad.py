# DH_MOSS_PAD | MossPad sphagnum hummock (NEW ground patch). Target 0.74 x 0.105 x 0.52 (Unity). Overlapping wet
# cushions with broken edges; rigid (alpha 0 everywhere). V01 two lobes, V02 three lobes, V03 torn single cushion.
import math, random
import bmesh
from mathutils import Matrix, Vector
import dh_materials as DM
import dh_geo as G
from cover_common import *

ASSET_ID = 'DH_MOSS_PAD'
NAME = 'MossPad'
SEED = 433
PIVOT = 'footprint'
FINISH_TO_SLOT = {'Moss': 'Meadow', 'MossDry': 'Meadow'}
CAPS = {'LOD0': 128, 'LOD1': 50, 'LOD2': 18}
SPEC_DIMS_UNITY = [0.74, 0.105, 0.52]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.74, 0.52, 0.105)
COLLIDERS = []
ANCHORS = {}
NOTES = ['All vertex alpha 0 (no waving).']
VARIANT_NOTES = {'V01': ['Two overlapping cushions.'], 'V02': ['Three cushions, drier crowns.'], 'V03': ['Single torn cushion with a broken edge.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Moss': DM.leafmat('SRC_Moss', '#4a6a24', '#7a8a34', rough=(0.6, 0.9)),
            'MossDry': DM.leafmat('SRC_MossDry', '#8a8a44', '#a09a54', rough=(0.7, 0.95))}


def cushion(name, cx, cy, rx, ry, h, rings, segs, r, fin, tear=0.0):
    bm = bmesh.new()
    top = bm.verts.new((cx, cy, h))
    prev = None
    ringsv = []
    for i in range(1, rings + 1):
        t = i / rings
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            wob = 1.0 + r.uniform(-0.12, 0.12) - (tear if (k in (1, 2) and i == rings) else 0.0)
            z = h * (1 - t * t) * (0.9 + 0.2 * r.random()) if i < rings else 0.0
            ring.append(bm.verts.new((cx + rx * t * wob * math.cos(a), cy + ry * t * wob * math.sin(a), z)))
        ringsv.append(ring)
    for k in range(segs):
        bm.faces.new([top, ringsv[0][k], ringsv[0][(k + 1) % segs]])
    for i in range(rings - 1):
        a, b = ringsv[i], ringsv[i + 1]
        for k in range(segs):
            bm.faces.new([a[k], b[k], b[(k + 1) % segs], a[(k + 1) % segs]])
    return G._finalize(name, bm, fin, 'x')


def build(lod):
    r = random.Random(41 + int(VAR[1:]))
    rings, segs = {0: (3, 8), 1: (2, 5), 2: (1, 6)}[lod]
    spec = {'V01': [(-0.12, 0.0, 0.25, 0.22, 0.1), (0.17, 0.03, 0.2, 0.2, 0.08)],
            'V02': [(-0.18, 0.02, 0.19, 0.2, 0.09), (0.05, -0.05, 0.2, 0.18, 0.1), (0.2, 0.08, 0.17, 0.16, 0.07)],
            'V03': [(0.0, 0.0, 0.37, 0.26, 0.1)]}[VAR]
    for k, (x, y, rx, ry, h) in enumerate(spec[:max(1, len(spec) - (lod == 2))]):
        cushion(f'Cushion_{k}', x, y, rx, ry, h, rings, segs, r, 'MossDry' if (VAR == 'V02' and k == 2) else 'Moss',
                tear=0.3 if VAR == 'V03' and lod == 0 else 0.0)


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, (0.12, 0.16, 0.05), max(0.0, min(1.0, co.z / 0.05))), lambda co, mn: 0.0)
