# DH_KIT_LEAF | KitLeaf cottage double leaf. Model frame: Z up, front -Y. Unity 0.98 x 2.36 x 0.163.
# V01 = left leaf (hinge helper X -.49, pull on free stile +X). V02 = right leaf, mirrored by construction.
import math
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_LEAF'
NAME = 'KitLeaf'
SEED = 43
MODE = 'trim'
SPLASH = True
SLOTS = ['Heartwood', 'Iron', 'Oak', 'Brass']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Iron': 'Heartwood', 'Brass': 'Oak'}
CAPS = {'LOD0': 1100, 'LOD1': 400, 'LOD2': 68}
SPEC_DIMS_UNITY = [0.98, 2.36, 0.163]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitLeaf.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.98, 2.36, 0.163], 'center': [0, 1.18, 0]}]
DY = 0.0065   # original layout (y -0.088..0.075) recentred on the origin
S = 1         # +1 left leaf (pull at +X), -1 right leaf
ANCHORS = {}
NOTES = ['Iron hardware and the brass pull ride the Heartwood/Oak trim sheets (iron band); Iron and Brass slots are kept in order but unused by faces.',
         'Leaf stays rigid with root at bounds centre; WorldDevice moves the whole leaf.']
INTEGRATION = ['Swap KitLeaf render mesh only; keep BoxCollider.', 'Codex: confirm builder handedness (V01 left / V02 right share bounds).',
               'Codex: verify hinge helper positions on import (preserved from source).']
VARIANT_NOTES = {'V01': ['Left leaf: hinge helper X -0.49, pull X +0.35 at Y 1.05.'],
                 'V02': ['Right leaf: hinge helper X +0.49, pull X -0.35 at Y 1.05; fastenings mirrored in geometry, no negative scale.']}


def set_variant(v):
    global S, ANCHORS
    S = 1 if v == 'V01' else -1
    ANCHORS = {'HingeHelper': ((-S * 0.49, 0.0, 0.0), 'source helper: hinge axis along +Y (Unity) at outer stile'),
               'Pull': ((S * 0.35, -0.0815, 1.05), 'pull on free stile, Unity Y 1.05')}


set_variant('V01')


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0),
            'Iron': DM.iron('SRC_Iron'), 'Brass': DM.brass('SRC_Brass')}


def X(x):
    return S * x


def Y(y):
    return y + DY


def build(lod):
    widths = [0.165, 0.158, 0.163, 0.160, 0.170, 0.164]
    if lod == 2:
        G.box('Boards', (0.98, 0.068, 2.36), (0, Y(0), 1.18), 'Heartwood', 'z', drop=((0, 0, -1),))
        for k, z in enumerate((0.26, 2.10)):
            G.box(f'Ledge_{k}', (0.96, 0.05, 0.12), (0, Y(-0.059), z), 'Oak', 'x', drop=((0, 1, 0),))
        G.box('Pull', (0.03, 0.15, 0.03), (X(0.35), Y(-0.0065), 1.05), 'Iron', 'y', drop=())
        return
    x = -0.49
    for k, w in enumerate(widths):
        x0, x1 = x, x + w
        x = x1
        a, b = sorted((X(x0), X(x1)))
        if lod == 0:
            if k == (1 if S > 0 else 4):
                # split lower edge: a thin V crack rising from the bottom
                m = (a + b) / 2
                prof = [(a, 0), (m - 0.006, 0), (m, 0.17), (m + 0.004, 0), (b, 0), (b, 2.36), (a, 2.36)]
            else:
                prof = [(a, 0), (b, 0), (b, 2.36), (a, 2.36)]
            G.prism(f'Board_{k}', prof, 'y', Y(-0.034), Y(0.034), 'Heartwood', 'z', bevel=0.004)
        else:
            G.box(f'Board_{k}', (b - a, 0.068, 2.36), ((a + b) / 2, Y(0), 1.18), 'Heartwood', 'z', drop=((0, 0, -1),))
    # ledges and brace on the presentation face (-Y)
    for k, z in enumerate((0.26, 2.10)):
        G.box(f'Ledge_{k}', (0.94, 0.05, 0.12), (0, Y(-0.059), z), 'Oak', 'x', bevel=0.006 if lod == 0 else 0,
              sel='x', drop=((0, 1, 0),))
    # brace: low at hinge side, high at free side
    hx, fx = X(-0.36), X(0.36)
    p0 = (hx, 0.32)
    p1 = (fx, 2.04)
    import mathutils
    d = mathutils.Vector((p1[0] - p0[0], p1[1] - p0[1]))
    L = d.length
    ang = math.atan2(d.y, d.x)
    m = G.T((p0[0] + p1[0]) / 2, Y(-0.059), (p0[1] + p1[1]) / 2) @ Matrix.Rotation(-ang, 4, 'Y')
    G.box('Brace', (L, 0.05, 0.10), (0, 0, 0), 'Oak', 'x', bevel=0.005 if lod == 0 else 0, sel='x',
          drop=((0, 1, 0),), mat=m)
    # strap hinges over ledges from the hinge stile, fishtail ends
    for k, z in enumerate((0.26, 2.10)):
        prof = [(-0.49, z - 0.025), (0.02, z - 0.025), (0.06, z - 0.04), (0.05, z), (0.06, z + 0.04), (0.02, z + 0.025),
                (-0.49, z + 0.025)]
        prof = [(X(px), pz) for px, pz in prof]
        if S < 0:
            prof = prof[::-1]
        G.prism(f'Strap_{k}', prof, 'y', Y(-0.088), Y(-0.084), 'Iron', 'x', caps=(True, False))
        if lod == 0:
            for j, bx in enumerate((-0.40, -0.18, 0.0)):
                G.cyl(f'StrapBolt_{k}{j}', 0.011, 0.004, 6, G.T(X(bx), Y(-0.0855), z) @ G.RX90, 'Iron', r2=0.008,
                      caps=(False, True))
            # hinge knuckle at the outer stile
            G.cyl(f'Knuckle_{k}', 0.016, 0.09, 8, G.T(X(-0.473), Y(-0.07), z), 'Iron')
    # clenched nails on the brace / ledges (flush heads)
    if lod == 0:
        pts = [(-0.30, 0.23), (-0.05, 0.29), (0.20, 0.23), (0.40, 0.29), (-0.30, 2.13), (-0.05, 2.07), (0.20, 2.13),
               (0.40, 2.07)]
        t = 0.0
        for j in range(4):
            t = 0.2 + j * 0.2
            pts.append((-0.36 + 0.72 * t, 0.32 + 1.72 * t))
        for j, (nx, nz) in enumerate(pts):
            G.cyl(f'Nail_{j}', 0.007, 0.003, 5, G.T(X(nx), Y(-0.0855), nz) @ G.RX90, 'Iron', caps=(False, True))
    # front grip (D handle) and back pull knob (brass, worn)
    segs = 8 if lod == 0 else 5
    hz = 1.05
    G.tube('Grip', [(X(0.35), Y(-0.034), hz + 0.09), (X(0.35), Y(-0.076), hz + 0.07), (X(0.35), Y(-0.076), hz - 0.07),
                    (X(0.35), Y(-0.034), hz - 0.09)], 0.008, segs, radius=0.02, fsegs=2 if lod == 0 else 1,
           finish='Iron', caps=False)
    if lod == 0:
        for j, dz in enumerate((0.09, -0.09)):
            G.cyl(f'GripPlate_{j}', 0.016, 0.004, 6, G.T(X(0.35), Y(-0.036), hz + dz) @ G.RX90, 'Iron', caps=(False, True))
    G.lathe('PullKnob', [(0.022, 0.0), (0.02, 0.008), (0.009, 0.014), (0.01, 0.03), (0.02, 0.036), (0.018, 0.041),
                         (0.0, 0.0415)], 10 if lod == 0 else 6,
            G.T(X(0.35), Y(0.034), hz) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Brass')
