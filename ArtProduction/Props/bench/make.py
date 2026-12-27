"""Machines for the workbench, a tin of parts, the fuel line, claws: shapes -> FBX, materials, prefabs.   python make.py OUTFOLDER(work/x_in) [NAME ...]
Needs pick.npz (pickit.py) and png/ (sheet.py). Front of everything looks to -z, the foot stands on y 0."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import json, math, os, re, shutil, sys, glob
HERE = os.path.dirname(os.path.abspath(__file__)); W = (DH_WORK + "/work"); OUT = f"{W}/{sys.argv[1]}"; ONLY = sys.argv[2:]
os.environ["PROPS_PROJECT"] = DH_PROJECT; os.environ["PROPS_OUT"] = OUT
sys.path[:0] = [HERE, W + "/split", (DH_WORK + "/deliver/kit2_src/ArtProduction/Props")]
import numpy as np, plain, split, unity
from geo import *
from sheet import CELLS
unity.OUT = OUT; assert unity.PROJECT == DH_PROJECT, unity.PROJECT
PNG = f"{HERE}/../png"; HOME = "Assets/Campaign/Props/DH_BENCH"; PICK = np.load(f"{HERE}/../pick.npz"); num = unity.num
def lib(key, t, paint=None, k=1., R=np.eye(3), at=(0, 0, 0)): return Mesh().add(paint or key, *(PICK[f"{key}|{t}|{c}"] for c in "pnu")) if False else Mesh().join(Mesh().add(paint or key, *(PICK[f"{key}|{t}|{c}"] for c in "pnu")), R, at, k)
def lid(t):
    """the cover of the belt stands open in the library: turned back about its hinge"""
    g = json.load(open(glob.glob((DH_LIBRARY + "/polyhaven/models/drill_press_01/*.gltf"))[0])); n = next(n for n in g["nodes"] if n["name"] == "drill_press_01_lid"); x, y, z, w = n["rotation"]; o = V(*n["translation"]); R = V((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)), (2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)), (2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y))); F = V(1, 1, -1); P, N, U = (PICK[f"lid|{t}|{c}"].astype(float) for c in "pnu"); return Mesh().add("press", ((P * F - o) @ R + o) * F, N * F @ R * F, U)
K = lambda t, seed: Kit(CELLS, t, seed); FLAT = rot("x", 90)
# ---------------------------------------------------------------- the machines
def press(t): return lib("press", t).join(lid(t))
def bench_press(t):
    k = K(t, 3); k.box("raw", .30, .022, .50, (0, 0, .055), c=.003); k.m.join(press(t), at=(0, .022, 0))
    for x in (-.112, .112):
        for z in (-.17, .28): k.washer((x, .022, z), r=.013, sw="iron"); k.nut((x, .0235, z), rot("y", 20 + 300 * x), .0095, "iron"); k.tube("iron", [(x, .025, z), (x, .038, z)], .0045, 8)
    k.tube("rubber", [(-.05, .60, .30), (-.07, .45, .375), (-.075, .20, .39), (-.09, .028, .36), (-.12, .008, .345), (-.147, .007, .335)], .0042, 7, steps=6); return k.m
T = .66
def tester(t): return lib("tester", t, k=T, at=(0, .135 * T, 0))
def iron(k, at, d, long=1.):
    """the point is at `at`, the handle lies in the direction d"""
    R = to(d); k.lathe("copper", [(0, 0), (.0016, .001), (.0052, .016), (.0056, .05), (.0056, .052)], 10, at, R); k.lathe("steel", [(.0036, .05), (.0036, .108)], 9, at, R); k.lathe("brass", [(.0040, .105), (.0078, .107), (.0085, .125), (.0085, .128)], 12, at, R); k.lathe("handle", [(.0085, .128), (.0120, .133), (.0135, .150), (.0105, .175), (.0115, .205), (.0130, .226), (.0100, .236), (0, .238)], 14, at, R); return V(*at) + unit(d) * .236
def reel(k, at, R=np.eye(3)):
    k.lathe("handle", [(0, 0), (.0270, 0), (.0275, .003), (.0265, .0045), (.012, .0045)], 20, at, R); k.lathe("solder", [(.0215, .0045), (.0225, .006), (.0225, .036), (.0215, .0375)], 20, at, R); k.lathe("handle", [(.012, .0375), (.0265, .0375), (.0275, .039), (.0270, .042), (.006, .042), (.006, .040), (0, .040)], 20, at, R)
def flux(k, at): k.lathe("tin", [(0, 0), (.0235, 0), (.0240, .0008), (.0240, .012), (.0252, .0125), (.0252, .021), (.0240, .0222), (0, .0222)], 22, at)
def strap(k, w, y0, y1, z0, z1, x, wide=.020):
    """a leather belt round a box, along y and z"""
    h = .0022
    for z in (z0 - h / 2, z1 + h / 2): k.box("leather", wide, y1 - y0 + 2 * h, h, (x, y0 - h, z), c=.0004)
    for y in (y0 - h, y1): k.box("leather", wide, h, z1 - z0 + h, (x, y, (z0 + z1) / 2), c=.0004)
    k.box("brass", wide * 1.45, .003, .026, (x, y1 + h, z0 + .03), c=.0006); k.box("leather", wide * .86, .0022, .018, (x, y1 + h * 1.6, z0 + .03), c=.0004)
def bench_solder(t):
    k = K(t, 5); k.m.join(tester(t)); k.box("iron", .165, .006, .085, (-.030, 0, -.165)); o = V(-.088, .034, -.165); d = unit(V(.93, .36, .10)); R = to(d); u = np.linspace(0, 1, (46, 30, 14)[t]); k.tube("steel", np.stack([(.0095 + .0075 * u) * np.cos(u * 44), u * .080, (.0095 + .0075 * u) * np.sin(u * 44)], 1) @ R.T + o, .0011, 5, False); f = o + d * .060; [k.tube("iron", [(f[0] + dx, .005, f[2] + dz), (f[0], f[1] - .016, f[2])], .0022, 6) for dx, dz in ((0, -.03), (0, .03), (-.03, 0))]
    e = iron(k, o + d * .012, d); k.tube("braid", [e, e + d * .022, (.165, .030, -.172), (.170, .0045, -.120), (.150, .004, -.060), (.146, .030, -.010), (.128, .055, .000)], .0030, 7, steps=7)
    reel(k, (.045, .0225, -.245), rot("y", 24) @ rot("z", 90) @ rot("y", 10)); k.tube("solder", [(.030, .043, -.236), (.000, .030, -.262), (-.04, .004, -.262), (-.075, .003, -.246), (-.092, .009, -.236)], .0009, 5, steps=6); flux(k, (-.095, 0, -.262)); k.box("felt", .050, .016, .034, (-.095, .006, -.142), rot("y", 6)); return k.m
def loot_solder(t):
    k = K(t, 6); k.m.join(tester(t)); top = .135 * 2 * T + .002; d = unit(V(1, .015, .06)); iron(k, (-.125, top + .0155, -.030), d); k.tube("braid", [(.108, top + .017, -.016), (.128, top + .016, .004), (.095, top + .006, .034), (.030, top + .005, .042), (-.020, top + .005, .030), (.020, top + .009, .022), (.070, top + .009, .030)], .0030, 7, steps=6); reel(k, (-.082, top - .001, .018)); strap(k, .02, .001, top - .001, -.082, .062, .052); return k.m
C = .163
def case(t, out=0.): m = lib("case", t, k=C, at=(0, 0, .02)); return m.join(lib("drawer", t, "case", k=C, at=(0, 0, .02 - out)))
def scales(k, at):
    a = V(*at); k.box("handle", .150, .014, .062, a); k.lathe("brass", [(.016, 0), (.017, .003), (.007, .008), (.0035, .020), (.0030, .085), (.0052, .092), (.0052, .098), (.0025, .104), (0, .107)], 14, a + V(0, .014, 0)); k.tube("brass", np.array([(-.074, .098, 0), (-.045, .1045, 0), (0, .1055, 0), (.045, .101, 0), (.074, .092, 0)]) + a, [.0014, .0021, .0032, .0021, .0014], 8)
    for x, y in ((-.074, .098), (.074, .092)):
        p = y - .068; k.lathe("brass", [(0, 0), (.016, .0008), (.024, .0040), (.0265, .0078), (.0258, .0080), (.0232, .0052), (.0155, .0022), (0, .0014)], 22, a + V(x, p, 0)); [k.tube("brass", [a + V(x, y, 0), a + V(x + .0255 * math.cos(q), p + .0075, .0255 * math.sin(q))], .0005, 3, False) for q in (.4, 2.5, 4.6)]
    for i, (r, h) in enumerate(((.0062, .014), (.0052, .011), (.0042, .009), (.0034, .007))): k.lathe("brass", [(r, 0), (r, h * .7), (r * .4, h * .82), (r * .55, h * .95), (0, h)], 12, a + V(-.028 + i * .016, .014, -.021))
def loupe(k, at, R=np.eye(3), r=.030):
    """a glass in a brass ring, lying along x z, its grip to +x"""
    k.lathe("brass", [(r, -.004), (r + .0035, -.0035), (r + .0035, .0035), (r, .004), (r, -.004)], 24, at, R); k.lathe("glass", [(0, -.0022), (r * .7, -.0015), (r, 0), (r * .7, .0015), (0, .0022)], 20, at, R, 80); k.lathe("brass", [(.0032, r), (.0045, r + .004), (.0045, r + .016)], 10, at, R @ to((1, 0, 0))); k.lathe("handle", [(.0050, r + .016), (.0068, r + .024), (.0056, r + .06), (.0070, r + .082), (0, r + .088)], 12, at, R @ to((1, 0, 0)))
def bench_jewel(t):
    k = K(t, 8); k.m.join(case(t, .052)); scales(k, (-.045, .1775, .012)); k.box("felt", .235, .0035, .150, (.005, 0, -.215), rot("y", -4), c=.001); k.m.join(lib("watch", t, k=1.05, R=rot("y", 24) @ FLAT, at=(-.035, .0125, -.225)))
    for i, (x, z, r, n, s) in enumerate(((.035, -.250, .0085, 14, "brass"), (.052, -.232, .0060, 12, "brass"), (.030, -.228, .0048, 10, "steel"), (.060, -.262, .0050, 10, "brass"), (.014, -.262, .0036, 9, "steel"))): k.gear((x, .0036 + .0006 * i, z), rot("y", 31 * i) @ rot("x", 4 * (i % 3)), r, n, .0014, s)
    for s_ in (-1, 1): k.tube("steel", [(.045, .0058, -.180), (.075, .0058 + s_ * .0034, -.183), (.118, .0058 + s_ * .0004, -.187)], [.0020, .0017, .0006], 5, steps=3)
    k.lathe("iron", [(0, 0), (.026, 0), (.027, .003), (.022, .006), (.005, .008), (0, .008)], 20, (-.105, .0, -.165)); k.tube("brass", [(-.105, .007, -.165), (-.105, .075, -.165), (-.098, .098, -.175), (-.078, .104, -.196)], .0030, 8, steps=5); loupe(k, (-.050, .101, -.216), rot("y", 144) @ rot("x", 8), .026); return k.m
def loot_jewel(t):
    k = K(t, 9); k.m.join(case(t)); h = 1.09 * C + .001; [strap(k, .02, 0, h, -.073, .092, x) for x in (-.098, .098)]; k.tube("leather", [(-.052, h + .001, .008), (-.045, h + .020, .008), (0, h + .030, .008), (.045, h + .020, .008), (.052, h + .001, .008)], [.0042, .0055, .0072, .0055, .0042], 8, steps=4); [k.lathe("brass", [(.009, 0), (.009, .002), (.004, .004), (0, .004)], 10, (x, h, .008)) for x in (-.052, .052)]; loupe(k, (-.05, h + .0045, .056), rot("y", 4), .024); return k.m
# ---------------------------------------------------------------- parts
def bits(k, n, spot, seed):
    r = np.random.default_rng(seed)
    for i in range(n):
        at, tilt = spot(r, i / max(1, n)); R = rot("y", r.uniform(0, 360)) @ rot("x", r.normal(0, tilt)); L = R @ rot("z", 90); c = r.choice(8, p=(.27, .16, .16, .10, .13, .08, .06, .04)); s = ("steel", "steel", "brass", "iron")[r.integers(4)]
        if c == 0: k.screw(at + V(0, .004, 0), L, r.uniform(.020, .042), r.uniform(.0018, .0030), s)
        elif c == 1: k.nut(at, R, r.uniform(.0055, .0095), s)
        elif c == 2: k.washer(at, R, r.uniform(.007, .013), s)
        elif c == 3: k.spring(at + V(0, .006, 0), L, r.uniform(.0045, .0075), r.uniform(.024, .040), 6, "steel")
        elif c == 4: k.gear(at, R, r.uniform(.010, .021), int(r.integers(11, 19)), .0035, ("brass", "steel")[r.integers(2)])
        elif c == 5: k.lathe("copper", [(.007, .001), (.012, 0), (.0135, .005), (.012, .010), (.007, .009), (.007, .001)], 14, at, R)
        elif c == 6: k.valve(at + V(0, .011, 0), L, r.uniform(.045, .058), .0105)
        else: k.box("black", .026, .010, .018, at, R); [k.tube("copper", (np.array([(x, .010, 0), (x * 1.3, .016, .008)])) @ R.T + at, .0008, 4) for x in (-.008, .008)]
def tin(k, at=(0, 0, 0), R=np.eye(3), w=.205, d=.135, h=.056):
    a = V(*at); q = .0012
    k.box("tin_in", w - .003, .002, d - .003, a + R @ V(0, .001, 0), R, .0003)
    for x, z, l, yaw in ((0, -d / 2, w, 0), (0, d / 2, w, 180), (-w / 2, 0, d, 90), (w / 2, 0, d, -90)): Q = R @ rot("y", yaw); k.box("tin", l, h, q, a + R @ V(x, 0, z), Q, .0003); k.box("tin_in", l - .003, h - .002, q, a + R @ (V(x, .001, z) * V(1, 1, 1)) + Q @ V(0, 0, q * 1.05), Q, .0003)
    c = [(-w / 2, h, -d / 2 + .008), (-w / 2, h, d / 2 - .008), (-w / 2 + .008, h, d / 2), (w / 2 - .008, h, d / 2), (w / 2, h, d / 2 - .008), (w / 2, h, -d / 2 + .008), (w / 2 - .008, h, -d / 2), (-w / 2 + .008, h, -d / 2), (-w / 2, h, -d / 2 + .008)]; k.tube("steel", np.array(c) @ R.T + a, .0018, 6, False)
def parts_tin(level):
    def make(t):
        k = K(t, 20 + level); tin(k)
        if level == 0: k.screw(V(-.030, .007, .010), rot("y", 40) @ rot("z", 90), .032, .0025, "steel"); k.washer(V(.045, .0035, -.020), np.eye(3), .010, "steel"); k.nut(V(.060, .0035, .032), rot("y", 12), .007, "iron")
        if level == 1: k.box("iron", .196, .006, .126, (0, .003, 0), c=.002); bits(k, (44, 36, 16)[t], lambda r, f: (V(r.uniform(-.080, .080), .008 + .012 * f, r.uniform(-.047, .047)), 14), 4)
        if level == 2:
            k.box("iron", .196, .030, .126, (0, .003, 0), c=.004); k.box("iron", .150, .016, .086, (0, .030, 0), c=.007)
            def spot(r, f): x, z = r.uniform(-.080, .080), r.uniform(-.047, .047); return V(x, .034 + .020 * max(0, 1 - (x / .085) ** 2) * max(0, 1 - (z / .055) ** 2) + .008 * f, z), 16
            bits(k, (70, 52, 20)[t], spot, 9)
        return k.m
    return make
def wreck(t):
    """lies on the floor before the bench (root on the floor, the bench is at +z): the tin thrown down, its parts, a plank torn off, the hammer"""
    k = K(t, 31); tin(k, (-.18, .062, .02), rot("y", 28) @ rot("x", 152) @ V((1, 0, 0), (0, 1, 0), (0, 0, 1)))
    bits(k, (46, 34, 12)[t], lambda r, f: (V(-.12 + r.normal(0, .22), .001, -.10 + r.normal(0, .15)), 3), 12)
    r = np.random.default_rng(5)
    for x, z, yaw, l, tilt in ((.28, .02, 24, .62, 3), (.36, -.20, -38, .34, 0)):
        R = rot("y", yaw) @ rot("z", tilt); a = V(x, .003 + math.sin(math.radians(tilt)) * l * .5, z); k.box("raw", l, .021, .092, a, R, .002)
        for i in range((9, 6, 0)[t]): b = R @ V(l / 2 - .004, .003 + r.uniform(0, .014), r.uniform(-.042, .042)) + a; q = R @ unit(V(1, r.normal(0, .12), r.normal(0, .16))); k.tube("raw", [b, b + q * r.uniform(.03, .11)], [r.uniform(.003, .007), .0004], 4, False)
    for i in range((14, 8, 0)[t]): a = V(r.uniform(-.1, .6), .004, r.uniform(-.35, .2)); q = V(math.cos(i * 2.4), 0, math.sin(i * 2.4)) * r.uniform(.02, .06); k.tube("raw", [a - q, a, a + q], [.0005, r.uniform(.0015, .0035), .0005], 4, False)
    k.m.join(lib("hammer", t, k=1., R=rot("y", 64) @ FLAT, at=(.02, .016, -.30))); k.m.join(lib("driver", t, R=rot("y", -28), at=(-.42, .0135, -.12))); reel(k, (.05, .0275, -.02), rot("y", 50) @ rot("z", 90)); k.tube("solder", [(.05, .004, -.02), (-.02, .003, -.10), (-.14, .003, -.14), (-.26, .003, -.09), (-.30, .003, -.20)], .001, 5, steps=6); return k.m
def hook(t):
    """an iron arm on the wall (the wall is at z 0, it comes out to -z); what hangs from it hangs at (0, 0, -.115)"""
    k = K(t, 40); k.box("iron", .034, .150, .006, (0, -.030, -.003)); [k.screw(V(0, y, -.004), to((0, 0, -1)), .006, .003, "steel") for y in (-.012, .100)]; k.tube("iron", [(0, .010, -.006), (0, .010, -.105), (0, .013, -.124), (0, .026, -.130)], [.0055, .0050, .0045, .0035], 8, steps=4); k.tube("iron", [(0, .100, -.006), (0, .072, -.050), (0, .014, -.092)], .0040, 7, steps=4); return k.m
# ---------------------------------------------------------------- the fuel line: numbers of DH_BASE_GENERATOR_V01, stands exactly where that stands
A, B = V(.700, 1.040, -.525), V(.655, .335, -.452)       # tap under the tank, filter at the engine
WAY = [A + V(0, -.055, -.020), A + V(.030, -.20, -.075), (.780, .560, -.665), (.760, .200, -.735), (.640, .030, -.790), (.440, .021, -.800), (.330, .060, -.735), (.400, .190, -.640), (.540, .270, -.600), B + V(0, -.028, -.105), B + V(0, .004, -.062)]
def ends(k):
    k.box("iron", .070, .050, .012, A + V(0, -.012, .012)); k.lathe("brass", [(0, 0), (.011, 0), (.011, .020), (.016, .022), (.016, .040), (.011, .042), (.011, .060)], 6, A + V(0, -.058, -.020)); k.lathe("brass", [(.008, 0), (.012, .004), (.012, .030), (.007, .034), (0, .034)], 12, A + V(0, .010, .008), to((0, 0, -1))); k.tube("steel", [A + V(-.030, .010, -.030), A + V(.030, .010, -.030)], .0045, 7)
    k.box("iron", .060, .060, .010, B + V(0, -.030, .006)); k.lathe("brass", [(0, 0), (.013, 0), (.013, .030), (.019, .032), (.019, .044), (.010, .046), (.010, .062)], 6, B, to((0, .06, -1))); k.lathe("glass", [(0, 0), (.017, .002), (.020, .010), (.020, .044), (.017, .048)], 14, B + V(0, -.064, -.024)); k.lathe("brass", [(.017, -.002), (.023, 0), (.023, .012), (.0, .012)], 14, B + V(0, -.018, -.024))
def clip(k, at, d, r=.0165): R = to(d); k.lathe("steel", [(r, -.006), (r + .0022, -.006), (r + .0022, .006), (r, .006)], 14, at, R); k.box("steel", .009, .012, .012, V(*at) + R @ V(r + .004, -.006, 0), R)
def line(t):
    k = K(t, 51); ends(k); k.tube("braid", WAY, .0150, 10, steps=5); clip(k, V(*WAY[0]) + V(.002, -.012, -.005), V(.15, -.9, -.35)); clip(k, V(*WAY[-1]) + V(0, -.004, -.012), V(0, .2, 1)); return k.m
def ragged(k, p, d, seed):
    """a chewed end: strips of the skin stand out, the bare rubber behind them"""
    r = np.random.default_rng(seed); d = unit(d); R = to(d); k.lathe("black", [(.0128, -.004), (.0105, .012), (.0085, .013), (.0080, -.02)], 10, p, R)
    for i in range((9, 6, 3)[k.fine]): a = 2 * math.pi * i / 9 + r.uniform(-.2, .2); o = R @ V(math.cos(a), 0, math.sin(a)); l = r.uniform(.020, .055); k.tube(("braid", "steel")[i % 4 == 3], [p + o * .0135 - d * .006, p + o * .0165 + d * l * .4, p + o * (.018 + r.uniform(0, .022)) + d * l], [.0040, .0030, .0006] if i % 4 != 3 else .0008, 4, False, steps=3)
def bitten(t):
    k = K(t, 52); ends(k); up = WAY[:3] + [(.812, .400, -.700), (.775, .305, -.752), (.742, .285, -.776)]; lo = [(.250, .024, -.985), (.330, .018, -.930), (.345, .024, -.830), (.320, .070, -.735), (.400, .190, -.640), (.540, .270, -.600), *WAY[-2:]]
    k.tube("braid", up, .0150, 10, steps=5); k.tube("braid", lo, .0150, 10, steps=5); ragged(k, V(*up[-1]), V(*up[-1]) - V(*up[-2]), 3); ragged(k, V(*lo[0]), V(*lo[0]) - V(*lo[1]), 4); clip(k, V(*WAY[0]) + V(.002, -.012, -.005), V(.15, -.9, -.35)); clip(k, V(*WAY[-1]) + V(0, -.004, -.012), V(0, .2, 1))
    for i, (x, z, a) in enumerate(((.52, -.93, 20), (.60, -.70, 100), (.40, -1.02, 160))): q = V(math.cos(a), 0, math.sin(a)) * .022; k.tube("braid", [V(x, .008, z) - q, V(x, .012, z), V(x, .006, z) + q], [.002, .008, .001], 5, False)
    return k.m
def flat(paint, w, h, face):
    """one flat picture; face up: lies on the ground, else it looks to -z"""
    p = np.array([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)])[[0, 1, 2, 0, 2, 3]]; u = np.array([(0, 0), (1, 0), (1, 1), (0, 1)])[[0, 1, 2, 0, 2, 3]]
    P, n = (np.c_[p[:, 0], np.zeros(6), p[:, 1]], (0, 1, 0)) if face == "up" else (np.c_[p[:, 0], p[:, 1], np.zeros(6)], (0, 0, -1)); return Mesh().add(paint, P, np.tile(V(*n), (6, 1)), u)
# ---------------------------------------------------------------- files
some_, FRAME = split.read(f"{DH_PROJECT}/Assets/Campaign/Props/Spots/Parts/SPOT_FUEL.fbx"); some = next(iter(some_.values()))
_v = some.v[some.idx]; _f = np.flatnonzero(np.r_[True, some.end[:-1]]); SIGN = np.sign((np.cross(_v[_f + 1] - _v[_f], _v[_f + 2] - _v[_f]) * some.normal[_f]).sum(1).mean())
def solid(m, paint):
    P, N, U = (np.concatenate([p[i] for p in m.parts[paint]]) for i in range(3)); ok = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) > 1e-10; P, N, U = P[ok], unit(N[ok]), U[ok]; N[~np.isfinite(N)] = 0; bad = (np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]) * N.sum(1)).sum(1) * SIGN < 0; o = np.arange(3 * len(P)).reshape(-1, 3); o[bad] = o[bad][:, ::-1]; o = o.ravel(); P, N, U = P.reshape(-1, 3)[o], N.reshape(-1, 3)[o], U.reshape(-1, 2)[o]
    q = split.Geo(); q.v, i = np.unique(np.round(P, 6), axis=0, return_inverse=True); q.idx = np.ravel(i); q.end = np.arange(len(q.idx)) % 3 == 2; q.normal = np.round(N, 4); q.uv = [(some.uv[0][0], np.round(U, 5))]; return q
MATS = dict(bits="DH_BENCH_BITS", press="DH_BENCH_PRESS", tester="DH_BENCH_TESTER", case="DH_BENCH_CASE", watch="DH_BENCH_WATCH", hammer="DH_BENCH_HAMMER", driver="DH_BENCH_DRIVER", claws="DH_CLAW_MARKS", puddle="DH_FUEL_PUDDLE"); SIZES = dict(press=2048, watch=512, hammer=512, driver=512, claws=1024, puddle=512); made = {}
def material(paint):
    if paint in made: return made[paint]
    base = MATS[paint]; tex = {}
    for kind in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion"):
        src = f"{PNG}/{base}_{kind}.png"
        if not os.path.exists(src): continue
        rel = tex[kind] = f"{HOME}/{base}_{kind}.png"; os.makedirs(f"{OUT}/{HOME}", exist_ok=True); shutil.copyfile(src, f"{OUT}/{rel}"); unity.picture_meta(rel, kind, SIZES.get(paint, 1024) // (2 if kind == "Occlusion" else 1))
        if paint in ("claws", "puddle") and kind == "BaseColor": p = f"{OUT}/{rel}.meta"; m = open(p).read(); m = re.sub(r"alphaIsTransparency: \d", "alphaIsTransparency: 1", re.sub(r"alphaUsage: \d", "alphaUsage: 1", m)); open(p, "w").write(m)
    rel = f"{HOME}/{base}.mat"
    if paint in ("claws", "puddle"):
        m = unity.read((DH_PROJECT + "/Assets/Art/Production/Interior/DH_CABIN_GRIME.mat")).replace("m_Name: DH_CABIN_GRIME", "m_Name: " + base).replace("  - _OCCLUSIONMAP\n", "")
        for slot, kind in (("_BaseMap", "BaseColor"), ("_MainTex", "BaseColor"), ("_BumpMap", "Normal"), ("_MetallicGlossMap", "MetallicSmoothness"), ("_OcclusionMap", None)): m, n = re.subn(r"(- %s:\n        m_Texture: )\{[^}]*\}" % slot, r"\g<1>" + ("{fileID: 0}" if not kind else "{fileID: 2800000, guid: %s, type: 3}" % unity.guid(tex[kind])), m); assert n == 1, slot
        if paint == "puddle":                                                                    # its steep rim mirrored the sky as a white edge
            for k, v in (("_BumpScale", "0.12"), ("_Smoothness", "0.7"), ("_SpecularHighlights", "0")): m, n = re.subn(r"- %s: \S+" % k, "- %s: %s" % (k, v), m); assert n == 1, k
            assert "  - _SURFACE_TYPE_TRANSPARENT\n" in m; m = m.replace("  - _SURFACE_TYPE_TRANSPARENT\n", "  - _SPECULARHIGHLIGHTS_OFF\n  - _SURFACE_TYPE_TRANSPARENT\n", 1)      # flat as it is, it threw the whole sun into the eye
        unity.put(rel, m); unity.simple(rel, "NativeFormatImporter", "  mainObjectFileID: 2100000\n")
    else: unity.material(rel, base, tex, False)
    made[paint] = unity.guid(rel); return made[paint]
LOOT = unity.read((DH_PROJECT + "/Assets/Prefabs/Loot/Loot_Radio.prefab")); KIT, ROWS, SEEN = [], [], []
def tiers_of(name, fn, shift=(0, 0, 0)):
    """the FBX of a thing: every tier, one mesh per material"""
    unity.folder(HOME); ms = [Mesh().join(fn(t), at=shift) for t in range(3)]; parts = [(f"{name}_{t}_{p}", solid(m, p)) for t, m in enumerate(ms) for p in m.parts]; rel = f"{HOME}/{name}.fbx"; split.write(f"{OUT}/{rel}", FRAME, parts); unity.model_meta(rel); ids = {n: i for i, (kind, n) in unity.fbxids.ids(f"{OUT}/{rel}").items() if kind == "Mesh"}; count = [sum(int(g.end.sum()) for n, g in parts if n.startswith(f"{name}_{t}_")) for t in range(3)]; return ms, ids, unity.guid(rel), count
def hang(p, up, name, ms, ids, model): return [[p.shown((up + "/" if up else "") + (f"Tier{t}" if len(m.parts) == 1 else f"Tier{t}_{q}"), up, ids[f"{name}_{t}_{q}"], model, material(q)) for q in m.parts] for t, m in enumerate(ms)]
def reach(size): return (2.5 + size * 12, 6 + size * 34, 22 + size * 150)
def prop(name, fn, flats=(), empties=(), last=None):
    if ONLY and name not in ONLY: return
    ms, ids, model, count = tiers_of(name, fn); lo, hi = ms[0].box(); size = float((hi - lo).max()); p = unity.Prefab(name); p.node("", None, comps=[p.id("", "lod")]); rs = hang(p, "", name, ms, ids, model)
    for child, m, at in flats:
        rel = f"{HOME}/{name}_{child}.fbx"; q = next(iter(m.parts)); split.write(f"{OUT}/{rel}", FRAME, [(f"{name}_{child}", solid(m, q))]); unity.model_meta(rel); i = next(i for i, (kind, n) in unity.fbxids.ids(f"{OUT}/{rel}").items() if kind == "Mesh"); r = p.shown(child, "", i, unity.guid(rel), material(q), at); [x.append(r) for x in rs]
    for child, at in empties: p.node(child, "", at)
    p.tiers("", (lo + hi) / 2, size, list(zip([min(.98 - .01 * i, size * 1.7320508 / d) for i, d in enumerate(last or reach(size))], rs))); rel = f"Assets/Campaign/Props/{name}.prefab"; unity.put(rel, p.text()); unity.simple(rel, "PrefabImporter"); KIT.append(f"  - name: {name}\n    prefab: {{fileID: {num(name, '', 'go')}, guid: {unity.guid(rel)}, type: 3}}"); f = lambda v: "new(" + ",".join(map(unity.number, v)) + ")"; ROWS.append(f'            ("{name}","",new(0,0,0),{f(lo)},{f(hi)},{count[0]}),'); SEEN.append(f"{name}: {count} triangles, {lo.round(3)} to {hi.round(3)}"); print(SEEN[-1], flush=True)
def single(name, m):
    """a flat picture alone"""
    if ONLY and name not in ONLY: return
    q = next(iter(m.parts)); unity.folder(HOME); rel = f"{HOME}/{name}.fbx"; split.write(f"{OUT}/{rel}", FRAME, [(name, solid(m, q))]); unity.model_meta(rel); i = next(i for i, (kind, n) in unity.fbxids.ids(f"{OUT}/{rel}").items() if kind == "Mesh"); p = unity.Prefab(name); p.node("", None); p.shown("Flat", "", i, unity.guid(rel), material(q)); rel = f"Assets/Campaign/Props/{name}.prefab"; unity.put(rel, p.text()); unity.simple(rel, "PrefabImporter"); KIT.append(f"  - name: {name}\n    prefab: {{fileID: {num(name, '', 'go')}, guid: {unity.guid(rel)}, type: 3}}"); print(name, "flat")
def loot(name, called, fn):
    if ONLY and name not in ONLY: return
    lo, hi = fn(0).box(); mid = (lo + hi) / 2; short = "DH_" + name.upper(); ms, ids, model, count = tiers_of(short, fn, -mid); w = hi - lo; size = float(w.max()); p = unity.Prefab(name); box, net, item = (p.id("", k) for k in ("box", "net", "item")); p.node("", None, comps=(box, net, item)); p.node("Visual", "", comps=[p.id("Visual", "lod")]); rs = hang(p, "Visual", short, ms, ids, model); p.tiers("Visual", (0, 0, 0), size, list(zip([min(.98 - .01 * i, size * 1.7320508 / d) for i, d in enumerate(reach(size))], rs)))
    docs = re.split(r"(?=^--- !u!)", LOOT, flags=re.M); g = p.id("", "go"); low = -w[1] / 2 + .013; high = max(w[1] / 2, low + .07)
    for d in docs:
        hit = (box, 65) if d.startswith("--- !u!65 ") else (net, 114) if "\n  sceneId: " in d else (item, 114) if "\n  itemName: " in d else None
        if not hit: continue
        d = re.sub(r"^--- !u!(\d+) &-?\d+", lambda m: f"--- !u!{m[1]} &{hit[0]}", d); d = re.sub(r"m_GameObject: \{fileID: -?\d+\}", f"m_GameObject: {{fileID: {g}}}", d); d = re.sub(r"m_Size: \{.*\}", "m_Size: " + unity.xyz((max(.14, w[0]), high - low, max(.14, w[2]))), d); d = re.sub(r"m_Center: \{.*\}", "m_Center: " + unity.xyz((0, (low + high) / 2, 0)), d); d = re.sub(r"itemName: .*", 'itemName: "%s"' % called, d); d = re.sub(r"\n  value: .*", "\n  value: 0", d); p.docs.append(lambda d=d: d)
    rel = f"Assets/Prefabs/Loot/{name}.prefab"; unity.put(rel, p.text()); unity.simple(rel, "PrefabImporter"); SEEN.append(f"{name}: {count} triangles, size {w.round(3)}"); print(SEEN[-1], flush=True); NETS.append(f"  - prefab: {{fileID: {g}, guid: {unity.guid(rel)}, type: 3}}\n    guid: {unity.guid(rel)}")
NETS = []; ROOM_ = (6, 14, 45)
prop("DH_BENCH_PRESS", bench_press); prop("DH_BENCH_SOLDER", bench_solder); prop("DH_BENCH_JEWEL", bench_jewel)
for i in range(3): prop(f"DH_PARTS_TIN_{i}", (lambda t, f=parts_tin(i): f(max(1, t))) if i == 2 else parts_tin(i))      # the full tin is heavy enough in its second tier
prop("DH_BENCH_WRECK", wreck); prop("DH_LAMP_HOOK", hook); prop("DH_FUEL_LINE", line)
prop("DH_FUEL_LINE_BITTEN", bitten, flats=[("Puddle", flat("puddle", .95, .72, "up"), (.56, .012, -.88))], empties=[("Drip", (.738, .262, -.790))])
single("DH_CLAW_MARKS", flat("claws", .34, .78, "front"))
loot("Loot_DrillPress", "Drill press", press); loot("Loot_SolderSet", "Soldering set", loot_solder); loot("Loot_JewelCase", "Jeweler's case", loot_jewel)
if not ONLY:
    open(f"{OUT}/KIT.txt", "w").write("CampaignKit.asset, list props (tools/kit.py --do finds them by itself in Assets/Campaign/Props once they are merged):\n" + "\n".join(KIT) + "\n\nBorealCoop.asset, list identities:\n" + "\n".join(NETS) + "\n\nPropsCheck.cs:\n" + "\n".join(ROWS) + "\n"); open(f"{OUT}/SEEN.txt", "w").write("\n".join(SEEN) + "\n")
