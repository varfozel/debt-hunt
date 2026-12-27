"""Reads what the Unity project stores (prefabs, FBX, native meshes, materials) into plain numpy, in Unity coordinates
as they are after the project's own import (ProductionSource turns every model half round). No Unity needed."""
import re, os, struct, zlib, functools, math, json
import numpy as np
import paths
ROOT = paths.PROJECT

@functools.lru_cache(None)
def guids():
    """guid -> file of the project; build.py writes the list anew at every call"""
    f = paths.BUILD + "/project_guids.json"
    return json.load(open(f, encoding="utf-8")) if os.path.exists(f) else paths.scan_guids()

# --- FBX binary ----------------------------------------------------------------------------------
class El:
    __slots__ = ("id", "props", "kids")
    def __init__(s, i, p, k):
        s.id = i
        s.props = p
        s.kids = k
    def __getitem__(s, k):
        for c in s.kids:
            if c.id == k: return c
    def all(s, k): return [c for c in s.kids if c.id == k]

def fbx(path):
    d = open(path, "rb").read()
    ver = struct.unpack_from("<I", d, 23)[0]
    wide = ver >= 7500
    def node(o):
        if wide:
            end, n, plen = struct.unpack_from("<QQQ", d, o)
            o += 24
        else:
            end, n, plen = struct.unpack_from("<III", d, o)
            o += 12
        nl = d[o]
        o += 1
        name = d[o:o+nl].decode()
        o += nl
        if end == 0: return None, o
        props = []
        for _ in range(n):
            t = chr(d[o])
            o += 1
            if t == "Y":
                props.append(struct.unpack_from("<h", d, o)[0])
                o += 2
            elif t == "C":
                props.append(d[o])
                o += 1
            elif t == "I":
                props.append(struct.unpack_from("<i", d, o)[0])
                o += 4
            elif t == "F":
                props.append(struct.unpack_from("<f", d, o)[0])
                o += 4
            elif t == "D":
                props.append(struct.unpack_from("<d", d, o)[0])
                o += 8
            elif t == "L":
                props.append(struct.unpack_from("<q", d, o)[0])
                o += 8
            elif t in "SR":
                n2 = struct.unpack_from("<I", d, o)[0]
                o += 4
                props.append(d[o:o+n2])
                o += n2
            else:
                n2, enc, cl = struct.unpack_from("<III", d, o)
                o += 12
                raw = d[o:o+cl]
                o += cl
                if enc: raw = zlib.decompress(raw)
                props.append(np.frombuffer(raw, {"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "u1"}[t], n2))
        kids = []
        while o < end:
            k, o = node(o)
            if k is None: break
            kids.append(k)
        return El(name, props, kids), end
    o = 27
    tops = []
    while True:
        k, o = node(o)
        if k is None: break
        tops.append(k)
    return El("root", [], tops)

NUMBERED = ("Geometry", "Model", "Material", "NodeAttribute", "Document", "C")

def fbx_content(path):
    """everything in an FBX except the header (time, path of the scene) and the object numbers, which are new at every export"""
    out = []
    def walk(e):
        if e.id == "FBXHeaderExtension": return
        out.append(e.id)
        for p in e.props:
            if not (isinstance(p, int) and e.id in NUMBERED):
                out.append(p.tobytes() if isinstance(p, np.ndarray) else p)
        for k in e.kids: walk(k)
    walk(fbx(path))
    return out

def p70(el):
    out = {}
    p = el["Properties70"] if el else None
    for c in (p.kids if p else []): out[c.props[0].decode()] = c.props[4:]
    return out

def euler(x, y, z):
    x, y, z = map(math.radians, (x, y, z))
    X = np.array([[1,0,0],[0,math.cos(x),-math.sin(x)],[0,math.sin(x),math.cos(x)]])
    Y = np.array([[math.cos(y),0,math.sin(y)],[0,1,0],[-math.sin(y),0,math.cos(y)]])
    Z = np.array([[math.cos(z),-math.sin(z),0],[math.sin(z),math.cos(z),0],[0,0,1]])
    return Z @ Y @ X

def layer(geo, name, val, idx, dim, corners, vidx, poly):
    el = geo[name]
    if el is None: return None
    data = np.asarray(el[val].props[0], float).reshape(-1, dim)
    if el[idx] is not None and len(el[idx].props[0]): data = data[np.asarray(el[idx].props[0])]
    m = el["MappingInformationType"].props[0].decode()
    if m == "ByPolygonVertex": return data
    if m in ("ByVertice", "ByVertex"): return data[vidx]
    if m == "ByPolygon": return data[poly]
    return np.repeat(data[:1], corners, 0)

@functools.lru_cache(None)
def fbx_mesh(path, name=None):
    """dict v (n,3) t (m,3 corner triples) vi (corner -> vertex) n uv (corner) mat (per tri) names ; Unity space"""
    r = fbx(path)
    g = r["Objects"].all("Geometry")
    title = lambda x: x.props[1].split(b"\0")[0].decode()
    geo = [x for x in g if x.props[2] == b"Mesh" and (name in (None, title(x)) or len(g) == 1)][0]
    models = [x for x in r["Objects"].all("Model") if x.props[2] == b"Mesh" and name in (None, title(x))]
    v = np.asarray(geo["Vertices"].props[0], float).reshape(-1, 3)
    pi = np.asarray(geo["PolygonVertexIndex"].props[0]).astype(int)
    ends = np.where(pi < 0)[0]
    vi = np.where(pi < 0, ~pi, pi)
    starts = np.r_[0, ends[:-1] + 1]
    count = ends - starts + 1
    poly = np.repeat(np.arange(len(starts)), count)
    N = layer(geo, "LayerElementNormal", "Normals", "NormalsIndex", 3, len(vi), vi, poly)
    U = layer(geo, "LayerElementUV", "UV", "UVIndex", 2, len(vi), vi, poly)
    me = geo["LayerElementMaterial"]
    mat = np.zeros(len(starts), int)
    if me is not None:
        a = np.asarray(me["Materials"].props[0]).astype(int)
        mat = a if len(a) == len(starts) else np.full(len(starts), a[0] if len(a) else 0)
    tris = []
    tm = []
    for k in range(2, count.max()):
        ok = count > k
        tris.append(np.stack([starts[ok], starts[ok] + k - 1, starts[ok] + k], 1))
        tm.append(mat[ok])
    tris = np.concatenate(tris)
    tm = np.concatenate(tm)
    # node transform (what Unity bakes with "bake axis conversion")
    p = p70(models[0])
    s = np.array(p.get("Lcl Scaling", (1, 1, 1)), float)
    R = euler(*p.get("Lcl Rotation", (0, 0, 0)))
    T = np.array(p.get("Lcl Translation", (0, 0, 0)), float)
    gs = p70(r["GlobalSettings"])
    unit = float(gs.get("UnitScaleFactor", [1])[0]) / 100
    v = (v * s) @ R.T + T
    if N is not None: N = N @ R.T
    v = v * unit
    names = [x.props[1].split(b"\0")[0].decode() for x in r["Objects"].all("Material")]
    up = gs.get("UpAxis", [1])[0]
    return dict(v=v, vi=vi, t=tris, n=N, uv=U, mat=tm, names=names, settings=gs, node=p,
        node_name=models[0].props[1].split(b"\0")[0].decode(),
                geo_name=geo.props[1].split(b"\0")[0].decode(), models=len(models), geos=len(g))

# --- native meshes (text YAML) -------------------------------------------------------------------
FM = {0: ("<f4", 4), 1: ("<f2", 2), 2: ("u1", 1), 3: ("i1", 1), 4: ("<u2", 2), 5: ("<i2", 2)}

@functools.lru_cache(None)
def asset_mesh(path):
    s = open(path, encoding="utf-8").read()
    s = s[s.index("Mesh:"):]
    subs = [(int(a), int(b)) for a, b in re.findall(r"firstByte: (\d+)\s+indexCount: (\d+)", s)]
    wide = int(re.search(r"m_IndexFormat: (\d)", s).group(1))
    idx = np.frombuffer(bytes.fromhex(re.search(r"m_IndexBuffer: ([0-9a-f]*)", s).group(1)), "<u4" if wide else "<u2").astype(int)
    vd = s[s.index("m_VertexData:"):]
    n = int(re.search(r"m_VertexCount: (\d+)", vd).group(1))
    ch = [tuple(map(int, m)) for m in re.findall(r"- stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)", vd)]
    data = bytes.fromhex(re.search(r"_typelessdata: ([0-9a-f]*)", vd).group(1))
    stride = {}
    for st, off, f, d in ch:
        if d & 15: stride[st] = max(stride.get(st, 0), off + FM[f][1] * (d & 15))
    stride = {k: (v + 3) // 4 * 4 for k, v in stride.items()}
    start = {}
    at = 0
    for st in sorted(stride):
        start[st] = at
        at = (at + stride[st] * n + 15) // 16 * 16
    def get(i):
        st, off, f, d = ch[i]
        d &= 15
        if not d: return None
        a = np.ndarray((n, d), FM[f][0], data, start[st] + off, (stride[st], FM[f][1])).astype(float)
        return a / 255 if f == 2 else a
    v, nr, uv = get(0), get(1), get(4)
    tris, mat = [], []
    for k, (fb, c) in enumerate(subs):
        i = fb // (4 if wide else 2)
        t = idx[i:i+c].reshape(-1, 3)
        tris.append(t)
        mat.append(np.full(len(t), k))
    # triangles index vertices directly here: corner == vertex
    return dict(v=v[:, :3], vi=np.arange(n), t=np.concatenate(tris), n=nr[:, :3] if nr is not None else None,
                uv=uv[:, :2] if uv is not None else np.zeros((n, 2)), mat=np.concatenate(mat), names=[])

def unity_mesh(path, name=None):
    """v, t (clockwise as Unity wants it), corner normals, corner uv, material slot. FBX: x is mirrored, _Size files become unit cubes."""
    if path.endswith(".asset"): return asset_mesh(path)
    m = dict(fbx_mesh(path, name) if name else fbx_mesh(path))
    F = np.array([-1., 1, 1])
    m["v"] = m["v"] * F
    m["n"] = m["n"] * F
    m["t"] = m["t"][:, [0, 2, 1]]
    if "/Atlas/" in path: m["mat"] = np.zeros(len(m["t"]), int)
    else:                                   # sub meshes follow the order in which the slots are used
        used = [k for k in range(max(len(m["names"]), 1)) if (m["mat"] == k).any()] or [0]
        m["mat"] = np.array([used.index(k) for k in m["mat"]])
    if "_Size" in path:
        lo, hi = m["v"].min(0), m["v"].max(0)
        size = hi - lo
        m["v"] = m["v"] / size
        m["n"] = m["n"] * size
        m["n"] /= np.linalg.norm(m["n"], axis=1, keepdims=True)
    return m

# --- prefabs -------------------------------------------------------------------------------------
IDENT = ((0., 0., 0.), (0., 0., 0., 1.), (1., 1., 1.))

@functools.lru_cache(None)
def split(path):
    """the documents of a prefab: class, file id, stripped or not, text"""
    s = open(path, encoding="utf-8", errors="ignore").read()
    p = re.split(r"^--- !u!(\d+) &(-?\d+)( stripped)?\r?\n", s, flags=re.M)
    return [(int(p[i]), p[i + 1], bool(p[i + 2]), p[i + 3]) for i in range(1, len(p), 4)]

def vec(s): return tuple(float(x) for x in re.findall(r": (-?[\d.eE+-]+)", s))

def field(body, key, default=None):
    m = re.search(r"^  %s: (.*?)\r?$" % re.escape(key), body, re.M)
    return m.group(1) if m else default

class N:
    __slots__ = ("name", "active", "local", "kids", "mesh", "mats", "on", "tid", "gid", "source", "parent", "lods", "rid",
        "shadow")
    def __init__(s):
        s.name = ""
        s.active = True
        s.local = IDENT
        s.kids = []
        s.mesh = None
        s.mats = []
        s.on = False
        s.tid = s.gid = s.source = s.parent = None
        s.lods = []
        s.rid = None
        s.shadow = 1

def ref(txt):
    m = re.search(r"\{fileID: (-?\d+)(?:, guid: ([0-9a-f]{32}))?", txt)
    return (m.group(1), m.group(2)) if m else (None, None)

def load(path):
    """Only prefabs without nested instances (all location prefabs and variants are flat)."""
    go, tr, rend = {}, {}, {}
    links = []
    for cls, fid, strip, body in split(path):
        if strip: continue
        if cls == 1:
            n = go.setdefault(fid, N())
            n.gid = fid
            n.name = field(body, "m_Name", "")
            n.active = field(body, "m_IsActive", "1") == "1"
        elif cls == 4:
            n = go.setdefault(re.search(r"m_GameObject: \{fileID: (-?\d+)", body).group(1), N())
            n.tid = fid
            tr[fid] = n
            n.local = (vec(field(body, "m_LocalPosition")), vec(field(body, "m_LocalRotation")), vec(field(body, "m_LocalScale")))
            links.append((fid, re.search(r"m_Father: \{fileID: (-?\d+)", body).group(1)))
        elif cls == 33:
            n = go.setdefault(re.search(r"m_GameObject: \{fileID: (-?\d+)", body).group(1), N())
            n.mesh = guids().get(ref(field(body, "m_Mesh"))[1])
        elif cls == 23:
            n = go.setdefault(re.search(r"m_GameObject: \{fileID: (-?\d+)", body).group(1), N())
            n.on = field(body, "m_Enabled") == "1"
            n.rid = fid
            n.shadow = int(field(body, "m_CastShadows"))
            blk = body[body.index("m_Materials:"):body.index("m_StaticBatchInfo")]
            n.mats = [guids().get(g) for g in re.findall(r"guid: ([0-9a-f]{32})", blk)]
        elif cls == 205:
            n = go.setdefault(re.search(r"m_GameObject: \{fileID: (-?\d+)", body).group(1), N())
            for part in body.split("- screenRelativeHeight:")[1:]:
                n.lods.append((float(part.split()[0]), re.findall(r"renderer: \{fileID: (-?\d+)", part)))
    roots = []
    for c, f in links:
        if f in tr:
            tr[f].kids.append(tr[c])
            tr[c].parent = tr[f]
        else: roots.append(tr[c])
    return roots

def matrix(t):
    (px, py, pz), (x, y, z, w), (sx, sy, sz) = t
    R = np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
        [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])
    M = np.eye(4)
    M[:3, :3] = R * np.array([sx, sy, sz])
    M[:3, 3] = (px, py, pz)
    return M

def walk(n, M=np.eye(4), on=True, path=""):
    W = M @ matrix(n.local)
    a = on and n.active
    p = path + "/" + n.name
    yield n, W, a, p
    for k in n.kids: yield from walk(k, W, a, p)

FAR = ("Production LOD1", "Production LOD2", "Tier1", "Tier2")

def parts(path, tier=0):
    """visible renderers of the nearest tier: (path, name, matrix, mesh file, material files)"""
    for r in load(path):
        for n, W, a, p in walk(r):
            if a and n.on and n.mesh and n.name not in FAR: yield p, n.name, W, n.mesh, n.mats

# --- materials -----------------------------------------------------------------------------------
@functools.lru_cache(None)
def material(path):
    s = open(path, encoding="utf-8").read()
    out = dict(name=os.path.basename(path)[:-4], tex={}, num={}, col={}, keys=re.findall(r"^  - (_\w+)", s, re.M))
    out["shader"] = guids().get(ref(re.search(r"m_Shader: (.*)", s).group(1))[1], re.search(r"m_Shader: (.*)", s).group(1))
    for k, body in re.findall(r"- (_\w+):\s*\n\s+m_Texture: (\{[^}]*\}[^\n]*(?:\n\s+m_Scale:[^\n]*\n\s+m_Offset:[^\n]*)?)", s):
        g = ref(body)[1]
        if g:
            sc = re.search(r"m_Scale: \{x: ([-\d.e]+), y: ([-\d.e]+)", body)
            of = re.search(r"m_Offset: \{x: ([-\d.e]+), y: ([-\d.e]+)", body)
            out["tex"][k] = (guids().get(g, g), tuple(map(float, sc.groups())) if sc else (1, 1),
                tuple(map(float, of.groups())) if of else (0, 0))
    for k, v in re.findall(r"- (_\w+): (-?[\d.eE+-]+)\s*$", s, re.M): out["num"][k] = float(v)
    for k, r, g, b, a in re.findall(r"- (_\w+): \{r: ([-\d.eE]+), g: ([-\d.eE]+), b: ([-\d.eE]+), a: ([-\d.eE]+)\}", s):
        out["col"][k] = tuple(map(float, (r, g, b, a)))
    return out
