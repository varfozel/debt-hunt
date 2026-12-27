# Where everything lies in the four texture sets: (x, y, w, h) in texels from the top left corner of 2048 x 2048.
N = 2048
BOARDS = {}
for i in range(16): BOARDS["wain%d" % i] = (6 + i * 128, 4, 116, 1044)      # painted wainscot boards, standing, 1024 texels = 1 m
for i in range(4): BOARDS["pale%d" % i] = (0, 1056 + i * 148, 2048, 140)     # newer boards, lying
BOARDS["cap"] = (0, 1648, 2048, 64)                                          # rail on top of the wainscot
BOARDS["skirt"] = (0, 1720, 2048, 104)
BOARDS["casing"] = (0, 1832, 2048, 128)                                      # door casing with the claw marks
BOARDS["batten"] = (0, 1968, 2048, 40)
BOARDS["edge"] = (0, 2016, 2048, 28)                                         # sawn edges

def pack(sizes, gap=10):
    """max rects, best short side; the same input always gives the same sheet"""
    free = [(0, 0, N, N)]; out = {}
    for name, (w, h) in sorted(sizes.items(), key=lambda k: (-max(k[1]), -k[1][0] * k[1][1], k[0])):
        W, H = min(w + gap, N), min(h + gap, N); best = None
        for x, y, a, b in free:
            if a >= W and b >= H:
                s = (min(a - W, b - H), max(a - W, b - H))
                if best is None or s < best[0]: best = (s, x, y)
        if best is None: raise Exception("no room for " + name)
        _, x, y = best; out[name] = (x + (W - w) // 2, y + (H - h) // 2, w, h); new = []
        for fx, fy, a, b in free:
            if x >= fx + a or x + W <= fx or y >= fy + b or y + H <= fy: new.append((fx, fy, a, b)); continue
            if x > fx: new.append((fx, fy, x - fx, b))
            if x + W < fx + a: new.append((x + W, fy, fx + a - x - W, b))
            if y > fy: new.append((fx, fy, a, y - fy))
            if y + H < fy + b: new.append((fx, y + H, a, fy + b - y - H))
        free = [r for i, r in enumerate(new) if not any(i != j and q[0] <= r[0] and q[1] <= r[1] and q[0] + q[2] >= r[0] + r[2] and q[1] + q[3] >= r[1] + r[3] and (q != r or j < i) for j, q in enumerate(new))]
    return out

PROPS = pack(dict(suitcase=(640, 640), tin=(640, 592), boots=(384, 384), hat=(384, 384), oval=(400, 400), broom=(384, 384), bucket=(448, 448), basket=(448, 448), bowl=(256, 256), jug=(256, 256), dustpan=(256, 256), clock=(256, 256),
    cutting=(224, 224), bark=(320, 320), spoon=(160, 160), onion=(192, 192), specs=(128, 128), plate=(288, 288), plateback=(144, 144), bottle=(160, 320), candle=(96, 128), mirror=(192, 288), photo1=(176, 224), photo2=(176, 224),
    frame2=(320, 56), iron=(256, 256), redline=(704, 12), slice=(192, 192), rope=(704, 40), twine=(704, 16), nail=(56, 56), rail=(576, 96), wax=(64, 64), shroom=(256, 192), bristle=(384, 128), strap=(512, 40), stool=(320, 320)))
PROPS["dust"] = (1064, 1648, 968, 384)                                     # what lies in the joints between the old boards: left half dirt, right half dirt and lime
for i in range(2): PROPS["mug%d" % i] = (1045, 1394 + 128 * i, 500, 114); PROPS["mugh%d" % i] = (1060, 1424 + 128 * i, 300, 40)    # wall of a mug, then its inside as a disc; the handle takes a plain part of the wall
CLOTH = pack(dict(rug=(704, 512), blanket=(576, 560), curtain=(440, 736), coat=(576, 464), towel=(288, 768), news0=(368, 504), news1=(368, 504), tar=(368, 288), note0=(208, 296), note1=(208, 296), note2=(208, 296),
    calendar=(256, 368), scrap=(152, 192), herb0=(208, 432), herb1=(208, 432), herb2=(208, 432), tuft0=(1016, 72), mat=(320, 224), fringe=(512, 56), pack=(368, 368), sock=(160, 256), map=(400, 288), bed=(520, 400)))
GRIME = pack(dict(white0=(928, 864), white1=(928, 864), soot=(480, 640), sootring=(256, 256), hand0=(384, 336), hand1=(384, 336), ash=(320, 320), web0=(352, 352), web1=(352, 352), streak=(256, 512), rings=(256, 256), shade=(128, 256), blob=(256, 256), path=(896, 420), ghost=(232, 296), cuts=(256, 256)))
GLASS = dict(pane=(0, 0, N, N))
OUTSIDE = {}                                                  # 658 texels = 1 m; standing boards are 3.1 m high
for i in range(9): OUTSIDE["out%d" % i] = (5 + i * 128, 4, 118, 2040)
for i in range(2): OUTSIDE["obatt%d" % i] = (1160 + i * 54, 4, 44, 2040)
for i in range(4): OUTSIDE["trim%d" % i] = (1270 + i * 100, 4, 90, 800); OUTSIDE["shut%d" % i] = (1670 + i * 95, 4, 86, 800)
for i in range(2): OUTSIDE["foot%d" % i] = (1270, 816 + i * 198, 772, 188); OUTSIDE["ston%d" % i] = (1270 + i * 390, 1212, 380, 400)
OUTSIDE["mossy"] = (1270, 1622, 380, 420); OUTSIDE["oedge"] = (1660, 1622, 380, 60); OUTSIDE["tinpat"] = (1660, 1692, 380, 350)
OAK = dict(sill=(0, 858, N, 176), sillf=(0, 690, N, 64))       # boards of the shared oak sheet, 742 texels = 1 m
AMBER = dict(amber=(0, 0, N, N))                              # GlazingAmber of the project: the game lights it at night
IRON = dict(pipe0=(1560, 1530, 413, 462), pipe1=(60, 880, 413, 727), pipe2=(700, 90, 413, 727), pipe3=(1180, 760, 413, 505))      # lengths of the stove pipe on the shared iron sheet, 742 texels = 1 m
PROJECT = dict(AMBER="GlazingAmber", OAK="Oak", IRON="Iron")   # sets that are materials of the project, nothing of mine
SETS = dict(OUTSIDE=OUTSIDE, AMBER=AMBER, OAK=OAK, IRON=IRON, BOARDS=BOARDS, PROPS=PROPS, CLOTH=CLOTH, GRIME=GRIME, GLASS=GLASS)
OF = {c: s for s, t in SETS.items() for c in t}

def uv(cell, u, v):
    """u from the left, v from the bottom of the cell, both 0..1; Blender and Unity count v from the bottom"""
    x, y, w, h = SETS[OF[cell]][cell]; return ((x + .5 + u * (w - 1)) / N, 1 - (y + .5 + (1 - v) * (h - 1)) / N)
if __name__ == "__main__":
    for s, t in SETS.items(): print(s, "%.0f %%" % (100 * sum(w * h for _, _, w, h in t.values()) / N / N), {k: v for k, v in t.items() if s != "BOARDS"})
