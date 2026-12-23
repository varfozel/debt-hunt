# DH_IRON_STOVE | IronStove box stove. Unity 0.843 x 0.983 x 0.7925. Firebox position and flue contact preserved.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_IRON_STOVE'
NAME = 'IronStove'
SEED = 257
TEX_SIZE = 2048
EMISSION = True
SLOTS = ['Iron', 'Oxide', 'Ember', 'Brass']
FINISH_TO_SLOT = {'Cast': 'Iron', 'Iron': 'Iron', 'Oxide': 'Oxide', 'Bloom': 'Oxide', 'Ember': 'Ember', 'Ash': 'Ember',
                  'Brass': 'Brass'}
CAPS = {'LOD0': 3300, 'LOD1': 990, 'LOD2': 180}
SPEC_DIMS_UNITY = [0.843, 0.983, 0.7925]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/IronStove.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.843, 0.983, 0.7925], 'center': [0, 0.4915, 0]}]
ANCHORS = {'FlueSeat': ((0.165, 0.147, 0.983), 'flue socket top (contact with Flue)'),
           'GlowSlot': ((0.0, -0.38, 0.54), 'firebox glow slot'),
           'DoorHinge': ((-0.30, -0.37, 0.54), 'parked: front plate hinge Y at left stile'),
           'Latch': ((0.27, -0.40, 0.55), 'parked: latch Z at boss')}
NOTES = ['Glow slot behind the warped grate is an Ember emission mask; heat bloom (blue-brown temper) around the firebox.']
INTEGRATION = ['Swap IronStove render mesh only; keep BoxCollider. Codex: confirm Flue contact at the collar top.']


def materials():
    return {'Cast': DM.iron('SRC_Cast', '#2b2e2e', '#3a3e3e', rust_amt=0.7),
            'Iron': DM.iron('SRC_Iron'), 'Oxide': DM.paint('SRC_Oxide', '#3a2a24', chip_to='#5a6062', chip_amt=1.0),
            'Bloom': DM.paint('SRC_Bloom', '#3d3a4a', chip_to='#6a5040', chip_amt=1.4, rough=(0.35, 0.55)),
            'Ember': DM.emissive('SRC_Ember', '#FF6A1A'), 'Ash': DM.stone('SRC_Ash', base='#8e8a84'),
            'Brass': DM.brass('SRC_Brass')}


def build(lod):
    s = (20, 10, 6)[lod]
    if lod == 2:
        G.box('Body', (0.758, 0.626, 0.64), (0, 0, 0.475), 'Cast', 'z')
        G.box('Hob', (0.843, 0.705, 0.048), (0, 0, 0.819), 'Cast', 'x')
        G.cyl('Collar', 0.124, 0.14, 6, G.T(0.165, 0.147, 0.913), 'Cast', caps=(False, False))
        G.box('Door', (0.613, 0.054, 0.344), (0, -0.34, 0.538), 'Bloom', 'x', drop=((0, 1, 0),))
        for sx in (-1, 1):
            for sy in (-1, 1):
                G.box(f'Leg_{sx}{sy}', (0.075, 0.075, 0.155), (sx * 0.288, sy * 0.245, 0.0775), 'Cast', 'z',
                      drop=((0, 0, -1), (0, 0, 1)))
        return
    # cast cabriole feet
    for sx in (-1, 1):
        for sy in (-1, 1):
            if lod == 0:
                G.lathe(f'Foot_{sx}{sy}', [(0.0, 0.0), (0.045, 0.0), (0.048, 0.012), (0.03, 0.04), (0.026, 0.1),
                                           (0.036, 0.14), (0.042, 0.155), (0.0, 0.155)], 10,
                        G.T(sx * 0.288, sy * 0.245, 0), 'Cast')
            else:
                G.box(f'Foot_{sx}{sy}', (0.075, 0.075, 0.155), (sx * 0.288, sy * 0.245, 0.0775), 'Cast', 'z',
                      drop=((0, 0, -1),))
    G.box('Body', (0.758, 0.626, 0.64), (0, 0, 0.475), 'Cast', 'z', bevel=0.045 if lod == 0 else 0.02, segs=2 if lod == 0 else 1)
    if lod == 0:
        # cast ribs on the sides, ash lip at the bottom front
        for sx in (-1, 1):
            for k in range(4):
                G.box(f'Rib_{sx}{k}', (0.012, 0.56, 0.02), (sx * 0.383, 0, 0.27 + k * 0.13), 'Cast', 'y', bevel=0.004)
        G.box('AshLip', (0.62, 0.06, 0.02), (0, -0.33, 0.17), 'Cast', 'x', bevel=0.005)
    G.box('Hob', (0.843, 0.705, 0.048), (0, 0, 0.819), 'Cast', 'x', bevel=0.02 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.cyl('Lid', 0.19, 0.016, s, G.T(-0.143, -0.088, 0.851), 'Iron')
    if lod == 0:
        G.cyl('LidRing', 0.2, 0.004, s, G.T(-0.143, -0.088, 0.845), 'Cast')
        G.box('LidLifter', (0.06, 0.012, 0.01), (-0.143, -0.088, 0.864), 'Iron', 'x', bevel=0.002)
    # flue collar
    G.lathe('Collar', [(0.14, 0.843), (0.14, 0.86), (0.124, 0.868), (0.122, 0.97), (0.126, 0.975), (0.126, 0.983),
                       (0.11, 0.983), (0.11, 0.868)], s, G.T(0.165, 0.147, 0), 'Cast')
    # drawer, door (hinged left), warped grate, glow slot, latch boss
    G.box('Drawer', (0.53, 0.069, 0.121), (0, -0.346, 0.269), 'Cast', 'x', bevel=0.012 if lod == 0 else 0, segs=1)
    G.box('Door', (0.613, 0.054, 0.344), (0, -0.34, 0.538), 'Bloom', 'x', bevel=0.014 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('Glow', (0.418, 0.008, 0.194), (0, -0.371, 0.54), 'Ember', 'x', drop=((0, 1, 0),))
    ng = 7 if lod == 0 else 4
    r = random.Random(3)
    for k in range(ng):
        x = -0.174 + k * (0.348 / (ng - 1))
        bow = r.uniform(-0.006, 0.008) if lod == 0 else 0.0
        if lod == 0:
            G.tube(f'Grate_{k}', [(x, -0.383, 0.44), (x + bow, -0.388, 0.542), (x, -0.383, 0.645)], 0.007, 6, finish='Iron')
        else:
            G.box(f'Grate_{k}', (0.014, 0.014, 0.206), (x, -0.383, 0.542), 'Iron', 'z')
    G.cyl('LatchBoss', 0.024, 0.078, (12, 6)[lod], G.T(0.27, -0.401, 0.55) @ G.RX90, 'Brass')
    if lod == 0:
        G.box('LatchLever', (0.02, 0.014, 0.1), (0.27, -0.443, 0.52), 'Iron', 'z', bevel=0.004)
        for k, z in enumerate((0.42, 0.66)):
            G.cyl(f'DoorHinge_{k}', 0.012, 0.05, 8, G.T(-0.31, -0.37, z), 'Iron')
        G.lathe('DrawerKnob', [(0.0, 0.0), (0.016, 0.0), (0.012, 0.02), (0.018, 0.03), (0.0, 0.034)], 10,
                G.T(0, -0.3805, 0.269) @ G.RX90, 'Brass')
        # draught spinner on the door
        G.cyl('Spinner', 0.045, 0.01, 12, G.T(0.0, -0.372, 0.66) @ G.RX90, 'Iron')
        G.box('AshPile', (0.2, 0.05, 0.012), (0.05, -0.39, 0.236), 'Ash', 'x', bevel=0.005)
