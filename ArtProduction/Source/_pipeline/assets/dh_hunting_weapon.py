# DH_HUNTING_WEAPON | HuntingWeapon forged hunting spear (pickup Visual). Envelope 0.06737 x 0.12604 x 0.96, centred,
# long axis Unity Z with the tip at +Z (model +Y). Honed leaf point with fullers, socket with cross rivets, hide binding
# over a dark ash shaft, iron butt cap, faint luminous edge (restrained ColdGlow mask on the bevel).
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_HUNTING_WEAPON'
NAME = 'HuntingWeapon'
SEED = 653
TEX_SIZE = 2048
EMISSION = True
DIM_WITHIN = True
FIT_MAX = 0.12
SLOTS = ['Mat_HuntingWeaponBody', 'Mat_HuntingWeaponCoil', 'Mat_HuntingWeaponBody_2', 'Mat_HuntingWeaponCoil_2']
FINISH_TO_SLOT = {'Steel': 'Mat_HuntingWeaponBody', 'Edge': 'Mat_HuntingWeaponCoil', 'Shaft': 'Mat_HuntingWeaponBody_2',
                  'Hide': 'Mat_HuntingWeaponCoil_2', 'Iron': 'Mat_HuntingWeaponBody'}
CAPS = {'LOD0': 3100, 'LOD1': 860, 'LOD2': 142}
SPEC_DIMS_UNITY = [0.06737, 0.12604, 0.96]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.06737, 0.96, 0.12604)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.16, 0.2, 0.96], 'center': [0, 0, 0]}]
ANCHORS = {'Tip': ((0.0, 0.48, 0.0), 'tip (+Z Unity)'), 'RearGrip': ((0.0, -0.25, 0.0), 'rear grip'),
           'Balance': ((0.0, 0.05, 0.0), 'balance point (metadata grip)')}
NOTES = ['Length 0.96 preserved exactly; blade is broad in Unity Y (0.126) and thin in X, matching the original envelope.',
         'Luminous edge is a thin emission strip on the bevel, no trails.']


def materials():
    return {'Steel': DM.iron('SRC_Steel', '#4a5052', '#5e6466', rust_amt=0.5), 'Iron': DM.iron('SRC_Iron', rust_amt=0.9),
            'Edge': DM.glass('SRC_Edge', '#8a9aa0', '#6ac8d8'),
            'Shaft': DM.wood('SRC_Shaft', '#3a2a1e', '#1e1610', '#4a4440', 30.0, rough=(0.4, 0.65), weather_amt=0.05),
            'Hide': DM.cloth('SRC_Hide', '#6a4a30', weave=60.0, rough=(0.5, 0.8), wear=0.8)}


def build(lod):
    s = (10, 7, 5)[lod]
    # shaft along +Y (model), slightly tapered
    G.tube('Shaft', [(0, -0.48, 0), (0, 0.18, 0)], [0.0145, 0.0125], s, finish='Shaft', caps=False)
    G.lathe('Butt', [(0.0, -0.48), (0.012, -0.48), (0.016, -0.47), (0.016, -0.43), (0.0145, -0.425)], s, G.RX90.inverted() @
            Matrix.Rotation(math.pi, 4, 'X') @ Matrix() if False else Matrix.Rotation(-math.pi / 2, 4, 'X') @ Matrix.Diagonal((1, 1, 1, 1)),
            'Iron') if False else \
        G.tube('Butt', [(0, -0.48, 0), (0, -0.43, 0)], [0.016, 0.0155], s, finish='Iron', caps=True)
    # socket with cross rivets
    G.tube('Socket', [(0, 0.15, 0), (0, 0.27, 0)], [0.016, 0.011], s, finish='Steel', caps=False)
    if lod == 0:
        for k, y in enumerate((0.175, 0.215)):
            G.cyl(f'Rivet_{k}', 0.004, 0.036, 6, G.T(0, y, 0) @ G.RY90, 'Iron')
    # leaf blade: profile in (y, z) broad in Unity Y (= model z), thin in X
    L0, L1 = 0.27, 0.48
    n = {0: 10, 1: 5, 2: 3}[lod]
    half = []
    for k in range(n + 1):
        t = k / n
        y = L0 + (L1 - L0) * t
        w = 0.063 * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.8 * (1 - 0.15 * t)
        half.append((y, w))
    outline = [(y, w) for y, w in half] + [(y, -w) for y, w in half[::-1][1:-1]]
    o = G.prism('Blade', [(z, y) for y, z in outline], 'x', -0.004, 0.004, 'Steel', 'y') if False else None
    import bmesh
    bm = bmesh.new()
    top = [bm.verts.new((0.0045, y, z)) for y, z in outline]
    midr = [bm.verts.new((0.0, y, z)) for y, z in [(y, 0.0) for y, w in half]]
    bot = [bm.verts.new((-0.0045, y, z)) for y, z in outline]
    nn = len(outline)
    # thin lens section: centre ridge (x=+-0.0045 on the spine), edges sharp at x=0
    for v, (y, z) in zip(top, outline):
        v.co.x = 0.0045 * (1 - min(1.0, abs(z) / 0.063)) + 0.0005
    for v, (y, z) in zip(bot, outline):
        v.co.x = -(0.0045 * (1 - min(1.0, abs(z) / 0.063)) + 0.0005)
    for i in range(nn):
        j = (i + 1) % nn
        bm.faces.new([top[i], top[j], bot[j], bot[i]])
    ft = bm.faces.new(top)
    fb = bm.faces.new(bot[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=[ft, fb])
    G._finalize('Blade', bm, 'Steel', 'y')
    if lod < 2:
        # luminous edge strips along both cutting edges (thin)
        for sgn in (-1, 1):
            pts = [(0.0, y, sgn * w * 0.985) for y, w in half[1:]]
            G.tube(f'Edge_{sgn}', pts, 0.0012, 3, finish='Edge', caps=False)
    # hide binding wraps
    if lod < 2:
        nw = 10 if lod == 0 else 4
        for k in range(nw):
            y = -0.18 + k * 0.022
            G.cyl(f'Wrap_{k}', 0.0168, 0.016, s, G.T(0, y, 0) @ Matrix.Rotation(-math.pi / 2, 4, 'X') @ Matrix.Rotation(0.15, 4, 'Y'),
                  'Hide', caps=(False, False))
    else:
        G.tube('Wrap', [(0, -0.19, 0), (0, 0.03, 0)], 0.017, s, finish='Hide', caps=False)
