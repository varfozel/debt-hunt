# DH_LOG_CARRIAGE | LogCarriage sawmill infeed trolley (NEW). Target 2.6 x 0.82 x 0.94 (Unity), length along X.
# Steel channel frame on flanged wheels running a short rail stub, V rollers, bent log dog on a sliding clamp, grease rail.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_LOG_CARRIAGE'
NAME = 'LogCarriage'
SEED = 331
TEX_SIZE = 2048
SLOTS = ['Iron', 'Oxide']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Steel': 'Iron', 'Grease': 'Iron', 'Oxide': 'Oxide', 'Paint': 'Oxide', 'Oak': 'Oxide'}
CAPS = {'LOD0': 3600, 'LOD1': 980, 'LOD2': 176}
SPEC_DIMS_UNITY = [2.6, 0.82, 0.94]
FIT_MAX = 0.08
ORIGINAL_GLB = None
OVERLAY_BOX = (2.6, 0.94, 0.82)
COLLIDERS = []
ANCHORS = {f'RollerAxis_{k}': ((x, 0.0, 0.62), 'V roller axis (Unity Z), parked') for k, x in enumerate((-0.8, 0.0, 0.8))}
ANCHORS.update({'ClampRail': ((0.0, 0.32, 0.72), 'parked: dog clamp translates along the rail (X)')})
NOTES = ['New asset aligned to KitMillSaw feed (length along X). Oak sleepers of the rail stub share the Oxide slot region.']
INTEGRATION = ['New placement by the integrator (Sawmill): align X to KitMillSaw or park under a 3 m awning; keep aisle.']


def materials():
    return {'Iron': DM.iron('SRC_Iron'), 'Steel': DM.paint('SRC_Steel', '#3a4442', chip_to='#6b7375', chip_amt=1.3),
            'Grease': DM.paint('SRC_Grease', '#14130f', chip_to='#6b7375', chip_amt=0.4, rough=(0.2, 0.4)),
            'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.6), 'Paint': DM.paint('SRC_Paint', '#8a6a24', chip_amt=1.5),
            'Oak': DM.wood('SRC_Oak', '#6a5a48', '#3a2e24', '#6a6660', 9.0, weather_amt=0.6)}


def channel(name, x0, x1, y, z, h, w, out, lod):
    t = 0.008
    prof = [(0, 0), (w, 0), (w, t), (t, t), (t, h - t), (w, h - t), (w, h), (0, h)]
    pts = [(y + out * a, z + b) for a, b in prof]
    if out < 0:
        pts = pts[::-1]
    if lod == 0:
        G.prism(name, pts, 'x', x0, x1, 'Steel', 'x')
    else:
        G.box(name, (x1 - x0, w, h), ((x0 + x1) / 2, y + out * w / 2, z + h / 2), 'Steel', 'x')


def build(lod):
    seg = (16, 8, 6)[lod]
    if lod == 2:
        for s in (-1, 1):
            G.box(f'Rail_{s}', (2.6, 0.05, 0.08), (0, s * 0.3, 0.1), 'Iron', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)))
            G.box(f'Side_{s}', (2.5, 0.06, 0.16), (0, s * 0.34, 0.40), 'Steel', 'x')
            for i, x in enumerate((-0.85, 0.85)):
                G.cyl(f'Wheel_{i}{s}', 0.11, 0.07, 6, G.T(x, s * 0.3, 0.22) @ G.RX90, 'Iron', caps=(True, True))
        G.box('Sleepers', (2.4, 0.94, 0.06), (0, 0, 0.03), 'Oak', 'y', drop=((0, 0, -1),))
        for k, x in enumerate((-0.8, 0.0, 0.8)):
            G.cyl(f'VRoller_{k}', 0.07, 0.48, 4, G.T(x, 0, 0.66) @ G.RX90, 'Iron', caps=(False, False))
        G.box('Dog', (0.16, 0.3, 0.08), (0.33, 0.2, 0.76), 'Paint', 'x')
        return
    # rail stub on sleepers
    for s in (-1, 1):
        if lod < 2:
            prof = [(-0.03, 0.0), (0.03, 0.0), (0.03, 0.01), (0.008, 0.016), (0.008, 0.06), (0.018, 0.065), (0.018, 0.08),
                    (-0.018, 0.08), (-0.018, 0.065), (-0.008, 0.06), (-0.008, 0.016), (-0.03, 0.01)] if lod == 0 else \
                [(-0.03, 0.0), (0.03, 0.0), (0.018, 0.08), (-0.018, 0.08)]
            G.prism(f'Rail_{s}', [(s * 0.3 + a, 0.06 + b) for a, b in prof], 'x', -1.3, 1.3, 'Iron', 'x')
        else:
            G.box(f'Rail_{s}', (2.6, 0.04, 0.08), (0, s * 0.3, 0.1), 'Iron', 'x')
    for k in range(4 if lod < 2 else 2):
        x = -1.1 + k * (2.2 / (3 if lod < 2 else 1))
        G.box(f'Sleeper_{k}', (0.16, 0.94, 0.06), (x, 0, 0.03), 'Oak', 'y', bevel=0.006 if lod == 0 else 0, drop=((0, 0, -1),))
    # wheels (flanged) under the frame
    for i, x in enumerate((-0.85, 0.85)):
        G.cyl(f'Axle_{i}', 0.025, 0.72, 8, G.T(x, 0, 0.22) @ G.RX90, 'Iron')
        for s in (-1, 1):
            G.lathe(f'Wheel_{i}{s}', [(0.0, -0.035), (0.11, -0.035), (0.11, -0.02), (0.08, -0.015), (0.08, 0.035),
                                      (0.03, 0.035), (0.0, 0.03)], seg, G.T(x, s * 0.3, 0.22) @ G.RX90 @
                    (Matrix() if s > 0 else Matrix.Rotation(math.pi, 4, 'X')), 'Iron')
    # channel frame
    for s in (-1, 1):
        channel(f'Side_{s}', -1.25, 1.25, s * 0.34, 0.32, 0.16, 0.06, -s, lod)
    for k, x in enumerate((-1.2, -0.4, 0.4, 1.2)):
        G.box(f'Cross_{k}', (0.06, 0.62, 0.1), (x, 0, 0.42), 'Steel', 'y', drop=((0, 1, 0), (0, -1, 0)))
    # V rollers on posts
    for k, x in enumerate((-0.8, 0.0, 0.8)):
        for s in (-1, 1):
            G.box(f'RollerPost_{k}{s}', (0.06, 0.03, 0.18), (x, s * 0.25, 0.56), 'Steel', 'z')
        if lod < 2:
            G.lathe(f'VRoller_{k}', [(0.0, -0.24), (0.09, -0.24), (0.04, 0.0), (0.09, 0.24), (0.0, 0.24)], seg,
                    G.T(x, 0, 0.66) @ G.RX90, 'Iron')
        else:
            G.cyl(f'VRoller_{k}', 0.07, 0.48, 6, G.T(x, 0, 0.66) @ G.RX90, 'Iron')
    # grease rail + sliding clamp with bent dog
    G.box('GreaseRail', (2.3, 0.04, 0.03), (0, 0.32, 0.72), 'Grease', 'x', bevel=0.005 if lod == 0 else 0)
    G.box('Clamp', (0.16, 0.09, 0.08), (0.35, 0.32, 0.74), 'Paint', 'x', bevel=0.01 if lod == 0 else 0)
    if lod < 2:
        G.tube('Dog', [(0.35, 0.32, 0.76), (0.35, 0.3, 0.79), (0.33, 0.18, 0.80), (0.30, 0.08, 0.76)], 0.018, (8, 4)[lod],
               radius=0.04, fsegs=3 if lod == 0 else 1, finish='Iron')
        G.tube('ClampLever', [(0.43, 0.32, 0.75), (0.55, 0.36, 0.79)], 0.01, (6, 4)[lod], finish='Iron')
    if lod == 0:
        for k in range(8):
            x = -1.0 + k * 0.28
            G.cyl(f'Rivet_{k}', 0.008, 0.006, 6, G.T(x, -0.4, 0.4) @ G.RX90, 'Iron', caps=(False, True))
            G.cyl(f'RivetB_{k}', 0.008, 0.006, 6, G.T(x, 0.4, 0.4) @ G.RX90.inverted(), 'Iron', caps=(False, True))
        for s in (-1, 1):
            G.box(f'Bumper_{s}', (0.04, 0.5, 0.12), (s * 1.27, 0, 0.40), 'Oak', 'y', bevel=0.01)
