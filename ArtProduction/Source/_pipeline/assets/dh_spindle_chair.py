# DH_SPINDLE_CHAIR | SpindleChair country kitchen chair. Unity 0.46 x 0.935 x 0.444. All feet on plane, back at +Y.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_SPINDLE_CHAIR'
NAME = 'SpindleChair'
SEED = 263
TEX_SIZE = 1024
SLOTS = ['Heartwood', 'Oak']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'OakSeat': 'Oak', 'Iron': 'Heartwood'}
CAPS = {'LOD0': 1350, 'LOD1': 420, 'LOD2': 82}
SPEC_DIMS_UNITY = [0.46, 0.935, 0.444]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/SpindleChair.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.46, 0.935, 0.444], 'center': [0, 0.4675, 0]}]
ANCHORS = {}
NOTES = ['Lathe-turned spindles and legs, dished seat hollow worn pale, splayed legs with stretchers.']
INTEGRATION = ['Swap SpindleChair render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: repaired side stretcher bound with wire, one spindle missing, darker seat wear.']}
VAR = 'V01'
FIT_MAX = 0.05  # leg splay leaves width ~4% short of the 0.46 collider; fit also recentres the pivot


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 14.0, weather_amt=0.1),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.1),
            'OakSeat': DM.wood('SRC_OakSeat', '#b89468', '#5e4532', '#8a8880', 11.0, rough=(0.4, 0.65), weather_amt=0.05),
            'Iron': DM.iron('SRC_Iron')}


def turned(name, p0, p1, radii, segs, fin):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    L = d.length
    m = Matrix.Translation(p0) @ Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    prof = [(0.0, 0.0)] + [(rr, t * L) for t, rr in radii] + [(0.0, L)]
    return G.lathe(name, prof, segs, m, fin)


LEG = [(0.0, 0.016), (0.3, 0.022), (0.55, 0.019), (0.62, 0.023), (0.7, 0.017), (1.0, 0.02)]
SPINDLE = [(0.0, 0.009), (0.15, 0.011), (0.5, 0.008), (0.85, 0.011), (1.0, 0.009)]
SP1 = [(0.0, 0.009), (0.5, 0.008), (1.0, 0.009)]


def build(lod):
    sg = (7, 5, 4)[lod]
    feet = [(-0.205, -0.20), (0.205, -0.20), (-0.195, 0.195), (0.195, 0.195)]
    tops = [(-0.17, -0.165), (0.17, -0.165), (-0.17, 0.165), (0.17, 0.165)]
    for i, ((fx, fy), (tx, ty)) in enumerate(zip(feet, tops)):
        if lod == 2:
            G.box(f'Leg_{i}', (0.04, 0.04, 0.423), ((fx + tx) / 2, (fy + ty) / 2, 0.2115), 'Heartwood', 'z',
                  drop=((0, 0, -1), (0, 0, 1)))
        else:
            turned(f'Leg_{i}', (fx, fy, 0.0), (tx, ty, 0.425), LEG if lod == 0 else LEG[::3], sg, 'Heartwood')
    # seat: dished slab (centre sinks 8 mm), rounded front
    if lod == 0:
        o = G.box('Seat', (0.44, 0.43, 0.044), (0, 0, 0.445), 'OakSeat', 'x', bevel=0.016, segs=3)
        for v in o.data.vertices:
            if v.co.z > 0.45:
                u, w = v.co.x / 0.22, (v.co.y + 0.02) / 0.2
                d = max(0.0, 1 - (u * u + w * w))
                v.co.z -= 0.008 * d
    else:
        G.box('Seat', (0.44, 0.43, 0.044), (0, 0, 0.445), 'OakSeat', 'x')
    # back posts, crest rail, spindles
    for s in (-1, 1):
        if lod == 2:
            G.box(f'BackPost_{s}', (0.04, 0.045, 0.47), (s * 0.184, 0.19, 0.70), 'Heartwood', 'z', drop=((0, 0, -1),))
        else:
            turned(f'BackPost_{s}', (s * 0.184, 0.175, 0.465), (s * 0.19, 0.205, 0.935), LEG if lod == 0 else LEG[::3], sg,
                   'Heartwood')
    G.box('Crest', (0.40, 0.04, 0.085), (0, 0.198, 0.86), 'Oak', 'x', bevel=0.01 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    if lod < 2:
        G.box('MidRail', (0.36, 0.034, 0.04), (0, 0.19, 0.62), 'Oak', 'x', bevel=0.006 if lod == 0 else 0)
        n = 5 if lod == 0 else 3
        for k in range(n):
            if VAR == 'V02' and k == 3 and lod == 0:
                continue
            x = -0.12 + k * (0.24 / (n - 1))
            turned(f'Spindle_{k}', (x, 0.18, 0.467), (x, 0.196, 0.818), SPINDLE if lod == 0 else SP1, (6, 4)[lod], 'Heartwood')
        # stretchers
        for s in (-1, 1):
            turned(f'SideStretch_{s}', (s * 0.19, -0.17, 0.2), (s * 0.185, 0.17, 0.2), SPINDLE if lod == 0 else SP1, (6, 4)[lod], 'Heartwood')
        turned('FrontStretch', (-0.19, -0.18, 0.23), (0.19, -0.18, 0.23), SPINDLE if lod == 0 else SP1, (6, 4)[lod], 'Heartwood')
        if VAR == 'V02' and lod == 0:
            # one continuous two-turn wrap (74 tris) keeps the repair inside the LOD0 cap
            pts = [(0.19 + 0.014 * math.cos(math.pi * j / 3), -0.02 + 0.03 * j / 12, 0.2 + 0.014 * math.sin(math.pi * j / 3))
                   for j in range(13)]
            G.tube('Wire', pts, 0.0018, 3, finish='Iron')
