"""Flatten a Unity prefab or scene (text YAML) into named objects with world matrices.
Nested prefabs are followed. Used to know what stands where without opening the editor.
  python prefab.py PATH [--depth N] [--grep TEXT] [--comp]
  python prefab.py --guids      writes the list guid -> file anew, other scripts read it
"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re, sys, os, math, functools
ROOT = DH_PROJECT

@functools.lru_cache(None)
def guids():
    import pickle
    cache = (DH_WORK + "/cc/guids.pickle")
    if os.path.exists(cache) and "--fresh" not in sys.argv:
        return pickle.load(open(cache, "rb"))
    table = {}
    for base, dirs, files in os.walk(ROOT + "/Assets"):
        for f in files:
            if f.endswith(".meta"):
                p = base + "/" + f
                with open(p, "r", encoding="utf-8", errors="ignore") as h:
                    m = re.search(r"guid: ([0-9a-f]{32})", h.read(400))
                if m: table[m.group(1)] = p[:-5].replace("\\", "/")
    os.makedirs(os.path.dirname(cache), exist_ok=True)
    pickle.dump(table, open(cache, "wb"))
    return table

def quat_mul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return (aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz)

def rot(q, v):
    x, y, z, w = q; vx, vy, vz = v
    tx, ty, tz = 2*(y*vz-z*vy), 2*(z*vx-x*vz), 2*(x*vy-y*vx)
    return (vx+w*tx+y*tz-z*ty, vy+w*ty+z*tx-x*tz, vz+w*tz+x*ty-y*tx)

IDENT = ((0., 0., 0.), (0., 0., 0., 1.), (1., 1., 1.))
def compose(p, c):
    pos = rot(p[1], tuple(a*b for a, b in zip(p[2], c[0])))
    return (tuple(a+b for a, b in zip(p[0], pos)), quat_mul(p[1], c[1]), tuple(a*b for a, b in zip(p[2], c[2])))

def vec(s):
    return tuple(float(x) for x in re.findall(r": (-?[\d.eE+-]+)", s))

class Node:
    __slots__ = ("name", "active", "comps", "children", "local", "tid", "gid", "source", "lights", "boxes", "scripts")
    def __init__(s):
        s.name = ""; s.active = True; s.comps = []; s.children = []; s.local = IDENT; s.tid = s.gid = None
        s.source = None; s.lights = []; s.boxes = []; s.scripts = []

def split(path):
    text = open(path, encoding="utf-8", errors="ignore").read()
    parts = re.split(r"^--- !u!(\d+) &(-?\d+)( stripped)?\r?\n", text, flags=re.M)
    for i in range(1, len(parts), 4):
        yield int(parts[i]), parts[i+1], bool(parts[i+2]), parts[i+3]

@functools.lru_cache(None)
def raw(path):
    return list(split(path))

def field(body, key, default=None):
    m = re.search(r"^  %s: (.*?)\r?$" % re.escape(key), body, re.M)
    return m.group(1) if m else default

def load(path, seen=()):
    """returns list of root nodes and dict from fileID (transform or gameobject) to node"""
    if path in seen or not path or not os.path.exists(path): return [], {}
    if not path.endswith((".prefab", ".unity")):
        n = Node(); n.name = os.path.splitext(os.path.basename(path))[0]; n.source = path
        return [n], {}
    objs, trans, ids = {}, {}, {}
    children, instances, stripped = [], [], {}
    for cls, fid, strip, body in raw(path):
        if strip:
            src = re.search(r"m_CorrespondingSourceObject: \{fileID: (-?\d+)", body)
            inst = re.search(r"m_PrefabInstance: \{fileID: (-?\d+)", body)
            stripped[fid] = (inst.group(1) if inst else None, src.group(1) if src else None)
            continue
        if cls == 1:
            n = objs.setdefault(fid, Node()); n.gid = fid
            n.name = field(body, "m_Name", ""); n.active = field(body, "m_IsActive", "1") == "1"
        elif cls in (4, 224):
            go = re.search(r"m_GameObject: \{fileID: (-?\d+)", body).group(1)
            n = objs.setdefault(go, Node()); n.tid = fid; trans[fid] = n
            n.local = (vec(field(body, "m_LocalPosition")), vec(field(body, "m_LocalRotation")), vec(field(body, "m_LocalScale")))
            father = re.search(r"m_Father: \{fileID: (-?\d+)", body).group(1)
            children.append((fid, father))
        elif cls == 1001:
            instances.append((fid, body))
        else:
            m = re.search(r"m_GameObject: \{fileID: (-?\d+)", body)
            if not m: continue
            n = objs.setdefault(m.group(1), Node()); n.comps.append(cls)
            if cls == 108:
                n.lights.append((field(body, "m_Type"), field(body, "m_Color"), field(body, "m_Intensity"), field(body, "m_Range"), field(body, "m_Enabled")))
            if cls == 65:
                n.boxes.append((vec(field(body, "m_Center")), vec(field(body, "m_Size")), field(body, "m_IsTrigger")))
            if cls == 114:
                g = re.search(r"m_Script: \{fileID: -?\d+, guid: ([0-9a-f]{32})", body)
                if g: n.scripts.append(os.path.basename(guids().get(g.group(1), g.group(1))))
    roots, inst_nodes = [], {}
    for fid, body in instances:
        g = re.search(r"m_SourcePrefab: \{fileID: -?\d+, guid: ([0-9a-f]{32})", body)
        src = guids().get(g.group(1)) if g else None
        sub, table = load(src, seen + (path,)) if src else ([], {})
        for m in re.finditer(r"- target: \{fileID: (-?\d+), guid: [0-9a-f]+,\s*type: \d+\}\s*propertyPath: (\S+)\s*value: ?(.*?)\r?\n", body):
            tid, prop, val = m.groups()
            node = table.get(tid)
            if node is None and sub: node = sub[0] if prop.startswith("m_Local") or prop == "m_Name" else None
            if node is None: continue
            if prop == "m_Name": node.name = val
            elif prop == "m_IsActive": node.active = val == "1"
            elif prop.startswith(("m_LocalPosition", "m_LocalRotation", "m_LocalScale")):
                k, axis = prop.split("."); i = {"m_LocalPosition": 0, "m_LocalRotation": 1, "m_LocalScale": 2}[k]
                loc = [list(x) for x in node.local]; loc[i]["xyzw".index(axis)] = float(val); node.local = tuple(tuple(x) for x in loc)
        for n in sub:
            if n.source is None: n.source = src
        parent = re.search(r"m_TransformParent: \{fileID: (-?\d+)", body).group(1)
        inst_nodes[fid] = (sub, table)
        children.append((sub, parent))
    allt = dict(trans)
    for fid, (inst, src) in stripped.items():
        if inst in inst_nodes and src in inst_nodes[inst][1]: allt[fid] = inst_nodes[inst][1][src]
        elif inst in inst_nodes and inst_nodes[inst][0]: allt[fid] = inst_nodes[inst][0][0]
    for child, father in children:
        nodes = child if isinstance(child, list) else [trans[child]]
        for n in nodes:
            if father == "0" or father not in allt: roots.append(n)
            else: allt[father].children.append(n)
    table = dict(allt)
    for gid, n in objs.items(): table[gid] = n
    return roots, table

def walk(node, parent=IDENT, depth=0, active=True):
    m = compose(parent, node.local); a = active and node.active
    yield node, m, depth, a
    for c in node.children: yield from walk(c, m, depth+1, a)

def yaw(q):
    f = rot(q, (0, 0, 1)); return math.degrees(math.atan2(f[0], f[2]))

if __name__ == "__main__" and "--guids" in sys.argv:
    sys.argv.append("--fresh"); print(len(guids()), "guids"); sys.exit()
if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    depth = int(sys.argv[sys.argv.index("--depth")+1]) if "--depth" in sys.argv else 99
    grep = sys.argv[sys.argv.index("--grep")+1].lower() if "--grep" in sys.argv else None
    path = args[0] if os.path.exists(args[0]) else ROOT + "/" + args[0]
    for r in load(path)[0]:
        for n, m, d, a in walk(r):
            if d > depth or (grep and grep not in n.name.lower()): continue
            extra = []
            if n.source: extra.append("<" + os.path.basename(n.source) + ">")
            if n.scripts: extra.append("+".join(n.scripts))
            if n.lights: extra.append("LIGHT " + str(n.lights))
            if n.boxes and "--comp" in sys.argv: extra.append("BOX " + str(n.boxes))
            print("  "*d + ("" if a else "(off) ") + n.name, "%.2f %.2f %.2f" % m[0], "yaw %.0f" % yaw(m[1]), *extra)
