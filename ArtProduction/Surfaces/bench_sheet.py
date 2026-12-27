"""bench_sheet.py   the study of the bench on one sheet: four pictures with numbers and the names of the models -> look/bench_stages.jpg; the hurt room -> look/bench_hurt.jpg. After bl_bench.py -- render and post.py bench1_study_night ... benchhurt_hurt_night"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import json, cv2, numpy as np, os
from PIL import Image, ImageDraw, ImageFont
L = (DH_WORK + "/work/cabin/look/"); seen = json.load(open((DH_WORK + "/work/cabin/scene/bench_seen.json"))); F = lambda s, b=False: ImageFont.truetype("C:/Windows/Fonts/%s.ttf" % ("segoeuib" if b else "segoeui"), s)
TITLE = {"1": "Bare bench: a vice, nothing bolted on", "2": "Machine 1: drill press, for metal", "3": "Machine 2: soldering set, for electric things", "4": "Machine 3: jeweller's case, for fine things"}; W, H, leg = 1200, 800, 176; S = Image.new("RGB", (2 * W + 20, 2 * (H + leg) + 20), (24, 24, 24))
for i, k in enumerate("1234"):
    p = L + "bench%s_study_night.jpg" % k
    if not os.path.exists(p): print("missing", p); continue
    im = Image.open(p).convert("RGB").resize((W, H), Image.LANCZOS); d = ImageDraw.Draw(im); ox, oy = (i % 2) * (W + 20), (i // 2) * (H + leg + 20); D = ImageDraw.Draw(S); lab = [l for l in seen[k] if l["frm"] == int(k)]; put = []
    for n, l in enumerate(lab, 1):
        x, y = l["mid"][0] * W, (1 - l["mid"][1]) * H; x, y = min(max(x, 16), W - 16), min(max(y, 16), H - 16)
        for _ in range(30):                                   # numbers do not lie on each other
            c = [q for q in put if abs(q[0] - x) < 27 and abs(q[1] - y) < 27]
            if not c: break
            y += 9 if y >= c[0][1] else -9; x += 5 if x >= c[0][0] else -5
        put.append((x, y)); d.ellipse([x - 13, y - 13, x + 13, y + 13], fill=(255, 214, 120), outline=(20, 20, 20), width=2); d.text((x, y), str(n), fill=(10, 10, 10), font=F(17, True), anchor="mm")
    S.paste(im, (ox, oy)); D.text((ox + 14, oy + H + 8), TITLE[k], fill=(255, 214, 120), font=F(27, True)); rows = 5
    for n, l in enumerate(lab): D.text((ox + 14 + (n // rows) * 400, oy + H + 46 + (n % rows) * 25), "%d  %s" % (n + 1, l["text"].replace("MACHINE 1: ", "").replace("MACHINE 2: ", "").replace("MACHINE 3: ", "")), fill=(225, 225, 220), font=F(19))
S.save(L + "bench_stages.jpg", quality=88); print("sheet", S.size)
p = L + "benchhurt_hurt_night.jpg"
if os.path.exists(p): im = Image.open(p).convert("RGB"); im.save(L + "bench_hurt.jpg", quality=88); print("hurt", im.size)
