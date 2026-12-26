"""Music. One motif of five notes (A F E D, then the fall to A) in a cold D minor, played by an old felt piano,
plucked and bowed strings, a few low voices and skin drums. Mostly it is silence with something standing in it."""
from dsp import *
from wolf import howl, growl, throat
from foley import board, blow, rod
from nature import pan, gusts

hz = lambda m: 440*2**((np.asarray(m, float)-69)/12)


class Mix:
    """dry sum and a send to one hall; a loop wraps round"""
    def __init__(s, T, loop, tail_=5.):
        s.T, s.loop = T, loop
        s.n = N(T)
        m = s.n if loop else s.n+N(tail_)
        s.d, s.w = np.zeros((m, 2)), np.zeros((m, 2))
    def add(s, x, t, g=1., p=0., send=.35):
        y = pan(x, p) if x.ndim == 1 else x
        put(s.d, y, t, g, s.loop)
        put(s.w, y, t, g*send, s.loop)
    def out(s, r, t60=3.6, bright=-2., T=5., tilt=0.):
        ir = np.stack([hall(r, T, t60, bright), hall(r, T, t60, bright)], 1)
        w = hp(s.w, 90, 1, s.loop)
        w = convw(w, ir) if s.loop else conv(w, ir)[:len(s.d)]
        y = s.d+w
        return shelf(y, 3500, tilt, wrap=s.loop) if tilt else y


# --- instruments. Every one gives peak 1 (struck) or rms .2 (held) ---------------------------------
def piano(m, r, v=.45, T=8., old=.6):
    """felt between hammer and string, three strings a little apart, nobody tuned it for years"""
    f0 = float(hz(m))
    n = N(T)
    B = 1.0e-4*2**((m-48)/13)
    k = np.arange(1, int(min(32, 7000/f0))+1)
    fr = k*f0*np.sqrt(1+B*k*k)
    hard = (330+1500*v)*(f0/220)**.3
    a = np.abs(np.sin(np.pi*k*.122))/k**.45/(1+(fr/hard)**2)**.9
    t = np.clip(9.5*(110/f0)**.5, 1.4, 13)/(1+.16*(k-1)**1.05)
    x = np.zeros(n)
    x[0] = 1
    y = np.zeros(n)
    d = r.normal(0, 1, 3)*4.5*old
    for c, g, q in ((d[0], .55, .45), (d[1], .5, .55), (d[2], .22, 1.5)):
        y += g*modes(x, fr*2**(c/1200), t*q*r.uniform(.8, 1.15, len(k)), a*r.uniform(.85, 1.1, len(k)))
    y = y*(1-np.exp(-np.arange(n)/(SR*.0028)))/np.abs(y).max()
    w = N(.09)
    put(y, k1(modes(np.r_[1., np.zeros(w)], [92, 171, 265, 430], [.09, .06, .05, .03], [1, .8, .5, .3])), 0, .085)
    put(y, k1(bp(white(w, r), 500, 2600, 1)*np.hanning(w)**2), 0, .018)
    return fade(y, 0, min(2., T*.35))


def gusli(m, r, v=.6, T=4., dark=0.):
    """plucked wire over spruce"""
    f0 = float(hz(m))
    n = N(T)
    k = np.arange(1, int(min(40, 9500/f0))+1)
    fr = k*f0*np.sqrt(1+3.5e-5*k*k)
    a = np.sin(np.pi*k*.17)/k**(.75+dark)/(1+(fr/(1300+2600*v))**2)
    t = np.clip(4.6*(147/f0)**.5, .8, 6)/(1+.10*(k-1))
    x = np.zeros(n)
    x[0] = 1
    y = modes(x, fr, t, a)+.45*modes(x, fr*2**(r.normal(0, 3)/1200), t*1.2, a)
    y = y/np.abs(y).max()
    y = peq(peq(y, 210, 3, 2), 460, 2, 2)
    w = N(.03)
    put(y, k1(hp(white(w, r), 1500, 1)*np.exp(-np.arange(w)/(SR*.003))), 0, .05)
    return fade(y/np.abs(y).max(), .0008, min(1., T*.3))


_B = {}


def wood_body(x, seed=7, lowest=94., k=1.):
    """a hollow box has a hundred resonances. Vibrato moves the partials across them, and that is what the ear calls a cello"""
    if (seed, lowest) not in _B:
        r = rng(seed)
        m = 84
        f = np.sort(np.r_[lowest, lowest*1.12, lowest*1.86, lowest*2.12, lowest*2.4, lowest*(58**r.random(m))])
        g = dB(np.interp(np.log(f), np.log([60, 95, 190, 300, 450, 700, 1000, 1600, 2400, 3200, 5000, 9000]),
            [-18, 1, 3, -3, 0, -6, -4, -2, 0, -7, -17, -34]))
        t6 = 2.2*r.uniform(13, 34, len(f))/f
        d = np.zeros(N(.35))
        d[0] = 1
        h = modes(d, f, t6, g/t6*r.uniform(.5, 1.2, len(f))*r.choice([-1, 1], len(f)))
        _B[seed, lowest] = h/np.sqrt((h**2).sum())
    y = conv(x, _B[seed, lowest])[:len(x)]
    return lp(hp(k*y+(1-k)*x, 45, 1), 7000, 1)


def cello(m, T, r, v=.11, force=.5, att=.35, rel=.5, vib=.25, beta=.13, slide=0., shape=None, players=1,
    bright=5600.):
    """bow on gut. Several players are several bows, none of them together"""
    n = N(T)
    y = np.zeros(n)
    m = np.asarray(m, float)
    for q in range(players):
        c = (np.interp(np.arange(n)/SR, np.linspace(0, T, len(m)), m) if m.ndim else np.full(n, float(m)))+r.normal(0,
            .04)+.035*wander(n, .8, r)
        vb = vib*.30*np.sin(2*np.pi*np.cumsum(5.3*np.exp(.10*wander(n, 1, r)))/SR
            +r.random()*6)*np.clip(np.arange(n)/SR/.7-.3, 0, 1)*np.exp(.2*wander(n, 1.2, r))
        c = c+vb-slide*np.exp(-np.arange(n)/(SR*.09))
        e = shape if shape is not None else curve([(0, 0), (att, 1), (max(att+.01, T-rel), .88), (T, 0)], n)
        x = bow(hz(c), v*e*np.exp(.09*wander(n, 2.2, r)), np.clip(force*(.72+.28*e)*np.exp(.08*wander(n, 1.5, r)),
            .05, .96), beta*np.exp(.06*wander(n, .7, r)), .994, bright)
        y += np.roll(x, N(r.uniform(0, .025))*(q > 0))*(e > 1e-3)
    y += .075*kr(bp(white(n, r), 900, 5200, 1))*y.std()*np.clip(1+.5*wander(n, 24, r), .1, 2.5)*e
    y = wood_body(y)*(e**.35)
    return fade(.2*kr(y), .01, .03)


def spic(m, r, v=.2, T=.26, players=2):
    return k1(cello(m, T, r, v, .62, .012, T*.62, 0, .11, players=players, bright=5200))


def choir(ms, T, r, vowels='uo', per=3, amp=None, men=True, rough=0., breath=.03, bright=0.):
    """people who hum behind a wall. A few throats sound like a horn, so there are many: every voice has its own size, clock and doubt,
    and some women sing the same an octave up"""
    n = N(T)
    y = np.zeros((n, 2))
    ms = np.atleast_1d(ms)
    per = max(6, per*3)
    for m in ms:
        for q in range(per):
            her = men and q % 3 == 2 and m < 58
            c = float(m)+12*her+r.normal(0, .13)+.09*wander(n, .7, r)+r.uniform(.12,
                .34)*np.sin(2*np.pi*np.cumsum(r.uniform(4.4, 5.9)*np.exp(.1*wander(n, .8, r)))/SR
                +r.random()*6)*np.clip(np.arange(n)/SR/1.1-.3, 0, 1)
            s = r.uniform(0, .30)
            e = (amp if amp is not None else curve([(0, 0), (s+.02, 0), (s+T*.28, .9), (T*.68, 1),
                (T-r.uniform(0, .35), 0), (T+.01, 0)], n))*(.6 if her else 1)
            sh = [(j/max(1, len(vowels)-1), w, r.uniform(.8, 1.25))
                for j, w in enumerate(vowels)] if len(vowels) > 1 else vowels
            x = voice(hz(c), e*np.exp(.14*wander(n, 2.4, r)), mouth(sh), r.uniform(.140, .155) if her or not men
                else r.uniform(.162, .185), r, rd=r.uniform(1.1, 1.7)-.4*bright, rough=rough,
                breath=breath*r.uniform(.8, 2.2), jit=.010, shim=.07)
            y += pan(kr(shelf(lp(x, 3600+1500*bright, 1), 1900, 4))*(.6 if her else 1), r.uniform(-.85, .85))[:n]
    return fade(.2*y/(np.sqrt((y**2).mean())+1e-9), .02, .05)


def drum(f, r, v=1., T=2.2, t60=.9, tone=1.):
    """a hide as wide as a table"""
    n = N(T)
    k = np.array([1, 1.594, 2.136, 2.296, 2.653, 2.918, 3.156, 3.501, 4.06, 4.6])
    w = r.uniform(.6, 1.1, 10)*np.array([1, .75, .5, .32, .3, .24, .2, .15, .1, .08])
    y = pings(n, np.zeros(10)+.0005, f*k*(1+.10*v), t60*np.array([1, .62, .48, .4, .33, .28, .24, .2, .16, .13])/6.9,
        w*(1+(k-1)*.25*v), -f*k*.10*v*8*np.exp(-0), r.random(10), .0012)
    y = k1(y)*tone
    b = N(.12)
    y[:b] += .34*v*k1(lp(white(b, r), 900+1800*v, 1)*np.exp(-np.arange(b)/(SR*.012)))
    y += .22*k1(lp(white(n, r), 210, 2)*expdec(n, t60*.7))
    return fade(k1(drive(k1(y), 1.4)), 0, .3)


def tick(r, f=900, v=1.):
    return blow(r, board(r, f, 5200, 9, .04, -.2, .07), .0008, .18)


def metal(T, r, lo=260, hi=4200, k=34, env=None, t60=4.):
    n = N(T)
    f = np.sort(lo*(hi/lo)**r.random(k))
    e = np.hanning(n) if env is None else env[:n] if len(env) >= n else np.pad(env, (0, n-len(env)))
    x = modes(white(n, r)*e, f, t60*(lo/f)**.3, (f/lo)**-.45*r.uniform(.3, 1, k))
    return .2*kr(x)*1.


def sub(f, T, r, env, g=2.6):
    n = N(T)
    ph = 2*np.pi*np.cumsum(arr(f, n))/SR
    return .2*kr(lp(drive(np.sin(ph)*env, g, .35), 260, 2))


def cold(T, r, wrap=True):
    n = N(T)
    g = gusts(n, r, .07, .4)
    return np.stack([shaped(n, r, [(60, -20), (200, -4), (480, 0), (1100, -10), (3200, -22), (9000, -40)])*np.roll(g,
        N(d)) for d in (0, 1.3)], 1)*.2


MOTIF = ((0, 57), (1.5, 65), (2.5, 64), (3, 62))
FALL = MOTIF+((5, 60), (6, 58), (8, 57))


def menu():
    r = rng(2000)
    b = 60/54
    T = 72*b
    M = Mix(T, True)
    d = 8*b
    for j, (lo, hi) in enumerate(((38, 45), (38, 45), (38, 46), (38, 43), (38, 45), (38, 46), (38, 45), (38, 45),
        (38, 38))):
        L = d+1.8
        M.add(cello(lo, L, r, .07, .42, 1.6, 1.7, .1, .15), j*d-.9, .30, -.45, .5)
        if hi != lo:
            M.add(cello(hi, L, r, .06, .38, 2.2, 2.0, .15, .15), j*d-.6, .17, .4, .5)
    P = lambda t, m, g, v=.42, p=0.: M.add(piano(m, r, v, 9.), t*b+r.normal(0, .015), g, p+(m-60)*.012, .42)
    for t, m in MOTIF:
        P(4+t, m, .62)
    P(4, 38, .5, .3)
    P(8, 45, .32, .3)
    for t, m in ((0, 57), (1.5, 67), (2.5, 65), (3, 64), (5, 62)):
        P(14+t, m, .58)
    P(14, 34, .46, .3)
    P(18, 41, .30, .3)
    P(24.5, 69, .26, .3)
    P(26, 74, .22, .3)
    for t, m in FALL:
        P(33+t, m, .62-.02*t)
    P(33, 31, .5, .3)
    P(36, 38, .3, .3)
    P(41, 33, .48, .3)
    for t, L, ms, vw in ((43, 8, (50, 45, 53), 'muu'), (50, 7.5, (46, 50, 53), 'uou'), (56, 7.5, (43, 50, 46), 'uou'),
        (62, 9, (45, 52), 'uum')):
        M.add(choir(ms, L*b, r, vw, 2), t*b, .26, 0, .8)
    for t, m, L in ((46, 50, 3.8), (50, 53, 3.6), (53.7, 52, 2.2), (55.8, 50, 5.5)):
        M.add(cello(m, L*b+.5, r, .10, .5, .5, .9, .8, .13, slide=.5), t*b, .22, .2, .6)
    for t, m in MOTIF:
        P(58+t*1.1, m+12, .30, .34)
    P(67, 38, .42, .28)
    P(67, 26+12, .1, .2)
    for s in (20.5, 27.5, 64):
        e = N(9*b)
        M.add(metal(9*b, r, 700, 5200, 26, np.hanning(e)**2), s*b, .035, r.uniform(-.6, .6), .9)
    h = lp(lp(speed(howl(2, True), .715), 900, 1), 1500, 2)
    M.add(k1(h), 49*b, .075, -.55, 2.2)
    M.d += cold(T, r)*.16
    return M.out(r, 4.2, -3)


def dread():
    r = rng(2010)
    T = 46.
    n = N(T)
    t = np.arange(n)/SR
    M = Mix(T, True)
    w = lambda f: round(f*T)/T
    s1 = .55+.45*np.sin(2*np.pi*w(.085)*t)
    s2 = np.clip(np.sin(2*np.pi*w(.045)*t+1.2), 0, 1)**1.5
    x = np.sin(2*np.pi*w(36.7)*t)*s1+.7*np.sin(2*np.pi*w(37.05)*t
        +1)+.9*np.sin(2*np.pi*w(38.9)*t)*s2+.35*np.sin(2*np.pi*w(55.)*t+2)*s1
    x = .2*kr(lp(np.tanh(1.6*x+.35)-np.tanh(.35), 300, 2, True))
    M.add(x, 0, .95, 0, .1)
    for s, m, L in ((1.5, (26, 26.3, 27), 9), (12.4, (27, 26.6, 26), 8), (22.5, (26, 27.2, 26.4), 10),
        (34.5, (32, 31.5, 26), 9.5)):
        n2 = N(L)
        e = np.hanning(n2)**.8*np.clip(1+.35*wander(n2, 7, r), .2, 2)
        M.add(cello(m, L, r, .055, .80, shape=e, vib=0, beta=.19, players=2, bright=4800), s, .46, r.uniform(-.5, .5),
            .5)
    for s, L in ((6, 8), (18, 7), (29, 9), (40, 7)):
        M.add(metal(L, r, 420, 2600, 30, np.hanning(N(L))**2.2, 5.), s, .055, r.uniform(-.8, .8), 1.)
    for s in (4.2, 15.9, 27.7, 38.8):
        M.add(drum(41, r, .35, 3., 1.5), s, .20, 0, .5)
    for s in (10.3, 31.8):
        M.add(k1(lp(growl(3.4, curve([(0, 31), (1.6, 37), (3.4, 28)], N(3.4)), r, .9, .05, .7, np.hanning(N(3.4)),
            .15, .4, 9, wetness=0), 380, 2)), s, .16, r.uniform(-.4, .4), .7)
    M.d += cold(T, r)*.10
    return M.out(r, 5., -4, 6.)


def chase(cache={}):
    """seven eighths, the foot never lands where it should. Two layers with the same first and last sample:
    the hunt itself, and what joins it when he is close enough to smell"""
    if cache:
        return cache['v']
    r = rng(3020)
    e = 60/148/2
    bar = 7*e
    T = 24*bar
    L, H = Mix(T, True), Mix(T, True)
    A = (38, 38, 39, 38, 38, 41, 39)
    B = (34, 34, 35, 34, 34, 38, 37)
    C = (32, 32, 33, 32, 32, 36, 35)
    D = (38, 44, 43, 38, 44, 45, 44)
    order = (A, A, A, A, B, B, A, A, C, C, A, A, A, A, D, D, B, B, C, C, D, D, D, D)
    acc = (1, .55, .6, .9, .55, .85, .6)
    bag = {}
    def sp(m, v, d):
        """five takes of every note, as a player has them in the hand"""
        q = bag.setdefault((m, v), [])
        if len(q) < 5:
            q.append(spic(m, r, v, d))
            return q[-1]
        return q[r.integers(5)]
    for k, pat in enumerate(order):
        t = k*bar
        up = .8+.2*min(1, (k % 12)/8)
        for j, m in enumerate(pat):
            L.add(sp(m, .2, .24), t+j*e+r.normal(0, .004), .42*acc[j]*up, -.3, .18)
            L.add(sp(m+12, .16, .2), t+j*e+r.normal(0, .006), .13*acc[j]*up, .35, .25)
            L.add(tick(r, 1500 if j in (0, 3, 5) else 2300), t+j*e+r.normal(0, .003), .05*acc[j], .6*(-1)**j, .2)
            for h in (0, 1):
                H.add(sp(m+24+(h if j in (2, 6) else 0), .15, .13), t+(j+.5*h)*e+r.normal(0, .004),
                    .20*(acc[j] if h == 0 else .42), .55*(-1)**(j+h), .3)
        L.add(drum(47, r, 1., 1.6, .7), t, .62, 0, .22)
        L.add(drum(62, r, .8, 1., .5), t+3*e, .42, -.3, .25)
        L.add(drum(70, r, .75, 1., .42), t+5*e, .36, .35, .25)
        for j in range(14):
            H.add(drum(104, r, .5, .4, .2), t+j*.5*e+r.normal(0, .003), .05+.07*(j in (0, 6, 10))+.03*(j == 13),
                .5*(-1)**j, .2)
        H.add(drum(39, r, 1., 1.9, .8), t, .46, 0, .3)
        if k % 4 == 3:
            [H.add(drum(80+6*j, r, .7, .6, .3), t+(3+j*.5)*e, .16+.04*j, -.6+.17*j, .25) for j in range(8)]
    for k, m, d in ((0, 26, 4), (8, 32, 2), (12, 26, 2), (16, 34, 2), (20, 26, 4)):
        L.add(cello(m, d*bar, r, .16, .7, .05, .4, 0, .16, players=2, bright=5400), k*bar, .34, 0, .3)
    for k, a, b in ((4, 62, 68), (12, 57, 69), (20, 62, 74)):
        d = 4*bar
        sh = curve([(0, 0), (d*.5, .45), (d*.97, 1), (d, 0)], N(d))
        for q in range(5):
            H.add(cello(np.linspace(a, b, 6)+q*.9*np.linspace(.4, 1, 6), d, r, .13, .55, shape=sh, vib=.6,
                bright=5200), k*bar, .13, -.7+.35*q, .6)
        H.add(metal(d, r, 500, 5200, 34, sh**2, 2.), k*bar, .07, 0, .6)
    for k in (0, 8, 16):
        H.add(choir((50, 51, 57), 4*bar+.6, r, 'oao', 1, bright=.4, rough=.14), k*bar-.3, .13, 0, .7)
    for k, i in ((2, 0), (10, 1), (18, 2)):
        d = 1.5
        a = curve([(0, 0), (.05, 1), (.6, .6), (d, 0)], N(d))
        x = throat(curve([(0, 118), (.2, 168), (d, 88)], N(d), log=True), a, r, L=.36, jaw=(.15, .4, .3, .15),
            top=2400)
        H.add(k1(lp(x, 1500, 1)), k*bar, .24, (-.3, .3, 0)[i], .7)
    cache['v'] = drive_st(L.out(r, 1.6, 0, 2.4), 1.2), drive_st(H.out(r, 1.8, 0, 2.6), 1.2)
    return cache['v']


def drive_st(y, g):
    m = np.abs(y).max()
    return np.stack([drive(np.concatenate([y[-2000:, c], y[:, c], y[:2000, c]])/m*1., g)[2000:-2000]
        for c in range(2)], 1)


def siege():
    """they walk round the house and the drum walks with them"""
    r = rng(2030)
    b = 60/76
    T = 60*b
    M = Mix(T, True)
    bar = 4*b
    for k in range(15):
        t = k*bar
        M.add(drum(43, r, .95, 2.8, 1.2), t, .72, 0, .5)
        M.add(drum(43, r, .6, 2.2, 1.), t+2.5*b, .40, 0, .5)
        if k % 2:
            M.add(drum(58, r, .7, 1.4, .6), t+3.5*b, .26, -.35, .4)
        if k % 5 == 3:
            # someone knocks, politely
            for j, g in ((0, .20), (.5, .16), (1., .22)):
                M.add(blow(r, board(r, 74, 1900, 16, .05, -.4, .3), .007, .8), t+(1.2+j)*b, g, .5, .7)
        for j in (1, 3):
            M.add(tick(r, 700), t+j*b+r.normal(0, .008), .05, .55*(-1)**k, .5)
    seq = ((0, 26), (4, 27), (6, 26), (8, 34), (10, 33), (12, 27))
    for k, m in seq:
        L = (4 if k in (0,) else 2 if k != 12 else 3)*bar
        M.add(cello(m, L+.8, r, .10, .66, .6, .9, 0, .17, players=2, bright=4800), k*bar-.2, .42, -.2, .4)
        M.add(cello(m+12, L+.8, r, .08, .5, .8, .9, .2, .15), k*bar-.2, .18, .35, .5)
    for k, ms in ((2, (38, 45)), (4, (39, 46)), (6, (38, 45)), (8, (34, 41, 46)), (10, (33, 40, 45)),
        (12, (39, 46, 51)), (13.5, (38, 45, 50))):
        M.add(choir(ms, 1.45*bar, r, 'ou', 3, bright=.3), k*bar+.5*b, .20, 0, .75)
        [M.add(cello(m+12, 1.45*bar, r, .10, .5, .8, .9, .5, .14, players=2), k*bar+.5*b, .13, -.4+.4*q, .7)
            for q, m in enumerate(ms)]
    for k in (5, 9, 13):
        n = N(1.8*bar)
        sh = np.linspace(0, 1, n)**2*np.minimum(1, (n-np.arange(n))/N(.15))
        M.add(metal(1.8*bar, r, 380, 4200, 30, sh, 2.5), (k-.8)*bar, .085, r.uniform(-.7, .7), .8)
        [M.add(cello((62, 63, 63.5, 68)[q]+np.linspace(-.6, 0, 4), 1.8*bar, r, .10, .5, shape=sh, vib=.5), (k-.8)*bar,
            .07, -.6+.4*q, .8) for q in range(4)]
    for t, m in MOTIF:
        M.add(cello(m-12, 2.6*b+.4, r, .12, .55, .12, .6, .7, .13, slide=.4, players=2), (8*4+2+t*1.5)*b, .26, .15,
            .6)
    return M.out(r, 3.4, -2)


def last_hunt():
    """the same motif, now it hunts"""
    r = rng(2040)
    e = 60/132/1.5
    bar = 6*e
    T = 32*bar
    M = Mix(T, True)
    roots = (38, 38, 34, 36, 38, 38, 31, 33)*4
    o = (0, 12, 7, 0, 12, 7)
    for k, m in enumerate(roots):
        t = k*bar
        full = k >= 8
        g = .8 if not full else 1.
        for j in range(6):
            M.add(spic(m+(o[j] if j % 3 else 0), r, .19, .30), t+j*e+r.normal(0, .005),
                .36*g*(1 if j % 3 == 0 else .5), -.35, .25)
            M.add(gusli(m+24+(0, 7, 12, 15 if m not in (34, 36, 31) else 16, 12, 7)[j], r, .5, 1.6, .2),
                t+j*e+r.normal(0, .006), .13*g, .5, .35)
        M.add(drum(46, r, 1., 1.8, .8), t, .62*g, 0, .3)
        M.add(drum(60, r, .8, 1.1, .5), t+3*e, .44*g, -.25, .3)
        if full:
            M.add(drum(74, r, .7, .8, .4), t+4*e, .22, .3, .3)
            M.add(drum(74, r, .8, .8, .4), t+5*e, .28, .35, .3)
        if k % 8 == 7:
            [M.add(drum(66+5*j, r, .8, .6, .35), t+(3+j*.5)*e, .18+.05*j, -.5+.2*j, .3) for j in range(6)]
        M.add(cello(m-12 if m > 36 else m, bar*1.04, r, .14, .62, .04, .2, 0, .16, players=2, bright=5200), t, .30, 0,
            .3)
    line = ((0, 57, 9), (9, 65, 6), (15, 64, 3), (18, 62, 12), (30, 60, 6), (36, 58, 9), (45, 57, 3))  # eighths
    for start, up, g, who in ((8*6, 0, .30, 'c'), (16*6, 0, .30, 'cv'), (24*6, 12, .28, 'cv')):
        for t, m, L in line:
            for q in range(2):
                M.add(cello(m+up-(12 if q else 0), L*e+.35, r, .14, .56, .07, .3, .9, .12, slide=.5, players=2),
                    (start+t)*e, g*(1 if q == 0 else .8), .25-.5*q, .5)
            if 'v' in who:
                M.add(choir((m-12, m-7 if m not in (64, 58) else m-12), L*e+.3, r, 'oa', 2, bright=.6), (start+t)*e,
                    .24, 0, .7)
    M.add(howl_far(r, .92), 7.2*bar, .10, .5, 1.6)
    M.add(howl_far(r, .8), 23.5*bar, .10, -.5, 1.6)
    return drive_st(M.out(r, 2.2, 0, 3.2), 1.15)


def howl_far(r, k):
    return k1(lp(lp(speed(howl(1, True), k*293.7/480), 1300, 1), 2400, 2))


# --- short ones ------------------------------------------------------------------------------------
def dusk():
    r = rng(2050)
    M = Mix(7.5, False)
    n = N(5.2)
    sh = curve([(0, 0), (2.6, 1), (3.4, .8), (5.2, 0)], n)
    [M.add(cello(np.array(c, float), 5.2, r, .12, .6, shape=sh, vib=.2, beta=.15, players=2, bright=5200), 0, g, p,
        .6) for c, g, p in (((38, 38, 38, 37.7), .5, -.3), ((45, 45, 44.4, 44), .36, .3),
        ((50, 51, 51, 51), .20, 0))]
    M.add(metal(5.4, r, 320, 3800, 34, sh**2, 3.), .2, .10, 0, .8)
    M.add(drum(40, r, .8, 3.4, 1.6), 2.6, .60, 0, .6)
    M.add(piano(26+12, r, .5, 7.), 2.6, .55, 0, .5)
    M.add(piano(56, r, .35, 6.), 3.7, .32, .2, .6)
    return fade(M.out(r, 4.4, -3)[:N(9.5)], .05, 2.5)


def dawn():
    r = rng(2060)
    M = Mix(8., False)
    [M.add(cello(m, 6.4, r, .08, .42, 1.8, 2.4, .3, .15), .1, g, p, .6)
        for m, g, p in ((38, .34, -.4), (45, .26, .35), (54, .14, .1))]
    for t, m, g in ((.15, 50, .5), (.75, 57, .45), (1.35, 62, .45), (1.95, 66, .5), (2.95, 69, .36)):
        M.add(gusli(m, r, .45, 4.5, .15), t, g*.8, (m-60)*.03, .5)
    for t, m, g in ((1.95, 66, .34), (3.6, 64, .30), (4.4, 62, .36), (4.4, 38, .36)):
        M.add(piano(m, r, .36, 7.), t, g, 0, .5)
    return fade(M.out(r, 3.8, -1)[:N(10.)], .03, 2.6)


def visit():
    r = rng(2070)
    M = Mix(5.5, False)
    for t, g in ((0, .9), (.52, .75), (1.04, 1.)):
        M.add(drum(50, r, .95, 1.8, .7), .02+t, .62*g, 0, .4)
        M.add(blow(r, board(r, 78, 2100, 16, .05, -.4, .3), .005, .9), .02+t, .34*g, .15, .5)
    [M.add(cello(m, 3.2, r, .13, .72, .03, 1.8, 0, .17, players=2, bright=5200), 1.06, g, p, .5)
        for m, g, p in ((26, .44, 0), (38, .30, -.3), (39, .22, .3))]
    [M.add(blow(r, rod(r, f, 7, .5), .0008, 1.), t, .05, .4, .6) for t, f in ((1.62, 410), (1.74, 520), (1.98, 390))]
    M.add(piano(39, r, .6, 5.), 1.06, .42, -.1, .4)
    return fade(M.out(r, 2.6, -2, 3.5)[:N(6.6)], .002, 2.)


def bite():
    r = rng(2080)
    M = Mix(4.5, False)
    M.add(drum(44, r, 1., 2.6, 1.1), .01, .95, 0, .4)
    M.add(blow(r, board(r, 60, 900, 10, .08, -.4, .3), .004, .8), .01, .5, 0, .3)
    n = N(2.8)
    sh = curve([(0, 0), (.02, 1), (.35, .8), (1.4, .35), (2.8, 0)], n)
    for q in range(8):
        M.add(cello(np.array([62+q*1.02, 63+q*1.05, 60+q*.9, 57+q*.7]), 2.8, r, .19, .75, shape=sh, vib=1.2, beta=.09,
            bright=6500), .01+.006*q, .13, -.8+.23*q, .5)
    M.add(metal(3., r, 480, 6200, 40, np.r_[np.linspace(1, 0, N(.5))**2, np.zeros(N(2.5))], 2.6), .01, .30, 0, .5)
    a = curve([(0, .4), (.08, 1), (.5, .5), (1.2, 0)], N(1.2))
    M.add(k1(lp(growl(1.2, curve([(0, 58), (.3, 72), (1.2, 40)], N(1.2)), r, .85, .3, .4, a), 1500, 1)), .05, .34, 0,
        .5)
    M.add(cello(26, 3.6, r, .14, .8, .02, 2.4, 0, .18, players=2, bright=4600), .02, .40, 0, .4)
    return fade(M.out(r, 2.8, 0, 3.5)[:N(5.6)], .001, 2.)


# --- endings ---------------------------------------------------------------------------------------
def good():
    """the debt is paid: the motif finds its major third"""
    r = rng(2100)
    b = 60/60
    M = Mix(27., False)
    ch = ((0, (38, 45, 50)), (6, (34, 41, 50)), (12, (31, 43, 50)), (17, (33, 45, 49)), (21, (38, 45, 54)))
    for j, (t, ms) in enumerate(ch):
        L = (ch[j+1][0] if j < 4 else 28.5)-t+1.2
        [M.add(cello(m, L, r, .09, .45, .9, 1.4, .4, .14, players=1), t*b, g, p, .6)
            for m, g, p in zip(ms, (.32, .24, .18), (-.4, .35, 0))]
        M.add(piano(ms[0], r, .42, 8.), t*b+.02, .42, -.15, .4)
    for t, m, g in ((1, 57, .5), (2.5, 65, .55), (3.5, 64, .5), (4, 62, .55), (7, 57, .5), (8.5, 67, .56),
        (9.5, 65, .5), (10, 64, .5), (11, 62, .5), (13, 62, .5), (14, 65, .55), (15, 64, .5), (15.5, 62, .5),
        (17, 64, .55), (19, 61, .48), (21, 62, .55), (22.2, 66, .5), (23.4, 69, .42), (24.8, 74, .34)):
        M.add(piano(m, r, .46, 8.), t*b+r.normal(0, .012), g*.95, (m-60)*.012, .45)
    for j in range(12):
        M.add(gusli((50, 57, 62, 66, 69, 66, 62, 57, 50, 57, 62, 66)[j], r, .4, 3., .2), 21*b+.5*j*b, .12*(1-j/14),
            .5*(-1)**j, .5)
    M.add(choir((50, 54, 57), 7.5, r, 'uou', 2), 20.6*b, .22, 0, .8)
    return fade(M.out(r, 3.8, -1)[:N(31.)], .02, 3.5)


def wolf_end():
    """the wolf is dead. nobody cheers, and far away something answers"""
    r = rng(2110)
    b = 60/66
    M = Mix(27., False)
    for t in (0, 3, 6, 9, 12, 15):
        M.add(drum(44, r, 1., 3., 1.3), t*b, .66, 0, .5)
        M.add(drum(56, r, .7, 1.6, .7), (t+2)*b, .30, -.2, .5)
    for t, ms, L in ((0, (38, 45, 50), 6.2), (6, (34, 41, 46), 3.2), (9, (36, 43, 48), 3.2), (12, (38, 45, 50), 9)):
        M.add(choir(ms, L*b+.4, r, 'oa' if t < 12 else 'aou', 3, bright=.5), t*b, .36, 0, .7)
        [M.add(cello(m-12*(q == 0), L*b+.5, r, .13, .6, .10, .9, .2, .15, players=2), t*b, (.34, .22, .18)[q],
            (-.3, .3, 0)[q], .5) for q, m in enumerate(ms)]
    for t, m, L in ((0, 57, 1.6), (1.5, 65, 1.6), (3, 64, .8), (3.7, 62, 2.4), (6, 60, 1.5), (7.5, 58, 1.6),
        (9, 60, 1.5), (10.5, 64, 1.6), (12, 62, 4.5)):
        M.add(cello(m, L*b+.4, r, .15, .55, .08, .4, .9, .12, slide=.6, players=3), t*b, .34, .1, .6)
    M.add(howl_far(r, .86), 17.2*b, .20, -.6, 1.8)
    M.add(piano(38, r, .4, 9.), 17*b, .46, 0, .5)
    M.add(piano(57, r, .32, 7.), 19*b, .28, .1, .5)
    M.add(piano(65, r, .32, 8.), 20.6*b, .26, .1, .5)
    return fade(M.out(r, 4., -1)[:N(31.)], .004, 4.)


def truck():
    """the road: a wheel that turns, trees that stay behind"""
    r = rng(2120)
    e = 60/96/2
    M = Mix(26., False)
    roots = (38, 38, 34, 36, 31, 33, 38, 38)
    pat = (0, 7, 12, 15, 12, 7, 14, 12)
    for k, m in enumerate(roots):
        t = k*8*e*1.15
        fall = 1 if k < 6 else .75-.25*(k-6)
        for j in range(8):
            q = pat[j]+(1 if (pat[j] == 15 and m in (34, 36, 31, 33)) or (k == 7 and pat[j] == 15) else 0)
            M.add(gusli(m+12+q, r, .55, 2.4, .1), t+j*e*1.15+r.normal(0, .006), .40*fall*(1 if j % 4 == 0 else .7),
                .35*(-1)**j, .35)
        M.add(cello(m, 8*e*1.15+.6, r, .10, .5, .3, .7, .2, .15, players=2), t, .30*fall, -.2, .45)
        M.add(drum(52, r, .5, 1.4, .6), t, .30*fall, 0, .4)
        M.add(drum(66, r, .35, .9, .4), t+5*e*1.15, .16*fall, .2, .4)
    u = 8*e*1.15
    for t, m, L in ((2, 57, 1.5), (3.5, 65, 1), (4.5, 64, .5), (5, 62, 3), (10, 57, 1.5), (11.5, 67, 1),
        (12.5, 65, .5), (13, 64, 1.5), (14.5, 62, 1.5), (18, 62, 1.5), (19.5, 65, 1.), (20.5, 64, 1.5), (22, 61, 2),
        (24, 62, 4), (28, 66, 4)):
        M.add(cello(m, L*u/4+.5, r, .11, .5, .15, .5, .9, .13, slide=.4), t*u/4, .30*(1 if t < 24 else .7), .15, .6)
    return fade(M.out(r, 3., -1)[:N(29.)], .003, 5.)


def bad():
    """the motif forgets how it ends"""
    r = rng(2130)
    M = Mix(23., False)
    [M.add(cello(np.array(c, float), 20., r, .09, .72, 2., 6., 0, .18, players=2, bright=4600), .0, g, p, .5)
        for c, g, p in (((26, 26, 25.7, 25), .44, 0), ((38, 38, 37.6, 37), .26, -.3), ((33, 32.8, 32, 31), .22, .3))]
    for t, m, g in ((.8, 57, .55), (3.0, 65, .55), (4.8, 64, .5), (5.8, 62, .5), (9.4, 57, .46), (12.2, 65, .42),
        (15.2, 63, .40)):
        M.add(piano(m, r, .40, 9., 2.2), t, g, 0, .55)
    M.add(piano(26+12, r, .45, 9.), .8, .5, 0, .4)
    M.add(piano(37, r, .45, 9., 2.), 9.4, .5, 0, .4)
    M.add(choir((37, 38, 44), 8.5, r, 'muo', 2, rough=.15), 8., .24, 0, .9)
    # and stops
    for t, g in ((1.5, 1), (2.6, 1), (3.8, 1), (5.1, .95), (6.6, .9), (8.4, .85), (10.6, .8), (13.4, .7), (17.0, .6)):
        M.add(drum(42, r, .4, 1.4, .5, 1), t, .42*g, 0, .25)
        M.add(drum(54, r, .3, .9, .3), t+.27, .24*g, 0, .25)
    n = N(9.)
    M.add(metal(9., r, 400, 3000, 30, np.hanning(n)**2, 4.), 12., .10, 0, .9)
    return fade(M.out(r, 5., -4, 6.)[:N(26.)], .1, 5.)


# --- rare pieces between long silences -------------------------------------------------------------
def day(i):
    r = rng(2200+i)
    b = 60/58
    M = Mix(29., False)
    if i == 1:
        for t, m, g in ((0, 38, .4), (0, 57, .5), (1.5, 65, .5), (2.5, 64, .46), (3, 62, .5), (6, 41, .36),
            (6.5, 57, .42), (8, 60, .46), (9, 65, .46), (11, 64, .42), (13, 34, .4), (13.5, 58, .42), (15, 65, .46),
            (16, 64, .4), (17, 60, .42), (19.5, 33, .4), (20, 57, .44), (22, 62, .36), (24, 69, .24)):
            M.add(piano(m, r, .38, 9.), .1+t*b+r.normal(0, .015), g, (m-55)*.012, .5)
        [M.add(cello(m, L*b, r, .07, .4, 2.2, 2.6, .3, .15), t*b, .16, p, .6)
            for t, L, m, p in ((5, 9, 41, -.3), (12.5, 8, 46, .3), (19, 8.5, 45, 0))]
    else:
        for t, m in ((0, 50), (.5, 57), (1, 62), (2.5, 65), (3, 64), (5, 57), (7, 46), (7.5, 53), (8, 62), (9.5, 65),
            (10, 60), (12, 58), (14, 43), (14.5, 50), (15, 58), (16.5, 62), (17, 60), (19, 57), (21, 45), (21.5, 52),
            (22, 57), (24, 62)):
            M.add(gusli(m, r, .42, 5., .15), .1+t*b+r.normal(0, .012), .46, (m-56)*.02, .5)
        [M.add(cello(m, L*b, r, .08, .42, 1.5, 2., .6, .14, slide=.3), t*b, .17, .2, .6)
            for t, L, m in ((8, 6.5, 53), (14.2, 5.5, 55), (19.2, 3.2, 52), (22, 5.5, 50))]
    return fade(M.out(r, 4.2, -2)[:N(33.)], .02, 5.)


def dark(i):
    r = rng(2210+i)
    M = Mix(32., False)
    if i == 1:
        for t, m, g in ((1.5, 38, .5), (2.6, 57, .26), (10.5, 39, .46), (12.2, 56, .22), (20.5, 38, .46),
            (22.4, 65, .16), (23.9, 64, .14)):
            M.add(piano(m, r, .34, 10., 1.6), t, g, 0, .7)
        [M.add(metal(L, r, 520, 3400, 28, np.hanning(N(L))**2, 5.), t, .10, p, .9)
            for t, L, p in ((0, 9, -.6), (8, 10, .6), (18, 11, 0))]
        [M.add(cello(np.array([a, b, a]), 10., r, .06, .6, shape=np.hanning(N(10.)), vib=0, beta=.18, players=2,
            bright=4800), t, .34, 0, .5) for t, a, b in ((1, 26, 26.4), (11, 27, 26.6), (20, 26, 25.6))]
    else:
        for t, L, ms in ((.5, 8.5, (38, 45, 50)), (10, 8, (39, 45, 51)), (19.5, 9.5, (38, 44, 50))):
            [M.add(cello(m, L, r, .065, .42, shape=np.hanning(N(L))**.8, vib=.45, beta=.12, players=2), t+.4*q,
                (.30, .20, .13)[q], (-.4, .35, 0)[q], .8) for q, m in enumerate(ms)]
        [M.add(gusli(m, r, .3, 6., .3), t+r.normal(0, .02), .20, p, .9)
            for t, m, p in ((3.1, 57, -.3), (4.3, 65, -.2), (5.2, 64, -.2), (13.4, 56, .3), (14.9, 63, .3),
            (23.2, 57, 0), (24.8, 62, 0))]
        [M.add(tick(r, f), t, .05, p, 1.4) for t, f, p in ((7.2, 620, .7), (7.62, 640, .7), (17.9, 600, -.6),
            (27.1, 580, .4), (27.5, 610, .4), (27.93, 590, .4))]
        [M.add(cello(np.array([a, b]), 6., r, .05, .3, shape=np.hanning(N(6.))**1.2, vib=.2, beta=.07, bright=6000),
            t, .07, p, 1.) for t, a, b, p in ((7, 81, 80.3, -.5), (17, 82, 81, .5), (25, 81, 79.6, 0))]
    return fade(M.out(r, 5., -4, 6.)[:N(36.)], .3, 6.)


TABLE = {
    'menu': lambda: save('menu', menu(), -24, True),
    'dread': lambda: save('dread', dread(), -26, True),
    'chase': lambda: save('chase', chase()[0], -17.5, True),
    'chase_near': lambda: save('chase_near', chase()[1], -18.5, True),
    'siege': lambda: save('siege', siege(), -20, True),
    'last_hunt': lambda: save('last_hunt', last_hunt(), -17.5, True),
    'stinger_dusk': lambda: save('stinger_dusk', dusk(), -16.5),
    'stinger_dawn': lambda: save('stinger_dawn', dawn(), -18),
    'stinger_visit': lambda: save('stinger_visit', visit(), -15.5),
    'stinger_bite': lambda: save('stinger_bite', bite(), -12.5),
    'ending_good': lambda: save('ending_good', good(), -19, by='I'),
    'ending_wolf': lambda: save('ending_wolf', wolf_end(), -18, by='I'),
    'ending_truck': lambda: save('ending_truck', truck(), -18.5, by='I'),
    'ending_bad': lambda: save('ending_bad', bad(), -20, by='I'),
    **many('music_day', day, (1, 2), -24, by='I'),
    **many('music_night', dark, (1, 2), -27, by='I')
}
