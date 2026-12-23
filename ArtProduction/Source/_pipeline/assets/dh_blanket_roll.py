# DH_BLANKET_ROLL | BlanketRoll bedroll (NEW). Target 0.69 x 0.23 x 0.25 (Unity). Compressed wool roll (spiral visible
# at the ends) under two crossing leather straps with buckles. V01 tight roll, V02 loosened with a flap hanging.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_BLANKET_ROLL'
NAME = 'BlanketRoll'
SEED = 557
TEX_SIZE = 1024
FIT_MAX = 0.12
SLOTS = ['Linen', 'Leather']
FINISH_TO_SLOT = {'Wool': 'Linen', 'Linen': 'Linen', 'Leather': 'Leather', 'Brass': 'Leather'}
CAPS = {'LOD0': 880, 'LOD1': 270, 'LOD2': 52}
SPEC_DIMS_UNITY = [0.69, 0.23, 0.25]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.69, 0.25, 0.23)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Roll axis along X, lying on the ground; spiral layers on the end caps.']
INTEGRATION = ['New placement by the integrator (Camp, Shelter: bunk width or pallet).']
VARIANT_NOTES = {'V01': ['Tight roll.'], 'V02': ['Loosened outer layer with a hanging flap.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Wool': DM.cloth('SRC_Wool', '#5a4a3a', weave=140.0, rough=(0.85, 0.98), wear=0.3),
            'Linen': DM.cloth('SRC_LinenLayer', '#8a7a5a', weave=400.0),
            'Leather': DM.cloth('SRC_Leather', '#4a2c1c', weave=40.0, rough=(0.4, 0.7), wear=0.9), 'Brass': DM.brass('SRC_Brass')}


def build(lod):
    R = 0.102      # straps and buckles stay inside the 0.25 m depth
    seg = {0: 18, 1: 10, 2: 6}[lod]
    o = G.cyl('Roll', R, 0.66, seg, G.T(0, 0, R) @ G.RY90, 'Wool', caps=(lod == 2, lod == 2))
    # squash slightly (compressed, sitting on the ground)
    for v in o.data.vertices:
        v.co.y *= 1.08
        v.co.z = R + (v.co.z - R) * 0.95
    if lod < 2:
        # spiral end caps
        for s in (-1, 1):
            pts = []
            n = 22 if lod == 0 else 8
            for k in range(n):
                a = k / (n - 1) * 2 * math.pi * 3.2
                rr = R * (0.12 + 0.88 * k / (n - 1))
                pts.append((s * 0.33, rr * math.cos(a) * 1.08, R + rr * math.sin(a) * 0.95))
            G.tube(f'Spiral_{s}', pts, 0.006, 3, finish='Linen')
            G.cyl(f'End_{s}', R * 0.98, 0.004, seg, G.T(s * 0.329, 0, R) @ G.RY90, 'Wool', caps=(s < 0, s > 0))
    # straps with buckles
    for k, x in enumerate((-0.18, 0.18) if lod < 2 else ()):
        n = {0: 14, 1: 6, 2: 6}[lod]
        pts = [(x, (R + 0.008) * 1.08 * math.cos(2 * math.pi * j / n), R + (R + 0.008) * 0.95 * math.sin(2 * math.pi * j / n))
               for j in range(n)]
        G.tube(f'Strap_{k}', pts, 0.01, 4 if lod == 0 else 3, closed=True, finish='Leather')
        if lod == 0:
            G.box(f'Buckle_{k}', (0.03, 0.006, 0.03), (x, -(R + 0.014) * 1.08, R + 0.02), 'Brass', 'x', bevel=0.003)
            G.tube(f'StrapTail_{k}', [(x, -(R + 0.016) * 1.08, R + 0.005), (x + 0.01, -(R + 0.03), R - 0.06), (x + 0.02, -(R + 0.02), 0.01)],
                   0.008, 4, radius=0.02, fsegs=2, finish='Leather')
    if VAR == 'V02' and lod < 2:
        import bmesh
        bm = bmesh.new()
        nu, nv = (6, 4) if lod == 0 else (3, 2)
        grid = [[bm.verts.new((-0.3 + 0.6 * i / nu, (R + 0.005) * 1.08 + 0.02 * j / nv, R * 0.9 - (R * 0.9) * (j / nv) ** 1.5 +
                               0.01 * math.sin(i * 1.7))) for j in range(nv + 1)] for i in range(nu + 1)]
        fs = []
        for i in range(nu):
            for j in range(nv):
                fs.append(bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]))
        dup = bmesh.ops.duplicate(bm, geom=fs)
        for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
            f.normal_flip()
        G._finalize('Flap', bm, 'Wool', 'x')
