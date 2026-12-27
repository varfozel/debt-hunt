"""The storm lamp with a glass one can look through: thin amber, soot at the top, burner, wick and flame inside.   python lamp.py PROJECT OUT
Metal, tank and wires are the delivered ones. One material for everything: it blends, writes depth and is drawn before all other clear things (queue 2600);
the triangles come in the order metal, far wall of the glass, flame, near wall, so the import must not sort them (meshOptimizationFlags 0)."""
import hashlib, os, re, shutil, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.environ["SPLIT"], os.environ.get("SHAPES", HERE + "/../../spots/parts")]
import plain, split, keep
from coat import *
from PIL import ImageFilter
PROJECT, OUT = sys.argv[1:3]; A = "Assets/Art/Production/"; D = "Assets/Campaign/Props/DH_STORM_LAMP"; OLD = f"{PROJECT}/{A}Textures/DH_STORM_LAMP/DH_STORM_LAMP_"; SIZE = 2048; unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
R = dict(glass=(1772, 300, 264, 660), flame=(1772, 976, 120, 260), wick=(1908, 976, 60, 90)); BRASS = (.592, .640, 1 - .640, 1 - .530)  # a clean piece of the tank on the old sheet
def uv(name, u, v, pad=3): x, y, w, h = R[name]; return np.stack([(x + pad + (w - 2 * pad) * np.asarray(u, float)) / SIZE, 1 - (y + pad + (h - 2 * pad) * (1 - np.asarray(v, float))) / SIZE], -1)


# ---- shape
RINGS = [(.1050, .0320), (.1120, .0375), (.1220, .0432), (.1380, .0512), (.1551, .0580), (.1700, .0612), (.1830, .0620), (.2000, .0596), (.2151, .0550), (.2310, .0476), (.2451, .0400), (.2581, .0340)]
def turned(rings, k, name, inside=False, brass=False, phase=0.):
    y, r = np.array(rings, float).T; s = np.r_[0, np.cumsum(np.hypot(np.diff(y), np.diff(r)))]; s = s / s[-1]; a = np.arange(k + 1) * 2 * np.pi / k + phase; dy, dr = np.gradient(y), np.gradient(r); n = unit(np.stack([dy, -dr], -1)); P = np.stack([r[:, None] * np.cos(a), np.broadcast_to(y[:, None], (len(y), k + 1)), r[:, None] * np.sin(a)], -1); N = np.stack([n[:, :1] * np.cos(a), np.broadcast_to(n[:, 1:], (len(y), k + 1)), n[:, :1] * np.sin(a)], -1) * (-1 if inside else 1); u = (np.arange(k + 1) / k * 2); u = np.where(u > 1, 2 - u, u)
    T = np.array([[(i, j), (i + 1, j), (i + 1, j + 1)] for i in range(len(y) - 1) for j in range(k)] + [[(i, j), (i + 1, j + 1), (i, j + 1)] for i in range(len(y) - 1) for j in range(k)]); I, J = T[..., 0], T[..., 1]; p, q = P[I, J], N[I, J]; w = np.stack([BRASS[0] + (BRASS[1] - BRASS[0]) * u[J], BRASS[2] + (BRASS[3] - BRASS[2]) * s[I]], -1) if brass else uv(name, u[J], s[I]); ok = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=-1) > 1e-9; return p[ok], q[ok], w[ok]
def pieces(path):
    g = list(split.read(path)[0].values())[0]; v = g.v; idx = np.asarray(g.idx); end = np.flatnonzero(g.end); s = np.r_[0, end[:-1] + 1]; _, w = np.unique(np.round(v, 4), axis=0, return_inverse=True); w = np.ravel(w); par = np.arange(w.max() + 1)
    def find(a):
        while par[a] != a: par[a] = par[par[a]]; a = par[a]
        return a
    for a, b in zip(s, end):
        k = [find(w[idx[c]]) for c in range(a, b + 1)]
        for x in k[1:]: par[find(x)] = find(k[0])
    out = {}
    for a, b in zip(s, end): out.setdefault(find(w[idx[a]]), []).extend([a, a + j, a + j + 1] for j in range(1, b - a))
    return [(v[idx[np.array(t)]], g.normal[np.array(t)], g.uv[0][1][np.array(t)]) for t in out.values()]
for tier in range(3):
    rel = f"{A}Atlas/DH_STORM_LAMP/DH_STORM_LAMP_V01{('', '_LOD1', '_LOD2')[tier]}.fbx"; name = list(split.read(f"{PROJECT}/{rel}")[0])[0]; metal, gone, count = [], 0, 0
    for p, n, u in pieces(f"{PROJECT}/{rel}"):
        q = p.reshape(-1, 3); lo, hi, r = q[:, 1].min(), q[:, 1].max(), np.hypot(q[:, 0], q[:, 2]).max(); glass = tier < 2 and abs(lo - .105) < .004 and abs(hi - .258) < .004 and r < .066 or tier == 2 and abs(lo - .08) < .004 and abs(hi - .25) < .004 and r > .05; rod = tier < 2 and abs(lo - .12) < .004 and abs(hi - .19) < .004 and r < .016
        if glass or rod: gone += 1; continue
        metal.append((p, n, u))
    assert gone == (2 if tier < 2 else 1), (tier, gone)
    if tier < 2:
        k, m = ((18, 10), (10, 6))[tier]; rows = RINGS if tier == 0 else RINGS[::2] + RINGS[-1:]; rows = sorted(set(rows)); inner = [(y, r - .0012) for y, r in rows]
        metal.append(turned([(.1045, .0225), (.1100, .0215), (.1165, .0165), (.1215, .0092), (.1225, .0062)] if tier == 0 else [(.1045, .0225), (.1130, .0195), (.1225, .0062)], (12, 6)[tier], "", brass=True)); metal.append(turned([(.1215, .0040), (.1300, .0036), (.1302, .0002)], (6, 4)[tier], "wick"))
        flame = turned([(.1270, .0015), (.1310, .0058), (.1370, .0082), (.1450, .0074), (.1560, .0044), (.1660, .0018), (.1730, .0002)] if tier == 0 else [(.1270, .0015), (.1370, .0082), (.1560, .0044), (.1730, .0002)], (8, 4)[tier], "flame"); shapes = metal + [turned(inner[::2] + inner[-1:] if tier == 0 else inner, (12, 6)[tier], "glass", inside=True), flame, turned(rows, k, "glass")]
    else:  # seen from about 2.5 m on: side tubes and wires of the second tier hold the hood, burner and flame stand inside
        for p, n, u in pieces(f"{PROJECT}/{A}Atlas/DH_STORM_LAMP/DH_STORM_LAMP_V01_LOD1.fbx"):
            q = p.reshape(-1, 3); lo, hi, r = q[:, 1].min(), q[:, 1].max(), np.hypot(q[:, 0], q[:, 2]); side = abs(lo - .066) < .004 and abs(hi - .305) < .004; wire = abs(lo - .11) < .004 and abs(hi - .25) < .004 and len(p) == 12
            if side or wire: metal.append((p, n, u))
        assert len(metal) == 3 + 6, len(metal); rows = [(.1050, .0320), (.1380, .0512), (.1830, .0620), (.2310, .0476), (.2581, .0340)]
        shapes = metal + [turned([(.0800, .0340), (.1050, .0300), (.1225, .0062)], 6, "", brass=True), turned([(y, r - .0012) for y, r in rows], 6, "glass", inside=True), turned([(.1270, .0015), (.1370, .0082), (.1560, .0044), (.1730, .0002)], 4, "flame"), turned(rows, 8, "glass")]
    keep.swap(split, PROJECT, OUT, rel, {name: shapes}); t = open(f"{OUT}/{rel}.meta", encoding="utf-8").read(); t, c = re.subn(r"meshOptimizationFlags: -?\d+", "meshOptimizationFlags: 0", t); assert c == 1; open(f"{OUT}/{rel}.meta", "w", encoding="utf-8", newline="\n").write(t); print("tier", tier, sum(len(p) for p, _, _ in shapes), "triangles")

# ---- pictures
old = {k: Image.open(f"{OLD}{k}.png") for k in ("BaseColor", "Emission", "MetallicSmoothness", "Normal", "Occlusion")}; big = lambda k, m="RGB": np.asarray(old[k].convert(m).resize((SIZE, SIZE), Image.BICUBIC), np.float32) / 255
color, alpha, glow, pack = big("BaseColor"), np.ones((SIZE, SIZE), np.float32), np.zeros((SIZE, SIZE, 3), np.float32), np.asarray(old["MetallicSmoothness"].convert("RGBA").resize((SIZE, SIZE), Image.BICUBIC), np.float32) / 255; cave = big("Occlusion", "L"); norm = big("Normal"); bump = lambda x, w: np.exp(-(x / w) ** 2)
def lay(name, c, a, g, smooth_): x, y, w, h = R[name]; s = (slice(y, y + h), slice(x, x + w)); color[s] = c; alpha[s] = a; glow[s] = g; pack[s] = np.stack([np.zeros((h, w))] * 3 + [np.broadcast_to(smooth_, (h, w))], -1); cave[s] = 1; norm[s] = (.5, .5, 1)
x, y, w, h = R["glass"]; N = lambda nu, nv, s, o=4, g=.5: clouds(w, h, nu, nv, s, o, g); q, p = np.mgrid[0:h, 0:w].astype(np.float32); u, v = (p + .5) / w, 1 - (q + .5) / h
soot = smooth(.66, 1.02, v + .085 * N(3, 4, 1, 5, .6) + .05 * N(14, 3, 2, 3)); brown = smooth(.40, .86, v + .10 * N(3, 5, 3, 5, .6)) * (1 - soot * .6); film = smooth(-.3, 1.2, N(4, 7, 4, 5, .62) + .7 * smooth(.35, 0, v)); drip = smooth(.9, 1.5, N(26, 3, 5, 3)) * smooth(.95, .5, v); rim = np.maximum(smooth(.030, .012, v), smooth(.972, .988, v)); g_ = np.random.default_rng(4); scr = np.zeros((h, w), np.float32)
for i in range(34): x0, y0, t, L = g_.uniform(0, w), g_.uniform(0, h), g_.uniform(0, 3.1), g_.uniform(12, 90); U = (p - x0) * np.cos(t) + (q - y0) * np.sin(t); scr = np.maximum(scr, bump((q - y0) * np.cos(t) - (p - x0) * np.sin(t), .7) * smooth(L, L * .6, np.abs(U)) * g_.uniform(.3, 1))
amber = np.broadcast_to(V(.600, .385, .070), (h, w, 3)); parts = [(amber, .205 + .02 * N(5, 6, 6)), (V(.50, .31, .070), .16 * rim), (V(.33, .155, .045), .34 * brown), (V(.48, .36, .22), .10 * film + .08 * drip + .16 * scr), (V(.038, .030, .025), .90 * soot)]; a = np.zeros((h, w), np.float32); c = np.zeros((h, w, 3), np.float32)
for col, k in parts: k = np.clip(k, 0, 1); c = c * (a * (1 - k))[..., None] + col * k[..., None]; a = a + k - a * k; c = c / np.maximum(a, 1e-4)[..., None]
heat = bump(v - .27, .24) * (1 - soot) + .25 * smooth(.95, .4, v); lay("glass", np.clip(c, 0, 1), np.clip(a, 0, .97), V(1., .47, .13) * np.clip(heat * (.115 + .05 * film + .05 * brown), 0, 1)[..., None], np.clip(.965 - .42 * soot - .14 * film - .20 * drip - .25 * scr, .3, .97))
x, y, w, h = R["flame"]; q, p = np.mgrid[0:h, 0:w].astype(np.float32); v = 1 - (q + .5) / h; heart = smooth(1.02, .35, v)[..., None]; blue = smooth(.16, .02, v)[..., None]; lay("flame", V(.10, .07, .04), .02, mix(mix(V(1., .46, .12), V(1., .82, .48), heart), V(.35, .38, .60), blue * .7), .0)
w, h = R["wick"][2:]; lay("wick", V(.050, .045, .040) * (1 + .25 * clouds(w, h, 9, 14, 8, 3))[..., None], 1, 0, .12)
os.makedirs(f"{OUT}/{D}", exist_ok=True); im = lambda a_: Image.fromarray((np.clip(a_, 0, 1) * 255 + .5).astype(np.uint8)); half = lambda a_, s=1024: im(a_).resize((s, s), Image.LANCZOS)
im(np.concatenate([color, alpha[..., None]], -1)).save(f"{OUT}/{D}/DH_STORM_LAMP_BaseColor.png", compress_level=6); half(glow).save(f"{OUT}/{D}/DH_STORM_LAMP_Emission.png", compress_level=6); half(pack).save(f"{OUT}/{D}/DH_STORM_LAMP_MetallicSmoothness.png", compress_level=6); half(norm).save(f"{OUT}/{D}/DH_STORM_LAMP_Normal.png", compress_level=6); half(cave).convert("L").save(f"{OUT}/{D}/DH_STORM_LAMP_Occlusion.png", compress_level=6)

# ---- settings and material
guid = lambda path: hashlib.md5(("DebtHunt/" + path).encode()).hexdigest(); CART = f"{PROJECT}/Assets/Campaign/Props/DH_HANDCART_V01"
def sub(t, a_, b_, n=1): r_, k_ = re.subn(a_, b_, t); assert k_ >= n, (a_, k_); return r_
def put(path, t): os.makedirs(os.path.dirname(f"{OUT}/{path}"), exist_ok=True); open(f"{OUT}/{path}", "w", encoding="utf-8", newline="\n").write(t)
put(D + ".meta", sub(open(CART + ".meta", encoding="utf-8").read(), r"guid: \w+", "guid: " + guid(D))); ids = {}
for kind, size in dict(BaseColor=2048, Emission=512, MetallicSmoothness=1024, Normal=1024, Occlusion=512).items():
    f = f"{D}/DH_STORM_LAMP_{kind}.png"; ids[kind] = guid(f); t = open(f"{CART}/DH_CART_{'BaseColor' if kind == 'Emission' else kind}.png.meta", encoding="utf-8").read(); t = sub(sub(t, r"(?m)^guid: \w+", "guid: " + ids[kind]), r"maxTextureSize: \d+", f"maxTextureSize: {size}"); put(f + ".meta", sub(t, r"alphaUsage: \d", "alphaUsage: 1") if kind == "BaseColor" else t)
f = f"{A}Materials/DH_STORM_LAMP.mat"; t = open(f"{PROJECT}/{f}", encoding="utf-8").read()
for slot, kind in (("_BaseMap", "BaseColor"), ("_MainTex", "BaseColor"), ("_BumpMap", "Normal"), ("_MetallicGlossMap", "MetallicSmoothness"), ("_OcclusionMap", "Occlusion"), ("_EmissionMap", "Emission")): t = sub(t, rf"(- {slot}:\n        m_Texture: {{fileID: 2800000, guid: )\w+", rf"\g<1>{ids[kind]}")
for a_, b_ in ((r"- _Surface: \d", "- _Surface: 1"), (r"- _SrcBlend: \d+", "- _SrcBlend: 1"), (r"- _DstBlend: \d+", "- _DstBlend: 10"), (r"- _SrcBlendAlpha: \d+", "- _SrcBlendAlpha: 1"), (r"- _DstBlendAlpha: \d+", "- _DstBlendAlpha: 10"), (r"- _ZWrite: \d", "- _ZWrite: 1"), (r"RenderType: \w+", "RenderType: Transparent"), (r"m_CustomRenderQueue: -?\d+", "m_CustomRenderQueue: 2600"), (r"m_ValidKeywords:\n", "m_ValidKeywords:\n  - _ALPHAPREMULTIPLY_ON\n")): t = sub(t, a_, b_)
words = sorted(set(re.findall(r"(?<=  - )_[A-Z_0-9]+(?=\n)", t.split("m_InvalidKeywords")[0])) | {"_SURFACE_TYPE_TRANSPARENT"}); t = re.sub(r"m_ValidKeywords:\n(  - \w+\n)+", "m_ValidKeywords:\n" + "".join(f"  - {k_}\n" for k_ in words), t); put(f, t); shutil.copy(f"{PROJECT}/{f}.meta", f"{OUT}/{f}.meta"); print(words, "glass alpha", a.min().round(3), np.median(a).round(3), a.max().round(3))
