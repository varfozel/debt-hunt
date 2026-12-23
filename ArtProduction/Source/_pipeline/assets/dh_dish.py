# DH_DISH | Dish relay parabolic link (NEW). Target 1.25 x 1.36 x 0.84. Perforated dished reflector, LNB on three
# struts, yoke with elevation clamp, pipe clamp to a vertical lattice leg (clamp plane at model +Y).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_DISH'
NAME = 'Dish'
SEED = 317
TEX_SIZE = 1024
SLOTS = ['Iron', 'Enamel']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Galv': 'Iron', 'Enamel': 'Enamel', 'Dark': 'Enamel', 'Rubber': 'Iron'}
CAPS = {'LOD0': 1700, 'LOD1': 560, 'LOD2': 92}
SPEC_DIMS_UNITY = [1.25, 1.36, 0.84]
FIT_MAX = 0.12
ORIGINAL_GLB = None
OVERLAY_BOX = (1.25, 0.84, 1.36)
COLLIDERS = []
ANCHORS = {'LegClamp': ((0.0, 0.40, 0.68), 'clamp to vertical lattice leg (outside of the 3.15 lattice)'),
           'ElevationAxis': ((0.0, 0.18, 0.68), 'locked: elevation about X at the yoke'),
           'AzimuthAxis': ((0.0, 0.40, 0.68), 'locked: azimuth about Y (Unity) at the post')}
NOTES = ['New asset: no existing binding; slots Iron / Enamel as listed surfaces. Reflector faces -Z (Unity).']
INTEGRATION = ['New placement by the integrator (Radio): clamp at lattice leg; keep dish sweep clear.']
VARIANT_NOTES = {'V01': ['Intact, painted reflector.'], 'V02': ['B: one LNB strut snapped and dangling, reflector rim dented, heavier rust.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Iron': DM.iron('SRC_Iron', rust_amt=1.0 if VAR == 'V01' else 1.7),
            'Galv': DM.iron('SRC_Galv', '#7c8486', '#949c9e', rust_amt=0.5 if VAR == 'V01' else 1.2),
            'Enamel': DM.paint('SRC_Enamel', '#b8b6a8', chip_to='#824D36', chip_amt=1.0 if VAR == 'V01' else 2.0),
            'Dark': DM.paint('SRC_Dark', '#2a2c2a', chip_amt=0.5), 'Rubber': DM.rubber('SRC_Rubber')}


def build(lod):
    if lod == 2:
        m = G.T(0, 0.12, 0.68) @ Matrix.Rotation(math.pi / 2, 4, 'X')
        G.lathe('Reflector', [(0.0, 0.0), (0.6, 0.16), (0.6, 0.17), (0.0, 0.01)], 8, m, 'Enamel')
        G.cyl('LNB', 0.035, 0.12, 4, G.T(0, -0.3, 0.68) @ G.RX90, 'Dark', caps=(True, True))
        G.box('Strut', (0.02, 0.4, 0.02), (0, -0.1, 0.98), 'Galv', 'y')
        G.box('Yoke', (0.16, 0.3, 0.18), (0, 0.27, 0.68), 'Iron', 'y')
        G.cyl('ClampPipe', 0.05, 0.26, 4, G.T(0, 0.40, 0.68), 'Iron', caps=(True, True))
        return
    R = 0.6
    depth = 0.16
    seg = (28, 16, 8)[lod]
    rings = (5, 3, 2)[lod]
    # reflector: paraboloid shell facing -Y, vertex at y=0.12
    prof = []
    for k in range(rings + 1):
        rr = R * k / rings
        prof.append((rr, depth * (rr / R) ** 2))
    back = [(rr, z + 0.008) for rr, z in prof[::-1]]
    pts = prof + back
    m = G.T(0, 0.12, 0.68) @ Matrix.Rotation(math.pi / 2, 4, 'X')    # local +z -> -Y
    o = G.lathe('Reflector', [(max(rr, 0.0), z) for rr, z in pts], seg, m, 'Enamel')
    if VAR == 'V02' and lod == 0:
        for v in o.data.vertices:
            if v.co.x > 0.45 and v.co.z > 0.9:
                v.co.y += 0.03 * (v.co.x - 0.45) / 0.15
    # rim
    G.tube('Rim', [(R * math.cos(2 * math.pi * k / seg), 0.12 - depth, 0.68 + R * math.sin(2 * math.pi * k / seg))
                   for k in range(seg)], 0.012, (6, 4, 3)[lod], closed=True, finish='Galv')
    if lod < 2:
        # back frame ribs
        for k in range(4 if lod == 0 else 2):
            a = math.pi / 4 + k * math.pi / 2
            G.box(f'Rib_{k}', (0.5, 0.04, 0.03), (0, 0, 0), 'Galv', 'x',
                  mat=G.T(0.27 * math.cos(a), 0.15, 0.68 + 0.27 * math.sin(a)) @ Matrix.Rotation(-a, 4, 'Y')
                  @ Matrix.Rotation(math.radians(-14), 4, 'Z'))
        # perforation pattern: dark punched dots on the face (decal quads)
        if lod == 0:
            for k in range(36):
                a = 2 * math.pi * k / 36
                for rr in (0.38,):
                    y = 0.12 - depth * (rr / R) ** 2 - 0.0015
                    G.box(f'Perf_{k}_{rr}', (0.025, 0.001, 0.025), (rr * math.cos(a), y, 0.68 + rr * math.sin(a)), 'Dark', 'x',
                          drop=((0, 1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)))
    # LNB + struts
    feed = Vector((0, 0.12 - 0.42, 0.68))
    G.cyl('LNB', 0.035, 0.12, (12, 6, 4)[lod], G.T(*feed) @ G.RX90, 'Dark', caps=(True, True))
    if lod < 2:
        G.lathe('Horn', [(0.0, 0.0), (0.05, 0.0), (0.035, 0.04), (0.0, 0.04)], (12, 6)[lod], G.T(feed.x, feed.y - 0.06, feed.z) @ G.RX90,
                'Dark')
    for k in range(3):
        a = math.pi / 2 + k * 2 * math.pi / 3
        p0 = Vector((0.55 * math.cos(a), 0.12 - depth * 0.84, 0.68 + 0.55 * math.sin(a)))
        p1 = feed + Vector((0, 0.04, 0))
        if VAR == 'V02' and k == 1:
            mid = p0.lerp(p1, 0.55)
            G.tube(f'Strut_{k}', [p0, mid], 0.01, (6, 4, 3)[lod], finish='Galv')
            G.tube(f'StrutDangle_{k}', [p1, p1 + Vector((0.05, 0.02, -0.25))], 0.01, (6, 4, 3)[lod], finish='Galv')
            continue
        G.tube(f'Strut_{k}', [p0, p1], 0.01, (6, 4, 3)[lod], finish='Galv', caps=lod < 2)
    # yoke + elevation clamp + pipe clamp to leg
    G.box('YokeArm', (0.08, 0.26, 0.05), (0, 0.29, 0.68), 'Iron', 'y', bevel=0.008 if lod == 0 else 0)
    for s in (-1, 1):
        G.box(f'YokeCheek_{s}', (0.012, 0.14, 0.18), (s * 0.08, 0.2, 0.68), 'Iron', 'y', bevel=0.004 if lod == 0 else 0)
    G.cyl('ElevPin', 0.016, 0.2, 8, G.T(0, 0.18, 0.68) @ G.RY90, 'Iron')
    if lod < 2:
        G.box('ElevArc', (0.012, 0.2, 0.04), (0, 0, 0), 'Iron', 'y',
              mat=G.T(0.09, 0.22, 0.58) @ Matrix.Rotation(math.radians(30), 4, 'X'))
    G.cyl('ClampPipe', 0.05, 0.26, (14, 6, 4)[lod], G.T(0, 0.40, 0.68), 'Iron', caps=(True, True))
    if lod == 0:
        for k, z in enumerate((0.58, 0.78)):
            G.cyl(f'UBolt_{k}', 0.058, 0.02, 14, G.T(0, 0.40, z), 'Galv')
            for s in (-1, 1):
                G.cyl(f'Nut_{k}{s}', 0.01, 0.014, 6, G.T(s * 0.06, 0.40, z) @ G.RY90, 'Iron')
