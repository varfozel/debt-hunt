"""Hands, wood, iron, paper. A blow is a contact pulse that rings the modes of a body; what is dragged sticks and slips."""
from dsp import *
from wolf import thud, leaves, growl
from machines import creak
from human import cloth


def board(r, lo, hi, m, eta=.05, tilt=-.4, cap=.35):
    """modes of a plank or a sheet: uneven, the higher the shorter. wood eats its own sound, steel keeps it"""
    k, c = (2.4, .5) if eta >= .02 else (1.7, .75)
    f = lo*(hi/lo)**(np.clip(np.arange(m)+r.uniform(-.35, .35, m), 0, m)/(m-1))
    return f, np.minimum(2.2/(f*eta*k), cap*c), (f/f[0])**tilt*r.uniform(.4, 1.2, m)


def rod(r, f1, m=9, t=.5, tilt=-.25):
    """iron bar, free ends: partials far apart"""
    f = f1*np.array([1, 2.757, 5.404, 8.933, 13.34, 18.64, 24.8, 31.9, 39.8, 48.7])[:m]*r.uniform(.985, 1.015, m)
    return f, .62*t*(f/f[0])**-.35, (f/f[0])**tilt*r.uniform(.5, 1.1, m)


def dense(body, r, m=90, keep=.55, top=15000):
    """a real plank has hundreds of modes, not twelve: the few that carry the pitch stand in a crowd"""
    f, t, a = (np.asarray(v, float) for v in body)
    lo, hi = f.min()*.85, min(f.max()*2.2, top)
    g = lo*(hi/lo)**np.sort(r.random(m))
    at = lambda v: np.exp(np.interp(np.log(g), np.log(f), np.log(np.maximum(v, 1e-4))))
    return np.r_[f, g], np.r_[t*.85, at(t)*r.uniform(.35, 1.05, m)], np.r_[a*keep,
        at(a)*r.rayleigh(.8, m)*np.sqrt(len(f)/m)*np.minimum(1, (f.max()/g)**1.3)*r.choice([-1, 1], m)]


def blow(r, body, width, T=.5, rough=.25, crowd=90, skin=1.):
    """contact time decides how bright it is: half a millisecond for iron, fifteen for a shoulder. Nothing touches only once"""
    n = N(T)
    x = np.zeros(n+N(.05))
    k = max(3, N(width))
    h = np.hanning(k+2)[1:-1]
    for t, g in [(0, 1.)]+[(r.uniform(.4, 2.6)*width+r.uniform(0, .004), r.uniform(.08, .38)) for _ in range(4)]:
        put(x, h*(1+rough*r.standard_normal(k)), t, g)
    x = x[:n]
    y = k1(modes(x, *(dense(body, r, crowd) if crowd else body)))
    e = np.exp(-np.arange(n)/(SR*(.0022+width*.8)))
    return k1(y+.20*skin/(1+width/.004)*k1(bp(white(n, r), 500, 7500, 1)*e))


def crack(r, lo=420, hi=5200, T=.3, width=.02, k=14, eta=.035, edge=.35):
    """fibres part one after another: a few big, many small, each of them torn, not struck"""
    n = N(T)
    x = np.zeros(n)
    k = int(k*1.6)+2
    at = np.minimum((r.gamma(1.1, width/2, k)*SR).astype(int), n-3)
    at[0] = 0
    a = r.pareto(1.2, k).clip(0, 9)+.25
    np.add.at(x, at, a*r.choice([-1, 1], k))
    y = k1(modes(x, *dense(board(r, lo, hi, 14, max(eta, .06), -.1, .10), r, 70, .4)))
    e = conv(np.abs(x), np.exp(-np.arange(N(.02))/(SR*.0024)))[:n]
    return k1(.75*y+(.55+edge)*k1(bp(white(n, r), 900, 9500, 1)*e))


def seq(T, *items):
    y = zeros(T)
    for x, t, g in items:
        put(y, x, t, g)
    return y


def done(x, r, T, place=None, g=.1, a=.0008, b=.12):
    return fade(wet(x, place if place is not None else room(r, .4, .24), g)[:N(T)], a, b)


DOOR = lambda r: board(r, 62*r.uniform(.95, 1.05), 2600, 20, .05, -.45, .30)
LATCH = lambda r: board(r, 900, 8200, 16, .016, -.05, .10)


def squeal(T, r, f, env, wood=.0, bright=1.):
    f = arr(f, N(T))*np.exp(.10*wander(N(T), 23, r))
    """iron hinge, dry: the slip locks to a note and slides with the speed"""
    a = creak(T, f, r, np.array([540, 910, 1340, 1980, 2750, 3900])*r.uniform(.94, 1.06),
        [.05, .045, .035, .028, .02, .012], [.8, 1, .9, .7*bright, .5*bright, .25*bright], env, .035)
    return k1(k1(a)+wood*k1(creak(T, arr(f, N(T))*.5, r, [96, 178, 262, 395, 610, 930],
        [.09, .08, .07, .05, .035, .02], [.6, 1, .9, .7, .5, .3], env, .10)))


def door(i):
    r = rng(1000+i)
    p = [dict(d=.85, f=[(0, 90), (.25, 260), (.5, 210), (.85, 110)], g=.42),
        dict(d=.62, f=[(0, 150), (.2, 330), (.62, 190)], g=.34),
        dict(d=1.05, f=[(0, 46), (.35, 120), (.6, 250), (1.05, 70)], g=.45),
        dict(d=.7, f=[(0, 210), (.3, 170), (.7, 85)], g=.3)][i-1]
    d = p['d']
    n = N(d)
    f = curve(p['f'], n, log=True)*np.exp(.1*wander(n, 6, r))
    e = curve([(0, 0), (d*.18, .8), (d*.45, 1), (d*.8, .5), (d, 0)], n)*np.clip(1+.55*wander(n, 7, r), .05, 2)
    y = zeros(d+1.3)
    put(y, blow(r, LATCH(r), .0007), .01, .30)
    put(y, blow(r, LATCH(r), .0009), .07+.02*r.random(), .42)
    put(y, blow(r, DOOR(r), .006), .085, .28)
    put(y, squeal(d, r, f, e, .8), .13, p['g'])
    put(y, k1(lp(white(n, r), 420, 1)*e), .13, .10)
    t = .13+d*.97
    put(y, blow(r, DOOR(r), .012, .7), t, 1.)
    put(y, blow(r, LATCH(r), .0009), t+.012, .22)
    put(y, blow(r, DOOR(r), .009, .5), t+.11+.03*r.random(), .28)
    put(y, blow(r, LATCH(r), .0008), t+.13, .12)
    return done(y, r, t+.75, g=.12)


def door_hit(i):
    """a quarter ton of shoulder against planks"""
    r = rng(1010+i)
    y = zeros(2.6)
    s = .012
    body = DOOR(r)
    put(y, blow(r, board(r, 44, 420, 9, .06, -.5, .4), .022, .9), s, 1.15)
    put(y, blow(r, body, .007, .9, .6), s, .95)
    n = N(.25)
    put(y, k1(lp(white(n, r), 900, 1)*expdec(n, .12)), s, .5)
    for t, g in zip(np.cumsum(r.uniform(.045, .10, 5))+.03, (.5, .34, .24, .15, .08)):
        put(y, blow(r, LATCH(r), .001), s+t, .36*g*r.uniform(.6, 1.3))
        put(y, blow(r, body, .005, .4), s+t+.004, .42*g)
    for t, g in ((.004+.01*r.random(), .62), (.09+.1*r.random(), .34 if i != 2 else .6), (.34+.2*r.random(), .22)):
        put(y, crack(r, 380, 4300, .3, .03), s+t, g)
    d = (.8, .55, 1.0, .7)[i-1]
    m = N(d)
    e = curve([(0, 0), (d*.12, 1), (d*.4, .55), (d*.7, .7), (d, 0)], m)*np.clip(1+.6*wander(m, 6, r), .05, 2)
    f = curve([(0, 70), (d*.3, 38), (d*.7, 24), (d, 13)], m, log=True)*np.exp(.12*wander(m, 5, r))
    st = creak(d, f, r, [84, 152, 247, 388, 575, 820, 1240, 1810], [.12, .1, .09, .07, .05, .04, .025, .015],
        [.7, 1, 1, .8, .7, .5, .35, .2], e, .12)
    put(y, k1(st), s+.12, .17)
    g = growl(.7, curve([(0, 84), (.2, 70), (.7, 48)], N(.7)), r, .8, .3, .4,
        curve([(0, .2), (.05, 1), (.35, .5), (.7, 0)], N(.7)), .2, .4, 24)
    put(y, lp(k1(g), 560, 2), s+.02, .24)
    put(y, leaves(.9, r, 90, 1500, 7000, np.exp(-np.arange(N(.9))/SR*4)), s+.05, .10)
    return done(drive(y*.75, 1.5, .06), r, 2.2, join(room(r, .8, .42), forest(r, .2, 1.2)*.45), .26, .001, .4)


def plank(r, big=1.):
    """a loose board lands and settles"""
    b = board(r, 120*r.uniform(.8, 1.5)/big, 3000, 12, .03, -.25, .2)
    y = zeros(.9)
    t, g = 0., 1.
    for j in range(r.integers(3, 6)):
        put(y, blow(r, b, .0016, .5), t, g)
        t += .19*g**.8*r.uniform(.6, 1.2)+.02
        g *= r.uniform(.35, .62)
    return y


def door_break(i):
    r = rng(1020+i)
    y = zeros(4.2)
    s = .015
    body = DOOR(r)
    put(y, blow(r, board(r, 38, 400, 9, .06, -.5, .5), .026, 1.1), s, 1.35)
    put(y, blow(r, body, .005, .9, .8), s, 1.)
    n = N(.5)
    put(y, k1(lp(white(n, r), 1600, 1)*expdec(n, .22)), s, .55)
    k = 46
    at = np.sort(np.r_[r.gamma(1.1, .07, k), .12+r.gamma(2., .13, k//2)])
    for t in at:
        put(y, crack(r, r.uniform(260, 700), r.uniform(3200, 7500), .3, r.uniform(.006, .05), r.integers(5, 20), .03),
            s+t, .62*np.exp(-t*2.3)*r.uniform(.2, 1.1))
    d = .5
    m = N(d)
    put(y, k1(creak(d, curve([(0, 240), (.15, 130), (d, 45)], m, log=True), r, [180, 330, 520, 900, 1400, 2300],
        [.08, .07, .05, .04, .025, .015], [1, 1, .8, .7, .4, .2], np.linspace(1, 0, m), .12)), s+.01, .35)
    for t in np.sort(.32+r.gamma(2.2, .22, 9 if i == 1 else 11)):
        put(y, plank(r, r.uniform(.7, 1.6)), s+min(t, 2.2), .55*np.exp(-t*.7)*r.uniform(.4, 1.1))
    for t, g in ((.42, .5), (.61, .3), (.72, .2), (.8, .12)):
        put(y, blow(r, LATCH(r), .0008), s+t+.05*r.random(), g*.5)
    put(y, thud(r, 52, .3), s+.50+.1*r.random(), .6)
    put(y, leaves(2., r, 260, 1100, 8000, curve([(0, 1), (.2, .8), (.8, .25), (2, 0)], N(2.))), s, .30)
    return done(drive(y*.7, 1.7, .08), r, 3.4, room(r, .7, .42), .2, .001, .7)


def climb(i):
    """boot on a rung, weight comes over, a hand takes the next one. Under half a second: four of them make the ladder"""
    r = rng(1030+i)
    y = zeros(.6)
    rung = board(r, r.uniform(150, 190), 2400, 12, .045, -.45, .2)
    put(y, blow(r, rung, .009, .4), .015, 1.)
    put(y, k1(lp(white(N(.12), r), 700, 1)*expdec(N(.12), .06)), .013, .45)
    put(y, blow(r, rung, .006, .3), .055+.015*r.random(), .28)
    n = N(.24)
    e = np.hanning(n)*np.clip(1+.6*wander(n, 12, r), .1, 2)
    put(y,
        k1(creak(.24, curve([(0, 95), (.1, 160), (.24, 70)], n)*r.uniform(.7, 1.4), r,
        [210, 360, 540, 820, 1250, 1900], [.06, .05, .045, .03, .02, .012], [1, 1, .8, .6, .4, .2], e, .1)), .07,
        .30*r.uniform(.4, 1.2))
    h = N(.07)
    put(y, k1(bp(white(h, r), 350, 2400, 1)*np.hanning(h)), .20+.03*r.random(), .30)
    put(y, blow(r, rung, .012, .25), .215+.03*r.random(), .22)
    put(y, cloth(.26, r), .1, .12)
    return done(y, r, .47, room(r, .25, .15), .07, .0008, .08)


def prop():
    r = rng(1040)
    y = zeros(2.4)
    bar = rod(r, 84, 10, .55)
    d = .34
    m = N(d)
    e = np.hanning(m)**.6*np.clip(1+.5*wander(m, 18, r), .1, 2)
    sc = creak(d, curve([(0, 180), (.15, 420), (d, 260)], m), r, bar[0][2:], .05, bar[2][2:], e, .3)
    put(y, k1(k1(sc)*.7+k1(bp(white(m, r), 700, 5200, 1)*e)), .03, .20)
    put(y, blow(r, bar, .0009, 1.2), .40, .62)
    put(y, blow(r, LATCH(r), .0007), .402, .35)
    put(y, blow(r, bar, .0012, 1.), .53, .33)
    put(y, blow(r, DOOR(r), .008, .7), .74, .95)
    put(y, blow(r, bar, .0016, 1.), .742, .42)
    put(y, blow(r, board(r, 88, 1500, 12, .05), .010, .6), .748, .7)
    d = .3
    m = N(d)
    put(y, k1(creak(d, curve([(0, 130), (d, 38)], m, log=True), r, [118, 205, 330, 520, 850, 1400],
        [.1, .09, .07, .05, .03, .02], [.8, 1, .9, .6, .4, .2], np.hanning(m), .12)), .80, .30)
    put(y, blow(r, bar, .002, .8), 1.10, .20)
    put(y, blow(r, DOOR(r), .01, .5), 1.10, .34)
    return done(y, r, 1.9, g=.12, b=.4)


def crate(i):
    r = rng(1050+i)
    y = zeros(3.)
    lid = board(r, 105*r.uniform(.9, 1.15), 2800, 15, .04, -.35, .25)
    t = .02
    put(y, blow(r, rod(r, 300, 7, .12), .001, .3), t, .30)
    put(y, blow(r, lid, .004, .4), t+.004, .40)
    t += .16
    for j in range((3, 2, 4)[i-1]):  # nails leave the wood
        d = r.uniform(.10, .19)
        m = N(d)
        f0 = r.uniform(420, 820)
        f = curve([(0, f0), (d*.6, f0*r.uniform(1.2, 1.7)), (d, f0*1.1)], m)
        e = np.hanning(m)**.6
        put(y, k1(creak(d, f, r, [690, 1150, 1720, 2600, 3700], [.03, .03, .025, .018, .01], [.7, 1, .9, .6, .3], e,
            .14)), t, .018)
        put(y, crack(r, 300, 3600, .25, .035, 18, .06), t+d*.35, .55*r.uniform(.6, 1.1))
        put(y, crack(r, 420, 5200, .2, .012, 9, .05), t+d*.8, .75*r.uniform(.6, 1.1))
        put(y, blow(r, lid, .003, .35), t+d*.85, .34*r.uniform(.7, 1.1))
        t += d+r.uniform(.12, .22)
    d = .22
    m = N(d)
    put(y, k1(creak(d, curve([(0, 120), (d, 60)], m), r, [150, 270, 420, 700, 1150], [.08, .07, .05, .03, .02],
        [1, 1, .8, .5, .3], np.hanning(m), .1)), t, .12)
    t += .24
    put(y, blow(r, lid, .0035, .6), t, .95)
    put(y, blow(r, lid, .003, .5), t+.12+.03*r.random(), .42)
    put(y, blow(r, lid, .003, .4), t+.21+.03*r.random(), .20)
    put(y, cloth(.4, r), t+.05, .10)
    put(y, leaves(.5, r, 120, 900, 4800, np.hanning(N(.5))), t+.12, .16)
    return done(y, r, t+.75, room(r, .35, .2), .10, b=.2)


def STEEL(r):
    """a loaded steel box. Its walls are pinned by what stands inside: no boom, a short dirty clang around 300 to 1500 Hz"""
    f, t, a = board(r, 74, 7200, 40, .012, -.05, .7)
    return f, np.minimum(t, .05+.55*np.clip(f/520, 0, 1)**1.3), a*np.interp(np.log(f),
        np.log([70, 180, 420, 1400, 4000, 8000]), [.25, .6, 1., 1., .5, .25])


def container(i, slam=1., groan=1.):
    """seal cut, rods turn, half a ton of steel door that nobody has oiled"""
    r = rng(1060+i)
    T = 5.6
    y = zeros(T+1)
    s = STEEL(r)
    small = rod(r, 420, 7, .16)
    put(y, blow(r, small, .0008, .4), .03, .22)
    put(y, crack(r, 1200, 8000, .2, .004, 5, .01), .20, .45)
    put(y, blow(r, small, .0007, .5), .205, .38)
    put(y, blow(r, LATCH(r), .0006), .36, .20)
    d = .42
    m = N(d)
    put(y, squeal(d, r, curve([(0, 260), (.2, 520), (d, 340)], m), np.hanning(m)**.7, .0), .52, .24)
    for t, g in ((.92, .85), (1.03, .4), (1.30, .7), (1.37, .3)):
        put(y, blow(r, s, .0014, 1.2, .8, 160), t, g*.50)
        put(y, blow(r, LATCH(r), .0008), t+.01, g*.30)
    d = 2.9
    m = N(d)
    push = np.clip(curve([(0, 0), (.25, .9), (.7, .55), (.95, .12), (1.25, .8), (1.9, 1), (2.3, .5), (d, 0)],
        m)*(1+.35*wander(m, 5, r)), 0, 2)
    f = curve([(0, 21), (.3, 46), (.9, 17), (1.3, 38), (1.9, 74), (2.4, 41), (d, 15)], m,
        log=True)*np.exp(.16*wander(m, 4, r))
    g = curve([(0, 150), (.3, 236), (.9, 128), (1.3, 214), (1.75, 392), (2.1, 330), (d, 120)], m,
        log=True)*np.exp(.12*wander(m, 5, r)+.05*wander(m, 17, r))
    lowg = creak(d, f, r, s[0][2:20], np.minimum(s[1][2:20], .35), s[2][2:20], push, .14, crowd=120)
    hi = creak(d, g, r, np.array([236, 415, 688, 1010, 1540, 2210, 3050]), [.05, .05, .05, .045, .04, .03, .02],
        [.6, .9, 1, 1, .9, .6, .35], push**2*np.clip(1+.7*wander(m, 3, r), 0, 2), .08, crowd=110)
    put(y, k1(lowg), 1.52, .62*groan)
    put(y, k1(hi), 1.52, .58*groan)
    put(y, k1(shaped(m, r, [(40, -8), (120, 0), (400, -8), (1500, -22)])*push), 1.52, .10)
    put(y, blow(r, s, .0035, 1.4, .9, 200), 4.36, .85*slam)
    put(y, k1(lp(white(N(.3), r), 700, 1)*expdec(N(.3), .16)), 4.36, .55*slam)
    put(y, thud(r, 62, .10), 4.36, .35*slam)
    # the locking rods shake in their guides
    for q in range(9):
        t = 4.40+.55*r.random()**1.4
        put(y, blow(r, LATCH(r) if q % 3 else small, .0009, .3), t, .34*np.exp(-(t-4.4)*3.2)*r.uniform(.5, 1.1)*slam)
    put(y, blow(r, s, .003, 1.2, .8, 160), 4.66, .22*slam)
    box = tail(1.2, np.array([.5, .6, .8, .8, .65, .45, .25]), [-6, -3, 0, 1, -2, -7, -14], r, (900, 260), .004)
    return done(drive(y*.7, 1.4), r, 5.7, join(box*.6, forest(r, .1, 1.4)*.5), .28, .001, .8)


def coin(r, g=1., damp=1.):
    f = 4300*r.uniform(.75, 1.4)*np.array([1, 1.31, 1.83, 2.35, 3.02, 3.6])
    n = N(.3)
    x = np.zeros(n)
    x[0] = 1
    x[1] = -.5
    q = f < 17000
    return g*k1(modes(x, f[q], .085*damp*np.array([1, .8, .9, .6, .5, .35])[q], np.array([.8, 1, .7, .7, .5, .3])[q])
        +.25*k1(hp(white(n, r), 4500, 1)*np.exp(-np.arange(n)/(SR*.0018))))


def coins(i):
    r = rng(1070+i)
    T = 1.7
    y = zeros(T)
    t = .03
    for j in range((9, 6, 12)[i-1]):  # notes counted from hand to hand: each a flap of paper
        d = r.uniform(.05, .075)
        m = N(d)
        e = np.exp(-np.arange(m)/(SR*.011))+.5*np.hanning(m)
        fl = bp(white(m, r), 900, 9000, 1)*e+.6*bp(white(m, r), 260, 900, 1)*e
        put(y, k1(fl), t, r.uniform(.22, .42))
        put(y, leaves(d, r, 900, 2500, 11000, e), t, .16)
        t += r.uniform(.062, .085)
    t += .05
    for j in range((7, 5, 9)[i-1]):
        g = r.uniform(.25, .75)
        put(y, coin(r, g, r.uniform(.5, 1.6)), t)
        [put(y, coin(r, g*.55**q, r.uniform(.3, .8)), t+q*r.uniform(.022, .05)) for q in range(1, 4)]
        t += r.gamma(1.6, .035)+.012
    put(y, cloth(.35, r), max(0, t-.3), .10)
    return done(y, r, min(T, t+.45), room(r, .25, .15), .07, b=.15)


def repair():
    r = rng(1080)
    y = zeros(3.6)
    nut = rod(r, 520, 6, .16)
    frame = board(r, 190, 5200, 14, .012, -.2, .3)
    t = .03
    for j in range(4):
        d = r.uniform(.15, .21)
        m = N(d)
        e = np.hanning(m)**.7
        f0 = r.uniform(70, 120)+18*j
        put(y, k1(creak(d, curve([(0, f0), (d, f0*.55)], m), r, frame[0][:10], frame[1][:10]*.4, frame[2][:10], e,
            .10)), t, .34)
        put(y, blow(r, nut, .0007, .3), t-.01, .30)
        put(y, blow(r, nut, .0006, .25), t+d+.03, .16+.05*r.random())
        t += d+r.uniform(.14, .19)
    put(y, blow(r, rod(r, 410, 7, .45), .0006, .8), t+.02, .42)
    put(y, blow(r, rod(r, 410, 7, .3), .0008, .6), t+.10, .20)
    t += .34
    put(y, k1(bp(white(N(.12), r), 900, 5200, 1)*np.hanning(N(.12))), t, .16)
    t += .13
    put(y, blow(r, frame, .0012, .6), t, .75)
    put(y, blow(r, LATCH(r), .0006), t+.018, .5)
    put(y, blow(r, board(r, 120, 900, 8, .04), .004, .4), t, .55)
    t += .32
    for j in range(3):
        put(y, blow(r, LATCH(r), .0005, .15), t+.075*j, .16)
    return done(y, r, t+.55, room(r, .3, .18), .08, b=.2)


def brew():
    r = rng(1090)
    T = 4.4
    n = N(T)
    lvl = curve([(0, .5), (.8, 1), (2.6, .9), (3.4, .6), (T, .3)], n)*np.exp(.2*wander(n, 2, r))
    k = r.poisson(120*T)
    at = r.random(k)*T
    f = 260*5.5**(r.random(k)**1.5)
    w = np.interp(at, np.arange(n)/SR, lvl)
    y = pings(n, at, f, 1.1/f*r.uniform(2, 5.5, k), .30*w*r.pareto(1.9, k).clip(0, 5), f*r.uniform(1.5, 7, k),
        rise=.0015)
    pot = board(r, 330, 6200, 13, .010, -.2, .35)
    # steam under the lid
    y = k1(y+.5*modes(y, pot[0], np.minimum(pot[1], .06), pot[2]*.05))
    y += .10*lvl*shaped(n, r, [(90, -8), (260, 0), (900, -4), (3500, -12), (9000, -28)])
    y += .035*shaped(n, r, [(800, -20), (3000, 0), (9000, -6), (15000, -20)])*np.clip(wander(n, 3, r), 0, 2)
    for t, g in ((.55, .45), (1.02, .22), (1.9, .5), (2.02, .2)):
        put(y, blow(r, (pot[0], pot[1]*.8, pot[2]), .0009, .7), t, g*1.7)
        put(y, blow(r, rod(r, 640, 6, .15), .0006, .3), t, g*.6)
    m = N(1.1)
    e = curve([(0, 0), (.08, 1), (.8, .8), (1.1, 0)], m)
    kk = r.poisson(260*1.1)
    b = r.random(kk)*1.1
    fb = 420*4.5**r.random(kk)
    tr = pings(m, b, fb, 1/fb*r.uniform(2, 6, kk), .3*r.random(kk)*np.interp(b, np.arange(m)/SR, e),
        fb*r.uniform(2, 8, kk), rise=.001)
    mug = curve([(0, 520), (1.1, 1050)], m)
    tr = tr+.12*bp(white(m, r), 500, 5000, 1)*e
    put(y, k1(tr+.8*svf(tr, mug, 7, 'bp')), 2.35, .80)
    put(y, blow(r, board(r, 700, 7000, 9, .02, -.1, .12), .0008, .3), 3.62, .34)
    return done(y, r, T, room(r, .3, .2), .10, .05, .5)


def swing(i):
    r = rng(1100+i)
    d = (.36, .30, .42, .33)[i-1]
    T = d+.3
    n = N(T)
    c = d*.62
    t = np.arange(n)/SR
    v = np.exp(-((t-c)/(d*.24))**2)*(1+.12*wander(n, 9, r))
    v = np.clip(v, 0, 2)
    z = white(n, r)
    y = svf(z, 170+720*v, 1.3, 'bp')*v**2.4+.55*svf(z, 420+1900*v, 1.1, 'bp')*v**3.2+.12*svf(z, 1500+4500*v, .8,
        'bp')*v**4
    ph = np.cumsum(60+290*v)/SR
    y = k1(y)+.10*np.sin(2*np.pi*ph)*v**3*(1+.6*lp(white(n, r), 70, 1)*6)
    put(y, cloth(.34, r, lo=400, hi=3000), .0, .10)
    e = curve([(0, 0), (.05, 1), (.16, 0)], N(.16))
    put(y, k1(air(e, mouth([(0, 'x', .6), (1, 'e', .5)]), .176, r, 300)), c-.05, .10)
    return done(y, r, T, forest(r, .0, .5), .06, .01, .12)


def axe(i):
    r = rng(1110+i)
    y = zeros(1.6)
    s = .004
    n = N(.3)
    put(y, blow(r, board(r, 58, 520, 9, .11, -.4, .16), .010, .5), s, 1.)
    put(y, k1(lp(white(n, r), 1100, 1)*expdec(n, .09)), s, .8)
    put(y, crack(r, 620, 4200, .25, (.010, .022, .006, .030)[i-1], (9, 16, 6, 18)[i-1], .07, .25), s+.004, .62)
    put(y, crack(r, 420, 2600, .2, .02, 8, .09, .2), s+.03+.02*r.random(), .30)
    m = N(.34)
    e = curve([(0, 0), (.03, 1), (.12, .5), (.34, 0)], m)
    w = spit(m, e, 260, r, 300, 2600)+.25*svf(white(m, r)*e*np.clip(wander(m, 45, r), 0, 2),
        curve([(0, 700), (.34, 260)], m), 2, 'bp')
    put(y, k1(w), s+.035, .34)
    f, t6, a = rod(r, 760, 5, .28)
    put(y, blow(r, (f, t6, a), .0005, .5), s, .07)
    put(y, leaves(.2, r, 300, 1800, 6500, np.linspace(1, 0, N(.2))), s, .10)
    return done(drive(y*.8, 1.7, .1), r, .85, forest(r, .05, .9), .10, .0006, .25)


def paper(i):
    r = rng(1120+i)
    T = (1.15, .95, 1.35)[i-1]
    n = N(T)
    e = np.zeros(n)
    k = (3, 2, 4)[i-1]
    for j in range(k):
        t = .03+j*(T-.35)/k+r.uniform(0, .04)
        d = r.uniform(.26, .40)
        m = N(d)
        put(e, curve([(0, 0), (d*.38, 1), (d*.62, .6), (d, 0)], m), t, r.uniform(.6, 1))
    e *= np.clip(1+.5*wander(n, 40, r), .1, 2.5)
    kk = r.poisson(9000*T)
    at = r.random(kk)*T
    w = e[np.minimum((at*SR).astype(int), n-1)]*r.pareto(2.6, kk).clip(0, 4)
    f = 1100*11**r.random(kk)
    y = .7*k1(pings(n, at, f, r.uniform(.00015, .0008, kk), w, ph=r.random(kk)*6.28))
    y += 1.1*k1(bp(white(n, r), 1700, 9000, 1)*e**1.4*np.clip(1+.8*wander(n, 130, r), .05, 3))
    sheet = board(r, 170, 1900, 10, .16, -.1, .05)
    y += .45*k1(modes(lp(y, 2500, 1), *sheet))
    m = N(.09)
    put(y, k1(lp(white(m, r), 420, 2)*np.hanning(m)), T-.24, .35)
    return done(lp(y, 9500, 1), r, T, room(r, .25, .15), .06, .004, .08)


def pickup(i):
    r = rng(1130+i)
    y = zeros(.7)
    put(y, cloth(.24, r, lo=350, hi=4200), .0, .42)
    h = N(.05)
    put(y, k1(bp(white(h, r), 240, 1700, 1)*np.hanning(h)), .05, .55)
    b = [board(r, 420, 5200, 9, .035, -.2, .08), rod(r, 610, 6, .10), board(r, 260, 3200, 9, .06, -.3, .08),
        board(r, 900, 6800, 8, .02, -.1, .08)][i-1]
    for t, g in ((.045, .5), (.105, .28), (.16+.02*r.random(), .16)):
        put(y, blow(r, b, .0012, .2), t+.008*r.random(), g)
    put(y, thud(r, 130, .06), .19+.03*r.random(), .25)
    return done(y, r, .42, room(r, .2, .12), .05, .003, .08)


def forage(i):
    """stem, leaves, a hand"""
    r = rng(1140+i)
    y = zeros(.95)
    n = N(.6)
    e = curve([(0, 0), (.05, .8), (.18, .4), (.3, 1), (.6, 0)], n)*np.clip(1+.4*wander(n, 14, r), .1, 2)
    put(y, k1(leaves(.6, r, 480, 1200, 7500, e)), .01, .55)
    put(y, k1(bp(white(n, r), 900, 5200, 1)*e**1.5), .01, .28)
    for t, g in ((.16+.03*r.random(), .75), (.33+.05*r.random(), .42))[:1+i % 2+(i == 4)]:
        put(y, crack(r, 1100, 7000, .12, .004, 5, .05), t, g)
    put(y, cloth(.2, r), .3, .16)
    return done(y, r, .72, forest(r, 0, .4), .04, .004, .12)


def click(i):
    r = rng(1150+i)
    y = zeros(.3)
    b = lambda: board(r, r.uniform(1500, 1900), 9500, 8, .035, -.05, .03)
    put(y, blow(r, b(), .0003, .1), .004, .55)
    put(y, blow(r, b(), .0003, .1), .004+(.022, .017, .028)[i-1], 1.)
    put(y, blow(r, board(r, 310, 1300, 5, .09), .002, .1), .004+(.022, .017, .028)[i-1], .35)
    put(y, blow(r, b(), .0004, .1), .095+.02*r.random(), .22)
    return done(y, r, .19, room(r, .12, .08), .05, .0005, .05)


# --- the collector's truck -------------------------------------------------------------------------
def pane(r, kick, T=.42, sr=20000):
    """The window has worn its channel out: the door stops, the glass does not. Three corners of it knock to and fro until the door is still.
    Gives the times and speeds of the knocks and the time at which the door comes back against the lock"""
    n = int(T*sr)
    q = np.arange(n)/sr
    w = 2*np.pi*r.uniform(22, 25)
    tau = r.uniform(.040, .050)
    door = kick/w*np.exp(-q/tau)*np.sin(w*q)
    vd = np.gradient(door, 1/sr)
    hits = []
    for gap, e, drag in zip(r.uniform(.8, 1.2, 3)*(.0008, .0013, .0019), r.uniform(.36, .52, 3), r.uniform(3, 7, 3)):
        x, v = r.uniform(-gap, gap), kick
        for k in range(n):
            u = v-vd[k]
            v -= np.sign(u)*min(abs(u), drag/sr)
            x += v/sr
            side = np.sign(x-door[k])
            if abs(x-door[k]) > gap:
                u = (v-vd[k])*side
                x = door[k]+side*gap
                if u > 0:
                    v = vd[k]-side*e*u
                    hits.append((q[k], u))
    hits = np.array(sorted(h for h in hits if h[1] > .03))
    return hits[:, 0], hits[:, 1], np.pi/w


def cab_door(i):
    """The door of an old farm truck: the lever, a short dry hinge, then forty kilos of sheet metal fall into the lock and the loose pane jumps.
    One truck, so both clips have the same door"""
    c = rng(1190)
    f, t, a = board(c, 84, 6400, 40, .017, -.05, .34)
    a = a*np.interp(np.log(f), np.log([70, 150, 250, 450, 1200, 2600, 6500]), [.24, .34, .5, 1., 1.15, .8, .4])
    skin = dense((f, t, a), c, 260, .36)
    bolt = dense(board(c, 620, 7800, 14, .017, -.05, .075), c, 60)
    jamb = dense(board(c, 240, 5200, 16, .04, .0, .09), c, 60)
    glass = dense(board(c, 460, 8200, 20, .035, .10, .050), c, 60)
    lever = rod(c, 730, 7, .06)
    r = rng(1190+i)
    shut, d, kick, T = ((.50, .25, 1.15, 1.08), (.63, .33, 1.0, 1.26))[i-1]
    y = zeros(T+.6)
    # the lever goes down, the bolt lets go, the sheet gives a little
    put(y, blow(r, lever, .0010, .2, crowd=0), .012, .10)
    put(y, blow(r, bolt, .0008, .2, crowd=0), .050+.012*i, .19)
    put(y, blow(r, lever, .0009, .2, crowd=0), .053+.012*i, .09)
    put(y, blow(r, skin, .004, .3, crowd=0), .060+.012*i, .10)
    m = N(d)
    f = curve([(0, 150), (d*.35, (345, 300)[i-1]), (d*.7, 262), (d, 130)], m, log=True)*np.exp(.07*wander(m, 7, r))
    e = np.hanning(m)**.7*np.clip(1+.5*wander(m, 9, r), .1, 2)
    put(y, squeal(d, r, f, e, .25, .8), .100+.014*i, .095)
    # the edge meets the rubber, the bolt climbs over its tooth, and on the way back the door is caught
    at, u, back = pane(r, kick)
    put(y, blow(r, bolt, .0006, .25, crowd=0), shut-.007, .26)
    put(y, blow(r, skin, .0015, .6, .4, 0), shut, 1.)
    put(y, blow(r, skin, .0007, .5, .5, 0), shut+.002, .55)
    put(y, blow(r, jamb, .0020, .3, .4, 0), shut+.001, .35)
    put(y, thud(r, 92, .075), shut, .50)
    p = np.hanning(N(.015))
    air = np.zeros(N(.5))
    air[:len(p)] = p
    put(y, k1(modes(air, [64, 104, 158], [.15, .11, .08], [1, .8, .5])), shut, .17)
    put(y, blow(r, bolt, .0007, .25, crowd=0), shut+back, .40)
    put(y, blow(r, jamb, .0016, .3, .4, 0), shut+back+.001, .34)
    put(y, blow(r, skin, .0015, .5, .4, 0), shut+back, .28)
    put(y, blow(r, bolt, .0009, .2, crowd=0), shut+3*back, .10)
    x = np.zeros(N(.55))
    [put(x, np.hanning(N(r.uniform(.00028, .00050)))*(1+.3*r.standard_normal()), q, v**1.15*r.uniform(.6, 1.2))
        for q, v in zip(at, u)]
    n = len(x)
    rattle = k1(modes(x, *glass))+.35*k1(modes(x, *skin))+.5*k1(bp(white(n, r), 1400, 8500, 1)*conv(np.abs(x),
        np.exp(-np.arange(N(.006))/(SR*.0009)))[:n])
    put(y, k1(rattle), shut+.001, .70)
    return done(drive(y*.62, 1.7, .03), r, T, forest(r, .05, .5), .055, .001, .16)


TABLE = {
    **many('cab_door', cab_door, (1, 2), -16),
    **many('door', door, (1, 2, 3, 4), -18.5),
    **many('door_hit', door_hit, (1, 2, 3, 4), -11),
    **many('door_break', door_break, (1, 2), -9.5),
    **many('climb', climb, (1, 2, 3, 4, 5), -20),
    'prop': lambda: save('prop', prop(), -16),
    **many('crate', crate, (1, 2, 3), -16),
    'container': lambda: save('container', container(1), -14),
    **many('coins', coins, (1, 2, 3), -21),
    'repair': lambda: save('repair', repair(), -18.5),
    'brew': lambda: save('brew', brew(), -21),
    **many('swing', swing, (1, 2, 3, 4), -21),
    **many('axe', axe, (1, 2, 3, 4), -13.5),
    **many('paper', paper, (1, 2, 3), -24),
    **many('pickup', pickup, (1, 2, 3, 4), -23),
    **many('forage', forage, (1, 2, 3, 4), -24),
    **many('click', click, (1, 2, 3), -27)
}
