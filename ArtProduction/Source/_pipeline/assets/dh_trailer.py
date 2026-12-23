# DH_TRAILER | Trailer forestry utility trailer (NEW). Target 3.85 x 1.72 x 2.12 (Unity), long axis X aligned with
# KitTruck, width under 2.24. Single axle on leaf springs, steel box body with drop tailgate (rear, +X), A-frame
# drawbar with tow ring (-X), sagging canvas cover on hoops, prop stand.
import math, random
import bmesh
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_TRAILER'
NAME = 'Trailer'
SEED = 577
TEX_SIZE = 2048
FIT_MAX = 0.1
SLOTS = ['Oxide', 'Canvas', 'Rubber']
FINISH_TO_SLOT = {'Paint': 'Oxide', 'Oxide': 'Oxide', 'Iron': 'Oxide', 'Chassis': 'Oxide', 'Canvas': 'Canvas', 'Rope': 'Canvas',
                  'Rubber': 'Rubber', 'Lamp': 'Rubber'}
CAPS = {'LOD0': 6200, 'LOD1': 1850, 'LOD2': 295}
SPEC_DIMS_UNITY = [3.85, 1.72, 2.12]
ORIGINAL_GLB = None
OVERLAY_BOX = (3.85, 2.12, 1.72)
COLLIDERS = []
WR = 0.36
ANCHORS = {'TowRing': ((-1.9, 0.0, 0.48), 'tow ring'), 'Hub_L': ((0.35, -0.92, WR), 'hub (wheel about Z)'),
           'Hub_R': ((0.35, 0.92, WR), 'hub (wheel about Z)'), 'Tailgate': ((1.9, 0.0, 0.6), 'parked: tailgate about Z at bottom edge')}
NOTES = ['Body sits at the KitTruck bed height family; canvas sags between three hoops.']
INTEGRATION = ['New placement by the integrator (Storage yard), aligned with KitTruck X.']


def materials():
    return {'Paint': DM.paint('SRC_Paint', '#4a5a44', chip_to='#824D36', chip_amt=2.0, rough=(0.55, 0.8), dirt='#3a3428'),
            'Oxide': DM.paint('SRC_Oxide', '#7a3a24', chip_amt=1.6), 'Iron': DM.iron('SRC_Iron'),
            'Chassis': DM.paint('SRC_Chassis', '#1e2120', chip_to='#824D36', chip_amt=1.4),
            'Canvas': DM.cloth('SRC_Canvas', '#5e5a3e', weave=240.0, rough=(0.55, 0.85), wear=0.6),
            'Rope': DM.cloth('SRC_Rope', '#8a7a58', weave=200.0), 'Rubber': DM.rubber('SRC_Rubber'), 'Lamp': DM.glass('SRC_Lamp', '#5a1a14')}


def wheel(tag, x, s, lod):
    seg = (24, 12, 8)[lod]
    m = G.T(x, s * 0.92, WR) @ G.RX90 @ (Matrix() if s < 0 else Matrix.Rotation(math.pi, 4, 'X'))
    G.lathe(f'Tyre_{tag}', [(0.2, -0.11), (0.3, -0.11), (0.345, -0.1), (0.36, -0.07), (0.36, 0.07), (0.345, 0.1), (0.3, 0.11),
                            (0.2, 0.11)] if lod < 2 else [(0.2, -0.11), (0.36, -0.11), (0.36, 0.11), (0.2, 0.11)], seg, m, 'Rubber')
    if lod < 2:
        G.lathe(f'Rim_{tag}', [(0.0, 0.05), (0.08, 0.06), (0.2, 0.06), (0.21, 0.1), (0.2, 0.11), (0.0, 0.11)][::-1], seg, m, 'Chassis')
    if lod == 0:
        for k in range(5):
            a = 2 * math.pi * k / 5
            G.cyl(f'Lug_{tag}{k}', 0.01, 0.018, 6, m @ G.T(0.07 * math.cos(a), 0.07 * math.sin(a), 0.115), 'Iron', caps=(False, True))


def build(lod):
    seg = (16, 8, 6)[lod]
    x0, x1 = -0.9, 1.92
    hw = 0.8
    zf = 0.62
    # chassis + drawbar
    for s in (-1, 1):
        G.box(f'Rail_{s}', (x1 - x0, 0.08, 0.12), ((x0 + x1) / 2, s * 0.55, zf - 0.08), 'Chassis', 'x')
        if lod < 2:
            G.box(f'Draw_{s}', (1.08, 0.07, 0.08), (0, 0, 0), 'Chassis', 'x',
                  mat=G.T(-1.38, s * 0.28, zf - 0.1) @ Matrix.Rotation(math.atan2(0.5, 1.0) * s, 4, 'Z'))
    if lod == 2:
        G.box('Draw', (1.0, 0.1, 0.08), (-1.4, 0, zf - 0.1), 'Chassis', 'x')
    G.cyl('Axle', 0.04, 1.75, 8, G.T(0.35, 0, WR) @ G.RX90, 'Chassis', caps=(False, False))
    for s in (-1, 1):
        wheel(f'{s}', 0.35, s, lod)
        if lod < 2:
            n = 3 if lod == 0 else 1
            for k in range(n):
                L = 0.9 - k * 0.18
                pts = [(0.35 + (j / 6 * 2 - 1) * L / 2, s * 0.55, zf - 0.16 - 0.06 * (1 - ((j / 6 * 2 - 1)) ** 2) - k * 0.016)
                       for j in range(7)]
                G.prism(f'Leaf_{s}{k}', [(p[0], p[2]) for p in pts] + [(p[0], p[2] - 0.014) for p in pts[::-1]], 'y',
                        s * 0.55 - 0.03, s * 0.55 + 0.03, 'Chassis', 'x')
        # mudguards
        if lod < 2:
            n = 10 if lod == 0 else 5
            outer = [(0.35 + 0.44 * math.cos(math.radians(15 + 150 * k / n)), WR + 0.44 * math.sin(math.radians(15 + 150 * k / n)))
                     for k in range(n + 1)]
            inner = [(0.35 + 0.41 * math.cos(math.radians(15 + 150 * k / n)), WR + 0.41 * math.sin(math.radians(15 + 150 * k / n)))
                     for k in range(n + 1)]
            G.prism(f'Guard_{s}', outer + inner[::-1], 'y', s * 0.92 - 0.14, s * 0.92 + 0.14, 'Paint', 'x')
    # body: floor, sides, front board, tailgate
    G.box('Floor', (x1 - x0, 2 * hw, 0.05), ((x0 + x1) / 2, 0, zf + 0.025), 'Paint', 'x')
    for s in (-1, 1):
        G.box(f'Side_{s}', (x1 - x0, 0.04, 0.45), ((x0 + x1) / 2, s * (hw - 0.02), zf + 0.27), 'Paint', 'x',
              bevel=0.006 if lod == 0 else 0, sel='x')
        if lod == 0:
            for k in range(5):
                G.box(f'SideRib_{s}{k}', (0.04, 0.02, 0.45), (x0 + 0.3 + k * 0.6, s * (hw + 0.01), zf + 0.27), 'Paint', 'z')
            G.box(f'TopRail_{s}', (x1 - x0, 0.06, 0.04), ((x0 + x1) / 2, s * hw, zf + 0.51), 'Chassis', 'x', bevel=0.008)
    G.box('FrontBoard', (0.04, 2 * hw, 0.45), (x0 + 0.02, 0, zf + 0.27), 'Paint', 'y')
    G.box('Tailgate', (0.05, 2 * hw - 0.06, 0.42), (x1 - 0.025, 0, zf + 0.26), 'Paint', 'y', bevel=0.006 if lod == 0 else 0)
    if lod == 0:
        for s in (-1, 1):
            G.box(f'TailLatch_{s}', (0.03, 0.06, 0.04), (x1 + 0.005, s * 0.7, zf + 0.4), 'Iron', 'y', bevel=0.004)
            G.box(f'TailLamp_{s}', (0.02, 0.12, 0.06), (x1 + 0.0, s * 0.62, zf - 0.05), 'Lamp', 'y', bevel=0.008)
        G.tube('TowRing', [(-1.9 + 0.05 * math.cos(a), 0.0, 0.48 + 0.05 * math.sin(a)) for a in [2 * math.pi * k / 10 for k in range(10)]],
               0.012, 6, closed=True, finish='Iron')
        G.box('Coupling', (0.16, 0.08, 0.08), (-1.82, 0, 0.5), 'Iron', 'x', bevel=0.01)
        G.box('PropStand', (0.05, 0.05, 0.42), (-1.55, 0, 0.23), 'Iron', 'z', drop=((0, 0, -1),))
        G.box('PropFoot', (0.14, 0.14, 0.02), (-1.55, 0, 0.01), 'Iron', 'x')
    # hoops + sagging canvas cover
    hoops = (-0.75, 0.5, 1.75)
    for k, x in enumerate(hoops if lod < 2 else ()):
        pts = [(x, -hw, zf + 0.5), (x, -hw + 0.05, zf + 0.9), (x, -0.4, zf + 1.08), (x, 0.4, zf + 1.08), (x, hw - 0.05, zf + 0.9),
               (x, hw, zf + 0.5)]
        G.tube(f'Hoop_{k}', pts, 0.015, (6, 4)[lod], radius=0.12 if lod == 0 else 0.0, fsegs=3, finish='Chassis')
    nu, nv = {0: (14, 10), 1: (6, 5), 2: (3, 3)}[lod]
    bm = bmesh.new()
    grid = []
    for i in range(nu + 1):
        row = []
        for j in range(nv + 1):
            u, v = i / nu, j / nv
            x = x0 + 0.02 + (x1 - x0 - 0.04) * u
            a = math.pi * v
            y = -hw * math.cos(a) * 1.01
            z = zf + 0.52 + 0.58 * math.sin(a) ** 0.6
            # sag between hoops
            dmin = min(abs(x - hx) for hx in hoops)
            z -= 0.07 * min(1.0, dmin / 0.6) * math.sin(a)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    fs = []
    for i in range(nu):
        for j in range(nv):
            fs.append(bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]][::-1]))
    dup = bmesh.ops.duplicate(bm, geom=fs)
    for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
        f.normal_flip()
    G._finalize('Canvas', bm, 'Canvas', 'x')
    if lod == 0:
        for k in range(6):
            x = x0 + 0.2 + k * 0.5
            for s in (-1, 1):
                G.tube(f'Tie_{k}{s}', [(x, s * (hw + 0.012), zf + 0.53), (x, s * (hw + 0.02), zf + 0.45)], 0.004, 3, finish='Rope')
