"""Pictures' settings, materials and the single stones in Spots.json.   python finish.py PROJECT OUT
The pictures lie in Assets/Campaign/Props/DH_FIRE_RING: below Art/Production the import rule of ProductionSource.cs would throw their alpha away and halve them."""
import hashlib, json, os, re, shutil, sys
import numpy as np
PROJECT, OUT = sys.argv[1:3]; A = "Assets/Art/Production/"; D = "Assets/Campaign/Props/DH_FIRE_RING"; CART = f"{PROJECT}/Assets/Campaign/Props/DH_HANDCART_V01/DH_CART_"
guid = lambda path: hashlib.md5(("DebtHunt/" + path).encode()).hexdigest()
def sub(t, a, b, n=1): r, k = re.subn(a, b, t); assert k >= n, (a, k); return r
def put(path, t): os.makedirs(os.path.dirname(f"{OUT}/{path}"), exist_ok=True); open(f"{OUT}/{path}", "w", encoding="utf-8", newline="\n").write(t)
folder = open(f"{PROJECT}/Assets/Campaign/Props/DH_HANDCART_V01.meta", encoding="utf-8").read(); put(D + ".meta", sub(folder, r"guid: \w+", "guid: " + guid(D)))
SIZE = dict(BaseColor=2048, Normal=1024, MetallicSmoothness=1024, Occlusion=1024, Emission=1024)
for name in ("DH_FIRE_RING", "DH_FIRE_RING_V02"):
    ids = {}
    for f in sorted(os.listdir(f"{OUT}/{D}")):
        m = re.fullmatch(name + r"_([A-Z][A-Za-z]+)\.png", f)
        if not m: continue
        kind = m[1]; t = open(CART + ("BaseColor" if kind == "Emission" else kind) + ".png.meta", encoding="utf-8").read(); ids[kind] = guid(f"{D}/{f}"); t = sub(t, r"(?m)^guid: \w+", "guid: " + ids[kind]); t = sub(t, r"maxTextureSize: \d+", f"maxTextureSize: {SIZE[kind]}")
        if kind == "BaseColor": t = sub(sub(sub(t, r"alphaUsage: \d", "alphaUsage: 1"), r"mipMapsPreserveCoverage: \d", "mipMapsPreserveCoverage: 1"), r"alphaTestReferenceValue: [\d.]+", "alphaTestReferenceValue: 0.5")
        put(f"{D}/{f}.meta", t)
    f = f"{A}Materials/{name}.mat"; os.makedirs(os.path.dirname(f"{OUT}/{f}"), exist_ok=True); shutil.copy(f"{PROJECT}/{f}.meta", f"{OUT}/{f}.meta"); t = open(f"{PROJECT}/{f}", encoding="utf-8").read()
    for slot, kind in (("_BaseMap", "BaseColor"), ("_MainTex", "BaseColor"), ("_BumpMap", "Normal"), ("_MetallicGlossMap", "MetallicSmoothness"), ("_OcclusionMap", "Occlusion")) + ((("_EmissionMap", "Emission"),) if "Emission" in ids else ()): t = sub(t, rf"(- {slot}:\n        m_Texture: {{fileID: 2800000, guid: )\w+", rf"\g<1>{ids[kind]}")
    t = sub(t, r"_AlphaClip: \d", "_AlphaClip: 1"); t = sub(t, r"_Cutoff: [\d.]+", "_Cutoff: 0.5"); t = sub(t, r"RenderType: \w+", "RenderType: TransparentCutout"); t = sub(t, r"m_CustomRenderQueue: -?\d+", "m_CustomRenderQueue: 2450")
    if "_ALPHATEST_ON" not in t: t = sub(t, r"m_ValidKeywords:\n", "m_ValidKeywords:\n  - _ALPHATEST_ON\n")
    put(f, t); print(name, ids)

# single stones of the ring lie at the grave, at the shrine and on the tarp: their sooty side looks at the mound, at the post, up the rock; and on the tarp they lie on it, not in it
S = "Assets/Editor/Campaign/Spots.json"; raw = open(f"{PROJECT}/{S}", "rb").read().decode("utf-8"); lines = raw.split("\n"); n = 0
for i, line in enumerate(lines):
    m = re.search(r'"name":"(Grave|Shrine|Rock)","reach"', line)
    if not m: continue
    def one(q):
        global n
        p = json.loads(q[0]); assert p["cuts"][0]["only"]; x, _, z = p["at"]; c = np.array(p["cuts"][0]["pivot"])[[0, 2]]; goal = {"Grave": (-x, -z * .5), "Shrine": (-x, -.4 - z), "Rock": (0, -1)}[m[1]]; yaw = (np.degrees(np.arctan2(goal[0], goal[1]) - np.arctan2(-c[0], -c[1])) + 360) % 360; t = q[0]; t = sub(t, r'"turn":\[0.0,[\d.]+,0.0\],"scale":\[[\d.]+', lambda k: re.sub(r"\[0.0,[\d.]+,0.0\]", f"[0.0,{yaw:.0f}.0,0.0]", k[0])); n += 1
        if m[1] == "Rock" and p["at"][1] in (1.5541, 1.7822, 1.6463): t = t.replace(f'"at":[{x},{p["at"][1]},', f'"at":[{x},{round(p["at"][1] + .055, 4)},', 1)
        return t
    lines[i] = re.sub(r'\{"model":"DH_FIRE_RING_V02","name":"(?:Stone|Weight)\d"[^{}]*"cuts":\[\{[^{}]*\}\]\}', one, line)
assert n == 16, n; new = "\n".join(lines); os.makedirs(os.path.dirname(f"{OUT}/{S}"), exist_ok=True); open(f"{OUT}/{S}", "wb").write(new.encode("utf-8")); shutil.copy(f"{PROJECT}/{S}.meta", f"{OUT}/{S}.meta")
for a, b in zip(json.loads(raw)["spots"], json.loads(new)["spots"]):
    for p, q in zip(a["put"], b["put"]):
        if p != q: r = lambda o: {k: v for k, v in o.items() if k not in ("turn", "at", "cuts")}; assert r(p) == r(q) and p["cuts"][0]["lo"] == q["cuts"][0]["lo"]; print(a["name"], p["name"], p["at"], p["turn"][1], "->", q["at"], q["turn"][1])
