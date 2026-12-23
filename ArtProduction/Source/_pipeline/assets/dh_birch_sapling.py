# DH_BIRCH_SAPLING | BirchSapling juvenile birch (NEW, future palette). Target 1.8 x 4.1 x 1.7 (Unity). Copper young
# stems with white patches, sparse arching sprays of leaf cards. Node names BirchSaplingTier0/1/2.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import veg_common as V
import tree_common as T

ASSET_ID = 'DH_BIRCH_SAPLING'
NAME = 'BirchSapling'
NODE_NAMES = ['BirchSaplingTier0', 'BirchSaplingTier1', 'BirchSaplingTier2']
SEED = 479
TEX_SIZE = 1024
FIT_MAX = 0.2
DIM_WITHIN = False
PIVOT = 'free'
PIVOT_NOTE = 'Root contact centre at the origin on Y=0 (footprint = trunk base, not canopy bounds, so leaning variants stay planted).'
SLOTS = ['BirchBark', 'Leaves']
FINISH_TO_SLOT = {'Bark': 'BirchBark', 'White': 'BirchBark', 'Card': 'Leaves'}
UV_EXCLUDE = ('Card',)
CAPS = {'LOD0': 980, 'LOD1': 290, 'LOD2': 96}
SPEC_DIMS_UNITY = [1.8, 4.1, 1.7]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.8, 1.7, 4.1)
COLLIDERS = []
ANCHORS = {'Root': ((0, 0, 0), 'root')}
NOTES = ['Copper-brown young bark with white patches low on the stem; sparse arching sprays on cutout cards.']
INTEGRATION = ['Future palette entry (beneath main canopy); Moving Needles shader binding required.']
VARIANT_NOTES = {'V01': ['Single whip with side sprays.'], 'V02': ['Two stems from one root, one bent by snow.']}
VAR = 'V01'


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v != 'V01'


def materials():
    return {'Bark': T.birch_bark('SRC_YoungBark', young=True), 'White': T.birch_bark('SRC_White'),
            'Card': DM.leafmat('SRC_Card', '#8B9A46', '#6a7a34')}


def build(lod):
    r = random.Random(83 + int(VAR[1:]))
    ts = {0: 6, 1: 4, 2: 3}[lod]
    stems = [(Vector((0.02, 0.0, 1.0)), 4.0)] if VAR == 'V01' else [(Vector((0.04, 0.03, 1.0)), 3.9), (Vector((-0.12, 0.06, 1.0)), 3.2)]
    k = 0
    for si, (d, h) in enumerate(stems):
        pts = T.bent_path((0.03 * si, 0.0, 0.0), d, h, {0: 5, 1: 3, 2: 2}[lod], droop=0.12 if si == 1 else 0.02, r=r)
        T.limb(f'Stem_{si}', pts, 0.035, 0.008, ts, 'Bark')
        if lod == 0:
            T.limb(f'StemWhite_{si}', [pts[0] + Vector((0, 0, 0.3)), pts[0] + d.normalized() * 1.0], 0.0365, 0.03, ts, 'White')
        ns = {0: 14, 1: 6, 2: 3}[lod] // len(stems) + 1
        for j in range(ns):
            t = 0.35 + 0.6 * j / max(1, ns - 1)
            i = min(len(pts) - 2, int(t * (len(pts) - 1)))
            p = pts[i].lerp(pts[i + 1], t * (len(pts) - 1) - i)
            a = r.uniform(0, 2 * math.pi)
            sd = (Vector((math.cos(a), math.sin(a), 0.5))).normalized()
            L = (1.0 - 0.5 * t) * 0.75
            sp = T.bent_path(p, sd, L, 2, droop=0.6, r=r)
            if lod < 2:
                T.limb(f'Spray_{k}', sp, 0.012, 0.004, 3, 'Bark')
            nc = {0: 7, 1: 4, 2: 2}[lod]
            for c in range(nc):
                q = sp[0].lerp(sp[-1], 0.35 + 0.65 * c / max(1, nc - 1))
                ca = r.uniform(0, 2 * math.pi)
                cd = (Vector((math.cos(ca), math.sin(ca), -0.4)) + sd * 0.4).normalized()
                s = r.uniform(0.8, 1.0) * {0: 1.0, 1: 1.3, 2: 1.7}[lod]
                V.card(f'Card_{k}_{c}', q, cd, Vector((0, 0, 1)), 0.42 * s, 0.26 * s, r.randrange(4), 4, 'Card')
            k += 1


def post_bake(PP, G_, objs, game, tex):
    T.wire_cards(objs, game, tex, ASSET_ID, W=1024, H=512, leaf_rgb=((0.40, 0.46, 0.17), (0.55, 0.58, 0.24)), seed=9,
                 leaves_per=10)
