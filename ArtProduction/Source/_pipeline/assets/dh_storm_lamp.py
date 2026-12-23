# DH_STORM_LAMP | StormLamp pressure / hurricane lantern. Unity 0.171 x 0.414 x 0.17. Glass + flame in Ember slot.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_STORM_LAMP'
NAME = 'StormLamp'
SEED = 103
TEX_SIZE = 1024
EMISSION = True
SLOTS = ['Iron', 'Ember', 'Heartwood', 'Brass']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Tin': 'Iron', 'Glass': 'Ember', 'Flame': 'Ember', 'Heartwood': 'Heartwood',
                  'Brass': 'Brass'}
CAPS = {'LOD0': 2350, 'LOD1': 690, 'LOD2': 130}
SPEC_DIMS_UNITY = [0.171, 0.414, 0.17]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/StormLamp.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.171, 0.414, 0.17], 'center': [0, 0.207, 0]}]
ANCHORS = {'FlameCentre': ((0.0, 0.0, 0.165), 'flame centre (no light exported)'),
           'Hook': ((0.0, 0.0, 0.40), 'hanging hook ring'),
           'BailPivot': ((0.0, 0.0, 0.30), 'parked: bail rotates about X through opposed ears'),
           'WickKnob': ((0.0, -0.062, 0.085), 'parked: wick knob turns about Z (Unity)')}
NOTES = ['Amber chimney glass and flame share the Ember slot (separate from metal) with an emission mask on the flame; no point light.']
INTEGRATION = ['Swap StormLamp render mesh only; keep BoxCollider. Seats on table and mast unchanged (base at Y 0).']


def materials():
    return {'Iron': DM.paint('SRC_Iron', '#2f3a36', chip_to='#5a6062', chip_amt=1.3),
            'Tin': DM.iron('SRC_Tin', '#6a7072', '#868c8e', rust_amt=0.6),
            'Glass': DM.glass('SRC_Glass', '#7a4a16'),
            'Flame': DM.emissive('SRC_Flame', '#FF8C2A'),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 30.0, weather_amt=0.1),
            'Brass': DM.brass('SRC_Brass')}


def build(lod):
    s = (20, 8, 6)[lod]
    if lod == 2:
        G.cyl('Font', 0.08, 0.08, 8, G.T(0, 0, 0.04), 'Brass', caps=(False, True))
        G.cyl('Globe', 0.055, 0.17, 8, G.T(0, 0, 0.165), 'Glass', caps=(False, False))
        G.cyl('Cap', 0.07, 0.07, 8, G.T(0, 0, 0.285), 'Iron', r2=0.03, caps=(True, True))
        G.cyl('Hook', 0.01, 0.09, 4, G.T(0, 0, 0.365), 'Iron', caps=(False, True))
        return
    # fuel font (brass), domed
    G.lathe('Font', [(0.0, 0.0), (0.072, 0.0), (0.0855, 0.012), (0.0855, 0.05), (0.075, 0.072), (0.05, 0.085),
                     (0.03, 0.088), (0.0, 0.088)], s, Matrix(), 'Brass')
    # burner collar + wick knob
    G.lathe('Burner', [(0.0, 0.085), (0.032, 0.085), (0.034, 0.095), (0.03, 0.105), (0.0, 0.105)], (16, 6)[lod],
            Matrix(), 'Tin')
    if lod == 0:
        G.cyl('WickStem', 0.004, 0.03, 6, G.T(0, -0.045, 0.098) @ G.RX90, 'Tin', caps=(False, False))
    if lod == 0:
        G.lathe('WickKnob', [(0.0, 0.0), (0.012, 0.0), (0.012, 0.006), (0.006, 0.01), (0.0, 0.01)], 10,
                G.T(0, -0.06, 0.098) @ G.RX90, 'Brass')
    # amber chimney (globe)
    G.lathe('Globe', [(0.032, 0.105), (0.042, 0.12), (0.058, 0.155), (0.062, 0.18), (0.055, 0.215), (0.04, 0.245),
                      (0.034, 0.258)], s, Matrix(), 'Glass')
    # flame
    G.lathe('Flame', [(0.0, 0.12), (0.008, 0.13), (0.01, 0.15), (0.006, 0.175), (0.0, 0.19)], (8, 6)[lod], Matrix(),
            'Flame')
    # guard wires and rings
    rings = [(0.072, 0.11), (0.074, 0.18), (0.066, 0.25)]
    for k, (r, z) in enumerate(rings):
        if lod == 0 or k != 1:
            nr = (14, 8)[lod]
            pts = [(r * math.cos(2 * math.pi * i / nr), r * math.sin(2 * math.pi * i / nr), z) for i in range(nr)]
            G.tube(f'GuardRing_{k}', pts, 0.0028, (4, 3)[lod], closed=True, finish='Iron')
    nw = 6 if lod == 0 else 4
    for i in range(nw):
        a = 2 * math.pi * (i + 0.5) / nw
        if abs(math.cos(a)) > 0.95:
            continue
        pts = [(r * math.cos(a), r * math.sin(a), z) for r, z in rings]
        G.tube(f'GuardWire_{i}', pts, 0.0025, (4, 3)[lod], radius=0.03 if lod == 0 else 0.0, fsegs=2, finish='Iron', caps=False)
    # side air tubes (hurricane frame) to the top
    for sx in (-1, 1):
        pts = [(sx * 0.06, 0, 0.07), (sx * 0.077, 0, 0.10), (sx * 0.077, 0, 0.27), (sx * 0.05, 0, 0.30)]
        G.tube(f'AirTube_{sx}', pts, 0.0075, (8, 4)[lod], radius=0.02 if lod == 0 else 0.0, fsegs=3, finish='Iron')
    # top cap / vent
    G.lathe('Cap', [(0.0, 0.255), (0.05, 0.255), (0.07, 0.27), (0.068, 0.285), (0.045, 0.30), (0.03, 0.32),
                    (0.022, 0.325), (0.0, 0.325)], s, Matrix(), 'Iron')
    if lod == 0:
        for i in range(8):
            a = 2 * math.pi * i / 8
            G.box(f'Vent_{i}', (0.018, 0.004, 0.008), (0, 0, 0), 'Tin', 'x',
                  mat=G.T(0.056 * math.cos(a), 0.056 * math.sin(a), 0.288) @ Matrix.Rotation(a + math.pi / 2, 4, 'Z')
                  @ Matrix.Rotation(math.radians(-35), 4, 'X'))
    # ears + folded bail with wooden grip lying across the cap
    for sx in (-1, 1):
        G.box(f'Ear_{sx}', (0.006, 0.014, 0.02), (sx * 0.074, 0, 0.30), 'Iron', 'z')
    bail = [(-0.077, 0, 0.30), (-0.08, -0.03, 0.31), (-0.06, -0.07, 0.32), (0.06, -0.07, 0.32), (0.08, -0.03, 0.31),
            (0.077, 0, 0.30)]
    G.tube('Bail', bail, 0.0025, (5, 3)[lod], radius=0.02 if lod == 0 else 0.0, fsegs=3, finish='Iron')
    G.lathe('Grip', [(0.0, -0.03), (0.007, -0.03), (0.009, -0.02), (0.009, 0.02), (0.007, 0.03), (0.0, 0.03)] if lod == 0 else
            [(0.0, -0.03), (0.009, -0.03), (0.009, 0.03), (0.0, 0.03)], (8, 4)[lod], G.T(0, -0.07, 0.32) @ G.RY90, 'Heartwood')
    # hook ring on top
    G.cyl('HookStem', 0.004, 0.06, 6, G.T(0, 0, 0.352), 'Iron', caps=(False, True))
    ring = [(0.0 + 0.032 * math.sin(2 * math.pi * i / 12) * 0.5, 0, 0.3945 + 0.016 * math.cos(2 * math.pi * i / 12))
            for i in range(12)]
    G.tube('HookRing', ring[::(1 if lod == 0 else 2)], 0.0035, (5, 3)[lod], closed=True, finish='Iron')
