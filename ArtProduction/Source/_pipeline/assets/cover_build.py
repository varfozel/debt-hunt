# Builders for the cover / understory patches (single-sided cards are NOT used: real blades and leaflets).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import veg_common as V


def tuft(r, n, spread, hmin, hmax, wmin, wmax, segs, bend, root_z, finish='Blade', centre=(0, 0), lean=0.35, fold=0.0):
    cx, cy = centre
    for k in range(n):
        a = r.uniform(0, 2 * math.pi)
        rr = spread * math.sqrt(r.random())
        base = (cx + rr * math.cos(a), cy + rr * math.sin(a), root_z)
        out = Vector((math.cos(a) + r.uniform(-0.4, 0.4), math.sin(a) + r.uniform(-0.4, 0.4), 0.0))
        if out.length < 1e-3:
            out = Vector((1, 0, 0))
        h = r.uniform(hmin, hmax)
        V.blade(f'{finish}_{k}', base, out.normalized(), h, r.uniform(wmin, wmax), finish, bend=bend * r.uniform(0.6, 1.3),
                segs=segs, both=False, fold=fold)


def diamond_leaf(name, p, d, L, W, finish, up=(0, 0, 1)):
    """Two-triangle flat leaf (single-sided, for the two-sided litter shader)."""
    import bmesh
    p = Vector(p)
    d = Vector(d).normalized()
    s = d.cross(Vector(up))
    if s.length < 1e-4:
        s = Vector((1, 0, 0))
    s.normalize()
    bm = bmesh.new()
    a = bm.verts.new(p)
    b = bm.verts.new(p + d * L * 0.45 + s * W / 2)
    c = bm.verts.new(p + d * L)
    e = bm.verts.new(p + d * L * 0.45 - s * W / 2)
    bm.faces.new([a, b, c, e])
    return G._finalize(name, bm, finish, 'x')


def frond(name, r, base, azim, length, width, pairs, elev, droop, finish='Frond', leaflet='Pinna', tear=0.0, rachis_w=0.012,
          segs=6, pinna_segs=1):
    """Fern frond: arching rachis strip + paired tapering pinnae (single-sided)."""
    import bmesh
    d = Vector((math.cos(azim), math.sin(azim), 0.0))
    pts = []
    for k in range(segs + 1):
        t = k / segs
        horiz = length * t * math.cos(elev * (1 - t)) 
        z = length * math.sin(elev) * t - droop * length * t * t
        pts.append(Vector(base) + d * horiz + Vector((0, 0, z)))
    side = d.cross(Vector((0, 0, 1))).normalized()
    bm = bmesh.new()
    rows = []
    for k, p in enumerate(pts):
        w = rachis_w * (1 - k / (segs + 1))
        rows.append((bm.verts.new(p - side * w / 2), bm.verts.new(p + side * w / 2)))
    for k in range(segs):
        a, b = rows[k], rows[k + 1]
        bm.faces.new([a[0], a[1], b[1], b[0]])
    G._finalize(name + '_Rachis', bm, finish, 'x')
    for j in range(pairs):
        t = 0.18 + 0.8 * j / max(1, pairs - 1)
        i = min(segs - 1, int(t * segs))
        u = t * segs - i
        p = pts[i].lerp(pts[i + 1], u)
        tang = (pts[i + 1] - pts[i]).normalized()
        Lp = width * math.sin(math.pi * min(1.0, t * 1.05)) * (1.0 - 0.3 * t) + 0.02
        for s in (-1, 1):
            if tear and r.random() < tear:
                continue
            dirp = (side * s * 0.85 + tang * 0.45 + Vector((0, 0, -0.15))).normalized()
            if pinna_segs == 0:
                bm2 = bmesh.new()
                w = Lp * 0.32
                v0 = bm2.verts.new(p - tang * w * 0.4)
                v1 = bm2.verts.new(p + tang * w * 0.6)
                v2 = bm2.verts.new(p + dirp * Lp + Vector((0, 0, -0.03 * Lp)))
                f = bm2.faces.new([v0, v1, v2] if s > 0 else [v1, v0, v2])
                G._finalize(f'{name}_P{j}{s}', bm2, leaflet, 'x')
            else:
                V.leaf(f'{name}_P{j}{s}', p, dirp, Lp, Lp * 0.32, leaflet, segs=pinna_segs, both=False, fold=0.1, curl=-0.1)
    return pts
