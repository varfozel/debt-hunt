# blender -b --factory-startup --python bl_cloth.py -- [names]     drapes the textiles, result scene/cloth_NAME.npz (Unity axes, metres)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import bpy, sys, os, math, time
import numpy as np
from mathutils.geometry import delaunay_2d_cdt
from mathutils import Vector
OUT = (DH_WORK + "/work/cabin/scene/")
todo = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
U2B = lambda p: np.asarray(p, float)[..., [0, 2, 1]]
def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.gravity = (0, 0, -9.81)
def obj(name, v, f):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v], [], [tuple(int(i) for i in q) for q in f]); me.update(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o
def box(lo, hi, thick=.003, friction=12):
    """solid collider, Unity corners"""
    lo, hi = U2B(lo), U2B(hi); lo, hi = np.minimum(lo, hi), np.maximum(lo, hi); v = [(x, y, z) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]; o = obj("C", v, f); m = o.modifiers.new("c", "COLLISION"); o.collision.thickness_outer = thick; o.collision.thickness_inner = .05; o.collision.cloth_friction = friction; o.collision.use_culling = False; return o
def grid(nu, nv, fn):
    """fn(u,v) -> Unity position; u right, v up, 0..1"""
    u, v = np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv)); P = fn(u, v); P = np.stack(P, -1).reshape(-1, 3); i = np.arange(nu * nv).reshape(nv, nu); q = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4); return P, q, np.stack([u, v], -1).reshape(-1, 2)
def run(name, P, faces, uv, pins, frames=80, goal=None, mass=.3, tension=15, bend=.5, shear=5, damp=1., selfd=.004, sew=False, drag=20, quality=8, tris=None):
    t0 = time.time(); S = bpy.context.scene; o = obj(name, U2B(P), faces); g = o.vertex_groups.new(name="pin")
    for i in pins: g.add([int(i)], 1., "REPLACE")
    if goal is not None:                                  # pinned points travel to their nails while the cloth already falls
        o.shape_key_add(name="Basis"); k = o.shape_key_add(name="Goal"); B = U2B(goal); k.data.foreach_set("co", B.astype(np.float32).ravel()); k.value = 0; k.keyframe_insert("value", frame=1); k.value = 1; k.keyframe_insert("value", frame=drag)
    m = o.modifiers.new("cloth", "CLOTH"); c = m.settings; c.quality = quality; c.mass = mass; c.tension_stiffness = c.compression_stiffness = tension; c.shear_stiffness = shear; c.bending_stiffness = bend; c.tension_damping = c.compression_damping = 8; c.shear_damping = 6; c.bending_damping = .8; c.air_damping = damp; c.vertex_group_mass = "pin"; c.pin_stiffness = 1
    k = m.collision_settings; k.use_collision = True; k.distance_min = .003; k.collision_quality = 4; k.use_self_collision = selfd > 0; k.self_distance_min = max(selfd, .001); k.self_friction = 8
    m.point_cache.frame_start = 1; m.point_cache.frame_end = frames; S.frame_start = 1; S.frame_end = frames
    for f in range(1, frames + 1): S.frame_set(f)
    d = bpy.context.evaluated_depsgraph_get(); e = o.evaluated_get(d).to_mesh(); v = np.empty(len(e.vertices) * 3); e.vertices.foreach_get("co", v); v = v.reshape(-1, 3)[:, [0, 2, 1]]
    np.savez(OUT + "cloth_" + name + ".npz", v=v, f=np.array([list(q) + [-1] * (4 - len(q)) for q in faces]), uv=uv, rest=P); print("CLOTH %s %d verts %.0f s bounds %s %s" % (name, len(v), time.time() - t0, v.min(0).round(3), v.max(0).round(3)))
def want(n): return not todo or n in todo
near = lambda P, p, k=1: np.argsort(np.linalg.norm(P - np.asarray(p), axis=1))[:k]

# --- heavy blanket nailed over the left front window --------------------------------------------------
if want("blanket"):
    fresh(); box((-3.3, 0, -2.9), (-.8, 3, -2.455)); z1 = -2.389
    for a, b in (((-2.617, 1.156, -2.7), (-1.431, 1.232, z1)), ((-2.617, 2.172, -2.7), (-1.431, 2.248, z1)), ((-2.601, 1.16, -2.7), (-2.49, 2.2, -2.409)), ((-1.558, 1.16, -2.7), (-1.447, 2.2, -2.409)), ((-2.631, 2.248, -2.7), (-1.417, 2.291, z1))): box(a, b)
    box((-3.3, 1, -2.9), (-.8, 3, -2.55)); W, H = 1.56, 1.46; nu, nv = 66, 62; x0, x1, top = -2.75, -1.335, 2.375
    P, q, uv = grid(nu, nv, lambda u, v: (x0 + (x1 - x0) * u, top - H * (1 - v), -2.33 + .05 * np.sin(u * 8 * math.pi) * (.4 + .6 * (1 - v)) + .02 * np.sin(u * 23 + v * 5)))
    nail = [0, 15, 33, 48, 65]; pins = [(nv - 1) * nu + i for i in nail]; G = P.copy(); xs = [x0, -2.41, -2.03, -1.70, x1]; ys = [top + .01, top - .012, top + .012, top, top - .02]
    for i, n in enumerate(pins): G[n] = (xs[i], ys[i], -2.449)
    # rest shape is wider than the opening: give the cloth its real width through the rest mesh
    R = P.copy(); R[:, 0] = x0 + W * uv[:, 0]; run_rest = R
    S = bpy.context.scene; o = None
    P2 = P.copy(); lam = 5; A = .062; P2[:, 2] = -2.32 + A * np.sin(uv[:, 0] * 2 * math.pi * lam)                 # folds that hold the extra width
    run("blanket", P2, q, uv, pins, 110, G, mass=.55, tension=25, bend=3, damp=2, selfd=.006)
# --- short curtains: string at out=.028 in front of the trim, u along the window --------------------------
def curtain(name, gather, width=.80, height=1.0, lost=(), seed=1):
    fresh(); box((-2, -3, -.3), (2, 3, 0), .002); nu, nv = 56, 52; r = np.random.default_rng(seed); hooks = 7; lam = width / (hooks - 1); k = 2.9 if gather < .45 else 1.9; A = k * (gather / (hooks - 1)) / (2 * math.pi)
    P, q, uv = grid(nu, nv, lambda u, v: (gather * u, -height * (1 - v), .036 + A * np.cos(u * 2 * math.pi * (hooks - 1)) * (1 + .15 * np.sin(v * 3 + u * 9)) + .004 * np.sin(17 * u + 11 * v)))
    pins = []; G = P.copy()
    for h in range(hooks):
        if h in lost: continue
        i = (nv - 1) * nu + int(round(h * (nu - 1) / (hooks - 1))); pins.append(i); G[i] = (gather * h / (hooks - 1) + r.uniform(-.008, .008), -.004 - .014 * math.sin(math.pi * h / (hooks - 1)), .030)
    run(name, P, q, uv, pins, 90, G, mass=.16, tension=12, bend=.25, damp=1.5, selfd=.003, drag=12)
if want("curtA"): curtain("curtA", .36)
if want("curtB"): curtain("curtB", .56, seed=2)
if want("curtC"): curtain("curtC", .34, lost=(5, 6), seed=3)
# --- embroidered towel over the oval photograph: origin at the top of the frame ------------------------------
if want("towel"):
    fresh(); box((-2, -3, -.3), (2, 3, 0), .002); box((-.155, -.40, 0), (.155, -.004, .022), .002); L, W = 1.44, .29; nu, nv = 100, 20
    P, q, uv = grid(nu, nv, lambda u, v: (L * (u - .5), .02 + W * (v - .5), .045 + .006 * np.sin(u * 40 + v * 7))); G = P.copy(); pins = []
    for s, x, y, w in ((0, 0, .035, .05), (.195, .19, -.045, .07), (-.195, -.19, -.045, .07)):
        c = int(round((s / L + .5) * (nu - 1)))
        for j in range(nv): i = j * nu + c; pins.append(i); t = j / (nv - 1); G[i] = (x + (t - .5) * .012 * (1 if s >= 0 else -1), y + (t - .5) * w, .030 + .011 * math.cos(t * math.pi * 6))
    run("towel", P, q, uv, pins, 130, G, mass=.2, tension=14, bend=.35, damp=1.5, selfd=.003, drag=30)
# --- padded jacket on a peg: origin at the peg, out of the wall is +z ---------------------------------------
if want("coat"):
    fresh(); box((-2, -3, -.3), (2, 3, 0), .003); hemw, h = .285, .80
    a = math.radians(33); sx, sy = .215, .745; cx, cy = sx + .60 * math.sin(a), sy - .60 * math.cos(a); nx, ny = math.cos(a), math.sin(a); cw, aw = .078, .108
    half = [(hemw + .01, 0), (hemw - .005, .25), (.262, .50), (cx - nx * cw, cy - ny * cw), (cx + nx * cw, cy + ny * cw), (sx + nx * aw * .92 + .012, sy + ny * aw * .5 - .01), (.17, .775), (.088, .80), (.082, .845)]
    poly = half + [(-x, y) for x, y in half[::-1]]
    def inside(p):
        c = False; j = len(poly) - 1
        for i in range(len(poly)):
            (xi, yi), (xj, yj) = poly[i], poly[j]
            if (yi > p[1]) != (yj > p[1]) and p[0] < (xj - xi) * (p[1] - yi) / (yj - yi) + xi: c = not c
            j = i
        return c
    st = .0165; bd = []; tag = []; open_edges = {3, len(poly) - 5, len(poly) - 1}            # cuffs and hem stay open
    for i in range(len(poly)):
        p, r = np.array(poly[i]), np.array(poly[(i + 1) % len(poly)]); n = max(1, int(round(np.linalg.norm(r - p) / st)))
        for k in range(n): bd.append(p + (r - p) * k / n); tag.append(i in open_edges and k > 0)
    edge = np.array(bd); pts = []; y = st * .8; row = 0
    while y < .85:
        x = -.7 + (row % 2) * st / 2
        while x < .7:
            if inside((x, y)) and np.min(np.linalg.norm(edge - (x, y), axis=1)) > st * .55: pts.append((x, y))
            x += st
        y += st * .866; row += 1
    V2 = [Vector(p) for p in bd] + [Vector(p) for p in pts]; vo, _, fo, _, _, _ = delaunay_2d_cdt(V2, [], [list(range(len(bd)))], 1, 1e-5); vo = np.array([tuple(p) for p in vo]); fo = [f for f in fo if len(f) == 3]; n = len(vo)
    dist = np.min(np.linalg.norm(vo[:, None] - edge[None], axis=2), axis=1); puff = .035 * np.sqrt(np.clip(dist / .12, 0, 1)); isb = dist < 1e-4; bi = [int(np.argmin(np.linalg.norm(edge - p, axis=1))) if b else -1 for p, b in zip(vo, isb)]
    back = np.arange(n); front = np.arange(n) + n; P = np.concatenate([np.stack([vo[:, 0], vo[:, 1] - .80, .030 - puff * .55], 1), np.stack([vo[:, 0], vo[:, 1] - .80, .036 + puff], 1)])
    for i in range(n):
        if isb[i] and not tag[bi[i]] and vo[i, 1] < .80: front[i] = back[i]; P[i, 2] = .033              # sewn along the outline, open at hem, cuffs and neck
    F = [(a_, c_, b_) for a_, b_, c_ in fo] + [(front[a_], front[b_], front[c_]) for a_, b_, c_ in fo]; use = np.unique(np.array(F)); m = -np.ones(2 * n, int); m[use] = np.arange(len(use)); F = [tuple(m[list(q)]) for q in F]; P = P[use]; side = (use >= n).astype(int)
    lo, hi = vo.min(0), vo.max(0); uv = np.concatenate([vo, vo])[use]; P[:, 1] += -.012
    pins = [i for i in range(len(P)) if side[i] == 0 and abs(uv[i][0]) < .030 and uv[i][1] > .795]; G = P.copy()
    for i in pins: G[i, 2] = .040 + .01 * abs(uv[i][0]) / .03; G[i, 0] *= .55
    np.savez(OUT + "coat_side.npz", side=side, nf=len(fo)); run("coat", P, F, uv, pins, 140, G, mass=.8, tension=30, shear=15, bend=6, damp=2, selfd=.006, drag=10)
# --- plaid thrown over the bunk -----------------------------------------------------------------------------
if want("throw"):
    fresh(); box((2.075, .25, .43), (2.91, .571, 2.095), .004, 25); box((2.05, .02, .345), (2.13, .40, .42)); box((1, -.2, 0), (4, .02, 3)); box((2.22, .55, 1.70), (2.81, .632, 2.05), .004, 25); box((3.09, 0, -1), (3.3, 2, 3)); r = np.random.default_rng(5); ph = r.uniform(0, 6.28, 8)
    W, H = 1.28, .96; c, s = math.cos(.16), math.sin(.16)
    def fn(u, v):
        a, b = (u - .5) * W, (v - .5) * H; y = .70 + .05 * np.sin(a * 9 + ph[0]) * np.sin(b * 7 + ph[1]) + .035 * np.sin(a * 17 + b * 11 + ph[2]) + .02 * np.sin(b * 29 + ph[3]); a2 = a * .93; b2 = b * .86 + .04 * np.sin(a * 6); return 2.245 + a2 * c - b2 * s, y, 1.33 + a2 * s + b2 * c
    P, q, uv = grid(80, 60, fn); run("throw", P, q, uv, [], 120, None, mass=.4, tension=15, bend=1.2, damp=1.5, selfd=.005)
# --- plaid of the bunk, thrown back in a hurry: the end towards the door is folded over, the foot of the bed stays free for the logbook ---
if want("bed"):
    fresh(); box((2.075, .25, .43), (2.91, .571, 2.095), .004, 22); box((2.05, .02, .345), (2.94, .80, .42), .004); box((2.05, .02, 2.10), (2.94, .80, 2.175), .004); box((1, -.2, 0), (4, .02, 3)); box((2.22, .55, 1.70), (2.81, .632, 2.05), .004, 22); box((3.088, 0, -1), (3.3, 2, 3)); r = np.random.default_rng(15); ph = r.uniform(0, 6.28, 9)
    W, H = 1.16, 1.22; x0, z0 = 1.845, .62; a = np.array([2.96, 1.03]); b = np.array([1.66, 1.30]); d = (b - a) / np.linalg.norm(b - a); nn = np.array([-d[1], d[0]]); rad = .032
    def fn(u, v):
        x, z = x0 + W * u * .955, z0 + H * v * .955; s = (x - a[0]) * nn[0] + (z - a[1]) * nn[1]; ang = np.clip(s / rad, 0, math.pi); back = np.maximum(s - math.pi * rad, 0); off = np.where(s > 0, rad * np.sin(ang) - back, s); q = s - off; x2, z2 = x - q * nn[0], z - q * nn[1]
        w = .030 * np.sin(x * 11 + z * 5 + ph[0]) * np.sin(z * 8 - x * 3 + ph[1]) + .018 * np.sin(x * 23 - z * 14 + ph[2]) + .010 * np.sin(z * 37 + x * 9 + ph[3]); t = np.clip((x2 - 2.52) / .28, 0, 1); t = t * t * (3 - 2 * t); t = t * (z2 < 1.62)
        y = (.672 + w) * (1 - t) + (.588 + .1 * w) * t + rad * (1 - np.cos(ang)) * (s > 0); return x2, y + .02 * (s > .1), z2
    P, q, uv = grid(72, 76, fn); pins = np.nonzero((P[:, 0] > 2.86) & (P[:, 1] < .601) & (P[:, 2] < 1.6))[0]; print("pins", len(pins)); run("bed", P, q, uv, pins, 90, None, mass=.45, tension=15, bend=1.4, damp=1.5, selfd=.006)
# --- one side of a canvas tent: hung from the ridge, held by four pegs; a little more cloth than there is room for, so it gets its folds ------
def tent(name, W=2.64, H=1.75, slack=(.016, .010), lean=62, pegs=(0, .36, .68, 1), pull=.012, seed=3, frames=70, mass=.42):
    fresh(); r = np.random.default_rng(seed); a = math.radians(lean); bpy.context.scene.gravity = (0, 9.81 * math.cos(a), -9.81 * math.sin(a)); nu, nv = 150, 100
    P, q, uv = grid(nu, nv, lambda u, v: (W * (1 + slack[0]) * (u - .5), H * (1 + slack[1]) * v, .010 * np.sin(u * 19 + 3 * v) * np.sin(v * 9 + 1) + .004 * np.sin(u * 71 + v * 13) * np.cos(v * 41))); G = P.copy(); pins = []
    for i in range(0, nu, 6): k = (nv - 1) * nu + min(i, nu - 1); pins.append(k); G[k] = (W * (i / (nu - 1) - .5) + r.uniform(-.006, .006), H + r.uniform(-.006, .004), r.uniform(-.004, .004))
    for t in pegs:
        c = int(round(t * (nu - 1)))
        for d in (0,) if 0 < t < 1 else (0, 1): k = c + (d if t < .5 else -d); pins.append(k); G[k] = (W * (t - .5) + (pull if t == 1 else -pull if t == 0 else 0) + d * .01, -pull * (1.6 if 0 < t < 1 else 1), .0)
    run(name, P, q, uv, pins, frames, G, mass=mass, tension=40, bend=.9, shear=14, damp=1.4, selfd=0, drag=26, quality=7)
if want("tentA"): tent("tentA")
if want("tentB"): tent("tentB", W=1.15, H=.95, slack=(.030, .020), lean=84, pegs=(0, .5, 1), pull=.018, seed=8, mass=.5)
