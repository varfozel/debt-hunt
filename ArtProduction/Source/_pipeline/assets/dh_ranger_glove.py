# DH_RANGER_GLOVE | RangerGlove one mirrored first-person hand (right). Envelope ~0.182 x 0.242 x 0.461 (Unity),
# pivot at the wrist [0,0,0]; +Y dorsal (model +Z), +Z fingers (model +Y), thumb at -X. Submeshes sleeve / leather /
# trim in that order. Relaxed grip pose (fingers curled around a ~32 mm shaft), rolled canvas field sleeve to Z -0.305.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_RANGER_GLOVE'
NAME = 'RangerGlove'
SEED = 659
TEX_SIZE = 2048
PIVOT = 'free'
PIVOT_NOTE = 'Wrist at the origin: sleeve runs to Unity Z -0.305, fingertips to +0.156; dorsal +Y, thumb -X (right hand).'
FIT = False
DIM_WITHIN = True
SLOTS = ['Sleeve', 'Leather', 'Trim']
FINISH_TO_SLOT = {'Canvas': 'Sleeve', 'Cuff': 'Leather', 'Leather': 'Leather', 'Palm': 'Leather', 'Brass': 'Trim', 'Stitch': 'Trim'}
CAPS = {'LOD0': 6200, 'LOD1': 2600, 'LOD2': 760}
SPEC_DIMS_UNITY = [0.182, 0.242, 0.461]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.182, 0.461, 0.242)
COLLIDERS = []
ANCHORS = {'Wrist': ((0, 0, 0), 'wrist origin (PrototypeHands socket reference)'),
           'PalmGrip': ((0.0, 0.085, -0.035), 'palm grip axis centre (spear alignment check)')}
NOTES = ['Right hand only; the left is produced at runtime by X mirroring (PrototypeHands, scale .53) - no negative scale in the asset.',
         'No lightmap UV needed (rigid first-person mesh); UV1 still supplied.']
INTEGRATION = ['Replace the FieldGlove.Build runtime mesh with this static mesh (submesh order sleeve/leather/trim).',
               'Codex: confirm palm/spear alignment and that procedural sway is unchanged; test the X-mirrored left hand.']


def materials():
    return {'Canvas': DM.cloth('SRC_Canvas', '#5e5a3e', weave=240.0, rough=(0.6, 0.88), wear=0.7),
            'Cuff': DM.cloth('SRC_Cuff', '#3a3228', weave=120.0, rough=(0.7, 0.9)),
            'Leather': DM.cloth('SRC_Leather', '#6a4a30', weave=40.0, rough=(0.4, 0.7), wear=1.0, dirt='#2a1a10'),
            'Palm': DM.cloth('SRC_Palm', '#4a3020', weave=40.0, rough=(0.35, 0.6), wear=1.2, dirt='#2a1a10'),
            'Brass': DM.brass('SRC_Brass'), 'Stitch': DM.cloth('SRC_Stitch', '#c8b890', weave=900.0)}


def finger(name, base, d, lengths, radii, curl, side_axis, seg, lod):
    """Three-link finger as one tapered bent tube."""
    pts = [Vector(base)]
    radius = []
    dirv = Vector(d).normalized()
    ax = Vector(side_axis).normalized()
    for k, (L, r) in enumerate(zip(lengths, radii)):
        radius.append(r)
        dirv = Matrix.Rotation(curl[k], 3, ax) @ dirv
        pts.append(pts[-1] + dirv * L)
    radius.append(radii[-1] * 0.85)
    n = len(pts)
    G.tube(name, pts, radius, seg, finish='Leather', caps=True)
    # rounded fingertip
    tip = pts[-1]
    G.lathe(name + 'Tip', [(radius[-1], 0.0), (radius[-1] * 0.7, radius[-1] * 0.6), (0.0, radius[-1] * 0.9)], seg,
            Matrix.Translation(tip) @ Vector((0, 0, 1)).rotation_difference(dirv).to_matrix().to_4x4(), 'Leather')
    return pts


def build(lod):
    seg = {0: 10, 1: 7, 2: 5}[lod]
    # palm: rounded block from the wrist (y 0) to the knuckles (y 0.095), thumb side -X
    o = G.box('Palm', (0.088, 0.1, 0.034), (0.0, 0.05, -0.002), 'Leather', 'y', bevel=0.014 if lod < 2 else 0.008,
              segs={0: 3, 1: 2, 2: 1}[lod])
    for v in o.data.vertices:
        v.co.z -= 0.006 * (v.co.y / 0.1)            # palm cups slightly
        v.co.x *= 1.0 + 0.1 * (v.co.y / 0.1)        # wider at the knuckles
    if lod < 2:
        G.box('PalmPad', (0.07, 0.07, 0.01), (0.0, 0.05, -0.02), 'Palm', 'y', bevel=0.004, segs=1)
    # fingers: index (x -0.03) .. little (x +0.033), curled around a shaft along X under the palm
    fx = [(-0.03, 0.046, 0.0105), (-0.01, 0.05, 0.011), (0.011, 0.047, 0.0105), (0.031, 0.038, 0.009)]
    for k, (x, L, r) in enumerate(fx):
        base = (x, 0.1, 0.0)
        curl = [math.radians(-30), math.radians(-60), math.radians(-55)]
        finger(f'Finger_{k}', base, (0, 1, 0), (L, L * 0.65, L * 0.5), (r, r * 0.92, r * 0.85), curl, (1, 0, 0), seg, lod)
        if lod == 0:
            G.cyl(f'Knuckle_{k}', r * 1.05, 0.012, seg, G.T(x, 0.1, 0.004) @ G.RX90, 'Leather', caps=(False, False))
    # thumb from the -X side of the palm, wrapping under
    finger('Thumb', (-0.042, 0.03, -0.006), (-0.6, 0.75, -0.3), (0.035, 0.03, 0.025), (0.013, 0.012, 0.011),
           [math.radians(15), math.radians(-30), math.radians(-35)], (0.3, 0.2, 1.0), seg, lod)
    # cuff (ribbed knit) and wrist strap with brass tab
    nr = {0: 6, 1: 3, 2: 1}[lod]
    for k in range(nr):
        y = -0.008 - k * (0.07 / max(1, nr))
        G.cyl(f'CuffRib_{k}', 0.047 if k % 2 == 0 else 0.045, 0.07 / max(1, nr), seg + 4, G.T(0, y, 0.0) @ G.RX90 @
              Matrix.Diagonal((1.0, 0.7, 1.0, 1.0)), 'Cuff', caps=(False, False))
    if lod < 2:
        G.cyl('Strap', 0.049, 0.014, seg + 4, G.T(0, 0.004, 0.0) @ G.RX90 @ Matrix.Diagonal((1.0, 0.72, 1.0, 1.0)), 'Leather',
              caps=(False, False))
        G.box('Tab', (0.022, 0.004, 0.016), (0.022, 0.004, 0.036), 'Brass', 'x', bevel=0.002 if lod == 0 else 0)
    if lod == 0:
        # stitch seams along the back of the hand
        for k, x in enumerate((-0.02, 0.0, 0.02)):
            G.box(f'Stitch_{k}', (0.002, 0.08, 0.002), (x, 0.055, 0.0165), 'Stitch', 'y')
    # rolled canvas field sleeve back to y -0.305
    G.tube('Sleeve', [(0, -0.07, 0), (0, -0.305, -0.01)], [0.05, 0.058], seg + 4, finish='Canvas', caps=False)
    if lod < 2:
        o = G.cyl('SleeveRoll', 0.057, 0.028, seg + 4, G.T(0, -0.085, 0.0) @ G.RX90, 'Canvas', caps=(False, False))
        for v in o.data.vertices:
            v.co.x *= 1.04
        G.lathe('SleeveEnd', [(0.0, 0.0), (0.058, 0.0)], seg + 4, G.T(0, -0.305, -0.01) @ G.RX90, 'Canvas')
