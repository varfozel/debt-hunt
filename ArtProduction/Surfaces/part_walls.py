def interior():
    walls()
    windows()
    if "things" in globals(): things()
def walls():
    # --- wainscot: rear wall from the tin to the right corner, right wall from corner to corner -----------------
    p = piece("wain_rear", "Walls"); boards(p, (-1.235, 0, REAR), (1, 0, 0), (0, 0, -1), 4.325, 3, skip={31: 0., 32: .37}, pale=(27,)); wr = p
    p = piece("rail_rear", "Walls"); rail(p, (-1.25, 0, REAR), (1, 0, 0), (0, 0, -1), 4.34, 4); rr = p
    p = piece("skirt_rear", "Walls"); skirting(p, (-1.235, 0, REAR), (1, 0, 0), (0, 0, -1), 4.32, 5)
    p = piece("wain_right", "Walls"); boards(p, (RIGHT, 0, 2.436), (0, 0, -1), (-1, 0, 0), 4.85, 6, skip={25: 0., 26: .0, 27: .52, 45: .8}, pale=(38,)); wl = p
    p = piece("rail_right", "Walls"); rail(p, (RIGHT, 0, 2.42), (0, 0, -1), (-1, 0, 0), 4.85, 7)
    p = piece("skirt_right", "Walls"); skirting(p, (RIGHT, 0, 2.42), (0, 0, -1), (-1, 0, 0), 4.85, 8)
    # --- the leaking corner by the table was boarded up later -------------------------------------------------
    p = piece("repair", "Walls"); p.room = V(1, 0, 0); r = rng(9); y = 1.205
    for i, (z0, z1) in enumerate(((-2.44, -.70), (-2.30, -.665), (-2.41, -.69), (-2.22, -.70), (-2.43, -.66))):
        l = z1 - z0; a = .02 + .1 * r.random(); p.board((LEFT + .001, y, z0), (0, r.normal(0, .004), 1), (0, 1, 0), l, .134, .014, "pale%d" % (i % 4), (a, a + l / 2), (0, 1) if i % 2 else (1, 0), bevel=.003, bow=r.uniform(0, .004), seg=3); y += .134 + r.uniform(.002, .007)
    p = piece("repair_low", "Walls"); p.room = V(1, 0, 0)
    for i, (z0, z1, y) in enumerate(((-.30, 1.02, .16), (-.18, .93, .30))): p.board((LEFT + .001, y, z0), (0, .006 * (1 - 2 * i), 1), (0, 1, 0), z1 - z0, .132, .013, "pale%d" % (3 - i), (.3, .3 + (z1 - z0) / 2), (0, 1), bevel=.003, seg=2)
    # --- casing beside the door, clawed from the inside -----------------------------------------------------
    claw_casing()
    tight()
    joints()
def tight():
    """what keeps the daylight out: roofing felt between the two layers of roof boards, a threshold, rebates outside of the door (it opens inwards)"""
    p = piece("felt", "Shell", shadow=True); y = lambda x: 4.6047 - .4453 * abs(x) + .037
    for sx in (-1, 1): P = [(0, y(0), -3.12), (0, y(0), 3.12), (sx * 3.72, y(3.72), 3.12), (sx * 3.72, y(3.72), -3.12)]; q = [cuv("tar", a, b) for a, b in ((.44, .4), (.56, .4), (.56, .5), (.44, .5))]; p.poly(P, q, V(sx * .4, -1, 0), cell="tar")
    p = piece("threshold", "Shell", shadow=True); p.room = UPO_; n = 9 if DET == 0 else 3                          # hollow in the middle where everybody steps
    wear = lambda x: .097 - .011 * math.exp(-(x / .30) ** 4) - .0015 * math.sin(x * 23); X = np.linspace(-.828, .828, n * 2 + 1); Z0, Z1 = -2.716, -2.452
    prof = lambda x: [(Z0, .02), (Z0, wear(x) - .007), (Z0 + .009, wear(x)), (Z1 - .022, wear(x) - .001), (Z1 - .008, wear(x) - .008), (Z1, wear(x) - .026), (Z1, .012)]; d = np.r_[0, np.cumsum([math.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(prof(0)[1:], prof(0)[2:-1])])]; d /= d[-1]
    for i in range(len(X) - 1):
        a, b = prof(X[i]), prof(X[i + 1]); u = [.12 + (x + .828) / 2.76 for x in (X[i], X[i + 1])]
        for k in range(len(a) - 1): c, v = ("sillf", ((.02, .95), (.05, .98))[k > 0]) if k in (0, len(a) - 2) else ("sill", (.02 + .96 * d[k - 1], .02 + .96 * d[k])); nn = unit(V(0, a[k + 1][0] - a[k][0], -(a[k + 1][1] - a[k][1]))); p.poly([(X[i], a[k][1], a[k][0]), (X[i + 1], b[k][1], b[k][0]), (X[i + 1], b[k + 1][1], b[k + 1][0]), (X[i], a[k + 1][1], a[k + 1][0])], [cuv(c, u[0], v[0]), cuv(c, u[1], v[0]), cuv(c, u[1], v[1]), cuv(c, u[0], v[1])], nn, np.full((4, 3), np.nan), cell=c)
    p.angle = 50; p = piece("stops", "Shell", far=1); p.room = V(0, 0, -1)
    for sx in (-1, 1): p.board((sx * .736, .096, -2.6605), UPO_, (sx, 0, 0), 2.10, .060, .020, "batten", (.02, .98), (0, 1) if sx > 0 else (1, 0), bevel=.002)
    p.board((-.736, 2.160, -2.6605), (1, 0, 0), UPO_, 1.472, .045, .020, "batten", (.1, .85), (0, 1), bevel=.002)
UPO_ = np.array([0, 1., 0])
def joints():
    """what one sees between the old boards: dirt and old oakum 4 mm down. The bare cracks were 2 to 4 cm deep and black; a black line that is thinner than a pixel breaks up into dashes."""
    if DET: return
    p = piece("joints", "Shell", far=0, angle=180); q0 = Skin(); n0 = 0
    for names, ax, core, to, lime in ((("SideBay",), 0, -3.128, -3.116, 0), (("SideBay",), 0, 3.128, 3.116, 0), (("Wall_Back",), 2, 2.484, 2.4515, 1), (("Gable_Back",), 2, 2.487, 2.4615, 0), (("FrontBay",), 2, -2.484, -2.4725, 0), (("Gable_Front",), 2, -2.467, -2.4565, 0), (("Wall_Front_Header",), 2, -2.4837, -2.4515, 0)):
        s = -math.copysign(1, core); t, n = Skin().base(names, lambda c, n: (n[:, ax] * s > .97) & (np.abs(c[:, ax] - core) < .003)).all(); t = t.copy(); t[:, :, ax] = to; k = 2 - ax; n0 += len(t)              # the flat back of the wall, moved up behind the boards
        for q in t: p.poly(q, [cuv("dust", (.53 if lime else .02) + .45 * float(np.clip((x[k] + 3.2) / 6.4, 0, 1)), float(np.clip(x[1] / 4.7, .01, .99))) for x in q], n[0], cell="dust")
    y = lambda x: 4.6047 - .4453 * abs(x) + .005
    for sx in (-1, 1): p.poly([(0, y(0), -2.52), (0, y(0), 2.52), (sx * 3.16, y(3.16), 2.52), (sx * 3.16, y(3.16), -2.52)], [cuv("dust", a, b) for a, b in ((.02, .98), (.45, .98), (.45, .02), (.02, .02))], V(sx * .4, -1, 0), cell="dust")
    print("JOINTS", n0, "triangles behind the walls")
def claw_casing():
    p = piece("casing", "Door", far=1); d = np.load(WORK + "/tex/claws.npy") if os.path.exists(WORK + "/tex/claws.npy") else np.zeros((128, 2048)); h, w = d.shape; W, H, T = .124, 2.0, .016; x0 = -.956; y1 = 2.135; z = FRONT + .0005
    p.room = V(0, 0, 1); lo, hi = .26, .74                                                  # the clawed stretch gets real grooves, the rest is a plain board
    def flat(a, b): p.board((x0, y1 - b * H, z), (0, 1, 0), (1, 0, 0), (b - a) * H, W, T, "casing", (b, a), (1, 0), bevel=.003, ends=(a == 0 or b == 1))
    flat(0, lo); flat(hi, 1)
    nu, nv = (26, 150) if DET == 0 else (3, 8); us = np.linspace(0, 1, nu + 1); vs = np.linspace(lo, hi, nv + 1); v, uv = [], []
    for a in vs:
        for u in us:
            row, c = int(np.clip((1 - u) * (h - 1), 0, h - 1)), int(np.clip(a * (w - 1), 0, w - 1)); g = float(d[max(row - 1, 0):row + 2, max(c - 3, 0):c + 4].mean()) if DET == 0 else 0; e = .003 * (max(0, 1 - min(u, 1 - u) * W / .003)) ** 2
            v.append((x0 + W * u, y1 - a * H, z + T - e - g * .95)); uv.append(cuv("casing", a, 1 - (1 - u)))
    t = []
    for j in range(nv):
        for i in range(nu): q = j * (nu + 1) + i; b = q + nu + 1; t += [(q, q + 1, b), (q + 1, b + 1, b)]
    t = np.array(t); v = np.array(v); c = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]).sum(0); t = t if c[2] > 0 else t[:, [0, 2, 1]]; p.add(v, uv, t, None, "casing"); p.angle = 75
    for u, sd in ((0, -1), (1, 1)): x = x0 + W * u; p.poly([(x, y1 - lo * H, z), (x, y1 - hi * H, z), (x, y1 - hi * H, z + T - .003), (x, y1 - lo * H, z + T - .003)], [cuv("edge", .1, 0), cuv("edge", .58, 0), cuv("edge", .58, 1), cuv("edge", .1, 1)], (sd, 0, 0), cell="edge")
