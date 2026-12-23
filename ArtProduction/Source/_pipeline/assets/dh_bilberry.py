# DH_BILBERRY | Bilberry noninteractive understory (NEW cover patch). Target 1.1 x 0.52 x 0.9 (Unity). Fine woody fans
# with paired small oval leaves, NO red fruit; lower and bluer-green than the harvestable BerryBush.
import math, random
from mathutils import Matrix, Vector
import dh_materials as DM
import dh_geo as G
import veg_common as V
import cover_build as CB
from cover_common import *

ASSET_ID = 'DH_BILBERRY'
NAME = 'Bilberry'
SEED = 419
PIVOT = 'footprint'
FINISH_TO_SLOT = {'Twig': 'Meadow', 'Leaf': 'Meadow'}
CAPS = {'LOD0': 270, 'LOD1': 100, 'LOD2': 32}
SPEC_DIMS_UNITY = [1.1, 0.52, 0.9]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.1, 0.9, 0.52)
COLLIDERS = []
ANCHORS = {}
NOTES = ['Distinct from BerryBush: knee-low, blue-green, no fruit.']
VARIANT_NOTES = {'V01': ['Even fan.'], 'V02': ['Lopsided fan grown toward light.'], 'V03': ['Autumn: half the leaves reddened-brown.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Twig': DM.wood('SRC_Twig', '#5a4a2e', '#3a2e1e', '#5a5248', 40.0, rough=(0.6, 0.85)),
            'Leaf': DM.leafmat('SRC_Leaf', '#2f5a3a' if VAR != 'V03' else '#6a3a24', '#4a6a3e' if VAR != 'V03' else '#5a5a2e')}


def build(lod):
    r = random.Random(23 + int(VAR[1:]))
    nt, nl = {0: (9, 4), 1: (5, 2), 2: (3, 1)}[lod]
    for k in range(nt):
        a = 2 * math.pi * k / nt + r.uniform(-0.3, 0.3)
        if VAR == 'V02':
            a = a * 0.6 - 0.3
        reach = r.uniform(0.25, 0.5)
        h = r.uniform(0.3, 0.5)
        pts = [Vector((0, 0, 0)), Vector((reach * 0.4 * math.cos(a), reach * 0.4 * math.sin(a), h * 0.6)),
               Vector((reach * math.cos(a), reach * math.sin(a), h))]
        G.tube(f'Twig_{k}', pts if lod < 2 else [pts[0], pts[2]], 0.004, 3, finish='Twig', caps=False)
        for j in range(nl):
            t = 0.35 + 0.65 * j / max(1, nl - 1)
            p = pts[1].lerp(pts[2], t) if t > 0.5 else pts[0].lerp(pts[1], t * 2)
            for s in (-1, 1):
                d = Vector((math.cos(a + s * 1.2), math.sin(a + s * 1.2), 0.25)).normalized()
                CB.diamond_leaf(f'Leaf_{k}_{j}{s}', p, d, 0.05 if lod == 0 else 0.08, 0.03 if lod == 0 else 0.05, 'Leaf')


def post_bake(PP, G_, objs, game, tex):
    cover_post_bake(objs, lambda co, mn: lerp3(SOIL, (0.06, 0.13, 0.08), max(0.0, min(1.0, co.z / 0.15))),
                    height_alpha(0.05, 0.5, 1.2))
