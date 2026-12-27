"""Pictures without the graphics card: a small rasterizer in NumPy, for a quick look at shapes, places and textures. No shadows, no reflections.
  render(things, view, path)      things: (corners n,3,3, normals n,3,3, uv n,3,2, material); view: (azimuth, height, distance, x, y, z[, opening angle]) in the axes of Unity
  Material(PROJECT, path of the .mat, folders with the pictures' .meta files)"""
import math, os, re
import bpy, numpy as np
SUN = np.array([.45, .75, .35]); SUN = SUN / np.linalg.norm(SUN)


def pixels(path, most=1024):
    im = bpy.data.images.load(path); w, h = im.size; im.colorspace_settings.name = "Non-Color"
    if max(w, h) > most: im.scale(w * most // max(w, h), h * most // max(w, h)); w, h = im.size
    a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)                       # the first row is the lowest one, as v counts


class Material:
    found = {}
    def __init__(s, project, path, folders=()):
        t = open(f"{project}/{path}").read() if os.path.exists(f"{project}/{path}") else open(path).read(); s.color = np.array([float(x) for x in re.search(r"_BaseColor: \{r: ([\d.]+), g: ([\d.]+), b: ([\d.]+)", t).groups()]); s.maps = {}
        for base in folders:
            for d, _, fs in os.walk(base):
                for x in fs:
                    if x.endswith((".png.meta", ".jpg.meta")): Material.found.setdefault(re.search(r"guid: (\w+)", open(os.path.join(d, x)).read(200))[1], os.path.join(d, x)[:-5])
        for slot in ("_BaseMap", "_BumpMap", "_OcclusionMap"):
            m = re.search(rf"- {slot}:\n\s+m_Texture: \{{.*guid: (\w+)", t)
            if m and m[1] in Material.found: s.maps[slot] = pixels(Material.found[m[1]])
    def at(s, slot, uv, else_):
        a = s.maps.get(slot)
        if a is None: return np.tile(np.array(else_, np.float32), (len(uv), 1))
        h, w = a.shape[:2]; return a[np.floor(uv[:, 1] * h).astype(int) % h, np.floor(uv[:, 0] * w).astype(int) % w, :3]


def render(things, view, path, size=(700, 480), sky=(.52, .58, .62)):
    az, el, r, x, y, z, *fov = view; fov = math.radians(fov[0] if fov else 40); az, el = math.radians(az), math.radians(el); W, H = size[0] * 2, size[1] * 2; back = np.array([math.cos(az) * math.cos(el), math.sin(el), math.sin(az) * math.cos(el)]); eye = np.array([x, y, z]) + back * r
    right = np.cross([0, 1, 0], back); right /= np.linalg.norm(right); up = np.cross(back, right); right = -right if np.cross(right, up) @ back < 0 else right; k = H / 2 / math.tan(fov / 2); depth = np.full((H, W), 1e9); img = np.ones((H, W, 3)) * sky
    right = np.cross(back, [0, 1, 0]) * 1.0; right /= np.linalg.norm(right)                                                                       # Unity counts left-handed: x to the right, y up, z away
    for v, n, t, m in things:
        p = v - eye; cam = np.stack([p @ right, p @ up, -(p @ back)], -1); e1, e2, d1, d2 = v[:, 1] - v[:, 0], v[:, 2] - v[:, 0], t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]; det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)[:, None]; T, B = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / det, (e2 * d1[:, :1] - e1 * d2[:, :1]) / det
        for i in range(len(v)):
            c = cam[i]
            if c[:, 2].min() < .02: continue
            sx, sy = W / 2 + c[:, 0] / c[:, 2] * k, H / 2 - c[:, 1] / c[:, 2] * k; x0, x1, y0, y1 = max(0, int(sx.min())), min(W, int(sx.max()) + 2), max(0, int(sy.min())), min(H, int(sy.max()) + 2)
            if x0 >= x1 or y0 >= y1: continue
            area = (sx[1] - sx[0]) * (sy[2] - sy[0]) - (sx[2] - sx[0]) * (sy[1] - sy[0])
            if abs(area) < 1e-9 or n[i].sum(0) @ (eye - v[i].mean(0)) < -.35 * np.linalg.norm(eye - v[i].mean(0)) * 3: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5); a = ((sx[1] - X) * (sy[2] - Y) - (sx[2] - X) * (sy[1] - Y)) / area; b = ((sx[2] - X) * (sy[0] - Y) - (sx[0] - X) * (sy[2] - Y)) / area; g = 1 - a - b; on = (a >= 0) & (b >= 0) & (g >= 0)
            if not on.any(): continue
            w = np.stack([a[on] / c[0, 2], b[on] / c[1, 2], g[on] / c[2, 2]], -1); s = w.sum(-1); q = 1 / s; dd = depth[y0:y1, x0:x1]; near = q < dd[on]
            if not near.any(): continue
            w = (w / s[:, None])[near]; j = np.nonzero(on); j = (j[0][near] + y0, j[1][near] + x0); depth[j] = q[near]; uv = w @ t[i]; N = w @ n[i]; N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9; col = (m.at("_BaseMap", uv, (1, 1, 1)) ** 2.2) * m.color
            bump = m.at("_BumpMap", uv, (.5, .5, 1)) * 2 - 1; N2 = bump[:, :1] * T[i] / (np.linalg.norm(T[i]) + 1e-9) + bump[:, 1:2] * B[i] / (np.linalg.norm(B[i]) + 1e-9) + bump[:, 2:] * N; N2 /= np.linalg.norm(N2, axis=1, keepdims=True) + 1e-9
            light = (.38 + .24 * N2[:, 1:2]) * m.at("_OcclusionMap", uv, (1, 1, 1))[:, :1] + 1.5 * np.clip(N2 @ SUN, 0, 1)[:, None]; img[j] = np.clip(col * light, 0, 1) ** (1 / 2.2)
    img = (img[::2, ::2] + img[1::2, ::2] + img[::2, 1::2] + img[1::2, 1::2]) / 4; out = np.ones((size[1], size[0], 4), np.float32); out[..., :3] = img[::-1]; im = bpy.data.images.new("out", size[0], size[1]); im.colorspace_settings.name = "Non-Color"; im.pixels.foreach_set(out.ravel()); im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
