# KIT_Shared/Iron and KIT_Shared/Oxide: straps, plates, masts and gratings; sheet roofs and barrels under old red lead paint.
# Same files, same layout: both sheets repeat after 2048 texels = 2.76 m. The old ones were one flat colour with orange dots, nine tenths metal: they mirrored the sky and looked blue.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
from tex_lib import *
from old import before
KIT = "Assets/Art/Production/Textures/KIT_Shared/"; NEW = (DH_WORK + "/work/cabin/") + KIT
q8 = lambda a: (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)
def redness(c): return np.log(np.maximum(c[..., 0], 1e-3) / np.maximum(c[..., 2], 1e-3))
def iron(w, h):
    """hot rolled steel that has been outside for twenty years: grey, dull, metal all the same; brown rust in patches no bigger than a hand takes the shine away, rubbed spots give it back"""
    a, b, r = fit(src("Metal021"), w, h), fit(src("Metal025"), w, h), fit(src("Rust004"), w, h); g, s, m, f = tiled(h, w, 420, 1, 3), tiled(h, w, 130, 2, 4), tiled(h, w, 44, 4, 4), tiled(h, w, 10, 3, 4)
    q = redness(b["col"]); q = (q - q.mean()) / q.std(); x = .30 * g + .55 * s + .50 * m + .30 * (f - .5) + .05 * q; k0, k1, k2, k3 = np.quantile(x[::4, ::4], (.50, .90, .84, .96)); ru = smooth(level(x, k2, k3)); thin = smooth(level(x, k0, k1)) * (1 - ru)
    l = lum(a["col"]); fine = np.clip(l / np.maximum(blur(l, 30), 1e-3), .5, 1.6); base = np.ones((h, w, 3), np.float32) * np.array([.098, .089, .079], np.float32) * ((.76 + .30 * s + .18 * m) * fine ** .8 * (.90 + .20 * f))[..., None]
    rust = tint(r["col"], (.062, .034, .021), 1., .30) * (.55 + .9 * f)[..., None]; col = lerp(base, base * np.array([.74, .56, .44], np.float32), thin); col = lerp(col, rust, ru)
    y = .6 * tiled(h, w, 170, 5, 4) + .4 * tiled(h, w, 26, 6, 3); rub = smooth(level(y, *np.quantile(y[::4, ::4], (.70, .995)))) * (1 - ru) * (1 - .7 * thin); col = lerp(col, np.ones_like(col) * np.array([.180, .168, .150], np.float32), rub * .6)
    pit = smooth(level(f, .66, .82)) * (ru + .5 * thin); H = 1.1 * blur(ru, 1.6) - 1.8 * pit + (f - .5) * .9; nor = add_normal(add_normal(a["nor"], r["nor"], .7), slope(blur(H.astype(np.float32), .6), .8), 1.); col = col * (1 - .45 * pit)[..., None]
    rough = np.clip(.50 + .12 * (s - .5) + .34 * ru + .16 * thin - .14 * rub + (f - .5) * .14 - (fine - 1) * .10, .30, .95); return dict(col=col, nor=nor, rough=rough, ao=np.clip(1 - .35 * pit, 0, 1), metal=np.clip(.78 * (1 - .95 * ru) * (1 - .45 * thin) + .14 * rub, 0, 1))
def oxide(w, h):
    """red lead paint after many summers: chalky, scratched, scaled off in flakes, brown rust below and running out of the breaks"""
    k, m, c, r = fit(src("PaintedMetal012"), w, h), fit(src("PaintedMetal014"), w, h), fit(src("PaintedMetal010"), w, h), fit(src("Rust004"), w, h); g, s, f = tiled(h, w, 560, 11, 5), tiled(h, w, 120, 12, 5), tiled(h, w, 5, 13, 2)
    std = lambda q: (q - q.mean()) / q.std(); off = smooth(level(std(redness(m["col"])) * .13 + g * .80 + s * .30, .68, .73)); chip = smooth(level(redness(c["col"]), .55, 1.1)) * smooth(level(g, .35, .55)); off = np.maximum(off, chip); near = smooth(level(blur(off, 22), .02, .5)) * (1 - off)
    l = lum(k["col"]); fine = np.clip(l / np.maximum(blur(l, 60), 1e-3), .45, 1.5); wide = std(blur(l, 14)); paint = np.ones((h, w, 3), np.float32) * np.array([.142, .058, .038], np.float32) * (.80 + .40 * g)[..., None] * (fine ** 1.3)[..., None] * (.93 + .14 * f)[..., None]
    chalk = smooth(level(s * .5 + g * .35 + (fine - 1) * .55 + wide * .05, .40, .74)); paint = lerp(paint, np.ones_like(paint) * np.array([.205, .122, .090], np.float32) * (.75 + .25 * fine)[..., None], chalk * .60); paint = lerp(paint, paint * np.array([.62, .44, .36], np.float32), near * .80)
    rust = tint(r["col"], (.066, .031, .021), 1., .10) * (.65 + .7 * f)[..., None]; col = lerp(paint, rust, off); dust = smooth(level(tiled(h, w, 300, 15, 5) + (fine - 1) * .2, .55, .80)); col = lerp(col, np.ones_like(col) * np.array([.112, .086, .064], np.float32) * (.8 + .4 * f)[..., None], dust * .34)
    nor = add_normal(slope(blur((1 - off) * 1.0 + (fine - 1) * .5, .6).astype(np.float32), .8), r["nor"], .5); nor = add_normal(nor, k["nor"], .4); e = np.clip(off * 4 * (1 - off), 0, 1); return dict(col=col, nor=nor, rough=np.clip(.66 + .18 * off + .12 * chalk - (fine - 1) * .12, .45, .98), ao=np.clip(1 - .3 * e, 0, 1), metal=np.zeros((h, w), np.float32))
def write(name, d):
    c0, n0, m0 = [read(before(KIT + name + k)) for k in ("_BaseColor.png", "_Normal.png", "_MetallicSmoothness.png")]; put = lambda k, a: cv2.imencode(".png", a, [cv2.IMWRITE_PNG_COMPRESSION, 9])[1].tofile(NEW + name + k); al = [np.ones(c0.shape[:2], np.float32)] if c0.shape[2] == 4 else []
    n = d["nor"] / np.maximum(np.linalg.norm(d["nor"], axis=2, keepdims=True), 1e-6); put("_BaseColor.png", q8(np.dstack([l2s(np.clip(d["col"], 0, 1))[..., ::-1]] + al))); put("_Normal.png", q8(np.dstack([(n * .5 + .5)[..., ::-1]] + ([np.ones(c0.shape[:2], np.float32)] if n0.shape[2] == 4 else [])))); put("_MetallicSmoothness.png", q8(np.dstack([m0[..., 2], d["ao"], d["metal"], 1 - d["rough"]])))
    print(name, c0.shape, "mean", (l2s(s2l(c0[..., :3]).mean((0, 1))) * 255).round(), "->", (l2s(d["col"].mean((0, 1))) * 255).round(), "metal %.2f" % d["metal"].mean(), "smooth %.2f" % (1 - d["rough"].mean()), "relief", np.abs(n[..., :2]).mean().round(3)); return d["col"]
if __name__ == "__main__":
    os.makedirs(NEW, exist_ok=True); A = [write("Iron", iron(2048, 2048)), write("Oxide", oxide(2048, 2048))]; show("../look/v_iron.jpg", np.hstack([np.vstack([cv2.resize(a, (900, 900), interpolation=cv2.INTER_AREA), a[200:1100, 300:1200]]) for a in A])); credits((DH_WORK + "/work/cabin/tex/credits.json"))
