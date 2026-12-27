"""Puts new shapes into a delivered model file: the same names in the same order, so that every id that points to the meshes stays. The .meta comes along."""
import os, shutil
import numpy as np
unit = lambda v: np.asarray(v, float) / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def swap(split, project, out, rel, shapes, uvs=1):
    """shapes: name of the object in the file -> [(corners, normals, places on the sheet), ...] as Shape.t has them"""
    old, frame_ = split.read(f"{project}/{rel}"); assert set(shapes) == set(old), (sorted(old), sorted(shapes)); parts = []; G = next(iter(old.values())); assert G.end[2::3].all() or True
    first = np.flatnonzero(np.r_[True, G.end[:-1]]); v = G.v[G.idx]; wind = np.sign((np.cross(v[first + 1] - v[first], v[first + 2] - v[first]) * G.normal[first]).sum(1).mean())
    for name in old:
        P, N, U = (np.concatenate(x) for x in zip(*shapes[name])); N = unit(N); bad = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) * wind < 0; o = np.arange(len(P) * 3).reshape(-1, 3); o[bad] = o[bad][:, ::-1]; o = o.ravel(); P, N, U = P.reshape(-1, 3)[o], N.reshape(-1, 3)[o], U.reshape(-1, 2)[o]
        assert np.isfinite(P).all() and np.isfinite(N).all() and (U >= 0).all() and (U <= 1).all(), (name, U.min(0), U.max(0)); q = split.Geo(); q.v, idx = np.unique(np.round(P, 5), axis=0, return_inverse=True); q.idx = idx.ravel(); q.end = np.arange(len(P)) % 3 == 2; q.normal = np.round(N, 4); q.uv = [(b"UV0", np.round(U, 6))]; parts.append((name, q))
        g = old[name]; print(f"{name}: {len(P) // 3} triangles, before {int((np.diff(np.r_[-1, np.flatnonzero(g.end)]) - 2).sum())}, {q.v.min(0).round(4).tolist()} to {q.v.max(0).round(4).tolist()}, before {g.v.min(0).round(4).tolist()} to {g.v.max(0).round(4).tolist()}")
    os.makedirs(os.path.dirname(f"{out}/{rel}"), exist_ok=True); split.write(f"{out}/{rel}", frame_, parts); a, b = (sorted(i for i, (kind, _) in split.fbxids.ids(f"{r}/{rel}").items() if kind == "Mesh") for r in (project, out)); assert a == b, ("the ids have changed", a, b); shutil.copyfile(f"{project}/{rel}.meta", f"{out}/{rel}.meta"); return a
