# DH_KIT_LATTICE | KitLattice radio / lookout truss. Unity 3.15 x 3.0 x 3.15. Galvanized angle legs at the four
# corners, X-braced faces, top/bottom struts, gussets and bolt rows. Open centre; stacks every 3 m.
import math
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_LATTICE'
NAME = 'KitLattice'
SEED = 181
MODE = 'trim'
SLOTS = ['Iron', 'Oxide']
FINISH_TO_SLOT = {'Iron': 'Iron', 'Oxide': 'Oxide'}
CAPS = {'LOD0': 1450, 'LOD1': 480, 'LOD2': 180}
SPEC_DIMS_UNITY = [3.15, 3.0, 3.15]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitLattice.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 3.0, 0.14], 'center': [0, 1.5, -1.5]},
             {'type': 'BoxCollider', 'size': [0.14, 3.0, 3.0], 'center': [-1.5, 1.5, 0]},
             {'type': 'BoxCollider', 'size': [3.0, 3.0, 0.14], 'center': [0, 1.5, 1.5]},
             {'type': 'BoxCollider', 'size': [0.14, 3.0, 3.0], 'center': [1.5, 1.5, 0]}]
ANCHORS = {f'CornerSocket_{i}_{z}': ((sx * 1.5, sy * 1.5, z), 'corner socket for stacking') for i, (sx, sy) in
           enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]) for z in (0.0, 3.0)}
NOTES = ['Galvanized iron on the Iron tiling sheet, oxide-stained gussets on the Oxide sheet; corner sockets at Y 0 and 3 for nine-unit stacks.']
INTEGRATION = ['Swap KitLattice render mesh only; keep all four BoxColliders.']


def materials():
    return {'Iron': DM.iron('SRC_Iron', '#7c8486', '#949c9e', rust_amt=0.6),
            'Oxide': DM.paint('SRC_Oxide', '#6e7476', chip_to='#824D36', chip_amt=1.5)}


def angle_prof(w, t):
    return [(0, 0), (w, 0), (w, t), (t, t), (t, w), (0, w)]


def leg(name, sx, sy, lod):
    w, t = 0.15, 0.012
    prof = angle_prof(w, t)
    # outer corner at (sx*1.575, sy*1.575); flanges point inward
    pts = [(sx * (1.575 - x), sy * (1.575 - y)) for x, y in prof]
    if sx * sy < 0:
        pts = pts[::-1]
    if lod == 2:
        G.box(name, (0.15, 0.15, 3.0), (sx * 1.5, sy * 1.5, 1.5), 'Iron', 'z', drop=((0, 0, 1), (0, 0, -1)))
        return
    G.prism(name, pts, 'z', 0.0, 3.0, 'Iron', 'z', caps=(False, False))


def member(name, p0, p1, size, fin, lod):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    m = Matrix.Translation((p0 + p1) / 2) @ Vector((1, 0, 0)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    if lod == 0:
        w, t = size, 0.008
        prof = [(-w / 2, -w / 2), (w / 2, -w / 2), (w / 2, -w / 2 + t), (-w / 2 + t, -w / 2 + t), (-w / 2 + t, w / 2),
                (-w / 2, w / 2)]
        G.prism(name, [(y, z) for y, z in prof], 'x', -d.length / 2, d.length / 2, fin, 'x', mat=m, caps=(False, False))
    else:
        G.box(name, (d.length, size * 0.7, size * 0.7), (0, 0, 0), fin, 'x', mat=m, drop=((1, 0, 0), (-1, 0, 0)))


def build(lod):
    for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (-1, 1), (1, 1)]):
        leg(f'Leg_{i}', sx, sy, lod)
    c = 1.5
    faces = [('S', lambda u, z: (u, -c, z)), ('N', lambda u, z: (u, c, z)),
             ('W', lambda u, z: (-c, u, z)), ('E', lambda u, z: (c, u, z))]
    for nm, P in faces:
        # X braces
        if lod < 2:
            member(f'Brace_{nm}a', P(-1.42, 0.1), P(1.42, 2.9), 0.09, 'Iron', lod)
            member(f'Brace_{nm}b', P(1.42, 0.1), P(-1.42, 2.9), 0.09, 'Iron', lod)
        else:
            member(f'Brace_{nm}a', P(-1.42, 0.1), P(1.42, 2.9), 0.09, 'Iron', 1)
        for z in ((0.075, 2.925) if lod < 2 else (2.925,)):
            member(f'Strut_{nm}{z}', P(-1.43, z), P(1.43, z), 0.15 if lod < 2 else 0.12, 'Iron', lod)
        if lod == 0:
            # gussets at the brace ends and the X crossing; bolt rows
            for (u, z) in ((-1.38, 0.18), (1.38, 0.18), (-1.38, 2.82), (1.38, 2.82), (0, 1.5)):
                o = P(u, z)
                inward = Vector(P(0, 0)) - Vector((0, 0, 0))
                n = Vector((0, -1 if nm == 'S' else 1, 0)) if nm in 'SN' else Vector((-1 if nm == 'W' else 1, 0, 0))
                rot = Vector((0, 0, 1)).rotation_difference(n).to_matrix().to_4x4()
                G.box(f'Gusset_{nm}{u}{z}', (0.22, 0.22, 0.008), (0, 0, 0), 'Oxide', 'x',
                      mat=Matrix.Translation(Vector(o) + n * 0.004) @ rot @ Matrix.Rotation(math.pi / 4, 4, 'Z'),
                      drop=((0, 0, -1),))
                for j, (bu, bv) in enumerate(((-0.05, 0), (0.05, 0), (0, 0.05))):
                    G.cyl(f'Bolt_{nm}{u}{z}{j}', 0.011, 0.01, 6,
                          Matrix.Translation(Vector(o) + n * 0.013) @ rot @ G.T(bu, bv, 0), 'Iron', caps=(False, True))
