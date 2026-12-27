"""Laying painted pieces into a sheet: color, relief, roughness, metal, shade."""
import numpy as np
from PIL import Image
from bark import *
V = lambda *c: np.array(c, np.float32)
lum = lambda c: c @ V(.30, .59, .11)
def shrink(a, w, h): a = a[..., None] if a.ndim < 3 else a; return np.stack([np.asarray(Image.fromarray(a[..., i]).resize((w, h), Image.LANCZOS)) for i in range(a.shape[2])], -1)
cc = lambda n, kind="Color", mode="RGB": np.asarray(Image.open(f"{LIB}/ambientcg/materials/{n}/{n}_2K-JPG_{kind}.jpg").convert(mode), np.float32) / 255
ph = lambda n: np.asarray(Image.open(f"{LIB}/polyhaven/textures/{n}/textures/{n}_diff_2k.jpg").convert("RGB"), np.float32) / 255
def part(a, w, h, sx, sy, x0=0, y0=0): """w x h pixels out of a photo; sx, sy: pixels of the photo for one of the sheet"""; b = np.take(np.take(a, np.arange(y0, y0 + max(1, int(h * sy))), 0, mode="wrap"), np.arange(x0, x0 + max(1, int(w * sx))), 1, mode="wrap"); return shrink(b, w, h)
def clouds(w, h, nu, nv, seed, o=4, gain=.5): return np.nan_to_num(field(min(nu, w / 6), min(nv, max(1, h / 6)), seed, o, gain, h, w, False))


class Sheet:
    def __init__(s, A, B, R, ground=(.17, .15, .13)): s.A, s.B, s.R = A, B, R; s.color, s.high = np.zeros((B, A, 3), np.float32), np.zeros((B, A, 3), np.float32); s.color[:] = ground; s.high[..., 2] = 1; s.rough, s.metal, s.cave = np.full((B, A), .9, np.float32), np.zeros((B, A), np.float32), np.ones((B, A), np.float32)
    def lay(s, name, c, h=None, r=.9, k=1., m=0.):
        """three pixels beyond the edge of the piece. h: heights in meters"""
        x, y, w, hh, mw, mh = s.R[name]; assert c.shape[:2] == (hh, w), (name, c.shape); h = np.zeros((hh, w), np.float32) if h is None else h; n = relief(h.astype(np.float32), mw / w, mh / hh, False); at = np.s_[max(0, y - 3):y + hh + 3, max(0, x - 3):x + w + 3]; cut = np.s_[max(0, 3 - y):, max(0, 3 - x):]
        def wide(a): a = np.asarray(a, np.float32); a = np.broadcast_to(a, (hh, w)) if a.ndim < 3 else a; return np.pad(a, ((3, 3), (3, 3)) + ((0, 0),) * (a.ndim - 2), mode="edge")[cut]
        for to, a in ((s.color, c), (s.high, n), (s.rough, r), (s.cave, k), (s.metal, m)): p = wide(a); to[at] = p[:to[at].shape[0], :to[at].shape[1]]
    def grid(s, name): x, y, w, h, mw, mh = s.R[name]; q, p = np.mgrid[0:h, 0:w].astype(np.float32); return (p + .5) / w * mw, (h - q - .5) / h * mh, w, h                                 # meters to the right and upward
    def save(s, out, name):
        byte = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8); high = s.high / np.linalg.norm(s.high, axis=-1, keepdims=True); pack = np.concatenate([np.repeat(np.clip(s.metal, 0, 1)[..., None], 3, -1), 1 - np.clip(s.rough, 0, 1)[..., None]], -1)
        for a in (s.color, high, pack, s.cave): assert np.isfinite(a).all()
        for kind, a in (("BaseColor", s.color), ("Normal", high * .5 + .5), ("MetallicSmoothness", pack), ("Occlusion", np.repeat(s.cave[..., None], 3, -1))): Image.fromarray(byte(a)).save(f"{out}/{name}_{kind}.png", compress_level=6)
        Image.fromarray(byte(s.color)).save(f"{out}/sheet.jpg", quality=90); print("sheet done")


_rust = {}
def rusty(w, h, seed, tone=1.0, scale=1.6):
    """bare rust in three ages: dark scale, brown, a little fresh orange; color, height, roughness"""
    for n in ("Rust003", "Rust004", "Rust005"): _rust.setdefault(n, cc(n))
    if "depth" not in _rust: _rust["depth"] = cc("Rust004", "Displacement", "L")
    a = part(_rust["Rust004"], w, h, scale, scale, 311 * seed % 2000, 170 * seed % 2000) * 1.15; b = part(_rust["Rust003"], w, h, scale, scale, 97 * seed % 2000, 411 * seed % 2000); d = part(_rust["Rust005"], w, h, scale, scale, 211 * seed % 2000, 77 * seed % 2000); q, p = clouds(w, h, 6, 4, seed, 5, .6), clouds(w, h, 9, 6, seed + 1, 5, .65)
    c = mix(mix(a, b, smooth(-.5, .7, q)[..., None] * .8), d, smooth(.5, 1.2, p)[..., None] * .7); l = lum(c)[..., None]; c = mix(c, l * V(1.30, 1.0, .80), .38) * tone; z = part(_rust["depth"], w, h, scale, scale, 311 * seed % 2000, 170 * seed % 2000)[..., 0] - .5; return c * (1 + .12 * clouds(w, h, 40, 30, seed + 2, 3))[..., None], .0006 * z, np.clip(.93 - .10 * smooth(.2, 1, -q), .6, 1)
