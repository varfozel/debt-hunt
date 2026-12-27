"""Where everything lies on the one sheet of the small places. name: x, y, width, height in pixels of 4096 x 2048, and the size in meters that the piece has in the world."""
import numpy as np
A, B = 4096, 2048
R = dict(tarp=(4, 4, 2036, 1006, 3.0, 1.99), canvas=(4, 1022, 2036, 332, 3.0, .82), linen=(4, 1366, 1012, 676, 1.5, 1.0), wool=(1028, 1366, 1012, 676, 1.9, 1.27),
         spruce=(2056, 4, 1012, 440, 1.2, .52), split=(3080, 4, 1012, 440, 1.2, .52), birch=(2056, 456, 1012, 380, 1.2, .45), gray=(3080, 456, 1012, 380, 1.2, .45), earth=(2056, 848, 1012, 1012, 1.5, 1.5),
         end0=(3080, 848, 248, 248, .24, .24), end1=(3336, 848, 248, 248, .24, .24), end2=(3592, 848, 248, 248, .24, .24), end3=(3848, 848, 240, 248, .24, .24),
         sign=(3080, 1108, 248, 248, .30, .30), cap=(3336, 1108, 248, 248, .10, .10), knit=(3592, 1108, 248, 248, .20, .20), leather=(3848, 1108, 240, 248, .24, .24),
         strip=(3080, 1368, 1012, 92, 1.0, .09), rope=(2056, 1876, 2032, 40, 1.5, .06), cable=(2056, 1928, 2032, 24, 1.5, .04), wire=(2056, 1964, 2032, 24, 1.5, .04), strap=(2056, 1996, 2032, 44, 2.0, .045), deep=(3080, 1728, 1012, 132, 1.5, .20))
SWATCH = "wax porcelain iron rust enamel black water tin bone red blue glaze amber paper coal moss".split()
for k, name in enumerate(SWATCH): R[name] = (3080 + k % 8 * 128, 1472 + k // 8 * 128, 116, 116, .2, .2)


def uv(name, u, v, pad=1.5):
    """u, v from 0 to 1 inside the piece, v upward"""
    if name in SWATCH: u, v = .14 + .72 * np.asarray(u, float), .14 + .72 * np.asarray(v, float)                                                                # plain colors stay away from their neighbors
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)
