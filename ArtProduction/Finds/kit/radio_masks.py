"""the dial of the radio: numbers, strokes, a red window -> masks/radio_dial.png"""
import math, os
from PIL import Image, ImageDraw
from place import OUT
import masks as K
os.makedirs(OUT + "/masks", exist_ok=True); W, Z = 512, 3; S = W * Z; C = S / 2; ch = [Image.new("L", (S, S), 0) for _ in range(3)]; d = [ImageDraw.Draw(c) for c in ch]
at = lambda a, q: (C + math.sin(math.radians(a)) * q * C, C - math.cos(math.radians(a)) * q * C)
def turned(c, text, a, q, h):
    t = Image.new("L", (int(h * 5), int(h * 2)), 0); K.write(ImageDraw.Draw(t), text, t.width / 2, h * 1.5, h, .17, .2, mid=True); t = t.rotate(-a, expand=True, resample=Image.BICUBIC); x, y = at(a, q); ch[c].paste(255, (int(x - t.width / 2), int(y - t.height / 2)), t)
for a, s in zip(range(-120, 121, 40), ("5", "6", "7", "9", "11", "13", "16")): turned(0, s, a, .70, S * .080); d[0].line([at(a, .86), at(a, .95)], fill=255, width=int(S * .012))
for a in range(-120, 121, 8): d[0].line([at(a, .89), at(a, .94)], fill=255, width=int(S * .005))
for q, w in ((.95, .006), (.50, .006)): d[0].arc([C - C * q, C - C * q, C + C * q, C + C * q], 150, 30, fill=255, width=int(S * w))
for a in (-60, -20): d[1].line([at(a, .555), at(a, .60)], fill=255, width=int(S * .02))
d[1].arc([C - C * .575, C - C * .575, C + C * .575, C + C * .575], 210, 250, fill=255, width=int(S * .012))
Image.merge("RGB", ch).resize((W, W), Image.LANCZOS).save(OUT + "/masks/radio_dial.png"); print("masks of the radio")
