# DH_LOOT_SWAMP_ARTIFACT | Loot_SwampArtifact bog relic. Envelope 0.34 cube, centred pivot. Upright broken engraved
# stone annulus with a mineral vein, tarnished brass prongs, dark centre, peat clinging to the lower rim; restrained
# cold-glow channels in the engraving (emission mask).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
from loot_common import *

ASSET_ID = 'DH_LOOT_SWAMP_ARTIFACT'
NAME = 'Loot_SwampArtifact'
SEED = 631
TEX_SIZE = 1024
EMISSION = True
SLOTS = ['Mat_Loot_SwampArtifact']
FINISH_TO_SLOT = {k: 'Mat_Loot_SwampArtifact' for k in ('Stone', 'Vein', 'Brass', 'Peat', 'Glow')}
CAPS = {'LOD0': 2300, 'LOD1': 700, 'LOD2': 142}
SPEC_DIMS_UNITY = [0.34, 0.34, 0.34]
ORIGINAL_GLB = None
OVERLAY_BOX = (0.34, 0.34, 0.34)
COLLIDERS = [{'type': 'BoxCollider', 'size': [0.34, 0.34, 0.34], 'center': [0, 0, 0]}]
ANCHORS = {'LowerRim': ((0.0, 0.0, -0.14), 'lower rim (metadata grip)')}
NOTES = ['Ring stands upright in the XZ plane (faces -Z Unity); broken segment missing at upper right; glow restricted to grooves.']


def materials():
    return {'Stone': DM.stone('SRC_Stone', base='#4a4e4a', rough=(0.6, 0.85)), 'Vein': DM.stone('SRC_Vein', base='#b8b4a0', rough=(0.3, 0.5)),
            'Brass': DM.brass('SRC_Brass'), 'Peat': DM.stone('SRC_Peat', base='#2a2018', rough=(0.5, 0.8)),
            'Glow': DM.glass('SRC_Glow', '#1a3a40', '#4ab8c8')}


def build(lod):
    import bmesh
    R, rr, th = 0.15, 0.085, 0.07
    seg = {0: 40, 1: 20, 2: 10}[lod]
    gap = (math.radians(25), math.radians(70))     # broken segment
    bm = bmesh.new()
    rings = []
    angs = [2 * math.pi * k / seg for k in range(seg + 1)]
    angs = [a for a in angs if not (gap[0] < a < gap[1])]
    angs = [gap[1]] + [a for a in angs if a > gap[1]] + [a for a in angs if a < gap[0]] + [gap[0]]
    for a in angs:
        c, s = math.cos(a), math.sin(a)
        jag = 0.0
        prof = [(R + jag, -th / 2), (R, th / 2), (rr, th / 2), (rr, -th / 2)]
        rings.append([bm.verts.new((rad * c, y, rad * s)) for rad, y in prof])
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        for k in range(4):
            bm.faces.new([a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]])
    # broken end faces (jagged)
    for idx in (0, len(rings) - 1):
        ring = rings[idx]
        f = bm.faces.new(ring if idx == 0 else ring[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if lod == 0:
        for v in bm.verts:
            v.co += Vector((math.sin(v.co.z * 80) * 0.002, math.sin(v.co.x * 70) * 0.002, 0))
    G._finalize('Ring', bm, 'Stone', 'x')
    if lod < 2:
        # engraved glow grooves (thin insets on the front face) + mineral vein across the ring
        n = 8 if lod == 0 else 4
        for k in range(n):
            a = gap[1] + 0.25 + k * (2 * math.pi - (gap[1] - gap[0]) - 0.5) / n
            m = G.T(0.118 * math.cos(a), -th / 2 - 0.0008, 0.118 * math.sin(a)) @ Matrix.Rotation(-a, 4, 'Y')
            G.box(f'Groove_{k}', (0.03, 0.002, 0.006), (0, 0, 0), 'Glow', 'x', mat=m, drop=((0, 1, 0),))
        G.box('Vein', (0.07, th + 0.002, 0.008), (0, 0, 0), 'Vein', 'x',
              mat=G.T(-0.115, 0, -0.03) @ Matrix.Rotation(0.6, 4, 'Y'))
    # brass prongs gripping the outer rim
    for k, a in enumerate((math.radians(110), math.radians(200), math.radians(320))[: (3 if lod < 2 else 2)]):
        base = Vector((R * math.cos(a), 0, R * math.sin(a)))
        out = Vector((math.cos(a), 0, math.sin(a)))
        G.tube(f'Prong_{k}', [base - out * 0.01 + Vector((0, -th / 2 - 0.004, 0)), base + out * 0.012 + Vector((0, -th / 2 - 0.004, 0)),
                              base + out * 0.012 + Vector((0, th / 2 + 0.004, 0)), base - out * 0.01 + Vector((0, th / 2 + 0.004, 0))],
               0.006, (5, 4, 3)[lod], radius=0.006 if lod == 0 else 0.0, fsegs=2, finish='Brass')
    # dark centre disc (recessed) and peat on the lower rim
    if lod < 2:
        G.cyl('Centre', rr, 0.01, (24, 12)[lod], G.T(0, 0.0, 0) @ G.RX90, 'Peat')
    if lod == 0:
        for k in range(5):
            a = math.radians(240 + k * 14)
            c = Vector(((R - 0.01) * math.cos(a), 0, (R - 0.01) * math.sin(a)))
            G.box(f'Peat_{k}', (0.04, th + 0.01, 0.025), (0, 0, 0), 'Peat', 'x', bevel=0.01, segs=1,
                  mat=Matrix.Translation(c) @ Matrix.Rotation(-a, 4, 'Y'))
