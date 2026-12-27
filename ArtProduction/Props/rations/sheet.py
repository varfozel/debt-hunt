"""Where everything lies on the sheet of the rations (both variants use the same pictures). name: x, y, width, height in pixels of 1024 x 1024, and the size in meters."""
import numpy as np
A = B = 1024
R = dict(bun=(4, 4, 330, 330, .33, .33), onion=(342, 4, 300, 300, .25, .25), cloth=(650, 4, 370, 240, .31, .21), board=(770, 252, 250, 440, .17, .27), labela=(342, 312, 420, 130, .231, .081), labelb=(342, 450, 420, 130, .231, .081), knife=(4, 342, 220, 220, .2, .2), stew=(232, 342, 102, 102, .074, .074), lid=(232, 452, 102, 102, .074, .074), mug=(342, 588, 420, 110, .26, .08), metal=(4, 570, 330, 30, .23, .02), side=(4, 608, 330, 34, .29, .024), top=(4, 650, 330, 190, .105, .060),
         mugin=(342, 706, 120, 120, .10, .10), handle=(470, 706, 290, 24, .13, .02), crumb=(470, 738, 100, 84, .11, .065), cork=(578, 738, 50, 60, .03, .02), steel=(636, 738, 124, 60, .17, .04), inner=(470, 830, 290, 40, .22, .03), glass=(770, 700, 116, 320, .20, .25), paper=(894, 700, 126, 156, .085, .105), paper2=(894, 864, 126, 156, .085, .105))
CROP = dict(bun=(0, .90, 0, 1), onion=(0, 1, 0, 1), knife=(0, 1, 0, 1), board=(0, .565, 0, 1))  # what is cut out of the pictures of the library: left, right, low, high from 0 to 1, v upward
MODEL = dict(bun="hamburger_buns", onion="yellow_onion", knife="fish_knife", board="wooden_cutting_board")


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
