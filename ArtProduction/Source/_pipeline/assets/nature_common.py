# Shared nature builders: noisy rocks, tapered branches with torn ends, bark materials.
import math, random
import bmesh
from mathutils import Matrix, Vector, noise
import dh_geo as G
import dh_materials as DM


def bark_mats():
    return {'Bark': DM.wood('SRC_Bark', '#5a4a3c', '#2a2018', '#6a665e', 34.0, rough=(0.78, 0.95), weather_amt=0.5),
            'BarkMoss': DM.wood('SRC_BarkMoss', '#5a4a3c', '#2a2018', '#6a665e', 34.0, rough=(0.78, 0.95), weather_amt=0.4, moss=0.9),
            'Heartwood': DM.wood('SRC_Heartwood', '#c3a070', '#8a6844', '#9a9284', 18.0, weather_amt=0.15),
            'Rot': DM.wood('SRC_Rot', '#5a3a24', '#2a1a10', '#4a4034', 20.0, rough=(0.85, 0.98), weather_amt=0.2)}


def rock(name, c, size, seed, sub=2, fin='Granite', flat_bottom=True, strata=0.0):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in bm.verts:
        n = v.co.normalized()
        k = 1.0 + 0.22 * noise.noise(n * 1.6 + off) + 0.08 * noise.noise(n * 4.0 + off)
        p = Vector((n.x * size[0], n.y * size[1], n.z * size[2])) * k
        if strata:
            p.z = round(p.z / strata) * strata * 0.6 + p.z * 0.4
        v.co = p
    if flat_bottom:
        for v in bm.verts:
            if v.co.z < -size[2] * 0.3:
                v.co.z = -size[2] * 0.3
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector(c) + Vector((0, 0, size[2] * 0.3)))
    return G._finalize(name, bm, fin, 'x')


def branch(name, pts, r0, r1, segs, fin='Bark', torn=None, end_fin='Heartwood'):
    n = len(pts)
    radii = [r0 + (r1 - r0) * i / (n - 1) for i in range(n)]
    G.tube(name, pts, radii, segs, finish=fin, caps=torn is None)
    if torn is not None:
        # jagged torn end with pale core
        p = Vector(pts[-1])
        d = (Vector(pts[-1]) - Vector(pts[-2])).normalized()
        rnd = random.Random(torn)
        prof = [(r1, 0.0)]
        for k in range(1, 4):
            prof.append((r1 * (1 - k / 4), rnd.uniform(0.0, r1 * 1.8)))
        prof.append((0.0, r1 * 0.6))
        m = Matrix.Translation(p) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
        G.lathe(name + '_Torn', prof, segs, m, end_fin)
