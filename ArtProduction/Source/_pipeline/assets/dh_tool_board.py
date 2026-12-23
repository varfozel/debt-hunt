# DH_TOOL_BOARD | ToolBoard ranger wall kit. Unity 1.56 x 0.695 x 0.128. Flat backing in the wall plane (+Y back),
# hanging spanners, files, chisels, hand saw, hammer and pliers on pegs. Decorative only (no pickups).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_TOOL_BOARD'
NAME = 'ToolBoard'
SEED = 271
TEX_SIZE = 2048
SLOTS = ['Heartwood', 'Oak', 'Brass', 'Iron']
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'Handle': 'Oak', 'Brass': 'Brass', 'Iron': 'Iron',
                  'Steel': 'Iron', 'Rubber': 'Iron', 'Shadow': 'Heartwood'}
CAPS = {'LOD0': 2300, 'LOD1': 700, 'LOD2': 114}
SPEC_DIMS_UNITY = [1.56, 0.695, 0.128]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/ToolBoard.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [1.56, 0.695, 0.128], 'center': [0, 0.3475, 0]}]
ANCHORS = {'Hang_L': ((-0.62, 0.064, 0.66), 'upper hanging point'), 'Hang_R': ((0.62, 0.064, 0.66), 'upper hanging point')}
NOTES = ['Tool silhouettes painted as darker shadow outlines on the board (sun-faded around hung tools).']
INTEGRATION = ['Swap ToolBoard render mesh only; keep BoxCollider. Backing stays in the same wall plane.']
YB = 0.064 - 0.055      # board front face (model y): 55 mm board, back at +0.064


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.1),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0, weather_amt=0.1),
            'Handle': DM.wood('SRC_Handle', '#b8946a', '#6a4f38', '#8a8880', 20.0, rough=(0.4, 0.6), weather_amt=0.0),
            'Brass': DM.brass('SRC_Brass'), 'Iron': DM.iron('SRC_Iron'),
            'Steel': DM.iron('SRC_Steel', '#6e7578', '#8c9396', rust_amt=0.6), 'Rubber': DM.rubber('SRC_Rubber'),
            'Shadow': DM.wood('SRC_Shadow', '#5a4636', '#3a2a1e', '#5a5650', 8.0)}


def peg(name, x, z, lod):
    if lod == 0:
        G.cyl(name, 0.008, 0.073, 6, G.T(x, YB - 0.0365, z) @ G.RX90, 'Brass', caps=(False, True))


def spanner(name, x, z, L, lod):
    # flat open-ended spanner hanging from its ring
    w = 0.018 + L * 0.03
    pts = [(-w / 2, 0.0), (w / 2, 0.0), (w / 2, -L), (-w / 2, -L)]
    G.box(name, (w, 0.006, L), (x, YB - 0.012, z - L / 2), 'Steel', 'z', bevel=0.002 if lod == 0 else 0)
    if lod == 0:
        jaw = [(-w * 1.1, 0), (w * 1.1, 0), (w * 1.1, -0.05), (w * 0.4, -0.05), (w * 0.4, -0.015), (-w * 0.4, -0.015),
               (-w * 0.4, -0.05), (-w * 1.1, -0.05)]
        G.prism(name + 'Jaw', [(x + a, z - L + b - 0.0) for a, b in jaw], 'y', YB - 0.015, YB - 0.009, 'Steel', 'z')
        G.cyl(name + 'Ring', w * 1.05, 0.006, 10, G.T(x, YB - 0.012, z + 0.005) @ G.RX90, 'Steel')


def build(lod):
    r = random.Random(7)
    # backing board with frame and cleats, shadow outlines
    G.box('Back', (1.56, 0.055, 0.695), (0, 0.064 - 0.0275 + 0.0275 - 0.0275, 0.3475), 'Heartwood', 'x',
          bevel=0.008 if lod == 0 else 0, segs=1)
    if lod == 2:
        G.box('Tools', (1.3, 0.04, 0.5), (0, YB - 0.02, 0.35), 'Steel', 'x', drop=((0, 1, 0),))
        return
    if lod == 0:
        for k, z in enumerate((0.03, 0.665)):
            G.box(f'FrameH_{k}', (1.56, 0.012, 0.06), (0, YB - 0.006, z), 'Oak', 'x', drop=((0, 1, 0),))
        for s in (-1, 1):
            G.box(f'FrameV_{s}', (0.06, 0.012, 0.575), (s * 0.75, YB - 0.006, 0.3475), 'Oak', 'z', drop=((0, 1, 0),))
    # chisels / screwdrivers (handles + steel)
    for k, x in enumerate((-0.6, -0.38, -0.16, 0.06, 0.28)):
        peg(f'Peg_{k}', x + 0.035, 0.46, lod)
        if lod == 0:
            G.box(f'ShadowA_{k}', (0.05, 0.001, 0.36), (x, YB - 0.0005, 0.30), 'Shadow', 'z', drop=((0, 1, 0),))
        G.lathe(f'Handle_{k}', [(0.0, 0.0), (0.016, 0.0), (0.02, 0.04), (0.018, 0.13), (0.014, 0.15), (0.0, 0.152)],
                (8, 5)[lod], G.T(x, YB - 0.03, 0.17), 'Handle')
        if k < 2:
            G.box(f'Blade_{k}', (0.03 if lod else 0.026, 0.006, 0.17), (x, YB - 0.03, 0.42), 'Steel', 'z',
                  bevel=0.002 if lod == 0 else 0)
        else:
            G.cyl(f'Shank_{k}', 0.004, 0.17, (6, 4)[lod], G.T(x, YB - 0.03, 0.405), 'Steel')
    # spanners
    for k, (x, L) in enumerate(((0.36, 0.16), (0.41, 0.2), (0.46, 0.24))):
        peg(f'SpPeg_{k}', x, 0.62, lod)
        spanner(f'Spanner_{k}', x, 0.62, L, lod)
    # hand saw hung by its grip
    m = G.T(0.6, YB - 0.012, 0.33) @ Matrix.Rotation(math.radians(-19), 4, 'Y')
    G.prism('SawBlade', [(-0.05, 0.2), (0.05, 0.2), (0.035, -0.22), (-0.02, -0.22)], 'y', -0.0015, 0.0015, 'Steel', 'z', mat=m)
    G.box('SawGrip', (0.11, 0.03, 0.09), (0, 0, 0), 'Handle', 'x', mat=m @ G.T(0.0, 0, 0.24),
          bevel=0.01 if lod == 0 else 0, segs=1)
    peg('SawPeg', 0.6, 0.6, lod)
    # hammer and pliers on the left
    G.lathe('HammerHandle', [(0.0, 0.0), (0.013, 0.0), (0.012, 0.18), (0.015, 0.26), (0.0, 0.265)], (8, 5)[lod],
            G.T(-0.68, YB - 0.03, 0.12), 'Handle')
    G.box('HammerHead', (0.11, 0.028, 0.03), (-0.68, YB - 0.03, 0.40), 'Iron', 'x', bevel=0.006 if lod == 0 else 0)
    if lod == 0:
        peg('HammerPeg', -0.68, 0.43, lod)
        for s in (-1, 1):
            G.tube(f'Plier_{s}', [(-0.5 + s * 0.004, YB - 0.02, 0.58), (-0.5 + s * 0.02, YB - 0.02, 0.48),
                                  (-0.5 + s * 0.03, YB - 0.02, 0.38)], 0.006, 6, radius=0.02, fsegs=2, finish='Rubber')
        G.box('PlierHead', (0.03, 0.012, 0.06), (-0.5, YB - 0.02, 0.6), 'Steel', 'z', bevel=0.004)
        peg('PlierPeg', -0.5, 0.63, lod)
        # hanging cleats on the back face
        for s in (-1, 1):
            G.box(f'Cleat_{s}', (0.08, 0.012, 0.05), (s * 0.62, 0.058, 0.66), 'Oak', 'x')
