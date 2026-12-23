# DH_WELL | Well settlement yard well (NEW). Target 2.25 x 2.85 x 1.94 (Unity). Rough fieldstone drum, plank cap
# with hinged lid (shut), two posts with a windlass drum, crooked crank, bucket hook, shingled hood.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_WELL'
NAME = 'Well'
SEED = 359
TEX_SIZE = 2048
SLOTS = ['Granite', 'Oak', 'Iron']
FINISH_TO_SLOT = {'Granite': 'Granite', 'Mortar': 'Granite', 'Oak': 'Oak', 'OakMoss': 'Oak', 'Rope': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 3900, 'LOD1': 1220, 'LOD2': 200}
SPEC_DIMS_UNITY = [2.25, 2.85, 1.94]
FIT_MAX = 0.1
ORIGINAL_GLB = None
OVERLAY_BOX = (2.25, 1.94, 2.85)
COLLIDERS = []
ANCHORS = {'Axle': ((0.0, 0.0, 1.55), 'windlass axle along X (shut, static)'), 'Hook': ((0.0, 0.0, 1.2), 'bucket hook'),
           'LidHinge': ((0.0, 0.25, 0.78), 'lid hinge along X at the rear (shut)')}
NOTES = ['New asset; less than one 3 m bay. Crank parked; lid shut over the mouth.']
INTEGRATION = ['New placement by the integrator (Settlement): clear of the fire pit and roads.']


def materials():
    return {'Granite': DM.stone('SRC_Granite', base='#7a776e'), 'Mortar': DM.stone('SRC_Mortar', base='#a8a090', rough=(0.85, 0.97)),
            'Oak': DM.wood('SRC_Oak', '#9a7a58', '#5e4532', '#8a8880', 11.0, weather_amt=0.6),
            'OakMoss': DM.wood('SRC_OakMoss', '#9a7a58', '#5e4532', '#8a8880', 11.0, weather_amt=0.6, moss=0.6),
            'Rope': DM.cloth('SRC_Rope', '#8a7a58', weave=200.0, rough=(0.8, 0.95)), 'Iron': DM.iron('SRC_Iron', rust_amt=1.4)}


def build(lod):
    r = random.Random(5)
    R = 0.62
    H = 0.78
    seg = (20, 12, 8)[lod]
    G.cyl('Core', R - 0.03, H, seg, G.T(0, 0, H / 2), 'Mortar', caps=(False, True))
    if lod == 2:
        G.cyl('Drum', R, H, 8, G.T(0, 0, H / 2), 'Granite', caps=(False, True))
    else:
        courses = 5 if lod == 0 else 3
        ch = H / courses
        for c in range(courses):
            n = 12 if lod == 0 else 8
            off = (c % 2) * 0.5
            for k in range(n):
                a0 = 2 * math.pi * (k + off) / n
                a1 = 2 * math.pi * (k + off + 0.92) / n
                arc = [(R * math.cos(a0 + (a1 - a0) * t), R * math.sin(a0 + (a1 - a0) * t)) for t in (0, 0.5, 1)]
                inner = [((R - 0.12) * math.cos(a0 + (a1 - a0) * t), (R - 0.12) * math.sin(a0 + (a1 - a0) * t)) for t in (1, 0.5, 0)]
                out = r.uniform(0.0, 0.025)
                pts = [(x * (1 + out), y * (1 + out)) for x, y in arc] + inner
                o = G.prism(f'Stone_{c}_{k}', pts, 'z', c * ch + 0.006, (c + 1) * ch - 0.006, 'Granite', 'x')
                if lod == 0:
                    for v in o.data.vertices:
                        v.co.z += r.uniform(-0.008, 0.008)
    # plank cap ring + lid
    G.cyl('CapRing', R + 0.04, 0.06, seg, G.T(0, 0, H + 0.03), 'Oak', caps=(False, True))
    if lod < 2:
        nb = 5
        for k in range(nb):
            y = -0.4 + k * 0.2
            w = 0.19
            ln = 2 * math.sqrt(max(0.0, 0.5 ** 2 - y * y)) + 0.1
            G.box(f'LidPlank_{k}', (ln, w, 0.035), (0, y, H + 0.078), 'OakMoss' if k == 2 else 'Oak', 'x',
                  bevel=0.004 if lod == 0 else 0, sel='x')
        for k, x in enumerate((-0.25, 0.25)):
            G.box(f'LidBatten_{k}', (0.06, 0.86, 0.025), (x, 0, H + 0.11), 'Oak', 'y')
        if lod == 0:
            for k, x in enumerate((-0.2, 0.2)):
                G.box(f'LidHinge_{k}', (0.05, 0.12, 0.006), (x, 0.38, H + 0.098), 'Iron', 'y', bevel=0.002)
            G.tube('LidHandle', [(-0.05, -0.3, H + 0.096), (-0.04, -0.3, H + 0.13), (0.04, -0.3, H + 0.13), (0.05, -0.3, H + 0.096)],
                   0.007, 6, radius=0.015, fsegs=2, finish='Iron')
    # posts, windlass, crank, hood
    for s in (-1, 1):
        G.box(f'Post_{s}', (0.12, 0.14, 2.2), (s * 0.78, 0, 1.1), 'Oak', 'z', bevel=0.012 if lod == 0 else 0, sel='z',
              drop=((0, 0, -1),))
        if lod < 2:
            G.box(f'Brace_{s}', (0.08, 0.08, 0.6), (0, 0, 0), 'Oak', 'z',
                  mat=G.T(s * 0.9, 0, 0.3) @ Matrix.Rotation(math.radians(-25 * s), 4, 'Y'))
    G.cyl('Windlass', 0.09, 1.44, (14, 8, 6)[lod], G.T(0, 0, 1.55) @ G.RY90, 'Oak', caps=(True, True))
    G.cyl('Axle', 0.022, 1.82, 8, G.T(0.06, 0, 1.55) @ G.RY90, 'Iron', caps=(True, True))
    if lod < 2:
        G.tube('Crank', [(0.97, 0, 1.55), (1.02, 0.0, 1.55), (1.02, 0.0, 1.3), (1.12, 0.05, 1.28)], 0.016, (8, 4)[lod],
               radius=0.03, fsegs=2, finish='Iron')
        G.cyl('CrankGrip', 0.022, 0.12, 8, G.T(1.12, 0.05, 1.28) @ G.RY90, 'Oak')
        G.tube('Rope', [(0.0, 0.0, 1.46), (0.0, 0.0, 1.25)], 0.012, 6, finish='Rope')
        if lod == 0:
            for k in range(6):
                G.cyl(f'RopeTurn_{k}', 0.1, 0.022, 14, G.T(-0.06 + k * 0.024, 0, 1.55) @ G.RY90, 'Rope', caps=(False, False))
            G.tube('Hook', [(0.0, 0.0, 1.25), (0.0, 0.0, 1.2), (0.025, 0.0, 1.18), (0.03, 0.0, 1.21)], 0.007, 6, radius=0.01,
                   fsegs=2, finish='Iron')
    # hood: two shingled slopes
    for s in (-1, 1):
        m = G.T(0, s * 0.42, 2.48) @ Matrix.Rotation(math.radians(38 * s), 4, 'X')
        G.box(f'Hood_{s}', (1.94, 1.22, 0.04), (0, 0, 0), 'Oak', 'x', mat=m)
        if lod == 0:
            for k in range(5):
                G.box(f'Shingle_{s}{k}', (1.96, 0.26, 0.02), (0, 0, 0), 'OakMoss' if (k + s) % 3 == 0 else 'Oak', 'x',
                      mat=m @ G.T(0, s * (-0.5 + k * 0.25), 0.03) @ Matrix.Rotation(math.radians(-5 * s), 4, 'X'))
    G.box('RidgeBoard', (2.0, 0.16, 0.05), (0, 0, 2.82), 'Oak', 'x')
