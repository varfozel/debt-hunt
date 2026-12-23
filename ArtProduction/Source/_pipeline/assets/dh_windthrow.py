# DH_WINDTHROW | Windthrow storm fall (NEW). Target 2.4 x 1.95 x 5.6 (Unity), long axis Unity Z (model Y).
# Overturned root fan (disc of roots + hanging earth) at -Y, broken trunk lying toward +Y with snapped end.
import math, random
import bmesh
from mathutils import Matrix, Vector, noise
import dh_geo as G
import dh_materials as DM
import nature_common as N

ASSET_ID = 'DH_WINDTHROW'
NAME = 'Windthrow'
SEED = 457
TEX_SIZE = 2048
FIT_MAX = 0.12
SLOTS = ['Bark', 'Soil', 'Moss']
FINISH_TO_SLOT = {'Bark': 'Bark', 'Heartwood': 'Bark', 'Root': 'Bark', 'Soil': 'Soil', 'Stone': 'Soil', 'Moss': 'Moss',
                  'BarkMoss': 'Moss'}
CAPS = {'LOD0': 2100, 'LOD1': 650, 'LOD2': 118}
SPEC_DIMS_UNITY = [2.4, 1.95, 5.6]
ORIGINAL_GLB = None
OVERLAY_BOX = (2.4, 5.6, 1.95)
COLLIDERS = []
ANCHORS = {'RootFlareCentre': ((0.0, -2.35, 0.95), 'root flare centre')}
NOTES = ['Root plate stands at the -Z end, trunk lies along +Z; hanging earth clods and embedded stones.']
INTEGRATION = ['New placement by the integrator (Danger edge), outside trail and patrol line.']
VARIANT_NOTES = {'V01': ['Fresh fall, earth still dark and wet.'], 'V02': ['Old fall: moss-covered trunk, eroded root plate, snapped trunk segment.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def materials():
    m = N.bark_mats()
    m['Root'] = DM.wood('SRC_Root', '#4a3a2c', '#2a2018', '#5a5248', 30.0, rough=(0.8, 0.95), weather_amt=0.2)
    m['Soil'] = DM.stone('SRC_Soil', base='#3a2a1e' if VAR == 'V01' else '#4a3a2a', rough=(0.6, 0.9))
    m['Stone'] = DM.stone('SRC_Stone', base='#7a776e')
    m['Moss'] = DM.leafmat('SRC_Moss', '#4a6a24', '#6a7a34', rough=(0.7, 0.95))
    return m


def root_plate(lod, r):
    # roughly elliptical earth disc standing on edge (in XZ plane), lumpy
    bm = bmesh.new()
    segs = {0: 16, 1: 10, 2: 6}[lod]
    rings = {0: 3, 1: 2, 2: 1}[lod]
    c = Vector((0.0, -2.4, 0.95))
    rx, rz = 1.15, 0.95
    th = 0.35 if VAR == 'V01' else 0.25
    front, back = [], []
    for side, lst in ((-1, front), (1, back)):
        centre = bm.verts.new(c + Vector((0, side * th / 2, 0)))
        rr = []
        for i in range(1, rings + 1):
            t = i / rings
            ring = []
            for k in range(segs):
                a = 2 * math.pi * k / segs
                n = noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, side + VAR.__len__())))
                rad = t * (1 + 0.15 * n)
                p = c + Vector((rx * rad * math.cos(a), side * th / 2 * (1 - 0.4 * t * t) + 0.08 * n * t,
                                rz * rad * math.sin(a)))
                p.z = max(0.0, p.z)
                ring.append(bm.verts.new(p))
            rr.append(ring)
        for k in range(segs):
            f = [centre, rr[0][k], rr[0][(k + 1) % segs]]
            bm.faces.new(f if side > 0 else f[::-1])
        for i in range(rings - 1):
            for k in range(segs):
                f = [rr[i][k], rr[i + 1][k], rr[i + 1][(k + 1) % segs], rr[i][(k + 1) % segs]]
                bm.faces.new(f if side > 0 else f[::-1])
        lst.append(rr[-1])
    fr, bk = front[0][-1] if False else front[0], back[0]
    for k in range(segs):
        bm.faces.new([fr[k], fr[(k + 1) % segs], bk[(k + 1) % segs], bk[k]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return G._finalize('RootPlate', bm, 'Soil', 'x')


def build(lod):
    r = random.Random(59 + int(VAR[1:]))
    root_plate(lod, r)
    seg = {0: 10, 1: 7, 2: 5}[lod]
    fin = 'BarkMoss' if VAR == 'V02' else 'Bark'
    # trunk from the plate toward +Y, lying on the ground, broken end
    tr = 0.28
    pts = [(0.0, -2.25, 0.62), (0.05, -1.2, 0.34), (0.1, 0.4, tr), (0.12, 2.65, tr * 0.9)]
    if lod == 2:
        pts = [pts[0], pts[3]]
    if VAR == 'V02' and lod < 2:
        N.branch('Trunk', pts[:3], tr * 1.05, tr * 0.95, seg, fin, torn=3 if lod == 0 else None)
        N.branch('TrunkPiece', [(0.35, 1.0, 0.22), (0.5, 2.7, 0.2)], 0.22, 0.19, seg, fin, torn=4 if lod == 0 else None)
    else:
        N.branch('Trunk', pts, tr * 1.05, tr * 0.8, seg, fin, torn=3 if lod == 0 else None)
    # roots sticking out of the plate (front face, toward -Y)
    nr = {0: 12, 1: 6, 2: 0}[lod]
    for k in range(nr):
        a = 2 * math.pi * k / nr + r.uniform(-0.2, 0.2)
        base = Vector((0.75 * math.cos(a), -2.55, 0.95 + 0.62 * math.sin(a)))
        out = Vector((1.25 * math.cos(a), -2.65 - r.uniform(0.0, 0.15), 0.95 + 1.0 * math.sin(a)))
        out.z = max(0.04, out.z)
        tip = out + Vector((r.uniform(-0.1, 0.1), -0.08, -0.15))
        tip.z = max(0.02, tip.z)
        N.branch(f'Root_{k}', [base, out, tip], 0.05, 0.01, {0: 5, 1: 4}[lod], 'Root')
    if lod == 0:
        # hanging clods and embedded stones
        for k in range(6):
            a = r.uniform(math.pi * 1.1, math.pi * 1.9)
            c = (1.0 * math.cos(a) * 0.9, -2.5, max(0.08, 0.95 + 0.85 * math.sin(a)))
            N.rock(f'Clod_{k}', (c[0], c[1], c[2] - 0.08), (0.09, 0.07, 0.08), k + 1, sub=1, fin='Soil', flat_bottom=False)
        for k in range(4):
            a = r.uniform(0, 2 * math.pi)
            N.rock(f'Stone_{k}', (0.6 * math.cos(a), -2.6, 0.95 + 0.5 * math.sin(a)), (0.08, 0.06, 0.06), k + 7, sub=1,
                   fin='Stone', flat_bottom=False)
        # snapped branch stubs on the trunk
        for k in range(5):
            y = -1.6 + k * 0.75
            a = r.uniform(0.5, 2.6)
            base = Vector((0.06 + 0.25 * math.cos(a), y, 0.32 + 0.25 * math.sin(a)))
            N.branch(f'Stub_{k}', [base, base + Vector((0.3 * math.cos(a), 0.05, 0.3 * math.sin(a)))], 0.045, 0.03, 5, fin,
                     torn=20 + k)
