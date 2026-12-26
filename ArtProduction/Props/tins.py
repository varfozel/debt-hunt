"""DH_TINS_V01: seven empty tins on three metres of thin wire, an alarm for poor people. Both ends at x = +/-1.5 m in the height of the pivot,
the middle hangs 0.12 m lower. To shake it turn the whole prop a few degrees around X: it swings around the line between its ends."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from propkit import *

SAG = .12
line = lambda x: -SAG * (1 - (x / 1.5) ** 2)
# x, kind, how far below the wire the loop ends, lean to the side, lean to the front, turn
TINS = [(-1.235, "tall", .030, 9, -6, 20), (-.815, "wide", .044, -7, 10, 200), (-.430, "low", .026, 18, 4, 90), (.015, "tall", .050, -12, -8, 310), (.395, "wide", .030, 6, -11, 60), (.850, "tall", .036, -16, 6, 150), (1.225, "low", .046, 10, -9, 250)]
SIZE = {"tall": (.0365, .1080), "wide": (.0495, .1160), "low": (.0430, .0520)}


def tin(p, i, x, kind, drop, lean, tip, spin):
    r, h = SIZE[kind]; z = line(x) - drop; dent = random.Random(i + 40)
    with p.at((x, 0, z), (tip, lean, spin)):
        # hangs with the closed end up; open below, so one sees into it from the ground
        if p.lod == 0: P = [(0, -.0030), (r * .945, -.0035), (r * .945, -h * .25), (r * .945, -h * .50), (r * .945, -h * .75), (r * .950, -h + .006), (r * .975, -h + .0005), (r * 1.032, -h), (r * 1.040, -h + .0030), (r, -h + .0055), (r, -h * .75), (r, -h * .50), (r, -h * .25), (r, -.0055), (r * 1.040, -.0030), (r * 1.032, 0), (r * .955, -.0002), (r * .945, -.0022), (0, -.0018)]
        elif p.lod == 1: P = [(0, -.004), (r * .95, -.004), (r * .97, -h), (r * 1.03, -h), (r, -.003), (0, 0)]
        else: P = [(r, -h), (r, 0), (0, 0)]
        n = p.q(12, 7, 4); k_ = p.q(6, 3); aux = [-1.0] * k_ + [q[1] / -h for q in P[k_:]] if p.lod < 2 else [1, 0, 0]
        s = lathe(p, f"tin{i}", P, n, "tin", smooth=40, dens=1, share=f"tin{i}", aux=aux, own=False)
        # kicked and squeezed
        a, k, zc = dent.uniform(0, tau), dent.uniform(.10, .30), -h * dent.uniform(.3, .75); D = V((cos(a), sin(a), 0)); m = s.M; q = m.inverted()
        def push(v):
            w = q @ v; e = V((w.x, w.y, 0)); g = max(0, e.normalized().dot(D)) if e.length > 1e-6 else 0; f = (g ** 4) * math.exp(-((w.z - zc) / (h * .30)) ** 2); return m @ V((w.x - D.x * f * r * k, w.y - D.y * f * r * k, w.z))
        s.bend(push)
        if p.lod == 0 and i in (0, 3, 4):        # the lid still hangs on a strip
            b = dent.uniform(0, tau)
            with p.at((r * .96 * cos(b), r * .96 * sin(b), -h + .001), (0, 0, math.degrees(b))), p.at((0, 0, 0), (0, dent.uniform(58, 80), 0)): solid(p, f"lid{i}", [(r * .93 * (1 - cos(tau * j / 12)) , r * .93 * sin(tau * j / 12), .0016 * sin(j * 2.1)) for j in range(12)] + [(r * .93, 0, -.0015)] + [(r * .93 * (1 - cos(tau * j / 12)), r * .93 * sin(tau * j / 12), .0016 * sin(j * 2.1) - .0014) for j in range(12)] + [(r * .93, 0, -.0029)], [[(j + 1) % 12, j, 12] for j in range(12)] + [[13 + j, 13 + (j + 1) % 12, 25] for j in range(12)], "lid", share="lid", smooth=70, flat=80)
        if p.lod < 2:        # the loop of thin wire through the closed end
            M_ = p.M.inverted(); top = M_ @ V((x, 0, line(x)))
            sweep(p, f"loop{i}", [(-.006, 0, -.006), (-.004, 0, .010), tuple(top + V((-.0015, .001, .0015))), (.0045, 0, .010), (.006, 0, -.006)] if p.lod == 0 else [(0, 0, -.004), tuple(top)], round_(.0011 if p.lod == 0 else .0018, 3), "wire", share="loop", caps=(0, 0), smooth=80)


def build(p):
    n = p.q(17, 7, 3); xs = [-1.5 + 3 * i / (n - 1) for i in range(n)]
    sweep(p, "wire", [(x, .0015 * sin(x * 9), line(x)) for x in xs], round_(p.q(.0016, .0024, .0042), p.q(4, 3, 3)), "wire", up=(0, 1, 0), caps=(0, 0), smooth=80, dens=1.6, tile=True)
    for i, q in enumerate(TINS): tin(p, i, *q)
    if p.lod == 0:
        for s in (-1, 1):        # twisted around itself where it leaves the post
            sweep(p, f"twist{s}", [(s * (1.497 - .0062 * j), .0032 * cos(j * 1.7), line(1.5 - .0062 * j) + .0032 * sin(j * 1.7)) for j in range(16)], round_(.0013, 3), "wire", share="twist", caps=(1, 1), smooth=80)


def tinplate(t):
    """printed tin: what is left of three kinds of labels, then bare metal, then rust. aux: 0 closed end, 1 open end, -1 inside"""
    P, L = t.pos, t.loc; n, m, f = t.noise(P, 24, 5), t.noise(L, 70, 5, .62), t.noise(L, 230, 3); ed, a, r = t.edge(.004), t.aux, t.rnd; inside = t.step(a, -.6, -.2, 1.0, 0.0)
    one = t.mix(t.step(r, .34, .36), hx("#A87B2C"), hx("#35605A")); one = t.mix(t.step(r, .66, .68), one, hx("#5C6E3A")); band = t.step(a, .30, .31) * t.step(a, .70, .71, 1.0, 0.0); thin = (t.step(a, .20, .205) * t.step(a, .235, .24, 1.0, 0.0) + t.step(a, .765, .77) * t.step(a, .80, .805, 1.0, 0.0)).sat()
    lab = t.mix(band, one, hx("#CDC4A8")); lab = t.mix(thin, lab, hx("#CDC4A8")); lab = t.mix(n * .5, lab, t.dim(lab, .55)); on = t.step(a, .075, .08) * t.step(a, .925, .93, 1.0, 0.0)
    worn = t.step(m * .70 + n * .42 + ed * .35, .60, .66); on = (on * worn.inv()).sat(); metal = t.mix(m, hx("#7C807C"), hx("#A5A89F"))
    rust = t.step(n * .62 + m * .45 + inside * .16 + t.step(a, .86, 1.0) * .10 + t.cavity(.02) * .15, .58, .68); rc = t.mix(f, hx("#4C2A1A"), hx("#9A5A30")); c = t.mix(on, metal, lab); c = t.mix(rust, c, rc); c = t.mix(inside * .55, c, hx("#1C130D"))
    bare = (rust.inv() * on.inv()).sat(); return Skin(color=c, metal=bare * .95, rough=t.lerp(rust, t.lerp(on, t.lerp(m, .26, .44), .50), .88), h=on * .00010 + rust * f * .0005 + m * .0003 - (t.step((a - .36).abs(), .022, .004) + t.step((a - .64).abs(), .022, .004)) * .0011, bev=.0010, reach=.06)


def lid(t):
    n, f = t.noise(t.pos, 40, 5), t.noise(t.loc, 190, 3); r = t.step(n + f * .2, .55, .68); return Skin(color=t.mix(r, t.mix(f, hx("#868A85"), hx("#AEB0A6")), t.mix(f, hx("#4C2A1A"), hx("#925530"))), metal=r.inv() * .95, rough=t.lerp(r, .32, .88), h=r * f * .0004, bev=.0005)


p = Prop("DH_TINS_V01"); p.mats = {"tin": tinplate, "lid": lid, "wire": lambda t: iron(t, ("#5A6060", "#8C9290"), .52, 0, 0, .42, 0, .5, .01)}
UP_ = dict(off=(0, 0, 1.3)); SHOTS = {"near day": dict(eye=(.35, -1.10, 1.25), at=(.05, 0, 1.12), fov=50, **UP_), "tins day": dict(eye=(-.85, -.62, 1.02), at=(-.65, 0, 1.13), fov=42, **UP_), "whole day": dict(eye=(.4, -2.6, 1.5), at=(0, 0, 1.1), fov=48, **UP_),
         "near torch": dict(eye=(.35, -1.2, 1.55), at=(.05, 0, 1.12), fov=52, light="torch", **UP_), "5m torch": dict(eye=(.8, -5, 1.62), at=(0, 0, 1.1), fov=30, light="torch", **UP_), "5m day": dict(eye=(.8, -5, 1.62), at=(0, 0, 1.1), fov=30, **UP_),
         "tier1": dict(eye=(.4, -2.6, 1.5), at=(0, 0, 1.1), fov=48, lod=1, **UP_), "tier2": dict(eye=(.4, -2.6, 1.5), at=(0, 0, 1.1), fov=48, lod=2, **UP_)}
if __name__ == "__main__": run(p, build, "Tins", SHOTS)
