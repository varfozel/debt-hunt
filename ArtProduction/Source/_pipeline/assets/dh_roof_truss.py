# DH_ROOF_TRUSS | RoofTruss hand-cut cabin frame. Unity 6.78 x 1.6039 x 0.166. Span 6.78, feet on Y 0 (Base Y 3.14).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_ROOF_TRUSS'
NAME = 'RoofTruss'
SEED = 227
MODE = 'trim'
SLOTS = ['Heartwood', 'Oak', 'Iron']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 730, 'LOD1': 270, 'LOD2': 66}
SPEC_DIMS_UNITY = [6.78, 1.603888, 0.166]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/RoofTruss.glb'
COLLIDERS = [{'type': 'MeshCollider', 'note': 'existing MeshCollider mesh kept'}]
ANCHORS = {'Heel_L': ((-3.39, 0, 0), 'heel joint'), 'Heel_R': ((3.39, 0, 0), 'heel joint'), 'Apex': ((0, 0, 1.6039), 'apex')}
NOTES = ['King post with shallow scarf in the tie beam, pegged braces, iron bands at king post foot and heels.']
INTEGRATION = ['Swap RoofTruss render mesh only; MeshCollider asset untouched. Feet at local Y 3.14 in Base unchanged.']


def materials():
    m = K.wood_mats('Heartwood', 'Oak')
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def member(name, p0, p1, w, d, fin, lod, bev=True):
    p0, p1 = Vector(p0), Vector(p1)
    v = p1 - p0
    ang = math.atan2(v.z, v.x)
    m = G.T(*((p0 + p1) / 2)) @ Matrix.Rotation(-ang, 4, 'Y')
    return G.box(name, (v.length, d, w), (0, 0, 0), fin, 'x', mat=m, bevel=0.007 if (lod == 0 and bev) else 0, sel='x')


def build(lod):
    # tie beam in two scarfed halves
    if lod == 0:
        zb, zt = 0.0, 0.187
        G.prism('TieL', [(-3.39, zb), (0.12, zb), (0.04, zt * 0.45), (0.04, zt * 0.55), (-0.04, zt), (-3.39, zt)], 'y',
                -0.0745, 0.0745, 'Heartwood', 'x')
        G.prism('TieR', [(0.12, zb), (3.39, zb), (3.39, zt), (-0.04, zt), (0.04, zt * 0.55), (0.04, zt * 0.45)], 'y',
                -0.0745, 0.0745, 'Heartwood', 'x')
    else:
        G.box('Tie', (6.78, 0.149, 0.187), (0, 0, 0.0935), 'Heartwood', 'x')
    G.box('KingPost', (0.119, 0.139, 1.38), (0, 0, 0.877), 'Oak', 'z', bevel=0.006 if lod == 0 else 0, sel='z')
    # principal rafters: from heels to apex (top at 1.6039)
    t = math.radians(22)
    for s in (-1, 1):
        hx = s * 3.30
        member(f'Rafter_{s}', (hx, 0, 0.16), (s * 0.03, 0, 1.6039 - 0.152 / 2 / math.cos(t)), 0.152, 0.134, 'Heartwood', lod)
        if lod < 2:
            member(f'Brace_{s}', (s * 0.06, 0, 0.30), (s * 1.30, 0, 0.92), 0.109, 0.115, 'Oak', lod)
    if lod == 0:
        for s in (-1, 1):
            # pegs and heel bands
            for (x, z) in ((s * 0.04, 0.46), (s * 1.22, 0.92), (s * 3.10, 0.2)):
                for sy in (-1, 1):
                    G.cyl(f'Peg_{s}{x:.2f}{sy}', 0.014, 0.004, 6, G.T(x, sy * 0.081, z) @ (G.RX90 if sy < 0 else G.RX90.inverted()),
                          'Oak', caps=(False, True), grain='y')
            hx = s * 3.15
            band = [(hx - 0.06, -0.005), (hx + 0.06, -0.005), (hx + 0.06, 0.25), (hx - 0.06, 0.25)]
            G.box(f'HeelBand_{s}', (0.06, 0.166, 0.32), (hx, 0, 0.17), 'Iron', 'z', drop=((0, 0, 1), (0, 0, -1)))
            G.cyl(f'Pin_{s}', 0.039, 0.166, 8, G.T(s * 1.291, 0, 0.102) @ G.RX90, 'Iron')
        G.box('KingBand', (0.135, 0.166, 0.07), (0, 0, 0.23), 'Iron', 'x', drop=((0, 0, 1), (0, 0, -1)))
        G.box('ApexBand', (0.2, 0.162, 0.06), (0, 0, 1.47), 'Iron', 'x', drop=((0, 0, 1), (0, 0, -1)))
