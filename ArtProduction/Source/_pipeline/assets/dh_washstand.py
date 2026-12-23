# DH_WASHSTAND | Washstand workers wash corner (NEW). Target 0.84 x 0.94 x 0.51 (Unity). Scrubbed pine stand with an
# enamel basin set into the top, splash back with towel rail, draped linen cloth, soap dish, jug on the lower shelf.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_WASHSTAND'
NAME = 'Washstand'
SEED = 521
TEX_SIZE = 1024
FIT_MAX = 0.1
SLOTS = ['Oak', 'Enamel', 'Linen']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Pine': 'Oak', 'Enamel': 'Enamel', 'Iron': 'Enamel', 'Linen': 'Linen', 'Soap': 'Linen'}
CAPS = {'LOD0': 1750, 'LOD1': 540, 'LOD2': 86}
SPEC_DIMS_UNITY = [0.84, 0.94, 0.51]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.84, 0.51, 0.94)
COLLIDERS = []
ANCHORS = {'BasinRim': ((0.0, -0.02, 0.8), 'basin rim')}
NOTES = ['Scrubbed pale pine top, chipped enamel basin, draped linen with soft folds.']
INTEGRATION = ['New placement by the integrator (Settlement spare wall segment).']


def materials():
    return {'Pine': DM.wood('SRC_Pine', '#c8a878', '#8a6a44', '#a89a84', 14.0, rough=(0.55, 0.78), weather_amt=0.05),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.1),
            'Enamel': DM.paint('SRC_Enamel', '#dcd8c8', chip_to='#1e2224', chip_amt=1.6, rough=(0.25, 0.45)),
            'Iron': DM.iron('SRC_Iron'), 'Linen': DM.cloth('SRC_Linen', '#d0c8b0', weave=600.0, wear=0.4),
            'Soap': DM.fungus('SRC_Soap', '#c8b890', '#b8a070', rough=(0.4, 0.6))}


def build(lod):
    s = (24, 12, 8)[lod]
    top = 0.78
    for sx in (-1, 1):
        for sy in (-1, 1):
            G.box(f'Leg_{sx}{sy}', (0.045, 0.045, top - 0.03), (sx * 0.38, sy * 0.21, (top - 0.03) / 2), 'Oak', 'z',
                  bevel=0.005 if lod == 0 else 0, sel='z', drop=((0, 0, -1),) if lod < 2 else ((0, 0, -1), (0, 0, 1)))
    # top with basin cut (ring) and lower shelf
    if lod < 2:
        G.lathe('TopRing', [(0.16, top - 0.03), (0.42, top - 0.03), (0.42, top), (0.16, top)], 4, G.T(0, 0, 0) @
                Matrix.Rotation(math.pi / 4, 4, 'Z') @ Matrix.Diagonal((1.414, 0.85 * 1.414, 1, 1)) if False else Matrix(), 'Pine') \
            if False else G.box('Top', (0.84, 0.5, 0.03), (0, 0, top - 0.015), 'Pine', 'x', bevel=0.006 if lod == 0 else 0, segs=1)
    else:
        G.box('Top', (0.84, 0.5, 0.03), (0, 0, top - 0.015), 'Pine', 'x')
    G.box('Shelf', (0.78, 0.44, 0.02), (0, 0, 0.18), 'Pine', 'x', bevel=0.004 if lod == 0 else 0)
    G.box('SplashBack', (0.84, 0.02, 0.16), (0, 0.245, top + 0.08), 'Pine', 'x', bevel=0.005 if lod == 0 else 0)
    # basin (sits slightly into the top), jug
    G.lathe('Basin', [(0.0, top - 0.01), (0.1, top - 0.01), (0.15, top + 0.04), (0.18, top + 0.075), (0.188, top + 0.08),
                      (0.175, top + 0.078), (0.14, top + 0.04), (0.09, top + 0.005), (0.0, top + 0.004)] if lod < 2 else
            [(0.0, top), (0.18, top + 0.08), (0.0, top + 0.01)], s, G.T(0, -0.02, 0), 'Enamel')
    if lod < 2:
        G.lathe('Jug', [(0.0, 0.19), (0.07, 0.19), (0.085, 0.25), (0.07, 0.36), (0.06, 0.4), (0.075, 0.43), (0.06, 0.43),
                        (0.0, 0.42)], (14, 8)[lod], G.T(-0.2, -0.02, 0), 'Enamel')
    if lod == 0:
        G.tube('JugHandle', [(-0.13, -0.02, 0.4), (-0.1, -0.02, 0.37), (-0.1, -0.02, 0.27), (-0.125, -0.02, 0.24)], 0.008, 6,
               radius=0.015, fsegs=2, finish='Enamel')
        G.lathe('SoapDish', [(0.0, top), (0.05, top), (0.055, top + 0.012), (0.0, top + 0.006)], 10, G.T(0.3, 0.12, 0), 'Enamel')
        G.box('Soap', (0.06, 0.04, 0.02), (0.3, 0.12, top + 0.018), 'Soap', 'x', bevel=0.006, segs=2)
        # towel rail on the side + draped cloth
        for sy in (-1, 1):
            G.box(f'RailArm_{sy}', (0.06, 0.015, 0.015), (0.45, sy * 0.15, top - 0.08), 'Oak', 'x')
        G.cyl('TowelRail', 0.01, 0.34, 8, G.T(0.475, 0, top - 0.08) @ G.RX90, 'Oak')
    if lod < 2:
        import bmesh
        bm = bmesh.new()
        nu, nv = (6, 8) if lod == 0 else (3, 3)
        grid = []
        for i in range(nu + 1):
            row = []
            for j in range(nv + 1):
                u, v = i / nu, j / nv
                y = -0.13 + 0.26 * u
                # over the rail: v 0..0.5 on the inner side, 0.5..1 hanging outside
                if v < 0.5:
                    x = 0.475 - 0.012 - (0.5 - v) * 0.02
                    z = top - 0.08 - (0.5 - v) * 2 * 0.32 + 0.01 * math.sin(u * 9)
                else:
                    x = 0.475 + 0.012 + (v - 0.5) * 0.02
                    z = top - 0.08 - (v - 0.5) * 2 * 0.4 + 0.012 * math.sin(u * 7 + 1)
                row.append(bm.verts.new((x + 0.008 * math.sin(u * 12 + v * 5), y, z)))
            grid.append(row)
        faces = []
        for i in range(nu):
            for j in range(nv):
                faces.append(bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]))
        dup = bmesh.ops.duplicate(bm, geom=faces)
        for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
            f.normal_flip()
        G._finalize('Towel', bm, 'Linen', 'x')
