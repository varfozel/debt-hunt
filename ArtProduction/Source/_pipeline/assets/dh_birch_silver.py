# DH_BIRCH_SILVER | BirchSilver (NEW tree, future palette). Target 4.7 x 14.8 x 4.5 (Unity). Pale slender forked trunk
# with dark horizontal scars, open olive crown of leaf cards (UV0 v=0 at attachment, 1 at tip; v^2 drives bend).
# Submesh order bark then cards; tiers share origin; node names BirchSilverTier0/1/2.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import veg_common as V
import tree_common as T

ASSET_ID = 'DH_BIRCH_SILVER'
NAME = 'BirchSilver'
NODE_NAMES = ['BirchSilverTier0', 'BirchSilverTier1', 'BirchSilverTier2']
SEED = 467
TEX_SIZE = 2048
FIT_MAX = 0.15
DIM_WITHIN = False
PIVOT = 'free'
PIVOT_NOTE = 'Root contact centre at the origin on Y=0 (footprint = trunk base, not canopy bounds, so leaning variants stay planted).'
SLOTS = ['BirchBark', 'Leaves']
FINISH_TO_SLOT = {'Bark': 'BirchBark', 'Card': 'Leaves'}
UV_EXCLUDE = ('Card',)
CAPS = {'LOD0': 2600, 'LOD1': 640, 'LOD2': 280}
SPEC_DIMS_UNITY = [4.7, 14.8, 4.5]
ORIGINAL_GLB = None
OVERLAY_BOX = (4.7, 4.5, 14.8)
COLLIDERS = []
ANCHORS = {'Root': ((0, 0, 0), 'root'), 'BranchCollar': ((0, 0, 3.4), 'main fork collar')}
NOTES = ['Cards use a generated cutout atlas (Textures/DH_BIRCH_SILVER/*_Cards_*, alpha cutoff .46, colour dilated under alpha).',
         'Vertex colour white RGBA (not a wind mask). Bark UV0 is a unique bake kept separate from card UVs.']
INTEGRATION = ['Future palette entry for WorldVegetation (bark slot first, cards second); needs Moving Needles shader binding.']
VARIANT_NOTES = {'V01': ['Forked twin leader, open crown.'], 'V02': ['Single leaning trunk, crown pushed to one side.'],
                 'V03': ['Mature: thicker trunk, broken upper leader, denser lower crown.']}
VAR = 'V01'


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v != 'V01'      # V02/V03 vary the silhouette within the envelope


def materials():
    return {'Bark': T.birch_bark(), 'Card': DM.leafmat('SRC_Card', '#8B9A46', '#6a7a34')}


def build(lod):
    r = random.Random(71 + int(VAR[1:]))
    ts = {0: 10, 1: 6, 2: 4}[lod]
    npt = {0: 7, 1: 4, 2: 3}[lod]
    lean = {'V01': Vector((0.03, 0.0, 1.0)), 'V02': Vector((0.16, 0.05, 1.0)), 'V03': Vector((0.02, -0.03, 1.0))}[VAR]
    r0 = 0.17 if VAR != 'V03' else 0.23
    leaders = []
    if VAR == 'V01':
        base = T.bent_path((0, 0, 0), lean, 3.4, max(2, npt // 2), r=r)
        T.limb('Trunk', base, r0, r0 * 0.8, ts, 'Bark')
        for s, d in ((-1, Vector((-0.09, 0.05, 1.0))), (1, Vector((0.10, -0.04, 1.0)))):
            pts = T.bent_path(base[-1], d, 11.0 if s < 0 else 10.2, npt, droop=0.05, wobble=0.08 if lod == 0 else 0, r=r)
            T.limb(f'Leader_{s}', pts, r0 * 0.6, 0.025, ts, 'Bark')
            leaders.append(pts)
    else:
        h = 14.2 if VAR == 'V02' else 12.0
        pts = T.bent_path((0, 0, 0), lean, h, npt + 1, wobble=0.06 if lod == 0 else 0, r=r)
        T.limb('Trunk', pts, r0, 0.03 if VAR == 'V02' else 0.06, ts, 'Bark')
        leaders.append(pts)
    # branches with leaf cards
    nb = {0: 32, 1: 12, 2: 6}[lod]
    cards_per = {0: 11, 1: 8, 2: 9}[lod]
    bs = {0: 5, 1: 4, 2: 3}[lod]
    side_bias = Vector((1.0, 0.3, 0.0)) if VAR == 'V02' else Vector((0, 0, 0))
    k = 0
    for li, L in enumerate(leaders):
        n_here = nb // len(leaders)
        for j in range(n_here):
            t = 0.35 + 0.6 * j / max(1, n_here - 1)
            if VAR == 'V03' and t > 0.85:
                continue
            i = min(len(L) - 2, int(t * (len(L) - 1)))
            u = t * (len(L) - 1) - i
            p = L[i].lerp(L[i + 1], u)
            a = r.uniform(0, 2 * math.pi)
            out = Vector((math.cos(a), math.sin(a), 0)) + side_bias * 0.6
            out.normalize()
            blen = (1.0 - 0.6 * t) * r.uniform(1.4, 2.1) * (1.15 if VAR == 'V03' else 1.0)
            d = (out + Vector((0, 0, r.uniform(0.25, 0.7)))).normalized()
            bp = T.bent_path(p, d, blen, 3, droop=0.25, r=r)
            if lod < 2:
                T.limb(f'Branch_{k}', bp, 0.035 * (1.2 - t), 0.008, bs, 'Bark')
            # cards along the branch, hanging sprays
            for c in range(cards_per):
                tc = 0.3 + 0.7 * c / max(1, cards_per - 1)
                q = bp[0].lerp(bp[-1], tc) if len(bp) == 2 else (bp[0].lerp(bp[1], tc * 2) if tc < 0.5 else bp[1].lerp(bp[2], tc * 2 - 1))
                ca = r.uniform(0, 2 * math.pi)
                cd = (Vector((math.cos(ca), math.sin(ca), 0)) * 0.6 + d * 0.5 + Vector((0, 0, -0.55))).normalized()
                size = r.uniform(0.75, 1.05) * {0: 1.0, 1: 1.35, 2: 1.8}[lod]
                V.card(f'Card_{k}_{c}', q, cd, Vector((0, 0, 1)), 0.9 * size, 0.55 * size, r.randrange(4), 4, 'Card')
            k += 1
    if lod == 0:
        # root flare
        for j in range(5):
            a = 2 * math.pi * j / 5
            T.limb(f'Flare_{j}', [Vector((0.08 * math.cos(a), 0.08 * math.sin(a), 0.4)),
                                  Vector((0.35 * math.cos(a), 0.35 * math.sin(a), 0.02))], 0.08, 0.03, 5, 'Bark')


def post_bake(PP, G_, objs, game, tex):
    T.wire_cards(objs, game, tex, ASSET_ID, leaf_rgb=((0.38, 0.44, 0.16), (0.52, 0.56, 0.22)), seed=5)
