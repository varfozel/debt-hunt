# DH_BERRY_BUSH | BerryBush wild lingonberry (gameplay). Collider-fit limit 1.44 x 1.27 x 1.44 (art stays within).
# FoliageVisual = main FBX (canes + leaves, no fruit). BerriesVisual: one shared berry-cluster mesh as a unit adapter
# for the existing Berry_1..Berry_8 transforms (scale 0.14), exported separately so the harvest toggle stays independent.
import math, os, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import veg_common as V

ASSET_ID = 'DH_BERRY_BUSH'
NAME = 'FoliageVisual'
SEED = 281
TEX_SIZE = 1024
FIT = False
PIVOT = 'free'
PIVOT_NOTE = 'Origin at the stem base on the ground = existing BerryBush root origin (not bounds-centred).'
DIM_WITHIN = True
SLOTS = ['Bark', 'Leaves']
FINISH_TO_SLOT = {'Bark': 'Bark', 'Leaf': 'Leaves', 'LeafDry': 'Leaves', 'Berry': 'Leaves', 'Calyx': 'Leaves'}
CAPS = {'LOD0': 1900, 'LOD1': 650, 'LOD2': 130}
SPEC_DIMS_UNITY = [1.44, 1.27, 1.44]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.44, 1.44, 1.27)
COLLIDERS = [{'type': 'SphereCollider', 'center': [0, 0.55, 0], 'radius': 0.72}]
BERRIES = {'Berry_1': (0.55, 0.62, 0.25), 'Berry_2': (0.42, 0.82, -0.28), 'Berry_3': (-0.54, 0.6, 0.28),
           'Berry_4': (-0.46, 0.76, -0.34), 'Berry_5': (0.08, 0.96, 0.36), 'Berry_6': (-0.12, 1.08, -0.14),
           'Berry_7': (0.24, 0.5, 0.62), 'Berry_8': (-0.18, 0.52, -0.6)}       # Unity local positions (scale 0.14)
ANCHORS = {k: ((u[0], u[2], u[1]), 'existing fruit transform (kept), BerriesVisual child') for k, u in BERRIES.items()}
NOTES = ['Main FBX is the FoliageVisual mesh only (fruit never baked into foliage LODs).',
         'Exports/DH_BERRY_BUSH/*_BerryUnit.fbx is the fruit cluster divided by 0.14 for the retained Berry_n transforms; '
         'it shares the bush atlas (Leaves slot).',
         'Vertex colour: RGB white, A 0 at cane base and fruit rising to 1 at leaf tips (static wind data only).',
         'Harvested state = BerriesVisual disabled: foliage contains no red fruit.']
INTEGRATION = ['Replace FoliageVisual mesh; replace each Berry_n primitive mesh with the BerryUnit mesh (keep transforms).',
               'Keep foliage bindings / shader; verify vertex alpha usage.']
VARIANT_NOTES = {'V01': ['Bearing fruit (berry clusters exported separately).'],
                 'V02': ['Older growth: more dry leaves, one broken cane; same fruit seats.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Bark': DM.wood('SRC_Bark', '#6a4a36', '#2e1f16', '#5a5248', 40.0, rough=(0.7, 0.9), weather_amt=0.2),
            'Leaf': DM.leafmat('SRC_Leaf', '#3f5a24', '#5c6e2c'),
            'LeafDry': DM.leafmat('SRC_LeafDry', '#6a4a24', '#8a6a34', back='#4a3218'),
            'Berry': DM.berrymat('SRC_Berry'), 'Calyx': DM.leafmat('SRC_Calyx', '#4a3a20', '#5a4a2a')}


def berry_cluster(prefix, centre, lod, r, scale=1.0):
    c = Vector(centre)
    n = 5
    seg = 6
    for k in range(n):
        a = 2 * math.pi * k / n + r.uniform(-0.3, 0.3)
        rr = 0.018 * scale
        off = Vector((math.cos(a) * 0.028, math.sin(a) * 0.028, r.uniform(-0.02, 0.012))) * scale
        if k == 0:
            off = Vector((0, 0, 0.01 * scale))
        G.lathe(f'{prefix}B{k}', [(0.0, -rr), (rr * 0.7, -rr * 0.75), (rr, 0.0), (rr * 0.75, rr * 0.7), (rr * 0.3, rr * 0.95),
                                   (0.0, rr * 0.9)], seg, Matrix.Translation(c + off), 'Berry')
        if lod == 0:
            G.cyl(f'{prefix}C{k}', rr * 0.32, rr * 0.25, 5, Matrix.Translation(c + off + Vector((0, 0, rr * 0.95))), 'Calyx',
                  r2=rr * 0.12, caps=(False, True))
    G.tube(f'{prefix}Stem', [c + Vector((0, 0, 0.0)), c + Vector((0.005, 0, 0.05)) * scale, c + Vector((0.02, 0, 0.08)) * scale],
           0.0025 * scale, 4, finish='Bark')


def build(lod):
    r = random.Random(5 if VAR == 'V01' else 6)
    ncane = (10, 6, 0)[lod]
    nleaf = (29, 10, 0)[lod]     # 3 whorls per cane at LOD0 (4 overran the 1900 cap)
    if VAR == 'V02':
        nleaf = int(nleaf * 0.7)
    for c in range(ncane):
        a = 2 * math.pi * c / ncane + r.uniform(-0.25, 0.25)
        reach = r.uniform(0.40, 0.56)
        h = r.uniform(0.8, 1.1)
        broken = VAR == 'V02' and c == 2
        pts = []
        ns = (6, 3)[lod]
        for k in range(ns + 1):
            t = k / ns
            rad = reach * math.sin(t * math.pi * 0.55)
            z = h * math.sin(t * math.pi * 0.62) * (1 - 0.15 * t)
            if broken and t > 0.6:
                z -= (t - 0.6) * 0.9
            pts.append((math.cos(a) * rad + r.uniform(-0.02, 0.02) * t, math.sin(a) * rad + r.uniform(-0.02, 0.02) * t, z))
        G.tube(f'Cane_{c}', pts, 0.012 if lod == 0 else 0.015, 3, finish='Bark')
        # leaves along the outer half of the cane, in small whorls
        for j in range(nleaf // ncane + 1):
            t = 0.35 + 0.65 * r.random()
            i = min(ns - 1, int(t * ns))
            u = t * ns - i
            p = Vector(pts[i]).lerp(Vector(pts[i + 1]), u)
            tang = (Vector(pts[i + 1]) - Vector(pts[i])).normalized()
            for w in range(3 if lod == 0 else 2):
                ang = r.uniform(0, 2 * math.pi)
                out = Vector((math.cos(ang), math.sin(ang), r.uniform(-0.2, 0.5))).normalized()
                d = (out * 0.75 + tang * 0.45).normalized()
                L = r.uniform(0.07, 0.11) * (1.0 if lod == 0 else 1.6)
                fin = 'LeafDry' if r.random() < (0.08 if VAR == 'V01' else 0.3) else 'Leaf'
                V.leaf(f'Leaf_{c}_{j}_{w}', p, d, L, L * 0.45, fin, segs=1, curl=0.15)
    if lod == 2:
        for k in range(7):
            a = 2 * math.pi * k / 7
            rr = 0.35 + 0.2 * (k % 2)
            z = 0.45 + 0.4 * ((k * 37) % 5) / 5
            p = Vector((math.cos(a) * rr * 0.6, math.sin(a) * rr * 0.6, z))
            V.leaf(f'Clump_{k}', p, (math.cos(a), math.sin(a), 0.6), 0.5, 0.42, 'Leaf', segs=1, fold=0.1)
        G.tube('Trunk', [(0, 0, 0), (0, 0, 0.6)], 0.03, 3, finish='Bark')
    # fruit at the existing Berry_n seats (LOD0 only, removed from the foliage export in post_bake)
    if lod == 0:
        for k, (bx, by, bz) in BERRIES.items():
            berry_cluster(f'Fruit_{k}_', (bx, bz, by), 0, random.Random(hash(k) % 1000), scale=1.0)


def _is_fruit_poly(obj, p):
    return obj.data.vertices[p.vertices[0]].co.z > -1 and False


def post_bake(PP, G_, objs, game, tex):
    import bpy, bmesh
    # wind colours on all tiers
    for lod, o in objs.items():
        V.set_wind_colors(o, lambda co, mn: (0.0 if mn == 'Bark' and co.z < 0.25 else
                                             min(1.0, 0.3 * co.z + 1.1 * math.hypot(co.x, co.y)) if mn != 'Bark' else
                                             min(1.0, co.z * 0.5)))
    # split fruit (faces near Berry seats) out of LOD0 into a unit-adapter berry mesh
    o = objs[0]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.faces.ensure_lookup_table()
    seats = [Vector((b[0], b[2], b[1])) for b in BERRIES.values()]
    fruit = [f for f in bm.faces if min((f.calc_center_median() - s).length for s in seats) < 0.075]
    bm2 = bm.copy()
    bmesh.ops.delete(bm, geom=fruit, context='FACES')
    bm.to_mesh(o.data)
    bm.free()
    keep_idx = set()
    s1 = seats[0]
    bm2.faces.ensure_lookup_table()
    other = [f for f in bm2.faces if (f.calc_center_median() - s1).length >= 0.075]
    bmesh.ops.delete(bm2, geom=other, context='FACES')
    bmesh.ops.translate(bm2, verts=bm2.verts, vec=-s1)
    for v in bm2.verts:
        v.co /= 0.14
    me = bpy.data.meshes.new('BerryUnit')
    bm2.to_mesh(me)
    bm2.free()
    bo = bpy.data.objects.new('BerryUnit', me)
    bpy.context.scene.collection.objects.link(bo)
    for s in o.material_slots:
        me.materials.append(s.material)
    V.set_wind_colors(bo, lambda co, mn: 0.0)
    globals()['_BERRY_OBJ'] = bo


def extra_exports(PP, G_, src, game, edir, vid):
    bo = globals().get('_BERRY_OBJ')
    if not bo:
        return []
    p = os.path.join(edir, f'{vid}_BerryUnit.fbx')
    PP.export_fbx(bo, p, 'BerryUnit')
    return [p]
