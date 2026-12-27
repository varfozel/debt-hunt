"""Reads the finished prefab back the way Unity would: file ids, guids, tiers, transforms."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import os, sys, re, json, glob
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dh_unity as U, uid
WORK = (DH_WORK + "/work/cabin"); EXT = "exterior" in sys.argv; NAME = "DH_CABIN_EXTERIOR_V01" if EXT else "DH_CABIN_INTERIOR_V01"; PREFAB = WORK + "/Assets/Art/Production/Interior/" + NAME + ".prefab"
def where():
    """guid -> file, with my overlay on top of the project"""
    d = dict(U.guids()); d["d0353a89b1f911e48b9e16bdc9f2e058"] = "URP AssetVersion"
    for f in glob.glob(U.ROOT + "/Assets/Art/VisualPrototype/Canopy/*.shader.meta"): d[re.search(r"^guid: (\w+)", open(f, encoding="utf-8").read(), re.M).group(1)] = f[:-5].replace("\\", "/")      # younger than the list of the project
    for a, _, fs in os.walk(WORK + "/Assets"):
        for f in fs:
            if f.endswith(".meta"): d[re.search(r"^guid: (\w+)", open(os.path.join(a, f), encoding="utf-8").read(), re.M).group(1)] = os.path.join(a, f)[:-5].replace("\\", "/")
    return d
def names(path):
    """file id -> mesh name of an FBX"""
    r = U.fbx(path); n = [x.props[1].split(b"\0")[0].decode() for x in r["Objects"].all("Model") if x.props[2] == b"Mesh"]; return {uid.file_id("Mesh", k): k for k in n}      # the node gives the name, not the mesh below it
def renderers(path=PREFAB):
    """one dict per renderer: tier (None = no LODGroup), group, path, W, mesh file and name, material files, shadow; and the raw documents"""
    W = where(); docs = U.split(path); go, tr, mf, mr, lod, box = {}, {}, {}, {}, {}, []; num = lambda b, k: re.search(r"%s: \{fileID: (-?\d+)" % k, b).group(1)
    for c, i, strip, b in docs:
        if c == 1: go[i] = re.search(r"m_Name: (.*)", b).group(1).strip()
        elif c == 4: tr[i] = (num(b, "m_GameObject"), num(b, "m_Father"), U.matrix((U.P.vec(U.P.field(b, "m_LocalPosition")), U.P.vec(U.P.field(b, "m_LocalRotation")), U.P.vec(U.P.field(b, "m_LocalScale")))))
        elif c == 33: mf[num(b, "m_GameObject")] = re.search(r"m_Mesh: \{fileID: (-?\d+), guid: (\w+)", b).groups()
        elif c == 23: mr[i] = (num(b, "m_GameObject"), re.findall(r"fileID: 2100000, guid: (\w+)", b), int(re.search(r"m_CastShadows: (\d)", b).group(1)))
        elif c == 205: lod[num(b, "m_GameObject")] = [(float(p.split()[0]), re.findall(r"renderer: \{fileID: (-?\d+)", p)) for p in b.split("- screenRelativeHeight:")[1:]] + [(re.search(r"m_LocalReferencePoint: (.*)", b).group(1), float(re.search(r"m_Size: (.*)", b).group(1)))]
        elif c == 65: box.append(num(b, "m_GameObject"))
    own = {g: (i, f, M) for i, (g, f, M) in tr.items()}; tier = {}
    for g, ls in lod.items():
        for k, (h, rs) in enumerate(ls[:-1]):
            for r in rs: tier[r] = (k, go[g])
    def world(t): g, f, M = tr[t]; return (world(f) if f != "0" else np.eye(4)) @ M
    def path_(t): g, f, M = tr[t]; return (path_(f) + "/" if f != "0" else "") + go[g]
    out = []; ids = {}
    for r, (g, ms, sh) in mr.items():
        m, q = mf[g]; f = W[q]
        if f not in ids: ids[f] = names(f)
        t = own[g][0]; out.append(dict(id=r, tier=tier.get(r, (None, None))[0], group=tier.get(r, (None, None))[1], path=path_(t), W=world(t), file=f, mesh=ids[f][int(m)], mats=[W[x] for x in ms], shadow=sh))
    return out, dict(go=go, tr=tr, lod=lod, box=box, docs=docs)
