# DH_TARP_STACK | TarpStack waterproofed stores (NEW). Target 1.17 x 0.89 x 0.87 (Unity), fits a Pallet. Roped canvas
# over compressed bundles with sagging hollows, rope crossings and tie-downs, fraying corner. V02 half uncovered.
import math, random
import bmesh
from mathutils import Matrix, Vector, noise
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_TARP_STACK'
NAME = 'TarpStack'
SEED = 571
TEX_SIZE = 2048
FIT_MAX = 0.12
SLOTS = ['Canvas', 'Leather']
FINISH_TO_SLOT = {'Canvas': 'Canvas', 'Bundle': 'Canvas', 'Rope': 'Leather', 'Leather': 'Leather', 'Iron': 'Leather'}
CAPS = {'LOD0': 1400, 'LOD1': 440, 'LOD2': 80}
SPEC_DIMS_UNITY = [1.17, 0.89, 0.87]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.17, 0.87, 0.89)
COLLIDERS = []
ANCHORS = {f'TieDown_{i}': ((sx * 0.56, sy * 0.41, 0.06), 'tie-down') for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)])}
NOTES = ['Sits on a Pallet footprint; does not cover any searchable crate.']
INTEGRATION = ['New placement by the integrator (Storage: on a Pallet).']
VARIANT_NOTES = {'V01': ['Fully covered and roped.'], 'V02': ['Tarp pulled back at one end exposing sacks.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Canvas': DM.cloth('SRC_Canvas', '#5a5a3e', weave=240.0, rough=(0.55, 0.85), wear=0.6),
            'Bundle': DM.cloth('SRC_Sack', '#9a8a64', weave=120.0, rough=(0.8, 0.95)),
            'Rope': DM.cloth('SRC_Rope', '#8a7a58', weave=200.0), 'Leather': DM.cloth('SRC_Strap', '#4a2c1c', weave=40.0),
            'Iron': DM.iron('SRC_Iron')}


def draped_box(name, hx, hy, h, nu, nv, fin, cut=None):
    """Heightfield-like drape over a rounded box (top + 4 skirts), sagging between bundles."""
    bm = bmesh.new()
    grid = []
    for i in range(nu + 1):
        row = []
        for j in range(nv + 1):
            u, v = i / nu * 2 - 1, j / nv * 2 - 1
            # map square param to the box top + skirts
            ex = max(abs(u), abs(v))
            k = min(1.0, ex)
            x = u * hx * (1.0 + 0.04 * (k > 0.8))
            y = v * hy * (1.0 + 0.04 * (k > 0.8))
            top = h - 0.03 * math.cos(u * math.pi * 2) * math.cos(v * math.pi * 1.5) + 0.015 * noise.noise(Vector((u * 3, v * 3, 1.0)))
            z = top if ex < 0.82 else top * max(0.0, 1 - (ex - 0.82) / 0.18 * 1.0) * 0.98 + 0.02
            if ex >= 0.82:
                z = max(0.02, h * (1 - (ex - 0.82) / 0.18)) if ex < 1.0 else 0.02
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for i in range(nu):
        for j in range(nv):
            if cut and cut(i / nu, j / nv):
                continue
            bm.faces.new([grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]])
    dup = bmesh.ops.duplicate(bm, geom=list(bm.faces))
    for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
        f.normal_flip()
    bm.normal_update()
    for g in dup['geom']:
        if isinstance(g, bmesh.types.BMVert):
            g.co.z -= 0.004
    return G._finalize(name, bm, fin, 'x')


def build(lod):
    r = random.Random(23)
    hx, hy, h = 0.585, 0.445, 0.86
    # bundles underneath (visible where tarp is cut away in V02 and as bulges)
    if lod == 0 or (lod == 1 and VAR == 'V02'):
        for k, (x, y, z) in enumerate(((-0.3, -0.2, 0.0), (0.3, -0.2, 0.0), (-0.3, 0.2, 0.0), (0.3, 0.2, 0.0), (0.0, 0.0, 0.42))):
            if lod == 1 and x < 0.1:
                continue
            G.box(f'Bundle_{k}', (0.52, 0.4, 0.4), (x, y, z + 0.2), 'Bundle', 'x', bevel=0.06 if lod == 0 else 0.0, segs=1)
    nu, nv = {0: (14, 10), 1: (6, 5), 2: (4, 3)}[lod]
    cut = (lambda u, v: u > 0.72) if VAR == 'V02' else None
    draped_box('Tarp', hx, hy, h, nu, nv, 'Canvas', cut)
    if lod < 2:
        # rope crossings over the top and down the sides to tie-downs
        for k, x in enumerate((-0.28, 0.28)):
            if VAR == 'V02' and k == 1:
                continue
            G.tube(f'RopeY_{k}', [(x, -hy - 0.01, 0.06), (x, -hy - 0.02, h - 0.05), (x, -hy + 0.1, h + 0.01), (x, hy - 0.1, h + 0.01),
                                  (x, hy + 0.02, h - 0.05), (x, hy + 0.01, 0.06)], 0.009, (5, 3)[lod], radius=0.06 if lod == 0 else 0.0, fsegs=2,
                   finish='Rope')
        G.tube('RopeX', [(-hx - 0.01, 0.0, 0.06), (-hx - 0.02, 0.0, h - 0.05), (-hx + 0.1, 0.0, h + 0.012), (hx - 0.1, 0.0, h + 0.012),
                         (hx + 0.02, 0.0, h - 0.05), (hx + 0.01, 0.0, 0.06)], 0.009, (5, 3)[lod], radius=0.06 if lod == 0 else 0.0, fsegs=2, finish='Rope')
    if lod == 0:
        for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
            G.cyl(f'Grommet_{i}', 0.012, 0.006, 8, G.T(sx * (hx + 0.012), sy * (hy - 0.06), 0.08) @ G.RY90, 'Iron')
        # frayed corner threads
        for k in range(4):
            G.tube(f'Fray_{k}', [(hx - 0.02, -hy + 0.01 * k, 0.02), (hx + 0.02, -hy - 0.02 + 0.01 * k, 0.004)], 0.002, 3, finish='Canvas')
