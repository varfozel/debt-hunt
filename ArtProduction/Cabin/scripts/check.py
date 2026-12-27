"""Everything that can be checked without the editor. Prints one line per check, ends with 1 when one fails."""
import json, sys, os, re
from final import *
from PIL import Image
bad = 0

def say(ok, *t):
    global bad
    bad += not ok
    print("ok  " if ok else "FAIL", *t)

A = WORK + "/Assets/Art/Production/Interior/"
R, raw = renderers()
INFO = json.load(open(WORK + "/scene/export%s.json" % ("_out" if EXT else "")))
# documents point at each other
ids = [i for c, i, s, b in raw["docs"]]
say(len(ids) == len(set(ids)), len(ids), "documents, all ids different")
inner = [x for c, i, s, b in raw["docs"] for x in re.findall(r"\{fileID: (-?\d+)\}", b) if x != "0"]
say(set(inner) <= set(ids), "inner references lead somewhere")
par = {i: f for i, (g, f, M) in raw["tr"].items()}
kids = {i: re.findall(r"  - \{fileID: (\d+)\}", b.split("m_Children:")[1].split("m_Father")[0]) for c, i, s, b in raw["docs"]
    if c == 4}

say(all(par[k] == i for i, ks in kids.items() for k in ks) and sum(map(len, kids.values())) == len(par) - 1,
    "parents and children agree, one root")

say(set(c for c, i, s, b in raw["docs"]) <= {1, 4, 23, 33, 65, 205}, "only renderers, LODGroups and", len(raw["box"]),
    "box collider on", [raw["go"][g] for g in raw["box"]])

for g, ls in raw["lod"].items():
    h = [x[0] for x in ls[:-1]]
    say(all(a > b for a, b in zip(h, h[1:])) and all(x[1] for x in ls[:-1]) and h[0] < 1,
        "LODGroup %-14s size %.2f heights %s" % (raw["go"][g], ls[-1][1], [round(x, 3) for x in h]))

say(all(r["tier"] is not None for r in R), "every renderer belongs to a LODGroup")
# geometry comes back as it was built
tot = {}
off = 0
facing = []
for r in R:
    if "/Interior/" not in r["file"]: continue
    m = U.unity_mesh(r["file"], r["mesh"])
    i = INFO[str(r["tier"])][r["mesh"]]
    tot[r["tier"]] = tot.get(r["tier"], 0) + len(m["t"])
    off = max(off, np.abs(m["v"].min(0) - i["min"]).max(), np.abs(m["v"].max(0)
        - i["max"]).max()) + 99 * (len(m["t"]) != i["tris"])
    c = m["v"][m["vi"][m["t"]]]
    n = np.cross(c[:, 1] - c[:, 0], c[:, 2] - c[:, 0])
    k = (n * m["n"][m["t"]].mean(1)).sum(1)
    facing.append(((k > 0).mean(), r["mesh"], r["tier"]))
    say("AMBER" in r["mesh"] or m["uv"].min() > -.001 and m["uv"].max() < 1.001, "uv inside", r["mesh"],
        r["tier"]) if m["uv"].min() < -.001 or m["uv"].max() > 1.001 else None

say(off < .002, "bounds and triangle counts of the FBX equal the scene, largest gap %.5f m" % off)
print("     triangles per tier", tot)
say(min(facing)[0] > .97, "faces look the way of their normals, worst", min(facing))
s = U.fbx_mesh(A + NAME + ".fbx", R[0]["mesh"] if "/Interior/" in R[0]["file"]
    else next(r["mesh"] for r in R if "/Interior/" in r["file"]))

q = U.fbx_mesh(U.ROOT + "/Assets/Art/Production/Atlas/DH_COAT_RACK/DH_COAT_RACK_V01.fbx")
say(all(s["settings"].get(k) == q["settings"].get(k) for k in ("UpAxis", "UpAxisSign", "FrontAxis", "FrontAxisSign", "CoordAxis",
    "CoordAxisSign", "UnitScaleFactor")), "axes and unit as in the other FBX files", s["node"])
# materials
W = where()
for f in sorted({m for r in R for m in r["mats"]}):
    if f.startswith(WORK):
        say(re.search(r"(?m)^Material:(?:\n  .*)*?\n  m_Name: (.*)",
            open(f, encoding="utf-8").read()).group(1).strip() == os.path.basename(f)[:-4], "inner name of", os.path.basename(f))
    d = U.material(f)
    g = re.findall(r"guid: (\w+), type: 3", open(f, encoding="utf-8").read())
    lost = [x for x in g if x not in W and not x.startswith("933532a4")]
    print("     unknown guids", lost, "maps", sorted(d["tex"]), "instancing",
        "m_EnableInstancingVariants: 1" in open(f, encoding="utf-8").read()) if f.startswith(WORK) and lost else None
    say(all(x in W or x.startswith("933532a4") for x in g) and {"_BaseMap", "_BumpMap", "_MetallicGlossMap",
        "_OcclusionMap"} <= set(d["tex"]) and "m_EnableInstancingVariants: 1" in open(f, encoding="utf-8").read(), "material",
        os.path.basename(f), d["keys"]) if f.startswith(WORK) else None
# files, metas, pictures
seen = {}
for a, ds, fs in os.walk(WORK + "/Assets"):
    for f in fs:
        p = os.path.join(a, f).replace("\\", "/")
        rel = p[len(WORK) + 1:]
        if f.endswith(".meta"):
            g = re.search(r"^guid: (\w{32})$", open(p, encoding="utf-8").read(), re.M).group(1)
            say(g not in seen, "guid used twice", rel) if g in seen else None
            seen[g] = rel
            say(os.path.exists(p[:-5]), "meta without file", rel) if not os.path.exists(p[:-5]) else None
            continue
        there = os.path.exists(U.ROOT + "/" + rel + ".meta")
        say(os.path.exists(p + ".meta") or there, "no meta", rel) if not (os.path.exists(p + ".meta") or there) else None
        if f.endswith(".png") and "quick" not in sys.argv:
            try:
                im = Image.open(p)
                im.load()
                o = Image.open(U.ROOT + "/" + rel) if os.path.exists(U.ROOT + "/" + rel) else None
                say(o is None or im.size[0] in (o.size[0], o.size[0] // 2) and (o.mode == im.mode or f.endswith("_Normal.png")),
                    "picture", rel, im.size, im.mode, o and (o.size, o.mode)) if o and (o.size != im.size
                    or o.mode != im.mode) else None
            except Exception as e: say(False, "broken picture", rel, e)
P0 = U.guids()
taken = [r for g, r in seen.items() if g in P0 and not P0[g].endswith(r[:-5])]
kept = [r for g, r in seen.items() if g in P0 and P0[g].endswith(r[:-5])]
say(not taken, len(seen) - len(kept), "new guids, none of them used in the project;", len(kept),
    "metas keep the guid of the file they replace", taken)
print("BAD", bad)
sys.exit(bad > 0)
