# Shared ranger-cabin wall bay with a framed light (FrontBay 2.6 m / SideBay 5.6 m). Model frame Z up.
# Original layout: wall 0.28 deep, sills 0.407 deep at Z 1.298 / 2.402, glass 1.021 x 1.023 at Z 1.85.
# Exterior clapboard faces model +Y (Unity +Z, cabin exterior), interior boarding on -Y.
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K

SLOTS = ['Heartwood', 'Oak', 'Glazing']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Glass': 'Glazing', 'Iron': 'Oak'}
SHEETS = {'Glazing': 'GlazingAmber'}


def materials():
    m = K.wood_mats('Heartwood', 'Oak')
    m['Glass'] = DM.glass('SRC_Glass', '#5a3610', '#FF8A24')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def build_bay(lod, W, var):
    r = random.Random(77 if var == 'V01' else 78)
    hw = W / 2
    ox = 0.5975          # casing outer face; reveal liner beyond
    z0, z1 = 1.309, 2.391
    if lod == 2:
        G.box('Low', (W, 0.28, z0), (0, 0, z0 / 2), 'Heartwood', 'x', drop=((0, 0, -1),))
        G.box('Head', (W, 0.28, 3.4 - z1), (0, 0, (z1 + 3.4) / 2), 'Heartwood', 'x')
        for s in (-1, 1):
            G.box(f'Jamb_{s}', (hw - ox, 0.28, z1 - z0), (s * (ox + hw) / 2, 0, (z0 + z1) / 2), 'Heartwood', 'z',
                  drop=((0, 0, 1), (0, 0, -1)))
        G.box('Sill', (1.29, 0.407, 0.083), (0, 0, 1.298), 'Oak', 'x')
        G.box('Glass', (1.021, 0.008, 1.023), (0, 0, 1.85), 'Glass', 'x', drop=((0, -1, 0),))
        return
    # cores (0.22 deep) carrying exterior clapboard (+Y) and interior boards (-Y)
    G.box('CoreLow', (W, 0.20, z0), (0, 0, z0 / 2), 'Heartwood', 'x', drop=((0, 0, -1),))
    G.box('CoreHead', (W, 0.20, 3.4 - z1), (0, 0, (z1 + 3.4) / 2), 'Heartwood', 'x')
    for s in (-1, 1):
        G.box(f'CoreJamb_{s}', (hw - ox - 0.03, 0.20, z1 - z0), (s * (ox + 0.03 + hw) / 2, 0, (z0 + z1) / 2),
              'Heartwood', 'z', drop=((0, 0, 1), (0, 0, -1)))
    if lod == 0:
        K.lap_boards('ExtLow', -hw, hw, 0.0, z0 - 0.02, 0.10, 1, 'Heartwood', lod, board_h=0.2, rng=r, warp=0.003)
        K.lap_boards('ExtHead', -hw, hw, z1 + 0.04, 3.4, 0.10, 1, 'Heartwood', lod, board_h=0.2, rng=r, warp=0.003)
        for s in (-1, 1):
            a, b = sorted((s * (ox + 0.12), s * hw))
            K.lap_boards(f'ExtSide{s}', a, b, z0 - 0.02, z1 + 0.04, 0.10, 1, 'Heartwood', lod, board_h=0.2, rng=r,
                         warp=0.003, end_jitter=0.02 if (var == 'V02' and s > 0) else 0.0)
        # interior boarding (vertical) on -Y
        K.vertical_boards('Int', -hw, hw, 0.0, 3.4, -0.14, -0.10, 'Oak', lod, widths=(0.22, 0.3), rng=r,
                          drop=((0, 0, -1), (0, 1, 0))) if W < 3 else \
            [G.box(f'IntPanel_{k}', (W / 4 - 0.004, 0.02, 3.4), (-hw + W / 8 + k * W / 4, -0.11, 1.7), 'Oak', 'z',
                   drop=((0, 1, 0), (0, 0, -1))) for k in range(4)]
    else:
        G.box('ExtSkin', (W, 0.02, 3.4), (0, 0.11, 1.7), 'Heartwood', 'x', drop=((0, -1, 0), (0, 0, -1)))
    # deep reveal, broad sills, casings
    for s in (-1, 1):
        G.box(f'Reveal_{s}', (0.03, 0.28, z1 - z0), (s * (ox + 0.015), 0, (z0 + z1) / 2), 'Oak', 'z', drop=((0, 0, 1), (0, 0, -1)))
        G.box(f'Casing_{s}', (0.091, 0.364, 1.174), (s * 0.552, 0, 1.85), 'Oak', 'z',
              bevel=0.004 if lod == 0 else 0, sel='z')
    sill = [(-0.2035, 1.257), (-0.2035, 1.30), (0.17, 1.3395), (0.2035, 1.3395), (0.2035, 1.30), (0.18, 1.257)]
    if lod == 0:
        G.prism('SillLow', sill, 'x', -0.645, 0.645, 'Oak', 'x')
        if var == 'V02':
            G.box('SillPatch', (0.18, 0.12, 0.012), (0.42, 0.14, 1.345), 'Oak', 'x', drop=((0, 0, -1),))
    else:
        G.box('SillLow', (1.29, 0.407, 0.083), (0, 0, 1.298), 'Oak', 'x')
    G.box('HeadSill', (1.29, 0.407, 0.083), (0, 0, 2.402), 'Oak', 'x', bevel=0.005 if lod == 0 else 0, sel='x')
    if lod == 0:
        G.prism('DripCap', [(0.17, 2.4435), (0.2035, 2.4435), (0.2035, 2.47), (0.17, 2.49)], 'x', -0.66, 0.66, 'Oak', 'x')
    K.glazed_sash('Sash', 0.0, 1.85, 1.021, 1.023, -0.03, 0.06, 'Oak', 'Glass', lod, cols=3, rows=2, stile=0.03)
    if lod == 0:
        # pegs at corners of the casing (pinned frame)
        for s in (-1, 1):
            for z in (1.32, 2.38):
                G.cyl(f'Peg_{s}{z}', 0.01, 0.004, 6, G.T(s * 0.552, 0.184, z) @ G.RX90.inverted(), 'Oak', caps=(False, True),
                      grain='y')
