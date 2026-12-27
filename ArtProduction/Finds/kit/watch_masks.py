"""the dial of the watch and the small photograph in its lid, drawn -> masks/watch_dial.png, watch_photo.png"""
import math, os, random, numpy as np
from PIL import Image, ImageDraw, ImageFilter
from place import OUT
os.makedirs(OUT + "/masks", exist_ok=True); r = random.Random(3); W = 512; Z = 3; ch = [Image.new("L", (W * Z, W * Z), 0) for _ in range(3)]; d = [ImageDraw.Draw(c) for c in ch]; C = W * Z / 2; R = W * Z * .5
at = lambda a, q: (C + math.sin(math.radians(a)) * R * q, C - math.cos(math.radians(a)) * R * q)
def bar(a, q0, q1, w, side=0, c=0, slant=0):
    p0, p1 = at(a, q0), at(a, q1); s = (math.cos(math.radians(a)) * R, math.sin(math.radians(a)) * R); p0 = (p0[0] + s[0] * (side - slant), p0[1] + s[1] * (side - slant)); p1 = (p1[0] + s[0] * (side + slant), p1[1] + s[1] * (side + slant)); d[c].line([p0, p1], fill=255, width=int(w * R))
for i in range(60): bar(i * 6, .925 if i % 5 else .90, .965, .008 if i % 5 else .020)
for q in (.965, .925): d[0].ellipse([C - R * q, C - R * q, C + R * q, C + R * q], outline=255, width=int(.006 * R))
ROM = {1: "I", 2: "II", 3: "III", 4: "IIII", 5: "V", 6: "VI", 7: "VII", 8: "VIII", 9: "IX", 10: "X", 11: "XI", 12: "XII"}
for h, t in ROM.items():
    wide = {"I": .052, "V": .110, "X": .110}; tot = sum(wide[c] for c in t); x = -tot / 2; a = h * 30; q0, q1 = .60, .845
    for c in t:
        m = x + wide[c] / 2; x += wide[c]
        if c == "I": bar(a, q0, q1, .030, m)
        elif c == "V": bar(a, q0, q1, .034, m - .022, slant=-.024); bar(a, q0, q1, .013, m + .022, slant=.024)
        else: bar(a, q0, q1, .034, m, slant=-.040); bar(a, q0, q1, .013, m, slant=.040)
    for q in (q0, q1): bar(a, q - .006, q + .006, tot * 1.02)
cx, cy = at(180, .40); q = R * .185; d[0].ellipse([cx - q, cy - q, cx + q, cy + q], outline=255, width=int(.008 * R))
for i in range(12): a = math.radians(i * 30); d[0].line([(cx + math.sin(a) * q * .80, cy - math.cos(a) * q * .80), (cx + math.sin(a) * q, cy - math.cos(a) * q)], fill=255, width=int(.010 * R))
d[1].line([(cx, cy), (cx + q * .75, cy - q * .35)], fill=255, width=int(.014 * R))
for s in ((40, .98), (152, .96)):                                       # two cracks in the glass
    p = at(*s); a = math.radians(s[0]) + math.pi / 2 + .5
    for i in range(26): n = (p[0] + math.cos(a) * R * .055, p[1] + math.sin(a) * R * .055); d[2].line([p, n], fill=int(255 * (1 - i / 34)), width=int(R * .007)); p = n; a += r.gauss(0, .20)
Image.merge("RGB", ch).resize((W, W), Image.LANCZOS).save(OUT + "/masks/watch_dial.png")
# two people, long ago
W = 256; im = Image.new("L", (W * 4, W * 4), 178); q = ImageDraw.Draw(im); k = 4
def person(x, y, s, dark, hat):
    q.ellipse([(x - 62 * s) * k, (y + 34 * s) * k, (x + 62 * s) * k, (y + 190 * s) * k], fill=dark); q.polygon([((x - 13 * s) * k, (y + 40 * s) * k), ((x + 13 * s) * k, (y + 40 * s) * k), (x * k, (y + 84 * s) * k)], fill=215); q.rectangle([(x - 11 * s) * k, (y + 16 * s) * k, (x + 11 * s) * k, (y + 44 * s) * k], fill=196)
    q.ellipse([(x - 25 * s) * k, (y - 34 * s) * k, (x + 25 * s) * k, (y + 30 * s) * k], fill=212)
    if hat: q.ellipse([(x - 44 * s) * k, (y - 30 * s) * k, (x + 44 * s) * k, (y - 14 * s) * k], fill=58); q.rounded_rectangle([(x - 26 * s) * k, (y - 58 * s) * k, (x + 26 * s) * k, (y - 20 * s) * k], 30, fill=62); q.line([((x - 13 * s) * k, (y + 9 * s) * k), ((x + 13 * s) * k, (y + 9 * s) * k)], fill=90, width=int(9 * s * k / 2))
    else: q.pieslice([(x - 31 * s) * k, (y - 43 * s) * k, (x + 31 * s) * k, (y + 34 * s) * k], 165, 375, fill=70); q.ellipse([(x - 23 * s) * k, (y - 24 * s) * k, (x + 23 * s) * k, (y + 29 * s) * k], fill=214)
    for e in (-1, 1): q.ellipse([(x + e * 9 * s - 3.4 * s) * k, (y - 5 * s) * k, (x + e * 9 * s + 3.4 * s) * k, (y + 1 * s) * k], fill=72)
    q.arc([(x - 8 * s) * k, (y + 8 * s) * k, (x + 8 * s) * k, (y + 19 * s) * k], 20, 160, fill=110, width=int(3 * s * k))
person(92, 108, 1.02, 66, True); person(166, 122, .94, 120, False); im = im.resize((W, W), Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.5)); a = np.asarray(im, float); y, x = np.mgrid[0:W, 0:W] / W - .5; a = a * (1 - .9 * np.clip(np.hypot(x, y) * 2 - .55, 0, 1)) + np.random.default_rng(2).normal(0, 6, a.shape); Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGB").save(OUT + "/masks/watch_photo.png"); print("masks of the watch")
