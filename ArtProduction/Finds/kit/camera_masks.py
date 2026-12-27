"""numbers on the ring of the lens -> masks/camera_ring.png"""
import math, os
from PIL import Image, ImageDraw
from place import OUT
import masks as K
os.makedirs(OUT + "/masks", exist_ok=True); W, Z = 512, 3; S = W * Z; C = S / 2; ch = [Image.new("L", (S, S), 0) for _ in range(3)]
def turned(c, text, a, q, h):
    t = Image.new("L", (int(h * 5), int(h * 2)), 0); K.write(ImageDraw.Draw(t), text, t.width / 2, h * 1.5, h, .17, .2, mid=True); t = t.rotate(-a, expand=True, resample=Image.BICUBIC); x, y = C + math.sin(math.radians(a)) * q * C, C - math.cos(math.radians(a)) * q * C; ch[c].paste(255, (int(x - t.width / 2), int(y - t.height / 2)), t)
for a, s in zip(range(-120, 121, 40), ("2", "5", "10", "25", "50", "100", "200")): turned(0, s, a, .80, S * .050)
d = ImageDraw.Draw(ch[1])
for i in range(72): a = math.radians(i * 5); q = .925 if i % 2 else .90; d.line([(C + math.sin(a) * C * q, C - math.cos(a) * C * q), (C + math.sin(a) * C * .965, C - math.cos(a) * C * .965)], fill=255, width=int(S * .004))
ImageDraw.Draw(ch[2]).ellipse([C - C * .035, C - C * .66, C + C * .035, C - C * .59], fill=255)
Image.merge("RGB", ch).resize((W, W), Image.LANCZOS).save(OUT + "/masks/camera_ring.png"); print("masks of the camera")
