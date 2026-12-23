# DH_TARP_TENT | TarpTent abandoned rain shelter (NEW). Target 2.65 x 1.6 x 2.22 (Unity), fits a 3 m footprint with
# guy lines. Slack ridge line between two poles, canvas tarp draped over it with taut seams, folded entrance, stakes.
import math, random
import bmesh
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_TARP_TENT'
NAME = 'TarpTent'
SEED = 373
TEX_SIZE = 2048
FIT_MAX = 0.12
SLOTS = ['Canvas', 'Iron']
FINISH_TO_SLOT = {'Canvas': 'Canvas', 'Seam': 'Canvas', 'Rope': 'Canvas', 'Pole': 'Canvas', 'Iron': 'Iron'}
CAPS = {'LOD0': 2100, 'LOD1': 670, 'LOD2': 110}
SPEC_DIMS_UNITY = [2.65, 1.6, 2.22]
ORIGINAL_GLB = None
OVERLAY_BOX = (2.65, 2.22, 1.6)
COLLIDERS = []
ANCHORS = {'RidgeEnd_F': ((-1.2, 0, 1.55), 'ridge end (front pole)'), 'RidgeEnd_B': ((1.2, 0, 1.55), 'ridge end (rear pole)')}
ANCHORS.update({f'Stake_{k}': ((sx * 1.25, sy * 1.06, 0.0), 'guy stake') for k, (sx, sy) in
                enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)])})
NOTES = ['Tarp is a single closed double-sided sheet (inner faces offset 4 mm) so it reads from inside; ridge sags 6 cm.']
INTEGRATION = ['New placement by the integrator (Camp, Danger): 3 m footprint incl. guy lines.']
VARIANT_NOTES = {'V01': ['Pitched, entrance flap folded back.'], 'V02': ['B: one side slumped (pegs pulled), ridge sagging 18 cm, flap closed.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Canvas': DM.cloth('SRC_Canvas', '#736F51' if VAR == 'V01' else '#5e5a44', weave=240.0, rough=(0.6, 0.9), wear=0.6),
            'Seam': DM.cloth('SRC_Seam', '#5e5a40', weave=300.0), 'Rope': DM.cloth('SRC_Rope', '#8a7a58', weave=200.0),
            'Pole': DM.wood('SRC_Pole', '#6a5a48', '#3a2e24', '#6a6660', 20.0, weather_amt=0.4), 'Iron': DM.iron('SRC_Iron')}


def sheet(name, nu, nv, fn, fin, thick=0.004):
    bm = bmesh.new()
    grid = [[bm.verts.new(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    faces = []
    for i in range(nu):
        for j in range(nv):
            faces.append(bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]))
    bm.normal_update()
    dup = bmesh.ops.duplicate(bm, geom=faces)
    nf = [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]
    for f in nf:
        f.normal_flip()
    vs = [g for g in dup['geom'] if isinstance(g, bmesh.types.BMVert)]
    bm.normal_update()
    for v in vs:
        v.co -= v.normal * thick
    return G._finalize(name, bm, fin, 'x')


def build(lod):
    r = random.Random(5 if VAR == 'V01' else 6)
    H = 1.6
    L = 2.4
    sag = 0.06 if VAR == 'V01' else 0.18
    nu, nv = (14, 10) if lod == 0 else (6, 4) if lod == 1 else (2, 2)
    half_w = 1.05

    def tarp(s):
        def fn(u, v):
            x = -L / 2 + L * u
            ridge = H - sag * math.sin(math.pi * u) - 0.04
            slump = 1.0
            if VAR == 'V02' and s > 0:
                slump = 0.55
            y = s * half_w * v * (0.92 if VAR == 'V01' else 0.85)
            z = ridge * (1 - v) + 0.03 * v
            # drape bulge between seams, slump
            z += -0.08 * math.sin(math.pi * v) * (0.6 + 0.4 * math.sin(math.pi * u)) if s < 0 or VAR == 'V01' else 0.0
            if slump < 1:
                z = z * (1 - v * (1 - slump)) - 0.12 * math.sin(math.pi * v) * math.sin(math.pi * u)
            if lod == 0:
                z += 0.012 * math.sin(u * 23 + s) * math.sin(v * 9)
            return (x, y, max(0.02, z))
        return fn
    for s in (-1, 1):
        sheet(f'Tarp_{s}', nu, nv, tarp(s), 'Canvas')
    # poles and ridge line
    for e in (-1, 1):
        G.cyl(f'Pole_{e}', 0.022, H + 0.05, (8, 6, 4)[lod], G.T(e * (L / 2 + 0.02), 0, (H + 0.05) / 2), 'Pole', caps=(False, True))
    if lod < 2:
        G.tube('Ridge', [(-1.32, 0, 1.05), (-L / 2, 0, H), (0, 0, H - sag), (L / 2, 0, H), (1.32, 0, 1.05)], 0.006, 4,
               finish='Rope')
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.tube(f'Guy_{sx}{sy}', [(sx * L / 2, sy * half_w * 0.9, 0.05), (sx * 1.25, sy * 1.06, 0.02)], 0.004, 3,
                       finish='Rope')
                G.cyl(f'Stake_{sx}{sy}', 0.012, 0.18, 6, G.T(sx * 1.25, sy * 1.06, 0.06) @ Matrix.Rotation(math.radians(-15 * sx), 4, 'Y'),
                      'Iron', caps=(False, True))
    if lod == 0:
        # seams across the tarp, folded entrance flap at the front end (-X)
        for s in (-1, 1):
            for k in (0.33, 0.66):
                fn = tarp(s)
                pts = [Vector(fn(k, v / 6)) + Vector((0, 0, 0.004)) for v in range(7)]
                G.tube(f'Seam_{s}{k}', pts, 0.006, 4, finish='Seam')
        if VAR == 'V01':
            G.prism('Flap', [(-0.4, 0.05), (0.4, 0.05), (0.0, 1.3)], 'x', -1.24, -1.236, 'Canvas', 'x') if False else \
                sheet('Flap', 3, 3, lambda u, v: (-1.22 - 0.05 * math.sin(math.pi * v), -0.05 - 0.75 * u * (1 - 0.5 * v),
                                                  0.05 + 1.4 * v * (1 - 0.6 * u)), 'Canvas')
        else:
            sheet('Flap', 3, 3, lambda u, v: (-1.22, (u - 0.5) * 1.6 * (1 - v), 0.03 + 1.5 * v), 'Canvas')
