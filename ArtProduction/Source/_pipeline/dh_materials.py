# Debt Hunt procedural surface library (source "high" finishes, baked to atlas maps).
# Every finish exposes reroutes R_BASE / R_ROUGH / R_METAL (and R_EMIT) for channel baking.
import bpy, math


def srgb(h):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((x + 0.055) / 1.055) ** 2.4 if x > 0.04045 else x / 12.92 for x in c) + (1,)


class NB:
    def __init__(s, mat):
        mat.use_nodes = True
        s.nt = mat.node_tree
        s.nt.nodes.clear()
        s.N = s.nt.nodes
        s.L = s.nt.links

    def n(s, t, **kw):
        x = s.N.new(t)
        for k, v in kw.items():
            setattr(x, k, v)
        return x

    def put(s, sock, v):
        if isinstance(v, (int, float, tuple)):
            sock.default_value = v
        else:
            s.L.new(v, sock)

    def i(s, node, key, v):
        s.put(node.inputs[key], v)

    def m(s, op, a, b=0.0, clamp=False):
        x = s.n('ShaderNodeMath', operation=op, use_clamp=clamp)
        s.i(x, 0, a)
        s.i(x, 1, b)
        return x.outputs[0]

    def mr(s, v, a, b, c=0.0, d=1.0):
        x = s.n('ShaderNodeMapRange')
        s.i(x, 0, v)
        x.inputs[1].default_value = a
        x.inputs[2].default_value = b
        x.inputs[3].default_value = c
        x.inputs[4].default_value = d
        return x.outputs[0]

    def mix(s, f, a, b):
        x = s.n('ShaderNodeMix', data_type='RGBA')
        s.i(x, 0, f)
        ins = [k for k in x.inputs if k.type == 'RGBA' and k.enabled]
        s.put(ins[0], a)
        s.put(ins[1], b)
        return [o for o in x.outputs if o.type == 'RGBA' and o.enabled][0]

    def vm(s, op, a, b):
        x = s.n('ShaderNodeVectorMath', operation=op)
        s.i(x, 0, a)
        s.i(x, 1, b)
        if op in ('LENGTH', 'DOT_PRODUCT', 'DISTANCE'):
            return x.outputs['Value']
        return x.outputs[0]

    def noise(s, v, scale, detail=3.0, rough=0.55, dist=0.0):
        x = s.n('ShaderNodeTexNoise')
        s.i(x, 'Vector', v)
        x.inputs['Scale'].default_value = scale
        x.inputs['Detail'].default_value = detail
        x.inputs['Roughness'].default_value = rough
        x.inputs['Distortion'].default_value = dist
        return x.outputs['Fac']

    def attr(s, name):
        return s.n('ShaderNodeAttribute', attribute_name=name)

    def ao(s, dist, inside=False):
        x = s.n('ShaderNodeAmbientOcclusion', inside=inside, samples=12)
        x.inputs['Distance'].default_value = dist
        return x.outputs['AO']

    def objnormal(s):
        g = s.n('ShaderNodeNewGeometry')
        t = s.n('ShaderNodeVectorTransform', vector_type='NORMAL', convert_from='WORLD', convert_to='OBJECT')
        s.L.new(g.outputs['Normal'], t.inputs[0])
        return t.outputs[0]

    def objpos(s):
        return s.n('ShaderNodeTexCoord').outputs['Object']

    def sep(s, v):
        x = s.n('ShaderNodeSeparateXYZ')
        s.put(x.inputs[0], v)
        return x.outputs


def finish_out(b, base, rough, metal, height, bump_strength, dist=0.002, emit=None):
    bs = b.n('ShaderNodeBsdfPrincipled')
    out = b.n('ShaderNodeOutputMaterial')
    chans = [('R_BASE', base), ('R_ROUGH', rough), ('R_METAL', metal)]
    if emit is not None:
        chans.append(('R_EMIT', emit))
    for nm, v in chans:
        r = b.n('NodeReroute')
        r.name = nm
        r.label = nm
        if isinstance(v, (int, float)):
            v = b.m('ADD', v, 0.0)
        elif isinstance(v, tuple):
            rgb = b.n('ShaderNodeRGB')
            rgb.outputs[0].default_value = v
            v = rgb.outputs[0]
        b.L.new(v, r.inputs[0])
    b.i(bs, 'Base Color', base)
    b.i(bs, 'Roughness', rough)
    b.i(bs, 'Metallic', metal)
    if emit is not None:
        b.i(bs, 'Emission Color', emit)
        bs.inputs['Emission Strength'].default_value = 4.0
    bp = b.n('ShaderNodeBump')
    bp.inputs['Strength'].default_value = bump_strength
    bp.inputs['Distance'].default_value = dist
    b.i(bp, 'Height', height)
    b.L.new(bp.outputs['Normal'], bs.inputs['Normal'])
    b.L.new(bs.outputs[0], out.inputs['Surface'])


def _mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


def wood(name, light, dark, weather, ring_scale=9.0, rough=(0.62, 0.82), weather_amt=0.55, moss=0.0, edge=True):
    """Timber: fibres along attribute lpos.x, rings in lpos.yz, weathered tops, worn edges, damp foot."""
    mat = _mat(name)
    b = NB(mat)
    lp = b.attr('lpos').outputs['Vector']
    seed = b.attr('seed').outputs['Fac']
    fib = b.noise(b.vm('MULTIPLY', lp, (1.2, 55.0, 55.0)), 1.0, 6.0, 0.65)
    # growth rings: cylinders around the grain axis (lpos.x), gently distorted, sharpened latewood
    rad = b.vm('LENGTH', b.vm('MULTIPLY', lp, (0.0, 1.0, 1.0)), (0, 0, 0))
    warp = b.noise(b.vm('MULTIPLY', lp, (0.25, 1.6, 1.6)), 1.0, 4.0, 0.55)
    rad = b.m('ADD', rad, b.m('MULTIPLY', warp, 0.16))
    ring = b.m('SINE', b.m('MULTIPLY', rad, ring_scale * 2.0 * math.pi * 1.8))
    rings = b.m('POWER', b.mr(ring, -1.0, 1.0, 0.0, 1.0), 3.0)
    macro = b.noise(b.vm('MULTIPLY', lp, (0.4, 3.0, 3.0)), 1.0, 2.0, 0.5)
    t = b.m('ADD', b.m('MULTIPLY', rings, 0.3), b.m('MULTIPLY', fib, 0.6))
    t = b.m('ADD', t, b.m('MULTIPLY', b.m('SUBTRACT', macro, 0.5), 0.5))
    t = b.m('ADD', t, b.m('MULTIPLY', b.m('SUBTRACT', seed, 0.5), 0.35))
    rp = b.n('ShaderNodeValToRGB')
    b.i(rp, 0, t)
    e = rp.color_ramp.elements
    e[0].position = 0.25
    e[0].color = srgb(dark)
    e[1].position = 0.8
    e[1].color = srgb(light)
    col = rp.outputs[0]
    on = b.sep(b.objnormal())
    wmask = b.m('MULTIPLY', b.mr(on[2], -0.2, 0.9, 0.35, 1.0), b.mr(b.noise(lp, 4.0, 4.0, 0.6), 0.35, 0.7, 0.2, 1.0))
    col = b.mix(b.m('MULTIPLY', wmask, weather_amt), col, srgb(weather))
    cav = b.ao(0.05)
    edge = b.m('SUBTRACT', 1.0, b.ao(0.012, inside=True))
    edgem = b.m('MULTIPLY', b.mr(edge, 0.15, 0.5), b.mr(b.noise(lp, 18.0, 3.0, 0.7), 0.45, 0.65))
    col = b.mix(b.m('MULTIPLY', edgem, 0.35), col, srgb(light))
    col = b.mix(b.mr(cav, 0.4, 1.0, 0.45, 0.0), col, srgb('#1d1714'))
    op = b.sep(b.objpos())
    damp = b.m('MULTIPLY', b.mr(op[2], 0.0, 0.45, 1.0, 0.0), b.mr(b.noise(lp, 6.0, 4.0, 0.6), 0.3, 0.7, 0.4, 1.0))
    col = b.mix(b.m('MULTIPLY', damp, 0.6), col, srgb('#2a2622'))
    r = b.m('ADD', rough[0], b.m('MULTIPLY', fib, rough[1] - rough[0]))
    r = b.m('SUBTRACT', r, b.m('MULTIPLY', damp, 0.25))
    r = b.m('SUBTRACT', r, b.m('MULTIPLY', edgem, 0.12))
    adz = b.n('ShaderNodeTexWave', wave_type='BANDS', bands_direction='X')
    b.i(adz, 'Vector', lp)
    adz.inputs['Scale'].default_value = 3.0
    adz.inputs['Distortion'].default_value = 8.0
    vor = b.n('ShaderNodeTexVoronoi')
    b.i(vor, 'Vector', lp)
    vor.inputs['Scale'].default_value = 14.0
    dent = b.mr(vor.outputs['Distance'], 0.0, 0.12, -1.0, 0.0)
    h = b.m('ADD', b.m('MULTIPLY', fib, 0.8), b.m('MULTIPLY', rings, 0.25))
    h = b.m('ADD', h, b.m('MULTIPLY', adz.outputs['Fac'], 0.18))
    h = b.m('ADD', h, b.m('MULTIPLY', dent, 0.3))
    if moss > 0:
        mn = b.noise(lp, 3.0, 6.0, 0.62)
        mm = b.mr(b.m('ADD', mn, b.m('MULTIPLY', b.noise(lp, 25.0, 3.0, 0.7), 0.25)), 0.64 - 0.14 * moss, 0.78 - 0.14 * moss)
        mcol = b.mix(b.noise(lp, 40.0, 2.0, 0.5), srgb('#3b4a22'), srgb('#6f7a3a'))
        col = b.mix(mm, col, mcol)
        r = b.m('ADD', r, b.m('MULTIPLY', b.m('SUBTRACT', 0.9, r), mm))
        h = b.m('ADD', h, b.m('MULTIPLY', mm, b.m('MULTIPLY', b.noise(lp, 60.0, 3.0, 0.7), 1.5)))
    finish_out(b, col, r, 0.0, h, 0.35)
    return mat


def stone(name, base='#6d6f6a', joint='#b9b2a2', soot=0.0, rough=(0.7, 0.92), soot_z=(0.0, 1.0)):
    """Granite / precast concrete: mottled aggregate, pits, hairline cracks, damp foot, optional soot."""
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    lp = b.attr('lpos').outputs['Vector']
    n1 = b.noise(lp, 3.0, 6.0, 0.6)
    n2 = b.noise(lp, 45.0, 4.0, 0.7)
    vor = b.n('ShaderNodeTexVoronoi')
    b.i(vor, 'Vector', lp)
    vor.inputs['Scale'].default_value = 60.0
    pits = b.mr(vor.outputs['Distance'], 0.0, 0.08, 1.0, 0.0)
    crk = b.n('ShaderNodeTexVoronoi', feature='DISTANCE_TO_EDGE')
    b.i(crk, 'Vector', lp)
    crk.inputs['Scale'].default_value = 1.6
    crack = b.m('MULTIPLY', b.mr(crk.outputs['Distance'], 0.0, 0.006, 1.0, 0.0), b.mr(b.noise(lp, 2.0, 2.0, 0.5), 0.5, 0.6))
    rp = b.n('ShaderNodeValToRGB')
    b.i(rp, 0, b.m('ADD', b.m('MULTIPLY', n1, 0.6), b.m('MULTIPLY', n2, 0.4)))
    e = rp.color_ramp.elements
    e[0].position = 0.3
    e[0].color = srgb('#4d504c')
    e[1].position = 0.75
    e[1].color = srgb(base)
    col = rp.outputs[0]
    col = b.mix(b.m('MULTIPLY', pits, 0.5), col, srgb('#2e302d'))
    col = b.mix(crack, col, srgb('#262622'))
    op = b.sep(b.objpos())
    damp = b.m('MULTIPLY', b.mr(op[2], 0.0, 0.5, 1.0, 0.0), b.mr(b.noise(lp, 5.0, 4.0, 0.6), 0.3, 0.7, 0.5, 1.0))
    col = b.mix(b.m('MULTIPLY', damp, 0.5), col, srgb('#33352f'))
    streak = b.m('MULTIPLY', b.mr(b.noise(b.vm('MULTIPLY', lp, (18.0, 18.0, 0.8)), 1.0, 3.0, 0.6), 0.55, 0.75), 0.35)
    col = b.mix(streak, col, srgb('#3e403a'))
    if soot > 0:
        sm = b.m('MULTIPLY', b.mr(op[2], soot_z[0], soot_z[1], 0.0, 1.0), soot)
        col = b.mix(b.m('MULTIPLY', sm, b.mr(n1, 0.3, 0.7, 0.6, 1.0)), col, srgb('#141312'))
    r = b.m('ADD', rough[0], b.m('MULTIPLY', n2, rough[1] - rough[0]))
    r = b.m('SUBTRACT', r, b.m('MULTIPLY', damp, 0.3))
    h = b.m('ADD', b.m('MULTIPLY', n2, 0.4), b.m('MULTIPLY', pits, -0.5))
    h = b.m('ADD', h, b.m('MULTIPLY', crack, -1.0))
    h = b.m('ADD', h, b.m('MULTIPLY', n1, 0.3))
    finish_out(b, col, r, 0.0, h, 0.4, 0.003)
    return mat


def iron(name, base_a='#4a5254', base_b='#636c6e', rust_amt=1.0):
    """Wrought/forged iron: metallic, oxide gathering in cavities, rubbed bright edges."""
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 22.0, 5.0, 0.6)
    n2 = b.noise(p, 6.0, 4.0, 0.55)
    cav = b.ao(0.03)
    edge = b.m('SUBTRACT', 1.0, b.ao(0.006, inside=True))
    rust = b.m('ADD', b.mr(cav, 1.0, 0.3), b.mr(n2, 0.45, 0.75))
    rust = b.m('MULTIPLY', rust, 0.75 * rust_amt, True)
    rust = b.mr(rust, 0.35, 0.7)
    base = b.mix(b.m('MULTIPLY', n1, 0.4), srgb(base_a), srgb(base_b))
    base = b.mix(rust, base, srgb('#824D36'))
    base = b.mix(b.mr(edge, 0.2, 0.6, 0.0, 0.6), base, srgb('#7d8486'))
    metal = b.mr(rust, 0.2, 0.8, 0.9, 0.0)
    rough = b.m('ADD', b.mr(rust, 0.0, 1.0, 0.42, 0.82), b.m('MULTIPLY', n1, 0.1))
    rough = b.m('SUBTRACT', rough, b.m('MULTIPLY', edge, 0.2))
    h = b.m('ADD', b.m('MULTIPLY', n1, 0.5), b.m('MULTIPLY', rust, 0.6))
    finish_out(b, base, rough, metal, h, 0.4, 0.001)
    return mat


def paint(name, color, chip_to='#4f585a', chip_amt=1.0, rough=(0.45, 0.62), dirt='#2a2620'):
    """Enamel / primer over steel: metallic 0 paint, chipped edges reveal metal, dirt in seams."""
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 14.0, 5.0, 0.6)
    n2 = b.noise(p, 40.0, 3.0, 0.7)
    cav = b.ao(0.04)
    edge = b.m('SUBTRACT', 1.0, b.ao(0.006, inside=True))
    chip = b.m('MULTIPLY', b.mr(edge, 0.1, 0.45), b.mr(n2, 0.45, 0.62))
    chip = b.mr(b.m('MULTIPLY', chip, chip_amt), 0.35, 0.5)
    base = b.mix(b.m('MULTIPLY', n1, 0.25), srgb(color), srgb('#9aa29a'))
    base = b.mix(b.mr(cav, 0.5, 1.0, 0.6, 0.0), base, srgb(dirt))
    rustm = b.m('MULTIPLY', b.mr(cav, 0.8, 0.2), b.mr(b.noise(p, 5.0, 4.0, 0.6), 0.5, 0.75), True)
    base = b.mix(b.m('MULTIPLY', rustm, 0.8), base, srgb('#824D36'))
    base = b.mix(chip, base, srgb(chip_to))
    metal = b.m('MULTIPLY', chip, 0.9)
    r = b.m('ADD', rough[0], b.m('MULTIPLY', n1, rough[1] - rough[0]))
    r = b.m('ADD', r, b.m('MULTIPLY', rustm, 0.25))
    r = b.m('SUBTRACT', r, b.m('MULTIPLY', chip, 0.1))
    h = b.m('ADD', b.m('MULTIPLY', n1, 0.15), b.m('MULTIPLY', chip, -0.6))
    finish_out(b, base, r, metal, h, 0.3, 0.001)
    return mat


def brass(name):
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 30.0, 4.0, 0.6)
    cav = b.ao(0.02)
    edge = b.m('SUBTRACT', 1.0, b.ao(0.005, inside=True))
    tarn = b.mr(cav, 0.9, 0.3)
    base = b.mix(tarn, srgb('#b08d57'), srgb('#4a3f26'))
    base = b.mix(b.mr(edge, 0.2, 0.6, 0.0, 0.7), base, srgb('#d9b67a'))
    metal = b.mr(tarn, 0.3, 1.0, 1.0, 0.6)
    r = b.m('ADD', b.mr(tarn, 0.0, 1.0, 0.28, 0.6), b.m('MULTIPLY', n1, 0.08))
    finish_out(b, base, r, metal, n1, 0.15, 0.001)
    return mat


def rubber(name, color='#1b1c1c'):
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 60.0, 3.0, 0.6)
    cav = b.ao(0.03)
    base = b.mix(b.mr(cav, 0.6, 1.0, 0.5, 0.0), srgb(color), srgb('#3a3630'))
    r = b.m('ADD', 0.78, b.m('MULTIPLY', n1, 0.12))
    finish_out(b, base, r, 0.0, n1, 0.2, 0.0007)
    return mat


def glass(name, tint='#1a2224', emit_hex=None):
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 50.0, 2.0, 0.5)
    emit = srgb(emit_hex) if emit_hex else None
    finish_out(b, srgb(tint), b.m('ADD', 0.14, b.m('MULTIPLY', n1, 0.12)), 0.0, n1, 0.05, 0.0005, emit=emit)
    return mat


def cloth(name, color, weave=220.0, rough=(0.7, 0.92), dirt='#3a3328', wear=0.5):
    """Canvas / linen / bookcloth: woven micro-normal, broad soft highlights, rubbed edges and grime."""
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    lp = b.attr('lpos').outputs['Vector']
    w1 = b.n('ShaderNodeTexWave', wave_type='BANDS', bands_direction='X')
    b.i(w1, 'Vector', lp)
    w1.inputs['Scale'].default_value = weave / 20.0
    w2 = b.n('ShaderNodeTexWave', wave_type='BANDS', bands_direction='Y')
    b.i(w2, 'Vector', lp)
    w2.inputs['Scale'].default_value = weave / 20.0
    weavev = b.m('MULTIPLY', w1.outputs['Fac'], w2.outputs['Fac'])
    n1 = b.noise(p, 8.0, 5.0, 0.6)
    cav = b.ao(0.03)
    edge = b.m('SUBTRACT', 1.0, b.ao(0.004, inside=True))
    base = b.mix(b.m('MULTIPLY', n1, 0.35), srgb(color), srgb('#8f8a78'))
    base = b.mix(b.mr(cav, 0.5, 1.0, 0.6, 0.0), base, srgb(dirt))
    base = b.mix(b.m('MULTIPLY', b.mr(edge, 0.1, 0.5), wear), base, srgb('#b7ae95'))
    r = b.m('ADD', rough[0], b.m('MULTIPLY', n1, rough[1] - rough[0]))
    r = b.m('SUBTRACT', r, b.m('MULTIPLY', b.mr(edge, 0.1, 0.5), 0.15 * wear))
    h = b.m('ADD', b.m('MULTIPLY', weavev, 0.6), b.m('MULTIPLY', n1, 0.3))
    finish_out(b, base, r, 0.0, h, 0.3, 0.0008)
    return mat


def paper(name, color='#d6ccb0', stripes=600.0):
    """Page block: layered page edges (bands along object Z), thumb stains, foxing."""
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    sep = b.sep(p)
    bands = b.m('SINE', b.m('MULTIPLY', sep[2], stripes))
    bands = b.mr(bands, -1.0, 1.0, 0.0, 1.0)
    n1 = b.noise(p, 30.0, 4.0, 0.6)
    st = b.mr(b.noise(p, 12.0, 3.0, 0.5), 0.58, 0.7)
    base = b.mix(b.m('MULTIPLY', bands, 0.25), srgb(color), srgb('#a89c80'))
    base = b.mix(b.m('MULTIPLY', st, 0.6), base, srgb('#8a6e48'))
    r = b.m('ADD', 0.78, b.m('MULTIPLY', n1, 0.12))
    h = b.m('ADD', b.m('MULTIPLY', bands, 0.8), b.m('MULTIPLY', n1, 0.2))
    finish_out(b, base, r, 0.0, h, 0.25, 0.0005)
    return mat


def emissive(name, color='#FF8C2A', strength=1.0):
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 40.0, 2.0, 0.5)
    finish_out(b, srgb(color), 0.5, 0.0, n1, 0.0, 0.001, emit=srgb(color))
    return mat


def leafmat(name, color, color2=None, rough=(0.35, 0.65), back='#3b4a22', spec_edge='#9aa04a'):
    """Waxy leaf: vein pattern along local lpos.x, cooler recesses, rainy pale edges."""
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    lp = b.attr('lpos').outputs['Vector']
    seed = b.attr('seed').outputs['Fac']
    n1 = b.noise(p, 25.0, 4.0, 0.6)
    n2 = b.noise(p, 3.0, 3.0, 0.5)
    col = b.mix(b.m('ADD', b.m('MULTIPLY', seed, 0.6), b.m('MULTIPLY', n2, 0.4)), srgb(color), srgb(color2 or back))
    cav = b.ao(0.05)
    col = b.mix(b.mr(cav, 0.4, 1.0, 0.5, 0.0), col, srgb('#1a2410'))
    edge = b.m('SUBTRACT', 1.0, b.ao(0.004, inside=True))
    col = b.mix(b.m('MULTIPLY', b.mr(edge, 0.2, 0.6), 0.3), col, srgb(spec_edge))
    r = b.m('ADD', rough[0], b.m('MULTIPLY', n1, rough[1] - rough[0]))
    h = b.m('MULTIPLY', n1, 0.5)
    finish_out(b, col, r, 0.0, h, 0.25, 0.0006)
    return mat


def berrymat(name, color='#9a1a1a', bloom='#b8a0a8'):
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 60.0, 3.0, 0.6)
    n2 = b.noise(p, 9.0, 3.0, 0.5)
    col = b.mix(b.m('MULTIPLY', n2, 0.5), srgb(color), srgb('#5a0c10'))
    col = b.mix(b.m('MULTIPLY', b.mr(n1, 0.55, 0.8), 0.35), col, srgb(bloom))
    r = b.m('ADD', 0.28, b.m('MULTIPLY', n1, 0.35))
    finish_out(b, col, r, 0.0, n1, 0.08, 0.0004)
    return mat


def fungus(name, cap, cap2, pores=None, rough=(0.45, 0.8), emit=None):
    mat = _mat(name)
    b = NB(mat)
    p = b.objpos()
    n1 = b.noise(p, 18.0, 5.0, 0.6)
    n2 = b.noise(p, 4.0, 3.0, 0.5)
    col = b.mix(b.m('ADD', b.m('MULTIPLY', n2, 0.7), b.m('MULTIPLY', n1, 0.3)), srgb(cap), srgb(cap2))
    cav = b.ao(0.02)
    col = b.mix(b.mr(cav, 0.5, 1.0, 0.45, 0.0), col, srgb('#2a2016'))
    r = b.m('ADD', rough[0], b.m('MULTIPLY', n1, rough[1] - rough[0]))
    e = srgb(emit) if emit else None
    finish_out(b, col, r, 0.0, b.m('ADD', b.m('MULTIPLY', n1, 0.6), b.m('MULTIPLY', n2, 0.3)), 0.25, 0.001, emit=e)
    return mat


def fur(name, tip='#1c1a18', under='#3a2a20', rough=(0.55, 0.8), wet=0.0):
    """Dark guard hair: strand streaks along local Z (lpos.x when tagged 'z'), lighter undercoat in crevices."""
    mat = _mat(name)
    b = NB(mat)
    lp = b.attr('lpos').outputs['Vector']
    strands = b.noise(b.vm('MULTIPLY', lp, (6.0, 90.0, 90.0)), 1.0, 4.0, 0.7)
    clump = b.noise(b.vm('MULTIPLY', lp, (2.0, 14.0, 14.0)), 1.0, 3.0, 0.6)
    cav = b.ao(0.04)
    col = b.mix(b.mr(cav, 0.5, 1.0, 0.7, 0.0), srgb(tip), srgb(under))
    col = b.mix(b.m('MULTIPLY', strands, 0.35), col, srgb('#4a4038'))
    r = b.m('ADD', rough[0], b.m('MULTIPLY', strands, rough[1] - rough[0]))
    if wet:
        r = b.m('SUBTRACT', r, wet)
    h = b.m('ADD', b.m('MULTIPLY', strands, 1.0), b.m('MULTIPLY', clump, 0.6))
    finish_out(b, col, r, 0.0, h, 0.6, 0.003)
    return mat
