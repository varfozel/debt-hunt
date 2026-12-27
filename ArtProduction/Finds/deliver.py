"""puts a finished find where the kit helper takes it: deliver.py NAME ID "what it is" [glass r,g,b,a,smoothness]"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import sys, os, shutil, json, re, hashlib, glob
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/"); NAME, ID, WHAT = sys.argv[1:4]; D = (DH_WORK + "/work/finds_in/") + NAME; os.makedirs(D, exist_ok=True); info = json.load(open("%s/fbx/%s.json" % (HERE, ID))); read = lambda p: open(p, encoding="utf-8", newline="").read()
for f in glob.glob("%s/fbx/%s*" % (HERE, ID)) + glob.glob("%s/png/%s_*.png" % (HERE, ID)): shutil.copy(f, D)
glass = "Glass" in info["groups"]; base = ID.rsplit("_V", 1)[0]
if glass:
    *rgba, smooth = [float(x) for x in sys.argv[4].split(",")]; t = read((DH_PROJECT + "/Assets/Art/Production/Materials/ClearPane.mat")); g = hashlib.md5(("debt hunt finds " + base + "_GLASS").encode()).hexdigest(); sub = lambda a, b: re.subn(a, b, t)
    def one(a, b):
        global t; t, n = re.subn(a, b, t); assert n >= 1, a
    one(r"m_Name: ClearPane", "m_Name: %s_GLASS" % base); one(r"m_Texture: \{fileID: \d+, guid: [0-9a-f]+, type: 3\}", "m_Texture: {fileID: 0}"); one(r"  m_ValidKeywords:(\r?\n)(  - \w+\r?\n)+", r"  m_ValidKeywords:\1  - _ALPHAPREMULTIPLY_ON\1  - _SURFACE_TYPE_TRANSPARENT\1")
    for k, v in (("_BlendModePreserveSpecular", 1), ("_Metallic", 0), ("_Smoothness", smooth), ("_SrcBlend", 1), ("_DstBlend", 10), ("_ZWrite", 0), ("_Surface", 1), ("_Blend", 0)): one(r"- %s: [-\d.]+" % k, "- %s: %g" % (k, v))
    for k in ("_BaseColor", "_Color"): one(r"- %s: \{[^}]*\}" % k, "- %s: {r: %g, g: %g, b: %g, a: %g}" % (k, *rgba))
    open("%s/%s_GLASS.mat" % (D, base), "w", encoding="utf-8", newline="").write(t); open("%s/%s_GLASS.mat.meta" % (D, base), "w", encoding="utf-8", newline="").write("fileFormatVersion: 2\nguid: %s\nNativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % g)
lo = [min(p["min"][k] for p in info["tiers"][0]["parts"].values()) for k in range(3)]; hi = [max(p["max"][k] for p in info["tiers"][0]["parts"].values()) for k in range(3)]
n = ["%s        %s" % (ID, WHAT), "", "FILES", "  %s.fbx, _LOD1.fbx, _LOD2.fbx     %s triangles" % (ID, " / ".join(str(t["tris"]) for t in info["tiers"])), "  %s.json      sizes and names in the form Props/unity.py reads" % ID, "  BaseColor (sRGB), Normal, MetallicSmoothness (linear, smoothness in alpha), Occlusion (linear), 512 each",
     "", "SIZE AND PLACE (Unity, metres)", "  from (%.3f, %.3f, %.3f) to (%.3f, %.3f, %.3f), y = 0 is the ground, the front looks to -Z" % (*lo, *hi), "  Same import as the kit props (Campaign/Props, bakeAxisConversion off). Please import the normals, do not calculate them."]
if glass: n += ["", "TWO MATERIALS", "  The child Body takes the sheets. The child Glass takes %s_GLASS.mat (delivered here with its .meta: a copy of" % base, "  ClearPane without pictures, highlights keep their strength). LOD2 has no glass. The glass must not throw a shadow."]
n += ["", "SOURCES", "  Drawn and built by code (wolf-pc/finds/kit), no photo, no scan, nothing bought, no brand, no words."] + sys.argv[5 if glass else 4:]
open(D + "/NOTE.txt", "w", encoding="utf-8").write("\n".join(n) + "\n"); print("\n".join(n)); print(sorted(os.listdir(D)))
