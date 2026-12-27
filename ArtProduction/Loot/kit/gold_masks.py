"""what was struck into the top of the bar: our own mark (moon over three firs), fineness, number. Every letter was set by hand, so none stands quite straight.
red: how deep, green: where dirt stays, blue: the burr around"""
import numpy as np, cv2
from math import cos, sin, tau, radians
from PIL import Image, ImageDraw, ImageFont
from place import OUT
K = 12; W, H = 224, 84; im = np.zeros((H * K, W * K), np.float32); rng = np.random.default_rng(12); F = "C:/Windows/Fonts/bahnschrift.ttf"
def punch(ch, x, y, h, deep=1.0, turn=0.0, wide=1.0):
    """one letter, h millimetres high, its middle at x, y (millimetres, y up)"""
    f = ImageFont.truetype(F, int(h * K * 1.42)); f.set_variation_by_axes([700, 100 if len(ch) == 1 and wide >= 1 else 80]); q = Image.new("L", (int(h * K * 2.4),) * 2, 0); d = ImageDraw.Draw(q); b = d.textbbox((0, 0), ch, font=f); d.text(((q.width - b[2] - b[0]) / 2, (q.height - b[3] - b[1]) / 2), ch, 255, f)
    q = np.asarray(q.rotate(turn, Image.BICUBIC), np.float32) / 255; press(q, x, y, .55, deep)
def press(q, x, y, wall, deep):
    s = (q > .5).astype(np.uint8); d = cv2.distanceTransform(s, cv2.DIST_L2, 5) / K; e = np.clip(d / wall, 0, 1); e = e * e * (3 - 2 * e) * deep; h, w = q.shape; x0, y0 = int((x + W / 2) * K - w / 2), int((H / 2 - y) * K - h / 2); a = im[max(0, y0):y0 + h, max(0, x0):x0 + w]; e = e[max(0, -y0):, max(0, -x0):][:a.shape[0], :a.shape[1]]; np.maximum(a, e, out=a)
def line(text, x, y, h, gap, deep=1.0):
    f = ImageFont.truetype(F, 400); f.set_variation_by_axes([700, 100]); w = [f.getlength(c) / 400 * h * 1.42 * gap for c in text]; at = x - sum(w) / 2
    for c, k in zip(text, w):
        if c != " ": punch(c, at + k / 2 + rng.uniform(-.25, .25), y + rng.uniform(-.55, .55), h, deep * rng.uniform(.78, 1.08), rng.uniform(-3.2, 3.2))
        at += k
line("FINE GOLD", 2, 9.5, 9.0, 1.16); line("999.9", 2, -8.5, 12.5, 1.14)
line("40713", 71, 1.0, 11.5, 1.12, 1.05); line("N", 71, 15.5, 6.0, 1.0, .8)
# the mark: a sunk field with cut corners, in it moon and firs left standing
S = 30 * K; q = Image.new("L", (S, S), 0); d = ImageDraw.Draw(q); c = S / 2; R = 14.2 * K; oct_ = [(c + R * cos(radians(22.5 + 45 * i)), c + R * sin(radians(22.5 + 45 * i))) for i in range(8)]; d.polygon(oct_, fill=255)
r2 = 12.6 * K; ring = [(c + r2 * cos(radians(22.5 + 45 * i)), c + r2 * sin(radians(22.5 + 45 * i))) for i in range(8)]; d.line(ring + ring[:2], fill=0, width=int(.7 * K))
d.ellipse([c - 1.0 * K, c - 9.6 * K, c + 6.6 * K, c - 2.0 * K], fill=0); d.ellipse([c - 2.9 * K, c - 10.6 * K, c + 4.4 * K, c - 3.3 * K], fill=255)
for x, h, y in ((-5.2, 9.5, 7.4), (0, 12.5, 8.2), (5.2, 8.6, 7.4)):
    for k in range(3): t0 = y - h + h * .24 * k; w = (1.5 + k * .85) * h / 10; d.polygon([(c + x * K, c + t0 * K), (c + (x - w) * K, c + (t0 + h * .42) * K), (c + (x + w) * K, c + (t0 + h * .42) * K)], fill=0)
    d.rectangle([c + (x - .45) * K, c + (y - h * .25) * K, c + (x + .45) * K, c + (y + .6) * K], fill=0)
press(np.asarray(q.rotate(-2.4, Image.BICUBIC), np.float32) / 255, -72, .5, .45, .95)
im = cv2.GaussianBlur(im, (0, 0), 1.6); wide = cv2.GaussianBlur((im > .25).astype(np.float32), (0, 0), .9 * K); near = cv2.GaussianBlur((im > .15).astype(np.float32), (0, 0), .42 * K); burr = np.clip(near * 1.8, 0, 1) * (1 - np.clip(im * 6, 0, 1))
cv2.imwrite(OUT + "/masks/gold_top.png", (np.clip(np.stack([burr, np.clip(wide * 1.4, 0, 1), im], -1), 0, 1) * 255).astype(np.uint8))
