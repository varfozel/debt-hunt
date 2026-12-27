"""The eleven props of the cabin are looked at from half a metre. Their sheets come in 1024 / 512, this keeps 2048 on the desktop. Same guids, only the Standalone block changes."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import os, re, sys
from PIL import Image
R = (DH_PROJECT + "/"); W = (DH_WORK + "/work/cabin/"); D = "Assets/Art/Production/Textures/"; n = 0
for d in sorted(os.listdir(W + D)):
    if d == "KIT_Shared": continue
    for f in sorted(os.listdir(W + D + d)):
        if not f.endswith(".png"): continue
        rel = D + d + "/" + f; s = open(R + rel + ".meta", encoding="utf-8").read(); size = max(Image.open(W + rel).size); kind = "n" if f.endswith("_Normal.png") else "c" if "_BaseColor" in f else "m"
        want = min(size, 1024 if kind == "m" else 2048); a, b = s.split("    buildTarget: Standalone\n"); e = b.index("  spriteSheet:"); p = b[:e]
        for k, v in (("maxTextureSize", want), ("textureFormat", 27 if kind == "n" else 25), ("compressionQuality", 100), ("overridden", 1)): p, c = re.subn(r"^(\s*)%s: .*$" % k, r"\g<1>%s: %d" % (k, v), p, count=1, flags=re.M); assert c == 1, (f, k)
        open(W + rel + ".meta", "w", encoding="utf-8", newline="\n").write(a + "    buildTarget: Standalone\n" + p + b[e:]); n += 1; print(rel, size, "->", want)
print(n, "metas")
