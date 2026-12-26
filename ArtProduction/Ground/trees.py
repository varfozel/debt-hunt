"""blender -b --python trees.py -- OUTDIR FILE.fbx ...   the near version (Tier0) of the trees gets round, bent limbs, sprays that hang, and dead twigs.
The far versions, the names and the place of everything stay, so nothing that refers to these files has to change."""
import bpy, sys, math, zlib, numpy as np
from collections import defaultdict
from pathlib import Path
args = sys.argv[sys.argv.index('--') + 1:]
OUT = Path(args[0])
UP = np.array((0., 1., 0.))
unit = lambda v: v / max(1e-9, np.linalg.norm(v))


def pieces(mesh, mat):
    polys = [p for p in mesh.polygons if p.material_index == mat]
    par = {}
    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a
    place = {}
    for p in polys:
        for v in p.vertices:
            k = tuple(np.round(mesh.vertices[v].co, 2))
            par.setdefault(v, v)
            if k in place: par[find(v)] = find(place[k])
            else: place[k] = v
        a = find(p.vertices[0])
        for v in p.vertices[1:]: par[find(v)] = a
    g = defaultdict(list)
    for p in polys: g[find(p.vertices[0])].append(p)
    return list(g.values())


class Shape:
    def __init__(self):
        self.p, self.n, self.uv, self.f, self.m = [], [], [], [], []

    def grid(self, P, N, T, mat, flip=False):
        """P[i][j]: rows of points, joined to faces."""
        a = len(self.p)
        r, c = len(P), len(P[0])
        for i in range(r):
            for j in range(c):
                self.p.append(P[i][j]); self.n.append(N[i][j]); self.uv.append(T[i][j])
        for i in range(r - 1):
            for j in range(c - 1):
                q = [a + i * c + j, a + i * c + j + 1, a + (i + 1) * c + j + 1, a + (i + 1) * c + j]
                if flip: q = q[::-1]
                for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3])):
                    self.f.append(t); self.m.append(mat)


def tube(shape, path, radii, sides, uvscale, turn=0.):
    """A round limb along a path, bark once around it."""
    P, N, T = [], [], []
    way = unit(path[1] - path[0])
    x = unit(np.cross(way, UP) if abs(way[1]) < .95 else np.cross(way, (1, 0, 0)))
    run = 0.
    for i, p in enumerate(path):
        d = unit(path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)])
        x = unit(x - d * np.dot(x, d))
        y = np.cross(d, x)
        if i: run += np.linalg.norm(p - path[i - 1])
        ring, nor, tex = [], [], []
        for k in range(sides + 1):
            a = 2 * math.pi * k / sides + turn
            o = x * math.cos(a) + y * math.sin(a)
            ring.append(p + o * radii[i]); nor.append(o); tex.append((k / sides * uvscale[0], run * uvscale[1]))
        P.append(ring); N.append(nor); T.append(tex)
    shape.grid(P, N, T, 0, flip=False)


def rebuild(o, seed):
    rng = np.random.default_rng(seed)
    any_ = lambda a, b: rng.uniform(a, b)
    m = o.data
    uvl = m.uv_layers.active.data
    co = np.array([v.co for v in m.vertices])
    s = Shape()
    trunk, limbs = [], []
    for ps in pieces(m, 0):
        vs = sorted({v for p in ps for v in p.vertices})
        tris = sum(len(p.vertices) - 2 for p in ps)
        (limbs if tris <= 8 else trunk).append((ps, vs))
    # the trunk stays as it is
    normals = [l.normal.copy() for l in m.loops] if not hasattr(m, 'corner_normals') else [c.vector.copy() for c in m.corner_normals]
    ring = []
    for ps, vs in trunk:
        for p in ps:
            a = len(s.p)
            for l in p.loop_indices:
                s.p.append(co[m.loops[l].vertex_index]); s.n.append(np.array(normals[l])); s.uv.append(tuple(uvl[l].uv))
            for k in range(1, len(p.vertices) - 1):
                s.f.append((a, a + k, a + k + 1)); s.m.append(0)
        ring.append(co[vs])
    axis = []       # height, middle, radius of the trunk
    for q in ring:
        for part in (q[q[:, 1] < q[:, 1].mean()], q[q[:, 1] >= q[:, 1].mean()]):
            c = part.mean(0); axis.append((c[1], c, np.median(np.hypot(part[:, 0] - c[0], part[:, 2] - c[2]))))
    axis.sort(key=lambda z: z[0])
    def middle(h):
        hs = [z[0] for z in axis]
        i = int(np.clip(np.searchsorted(hs, h) - 1, 0, len(axis) - 2)); t = np.clip((h - hs[i]) / max(1e-3, hs[i + 1] - hs[i]), 0, 1)
        return axis[i][1] * (1 - t) + axis[i + 1][1] * t, axis[i][2] * (1 - t) + axis[i + 1][2] * t
    # the limbs
    new = []
    for ps, vs in limbs:
        q = np.unique(np.round(co[vs], 2), axis=0)
        d = np.linalg.svd(q - q.mean(0))[2][0]
        t = (q - q.mean(0)) @ d
        a, b = q[t < 0].mean(0), q[t >= 0].mean(0)
        out = lambda p: np.hypot(p[0] - middle(p[1])[0][0], p[2] - middle(p[1])[0][2])
        if out(a) > out(b): a, b = b, a
        old = np.linalg.norm(q[t < 0] - q[t < 0].mean(0), axis=1).mean()
        new.append((a, b, old))
    size = [np.linalg.norm(b - a) for a, b, _ in new]
    print('  limbs %d, length %.0f..%.0f cm, old radius %.1f..%.1f cm, trunk pieces %d' % (len(new), min(size), max(size), min(z[2] for z in new), max(z[2] for z in new), len(trunk)))
    bends = []
    for a, b, old in new:
        L = np.linalg.norm(b - a); d = (b - a) / L
        # it starts inside the trunk, hangs under its own weight and lifts its tip again
        sag, side = L * any_(.05, .10), np.cross(d, UP) * L * any_(-.05, .05)
        shift = lambda t, sag=sag, side=side: -UP * sag * math.sin(math.pi * min(1, t * 1.08)) * (1.15 - .3 * t) + side * math.sin(math.pi * t)
        r0 = np.clip(1.15 + .0125 * L, 1.3, 4.6) * any_(.88, 1.15)
        ts = (0, .22, .5, .78, 1.) if L > 110 else (0, .3, .66, 1.) if L > 60 else (0, .5, 1.)
        tube(s, [a + (b - a) * t + shift(t) for t in ts], [r0 * (1 - .80 * t) + (.35 if t else r0 * .28) for t in ts], 5 if L > 110 else 4 if L > 60 else 3, (.24, .0068), any_(0, 6))
        bends.append((a, b, shift))
    A = np.array([z[0] for z in bends]); B = np.array([z[1] for z in bends])
    # dead twigs low on the trunk
    first = min(a[1] for a, _, _ in bends)
    for i in range(int(any_(17, 25))):
        h = any_(45, max(330, first + 160)); c, r = middle(h); g = any_(0, 2 * math.pi)
        d = np.array((math.cos(g), any_(-.45, .12), math.sin(g))); d = unit(d); L = any_(14, 78) * (1 if any_(0, 1) < .7 else .45)
        a = c + np.array((d[0], 0, d[2])) * (r - 1.5); w = np.cross(d, UP) * any_(-.16, .16)
        tube(s, [a, a + (d + w * .4) * L * .5 - UP * L * .015, a + (d + w) * L - UP * L * any_(.02, .12)], [any_(.75, 1.25), .6, .22], 3, (.12, .0068))
    # the sprays
    n = 0
    for ps in pieces(m, 1):
        for p in (ps if len(ps) == 1 else [ps]):
            ls = [l for q in (p if isinstance(p, list) else [p]) for l in q.loop_indices]
            corner = {}
            for l in ls: corner[tuple(np.round(uvl[l].uv, 3))] = co[m.loops[l].vertex_index]
            us, vs = sorted({k[0] for k in corner}), sorted({k[1] for k in corner})
            if len(corner) != 4 or len(us) != 2 or len(vs) != 2:
                raise SystemExit('a spray that is no plain card: %s' % corner)
            c00, c10, c01, c11 = corner[(us[0], vs[0])], corner[(us[1], vs[0])], corner[(us[0], vs[1])], corner[(us[1], vs[1])]
            base = (c00 + c10) / 2 if vs[0] < .1 else c00
            # it hangs on the limb that it grew on
            ab = B - A; t = np.clip(((base - A) * ab).sum(1) / (ab * ab).sum(1), 0, 1); far = np.linalg.norm(A + ab * t[:, None] - base, axis=1); k = far.argmin()
            move = bends[k][2](t[k]) if far[k] < 25 else np.zeros(3)
            long_, wide = np.linalg.norm((c01 + c11) / 2 - base), np.linalg.norm(c10 - c00)
            nor = unit(np.cross(c10 - c00, c01 - c00)); nor = nor if nor[1] >= 0 else -nor
            hang, fold, twist = any_(.07, .19), any_(.10, .22), any_(-.10, .10)
            flat = 1 - .75 * abs(unit((c01 + c11) / 2 - base)[1])      # one that points down hangs already
            nu, nv = 2, 3 if long_ > 125 else 2
            P, T = [], []
            for i in range(nv + 1):
                v = i / nv; row, tex = [], []
                for j in range(nu + 1):
                    u = j / nu; e = 2 * u - 1
                    q = (c00 * (1 - u) + c10 * u) * (1 - v) + (c01 * (1 - u) + c11 * u) * v
                    q = q + move - UP * hang * long_ * v * v * flat - nor * wide * (fold * abs(e) ** 1.5 * (.35 + .65 * v) - twist * e * v)
                    row.append(q); tex.append((us[0] + (us[1] - us[0]) * u, vs[0] + (vs[1] - vs[0]) * v))
                P.append(row); T.append(tex)
            P = np.array(P)
            N = [[None] * (nu + 1) for _ in range(nv + 1)]
            for i in range(nv + 1):
                for j in range(nu + 1):
                    du = P[i][min(j + 1, nu)] - P[i][max(j - 1, 0)]; dv = P[min(i + 1, nv)][j] - P[max(i - 1, 0)][j]
                    k_ = unit(np.cross(du, dv)); N[i][j] = k_ if k_[1] >= 0 else -k_
            s.grid(P, N, T, 1); n += 1
    print('  sprays %d, triangles %d (before %d), points %d' % (n, len(s.f), sum(len(p.vertices) - 2 for p in m.polygons), len(s.p)))
    name = m.name
    q = bpy.data.meshes.new('new')
    q.from_pydata([tuple(v) for v in s.p], [], s.f)
    for mat in m.materials: q.materials.append(mat)
    q.polygons.foreach_set('material_index', s.m)
    lay = q.uv_layers.new(name=m.uv_layers.active.name)
    idx = np.array(s.f).ravel()
    lay.data.foreach_set('uv', np.array(s.uv, np.float32)[idx].ravel())
    q.polygons.foreach_set('use_smooth', [True] * len(s.f))
    q.normals_split_custom_set_from_vertices([tuple(unit(np.array(v))) for v in s.n])
    q.update()
    o.data = q
    bpy.data.meshes.remove(m)
    q.name = name
    return s


OUT.mkdir(parents=True, exist_ok=True)
for f in args[1:]:
    f = Path(f)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(f))
    print('==', f.name)
    for o in [o for o in bpy.data.objects if o.type == 'MESH' and o.name.endswith('Tier0')]:
        s = rebuild(o, zlib.crc32(f.stem.encode()))
        # for the preview, as Unity has it: centimetres to metres, x mirrored
        sub = {}
        F, M = np.array(s.f), np.array(s.m)
        flip = np.array((-1, 1, 1))
        for k in (0, 1):
            t = F[M == k]; u, inv = np.unique(t, return_inverse=True)
            sub.update({'p%d' % k: np.array(s.p)[u] * .01 * flip, 'n%d' % k: np.array([unit(np.array(v)) for v in s.n])[u] * flip, 'uv%d' % k: np.array(s.uv)[u], 'i%d' % k: inv.reshape(-1, 3)[:, ::-1]})
        np.savez(OUT / (f.stem + '.npz'), **sub)
    bpy.ops.export_scene.fbx(filepath=str(OUT / f.name), object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=False, mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False, use_tspace=False,
                             axis_forward='-Z', axis_up='Y', global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE', bake_space_transform=False, path_mode='STRIP')
