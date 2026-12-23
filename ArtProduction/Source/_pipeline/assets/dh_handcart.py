# DH_HANDCART | Handcart farm barrow (NEW). Target 1.4 x 1.18 x 2.64 (Unity), handles along Unity Z (model Y).
# Two spoked wheels on an iron axle, plank bed with side boards, long shafts with a cracked one, prop leg.
# V01 upright on both wheels; V02 one wheel collapsed (spokes broken, cart tipped onto the hub).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_HANDCART'
NAME = 'Handcart'
SEED = 379
TEX_SIZE = 2048
FIT_MAX = 0.1
SLOTS = ['Oak', 'Iron']
FINISH_TO_SLOT = {'Oak': 'Oak', 'Heartwood': 'Oak', 'Iron': 'Iron'}
CAPS = {'LOD0': 4200, 'LOD1': 1300, 'LOD2': 235}
SPEC_DIMS_UNITY = [1.4, 1.18, 2.64]
ORIGINAL_GLB = None
OVERLAY_BOX = (1.4, 2.64, 1.18)
COLLIDERS = []
ANCHORS = {'Axle_L': ((-0.66, 0.35, 0.5), 'axle end / hub (wheels about X, fixed)'),
           'Axle_R': ((0.66, 0.35, 0.5), 'axle end / hub'), 'ShaftTip_L': ((-0.3, -1.32, 0.3), 'shaft tip'),
           'ShaftTip_R': ((0.3, -1.32, 0.3), 'shaft tip')}
NOTES = ['Handles along Unity Z; fits inside one 3 m bay.']
INTEGRATION = ['New placement by the integrator (Settlement or Shed).']
VARIANT_NOTES = {'V01': ['Upright on both wheels and the prop leg.'], 'V02': ['Collapsed right wheel: broken spokes, cart tipped onto the hub.']}
VAR = 'V01'
DIM_WITHIN = False
TIP = math.radians(18.5)       # V02 lean that brings the bare right hub down to the ground
PIV = Vector((-0.62, 0.35, 0.0))
TIP_M = Matrix.Translation(PIV) @ Matrix.Rotation(TIP, 4, 'Y') @ Matrix.Translation(-PIV)
BASE_ANCHORS = dict(ANCHORS)


def set_variant(v):
    global VAR, DIM_WITHIN, ANCHORS
    VAR = v
    DIM_WITHIN = v == 'V02'
    ANCHORS = {k: (tuple(TIP_M @ Vector(p)), n) if v == 'V02' else (p, n) for k, (p, n) in BASE_ANCHORS.items()}


def materials():
    return {'Oak': DM.wood('SRC_Oak', '#9a7a58', '#5e4532', '#8a8880', 11.0, weather_amt=0.6),
            'Heartwood': DM.wood('SRC_Heartwood', '#8a6a4c', '#4a3626', '#7b7a74', 8.0, weather_amt=0.5),
            'Iron': DM.iron('SRC_Iron', rust_amt=1.3)}


HUB = [(0.0, -0.09), (0.05, -0.09), (0.07, -0.05), (0.075, 0.0), (0.07, 0.05), (0.05, 0.09), (0.0, 0.09)]


def _rim(prefix, m, seg, R=0.5):
    G.lathe(f'{prefix}Tyre', [(R - 0.01, -0.03), (R, -0.03), (R, 0.03), (R - 0.01, 0.03)], seg, m, 'Iron')
    G.lathe(f'{prefix}Felloe', [(R - 0.07, -0.028), (R - 0.01, -0.028), (R - 0.01, 0.028), (R - 0.07, 0.028)], seg, m, 'Heartwood')

def tip_cart(lod):
    """V02: lean the whole cart onto the bare hub, then lay the shed rim flat on the ground beneath it."""
    objs = list(G.STATE['col'].objects)
    for o in objs:
        o.data.transform(TIP_M)
    mz = min(v.co.z for o in objs for v in o.data.vertices)
    if mz < 0:
        for o in objs:
            o.data.transform(Matrix.Translation((0, 0, -mz)))
    m = G.T(0.10, 0.35, 0.03)
    if lod == 2:
        G.lathe('ShedRim', [(0.43, 0.03), (0.5, 0.03), (0.5, -0.03)], 8, m, 'Heartwood')
    else:
        _rim('Shed', m, (24, 12)[lod])


def wheel(prefix, x, broken, lod):
    R = 0.5
    seg = (24, 12, 8)[lod]
    m = G.T(x, 0.35, R) @ G.RY90
    # felloe ring (wood) + iron tyre
    if not broken:
        _rim(prefix, m, seg)
    G.lathe(f'{prefix}Hub', HUB, (12, 8, 6)[lod], m, 'Heartwood')
    ns = (10, 6, 0)[lod]
    for k in range(ns):
        a = 2 * math.pi * k / ns
        if broken and math.sin(a) < -0.01:
            continue        # lower spokes are gone: the hub sits on the ground
        if broken and k % 3 != 1:
            ln = 0.12
        else:
            ln = R - 0.13
        p0 = Vector((0, 0.06 * math.cos(a), 0.06 * math.sin(a)))
        p1 = Vector((0, (0.06 + ln) * math.cos(a), (0.06 + ln) * math.sin(a)))
        G.tube(f'{prefix}Spoke{k}', [m @ Vector((p0.z, p0.y, 0)) if False else Vector((x, 0.35 + p0.y, R + p0.z)),
                                     Vector((x, 0.35 + p1.y, R + p1.z))], 0.016, (6, 4)[lod], finish='Oak')


def build(lod):
    r = random.Random(5)
    tip = VAR == 'V02'
    leg = (0.20, 0.38) if tip else (0.36, 0.30)      # V02: prop leg snapped short (length, centre z)
    if lod == 2:
        for s in ((-1,) if tip else (-1, 1)):
            G.cyl(f'Wheel_{s}', 0.5, 0.06, 8, G.T(s * 0.62, 0.35, 0.5) @ G.RY90, 'Heartwood', caps=(True, True))
        for s in (-1, 1):
            G.box(f'Shaft_{s}', (0.06, 2.57, 0.06), (s * 0.36, -0.035, 0.55), 'Heartwood', 'y', drop=((0, 1, 0), (0, -1, 0)),
                  rot=Matrix.Rotation(math.radians(7.5), 4, 'X'))
            G.box(f'Side_{s}', (0.03, 1.3, 0.48), (s * 0.45, 0.45, 0.94), 'Oak', 'y')
        G.box('Bed', (0.9, 1.3, 0.05), (0, 0.45, 0.70), 'Oak', 'y')
        G.box('PropLeg', (0.05, 0.05, leg[0]), (0, -0.55, leg[1]), 'Heartwood', 'z', drop=((0, 0, -1), (0, 0, 1)))
        if tip:
            tip_cart(lod)
        return
    for s in (-1, 1):
        wheel(f'W{s}_', s * 0.62, VAR == 'V02' and s > 0, lod)
    G.cyl('Axle', 0.025, 1.4, 8, G.T(0, 0.35, 0.5) @ G.RY90, 'Iron')
    # shafts (long, along Y), one cracked
    for s in (-1, 1):
        pts = [(s * 0.42, 1.25, 0.72), (s * 0.40, 0.35, 0.6), (s * 0.33, -0.6, 0.48), (s * 0.3, -1.32, 0.38)]
        G.tube(f'Shaft_{s}', pts, 0.032, (8, 5, 4)[lod], radius=0.3, fsegs=3 if lod == 0 else 1, finish='Heartwood', caps=True)
        if lod == 0 and s > 0:
            G.box('ShaftCrack', (0.008, 0.25, 0.012), (0.36, -0.75, 0.47 + 0.03), 'Iron', 'y') if False else \
                G.tube('ShaftBinding', [(0.33 + 0.036 * math.cos(a), -0.62 + 0.01 * a, 0.48 + 0.036 * math.sin(a))
                                        for a in [2 * math.pi * k / 10 for k in range(31)]], 0.003, 3, finish='Iron')
    # bed: plank floor on cross bearers, sides and tailboard
    zb = 0.70
    for k, y in enumerate((-0.05, 0.45, 0.95)):
        G.box(f'Bearer_{k}', (0.92, 0.07, 0.06), (0, y, zb - 0.04), 'Heartwood', 'x')
    nb = 6 if lod < 2 else 1
    for k in range(nb):
        x = -0.4 + k * 0.8 / max(1, nb - 1) if nb > 1 else 0.0
        w = 0.8 / nb if nb > 1 else 0.86
        G.box(f'Floor_{k}', (w - 0.006 if nb > 1 else w, 1.3, 0.025), (x if nb > 1 else 0, 0.45, zb), 'Oak', 'y',
              bevel=0.003 if lod == 0 else 0, sel='y')
    for s in (-1, 1):
        G.box(f'Side_{s}', (0.03, 1.3, 0.28), (s * 0.45, 0.45, zb + 0.15), 'Oak', 'y', bevel=0.004 if lod == 0 else 0, sel='y')
        if lod < 2:
            for k, y in enumerate((-0.15, 1.05)):
                G.box(f'Stake_{s}{k}', (0.05, 0.05, 0.52), (s * 0.48, y, zb + 0.22), 'Heartwood', 'z')
    G.box('TailBoard', (0.9, 0.03, 0.28), (0, 1.115, zb + 0.15), 'Oak', 'x', bevel=0.004 if lod == 0 else 0, sel='x')
    G.box('FrontBoard', (0.9, 0.03, 0.22), (0, -0.215, zb + 0.12), 'Oak', 'x')
    # prop leg under the front
    G.box('PropLeg', (0.05, 0.05, leg[0]), (0, -0.55, leg[1]), 'Heartwood', 'z', drop=((0, 0, -1),) if not tip else ())
    if lod == 0:
        for s in (-1, 1):
            for k, y in enumerate((0.0, 0.9)):
                G.box(f'Strap_{s}{k}', (0.006, 0.05, 0.3), (s * 0.4665, y, zb + 0.14), 'Iron', 'z')
    if tip:
        tip_cart(lod)
