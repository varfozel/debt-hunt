# DH_LOOT_COPPER_COIL | Loot_CopperCoil recovered relay conductor. Envelope 0.32 x 0.22 x 0.32, centred pivot.
# Thick concentric windings (coil axis Unity Y, visible hollow centre), cut tail, cloth ties, verdigris in creases.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_LOOT_COPPER_COIL'
NAME = 'Loot_CopperCoil'
SEED = 613
TEX_SIZE = 1024
SLOTS = ['Mat_Loot_CopperCoil']
FINISH_TO_SLOT = {'Copper': 'Mat_Loot_CopperCoil', 'Cloth': 'Mat_Loot_CopperCoil', 'Cut': 'Mat_Loot_CopperCoil'}
CAPS = {'LOD0': 1750, 'LOD1': 480, 'LOD2': 82}
SPEC_DIMS_UNITY = [0.32, 0.22, 0.32]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.32, 0.32, 0.22)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.32, 0.22, 0.32], 'center': [0, 0, 0]}]
ANCHORS = {'InnerRim': ((0.08, 0.0, 0.0), 'inner rim (metadata grip)')}
NOTES = ['Copper rendered as a metallic finish with verdigris (low metallic) in the creases, single existing material.']


def materials():
    mat = DM._mat('SRC_Copper')
    b = DM.NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 30.0, 4.0, 0.6)
    cav = b.ao(0.02)
    verd = b.mr(b.m('ADD', b.mr(cav, 0.95, 0.4), b.mr(b.noise(p, 8.0, 3.0, 0.5), 0.5, 0.75)), 0.6, 1.2)
    col = b.mix(b.m('MULTIPLY', n1, 0.3), DM.srgb('#b8643a'), DM.srgb('#8a4428'))
    col = b.mix(verd, col, DM.srgb('#4a8a72'))
    metal = b.mr(verd, 0.2, 0.8, 1.0, 0.0)
    r = b.m('ADD', b.mr(verd, 0.0, 1.0, 0.3, 0.75), b.m('MULTIPLY', n1, 0.08))
    DM.finish_out(b, col, r, metal, n1, 0.2, 0.001)
    return {'Copper': mat, 'Cloth': DM.cloth('SRC_Cloth', '#8a7a58', weave=300.0, wear=0.6),
            'Cut': DM.brass('SRC_Cut')}


def build(lod):
    turns = {0: 4, 1: 3, 2: 2}[lod]
    seg = {0: 14, 1: 9, 2: 8}[lod]
    wr = {0: 0.016, 1: 0.02, 2: 0.03}[lod]
    rin, rout = 0.085, 0.15
    if lod == 2:
        G.lathe('Coil', [(rin, -0.1), (rout, -0.1), (rout, 0.1), (rin, 0.1), (rin, -0.1)], 8, Matrix(), 'Copper')
        return
    # stacked layers of windings (torus-like rings) forming a thick donut with hollow centre
    layers = {0: 3, 1: 2, 2: 1}[lod]
    for L in range(layers):
        z = -0.1 + 0.025 + L * (0.15 / max(1, layers - 1))
        for t in range(turns):
            rr = rin + (rout - rin) * (t + 0.5) / turns
            pts = [(rr * math.cos(2 * math.pi * k / seg), rr * math.sin(2 * math.pi * k / seg), z + 0.004 * math.sin(k + t))
                   for k in range(seg)]
            G.tube(f'Turn_{L}_{t}', pts, wr, {0: 4, 1: 3, 2: 3}[lod], closed=True, finish='Copper')
    if lod < 2:
        # cloth ties binding the bundle (4 around the ring)
        for k in range(4 if lod == 0 else 2):
            a = 2 * math.pi * k / 4 + 0.3
            c = Vector(((rin + rout) / 2 * math.cos(a), (rin + rout) / 2 * math.sin(a), -0.015))
            pts = []
            nt = 10 if lod == 0 else 8
            for j in range(nt):
                b = 2 * math.pi * j / nt
                rad = Vector((math.cos(a), math.sin(a), 0))
                pts.append(c + rad * (0.045 * math.cos(b)) + Vector((0, 0, 0.1 * math.sin(b))))
            G.tube(f'Tie_{k}', pts, 0.006, 3, closed=True, finish='Cloth')
        # cut tail sticking out
        G.tube('Tail', [(rout, 0.0, 0.05), (rout + 0.01, -0.04, 0.07), (rout + 0.005, -0.1, 0.1)], 0.012, 6, finish='Copper', caps=False)
        G.cyl('TailCut', 0.0115, 0.003, 6, Matrix.Translation(Vector((rout + 0.005, -0.1, 0.1))) @ Vector((0, 0, 1)).rotation_difference(
            Vector((-0.005, -0.06, 0.03)).normalized()).to_matrix().to_4x4(), 'Cut')
