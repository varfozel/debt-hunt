"""the label of the bottle: three stars, grapes, a year, writing that nobody can read any more -> masks/brandy_label.png (red ink, green second colour, blue torn paper)"""
import math, os, random
from PIL import Image, ImageDraw
from place import OUT
import masks as K
os.makedirs(OUT + "/masks", exist_ok=True); r = random.Random(12); W, H, Z = 512, 448, 3; ch = [Image.new("L", (W * Z, H * Z), 0) for _ in range(3)]; d = [ImageDraw.Draw(c) for c in ch]
L = lambda c, P, w, v=255: d[c].line([(x * Z, y * Z) for x, y in P], fill=v, width=int(w * Z), joint="curve")
def frame(m, w, c): L(c, [(m, m), (W - m, m), (W - m, H - m), (m, H - m), (m, m)], w)
frame(14, 5, 1); frame(26, 2, 0)
for x in (26, W - 26):
    for y in (26, H - 26): d[1].ellipse([(x - 11) * Z, (y - 11) * Z, (x + 11) * Z, (y + 11) * Z], fill=255)
def star(cx, cy, q, c=1): d[c].polygon([((cx + math.sin(math.pi * i / 5) * q * (1 if i % 2 == 0 else .42)) * Z, (cy - math.cos(math.pi * i / 5) * q * (1 if i % 2 == 0 else .42)) * Z) for i in range(10)], fill=255)
for i, x in enumerate((180, 256, 332)): star(x, 74 - (8 if i == 1 else 0), 27)
# grapes with a leaf
for row, n in enumerate((5, 6, 5, 4, 3, 1)):
    for i in range(n): x, y = 256 + (i - (n - 1) / 2) * 23, 158 + row * 19; d[0].ellipse([(x - 12) * Z, (y - 12) * Z, (x + 12) * Z, (y + 12) * Z], fill=255); d[0].arc([(x - 8) * Z, (y - 8) * Z, (x + 8) * Z, (y + 8) * Z], 190, 270, fill=0, width=3 * Z)
for s in (-1, 1):
    P = [(256 + s * 6, 146), (256 + s * 40, 118), (256 + s * 66, 128), (256 + s * 96, 120), (256 + s * 92, 146), (256 + s * 112, 164), (256 + s * 82, 172), (256 + s * 70, 192), (256 + s * 48, 168)]; d[1].polygon([(x * Z, y * Z) for x, y in P], fill=235); L(1, [(256 + s * 10, 148), (256 + s * 96, 146)], 3, 0)
L(0, [(256, 150), (258, 118), (270, 104)], 5)
K.write(d[0], "1947", 256 * Z, 328 * Z, 52 * Z, .17, .22, mid=True)
def scribble(x0, x1, y, a, w, c=0):
    x = x0; P = [(x, y)]
    while x < x1: x += r.uniform(3.5, 7.5); P.append((x, y + r.uniform(-a, a))); 
    L(c, P, w)
for y, a, w, m in ((352, 7, 3, 70), (374, 4, 2.4, 110), (392, 4, 2.4, 92)):
    x = m
    while x < W - m - 30: l = r.uniform(26, 74); scribble(x, min(W - m, x + l), y, a, w); x += l + 12
Image.merge("RGB", ch).resize((W, H), Image.LANCZOS).save(OUT + "/masks/brandy_label.png"); print("masks of the bottle")
