"""Draws prefabs of the project with NumPy alone, as flat.py does: nearest tier, base color, soft sun.
  python kitview.py OUT.jpg WIDTH COLUMNS DISTANCE PREFAB[:yaw] ...        DISTANCE: from the eye (1.62 m high) to the nearest side of the thing; the thing is turned by yaw"""
import glob, os, re, sys, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ.get("SPLIT", HERE + "/../split"), HERE + "/.."]
import flat, split, fbxids
from PIL import Image, ImageDraw
P = os.environ.get("PROJECT", HERE + "/../../..") + "/"; read = lambda p: open(p, encoding="utf-8", errors="ignore").read(); _where, _mesh, _tex, _mat = {}, {}, {}, {}


def where(guid):
    if not _where:
        for root in ("Assets/Art", "Assets/Campaign", "Assets/Prefabs"):
            for m in glob.iglob(P + root + "/**/*.meta", recursive=True):
                if m[-9:-5].lower() in (".fbx", ".mat", ".png", "sset", ".jpg", ".tga", "efab"):
                    with open(m, encoding="utf-8", errors="ignore") as f: f.readline(); g = f.readline()
                    if g.startswith("guid:"): _where[g[6:38]] = m[:-5]
    return _where.get(guid, "")


def loose(path):
    """all meshes of a model: name -> corners, normals, places (also for files whose normals lie by vertex)"""
    from io_scene_fbx import parse_fbx
    root, _ = parse_fbx.parse(path); kid = lambda e, n: next((k for k in e.elems if k.id == n), None); obj = kid(root, b"Objects"); names, to, out = {}, {}, {}
    for k in obj.elems:
        if k.id == b"Model": names[k.props[0]] = k.props[1].split(b"\0")[0].decode()
    for c in kid(root, b"Connections").elems: to.setdefault(c.props[1], c.props[2])
    def layer(g, name, what, index, w):
        l = kid(g, name); a = np.array(kid(l, what).props[0], float).reshape(-1, w); i = kid(l, index); a = a[np.array(i.props[0])] if i is not None else a; return a, kid(l, b"MappingInformationType").props[0]
    for g in obj.elems:
        if g.id != b"Geometry" or kid(g, b"Vertices") is None: continue
        v = np.array(kid(g, b"Vertices").props[0], float).reshape(-1, 3); i = np.array(kid(g, b"PolygonVertexIndex").props[0]); end = i < 0; idx = np.where(end, -i - 1, i); (n, how), (u, _) = layer(g, b"LayerElementNormal", b"Normals", b"NormalsIndex", 3), layer(g, b"LayerElementUV", b"UV", b"UVIndex", 2); n = n[idx] if how != b"ByPolygonVertex" else n
        v = v * [-1, 1, 1]; n = n * [-1, 1, 1]; s = np.flatnonzero(np.r_[True, end[:-1]]); m = np.flatnonzero(end) - s + 1; t = np.concatenate([np.stack([s[m > k + 1], s[m > k + 1] + k, s[m > k + 1] + k + 1], 1) for k in range(1, m.max() - 1)]); out[names.get(to.get(g.props[0]), "?")] = (v[idx[t]], n[t], u[t])
    return out


def mesh(guid, fid):
    f = where(guid)
    if not f.lower().endswith(".fbx"): return None
    if f not in _mesh: _mesh[f] = (loose(f), {i: n for i, (kind, n) in fbxids.ids(f).items() if kind == "Mesh"})
    parts, names = _mesh[f]; n = names.get(fid); return parts.get(n) if n in parts else next(iter(parts.values())) if len(parts) == 1 else None


def paint(guid):
    if guid in _mat: return _mat[guid]
    f = where(guid); t = read(f) if f.endswith(".mat") else ""; m = re.search(r"- _BaseMap:\s+m_Texture: \{fileID: \d+(?:, guid: (\w+))?", t); c = re.search(r"- _BaseColor: \{r: ([\d.e-]+), g: ([\d.e-]+), b: ([\d.e-]+)", t); col = np.array([float(x) for x in c.groups()]) if c else np.ones(3); img = np.full((2, 2, 3), .5)
    if m and m[1] and where(m[1]):
        a = Image.open(where(m[1])).convert("RGB"); w = min(1024, a.width); img = flat.lin(np.asarray(a.resize((w, a.height * w // a.width), Image.BOX), np.float32) / 255)
    _mat[guid] = img * flat.lin(col); return _mat[guid]


def scene(prefab):
    docs = {int(m[1]): (m[0], m[2]) for m in ((re.match(r"!u!(\d+) &(-?\d+)[^\n]*\n(.*)", d, re.S)) for d in read(P + "Assets/" + prefab + ".prefab").split("\n--- ")[1:]) if m for m in [(m[1], m[2], m[3])]}; num = lambda t, k: re.search(k + r": \{fileID: (-?\d+)", t); vec = lambda t, k, d: [float(x) for x in re.search(k + r": \{([^}]*)\}", t)[1].replace(":", ",").split(",")[1::2]] if re.search(k + r": \{", t) else d
    tr = {int(num(t, "m_GameObject")[1]): i for i, (k, t) in docs.items() if k == "4" and num(t, "m_GameObject")}; off = {int(m) for k, t in docs.values() if k == "205" for lod in t.split("- screenRelativeHeight")[2:] for m in re.findall(r"renderer: \{fileID: (-?\d+)", lod)}; first = {int(m) for k, t in docs.values() if k == "205" for lod in t.split("- screenRelativeHeight")[1:2] for m in re.findall(r"renderer: \{fileID: (-?\d+)", lod)}; off -= first
    def world(i):
        M = np.eye(4)
        while i and i in docs: t = docs[i][1]; x, y, z, w = vec(t, "m_LocalRotation", [0, 0, 0, 1]); R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]); L = np.eye(4); L[:3, :3] = R * vec(t, "m_LocalScale", [1, 1, 1]); L[:3, 3] = vec(t, "m_LocalPosition", [0, 0, 0]); M = L @ M; f = num(t, "m_Father"); i = int(f[1]) if f else 0
        return M
    out = []; alive = lambda go: "m_IsActive: 0" not in docs[go][1]
    for i, (k, t) in docs.items():
        if k != "23" or i in off or "m_Enabled: 0" in t: continue
        go = int(num(t, "m_GameObject")[1]); f = next((t2 for k2, t2 in docs.values() if k2 == "33" and num(t2, "m_GameObject") and int(num(t2, "m_GameObject")[1]) == go), "")
        m = re.search(r"m_Mesh: \{fileID: (-?\d+), guid: (\w+)", f)
        if not m or not alive(go): continue
        g = mesh(m[2], int(m[1])); mats = re.findall(r"  - \{fileID: \d+, guid: (\w+)", t)
        if g is None or not mats: continue
        W = world(tr[go]); v, n, u = g; N = n @ np.linalg.inv(W[:3, :3]); out.append((v @ W[:3, :3].T + W[:3, 3], flat.unit(N), u, paint(mats[0])))
    return out


if __name__ == "__main__":
    out, W, cols, far, *names = sys.argv[1:]; W, cols, far = int(W), int(cols), float(far); H = W * 3 // 4; tiles = []
    for one in names:
        name, _, yaw = one.partition(":"); t0 = time.time(); p = Image.new("RGB", (W, H), (90, 20, 20))
        try:
            S = scene(name); assert S, "nothing to draw"; a = np.radians(float(yaw or 0)); R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]); S = [(v @ R.T, n @ R.T, u, t) for v, n, u, t in S]; A = np.concatenate([v.reshape(-1, 3) for v, *_ in S]); lo, hi = A.min(0), A.max(0); mid = (lo + hi) / 2; base = np.array([mid[0], lo[1], mid[2]]); S = [(v - base, n, u, t) for v, n, u, t in S]; size = hi - lo; eye = [-.45 * (far + size[2] / 2), max(1.62, size[1] * .55), -(far + size[2] / 2)]; aim = [0, size[1] / 2, 0]; d = np.linalg.norm(np.subtract(aim, eye)); fov = np.degrees(2 * np.arctan(max(size[1] * .75, np.hypot(size[0], size[2]) * .5, .16) / d)) if os.environ.get("FILL") else 50
            p = Image.fromarray(flat.many(S, [*eye, *aim, fov], W, H)); label = f"{name.split('/')[-1]}  {sum(len(v) for v, *_ in S)} tris  {size[0]:.2f}x{size[1]:.2f}x{size[2]:.2f}"
        except Exception as e: label = f"{name.split('/')[-1]}: {type(e).__name__} {str(e)[:60]}"
        ImageDraw.Draw(p).text((4, 3), label, fill=(255, 255, 0)); tiles.append(p); print(label, f"{time.time() - t0:.1f} s", flush=True)
    sheet = Image.new("RGB", (W * cols, H * -(-len(tiles) // cols))); [sheet.paste(p, (i % cols * W, i // cols * H)) for i, p in enumerate(tiles)]; sheet.save(out, quality=88); print("drawn", out)
