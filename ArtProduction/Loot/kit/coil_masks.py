"""the nineteen strands of the cut cable"""
import numpy as np, cv2
from math import cos, sin, tau
from place import OUT
S = 512; im = np.zeros((S * 2, S * 2), np.uint8); c = [(0, 0)] + [(.42 * cos(tau * k / 6 + .2), .42 * sin(tau * k / 6 + .2)) for k in range(6)] + [(.79 * cos(tau * k / 12), .79 * sin(tau * k / 12)) for k in range(12)]
for x, y in c: cv2.circle(im, (int(S * (1 + x)), int(S * (1 + y))), int(S * .197), 255, -1, cv2.LINE_AA)
im = cv2.GaussianBlur(im, (0, 0), 7); cv2.imwrite(OUT + "/masks/coil_cut.png", cv2.merge([im] * 3))
