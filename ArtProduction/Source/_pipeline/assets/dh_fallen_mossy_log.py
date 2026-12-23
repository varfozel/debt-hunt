# DH_FALLEN_MOSSY_LOG | FallenMossyLog old windthrow (legacy). 1.006 x 0.733 x 3.5 (Unity), trunk along Unity Z
# (model Y). Split hollow log with a raised root tear at one end, moss blanket on top, damp shelf fungi.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import nature_common as N
from legacy_common import *

ASSET_ID = 'DH_FALLEN_MOSSY_LOG'
NAME = 'FallenMossyLog'
SEED = 733
TEX_SIZE = 2048
SLOTS = ['Bark', 'Moss']
FINISH_TO_SLOT = {'Bark': 'Bark', 'Heartwood': 'Bark', 'Rot': 'Bark', 'Fungus': 'Bark', 'BarkMoss': 'Moss', 'Moss': 'Moss'}
CAPS = {'LOD0': 3600, 'LOD1': 1120, 'LOD2': 190}
SPEC_DIMS_UNITY = [1.00601, 0.73315, 3.5]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.00601, 3.5, 0.73315)
COLLIDERS = []
ANCHORS = {'GroundTangent': ((0, 0, 0), 'ground tangent line')}
NOTES = ['Slots follow the OBJ groups Bark / Moss; hollow end shows rotted heartwood.']


def materials():
    m = N.bark_mats()
    m['Moss'] = DM.leafmat('SRC_Moss', '#4a6a24', '#6a7a34', rough=(0.7, 0.95))
    m['Fungus'] = DM.fungus('SRC_Fungus', '#8a6a44', '#c8b890', rough=(0.6, 0.85))
    return m


def build(lod):
    r = random.Random(7)
    seg = {0: 16, 1: 10, 2: 6}[lod]
    R = 0.3
    pts = [(0, -1.55, R), (0.03, -0.5, R - 0.01), (0.02, 0.6, R - 0.02), (0, 1.5, R - 0.04)]
    N.branch('Trunk', pts if lod < 2 else [pts[0], pts[-1]], R, R * 0.85, seg, 'BarkMoss')
    if lod < 2:
        # hollow broken end at +Y (rot inside) and split along the top
        G.lathe('Hollow', [(R * 0.85, 0.0), (R * 0.6, -0.04), (R * 0.55, -0.3), (0.0, -0.32)], seg,
                G.T(0, 1.5, R - 0.04) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Rot')
        G.box('Split', (0.04, 1.6, 0.02), (0.02, 0.4, 2 * R - 0.03), 'Rot', 'y')
    # raised root tear at -Y
    nr = {0: 8, 1: 4, 2: 0}[lod]
    for k in range(nr):
        a = 2 * math.pi * k / nr + r.uniform(-0.2, 0.2)
        base = Vector((0.2 * math.cos(a), -1.55, R + 0.2 * math.sin(a)))
        tip = Vector((0.48 * math.cos(a), -1.68 - r.uniform(0, 0.08), max(0.03, R + 0.4 * math.sin(a))))
        N.branch(f'Root_{k}', [base, tip], 0.07, 0.02, {0: 6, 1: 4}[lod], 'Bark', torn=k if lod == 0 else None)
    # moss blanket on top and shelf fungi on the side
    if lod < 2:
        nm = 7 if lod == 0 else 3
        for k in range(nm):
            y = -1.3 + k * (2.6 / max(1, nm - 1))
            N.rock(f'Moss_{k}', (r.uniform(-0.05, 0.05), y, 2 * R - 0.09), (0.24, 0.22, 0.05), 30 + k, sub=1 if lod else 2, fin='Moss')
    if lod == 0:
        for k in range(4):
            y = -0.8 + k * 0.45
            G.lathe(f'Fungus_{k}', [(0.0, 0.0), (0.09, -0.005), (0.1, 0.01), (0.06, 0.03), (0.0, 0.035)], 10,
                    G.T(R - 0.02, y, R + 0.02 * k) @ Matrix.Diagonal((0.6, 1.0, 1.0, 1.0)), 'Fungus')
