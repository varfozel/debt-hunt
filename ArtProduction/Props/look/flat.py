"""Draws models with NumPy alone: no Blender, no lab, no graphics card. Base color, soft sun, the back of a face is not drawn (as in the game). Good for form, seams and patches, not for the light.
  python flat.py OUT.jpg WIDTH COLUMNS  FILE.fbx SHEET_BaseColor.png "name:ex,ey,ez,ax,ay,az,fov;..."  [FILE SHEET VIEWS] ...        FILE may be a+b+c: drawn together; x@yaw,x,y,z places it"""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [os.environ.get("SPLIT", HERE + "/../split")]
import plain, split
from PIL import Image, ImageDraw
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9); lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4); srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 0, None) ** (1 / 2.4) - .055)
SUN = unit(np.array([-.55, .62, -.56])); PART = os.environ.get("ONLY", "")


def load(spec):
    """corners, normals, places on the sheet of all triangles"""
    P, N, U = [], [], []
    for one in spec.split("+"):
        f, _, at = one.partition("@"); at = [float(x) for x in at.split(",")] if at else [0, 0, 0, 0]; a = np.radians(at[0]); R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
        for name, g in split.read(f)[0].items():
            if PART and PART not in name: continue
            starts = np.flatnonzero(np.r_[True, g.end[:-1]]); ends = np.flatnonzero(g.end); n = ends - starts + 1
            for k in range(1, n.max() - 1): s = starts[n > k + 1]; t = np.stack([s, s + k, s + k + 1], 1); P.append(g.v[g.idx[t]] @ R.T + at[1:]); N.append(g.normal[t] @ R.T); U.append(g.uv[0][1][t])
    return np.concatenate(P), np.concatenate(N), np.concatenate(U)


def draw(T, tex, view, W, H): return many([(*T, tex)], view, W, H)


def many(things, view, W, H):
    """things: corners, normals, places, picture of each"""
    ex, ey, ez, ax, ay, az, fov = view; eye = np.array([ex, ey, ez]); f = unit(np.array([ax, ay, az]) - eye); r = unit(np.cross([0, 1., 0], f)); u = np.cross(f, r); s = H / 2 / np.tan(np.radians(fov) / 2)
    yy, xx = np.mgrid[0:H, 0:W] + .5; d = f + ((xx - W / 2) / s)[..., None] * r + ((H / 2 - yy) / s)[..., None] * u; q = np.where(d[..., 1] < -1e-4, -ey / np.minimum(d[..., 1], -1e-4), 1e9); img = np.where((q < 60)[..., None], np.array([.075, .055, .036]) * (1 + .25 * np.sin((ex + d[..., 0] * q) * 9) * np.sin((ez + d[..., 2] * q) * 8))[..., None], np.array([.17, .27, .33])); depth = q.copy()
    for P, N, U, tex in things:
        n = N.mean(1); mid = P.mean(1) - eye; show = (n * mid).sum(1) < .15 * np.linalg.norm(mid, axis=1); Q = P - eye; z = Q @ f; show &= (z > .03).all(1); X, Y = W / 2 + s * (Q @ r) / np.maximum(z, 1e-6), H / 2 - s * (Q @ u) / np.maximum(z, 1e-6); th, tw = tex.shape[:2]
        for i in np.flatnonzero(show & (X.max(1) > 0) & (X.min(1) < W) & (Y.max(1) > 0) & (Y.min(1) < H)):
            x, y = X[i], Y[i]; x0, x1, y0, y1 = max(0, int(x.min())), min(W, int(x.max()) + 2), max(0, int(y.min())), min(H, int(y.max()) + 2); D = (x[1] - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (y[1] - y[0])
            if abs(D) < 1e-6: continue
            gx, gy = xx[y0:y1, x0:x1], yy[y0:y1, x0:x1]; b1 = ((gx - x[0]) * (y[2] - y[0]) - (x[2] - x[0]) * (gy - y[0])) / D; b2 = ((x[1] - x[0]) * (gy - y[0]) - (gx - x[0]) * (y[1] - y[0])) / D; b = np.stack([1 - b1 - b2, b1, b2], -1); inside = (b > -1e-4).all(-1)
            if not inside.any(): continue
            w = b / z[i]; zz = 1 / w.sum(-1); on = inside & (zz < depth[y0:y1, x0:x1])
            if not on.any(): continue
            w = w[on] * zz[on][:, None]; depth[y0:y1, x0:x1][on] = zz[on]; t = w @ U[i]; m = unit(w @ N[i]); c = tex[np.clip(((1 - t[:, 1]) * th).astype(int), 0, th - 1), np.clip((t[:, 0] * tw).astype(int), 0, tw - 1)]; img[y0:y1, x0:x1][on] = c * (.42 + .20 * m[:, 1] + 1.15 * np.maximum(m @ SUN, 0))[:, None]
    return (np.clip(srgb(img * 1.25), 0, 1) * 255).astype(np.uint8)


if __name__ == "__main__":
    out, W, cols, *jobs = sys.argv[1:]; W, cols = int(W), int(cols); H = W * 9 // 16; tiles = []
    for f, sheet, views in zip(jobs[::3], jobs[1::3], jobs[2::3]):
        T = load(f); a = Image.open(sheet).convert("RGB"); tex = lin(np.asarray(a.resize((a.width // 2, a.height // 2), Image.BOX) if os.environ.get("HALF") else a, np.float32) / 255); print(os.path.basename(f), len(T[0]), "triangles", flush=True)
        for v in views.split(";"): name, at = v.split(":"); p = Image.fromarray(draw(T, tex, [float(x) for x in at.split(",")], W, H)); ImageDraw.Draw(p).text((4, 3), name, fill=(255, 255, 0)); tiles.append(p)
    sheet = Image.new("RGB", (W * cols, H * -(-len(tiles) // cols))); [sheet.paste(p, (i % cols * W, i // cols * H)) for i, p in enumerate(tiles)]; sheet.save(out, quality=90); print("drawn", out)
