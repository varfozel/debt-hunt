"""Where everything lies on the sheets of the fire rings (2048 x 2048), and how stones, sticks and ash lie. name: x, y, width, height in pixels, and the size in meters."""
import numpy as np
A = B = 2048; REACH = .68
R = {f"stone{i}": (4 + 340 * (i % 6), 4 + 340 * (i // 6), 334, 334, .34, .34) for i in range(12)}
R.update(ash=(4, 690, 1360, 680, 2 * REACH, REACH), stick0=(1374, 690, 670, 190, .56, .13), stick1=(1374, 886, 670, 190, .56, .13), stick2=(1374, 1082, 670, 190, .56, .13), end=(1374, 1280, 120, 120, .05, .05), burnt=(1502, 1280, 120, 120, .05, .05), coal=(1630, 1280, 260, 260, .16, .16), needle=(1898, 1280, 16, 260, .002, .06))


def uv(name, u, v, pad=2.):
    """u, v from 0 to 1 inside the piece, v upward"""
    x, y, w, h = R[name][:4]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / A, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / B], -1)


# the stones around the fire. model and stone of the library, longest side in meters, turned by, how much of it is under the ground. The places are those of the stones before,
# because Spots.json takes single stones out of the ring by boxes of 0.34 m around them. Number 11 is the small one, set several times into the gaps.
STONES = [("rock_moss_set_02:rock07", .315, 12, .26), ("rock_moss_set_02:rock10", .255, 190, .26), ("rock_moss_set_01:rock06", .280, 100, .30), ("rock_moss_set_02:rock12", .245, 75, .26), ("rock_moss_set_01:rock04", .215, 160, .24), ("rock_moss_set_02:rock09", .300, -14, .26),
          ("rock_moss_set_02:rock08", .260, 170, .26), ("rock_moss_set_02:rock13", .205, 15, .22), ("rock_moss_set_01:rock05", .290, 95, .26), ("rock_moss_set_02:rock11", .255, -30, .26), ("rock_moss_set_01:rock03", .225, 40, .28), ("rock_moss_set_01:rock03", .120, 130, .30)]
AT = dict(cold=[(-.385, -.365), (-.134, -.486), (.433, .302), (-.506, .204), (.188, -.463), (.496, .031), (.250, .493), (.462, -.241), (-.055, .520), (-.352, .418), (-.521, -.133), (.590, -.114)],
          warm=[(-.464, -.143), (.455, -.290), (-.319, .377), (.545, .000), (-.521, .124), (.242, -.474), (.460, .290), (.003, .508), (-.073, -.537), (-.331, -.443), (.215, .513), (.580, -.160)])
SMALL = dict(cold=[(0., 1.), (109., .80), (-155., 1.10), (36., .85), (-91., .70), (-60., .62)], warm=[(0., 1.), (-125., 1.05), (-163., .75), (32., .90), (-64., .80), (65., .65)])  # turned round the middle, size
