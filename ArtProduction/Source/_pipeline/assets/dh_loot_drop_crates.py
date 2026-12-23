# DH_LOOT_DROP_CRATES | LootDropCrates legacy trade station. Fit box 2.35 x 2.25 x 1.75 (Unity). Stack of strapped
# manifest crates on a pallet with runners, marked slats, paper labels, iron straps and a hanging storm lantern.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from legacy_common import *

ASSET_ID = 'DH_LOOT_DROP_CRATES'
NAME = 'LootDropCrates'
SEED = 719
TEX_SIZE = 2048
SLOTS = ['WoodPlanks', 'IronStraps', 'LanternGlass']
FINISH_TO_SLOT = {'Oak': 'WoodPlanks', 'Heartwood': 'WoodPlanks', 'Paper': 'WoodPlanks', 'Iron': 'IronStraps',
                  'Glass': 'LanternGlass', 'Tin': 'IronStraps'}
CAPS = {'LOD0': 3600, 'LOD1': 1120, 'LOD2': 190}
SPEC_DIMS_UNITY = [2.35, 2.25, 1.75]
ORIGINAL_GLB = None
OVERLAY_BOX = (2.35, 1.75, 2.25)
COLLIDERS = []
ANCHORS = {f'PalletFoot_{i}': ((sx * 1.0, sy * 0.7, 0.0), 'pallet foot') for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)])}
NOTES = ['Slots follow the OBJ groups WoodPlanks / IronStraps / LanternGlass. Do not replace World sale or payment furniture.']


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.5),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.5),
            'Paper': DM.paper('SRC_Paper', '#d0c4a0', stripes=0.0), 'Iron': DM.iron('SRC_Iron', rust_amt=1.3),
            'Tin': DM.paint('SRC_Tin', '#2f3a36', chip_amt=1.2), 'Glass': DM.glass('SRC_Glass', '#7a4a16', '#FF8A24')}


def crate(prefix, c, size, lod, r, label=True):
    sx, sy, sz = size
    x, y, z = c
    if lod == 2:
        G.box(prefix, size, (x, y, z + sz / 2), 'Oak', 'x', drop=((0, 0, -1),))
        return
    G.box(prefix + 'Core', (sx - 0.02, sy - 0.02, sz - 0.02), (x, y, z + sz / 2), 'Heartwood', 'x', drop=((0, 0, -1),))
    nb = 4 if lod == 0 else 2
    for k in range(nb):
        h = (sz - 0.02) / nb
        zz = z + 0.01 + h * (k + 0.5)
        for s in (-1, 1):
            G.box(f'{prefix}SlatF{s}{k}', (sx, 0.02, h - 0.008), (x, y + s * (sy / 2 - 0.01), zz), 'Oak', 'x')
            G.box(f'{prefix}SlatS{s}{k}', (0.02, sy - 0.04, h - 0.008), (x + s * (sx / 2 - 0.01), y, zz), 'Oak', 'y')
    G.box(prefix + 'Lid', (sx, sy, 0.025), (x, y, z + sz - 0.0125), 'Oak', 'x')
    for s in (-1, 1):
        G.box(f'{prefix}Strap{s}', (0.04, sy + 0.01, sz + 0.005), (x + s * sx * 0.3, y, z + sz / 2), 'Iron', 'z',
              drop=((0, 0, -1),))
    if label and lod == 0:
        G.box(prefix + 'Label', (sx * 0.3, 0.002, sz * 0.25), (x - sx * 0.05, y - sy / 2 - 0.012, z + sz * 0.6), 'Paper', 'x',
              rot=Matrix.Rotation(r.uniform(-0.05, 0.05), 4, 'Y'))


def build(lod):
    r = random.Random(5)
    # pallet with runners
    G.box('PalletTop', (2.35, 1.6, 0.04), (0, 0, 0.16), 'Oak', 'x', bevel=0.004 if lod == 0 else 0)
    for k, y in enumerate((-0.7, 0.0, 0.7)):
        G.box(f'Runner_{k}', (2.3, 0.12, 0.14), (0, y, 0.07), 'Heartwood', 'x', drop=((0, 0, -1),))
    crate('CrateA', (-0.55, -0.15, 0.18), (1.1, 1.0, 0.8), lod, r)
    crate('CrateB', (0.6, 0.1, 0.18), (1.0, 1.2, 0.7), lod, r)
    crate('CrateC', (-0.4, 0.05, 0.98), (0.9, 0.8, 0.6), lod, r)
    if lod < 2:
        crate('CrateD', (0.55, 0.2, 0.88), (0.7, 0.7, 0.5), lod, r, label=False)
    # cross straps binding the stack
    if lod < 2:
        G.box('BindStrap', (2.3, 0.04, 0.02), (0, -0.66, 0.6), 'Iron', 'x')
    # storm lantern hanging from a post
    G.box('LanternPost', (0.08, 0.08, 2.2), (1.1, -0.75, 1.1), 'Heartwood', 'z', drop=((0, 0, -1),))
    if lod < 2:
        G.box('LanternArm', (0.3, 0.05, 0.05), (1.0, -0.75, 2.13), 'Heartwood', 'x')
        G.lathe('LanternCap', [(0.0, 1.55), (0.07, 1.52), (0.05, 1.5), (0.0, 1.5)], (12, 8)[lod], G.T(0.9, -0.75, 0.45), 'Tin')
        G.lathe('LanternGlass', [(0.0, 1.3), (0.045, 1.33), (0.055, 1.42), (0.045, 1.5), (0.0, 1.5)], (12, 8)[lod],
                G.T(0.9, -0.75, 0.45), 'Glass')
        G.lathe('LanternBase', [(0.0, 1.27), (0.06, 1.27), (0.06, 1.31), (0.0, 1.31)], (12, 8)[lod], G.T(0.9, -0.75, 0.45), 'Tin')
        G.tube('LanternBail', [(0.9, -0.75, 2.0), (0.9, -0.75, 2.11)], 0.004, 4, finish='Iron')
