# DH_KIT_PORTAL | KitPortal paired service entrance. Modelling frame: metres, Z up, front -Y, width X.
# Clear opening 2.00 x 2.38 at X 0, no threshold lip. Hinge seats X +-.98 at heights .32 / 2.02.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_PORTAL'
NAME = 'KitPortal'
SEED = 11
TEX_SIZE = 2048
MODE = 'trim'
SPLASH = True
CALIBRATION = True
SLOTS = ['Heartwood', 'Oak', 'ShadowWood']           # existing KitPortal slot order
FINISH_TO_SLOT = {'Heartwood': 'Heartwood', 'Oak': 'Oak', 'ShadowWood': 'ShadowWood', 'Iron': 'ShadowWood'}
CAPS = {'LOD0': 840, 'LOD1': 320, 'LOD2': 60}
SPEC_DIMS_UNITY = [3.0, 3.0, 0.32]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitPortal.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.5, 3.0, 0.32], 'center': [-1.25, 1.5, 0]},
             {'type': 'BoxCollider', 'size': [0.5, 3.0, 0.32], 'center': [1.25, 1.5, 0]},
             {'type': 'BoxCollider', 'size': [2.0, 0.62, 0.32], 'center': [0, 2.69, 0]}]
ANCHORS = {
    'HingeSeat_L_Low': ((-0.98, 0.10, 0.32), 'proposed helper (pintle seat, source only)'),
    'HingeSeat_L_High': ((-0.98, 0.10, 2.02), 'proposed helper (pintle seat, source only)'),
    'HingeSeat_R_Low': ((0.98, 0.10, 0.32), 'proposed helper (pintle seat, source only)'),
    'HingeSeat_R_High': ((0.98, 0.10, 2.02), 'proposed helper (pintle seat, source only)'),
}
NOTES = [
    'Iron straps, bolts, shoes and pintles are baked into the shared atlas and ride the ShadowWood slot (no extra material slot).',
    'Texture correction: now uses the shared kit trim sheets (Textures/KIT_Shared, 683 px/m, 3 m period, phase-matched along the grain). Superseded unique atlas removed.',
    'Pintle pins sit at X +-0.98, Y(height) .32-.405 and 2.02-2.105, Z +0.10 (rear rebate side).',
]
INTEGRATION = ['Swap KitPortal render mesh only; keep the three BoxColliders.',
               'Base_0 copies need separate mapping.',
               'Confirm KitLeaf hinge pivot depth (Unity Z +0.10 assumed for pintle seat).']


def materials():
    return {'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0),
            'Oak': DM.wood('SRC_Oak', '#a17d54', '#5e4532', '#8a8880', 11.0),
            'ShadowWood': DM.wood('SRC_ShadowWood', '#4f3d31', '#221a15', '#5b5d5c', 7.0, (0.66, 0.86)),
            'Iron': DM.iron('SRC_Iron')}


FY, BY, T = -0.12, 0.12, 0.008


def _mirror(pts, s):
    return pts if s > 0 else [(-x, y) for x, y in pts][::-1]


def build(lod):
    keep_post = lambda co: co.z < 0.01 or abs(co.x) > 1.495 or co.z > 2.935 or abs(abs(co.x) - 1.10) < 0.003
    for s in (-1, 1):
        tag = 'L' if s < 0 else 'R'
        # heavy hewn posts (bottom hidden on support plane)
        if lod == 0:
            G.box(f'Post_{tag}', (0.40, 0.24, 2.94), (s * 1.30, 0, 1.47), 'Heartwood', 'z', bevel=0.022, segs=2,
                  sel='z', drop=((0, 0, -1),), jitter=0.0)
        elif lod == 1:
            G.box(f'Post_{tag}', (0.40, 0.24, 2.94), (s * 1.30, 0, 1.47), 'Heartwood', 'z', bevel=0.02, segs=1,
                  sel='z', drop=((0, 0, -1),))
        else:
            G.box(f'Post_{tag}', (0.40, 0.24, 2.94), (s * 1.30, 0, 1.47), 'Heartwood', 'z', drop=((0, 0, -1),))
        # rebated jamb liner: inner face |x| = 1.0, stop in front, rebate behind
        if lod < 2:
            prof = [(1.0, -0.145), (1.015, -0.16), (1.13, -0.16), (1.13, 0.16), (1.045, 0.16), (1.045, 0.04), (1.0, 0.04)]
            G.prism(f'JambLiner_{tag}', _mirror(prof, s), 'z', 0.0, 2.38, 'Oak', 'z', caps=(False, True))
        else:
            G.box(f'JambLiner_{tag}', (0.13, 0.32, 2.38), (s * 1.065, 0, 1.19), 'Oak', 'z',
                  drop=((0, 0, -1), (s, 0, 0), (0, 0, 1)))
        if lod < 2:
            # iron post shoe with bolts
            G.box(f'Shoe_{tag}', (0.404, 0.252, 0.13), (s * 1.298, 0, 0.065), 'Iron', 'x', drop=((0, 0, -1),))
        if lod == 0:
            for i, bx in enumerate((1.20, 1.40)):
                G.cyl(f'ShoeBolt_{tag}{i}', 0.014, 0.01, 6, G.T(s * bx, -0.126 - 0.005, 0.07) @ G.RX90, 'Iron',
                      r2=0.01, caps=(False, True))
        # T-straps over the post/header joint
        if lod < 2:
            hp = [(0.70, 2.695), (0.735, 2.655), (1.42, 2.655), (1.42, 2.735), (0.735, 2.735)]
            G.prism(f'StrapH_F_{tag}', _mirror(hp, s), 'y', FY - T, FY, 'Iron', 'x', caps=(True, False))
            vp = [(1.265, 2.655), (1.335, 2.655), (1.335, 2.20), (1.30, 2.165), (1.265, 2.20)]
            G.prism(f'StrapV_F_{tag}', _mirror(vp, s), 'y', FY - T, FY, 'Iron', 'z', caps=(True, False))
        if lod == 0:
            G.prism(f'StrapH_B_{tag}', _mirror(hp, s), 'y', BY, BY + T, 'Iron', 'x', caps=(False, True))
            for i, (bx, bz) in enumerate([(0.79, 2.695), (1.05, 2.695), (1.30, 2.695), (1.30, 2.45), (1.30, 2.24)]):
                G.cyl(f'Bolt_F_{tag}{i}', 0.016, 0.012, 6, G.T(s * bx, FY - T - 0.006, bz) @ G.RX90, 'Iron',
                      r2=0.011, caps=(False, True))
            for i, bx in enumerate((0.79, 1.05, 1.30)):
                G.cyl(f'Bolt_B_{tag}{i}', 0.016, 0.012, 6,
                      G.T(s * bx, BY + T + 0.006, 2.695) @ Matrix.Rotation(-math.pi / 2, 4, 'X'), 'Iron',
                      r2=0.011, caps=(False, True))
            for i, pz in enumerate((2.60, 2.86)):
                G.cyl(f'Peg_{tag}{i}', 0.017, 0.006, 6, G.T(s * 1.18, FY - 0.003, pz) @ G.RX90, 'Oak',
                      caps=(False, True), grain='y')
        # pintles = hinge seats
        if lod < 2:
            for k, zh in enumerate((0.32, 2.02)):
                if lod == 0:
                    G.box(f'PintlePlate_{tag}{k}', (0.008, 0.11, 0.13), (s * 1.041, 0.10, zh + 0.02), 'Iron', 'z',
                          drop=((s, 0, 0),))
                else:
                    G.box(f'PintlePlate_{tag}{k}', (0.07, 0.03, 0.05), (s * 1.01, 0.10, zh - 0.01), 'Iron', 'z',
                          drop=((s, 0, 0),))
                if lod == 0:
                    G.box(f'PintleArm_{tag}{k}', (0.06, 0.024, 0.024), (s * 1.007, 0.10, zh - 0.012), 'Iron', 'x',
                          drop=((s, 0, 0),))
                G.cyl(f'PintlePin_{tag}{k}', 0.011, 0.085, 8 if lod == 0 else 5,
                      G.T(s * 0.98, 0.10, zh + 0.0425), 'Iron', caps=(lod == 0, True))
    # head jamb: sloped drip top in front, rebate behind
    if lod < 2:
        G.prism('HeadJamb', [(-0.145, 2.38), (0.04, 2.38), (0.04, 2.425), (0.16, 2.425), (0.16, 2.52),
                             (-0.12, 2.52), (-0.16, 2.49), (-0.16, 2.395)], 'x', -1.13, 1.13, 'Oak', 'x',
                caps=(False, False))
        G.box('Header', (2.24, 0.24, 0.42), (0, 0, 2.73), 'ShadowWood', 'x', bevel=0.015 if lod == 0 else 0.0,
              segs=1, sel=lambda e: abs((e.verts[0].co - e.verts[1].co).normalized().x) > 0.99 and
              e.verts[0].co.z < 0, drop=((1, 0, 0), (-1, 0, 0)))
    else:
        G.box('Header', (2.24, 0.24, 0.56), (0, 0, 2.66), 'ShadowWood', 'x', drop=((1, 0, 0), (-1, 0, 0)))
    if lod < 2:
        G.box('TopPlate', (3.0, 0.32, 0.06), (0, 0, 2.97), 'Oak', 'x', bevel=0.012 if lod == 0 else 0.0, segs=1,
              sel=lambda e: abs((e.verts[0].co - e.verts[1].co).normalized().x) > 0.99 and e.verts[0].co.z < 0)
    else:
        G.box('TopPlate', (3.0, 0.32, 0.06), (0, 0, 2.97), 'Oak', 'x', drop=((0, 0, -1), (1, 0, 0), (-1, 0, 0)))


def extra_checks(obj):
    import numpy as np
    co = np.array([v.co[:] for v in obj.data.vertices])
    # clear opening: nothing inside |x|<1.0 below 2.38 except pintles (x>=0.969)
    m = (np.abs(co[:, 0]) < 0.965) & (co[:, 2] < 2.379) & (co[:, 2] > 0.0005)
    half = (np.abs(co[:, 0]) < 0.81) & (co[:, 2] > 0.12) & (co[:, 2] < 2.08)
    lip = (np.abs(co[:, 0]) < 0.99) & (co[:, 2] > 0.001) & (co[:, 2] < 0.05)
    return {'clear_opening_2x2.38': {'violating_verts': int(m.sum()), 'pass': int(m.sum()) == 0},
            'builder_half_box_clear': {'violating_verts': int(half.sum()), 'pass': int(half.sum()) == 0},
            'no_threshold_lip': {'pass': int(lip.sum()) == 0}}
