# grid.py OUT COLS W H NAME...   puts look/*.jpg side by side
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys
from PIL import Image
L = (DH_WORK + "/work/cabin/look/"); o, c, w, h = sys.argv[1], *map(int, sys.argv[2:5]); n = sys.argv[5:]; S = Image.new("RGB", (c * w, (len(n) + c - 1) // c * h))
for i, k in enumerate(n): S.paste(Image.open(L + k + ".jpg").convert("RGB").resize((w, h), Image.LANCZOS), (i % c * w, i // c * h))
S.save(L + o + ".jpg", quality=87)
