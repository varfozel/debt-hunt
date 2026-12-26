"""The work at the bench, heavy things in the arms, and the night when the wolf comes to the wire. Last, the two ways
one wakes after dying: rangers in the forest, and a noon that nobody expected."""
from dsp import *
from wolf import thud, leaves, yelp, throat, body
from machines import creak, train, ring, arc, spark, wire
from foley import board, rod, dense, blow, crack, done, plank, squeal, LATCH, DOOR
from human import cloth, talk
from places import hand, grit, fabric, vice, bounces
from nature import record


def whole(f, T):
    """the nearest pitch that fits a whole number of times into a loop"""
    return round(f*T)/T


def near(T, x):
    """a loop heard in the cabin: the same small room round its own end"""
    return convw(x, np.r_[1, np.zeros(N(.3)-1)]+.10*room(rng(7), .3, .2))


def small_things(r, y, t, k, spread, g, lo=1500, hi=4200):
    """screws and washers that jump, each with its own voice"""
    for q in t+np.sort(r.gamma(1.5, spread, k)):
        put(y, blow(r, rod(r, r.uniform(lo, hi), 5, .07), .0004, .15), q, g*r.uniform(.3, 1.))


# --- the bench -------------------------------------------------------------------------------------
TURN = 1.2


def bench_low():
    """a crank drill in a slow hand, and a file between the turns. Eight turns, none like the other"""
    r = rng(7000)
    T = 8*TURN
    n = N(T)
    y = zeros(T)
    teeth = 17
    k = np.arange(8*teeth)
    # the arm is quick on the way down and slow over the top
    ph = k/teeth+.055*np.sin(2*np.pi*k/teeth)+.10/teeth*r.standard_normal(len(k))
    at = (ph % 8)*TURN
    x = train(n, at, (1+.4*r.standard_normal(len(k)))*(.7+.5*np.sin(2*np.pi*ph)), True)
    y += .30*k1(ring(x, *dense(board(rng(7001), 520, 4600, 12, .03, -.2, .045), rng(7001), 50), True))
    for q in range(8):
        d = r.uniform(.60, .72)
        m = N(d)
        e = hand(d, r, (0, d, 1.))
        f = curve([(0, 34), (d*.4, r.uniform(85, 120)), (d, 38)], m, log=True)*np.exp(.10*wander(m, 9, r))
        z = creak(d, f, r, [240, 410, 640, 1010, 1580, 2400], [.05, .045, .04, .03, .02, .012],
            [.7, 1., 1., .8, .5, .3], e, .12)
        put(y, k1(z), q*TURN+.02, r.uniform(.24, .38), True)
        # the file: every tooth of it is a small step
        for s, g in ((.60, 1.), (.88, .55)) if q % 2 else ((.68, .8),):
            d = r.uniform(.25, .31)
            m = N(d)
            e = hand(d, r, (0, d, 1.))
            z = kr(bp(white(m, r), 1100, 5200, 1))*(.35+np.clip(np.sin(2*np.pi*np.cumsum(150+190*e)/SR), 0, 1))
            z = z+.5*modes(z, [1320, 2210, 3480], [.03, .02, .014], [.05, .05, .03])
            put(y, k1(z*e**1.3*grit(m, r, 110, .35)), q*TURN+s, g*r.uniform(.26, .38), True)
    y += .014*kr(bp(white(n, r), 240, 2400, 1, True))*np.clip(.65+.45*np.sin(2*np.pi*np.arange(n)/N(TURN)), .1, 2)
    for _ in range(9):
        put(y, blow(r, rod(r, r.uniform(1700, 3800), 5, .05), .0004, .12), r.random()*T, r.uniform(.03, .10), True)
    return near(T, y)


def bench_hot():
    """the same iron, four times as fast: it has found its note and sings it. The game bends the pitch with the tension"""
    r = rng(7010)
    T = 6.
    n = N(T)
    t = np.arange(n)/SR
    turns = 24
    a = turns*t/T
    slip = .0045*wander(n, 2.2, r, True)+.0022*wander(n, 7, r, True)+.0030*np.sin(2*np.pi*a)
    y = np.zeros(n)
    for f, g, h in ((932, 1., 0.), (939.5, .55, 1.), (1407, .42, 2.), (2478, .30, 3.), (3725, .16, 4.)):
        c = f*(1+slip)
        p = np.cumsum(c)/SR
        p = p*round(p[-1])/p[-1]
        live = np.clip(1+.38*wander(n, 3.1, r, True)+.22*np.cos(2*np.pi*a+h), .12, 2.)
        w = np.sin(2*np.pi*p+h)
        y += g*(w+.22*np.sin(4*np.pi*p+h))*live
    # it is friction, not an organ: the note is torn by the grain of the cut
    tear = np.exp(.42*kr(bp(white(n, r), 25, 190, 1, True)))
    y = kr(y*tear)*.62
    bite = bp(white(n, r), 900, 7000, 1, True)*np.clip(1+.45*np.cos(2*np.pi*a+.6), .1, 2)*np.exp(.3*wander(n, 11, r,
        True))
    y += .34*kr(bite)
    k = np.arange(turns*17)
    x = train(n, ((k+.10*r.standard_normal(len(k)))/17*T/turns) % T, 1+.4*r.standard_normal(len(k)), True)
    y += .42*kr(ring(x, *dense(board(rng(7001), 520, 4600, 12, .03, -.2, .040), rng(7001), 50), True))
    y += .30*kr(shaped(n, r, [(60, -14), (130, 0), (300, -5), (900, -20)])*(1+.4*np.cos(2*np.pi*a)))
    k = r.poisson(26*T)
    y += pings(n, r.random(k)*T, r.uniform(2600, 7600, k), r.uniform(.0006, .004, k), r.pareto(1.9, k).clip(0, 5)*.3,
        wrap=True)
    y = np.concatenate([y, y])
    return near(T, drive(y*.33, 1.7)[n//2:n//2+n])


def bench_creak(i):
    """the piece says that it is enough: a groan that climbs, and a tick at its end"""
    r = rng(7020+i)
    d, lo, hi = ((.46, 62, 330), (.38, 84, 450), (.54, 48, 260))[i-1]
    T = d+.24
    y = zeros(T+.2)
    m = N(d)
    f = curve([(0, lo), (d*.55, (lo*hi)**.5*1.15), (d, hi)], m, log=True)*np.exp(.035*wander(m, 7, r))
    e = curve([(0, 0), (d*.15, .5), (d*.8, 1.), (d, 0)], m)*np.clip(1+.4*wander(m, 14, r), .1, 2)
    put(y, k1(creak(d, f, r, np.array([330, 540, 860, 1350, 2100, 3200])*(1, 1.12, .9)[i-1],
        [.06, .055, .045, .035, .025, .016], [.7, 1., 1., .85, .6, .35], e, .018, crowd=24)), .01, .85)
    put(y, k1(creak(d, f*2.02, r, [1240, 1980, 2950, 4300], [.05, .04, .03, .02], [1., .9, .6, .3], e**2, .02, crowd=20)), .01,
        .30)
    put(y, crack(r, 700, 6000, .10, .003, 4, .05, .3), d*.62, .30)
    put(y, crack(r, 900, 7500, .12, .003, 5, .05, .4), d*.98, .62)
    return done(y, r, T, room(r, .3, .2), .10, .002, .12)


def bench_crack(i):
    """it breaks. Everybody within sixty metres knows that something broke"""
    r = rng(7030+i)
    T = 1.15
    y = zeros(T+.3)
    s = .004
    put(y, spark(r, 1., .0016), s, .5)
    put(y, crack(r, (620, 480, 760)[i-1], 9000, .30, .008, 16, .03, .7), s, 1.)
    put(y, crack(r, 900, 9000, .16, .004, 8, .03, .6), s+(.034, .052, .041)[i-1], .5)
    plate = board(r, (410, 350, 470)[i-1], 7600, 22, .011, -.1, .55)
    put(y, blow(r, plate, .0004, .8, .5), s+.001, 1.)
    put(y, blow(r, board(rng(6200), 92, 1300, 13, .055, -.35, .12), .0030, .35), s+.001, .55)
    put(y, thud(r, 90, .07), s, .42)
    # the broken end lands on the wood and turns there
    for t, g in bounces(.24+.04*r.random(), .150, .19, .62, .58, 5):
        put(y, blow(r, plate, .0007, .25), t, g*.62)
        put(y, blow(r, board(r, 190, 2300, 11, .05, -.3, .08), .0020, .2), t, .42*g)
    small_things(r, y, .14, 5, .12, .07)
    return done(drive(k1(y), 10), r, T, room(r, .45, .3), .13, .0003, .30)


def bench_done(i):
    """the last screw goes home, the thing is set upright, and something in it works again: a clean small note"""
    r = rng(7040+i)
    c = rng(7040)
    T = 1.35
    y = zeros(T+.4)
    for q in range(3):
        put(y, blow(r, LATCH(c), .0004, .1), .006+.055*q*(1+.25*q), .20+.07*q)
    s = .26
    put(y, blow(r, board(c, 128, 1900, 12, .05, -.4, .13), .0036, .4), s, .80)
    put(y, thud(r, 104, .06), s, .34)
    put(y, blow(r, board(c, 150, 2100, 12, .05, -.4, .11), .0030, .3), s+.075, .30)
    m = N(.95)
    f = ((784., 1.), (784., 1.), (698.5, 1.))[i-1][0]*np.array([1, 1.0028, 2.004, 2.99, 4.21, 5.43])
    x = np.zeros(m)
    put(x, np.hanning(N(.0010)), 0)
    if i == 2:
        put(x, np.hanning(N(.0010)), .135, .55)
    put(y, k1(modes(x, f, [.95, .8, .55, .38, .22, .14], [1., .6, .85, .70, .45, .28])), s+.115, .30)
    v = hand(.42, r, (0, .24, 1.), (.19, .23, .8))
    put(y, fabric(v, r, 1.1, .05), .62, .16)
    return done(y, r, T, room(r, .35, .25), .10, .001, .32)


def bench_bolt(i):
    """a machine is put on the bench: the iron foot, two runs of the ratchet, and the nut that will not turn any more"""
    r = rng(7050+i)
    c = rng(7050)
    T = 2.25
    y = zeros(T+.3)
    foot = dense(board(c, 230, 5200, 18, .012, -.25, .22), c, 80)
    top = board(c, 92, 1300, 13, .055, -.35, .12)
    put(y, blow(r, top, .0048, .4), .010, .95)
    put(y, blow(r, foot, .0011, .5, crowd=0), .010, .50)
    put(y, thud(r, 74, .09), .010, .60)
    put(y, blow(r, foot, .0009, .3, crowd=0), .088, .17)
    pawl = rod(c, 1900, 6, .045)
    t = .36
    for k, gap in (((11, .036), (9, .043)), ((8, .045), (12, .034)), ((13, .032), (8, .047)))[i-1]:
        for q in range(k):
            put(y, blow(r, pawl, .0004, .12, crowd=30), t, r.uniform(.24, .36))
            t += gap*(1.5-.7*np.sin(np.pi*(q+.5)/k))*r.uniform(.93, 1.07)
        t += .13
    d = .30
    m = N(d)
    f = curve([(0, 210), (.12, (330, 290, 370)[i-1]), (d, 120)], m, log=True)*np.exp(.05*wander(m, 12, r))
    put(y, squeal(d, r, f, np.hanning(m)**.6, .25, .8), t, .30)
    put(y, blow(r, foot, .0009, .6, crowd=0), t+d-.02, .52)
    put(y, blow(r, top, .0030, .4), t+d-.02, .60)
    put(y, blow(r, pawl, .0004, .12, crowd=30), t+d+.06, .20)
    return done(y[:N(t+d+.62)], r, min(T, t+d+.45), room(r, .4, .25), .10, .001, .22)


def parts_take(i):
    """a screw squeaks out, a sheet lets go, and what is worth keeping falls into the tin"""
    r = rng(7060+i)
    c = rng(7060)
    T = 1.55
    y = zeros(T+.3)
    d = (.30, .24, .34)[i-1]
    m = N(d)
    f = curve([(0, 130), (d*.5, (300, 380, 250)[i-1]), (d, 170)], m, log=True)*np.exp(.06*wander(m, 12, r))
    put(y, squeal(d, r, f, np.hanning(m)**.7, .1, .9), .01, .30)
    s = d+.05
    put(y, crack(r, 600, 6400, .14, .005, 6, .05), s, .55)
    put(y, blow(r, board(r, 320, 5600, 16, .013, -.1, .14), .0008, .4), s+.004, .42)
    tin = dense(board(c, 540, 7400, 18, .010, -.05, .17), c, 70)
    s += .22
    for q, (t, g) in enumerate(zip(np.cumsum(np.r_[0, r.uniform(.035, .11, (6, 5, 7)[i-1])]),
            r.uniform(.45, 1., 8))):
        for u, h in bounces(t, r.uniform(.045, .08), g, .6, .36, 3):
            put(y, blow(r, tin, r.uniform(.0004, .0009), .3, crowd=0), s+u, .62*h)
            put(y, blow(r, rod(r, r.uniform(1300, 4200), 5, .07), .0004, .15), s+u, .30*h)
    put(y, blow(r, board(c, 150, 2100, 12, .05, -.4, .11), .0030, .25), s, .30)
    return done(y, r, T, room(r, .35, .22), .09, .002, .20)


# --- heavy things ----------------------------------------------------------------------------------
def strain(d, r, up=False):
    """breath through teeth while the back takes the weight"""
    n = N(d)
    e = curve([(0, 0), (d*.18, .9), (d*.55, .7), (d, 0)], n)*np.exp(.10*wander(n, 14, r))

    x = air(e, mouth([(0, 'e', .9), (.4, 'a', .6), (1, 'x', 1.)]), .17, r, 300 if up else 180, teeth=.12, gl=.2)
    v = voice(curve([(0, 104), (d*.3, 121), (d, 92)], n), e**2, mouth([(0, 'm', 1), (.3, 'm', 4), (1, 'x', .3)]),
        .175, r, rd=1.6, rough=.35, breath=.25, jit=.02, shim=.1)
    return .8*k1(lp(x, 2600, 2))+.45*k1(v)


def guts(r, y, t, g, k=5):
    """what is loose inside a machine"""
    b = board(r, 340, 4600, 14, .02, -.15, .09)
    for u in t+np.sort(r.gamma(1.4, .05, k)):
        put(y, blow(r, b, r.uniform(.0006, .0016), .2), u, g*r.uniform(.3, 1.))


def carry_lift(i):
    """fingers under the edge, it scrapes, it comes up"""
    r = rng(7100+i)
    T = 1.05
    y = zeros(T+.2)
    d = .30
    m = N(d)
    e = curve([(0, 0), (.06, .7), (.20, 1.), (d, 0)], m)*np.clip(1+.5*wander(m, 14, r), .1, 2)
    put(y, k1(creak(d, curve([(0, 40), (.15, (120, 95, 150)[i-1]), (d, 70)], m, log=True), r,
        [185, 300, 470, 740, 1180, 1900], [.07, .06, .05, .04, .025, .015], [.8, 1., .9, .7, .45, .25], e, .14)), .01,
        .42)
    put(y, k1(bp(white(m, r), 350, 3200, 1)*e*grit(m, r)), .01, .22)
    put(y, blow(r, board(r, 130, 1900, 11, .05, -.4, .11), .0042, .3), .285, .46)
    guts(r, y, .30, .34)
    put(y, strain(.55, r), .20, .30)
    v = hand(.55, r, (0, .28, 1.), (.24, .30, .7))
    put(y, fabric(v, r, 1.4, .1), .24, .34)
    put(y, thud(r, 72, .08), .60, .36)
    put(y, k1(lp(white(N(.10), r), 700, 1)*expdec(N(.10), .06)), .60, .20)
    return done(y, r, T, room(r, .25, .16), .07, .003, .18)


def carry_set(i):
    """forty kilos on boards: one edge first, then the rest"""
    r = rng(7110+i)
    T = 1.05
    y = zeros(T+.3)
    floor = DOOR(r)
    s, gap = .008, (.082, .060, .105)[i-1]
    put(y, blow(r, board(r, 150, 2600, 13, .05, -.35, .13), .0032, .35), s, .48)
    put(y, blow(r, floor, .011, .7), s+gap, 1.)
    put(y, blow(r, board(r, 46, 420, 9, .06, -.5, .25), .016, .6), s+gap, .75)
    put(y, thud(r, 62, .13), s+gap, .62)
    put(y, blow(r, board(r, 280, 4800, 15, .016, -.2, .15), .0014, .35), s+gap, .32)
    guts(r, y, s+gap+.01, .34, 7)
    put(y, blow(r, floor, .008, .4), s+gap+.12+.03*r.random(), .18)
    d = .26
    m = N(d)
    put(y, k1(creak(d, curve([(0, 88), (d, 30)], m, log=True), r, [150, 262, 410, 660, 1050], [.09, .07, .05, .03, .02],
        [1, 1, .8, .5, .3], np.hanning(m), .12)), s+gap+.10, .13)
    return done(drive(y*.8, 1.5), r, T, room(r, .4, .26), .14, .001, .28)


def carry_set_earth(i):
    """the same on the forest floor: no ring at all, only weight"""
    r = rng(7120+i)
    T = .95
    y = zeros(T+.3)
    s, gap = .008, (.070, .095, .052)[i-1]
    put(y, thud(r, 84, .08), s, .42)
    put(y, thud(r, 50, .17), s+gap, 1.)
    n = N(.30)
    e = curve([(0, 0), (.006, 1), (.06, .42), (.15, .12), (.30, 0)], n)
    put(y, k1(lp(white(n, r), 640, 1)*e), s+gap, .75)
    put(y, k1(bp(white(n, r), 300, 2600, 1)*e*grit(n, r, 120)), s+gap, .32)
    x = record(f'Stone{(i+1) % 6}')
    put(y, lp(fade(speed(k1(x), .62), .001, .1), 2100, 1), s+gap, .46)
    n = N(.55)
    put(y, k1(leaves(.55, r, 520, 900, 6500, curve([(0, 1), (.08, .7), (.25, .2), (.55, 0)], n))), s+gap, .20)
    put(y, crack(r, 500, 5200, .1, .004, 5, .05), s+gap+.02+.03*r.random(), .20)
    guts(r, y, s+gap+.01, .28, 6)
    return done(y, r, T, forest(r, .05, .7), .06, .001, .24)


def cart_load_heavy(i):
    """on the boards of the cart. The axle takes it, the wheels give, everything loose on it jumps"""
    r = rng(7130+i)
    c = rng(7130)
    T = 1.6
    y = zeros(T+.4)
    bed = dense(board(c, 98, 2700, 16, .045, -.38, .20), c, 80)
    s = .008
    put(y, blow(r, bed, .0040, .5, crowd=0), s, .50)
    s += (.085, .065, .11)[i-1]
    put(y, blow(r, bed, .0065, .7, crowd=0), s, 1.)
    put(y, thud(r, 66, .12), s, .60)
    put(y, blow(r, board(r, 280, 4800, 15, .016, -.2, .15), .0014, .35), s, .28)
    for q in range(5):
        put(y, blow(r, board(r, 150*r.uniform(.9, 1.6), 2600, 12, .05, -.35, .12), .0024, .25),
            s+.05+.30*r.random()**1.3, r.uniform(.10, .30))
    guts(r, y, s+.01, .28, 6)
    # the shackle of the shaft
    for u in (.035, .10, .19):
        put(y, blow(r, rod(c, 1240, 6, .12), .0005, .2), s+u+.02*r.random(), .20*np.exp(-u*5))
    d = .52
    m = N(d)
    f = curve([(0, 60), (.12, (235, 200, 262)[i-1]), (.30, 150), (d, 60)], m, log=True)*np.exp(.07*wander(m, 8, r))
    e = curve([(0, 0), (.08, 1.), (.25, .55), (.34, .75), (d, 0)], m)
    put(y, squeal(d, r, f, e, .7), s+.05, .26)
    n = N(.5)
    put(y, k1(leaves(.5, r, 420, 600, 4200, curve([(0, 1), (.1, .5), (.5, 0)], n))), s+.02, .12)
    return done(drive(y*.8, 1.5), r, T, forest(r, .05, .8), .08, .001, .35)


# --- the wire --------------------------------------------------------------------------------------
def shiver(r, T, rate=15., t60=1.1, g=1.):
    """a post that was hit: wood in wet earth, it swings and knocks in its hole, and the wires on it sing along"""
    y = zeros(T)
    n = N(T)
    t = np.arange(n)/SR
    p = board(r, 105, 1500, 12, .05, -.4, .10)
    u = 0.
    while u < T-.2:
        put(y, blow(r, p, .0042, .2), u, .62*np.exp(-u*6.9/t60)*r.uniform(.6, 1.2))
        u += 1/rate*r.uniform(.94, 1.06)
    for f, a in ((82, .30), (110, .24), (147, .20)):
        w = wire(r, f*r.uniform(.98, 1.02), min(1.6, T))[:n]
        put(y, w*(1+.45*np.sin(2*np.pi*rate/2*t[:len(w)])), .004*r.random(), a)
    return y*g


def wire_touch(i):
    """it comes to the wire. The current holds it for a third of a second, it screams, and the post still trembles"""
    r = rng(7200+i)
    T = 2.3
    n = N(T)
    y = zeros(T+.4)
    d = (.34, .26, .42)[i-1]
    e = curve([(0, 1), (d*.5, .85), (d, .5), (d+.08, 0), (T, 0)], n)
    put(y, k1(arc(T, r, e, loose=.5)), .006, .80)
    put(y, spark(r, 1.5, .004), 0)
    x = np.zeros(N(.25))
    x[0] = 1
    put(y, k1(modes(x, [58, 97, 160], [.15, .11, .07], [1, .8, .5])), 0, .42)
    put(y, thud(r, 58, .13), .004, .50)
    put(y, shiver(r, 1.7, (15, 17, 13)[i-1]), .010, .55)
    t = .10
    for pk, end, d2, g in (((1060, 520, .20, 1.), (900, 450, .17, .7)), ((1150, 560, .26, 1.),),
            ((980, 500, .16, .9), (1080, 540, .18, 1.), (840, 420, .20, .6)))[i-1]:
        put(y, yelp(r, pk, end, d2), t, .86*g)
        t += d2+.045
    # it shakes itself and is gone through the litter
    m = N(.8)
    put(y, k1(leaves(.8, r, 420, 900, 6200, np.clip(np.sin(2*np.pi*3.4*np.arange(m)/SR), 0, 1)*np.linspace(1, 0, m))),
        t+.05, .16)
    k = 40
    at = .30+r.gamma(1.5, .30, k)
    y[:n] += pings(n, at, r.uniform(2500, 9000, k), r.uniform(.0003, .0016, k), .20*r.random(k)**2*np.exp(-at))
    return fade(wet(drive(k1(y), 2.6), forest(r, .1, 1.4), .15)[:N(T+.3)], .0004, .6)


def post_snap(i):
    """the post gives way, the wires fall slack, and it lies on the ground"""
    r = rng(7210+i)
    T = 2.1
    y = zeros(T+.5)
    d = (.30, .20, .38)[i-1]
    m = N(d)
    put(y, k1(creak(d, curve([(0, 26), (d*.6, 74), (d, 170)], m, log=True), r, [120, 205, 330, 520, 850, 1400, 2200],
        [.1, .09, .07, .05, .035, .025, .015], [.8, 1, 1, .8, .6, .4, .2], np.linspace(.2, 1, m)**1.5, .12)), .004, .24)
    s = d
    put(y, crack(r, 190, 4600, .45, .012, 26, .045, .5), s, 1.)
    put(y, crack(r, 420, 7600, .25, .006, 14, .05, .6), s+.028, .60)
    put(y, blow(r, board(r, 92, 2100, 14, .05, -.35, .2), .0035, .5), s, .62)
    put(y, thud(r, 70, .10), s, .45)
    for q, (f, u) in enumerate(((196, .012), (147, .030), (110, .055))):
        w = wire(r, f*r.uniform(.97, 1.03), 1.1)
        # it loses its tension while it sounds
        w = read_at(np.r_[0, w, 0, 0, 0], 1+np.cumsum(curve([(0, 1.), (.12, .80), (1.1, .52)], len(w))))
        put(y, fade(w, 0, .7), s+u, .065)
    for u in (.05, .11, .24):
        put(y, spark(r, 1., .0016), s+u*r.uniform(.8, 1.2), .20)
    g = s+(.52, .46, .58)[i-1]
    put(y, thud(r, 56, .16), g, .72)
    put(y, blow(r, board(r, 118, 1700, 11, .05, -.4, .12), .0050, .35), g, .36)
    put(y, thud(r, 66, .10), g+.13, .26)
    n = N(.6)
    put(y, k1(leaves(.6, r, 600, 900, 7000, curve([(0, 1), (.1, .6), (.3, .2), (.6, 0)], n))), g, .22)
    return done(drive(k1(y), 6., .05), r, T, forest(r, .1, 1.3), .14, .001, .55)


def hum_low():
    """the fence lies in the wet grass and the generator feeds the ground: fifty hertz with a load on its back"""
    r = rng(7220)
    T = 9.
    n = N(T)
    t = np.arange(n)/SR
    sag = np.exp(.10*wander(n, .7, r, True)+.05*wander(n, 2.3, r, True))
    y = np.zeros(n)
    for f, g in ((50, .60), (100, 1.), (150, .50), (200, .62), (300, .34), (400, .20), (600, .10), (800, .05)):
        y += g*np.sin(2*np.pi*f*t+f*.7)*np.clip(1+.16*wander(n, 1.1, r, True), .3, 2)
    # the governor hunts for its speed: a slow heave, eleven times in nine seconds
    y = y*(1+.26*np.sin(2*np.pi*11/T*t+.5*np.sin(2*np.pi*3/T*t)))*sag
    w = np.sin(2*np.pi*50*t)
    sheet = ring(np.diff(np.clip(np.abs(w), .2, .8), prepend=.2)*np.clip(1+.7*wander(n, 3, r, True), 0, 2.5),
        [418, 662, 1040, 1660], [.02, .018, .014, .01], [1, .8, .5, .3], True)
    y = drive(np.r_[kr(y)*.34, kr(y)*.34], 1.7, .1)[n//2:n//2+n]
    y = kr(y)+.20*kr(np.roll(sheet, -(n//2)))+.05*kr(bp(white(n, r), 500, 2600, 1, True)*np.clip(np.abs(w)-.5, 0, 1))
    return convw(y, np.r_[1, np.zeros(N(.4)-1)]+.10*forest(rng(7), .0, .4))


def line_bitten(i):
    """teeth through a rubber hose. It hisses until it is empty, and then it drips"""
    r = rng(7230+i)
    T = 3.3
    n = N(T)
    y = zeros(T+.3)
    t = np.arange(n)/SR
    m = N(.10)
    put(y, k1(bp(white(m, r), 500, 4200, 1)*np.hanning(m)*np.clip(1+.8*wander(m, 90, r), 0, 3)), .004, .40)
    put(y, crack(r, 420, 5200, .12, .008, 9, .09, .3), .075, .85)
    put(y, thud(r, 128, .05), .078, .50)
    put(y, blow(r, rod(r, 610, 7, .12), .0010, .3), .115, .24)
    h = (.95, 1.25, .75)[i-1]
    e = curve([(0, 0), (.09, 0), (.11, 1.), (.30, .70), (h, .28), (h+.45, .05), (h+.8, 0), (T, 0)], n)
    e = e*np.exp(.16*wander(n, 13, r)+.10*wander(n, 40, r))
    jet = white(n, r)
    f = curve([(0, 5200), (.3, 4300), (h+.4, 2100), (T, 1800)], n, log=True)*np.exp(.06*wander(n, 9, r))
    jet = svf(jet, f, 1.6, 'bp')+.45*hp(jet, 3800, 1)*.5
    put(y, kr(jet[:n])*e*.16, 0, 1.)
    # it sputters when air gets into it
    k = r.poisson(170)
    at = .35+r.random(k)*(h+.4)
    fb = r.uniform(420, 1700, k)
    y[:n] += .16*pings(n, at, fb, 1/fb*r.uniform(2.5, 6, k), r.pareto(2., k).clip(0, 4)*np.interp(at, [.3, h, h+.8],
        [.2, 1., 0]), fb*r.uniform(2, 8, k), rise=.0014)
    # drops into a puddle: further and further apart
    q, gap = h+.10, .13
    while q < T-.22:
        fb = r.uniform(620, 1500)
        put(y, pings(N(.12), [.002], [fb], [4.5/fb], [1.], [fb*r.uniform(4, 11)], rise=.0012), q, r.uniform(.22, .42))
        put(y, pings(N(.05), [0.], [r.uniform(3000, 6000)], [.0007], [1.]), q-.0035 if q > .004 else 0, .14)
        gap *= 1.16
        q += gap*r.uniform(.8, 1.2)
    return done(y, r, T, forest(r, .0, .5), .05, .002, .12)


def surge(i):
    """three seconds in which the generator gives everything it has. The hand is still on the lever: the blow is a sound
    of its own, because he may let go"""
    r = rng(7240+i)
    T = 3.
    n = N(T)
    t = np.arange(n)/SR
    x = t/T
    lo, hi = ((62, 236), (58, 262), (66, 214))[i-1]
    f = lo*(hi/lo)**(x**1.25)*np.exp(.010*wander(n, 6, r))
    ph = 2*np.pi*np.cumsum(f)/SR
    y = sum(g*np.sin(h*ph+h*h) for h, g in ((1, 1.), (2, .8), (3, .55), (4, .35), (6, .22), (8, .12)))
    buzz = np.diff(np.clip(np.abs(np.sin(ph/1)), .12, .9), prepend=.12)
    y = kr(y)*(.75-.25*x)+kr(buzz)*(.10+.50*x**2)
    whine = np.cumsum(f*11.3)/SR
    y += .16*x**2*np.sin(2*np.pi*whine)*(1+.5*np.sin(ph))
    sheet = modes(y*np.clip(1+.6*wander(n, 8, r), 0, 2), [318, 505, 742, 1180, 1790, 2600],
        [.05, .04, .03, .02, .015, .01], [1, .9, .7, .5, .3, .2])
    y += .32*x*kr(sheet)
    y = y*(.10+.90*x**1.7)*(1+.10*np.sin(2*np.pi*np.cumsum(5+17*x)/SR))
    k = np.arange(26)
    for s in 3*(1-(r.random(26))**2.0*.9):
        for j in range(r.integers(1, 5)):
            put(y, spark(r, r.uniform(.3, 1.), r.uniform(.0004, .0016)), min(s, 2.96)+j*.01, .9*(s/3)**2)
    c = LATCH(r)
    put(y, blow(r, c, .0008, .2), .004, .16)
    return fade(wet(drive(y*.55, 1.9, .08), forest(r, .05, .6), .06)[:n], .004, .006)


def surge_blow(i):
    """all of it at once: through the wire, through whatever leans against it, and the forest answers"""
    r = rng(7250+i)
    T = 2.8
    n = N(T)
    y = zeros(T+.4)
    d = (.50, .38, .62)[i-1]
    x = np.zeros(N(.6))
    x[0] = 1
    put(y, spark(r, 1.8, .006), 0)
    put(y, k1(modes(x, [41, 67, 104, 171], [.42, .28, .18, .10], [1, .9, .6, .35])), 0, 1.15)
    put(y, k1(lp(white(N(.5), r), 1300, 1)*expdec(N(.5), .28)), .001, .55)
    e = curve([(0, 1.), (.06, .9), (d*.6, .6), (d, .22), (d+.15, 0), (T, 0)], n)
    put(y, k1(arc(T, r, e, (100, 118, 92)[i-1], .7, .7)), .003, .85)
    for f, s in ((82, 0), (110, .008), (147, .016), (196, .024), (262, .05)):
        put(y, wire(r, f*r.uniform(.985, 1.015), 1.9), s, .16)
    f = curve([(0, 118), (.35, 82), (1.4, 50), (T, 46)], n, log=True)
    y[:n] += .04*np.sin(2*np.pi*np.cumsum(f)/SR)*curve([(0, 1), (.5, .5), (1.6, .08), (T, 0)], n)
    k = 90
    at = .15+r.gamma(1.5, .33, k)
    y[:n] += pings(n, at, r.uniform(2300, 9000, k), r.uniform(.0003, .0018, k), .26*r.random(k)**2*np.exp(-at*.9))
    return fade(wet(drive(k1(y), 10), forest(r, .2, 2.0), .20)[:N(T+.3)], .0003, .9)


# --- the door and the walls ------------------------------------------------------------------------
def drag(i):
    """what we mended leaves the house: over the boards, over the sill, into the litter, tug by tug"""
    r = rng(7300+i)
    T = 4.
    n = N(T)
    t = np.arange(n)/SR
    y = zeros(T+.3)
    sill = (1.75, 1.45, 2.05)[i-1]
    v = np.zeros(n)
    u = .02
    while u < T-.55:
        d = r.uniform(.42, .62)
        m = N(d)
        put(v, np.sin(np.pi*(np.arange(m)/m)**.65)**1.3, u, r.uniform(.7, 1.05))
        u += d*r.uniform(.86, 1.08)
    v *= np.clip(1+.25*wander(n, 11, r), .2, 2)
    wood = np.clip((sill-t)/.05, 0, 1)
    soil = np.clip((t-sill-.03)/.08, 0, 1)
    m = N(sill)
    f = np.maximum(28+95*v[:m], 14)*np.exp(.10*wander(m, 9, r))
    put(y, k1(creak(sill, f, r, [98, 172, 283, 445, 720, 1150, 1850], [.11, .09, .07, .05, .035, .025, .015],
        [.8, 1, 1, .8, .6, .4, .2], v[:m], .14)), 0, .60)
    put(y, k1(creak(sill, f*3.9, r, [640, 1010, 1560, 2400, 3500], [.04, .035, .03, .02, .012], [1, .9, .7, .5, .25],
        v[:m]**2, .06)), 0, .20)
    y[:n] += .22*k1(bp(white(n, r), 260, 2600, 1)*v*grit(n, r)*wood)
    # every board has an edge
    way = np.cumsum(v)/SR
    for q in np.arange(.16, way[N(sill)-1], .16):
        put(y, blow(r, DOOR(r), .006, .25), float(np.interp(q, way, t)), .30*r.uniform(.5, 1.1))
    put(y, blow(r, DOOR(r), .009, .6), sill, .62)
    put(y, thud(r, 58, .14), sill+.07, .62)
    guts(r, y, sill+.07, .34, 7)
    y[:n] += .46*k1(lp(shaped(n, r, [(60, -8), (160, 0), (500, -3), (1500, -12), (5000, -26)]), 2600, 1)*v
        *grit(n, r, 60, .5)*soil)
    y[:n] += .34*k1(leaves(T, r, 900, 800, 6500, v**1.3*soil))
    for q in sill+.2+np.sort(r.random(5))*(T-sill-1.):
        put(y, crack(r, 420, 5200, .1, .004, 5, .05), q, r.uniform(.12, .30))
    e = np.interp(t, [0, T-.5, T], [1, 1, 0])
    return done(y[:n]*e, r, T, room(r, .35, .2), .06, .003, .35)


def door_lean(i):
    """a shoulder on this side, a quarter ton on the other. Heard from inside: no crash, it goes through the bones"""
    r = rng(7310+i)
    T = 1.45
    y = zeros(T+.4)
    s = .008
    put(y, blow(r, board(r, 44, 420, 9, .06, -.5, .3), .024, .8), s, 1.1)
    put(y, blow(r, board(r, 74, 900, 14, .055, -.5, .2), .010, .6), s, .70)
    put(y, thud(r, 57, .13), s, .55)
    for q, g in zip(s+np.cumsum(r.uniform(.04, .075, 6)), (.52, .40, .30, .20, .13, .08)):
        put(y, blow(r, LATCH(r), .0010, .2), q, .40*g)
        put(y, blow(r, board(r, 130, 1900, 12, .05, -.4, .1), .0045, .25), q+.003, .55*g)
    # the planks bend, and the boots of the one who holds them slide back by a hand
    d = (.72, .55, .85)[i-1]
    m = N(d)
    e = curve([(0, 0), (d*.2, 1), (d*.55, .5), (d*.75, .7), (d, 0)], m)*np.clip(1+.5*wander(m, 8, r), .1, 2)
    f = curve([(0, 32), (d*.35, (92, 116, 74)[i-1]), (d, 26)], m, log=True)*np.exp(.10*wander(m, 7, r))
    put(y, k1(creak(d, f, r, [92, 165, 262, 410, 640, 1010, 1600], [.12, .1, .08, .06, .04, .03, .015],
        [.8, 1, 1, .8, .6, .4, .2], e, .12)), .10, .34)
    q = N(.24)
    put(y, k1(bp(white(q, r), 380, 2600, 1)*np.hanning(q)*grit(q, r)), .055, .18)
    put(y, strain(.50, r), .05, .24)
    return done(drive(y*.8, 1.5, .05), r, T, room(r, .5, .3), .16, .001, .35)


def claws_wall(i):
    """four claws down a log wall, from outside. It is not trying to come in. It lets us know"""
    r = rng(7320+i)
    c = rng(7320)
    plan = (((.02, .62, .8), (.88, .85, 1.)), ((.02, 1.25, 1.),), ((.02, .42, .7), (.56, .46, .85), (1.15, .80, 1.)))[i-1]
    T = plan[-1][0]+plan[-1][1]+.55
    y = zeros(T+.4)
    wall = dense(board(c, 88, 2600, 22, .045, -.3, .16), c, 90)
    for t0, d, g in plan:
        m = N(d)
        e = curve([(0, 0), (d*.08, 1.), (d*.5, .8), (d*.85, .6), (d, 0)], m)*np.clip(1+.4*wander(m, 7, r), .1, 2)
        ph = np.cumsum(curve([(0, 15), (d*.3, 27), (d*.7, 21), (d, 11)], m, log=True)*np.exp(.30*wander(m, 6, r)))/SR
        e = e*(.12+1.2*np.exp(-(ph % 1)*4.)*np.clip(1+.5*wander(m, 14, r), .1, 2))
        put(y, thud(r, 92, .06), t0, .22*g)
        for k in range(4):
            f = curve([(0, 90), (d*.15, r.uniform(210, 300)), (d*.6, r.uniform(150, 230)), (d, 70)], m,
                log=True)*np.exp(.18*wander(m, 9, r)+.07*wander(m, 27, r))
            b = np.array([420, 690, 1080, 1650, 2500, 3700])*r.uniform(.9, 1.1, 6)
            z = creak(d, f, r, b, [.022, .02, .017, .014, .01, .007], [.8, 1, 1, .8, .5, .3], e, .16)
            z = .55*k1(z)+.40*k1(bp(white(m, r), 900, 6200, 1)*e*np.clip(1+.9*wander(m, 60, r), 0, 3))
            put(y, z, t0+.014*k+r.uniform(0, .02), g*r.uniform(.6, 1.))
        for u in np.sort(r.random(4))*d:
            put(y, crack(r, 420, 5600, .12, .004, 6, .05, .3), t0+u, g*r.uniform(.5, 1.1))
    x = kr(modes(lp(y, 4200, 1), *wall))
    y = .7*kr(y)+.75*x
    return done(drive(k1(y)*.6, 1.4), r, T, room(r, .5, .3), .16, .002, .30)


# --- who dies here wakes up ------------------------------------------------------------------------
def rangers(i):
    """boots on the road, the door of a car, and two men who say something. One cannot hear what"""
    r = rng(7400+i)
    T = 7.8
    y = zeros(T+.5)
    from foley import cab_door
    car = (.35, 4.6)[i-1]
    put(y, k1(cab_door(i)), car, .50)
    t = (1.75, .10)[i-1]
    for q in range((9, 7)[i-1]):
        x = fade(record(f'Gravel{int(r.integers(0, 6))}'), .001, .08)
        put(y, speed(k1(x), r.uniform(.80, .95)), t, r.uniform(.30, .44)*(.6+.05*q))
        put(y, thud(r, 78, .06), t+.004, .20)
        t += r.uniform(.47, .56)
    for s, d, f0, L, g in (((2.35, 1.5, 112, .175, .75), (4.25, .9, 141, .165, .55), (5.45, 1.6, 108, .175, .85)),
            ((.9, 1.2, 138, .165, .6), (2.35, 1.7, 110, .175, .85), (5.75, 1.5, 137, .165, .75)))[i-1]:
        put(y, k1(talk(d, r, f0, L, 4.3)), s, g)
    y = hp(lp(lp(y, 2300, 1), 5200, 1), 190, 1)
    return fade(wet(np.r_[y, zeros(1.)], forest(r, .7, 2.2), .55, .6)[:N(T+.9)], .02, 1.2)


def noon():
    """the ears open first. Then the birds are there, as if nothing had happened, and somebody breathes in: he himself"""
    r = rng(7410)
    T = 5.6
    n = N(T)
    t = np.arange(n)/SR
    y = np.zeros(n)
    f = 3150*np.exp(.0006*wander(n, 2, r))
    y += .045*np.sin(2*np.pi*np.cumsum(f)/SR)*curve([(0, 0), (.25, 1), (1.6, .45), (3.6, .04), (T, 0)], n)
    x = np.zeros(n)
    for s, b, g in ((.35, 2, .8), (2.05, 4, 1.), (3.15, 1, .7)):
        put(x, k1(hp(record(f'Bird{b}'), 600)), s, g)
    x = wet(x, forest(r, .3, 1.6), .25)[:n]
    x = 3.*x+.06*kr(shaped(n, r, [(100, -14), (400, -4), (1500, 0), (4000, -5), (12000, -18)])*np.exp(.2*wander(n, .9, r)))
    y += svf(x, curve([(0, 260), (.9, 420), (1.7, 2400), (2.4, 11000), (T, 15000)], n, log=True), .7)*curve([(0, .1),
        (1.0, .4), (2.2, 1.), (T, .9)], n)*.55
    for s, g in ((.18, .8), (1.02, .55), (1.84, .3)):
        put(y, thud(r, 47, .11), s, .55*g)
        put(y, thud(r, 58, .08), s+.27, .32*g)

    d = .85
    m = N(d)
    e = curve([(0, 0), (.22, .55), (.62, 1.), (.76, .5), (d, 0)], m)
    put(y, k1(air(e, mouth([(0, 'x', .5), (.5, 'a', .8), (1, 'x', .4)]), .17, r, 320, teeth=.10, gl=.3)), 1.15, .20)
    d = 1.15
    m = N(d)
    e = curve([(0, 0), (.12, 1.), (.5, .5), (d, 0)], m)
    put(y, k1(lp(air(e, mouth([(0, 'a', .7), (1, 'u', .8)]), .17, r, 150, teeth=.08, gl=.3), 2600, 1)), 2.12, .15)
    v = hand(.95, r, (0, .40, .8), (.36, .55, 1.))
    put(y, fabric(v, r, 1.3, .08), 2.55, .20)
    return fade(y, .05, 1.0)


# --- the camera ------------------------------------------------------------------------------------
def shutter(i):
    """an old camera takes its picture: the release gives, the mirror slaps, the curtain runs, and the lever winds on"""
    r = rng(7500+i)
    c = rng(7500)
    T = .75
    y = zeros(T+.2)
    put(y, blow(r, LATCH(c), .0003, .06), .004, .30)
    s = .030
    put(y, blow(r, board(c, 640, 6200, 14, .012, -.1, .12), .0006, .10), s, 1.)
    put(y, thud(r, 210, .02), s, .35)
    q = s+(.052, .046, .060)[i-1]
    put(y, blow(r, board(c, 980, 8200, 12, .008, -.05, .10), .0004, .08), q, .62)
    # six teeth of the winding lever, quicker towards the end
    t = q+.17
    for j in range(6):
        put(y, blow(r, LATCH(c), .0004, .04), t, r.uniform(.13, .20))
        t += (.036-.002*j)*r.uniform(.94, 1.06)
    put(y, blow(r, LATCH(c), .0005, .08), t+.012, .34)
    return done(y, r, T, room(r, .2, .15), .05, .0003, .12)


TABLE = {
    **many('shutter', shutter, (1, 2, 3), -18),
    'bench_low': lambda: save('bench_low', bench_low(), -23, True),
    'bench_hot': lambda: save('bench_hot', bench_hot(), -18.5, True),
    **many('bench_creak', bench_creak, (1, 2, 3), -17),
    **many('bench_crack', bench_crack, (1, 2, 3), -13.5),
    **many('bench_done', bench_done, (1, 2, 3), -19),
    **many('bench_bolt', bench_bolt, (1, 2, 3), -16.5),
    **many('parts_take', parts_take, (1, 2, 3), -19),
    **many('carry_lift', carry_lift, (1, 2, 3), -20),
    **many('carry_set', carry_set, (1, 2, 3), -15.5),
    **many('carry_set_earth', carry_set_earth, (1, 2, 3), -16.5),
    **many('cart_load_heavy', cart_load_heavy, (1, 2, 3), -15),
    **many('wire_touch', wire_touch, (1, 2, 3), -11.5),
    **many('post_snap', post_snap, (1, 2, 3), -12.8),
    'hum_low': lambda: save('hum_low', hum_low(), -23, True),
    **many('line_bitten', line_bitten, (1, 2, 3), -17),
    **many('surge', surge, (1, 2, 3), -14, trim=False, ins=.004, outs=.006),
    **many('surge_blow', surge_blow, (1, 2, 3), -11.3),
    **many('drag', drag, (1, 2, 3), -16.5),
    **many('door_lean', door_lean, (1, 2, 3), -14),
    **many('claws_wall', claws_wall, (1, 2, 3), -15.5),
    **many('rangers', rangers, (1, 2), -21),
    'noon': lambda: save('noon', noon(), -22)
}
