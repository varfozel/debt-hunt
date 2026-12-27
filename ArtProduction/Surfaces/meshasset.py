"""meshasset.py: writes a Unity mesh as text (.asset). Takes an existing one as the pattern: same fields, same id, same guid, only the content is new."""
import re, numpy as np
def tangents(P, N, UV, T):
    """per vertex, from the uv; w tells the side"""
    e1, e2 = P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]; a, b = UV[T[:, 1]] - UV[T[:, 0]], UV[T[:, 2]] - UV[T[:, 0]]; r = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]; r = np.where(np.abs(r) < 1e-12, 1e-12, r)[:, None]
    t, s = (e1 * b[:, 1:] - e2 * a[:, 1:]) / r, (e2 * a[:, :1] - e1 * b[:, :1]) / r; Tn, Bt = np.zeros_like(P), np.zeros_like(P); w = np.linalg.norm(np.cross(e1, e2), axis=1)[:, None]; u = lambda q: q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-9)
    for k in range(3): np.add.at(Tn, T[:, k], u(t) * w); np.add.at(Bt, T[:, k], u(s) * w)
    x = u(Tn - N * (Tn * N).sum(1, keepdims=True)); return np.c_[x, np.where((np.cross(N, x) * Bt).sum(1) < 0, -1., 1.)]
def write(pattern, out, P, N, UV, subs, name=None):
    """P N UV per vertex, subs: list of triangle arrays, clockwise as Unity wants them; every submesh with vertices of its own"""
    P, N, UV = (np.asarray(a, np.float32) for a in (P, N, UV)); T = np.concatenate(subs); X = tangents(P.astype(float), N.astype(float), UV.astype(float), T); D = np.concatenate([P, N, X, UV], 1).astype("<f4"); wide = len(P) > 65535; I = T.astype("<u4" if wide else "<u2").ravel(); s = open(pattern, encoding="utf-8").read(); at = 0; q = []
    f = lambda a: "{x: %s, y: %s, z: %s}" % tuple(repr(round(float(v), 7)).rstrip("0").rstrip(".") if "." in repr(round(float(v), 7)) else repr(round(float(v), 7)) for v in a)
    for t in subs:
        v0, v1 = int(t.min()), int(t.max()); lo, hi = P[v0:v1 + 1].min(0), P[v0:v1 + 1].max(0); q.append("  - serializedVersion: 2\n    firstByte: %d\n    indexCount: %d\n    topology: 0\n    baseVertex: 0\n    firstVertex: %d\n    vertexCount: %d\n    localAABB:\n      m_Center: %s\n      m_Extent: %s\n" % (at * (4 if wide else 2), t.size, v0, v1 - v0 + 1, f((lo + hi) / 2), f((hi - lo) / 2))); at += t.size
    i, j = s.index("  m_SubMeshes:\n") + len("  m_SubMeshes:\n"), s.index("  m_Shapes:\n"); s = s[:i] + "".join(q) + s[j:]; lo, hi = P.min(0), P.max(0)
    chan = "".join("    - stream: 0\n      offset: %d\n      format: 0\n      dimension: %d\n" % c for c in ((0, 3), (12, 3), (24, 4), (0, 0), (40, 2)) + ((0, 0),) * 9)
    for a, b in ((r"  m_IndexFormat: \d", "  m_IndexFormat: %d" % wide), (r"  m_IndexBuffer: [0-9a-f]*", "  m_IndexBuffer: " + I.tobytes().hex()), (r"    m_VertexCount: \d+", "    m_VertexCount: %d" % len(P)), (r"    m_Channels:\n(?:    - stream: .*\n      offset: .*\n      format: .*\n      dimension: .*\n)+", "    m_Channels:\n" + chan), (r"    m_DataSize: \d+", "    m_DataSize: %d" % D.nbytes), (r"_typelessdata: [0-9a-f]*", "_typelessdata: " + D.tobytes().hex()), (r"  m_LocalAABB:\n    m_Center: .*\n    m_Extent: .*\n", "  m_LocalAABB:\n    m_Center: %s\n    m_Extent: %s\n" % (f((lo + hi) / 2), f((hi - lo) / 2)))):
        s, n = re.subn(a, lambda m: b, s, count=1); assert n == 1, a
    if name: s = re.sub(r"  m_Name: .*", "  m_Name: " + name, s, count=1)
    open(out, "w", encoding="utf-8", newline="\n").write(s); return len(P), len(T)
