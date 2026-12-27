"""What the finds share: paints of small things, and drawing of masks. Names and settings as in propkit."""
from propkit import *

def metal(t, light, dark, grime="#1E1A14", shine=.30, tarnish=.5, relief=None, deep=.00022, bev=.0006, reach=.004, green=0.0):
    """a small piece of metal: bright where fingers rub it, dark in the corners. relief: a mask from 0 to 1 that stands out"""
    L, P = t.loc, t.pos; big, mid, fine = t.noise(P, 60, 3), t.noise(P, 240, 4), t.noise(L, 1100, 3); cav, ed = t.cavity(reach), t.edge(.0016); up = relief if relief is not None else 0.0
    old = t.step(big * .45 + mid * .50 + cav * .55 - ed * .30 - (up * .22 if relief is not None else 0.0) + (tarnish - .5) * .7, .36, .74)
    c = t.mix(old, hx(light), hx(dark)); c = t.mix(t.step(cav + mid * .3 - (up * .5 if relief is not None else 0.0), .45, .95) * .85, c, hx(grime))
    if green: c = t.mix(t.step(big * .6 + cav * .5 + fine * .2, .70, .86) * green, c, hx("#5B8A74"))
    scr = t.step(t.noise(L, (90, 2600, 900), 2), .66, .74); c = t.mix(scr * .22, c, hx(light))
    return Skin(color=c, metal=t.lerp(old, 1.0, .82), rough=t.lerp(old, shine, shine + .26) + fine * .06 - .03, h=(up * deep if relief is not None else 0.0) + mid * .00004 - scr * .00002, bev=bev)


def paper(t, img, x, y, base="#CDBF9C", ink="#23242C", second="#7A2F24", stain=.5, torn=None):
    """an old label. img: red = ink, green = second colour, blue = where the paper is gone"""
    a = t.image(img, x, y); big, mid, fine = t.noise(t.pos, 45, 4), t.noise(t.pos, 160, 4), t.noise(t.loc, 1500, 2); c = t.mix(mid, t.dim(hx(base), .82), t.dim(hx(base), 1.10)); c = t.mix(t.step(big + mid * .3, .55, .85) * stain, c, hx("#8A6A40")); c = t.mix(t.step(big * .7 + t.cavity(.006) * .4, .52, .62) * t.step(big, .70, .60) * .5 * stain, c, hx("#6A4C2C"))
    c = t.mix(a[0] * t.step(fine + mid * .4, .30, .52), c, hx(ink)); c = t.mix(a[1] * t.step(fine + mid * .4, .30, .52), c, hx(second)); return Skin(color=c, metal=0.0, rough=.88, h=mid * .00010 + fine * .00003, bev=.0005), a[2]


def strap(t, base="#4A2A17", worn="#94683E"):
    """a narrow strap: fine grain, light where it bends, a seam along both edges"""
    L = t.loc; big, mid, fine = t.noise(t.pos, 45, 4), t.noise(L, 260, 4), t.noise(L, 1000, 2); cr = t.cells(L, 700, "DISTANCE_TO_EDGE"); w = t.step(t.edge(.0016) * .8 + big * .6 + mid * .2, .55, .95); c = t.mix(mid, t.dim(hx(base), .75), t.dim(hx(base), 1.3)); c = t.mix(w * .7, c, hx(worn)); c = t.mix(t.step(t.cavity(.004), .4, .9) * .5, c, hx("#1C110B"))
    return Skin(color=c, metal=0.0, rough=.58 + fine * .1, h=t.step(cr, 0, .2) * .00012 + mid * .00012, bev=.0005)


class Mask:
    """a drawing board of w x h, 0..1 across, y up; three colours"""
    def __init__(s, w, h, k=3): s.w, s.h, s.k = w, h, k; s.im = [__import__("PIL.Image", fromlist=["Image"]).new("L", (w * k, h * k), 0) for _ in range(3)]
