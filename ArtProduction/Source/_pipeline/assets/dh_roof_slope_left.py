# DH_ROOF_SLOPE_LEFT | RoofSlope_Left cabin roof slope. Source box 4.89 x 0.22 x 6.9 (Unity), centred, unrotated
# (the existing +-24 deg Transform rotation stays on the node). Eave/drip line at local -X, ridge at +X.
import random, math
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K
from base_common import *

ASSET_ID = 'DH_ROOF_SLOPE_LEFT'
NAME = 'RoofSlope_Left'
SEED = 137
SPLASH = False
SLOTS = ['Oak', 'Oxide']
FINISH_TO_SLOT = {'Oak': 'Oak', 'OakMoss': 'Oak', 'Heartwood': 'Oak', 'Oxide': 'Oxide'}
CAPS = {'LOD0': 2200, 'LOD1': 630, 'LOD2': 110}
SPEC_DIMS_UNITY = [4.89, 0.22, 6.9]
OVERLAY_BOX = (4.89, 6.9, 0.22)
COLLIDERS = []
ANCHORS = {'Eave': ((-2.445, 0, 0), 'drip line (assumed local -X)'), 'Ridge': ((2.445, 0, 0), 'ridge edge')}
NOTES = ['Layered shakes (10 courses, staggered widths), chipped drip line, sparse moss (Oak sheet moss band), tin drip edge (Oxide).',
         'Rafters and sheathing boards on the underside for the room view; everything inside the 0.22 box.']
INTEGRATION = INTEGRATION + ['Codex: confirm eave side (-X local assumed) against the +-24 deg node rotation.']


def materials():
    m = K.wood_mats('Oak', 'Heartwood', moss=True)
    m['Oxide'] = DM.paint('SRC_Oxide', '#6f4a3a', chip_to='#4f585a', chip_amt=1.2)
    return m


def build(lod):
    r = random.Random(10)
    hx, hy, hz = 2.445, 3.45, 0.11
    if lod == 2:
        G.box('Slope', (4.89, 6.9, 0.22), (0, 0, 0), 'Oak', 'x')
        return
    nraf = 9
    for j in range(nraf):
        y = -hy + 0.04 + j * (2 * hy - 0.08) / (nraf - 1)
        G.box(f'Rafter_{j}', (4.89, 0.07, 0.11), (0, y, -0.055), 'Heartwood', 'x', bevel=0.006 if lod == 0 else 0, sel='x',
              drop=((0, 0, 1),))
    if lod == 0:
        nb = 18
        for k in range(nb):
            x0 = -hx + k * 4.89 / nb
            G.box(f'Sheath_{k}', (4.89 / nb - 0.004, 6.9, 0.03), (x0 + 4.89 / nb / 2, 0, 0.015), 'Oak', 'y',
                  drop=((0, 0, 1),))
    else:
        G.box('Sheath', (4.89, 6.9, 0.03), (0, 0, 0.015), 'Oak', 'y')
    rows = 10
    pitch = 4.80 / rows
    for k in range(rows):
        xc = -hx + 0.30 + k * pitch       # row k=0 at the eave
        if lod == 1:
            G.box(f'Row_{k}', (0.62, 6.9, 0.035), (0, 0, 0), 'Oak', 'x',
                  mat=G.T(xc, 0, 0.069) @ Matrix.Rotation(math.radians(4), 4, 'Y'), drop=((0, 0, -1),))
            continue
        y = -hy
        j = 0
        while y < hy - 1e-4:
            w = min(r.uniform(0.32, 0.62), hy - y)
            if hy - (y + w) < 0.15:
                w = hy - y
            t = r.uniform(0.026, 0.036)
            ln = 0.62 + (r.uniform(-0.06, 0.0) if k == 0 else 0.0)
            fin = 'OakMoss' if (r.random() < 0.10 and 2 <= k <= 8) else 'Oak'
            m = G.T(xc + (0.62 - ln) / 2, y + w / 2, 0.03 + t / 2 + 0.0216) @ Matrix.Rotation(math.radians(4), 4, 'Y')
            G.box(f'Shake_{k}_{j}', (ln, w - 0.005, t), (0, 0, 0), fin, 'x', mat=m, drop=((0, 0, -1),))
            y += w
            j += 1
    # tin drip edge at the eave
    G.prism('DripEdge', [(-hx, 0.01), (-hx, 0.07), (-hx + 0.004, 0.07), (-hx + 0.004, 0.014), (-hx + 0.10, 0.03),
                         (-hx + 0.10, 0.034)][::-1] if False else
            [(-hx, 0.0), (-hx + 0.004, 0.0), (-hx + 0.004, 0.04), (-hx + 0.09, 0.046), (-hx + 0.09, 0.05), (-hx, 0.044)],
            'y', -hy, hy, 'Oxide', 'y', caps=(lod == 0, lod == 0))
