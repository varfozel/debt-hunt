"""The sheet of bits: sixteen stuffs that the own shapes of the bench share, and the sheets of the library models made smaller and cleaned.   python sheet.py OUT"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, HERE + "/../../spots/parts"]
S = 256; NAMES = ["brass", "copper", "steel", "iron", "tin", "tin_in", "handle", "raw", "rubber", "braid", "leather", "felt", "solder", "paper", "glass", "black"]
WIDE = dict(brass=.12, copper=.12, steel=.12, iron=.20, tin=.17, tin_in=.17, handle=.14, raw=.30, rubber=.20, braid=.12, leather=.14, felt=.26, solder=.05, paper=.10, glass=.08, black=.10)
CELLS = {n: (i % 4 * S, i // 4 * S, S, S, WIDE[n], WIDE[n]) for i, n in enumerate(NAMES)}
if __name__ == "__main__":
    from coat import *
    OUT = sys.argv[1]; os.makedirs(OUT, exist_ok=True); T = Sheet(1024, 1024, CELLS, (.1, .1, .1)); w = h = S; N = lambda nu, s, o=4, g=.5, nv=None: clouds(w, h, nu, nv or nu, s, o, g); q, p = np.mgrid[0:h, 0:w].astype(np.float32) / S; one = np.ones((h, w), np.float32)
    def scratches(seed, n, long=.3, thin=.9):
        g = np.random.default_rng(seed); a = np.zeros((h, w), np.float32)
        for _ in range(n): x0, y0, t, L = g.uniform(0, 1), g.uniform(0, 1), g.uniform(0, 3.14), g.uniform(.05, long); u = (p - x0) * np.cos(t) + (q - y0) * np.sin(t); v = (q - y0) * np.cos(t) - (p - x0) * np.sin(t); a = np.maximum(a, np.exp(-(v * S / thin) ** 2) * smooth(L, L * .6, np.abs(u)) * g.uniform(.3, 1))
        return a
    def metal(name, tone, seed, dirt, dark=V(.10, .085, .065), ro=.36, rust=0.):
        k = smooth(.15, 1.0, N(7, seed, 5, .6)) * dirt; s = scratches(seed, 40); c = np.broadcast_to(V(*tone), (h, w, 3)) * (1 + .06 * N(60, seed + 1, 2) + .10 * N(4, seed + 2))[..., None]; c = mix(c, dark, k[..., None] * .8); c = c * (1 + .22 * s)[..., None]; z = -.00005 * s; r = np.clip(ro + .30 * k + .05 * N(30, seed + 3, 2) - .06 * s, .12, 1); m = 1 - .55 * k
        if rust: cr, hr, rr = rusty(w, h, seed, 1.0); f = smooth(.75, 1.15, N(9, seed + 5, 5, .62) + rust); c = mix(c, cr, f[..., None]); z = z + hr * f * .5; r = mix(r, .92, f); m = m * (1 - f)
        T.lay(name, np.clip(c, 0, 1), z, r, 1 - .25 * k, m)
    metal("brass", (.62, .49, .27), 3, .45, V(.17, .12, .06)); metal("copper", (.58, .35, .24), 5, .45, V(.16, .085, .05)); metal("steel", (.56, .55, .53), 7, .55, rust=.05); metal("iron", (.20, .195, .185), 9, .5, ro=.52, rust=.12)
    # the tin: an old biscuit tin, dark green, the paint gone in places; inside bare and stained
    cr, hr, rr = rusty(w, h, 21, .95); f = smooth(.55, 1.0, N(7, 22, 5, .65) + .75 * smooth(.10, 0, np.minimum(np.minimum(q, 1 - q), np.minimum(p, 1 - p)))); s = scratches(23, 60, .25); c = V(.17, .255, .20) * (1 + .06 * N(60, 24, 2) + .10 * N(5, 25))[..., None]; b = smooth(.012, .006, np.abs(np.abs(q - .5) - .30)); c = mix(c, V(.66, .56, .34), (b * .8)[..., None]); c = mix(c, V(.50, .49, .46), (s * .7)[..., None]); T.lay("tin", np.clip(mix(c, cr, f[..., None]), 0, 1), hr * f - .00006 * s, mix(.42 + .1 * N(8, 26), .92, f), 1, .7 * s * (1 - f))
    cr, hr, rr = rusty(w, h, 31, .85); f = smooth(.35, .95, N(6, 32, 5, .62)); T.lay("tin_in", np.clip(mix(V(.38, .37, .34) * (1 + .07 * N(50, 33, 2))[..., None], cr, f[..., None] * .85), 0, 1), hr * f, mix(.45, .92, f), .72, .7 * (1 - f))
    def photo(name, src, size, tint, ro, k=1., high=.0004, turned=False, gray=0., m=0.):
        """size: meters that the picture of 2048 shows"""
        a = CELLS[name][4] / size * 2048 / S; get = lambda kind, mode: part(cc(src, kind, mode), w, h, a, a, 300, 500); c = get("Color", "RGB"); z = get("Displacement", "L")[..., 0]
        if turned: c, z = c.swapaxes(0, 1), z.T
        l = lum(c)[..., None]; c = mix(c, l * np.ones(3), gray) * V(*tint); d = smooth(.5, 1.2, N(5, len(src) + 40, 5, .6)); T.lay(name, np.clip(c * (1 - .35 * d)[..., None], 0, 1), (z - z.mean()) * high * 2, np.clip(ro + .1 * d, 0, 1), k, m)
    photo("handle", "Wood026", 1.2, (.55, .42, .34), .48, high=.0002, turned=True); photo("raw", "Wood049", 1.2, (.95, .84, .70), .85, turned=True); photo("leather", "Leather026", .5, (.60, .40, .26), .62, gray=.9); photo("felt", "Fabric030", .5, (.30, .52, .36), .97, gray=1.); photo("paper", "Paper004", .5, (.95, .88, .72), .9, gray=.75)
    k = smooth(.2, 1., N(5, 61, 5, .6)); c = V(.055, .052, .048) * (1 + .15 * N(50, 62, 2))[..., None]; T.lay("rubber", np.clip(mix(c, V(.20, .165, .12), (k * .55)[..., None]), 0, 1), .0002 * N(60, 63, 3), .62 + .25 * k)
    a = np.sin((p + q) * 2 * np.pi * 24) * np.sin((p - q) * 2 * np.pi * 24); c = np.where((np.sin((p + q) * 2 * np.pi * 6) > .7)[..., None], V(.42, .10, .06), V(.115, .10, .085)) * (1 + .25 * a + .1 * N(30, 71, 2))[..., None]; T.lay("braid", np.clip(c, 0, 1), .0003 * a, .9, .8 + .2 * a)
    a = np.abs(np.sin(q * np.pi * 26)); T.lay("solder", np.clip(V(.62, .62, .61) * (.35 + .65 * a)[..., None] * (1 + .06 * N(40, 81, 2))[..., None], 0, 1), .0005 * a, .36, .3 + .7 * a, .9)
    k = smooth(.55, .95, q + .08 * N(9, 91)); T.lay("glass", np.clip(mix(V(.085, .095, .09), V(.52, .53, .52), (k * .8)[..., None]), 0, 1), None, .10 + .06 * N(8, 92).clip(0, 1), 1, k * .8); T.lay("black", np.clip(V(.045, .042, .04) * (1 + .12 * N(40, 95, 2))[..., None], 0, 1), .0001 * N(50, 96, 2), .42 + .08 * N(6, 97))
    T.save(OUT, "DH_BENCH_BITS"); os.replace(f"{OUT}/sheet.jpg", f"{OUT}/bits.jpg")
    # ---- library models: their own pictures, 1024
    def model(id, name, size=1024, tint=1., clean=()):
        f = f"{LIB}/polyhaven/models/{name}/textures/{name}_"; d, a, n = (np.asarray(Image.open(f"{f}{k}_2k.jpg").convert("RGB").resize((size, size), Image.LANCZOS), np.float32) / 255 for k in ("diff", "arm", "nor_gl"))
        for at, frm in clean:                                                                           # boxes in parts of the sheet: a clean place laid over letters, its edge soft
            x0, y0, x1, y1 = (int(v * size) for v in at); W_, H_ = x1 - x0, y1 - y0; X, Y = (int(v * size) for v in frm); yy, xx = np.mgrid[0:H_, 0:W_]; e = np.minimum(np.minimum(xx, W_ - 1 - xx), np.minimum(yy, H_ - 1 - yy)); k = smooth(0, 5, e + 1.5 * clouds(W_, H_, 12, 12, 5))[..., None]
            for img in (d, a, n): img[y0:y1, x0:x1] = mix(img[y0:y1, x0:x1], img[Y:Y + H_, X:X + W_].copy(), k)
        byte = lambda x: (np.clip(x, 0, 1) * 255 + .5).astype(np.uint8); d = d * tint; n = n * 2 - 1; n = n / np.linalg.norm(n, axis=-1, keepdims=True) * .5 + .5; pack = np.dstack([np.repeat(a[..., 2:3], 3, -1), 1 - a[..., 1:2]])
        for kind, x in (("BaseColor", d), ("Normal", n), ("MetallicSmoothness", pack), ("Occlusion", np.repeat(a[..., :1], 3, -1))): Image.fromarray(byte(x)).save(f"{OUT}/{id}_{kind}.png")
        print(id, "from", name)
    import json; CLEAN = json.load(open(HERE + "/clean.json")) if os.path.exists(HERE + "/clean.json") else {}
    for id, name, size, tint in (("DH_BENCH_PRESS", "drill_press_01", 2048, V(.92, .88, .84)), ("DH_BENCH_TESTER", "vintage_spacecraft_instrument", 1024, V(.88, .86, .82)), ("DH_BENCH_CASE", "vintage_wooden_drawer_01", 1024, V(.74, .66, .60)), ("DH_BENCH_WATCH", "pocket_watch", 512, V(.95, .93, .90)), ("DH_BENCH_HAMMER", "cross_pein_hammer", 512, V(.85, .82, .80)), ("DH_BENCH_DRIVER", "screwdrivers_02", 512, V(.85, .82, .80))): model(id, name, size, tint, CLEAN.get(id, ()))
    # ---- what lies flat: claws and the puddle, with their own see-through picture
    im = np.asarray(Image.open((DH_WORK + "/work/cabin/tex/claws4.png")).convert("RGBA"), np.float32) / 255; Image.fromarray((im * 255).astype(np.uint8)).save(f"{OUT}/DH_CLAW_MARKS_BaseColor.png"); Image.open((DH_WORK + "/work/cabin/tex/claws4_n.png")).convert("RGB").save(f"{OUT}/DH_CLAW_MARKS_Normal.png"); z = np.zeros((64, 64, 4), np.uint8); z[..., 3] = 38; Image.fromarray(z).save(f"{OUT}/DH_CLAW_MARKS_MetallicSmoothness.png")
    n = 512; C = lambda nu, s, o=5, g=.55: clouds(n, n, nu, nu, s, o, g); yy, xx = (np.mgrid[0:n, 0:n].astype(np.float32) + .5) / n * 2 - 1; d = np.hypot(xx, yy) + .13 * C(3, 1) + .03 * C(12, 2); wet = smooth(.86, .70, d); soak = smooth(.96, .72, d); film = .5 + .5 * np.sin(9 * C(3, 3) + 7 * d); hue = np.stack([.5 + .5 * np.sin(6.28 * (film + s)) for s in (0, .33, .66)], -1); c = V(.040, .034, .027) * np.ones((n, n, 3), np.float32); c = mix(c, hue * V(.20, .17, .22), (.20 * wet * smooth(.2, .9, C(4, 7)))[..., None]); a = np.clip(.62 * soak + .30 * wet, 0, .94)
    Image.fromarray((np.dstack([c, a]).clip(0, 1) * 255).astype(np.uint8)).save(f"{OUT}/DH_FUEL_PUDDLE_BaseColor.png"); g = relief((.0006 * C(9, 8) * (1 - .9 * wet)).astype(np.float32), .8 / n, .8 / n, False); g = g / np.linalg.norm(g, axis=-1, keepdims=True); Image.fromarray(((g * .5 + .5) * 255).clip(0, 255).astype(np.uint8)).save(f"{OUT}/DH_FUEL_PUDDLE_Normal.png"); z = np.zeros((n, n, 4), np.float32); z[..., 3] = mix(.35, .94, wet); Image.fromarray((z * 255).astype(np.uint8)).save(f"{OUT}/DH_FUEL_PUDDLE_MetallicSmoothness.png"); print("flat things drawn")
