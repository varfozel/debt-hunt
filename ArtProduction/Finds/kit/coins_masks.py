"""the faces of the coins and the label of the jar, drawn with our own strokes -> masks/coin_faces.png, coin_label.png, coin_lid.png"""
import math, os, random, numpy as np
from PIL import Image, ImageDraw, ImageFilter
from place import OUT
import masks as K
os.makedirs(OUT + "/masks", exist_ok=True); Q = 256; Z = 3; r = random.Random(8)
im = Image.new("L", (4 * Q * Z, 3 * Q * Z), 0); d = ImageDraw.Draw(im)
def ring(cx, cy, R, w): d.ellipse([cx - R, cy - R, cx + R, cy + R], outline=255, width=int(w))
def dots(cx, cy, R, n, q):
    for i in range(n): a = 2 * math.pi * i / n; x, y = cx + R * math.cos(a), cy + R * math.sin(a); d.ellipse([x - q, y - q, x + q, y + q], fill=215)
def leaf(x, y, a, l, w, v=230): c, s = math.cos(a), math.sin(a); d.polygon([(x, y), (x + c * l * .5 - s * w, y + s * l * .5 + c * w), (x + c * l, y + s * l), (x + c * l * .5 + s * w, y + s * l * .5 - c * w)], fill=v)
S = Q * Z
for k, num in enumerate(("10", "5", "20", "1", "50", "2")):
    for side in (0, 1):
        i = k * 2 + side; cx, cy, R = (i % 4 + .5) * S, (i // 4 + .5) * S, S * .47; ring(cx, cy, R, S * .035)
        if side == 0:
            h = S * (.40 if len(num) == 1 else .32); K.write(d, num, cx, cy + h * .5, h, .20, .16, mid=True); 
            for q in range(9):
                for sg in (-1, 1): a = math.pi / 2 + sg * (.42 + q * .24); x, y = cx + math.cos(a) * R * .78, cy + math.sin(a) * R * .78; leaf(x, y, a + sg * 1.9, S * .070, S * .016); leaf(x, y, a + sg * 1.1, S * .055, S * .014)
        else:
            dots(cx, cy, R * .84, 40, S * .008); m = k % 3
            if m == 0:                                                      # a fir
                for q in range(4): y = cy - S * .27 + q * S * .115; w = S * (.07 + .045 * q); d.polygon([(cx, y), (cx - w, y + S * .15), (cx, y + S * .115), (cx + w, y + S * .15)], fill=235)
                d.rectangle([cx - S * .02, cy + S * .16, cx + S * .02, cy + S * .28], fill=235)
            elif m == 1:                                                    # a sheaf
                for q in range(-3, 4): a = -math.pi / 2 + q * .17; d.line([(cx + q * S * .012, cy + S * .25), (cx + q * S * .010, cy + S * .05), (cx + math.cos(a) * S * .24, cy + S * .05 + math.sin(a) * S * .30)], fill=230, width=int(S * .018)); leaf(cx + math.cos(a) * S * .15, cy + S * .05 + math.sin(a) * S * .18, a, S * .13, S * .022)
                d.rectangle([cx - S * .07, cy + S * .03, cx + S * .07, cy + S * .08], fill=255)
            else:                                                           # a wheel
                ring(cx, cy, S * .25, S * .035); ring(cx, cy, S * .07, S * .03)
                for q in range(8): a = q * math.pi / 4; d.line([(cx + math.cos(a) * S * .08, cy + math.sin(a) * S * .08), (cx + math.cos(a) * S * .24, cy + math.sin(a) * S * .24)], fill=230, width=int(S * .025))
im = im.resize((4 * Q, 3 * Q), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.6)); im.convert("RGB").save(OUT + "/masks/coin_faces.png")
# the label: somebody counted in strokes
W, H = 512, 320; ch = [Image.new("L", (W * 3, H * 3), 0) for _ in range(3)]; q = [ImageDraw.Draw(c) for c in ch]
def pen(pts, w, c=0): q[c].line([(x * 3, y * 3) for x, y in pts], fill=255, width=int(w * 3), joint="curve")
def wob(x0, y0, x1, y1, n=7, a=2.2): return [(x0 + (x1 - x0) * i / n + r.gauss(0, a), y0 + (y1 - y0) * i / n + r.gauss(0, a)) for i in range(n + 1)]
for row in range(2):
    for g in range(3):
        n = 4 if (row, g) != (1, 2) else 3; x = 52 + g * 146; y = 48 + row * 128
        for i in range(n): pen(wob(x + i * 26 + r.gauss(0, 2), y + r.gauss(0, 5), x + i * 26 + r.gauss(0, 4), y + 92 + r.gauss(0, 6)), 7.5)
        if n == 4: pen(wob(x - 14, y + 78, x + 96, y + 14), 7.5)
for y in (18, H - 18): pen([(14, y), (W - 14, y)], 4, 1)
for x in (14, W - 14): pen([(x, 18), (x, H - 18)], 4, 1)
Image.merge("RGB", ch).resize((W, H), Image.LANCZOS).save(OUT + "/masks/coin_label.png")
# the lid: where the chisel slipped
W = 512; im = Image.new("L", (W * 3, W * 3), 0); d = ImageDraw.Draw(im)
for i in range(46): a = r.gauss(0, .35) + (0 if r.random() < .6 else 1.5); x, y = W * 1.5 + r.gauss(0, 260), W * 1.5 + r.gauss(0, 120); l = r.uniform(30, 260); d.line([(x, y), (x + math.cos(a) * l, y + math.sin(a) * l)], fill=int(r.uniform(90, 255)), width=int(r.choice((3, 4, 6, 9))))
im.resize((W, W), Image.LANCZOS).convert("RGB").save(OUT + "/masks/coin_lid.png"); print("masks of the coins")
