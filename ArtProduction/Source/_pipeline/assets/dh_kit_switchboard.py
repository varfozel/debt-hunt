# DH_KIT_SWITCHBOARD | KitSwitchboard relay switch cabinet. Unity 0.98 x 1.92 x 0.66. Closed display.
import math, random
from mathutils import Matrix
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_SWITCHBOARD'
NAME = 'KitSwitchboard'
SEED = 193
TEX_SIZE = 2048
EMISSION = True
SLOTS = ['Iron', 'Oxide', 'Brass', 'Ember']
FINISH_TO_SLOT = {'Enamel': 'Iron', 'Iron': 'Iron', 'Rubber': 'Iron', 'Oxide': 'Oxide', 'Bakelite': 'Oxide',
                  'Brass': 'Brass', 'Glass': 'Ember', 'Lamp': 'Ember', 'Dial': 'Brass'}
CAPS = {'LOD0': 2900, 'LOD1': 900, 'LOD2': 150}
SPEC_DIMS_UNITY = [0.98, 1.92, 0.66]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitSwitchboard.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.98, 1.92, 0.66], 'center': [0, 0.96, 0]}]
ANCHORS = {'Lamp': ((0.32, -0.33, 1.72), 'front lamp'), 'GlandRow': ((0.0, -0.245, 0.045), 'cable glands at base of the plinth front'),
           'PanelHinge': ((-0.44, -0.33, 0.98), 'parked: panel hinge on left edge along +Y'),
           'IsolatorBoss': ((0.32, -0.36, 1.12), 'parked: isolator pivot through upper front boss along X')}
NOTES = ['Enamel cabinet in the Iron slot region; bakelite fuses in Oxide; dial and lamp glass in Ember with the lamp mask emissive.']
INTEGRATION = ['Swap KitSwitchboard render mesh only; keep BoxCollider. Row pitch 1.38 m unaffected.']
VARIANT_NOTES = {'V02': ['B: chipped door corner, one cracked dial glass dark, rust bloom at the plinth, missing fuse carrier.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Enamel': DM.paint('SRC_Enamel', '#3e5a52', chip_amt=1.0 if VAR == 'V01' else 1.8),
            'Iron': DM.iron('SRC_Iron'), 'Rubber': DM.rubber('SRC_Rubber'),
            'Oxide': DM.paint('SRC_Oxide', '#2a2a28', chip_to='#5a5f58', chip_amt=0.6),
            'Bakelite': DM.paint('SRC_Bakelite', '#3a2416', chip_amt=0.3, rough=(0.3, 0.45)),
            'Brass': DM.brass('SRC_Brass'), 'Glass': DM.glass('SRC_Glass', '#c9c2a8'),
            'Dial': DM.paper('SRC_Dial', '#d8cfb4', stripes=0.0),
            'Lamp': DM.glass('SRC_Lamp', '#7a1d10', '#FF3A1A' if VAR == 'V01' else None)}


def build(lod):
    r = random.Random(7)
    s = (18, 12, 6)[lod]
    if lod == 2:
        G.box('Body', (0.98, 0.55, 1.92), (0, 0.055, 0.96), 'Enamel', 'z', drop=((0, 0, -1),))
        G.box('Door', (0.88, 0.055, 1.74), (0, -0.2475, 0.98), 'Enamel', 'z', drop=((0, 1, 0),))
        for k, x in enumerate((-0.22, 0.0, 0.22)):
            G.cyl(f'Dial_{k}', 0.05, 0.05, 6, G.T(x, -0.3, 1.5) @ G.RX90, 'Dial', caps=(False, True))
        return
    G.box('Body', (0.98, 0.55, 1.84), (0, 0.055, 1.0), 'Enamel', 'z', bevel=0.012 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    G.box('Plinth', (0.94, 0.53, 0.08), (0, 0.055, 0.04), 'Oxide', 'x', drop=((0, 0, -1),))
    G.box('Roof', (0.98 if lod else 0.975, 0.58, 0.03), (0, 0.04, 1.905), 'Enamel', 'x', bevel=0.008 if lod == 0 else 0)
    # front door panel with raised edge
    G.box('Door', (0.88, 0.04, 1.74), (0, -0.24, 0.98), 'Enamel', 'z', bevel=0.01 if lod == 0 else 0, segs=2 if lod == 0 else 1)
    if lod == 0:
        for k, z in enumerate((0.40, 1.60)):
            G.cyl(f'Hinge_{k}', 0.014, 0.12, 10, G.T(-0.445, -0.25, z), 'Iron')
    # stamped vent louvres (lower)
    for k in range(7 if lod == 0 else 3):
        z = 0.29 + k * (0.072 if lod == 0 else 0.16)
        G.box(f'Louvre_{k}', (0.54, 0.03, 0.026), (0, 0, 0), 'Oxide', 'x',
              mat=G.T(0, -0.27, z) @ Matrix.Rotation(math.radians(-35), 4, 'X'))
    if lod == 0:
        G.box('VentFrame', (0.58, 0.006, 0.56), (0, -0.2615, 0.505), 'Enamel', 'x', drop=((0, 1, 0),))
    # three ammeters
    for k, x in enumerate((-0.22, 0.0, 0.22)):
        m = G.T(x, -0.26, 1.5) @ G.RX90
        G.lathe(f'DialRim_{k}', [(0.0, 0.0), (0.055, 0.0), (0.058, 0.012), (0.052, 0.03), (0.046, 0.032), (0.0, 0.028)],
                s, m, 'Brass')
        G.cyl(f'DialFace_{k}', 0.046, 0.002, s, m @ G.T(0, 0, 0.022), 'Dial', caps=(False, True))
        if lod == 0:
            cracked = VAR == 'V02' and k == 1
            G.lathe(f'DialGlass_{k}', [(0.0, 0.034), (0.047, 0.03), (0.047, 0.028), (0.0, 0.032)], 16, m,
                    'Bakelite' if cracked else 'Glass')
            G.box(f'Needle_{k}', (0.003, 0.002, 0.036), (0, 0, 0), 'Oxide', 'z',
                  mat=m @ G.T(0, 0, 0.025) @ G.RX90.inverted() @ Matrix.Rotation(math.radians(r.uniform(-40, 30)), 4, 'Y')
                  @ G.T(0, 0, 0.015))
    # fuse carriers (bakelite)
    nf = 6 if lod == 0 else 3
    for k in range(nf):
        if VAR == 'V02' and k == 4:
            continue
        x = -0.3 + k * (0.6 / (nf - 1))
        G.box(f'Fuse_{k}', (0.06, 0.05, 0.14), (x, -0.285, 1.22), 'Bakelite', 'z', bevel=0.008 if lod == 0 else 0, segs=1)
        if lod == 0:
            G.box(f'FuseGrip_{k}', (0.03, 0.02, 0.06), (x, -0.316, 1.22), 'Bakelite', 'z', bevel=0.005)
    G.box('FuseBase', (0.62, 0.02, 0.2), (0, -0.27, 1.22), 'Oxide', 'x', drop=((0, 1, 0),))
    # isolator handle (closed) and lamp
    G.box('IsolatorBoss', (0.08, 0.04, 0.08), (0.32, -0.28, 1.0), 'Iron', 'x', bevel=0.008 if lod == 0 else 0)
    G.box('Isolator', (0.055, 0.05, 0.31), (0.32, -0.325, 1.12), 'Oxide', 'z', bevel=0.01 if lod == 0 else 0, segs=1)
    G.lathe('LampBezel', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.012), (0.024, 0.016), (0.0, 0.016)], (12, 8)[lod],
            G.T(0.32, -0.26, 1.72) @ G.RX90, 'Brass')
    G.lathe('LampLens', [(0.0, 0.012), (0.022, 0.012), (0.02, 0.026), (0.01, 0.033), (0.0, 0.034)], (12, 8)[lod],
            G.T(0.32, -0.26, 1.72) @ G.RX90, 'Lamp')
    if lod == 0:
        # door handle, label plate, glands at base
        G.tube('Handle', [(0.36, -0.26, 0.74), (0.36, -0.3, 0.76), (0.36, -0.3, 0.88), (0.36, -0.26, 0.9)], 0.009, 8,
               radius=0.015, fsegs=2, finish='Iron', caps=False)
        G.box('Label', (0.22, 0.003, 0.06), (-0.2, -0.2615, 1.72), 'Brass', 'x', bevel=0.001)
        for k, x in enumerate((-0.3, -0.1, 0.1, 0.3)):
            G.lathe(f'Gland_{k}', [(0.0, 0.0), (0.03, 0.0), (0.03, 0.02), (0.022, 0.035), (0.0, 0.035)], 8,
                    G.T(x, -0.212, 0.045) @ G.RX90, 'Brass')
            G.tube(f'Feeder_{k}', [(x, -0.245, 0.045), (x, -0.27, 0.035), (x, -0.285, 0.012), (x, -0.30, 0.012)], 0.012, 6,
                   radius=0.03, fsegs=2, finish='Rubber', caps=True)
        for i, (x, z) in enumerate(((-0.42, 0.13), (0.42, 0.13), (-0.42, 1.83), (0.42, 1.83))):
            G.cyl(f'DoorScrew_{i}', 0.01, 0.006, 6, G.T(x, -0.262, z) @ G.RX90, 'Iron', caps=(False, True))
