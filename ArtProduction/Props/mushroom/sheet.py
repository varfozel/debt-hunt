"""Where everything lies on the sheets of the mushrooms; both kinds use the same places. name: x, y, width, height in pixels of 1024 x 1024, and the size in meters."""
import numpy as np
A = B = 1024
R = dict(cap=(4, 4, 452, 452), cap2=(464, 4, 452, 452), needle=(924, 4, 12, 452), needle2=(944, 4, 12, 452), twig=(964, 4, 16, 452), blade=(988, 4, 32, 452), gill=(4, 464, 380, 380), moss=(392, 464, 380, 380), flesh=(780, 464, 116, 116), leaf=(904, 464, 116, 116), soil=(780, 588, 240, 256), stem=(4, 852, 420, 168), stem2=(432, 852, 420, 168), sprig=(860, 852, 160, 168))
SPAN = .36                                   # the moss lies on it as seen from above, so many meters wide
SIZE = dict(cap=(.15, .15), cap2=(.12, .12), needle=(.002, .06), needle2=(.002, .06), twig=(.004, .08), blade=(.008, .18), gill=(.12, .12), moss=(SPAN, SPAN), flesh=(.03, .03), leaf=(.045, .045), soil=(.24, .256), stem=(.13, .09), stem2=(.13, .06), sprig=(.018, .02))
R = {k: (*v, *SIZE[k]) for k, v in R.items()}


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
