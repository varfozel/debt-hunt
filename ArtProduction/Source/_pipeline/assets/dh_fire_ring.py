# DH_FIRE_RING | FireRing cold hunter fire pit. Unity 1.3268 x 0.4806 x 1.3051. Ring of heat-fractured stones,
# charred radial fuel, ash bed. V01 smouldering (small ember emission mask, no lights), V02 spent.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_FIRE_RING'
NAME = 'FireRing'
SEED = 239
TEX_SIZE = 1024
SLOTS = ['ShadowWood', 'Bark', 'Granite']
FINISH_TO_SLOT = {'Char': 'ShadowWood', 'Ember': 'ShadowWood', 'Bark': 'Bark', 'Wood': 'Bark', 'Granite': 'Granite',
                  'Ash': 'Granite'}
CAPS = {'LOD0': 1500, 'LOD1': 480, 'LOD2': 84}
SPEC_DIMS_UNITY = [1.326776, 0.480585, 1.305136]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/FireRing.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.32678, 0.48059, 1.30514], 'center': [0, 0.24029, 0]}]
ANCHORS = {'CoalBed': ((0, 0, 0.04), 'coal bed centre')}
NOTES = ['Ember glow is an emission mask inside the ShadowWood slot region (V01 only); no light objects.']
INTEGRATION = ['Swap FireRing render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V01': ['Smouldering: glowing seams in the charred ends.'], 'V02': ['Spent: cold grey ash, collapsed fuel, one stone tipped in.']}
VAR = 'V01'


def set_variant(v):
    global VAR, EMISSION, DIM_WITHIN
    VAR = v
    EMISSION = v == 'V01'
    DIM_WITHIN = v == 'V02'


EMISSION = True
DIM_WITHIN = False
FIT_MAX = 0.12


def materials():
    return {'Char': DM.wood('SRC_Char', '#2a2522', '#0e0c0b', '#3a3a38', 16.0, rough=(0.75, 0.95), weather_amt=0.2),
            'Ember': DM.emissive('SRC_Ember', '#FF6A1A') if VAR == 'V01' else
            DM.wood('SRC_Ember', '#3a3633', '#1a1716', '#4a4a48', 16.0, rough=(0.8, 0.95)),
            'Bark': DM.wood('SRC_Bark', '#4a3a2e', '#211a14', '#4e4a44', 30.0, rough=(0.8, 0.95), weather_amt=0.3),
            'Wood': DM.wood('SRC_Wood', '#9a7a58', '#5e4532', '#8a8880', 11.0, weather_amt=0.3),
            'Granite': DM.stone('SRC_Granite', base='#7a776e', soot=0.0),
            'Ash': DM.stone('SRC_Ash', base='#8e8a84', rough=(0.85, 0.98))}


def rock(name, c, size, r, lod, fin='Granite'):
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2 if lod == 0 else 1, radius=1.0)
    for v in bm.verts:
        n = v.co.normalized()
        k = 1.0 + 0.18 * math.sin(n.x * 5 + c[0] * 9) * math.cos(n.y * 4 + c[1] * 7) + r.uniform(-0.06, 0.06)
        v.co = Vector((n.x * size[0], n.y * size[1], n.z * size[2])) * k
        if v.co.z < -size[2] * 0.35:
            v.co.z = -size[2] * 0.35
    # crack: flatten one side slightly (heat fracture facet)
    ax = r.choice((0, 1))
    for v in bm.verts:
        if v.co[ax] > size[ax] * 0.6:
            v.co[ax] = size[ax] * 0.6
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((c[0], c[1], c[2] + size[2] * 0.35)))
    return G._finalize(name, bm, fin, 'x')


def build(lod):
    r = random.Random(5 if VAR == 'V01' else 6)
    n = 11 if lod < 2 else 6
    R = 0.55
    for k in range(n):
        a = 2 * math.pi * k / n + r.uniform(-0.08, 0.08)
        if lod == 2:
            G.box(f'Stone_{k}', (0.26, 0.2, 0.2), (0, 0, 0), 'Granite', 'x',
                  mat=G.T(R * math.cos(a), R * math.sin(a), 0.1) @ Matrix.Rotation(a, 4, 'Z'), drop=((0, 0, -1),))
            continue
        sx, sy, sz = r.uniform(0.11, 0.15), r.uniform(0.09, 0.12), r.uniform(0.08, 0.12)
        rr = R + r.uniform(-0.03, 0.03)
        if VAR == 'V02' and k == 3:
            rr = R - 0.18
            sz *= 0.8
        o = rock(f'Stone_{k}', (0, 0, 0), (sx, sy, sz), r, lod)
        o.data.transform(G.T(rr * math.cos(a), rr * math.sin(a), 0) @ Matrix.Rotation(a, 4, 'Z'))
    G.cyl('AshBed', 0.46, 0.03, (20, 10, 6)[lod], G.T(0, 0, 0.012), 'Ash', r2=0.40, caps=(False, True))
    # radial fuel: charred sticks leaning toward the centre (teepee remnants)
    ns = 7 if lod == 0 else 4 if lod == 1 else 0
    for k in range(ns):
        a = 2 * math.pi * k / max(1, ns) + r.uniform(-0.2, 0.2)
        ln = r.uniform(0.45, 0.6)
        rad = r.uniform(0.025, 0.04)
        tilt = math.radians((50 if k == 0 else r.uniform(32, 46)) if VAR == 'V01' else r.uniform(3, 8))
        base = Vector((0.5 * math.cos(a), 0.5 * math.sin(a), rad + 0.02))
        d = Vector((-math.cos(a), -math.sin(a), 0)).normalized()
        d = (d * math.cos(tilt) + Vector((0, 0, math.sin(tilt)))).normalized()
        p1 = base + d * ln
        if lod == 0:
            mid = base + d * (ln * 0.55)
            G.tube(f'Stick_{k}', [base, mid], rad, 7, finish='Bark', caps=True)
            G.tube(f'StickChar_{k}', [mid, p1], rad * 0.85, 7, finish='Char', caps=False)
            G.lathe(f'StickEnd_{k}', [(rad * 0.85, 0.0), (rad * 0.5, rad * 0.6), (0.0, rad * 0.8)], 7,
                    Matrix.Translation(p1) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4(),
                    'Ember' if VAR == 'V01' else 'Char')
        else:
            G.tube(f'Stick_{k}', [base, p1], rad, 4, finish='Char', caps=True)
    if lod == 0:
        # coals in the bed
        for k in range(6):
            a, d = r.uniform(0, 2 * math.pi), r.uniform(0, 0.28)
            o = rock(f'Coal_{k}', (d * math.cos(a), d * math.sin(a), 0.02), (0.04, 0.03, 0.025), r, 1,
                     fin='Ember' if (VAR == 'V01' and k % 2 == 0) else 'Char')
