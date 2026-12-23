# DH_KIT_TRUCK | KitTruck derelict short-cab utility truck. Unity 4.7 x 2.07 x 2.24. Cab end at -X (as GLB),
# axle centres X -1.54 / +1.55, wheel radius .43, track +-0.94. V01 loaded with logs, V02 stripped bed.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_TRUCK'
NAME = 'KitTruck'
SEED = 211
TEX_SIZE = 2048
SLOTS = ['Iron', 'Oxide', 'Heartwood', 'ShadowWood', 'Brass']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Rubber': 'Iron', 'Glass': 'Iron', 'Chassis': 'Iron', 'Paint': 'Oxide',
                  'Oxide': 'Oxide', 'Oak': 'Heartwood', 'Bark': 'ShadowWood', 'EndGrain': 'ShadowWood',
                  'Brass': 'Brass', 'Lamp': 'Brass'}
CAPS = {'LOD0': 13000, 'LOD1': 3900, 'LOD2': 730}
SPEC_DIMS_UNITY = [4.7, 2.07, 2.24]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitTruck.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [4.7, 2.07, 2.24], 'center': [0, 1.035, 0]}]
AX = (-1.54, 1.55)
WR = 0.43
ANCHORS = {**{f'Hub_{i}': ((x, s * 0.94, WR), 'wheel hub, rotates about Unity Z (model coords before -0.0275 X recentre)') for i, (x, s) in
              enumerate([(AX[0], -1), (AX[0], 1), (AX[1], -1), (AX[1], 1)])},
           'TowEye': ((2.3, 0.0, 0.55), 'rear tow eye'),
           'TailLamp_L': ((2.32, -0.85, 0.62), 'tail lamp'), 'TailLamp_R': ((2.32, 0.85, 0.62), 'tail lamp'),
           'CabDoor_L': ((-1.95, -0.975, 1.0), 'parked: door hinge at forward jamb about Y'),
           'Tailgate': ((2.3, 0.0, 0.84), 'parked: tailgate hinge at lower lip about Z')}
NOTES = ['Dusty opaque cab glass (no interior), front-left tyre sagged with a flattened contact patch.',
         'Paint and rust share the Oxide slot; tyres, glass and chassis the Iron slot; bed oak in Heartwood; logs in ShadowWood.']
INTEGRATION = ['Swap KitTruck render mesh only; keep BoxCollider. Axle centres and long axis X unchanged from GLB.']
VARIANT_NOTES = {'V01': ['Loaded: chained stack of six spruce logs within the bed envelope.'],
                 'V02': ['Stripped: empty bed, two side slats missing, tailgate chain hanging.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Iron': DM.iron('SRC_Iron'), 'Chassis': DM.paint('SRC_Chassis', '#1e2120', chip_to='#824D36', chip_amt=1.4),
            'Rubber': DM.rubber('SRC_Rubber', '#1c1c1b'), 'Glass': DM.glass('SRC_Glass', '#2f3634'),
            'Paint': DM.paint('SRC_Paint', '#5b6b5e', chip_to='#824D36', chip_amt=2.0, rough=(0.55, 0.8), dirt='#4a4236'),
            'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.5),
            'Oak': DM.wood('SRC_Oak', '#9a7a58', '#5e4532', '#8a8880', 11.0, weather_amt=0.6),
            'Bark': DM.wood('SRC_Bark', '#4a3a2e', '#211a14', '#4e4a44', 30.0, rough=(0.8, 0.95), weather_amt=0.3),
            'EndGrain': DM.wood('SRC_EndGrain', '#c39a68', '#8a6440', '#9a8a70', 14.0, weather_amt=0.1),
            'Brass': DM.brass('SRC_Brass'), 'Lamp': DM.glass('SRC_Lamp', '#6b5a3a')}


def wheel(tag, x, s, lod, sag=False):
    seg = (28, 14, 8)[lod]
    m = G.T(x, s * 0.94, WR) @ G.RX90 @ (Matrix() if s < 0 else Matrix.Rotation(math.pi, 4, 'X'))
    prof = [(0.25, -0.17), (0.36, -0.17), (0.41, -0.16), (0.43, -0.12), (0.43, 0.12), (0.41, 0.16), (0.36, 0.17),
            (0.25, 0.17)]
    if lod == 2:
        prof = [(0.25, -0.17), (0.43, -0.17), (0.43, 0.17), (0.25, 0.17)]
    o = G.lathe(f'Tyre_{tag}', prof, seg, m, 'Rubber')
    if sag:
        for v in o.data.vertices:
            if v.co.z < 0.08:
                v.co.z = 0.08 - (0.08 - v.co.z) * 0.18 if v.co.z < 0.08 else v.co.z
                v.co.x += (v.co.x - x) * 0.08
    if lod < 2:
        G.lathe(f'Rim_{tag}', [(0.0, 0.08), (0.08, 0.09), (0.12, 0.1), (0.25, 0.1), (0.26, 0.15), (0.25, 0.165),
                               (0.0, 0.165)][::-1], seg, m, 'Chassis')
        if lod == 0:
            G.lathe(f'Hub_{tag}', [(0.0, 0.2), (0.06, 0.2), (0.07, 0.18), (0.08, 0.165)], 12, m, 'Iron')
            for k in range(6):
                a = 2 * math.pi * k / 6
                G.cyl(f'Lug_{tag}{k}', 0.012, 0.02, 6, m @ G.T(0.1 * math.cos(a), 0.1 * math.sin(a), 0.17), 'Iron',
                      caps=(False, True))
            for k in range(12):
                a = 2 * math.pi * k / 12
                G.box(f'Tread_{tag}{k}', (0.03, 0.06, 0.3), (0, 0, 0), 'Rubber', 'z',
                      mat=m @ Matrix.Rotation(a, 4, 'Z') @ G.T(0.433, 0, 0)) if False else None


def leaf_spring(tag, x, s, lod):
    if lod == 2:
        return
    n = 4 if lod == 0 else 1
    for k in range(n):
        L = 1.2 - k * 0.22
        pts = []
        for i in range(9):
            u = i / 8 * 2 - 1
            pts.append((x + u * L / 2, s * 0.62, 0.58 - 0.06 * (1 - u * u) - k * 0.016))
        G.tube(f'Leaf_{tag}{k}', pts, 0.008, 4, finish='Chassis', caps=True) if False else \
            G.prism(f'Leaf_{tag}{k}', [(p[0], p[2]) for p in pts] + [(p[0], p[2] - 0.014) for p in pts[::-1]], 'y',
                    s * 0.62 - 0.035, s * 0.62 + 0.035, 'Chassis', 'x')
    if lod == 0:
        G.box(f'UBolt_{tag}', (0.12, 0.09, 0.08), (x, s * 0.62, 0.49), 'Iron', 'x', bevel=0.01)
        for e in (-1, 1):
            G.cyl(f'Shackle_{tag}{e}', 0.025, 0.09, 8, G.T(x + e * 0.6, s * 0.62, 0.58) @ G.RX90, 'Iron')


def log(name, x0, x1, y, z, r_, lod, rr):
    seg = (12, 8, 6)[lod]
    m = G.T((x0 + x1) / 2, y, z) @ G.RY90
    G.cyl(name, r_, x1 - x0, seg, m, 'Bark', caps=(False, False))
    for s, xx in ((-1, x0), (1, x1)):
        G.cyl(f'{name}_End{s}', r_ * 0.98, 0.004, seg, G.T(xx + s * 0.002, y, z) @ G.RY90, 'EndGrain', caps=(s < 0, s > 0))


def build(lod):
    r = random.Random(13)
    seg = (16, 8, 6)[lod]
    # chassis rails and cross members
    for s in (-1, 1):
        if lod < 2:
            prof = [(-0.04, 0.0), (0.04, 0.0), (0.04, 0.012), (-0.03, 0.012), (-0.03, 0.188), (0.04, 0.188), (0.04, 0.2),
                    (-0.04, 0.2)]
            if s > 0:
                prof = [(-a, b) for a, b in prof][::-1]
            G.prism(f'Rail_{s}', [(s * 0.45 + a, 0.52 + b) for a, b in prof], 'x', -2.2, 2.3, 'Chassis', 'x')
        else:
            G.box(f'Rail_{s}', (4.5, 0.08, 0.2), (0.05, s * 0.45, 0.62), 'Chassis', 'x')
    if lod < 2:
        for k, x in enumerate((-2.0, -0.4, 0.6, 2.2)):
            G.box(f'Cross_{k}', (0.08, 0.82, 0.12), (x, 0, 0.6), 'Chassis', 'y', drop=((0, 1, 0), (0, -1, 0)))
    # axles, springs, wheels
    for i, x in enumerate(AX):
        G.cyl(f'Axle_{i}', 0.05, 1.7, seg, G.T(x, 0, WR) @ G.RX90, 'Chassis', caps=(False, False))
        if lod == 0:
            G.box(f'Diff_{i}', (0.28, 0.3, 0.26), (x, 0.0, WR), 'Chassis', 'x', bevel=0.06, segs=2) if i == 1 else None
        for s in (-1, 1):
            leaf_spring(f'{i}{s}', x, s, lod)
            wheel(f'{i}{s}', x, s, lod, sag=(i == 0 and s < 0))
    # cab: rounded box, cab-over front at -X
    cab_x0, cab_x1 = -2.25, -0.62
    G.box('CabLower', (cab_x1 - cab_x0, 1.95, 0.62), ((cab_x0 + cab_x1) / 2, 0, 1.03), 'Paint', 'x',
          bevel=0.06 if lod == 0 else 0.03 if lod == 1 else 0, segs=3 if lod == 0 else 1)
    G.box('CabUpper', (cab_x1 - cab_x0 - 0.12, 1.86, 0.64), ((cab_x0 + cab_x1) / 2 + 0.06, 0, 1.66), 'Paint', 'x',
          bevel=0.08 if lod == 0 else 0.04 if lod == 1 else 0, segs=3 if lod == 0 else 1, drop=((0, 0, -1),))
    G.box('CabRoof', (cab_x1 - cab_x0 - 0.08, 1.9, 0.09), ((cab_x0 + cab_x1) / 2 + 0.06, 0, 2.025), 'Paint', 'x',
          bevel=0.04 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    # glass (opaque, dusty): windscreen split, side windows
    if lod < 2:
        for s in (-1, 1):
            G.box(f'Windscreen_{s}', (0.02, 0.84, 0.46), (cab_x0 + 0.045, s * 0.44, 1.69), 'Glass', 'y', drop=((1, 0, 0),))
            G.box(f'SideWin_{s}', (0.72, 0.02, 0.40), (-1.42, s * 0.925, 1.70), 'Glass', 'x', drop=((0, -s, 0),))
        if lod == 0:
            G.box('ScreenPillar', (0.04, 0.05, 0.5), (cab_x0 + 0.04, 0, 1.69), 'Paint', 'z', bevel=0.01)
            for s in (-1, 1):
                # door seams and handles, step
                G.box(f'DoorSeamF_{s}', (0.012, 0.006, 1.05), (-1.95, s * 0.977, 1.27), 'Chassis', 'z')
                G.box(f'DoorSeamR_{s}', (0.012, 0.006, 1.05), (-0.85, s * 0.977, 1.27), 'Chassis', 'z')
                G.box(f'DoorHandle_{s}', (0.12, 0.02, 0.025), (-1.0, s * 0.985, 1.36), 'Iron', 'x', bevel=0.006)
                G.box(f'Step_{s}', (0.4, 0.14, 0.03), (-1.4, s * 0.93, 0.68), 'Iron', 'x', bevel=0.005)
                G.tube(f'MirrorArm_{s}', [(-2.15, s * 0.96, 1.55), (-2.19, s * 1.04, 1.6), (-2.19, s * 1.07, 1.75)], 0.01, 6,
                       radius=0.04, fsegs=2, finish='Iron')
                G.box(f'Mirror_{s}', (0.03, 0.06, 0.2), (-2.19, s * 1.075, 1.82), 'Chassis', 'z', bevel=0.01)
                G.cyl(f'Headlamp_{s}', 0.085, 0.06, 16, G.T(-2.235, s * 0.68, 0.98) @ G.RY90, 'Brass', caps=(False, True))
                G.cyl(f'HeadlampLens_{s}', 0.07, 0.01, 16, G.T(-2.26, s * 0.68, 0.98) @ G.RY90, 'Lamp', caps=(False, True))
            # wipers
            for s in (-1, 1):
                G.box(f'Wiper_{s}', (0.01, 0.4, 0.015), (0, 0, 0), 'Iron', 'y',
                      mat=G.T(cab_x0 - 0.006, s * 0.44, 1.5) @ Matrix.Rotation(math.radians(20 * s), 4, 'X'))
    # grille (slats) and bumper
    nsl = 5 if lod == 0 else 2
    for k in range(nsl):
        z = 0.82 + k * (0.4 / max(1, nsl - 1))
        G.box(f'Grille_{k}', (0.06, 0.95, 0.043), (-2.235, 0, z), 'Chassis', 'y', bevel=0.006 if lod == 0 else 0)
    G.box('Bumper', (0.12, 2.0, 0.16), (-2.205, 0, 0.62), 'Chassis', 'y', bevel=0.02 if lod == 0 else 0,
          segs=1, sel='y')
    # fenders over wheels
    for i, x in enumerate(AX):
        for s in (-1, 1):
            if lod == 2:
                continue
            n = 10 if lod == 0 else 5
            outer, inner = [], []
            for k in range(n + 1):
                a = math.radians(10 + 160 * k / n)
                outer.append((x + 0.52 * math.cos(a), WR + 0.52 * math.sin(a)))
                inner.append((x + 0.49 * math.cos(a), WR + 0.49 * math.sin(a)))
            G.prism(f'Fender_{i}{s}', outer + inner[::-1], 'y', s * 0.77 - 0.17, s * 0.77 + 0.17 if s > 0 else s * 0.77 + 0.17,
                    'Paint' if i == 0 else 'Oxide', 'x')
    # flat bed with slatted sides, headboard and tailgate
    bx0, bx1 = -0.55, 2.32
    G.box('BedFloor', (bx1 - bx0, 1.9, 0.06), ((bx0 + bx1) / 2, 0, 0.75), 'Oak', 'x', drop=((0, 0, -1),) if lod == 2 else ())
    if lod == 0:
        for k in range(8):
            y = -0.84 + k * 0.24
            G.box(f'BedStrip_{k}', (bx1 - bx0, 0.03, 0.012), ((bx0 + bx1) / 2, y, 0.786), 'Iron', 'x')
    for s in (-1, 1):
        G.box(f'SidePost_F{s}', (0.08, 0.08, 0.62), (bx0 + 0.04, s * 0.92, 1.09), 'Chassis', 'z')
        G.box(f'SidePost_R{s}', (0.08, 0.08, 0.62), (bx1 - 0.04, s * 0.92, 1.09), 'Chassis', 'z')
        ns = 4 if lod == 0 else 2
        for k in range(ns):
            if VAR == 'V02' and s > 0 and k in (1, 2) and lod == 0:
                continue
            z = 0.84 + k * (0.5 / max(1, ns - 1))
            G.box(f'Slat_{s}{k}', (bx1 - bx0 - 0.16, 0.05, 0.09), ((bx0 + bx1) / 2, s * 0.92, z), 'Oak', 'x',
                  bevel=0.006 if lod == 0 else 0, sel='x')
        if lod == 0:
            G.box(f'MidPost_{s}', (0.06, 0.06, 0.6), ((bx0 + bx1) / 2, s * 0.95, 1.08), 'Chassis', 'z')
    G.box('Headboard', (0.06, 1.9, 0.78), (bx0 + 0.03, 0, 1.17), 'Oak', 'y', bevel=0.008 if lod == 0 else 0)
    if lod < 2:
        G.box('Tailgate', (0.05, 1.8, 0.42), (bx1 - 0.025, 0, 1.0), 'Oak', 'y', bevel=0.006 if lod == 0 else 0)
        if lod == 0:
            for s in (-1, 1):
                G.box(f'TailLamp_{s}', (0.03, 0.1, 0.07), (2.305, s * 0.85, 0.62), 'Lamp', 'y', bevel=0.008)
            G.tube('TowEye', [(2.28, 0, 0.55), (2.305, 0, 0.58), (2.305, 0, 0.52), (2.28, 0, 0.55)], 0.012, 6, radius=0.02,
                   fsegs=2, finish='Iron', caps=False)
            G.box('RearBeam', (0.08, 1.4, 0.12), (2.28, 0, 0.6), 'Chassis', 'y')
            if VAR == 'V02':
                G.tube('TailChain', [(2.30, -0.85, 1.18), (2.31, -0.83, 0.95), (2.30, -0.8, 0.85)], 0.008, 5, radius=0.05,
                       fsegs=2, finish='Iron')
    # fuel tank, exhaust, spare under the bed
    if lod < 2:
        G.cyl('FuelTank', 0.16, 0.7, seg, G.T(-0.2, -0.62, 0.55) @ G.RY90, 'Chassis')
        if lod == 0:
            G.tube('Exhaust', [(-0.6, 0.62, 0.48), (0.5, 0.62, 0.46), (1.0, 0.7, 0.42), (1.15, 0.75, 0.40)], 0.035, 8,
                   radius=0.1, fsegs=3, finish='Oxide', caps=False)
    # load
    if VAR == 'V01':
        logs = [(-0.42, 0.62), (0.0, 0.62), (0.42, 0.62), (-0.21, 0.98), (0.21, 0.98), (0.0, 1.32)]
        rad = [0.19, 0.2, 0.18, 0.19, 0.18, 0.17]
        for k, ((yy, zz), rr) in enumerate(zip(logs, rad)):
            if lod == 2 and k > 2:
                continue
            x0 = -0.45 + r.uniform(0.0, 0.12)
            x1 = 2.28 - r.uniform(0.0, 0.1)
            log(f'Log_{k}', x0, x1, yy, 0.78 + rr + (zz - 0.62) * 0.95, rr, lod, r)
        if lod == 0:
            for c, x in enumerate((0.3, 1.6)):
                pts = [(x, -0.94, 0.85), (x, -0.7, 1.55), (x, 0.0, 1.72), (x, 0.7, 1.55), (x, 0.94, 0.85)]
                G.tube(f'Chain_{c}', pts, 0.011, 5, radius=0.2, fsegs=4, finish='Iron')
