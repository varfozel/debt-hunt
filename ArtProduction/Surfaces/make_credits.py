"""make_credits.py TARGET : credits.json from the index of the library here and from what the scripts really name"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import glob, json, os, re, sys
T = sys.argv[1].rstrip("/") + "/"; L = (DH_LIBRARY + "/"); idx = {}
for l in open(L + "polyhaven/index.jsonl", encoding="utf-8"):
    try: d = json.loads(l); idx[d["id"]] = d
    except ValueError: pass
LABEL = {"brushes.py": "boards, outside", "tex_boards.py": "boards", "tex_cloth.py": "cloth", "tex_props.py": "small", "tex_outside.py": "outside", "tex_kit.py": "wood", "rewood.py": "furniture, forest", "remetal.py": "furniture, forest", "part_things.py": "interior", "tarp.py": "forest", "outdoor.py": "forest", "place.py": "forest", "findpaint.py": "finds", "drum.py": "barrel", "fuelcan.py": "canister", "generator.py": "generator"}
old = json.load(open((DH_WORK + "/work/cabin/tex/credits.json"))); code = {os.path.basename(f): open(f, encoding="utf-8").read() for f in glob.glob(T + "scripts/*.py")}; out = {}; unused = []
for k in sorted(old, key=lambda k: (k.startswith("model "), k.replace("model ", "").lower())):
    n = k.replace("model ", ""); m = k.startswith("model "); used = sorted({x for f, l in LABEL.items() for x in l.split(", ") if '"%s"' % n in code[f]})
    if not used: unused.append(n); continue
    ph = n in idx; folder = ("polyhaven/models/" if m else "polyhaven/textures/" if ph else "ambientcg/materials/") + n; fs = [os.path.relpath(f, L + folder).replace("\\", "/") for f in glob.glob(L + folder + "/**/*.*", recursive=True) if os.path.isfile(f)]
    if m: fs = [f for f in fs if f.endswith((".gltf", ".bin")) or f.startswith("textures/")]
    elif ph: fs = [f for f in fs if re.search(r"_(diff|albedo|col_01|nor_gl|arm|rough|ao|metal|disp)_2k\.(jpg|png)$", f)]
    else: fs = [f for f in fs if re.search(r"_2K-JPG_(Color|NormalGL|Roughness|AmbientOcclusion|Displacement)\.jpg$", f)]
    e = {"from": "Poly Haven" if ph else "ambientCG", "licence": "CC0 1.0", "page": "https://polyhaven.com/a/" + n if ph else "https://ambientcg.com/view?id=" + n, "used_for": used, "folder": folder, "files": sorted(fs)}
    if ph: print(n, "licence in the index:", idx[n].get("license"), "| width", idx[n].get("dimensions", [None])[0]) if not str(idx[n].get("license")).upper().startswith("CC0") else None
    if ph and not m: e["size_m"] = round(idx[n]["dimensions"][0] / 1000, 4)
    out[n] = e
note = "Every scan from outside that is in the cabin. All of them are CC0: free to use, change and sell, no credit needed. The author stands on the page of each scan. 'folder' is the place below the library folder, 'files' are the names as they come from the download (2K, JPG; Poly Haven textures as glTF, plus the displacement as PNG). 'size_m' is the width of the scanned surface in metres. The folder shapes beside this file holds thinned copies of the models, under the same licence. A scan that is not listed here is refused by the scripts."
json.dump({"note": note, "sources": out}, open(T + "credits.json", "w", encoding="utf-8", newline="\n"), indent=1); print(len(out), "sources, not used any more:", unused, "| textures", sum("models" not in e["folder"] for e in out.values()), "models", sum("models" in e["folder"] for e in out.values()))
