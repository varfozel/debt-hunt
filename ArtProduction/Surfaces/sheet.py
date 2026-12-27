"""sheet.py NAME [WIDTH]: before and after of scene/NAME.json, by day and in the lamp, one column for each prop"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import json, sys
from PIL import Image, ImageDraw, ImageFont
L = (DH_WORK + "/work/cabin/look/"); J = json.load(open((DH_WORK + "/work/cabin/scene/%s.json") % sys.argv[1])); w = int(sys.argv[2]) if len(sys.argv) > 2 else 480; n = len(J["names"]); f = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 17); S = sys.argv[1]; rows = ((S + "_old", "outday", "before, day"), (S + "_new", "outday", "after, day"), (S + "_old", "outnight", "before, lamp"), (S + "_new", "outnight", "after, lamp"))
W = None
for b in range(0, n, 5):
    for i in range(b, min(b + 5, n)):
        for j, (t, m, s) in enumerate(rows):
            a = Image.open(L + "%s_s%d_%s.jpg" % (t, i, m)); h = round(w * a.height / a.width); a = a.resize((w, h), Image.LANCZOS); W = W or Image.new("RGB", (w * min(n, 5), 4 * h * ((n + 4) // 5))); x, y = (i - b) * w, (j + 4 * (b // 5)) * h; W.paste(a, (x, y)); ImageDraw.Draw(W).text((x + 7, y + 5), J["names"][i].split(":")[0].split("/")[-1] + ", " + s, fill=(255, 240, 200), font=f, stroke_width=2, stroke_fill=(0, 0, 0))
W.save(L + sys.argv[1] + ".jpg", quality=88); print(sys.argv[1], W.size)
