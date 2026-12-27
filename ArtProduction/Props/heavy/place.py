"""The heavy things on the cart (as Stow() in CampaignScenery.Effects.cs of goods lays them), on the bench and in the arms: pictures and the table.
  python place.py cart|bench|arms|table"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import math, os, sys, glob, re
import numpy as np
HERE = (DH_WORK + "/work/nearlab"); sys.path[:0] = [HERE, HERE + "/../split"]
import kitview as kv, flat
from PIL import Image, ImageDraw
OVER = [(DH_WORK + "/work/heavy1_in/"), (DH_WORK + "/work/bench1_in/")]; kv.where("")
for o in OVER:
    for m in glob.glob(o + "Assets/**/*.meta", recursive=True):
        g = open(m, encoding="utf-8").read().split("guid: ")[1][:32]; kv._where[g] = m[:-5].replace("\\", "/")
BASE = kv.P
def scene(p):
    for o in [BASE] + OVER:
        if os.path.exists(o + "Assets/" + p + ".prefab"): kv.P = o; s = kv.scene(p); kv.P = BASE; return s
    raise SystemExit("no " + p)
def at(s, pos, yaw=0, pitch=0, k=1.):
    a, b = np.radians(yaw), np.radians(pitch); R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]) @ np.array([[1, 0, 0], [0, np.cos(b), -np.sin(b)], [0, np.sin(b), np.cos(b)]]); return [((v * k) @ R.T + np.array(pos), n @ R.T, u, t) for v, n, u, t in s]
loot = lambda n: scene("Prefabs/Loot/Loot_" + n)
TEN = "Generator ToolChest Pump Television Stove Projector Register Clock Bust Strongbox DrillPress SolderSet JewelCase".split(); BOARDS = dict(DrillPress=2, Strongbox=3)
def size(n):
    A = np.concatenate([v.reshape(-1, 3) for v, *_ in loot(n)]); return A.min(0), A.max(0)
WIDE, DEEP, SQ, BX, BZ = 18, 26, .06, -.54, -.27
def bare():
    x = BX + (np.arange(WIDE) + .5) * SQ; z = BZ + (np.arange(DEEP) + .5) * SQ; h = np.ones((DEEP, WIDE)); h[np.ix_((z > -.17) & (z < 1.163), abs(x) < .43)] = .712; return h
def stow(h, s):
    best = (1e9,)
    for turn in (0, 1):
        a, b = (s[0], s[2]) if turn == 0 else (s[2], s[0]); w = min(max(math.ceil((a - .02) / SQ), 1), WIDE); d = min(max(math.ceil((b - .02) / SQ), 1), DEEP)
        for z in range(DEEP - d + 1):
            for x in range(WIDE - w + 1):
                q = h[z:z + d, x:x + w]; top = q.max(); cost = top + .6 * (1 - (q > top - .05).sum() / (w * d)) + .0005 * abs(BZ + (z + d * .5) * SQ - .39)
                if cost < best[0]: best = (cost, top, turn, x, z, w, d)
    _, top, turn, x, z, w, d = best; h[z:z + d, x:x + w] = top + s[1]; return (BX + (x + w * .5) * SQ, top + s[1] * .5 + .003, BZ + (z + d * .5) * SQ), 90 * turn
def cart(load):
    out = scene("Art/Production/Variants/DH_HANDCART_V01"); h = bare()
    for n in load: lo, hi = size(n); p, y = stow(h, hi - lo); out += at(loot(n), p, y)
    return out, float(h.max())
def sheet(name, tiles, cols):
    W, H = tiles[0].size; s = Image.new("RGB", (W * cols, H * -(-len(tiles) // cols))); [s.paste(t, (i % cols * W, i // cols * H)) for i, t in enumerate(tiles)]; s.save(f"{DH_WORK}/look/near/heavy1/{name}.jpg", quality=88); print("drawn", name)
def pic(s, view, W, H, text):
    p = Image.fromarray(flat.many(s, view, W, H)); ImageDraw.Draw(p).text((4, 3), text, fill=(255, 255, 0)); return p
TOP = dict(Projector=.12, Pump=.20, Clock=.22, Bust=.16, DrillPress=.24); FAR = dict(Pump=.56, Projector=.56)
def arms(n, s): return 0, -TOP.get(n, .30) - s[1] / 2, FAR.get(n, max(.50, .34 + s[2] / 2))      # the upper edge lies so far under the eye; nothing comes nearer than .34
what = sys.argv[1]
if what == "cart":
    tiles = []
    for load in (["DrillPress", "Generator", "Television", "Register", "Bust"], ["Strongbox", "ToolChest", "Clock", "Projector"], ["Pump", "Stove", "Generator", "Projector", "ToolChest", "Register"], ["Stove"] * 6):
        s, top = cart(load); t = " ".join(load) + f"  top {top:.2f} m"
        for v in ((-1.9, 1.68, -1.9, 0, .95, .45, 48), (.0, 1.68, -2.2, 0, 1.0, .4, 48), (2.0, 1.5, 1.9, 0, .95, .45, 48)): tiles.append(pic(s, v, 480, 360, t))
    sheet("cart", tiles, 3)
if what == "table":
    print("""HEAVY THINGS: sizes and places. Meters. Pivot of every thing = middle of its box, front looks to -z, size 1.
CART (local of DH_HANDCART_V01; bed x -.43 to .43, z -.17 to 1.163, floor .712; +z away from the shafts). x,y,z of the middle, turn about y.
 The columns are what Stow() of goods (CampaignScenery.Effects.cs) answers for a load of the same thing only; goods packs mixed loads by itself, nothing has to be typed in.
ARMS: middle of the thing from the camera (x right, y up, z ahead), turn 0: the player sees the back... turn 180 shows him the front's rear side, so turn 0 = front to himself.
BENCH: middle of the thing in meters of Base_0, turn 90 = front to the player (he looks along +x). NOT -90: that shows him the back.
""".replace("the player sees the back... turn 180 shows him the front's rear side, so turn 0 = front to himself", "its front to himself"))
    for n in TEN:
        lo, hi = size(n); h = bare(); r = []; left = 6; z = hi - lo
        while left >= BOARDS.get(n, 1): r.append(stow(h, z)); left -= BOARDS.get(n, 1)
        a = arms(n, z); print(f"Loot_{n}: size {z[0]:.2f} x {z[1]:.2f} x {z[2]:.2f} (x,y,z), boards {BOARDS.get(n, 1)}"); print("  cart " + " | ".join("%d: %.2f,%.2f,%.2f turn %d" % (i + 1, *p, y) for i, (p, y) in enumerate(r))); print(f"  arms 0, {a[1]:.2f}, {a[2]:.2f} turn 0" + ("" if n in ("SolderSet", "JewelCase", "DrillPress", "Strongbox") else f"     bench 2.68, {.868 + z[1] / 2:.3f}, -1.11 turn 90"))
    print("""
STANDING ON THE BENCH (kit props, foot on y 0, no colliders; meters of Base_0, turn 90, size 1). Seen in look/near/heavy1/bench_room.jpg.
DH_BENCH_PRESS  2.64, .868, -.55      DH_BENCH_SOLDER 2.97, .868, -1.67      DH_BENCH_JEWEL 2.93, .868, -1.985      DH_PARTS_TIN_0/1/2 2.50, .868, -1.65
Free for the piece: x 2.36 to 3.03, z -1.51 to -.71. In the way: Logbook (2.487, .868, -1.199), it must go; with the StormLamp on DH_LAMP_HOOK (wall, 3.10, 1.65, -2.25, turn 90) the book fits at 2.50, .868, -1.95.
DH_FUEL_LINE, DH_FUEL_LINE_BITTEN: position and turn of DH_BASE_GENERATOR_V01.   DH_CLAW_MARKS .34 x .78, looks to -z, 5 mm before the leaf.   DH_BENCH_WRECK: on the floor before the bench, 1.2 x .6.""")
if what == "bench":
    room = scene("Art/WorldLocations/Base_0"); room = [(v[k], n[k], u[k], t) for v, n, u, t in room for k in [((v.mean(1) - [2.6, 1, -1.3]) ** 2).sum(1) < 6.5] if k.any()]; C = "Campaign/Props/"; fixed = at(scene(C + "DH_BENCH_PRESS"), (2.64, .868, -.55), 90) + at(scene(C + "DH_BENCH_SOLDER"), (2.97, .868, -1.67), 90) + at(scene(C + "DH_BENCH_JEWEL"), (2.93, .868, -1.985), 90) + at(scene(C + "DH_PARTS_TIN_1"), (2.50, .868, -1.65), 90); tiles = [pic(room, (1.3, 1.68, -1.2, 2.7, 1.05, -1.25, 60), 640, 480, "as today"), pic(room + fixed, (1.3, 1.68, -1.2, 2.7, 1.05, -1.25, 60), 640, 480, "machines")]
    for n in sys.argv[2:]: lo, hi = size(n); tiles.append(pic(room + fixed + at(loot(n), (2.68, .868 - lo[1], -1.11), 90), (1.3, 1.68, -1.2, 2.7, 1.05, -1.25, 60), 640, 480, n))
    sheet("bench_room", tiles, 3)
if what == "arms":
    tiles = []
    for n in TEN:
        lo, hi = size(n); s = hi - lo; p = arms(n, s); q = flat.many(at(loot(n), (p[0], p[1] + 1.68, p[2]), 0, 0), (0, 1.68, 0, 0, 1.68 - math.tan(math.radians(8)), 1, 60), 480, 270); im = Image.fromarray(q); ImageDraw.Draw(im).text((4, 3), f"{n} {p[1]:.2f} {p[2]:.2f}", fill=(255, 255, 0)); tiles.append(im)
    sheet("arms", tiles, 4)
if what == "line":
    G = scene("Art/Production/Variants/DH_BASE_GENERATOR_V01"); sheet("line", [pic(G + scene("Campaign/Props/" + n), v, 560, 420, n) for n in ("DH_FUEL_LINE", "DH_FUEL_LINE_BITTEN") for v in ((.9, 1.6, -2.6, .3, .7, -.4, 50), (2.2, 1.4, -1.8, .4, .6, -.4, 45))], 2)
if what == "door":
    D = scene("Art/Production/Variants/DH_CABIN_DOOR_V01"); A = np.concatenate([v.reshape(-1, 3) for v, *_ in D]); print("door", A.min(0).round(3), A.max(0).round(3))
