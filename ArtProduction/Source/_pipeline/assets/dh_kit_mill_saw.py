# DH_KIT_MILL_SAW | KitMillSaw vintage log rip saw. Unity 2.9 x 1.517 x 1.225. Static delivery.
# Cast side frames, roller feed (9 stations, blade station open), toothed blade with guard, belt shroud to motor,
# gear case, packed sawdust heaps, concrete pads. Layout follows the original Sculta coordinates (recentred by fit).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_MILL_SAW'
NAME = 'KitMillSaw'
SEED = 199
TEX_SIZE = 2048
SLOTS = ['Iron', 'Oxide', 'Brass', 'Granite']
FINISH_TO_SLOT = {'Cast': 'Iron', 'Iron': 'Iron', 'Blade': 'Iron', 'Rubber': 'Iron', 'Oxide': 'Oxide', 'Paint': 'Oxide',
                  'Brass': 'Brass', 'Granite': 'Granite', 'Sawdust': 'Granite', 'Oak': 'Granite'}
CAPS = {'LOD0': 6500, 'LOD1': 1900, 'LOD2': 350}
SPEC_DIMS_UNITY = [2.9, 1.517254, 1.225]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitMillSaw.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [2.9, 1.51725, 1.225], 'center': [0, 0.75863, 0]}]
# Anchors use layout coordinates; run_asset applies the envelope-fit transform (recentres Y) to them.
ANCHORS = {'BladeArbor': ((0.0, -0.04, 0.96), 'blade arbor (shaft along Unity Z)'),
           'GuardPin': ((-0.30, 0.06, 1.30), 'guard pivots on rear pin along Z'),
           'MotorShaft': ((0.93, -0.60, 0.55), 'motor shaft (along Unity Z)')}
NOTES = ['Feed line runs along X; nothing projects beyond the original 2.9 x 1.225 footprint (no feedstock).',
         'Sawdust heaps and concrete pads ride the Granite slot region of the baked atlas.']
INTEGRATION = ['Swap KitMillSaw render mesh only; keep BoxCollider. Mill centre aisle unchanged.']


def materials():
    return {'Cast': DM.paint('SRC_Cast', '#3b4542', chip_to='#6b7375', chip_amt=1.2, dirt='#1b1916'),
            'Iron': DM.iron('SRC_Iron'), 'Blade': DM.iron('SRC_Blade', '#7d8487', '#a3aaad', rust_amt=0.7),
            'Rubber': DM.rubber('SRC_Rubber'), 'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.6),
            'Paint': DM.paint('SRC_Paint', '#56634a', chip_amt=1.3), 'Brass': DM.brass('SRC_Brass'),
            'Granite': DM.stone('SRC_Granite', base='#8a877e'),
            'Sawdust': DM.wood('SRC_Sawdust', '#c9a878', '#8a6a44', '#9a9284', 60.0, rough=(0.85, 0.95), weather_amt=0.2)}


def blade(lod):
    n = 48 if lod == 0 else 24
    R, r = 0.49, 0.455
    pts = []
    for k in range(n):
        a0 = 2 * math.pi * k / n
        a1 = 2 * math.pi * (k + 0.7) / n
        pts.append((R * math.cos(a0), R * math.sin(a0)))
        pts.append((r * math.cos(a1), r * math.sin(a1)))
    pts = [(x, z + 0.96) for x, z in pts]
    G.prism('Blade', pts, 'y', -0.043, -0.037, 'Blade', 'x')


def heap(name, cx, cy, rx, ry, h, lod, r):
    import bmesh
    n = 10 if lod == 0 else 5
    bm = bmesh.new()
    grid = []
    for i in range(n + 1):
        row = []
        for j in range(n + 1):
            u, v = i / n * 2 - 1, j / n * 2 - 1
            d = min(1.0, math.hypot(u, v))
            z = h * (1 - d * d) ** 1.5 * (0.8 + 0.4 * r.random()) if d < 1 else 0.0
            row.append(bm.verts.new((cx + u * rx, cy + v * ry, max(0.0, z) + 0.001)))
        grid.append(row)
    for i in range(n):
        for j in range(n):
            bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]])
    return G._finalize(name, bm, 'Sawdust', 'x')


def build(lod):
    r = random.Random(9)
    cs = (16, 10, 6)[lod]
    if lod == 2:
        for s in (-1, 1):
            G.box(f'Rail_{s}', (2.9, 0.12, 0.18), (0, s * 0.48, 0.8), 'Cast', 'x')
            for sx in (-1, 1):
                G.box(f'Leg_{s}{sx}', (0.15, 0.14, 0.71), (sx * 1.24, s * 0.48, 0.355), 'Cast', 'z', drop=((0, 0, -1), (0, 0, 1)))
        G.box('Rollers', (2.7, 0.86, 0.1), (0, 0, 0.835), 'Iron', 'x', drop=((0, 0, -1),))
        G.cyl('Blade', 0.49, 0.006, 10, G.T(0, -0.04, 0.96) @ G.RX90, 'Blade')
        G.box('GearCase', (0.67, 0.36, 0.52), (0, 0.27, 0.6), 'Cast', 'z', drop=((0, 0, -1),))
        G.box('Motor', (0.65, 0.43, 0.27), (0.93, -0.46, 0.475), 'Paint', 'x', drop=((0, 0, -1),))
        return
    # cast side frames: I-section rails on legs with foot flanges
    for s in (-1, 1):
        y = s * 0.48
        if lod == 0:
            prof = [(-0.06, 0.71), (0.06, 0.71), (0.06, 0.73), (0.015, 0.735), (0.015, 0.865), (0.06, 0.87), (0.06, 0.89),
                    (-0.06, 0.89), (-0.06, 0.87), (-0.015, 0.865), (-0.015, 0.735), (-0.06, 0.73)]
            G.prism(f'Rail_{s}', [(y + a, z) for a, z in prof], 'x', -1.45, 1.45, 'Cast', 'x')
            for k in range(6):
                x = -1.1 + k * 0.44
                G.box(f'RailSlot_{s}{k}', (0.22, 0.004, 0.08), (x, y + s * 0.0152, 0.80), 'Rubber', 'x', drop=((0, -s, 0),))
        else:
            G.box(f'Rail_{s}', (2.9, 0.12, 0.18), (0, y, 0.8), 'Cast', 'x')
        yf, yp = (y, y) if s < 0 else (0.43, 0.41)     # rear feet/pads step inboard: footprint ends at y 0.55
        for sx in (-1, 1):
            G.box(f'Leg_{s}{sx}', (0.13, 0.12, 0.62), (sx * 1.24, y, 0.39), 'Cast', 'z', bevel=0.01 if lod == 0 else 0,
                  sel='z', drop=((0, 0, -1),))
            G.box(f'Foot_{s}{sx}', (0.24, 0.22, 0.04), (sx * 1.24, yf, 0.10), 'Cast', 'x', bevel=0.008 if lod == 0 else 0)
            G.box(f'Pad_{s}{sx}', (0.30, 0.28, 0.08), (sx * 1.24, yp, 0.04), 'Granite', 'x', drop=((0, 0, -1),))
            if lod == 0:
                for j, (dx, dy) in enumerate(((-0.08, -0.07), (0.08, 0.07))):
                    G.cyl(f'FootBolt_{s}{sx}{j}', 0.012, 0.03, 6, G.T(sx * 1.24 + dx, yf + dy, 0.135), 'Iron', caps=(False, True))
        G.box(f'Stretcher_{s}', (2.35, 0.06, 0.08), (0, y, 0.30), 'Cast', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    # roller feed (blade station open)
    for k in range(9):
        x = -1.28 + k * 0.32
        if k == 4:
            continue
        G.cyl(f'Roller_{k}', 0.081, 0.84, cs, G.T(x, 0, 0.835) @ G.RX90, 'Iron', caps=(lod == 0, lod == 0))
        if lod == 0:
            for s in (-1, 1):
                G.cyl(f'RollerCollar_{k}{s}', 0.088, 0.02, cs, G.T(x, s * 0.36, 0.835) @ G.RX90, 'Iron')
                G.cyl(f'Bearing_{k}{s}', 0.045, 0.05, 8, G.T(x, s * 0.445, 0.835) @ G.RX90, 'Cast')
            G.lathe(f'Oiler_{k}', [(0.0, 0.0), (0.012, 0.0), (0.014, 0.02), (0.008, 0.03), (0.0, 0.032)], 8,
                    G.T(x, 0.445, 0.88), 'Brass')
    # blade, arbor, guard
    blade(lod)
    G.lathe('ArborHub', [(0.0, -0.08), (0.06, -0.08), (0.06, -0.05), (0.09, -0.045), (0.09, -0.035), (0.06, -0.03),
                         (0.06, 0.0), (0.0, 0.0)], cs, G.T(0, 0.0, 0.96) @ G.RX90.inverted() @ G.T(0, 0, 0.08), 'Iron')
    G.cyl('Arbor', 0.035, 1.0, cs, G.T(0, -0.12, 0.96) @ G.RX90, 'Iron', caps=(True, True))
    arc = []
    a0, a1 = math.radians(25), math.radians(170)
    n = 14 if lod == 0 else 6
    for k in range(n + 1):
        a = a0 + (a1 - a0) * k / n
        arc.append((0.56 * math.cos(a), 0.96 + 0.56 * math.sin(a)))
    inner = [(0.53 * math.cos(math.atan2(z - 0.96, x)), 0.96 + 0.53 * math.sin(math.atan2(z - 0.96, x))) for x, z in arc]
    G.prism('GuardHood', arc + inner[::-1], 'y', -0.10, 0.02, 'Oxide', 'x')
    if lod == 0:
        for s, y in ((-1, -0.103), (1, 0.023)):
            G.prism(f'GuardCheek_{s}', [(0.0, 0.96)] + inner, 'y', y - 0.003 * (s < 0), y + 0.003 * (s > 0) if s > 0 else y,
                    'Oxide', 'x') if False else \
                G.prism(f'GuardCheek_{s}', [(0.0, 1.0)] + inner, 'y', y, y + 0.004, 'Oxide', 'x')
        G.cyl('GuardPin', 0.02, 0.2, 8, G.T(-0.30, 0.06, 1.30) @ G.RX90, 'Iron')
        G.box('GuardArm', (0.05, 0.03, 0.42), (0, 0, 0), 'Cast', 'z',
              mat=G.T(-0.33, 0.12, 1.13) @ Matrix.Rotation(math.radians(-10), 4, 'Y'))
    # gear case under the bed and belt shroud to the motor
    G.box('GearCase', (0.67, 0.36, 0.50), (0, 0.27, 0.61), 'Cast', 'z', bevel=0.03 if lod == 0 else 0, segs=2 if lod == 0 else 1,
          drop=((0, 0, -1),) if lod else ())
    if lod == 0:
        G.box('GearCover', (0.5, 0.02, 0.36), (0, 0.46, 0.62), 'Cast', 'x', bevel=0.01)
        for i, (x, z) in enumerate(((-0.22, 0.46), (0.22, 0.46), (-0.22, 0.78), (0.22, 0.78))):
            G.cyl(f'CaseBolt_{i}', 0.012, 0.012, 6, G.T(x, 0.475, z) @ G.RX90.inverted(), 'Iron', caps=(False, True))
    # motor on its own base, belt shroud linking pulleys
    G.box('MotorBase', (0.65, 0.43, 0.06), (0.93, -0.46, 0.37), 'Cast', 'x', bevel=0.008 if lod == 0 else 0)
    G.box('MotorPlinth', (0.6, 0.38, 0.34), (0.93, -0.46, 0.17), 'Granite', 'x', drop=((0, 0, -1),))
    G.cyl('Motor', 0.15, 0.40, (20, 10)[lod], G.T(0.93, -0.42, 0.55) @ G.RX90, 'Paint', caps=(True, True))
    if lod == 0:
        for k in range(6):
            G.cyl(f'MotorFin_{k}', 0.158, 0.012, 20, G.T(0.93, -0.58 + k * 0.064, 0.55) @ G.RX90, 'Paint')
        G.box('TermBox', (0.12, 0.09, 0.08), (0.93, -0.40, 0.72), 'Paint', 'x', bevel=0.01)
        G.tube('MotorFeed', [(0.93, -0.40, 0.76), (0.93, -0.40, 0.8), (1.1, -0.45, 0.8), (1.3, -0.5, 0.5), (1.38, -0.52, 0.02)],
               0.014, 6, radius=0.06, fsegs=3, finish='Rubber')
    # shroud: rounded slab in XZ from arbor to motor pulley at y -0.62
    p0, p1 = Vector((0.0, 0.96)), Vector((0.93, 0.55))
    d = p1 - p0
    ang = math.atan2(d.y, d.x)
    G.box('BeltShroud', (d.length + 0.22, 0.10, 0.22), (0, 0, 0), 'Oxide', 'x',
          mat=G.T((p0.x + p1.x) / 2, -0.62, (p0.y + p1.y) / 2) @ Matrix.Rotation(-ang, 4, 'Y'),
          bevel=0.06 if lod == 0 else 0.0, segs=3 if lod == 0 else 1, sel='y')
    G.cyl('MotorShaft', 0.025, 0.08, 8, G.T(0.93, -0.60, 0.55) @ G.RX90, 'Iron')
    # packed sawdust under the blade and along the feed
    heap('Sawdust_0', 0.0, -0.05, 0.42, 0.34, 0.16 if lod == 0 else 0.12, lod, r)
    if lod == 0:
        heap('Sawdust_1', 0.55, 0.12, 0.25, 0.2, 0.07, lod, r)
        heap('Sawdust_2', -0.6, -0.15, 0.3, 0.22, 0.05, lod, r)
