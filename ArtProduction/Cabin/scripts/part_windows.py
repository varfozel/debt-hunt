PANES = (("right", 3.2035, None), ("left", -3.2035, None), ("fright", None, 1), ("fleft", None, -1))

def windows():
    """dark old glass on the room side, a few millimetres in front of the painted amber panes that glow for the people outside"""
    for name, x, side in PANES:
        p = piece("glass_" + name, "Windows", far=2)
        r = rng(len(name) * 7 + 1)
        cu = ((0, .319), (.348, .652), (.681, 1))
        cv = ((0, .481), (.519, 1))
        y0, h, w = 1.231, .942, .94
        e = .003
        for a, b in cu:
            for c, d in cv:
                a1, b1, c1, d1 = a - e, b + e, c - e, d + e
                t = r.normal(0, .006, 2)
                q = []
                uv = []
                for u, v in ((a1, c1), (b1, c1), (b1, d1), (a1, d1)):
                    s = u if name in ("right", "fleft") else 1 - u
                    uv.append(cuv("pane", min(max(s * (.93 if name == "fright" else 1), 0), 1), min(max(v, 0), 1)))
                    if x is not None:
                        q.append((x, y0 + v * h, (.47 - u * w) * (1 if x > 0 else -1)))
                    else: q.append((side * 2.024 + (.5 - u) * w, y0 + v * h, -2.5595))
                N_ = V(-np.sign(x), t[0], t[1]) if x is not None else V(t[0], t[1], 1)
                p.poly(q, uv, V(-np.sign(x), 0, 0) if x is not None else V(0, 0, 1), np.tile(unit(N_), (4, 1)), "pane")
