"""Repairs by hand at the bench: what every tool and every part says, close to the ear and dry. The loops run as long as
the hand moves; the game bends their loudness and pitch."""
from dsp import *
from machines import creak, train, ring, spark
from foley import board, rod, dense, blow, crack, done
from toil import near, small_things

IRON = lambda r, f=900: rod(r, f, 7, .16)
TIN = lambda r: board(r, 420, 7200, 14, .012, -.1, .12)
WOOD = lambda r: board(r, 190, 3200, 14, .06, -.4, .14)


def short(x, r, T, g=.06):
    return done(x, r, T, room(r, .18, .12), g, .0003, .03)


def hit(T, *parts):
    y = zeros(T)
    for x, t, g in parts:
        put(y, x, t, g)
    return y


def hiss(r, T, lo, hi, t60):
    return k1(bp(white(N(T), r), lo, hi, 1)*expdec(N(T), t60))


def pick(i):
    r = rng(8000+i)
    return short(hit(.25, (blow(r, IRON(r, 2300), .0004, .1), .004, .5), (blow(r, IRON(r, 3100), .0004, .08), .02+.02*r.random(), .3)), r, .25)


def turn(i):
    r = rng(8010+i)
    return short(hit(.12, (blow(r, rod(r, r.uniform(1500, 2100), 4, .03), .0006, .06), .003, 1.)), r, .12)


def seat(i):
    """home: a thud with iron in it, and a small latch"""
    r = rng(8020+i)
    return short(hit(.55, (blow(r, WOOD(r), .004, .3), .004, .9), (blow(r, TIN(r), .0012, .3), .006, .5),
        (blow(r, IRON(r, 1700), .0005, .2), .055+.02*r.random(), .45)), r, .55, .1)


def stone(i):
    r = rng(8030+i)
    b = board(r, 900, 6800, 10, .03, -.1, .05)
    return short(hit(.35, (blow(r, b, .0009, .15), .004, 1.), (blow(r, b, .0008, .12), .045+.02*r.random(), .35),
        (hiss(r, .12, 1800, 7000, .06), .01, .16)), r, .35)


def gear(i):
    """brass on its axle, and the teeth find each other"""
    r = rng(8040+i)
    b = rod(r, r.uniform(1900, 2300), 7, .30)
    return short(hit(.7, (blow(r, b, .0005, .5), .004, .7), (blow(r, IRON(r, 3300), .0004, .1), .07, .5),
        (blow(r, IRON(r, 3700), .0004, .1), .10, .4)), r, .7, .1)


def glass(i):
    r = rng(8050+i)
    y = zeros(.6)
    for k in range(5):
        put(y, blow(r, rod(r, r.uniform(2600, 5200), 6, .22), .0003, .3), .004+.05*k*r.random(), r.uniform(.25, .8))
    return short(y, r, .6, .08)


def plug(i):
    r = rng(8060+i)
    return short(hit(.35, (blow(r, TIN(r), .0008, .12), .004, .7), (blow(r, IRON(r, 2500), .0004, .1), .03, .6),
        (hiss(r, .09, 3000, 11000, .05), .034, .28)), r, .35)


def spring(i):
    """a small coil that is let go: its note falls as it calms down"""
    r = rng(8070+i)
    n = N(.8)
    t = np.arange(n)/SR
    f = r.uniform(520, 760)
    y = np.zeros(n)
    for k, g in ((1, 1.), (2.03, .6), (3.1, .4), (4.3, .25)):
        y += g*np.sin(2*np.pi*np.cumsum(f*k*(1+.05*np.exp(-t*9)+.012*np.sin(2*np.pi*23*t)*np.exp(-t*4)))/SR)*np.exp(-t*(5+3*k))
    return short(hit(.8, (k1(y), .004, .6), (blow(r, IRON(r, 2400), .0004, .1), .002, .8)), r, .8, .08)


def ratchet(i):
    r = rng(8080+i)
    y = zeros(.16)
    for k in range(3):
        put(y, blow(r, rod(r, r.uniform(2700, 3300), 5, .035), .0003, .05), .003+.022*k*r.uniform(.8, 1.2), r.uniform(.6, 1.))
    return short(y, r, .16)


def click(i):
    """the torque wrench lets go: one feels it in the wrist"""
    r = rng(8090+i)
    return short(hit(.45, (blow(r, IRON(r, 1150), .0005, .3), .004, 1.), (blow(r, WOOD(r), .003, .2), .004, .55),
        (blow(r, IRON(r, 2900), .0003, .08), .028, .5)), r, .45, .09)


def squeak(i):
    r = rng(8100+i)
    d = r.uniform(.22, .34)
    n = N(d)
    f = curve([(0, r.uniform(150, 230)), (d*.5, r.uniform(330, 470)), (d, r.uniform(200, 280))], n, log=True)*np.exp(.08*wander(n, 13, r))
    e = np.hanning(n)**.6
    return short(hit(d+.12, (k1(creak(d, f, r, [620, 1180, 1870, 2900], [.05, .04, .03, .02], [.8, 1, .7, .4], e, .06)), .004, 1.)), r, d+.12)


def free(i):
    """rust that breaks, and then it runs"""
    r = rng(8110+i)
    return short(hit(.7, (crack(r, 700, 6200, .2, .012), .003, .9), (blow(r, IRON(r, 760), .0008, .4), .012, .8),
        (hiss(r, .3, 900, 5200, .22), .03, .18)), r, .7, .1)


def oil(i):
    r = rng(8120+i)
    y = zeros(.35)
    n = N(.05)
    for k in range(2):
        f = curve([(0, r.uniform(380, 520)), (.05, r.uniform(900, 1300))], n, log=True)
        put(y, np.sin(2*np.pi*np.cumsum(f)/SR)*np.hanning(n), .01+.09*k, .7-.2*k)
    put(y, blow(r, TIN(r), .003, .1), .0, .25)
    return short(k1(y), r, .35)


def thread(i):
    r = rng(8130+i)
    d = .19
    e = np.hanning(N(d))
    x = kr(bp(white(N(d), r), 1300, 7800, 1))*(.4+np.clip(np.sin(2*np.pi*np.cumsum(120+260*e)/SR), 0, 1))*e
    return short(hit(.28, (k1(x), .002, .8), (blow(r, board(r, 260, 1900, 8, .12, -.4, .04), .004, .08), .17, .5)), r, .28)


def gleam(i):
    r = rng(8140+i)
    return short(hit(.6, (blow(r, rod(r, 2900+300*i, 4, .5), .0006, .5), .004, .6), (blow(r, rod(r, 4350+300*i, 3, .4), .0005, .4), .06, .4)), r, .6, .16)


def switch(i):
    r = rng(8150+i)
    return short(hit(.25, (blow(r, WOOD(r), .0012, .1), .003, .8), (blow(r, IRON(r, 2100), .0004, .08), .012, .7)), r, .25)


def key(i):
    """a long lever goes down and comes back"""
    r = rng(8160+i)
    return short(hit(.4, (blow(r, TIN(r), .0009, .14), .003, .9), (blow(r, IRON(r, 1500), .0005, .16), .018, .6),
        (blow(r, TIN(r), .0011, .1), .135, .35)), r, .4)


def drawer():
    r = rng(8170)
    y = zeros(1.6)
    bell = np.array([2093, 4190, 5611, 8300]), np.array([1.1, .7, .5, .3]), np.array([1., .5, .35, .2])
    put(y, blow(r, bell, .0005, 1.3, .1, 0), .004, .7)
    n = N(.3)
    put(y, k1(kr(bp(white(n, r), 260, 2600, 1))*curve([(0, 0), (.05, 1), (.3, .3)], n)), .05, .4)
    put(y, blow(r, WOOD(r), .006, .4), .34, 1.)
    small_things(r, y, .36, 14, .05, .28, 2600, 6200)
    return short(y, r, 1.6, .1)


def tube():
    """the picture comes: a relay, a crackle on the glass and the high whistle for a moment"""
    r = rng(8180)
    n = N(1.1)
    t = np.arange(n)/SR
    y = zeros(1.2)
    put(y, blow(r, WOOD(r), .003, .2), .004, .8)
    put(y, k1(bp(white(n, r), 2400, 9000, 1)*np.exp(-t*7)*(.4+.6*(wander(n, 40, r) > .4))), .02, .4)
    put(y, np.sin(2*np.pi*(60*t+.4*np.sin(2*np.pi*2*t)))*np.exp(-t*3.2), .02, .35)
    return short(y, r, 1.2)


def tick(i, low):
    r = rng(8190+i+10*low)
    f = 1250 if low else 1650
    return short(hit(.3, (blow(r, rod(r, f, 5, .05), .0005, .1), .003, 1.), (blow(r, WOOD(r), .0015, .1), .003, .45),
        (blow(r, rod(r, f*1.7, 4, .03), .0004, .05), .021, .35)), r, .3, .1)


def dial(i):
    r = rng(8210+i)
    return short(hit(.12, (blow(r, rod(r, r.uniform(2100, 2600), 5, .03), .0003, .06), .002, 1.)), r, .12)


def wheel(i):
    """a notch finds its bar: deep in the door"""
    r = rng(8220+i)
    return short(hit(.8, (blow(r, board(r, 130, 2100, 14, .02, -.4, .25), .003, .5), .004, 1.), (blow(r, IRON(r, 820), .0007, .4), .006, .7),
        (blow(r, IRON(r, 1400), .0005, .2), .09, .3)), r, .8, .14)


def cord(i):
    r = rng(8230+i)
    n = N(.42)
    e = curve([(0, 0), (.06, 1), (.25, .8), (.42, 0)], n)
    at = np.cumsum(curve([(0, 40), (.15, 150), (.42, 60)], n))/SR
    k = np.diff(np.floor(at), prepend=0) > 0
    x = np.zeros(n)
    x[k] = 1
    y = k1(modes(x, *dense(TIN(r), r, 40)))*e
    return short(hit(.7, (y, .003, .9), (k1(bp(white(n, r), 500, 4200, 1)*e), .003, .3), (blow(r, IRON(r, 640), .001, .3), .40, .6)), r, .7, .1)


def engine():
    """three coughs, then it runs up and settles"""
    r = rng(8240)
    T = 2.4
    n = N(T)
    f = curve([(0, 9), (.4, 16), (.9, 34), (1.4, 27), (T, 25)], n)
    p = np.cumsum(f)/SR
    k = np.diff(np.floor(p), prepend=0) > 0
    x = np.zeros(n)
    x[k] = r.uniform(.6, 1.1, int(k.sum()))
    y = k1(modes(x, *dense(board(r, 58, 1500, 16, .10, -.5, .09), r, 60)))+.35*k1(conv(x, hiss(r, .05, 200, 2600, .03))[:n])
    return fade(k1(y)*curve([(0, .7), (.9, 1), (1.7, .7), (T, 0)], n), .004, .3)


def lid(i):
    """sheet metal on a hinge: 1 open, 2 shut"""
    r = rng(8250+i)
    d = .30
    n = N(d)
    c = k1(creak(d, curve([(0, 90), (d*.6, 210), (d, 130)], n, log=True), r, [420, 830, 1500, 2300], [.05, .04, .03, .02], [.8, 1, .6, .4], np.hanning(n), .08))
    if i == 1:
        return short(hit(.6, (blow(r, TIN(r), .0008, .2), .003, .6), (c, .03, .35), (blow(r, TIN(r), .003, .2), .34, .3)), r, .6, .1)
    return short(hit(.7, (c, .003, .3), (blow(r, TIN(r), .0015, .4), .24, 1.), (blow(r, WOOD(r), .005, .3), .243, .7)), r, .7, .12)


def miss(i):
    """the tool slips: ugly, bright, and it rings"""
    r = rng(8260+i)
    n = N(.16)
    s = k1(creak(.16, curve([(0, 700), (.16, 260)], n, log=True), r, [1400, 2350, 3900, 5600], [.04, .03, .02, .015], [1, .9, .6, .4], np.hanning(n)**.5, .1))
    return short(hit(.8, (s, .003, .6), (blow(r, TIN(r), .0006, .5), .07, 1.), (blow(r, IRON(r, 1050), .0005, .5), .075, .7)), r, .8, .14)


# --- loops -----------------------------------------------------------------------------------------
def crumbs(n, r, rate, lo, hi):
    """many small bursts at random, round the end as well"""
    x = np.zeros(n)
    k = int(rate*n/SR)
    x[r.integers(0, n, k)] = r.pareto(1.4, k).clip(0, 12)*r.choice([-1, 1], k)
    return kr(bp(x, lo, hi, 1, True))


def weld():
    r = rng(8300)
    T = 4.
    n = N(T)
    t = np.arange(n)/SR
    y = .8*kr(bp(white(n, r), 900, 9000, 1, True))*np.exp(.5*wander(n, 30, r, True))
    y += .9*crumbs(n, r, 900, 1200, 10000)+.45*drive(np.sin(2*np.pi*100*t)+.6*np.sin(2*np.pi*200*t+.4), 3)
    return near(T, y)


def solder():
    r = rng(8310)
    T = 4.
    n = N(T)
    return near(T, .6*kr(bp(white(n, r), 3200, 12000, 1, True))*np.exp(.35*wander(n, 7, r, True))+.5*crumbs(n, r, 70, 2500, 11000))


def rubbing(seed, lo, hi, teeth, g):
    r = rng(seed)
    T = 3.
    n = N(T)
    strokes = np.abs(np.sin(np.pi*6*np.arange(n)/n))**.7
    y = kr(bp(white(n, r), lo, hi, 1, True))*(.25+strokes)*np.exp(.4*wander(n, teeth, r, True))
    return near(T, y+g*crumbs(n, r, 260, lo*1.5, hi)*strokes)


def clockwork():
    r = rng(8330)
    T = 4.
    n = N(T)
    y = np.zeros(n)
    for k in range(48):
        put(y, blow(r, rod(r, 2300+(k % 3)*330, 4, .04), .0004, .08), k*T/48+.003*r.random(), .5+.5*(k % 4 == 0), True)
    return near(T, k1(y)+.05*kr(bp(white(n, r), 700, 5000, 1, True)))


def static():
    r = rng(8340)
    T = 5.
    n = N(T)
    return near(T, kr(bp(white(n, r), 500, 6500, 1, True))*np.exp(.3*wander(n, 5, r, True))+.6*crumbs(n, r, 40, 900, 7000))


def station():
    """a waltz from far away: a small organ through a small speaker"""
    r = rng(8350)
    beat = .42
    T = 24*beat
    n = N(T)
    y = np.zeros(n)

    def note(at, midi, d, g):
        m = N(d)
        t = np.arange(m)/SR
        f = 440*2**((midi-69)/12)
        x = sum(a*np.sin(2*np.pi*f*k*t*(1+.0008*np.sin(2*np.pi*5.3*t))) for k, a in ((1, 1.), (2, .5), (3, .28), (4, .12)))
        put(y, x*np.minimum(1, t/.02)*np.exp(-t*1.1)*np.clip((d-t)/.06, 0, 1), at, g, True)
    chords = [(45, 60, 64), (45, 60, 64), (50, 62, 65), (50, 62, 65), (43, 62, 65), (43, 59, 65), (48, 60, 64), (45, 60, 64)]
    tune = [76, 74, 72, 76, 0, 72, 77, 76, 74, 77, 0, 74, 74, 72, 71, 74, 0, 71, 72, 74, 76, 72, 0, 69]
    for b, (low, a, c) in enumerate(chords):
        note(b*3*beat, low, beat*.9, .5)
        for q in (1, 2):
            note((b*3+q)*beat, a, beat*.5, .22)
            note((b*3+q)*beat, c, beat*.5, .22)
    for q, m in enumerate(tune):
        if m:
            note(q*beat, m, beat*(1.8 if q+1 < 24 and tune[q+1] == 0 else .95), .5)
    y = drive(k1(bp(y, 380, 2900, 2, True)), 1.6)
    return near(T, kr(y)+.07*kr(bp(white(n, r), 700, 5000, 1, True)))


def projector():
    r = rng(8360)
    T = 3.
    n = N(T)
    y = np.zeros(n)
    for k in range(72):
        put(y, blow(r, TIN(r), .0007, .05), k*T/72, .5+.3*(k % 2), True)
    t = np.arange(n)/SR
    return near(T, .7*k1(y)+.10*np.sin(2*np.pi*98*t)+.06*kr(bp(white(n, r), 300, 3800, 1, True)))


def hum():
    r = rng(8370)
    T = 4.
    n = N(T)
    t = np.arange(n)/SR
    return near(T, sum(a*np.sin(2*np.pi*50*k*t+k) for k, a in ((1, .7), (2, 1.), (3, .3), (4, .35), (6, .15)))+.12*kr(bp(white(n, r), 900, 6000, 1, True)))


def drill():
    r = rng(8380)
    T = 4.
    n = N(T)
    t = np.arange(n)/SR
    turns = 46
    x = train(n, np.arange(turns*4)/(turns*4)*T, r.uniform(.7, 1.2, turns*4), True)
    y = .7*k1(ring(x, *dense(board(r, 240, 5200, 14, .03, -.2, .05), r, 60), True))
    for f, g in ((734, .5), (1102, .35), (2204, .25), (3306, .15)):
        f = round(f*T)/T
        y += .3*g*np.sin(2*np.pi*f*t+.5*np.sin(2*np.pi*turns/T*t))
    return near(T, y+.35*kr(bp(white(n, r), 1200, 8500, 1, True))*np.clip(1+.5*np.cos(2*np.pi*turns/T*t), .1, 2))


THREE = (1, 2, 3)
TABLE = {
    **many('mend_pick', pick, THREE, -26), **many('mend_turn', turn, THREE, -28), **many('mend_seat', seat, THREE, -18),
    **many('mend_stone', stone, THREE, -21), **many('mend_gear', gear, THREE, -20), **many('mend_glass', glass, THREE, -21),
    **many('mend_plug', plug, THREE, -20), **many('mend_spring', spring, THREE, -20), **many('mend_ratchet', ratchet, THREE, -24),
    **many('mend_click', click, THREE, -15), **many('mend_squeak', squeak, THREE, -21), **many('mend_free', free, THREE, -16),
    **many('mend_oil', oil, THREE, -24), **many('mend_thread', thread, THREE, -24), **many('mend_gleam', gleam, THREE, -25),
    **many('mend_switch', switch, THREE, -20), **many('mend_key', key, THREE, -20), **many('mend_dial', dial, THREE, -25),
    **many('mend_wheel', wheel, THREE, -15), **many('mend_cord', cord, THREE, -16), **many('mend_miss', miss, THREE, -14),
    **many('mend_tick', lambda i: tick(i, 0), (1, 2), -20), **many('mend_tock', lambda i: tick(i, 1), (1, 2), -20),
    'mend_open': lambda: save('mend_open', lid(1), -20), 'mend_shut': lambda: save('mend_shut', lid(2), -18),
    'mend_drawer': lambda: save('mend_drawer', drawer(), -15), 'mend_tube': lambda: save('mend_tube', tube(), -19),
    'mend_engine': lambda: save('mend_engine', engine(), -14),
    'mend_weld': lambda: save('mend_weld', weld(), -18, True), 'mend_solder': lambda: save('mend_solder', solder(), -28, True),
    'mend_brush': lambda: save('mend_brush', rubbing(8320, 900, 8000, 26, .5), -22, True),
    'mend_rub': lambda: save('mend_rub', rubbing(8321, 300, 3200, 12, .1), -27, True),
    'mend_train': lambda: save('mend_train', clockwork(), -24, True), 'mend_static': lambda: save('mend_static', static(), -25, True),
    'mend_station': lambda: save('mend_station', station(), -23, True), 'mend_projector': lambda: save('mend_projector', projector(), -25, True),
    'mend_hum': lambda: save('mend_hum', hum(), -26, True), 'mend_drill': lambda: save('mend_drill', drill(), -18, True)
}
