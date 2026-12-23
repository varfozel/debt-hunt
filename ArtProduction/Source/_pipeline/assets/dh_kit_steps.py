# DH_KIT_STEPS | KitSteps two-rise entry stair. Model frame: Z up, exterior -Y. Unity 2.25 x 0.32 x 0.64.
# Lower box step Y(model) -0.32..0 top .16, upper 0..0.32 top .32 (deck side).
import math
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_STEPS'
NAME = 'KitSteps'
SEED = 47
MODE = 'trim'
SPLASH = True
SLOTS = ['Oak']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Riser': 'Oak', 'Iron': 'Oak'}
CAPS = {'LOD0': 420, 'LOD1': 145, 'LOD2': 36}
SPEC_DIMS_UNITY = [2.25, 0.32, 0.64]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitSteps.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [2.25, 0.16, 0.32], 'center': [0, 0.08, -0.16]},
             {'type': 'BoxCollider', 'size': [2.25, 0.32, 0.32], 'center': [0, 0.16, 0.16]}]
ANCHORS = {'TopLandingLine': ((0.0, 0.32, 0.32), 'top landing line at deck side, Unity Y .32')}
NOTES = ['Single Oak slot preserved; risers use the damp band and iron bolts the iron band of the Oak trim sheet.',
         'Tread tops exactly at .16 and .32; rounded nosings stay inside the box-step envelope.']
INTEGRATION = ['Swap KitSteps render mesh only; keep both BoxColliders.']


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0),
            'Riser': DM.wood('SRC_Riser', '#5e4532', '#2c2018', '#55524c', 9.0),
            'Iron': DM.iron('SRC_Iron')}


def tread(name, y0, y1, top, lod):
    th = 0.05
    if lod == 0:
        r = 0.02
        prof = [(y1, top - th), (y1, top)]
        prof += [(y0 + r - r * math.sin(a), top - r + r * math.cos(a)) for a in (0.0, 0.6, 1.2)]
        prof += [(y0, top - r - 0.004), (y0 + 0.004, top - th)]
        prof = prof[::-1]
        G.prism(name, prof, 'x', -1.125, 1.125, 'Oak', 'x')
    else:
        G.box(name, (2.25, y1 - y0, th), (0, (y0 + y1) / 2, top - th / 2), 'Oak', 'x', drop=((0, 0, -1),))


def build(lod):
    if lod == 2:
        G.box('StepLow', (2.25, 0.32, 0.16), (0, -0.16, 0.08), 'Oak', 'x', drop=((0, 0, -1), (0, 1, 0)))
        G.box('StepHigh', (2.25, 0.32, 0.32), (0, 0.16, 0.16), 'Oak', 'x', drop=((0, 0, -1),))
        return
    tread('TreadLow', -0.32, 0.0, 0.16, lod)
    tread('TreadHigh', 0.0, 0.32, 0.32, lod)
    G.box('RiserLow', (2.17, 0.03, 0.11), (0, -0.30, 0.055), 'Riser', 'x', drop=((0, 0, -1), (0, 1, 0)))
    G.box('RiserHigh', (2.17, 0.03, 0.16), (0, 0.015, 0.19), 'Riser', 'x', drop=((0, 0, -1), (0, 1, 0), (0, 0, 1)))
    stringer = [(-0.32, 0.0), (0.32, 0.0), (0.32, 0.27), (0.0, 0.27), (0.0, 0.11), (-0.32, 0.11)]
    xs = (-1.08, 0.0, 1.08) if lod == 0 else (-1.08, 1.08)
    for i, x in enumerate(xs):
        G.prism(f'Stringer_{i}', stringer, 'x', x - 0.045, x + 0.045, 'Oak', 'y', caps=(True, True))
    if lod == 0:
        for s in (-1, 1):
            for j, (py, pz) in enumerate(((-0.24, 0.06), (-0.10, 0.06), (0.08, 0.20), (0.24, 0.20))):
                G.cyl(f'Treenail_{s}{j}', 0.012, 0.004, 6, G.T(s * 1.125, py, pz) @ G.RY90 @
                      (Matrix() if s > 0 else Matrix.Rotation(math.pi, 4, 'Y')), 'Oak', caps=(False, True), grain='y')
            for j, py in enumerate((-0.16, 0.16)):
                pz = 0.08 if py < 0 else 0.24
                G.cyl(f'Bolt_{s}{j}', 0.014, 0.008, 6, G.T(s * 1.122, py, pz) @ G.RY90 @
                      (Matrix() if s > 0 else Matrix.Rotation(math.pi, 4, 'Y')), 'Iron', r2=0.01, caps=(False, True))
