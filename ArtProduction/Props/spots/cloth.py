"""A piece of cloth that falls and comes to rest. Lengths are kept, it rubs on what it lies on, and it does not go through itself.
Numbers are those of Unity: x to the right, y up, z ahead, meters."""
import numpy as np
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def ground(h=lambda x, z: 0 * x):
    def f(p): return p[:, 1] - h(p[:, 0], p[:, 2]), np.tile([0, 1., 0], (len(p), 1))
    return f


def box(c, half, R=np.eye(3)):
    """R: its axes as rows"""
    c, half = np.array(c, float), np.array(half, float)
    def f(p):
        l = (p - c) @ R.T; q = np.abs(l) - half; out = np.maximum(q, 0); far = np.linalg.norm(out, axis=1); k = q.argmax(1); inn = np.zeros_like(l); inn[np.arange(len(l)), k] = 1; n = np.where(far[:, None] > 1e-9, out / np.maximum(far, 1e-9)[:, None], inn) * np.where(l < 0, -1, 1); return np.where(far > 1e-9, far, q.max(1)), n @ R
    return f


def rod(a, b, r, r2=None):
    a, b = np.array(a, float), np.array(b, float); d = b - a; r2 = r if r2 is None else r2
    def f(p): t = np.clip((p - a) @ d / (d @ d), 0, 1); v = p - a - t[:, None] * d; l = np.linalg.norm(v, axis=1); return l - (r + (r2 - r) * t), v / np.maximum(l, 1e-9)[:, None]
    return f


def hull(planes):
    """a body between planes (normal, distance)"""
    N, D = np.array([n for n, _ in planes], float), np.array([d for _, d in planes], float); s = np.linalg.norm(N, axis=1); N, D = N / s[:, None], D / s
    def f(p): q = p @ N.T - D; k = q.argmax(1); return q[np.arange(len(p)), k], N[k]
    return f


def placed(f, at, R):
    """a body that was described in its own axes. R: its axes as rows"""
    at = np.array(at, float)
    def g(p): d, n = f((p - at) @ R.T); return d, n @ R
    return g


class Cloth:
    def __init__(s, nu, nv, size, place, bend=.12, thick=.012, rub=.6, seed=1, warp=None, press=.12):
        """nu x nv points, size in meters, place(u, v) with u, v from 0 to 1 gives where it begins. warp(u, v): a ragged outline"""
        u, v = np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv)); u, v = warp(u, v) if warp else (u, v); s.u, s.v, s.nu, s.nv, s.thick, s.rub, s.press = u, v, nu, nv, thick, rub, press; flat = np.stack([u * size[0], v * size[1]], -1).reshape(-1, 2); s.p = np.stack(np.broadcast_arrays(*place(u, v)), -1).reshape(-1, 3).astype(float); s.q = s.p.copy(); s.w = np.ones(len(s.p)); s.pin = {}; at = np.arange(nu * nv).reshape(nv, nu); s.groups = []; i, j = np.meshgrid(np.arange(nu), np.arange(nv)); s.rng = np.random.default_rng(seed)
        for di, dj, k in ((1, 0, 1), (0, 1, 1), (1, 1, .35), (1, -1, .35), (2, 0, -bend), (0, 2, -bend), (4, 0, -bend * .5), (0, 4, -bend * .5)):
            ok = (i + di < nu) & (j + dj < nv) & (j + dj >= 0); c = (i // di if di else j // dj) % 2
            for part in (0, 1):
                a = at[ok & (c == part)]; b = at[(j + dj).clip(0, nv - 1), (i + di).clip(0, nu - 1)][ok & (c == part)]
                if len(a): s.groups.append((a, b, np.linalg.norm(flat[a] - flat[b], axis=1), k))
        g = np.stack([i, j], -1).reshape(-1, 2); s.near = np.abs(g[:, None] - g[None]).max(-1) < 3 if nu * nv < 2600 else None; s.cell = min(size[0] / (nu - 1), size[1] / (nv - 1))
    def hold(s, where, to=None):
        """nails points down: where is (row, column) or a mask"""
        m = np.zeros((s.nv, s.nu), bool); m[where] = True; k = np.nonzero(m.ravel())[0]
        for n, a in enumerate(k): s.pin[a] = np.array(s.p[a] if to is None else (np.asarray(to, float).reshape(-1, 3)[n % len(np.asarray(to).reshape(-1, 3))]), float)
        s.w[k] = 0; return s
    def free(s, where=None): s.pin.clear(); s.w[:] = 1; return s
    def run(s, seconds, bodies, wind=None, subs=5, rounds=7, damp=.992, selfhit=True, rub=None, settle=0):
        dt = 1 / 60 / subs; rub = s.rub if rub is None else rub; P = np.array(list(s.pin.values())) if s.pin else None; K = np.array(list(s.pin)) if s.pin else None; n = int(seconds * 60)
        for f in range(n):
            for sub in range(subs):
                v = (s.p - s.q) * (damp if f < n - settle * 60 else .90); fall = np.zeros_like(v); fall[:, 1] = -9.81
                if wind is not None: fall += wind(s.p, f / 60)
                s.q = s.p.copy(); s.p = s.p + v + fall * dt * dt * (s.w > 0)[:, None]
                if K is not None: s.p[K] = s.p[K] + (P - s.p[K]) * min(1, (f + 1) / 20)
                for _ in range(rounds):
                    for a, b, L, k in s.groups:
                        d = s.p[b] - s.p[a]; l = np.linalg.norm(d, axis=1); w = s.w[a] + s.w[b]; e = (l - L) / np.maximum(l, 1e-9) / np.maximum(w, 1e-9)
                        e = np.where(l < L, e * -k, 0) if k < 0 else e * k * np.where(l < L, s.press, 1); c = d * e[:, None]; s.p[a] += c * s.w[a][:, None]; s.p[b] -= c * s.w[b][:, None]
                if selfhit and s.near is not None and sub % 2 == 0:
                    q = s.p.astype(np.float32); n2 = (q * q).sum(1); D = n2[:, None] + n2[None] - 2 * q @ q.T; t = min(s.thick * 1.6, s.cell * .8); D[s.near] = 9; a, b = np.nonzero(np.triu(D < t * t))
                    if len(a): d = s.p[b] - s.p[a]; l = np.maximum(np.linalg.norm(d, axis=1), 1e-6); c = d / l[:, None] * ((t - l) * .35)[:, None]; np.add.at(s.p, a, -c * (s.w[a] > 0)[:, None]); np.add.at(s.p, b, c * (s.w[b] > 0)[:, None])
                for body in bodies:
                    d, nrm = body(s.p); deep = np.maximum(s.thick - d, 0) * (s.w > 0); hit = deep > 0
                    if hit.any(): s.p += nrm * deep[:, None]; move = s.p - s.q; side = move - (move * nrm).sum(1, keepdims=True) * nrm; s.p -= side * (hit * np.minimum(1, rub * (.25 + deep * 60)))[:, None]
        return s
    @property
    def P(s): return s.p.reshape(s.nv, s.nu, 3)
    def normals(s): P = s.P; return unit(np.cross(np.gradient(P, axis=0), np.gradient(P, axis=1)))


def pleat(v, full, now, folds):
    """a cloth of the width full pushed together to the width now: where a point lies across, and how far in front"""
    now = np.broadcast_to(np.asarray(now, float), np.shape(v)); high = np.sqrt(np.maximum((full / (2 * folds)) ** 2 - (now / (2 * folds)) ** 2, 0)); q = (v * folds) % 1; return (v - .5) * now, (np.abs(q * 2 - 1) - .5) * high
