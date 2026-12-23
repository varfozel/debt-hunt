# DH_SPLIT_FENCE | SplitFence settlement boundary. Unity 2.4686 x 1.2124 x 0.1935. Two split stakes, two skew rails
# lashed with wire, broken tips. Settlement 2.37 m pitch with end overlap kept. V01 intact, V02 sagging rail, V03 broken.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_SPLIT_FENCE'
NAME = 'SplitFence'
SEED = 229
TEX_SIZE = 1024
SLOTS = ['Heartwood', 'Oak']
FINISH_TO_SLOT = {'Bark': 'Heartwood', 'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Iron': 'Oak', 'Lash': 'Oak'}
CAPS = {'LOD0': 590, 'LOD1': 200, 'LOD2': 46}
SPEC_DIMS_UNITY = [2.468621, 1.212382, 0.1935]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/SplitFence.glb'
COLLIDERS = [{'type': 'MeshCollider', 'note': 'existing MeshCollider mesh kept'}]
ANCHORS = {}
NOTES = ['Rails overhang the stakes so consecutive panels overlap at the 2.37 m pitch.']
INTEGRATION = ['Swap SplitFence render mesh only; MeshCollider asset untouched.']
VARIANT_NOTES = {'V01': ['Intact.'], 'V02': ['Upper rail sagging at one lashing, loose wire tail.'],
                 'V03': ['Lower rail split and dropped at one end, right stake tip snapped.']}
VAR = 'V01'
DIM_WITHIN = False


def set_variant(v):
    global VAR, DIM_WITHIN
    VAR = v
    DIM_WITHIN = v == 'V03'


def materials():
    return {'Bark': DM.wood('SRC_Bark', '#5a4636', '#2a2018', '#6a665e', 30.0, rough=(0.78, 0.92), weather_amt=0.5),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.6),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.7),
            'Iron': DM.iron('SRC_Iron', rust_amt=1.5), 'Lash': DM.iron('SRC_Lash', '#5a5650', '#6a645c', rust_amt=1.8)}


def stake(name, x, h, lean, lod, snapped=False):
    # split stake: half-round with bark on the round side, pointed/broken tip
    n = 6 if lod == 0 else 3
    pts = [(0.065 * math.cos(math.pi * k / n), 0.065 * math.sin(math.pi * k / n) * 1.9) for k in range(n + 1)]
    pts = [(a, b - 0.061) for a, b in pts]      # flat split face meets the back of the rails
    m = G.T(x, 0.0, 0.0) @ Matrix.Rotation(lean, 4, 'Y')
    # bottom cap sits in the ground: dropped (keeps LOD2 inside its 46 tri cap)
    o = G.prism(name, [(a, b) for a, b in pts], 'z', 0.0, h, 'Bark', 'z', caps=(False, True), mat=m)
    if lod == 0:
        for v in o.data.vertices:
            if v.co.z > h - 0.06:
                v.co.z -= (0.08 if snapped else 0.03) * (0.5 + 0.5 * math.sin(v.co.x * 90 + v.co.y * 50))
    return o


def rail(name, x0, x1, z0, z1, y, lod, split=False):
    v = Vector((x1 - x0, 0, z1 - z0))
    ang = math.atan2(v.z, v.x)
    m = G.T((x0 + x1) / 2, y, (z0 + z1) / 2) @ Matrix.Rotation(-ang, 4, 'Y')
    if lod == 0:
        prof = [(-0.03, -0.055), (0.03, -0.05), (0.034, 0.02), (0.0, 0.06), (-0.034, 0.03)]
        o = G.prism(name, prof, 'x', -v.length / 2, v.length / 2, 'Oak', 'x', mat=m)
    else:
        o = G.box(name, (v.length, 0.063, 0.116), (0, 0, 0), 'Oak', 'x', mat=m)
    return o


def build(lod):
    r = random.Random(21 + int(VAR[1:]))
    stake('StakeL', -1.155, 1.123, math.radians(-2), lod)
    stake('StakeR', 1.155, 1.209 if VAR != 'V03' else 1.05, math.radians(2), lod, snapped=VAR == 'V03')
    sag = 0.08 if VAR == 'V02' else 0.0
    rail('RailHigh', -1.234, 1.234, 0.928 + 0.028 - sag, 0.928 - 0.028, -0.097 + 0.002, lod)
    if VAR == 'V03' and lod < 2:
        rail('RailLowA', -1.234, 0.2, 0.49 + 0.028, 0.47, -0.097, lod)
        rail('RailLowB', 0.25, 1.234, 0.30, 0.06, -0.090, lod)
    else:
        rail('RailLow', -1.234, 1.234, 0.49 + 0.028, 0.49 - 0.028, -0.097, lod)
    if lod == 0:
        # wire lashings around stake + rail
        for s, x in ((-1, -1.155), (1, 1.155)):
            for z in ((0.49, 0.928 - (sag if s < 0 else 0)) if not (VAR == 'V03' and s > 0) else (0.928,)):
                pts = []
                for k in range(8):  # 7 segments per wrap keeps V02 (extra tail) under the LOD0 cap
                    a = 2 * math.pi * k / 7
                    pts.append((x + 0.075 * math.cos(a), -0.034 + 0.099 * math.sin(a), z + 0.04 * (k / 7 - 0.5)))
                G.tube(f'Lash_{s}{z:.2f}', pts, 0.003, 4, radius=0.02, fsegs=1, finish='Lash')
        if VAR == 'V02':
            G.tube('LashTail', [(-1.1, -0.132, 0.84), (-1.05, -0.134, 0.78), (-1.08, -0.133, 0.7)], 0.003, 4, radius=0.03,
                   fsegs=2, finish='Lash')
