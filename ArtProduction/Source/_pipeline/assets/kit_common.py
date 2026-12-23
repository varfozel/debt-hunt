# Shared modular-kit building blocks (model frame: Z up, front -Y, metres).
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM


def wood_mats(*names, moss=False):
    lib = {'Oak': ('#a17d54', '#5e4532', '#8a8880', 11.0, (0.62, 0.82)),
           'Heartwood': ('#8a6a4c', '#4a3626', '#7b7a74', 8.0, (0.62, 0.82)),
           'ShadowWood': ('#4f3d31', '#221a15', '#5b5d5c', 7.0, (0.66, 0.86))}
    out = {}
    for n in names:
        l, d, w, r, ro = lib[n]
        out[n] = DM.wood('SRC_' + n, l, d, w, r, ro)
        if moss:
            out[n + 'Moss'] = DM.wood('SRC_' + n + 'Moss', l, d, w, r, ro, moss=0.45)
    return out


def lap_boards(prefix, x0, x1, z0, z1, face_y, out, finish, lod, board_h=0.2, lap=0.025, th=(0.012, 0.028),
               rng=None, warp=0.0, end_jitter=0.0):
    """Horizontal clapboards on a wall face. out = -1 (face toward -Y) or +1. Returns count."""
    n = max(1, int(round((z1 - z0) / board_h)))
    h = (z1 - z0) / n
    rng = rng or random.Random(3)
    for k in range(n):
        zb = z0 + k * h
        zt = zb + h + (lap if k < n - 1 else 0.0)
        tb, tt = th[1], th[0]
        a, b = x0, x1
        if end_jitter:
            a += rng.uniform(0, end_jitter)
            b -= rng.uniform(0, end_jitter)
        if lod == 0:
            prof = [(face_y, zb), (face_y + out * tb, zb), (face_y + out * tt, zt), (face_y, zt)]
            o = G.prism(f'{prefix}_{k}', prof, 'x', a, b, finish, 'x', caps=(True, True))
            if warp and 0 < k < n - 1:
                amp = rng.uniform(-warp, warp) * (b - a) * 0.5
                cx, hl = (a + b) / 2, max(1e-6, (b - a) / 2)
                for v in o.data.vertices:
                    t = (v.co.x - cx) / hl
                    v.co.z += amp * (1 - t * t)
        else:
            G.box(f'{prefix}_{k}', (b - a, tb, zt - zb), ((a + b) / 2, face_y + out * tb / 2, (zb + zt) / 2), finish, 'x',
                  drop=((0, -out, 0),))
    return n


def vertical_boards(prefix, x0, x1, z0, z1, y0, y1, finish, lod, widths=(0.16, 0.22), rng=None, gap=0.004,
                    drop=None, bottom_jitter=0.0, split_z=None, finish_low=None):
    rng = rng or random.Random(5)
    x = x0
    k = 0
    while x < x1 - 0.02:
        w = min(rng.uniform(*widths), x1 - x)
        if x1 - (x + w) < 0.06:
            w = x1 - x
        zb = z0 + (rng.uniform(0, bottom_jitter) if bottom_jitter else 0.0)
        a, b = x + gap / 2, x + w - gap / 2
        dr = drop if drop is not None else ((0, 0, -1),)
        if split_z and lod == 0:
            G.box(f'{prefix}_{k}L', (b - a, y1 - y0, split_z - zb), ((a + b) / 2, (y0 + y1) / 2, (zb + split_z) / 2),
                  finish_low or finish, 'z', drop=dr)
            G.box(f'{prefix}_{k}U', (b - a, y1 - y0, z1 - split_z), ((a + b) / 2, (y0 + y1) / 2, (split_z + z1) / 2),
                  finish, 'z', drop=tuple(d for d in dr if d != (0, 0, -1)))
        else:
            G.box(f'{prefix}_{k}', (b - a, y1 - y0, z1 - zb), ((a + b) / 2, (y0 + y1) / 2, (zb + z1) / 2), finish, 'z',
                  drop=dr)
        x += w
        k += 1
    return k


def glazed_sash(prefix, cx, cz, gw, gh, y_front, depth, frame_fin, glass_fin, lod, cols=2, rows=2, stile=0.045,
                putty=True, broken=None):
    """Sash with glass rectangle gw x gh centred (cx, cz); front face at y_front, frame toward +Y by depth."""
    yc = y_front + depth / 2
    if lod < 2:
        # stiles / rails just outside the glass rectangle
        G.box(f'{prefix}_StileL', (stile, depth, gh + 2 * stile), (cx - gw / 2 - stile / 2, yc, cz), frame_fin, 'z')
        G.box(f'{prefix}_StileR', (stile, depth, gh + 2 * stile), (cx + gw / 2 + stile / 2, yc, cz), frame_fin, 'z')
        G.box(f'{prefix}_RailB', (gw, depth, stile * 1.4), (cx, yc, cz - gh / 2 - stile * 0.7), frame_fin, 'x')
        G.box(f'{prefix}_RailT', (gw, depth, stile), (cx, yc, cz + gh / 2 + stile / 2), frame_fin, 'x')
        mw = 0.03
        for i in range(1, cols):
            x = cx - gw / 2 + gw * i / cols
            if lod == 0:
                prof = [(x - mw / 2, y_front + depth), (x + mw / 2, y_front + depth), (x + mw / 2, y_front + 0.012),
                        (x + 0.006, y_front), (x - 0.006, y_front), (x - mw / 2, y_front + 0.012)]
                G.prism(f'{prefix}_MuntV{i}', [(p[0], p[1]) for p in prof], 'z', cz - gh / 2, cz + gh / 2, frame_fin, 'z',
                        caps=(False, False)) if False else \
                    G.box(f'{prefix}_MuntV{i}', (mw, depth * 0.8, gh), (x, yc, cz), frame_fin, 'z', bevel=0.006,
                          sel='z')
            else:
                G.box(f'{prefix}_MuntV{i}', (mw, depth * 0.8, gh), (x, yc, cz), frame_fin, 'z')
        for j in range(1, rows):
            z = cz - gh / 2 + gh * j / rows
            G.box(f'{prefix}_MuntH{j}', (gw, depth * 0.8, mw * 1.3), (cx, yc, z), frame_fin, 'x',
                  bevel=0.006 if lod == 0 else 0, sel='x')
        if putty and lod == 0:
            pt = 0.012
            for nm, (px0, px1, pz0, pz1, axis) in {
                    'PB': (cx - gw / 2, cx + gw / 2, cz - gh / 2, None, 'x'),
                    'PT': (cx - gw / 2, cx + gw / 2, cz + gh / 2, None, 'x')}.items():
                s = 1 if nm == 'PB' else -1
                G.prism(f'{prefix}_{nm}', [(y_front + depth * 0.55, pz0), (y_front + depth * 0.55, pz0 + s * pt),
                                           (y_front + depth * 0.55 + pt, pz0)], 'x', px0, px1, frame_fin, 'x')
    gy = y_front + depth * 0.6
    if broken:
        # one pane cracked out and boarded over
        G.box(f'{prefix}_Glass', (gw, 0.006, gh), (cx, gy, cz), glass_fin, 'x', drop=())
    else:
        G.box(f'{prefix}_Glass', (gw, 0.006, gh), (cx, gy, cz), glass_fin, 'x', drop=() if lod < 2 else ((0, 1, 0),))
