"""What hands do at the small places in the forest, and what comes of it: cloth and straw, a spade, a winch over a
well, nails, cans, a cable. Then the things that fall out, the hammer at night, the relics, and the pencil that keeps
the list. One clip is one stroke of the hand."""
from dsp import *
from wolf import thud, leaves
from machines import creak
from foley import board, rod, dense, blow, crack, done, LATCH
from human import cloth, mouth
from nature import record
from music import piano, hz


# --- hands -----------------------------------------------------------------------------------------
def hand(T, r, *moves):
    """how fast a hand goes: (start, length, strength) of every move. It is quick at the beginning and never even"""
    n = N(T)
    v = np.zeros(n)
    for t, d, g in moves:
        x = np.arange(N(d))/N(d)
        put(v, np.sin(np.pi*x**.75)**1.6, t, g)
    return v*np.clip(1+.35*wander(n, 17, r), .15, 2)


def grit(n, r, rate=170, s=.5):
    """Friction holds and lets go. Recorded grass is far more uneven than plain noise, so this is laid over it"""
    return np.exp(np.minimum(s*wander(n, rate, r)+.6*s*wander(n, rate*.3, r), 1.1))


def fabric(v, r, thick=1., stiff=.3):
    """threads over threads: the faster, the louder and the brighter. Stiff cloth also snaps over in small folds"""
    n = len(v)
    y = kr(bp(white(n, r), 230/thick, 1500/thick, 1)*v**1.3*grit(n, r, 130))
    y += .40/thick*kr(bp(white(n, r), 1500/thick, 7200/thick, 1)*v**2*grit(n, r, 260, .6))
    k = r.poisson(1500*n/SR)
    at = r.random(k)*n/SR
    w = v[np.minimum((at*SR).astype(int), n-1)]**1.5*r.pareto(1.8, k).clip(0, 7)
    crisp = pings(n, at, 700/thick*9**r.random(k), r.uniform(.0002, .0012, k), w, ph=r.random(k)*6.28)
    return k1(k1(y)+stiff*k1(crisp))


def search(i):
    """into somebody's things, and push them aside: a blanket, straw, canvas, a bag"""
    r = rng(6000+i)
    T = (.64, .66, .70, .60)[i-1]
    y = zeros(T+.2)
    n = N(T)
    wood = board(r, 225, 3400, 11, .05, -.3, .09)
    tin = board(r, 610, 6900, 12, .016, -.1, .10)
    if i == 1:
        v = hand(T, r, (0, .32, 1.), (.29, .30, .75))
        put(y, lp(fabric(v, r, 1.5, .08), 4200, 1), 0, 1.)
        for t, g in ((.30, .62), (.395, .28)):
            put(y, blow(r, wood, .0018, .2), t, g)
    if i == 2:
        v = hand(T, r, (0, .27, .85), (.24, .38, 1.))
        put(y, k1(leaves(T, r, 2600, 1100, 9500, v**1.3)), 0, 1.)
        put(y, k1(bp(white(n, r), 700, 5200, 1)*v**1.8*np.clip(1+.7*wander(n, 45, r), .05, 3)), 0, .34)
        put(y, fabric(v, r, 1.2, .1), 0, .30)
        for t in (.07, .19, .33, .47):
            put(y, crack(r, 1200, 7600, .07, .003, 4, .05), t+.03*r.random(), r.uniform(.18, .40))
        for t, g in ((.37, .44), (.445, .20)):
            put(y, blow(r, tin, .0009, .2), t, g)
    if i == 3:
        v = hand(T, r, (0, .36, 1.), (.32, .34, .70))
        flap = np.clip(1+.55*np.sin(2*np.pi*np.cumsum(curve([(0, 30), (.35, 17), (T, 24)], n))/SR), .1, 2)
        put(y, fabric(v*flap, r, 1.05, .75), 0, 1.)
        d = .27
        m = N(d)
        e = np.hanning(m)**.7*np.clip(1+.5*wander(m, 20, r), .1, 2)
        drag = creak(d, curve([(0, 95), (.12, 205), (d, 120)], m), r, wood[0][:9], wood[1][:9]*.5, wood[2][:9], e,
            .28)
        put(y, k1(drag), .34, .42)
        put(y, blow(r, wood, .0024, .2), .60, .46)
    if i == 4:
        v = hand(T, r, (0, .25, .8), (.21, .33, 1.))
        put(y, lp(fabric(v, r, 1.25, .2), 5200, 1), 0, .72)
        d = .34
        m = N(d)
        skin = creak(d, curve([(0, 48), (.14, 120), (d, 66)], m), r, [310, 520, 830, 1300, 2050],
            [.022, .02, .016, .012, .008], [.8, 1, .9, .6, .3], np.hanning(m), .22, 2600)
        put(y, k1(skin), .05, .30)
        for t, b, g in ((.12, tin, .42), (.23, wood, .52), (.31, rod(r, 1320, 6, .08), .30), (.355, tin, .22),
            (.43, wood, .36)):
            put(y, blow(r, b, .0009, .15), t+.02*r.random(), g)
    put(y, thud(r, 118, .055), .05, .20)
    put(y, thud(r, 104, .06), .40, .16)
    return done(y, r, T, forest(r, 0, .4), .04, .004, .10)


def lumps(T, r, start, many_, spread=.07):
    """earth that falls back: the heavy pieces first, then what trickles after them"""
    n = N(T)
    y = np.zeros(n)
    for t in start+np.sort(r.gamma(1.5, spread, many_)):
        m = N(.045)
        f = r.uniform(300, 900)
        put(y, k1(lp(white(m, r), f, 2)*np.exp(-np.arange(m)/(SR*r.uniform(.005, .011)))), t, r.uniform(.25, 1.))
    k = 150
    at = start+.02+r.gamma(1.9, spread*.75, k)
    y += .30*k1(pings(n, at, 800*7**r.random(k), r.uniform(.0002, .0010, k), r.pareto(1.7, k).clip(0, 8),
        ph=r.random(k)*6.28))
    return y


def dig(i):
    """a short spade goes into the forest floor, breaks a piece out, and the earth falls beside the hole"""
    r = rng(6020+i)
    c = rng(6020)
    T = .60
    y = zeros(T+.2)
    blade = dense(board(c, 640, 7400, 15, .018, -.05, .055), c, 60)
    real = lambda name, k: k1(speed(record(name), k))
    # in: grains along the steel, the weight of the arms, a stone or two
    m = N(.16)
    e = curve([(0, 0), (.004, 1), (.03, .75), (.085, .22), (.16, 0)], m)*grit(m, r, 150)
    put(y, lp(k1(bp(white(m, r), 300, 3300, 1)*e), 5200, 1), .006, .62)
    g = real(f'Gravel{(i+1) % 6}', r.uniform(.90, 1.02))[:N(.20)]
    put(y, lp(fade(g, .001, .12), 4300, 1), .004, .62)
    put(y, blow(r, blade, .0011, .2, crowd=0), .008, (.42, .26, .32, .50)[i-1])
    for _ in range((4, 1, 2, 6)[i-1]):
        put(y, blow(r, blade, .0004, .12, crowd=0), .012+r.gamma(1.4, .018), r.uniform(.08, .30))
    put(y, thud(r, 96, .06), .006, .62)
    put(y, k1(lp(white(N(.09), r), 420, 1)*expdec(N(.09), .06)), .006, .50)
    # out: roots give way, the piece turns over
    for t in np.sort(r.uniform(.15, .27, (2, 2, 5, 2)[i-1])):
        put(y, crack(r, 300, 3000, .08, .004, 4, .08, .2), t, r.uniform(.08, .24))
    m = N(.17)
    put(y, k1(bp(white(m, r), 260, 2600, 1)*np.hanning(m)*np.clip(1+.8*wander(m, 50, r), .05, 3)), .15, .20)
    s = fade(real(f'Stone{(i+2) % 6}', r.uniform(.72, .82))[:N(.26)], .004, .16)
    put(y, lp(s, 2300, 1), .29, .30)
    put(y, k1(lumps(T, r, .29, (7, 9, 6, 6)[i-1])), 0, .52)
    return done(y, r, T, forest(r, 0, .5), .045, .001, .12)


# --- the well --------------------------------------------------------------------------------------
def shaft(r, T=1.2):
    """nine metres of stone ring with water at the bottom: whatever falls in comes up again a little later"""
    x = tail(T, np.array([.85, 1., .95, .75, .5, .3, .2]), [-3, 0, 1, 0, -4, -10, -18], r, (800, 140), .003)
    x = pipe(x, np.full(len(x), .0525*SR), .42, 1500)
    return x/np.sqrt((x**2).sum())


def plops(n, r, at, lo=520, hi=2300, g=None):
    """drops on deep water: a tick, and then the bubble under it sings upwards"""
    k = len(at)
    f = lo*(hi/lo)**(r.random(k)**1.4)
    g = np.ones(k) if g is None else g
    return pings(n, at, f, 5.5/f*r.uniform(.8, 1.6, k), g, f*r.uniform(4, 14, k), rise=.0012)+.35*pings(n,
        np.asarray(at)-.0035, r.uniform(3000, 7000, k), .0007, g)


def well_turn(i):
    """half a turn of the winch: a dry wooden axle, a wet rope laid beside the last one, the knock of the crank"""
    r = rng(6040+i)
    T = .66
    n = N(T)
    y = zeros(T+.2)
    d = (.47, .50, .44)[i-1]
    m = N(d)
    v = hand(d, r, (0, d, 1.))
    f = curve([(0, 24), (d*.3, (74, 60, 88)[i-1]), (d*.62, (96, 112, 70)[i-1]), (d, 30)], m,
        log=True)*np.exp(.10*wander(m, 8, r))
    axle = creak(d, f, r, np.array([146, 243, 372, 548, 835, 1270, 1930])*(1., .95, 1.06)[i-1],
        [.10, .09, .07, .05, .035, .022, .014], [.7, 1., 1., .85, .6, .35, .2], v, .11)
    put(y, k1(axle), .03, .72)
    pin = creak(d, f*4.1, r, [610, 980, 1480, 2240, 3300], [.05, .045, .035, .025, .015], [1., .9, .7, .4, .2],
        v**1.6, .06)
    put(y, k1(pin), .03, (.10, .22, .14)[i-1])
    k = r.poisson(260*T)
    at = r.random(k)*d
    w = v[np.minimum((at*SR).astype(int), m-1)]*r.pareto(1.8, k).clip(0, 6)
    put(y, k1(pings(m, at, 260*8**r.random(k), r.uniform(.0008, .0035, k), w, ph=r.random(k)*6.28)), .04, .34)
    put(y, k1(bp(white(m, r), 240, 1700, 1)*v**1.7*grit(m, r, 90)), .04, .22)
    knock = board(r, 172, 2500, 12, .05, -.35, .11)
    put(y, blow(r, knock, .0034, .25), .010, .18)
    put(y, blow(r, knock, .0026, .3), .035+d, .62)
    put(y, blow(r, knock, .0030, .3), .078+d, .22)
    down = np.zeros(N(T))
    at = np.sort(r.uniform(.05, .5, 2))
    down += plops(n, r, at, 700, 2000, r.uniform(.3, .7, 2))
    y[:n] += .16*k1(down)
    h = shaft(r, .9)
    x = wet(y, h, .16)[:N(T)]
    return fade(x, .002, .12)


def well_drip():
    """the bucket comes over the edge, swings against the stone, and what it lost runs back into the deep"""
    r = rng(6050)
    T = 1.62
    n = N(T)
    y = zeros(T+.3)
    b = dense(board(r, 205, 5400, 18, .014, -.1, .15), r, 90)
    edge = board(r, 128, 1500, 10, .06, -.4, .10)
    for t, g in ((.012, 1.), (.115, .42), (.205, .16)):
        put(y, blow(r, b, .0015, .4, crowd=0), t, .62*g)
        put(y, blow(r, edge, .0045, .3), t, .60*g)
    for t, g in ((.165, .16), (.245, .10), (.33, .06)):
        put(y, blow(r, rod(r, 980, 6, .10), .0006, .2), t, g)
    # the water in it swings to and fro
    t = np.arange(n)/SR
    swing = np.clip(np.sin(2*np.pi*2.3*t-.4), 0, 1)**1.5*np.exp(-t/.55)
    k = r.poisson(150*T)
    at = r.random(k)*T
    w = np.interp(at, t, swing)*r.pareto(1.9, k).clip(0, 5)
    fb = 230*4.5**(r.random(k)**1.3)
    slosh = pings(n, at, fb, 1/fb*r.uniform(2.5, 6, k), w, fb*r.uniform(1.5, 6, k), rise=.0015)
    slosh = k1(slosh)+.45*k1(shaped(n, r, [(90, -12), (260, 0), (900, -5), (3000, -18), (8000, -34)])*swing)
    put(y, k1(slosh), .02, .50)
    # it runs off, first in a string, then drop by drop
    at, q = [], .13
    while q < 1.42:
        at.append(q)
        q += r.gamma(1.6, .006+.055*max(0, q-.12)**1.35)+.004
    at = np.array(at)
    fall = plops(n, r, at, 430, 2900, np.exp(-at/1.4)*r.pareto(2.4, len(at)).clip(.12, 2.5))
    fall = k1(fall)+.12*k1(bp(white(n, r), 900, 5200, 1)*np.exp(-t/.20)*np.clip(t/.13, 0, 1))
    put(y, k1(wet(fall, shaft(r, 1.1), .30)[:n]), 0, .58)
    return fade(wet(y, shaft(r, .9), .10)[:n], .001, .30)


# --- the crowbar -----------------------------------------------------------------------------------
def pry(i):
    """the bar bites, the wood groans, and a nail that has sat there for thirty years comes a finger's breadth"""
    r = rng(6060+i)
    T = .66
    y = zeros(T+.2)
    put(y, blow(r, rod(r, 640, 7, .10), .0007, .3), .008, .24)
    put(y, blow(r, board(r, 165, 1700, 10, .05, -.35, .10), .0030, .25), .010, .36)
    d = .46
    m = N(d)
    e = curve([(0, 0), (.10, .5), (.30, 1.), (.40, .75), (d, 0)], m)*np.clip(1+.4*wander(m, 9, r), .1, 2)
    f = curve([(0, 30), (.2, (62, 48, 80)[i-1]), (d, 34)], m, log=True)*np.exp(.12*wander(m, 9, r))
    put(y, k1(creak(d, f, r, [168, 268, 420, 655, 1030, 1620], [.09, .08, .06, .045, .03, .02],
        [1, 1, .9, .7, .45, .25], e, .13)), .05, .50)
    for t, d, a, b in (((.13, .27, 430, 690),), ((.10, .13, 610, 820), (.26, .20, 520, 940)),
        ((.15, .30, 350, 560),))[i-1]:
        m = N(d)
        g = curve([(0, a), (d*.55, b), (d*.8, b*.93), (d, a*1.1)], m, log=True)*np.exp(.035*wander(m, 14, r))
        e = np.hanning(m)**.55*np.clip(1+.35*wander(m, 24, r), .1, 2)
        nail = creak(d, g, r, [690, 1150, 1720, 2600, 3700, 5200], [.028, .026, .022, .016, .010, .006],
            [.7, 1., .95, .7, .45, .25], e, .045)
        put(y, k1(nail), t, .52)
    for t, g in ((.20, .20), (.455, .55), (.50, .26)):
        put(y, crack(r, 360, 4600, .14, .005, 7, .055), t+.02*r.random(), g)
    put(y, blow(r, board(r, 150, 2100, 11, .05, -.35, .12), .0026, .25), .462, .42)
    return done(y, r, T, room(r, .3, .18), .07, .001, .10)


def pry_open():
    """the board breaks loose, the nails ring, the lid falls beside the crate"""
    r = rng(6070)
    T = 1.06
    y = zeros(T+.4)
    lid = board(r, 98, 2700, 17, .045, -.38, .20)
    put(y, crack(r, 240, 5600, .40, .020, 26, .045, .4), .006, 1.)
    put(y, crack(r, 500, 6800, .20, .006, 12, .05, .5), .030, .55)
    put(y, blow(r, lid, .0032, .5), .008, .72)
    put(y, thud(r, 88, .09), .008, .42)
    m = N(.16)
    put(y, k1(creak(.16, curve([(0, 760), (.05, 1050), (.16, 480)], m), r, [690, 1150, 1720, 2600, 3700],
        [.03, .03, .025, .018, .01], [.7, 1, .9, .6, .3], np.linspace(1, 0, m), .06)), .012, .30)
    for t in (.10, .155, .19, .27):
        put(y, blow(r, rod(r, r.uniform(2100, 3600), 5, .07), .0004, .15), t, r.uniform(.07, .16))
    s = .47
    for t, w, g in ((0, .0045, 1.), (.095, .0035, .46), (.165, .003, .20)):
        put(y, blow(r, lid, w, .5), s+t, .78*g)
        put(y, blow(r, board(r, 260, 3600, 12, .05, -.3, .08), .002, .2), s+t+.003, .28*g)
    put(y, thud(r, 76, .10), s, .46)
    put(y, leaves(.4, r, 420, 900, 6000, np.exp(-np.arange(N(.4))/(SR*.10))), s+.01, .16)
    return done(drive(lp(y, 9000, 1)*.7, 1.6), r, T, forest(r, .05, .7), .07, .001, .22)


# --- cans and cables -------------------------------------------------------------------------------
def cans(i):
    """twenty litres of sheet steel with two litres of fuel in it, against the next one, shaken, put down"""
    c = rng(6080)
    r = rng(6080+i)
    T = .68
    n = N(T)
    y = zeros(T+.2)
    def can(k):
        f, t, a = board(c, 128*k, 5600, 28, .015, -.10, .20)
        a = a*np.interp(np.log(f), np.log([100, 220, 500, 1300, 3200, 6000]), [.40, .8, 1., 1., .6, .3])
        t = t*np.interp(np.log(f), np.log([150, 500, 1500, 5000]), [.7, 1.7, 2.6, 2.])
        f, t, a = dense((f, t, a), c, 120, .8)
        # the air inside rings along
        return np.r_[f, np.array([372, 548, 731, 905])*k], np.r_[t, .07, .06, .05, .04], np.r_[a, .9, .7, .5, .3]
    one, two = can(1.), can(1.17)
    bail = rod(c, 1450, 6, .07)
    put(y, blow(r, bail, .0006, .2), .006, .14)
    a, b = ((.055, .47), (.040, .50), (.075, .45))[i-1]
    put(y, blow(r, one, .0005, .5, crowd=0), a, .66)
    put(y, blow(r, two, .0004, .5, crowd=0), a+.002, .50)
    put(y, blow(r, one, .0004, .4, crowd=0), a+.055+.02*r.random(), .26)
    # shaken: the fuel runs from wall to wall
    t = np.arange(n)/SR
    e = curve([(0, 0), (.12, .2), (.22, 1.), (.30, .55), (.38, .95), (.52, .3), (T, .05)], n)
    k = r.poisson(210*T)
    at = r.random(k)*T
    fb = 300*4.6**(r.random(k)**1.2)
    w = np.interp(at, t, e)*r.pareto(1.9, k).clip(0, 5)
    s = pings(n, at, fb, 1/fb*r.uniform(2.5, 6.5, k), w, fb*r.uniform(2, 8, k), rise=.0012)
    s = k1(s)+.35*k1(shaped(n, r, [(150, -14), (420, 0), (1100, -4), (3200, -13), (9000, -30)])*e)
    s = k1(s)+.6*k1(modes(s, [372, 548, 731], .06, [1., .8, .6]))
    put(y, k1(s), 0, .32)
    put(y, blow(r, one, .0011, .4, crowd=0), b, .74)
    put(y, thud(r, 104, .06), b, .34)
    put(y, blow(r, one, .0006, .3, crowd=0), b+.060, .28)
    put(y, blow(r, bail, .0006, .2), b+.035, .12)
    return done(y, r, T, forest(r, 0, .5), .05, .001, .12)


def cable(i):
    """shears through steel strands, one gives way after the other, and the cut end drops"""
    c = rng(6100)
    r = rng(6100+i)
    T = .68
    y = zeros(T+.2)
    jaws = [np.r_[u, v]
        for u, v in zip(dense(rod(c, 1130, 7, .08), c, 40, .5), dense(rod(c, 1690, 7, .07), c, 40, .5))]
    grip = board(c, 250, 2600, 10, .055, -.3, .07)
    m = N(.085)
    put(y, k1(bp(white(m, r), 2100, 8000, 1)*curve([(0, .1), (.05, .7), (.075, 1), (.085, 0)],
        m)*np.clip(1+.6*wander(m, 120, r), .1, 3)), .004, .20)
    bite = .088
    k = (6, 8, 5)[i-1]
    for q, t in enumerate(bite+np.sort(r.random(k))*.045):
        put(y, blow(r, rod(r, r.uniform(1900, 3600), 5, .035), .0003, .1), t, r.uniform(.25, .55))
    put(y, crack(r, 1500, 8200, .09, .010, 9, .03, .5), bite, .42)
    put(y, blow(r, jaws, .0005, .35, crowd=0), bite+.052, .90)
    put(y, blow(r, grip, .0024, .2), bite+.053, .50)
    # as thick as a thumb: it lands in several places, and the strands inside shiver
    s = (.30, .27, .33)[i-1]
    for t, g in zip(np.cumsum(np.r_[0, r.uniform(.035, .085, 4)]), (1., .55, .42, .26, .15)):
        w = N(.05)
        put(y, k1(lp(white(w, r), 950, 2)*expdec(w, .035)), s+t, .42*g)
        put(y, thud(r, r.uniform(105, 135), .05), s+t, .46*g)
        put(y, blow(r, rod(r, r.uniform(520, 760), 6, .05), .0011, .15), s+t+.002, .24*g)
        put(y, k1(leaves(.09, r, 900, 1900, 7000, np.exp(-np.arange(N(.09))/(SR*.022)))), s+t, .13*g)
    return done(y, r, T, forest(r, 0, .5), .03, .001, .12)


# --- what falls out --------------------------------------------------------------------------------
def bounces(t, gap, g=1., keep=.62, loss=.5, m=7):
    """a small hard thing falls on wood: the gaps get shorter, the knocks softer. (second, strength) of every touch"""
    out = []
    for _ in range(m):
        out.append((t, g))
        t += gap
        gap *= keep
        g *= loss
    return out


def brass(f, r, touches, T=1.3, soft=.0011):
    """something small of brass that falls: every touch wakes the same tones, a soft one mostly the deep ones"""
    x = zeros(T)
    for t, g in touches:
        k = np.hanning(N(soft*(1+.5*(1-min(g, 1.)))))
        put(x, k/k.sum()*20, t, g)
    q = f*np.array([1, 1.0034, 1.502, 2.012, 2.74, 3.97, 5.33, 7.1])*r.uniform(.997, 1.003, 8)
    return k1(modes(x, q, [1.05, .90, .75, .52, .36, .24, .15, .09], [1., .5, .55, .36, .36, .26, .16, .08]))


def landed(r, box, touches):
    """the wood under it: a box, a drawer, the inside of a log"""
    y = zeros(1.)
    b = board(r, 196*box, 2500, 13, .045, -.42, .15)
    for q, (t, g) in enumerate(touches[:5]):
        put(y, blow(r, b, .0026-.0003*q, .3), t, g)
    put(y, thud(r, 122, .055), touches[0][0], .42)
    return y


def find(i):
    """a good thing falls out of the rags: a small box or cup of brass, on wood. It rings warm, and it lies still"""
    r = rng(6120+i)
    y = zeros(1.5)
    way = bounces(.055, (.150, .172)[i-1])
    put(y, k1(fabric(hand(.20, r, (0, .20, 1.)), r, 1.4, .1)), 0, .16)
    put(y, landed(r, (1., 1.12)[i-1], way), 0, .50)
    put(y, brass((440, 349.2)[i-1], r, way), 0, .62)
    return done(lp(y, 6000, 1), r, .92, room(r, .5, .35), .10, .001, .36)


def find_rare():
    """the same, and over it a light that opens slowly. It is meant to be known again after days"""
    r = rng(6130)
    T = 1.85
    n = N(T)
    y = zeros(T+.6)
    way = bounces(.055, .190, keep=.60)
    put(y, k1(fabric(hand(.20, r, (0, .20, 1.)), r, 1.4, .1)), 0, .12)
    put(y, landed(r, .94, way), 0, .44)
    put(y, brass(293.7, r, way, 1.8), 0, .56)
    t = np.arange(n)/SR
    glow = np.zeros(n)
    for q, m in enumerate((81, 86, 88, 93, 98)):
        f = float(hz(m))
        s = .16+.11*q
        up = np.clip((t-s)/.34, 0, 1)
        e = (.5-.5*np.cos(np.pi*up))**1.4*np.exp(-np.clip(t-s-.34, 0, None)/(.46-.05*q))
        shake = 1+.30*np.sin(2*np.pi*(5.3+.9*q)*t+6.28*r.random())+.18*wander(n, 11, r)
        for k, g in ((1, 1.), (1.0031, .75), (.9974, .55), (2.76, .05)):
            glow += g*np.sin(2*np.pi*f*k*t+6.28*r.random())*e*shake/(1+.45*q)
    k = 34
    at = .35+r.gamma(2.2, .22, k)
    dust = pings(n, at, 3100*2.4**r.random(k), r.uniform(.010, .035, k),
        r.pareto(2.2, k).clip(.05, 1.5)*np.exp(-at/.9), ph=r.random(k)*6.28)
    y[:n] += .34*k1(glow)+.030*k1(dust)
    return fade(wet(y, hall(r, 1.6, 1.3, -3), .20)[:N(1.68)], .001, .55)


def find_none():
    """a hollow knock and a little dust"""
    r = rng(6140)
    T = .62
    n = N(T)
    y = zeros(T+.1)
    put(y, blow(r, board(r, 158, 900, 8, .08, -.5, .08), .0050, .25), .006, .55)
    put(y, blow(r, board(r, 170, 900, 8, .08, -.5, .07), .0055, .2), .105, .20)
    e = curve([(0, 0), (.05, 1.), (.16, .45), (.35, .15), (T, 0)], n)
    put(y, k1(shaped(n, r, [(120, -16), (320, 0), (900, -4), (2600, -13), (8000, -26)])*e*grit(n, r, 120, .35)), .02,
        .42)
    k = 260
    at = .05+r.gamma(1.7, .085, k)
    put(y,
        k1(pings(n, at, 1500*5**r.random(k), r.uniform(.0002, .0007, k), np.exp(-at/.16)*r.pareto(2., k).clip(0, 5),
        ph=r.random(k)*6.28)), 0, .22)
    return done(y, r, T, room(r, .25, .15), .06, .002, .18)


# --- the workbench at night ------------------------------------------------------------------------
def vice(c):
    """thirty pounds of cast iron, screwed to the bench: a clear note with uneven friends above it"""
    f = 1046*np.array([1, 1.004, 1.512, 2.06, 2.63, 3.34, 4.17, 5.21, 6.6, 8.1])*np.r_[1, 1, c.uniform(.99, 1.01, 8)]
    t = np.array([1.05, .90, .80, .68, .54, .42, .32, .23, .15, .10])
    return f, t, np.array([1., .5, .75, .62, .55, .42, .32, .22, .14, .08])


def bench_hit(i):
    """a good blow: short, clean, and the whole bench stands behind it"""
    c = rng(6200)
    r = rng(6200+i)
    T = .58
    y = zeros(T+.2)
    f, t, a = vice(c)
    a = a*np.r_[1, 1, r.uniform(.65, 1.35, 8)]
    x = zeros(.75)
    put(x, np.hanning(N(.00032)), .004)
    put(x, np.hanning(N(.0005)), .0063, .30)
    put(x, np.hanning(N(.0005)), .004+(.092, .080, .105, .088)[i-1], .13)
    put(y, k1(modes(x, f*(1+.004*r.standard_normal()), t, a)), 0, .62)
    head = rod(c, 2420, 5, .035)
    put(y, blow(r, head, .0004, .15), .004, .34)
    m = N(.02)
    put(y, k1(bp(white(m, r), 1800, 9500, 1)*np.exp(-np.arange(m)/(SR*.0017))), .0038, .40)
    # the weight
    put(y, blow(r, board(c, 92, 1300, 13, .055, -.35, .12), .0030, .35), .004, .78)
    put(y, thud(r, 84, .075), .004, .60)
    # what lies on the bench jumps
    for q in range((2, 3, 2, 4)[i-1]):
        put(y, blow(r, LATCH(r), .0005, .12), .035+.05*r.random(), r.uniform(.03, .08))
    return done(drive(y*.62, 1.6), r, T, room(r, .3, .2), .09, .0004, .26)


def bench_miss(i):
    """it slips: along the edge, into the iron, and the thing goes over the bench. Ugly, and it does not stop"""
    r = rng(6220+i)
    T = 1.32
    y = zeros(T+.4)
    m = N(.045)
    put(y, k1(bp(white(m, r), 2300, 9000, 1)*curve([(0, .1), (.03, 1), (.045, .4)], m)*np.clip(1+.7*wander(m, 160, r),
        .1, 3)), .002, .45)
    # tones that lie too close to each other to get along
    k = 26
    f = 395*(7600/395)**np.sort(r.random(k))
    f = np.r_[f, f*r.uniform(1.018, 1.055, k), (466, 494, 739, 784) if i == 1 else (415, 440, 698, 740)]
    t = np.minimum(2.3*(400/f)**.38, 2.2)*r.uniform(.6, 1.1, len(f))
    a = np.interp(np.log(f), np.log([380, 700, 1800, 4200, 8000]), [.8, 1., 1., .7, .35])*r.uniform(.35, 1.2, len(f))
    x = zeros(1.6)
    put(x, np.hanning(N(.0005)), .0)
    put(x, np.hanning(N(.0004)), .011, .55)
    clang = k1(modes(x, f, t, a))
    clang = k1(drive(clang, 2.6, .12))
    put(y, clang, .040, 1.)
    put(y, blow(r, board(r, 104, 1500, 12, .05, -.35, .12), .0028, .35), .041, .50)
    s = .040
    piece = rod(r, 690, 8, .22)
    for d, g in zip((.19, .125, .085, .060, .042, .030, .022), (.42, .34, .25, .18, .12, .08, .05)):
        s += d*r.uniform(.9, 1.1)
        put(y, blow(r, piece, .0006, .4), s, g)
        put(y, blow(r, board(r, 190, 2300, 11, .05, -.3, .08), .0020, .2), s, .5*g)
    return done(y*.8, r, 1.20, room(r, .5, .34), .13, .001, .34)


def bench_done():
    """put down on the wood, and wiped with a cloth until it shines"""
    r = rng(6240)
    T = 1.12
    y = zeros(T+.2)
    b = rod(r, 930, 6, .16)
    for t, g in ((.006, .42), (.052, .22)):
        put(y, blow(r, b, .0013, .3), t, .5*g)
        put(y, blow(r, board(r, 150, 2100, 12, .05, -.4, .11), .0034, .3), t, g)
    put(y, thud(r, 112, .05), .006, .18)
    d = .86
    n = N(d)
    v = hand(d, r, (0, .27, .9), (.25, .27, 1.), (.50, .34, .85))
    put(y, fabric(v, r, 1.1, .05), .19, .62)
    # polished brass answers the thumb under the cloth
    f = 1250*(1+.55*v)*np.exp(.03*wander(n, 9, r))
    sq = svf(white(n, r), f, 14, 'bp')*v**2.2
    put(y, k1(sq), .19, .15)
    put(y, k1(np.sin(2*np.pi*np.cumsum(f)/SR)*lp(np.abs(white(n, r)), 60, 1)*v**4), .19, .035)
    return done(y, r, T, room(r, .3, .2), .08, .001, .14)


# --- the relics ------------------------------------------------------------------------------------
def glass(f, n, r, env, wrap=False, tremble=.10, hiss=.05):
    """A wet finger on the rim of a glass, almost one pure tone. It trembles as the finger goes round"""
    t = np.arange(n)/SR
    whole = (lambda v: np.round(v*n/SR)*SR/n) if wrap else (lambda v: v)
    f = np.asarray(f, float)
    y = np.zeros(n)
    for h, g in ((1, 1.), (1.0016, .5), (2.01, .14), (2.76, .09), (5.41, .035)):
        ph = whole(f*h)*t if f.ndim == 0 else np.cumsum(f*h)/SR
        y += g*np.sin(2*np.pi*ph+6.28*r.random())
    y *= 1+tremble*np.sin(2*np.pi*whole(5.2)*t+6.28*r.random())+.6*tremble*np.sin(2*np.pi*whole(7.9)*t
        +6.28*r.random())
    c = float(np.mean(f))
    return (y/1.6+hiss*kr(bp(white(n, r), c*.93, c*1.9, 2, wrap)))*env


def lungs(n, r, env, dark=0., flutter=.25):
    """a chest the size of a room. Only air, and something loose in it"""
    x = shaped(n, r, [(45, -16), (95, 0), (170, -2), (300, -9+dark), (480, -5+dark), (820, -15+dark),
        (2200, -28+dark), (8000, -50)])
    t = np.arange(n)/SR
    return x*env*(1+flutter*np.sin(2*np.pi*np.round(21*n/SR)*SR/n*t)*env)


def bump(t, a, b, up=.45):
    """0 before a and after b, 1 between them, highest at the share `up` of the way"""
    x = np.clip((t-a)/(b-a), 0, 1)
    return np.where(x < up, .5-.5*np.cos(np.pi*x/up), .5+.5*np.cos(np.pi*(x-up)/(1-up)))


def relic_hum():
    """Glass, and under it something that breathes. In: the upper glass opens a half tone too high. Out: it falls back.
    A sigh of a half tone is what turns heads, the loudness is not"""
    r = rng(6300)
    T = 7.2
    n = N(T)
    t = np.arange(n)/SR
    up = bump(t, .10, 2.05)+.85*bump(t, 3.75, 5.60)
    down = bump(t, 1.35, 3.70, .35)+.9*bump(t, 4.95, 7.15, .35)
    y = glass(440, n, r, .62+.38*np.sin(2*np.pi*t/T*2-.6), True, .08, .04)*.55
    y += glass(698.46, n, r, up**1.4, True, .12, .06)*.62
    y += glass(659.26, n, r, down**1.4, True, .12, .06)*.66
    # the same sigh two octaves higher, where the forest is quiet: from far away the ear finds the place by it
    y += .20*glass(2793.8, n, r, up**1.8, True, .18, .10)+.22*glass(2637, n, r, down**1.8, True, .18, .10)
    breath = lungs(n, r, bump(t, .10, 1.55, .6)+bump(t, 3.72, 5.15, .6), 5.)*.55+lungs(n, r, bump(t, 1.75, 3.55, .3)
        +bump(t, 5.35, 7.10, .3), 0., .45)
    y = k1(y)+.34*k1(breath)
    whole = np.round(55*T)/T
    return y+.10*np.sin(2*np.pi*whole*t)*(bump(t, 1.75, 3.55, .3)+bump(t, 5.35, 7.10, .3))


def relic_take():
    """a hand closes around it. It draws breath, higher and higher, and is quiet"""
    r = rng(6310)
    T = 1.42
    n = N(T)
    t = np.arange(n)/SR
    y = np.zeros(n)
    c = np.zeros(N(.4))
    c[:N(.0004)] = np.hanning(N(.0004))
    for s, g in ((.004, .30), (.047, .16)):
        put(y, k1(modes(c, [1320, 2376, 3630, 5170, 6900], [.10, .08, .06, .04, .03], [1., .9, .6, .4, .2])), s, g)
    put(y, cloth(.22, r, lo=300, hi=3600), .02, .16)
    f = curve([(0, 440), (.18, 447), (.45, 523), (.66, 698), (T, 698)], n, log=True)
    grip = np.clip((.70-t)/.035, 0, 1)
    e = curve([(0, 0), (.10, .35), (.50, .85), (.66, 1.), (T, 1.)], n)*grip
    y += .55*glass(f, n, r, e, False, .16, .10)
    y += .24*glass(f*1.4983, n, r, e**1.6, False, .20, .10)
    m = N(.72)
    b = curve([(0, 0), (.12, .25), (.55, .9), (.68, 1.), (.72, 0)], m)
    put(y, k1(air(b, mouth([(0, 'u', .6), (.6, 'o', .8), (1, 'x', .5)]), .30, r, 70)), 0, .42)
    put(y, thud(r, 58, .13), .700, .62)
    put(y, thud(r, 58, .12), .905, .34)
    far = glass(1396.9, n, r, np.clip((t-.70)/.02, 0, 1)*np.exp(-np.clip(t-.70, 0, None)/.16), False, .2, .1)
    y += .10*far
    return fade(wet(y, hall(r, 1.2, 1.1, -3), .16)[:N(1.30)], .001, .40)


def relic_dust():
    """a crack runs through it, the tone sags, and it is sand"""
    r = rng(6320)
    T = 2.4
    n = N(T)
    t = np.arange(n)/SR
    y = np.zeros(n)
    k = 34
    at = .004+np.sort(np.r_[0., r.gamma(1.3, .07, k-1)])
    y += .55*k1(pings(n, at, 1700*4.6**r.random(k), r.uniform(.002, .011, k),
        np.r_[2.2, r.pareto(1.5, k-1).clip(.1, 3)], ph=r.random(k)*6.28))
    put(y, crack(r, 1500, 9000, .16, .012, 14, .02, .5), .004, .40)
    fall = 2**(-np.clip(t/1.25, 0, 1)**1.4*5/12)
    e = np.exp(-t/.48)*np.clip(1+np.clip(t/.5, 0, 1)*.9*wander(n, 26, r), 0, 2)*np.clip(t/.02, 0, 1)
    y += .30*glass(440*fall, n, r, e, False, .25, .15)+.22*glass(659.26*fall**1.15, n, r, e, False, .25, .15)
    # the grains: fewer and fewer, and lower, because the fine ones are gone first
    k = 5200
    at = .05+r.gamma(1.55, .36, k)
    q = np.clip(at/1.7, 0, 1)
    f = (5200*(1-q)+1500*q)*np.exp(.42*r.standard_normal(k))
    sand = pings(n, at, f, r.uniform(.00015, .0007, k), r.pareto(1.9, k).clip(0, 6), ph=r.random(k)*6.28)
    e = np.interp(t, [0, .05, .25, .8, 1.5, 2.1, T], [0, .3, 1., .62, .22, .04, 0])
    y += .40*k1(sand)+.16*k1(shaped(n, r, [(500, -20), (1800, -4), (4200, 0), (8500, -8), (15000, -22)])*e*np.clip(1
        +.4*wander(n, 11, r), .2, 2))
    y += .30*k1(lungs(n, r, bump(t, .25, 1.95, .28), 7., .15))
    return fade(wet(y, hall(r, 1.2, 1.0, -4), .10)[:N(2.28)], .001, .55)


def relic_far():
    """dusk. Something wakes on the other side of the valley, and another answers it, and another"""
    r = rng(6330)
    T = 3.1
    n = N(T)
    t = np.arange(n)/SR
    y = np.zeros(n)
    for m, s, d, g in ((69, .02, 1.75, .95), (77, .52, 1.70, .72), (64, .95, 1.90, .62), (76, 1.32, 1.65, .85)):
        f = float(hz(m))*2**(np.interp(t, [s, s+d*.35, s+d], [-.35, .06, -.45])/12)
        y += g*glass(f, n, r, bump(t, s, s+d, .38)**1.3, False, .14, .09)
    y = k1(y)+.30*k1(lungs(n, r, bump(t, .9, 2.9, .35), 4.))
    h = forest(r, .9, 2.2)
    x = wet(lp(y, 2900, 1), h, .85, .30)
    return fade(echo(x, [(.31, .20, 1500), (.55, .12, 1100)])[:N(3.05)], .06, 1.0)


# --- the slip of paper -----------------------------------------------------------------------------
def pencil(T, r, *strokes):
    """graphite on paper on a table: (start, seconds, metres per second) of every stroke"""
    n = N(T)
    v = np.zeros(n)
    for t, d, s in strokes:
        put(v, np.sin(np.pi*np.arange(N(d))/N(d))**.6, t, s)
    v *= np.clip(1+.28*wander(n, 48, r), .2, 2)
    k = r.poisson(9000*T)
    at = r.random(k)*T
    w = v[np.minimum((at*SR).astype(int), n-1)]
    y = k1(pings(n, at, 1700*4.6**r.random(k), r.uniform(.00012, .0005, k), w**1.2*r.pareto(2.2, k).clip(0, 5),
        ph=r.random(k)*6.28))
    y += .75*k1(bp(white(n, r), 1900, 8200, 1)*v**1.4)
    y += .50*k1(modes(lp(y, 2400, 1), [238, 371, 604, 965], [.035, .03, .022, .015], [1., .9, .6, .35]))
    for t, d, s in strokes:
        put(y, blow(r, board(r, 700, 4200, 7, .08, -.3, .02), .0006, .05), t, .20)
    return k1(y)


def goal_new():
    """somebody writes a line down"""
    r = rng(6340)
    y = pencil(.56, r, (.01, .085, .7), (.115, .065, .55), (.20, .10, .8), (.335, .15, 1.))
    return done(lp(y, 7200, 1), r, .54, room(r, .2, .13), .05, .002, .06)


def goal_done():
    """a tick, and one low warm note"""
    r = rng(6350)
    y = zeros(1.3)
    put(y, lp(pencil(.30, r, (.008, .055, .6), (.075, .135, 1.)), 7200, 1), 0, .40)
    put(y, lp(piano(50, r, .34, 1.3, .25), 1000, 1), .150, .85)
    put(y, lp(piano(57, r, .26, 1.3, .25), 1000, 1), .155, .26)
    return fade(wet(lp(y, 5200, 1), room(r, .5, .4), .12)[:N(.76)], .0008, .42)


# --- the hare --------------------------------------------------------------------------------------
def hare_thump(i):
    """A long hind foot slaps the moss, flat and hard. It is a warning and has to carry: more drum than thud"""
    r = rng(6360+i)
    y = zeros(.5)
    m = N(.09)
    f = (172, 190)[i-1]*np.array([1, 1.7, 2.35, 3.2, 4.1, 5.3])
    skin = f, .075*(f/f[0])**-.35, np.array([.7, 1., 1., .9, .65, .35])*r.uniform(.92, 1.08, 6)
    put(y, blow(r, skin, .0021, .2, .15, 0, .4), .004, .90)
    put(y, thud(r, (92, 99)[i-1], .055), 0, .24)
    put(y, k1(bp(white(m, r), 300, 1100, 2)*np.exp(-np.arange(m)/(SR*.016))), .004, .55)
    put(y, k1(leaves(.16, r, 700, 900, 5600, np.exp(-np.arange(N(.16))/(SR*.030)))), .006, .13)
    return done(lp(drive(y, 2.3), 3600, 1), r, .30, forest(r, .05, .6), .05, .0008, .14)


TABLE = {
    **many('search', search, (1, 2, 3, 4), -22),
    **many('dig', dig, (1, 2, 3, 4), -18),
    **many('well_turn', well_turn, (1, 2, 3), -19.5),
    'well_drip': lambda: save('well_drip', well_drip(), -19.5),
    **many('pry', pry, (1, 2, 3), -18),
    'pry_open': lambda: save('pry_open', pry_open(), -16),
    **many('cans', cans, (1, 2, 3), -19.5),
    **many('cable', cable, (1, 2, 3), -20),
    **many('find', find, (1, 2), -22),
    'find_rare': lambda: save('find_rare', find_rare(), -20.5),
    'find_none': lambda: save('find_none', find_none(), -27),
    **many('bench_hit', bench_hit, (1, 2, 3, 4), -15.5),
    **many('bench_miss', bench_miss, (1, 2), -12.5),
    'bench_done': lambda: save('bench_done', bench_done(), -22),
    'relic_hum': lambda: save('relic_hum', relic_hum(), -23, True),
    'relic_take': lambda: save('relic_take', relic_take(), -18.5),
    'relic_dust': lambda: save('relic_dust', relic_dust(), -19.5),
    'relic_far': lambda: save('relic_far', relic_far(), -21.5),
    'goal_new': lambda: save('goal_new', goal_new(), -31),
    'goal_done': lambda: save('goal_done', goal_done(), -27),
    **many('hare_thump', hare_thump, (1, 2), -19.7)
}
