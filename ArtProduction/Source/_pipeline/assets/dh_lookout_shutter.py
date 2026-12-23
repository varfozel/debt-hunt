# DH_LOOKOUT_SHUTTER | LookoutShutter storm guard (NEW). Target 0.47 x 1.08 x 0.075 (Unity). Slatted weather shutter
# (louvres in a frame), hinge straps on the outside stile with pins, hinge dog, chipped lower corner. Parked flat.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_LOOKOUT_SHUTTER'
NAME = 'LookoutShutter'
SEED = 503
MODE = 'trim'
SPLASH = False
FIT_MAX = 0.1
SLOTS = ['Oak', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 540, 'LOD1': 172, 'LOD2': 38}
SPEC_DIMS_UNITY = [0.47, 1.08, 0.075]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.47, 0.075, 1.08)
COLLIDERS = []
ANCHORS = {'StrapPin_Top': ((-0.235, 0.0, 0.92), 'strap pin (hinge along Y at outside stile)'),
           'StrapPin_Bottom': ((-0.235, 0.0, 0.16), 'strap pin')}
NOTES = ['Kit trim sheets (Oak + Iron tiling) so the shutter matches KitWindow; louvres keep the sightline readable.']
INTEGRATION = ['New outer dressing for Lookout_0 KitWindow (check the reveal at Y 6.32); placement by the integrator.']
VARIANT_NOTES = {'V01': ['Intact.'], 'V02': ['B: two louvres missing, lower corner chipped deeper, hinge dog hanging.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = K.wood_mats('Oak', 'Heartwood')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def build(lod):
    w, h, d = 0.47, 1.08, 0.06
    if lod == 2:
        G.box('Panel', (w, d, h), (0, 0, h / 2), 'Oak', 'z', drop=((0, 0, -1),))
        return
    chip = 0.05 if VAR == 'V01' else 0.09
    for s in (-1, 1):
        if s > 0 and lod == 0:
            G.prism('Stile_R', [(w / 2 - 0.06, chip), (w / 2 - 0.06 + 0.0, 0.0) if False else (w / 2 - 0.06, 0.0),
                                (w / 2 - chip * 0.6, 0.0), (w / 2, chip), (w / 2, h), (w / 2 - 0.06, h)], 'y', -d / 2, d / 2,
                    'Oak', 'z')
        else:
            G.box(f'Stile_{s}', (0.06, d, h), (s * (w / 2 - 0.03), 0, h / 2), 'Oak', 'z')
    for k, z in enumerate((0.03, h - 0.035)):
        G.box(f'Rail_{k}', (w - 0.12, d, 0.06 if k == 0 else 0.07), (0, 0, z), 'Oak', 'x')
    nl = 14 if lod == 0 else 5
    for k in range(nl):
        if VAR == 'V02' and lod == 0 and k in (4, 5):
            continue
        z = 0.1 + k * ((h - 0.2) / (nl - 1))
        G.box(f'Louvre_{k}', (w - 0.12, 0.012, 0.075 if lod == 0 else 0.18), (0, 0, 0), 'Oak', 'x',
              mat=G.T(0, 0, z) @ Matrix.Rotation(math.radians(-40), 4, 'X'))
    # hinge straps on the outside (left) stile with pins, hinge dog at the free side
    for k, z in enumerate((0.16, 0.92)):
        G.prism(f'Strap_{k}', [(-w / 2 - 0.0, z - 0.02), (-w / 2 + 0.2, z - 0.015), (-w / 2 + 0.23, z), (-w / 2 + 0.2, z + 0.015),
                               (-w / 2, z + 0.02)], 'y', -d / 2 - 0.004, -d / 2, 'Iron', 'x', caps=(True, False))
        if lod == 0:
            G.cyl(f'Pin_{k}', 0.012, 0.05, 8, G.T(-w / 2 + 0.012, -d / 2 - 0.003, z), 'Iron')
            for j, x in enumerate((-w / 2 + 0.05, -w / 2 + 0.15)):
                G.cyl(f'Nail_{k}{j}', 0.006, 0.003, 5, G.T(x, -d / 2 - 0.005, z) @ G.RX90, 'Iron', caps=(False, True))
    if lod == 0:
        ang = 0.0 if VAR == 'V01' else math.radians(-70)
        G.box('HingeDog', (0.012, 0.012, 0.08), (0, 0, 0), 'Iron', 'z',
              mat=G.T(w / 2 - 0.03, -d / 2 - 0.0125, 0.55) @ Matrix.Rotation(ang, 4, 'Y') @ G.T(0, 0, -0.03))
