# DH_KIT_FENCE | KitFence transmitter security fence. Unity 3.0 x 1.85 x 0.12. Pipe frame with diamond wire infill.
# Wire is modelled as crossed thin ribbons (no alpha cutout needed); lower edge bent outward in places.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM

ASSET_ID = 'DH_KIT_FENCE'
NAME = 'KitFence'
SEED = 179
TEX_SIZE = 1024
SLOTS = ['Oxide', 'Iron']
FINISH_TO_SLOT = {'Oxide': 'Oxide', 'Iron': 'Iron', 'Wire': 'Iron'}
CAPS = {'LOD0': 920, 'LOD1': 290, 'LOD2': 44}
FIT_MAX = 0.08
SPEC_DIMS_UNITY = [3.0, 1.85, 0.12]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/KitFence.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [3.0, 1.85, 0.12], 'center': [0, 0.925, 0]}]
ANCHORS = {'EndPost_L': ((-1.5, 0, 0), 'end post seam X -1.5'), 'EndPost_R': ((1.5, 0, 0), 'end post seam X +1.5')}
NOTES = ['Diamond mesh built as crossed 3 mm ribbons instead of a cutout texture: reads at range without alpha sorting/cutoff cost. '
         'LOD2 replaces the mesh with a thin ribbon frame only (open silhouette preserved).']
INTEGRATION = ['Swap KitFence render mesh only; keep BoxCollider.']
VARIANT_NOTES = {'V02': ['B: wire torn and curled at one lower corner, a post leaning 2 deg, heavier rust.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    return {'Oxide': DM.paint('SRC_Oxide', '#4f5a56', chip_to='#824D36', chip_amt=1.8, rough=(0.55, 0.8)),
            'Iron': DM.iron('SRC_Iron', rust_amt=1.0 if VAR == 'V01' else 1.6),
            'Wire': DM.iron('SRC_Wire', '#7a8284', '#959c9e', rust_amt=0.8 if VAR == 'V01' else 1.5)}


def ribbon(name, p0, p1, w=0.004):
    """Two crossed quads along p0->p1 (visible from any side)."""
    import bmesh
    p0, p1 = Vector(p0), Vector(p1)
    d = (p1 - p0).normalized()
    a = d.cross(Vector((0, 1, 0))).normalized() * w / 2
    b = Vector((0, 1, 0)) * w / 2
    bm = bmesh.new()
    for off in (b,):
        vs = [bm.verts.new(p0 - off), bm.verts.new(p1 - off), bm.verts.new(p1 + off), bm.verts.new(p0 + off)]
        bm.faces.new(vs)
        vs2 = [bm.verts.new(v.co) for v in vs[::-1]]
        bm.faces.new(vs2)
    return G._finalize(name, bm, 'Wire', 'x')


def bend(z):
    # lower edge bent outward (toward -Y) below 0.3
    return -0.02 * max(0.0, (0.3 - z) / 0.3) ** 2


def build(lod):
    r = random.Random(5 if VAR == 'V01' else 6)
    segs = (12, 8, 4)[lod]
    lean = math.radians(2) if VAR == 'V02' else 0.0
    for s in (-1, 1):
        m = G.T(s * 1.44, 0, 0) @ Matrix.Rotation(lean * (s > 0), 4, 'Y')
        G.cyl(f'Post_{s}', 0.06, 1.85, segs, m @ G.T(0, 0, 0.925), 'Oxide', caps=(False, True) if lod < 2 else (False, False))
        if lod == 0:
            G.lathe(f'PostCap_{s}', [(0.0, 1.835), (0.059, 1.835), (0.06, 1.843), (0.05, 1.85), (0.0, 1.85)], 12, m, 'Oxide')
    for k, z in enumerate((0.16, 1.75)):
        G.cyl(f'Rail_{k}', 0.032, 2.76, (10, 6, 4)[lod], G.T(0, 0, z) @ G.RY90, 'Oxide', caps=(False, False))
    if lod == 2:
        G.box('MeshCard', (2.76, 0.004, 1.5), (0, 0, 0.955), 'Wire', 'x', drop=())
        return
    if lod == 0:
        for s in (-1, 1):
            for z in (0.16, 1.75, 0.95):
                G.box(f'Clamp_{s}{z}', (0.05, 0.115, 0.05), (s * 1.39, 0, z), 'Iron', 'x', bevel=0.006)
        G.cyl('MidRail', 0.022, 2.76, 8, G.T(0, 0.0, 0.95) @ G.RY90, 'Oxide', caps=(False, False))
    # diamond mesh between rails
    x0, x1, z0, z1 = -1.37, 1.37, 0.19, 1.72
    pitch = 0.10 if lod == 0 else 0.30
    n = int((x1 - x0 + (z1 - z0)) / pitch) + 1
    k = 0
    for d in (1, -1):
        for i in range(n):
            # line x = c + d*(z - z0)
            c = x0 - (z1 - z0) + i * pitch if d > 0 else x0 + i * pitch
            pts = []
            for z in (z0, z1):
                x = c + d * (z - z0)
                pts.append((x, z))
            # clip to rectangle
            (xa, za), (xb, zb) = pts
            def clip(xa, za, xb, zb):
                t0, t1 = 0.0, 1.0
                dx, dz = xb - xa, zb - za
                for p, q in ((-dx, xa - x0), (dx, x1 - xa), (-dz, za - z0), (dz, z1 - za)):
                    if abs(p) < 1e-9:
                        if q < 0:
                            return None
                        continue
                    t = q / p
                    if p < 0:
                        t0 = max(t0, t)
                    else:
                        t1 = min(t1, t)
                if t0 >= t1:
                    return None
                return (xa + dx * t0, za + dz * t0), (xa + dx * t1, za + dz * t1)
            c2 = clip(xa, za, xb, zb)
            if not c2:
                continue
            (ax, az), (bx, bz) = c2
            if VAR == 'V02' and lod == 0 and ax > 0.9 and az < 0.35 and bz < 0.5:
                continue        # torn corner
            ribbon(f'Wire_{k}', (ax, bend(az), az), (bx, bend(bz), bz), 0.004 if lod == 0 else 0.008)
            k += 1
    if VAR == 'V02' and lod == 0:
        # curled torn flap
        for j in range(5):
            a0 = j * 0.25
            G.tube(f'Curl_{j}', [(1.0 + 0.07 * j, -0.01, 0.2), (1.02 + 0.07 * j, -0.05, 0.28),
                                 (1.0 + 0.07 * j, -0.055, 0.34)], 0.002, 4, radius=0.03, fsegs=2, finish='Wire')
