# DH_BOOT_PAIR | BootPair entry mat pair (NEW). Target 0.38 x 0.34 x 0.32 (Unity). Wrinkled leather work boots with
# muddy rubber tread, loose lace ends. V01 standing pair, V02 one boot slumped on its side.
import math, random
import bmesh
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_BOOT_PAIR'
NAME = 'BootPair'
SEED = 547
TEX_SIZE = 1024
FIT_MAX = 0.15
SLOTS = ['Leather', 'Rubber']
FINISH_TO_SLOT = {'Leather': 'Leather', 'Lace': 'Leather', 'Iron': 'Leather', 'Rubber': 'Rubber', 'Mud': 'Rubber'}
CAPS = {'LOD0': 1450, 'LOD1': 410, 'LOD2': 80}
SPEC_DIMS_UNITY = [0.38, 0.34, 0.32]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.38, 0.32, 0.34)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Toes toward -Z; shaft creases are geometry ripples, mud on the welt and tread.']
INTEGRATION = ['New placement by the integrator (Base runner outside the entrance).']
VARIANT_NOTES = {'V01': ['Standing pair.'], 'V02': ['Right boot slumped on its side, laces trailing.']}
VAR = 'V01'


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v == 'V02'


def materials():
    return {'Leather': DM.cloth('SRC_Leather', '#4a2e1e', weave=30.0, rough=(0.35, 0.7), wear=0.9, dirt='#2a1a10'),
            'Lace': DM.cloth('SRC_Lace', '#6a5a40', weave=600.0), 'Iron': DM.iron('SRC_Iron', '#5a5a50', '#6a6a60'),
            'Rubber': DM.rubber('SRC_Rubber', '#1e1c1a'), 'Mud': DM.stone('SRC_Mud', base='#3a2a1a', rough=(0.5, 0.8))}


def boot(prefix, x, lod, r, side=1):
    if lod == 2:
        G.box(prefix + 'Foot', (0.11, 0.3, 0.09), (0, 0.0, 0.045), 'Leather', 'y', drop=((0, 0, -1),))
        G.box(prefix + 'Shaft', (0.1, 0.11, 0.24), (0, 0.085, 0.21), 'Leather', 'z', drop=((0, 0, -1),))
        return
    rings = {0: 8, 1: 5, 2: 3}[lod]
    seg = {0: 12, 1: 8, 2: 6}[lod]
    bm = bmesh.new()
    # foot: elliptical sections along the length (y), shaft: sections up (z)
    secs = []
    L = 0.29
    for i in range(rings + 1):
        t = i / rings
        y = -L / 2 + L * t                      # toe at -y
        w = 0.055 * math.sin(math.pi * (0.15 + 0.75 * t)) + 0.025
        h = 0.04 + 0.05 * t * t
        secs.append((Vector((0, y, 0.025)), w, h))
    # shaft rings
    for k in range(1, rings // 2 + 2):
        t = k / (rings // 2 + 1)
        secs.append((Vector((0, L / 2 - 0.06, 0.08 + 0.25 * t)), 0.05 + 0.005 * math.sin(t * 9), 0.055))
    rings_v = []
    for idx, (c, w, h) in enumerate(secs):
        ring = []
        for k in range(seg):
            a = 2 * math.pi * k / seg
            if idx <= rings:
                p = c + Vector((w * math.cos(a), 0, h * (0.5 + 0.5 * math.sin(a)) if math.sin(a) > 0 else h * 0.05 * math.sin(a)))
            else:
                crease = 0.004 * math.sin(a * 3 + idx) if lod == 0 else 0.0
                p = c + Vector(((w + crease) * math.cos(a), (h + crease) * math.sin(a), 0))
            ring.append(bm.verts.new(p))
        rings_v.append(ring)
    for i in range(len(rings_v) - 1):
        if i == rings:
            continue
        a, b = rings_v[i], rings_v[i + 1]
        for k in range(seg):
            bm.faces.new([a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]])
    bm.faces.new(rings_v[0][::-1])
    # join foot top (ring 'rings') to the first shaft ring
    a, b = rings_v[rings], rings_v[rings + 1]
    for k in range(seg):
        bm.faces.new([a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = G._finalize(prefix + 'Upper', bm, 'Leather', 'y')
    # sole + heel
    G.box(prefix + 'Sole', (0.11, 0.3, 0.025), (0, 0.0, 0.0125), 'Rubber', 'y', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1,
          sel='z')
    if lod == 0:
        G.box(prefix + 'Heel', (0.09, 0.07, 0.02), (0, 0.1, 0.01), 'Rubber', 'y', bevel=0.006)
        G.box(prefix + 'Mud', (0.115, 0.31, 0.01), (0, 0.0, 0.006), 'Mud', 'y', bevel=0.01, segs=1)
        for k in range(4):
            z = 0.12 + k * 0.04
            for s in (-1, 1):
                G.cyl(f'{prefix}Eyelet{k}{s}', 0.005, 0.004, 5, G.T(s * 0.025, 0.05 - 0.035, z) @ G.RX90, 'Iron', caps=(False, True))
        G.tube(prefix + 'Lace', [(0.02, 0.0, 0.25), (0.05, -0.04, 0.2), (0.07 * side, -0.1, 0.06), (0.09 * side, -0.14, 0.004)],
               0.003, 4, radius=0.02, fsegs=2, finish='Lace')
    return o


def build(lod):
    r = random.Random(13)
    col = G.STATE['col']
    before = set(col.objects)
    boot('L_', 0, lod, r, -1)
    for o in set(col.objects) - before:
        o.data.transform(G.T(-0.1, 0.01, 0) @ Matrix.Rotation(0.12, 4, 'Z'))
    before = set(col.objects)
    boot('R_', 0, lod, r, 1)
    for o in set(col.objects) - before:
        if VAR == 'V02':
            o.data.transform(G.T(0.12, 0.0, 0.055) @ Matrix.Rotation(-1.45, 4, 'Y') @ Matrix.Rotation(-0.3, 4, 'Z'))
        else:
            o.data.transform(G.T(0.1, -0.01, 0) @ Matrix.Rotation(-0.08, 4, 'Z'))
    if VAR == 'V02':
        mz = min(v.co.z for o in set(col.objects) - before for v in o.data.vertices)
        for o in set(col.objects) - before:
            o.data.transform(G.T(0, 0, -mz))
