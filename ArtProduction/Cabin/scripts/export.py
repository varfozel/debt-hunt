"""Writes prefab, materials, textures and .meta files of the cabin the way Unity stores them. Runs after bl_export.py, needs no editor.
  python export.py [exterior]"""
import os, sys, json, re, hashlib, secrets
import numpy as np
S = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, S)
import uid, paths, dh_unity as U
WORK = paths.BUILD
PRO = paths.PRODUCTION
REL = "Assets/Art/Production/Interior"
OUT = WORK + "/" + REL + "/"
EXT = "exterior" in sys.argv
NAME = "DH_CABIN_EXTERIOR_V01" if EXT else "DH_CABIN_INTERIOR_V01"
import atlas
read = lambda f: open(f, encoding="utf-8").read()

def write(f, s):
    os.makedirs(os.path.dirname(f), exist_ok=True)
    open(f, "w", encoding="utf-8", newline="\n").write(s)
# --- guids: drawn once, kept in guids.json ----------------------------------------------------------------
GF = S + "/guids.json"
G = json.load(open(GF)) if os.path.exists(GF) else {}

def guid(rel):
    if rel not in G:
        G[rel] = secrets.token_hex(16)
        json.dump(G, open(GF, "w"), indent=1, sort_keys=True)
    return G[rel]

def meta(rel, template, **change):
    """copies the settings of a file that the project imports the same way"""
    s = re.sub(r"^guid: .*$", "guid: " + guid(rel), read(template), count=1, flags=re.M)
    for k, v in change.items():
        s, n = re.subn(r"^(\s*)%s: .*$" % k, r"\g<1>%s: %s" % (k, v), s, count=1, flags=re.M)
        assert n == 1, k
    write(WORK + "/" + rel + ".meta", s)
    return s

def folder(rel): meta(rel, PRO + "Textures/DH_COAT_RACK.meta")

folder(REL)
folder(REL + "/KIT_Shared")
# --- textures ---------------------------------------------------------------------------------------------
KIT = REL + "/KIT_Shared/"                                  # this folder name lets ProductionSource keep 2048

def desktop(rel, fmt):
    """BC7 and BC5 on the desktop, the import rule only looks after the default platform"""
    f = WORK + "/" + rel + ".meta"
    s = read(f)
    a, b = s.split("    buildTarget: Standalone\n")
    e = b.index("  spriteSheet:")
    p = b[:e]
    for k, v in (("maxTextureSize", 2048), ("textureFormat", fmt), ("compressionQuality", 100), ("overridden", 1)):
        p, n = re.subn(r"^(\s*)%s: .*$" % k, r"\g<1>%s: %d" % (k, v), p, count=1, flags=re.M)
        assert n == 1
    write(f, a + "    buildTarget: Standalone\n" + p + b[e:])

SETS = ("OUTSIDE",) if EXT else ("BOARDS", "PROPS", "CLOTH", "GRIME", "GLASS")
TEX = {}
CUT = PRO + "Textures/DH_BIRCH_SAPLING/DH_BIRCH_SAPLING_Cards_BaseColor_Cutout.png.meta"
for s in SETS:
    for kind, src, fmt in (("BaseColor", "Oak_BaseColor", 25), ("BaseColor_Cutout", None, 25), ("Normal", "Oak_Normal", 27),
            ("MetallicSmoothness", "Oak_MetallicSmoothness", 25), ("Emission", "GlazingAmber_Emission", 25)):
        n = "DH_CABIN_%s_%s.png" % (s, kind)
        f = paths.TEX + n
        if not os.path.exists(f) and KIT + n not in G: continue
        TEX[s, kind.replace("_Cutout", "")] = guid(KIT + n)
        # not painted in this build, the project keeps the sheet it has
        if not os.path.exists(f): continue
        t = CUT if src is None else PRO + "Textures/KIT_Shared/" + src + ".png.meta"
        m = meta(KIT + n, t)
        if src is None:
            write(WORK + "/" + KIT + n + ".meta", re.sub(r"(DefaultTexturePlatform\n\s+maxTextureSize: )\d+", r"\g<1>2048", m))
        desktop(KIT + n, fmt)

# --- materials --------------------------------------------------------------------------------------------
def slot(s, k, g):
    s, n = re.subn(r"(- %s:\n\s+m_Texture: )\{[^}]*\}" % k, r"\g<1>{fileID: 2800000, guid: %s, type: 3}" % g if g
        else r"\g<1>{fileID: 0}", s)
    assert n == 1, k
    return s

def num(s, **kv):
    for k, v in kv.items():
        s, n = re.subn(r"^(    - %s: ).*$" % k, r"\g<1>%s" % v, s, flags=re.M)
        assert n == 1, k
    return s

def col(s, k, c):
    s, n = re.subn(r"^(    - %s: )\{.*\}$" % k, r"\g<1>{r: %g, g: %g, b: %g, a: %g}" % c, s, flags=re.M)
    assert n == 1, k
    return s

def passes(s, *k):
    """shader passes that this material leaves out, written the way the editor does"""
    s, n = re.subn(r"  disabledShaderPasses:(?: \[\]\n|\n(?:  - .*\n)+)",
        "  disabledShaderPasses:" + ("\n" + "".join("  - %s\n" % x for x in k) if k else " []\n"), s, count=1)
    assert n == 1
    return s

def keys(s, *k):
    return re.sub(r"  m_ValidKeywords:.*?  m_InvalidKeywords", "  m_ValidKeywords:\n"
        + "".join("  - %s\n" % x for x in sorted(k)) + "  m_InvalidKeywords", s, flags=re.S)

LIT = ("_METALLICSPECGLOSSMAP", "_NORMALMAP", "_OCCLUSIONMAP")
material = lambda s: re.search(r"^guid: (\w{32})", read(PRO + "Materials/%s.mat.meta" % atlas.PROJECT[s]),
    re.M).group(1) if s in atlas.PROJECT else guid(REL + "/DH_CABIN_%s.mat" % s)

for s in SETS:
    if (s, "BaseColor") not in TEX: continue
    # the first document of the file belongs to URP and has no name
    n = "DH_CABIN_" + s
    m = read(PRO + "Materials/" + ("GlazingAmber.mat" if s == "GLASS" else "DH_COAT_RACK.mat"))
    m, k_ = re.subn(r"(?m)^(Material:(?:\n  .*)*?\n  m_Name: ).*", lambda q: q.group(1) + n, m)
    assert k_ == 1
    for k, t in (("_BaseMap", "BaseColor"), ("_MainTex", "BaseColor"), ("_BumpMap", "Normal"),
            ("_MetallicGlossMap", "MetallicSmoothness"), ("_OcclusionMap", "MetallicSmoothness")):
        m = slot(m, k, TEX[s, t])
    # plain Lit: DebtHunt/Weathered puts out every pane that is seen from inside, these show the day
    if s == "GLASS":
        m = slot(m, "_EmissionMap", TEX[s, "Emission"])
        m = col(m, "_EmissionColor", (.03, .036, .042, 1))
        m = keys(m, "_EMISSION", *LIT)
        m = passes(m, "MOTIONVECTORS")
        m, k = re.subn(r"m_Shader: .*", "m_Shader: {fileID: 4800000, guid: 933532a4fcc9baf4fa0491de14d08ed7, type: 3}", m,
            count=1)
        assert k == 1
    else: m = keys(m, *LIT)
    if s == "CLOTH":                                          # cut out and seen from both sides
        m = keys(m, "_ALPHATEST_ON", *LIT)
        m = m.replace("m_DoubleSidedGI: 0", "m_DoubleSidedGI: 1")
        m = num(m, _AlphaClip=1, _AlphaToMask=1, _Cull=0, _Cutoff=.4)
        m = m.replace("m_CustomRenderQueue: -1", "m_CustomRenderQueue: 2450").replace("RenderType: Opaque",
            "RenderType: TransparentCutout")
    if s == "GRIME":                                          # thin shells over walls and floor
        m = keys(m, "_SURFACE_TYPE_TRANSPARENT", *LIT)
        m = num(m, _Surface=1, _Blend=0, _BlendModePreserveSpecular=0, _SrcBlend=5, _DstBlend=10, _SrcBlendAlpha=1,
            _DstBlendAlpha=10, _ZWrite=0)
        m = m.replace("m_CustomRenderQueue: -1", "m_CustomRenderQueue: 3000").replace("RenderType: Opaque",
            "RenderType: Transparent")
        m = passes(m, "DepthOnly", "SHADOWCASTER")
    rel = REL + "/" + n + ".mat"
    write(WORK + "/" + rel, m)
    meta(rel, PRO + "Materials/DH_COAT_RACK.mat.meta")
# --- prefab -----------------------------------------------------------------------------------------------
INFO = json.load(open(WORK + "/scene/export%s.json" % ("_out" if EXT else "")))
SHARED = json.load(open(WORK + "/scene/shared%s.json" % ("_out" if EXT else "")))
fbx = lambda d: REL + "/" + NAME + ("_LOD%d" % d if d else "") + ".fbx"
for d in (0, 1, 2):
    if INFO[str(d)]: meta(fbx(d), PRO + "Atlas/DH_COAT_RACK/DH_COAT_RACK_V01.fbx.meta")

T = read(PRO + "Variants/DH_COAT_RACK_V01.prefab")
D = {}
for d in re.split(r"(?m)^(?=--- !u!)", T)[1:]:
    c = int(re.match(r"--- !u!(\d+)", d).group(1))
    D.setdefault(c, d)

RENDER = D[23]
docs = []

def nid(*k):
    return (int.from_bytes(hashlib.md5("|".join(map(str, k)).encode()).digest()[:8], "little") & 0x7FFFFFFFFFFFFFFF) | 1 << 58

HEAD = "  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
f3 = lambda v: "{x: %s, y: %s, z: %s}" % tuple("%.7g" % (x + 0.) for x in v)

def node(path, father, comps=(), pos=(0, 0, 0), rot=(0, 0, 0, 1), euler=(0, 0, 0)):
    """game object with its transform; children are filled in at the end"""
    g, t = nid(path, "go"), nid(path, "tr")
    KIDS.setdefault(t, [])
    if father: KIDS[father].append(t)
    docs.append("--- !u!1 &%d\nGameObject:\n%s  serializedVersion: 6\n  m_Component:\n%s  m_Layer: 0\n  m_Name: %s\n  m_TagString: Untagged\n  m_Icon: {fileID: 0}\n  m_NavMeshLayer: 0\n  m_StaticEditorFlags: 0\n  m_IsActive: 1\n" % (g,
        HEAD, "".join("  - component: {fileID: %d}\n" % c for c in (t, *comps)), path.split("/")[-1]))
    docs.append("--- !u!4 &%d\nTransform:\n%s  m_GameObject: {fileID: %d}\n  serializedVersion: 2\n  m_LocalRotation: {x: %.8g, y: %.8g, z: %.8g, w: %.8g}\n  m_LocalPosition: %s\n  m_LocalScale: {x: 1, y: 1, z: 1}\n  m_ConstrainProportionsScale: 0\n@KIDS%d@  m_Father: {fileID: %d}\n  m_LocalEulerAnglesHint: %s\n" % (t,
        HEAD, g, *rot, f3(pos), t, father or 0, f3(euler)))
    return g, t

KIDS = {}

def renderer(path, father, mesh, mguid, mats, shadow):
    a, b = nid(path, "mf"), nid(path, "mr")
    g, t = node(path, father, (a, b))
    docs.append("--- !u!33 &%d\nMeshFilter:\n%s  m_GameObject: {fileID: %d}\n  m_Mesh: {fileID: %s, guid: %s, type: 3}\n" % (a,
        HEAD, g, mesh, mguid))
    r = re.sub(r"--- !u!23 &-?\d+", "--- !u!23 &%d" % b, RENDER)
    r = re.sub(r"m_GameObject: \{fileID: -?\d+\}", "m_GameObject: {fileID: %d}" % g, r)
    r = re.sub(r"m_CastShadows: \d", "m_CastShadows: %d" % shadow, r)
    r = re.sub(r"  m_Materials:\n(  - .*\n)+", "  m_Materials:\n"
        + "".join("  - {fileID: 2100000, guid: %s, type: 2}\n" % m for m in mats), r)
    docs.append(r if r.endswith("\n") else r + "\n")
    return b

def lods(path, go, center, size, tiers, at):
    """screen heights for the distances `at` (camera of 65 degrees, lodBias 2 of the PC quality level)"""
    h = [min(size * 2 / (d * 2 * np.tan(np.radians(32.5))), .97 - .02 * i) for i, d in enumerate(at)]
    h = [min(x, h[i - 1] - .01) if i else x for i, x in enumerate(h)]
    docs.append("--- !u!205 &%d\nLODGroup:\n%s  m_GameObject: {fileID: %d}\n  serializedVersion: 2\n  m_LocalReferencePoint: %s\n  m_Size: %.6g\n  m_FadeMode: 0\n  m_AnimateCrossFading: 0\n  m_LastLODIsBillboard: 0\n  m_LODs:\n%s  m_Enabled: 1\n" % (nid(path,
        "lod"), HEAD, go, f3(center), size,
        "".join("  - screenRelativeHeight: %.5g\n    fadeTransitionWidth: 0\n    renderers:\n%s" % (x,
        "".join("    - renderer: {fileID: %d}\n" % r for r in rs)) for x, rs in zip(h, tiers))))
# metres from the middle of the group: second tier, third tier, gone. Inside of the room everything stays at full detail.
AT = dict(Gables=(16, 45, 220), Foot=(14, 34, 70), Cladding=(16, 45, 220), Casings=(16, 45, 220),
    Panes=(16, 45, 220)) if EXT else dict(Shell=(12, 24, 45), Walls=(9, 15, 30), Windows=(8, 14, 30), Grime=(8, 14, 24),
    Webs=(7, 9, 9), Rugs=(7, 13, 24))

NEAR = (7, 12, 20)
root, rt = node(NAME, 0)
groups = sorted({i["group"] for i in INFO["0"].values()} | {s["group"] for s in SHARED})
total = [0, 0, 0]
for g in groups:
    path = NAME + "/" + g
    own = [[(n, i) for n, i in INFO[str(d)].items() if i["group"] == g] for d in (0, 1, 2)]
    share = [s for s in SHARED if s["group"] == g]
    if own[0]:
        go, t = node(path, rt, (nid(path, "lod"),))
        lo = np.min([i["min"] for _, i in own[0]], 0)
        hi = np.max([i["max"] for _, i in own[0]], 0)
        at = AT.get(g, NEAR)
        tiers = []
        for d in (0, 1, 2):
            if not own[d]: break
            tiers.append([renderer("%s/%s_%d" % (path, n, d), t, uid.file_id("Mesh", n), guid(fbx(d)), [material(i["set"])],
                i["shadow"]) for n, i in own[d]])
            total[d] += sum(i["tris"] for _, i in own[d])
        lods(path, go, (lo + hi) / 2, float((hi - lo).max()), tiers, at[:len(tiers) - 1] + at[2:])
    assert not (own[0] and any(x["name"] == g for x in share)), "group and prop share the name " + g
    for s in share:                                            # finished props of the project, unpacked, with shorter distances
        M = np.array(s["matrix"])
        y = float(np.degrees(np.arctan2(M[0, 2], M[2, 2])))
        q = (0, float(np.sin(np.radians(y / 2))), 0, float(np.cos(np.radians(y / 2))))
        assert np.allclose(M[:3, :3] @ (0, 1, 0), (0, 1, 0), atol=1e-6)
        p = NAME + "/" + s["name"]
        src = [(c, i, b) for c, i, st, b in U.split(PRO + "Variants/" + s["prefab"] + ".prefab")]
        lod = [b for c, i, b in src if c == 205][0]
        mesh = {}
        mats = {}
        who = {}
        box = s["prefab"] == "DH_WASHSTAND_V01"
        for c, i, b in src:
            o = re.search(r"m_GameObject: \{fileID: (-?\d+)", b)
            o = o and o.group(1)
            if c == 33: mesh[o] = re.search(r"m_Mesh: \{fileID: (-?\d+), guid: (\w+)", b).groups()
            if c == 23:
                who[i] = o
                mats[o] = re.findall(r"fileID: 2100000, guid: (\w+)", b)
        go, t = node(p, rt, (nid(p, "lod"), nid(p, "box"))[:2 if box else 1], M[:3, 3], q, (0, y, 0))
        tiers = []
        for d, part in enumerate(lod.split("- screenRelativeHeight:")[1:]):
            tiers.append([renderer("%s/Tier%d" % (p, d), t, *mesh[who[r]], mats[who[r]],
                1 if s["prefab"] == "DH_WASHSTAND_V01" and d < 2 else 0) for r in re.findall(r"renderer: \{fileID: (-?\d+)",
                part)])
        c = [float(x) for x in re.findall(r"m_LocalReferencePoint: \{x: ([-\d.e]+), y: ([-\d.e]+), z: ([-\d.e]+)\}", lod)[0]]
        z = float(re.search(r"m_Size: ([\d.e-]+)", lod).group(1))
        lods(p, go, c, z, tiers, NEAR)
        # Off: the floor one can walk on stays as it was. One tick in the inspector makes the washstand solid again.
        if box:
            docs.append("--- !u!65 &%d\nBoxCollider:\n%s  m_GameObject: {fileID: %d}\n  m_Material: {fileID: 0}\n  m_IncludeLayers:\n    serializedVersion: 2\n    m_Bits: 0\n  m_ExcludeLayers:\n    serializedVersion: 2\n    m_Bits: 0\n  m_LayerOverridePriority: 0\n  m_IsTrigger: 0\n  m_ProvidesContacts: 0\n  m_Enabled: 0\n  serializedVersion: 3\n  m_Size: {x: 0.84, y: 0.94, z: 0.5}\n  m_Center: {x: 0, y: 0.47, z: 0}\n" % (nid(p,
                "box"), HEAD, go))
body = "".join(docs)
body = re.sub(r"@KIDS(\d+)@", lambda m: "  m_Children:%s\n" % (" []" if not KIDS[int(m.group(1))]
    else "".join("\n  - {fileID: %d}" % k for k in KIDS[int(m.group(1))])), body)
write(OUT + NAME + ".prefab", "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + body)
meta(REL + "/" + NAME + ".prefab", PRO + "Variants/DH_COAT_RACK_V01.prefab.meta")
print("PREFAB", len(docs), "documents,", body.count("--- !u!23 "), "renderers, triangles per tier", total, "groups", groups)
