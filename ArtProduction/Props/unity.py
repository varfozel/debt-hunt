"""Writes what Unity needs around the finished shapes and pictures: .meta files, one material and one prefab per prop.
Reads the look of the .meta and .mat files from finished props of the project, so the settings are those of the family.
make.py calls it. The files go to out/Assets first, make.py --install copies them into the project."""
import glob, hashlib, json, os, re, shutil, sys
import fbxids
from place import OUT, PROJECT
FAMILY = f"{PROJECT}/Assets/Art/Production"
PLACE = "Assets/Campaign/Props"
read = lambda p: open(p, encoding="utf-8", newline="").read().replace("\r\n", "\n")
guid = lambda rel: hashlib.md5(("debt hunt kit2 " + rel).encode()).hexdigest()
num = lambda *a: int(hashlib.md5("|".join(map(str, a)).encode()).hexdigest()[:15], 16) + 10 ** 6
# how far (metres) the tiers 0, 1, 2 reach at 60 degrees with the PC setting (LOD bias 2); a prop that is not in the list gets the middle one
REACH = {"DH_BEAR_TRAP_V01": (7, 18, 60), "DH_SAFE_V01": (7, 18, 90), "DH_BELL_V01": (13, 34, 320), "DH_CRATE_LOST_V01": (9, 24, 180), "DH_PACK_DEAD_V01": (8, 20, 120),
         "DH_BINOCULARS_V01": (8, 20, 110), "DH_TINS_V01": (8, 20, 90), "DH_YARD_LIGHT_V01": (9, 24, 160), "DH_BRACES_V01": (7, 18, 90), "DH_TORCH_ANGLE": (2.5, 9, 70)}
SIZE = {"DH_BEAR_TRAP_V01": 1024, "DH_TINS_V01": 1024, "DH_YARD_LIGHT_V01": 1024, "DH_BRACES_V01": 1024}


def put(rel, text):
    p = f"{OUT}/{rel}"; os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "w", encoding="utf-8", newline="").write(text.replace("\n", "\r\n") if CRLF else text)


CRLF = b"\r\n" in open(f"{FAMILY}/Variants/DH_STORM_LAMP_V01.prefab", "rb").read(2000)


def folder(rel):
    while rel.count("/") >= 1 and not os.path.exists(f"{PROJECT}/{rel}.meta"):
        put(rel + ".meta", f"fileFormatVersion: 2\nguid: {guid(rel)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"); rel = rel.rsplit("/", 1)[0]


def simple(rel, kind, extra=""):
    put(rel + ".meta", f"fileFormatVersion: 2\nguid: {guid(rel)}\n{kind}:\n  externalObjects: {{}}\n{extra}  userData: \n  assetBundleName: \n  assetBundleVariant: \n")


def model_meta(rel):
    t = read(f"{FAMILY}/Atlas/DH_STREET_LAMP_POST/DH_STREET_LAMP_POST_V01.fbx.meta")
    t = re.sub(r"^guid: .*$", "guid: " + guid(rel), t, 1, re.M); t = t.replace("bakeAxisConversion: 1", "bakeAxisConversion: 0").replace("userData: DH.ModelSpace.1", "userData: ")
    put(rel + ".meta", t)


def picture_meta(rel, kind, size):
    t = read(f"{FAMILY}/Textures/DH_STREET_LAMP_POST/DH_STREET_LAMP_POST_{kind}.png.meta")
    t = re.sub(r"^guid: .*$", "guid: " + guid(rel), t, 1, re.M); t = re.sub(r"(\n    buildTarget: \w+\n    maxTextureSize: )\d+", r"\g<1>%d" % size, t)
    t = re.sub(r"(\n    textureFormat: -1\n    textureCompression: )\d", r"\g<1>%d" % (1 if kind == "Occlusion" else 2), t); put(rel + ".meta", t)


def material(rel, name, tex, glow):
    t = read(f"{FAMILY}/Materials/{'DH_STREET_LAMP_POST' if glow else 'DH_AXE'}.mat"); t = re.sub(r"m_Name: DH_\w+", "m_Name: " + name, t, 1)
    for slot, kind in (("_BaseMap", "BaseColor"), ("_MainTex", "BaseColor"), ("_BumpMap", "Normal"), ("_MetallicGlossMap", "MetallicSmoothness"), ("_OcclusionMap", "Occlusion"), ("_EmissionMap", "Emission")):
        if kind not in tex: continue
        t, n = re.subn(r"(- %s:\n        m_Texture: )\{[^}]*\}" % slot, r"\1{fileID: 2800000, guid: %s, type: 3}" % guid(tex[kind]), t); assert n == 1, (slot, n)
    put(rel, t); simple(rel, "NativeFormatImporter", "  mainObjectFileID: 2100000\n")


HEAD = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
NONE = "  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
f = lambda x: ("%.7g" % (x if abs(x) > 1e-7 else 0))
xyz = lambda v: "{x: %s, y: %s, z: %s}" % tuple(map(f, v))


class Prefab:
    def __init__(s, name): s.name, s.docs, s.kids = name, [], {}
    def id(s, *a): return num(s.name, *a)
    def node(s, path, parent, pos=(0, 0, 0), comps=(), active=1, turn=(0, 0, 0, 1), hint=(0, 0, 0)):
        """an object with its transform; the root has the path ''"""
        g, t = s.id(path, "go"), s.id(path, "tr"); s.kids.setdefault(path, [])
        if parent is not None: s.kids[parent].append(t)
        s.docs.append(lambda: f"--- !u!1 &{g}\nGameObject:\n{NONE}  serializedVersion: 6\n  m_Component:\n  - component: {{fileID: {t}}}\n" + "".join(f"  - component: {{fileID: {c}}}\n" for c in comps) +
                      f"  m_Layer: 0\n  m_Name: {path.rsplit('/', 1)[-1] if path else s.name}\n  m_TagString: Untagged\n  m_Icon: {{fileID: 0}}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: {active}\n")
        s.docs.append(lambda: f"--- !u!4 &{t}\nTransform:\n{NONE}  m_GameObject: {{fileID: {g}}}\n  serializedVersion: 2\n  m_LocalRotation: {{x: {f(turn[0])}, y: {f(turn[1])}, z: {f(turn[2])}, w: {f(turn[3])}}}\n  m_LocalPosition: {xyz(pos)}\n  m_LocalScale: {{x: 1, y: 1, z: 1}}\n  m_ConstrainProportionsScale: 0\n" +
                      ("  m_Children: []\n" if not s.kids[path] else "  m_Children:\n" + "".join(f"  - {{fileID: {k}}}\n" for k in s.kids[path])) +
                      f"  m_Father: {{fileID: {s.id(parent, 'tr') if parent is not None else 0}}}\n  m_LocalEulerAnglesHint: {xyz(hint)}\n")
        return g
    def shown(s, path, parent, mesh, model, mat, pos=(0, 0, 0), turn=(0, 0, 0, 1), hint=(0, 0, 0)):
        a, b = s.id(path, "mf"), s.id(path, "mr"); g = s.node(path, parent, pos, (a, b), 1, turn, hint)
        s.docs.append(lambda: f"--- !u!33 &{a}\nMeshFilter:\n{NONE}  m_GameObject: {{fileID: {g}}}\n  m_Mesh: {{fileID: {mesh}, guid: {model}, type: 3}}\n")
        s.docs.append(lambda: f"--- !u!23 &{b}\nMeshRenderer:\n{NONE}  m_GameObject: {{fileID: {g}}}\n" + RENDERER % mat); return b
    def tiers(s, path, center, size, lods):
        t = s.id(path, "lod"); s.docs.append(lambda: f"--- !u!205 &{t}\nLODGroup:\n{NONE}  m_GameObject: {{fileID: {s.id(path, 'go')}}}\n  serializedVersion: 2\n  m_LocalReferencePoint: {xyz(center)}\n  m_Size: {f(size)}\n  m_FadeMode: 0\n  m_AnimateCrossFading: 0\n  m_LastLODIsBillboard: 0\n  m_LODs:\n" +
            "".join(f"  - screenRelativeHeight: {f(h)}\n    fadeTransitionWidth: 0\n    renderers:\n" + "".join(f"    - renderer: {{fileID: {r}}}\n" for r in rs) for h, rs in lods) + "  m_Enabled: 1\n")
        return t
    def text(s): return HEAD + "".join(d() for d in s.docs)


_m = read(f"{FAMILY}/Variants/DH_STREET_LAMP_POST_V01.prefab"); _m = _m[_m.index("--- !u!23 "):]; _m = _m[_m.index("  m_Enabled: 1"):]; _m = _m[:_m.index("--- !u!")]
RENDERER = re.sub(r"  m_Materials:\n(  - .*\n)+", "  m_Materials:\n  - {fileID: 2100000, guid: @@, type: 2}\n", _m).replace("%", "%%").replace("@@", "%s")


def bounds(info, tier, groups):
    lo, hi = [1e9] * 3, [-1e9] * 3
    for g in groups:
        if g not in info["tiers"][tier]["parts"]: continue
        r = info["tiers"][tier]["parts"][g]; at = info["groups"][g]["pivot"]
        for k in range(3): lo[k] = min(lo[k], r["min"][k] + at[k]); hi[k] = max(hi[k], r["max"][k] + at[k])
    return lo, hi


def heights(size, reach): return [min(.98, round(size * 1.7320508 / d, 4)) for d in reach]


def prop(id):
    info = json.load(open(f"{OUT}/fbx/{id}.json")); base = id.rsplit("_V", 1)[0]; home = f"{PLACE}/{base}"; folder(home); size = SIZE.get(id, 2048)
    tex = {}
    for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion", "Emission"):
        src = f"{OUT}/png/{id}_{kind}.png"
        if not os.path.exists(src): continue
        rel = tex[kind] = f"{home}/{base}_{kind}.png"; os.makedirs(os.path.dirname(f"{OUT}/{rel}"), exist_ok=True); shutil.copyfile(src, f"{OUT}/{rel}"); picture_meta(rel, kind, size if kind != "Occlusion" else size // 2)
    # a child Glass has its own material: dark as it is delivered, the scenery sets _EmissionColor. Not quite black, or the inspector would switch the glow off for good
    mat = f"{home}/{base}.mat"; glass = f"{home}/{base}_GLASS.mat" if "Emission" in tex and "Glass" in info["groups"] else None
    material(mat, base, {k: v for k, v in tex.items() if k != "Emission" or not glass}, "Emission" in tex and not glass)
    if glass:
        material(glass, base + "_GLASS", tex, True); t = read(f"{OUT}/{glass}"); t, n = re.subn(r"- _EmissionColor: \{[^}]*\}", "- _EmissionColor: {r: 0.004, g: 0.0036, b: 0.003, a: 1}", t); assert n == 1 and "_EMISSION" in t; put(glass, t)
    models = []
    for i, t in enumerate(info["tiers"]):
        rel = f"{home}/{t['file']}"; shutil.copyfile(f"{OUT}/fbx/{t['file']}", f"{OUT}/{rel}"); model_meta(rel); models.append(rel)
        have = {name: k for k, (kind, name) in fbxids.ids(f"{OUT}/{rel}").items() if kind == "Mesh"}
        for g, r in t["parts"].items(): r["id"] = have[r["mesh"]]
    p = Prefab(id); looks = [g for g in ("Open", "Shut") if g in info["groups"]]; skip = {"Folded"}
    groups = [g for g in info["groups"] if g not in skip]; made = {"Body": ""}
    lodid = [] if looks else [p.id("", "lod")]; p.node("", None, comps=lodid); seen = {0: [], 1: [], 2: []}; own = {}
    for g in groups:
        G = info["groups"][g]; up = G["parent"] or "Body"; at = [a - b for a, b in zip(G["pivot"], info["groups"].get(up, dict(pivot=[0, 0, 0]))["pivot"])]
        if g != "Body":
            path = made[g] = (made[up] + "/" if made.get(up) else "") + g; p.node(path, made.get(up, ""), at, [p.id(path, "lod")] if g in looks else [], 0 if g == "Shut" else 1, *G.get("turn", []))
        own[g] = {0: [], 1: [], 2: []}
        for i, t in enumerate(info["tiers"]):
            if g in t["parts"]:
                r = p.shown((made[g] + "/" if made[g] else "") + f"Tier{i}", made[g], t["parts"][g]["id"], guid(models[i]), guid(glass if g == "Glass" and glass else mat)); seen[i].append(r); own[g][i].append(r)
    for g in looks or [None]:
        lo, hi = bounds(info, 0, [g] if g else groups); size_ = max(b - a for a, b in zip(lo, hi)); mid = [(a + b) / 2 for a, b in zip(lo, hi)]; rs = own[g] if g else seen
        p.tiers(made[g] if g else "", mid, size_, [(h, rs[i]) for i, h in enumerate(heights(size_, REACH.get(id, (8, 20, 120)))) if rs[i]])
    rel = f"{PLACE}/{id}.prefab"; put(rel, p.text()); simple(rel, "PrefabImporter"); lo, hi = bounds(info, 0, [looks[0]] if looks else groups)
    print(f"{id}: {len(groups)} children, tiers {[t['tris'] if not looks else t['parts'][looks[0]]['tris'] for t in info['tiers']]}, from {[round(x, 3) for x in lo]} to {[round(x, 3) for x in hi]}, glow {'Emission' in tex}")
    return info


# ---------------------------------------------------------------- two lists in the project that know the props

def number(x):
    s = ("%.4f" % x).rstrip("0").rstrip("."); s = "0" if s in ("-0", "") else s; s = "-" + s[2:] if s.startswith("-0.") else s[1:] if s.startswith("0.") else s
    return s + "f" if "." in s else s


def table(id):
    """PropsCheck.cs looks before a build whether the props are whole; it has to know the new sizes"""
    path = f"{PROJECT}/Assets/Editor/Campaign/PropsCheck.cs"
    if not os.path.exists(path): return "PropsCheck.cs is not in the project"
    info = json.load(open(f"{OUT}/fbx/{id}.json")); v = lambda a: "new(%s)" % ",".join(map(number, a)); new = []
    for g, G in info["groups"].items():
        if g == "Folded" or g not in info["tiers"][0]["parts"]: continue
        r, at = info["tiers"][0]["parts"][g], G["pivot"]
        new.append(f'            ("{id}","{"" if g == "Body" else g}",{v(at)},{v([a + b for a, b in zip(r["min"], at)])},{v([a + b for a, b in zip(r["max"], at)])},{r["tris"]}),')
    raw = open(path, encoding="utf-8", newline="").read(); nl = "\r\n" if "\r\n" in raw else "\n"; lines = raw.split(nl); old = [i for i, l in enumerate(lines) if l.strip().startswith(f'("{id}",')]
    first = old[0] if old else lines.index("        };"); lines = [l for i, l in enumerate(lines) if i not in old]; lines[first:first] = new; now = nl.join(lines)
    if now == raw: return "PropsCheck.cs knows these sizes"
    open(path, "w", encoding="utf-8", newline="").write(now); return f"PropsCheck.cs: {len(new)} lines written"


def enlist(id):
    """CampaignKit.asset is the list in which the game looks a prop up by its name"""
    path = f"{PROJECT}/Assets/Campaign/Resources/CampaignKit.asset"; raw = open(path, encoding="utf-8", newline="").read(); nl = "\r\n" if "\r\n" in raw else "\n"
    if f"- name: {id}{nl}" in raw: return "CampaignKit.asset knows it"
    at = raw.index("  sounds:"); new = f"  - name: {id}{nl}    prefab: {{fileID: {num(id, '', 'go')}, guid: {guid(f'{PLACE}/{id}.prefab')}, type: 3}}{nl}"
    open(path, "w", encoding="utf-8", newline="").write(raw[:at] + new + raw[at:]); return "CampaignKit.asset: added " + id
