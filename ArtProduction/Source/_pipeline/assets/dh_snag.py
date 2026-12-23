# DH_SNAG | Snag flooded dead spruce (NEW, rigid bark only, future palette). Target 2.3 x 8.5 x 2.1 (Unity).
# Peeled silver trunk with bark remnants, lightning split from the top, snapped crown ribs (dead branch whorls).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import nature_common as N
import tree_common as T
import veg_common as V

ASSET_ID = 'DH_SNAG'
NAME = 'Snag'
NODE_NAMES = ['SnagTier0', 'SnagTier1', 'SnagTier2']
SEED = 487
TEX_SIZE = 2048
FIT_MAX = 0.15
PIVOT = 'free'
PIVOT_NOTE = 'Root contact centre at the origin on Y=0 (footprint = trunk base, not canopy bounds, so leaning variants stay planted).'
SLOTS = ['Bark', 'Heartwood']
FINISH_TO_SLOT = {'Bark': 'Bark', 'Peeled': 'Heartwood', 'Heartwood': 'Heartwood', 'Split': 'Heartwood'}
CAPS = {'LOD0': 1350, 'LOD1': 390, 'LOD2': 94}
SPEC_DIMS_UNITY = [2.3, 8.5, 2.1]
ORIGINAL_GLB = None
OVERLAY_BOX = (2.3, 2.1, 8.5)
COLLIDERS = []
ANCHORS = {'Root': ((0, 0, 0), 'root')}
NOTES = ['Rigid: vertex colour white RGB, alpha 0. Branch stubs kept above 2.2 m so paths stay clear.']
INTEGRATION = ['Future palette entry; rigid bark shader; three aligned tiers.']
VARIANT_NOTES = {'V01': ['Peeled trunk, lightning split from the top.'], 'V02': ['Snapped at 6 m with a hanging top section.'],
                 'V03': ['Leaning 8 deg, most bark remaining, fewer ribs.']}
VAR = 'V01'
DIM_WITHIN = False


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v != 'V01'


def materials():
    return {'Bark': DM.wood('SRC_Bark', '#4a3e34', '#221a14', '#5a5650', 30.0, rough=(0.8, 0.95), weather_amt=0.4),
            'Peeled': DM.wood('SRC_Peeled', '#a8a49a', '#6a645a', '#b8b4aa', 14.0, rough=(0.6, 0.85), weather_amt=0.8),
            'Heartwood': DM.wood('SRC_Heartwood', '#c3a070', '#8a6844', '#9a9284', 18.0, weather_amt=0.3),
            'Split': DM.wood('SRC_Split', '#3a3028', '#1a1410', '#4a4440', 18.0, weather_amt=0.2)}


def build(lod):
    r = random.Random(89 + int(VAR[1:]))
    ts = {0: 10, 1: 6, 2: 4}[lod]
    lean = Vector((0.14, 0.03, 1.0)) if VAR == 'V03' else Vector((0.02, 0.01, 1.0))
    H = 8.4 if VAR != 'V02' else 6.0
    pts = T.bent_path((0, 0, 0), lean, H, {0: 6, 1: 4, 2: 2}[lod], wobble=0.03 if lod == 0 else 0, r=r)
    fin = 'Bark' if VAR == 'V03' else 'Peeled'
    T.limb('Trunk', pts, 0.24, 0.05 if VAR != 'V02' else 0.12, ts, fin)
    if lod == 0 and VAR != 'V03':
        # bark remnants low on the trunk
        T.limb('BarkSleeve', [Vector((0, 0, 0.0)), pts[0].lerp(pts[1], 0.9)], 0.245, 0.215, ts, 'Bark')
    if VAR == 'V01' and lod < 2:
        # lightning split: dark groove strip spiralling down from the top
        for k in range(5 if lod == 0 else 2):
            t = 1.0 - k * 0.09
            p = pts[0].lerp(pts[-1], t)
            rad = 0.24 + (0.05 - 0.24) * t
            G.box(f'Split_{k}', (0.03, 0.02, 0.9), (0, 0, 0), 'Split', 'z',
                  mat=G.T(p.x + rad * math.cos(k * 0.4), p.y + rad * math.sin(k * 0.4), p.z) @ Matrix.Rotation(k * 0.4, 4, 'Z'))
    if VAR == 'V02' and lod < 2:
        top = pts[-1]
        N.branch('HangingTop', [top + Vector((0.05, 0, 0)), top + Vector((0.8, 0.2, -1.6)), top + Vector((1.0, 0.25, -3.4))],
                 0.11, 0.05, ts, 'Peeled', torn=7 if lod == 0 else None)
        if lod == 0:
            G.lathe('SnapEnd', [(0.12, 0.0), (0.08, 0.15), (0.03, 0.05), (0.0, 0.18)], ts, Matrix.Translation(top), 'Heartwood')
    # snapped crown ribs: whorls of short dead branches above 2.2 m
    nw = {0: 7, 1: 4, 2: 2}[lod] - (2 if VAR == 'V03' else 0)
    per = {0: 4, 1: 3, 2: 3}[lod]
    for w in range(nw):
        t = 0.3 + 0.65 * w / max(1, nw - 1)
        if pts[0].lerp(pts[-1], t).z < 2.2:
            continue
        p = pts[0].lerp(pts[-1], t)
        for j in range(per):
            a = 2 * math.pi * j / per + w * 0.7
            L = ((1.0 - t) * r.uniform(0.6, 1.1) + 0.2) * (1.45 if VAR == 'V01' else 1.0)     # V01 fills the 2.3 m spread
            d = Vector((math.cos(a), math.sin(a), r.uniform(-0.35, -0.1))).normalized()
            if lod == 2:
                G.box(f'Rib_{w}{j}', (L, 0.04, 0.04), (0, 0, 0), 'Peeled', 'x',
                      mat=Matrix.Translation(p + d * L / 2) @ Vector((1, 0, 0)).rotation_difference(d).to_matrix().to_4x4(),
                      drop=((1, 0, 0), (-1, 0, 0)))
            else:
                N.branch(f'Rib_{w}{j}', [p, p + d * L], 0.035, 0.012, 4 if lod == 0 else 3, 'Peeled',
                         torn=w * 10 + j if lod == 0 and r.random() < 0.5 else None)


def post_bake(PP, G_, objs, game, tex):
    for o in objs.values():
        V.set_wind_colors(o, lambda co, mn: 0.0)
