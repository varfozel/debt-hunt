# DH_WOODSHED | Woodshed roadside wood store. Unity 4.136 x 3.113 x 2.574. Open front (-Y), slatted back (+Y),
# twin 22 deg tin roof on a ridge pole, uneven corner posts. V01 empty, V02 partly stocked with split billets.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import kit_common as K

ASSET_ID = 'DH_WOODSHED'
NAME = 'Woodshed'
SEED = 223
MODE = 'trim'
SPLASH = True
SLOTS = ['Oak', 'Heartwood', 'Iron', 'Oxide']
FINISH_TO_SLOT = {'Oak': 'Oak', 'OakMoss': 'Oak', 'Heartwood': 'Heartwood', 'HeartwoodMoss': 'Heartwood',
                  'Iron': 'Iron', 'Oxide': 'Oxide'}
CAPS = {'LOD0': 3800, 'LOD1': 1150, 'LOD2': 210}
SPEC_DIMS_UNITY = [4.136, 3.113, 2.574]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/Woodshed.glb'
COLLIDERS = [{'type': 'MeshCollider', 'note': 'existing MeshCollider mesh kept (open face and cavities)'}]
P = math.radians(22)
ANCHORS = {'LogFloor': ((0, 0, 0.10), 'log stack floor (bearers)'), 'Ridge': ((0, 0, 3.041), 'ridge pole axis')}
NOTES = ['Open face and the interior cavity are kept clear for the existing MeshCollider; roof is corrugated tin on the Oxide sheet with moss strips on timber.']
INTEGRATION = ['Swap Woodshed render mesh only; existing MeshCollider asset untouched.']
VARIANT_NOTES = {'V01': ['Empty bay.'], 'V02': ['Partly stocked: two rows of split billets on the bearers, a slumped end, one back slat missing.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = K.wood_mats('Oak', 'Heartwood', moss=True)
    m['Iron'] = DM.iron('SRC_Iron')
    m['Oxide'] = DM.paint('SRC_Oxide', '#7a3a24', chip_to='#5b6466', chip_amt=1.6)
    return m


def billet(name, x, y, z, ln, rr, r):
    # split quarter-round billet along X
    a0 = r.uniform(0, 2 * math.pi)
    pts = [(0.0, 0.0)] + [(rr * math.cos(a0 + t), rr * math.sin(a0 + t)) for t in
                           (0.0, math.pi / 6, math.pi / 3, math.pi / 2)]
    pts = [(y + a, z + b) for a, b in pts]
    return G.prism(name, pts, 'x', x - ln / 2, x + ln / 2, 'Oak', 'x')


def build(lod):
    r = random.Random(17 if VAR == 'V01' else 18)
    # posts (uneven: slight lean and height jitter, all feet on plane)
    for i, (sx, sy) in enumerate([(-1, -1), (-1, 1), (1, -1), (1, 1)]):
        lean = math.radians(r.uniform(-1.2, 1.2))
        m = G.T(sx * 1.764, sy * 0.864, 0) @ Matrix.Rotation(lean, 4, 'Y') @ G.T(0, 0, 1.134)
        G.box(f'Post_{i}', (0.124, 0.124, 2.268), (0, 0, 0), 'Heartwood', 'z', mat=m,
              bevel=0.012 if lod == 0 else 0, sel='z', drop=((0, 0, -1),))
    for s in (-1, 1):
        G.box(f'Plate_{s}', (3.84, 0.132, 0.178), (0, s * 0.864, 2.35), 'Heartwood', 'x', bevel=0.01 if lod == 0 else 0, sel='x')
        G.box(f'Tie_{s}', (0.114, 2.116, 0.153), (s * 1.764, 0, 2.503), 'Heartwood', 'y')
        if lod < 2:
            for sy in (-1, 1):
                G.box(f'Knee_{s}{sy}', (0.70, 0.10, 0.10), (0, 0, 0), 'Heartwood', 'x',
                      mat=G.T(s * 1.483, sy * 0.864, 2.031) @ Matrix.Rotation(math.radians(45 * s), 4, 'Y'))
    # ridge pole
    G.cyl('Ridge', 0.072, 4.136, (12, 8, 6)[lod], G.T(0, 0, 3.041) @ G.RY90, 'Heartwood', caps=(True, True), grain='z')
    # rafters + corrugated tin on both slopes
    for s in (-1, 1):
        def sm(along, off, x=0.0):
            # frame on slope: local x along X, local y down-slope, local z normal
            c = Vector((0, s * 0.631, 2.776))
            u = Vector((0, s * math.cos(P), -math.sin(P)))
            n = Vector((0, s * math.sin(P), math.cos(P)))
            p = c + u * along + n * off
            return G.T(x, p.y, p.z) @ Matrix.Rotation(-s * P, 4, 'X')
        if lod < 2:
            for k in range(5 if lod == 0 else 3):
                x = -1.8 + k * (3.6 / (4 if lod == 0 else 2))
                G.box(f'Rafter_{s}{k}', (0.07, 1.36, 0.10), (0, 0, 0), 'Heartwood', 'y', mat=sm(0.0, -0.01, x))
        # tin
        ribs = 16 if lod == 0 else 8 if lod == 1 else 0
        if ribs:
            pts = []
            pitch = 4.09 / ribs
            for k in range(ribs):
                a = -2.045 + k * pitch
                pts += [(a, 0.0), (a + pitch * 0.35, 0.0), (a + pitch * 0.5, 0.025), (a + pitch * 0.85, 0.025)]
            pts.append((2.045, 0.0))
            prof = [(x, z + 0.003) for x, z in pts] + [(x, z) for x, z in pts[::-1]]
            m = sm(0.0, 0.045)
            G.prism(f'Tin_{s}', prof, 'y', -0.68, 0.68, 'Oxide', 'x', mat=m)
        else:
            G.box(f'Tin_{s}', (4.09, 1.365, 0.03), (0, 0, 0), 'Oxide', 'x', mat=sm(0.0, 0.05))
    # slatted back wall (+Y) and open-sided ends with two rails
    nsl = 8 if lod == 0 else 4 if lod == 1 else 0
    for k in range(nsl):
        if VAR == 'V02' and k == 3 and lod == 0:
            continue
        z = 0.3 + k * (1.9 / max(1, nsl - 1))
        G.box(f'BackSlat_{k}', (3.47, 0.044, 0.134), (0, 0.905, z), 'Oak' if k % 3 else 'OakMoss', 'x',
              bevel=0.004 if lod == 0 else 0, sel='x')
    if lod == 2:
        G.box('BackWall', (3.47, 0.04, 2.0), (0, 0.905, 1.2), 'Oak', 'x', drop=((0, -1, 0),))
    if lod < 2:
        for s in (-1, 1):
            for k, z in enumerate((0.7, 1.5)):
                G.box(f'EndRail_{s}{k}', (0.05, 1.6, 0.12), (s * 1.80, 0, z), 'Oak', 'y')
    # log floor bearers
    for k, y in enumerate((-0.5, 0.0, 0.5)):
        G.box(f'Bearer_{k}', (3.4, 0.1, 0.1), (0, y, 0.05), 'Heartwood', 'x', drop=((0, 0, -1),))
    if lod < 2:
        G.box('FloorBoard', (3.4, 1.3, 0.025), (0, 0.0, 0.1125), 'Oak', 'x') if False else None
    if VAR == 'V02':
        n = 0
        rows = [(0.6, 3), (0.2, 3)] if lod == 0 else [(0.4, 2)]
        for yy, layers in rows:
            for layer in range(layers):
                xs = -1.55 + 0.11
                while xs < (1.6 if layer < 2 else 0.6):
                    rr = r.uniform(0.07, 0.1)
                    ln = r.uniform(0.38, 0.44)
                    if lod == 0:
                        billet(f'Billet_{n}', 0.0, xs, 0.1 + rr * 0.5 + layer * 0.16, ln, rr, r) if False else \
                            G.prism(f'Billet_{n}', [(xs + a, 0.1 + layer * 0.16 + b) for a, b in
                                                    [(0, 0), (rr * 1.6, 0), (rr * 1.3, rr * 1.2), (rr * 0.2, rr * 1.4)]],
                                    'y', yy - ln / 2, yy + ln / 2, 'Oak', 'y')
                    else:
                        pass
                    xs += rr * 1.7
                    n += 1
            if lod == 1:
                G.box(f'Stack_{yy}', (3.0, 0.42, 0.45), (-0.1, yy, 0.325), 'Oak', 'x')
        if lod == 2:
            G.box('Stack', (3.0, 0.8, 0.45), (-0.1, 0.4, 0.325), 'Oak', 'x', drop=((0, 0, -1),))
