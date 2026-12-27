"""Hand marks for the paints: our own stroke alphabet, scratches, rust runs, stencils. Plain Python with Pillow, writes masks/*.png.
Red: paint is gone. Green: rust ran down. Blue: line or letter in another paint."""
import math, os, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from place import OUT
OUT += "/masks"; K = 3      # drawn three times larger, then made small


def arc(cx, cy, rx, ry, a, b, n=22): return [(cx + rx * math.cos(math.radians(a + (b - a) * i / n)), cy + ry * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]


S = [(.08, 0), (.08, 1)]
G = {"0": [arc(.3, .5, .25, .47, 0, 360, 40)], "1": [[(.12, .76), (.34, .97), (.34, .03)], [(.13, .03), (.54, .03)]], "2": [arc(.3, .70, .24, .27, 168, -32) + [(.05, .03), (.56, .03)]],
     "3": [arc(.28, .745, .22, .225, 150, -90), arc(.28, .28, .26, .25, 90, -150)], "4": [[(.43, .02), (.43, .97), (.04, .30), (.58, .30)]], "5": [[(.53, .96), (.14, .96), (.10, .52)] + arc(.29, .315, .25, .285, 132, -150)],
     "6": [arc(.3, .30, .24, .27, 0, 360, 36), arc(.62, .32, .56, .66, 180, 108)], "7": [[(.05, .96), (.56, .96), (.22, .02)]], "8": [arc(.3, .75, .195, .215, 0, 360, 32), arc(.3, .275, .245, .255, 0, 360, 36)],
     "9": [arc(.3, .70, .24, .27, 0, 360, 36), arc(-.02, .68, .56, .66, 0, -72)],
     "A": [[(.02, 0), (.3, 1), (.58, 0)], [(.13, .32), (.47, .32)]], "B": [S, [(.08, .97), (.28, .97)] + arc(.28, .755, .22, .215, 90, -90) + [(.08, .54)], [(.08, .54), (.30, .54)] + arc(.30, .285, .25, .255, 90, -90) + [(.08, .03)]],
     "D": [S, [(.08, .97), (.22, .97)] + arc(.22, .5, .34, .47, 90, -90) + [(.08, .03)]], "E": [S, [(.08, .97), (.54, .97)], [(.08, .51), (.46, .51)], [(.08, .03), (.54, .03)]], "F": [S, [(.08, .97), (.54, .97)], [(.08, .51), (.46, .51)]],
     "C": [arc(.32, .5, .27, .47, 48, 312, 34)], "G": [arc(.31, .5, .27, .47, 48, 330, 34) + [(.55, .46), (.33, .46)]], "M": [[(.05, 0), (.05, 1), (.3, .30), (.55, 1), (.55, 0)]], "U": [[(.07, 1), (.07, .32)] + arc(.3, .30, .23, .27, 180, 360) + [(.53, 1)]], "V": [[(.02, 1), (.3, 0), (.58, 1)]],
     "H": [S, [(.52, 0), (.52, 1)], [(.08, .5), (.52, .5)]], "I": [[(.3, 0), (.3, 1)]], "K": [S, [(.55, 1), (.10, .42)], [(.24, .60), (.57, 0)]], "L": [S, [(.08, .03), (.54, .03)]], "N": [[(.07, 0), (.07, 1), (.53, 0), (.53, 1)]],
     "O": [arc(.3, .5, .27, .47, 0, 360, 40)], "P": [S, [(.08, .97), (.28, .97)] + arc(.28, .725, .25, .245, 90, -90) + [(.08, .48)]], "R": [S, [(.08, .97), (.28, .97)] + arc(.28, .725, .25, .245, 90, -90) + [(.08, .48)], [(.27, .48), (.56, 0)]],
     "S": [arc(.3, .745, .23, .225, 35, 270), arc(.3, .27, .25, .25, 90, -145)], "T": [[(.02, .97), (.58, .97)], [(.3, 0), (.3, .97)]], "W": [[(0, 1), (.15, 0), (.3, .78), (.45, 0), (.6, 1)]], "Y": [[(.03, 1), (.3, .47), (.57, 1)], [(.3, .47), (.3, 0)]]}
CUT = {"O": [.30], "D": [.27], "P": [.27], "R": [.27], "B": [.27], "0": [.3], "E": [.225], "F": [.225], "L": [.225], "H": [.225], "A": [], "T": [], "Y": [], "N": []}


def write(d, text, x, y, h, w=.15, gap=.17, fill=255, stencil=False, mid=False, wide=1.0, shaky=None):
    """x, y: left lower corner of the text, h: height; returns its width"""
    long = sum((.34 if c == " " else .24 if c == "I" else .6) * wide * h + gap * h for c in text) - gap * h
    if mid: x -= long / 2
    x0 = x
    for c in text:
        adv = (.34 if c == " " else .24 if c == "I" else .6) * wide * h
        if c != " ":
            shift = -.18 * wide * h if c == "I" else 0; lean, up = (shaky.uniform(-.07, .07), shaky.uniform(-.05, .05)) if shaky else (0, 0)
            for line in G[c]:
                if shaky: line = [(a + b * lean + shaky.gauss(0, .006), b + up + (a - .3) * lean * .8 + shaky.gauss(0, .006)) for a, b in line]
                pts = [(x + shift + a * wide * h, y - b * h) for a, b in line]; d.line(pts, fill=fill, width=max(1, int(w * h)), joint="curve")
                if not stencil:
                    r = w * h / 2
                    for q in (pts[0], pts[-1]): d.ellipse([q[0] - r, q[1] - r, q[0] + r, q[1] + r], fill=fill)
            if stencil:
                for q in (y - 1.2 * h, y + .001 * h): d.rectangle([x - .2 * h, q, x + (.8 * wide) * h, q + .2 * h], fill=0)
                for a in CUT.get(c, []): d.rectangle([x + (a - .035) * wide * h, y - 1.15 * h, x + (a + .035) * wide * h, y + .15 * h], fill=0)
                if c in "TY": d.rectangle([x, y - .83 * h if c == "T" else y - .42 * h, x + .6 * wide * h, y - .77 * h if c == "T" else y - .36 * h], fill=0)
        x += adv + gap * h
    return x - gap * h - x0


class Sheet:
    """a sheet of w x h metres, the lower left corner at (x0, y0)"""
    def __init__(s, x0, y0, w, h, dpm=1800):
        s.x0, s.y0, s.w, s.h, s.k = x0, y0, w, h, dpm * K; s.size = (int(w * dpm) * K, int(h * dpm) * K)
        s.im = [Image.new("L", s.size, 0) for _ in range(3)]; s.d = [ImageDraw.Draw(i) for i in s.im]
    def at(s, x, y): return ((x - s.x0) * s.k, s.size[1] - (y - s.y0) * s.k)
    def line(s, c, pts, w, v=255): s.d[c].line([s.at(*q) for q in pts], fill=int(v), width=max(1, int(w * s.k)), joint="curve")
    def blot(s, c, x, y, rx, ry, v=255): a, b = s.at(x, y); s.d[c].ellipse([a - rx * s.k, b - ry * s.k, a + rx * s.k, b + ry * s.k], fill=int(v))
    def run(s, rng, x, y, long, w, v=200):
        """rust that ran down from a point"""
        n = 26; dx = 0
        for i in range(n):
            t = i / n; dx += rng.uniform(-1, 1) * w * .12; k = (1 - t) ** 1.3; s.blot(1, x + dx, y - long * t, w * (.5 - .3 * t), long / n * 1.3, v * k)
    def scratch(s, rng, x, y, long, w, angle, bow=.1, v=255):
        n = 9; a = math.radians(angle); pts = []
        for i in range(n): t = i / (n - 1); q = bow * long * 4 * t * (1 - t); pts.append((x + long * t * math.cos(a) - q * math.sin(a), y + long * t * math.sin(a) + q * math.cos(a)))
        for i in range(n - 1): s.line(0, pts[i:i + 2], w * (.45 + .55 * math.sin(math.pi * (i + .7) / n)), v)
    def save(s, name, soft=(0, 2.2, 0)):
        os.makedirs(OUT, exist_ok=True); im = [i.filter(ImageFilter.GaussianBlur(b * K)) if b else i for i, b in zip(s.im, soft)]
        Image.merge("RGB", im).resize((s.size[0] // K, s.size[1] // K), Image.LANCZOS).save(f"{OUT}/{name}.png"); print("mask", name, s.size[0] // K, s.size[1] // K)


def dial():
    """ten digits one below the other, 0 on top"""
    w, h = 256 * 2, 2048 * 2; im = Image.new("L", (w, h), 0); d = ImageDraw.Draw(im); c = h / 10
    for k in range(10): H = c * .66; write(d, str(k), w / 2, c * k + c / 2 + H / 2, H, .17, mid=True, wide=1.12)
    im.resize((256, 2048), Image.LANCZOS).convert("RGB").save(f"{OUT}/dial.png"); print("mask dial")


def safe():
    r = random.Random(7); s = Sheet(-.275, 0, .55, .70)
    # somebody without the number tried it with force: scratches around the lock and the handle
    for i in range(150):
        cx, cz = r.choice(((0, .438, ), (0, .438), (0, .305))); a = r.uniform(0, 360); q = abs(r.gauss(0, 1)) * .045 + .035
        x, y = cx + q * 1.35 * math.cos(math.radians(a)), cz + q * math.sin(math.radians(a)); s.scratch(r, x, y, r.uniform(.008, .055), r.choice((.0003, .0004, .0006, .0011)), r.choice((r.gauss(20, 18), r.gauss(-35, 22), r.gauss(95, 15))), r.uniform(-.12, .12), r.uniform(120, 255))
    # a crowbar at the free edge
    for z in (.435, .418, .402, .285, .272, .515):
        for i in range(5): s.scratch(r, .2035 - r.uniform(0, .012), z + r.uniform(-.008, .008), r.uniform(.012, .034), r.uniform(.0012, .0032), r.gauss(182, 9), r.uniform(-.1, .1))
        s.blot(0, .203, z, r.uniform(.004, .008), r.uniform(.004, .009))
    for i in range(46): s.scratch(r, r.uniform(-.26, .24), r.uniform(.03, .67), r.uniform(.01, .06), r.uniform(.0002, .0005), r.uniform(0, 180), r.uniform(-.1, .1), r.uniform(60, 190))
    # knocked corners below, where boots hit it
    for i in range(26): s.blot(0, r.choice((-1, 1)) * r.uniform(.215, .272), r.uniform(.035, .10), r.uniform(.001, .006), r.uniform(.001, .005))
    for x, z in ((-.212, .155), (-.214, .510), (-.24, .60), (.24, .60), (-.24, .13), (.24, .13), (-.075, .398), (.075, .398), (0, .28), (.03, .287), (-.055, .55)):
        for i in range(3): s.run(r, x + r.uniform(-.008, .008), z, r.uniform(.03, .11), r.uniform(.003, .009), r.uniform(110, 230))
    # the gold line of the maker, rounded inward at the corners
    a, b, c, d, q = -.150, .150, .152, .583, .022
    for off, w in ((0, .0022), (.0058, .0008)):
        A, B, C, D = a + off, b - off, c + off, d - off
        s.line(2, [(A + q, C), (B - q, C)], w); s.line(2, [(A + q, D), (B - q, D)], w); s.line(2, [(A, C + q), (A, D - q)], w); s.line(2, [(B, C + q), (B, D - q)], w)
        for x, z, a0 in ((A, C, 90), (B, C, 180), (B, D, 270), (A, D, 0)): s.line(2, arc(x, z, q, q, a0, a0 - 90), w)
    s.save("safe_front")
    p = Sheet(-.06, -.02, .12, .04, 6000); d_ = p.d[2]
    for t, y, h in (("BOREAL", .0015, .0088), ("IRON WORKS", -.0118, .0064)): a, b = p.at(0, y); write(d_, t, a, b, h * p.k, .15, .30, mid=True)
    p.line(2, [(-.052, -.0162), (.052, -.0162), (.052, .0162), (-.052, .0162), (-.052, -.0162)], .0007); p.save("safe_plate", (0, 0, 0))


def crate():
    r = random.Random(11); s = Sheet(-.45, 0, .90, .60, 1500)
    for t, y, h in (("PROPERTY", .372, .072), ("OF THE", .287, .048), ("LENDER", .172, .078)): a, b = s.at(.0, y); write(s.d[2], t, a, b, h * s.k, .185, .24, stencil=True, mid=True)
    s.save("crate_front", (0, 0, 0))


def sign():
    """the board on the post of the alarm bell, painted with a brush by somebody who learned it"""
    r = random.Random(5); s = Sheet(-.21, -.095, .42, .19, 2400)
    for t, y, h in (("DO NOT", .012, .058), ("RING", -.072, .066)): a, b = s.at(.0, y); write(s.d[2], t, a, b, h * s.k, .17, .26, mid=True, shaky=r)
    n = 0
    while n < 7:
        x, y = r.uniform(-.14, .14), r.choice((.016, -.068)); q = s.at(x, y + .004)
        if s.im[2].getpixel((int(q[0]), int(q[1]))) < 200: continue
        n += 1; s.line(2, [(x, y + .006), (x + r.uniform(-.001, .001), y - r.uniform(.008, .030))], r.uniform(.0016, .0034), 235)
    s.save("bell_sign", (0, 0, .5))


def torch():
    """the flashlight: what belts, bags and falls left on tube and lamp, and the letters of its plate"""
    r = random.Random(23)
    def worn(name, x0, y0, w, h, hair, deep, dpm=7000):
        s = Sheet(x0, y0, w, h, dpm)
        for i in range(hair): s.scratch(r, x0 + r.random() * w, y0 + r.random() * h, .002 + abs(r.gauss(0, .007)), r.choice((.00010, .00014, .00019, .00026)), r.choice((r.gauss(6, 14), r.gauss(84, 18), r.gauss(-32, 20))), r.uniform(-.12, .12), r.uniform(80, 215))
        for i in range(deep):
            x, y, a = x0 + r.random() * w, y0 + r.random() * h, r.gauss(12, 40)
            for j in range(r.randint(1, 4)): s.scratch(r, x + r.gauss(0, .0012), y + r.gauss(0, .0010), r.uniform(.004, .017), r.uniform(.00026, .00072), a + r.gauss(0, 5), r.uniform(-.08, .08), r.uniform(190, 255))
        for i in range(deep * 3): s.blot(0, x0 + r.random() * w, y0 + r.random() * h, r.uniform(.00018, .00100), r.uniform(.00018, .00080), r.uniform(170, 255))
        return s
    worn("tube", -.056, -.170, .112, .150, 240, 20).save("torch_tube", (0, .8, 0))
    worn("head", -.078, -.055, .156, .056, 170, 20).save("torch_head", (0, .8, 0))
    worn("back", -.026, -.026, .052, .052, 70, 11).save("torch_back", (0, .8, 0))
    s = Sheet(-.0128, -.0066, .0256, .0132, 40000)
    for text, y, h in (("BOREAL", .00080, .0036), ("FIELD LAMP", -.0039, .0022)): a, b = s.at(0, y); write(s.d[2], text, a, b, h * s.k, .17, .26, mid=True)
    s.line(2, [(-.0086, -.00052), (.0086, -.00052)], .00026)
    s.save("torch_plate", (0, 0, 0))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for n in sys.argv[1:] or ("dial", "safe", "crate", "sign", "torch"): globals()[n]()
