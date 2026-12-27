"""Import settings, the material and the sheet of the small places; the spade that the project had only as a source.
  python finish.py PROJECT SHEET OUT"""
import json, os, re, shutil, sys
HERE = os.path.dirname(os.path.abspath(__file__)); PROJECT, SHEET, OUT = [a for a in sys.argv[1:] if a != "--"][:3]; sys.path[:0] = [HERE, os.environ.get("SPLIT", HERE + "/../split"), os.environ.get("PROPS", HERE + "/..")]
os.environ["PROPS_PROJECT"], os.environ["PROPS_OUT"] = PROJECT, OUT; import unity, fbxids, plain, split
HOME = "Assets/Campaign/Props/Spots"; PARTS = HOME + "/Parts"; read = lambda p: open(p, encoding="utf-8", newline="").read()
def put(rel, text): p = f"{OUT}/{rel}"; os.makedirs(os.path.dirname(p), exist_ok=True); open(p, "w", encoding="utf-8", newline="").write(text)
for f in (PARTS, HOME + "/Meshes", "Assets/Campaign/Props/DH_SPADE"): unity.folder(f)
safe = read(f"{PROJECT}/Assets/Campaign/Props/DH_SAFE/DH_SAFE_V01.fbx.meta"); count = 0
for f in sorted(os.listdir(f"{OUT}/{PARTS}")):
    if f.endswith(".fbx"): rel = f"{PARTS}/{f}"; put(rel + ".meta", re.sub(r"^guid: \w+", "guid: " + unity.guid(rel), safe, count=1, flags=re.M)); count += 1
def pictures(home, name, source, sizes):
    tex = {}
    for kind, size in sizes.items(): rel = tex[kind] = f"{home}/{name}_{kind}.png"; os.makedirs(f"{OUT}/{home}", exist_ok=True); shutil.copyfile(f"{source}/{name}_{kind}.png", f"{OUT}/{rel}"); unity.picture_meta(rel, kind, size)
    unity.material(f"{home}/{name}.mat", name, tex, False)
pictures(PARTS, "DH_SPOT", SHEET, dict(BaseColor=4096, Normal=2048, MetallicSmoothness=2048, Occlusion=1024))
# materials without shade, for models that show a side here that was covered when their pictures were made
for name in ("DH_BUNK", "DH_TARP_TENT", "DH_TRAILER"):
    t = read(f"{PROJECT}/Assets/Art/Production/Materials/{name}.mat").replace("\r\n", "\n"); t, a = re.subn(r"(m_Name: %s)\n" % name, r"\1_BARE\n", t); t, b = re.subn(r"(- _OcclusionMap:\n        m_Texture: )\{[^}]*\}", r"\1{fileID: 0}", t); t = re.sub(r"  - _OCCLUSIONMAP\n", "", t); assert (a, b) == (1, 1), (name, a, b); rel = f"{PARTS}/{name}_BARE.mat"; put(rel, t); unity.simple(rel, "NativeFormatImporter", "  mainObjectFileID: 2100000\n")
# the spade: delivered with the other tools, never brought into the game
src, home, atlas = f"{PROJECT}/ArtProduction", "Assets/Campaign/Props/DH_SPADE", "Assets/Art/Production/Atlas/DH_AXE/DH_AXE_V01.fbx.meta"; pictures(home, "DH_SPADE", f"{src}/Textures/DH_SPADE", dict(BaseColor=1024, Normal=1024, MetallicSmoothness=1024, Occlusion=512)); like = read(f"{PROJECT}/{atlas}"); assert "bakeAxisConversion: 1" in like
for t in ("", "_LOD1", "_LOD2"): rel = f"{home}/DH_SPADE_V01{t}.fbx"; got, frame = split.read(f"{src}/Exports/DH_SPADE/DH_SPADE_V01{t}.fbx"); assert len(got) == 1; split.write(f"{OUT}/{rel}", frame, list(got.items())); put(rel + ".meta", re.sub(r"^guid: \w+", "guid: " + unity.guid(rel), like, count=1, flags=re.M))
name = "DH_SPADE_V01"; q = unity.Prefab(name); q.node("", None, comps=[q.id("", "lod")]); shown = []
for k, t in enumerate(("", "_LOD1", "_LOD2")):
    f = f"{home}/{name}{t}.fbx"; mesh = [i for i, (kind, _) in fbxids.ids(f"{OUT}/{f}").items() if kind == "Mesh"]; assert len(mesh) == 1; shown.append(q.shown(f"Tier{k}", "", mesh[0], unity.guid(f), unity.guid(f"{home}/DH_SPADE.mat")))
    if k == 0: G = next(iter(split.read(f"{OUT}/{f}")[0].values())); lo, hi = G.v.min(0), G.v.max(0)
size = float((hi - lo).max()); q.tiers("", ((lo + hi) / 2).tolist(), size, [(h, [r]) for h, r in zip(unity.heights(size, (6, 16, 70)), shown)]); unity.put(f"Assets/Campaign/Props/{name}.prefab", q.text()); unity.simple(f"Assets/Campaign/Props/{name}.prefab", "PrefabImporter"); print("spade:", lo.round(3), hi.round(3))
rel = "Assets/Editor/Campaign/Spots.json"; ORDER = "Tent Well Grave Trailer Freight Hollow Hide Table Woodpile Pole Shrine Fuel Cart Rock Cabinet Pack".split(); have = [n for n in ORDER if os.path.exists(f"{HERE}/layout/{n}.json")]
put(rel, '{"spots":[\n' + ",\n".join(read(f"{HERE}/layout/{n}.json") for n in have) + "\n]}\n"); put(rel + ".meta", f"fileFormatVersion: 2\nguid: {unity.guid(rel)}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
print(f"finish: {count} files with parts, sheet, spade, layout of {len(have)}: {' '.join(have)}")
