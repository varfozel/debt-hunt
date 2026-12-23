# Vegetation helpers: double-sided leaf geometry, blades, wind vertex colours.
import math, random
import bmesh
import numpy as np
from mathutils import Matrix, Vector
import dh_geo as G


def leaf(name, base, direction, length, width, finish='Leaf', up=(0, 0, 1), fold=0.25, segs=2, curl=0.0, both=True):
    """Pointed oval leaf from base along direction, midrib fold, double-sided (two opposite faces)."""
    base = Vector(base)
    d = Vector(direction).normalized()
    side = d.cross(Vector(up))
    if side.length < 1e-6:
        side = d.cross(Vector((1, 0, 0)))
    side.normalize()
    n = side.cross(d).normalized()
    bm = bmesh.new()
    pts_l, pts_r, mid = [], [], []
    for k in range(segs + 1):
        t = (k + 1) / (segs + 2)
        w = width * math.sin(math.pi * t) * (1.0 - 0.25 * t)
        c = base + d * (length * t) + n * (curl * length * t * t)
        mid.append(c + n * (fold * w * 0.3))
        pts_l.append(c - side * w / 2)
        pts_r.append(c + side * w / 2)
    tip = base + d * length + n * (curl * length)
    vb = bm.verts.new(base)
    vt = bm.verts.new(tip)
    L = [bm.verts.new(p) for p in pts_l]
    R = [bm.verts.new(p) for p in pts_r]
    M = [bm.verts.new(p) for p in mid]
    faces = []
    chain = [vb] + M + [vt]
    left = [vb] + L + [vt]
    right = [vb] + R + [vt]
    for a, b in ((left, chain), (chain, right)):
        for i in range(len(a) - 1):
            q = [a[i], a[i + 1], b[i + 1], b[i]]
            uniq = []
            for v in q:
                if v not in uniq:
                    uniq.append(v)
            if len(uniq) >= 3:
                faces.append(bm.faces.new(uniq))
    if both:
        dup = bmesh.ops.duplicate(bm, geom=faces)
        newf = [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]
        for f in newf:
            f.normal_flip()
        # offset back faces slightly to avoid coplanar shading issues
        for v in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMVert)]:
            v.co -= n * 0.0004
    return G._finalize(name, bm, finish, 'x')


def blade(name, base, direction, length, width, finish='Leaf', bend=0.3, segs=3, up=(0, 0, 1), both=True, fold=0.0, tip=True):
    """Grass / reed blade: tapered strip bending away from up, double-sided."""
    base = Vector(base)
    d = Vector(direction).normalized()
    side = d.cross(Vector(up))
    if side.length < 1e-6:
        side = Vector((1, 0, 0))
    side.normalize()
    bm = bmesh.new()
    rows = []
    nrm = side.cross(Vector(up)).normalized()
    for k in range(segs + 1):
        t = k / segs
        p = base + Vector(up) * (length * t) + d * (bend * length * t * t)
        w = width * (1 - t) ** 0.8 + 0.0005
        if tip and k == segs:
            rows.append((bm.verts.new(p),))
            continue
        mid = p + nrm * fold * w
        rows.append((bm.verts.new(p - side * w / 2), bm.verts.new(p + side * w / 2)))
    faces = []
    for k in range(segs):
        a, b = rows[k], rows[k + 1]
        if len(b) == 1:
            faces.append(bm.faces.new([a[0], a[1], b[0]]))
        else:
            faces.append(bm.faces.new([a[0], a[1], b[1], b[0]]))
    if both:
        dup = bmesh.ops.duplicate(bm, geom=faces)
        for f in [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]:
            f.normal_flip()
    return G._finalize(name, bm, finish, 'z')


def set_wind_colors(obj, alpha_fn, rgb_fn=None):
    """Corner colour attribute 'Color': RGB (default white), A from alpha_fn(co, material_name)."""
    me = obj.data
    if 'Color' in me.color_attributes:
        me.color_attributes.remove(me.color_attributes['Color'])
    ca = me.color_attributes.new('Color', 'FLOAT_COLOR', 'CORNER')
    mats = [s.material.name if s.material else '' for s in obj.material_slots]
    cols = np.ones((len(me.loops), 4), np.float32)
    for p in me.polygons:
        mn = mats[p.material_index] if p.material_index < len(mats) else ''
        for li, vi in zip(p.loop_indices, p.vertices):
            co = me.vertices[vi].co
            if rgb_fn:
                cols[li, :3] = rgb_fn(co, mn)
            cols[li, 3] = max(0.0, min(1.0, alpha_fn(co, mn)))
    ca.data.foreach_set('color', cols.ravel())
    me.color_attributes.active_color = ca
    try:
        me.color_attributes.render_color_index = me.color_attributes.find('Color')
    except Exception:
        pass


# ---------------------------------------------------------------- leaf card atlas (alpha cutout)
def leaf_atlas(path_prefix, cols=4, W=2048, H=1024, seed=3, leaf_rgb=((0.33, 0.40, 0.14), (0.45, 0.50, 0.20)),
               twig_rgb=(0.28, 0.20, 0.14), leaves_per=14, leaf_len=0.11, leaf_w=0.065):
    """Draws `cols` vertical sprays (attachment at v=0 bottom, tip at v=1 top). Returns dict of written maps."""
    import os
    import numpy as np
    import bpy
    rng = np.random.default_rng(seed)
    base = np.zeros((H, W, 4), np.float32)
    nrm = np.zeros((H, W, 3), np.float32)
    nrm[..., 2] = 1.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cw = W / cols
    for c in range(cols):
        x0 = c * cw
        # twig: slightly curved line from bottom centre to top
        bend = rng.uniform(-0.12, 0.12) * cw
        for t in np.linspace(0, 1, 400):
            px = x0 + cw / 2 + bend * np.sin(t * np.pi) * t
            py = t * H * 0.95
            r = max(1.5, 6 * (1 - t))
            m = (xx - px) ** 2 + (yy - py) ** 2 < r * r
            base[m, :3] = twig_rgb
            base[m, 3] = 1.0
        for k in range(leaves_per):
            t = 0.12 + 0.86 * k / leaves_per + rng.uniform(-0.02, 0.02)
            px = x0 + cw / 2 + bend * np.sin(t * np.pi) * t
            py = t * H * 0.95
            side = -1 if k % 2 else 1
            ang = np.radians(90 + side * rng.uniform(25, 60))
            L = leaf_len * H * rng.uniform(0.8, 1.15) * (0.7 + 0.3 * (1 - t))
            Wd = leaf_w * H * rng.uniform(0.8, 1.1) * (0.7 + 0.3 * (1 - t))
            dx, dy = np.cos(ang), np.sin(ang)
            cx, cy = px + dx * L * 0.55, py + dy * L * 0.55
            u = (xx - cx) * dx + (yy - cy) * dy
            v = -(xx - cx) * dy + (yy - cy) * dx
            un = u / (L / 2)
            # pointed oval (birch: triangular-ovate, serrated edge)
            half = (Wd / 2) * np.sqrt(np.clip(1 - un ** 2, 0, 1)) * (1 - 0.35 * np.clip(un, 0, 1))
            half *= 1 + 0.06 * np.sin(un * 40)
            m = (np.abs(un) <= 1) & (np.abs(v) <= half)
            col = np.array(leaf_rgb[0]) + (np.array(leaf_rgb[1]) - np.array(leaf_rgb[0])) * rng.uniform(0, 1)
            shade = 0.85 + 0.15 * (1 - np.abs(v[m]) / np.maximum(half[m], 1e-3))
            vein = (np.abs(v[m]) < 1.2).astype(np.float32) * 0.15
            base[m, 0] = col[0] * shade * (1 + vein)
            base[m, 1] = col[1] * shade * (1 + vein)
            base[m, 2] = col[2] * shade
            base[m, 3] = 1.0
            # normal: fold along the midrib
            fold = np.clip(v[m] / np.maximum(half[m], 1e-3), -1, 1) * 0.35
            nrm[m, 0] = -fold * dy
            nrm[m, 1] = fold * dx
            nrm[m, 2] = 1.0
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    out = {}
    os.makedirs(os.path.dirname(path_prefix), exist_ok=True)

    def save(arr, suffix, data):
        p = path_prefix + suffix + '.png'
        img = bpy.data.images.new('LA_' + suffix, W, H, alpha=True, float_buffer=False)
        img.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
        img.pixels.foreach_set(np.ascontiguousarray(arr, np.float32).ravel())
        img.filepath_raw = p
        img.file_format = 'PNG'
        img.save()
        out[suffix] = p
    # dilate colour into transparent texels so mip levels keep leaf colour (alpha coverage preserved separately)
    rgb = base[..., :3].copy()
    a = base[..., 3]
    for _ in range(6):
        sh = [np.roll(rgb, s, axis=ax) for ax in (0, 1) for s in (-2, 2)]
        sa = [np.roll(a, s, axis=ax) for ax in (0, 1) for s in (-2, 2)]
        acc = sum(x * y[..., None] for x, y in zip(sh, sa))
        cnt = sum(sa)
        fill = (a == 0) & (cnt > 0)
        rgb[fill] = acc[fill] / cnt[fill][:, None]
        a = np.where(fill, 1.0, a)
    bc = np.dstack([rgb, base[..., 3]])
    save(bc, 'BaseColor_Cutout', False)
    save(np.dstack([nrm * 0.5 + 0.5, np.ones((H, W), np.float32)]), 'Normal', True)
    ms = np.zeros((H, W, 4), np.float32)
    ms[..., 3] = 0.42
    save(ms, 'MetallicSmoothness', True)
    oc = np.ones((H, W, 4), np.float32)
    save(oc, 'Occlusion', True)
    return out


def card(name, base, direction, side_hint, length, width, col, cols, finish='Card', droop=0.0):
    """Leaf card: v=0 at the attachment, v=1 at the tip; u spans atlas column `col`."""
    base = Vector(base)
    d = Vector(direction).normalized()
    s = d.cross(Vector(side_hint))
    if s.length < 1e-4:
        s = d.cross(Vector((0, 0, 1)))
    if s.length < 1e-4:
        s = Vector((1, 0, 0))
    s.normalize()
    tip = base + d * length + Vector((0, 0, -droop * length))
    bm = bmesh.new()
    v = [bm.verts.new(base - s * width * 0.15), bm.verts.new(base + s * width * 0.15),
         bm.verts.new(tip + s * width / 2), bm.verts.new(tip - s * width / 2)]
    f = bm.faces.new(v)
    uvl = bm.loops.layers.uv.new('cardUV')
    u0, u1 = col / cols, (col + 1) / cols
    uvs = [(u0 + (u1 - u0) * 0.35, 0.0), (u0 + (u1 - u0) * 0.65, 0.0), (u1, 1.0), (u0, 1.0)]
    for lp, uv in zip(f.loops, uvs):
        lp[uvl].uv = uv
    return G._finalize(name, bm, finish, 'x')


def apply_card_uvs(obj, card_slot_names):
    """Copy cardUV into UV0 on card faces, then drop the helper layer."""
    me = obj.data
    if 'cardUV' not in me.uv_layers:
        return
    src = me.uv_layers['cardUV'].data
    dst = me.uv_layers['UV0'].data
    names = [s.material.name if s.material else '' for s in obj.material_slots]
    for p in me.polygons:
        if names[p.material_index] in card_slot_names:
            for li in p.loop_indices:
                dst[li].uv = src[li].uv
    me.uv_layers.remove(me.uv_layers['cardUV'])
    me.uv_layers.active = me.uv_layers['UV0']
    me.uv_layers['UV0'].active_render = True


def cutout_material(mat, maps):
    """Rewire a game material to the leaf atlas with alpha clip (preview of URP cutout at .46)."""
    import bpy
    nt = mat.node_tree
    nt.nodes.clear()
    bs = nt.nodes.new('ShaderNodeBsdfPrincipled')
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    tx = nt.nodes.new('ShaderNodeTexImage')
    tx.image = bpy.data.images.load(maps['BaseColor_Cutout'], check_existing=True)
    nm = nt.nodes.new('ShaderNodeTexImage')
    nm.image = bpy.data.images.load(maps['Normal'], check_existing=True)
    nm.image.colorspace_settings.name = 'Non-Color'
    nmap = nt.nodes.new('ShaderNodeNormalMap')
    gt = nt.nodes.new('ShaderNodeMath')
    gt.operation = 'GREATER_THAN'
    gt.inputs[1].default_value = 0.46
    nt.links.new(tx.outputs['Color'], bs.inputs['Base Color'])
    nt.links.new(tx.outputs['Alpha'], gt.inputs[0])
    nt.links.new(gt.outputs[0], bs.inputs['Alpha'])
    nt.links.new(nm.outputs['Color'], nmap.inputs['Color'])
    nt.links.new(nmap.outputs[0], bs.inputs['Normal'])
    bs.inputs['Roughness'].default_value = 0.58
    nt.links.new(bs.outputs[0], out.inputs['Surface'])
    try:
        mat.surface_render_method = 'DITHERED'
    except Exception:
        pass
