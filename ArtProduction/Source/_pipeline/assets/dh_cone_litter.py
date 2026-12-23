# DH_CONE_LITTER | ConeLitter trail edge fall (NEW ground patch, Cover7 class). Target 0.48 x 0.09 x 0.37 (Unity).
# Two open spruce cones, detached scales and ochre needles. Rigid (alpha 0).
import math, random
from mathutils import Matrix, Vector
import dh_materials as DM
import dh_geo as G
from cover_common import *

ASSET_ID = 'DH_CONE_LITTER'
NAME = 'ConeLitter'
SEED = 439
PIVOT = 'footprint'
FINISH_TO_SLOT = {'Cone': 'Meadow', 'Scale': 'Meadow', 'Needle': 'Meadow'}
CAPS = {'LOD0': 116, 'LOD1': 48, 'LOD2': 14}
SPEC_DIMS_UNITY = [0.48, 0.09, 0.37]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.48, 0.37, 0.09)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Lies flat; all alpha 0.']
VARIANT_NOTES = {'V01': ['Two cones, few needles.'], 'V02': ['One chewed cone core with a scatter of scales and more needles.']}
VAR = 'V01'


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v == 'V02'


def materials():
    return {'Cone': DM.wood('SRC_Cone', '#7a5a38', '#4a3220', '#6a5e50', 30.0, rough=(0.6, 0.85)),
            'Scale': DM.wood('SRC_Scale', '#8a6a44', '#5a4028', '#6a5e50', 30.0),
            'Needle': DM.leafmat('SRC_Needle', '#9a7a3a', '#b08a44', back='#6a4a24')}


def cone(name, c, ang, L, R, lod, core=False):
    m = G.T(*c) @ Matrix.Rotation(ang, 4, 'Z') @ Matrix.Rotation(math.pi / 2, 4, 'Y')
    seg = {0: 5, 1: 4, 2: 4}[lod]
    if core and lod < 2:
        prof = [(0.0, -L / 2), (R * 0.35, -L / 2 + 0.01), (R * 0.3, L / 2 - 0.01), (0.0, L / 2)]
    elif lod == 0:
        prof = [(0.0, -L / 2), (R * 0.8, -L / 2 + L * 0.15), (R, -L * 0.1), (R * 0.85, L * 0.2), (R * 0.4, L * 0.45), (0.0, L / 2)]
    else:
        prof = [(0.0, -L / 2), (R * (0.35 if core else 1.0), -L * 0.1), (0.0, L / 2)]
    G.lathe(name, prof, seg, m, 'Cone')


def build(lod):
    r = random.Random(43 + int(VAR[1:]))
    if VAR == 'V01':
        cone('Cone_0', (-0.14, -0.08, 0.038), 0.4, 0.14, 0.042, lod)
        if lod < 2:
            cone('Cone_1', (0.15, 0.09, 0.03), -0.9, 0.12, 0.03, lod)
    else:
        cone('Core_0', (0.0, 0.0, 0.015), 0.2, 0.1, 0.035, lod, core=True)
    nsc, nn = {0: (6 if VAR == 'V02' else 3, 6 if VAR == 'V02' else 4), 1: (2, 2), 2: (0, 0)}[lod]
    if lod == 2 and VAR == 'V02':
        nsc = 0
    for k in range(nsc):
        x, y = r.uniform(-0.2, 0.2), r.uniform(-0.15, 0.15)
        G.box(f'Scale_{k}', (0.02, 0.016, 0.003), (x, y, 0.0015), 'Scale', 'x',
              drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0)), rot=Matrix.Rotation(r.uniform(0, 3), 4, 'Z'))
    for k in range(nn):
        x, y, a = r.uniform(-0.22, 0.22), r.uniform(-0.17, 0.17), r.uniform(0, math.pi)
        d = Vector((math.cos(a), math.sin(a), 0)) * 0.03
        G.box(f'Needle_{k}', (0.06, 0.003, 0.002), (x, y, 0.001), 'Needle', 'x',
              drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0)), rot=Matrix.Rotation(a, 4, 'Z'))


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: (0.2, 0.12, 0.06), lambda co, mn: 0.0)
