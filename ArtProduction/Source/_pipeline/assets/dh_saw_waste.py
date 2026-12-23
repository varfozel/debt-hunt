# DH_SAW_WASTE | SawWaste mill sweepings (NEW). Target 1.1 x 0.135 x 0.84 (Unity). Low sawdust mound, curling bark
# ribbons and wedge offcuts, within a pallet footprint. V01 mound + offcuts, V02 swept long pile, V03 mostly bark slabs.
import math, random
import bmesh
from mathutils import Matrix, Vector, noise
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_SAW_WASTE'
NAME = 'SawWaste'
SEED = 569
TEX_SIZE = 1024
FIT_MAX = 0.2
SLOTS = ['Heartwood', 'Bark']
FINISH_TO_SLOT = {'Sawdust': 'Heartwood', 'Heartwood': 'Heartwood', 'Offcut': 'Heartwood', 'Bark': 'Bark'}
CAPS = {'LOD0': 490, 'LOD1': 135, 'LOD2': 34}
SPEC_DIMS_UNITY = [1.1, 0.135, 0.84]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.1, 0.84, 0.135)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Flat and low; nothing taller than 0.135 m (stairs and lanes stay clear).']
INTEGRATION = ['New placement by the integrator (Sawmill: within pallet footprint, clear of the stairs).']
VARIANT_NOTES = {'V01': ['Mound with wedge offcuts.'], 'V02': ['Long swept pile along X.'], 'V03': ['Bark slabs and ribbons over thin dust.']}
VAR = 'V01'


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v != 'V01'


def materials():
    return {'Sawdust': DM.wood('SRC_Sawdust', '#c9a878', '#8a6a44', '#9a9284', 60.0, rough=(0.85, 0.95), weather_amt=0.15),
            'Offcut': DM.wood('SRC_Offcut', '#b8946a', '#7a5a3a', '#8a8880', 14.0, weather_amt=0.1),
            'Bark': DM.wood('SRC_Bark', '#4a3a2e', '#211a14', '#4e4a44', 30.0, rough=(0.8, 0.95), weather_amt=0.3)}


def mound(name, cx, cy, rx, ry, h, n, seed):
    bm = bmesh.new()
    grid = []
    for i in range(n + 1):
        row = []
        for j in range(n + 1):
            u, v = i / n * 2 - 1, j / n * 2 - 1
            d = math.hypot(u, v)
            z = h * max(0.0, 1 - d * d) ** 1.2 * (0.85 + 0.3 * noise.noise(Vector((u * 2 + seed, v * 2, 0.0)))) if d < 1 else 0.0
            row.append(bm.verts.new((cx + u * rx, cy + v * ry, max(0.0, z) + 0.001)))
        grid.append(row)
    for i in range(n):
        for j in range(n):
            bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]])
    return G._finalize(name, bm, 'Sawdust', 'x')


def ribbon(name, p0, ang, L, w, curl, segs):
    bm = bmesh.new()
    d = Vector((math.cos(ang), math.sin(ang), 0))
    s = Vector((-d.y, d.x, 0))
    rows = []
    for k in range(segs + 1):
        t = k / segs
        a = t * curl
        p = Vector(p0) + d * (L * t) + Vector((0, 0, 0.03 * (1 - math.cos(a))))
        rows.append((bm.verts.new(p - s * w / 2), bm.verts.new(p + s * w / 2)))
    for k in range(segs):
        a, b = rows[k], rows[k + 1]
        bm.faces.new([a[0], a[1], b[1], b[0]])
    dup = bmesh.ops.duplicate(bm, geom=list(bm.faces))
    for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
        f.normal_flip()
    return G._finalize(name, bm, 'Bark', 'x')


def build(lod):
    r = random.Random(17 + int(VAR[1:]))
    n = {0: 9, 1: 5, 2: 2}[lod]
    if VAR == 'V02':
        mound('Mound', 0.0, 0.0, 0.52, 0.22, 0.12, n, 2.0)
    elif VAR == 'V03':
        mound('Mound', 0.0, 0.0, 0.5, 0.4, 0.04, n, 3.0)
    else:
        mound('Mound', -0.02, 0.0, 0.50, 0.36, 0.13, n, 1.0)
    if lod == 2:
        return
    no = {0: 5, 1: 2}[lod] if VAR != 'V03' else {0: 2, 1: 1}[lod]
    for k in range(no):
        x, y = r.uniform(-0.4, 0.45), r.uniform(-0.35, 0.35)
        G.prism(f'Offcut_{k}', [(0, 0), (0.14, 0), (0.14, 0.03), (0, 0.075)], 'y', -0.03, 0.03, 'Offcut', 'x',
                mat=G.T(x, y, 0) @ Matrix.Rotation(r.uniform(0, 6.28), 4, 'Z'))
    nb = {0: 6, 1: 2}[lod] + (3 if VAR == 'V03' else 0)
    for k in range(nb):
        ribbon(f'Ribbon_{k}', (r.uniform(-0.5, 0.3), r.uniform(-0.35, 0.35), 0.004), r.uniform(0, 6.28), r.uniform(0.18, 0.32),
               r.uniform(0.03, 0.05), r.uniform(1.0, 3.0), 4 if lod == 0 else 2)
    if VAR == 'V03' and lod == 0:
        for k in range(3):
            G.box(f'Slab_{k}', (0.5, 0.09, 0.018), (r.uniform(-0.2, 0.2), -0.25 + k * 0.22, 0.01), 'Bark', 'x', bevel=0.004,
                  rot=Matrix.Rotation(r.uniform(-0.3, 0.3), 4, 'Z'))
