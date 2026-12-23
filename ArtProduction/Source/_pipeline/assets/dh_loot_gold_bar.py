# DH_LOOT_GOLD_BAR | Loot_GoldBar hoarded bullion. Collider max 0.38 x 0.22 x 0.28, centred pivot, resting on its
# broad face, flat top. Low trapezoid ingot with casting pits, assay punch, broken paper wrap. (Collider is a maximum.)
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_LOOT_GOLD_BAR'
NAME = 'Loot_GoldBar'
SEED = 617
TEX_SIZE = 1024
SLOTS = ['Mat_Loot_GoldBar', 'Mat_Loot_GoldBar_2']
FINISH_TO_SLOT = {'Gold': 'Mat_Loot_GoldBar', 'Punch': 'Mat_Loot_GoldBar', 'Paper': 'Mat_Loot_GoldBar_2', 'String': 'Mat_Loot_GoldBar_2'}
CAPS = {'LOD0': 750, 'LOD1': 210, 'LOD2': 44}
SPEC_DIMS_UNITY = [0.38, 0.22, 0.28]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.38, 0.28, 0.22)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.38, 0.22, 0.28], 'center': [0, 0, 0]}]
ANCHORS = {'Waist': ((0.0, 0.0, 0.0), 'grasp at waist (metadata)')}
NOTES = ['Two slots of the existing Mat_Loot_GoldBar binding kept (second holds the paper wrap).',
         'Ingot sized well inside the collider maximum (0.26 x 0.075 x 0.12) so it reads as bullion, not a brick.']


def materials():
    mat = DM._mat('SRC_Gold')
    b = DM.NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 60.0, 4.0, 0.7)
    pits = b.mr(b.noise(p, 90.0, 2.0, 0.5), 0.62, 0.72)
    cav = b.ao(0.01)
    col = b.mix(b.mr(cav, 0.95, 0.5), DM.srgb('#e0b04a'), DM.srgb('#8a6420'))
    col = b.mix(b.m('MULTIPLY', pits, 0.6), col, DM.srgb('#6a4a18'))
    r = b.m('ADD', 0.18, b.m('ADD', b.m('MULTIPLY', n1, 0.1), b.m('MULTIPLY', pits, 0.3)))
    DM.finish_out(b, col, r, 1.0, b.m('SUBTRACT', b.m('MULTIPLY', n1, 0.2), pits), 0.3, 0.0008)
    return {'Gold': mat, 'Punch': DM.brass('SRC_Punch'), 'Paper': DM.paper('SRC_Paper', '#c8b890', stripes=0.0),
            'String': DM.cloth('SRC_String', '#8a7a58', weave=500.0)}


def build(lod):
    r = random.Random(3)
    # trapezoid: bottom 0.26 x 0.12, top 0.22 x 0.09, height 0.075; centred
    h = 0.075
    bot = (0.13, 0.06)
    top = (0.11, 0.045)
    import bmesh
    bm = bmesh.new()
    B = [bm.verts.new((sx * bot[0], sy * bot[1], -h / 2)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    Tt = [bm.verts.new((sx * top[0], sy * top[1], h / 2)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    bm.faces.new(B[::-1])
    bm.faces.new(Tt)
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new([B[i], B[j], Tt[j], Tt[i]])
    if lod < 2:
        bm.normal_update()
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.008 if lod == 0 else 0.005, segments=2 if lod == 0 else 1, profile=0.5,
                        affect='EDGES', clamp_overlap=True)
    G._finalize('Ingot', bm, 'Gold', 'x')
    if lod == 0:
        # assay punch recess on the top, small stamped marks
        G.box('Punch', (0.05, 0.03, 0.002), (-0.04, 0.0, h / 2 + 0.0008), 'Punch', 'x', drop=((0, 0, -1),))
        for k in range(3):
            G.cyl(f'Mark_{k}', 0.006, 0.001, 6, G.T(0.03 + k * 0.018, 0.0, h / 2 + 0.0005), 'Punch', caps=(False, True))
    if lod < 2:
        # broken paper wrap around one end, tied with string
        nu = 6 if lod == 0 else 3
        bm2 = bmesh.new()
        ring = []
        for k in range(nu * 4):
            a = 2 * math.pi * k / (nu * 4)
            x = 0.07
            y = math.cos(a) * 0.066
            z = math.sin(a) * 0.044
            ring.append((y, z))
        A = [bm2.verts.new((0.04, y, z)) for y, z in ring]
        Bv = [bm2.verts.new((0.135, y * 1.02, z * 1.02)) for y, z in ring]
        n = len(ring)
        fs = []
        for k in range(n):
            if 3 <= k <= 6:
                continue          # torn gap
            fs.append(bm2.faces.new([A[k], A[(k + 1) % n], Bv[(k + 1) % n], Bv[k]]))
        dup = bmesh.ops.duplicate(bm2, geom=fs)
        for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
            f.normal_flip()
        o = G._finalize('Wrap', bm2, 'Paper', 'x')
        if lod == 0:
            pts = [(0.09, 0.068 * math.cos(2 * math.pi * k / 12), 0.046 * math.sin(2 * math.pi * k / 12)) for k in range(12)]
            G.tube('String', pts, 0.002, 3, closed=True, finish='String')
