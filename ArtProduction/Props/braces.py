"""DH_BRACES_V01: two planks nailed crosswise on the inner side of the cabin door, held by four iron straps. Pivot: the middle of the lower edge of the leaf,
z = 0 is the foremost point of the leaf (its knob), as Brace() in the scenery puts it. The leaf (DH_CABIN_DOOR_V01) is 1.657 x 2.264 m, its two
cross ledges sit at 0.323 and 1.937 m and their face lies 0.053 m behind z = 0: there the planks rest."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

LEDGE = .053                                     # here +Y is into the door
LOW, HIGH, HALF = .323, 1.937, .600
RUN = math.hypot(2 * HALF, HIGH - LOW); ANGLE = math.degrees(math.atan2(HIGH - LOW, 2 * HALF)); MID = (HIGH + LOW) / 2; T1, T2 = .033, .034


def plank(p, name, side, y, w, thick):
    """side +1 rises to the right; y: where its back lies"""
    r = random.Random(seed(name)); a, b = RUN / 2 + .105, w / 2; j = lambda: r.uniform(-.004, .004); lo = [(-a + .006, -b), (-a / 3, -b + j()), (a / 3, -b + j()), (a, -b)]; hi = [(-a - .018, b), (-a / 3, b + j()), (a / 3, b + j()), (a + .024 * side, b)]; first = None
    with p.at((0, y, MID), (90, 0, 0)), p.at((0, 0, 0), (0, 0, ANGLE * side)):
        for k in range(3):        # one plank, three pieces in the picture
            q = plate(p, f"{name} {k}", [lo[k], lo[k + 1], hi[k + 1], hi[k]], thick, "plank", back=p.lod == 0, smooth=35, gaps={0: (1,), 1: (1, 3), 2: (3,)}[k]); q.weak = {1: .30, 2: .9}; first = first or q
            q.loc = [x - q.off + first.off for x in q.loc]; q.off, q.rnd = first.off, first.rnd


def strap(p, name, side, end, back, front):
    """flat iron across a plank near its end, down to the ledge on both sides"""
    d = RUN / 2 - .020; w = .073
    with p.at((0, 0, MID), (90, 0, 0)), p.at((0, 0, 0), (0, 0, ANGLE * side)), p.at((end * d, 0, 0), (0, 0, -4 * end * side)):
        lo, hi = -back + .0026, -front + .0028; q = [(0, -.118, lo), (0, -w - .006, lo), (0, -w + .002, hi), (0, w - .002, hi), (0, w + .006, lo), (0, .118, lo)]
        sweep(p, name, q, rect(.0052, .044, .001) if p.lod == 0 else rect(.0052, .044), "iron", up=(1, 0, 0), smooth=25, dens=1.2, share="strap" if side > 0 else "strap low")
        if p.lod == 0:
            for i, (x, y) in enumerate(((-.010, -.102), (.009, .101), (.008, -.030), (-.009, .034))): nail(p, f"{name} nail{i}", (x, y, (lo if abs(y) > .08 else hi) + .0026), (0, 0, 20 * i), .0088, .0052, "iron", "bolt", 6)


def build(p):
    plank(p, "under", -1, LEDGE, .146, T1); plank(p, "over", 1, LEDGE - T1, .138, T2); f1, f2 = LEDGE - T1, LEDGE - T1 - T2
    if p.lod < 2:
        # blocks under the ends of the upper plank
        for e in (-1, 1): box(p, f"block{e}", (.215, T1, .128), (e * HALF, LEDGE - T1 / 2, MID + e * (HIGH - LOW) / 2), (0, [-7, 5][e > 0], 0), "plank", .003, "y+", "x", share=f"block{e}", dens=.9)
        for s, back, front in ((-1, LEDGE, f1), (1, LEDGE, f2)):
            for e in (-1, 1): strap(p, f"strap{s}{e}", s, e, back, front)
        # the plate over the crossing, four bolts
        with p.at((0, f2, MID), (90, 0, 0)), p.at((0, 0, 0), (0, 0, 45 + 3)):
            box(p, "cross plate", (.120, .120, .0050), (0, 0, .0025), mat="iron", c=.0014, skip="z-", dens=1.3)
            for i, (x, y) in enumerate(((-.040, -.040), (.040, -.040), (.040, .040), (-.040, .040))):
                if p.lod == 0: lathe(p, f"cross bolt{i}", [(.0125, 0), (.0118, .0035), (.0078, .0070), (0, .0082)], 9, "iron", (x, y, .0050), share="cross bolt", smooth=70, dens=1.4)
    if p.lod == 0:
        r = random.Random(3)
        for s, y in ((-1, f1), (1, f2)):
            with p.at((0, y, MID), (90, 0, 0)), p.at((0, 0, 0), (0, 0, ANGLE * s)):
                for e in (-1, 1):
                    for k in range(3): nail(p, f"nail{s}{e}{k}", (e * (RUN / 2 + .062 + r.uniform(-.012, .012)), -.044 + .044 * k + r.uniform(-.006, .006), 0), (r.uniform(-9, 9), r.uniform(-9, 9), 0), .0062, .0034, "iron", "nail", 6)
                # one went in crooked and was beaten flat
                if s > 0: sweep(p, "bent nail", [(-.42, .012, -.002), (-.42, .012, .009), (-.412, .020, .0125), (-.392, .038, .0060)], round_(.0024, 5), "iron", caps=(0, 1), smooth=80); nail(p, "bent head", (-.391, .039, .0058), (35, 20, 0), .0060, .0028, "iron", "nail", 6)


def planks(t):
    k = wood(t, "#A98B62", "#6E5237", "#8D887B", .30, None, 0, .9, ring=.0095, stain=.9, saw=1.4); n = t.noise(t.pos, 5, 4); f = t.noise(t.pos, 40, 5)
    k["color"] = t.mix(t.step(n + f * .25, .52, .85) * .45, k["color"], hx("#4A3626")); return k


p = Prop("DH_BRACES_V01"); p.mats = {"plank": planks, "iron": lambda t: iron(t, ("#2C3031", "#4B5152"), .52, 0, 1.4, .38, 0, 1.2)}
SHOTS = {"front day": dict(eye=(.25, -2.6, 1.55), at=(0, 0, 1.10), fov=52), "near day": dict(eye=(.55, -.95, 1.45), at=(.10, 0, 1.20), fov=48), "strap day": dict(eye=(-.25, -.75, 2.05), at=(-.52, 0, 1.86), fov=36),
         "near torch": dict(eye=(.10, -1.6, 1.62), at=(0, 0, 1.15), fov=58, light="torch"), "5m torch": dict(eye=(1.0, -4.8, 1.62), at=(0, 0, 1.1), fov=32, light="torch"), "5m day": dict(eye=(1.0, -4.8, 1.62), at=(0, 0, 1.1), fov=32),
         "tier1": dict(eye=(.25, -2.6, 1.55), at=(0, 0, 1.10), fov=52, lod=1), "tier2": dict(eye=(.25, -2.6, 1.55), at=(0, 0, 1.10), fov=52, lod=2)}
if __name__ == "__main__": run(p, build, "Braces", SHOTS)
