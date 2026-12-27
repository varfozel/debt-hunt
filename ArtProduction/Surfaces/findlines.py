"""findlines.py: the lines the antlers grow along: x right, y up, z to the nose, radius; metres"""
import numpy as np
def curve(P, n=16):
    P = np.asarray(P, float); G = lambda i: 2 * P[0] - P[1] if i < 0 else 2 * P[-1] - P[-2] if i >= len(P) else P[i]; o = []
    for i in range(len(P) - 1): a, b, c, d = (G(i + k) for k in (-1, 0, 1, 2)); t = np.linspace(0, 1, n, endpoint=False)[:, None]; o.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - 3 * c + d - a) * t ** 3))
    return np.concatenate(o + [P[-1:]])
BEAM = [(.034, .043, -.019, .0165), (.055, .095, -.050, .0146), (.098, .170, -.088, .0132), (.155, .255, -.098, .0130), (.203, .340, -.070, .0117), (.229, .415, -.018, .0094), (.235, .475, .036, .0062), (.227, .522, .078, .0021)]
BROW = [(.040, .058, -.028, .0105), (.050, .074, .026, .0100), (.067, .100, .080, .0082), (.080, .143, .122, .0054), (.083, .180, .143, .0019)]
MID = [(.170, .278, -.094, .0100), (.198, .296, -.046, .0096), (.224, .328, .006, .0076), (.239, .370, .048, .0048), (.242, .404, .066, .0018)]
def limbs():
    """(name, side, points): the left one is a little smaller and has lost the tip of its first tine"""
    for g in (1, -1):
        fit = lambda P: [((x * (1 if g > 0 else .985) + (0 if g > 0 else -.004 * y)) * g, y * (1 if g > 0 else .985), z + (0 if g > 0 else .012 * y / .3), r) for x, y, z, r in P]
        yield "beam", g, fit(BEAM); yield "brow", g, fit(BROW) if g > 0 else fit(BROW[:-1]) + [(-.0805, .1605, .1335, .0032)]; yield "mid", g, fit(MID)
HOLES = ((.004, -.046), (-.003, .050))
