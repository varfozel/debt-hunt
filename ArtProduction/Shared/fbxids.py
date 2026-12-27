"""File ids that Unity gives to the parts of an FBX (.meta with fileIdsGeneration: 2), computed without the editor.
  python fbxids.py FILE.fbx [more.fbx]      lists objects, renderers, meshes, materials and clips with their ids
In code: ids(path) -> {id: (kind, name)},  fid(kind, name) -> id,  root_id(path) -> id of the root GameObject.

The rule was found by comparing with ids that Unity itself wrote: xxHash64 of a text, read as a signed number.
  Mesh, Material, AnimationClip    Type:Mesh-><name of the object>0        a second thing of the same name ends with 1
  GameObject                       Type:GameObject->//RootNode/root/<path>0
  components                       Type:<Kind>->//RootNode/root/<path>/<Kind>0
"root" is the model itself. When the file has one single object on top, that object becomes the root and loses its name.
Checked on 548 references of this project and on models of the Unity packages. Avatar ids follow the same pattern but were not checked."""
import os, re, struct, sys, zlib
M = (1 << 64) - 1
P1, P2, P3, P4, P5 = 11400714785074694791, 14029467366897019727, 1609587929392839161, 9650029242287828579, 2870177450012600261
rotl = lambda x, r: ((x << r) | (x >> (64 - r))) & M

def xxh64(b, seed=0):
    n, i = len(b), 0
    rd = lambda i, k: int.from_bytes(b[i:i + k], "little")
    rnd = lambda a, v: rotl((a + v * P2) & M, 31) * P1 & M
    if n >= 32:
        v = [(seed + P1 + P2) & M, (seed + P2) & M, seed, (seed - P1) & M]
        while i <= n - 32:
            for k in range(4): v[k] = rnd(v[k], rd(i, 8)); i += 8
        h = (rotl(v[0], 1) + rotl(v[1], 7) + rotl(v[2], 12) + rotl(v[3], 18)) & M
        for x in v: h = ((h ^ rnd(0, x)) * P1 + P4) & M
    else:
        h = (seed + P5) & M
    h = (h + n) & M
    while i + 8 <= n: h = (rotl(h ^ rnd(0, rd(i, 8)), 27) * P1 + P4) & M; i += 8
    if i + 4 <= n: h = (rotl(h ^ (rd(i, 4) * P1 & M), 23) * P2 + P3) & M; i += 4
    while i < n: h = rotl(h ^ (b[i] * P5 & M), 11) * P1 & M; i += 1
    h ^= h >> 33; h = h * P2 & M; h ^= h >> 29; h = h * P3 & M; h ^= h >> 32
    return h

def fid(kind, name, count=0):
    h = xxh64(("Type:%s->%s%d" % (kind, name, count)).encode())
    return h - (1 << 64) if h >> 63 else h

ROOT = "//RootNode/root"
def part(kind, path=""):
    """Id of a GameObject or of a component on it, path without the root: part("Animator"), part("SkinnedMeshRenderer", "Body")"""
    at = ROOT + ("/" + path if path else "")
    return fid(kind, at if kind == "GameObject" else at + "/" + kind)

class Node:
    __slots__ = ("name", "props", "kids")

def read(path, wanted=("Objects", "Connections")):
    """Top level nodes of a binary FBX, big arrays are skipped."""
    b = open(path, "rb").read()
    if not b.startswith(b"Kaydara FBX Binary"): return None
    wide = struct.unpack_from("<I", b, 23)[0] >= 7500
    head = struct.Struct("<QQQB" if wide else "<IIIB")
    def node(at):
        end, count, size, k = head.unpack_from(b, at)
        if end == 0: return None, at + head.size
        n = Node(); n.name = b[at + head.size:at + head.size + k].decode("latin1"); n.props = []; n.kids = []
        p = at + head.size + k; stop = p + size
        for _ in range(count):
            t = chr(b[p]); p += 1
            if t in "YCIFDL": f = {"Y": "<h", "C": "<b", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}[t]; n.props.append(struct.unpack_from(f, b, p)[0]); p += struct.calcsize(f)
            elif t in "SR": k = struct.unpack_from("<I", b, p)[0]; n.props.append(b[p + 4:p + 4 + k] if k < 4096 else b""); p += 4 + k
            else: k = struct.unpack_from("<III", b, p)[2]; n.props.append(None); p += 12 + k
        p = stop
        while p < end:
            kid, p = node(p)
            if kid is None: break
            n.kids.append(kid)
        return n, end
    out, at = {}, 27
    while at < len(b) - head.size:
        n, at = node(at)
        if n is None: break
        if n.name in wanted: out[n.name] = n
    return out

_seen = {}
def ids(path):
    """{file id: (kind, path or name)} of everything that a prefab or a scene can refer to in this model."""
    key = (path, os.path.getmtime(path))
    if key in _seen: return _seen[key]
    top = read(path); out = {100100000: ("Prefab", "")}
    if top is None:
        _seen[key] = None; return None
    text = lambda p: p.split(b"\0\1")[0].decode("utf-8", "replace")
    models, mats, stacks, geos, skins = {}, [], [], {}, set()
    for n in top["Objects"].kids:
        if len(n.props) < 3: continue
        i, name, sub = n.props[0], text(n.props[1]), n.props[2].decode("latin1")
        if n.name == "Model": models[i] = (name, sub)
        elif n.name == "Material": mats.append(name)
        elif n.name == "AnimationStack": stacks.append(name)
        elif n.name == "Geometry" and sub == "Mesh": geos[i] = name
        elif n.name == "Deformer" and sub == "Skin": skins.add(i)
    up, mesh, skinned = {}, {}, set()
    links = [k.props for k in top["Connections"].kids if k.name == "C"]
    for l in links:
        if l[1] in models and (l[2] in models or l[2] == 0): up[l[1]] = l[2]
        elif l[1] in geos and l[2] in models: mesh[l[2]] = l[1]
        elif l[1] in skins and l[2] in geos: skinned.add(l[2])
    tops = [i for i in models if up.get(i, 0) == 0]
    keep = "preserveHierarchy: 1" in (open(path + ".meta", encoding="utf-8", errors="ignore").read() if os.path.exists(path + ".meta") else "")
    lone = tops[0] if len(tops) == 1 and not keep else None
    def where(i):
        if i == 0 or i == lone or i not in models: return ""
        p = where(up.get(i, 0)); return (p + "/" if p else "") + models[i][0]
    for kind in ("GameObject", "Transform", "Animator"): out[part(kind)] = (kind, "")
    count = {}
    for i, (name, sub) in models.items():
        p = where(i)
        for kind in ("GameObject", "Transform"): out.setdefault(part(kind, p), (kind, p))
        if i in mesh:
            for kind in (("SkinnedMeshRenderer",) if mesh[i] in skinned else ("MeshFilter", "MeshRenderer")): out[part(kind, p)] = (kind, p)
            k = count.get(name, 0); count[name] = k + 1; out[fid("Mesh", name, k)] = ("Mesh", name)
        if sub == "Camera": out[part("Camera", p)] = ("Camera", p)
        if sub == "Light": out[part("Light", p)] = ("Light", p)
    for kind, names in (("Material", mats), ("AnimationClip", stacks)):
        count = {}
        for name in names: k = count.get(name, 0); count[name] = k + 1; out[fid(kind, name, k)] = (kind, name)
    if os.path.exists(path + ".meta"):    # clips cut out in the import settings
        for name in re.findall(r"^      name: (.+?)\r?$", open(path + ".meta", encoding="utf-8", errors="ignore").read(), re.M): out[fid("AnimationClip", name)] = ("AnimationClip", name)
    stem = os.path.splitext(os.path.basename(path))[0]
    out[fid("Avatar", stem + "Avatar")] = ("Avatar", stem + "Avatar")
    _seen[key] = out
    return out

def root_id(path): return part("GameObject")

if __name__ == "__main__":
    assert part("GameObject") == 919132149155446097 and part("Transform") == -8679921383154817045 and part("Animator") == 5866666021909216657
    for f in sys.argv[1:]:
        print(f); t = ids(f)
        if t is None: print("  a text FBX, not read"); continue
        for i, (kind, name) in sorted(t.items(), key=lambda x: (x[1][0], x[1][1])): print("  %-20s %-44s %d" % (kind, name or "(root)", i))
