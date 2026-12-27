"""Finds references that lead nowhere in the text assets of the project, without the editor.
  python checkrefs.py                          the project
  python checkrefs.py --overlay NAME [NAME]    the project with <work>/overlay/NAME laid over it; only these files are reported
  --all    prints every place, not three examples each
  --vague  lists what could not be judged
What it checks: a guid that no .meta in the project, in the packages (Library/PackageCache) or in Unity itself has; a file id that its target does not hold (prefabs with
nested prefabs and FBX files included); the type number; ids inside of one file; GameObjects, components and parents that do not agree; scripts whose class
has another name; #include lines; Resources.Load names; files without a .meta, .meta without a file and guids used twice.
Ends with 1 when something outside of the old prototype scenes and of third party samples is wrong."""
import os, pickle, re, sys, collections, functools
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fbxids
from metas import hidden, PICTURE
import paths
PROJECT, WORK, PKGS = paths.PROJECT, paths.WORK + "/overlay/", paths.packages()
CACHE = paths.fresh(paths.WORK + "/cache") + "/packages.pickle"
OLD = re.compile(r"^Assets/Scenes/(Archive/|SampleScene|SceneForCodex|TerrainScene|fullscene)")
ALIEN = re.compile(r"^Assets/(Mirror/|TextMesh Pro/|ZNS3D/|ScriptTemplates/)")
# Looked at one by one: they stay in the repository and do no harm.
LEFT = (("Assets/Settings/PC_Renderer.asset", "nothing has this guid"),          # probeVolumeResources, a field that URP 17 marks as deprecated and does not read
        ("Assets/Settings/DefaultVolumeProfile.asset", ""),                       # test components of URP, VolumeProfile drops empty ones when it loads
        ("Assets/DefaultNetworkPrefabs.asset", ""), ("Assets/Prefabs/DefaultNetworkPrefabs.asset", ""),   # list of Netcode for GameObjects, the game uses Mirror
        ("Assets/TutorialInfo/Scripts/Readme.cs.meta", ""),                       # icon of the template
        ("Assets/Resources.meta", ".meta without a file"))                        # the folder is empty, git does not keep it
# This tool cannot see them, Unity can: looked at in the editor and in the built game.
BLIND = (("Assets/Art/Production/People/", "no such file id", 9000000), ("Assets/Art/Werewolf/DH_Werewolf_Visual.prefab", "no such file id", 4742473837712756890),    # the avatar of a rig
         ("Assets/Art/Werewolf/Shaders/DH_WolfCommon.hlsl", "#include not found", "shim.hlsl"))       # only read by the test renderer in ArtProduction/Werewolf
blind = lambda r, k: any(r.startswith(p) and k[0].startswith(w) and k[1] == i for p, w, i in BLIND)
left = lambda r, k: any(r == p and k[0].startswith(w) for p, w in LEFT)
YAML = (".prefab", ".unity", ".asset", ".mat", ".controller", ".overrideController", ".anim", ".mask", ".mixer", ".playable", ".lighting", ".terrainlayer", ".physicMaterial",
        ".physicsMaterial", ".renderTexture", ".preset", ".spriteatlas", ".shadervariants", ".guiskin", ".fontsettings", ".flare", ".mesh", ".giparams", ".cubemap")
IMPORTED = {".cs": {11500000}, ".shader": {4800000}, ".compute": {7200000}, ".wav": {8300000}, ".ogg": {8300000}, ".mp3": {8300000}, ".txt": {4900000}, ".json": {4900000},
            ".md": {4900000}, ".bytes": {4900000}, ".csv": {4900000}, ".xml": {4900000}, ".ttf": {12800000, 2100000, 2800000}, ".otf": {12800000, 2100000, 2800000}}
BUILTIN = {"0" * 32, "0000000000000000d000000000000000", "0000000000000000e000000000000000", "0000000000000000f000000000000000"}
REF = re.compile(r"\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*(\d+)\}")
LOCAL = re.compile(r"\{fileID:\s*(-?\d+)\}")
DOC = re.compile(r"^--- !u!(\d+) &(-?\d+)( stripped)?[ \t]*\r?$", re.M)

def meta_guid(p):
    with open(p, encoding="utf-8", errors="ignore") as h: m = re.search(r"^guid: ([0-9a-fA-F]{32})", h.read(300), re.M)
    return m and m.group(1).lower()

def packages():
    have = sorted(PKGS.values())
    if os.path.exists(CACHE):
        names, table = pickle.load(open(CACHE, "rb"))
        if names == have: return table
    table = {}
    for d, _, fs in (x for root in have for x in os.walk(root)):
        for f in fs:
            if f.endswith(".meta"):
                g = meta_guid(os.path.join(d, f))
                if g: table[g] = os.path.join(d, f)[:-5].replace("\\", "/")
    pickle.dump((have, table), open(CACHE, "wb")); return table

class World:
    def __init__(s, overlays):
        s.files, s.guid, s.twice, s.bare, s.lost = {}, {}, [], [], []    # files: project path -> real path
        s.new = set()
        metas = {}
        for base, own in [(PROJECT, False)] + [(WORK + o, True) for o in overlays]:
            for d, ds, fs in os.walk(base + "/Assets"):
                ds[:] = [x for x in ds if not hidden(x)]
                for n in fs + ds:
                    if hidden(n): continue
                    p = (d + "/" + n).replace("\\", "/"); rel = p[len(base) + 1:]
                    if n.endswith(".meta"):
                        if rel in metas and own: continue           # the merge keeps the .meta of the project
                        metas[rel] = p
                    else:
                        s.files[rel] = p
                        if own and n not in ds: s.new.add(rel)
                    if own and n.endswith(".meta"): s.new.add(rel)
        s.metas = metas
        for rel, p in metas.items():
            g = meta_guid(p)
            if not g: s.bare.append(rel + " (no guid in it)"); continue
            if g in s.guid: s.twice.append((g, s.guid[g], rel[:-5]))
            s.guid[g] = rel[:-5]
            if rel[:-5] not in s.files: s.lost.append(rel)
        s.bare += [r for r in s.files if r + ".meta" not in metas]
        s.pkg = packages()
    def real(s, g):
        g = g.lower()
        if g in s.guid: return s.files.get(s.guid[g])
        return s.pkg.get(g)

@functools.lru_cache(None)
def text(path): return open(path, encoding="utf-8", errors="ignore").read()

@functools.lru_cache(None)
def docs(path):
    t = text(path); found = list(DOC.finditer(t))
    return [(int(m.group(1)), int(m.group(2)), bool(m.group(3)), t[m.end():found[k + 1].start() if k + 1 < len(found) else len(t)]) for k, m in enumerate(found)]

def held(world, path, seen=()):
    """All file ids that can be referred to in a text asset, and whether the list is complete."""
    key = ("held", path)
    if key in held.memo: return held.memo[key]
    out = {i for _, i, _, _ in docs(path)}; unsure = False
    if path.endswith(".prefab"): out.add(100100000)    # the prefab file itself, what m_SourcePrefab names
    for cls, i, strip, body in docs(path):
        if cls != 1001 or strip: continue
        m = re.search(r"m_SourcePrefab: " + REF.pattern, body)
        src = m and world.real(m.group(2))
        if not src or src in seen: unsure = True; continue
        inner, whole = (fbxids.ids(src), True) if src.lower().endswith(".fbx") else held(world, src, seen + (path,)) if src.endswith(".prefab") else (None, False)
        unsure |= not whole
        if inner is None: unsure = True; continue
        out |= {(i ^ k) & 0x7FFFFFFFFFFFFFFF for k in inner}    # how Unity names the parts of a nested prefab from outside
    held.memo[key] = out, not unsure
    return held.memo[key]
held.memo = {}

def right(world, i, path):
    """True, False or None when unknown"""
    e = os.path.splitext(path)[1]; low = e.lower()
    if low in PICTURE:
        if i in (2800000, 8900000, 21300000, 11700000): return True
        m = path + ".meta"; return str(i) in text(m) if os.path.exists(m) else None
    if low in IMPORTED: return i in IMPORTED[low]
    if low == ".fbx": t = fbxids.ids(path); return None if t is None else i in t
    if e in YAML:
        if not text(path).startswith("%YAML"): return None      # saved in binary
        have, whole = held(world, path); return i in have or (False if whole else None)
    return None

def main():
    if not paths.fetched(): sys.exit("Library/PackageCache is missing: open the project in Unity once, then try again.")
    a = sys.argv[1:]; every = "--all" in a
    over = [n for n in a[a.index("--overlay") + 1:] if not n.startswith("--")] if "--overlay" in a else []
    w = World(over); wrong = collections.defaultdict(list); count = collections.Counter(); unsure = 0; vague = collections.defaultdict(list)
    look = [r for r in sorted(set(w.files) | set(w.metas)) if not over or r in w.new]
    for rel in look:
        p = w.files.get(rel) or w.metas.get(rel); e = os.path.splitext(rel)[1]
        if os.path.isdir(p): continue
        if e in YAML or e == ".meta":
            t = text(p)
            if e in YAML and not t.startswith("%YAML"): count["binary"] += 1; continue
            count["files"] += 1
            for i, g, kind in REF.findall(t):
                i, kind, g = int(i), int(kind), g.lower(); count["references"] += 1
                if g in BUILTIN: continue
                q = w.real(g)
                if q is None: wrong["nothing has this guid", g].append(rel); continue
                ok = right(w, i, q); name = w.guid.get(g) or q
                if ok is False: wrong["no such file id in " + name, i].append(rel)
                elif ok is None: unsure += 1; vague[name].append((rel, i))
                want = 2 if os.path.splitext(q)[1] in YAML and not q.endswith((".prefab", ".unity")) else 3
                if kind != want and i: wrong["type %d instead of %d for %s" % (kind, want, name), i].append(rel)
        if e in YAML:
            mine = {i for _, i, _, _ in docs(p)}; ids = collections.Counter(i for _, i, _, _ in docs(p))
            for i, n in ids.items():
                if n > 1: wrong["id used twice in the file", i].append(rel)
            for cls, i, strip, body in docs(p):
                for k in LOCAL.findall(body):
                    if int(k) and int(k) not in mine: wrong["points at a missing id of its own file", int(k)].append(rel)
                if strip: continue
                if cls == 114:
                    m = re.search(r"m_Script: " + REF.pattern, body); q = m and w.real(m.group(2))
                    if q and q.endswith(".cs"):
                        stem = os.path.splitext(os.path.basename(q))[0]
                        if not re.search(r"\b(class|struct)\s+%s\b" % re.escape(stem), text(q)): wrong["no class %s in its script" % stem, i].append(rel)
                    elif re.search(r"m_Script: \{fileID: 0\}", body): wrong["component without a script", i].append(rel)
            if e in (".prefab", ".unity"):
                objs = {i: (cls, strip, body) for cls, i, strip, body in docs(p)}
                for i, (cls, strip, body) in objs.items():
                    if strip: continue
                    if cls == 1:
                        for k in re.findall(r"- component: \{fileID: (-?\d+)\}", body):
                            o = objs.get(int(k))
                            if o and "m_GameObject: {fileID: %d}" % i not in o[2]: wrong["component of another object", int(k)].append(rel)
                    elif cls in (4, 224):
                        for k in re.findall(r"^  - \{fileID: (-?\d+)\}", body, re.M):
                            o = objs.get(int(k))
                            if o and not o[1] and "m_Father: {fileID: %d}" % i not in o[2]: wrong["child with another parent", int(k)].append(rel)
        elif e in (".shader", ".hlsl", ".cginc", ".compute"):
            count["shader files"] += 1
            for inc in re.findall(r'^\s*#\s*include(?:_with_pragmas)?\s+"([^"]+)"', re.sub(r"/\*.*?\*/", "", text(p), flags=re.S), re.M):
                near = os.path.normpath(os.path.join(os.path.dirname(rel), inc)).replace("\\", "/")
                if inc.startswith("Packages/"): name, _, rest = inc[9:].partition("/"); ok = name in PKGS and os.path.exists(PKGS[name] + "/" + rest)
                else: ok = inc in w.files or near in w.files or os.path.exists(os.path.join(os.path.dirname(p), inc)) or os.path.exists(paths.DATA + "/CGIncludes/" + inc)
                if not ok: wrong["#include not found", inc].append(rel)
        elif e == ".asmdef":
            for g in re.findall(r"GUID:([0-9a-f]{32})", text(p)):
                if w.real(g) is None: wrong["nothing has this guid", g].append(rel)
        elif e == ".cs" and "/Editor/" not in rel:
            for n in re.findall(r'Resources\.Load(?:<[^>]+>|All<[^>]+>)?\(\s*"([^"]+)"\s*[,)]', text(p)):
                have = any(re.search(r"/Resources/" + re.escape(n) + r"(\.[^/.]+|/.*)$", f) for f in w.files)
                if not have: wrong["Resources.Load finds nothing", n].append(rel)
    for r in w.bare:
        if not over or r in w.new: wrong["no .meta", ""].append(r)
    for r in w.lost:
        if not over or r in w.new: wrong[".meta without a file", ""].append(r)
    for g, x, y in w.twice:
        if not over or x in w.new or y in w.new: wrong["guid used twice", g].append(x + "  and  " + y)
    bad = 0
    groups = (("OLD PROTOTYPE SCENES (not in the build)", lambda r, k: OLD.search(r)), ("THIRD PARTY FOLDERS", lambda r, k: ALIEN.search(r)), ("HARMLESS LEFTOVERS", left), ("RIGHT IN UNITY, THIS TOOL CANNOT JUDGE THEM", blind),
              ("THE GAME", lambda r, k: not OLD.search(r) and not ALIEN.search(r) and not left(r, k) and not blind(r, k)))
    for title, test in groups:
        part = {k: [r for r in v if test(r, k)] for k, v in wrong.items()}; part = {k: v for k, v in part.items() if v}
        print("\n%s: %d kinds of trouble" % (title, len(part)))
        if title == "THE GAME": bad = len(part)
        for (what, which), places in sorted(part.items(), key=lambda x: (x[0][0], -len(x[1]))):
            c = collections.Counter(places); show = c.most_common(None if every else 3)
            print("  %s %s  x%d in %d files: %s%s" % (what, which, len(places), len(c), ", ".join(k for k, _ in show), "" if len(show) == len(c) else ", ..."))
    print("\n%d text assets, %d references, %d could not be judged (binary files, models that are not FBX, scripted importers)%s" % (count["files"], count["references"], unsure,
          ", %d assets saved in binary" % count["binary"] if count["binary"] else ""))
    if "--vague" in a:
        for name, places in sorted(vague.items()): print("  %s: %s" % (name, ", ".join("%s (%d)" % x for x in sorted(set(places))[:3])))
    return 1 if bad else 0

if __name__ == "__main__": sys.exit(main())
