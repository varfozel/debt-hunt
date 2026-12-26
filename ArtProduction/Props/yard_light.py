"""DH_YARD_LIGHT_V01: an old flood lamp, 0.35 m across, light leaves along +Z of Unity (here +Y). The scenery hangs it 0.12 m off the gable and lets it
look 27.5 degrees down (LookRotation(0, -.52, 1)); the bracket is bent for exactly that, so its plate lies flat on the wall. Child Glass has an own material that can glow."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

DOWN = math.atan2(.52, 1.0); OUT_, UPW = V((0, cos(DOWN), sin(DOWN))), V((0, -sin(DOWN), cos(DOWN)))      # away from the wall, up along the wall
WALL = -.12
on_wall = lambda x, up, out=0.0: V((x, 0, 0)) + OUT_ * (WALL + out) + UPW * up
TX, TY = .190, .030                         # where the lamp turns in its fork


def build(p):
    seg = p.q(24, 12, 7)
    # the bowl: out of a flat sheet pressed over a form, white inside
    outer = [(0, -.0980), (.0300, -.0970), (.0520, -.0900), (.0560, -.0780), (.0640, -.0720), (.0960, -.0500), (.1230, -.0220), (.1440, .0100), (.1590, .0450), (.1680, .0780), (.1720, .0800), (.1760, .0840), (.1760, .1040), (.1735, .1070), (.1620, .1070), (.1600, .1040), (.1600, .0965)]
    if p.lod == 1: outer = [(0, -.098), (.054, -.090), (.098, -.050), (.144, .010), (.168, .078), (.176, .084), (.176, .106), (.160, .105)]
    if p.lod == 2: outer = [(0, -.095), (.100, -.050), (.176, .080), (.176, .106)]
    lathe(p, "bowl", outer, seg, "enamel", (0, 0, 0), (-90, 0, 0), smooth=42, share="bowl", own=p.lod == 2, dens=p.q(1, 1, .5))
    if p.lod < 2:
        # the visor against the rain
        n = p.q(9, 5); w = 1.24; v = [(.1775 * sin(-w + 2 * w * i / (n - 1)), .0860, .1775 * cos(-w + 2 * w * i / (n - 1))) for i in range(n)]
        for i in range(n): x, y, z = v[i]; k = abs(-1 + 2 * i / (n - 1)); v.append((x, .0860 + .078 * (1 - k ** 3 * .75), z + .004))
        f = [[i, i + 1, n + i + 1, n + i] for i in range(n - 1)]; solid(p, "visor", v, f, "enamel", smooth=60, flat=89, dens=.9); solid(p, "visor under", [(x * .992, y, z * .992) for x, y, z in v], [q[::-1] for q in f], "mirror", smooth=60, flat=89, dens=.45)
        if p.lod == 0: solid(p, "visor edge", v[n:] + [(x * .992, y, z * .992) for x, y, z in v[n:]], [[i, i + 1, n + i + 1, n + i] for i in range(n - 1)], "enamel", smooth=60, flat=89, dens=1.2)
    # the fork: a flat bar bent twice, screwed to the wall behind the lamp
    A = [V((TX, TY, 0)), V((TX + .001, TY, 0)) - OUT_ * .055 + UPW * .006, on_wall(TX, .012, .026), on_wall(TX - .012, .012, .0090), on_wall(TX - .040, .012, .0045)]
    P = [V((TX, TY, 0)) + OUT_ * .016 - UPW * .002] + A + [V((-q.x, q.y, q.z)) for q in A[::-1]] + [V((-TX, TY, 0)) + OUT_ * .016 - UPW * .002]
    if p.lod == 1: P = [P[0], P[3], P[5], P[6], P[8], P[11]]
    if p.lod == 2: P = [P[0], P[4], P[7], P[11]]
    sweep(p, "fork", P, rect(.0055, .034, .0012 if p.lod == 0 else 0), "iron", up=tuple(UPW), smooth=35, dens=1.1)
    if p.lod < 2:
        for s in (-1, 1): lathe(p, f"pivot{s}", [(0, -.0130), (.0060, -.0130), (.0060, .0040), (.0170, .0048), (.0185, .0080), (.0170, .0140), (.0080, .0165), (0, .0168)] if p.lod == 0 else [(.006, -.013), (.0175, .005), (.016, .015), (0, .0165)], p.q(9, 5), "iron", (s * TX, TY, 0), (0, 90 * s, 0), share="pivot", smooth=35)
        # wooden block on the logs, junction box, cable
        with p.at(tuple(on_wall(0, 0)), (math.degrees(DOWN), 0, 0)):
            box(p, "block", (.300, .0560, .090), (0, -.0270, .012), mat="wood", c=.005, skip="y-", grain="x", dens=.9)
            box(p, "junction", (.066, .040, .066), (.098, .0200, .100), mat="iron", c=.006, skip="y-", dens=1.1); box(p, "junction lid", (.058, .004, .058), (.098, .0415, .100), mat="iron", c=.0015, skip="y-", dens=1.1)
            box(p, "junction board", (.088, .030, .092), (.098, -.0140, .100), mat="wood", c=.004, skip="y-", grain="z", dens=.8)
        C = [V((.0, -.0940, .0)), V((.004, -.1020, -.002)) + OUT_ * -.004 + UPW * -.012, V((.026, 0, 0)) + OUT_ * -.090 + UPW * -.052, V((.060, 0, 0)) + OUT_ * -.094 + UPW * -.066, V((.092, 0, 0)) + OUT_ * -.098 + UPW * -.020, on_wall(.098, .068, .020)]
        # a loop below, so that the rain drips off
        n = p.q(12, 5); Q = []
        for i in range(n):
            t = i / (n - 1) * (len(C) - 1); k = min(int(t), len(C) - 2); u = t - k; q0, q1, q2, q3 = C[max(0, k - 1)], C[k], C[k + 1], C[min(len(C) - 1, k + 2)]
            Q.append(.5 * (2 * q1 + (q2 - q0) * u + (2 * q0 - 5 * q1 + 4 * q2 - q3) * u * u + (3 * q1 - q0 - 3 * q2 + q3) * u ** 3))
        sweep(p, "cable", Q, round_(.0056, p.q(6, 3)), "cable", smooth=80, caps=(0, 0))
        lathe(p, "gland", [(.0150, -.0060), (.0150, .0080), (.0110, .0110), (.0110, .0200), (0, .0210)] if p.lod == 0 else [(.015, -.006), (.012, .02), (0, .021)], p.q(8, 5), "iron", (0, -.0940, .0), (90, 0, 0), smooth=35)
    if p.lod == 0:
        with p.at(tuple(on_wall(0, 0)), (math.degrees(DOWN), 0, 0)):
            for i, x in enumerate((-.112, -.045, .045, .112)): nail(p, f"bolt{i}", (x, .0072, .012), (-90, 0, 0), .0085, .0055, "iron", "bolt", 6)
        # the ring that holds the glass, with three clamps
        for i in range(3):
            a = tau * i / 3 + pi / 2 + .5
            with p.at((0, 0, 0), (0, -math.degrees(a), 0)): box(p, f"clamp{i}", (.0110, .0330, .0190), (.1810, .0960, 0), mat="iron", c=.002, share="clamp"); nail(p, f"wing{i}", (.1868, .0960, 0), (0, 90, 0), .0060, .0095, "iron", "bolt", 6)
        # wire guard
        for i, x in enumerate((-.105, -.035, .035, .105)):
            z = sqrt(.1700 ** 2 - x * x); sweep(p, f"guard{i}", [(x, .1040, -z), (x, .1290, -z * .82), (x, .1390, 0), (x, .1290, z * .82), (x, .1040, z)], round_(.0024, 4), "iron", share=f"guard{i}", caps=(0, 0), smooth=80)
        sweep(p, "guard across", [(-.170, .1040, 0), (-.139, .1340, 0), (0, .1440, 0), (.139, .1340, 0), (.170, .1040, 0)], round_(.0024, 4), "iron", caps=(0, 0), smooth=80)
    with p.group("Glass", pivot=(0, .100, 0)):
        lathe(p, "glass", [(.1605, .0980), (.1300, .1050), (.0800, .1115), (0, .1145)] if p.lod == 0 else [(.1605, .098), (.080, .111), (0, .114)] if p.lod == 1 else [(.165, .1065), (0, .110)], seg, "glass", (0, 0, 0), (-90, 0, 0), smooth=80, dens=1.0, share="glass", flat=1.0)


def enamel(t): return paint(t, "#4A5A3E", "#6B7476", .54, .60, .62, .42, 1.6)


def mirror(t):
    n, f = t.noise(t.pos, 14, 5), t.noise(t.pos, 80, 4); c = t.mix(n, hx("#B9B7A8"), hx("#DAD8CA")); c = t.mix(t.step(n + f * .35, .62, .9) * .7, c, hx("#8A6A48")); return Skin(color=c, metal=0.0, rough=.38, h=n * .0004, bev=.001)


def glass(t):
    """ribbed glass; it glows where the bulb sits behind it"""
    x, y, z = t.xyz(t.pos); n, f = t.noise(t.pos, 18, 5), t.noise(t.pos, 90, 4); r = t.vec("LENGTH", t.join(x, z, 0.0)); rib = ((x / .0105 * tau).sin() + 1.0) * .5
    dirt_ = t.step(n * .7 + f * .25 + t.step(z, -.05, -.17) * .30 + t.step(r, .12, .165) * .25, .52, .85); c = t.mix(rib * .5, hx("#7F8A84"), hx("#AEB8B0")); c = t.mix(dirt_ * .8, c, hx("#3C3524"))
    hot = t.step(r, .165, .0) ** 1.6; g = (t.lerp(hot, .42, 1.0) * t.lerp(rib, .72, 1.0) * t.lerp(dirt_, 1.0, .35)).sat(); k = Skin(color=c, metal=0.0, rough=t.lerp(dirt_, .10, .55), h=rib * .0012, bev=.0008)
    k["glow"] = t.dim(t.mix(hot, hx("#F0C684"), hx("#FFF3D8")), g); return k


p = Prop("DH_YARD_LIGHT_V01"); p.lit = 0
p.mats = {"enamel": enamel, "mirror": mirror, "iron": lambda t: iron(t, ("#2A2E2F", "#4A5051"), .60, 0, .8, .42), "wood": lambda t: wood(t, "#7E6448", "#46372B", "#77756D", .62, None, .15, .7), "cable": plain("#1B1A18", 0, .72, .3, .0003), "glass": glass}
WALL_UP = dict(off=(0, 0, 2.4))
SHOTS = {"near day": dict(eye=(.52, .95, 2.35), at=(0, 0, 2.40), fov=30, **WALL_UP), "below day": dict(eye=(-.35, .80, 1.90), at=(0, 0, 2.40), fov=34, **WALL_UP), "side day": dict(eye=(1.0, .05, 2.45), at=(0, .02, 2.40), fov=30, **WALL_UP), "back day": dict(eye=(.55, -.75, 2.75), at=(0, -.03, 2.40), fov=34, **WALL_UP),
         "near torch": dict(eye=(.40, 1.3, 1.62), at=(0, 0, 2.40), fov=32, light="torch", **WALL_UP), "5m day": dict(eye=(1.2, 4.6, 1.62), at=(0, 0, 2.4), fov=14, **WALL_UP), "5m torch": dict(eye=(1.2, 4.6, 1.62), at=(0, 0, 2.4), fov=14, light="torch", **WALL_UP),
         "tier1": dict(eye=(.52, .95, 2.35), at=(0, 0, 2.40), fov=30, lod=1, **WALL_UP), "tier2": dict(eye=(.52, .95, 2.35), at=(0, 0, 2.40), fov=30, lod=2, **WALL_UP)}
if __name__ == "__main__": run(p, build, "YardLight", SHOTS)
