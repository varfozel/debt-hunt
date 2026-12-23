# DH_KIT_AWNING | KitAwning open loading lean-to roof. Unity 3.0 x 0.2795 x 3.0. Corrugated tin on two purlins.
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_KIT_AWNING'
NAME = 'KitAwning'
SEED = 173
MODE = 'trim'
SLOTS = ['Oxide', 'Iron', 'Heartwood']
FINISH_TO_SLOT = {'Oxide': 'Oxide', 'Iron': 'Iron', 'Heartwood': 'Heartwood'}
CAPS = {'LOD0': 590, 'LOD1': 200, 'LOD2': 32}
FIT_MAX = 0.15
SPEC_DIMS_UNITY = [3.0, 0.2795, 3.0]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitAwning.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 0.2795, 3.0], 'center': [0, 0.13975, 0]}]
ANCHORS = {f'MountPlate_{i}': ((sx * 1.35, sy * 1.35, 0.0), 'corner mounting plate over KitColumn') for i, (sx, sy) in
           enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)])}
NOTES = ['Ribbed sheet runs on the Oxide tiling sheet (metre box projection, 3 m period) so canopy grid repeats in phase.']
INTEGRATION = ['Swap KitAwning render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: one sheet corner lifted by wind, a fastener missing, folded edge crushed at one end.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = K.wood_mats('Heartwood')
    m['Oxide'] = DM.paint('SRC_Oxide', '#7a3a24', chip_to='#5b6466', chip_amt=1.6)
    m['Iron'] = DM.iron('SRC_Iron')
    return m


def corrugated(name, x0, x1, z0, ribs, lod, lift=None):
    pitch = (x1 - x0) / ribs
    rh = 0.037
    pts = []
    for k in range(ribs):
        a = x0 + k * pitch
        if lod == 0:
            pts += [(a, z0), (a + pitch * 0.3, z0), (a + pitch * 0.42, z0 + rh), (a + pitch * 0.88, z0 + rh)]
        else:
            pts += [(a, z0), (a + pitch * 0.42, z0 + rh)]
    pts.append((x1, z0))
    t = 0.0025
    top = [(x, z + t) for x, z in pts]
    prof = top + [(x, z) for x, z in pts[::-1]]
    # profile lives in (x, z) -> prism along y
    o = G.prism(name, prof, 'y', -1.5, 1.5, 'Oxide', 'y', caps=(lod > 0, lod > 0))
    if lift:
        for v in o.data.vertices:
            if v.co.x > 0.9 and v.co.y > 0.9:
                v.co.z += lift * ((v.co.x - 0.9) / 0.6) * ((v.co.y - 0.9) / 0.6)
    return o


def build(lod):
    if lod == 2:
        G.box('Sheet', (3.0, 3.0, 0.04), (0, 0, 0.215), 'Oxide', 'y', drop=())
        for s in (-1, 1):
            G.box(f'Purlin_{s}', (3.0, 0.12, 0.17), (0, s * 1.35, 0.085), 'Heartwood', 'x', drop=((0, 0, -1), (0, 0, 1)))
        return
    for s in (-1, 1):
        G.box(f'Purlin_{s}', (3.0, 0.12, 0.2), (0, s * 1.35, 0.1), 'Heartwood', 'x', bevel=0.008 if lod == 0 else 0,
              sel='x', drop=((0, 0, -1),))
    corrugated('Sheet', -1.5, 1.5, 0.2, 12 if lod == 0 else 6, lod, lift=0.06 if VAR == 'V02' and lod == 0 else None)
    if lod == 0:
        # folded drip edges at both ends (y = +-1.5)
        for s in (-1, 1):
            crush = VAR == 'V02' and s > 0
            prof = [(s * 1.5, 0.2), (s * 1.5, 0.15 if not crush else 0.17), (s * 1.497, 0.15 if not crush else 0.17),
                    (s * 1.497, 0.2)]
            if s < 0:
                prof = prof[::-1]
            G.prism(f'Fold_{s}', [(p[0], p[1]) for p in prof], 'x', -1.5, 1.5, 'Oxide', 'x')
        # tarred fasteners on rib crowns over purlins
        k = 0
        for s in (-1, 1):
            for i in range(6):
                if VAR == 'V02' and s > 0 and i == 4:
                    continue
                x = -1.5 + (2 * i + 0.65) * 0.25
                G.cyl(f'Screw_{k}', 0.012, 0.012, 4, G.T(x, s * 1.35, 0.2 + 0.037 + 0.0025 + 0.004), 'Iron',
                      r2=0.004, caps=(False, False))
                k += 1
        # corner mounting plates under the purlins
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.box(f'Plate_{sx}{sy}', (0.16, 0.16, 0.006), (sx * 1.35, sy * 1.35, 0.003), 'Iron', 'x', bevel=0.002)
