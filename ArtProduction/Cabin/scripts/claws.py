"""The claw marks in the door casing: how deep they go. The sheet (tex_boards.py) and the mesh (part_walls.py) share them.

  python claws.py      writes scene/claws.npy, depth in metres
"""
import paths
from tex_lib import *
from atlas import BOARDS


def marks(w, h):
    """depth in texels, and how much of the paint around is torn off (0..1)"""
    X, Yy = np.meshgrid(np.arange(w, dtype=np.float32), np.arange(h, dtype=np.float32))
    dep = np.zeros((h, w), np.float32)
    tear = np.zeros((h, w), np.float32)

    def gouge(x0, y0, L, dy, W0, D, seed):
        """along +x (down the board): bites in at once, runs out slowly"""
        nonlocal dep, tear
        t = (X - x0) / L
        c = y0 + dy * t + 5 * np.sin(t * 2.6 + seed) + (noise(1, w, 40, seed, 3)[0] - .5)[None] * 5
        j = noise(h, w, 5, seed + 1, 3, 7, .8) - .5
        ww = (W0 * np.clip(1.15 - .75 * np.clip(t, 0, 1), .15, 2)
              * smooth(level(t, -.012, .03)) * (1 - smooth(level(t, .82, 1.))) * (1 + .9 * j))
        q = np.abs(Yy - c) / np.maximum(ww, 1e-3)
        k = np.where((t > -.02) & (t < 1) & (ww > .4), np.clip(1 - q, 0, 1), 0)
        rough = .72 + .56 * noise(h, w, 9, seed + 2, 3, 9, .5)
        dep = np.maximum(dep, (1 - (1 - k) ** 1.7) * D * np.clip(1.25 - t, .25, 1) * rough)
        near = np.where((t > -.03) & (t < 1.02), smooth(level(q, 2.1 + 1.6 * j, 1.0)), 0)
        tear = np.maximum(tear, near * (noise(h, w, 4, seed + 3, 2, 10, .7) > .47))

    for k in range(4):
        gouge(905 + [0, -26, -14, 30][k], 20 + k * 28, [470, 610, 560, 380][k], 7 + 2 * k,
              [7.5, 9.6, 9.0, 7.0][k], [4.6, 7.4, 6.6, 4.2][k], 900 + 10 * k)
    for k in range(3):
        gouge(1250 + [0, -20, 22][k], 34 + k * 27, [300, 390, 260][k], -13,
              [5, 6.6, 4.6][k], [3.2, 4.8, 3.0][k], 960 + 10 * k)
    for k in range(4):
        gouge(560 + 8 * k, 30 + k * 23, 90 + 30 * k, 5, 3.4, 1.4, 990 + 10 * k)
    return dep, tear


if __name__ == "__main__":
    os.makedirs(paths.SCENE, exist_ok=True)
    np.save(paths.SCENE + "claws.npy", np.clip(marks(*BOARDS["casing"][2:])[0], 0, 9) / 1024)
