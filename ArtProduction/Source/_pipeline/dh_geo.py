# Debt Hunt geometry helpers: each call creates one named part object in the active build collection.
# Parts carry point attributes lpos (grain-aligned local coords, fibres along X) and seed, plus custom
# props "finish" (procedural surface) used for baking and slot remapping.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix

STATE = {'col': None, 'rng': random.Random(7), 'pid': 0}


def begin(col_name, seed=7):
    col = bpy.data.collections.get(col_name) or bpy.data.collections.new(col_name)
    if col.name not in bpy.context.scene.collection.children:
        bpy.context.scene.collection.children.link(col)
    STATE['col'] = col
    STATE['rng'] = random.Random(seed)
    return col


def rng():
    return STATE['rng']


GRAIN_PERM = {'x': (0, 1, 2), 'y': (1, 0, 2), 'z': (2, 0, 1)}


def _finalize(name, bm, finish, grain='x', mat=None, jitter=0.0, jitter_keep=None):
    if mat is not None:
        if mat.determinant() < 0:
            for f in bm.faces:
                f.normal_flip()
        bmesh.ops.transform(bm, matrix=mat, verts=bm.verts)
    # drop loose verts / edges
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context='VERTS')
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    STATE['col'].objects.link(o)
    o['finish'] = finish
    r = rng()
    seed = r.random()
    if jitter > 0:
        for v in me.vertices:
            if jitter_keep and jitter_keep(v.co):
                continue
            v.co += Vector((r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1))) * jitter
    tag_grain(o, grain, seed)
    STATE['pid'] += 1
    pa = me.attributes.new('pid', 'INT', 'POINT')
    for d in pa.data:
        d.value = STATE['pid']
    for p in me.polygons:
        p.use_smooth = True
    return o


def tag_grain(o, grain, seed=None, local=None):
    """Write lpos (grain-aligned coords). local: optional matrix mapping object coords to part-local."""
    me = o.data
    if seed is None:
        seed = rng().random()
    perm = GRAIN_PERM[grain]
    for nm in ('lpos', 'seed'):
        if nm in me.attributes:
            me.attributes.remove(me.attributes[nm])
    a = me.attributes.new('lpos', 'FLOAT_VECTOR', 'POINT')
    for i, v in enumerate(me.vertices):
        c = local @ v.co if local else v.co
        a.data[i].vector = (c[perm[0]] + seed * 31.0, c[perm[1]] + seed * 7.0, c[perm[2]] + seed * 3.0)
    s = me.attributes.new('seed', 'FLOAT', 'POINT')
    for d in s.data:
        d.value = seed


def _drop(bm, dirs):
    bm.normal_update()
    f = [f for f in bm.faces if any(f.normal.dot(Vector(d)) > 0.99 for d in dirs)]
    if f:
        bmesh.ops.delete(bm, geom=f, context='FACES_ONLY')


def box(name, size, loc=(0, 0, 0), finish='Oak', grain='x', bevel=0.0, segs=1, sel=None,
        drop=(), rot=None, mat=None, jitter=0.0):
    """sel: 'all', 'x','y','z' (edges parallel to axis) or a set of those, or callable(edge)."""
    sx, sy, sz = size
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
    if bevel > 0:
        if sel is None or sel == 'all':
            edges = list(bm.edges)
        elif callable(sel):
            edges = [e for e in bm.edges if sel(e)]
        else:
            axes = set(sel)
            def par(e):
                d = (e.verts[0].co - e.verts[1].co).normalized()
                return any(abs(d['xyz'.index(a)]) > 0.99 for a in axes)
            edges = [e for e in bm.edges if par(e)]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, profile=0.5, affect='EDGES', clamp_overlap=True)
    if drop:
        _drop(bm, drop)
    m = Matrix.Translation(loc)
    if rot:
        m = m @ rot
    if mat is not None:
        m = mat
    return _finalize(name, bm, finish, grain, m, jitter)


def cyl(name, r, h, segs=12, mat=Matrix(), finish='Iron', r2=None, caps=(True, True), bevel=0.0,
        bsegs=1, grain='z', base_at_zero=False):
    """Cylinder/cone along local Z centred (or base at z=0)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r,
                          radius2=(r if r2 is None else r2), depth=h)
    if bevel > 0:
        bm.normal_update()
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(60)]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=bsegs, profile=0.5, affect='EDGES', clamp_overlap=True)
    d = []
    if not caps[0]:
        d.append((0, 0, -1))
    if not caps[1]:
        d.append((0, 0, 1))
    if d:
        _drop(bm, d)
    if base_at_zero:
        bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0, 0, h / 2)))
    return _finalize(name, bm, finish, grain, mat)


def prism(name, pts, axis, a0, a1, finish='Oak', grain=None, caps=(True, True), mat=None, bevel=0.0, segs=1):
    """Extrude a 2D profile. axis 'x': pts=(y,z); 'y': pts=(x,z); 'z': pts=(x,y)."""
    bm = bmesh.new()

    def P(p, a):
        if axis == 'x':
            return Vector((a, p[0], p[1]))
        if axis == 'z':
            return Vector((p[0], p[1], a))
        return Vector((p[0], a, p[1]))
    A = [bm.verts.new(P(p, a0)) for p in pts]
    B = [bm.verts.new(P(p, a1)) for p in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([A[i], A[j], B[j], B[i]])
    ca = bm.faces.new(A[::-1])
    cb = bm.faces.new(B)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        bm.normal_update()
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(50)]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, profile=0.5, affect='EDGES', clamp_overlap=True)
    dl = []
    if not caps[0]:
        dl.append(ca)
    if not caps[1]:
        dl.append(cb)
    if dl and bevel == 0:
        bmesh.ops.delete(bm, geom=dl, context='FACES_ONLY')
    return _finalize(name, bm, finish, grain or axis, mat)


def lathe(name, prof, segs=16, mat=Matrix(), finish='Iron', grain='z'):
    """prof: list of (r, z) from bottom to top; r==0 makes a pole."""
    bm = bmesh.new()
    rings = []
    for r, z in prof:
        if r <= 1e-6:
            rings.append([bm.verts.new((0, 0, z))])
        else:
            rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / segs), r * math.sin(2 * math.pi * i / segs), z))
                          for i in range(segs)])
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1 and len(b) == 1:
            continue
        if len(a) == 1:
            for i in range(segs):
                bm.faces.new([a[0], b[i], b[(i + 1) % segs]])
        elif len(b) == 1:
            for i in range(segs):
                bm.faces.new([a[i], a[(i + 1) % segs], b[0]][::-1])
        else:
            for i in range(segs):
                j = (i + 1) % segs
                bm.faces.new([a[i], a[j], b[j], b[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finalize(name, bm, finish, grain, mat)


def _fillet(pts, radius, fsegs, closed):
    pts = [Vector(p) for p in pts]
    n = len(pts)
    out = []
    rng_i = range(n) if closed else range(n)
    for i in rng_i:
        p = pts[i]
        if not closed and (i == 0 or i == n - 1):
            out.append(p)
            continue
        a = pts[i - 1]
        c = pts[(i + 1) % n]
        d1 = (a - p).normalized()
        d2 = (c - p).normalized()
        ang = d1.angle(d2)
        if radius <= 0 or ang > math.radians(175):
            out.append(p)
            continue
        t = radius / math.tan(ang / 2)
        t = min(t, (a - p).length * 0.49, (c - p).length * 0.49)
        p1 = p + d1 * t
        p2 = p + d2 * t
        for k in range(fsegs + 1):
            u = k / fsegs
            # quadratic bezier approximates the arc well enough at these radii
            q = p1 * (1 - u) ** 2 + p * 2 * u * (1 - u) + p2 * u * u
            out.append(q)
    return out


def tube(name, pts, r, segs=10, radius=0.0, fsegs=4, closed=False, finish='Iron', caps=True, mat=Matrix()):
    path = _fillet(pts, radius, fsegs, closed)
    n = len(path)
    bm = bmesh.new()
    tangents = []
    for i in range(n):
        if closed:
            t = (path[(i + 1) % n] - path[i - 1]).normalized()
        else:
            t = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
        tangents.append(t)
    up = Vector((0, 0, 1)) if abs(tangents[0].z) < 0.9 else Vector((1, 0, 0))
    nrm = tangents[0].cross(up).normalized()
    rings = []
    for i in range(n):
        t = tangents[i]
        nrm = (nrm - t * nrm.dot(t)).normalized()
        bi = t.cross(nrm).normalized()
        # scale ring at bends to keep wall thickness (miter)
        if radius <= 0 and i > 0 and (closed or i < n - 1):
            a = (path[i] - path[i - 1]).normalized()
            b = (path[(i + 1) % n] - path[i]).normalized()
            k = 1.0 / max(0.5, math.cos(a.angle(b) / 2))
        else:
            k = 1.0
        ring = []
        if isinstance(r, (list, tuple)):
            fi = i / max(1, n - 1) * (len(r) - 1)
            i0 = int(fi)
            i1 = min(len(r) - 1, i0 + 1)
            rr = r[i0] + (r[i1] - r[i0]) * (fi - i0)
        else:
            rr = r
        for s in range(segs):
            ang = 2 * math.pi * s / segs
            off = nrm * math.cos(ang) * rr + bi * math.sin(ang) * rr
            # miter scaling only along the bend plane component
            ring.append(bm.verts.new(path[i] + off * (1 if k == 1 else (1 + (k - 1) * abs(math.cos(ang))))))
        rings.append(ring)
    cnt = n if closed else n - 1
    for i in range(cnt):
        a = rings[i]
        b = rings[(i + 1) % n]
        for s in range(segs):
            j = (s + 1) % segs
            bm.faces.new([a[s], a[j], b[j], b[s]])
    if not closed and caps:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _finalize(name, bm, finish, 'z', mat)


RX90 = Matrix.Rotation(math.radians(90), 4, 'X')
RY90 = Matrix.Rotation(math.radians(90), 4, 'Y')
RZ180 = Matrix.Rotation(math.pi, 4, 'Z')


def T(x, y, z):
    return Matrix.Translation((x, y, z))


def faceN(name, axis_vec):
    """Matrix rotating local +Z to the given axis vector."""
    v = Vector(axis_vec).normalized()
    return Vector((0, 0, 1)).rotation_difference(v).to_matrix().to_4x4()
