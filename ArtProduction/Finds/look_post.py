"""raw pictures -> glow, tone curve, captions, one sheet: look_post.py OUT.jpg COLUMNS "caption" raw:label raw:label ...   an entry may be raw:label:x0,y0,x1,y1 to cut a piece out"""
import os; os.environ["OPENCV_IO_ENABLE_OPENEXR"] = "1"
import cv2, numpy as np, sys
from PIL import Image, ImageDraw, ImageFont
HERE = os.path.dirname(os.path.abspath(__file__)).replace("\\", "/") + "/"; out, cols, cap = sys.argv[1], int(sys.argv[2]), sys.argv[3]; W = int(os.environ.get("W", 900)); rows = []
def tone(x): x = np.maximum(x, 0) * .9; y = (x * (2.51 * x + .03)) / (x * (2.43 * x + .59) + .14); y = np.clip(y, 0, 1); return np.where(y <= .0031308, 12.92 * y, 1.055 * np.maximum(y, 1e-9) ** (1 / 2.4) - .055)
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 20)
for q in sys.argv[4:]:
    f, label, *cut = q.split(":"); a = cv2.imread(HERE + "look/raw/" + f + ".exr", cv2.IMREAD_UNCHANGED)[..., 2::-1].astype(np.float32); h = a.shape[0]; hot = np.maximum(a - .9, 0); hot = hot / (1 + hot * .15)
    for s, k in ((.006, .10), (.02, .07), (.06, .045)): a = a + k * cv2.GaussianBlur(hot, (0, 0), s * h)
    b = (tone(a) * 255).astype(np.uint8)
    if cut: x0, y0, x1, y1 = [int(v) for v in cut[0].split(",")]; b = b[y0:y1, x0:x1]
    im = Image.fromarray(b); im = im.resize((W, round(im.height * W / im.width)), Image.LANCZOS); d = ImageDraw.Draw(im); d.rectangle([0, 0, d.textlength(label, font) + 16, 30], fill=(0, 0, 0)); d.text((8, 2), label, (235, 235, 230), font); rows.append(im)
R = [rows[i:i + cols] for i in range(0, len(rows), cols)]; H = sum(max(i.height for i in r) for r in R) + 34; S = Image.new("RGB", (W * cols, H), (18, 18, 18)); y = 34; ImageDraw.Draw(S).text((8, 5), cap, (240, 240, 235), font)
for r in R:
    for k, i in enumerate(r): S.paste(i, (k * W, y))
    y += max(i.height for i in r)
S.save(out, quality=90); print(out, S.size)
