# DH_STUMP | Stump recent / rotting. Unity 1.505 x 0.6687 x 1.3528. Hard core centred on the .49 wide collision,
# flared low root toes, saw-cut rings, spalled bark, bracket fungus shelf. V01 recent cut, V02 weathered with moss,
# V03 rotting hollow with collapsed rim.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import nature_common as N

ASSET_ID = 'DH_STUMP'
NAME = 'Stump'
SEED = 449
TEX_SIZE = 2048
FIT_MAX = 0.12
SLOTS = ['Bark', 'Heartwood', 'Moss', 'Oak']
FINISH_TO_SLOT = {'Bark': 'Bark', 'BarkMoss': 'Moss', 'Heartwood': 'Heartwood', 'Rot': 'Heartwood', 'Fungus': 'Oak',
                  'Moss': 'Moss'}
CAPS = {'LOD0': 1250, 'LOD1': 390, 'LOD2': 90}
SPEC_DIMS_UNITY = [1.504987, 0.668705, 1.352826]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Stump.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.49, 0.66871, 0.49], 'center': [0, 0.33435, 0]}]
ANCHORS = {'CutTop': ((0, 0, 0.6), 'cut face centre')}
NOTES = ['Root toes stay below 0.25 m outside the 0.49 collision core (no toe above the boot).',
         'Bracket fungus uses the Oak slot region of the baked atlas.']
INTEGRATION = ['Swap Stump render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V01': ['Recent saw cut, crisp rings.'], 'V02': ['Weathered grey top, moss cap on the bark.'],
                 'V03': ['Rotting: hollow core, collapsed rim, bracket shelves.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = N.bark_mats()
    if VAR == 'V02':
        m['Heartwood'] = DM.wood('SRC_Heartwood', '#9a9080', '#6a5e4e', '#8a8880', 18.0, weather_amt=0.8)
    m['Fungus'] = DM.fungus('SRC_Fungus', '#8a6a44', '#c8b890', rough=(0.6, 0.85))
    m['Moss'] = DM.leafmat('SRC_Moss', '#4a6a24', '#6a7a34', rough=(0.7, 0.95))
    return m


def build(lod):
    r = random.Random(53 + int(VAR[1:]))
    seg = {0: 14, 1: 9, 2: 6}[lod]
    top = 0.655
    prof = [(0.334, 0.0), (0.274, 0.145), (0.235, 0.316), (0.226, top - 0.01), (0.22, top)]
    if lod == 2:
        prof = [(0.334, 0.0), (0.24, 0.3), (0.22, top)]
    G.lathe('Trunk', prof, seg, Matrix(), 'BarkMoss' if VAR == 'V02' else 'Bark')
    if VAR == 'V03' and lod < 2:
        # hollow rotten top: rim ring + sunken rot floor
        G.lathe('Rim', [(0.22, top), (0.2, top + 0.01), (0.14, top - 0.02), (0.13, top - 0.12)], seg, Matrix(), 'Rot')
        G.cyl('RotFloor', 0.135, 0.01, seg, G.T(0, 0, top - 0.12), 'Rot', caps=(False, True))
    else:
        G.cyl('Cut', 0.215, 0.012, seg, G.T(0, 0, top + 0.002), 'Heartwood', caps=(False, True))
        if lod == 0:
            # saw-cut lip and a split
            G.box('Split', (0.24, 0.006, 0.005), (0.06, 0.02, top + 0.0085), 'Rot', 'x')
            G.lathe('BarkLip', [(0.228, top - 0.02), (0.232, top + 0.004), (0.218, top + 0.006)], seg, Matrix(), 'Bark')
    # root toes: low flares (stay under 0.25 m outside the core)
    nr = {0: 6, 1: 5, 2: 4}[lod]
    for k in range(nr):
        a = 2 * math.pi * k / nr + r.uniform(-0.1, 0.1)
        # toe reach follows an ellipse so the spread fills the original 1.505 x 1.353 footprint
        L = r.uniform(0.96, 1.0) / math.hypot(math.cos(a) / 0.745, math.sin(a) / 0.80) - 0.12
        d = Vector((math.cos(a), math.sin(a), 0))
        pts = [d * 0.12 + Vector((0, 0, 0.2)), d * (0.12 + L * 0.45) + Vector((0, 0, 0.08)), d * (0.12 + L) + Vector((0, 0, 0.02))]
        if lod == 2:
            pts = [pts[0], pts[2]]
        N.branch(f'Root_{k}', pts, 0.1, 0.02, {0: 7, 1: 5, 2: 4}[lod], 'Bark')
    if lod == 0:
        nmoss = 3 if VAR != 'V01' else 1
        for k in range(nmoss):
            a = r.uniform(0, 2 * math.pi)
            G.box(f'Moss_{k}', (0.26, 0.1, 0.04), (0, 0, 0), 'Moss', 'x', bevel=0.02, segs=2,
                  mat=G.T(0.32 * math.cos(a), 0.32 * math.sin(a), 0.16) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Rotation(0.25, 4, 'Y'))
        if VAR != 'V01':
            for k in range(3 if VAR == 'V03' else 1):
                a = 1.2 + k * 0.5
                z = 0.32 + k * 0.08
                G.lathe(f'Bracket_{k}', [(0.0, 0.0), (0.1, -0.005), (0.11, 0.01), (0.07, 0.03), (0.0, 0.035)], 10,
                        G.T(0.23 * math.cos(a), 0.23 * math.sin(a), z) @ Matrix.Diagonal((1.0, 0.6, 1.0, 1.0)), 'Fungus')
