"""Traps, the safe, the bell, tins on a wire, a whistle, the saw that jams, the wolf that waits, what the radio has to say."""
from dsp import *
from wolf import growl, throat, puff, leaves, thud, body
from machines import creak, train, wire, small, motor, running
from foley import board, rod, dense, blow, crack, done, squeal, STEEL, LATCH, coin
from human import cloth, MAN


def far(x, taps, r, low=170):
    """a slope far away answers. Never a copy of the sound, always a smear of it: (seconds, gain, Hz that are left)"""
    y = np.concatenate([x, zeros(max(t for t, _, _ in taps))])
    for t, g, f in taps:
        put(y, conv(hp(lp(x, f, 1), low, 1), forest(r, 1., .8)), t, 1.7*g)
    return y


# --- the trap --------------------------------------------------------------------------------------
def bars(r, flat=46, edge=277, t=.30, m=16):
    """a flat iron hoop held at both ends: it bends easily one way (many low modes, squared numbers) and hardly the other"""
    k = np.arange(3, m)
    f = np.r_[flat*r.uniform(.95, 1.05)*k**2, edge*r.uniform(.95, 1.05)*np.arange(1, 6)**2]
    f = f*r.uniform(.985, 1.015, len(f))
    return f, np.minimum(t*(600/f)**.38, t), (f/500)**-.10*r.uniform(.45, 1.2, len(f))


def links(T, at, g, r, lo=2600, hi=6200, t60=.045):
    """chain: steel loops that knock. Every knock is another pair of loops and has a few partials of its own"""
    at, g = np.asarray(at, float), np.asarray(g, float)
    m = len(at)
    f0 = lo*(hi/lo)**r.random(m)
    y = np.zeros(N(T))
    for q, a, d in ((1, 1., 1.), (1.47, .8, .8), (2.09, .7, .6), (2.9, .4, .45)):
        f = f0*q*r.uniform(.96, 1.04, m)
        ok = f < 16000
        y += pings(len(y), at[ok], f[ok], (t60*d/6.9*r.uniform(.5, 1.5, m))[ok], (a*g*r.uniform(.6, 1.2, m))[ok],
            ph=r.random(ok.sum())*6.28)
    x = train(len(y), at, g, False)
    e = conv(x, np.exp(-np.arange(N(.012))/(SR*.0016)))[:len(y)]
    return y+.7*bp(white(len(y), r), 1800, 9000, 1)*e


def trap_snap(i):
    """two iron jaws thrown together by leaf springs. They meet, part by a millimetre, meet again, and the whole thing jumps off the ground.
    All of it is over in a tenth of a second: what stays is a little ringing iron and the chain"""
    r = rng(5000+i)
    y = zeros(2.2)
    s = .020
    gap = (.0024, .0033, .0019)[i-1]
    q = (1, .93, 1.08)[i-1]
    # the plate gives way, the springs swing
    put(y, blow(r, LATCH(r), .0004, .1), s-.018, .07)
    m = N(.014)
    put(y, k1(bp(white(m, r), 700, 5200, 1)*np.linspace(0, 1, m)**2.5), s-.014, .10)
    a, b = bars(r, 43*q, 262*q, .105), bars(r, 47*q, 288*q, .12)
    n = N(.05)
    hot = hp(white(n, r), 1100, 1)*np.exp(-np.arange(n)/(SR*.0021))+.35*bp(white(n, r), 350, 2600,
        1)*np.exp(-np.arange(n)/(SR*.0062))
    put(y, k1(hot), s, 1.35)
    for t, g, w in ((0, 1., .00020), (gap, .70, .00026), (gap*3.1, .34, .0004), (gap*7.7, .13, .0005)):
        put(y, blow(r, a, w, .6, .9, 170, 1.4), s+t, g)
        put(y, blow(r, b, w*1.3, .6, .9, 170, 1.), s+t+.0004, g*.8)
    # the iron that is free goes on singing
    sing = (np.array([1180, 1915, 2760, 4130])*q*r.uniform(.97, 1.03, 4), np.array([.42, .34, .25, .16]),
        np.array([1, .9, .6, .35]))
    put(y, blow(r, sing, .0003, .9, .1, 0, 0), s+.001, .13)
    leaf = (np.array([171, 402, 676, 1130, 1890])*r.uniform(.94, 1.06, 5), np.array([.10, .09, .07, .05, .04]),
        np.array([1, .9, .7, .5, .3]))
    put(y, blow(r, leaf, .0012, .5, .5, 60), s+.0012, .36)
    put(y, thud(r, r.uniform(74, 88), .06), s+.0006, .95)
    n = N(.10)
    put(y, k1(lp(white(n, r), 1300, 1)*np.exp(-np.arange(n)/(SR*.011))), s, .5)
    # it falls back
    k = 24
    at = s+.045+r.gamma(1.5, .075, k)
    put(y, k1(links(1.6, at, np.exp(-(at-s)*5)*r.uniform(.2, 1, k), r)), 0, .13)
    back = s+(.13, .16, .11)[i-1]
    put(y, blow(r, a, .0008, .4, .4, 90), back, .06)
    put(y, thud(r, 96, .06), back, .09)
    put(y, leaves(.6, r, 520, 900, 7000, np.exp(-np.arange(N(.6))/SR*8)), s+.01, .13)
    y = drive(shelf(hp(y, 45, 1), 2100, 4.5)*1.4, 3.0, .06)
    return fade(far(wet(y, forest(r, .1, 1.5), .10), [(.39, .05, 1500), (.88, .028, 900)], r)[:N(1.6)], .0008, .7)


def trap_set(i):
    """a boot on the springs, the jaws are pulled down against them, the catch takes hold"""
    r = rng(5010+i)
    T = (2.5, 2.1)[i-1]
    y = zeros(T+1.2)
    J = bars(r, 45, 270, .16)
    d = T-1.0
    m = N(d)
    push = np.clip(curve([(0, .2), (d*.2, .8), (d*.42, .45), (d*.7, 1.), (d, .85)], m)*np.exp(.35*wander(m, 5, r)), 0,
        2)
    put(y, k1(links(.7, .02+r.gamma(1.4, .10, 16), r.uniform(.2, 1, 16), r)), .02, .16)
    put(y, thud(r, 105, .07), .03, .30)
    put(y, blow(r, J, .0016, .4, .3, 90), .04, .26)
    f = curve([(0, 34), (d*.25, 70), (d*.45, 44), (d*.75, 120), (d, 210)], m, log=True)*np.exp(.16*wander(m, 6, r))
    put(y, k1(creak(d, f, r, np.array([212, 388, 640, 1015, 1530, 2240, 3300]), [.10, .09, .07, .05, .04, .03, .02],
        [.8, 1, 1, .8, .6, .4, .25], push, .13)), .22, .46)
    f2 = curve([(0, 150), (d*.3, 260), (d*.6, 190), (d, 410)], m, log=True)*np.exp(.08*wander(m, 9, r))
    put(y, squeal(d, r, f2, push**2*np.clip(wander(m, 3, r)*.8+.3, 0, 1.5), .3), .22, .13)
    put(y, k1(lp(white(m, r), 380, 1)*push), .22, .05)
    put(y, cloth(.5, r), .1, .07)
    t = .22+d+.05
    C = board(r, 1250, 8800, 12, .012, -.05, .09)
    for q, g in ((0, .42), (.055+.02*i, .25), (.21, 1.)):
        put(y, blow(r, C, .0004, .2, .2, 70), t+q, g)
        put(y, blow(r, J, .0010, .4, .3, 90), t+q+.0008, g*.42)
    put(y, blow(r, (np.array([171, 402, 676]), np.array([.12, .10, .07]), np.array([1, .8, .5])), .004, .5, .3, 40),
        t+.215, .34)
    put(y, leaves(.4, r, 150, 900, 5500, np.hanning(N(.4))), t+.28, .10)
    return done(y, r, t+.85, forest(r, .0, .7), .07, .002, .25)


def trap_rattle(i):
    """somebody pulls. The chain runs out, stops with a jerk, falls back"""
    # it is played together with the snap: first only the links settle
    r = rng(5020+i)
    T = 3.1
    y = zeros(T+1.)
    J = bars(r, 45, 270, .14)
    at, g = [.004, .05, .11, .20], [.16, .10, .12, .07]
    t = .36
    while t < T-.40:
        d = r.uniform(.12, .22)
        k = r.integers(9, 17)
        q = np.sort(r.random(k)**1.3)*d
        at += list(t+q)
        g += list(r.uniform(.25, .8, k)*np.linspace(.6, 1, k))
        jerk = r.uniform(.6, 1.)
        u = t+d
        put(y, blow(r, J, .0008, .5, .5, 110), u, .52*jerk)
        put(y, blow(r, LATCH(r), .0006, .2), u+.002, .30*jerk)
        put(y, thud(r, 118, .05), u, .34*jerk)
        at += list(u+.03+r.gamma(1.3, .05, 9))
        g += list(r.uniform(.15, .6, 9)*jerk)
        put(y, blow(r, J, .0014, .4, .4, 90), u+r.uniform(.06, .13), .2*jerk)
        put(y, leaves(.35, r, 320, 800, 5600, np.hanning(N(.35))), t, .22)
        put(y, cloth(.26, r), t, .08)
        t = u+r.uniform(.14, .42)
    y += k1(links(T+1., np.array(at), np.array(g), r))*.62
    return done(drive(y*.8, 1.3), r, T+.35, forest(r, .05, 1.), .09, .002, .4)


# --- tins on the wire ------------------------------------------------------------------------------
def swingtins(r, T, pushes, K=8, sr=4000, gap=.013, e=.52):
    """a row of hanging tins: every one a pendulum, the wire drags them along, neighbours knock. Gives (time, tin, speed) of all knocks"""
    n = int(T*sr)
    dt = 1/sr
    t = np.arange(n)*dt
    w = np.zeros((n, K))
    for t0, a, frm in pushes:
        for j in range(K):
            q = t-t0-abs(j-frm)*.022
            w[:, j] += np.where(q > 0, a*np.exp(-q*2.3)*np.sin(2*np.pi*(3.1+.12*j)*q)*np.exp(-abs(j-frm)*.10), 0)
    om = (2*np.pi*r.uniform(1.35, 1.75, K))**2
    x, v = r.normal(0, .001, K), np.zeros(K)
    rest = gap*r.uniform(.6, 1.5, K-1)
    hits = []
    wa = np.gradient(w, dt, axis=0)
    shake = []
    for s in range(n):
        v += dt*(-om*(x-w[s])-.45*v-1.5*(v-wa[s]))
        x += dt*v
        near = x[1:]-x[:-1]+rest
        for j in np.where(near < 0)[0]:
            u = v[j]-v[j+1]
            if u > 0:
                v[j], v[j+1] = v[j]-(1+e)/2*u, v[j+1]+(1+e)/2*u
                hits.append((s*dt, j, u))
                hits.append((s*dt, j+1, u))
            x[j] += near[j]/2
            x[j+1] -= near[j]/2
        if s % 40 == 0:
            shake.append(np.abs(v-wa[s]))
    return hits, np.array(shake)


def tins(i):
    """empty tins with a few pebbles in them. Something went along the wire"""
    r = rng(5100+i)
    T = (3.4, 2.6, 4.2)[i-1]
    K = 8
    rc = rng(5190)
    push = {1: [(.03, .085, 0), (.34, .05, 2)], 2: [(.03, .10, 5)],
        3: [(.03, .045, 1), (.62, .10, 3), (1.25, .05, 6)]}[i]
    hits, shake = swingtins(r, T, push, K)
    y = zeros(T+1.)
    n = len(y)
    for j in range(K):
        s = rc.uniform(.80, 1.32)
        plate = 470*s*np.array([1, 2.08, 3.41, 3.89, 5.0, 5.95, 6.83, 8.28])*rc.uniform(.96, 1.04, 8)
        shell = np.sort(rc.uniform(900, 9200, 14))
        f = np.r_[plate, shell]
        t6 = np.r_[.13*(470/plate)**.35, .10*(1500/shell)**.4]*rc.uniform(.6, 1.2, 22)
        a = np.r_[np.array([.9, 1, .9, .7, .7, .5, .4, .3])*rc.uniform(.6, 1.2, 8),
            rc.uniform(.25, .8, 14)*(shell/1500)**-.3]
        # pebbles inside jump when the tin does
        h = [(q, u) for q, k, u in hits if k == j]
        at = np.array([q for q, _ in h])
        u = np.array([v for _, v in h])
        lvl = np.interp(np.arange(n)/SR, np.arange(len(shake))*.01, shake[:, j], right=0)
        k = r.poisson(120*T)
        b = r.random(k)*T
        pe = np.interp(b, np.arange(n)/SR, lvl)*(r.random(k) < np.interp(b, np.arange(n)/SR, lvl)*1.6)
        x = train(n, at, u**1.15*r.uniform(.6, 1.2, len(u)), False) if len(at) else np.zeros(n)
        x = lp(x, 7000, 1)+.55*train(n, b, pe*r.pareto(2.2, k).clip(0, 4)*.24, False)
        z = modes(x, f, t6, a)
        air_ = svf(z, 760*s, 3, 'bp')
        y += (z+.55*air_+4.5*bp(white(n, r), 1500, 9000, 1)*conv(x, np.exp(-np.arange(N(.008))/(SR*.0011)))[:n])*(.6
            +.4*np.exp(-abs(j-3.5)*.25))
    y = k1(y)
    w = sum(wire(r, q, 1.8, g) for q, g in ((61, 1), (92.4, .6), (138, .4)))
    put(y, k1(w), .03, .16)
    put(y, thud(r, 120, .06), .03, .16)
    m = N(.4)
    put(y, k1(creak(.4, curve([(0, 40), (.2, 90), (.4, 45)], m), r, [260, 470, 760, 1200], [.06, .05, .04, .02],
        [1, .9, .6, .4], np.hanning(m), .12)), .02, .07)
    return fade(far(wet(drive(y*1.1, 1.5), forest(r, .12, 1.5), .15), [(.46, .05, 2200)], r)[:N(T+.7)], .001, .7)


# --- the bell --------------------------------------------------------------------------------------
def bell(i, nom=893., T=10.5):
    """one bell, cast by somebody who had seen a bell: the hum is sharp, the third is minor, nothing is round, so every tone is two that rub"""
    c = rng(5200)
    r = rng(5200+i)
    ratio = np.array([.523, .987, 1.196, 1.518, 2., 2.52, 2.655, 3.018, 3.42, 4.19, 5.42, 6.71, 8.09, 9.52, 11.0])
    f = nom/2*ratio
    t6 = np.array([9.5, 6.6, 7.6, 3.6, 5.6, 2.8, 2.6, 3.9, 1.8, 2.6, 1.7, 1.15, .8, .55, .4])
    a = np.array([.27, .52, .92, .26, 1., .30, .32, .86, .28, .66, .52, .40, .30, .21, .14])
    hard = (1., .74, 1.2)[i-1]
    a = a*np.exp(-np.maximum(f/900-1, 0)*(.42/hard-.30))
    split = c.uniform(.35, 1.5, len(f))*(f/500)**.35
    n = N(T+2.5)
    x = np.zeros(n)
    k = N(.00042/hard)
    x[:k+2] = np.hanning(k+4)[1:-1]
    q = [(0, 1.)]+({1: [], 2: [(.118, .20)], 3: [(.083, .10)]}[i])  # sometimes the clapper touches twice
    e = np.zeros(n)
    for t, g in q:
        put(e, x, t, g)
    y = np.zeros(n)
    for s, w in ((-.5, .62), (.5, .48)):
        y += modes(e, f+s*split, t6*c.uniform(.88, 1.1, len(f)), a*w*c.choice([-1, 1], len(f)))
    # the clapper is a thing of its own
    y = k1(y)
    hi = np.sort(c.uniform(3800, 11500, 34))
    put(y, k1(modes(e, hi, .55*(3800/hi)**1.3*c.uniform(.4, 1.2, 34), c.uniform(.3, 1, 34)*(hi/4000)**-.8)), 0,
        .20*hard)
    put(y, blow(r, (np.array([310, 742, 1380, 2210]), np.array([.05, .04, .03, .02]), np.array([1, .9, .6, .4])),
        .0011, .3, .4, 60, 1.6), 0, .30)
    sw = 1+.045*np.sin(2*np.pi*.62*np.arange(n)/SR+i)*np.exp(-np.arange(n)/SR/5)
    y = y*sw
    y = np.concatenate([zeros(.004), y])
    y = far(wet(y, forest(r, .45, 3.0), .20), [(.58, .09, 2000), (1.27, .065, 1400), (2.35, .04, 1000)], r)
    return fade(y[:N(T)], .0006, 4.5)


# --- fingers in the mouth --------------------------------------------------------------------------
WHISTLE = {1: (((0, 1500), (.045, 2050), (.10, 2230), (.27, 2290), (.30, 2180)), .10,
    ((0, 2350), (.05, 2880), (.13, 3010), (.30, 2920), (.46, 2380), (.53, 1950))),
    2: (((0, 2500), (.04, 2760), (.19, 2790), (.23, 2600)), .075, ((0, 1900), (.05, 2090), (.30, 2070), (.42, 1980),
    (.47, 1700))), 3: (((0, 1380), (.09, 1720), (.24, 2520), (.33, 2660)), .055,
    ((0, 2560), (.035, 2690), (.20, 2650), (.36, 2240), (.50, 1980), (.57, 1700)))}


def whistle(i):
    """a jet of breath that locks on to a small hollow of tongue and fingers: nearly one tone, but the breath never holds it still"""
    r = rng(5300+i)
    A, gap, B = WHISTLE[i]
    T = A[-1][0]+gap+B[-1][0]
    y = zeros(T+.2)
    t0 = .02
    for pts, g in ((A, .85), (B, 1.)):
        d = pts[-1][0]
        n = N(d)
        jit = np.exp(.0045*lp(white(n, r), 45, 1)/lp(white(n, r), 45, 1).std()+.0016*lp(white(n, r), 260,
            1)/lp(white(n, r), 260, 1).std()+.006*wander(n, 6, r))
        f = curve(pts, n, log=True)*jit
        ph = 2*np.pi*np.cumsum(f)/SR+r.random()*6
        a = curve([(0, 0), (.010, .55), (.030, 1.), (d*.5, .9), (d-.06, .8), (d-.012, .25), (d, 0)], n)
        q = lp(white(n, r), 75, 1)
        a = a*np.exp(.13*q/q.std()+.07*wander(n, 11, r))
        sub = .5+.5*np.sin(2*np.pi*np.cumsum(f*.0163*np.exp(.1*wander(n, 9, r)))/SR)
        z = np.sin(ph+.10*np.sin(ph))+.07*np.sin(2*ph+.5)+.030*np.sin(3*ph+1.1)
        z = z*a*(1-.10*sub)
        b = white(n, r)
        air_ = .42*kr(svf(b, f, 9, 'bp'))+.17*kr(svf(b, f*1.02, 2.2, 'bp'))+.07*kr(svf(b, np.minimum(f*2.05, 15000),
            4, 'bp'))+.05*kr(hp(b, 3000, 1))
        z = z+.40*air_*a**.7
        h = N(.014)
        put(y, k1(bp(white(h, r), 900, 7000, 1)*np.exp(-np.arange(h)/(SR*.0045))), t0-.004, .16*g)
        put(y, z, t0, g)
        t0 += d
        m = N(gap+.02)
        put(y, bp(white(m, r), 1400, 6000, 1)*np.hanning(m), t0-.01, .03)
        t0 += gap
    y = drive(k1(y)*.9, 1.25)
    y = np.concatenate([y, zeros(2.2)])
    return fade(far(wet(y, forest(r, .30, 2.2), .22), [(.44, .08, 2800), (1.05, .05, 2000)], r)[:N(T+2.0)], .001, 1.)


# --- the wolf waits --------------------------------------------------------------------------------
# One breath of it is never longer than two and a half seconds, and between two breaths it holds the air.
# A rattle that goes on for longer without a break is an engine or a sleeper, whoever the throat belongs to.
STALK = {1: ((9201, 2.4, 150, .88), .42, (9204, 2.4, 138, 1.)), 2: ((9207, 2.4, 138, 1.), .52, (9211, 2.4, 150, .52)),
    3: ((9202, 2.4, 150, .45), .38, (9212, 2.4, 138, 1.))}


def grumble(seed, T, hi, dark=3100, k={}, swell=None):
    """the growl that was taken for a big dog, with the lips closed over it"""
    r = rng(seed)
    n = N(T)
    f = hi*np.exp(.12*wander(n, 1.2, r))
    a = curve(swell or [(0, 0), (.30, .7), (T*.52, 1), (T*.80, .66), (T, 0)], n)*np.exp(.16*wander(n, 4, r))
    y = kr(throat(f, a, r, **{**dict(jaw=(.12, .25, .18)), **k}))
    return lp(body(y, 2.5, 0, 0)+spit(n, a, 14, r)*.25, dark, 1)


def stalk(i, plan=None):
    """teeth shut, all of it in the chest. It has seen you and it is in no hurry"""
    r = rng(5400+i)
    y = zeros(8.)
    t = .02
    for q in plan or STALK[i]:
        if isinstance(q, float):
            t += q
            continue
        seed, T, hi, g = q
        x = grumble(seed, T, hi)
        put(y, x/np.sqrt((x[N(.3):-N(.3)]**2).mean()), t, g)
        t += T
    put(y, lp(puff(.6, r, False, .10, tone=.0, sharp=.2), 2100, 1), t+.05, .16*np.abs(y).max())
    return fade(wet(y, forest(r, .25, 1.8), .11)[:N(t+1.4)], .01, .7)


# --- the safe --------------------------------------------------------------------------------------
# an inch of iron filled with sand: it answers low and at once stops
HEAVY = lambda r: board(r, 118*r.uniform(.96, 1.04), 4200, 26, .030, -.32, .16)


def safe_dial(i):
    """a knurled wheel under the fingers. A tooth for every number, and a thick door behind it"""
    r = rng(5500+i)
    k = (6, 4, 8)[i-1]
    y = zeros(1.6)
    tooth = board(rng(5500), 1650, 9400, 10, .014, -.05, .030)
    plate = board(rng(5501), 390, 2900, 11, .03, -.3, .05)
    t = .015
    gap = np.linspace(.046, .092, k)*r.uniform(.92, 1.08, k)
    for j in range(k):
        g = r.uniform(.45, .8) if j < k-1 else 1.
        put(y, blow(r, tooth, .00025, .15, .2, 50), t, .62*g)
        put(y, blow(r, plate, .0011, .2, .2, 50, .5), t+.0007, .55*g)
        m = N(gap[j])
        put(y, k1(bp(white(m, r), 1500, 7000, 1)*np.hanning(m)*np.clip(1+.8*wander(m, 160, r), .1, 3)), t+.004, .045)
        t += gap[j]
    put(y, blow(r, HEAVY(r), .004, .3, .2, 60, .3), t-gap[-1]+.003, .30)
    put(y, cloth(.18, r), .0, .04)
    return done(y, r, t+.28, room(r, .3, .18), .09, .001, .1)


def safe_locked(i):
    """the handle goes down a finger's width and meets the bolt"""
    r = rng(5510+i)
    y = zeros(1.4)
    H = HEAVY(r)
    m = N(.05)
    put(y, k1(bp(white(m, r), 300, 2400, 1)*np.hanning(m)), .0, .10)
    for t, g in ((.045, 1.), (.045+(.085, .11, .07)[i-1], .42), (.045+(.23, .28, .20)[i-1], .16)):
        put(y, blow(r, H, .0045, .4, .2, 70, .5), t, g)
        put(y, thud(r, 104, .045), t, .28*g)
        put(y, blow(r, board(r, 640, 4200, 9, .02, -.2, .06), .0008, .2, .2, 50), t+.001, .46*g)
    return done(hp(y, 55, 1), r, .62, room(r, .35, .2), .13, .001, .15)


def safe_open():
    """the handle turns, three bolts leave their holes together, and iron that has not moved for years swings out"""
    r = rng(5520)
    T = 4.3
    y = zeros(T+1.)
    H = HEAVY(r)
    L = board(r, 720, 6200, 12, .015, -.15, .09)
    put(y, blow(r, L, .0008, .3), .02, .16)
    d = .46
    m = N(d)
    put(y, squeal(d, r, curve([(0, 120), (.2, 310), (d, 170)], m, log=True),
        np.hanning(m)**.7*np.clip(1+.5*wander(m, 9, r), .1, 2), .25, .7), .06, .16)
    for t, g in ((.55, 1.), (.565, .6), (.60, .45), (.70, .30)):
        put(y, blow(r, H, .0028, .6, .3, 90, .7), t, g)
        put(y, blow(r, L, .0007, .3, .2, 60), t+.002, .34*g)
    # the seal lets go
    put(y, thud(r, 58, .12), .552, .95)
    put(y, thud(r, 84, .08), .70, .34)
    m = N(.34)
    put(y, k1(lp(white(m, r), 700, 1)*curve([(0, 0), (.06, 1), (.34, 0)], m)), 1.02, .10)
    d = 1.95
    m = N(d)
    push = np.clip(curve([(0, 0), (.15, .9), (.5, .5), (.8, .85), (1.3, .4), (d, 0)], m)*(1+.3*wander(m, 5, r)), 0, 2)
    f = curve([(0, 26), (.25, 58), (.7, 33), (1.1, 47), (d, 13)], m, log=True)*np.exp(.14*wander(m, 4, r))
    put(y, k1(creak(d, f, r, np.array([126, 208, 331, 520, 806, 1240, 1890]), [.14, .13, .11, .09, .06, .04, .025],
        [.8, 1, 1, .8, .55, .35, .2], push, .10, crowd=90)), 1.06, .52)
    f = curve([(0, 180), (.3, 330), (.8, 210), (1.2, 290), (d, 120)], m, log=True)*np.exp(.09*wander(m, 6, r))
    put(y, squeal(d, r, f, push**2*np.clip(1+.8*wander(m, 3, r), 0, 2), .5, .5), 1.06, .15)
    put(y, k1(shaped(m, r, [(30, -8), (80, 0), (260, -9), (900, -26)])*push), 1.06, .14)
    put(y, thud(r, 52, .14), 3.08, .40)
    put(y, blow(r, H, .009, .6, .2, 70, .2), 3.08, .28)
    for t in (3.16, 3.27):
        put(y, blow(r, L, .0009, .25), t, .07)
    return done(drive(y*.8, 1.4), r, T, room(r, .5, .3), .16, .001, .7)


# --- machines that stop and come back --------------------------------------------------------------
def blade(T, r, sp, cut, erpm, load, belt=None, whine=1.):
    """the saw of the loop, but its speed is given from outside. sp: turns a second (12.4 is free running)"""
    n = N(T)
    t = np.arange(n)/SR
    v = np.clip(sp/12.4, 0, 1.2)
    rev = np.cumsum(sp)/SR
    teeth = 54
    ph = 2*np.pi*rev*teeth
    wob = 1+.32*np.cos(2*np.pi*rev)+.14*np.cos(4*np.pi*rev+1)
    shank = np.clip(np.cos(ph), 0, 1)**2
    idle = (.12*np.sin(ph)+.08*np.sin(2*ph+.6)+.03*np.sin(3*ph))*.8+.6*shaped(n, r,
        [(200, -25), (700, -6), (1500, 0), (3200, -5), (9000, -24)])*(1+.3*np.cos(2*np.pi*rev))
    idle = idle*v**1.6
    bite = shaped(n, r, [(90, -26), (300, -12), (900, -3), (2400, 0), (5200, -1), (12000, -14)])*(.30
        +1.5*shank)*wob*v**.6
    k = np.arange(1, max(2, int(rev[-1]*teeth)))
    ex = train(n, np.interp(k/teeth, rev, t), 1+.7*r.standard_normal(len(k)), False)*cut
    b = np.array([318, 662, 1140, 1735, 2460, 3290, 4210])
    sing = modes(ex, b, .035+0*b, [.4, .6, .9, 1, .9, .6, .35])
    tear = np.exp(.55*lp(white(n, r), 90, 1)*5)*np.exp(.25*wander(n, 7, r))
    tz = np.diff(np.clip(np.sin(ph), -.2, 1)**3, prepend=0)*22
    m = int(420*T)
    at = np.sort(r.random(m))*T
    chips = modes(train(n, at, r.pareto(1.8, m).clip(0, 8)*np.interp(at, t, v), False),
        np.array([900, 1500, 2400, 3600, 5200]), [.012, .009, .006, .004, .003], [1, 1, .8, .6, .4])
    tone = drive((.9*np.sin(ph)+.6*np.sin(2*ph+.4)+.4*np.sin(3*ph+1))*cut*wob*.5, 1.6)
    eng, *_ = motor(T, np.maximum(erpm, 1), r, 4, load=load, knock=.25, tick=.08, fan=.1, L=2.2, muffle=420)
    eng = eng/(np.sqrt((eng**2).mean())+1e-9)
    x = .36*idle*(1-.5*np.minimum(cut, 1))+1.5*bite*cut*tear+.05*tone*whine*np.minimum(v*2,
        1)+.10*tz*(.35+cut)*wob*np.minimum(v*2, 1)+.20*sing/(np.sqrt((sing**2).mean())+1e-9)*np.minimum(cut,
        1.3)+.42*chips/(np.sqrt((chips**2).mean())+1e-9)*cut+.24*eng*np.clip(erpm/600, 0, 1)
    return x+(belt if belt is not None else 0)


def log_(r, g=1.):
    """half a trunk drops on the rollers and rolls once"""
    y = zeros(1.4)
    b = board(r, 78, 1900, 16, .05, -.45, .26)
    for t, a in ((0, 1.), (.17, .45), (.29, .24), (.37, .12)):
        put(y, blow(r, b, .006, .7, .3, 80, .4), t, a)
        put(y, thud(r, 56, .12), t, .8*a)
        put(y, blow(r, STEEL(r), .003, .5, .3, 80), t+.004, .16*a)
    return g*y


def saw_jam(i):
    """the cut closes on the blade. The motor pulls until it cannot"""
    r = rng(5600+i)
    T = (2.5, 2.2)[i-1]
    e = (1.42, 1.16)[i-1]
    n = N(T)
    t = np.arange(n)/SR
    sp = curve([(0, 10.3), (.22, 10.2), (.40, 7.2), (.55, 8.3), (.80, 4.4),
        (.98 if i == 1 else .90, 5.2 if i == 1 else 2.8), (e-.10, 1.1), (e, .02), (T, .01)], n)
    cut = curve([(0, 1.), (.22, 1.), (.42, 1.7), (.55, 1.2), (.85, 1.9), (e-.05, 1.6), (e, 0), (T, 0)],
        n)*np.exp(.18*wander(n, 9, r)*(t < e))
    rp = curve([(0, 1400), (.25, 1390), (.5, 1020), (.62, 1120), (.95, 640), (e, 260), (e+.16, 60), (e+.3, 1),
        (T, 1)], n)
    # the belt slips and screams
    ld = np.clip(curve([(0, 1.3), (.4, 1.6), (e, 1.5), (e+.1, .3), (e+.25, 0), (T, 0)],
        n)*(1-.8*(np.clip(wander(n, 7, r)-.7, 0, 1) > 0)*(t > .5)), 0, 2)
    m = N(e-.25)
    q = curve([(0, 380), (.2, 760), (.45, 600), (e-.25, 210)], m, log=True)*np.exp(.06*wander(m, 9, r))
    b = np.zeros(n)
    put(b,
        squeal(e-.25, r, q,
        np.clip(curve([(0, 0), (.15, .7), (.4, 1), (e-.35, .8), (e-.25, 0)], m)*(1+.6*wander(m, 8, r)), 0, 2), .0,
        1.2), .27, 1.15)
    y = blade(T, r, sp, cut, rp, ld, b, curve([(0, 1), (.25, 1.2), (.6, 4), (e, 6), (T, 1)], n))
    x = np.concatenate([drive(y*.3, 1.4, .06), zeros(.8)])
    put(x, blow(r, STEEL(r), .0025, 1., .5, 120), e-.004, .52)
    put(x, thud(r, 60, .14), e-.004, .62)
    put(x, crack(r, 260, 3200, .3, .03, 13, .05), e+.02, .30)
    d = .55
    m = N(d)
    put(x, k1(creak(d, curve([(0, 60), (d, 17)], m, log=True), r, [150, 262, 410, 690, 1100],
        [.1, .09, .06, .04, .02], [1, 1, .8, .5, .3], np.linspace(1, 0, m)**.7, .12)), e+.10, .15)
    put(x, k1(bp(white(N(.6), r), 500, 3500, 1)*np.exp(-np.arange(N(.6))/(SR*.16))), e+.05, .07)
    return fade(wet(x, forest(r, .2, 1.4), .17)[:N(T+.45)], .012, .5)


def saw_free(i):
    """a lever under the log, it lets go, and the motor finds its breath"""
    r = rng(5610+i)
    T = 4.6
    n = N(T)
    t = np.arange(n)/SR
    s = (.98, .82)[i-1]
    rp = curve([(0, 1), (s, 1), (s+.10, 190), (s+.34, 230), (s+.44, 480), (s+.75, 900), (s+1.25, 1560), (s+1.7, 1470),
        (T, 1480)], n)
    ld = np.interp(t, [0, s, s+.02, s+.34, s+.42, s+.8, s+1.4, T], [0, 0, .25, .3, 1.6, 1.5, .9, .8])*(1
        -.7*((t > s+.55) & (t < s+.62)))
    sp = curve([(0, .01), (s+.42, .01), (s+.7, 2.2), (s+1.2, 8.6), (s+1.8, 12.1), (T, 12.4)], n)
    m = N(.75)
    q = curve([(0, 240), (.25, 520), (.75, 700)], m, log=True)*np.exp(.05*wander(m, 9, r))
    b = np.zeros(n)
    put(b, squeal(.75, r, q, np.clip(np.hanning(m)*(1+.6*wander(m, 8, r)), 0, 2), 0, 1.1), s+.42, .40)
    y = blade(T, r, sp, np.zeros(n)+1e-6, rp, ld, b)
    x = np.concatenate([drive(y*.34, 1.4, .06)*np.interp(t, [0, s, s+.05], [0, 0, 1]), zeros(.6)])
    d = .62
    m = N(d)
    put(x, k1(creak(d, curve([(0, 24), (.3, 62), (d, 140)], m, log=True)*np.exp(.1*wander(m, 5, r)), r,
        [118, 214, 345, 540, 860, 1350], [.11, .10, .08, .06, .04, .02], [.8, 1, 1, .7, .5, .3],
        np.linspace(.3, 1, m), .12)), .02, .30)
    put(x, crack(r, 240, 3600, .35, .035, 16, .045), .02+d, .62)
    put(x, k1(log_(r)), .02+d+.10, .74)
    put(x, cloth(.5, r), .05, .05)
    for q in (s, s+.12, s+.25):
        put(x, blow(r, STEEL(r), .002, .4, .3, 80), q, .07)
    return fade(wet(x, forest(r, .2, 1.4), .15)[:N(T)], .004, 1.6)


def choke(i):
    """it was running. Now it drowns: a miss, another, a bang in the pipe, and the weight of the wheel is all that still turns"""
    r = rng(5620+i)
    T = 2.9
    n = N(T)
    t = np.arange(n)/SR
    P = [[(0, 3000), (.28, 2980), (.44, 2450), (.62, 2880), (.86, 1950), (1.06, 2420), (1.36, 1250), (1.55, 1480),
        (1.86, 560), (2.08, 170), (2.25, 2), (T, 1)], [(0, 3000), (.20, 2960), (.50, 2050), (.74, 2560),
        (1.10, 1300), (1.26, 1620), (1.62, 700), (1.80, 820), (2.06, 260), (2.22, 40), (2.32, 1), (T, 1)]][i-1]
    rpm = curve(P, n)*np.exp(.02*wander(n, 9, r))
    ld = np.ones(n)
    for a, b in ([(.27, .42), (.66, .84), (1.08, 1.33), (1.57, 1.82), (1.95, T)],
        [(.19, .47), (.77, 1.07), (1.28, 1.58), (1.82, T)])[i-1]:
        ld[(t > a) & (t < b)] = r.uniform(.03, .12)
    x, rev, at, a = small(T, rpm, r, load=ld*1.15, knock=.40, tick=.30, fan=.32, swing=.34, miss=.10, slack=.02)
    y = x/(np.sqrt((x[:N(.25)]**2).mean())+1e-9)*.8
    y += .30*bp(white(n, r), 350, 2600, 1)*(.4+np.clip(np.sin(2*np.pi*rev*2), 0, 1)**2)*np.clip(rpm/3000, 0,
        1)**1.2*(1-ld)
    for s, g in (([(.43, .8), (1.34, 1.)], [(.48, 1.), (1.59, .7)])[i-1]):
        m = N(.12)
        put(y, k1(lp(white(m, r), 1700, 1)*np.exp(-np.arange(m)/(SR*.014)))+.9*thud(r, 98, .06)[:m], s, 3.4*g)
    w = curve([(0, 0), (1.7, 0), (1.95, .5), (2.2, 0), (T, 0)], n)
    y += .5*w*bp(white(n, r), 260, 1300, 1)
    put(y, blow(r, rod(r, 480, 6, .1), .002, .2), 2.22, .22)
    y = shelf(peq(drive(y*.27, 1.5, .1), 105, 2.5, .9), 3500, -3)
    q = running()[N(3):N(3)+n]
    q = q/np.sqrt((q**2).mean())*np.sqrt((y[:N(.25)]**2).mean())
    m = np.clip((t-.10)/.14, 0, 1)
    y = q*np.cos(m*np.pi/2)+y*np.sin(m*np.pi/2)
    return fade(wet(y, forest(r, .05, 1.2), .07)[:N(T)], .001, .4)


# --- something inside the container ----------------------------------------------------------------
def scratch(i):
    """four claws on sheet steel, from inside, slowly, as one tries a door. The wall is the loudspeaker. Then the whole weight against it"""
    r = rng(5700+i)
    S = STEEL(r)
    W = board(r, 78, 4600, 34, .012, -.18, .5)
    plan = {1: ((.05, .95, .75), (1.35, 1.15, 1.)), 2: ((.05, .70, .8), (.95, .60, .7), (1.80, 1.25, 1.)),
        3: ((.05, 1.35, 1.),)}[i]
    bang = {1: 3.15, 2: 3.75, 3: 2.25}[i]
    T = bang+1.9
    y = zeros(T+1.)
    for t0, d, g in plan:
        m = N(d)
        hand = curve([(0, 0), (d*.12, .8), (d*.5, 1), (d*.85, .7), (d, 0)], m)*np.clip(1+.35*wander(m, 5, r), .1, 2)
        ph = np.cumsum(curve([(0, 17), (d*.3, 29), (d*.7, 24), (d, 13)], m, log=True)*np.exp(.30*wander(m, 6, r)))/SR
        hand = hand*(.28+1.1*np.exp(-(ph % 1)*3.2)*np.clip(1+.5*wander(m, 14, r), .1, 2))
        for c in range(4):
            f = curve([(0, 300), (d*.2, r.uniform(640, 900)), (d*.6, r.uniform(520, 760)), (d, 260)], m,
                log=True)*np.exp(.13*wander(m, 6, r)+.05*wander(m, 23, r))
            b = np.array([870, 1420, 2130, 2980, 4100, 5600])*r.uniform(.9, 1.1, 6)
            z = creak(d, f, r, b, [.035, .03, .025, .02, .014, .01], [.7, 1, 1, .8, .6, .4], hand, .05, crowd=80)
            put(y, k1(z)*.55+.30*k1(bp(white(m, r), 1500, 7500, 1)*hand*np.clip(1+.7*wander(m, 70, r), .05, 3)),
                t0+.018*c+r.uniform(0, .03), g*r.uniform(.6, 1.))
    x = kr(modes(lp(y, 5200, 1), *dense(W, r, 120, .5)))
    y = .65*kr(y)+x
    y = y/np.abs(y).max()*.42
    put(y, blow(r, S, .006, 1.4, .8, 180), bang, 1.)
    put(y, k1(lp(white(N(.35), r), 620, 1)*expdec(N(.35), .2)), bang, .75)
    put(y, thud(r, 47, .22), bang, .95)
    for q in range(7):
        u = .04+.5*r.random()**1.4
        put(y, blow(r, LATCH(r), .0009, .3), bang+u, .32*np.exp(-u*3)*r.uniform(.5, 1.1))
    put(y, blow(r, S, .004, 1.1, .7, 150), bang+.34, .20)
    box = tail(1.4, np.array([.7, .8, .9, .8, .6, .4, .2]), [-3, -1, 0, 0, -4, -9, -16], r, (900, 260), .004)
    return done(lp(drive(y*.8, 1.4), 6500, 1), r, T, join(box*.7, forest(r, .1, 1.4)*.4), .30, .004, .9)


# --- the ether -------------------------------------------------------------------------------------
def speech(T, r, f0, first, second, L=MAN, tired=.2, rate=4.8):
    """a man who has something to say and no language to say it in. Three phrases, and the last one is the first again: he insists.
    first, second: one figure for every syllable, 1 = stressed. Consonants with their own noise, phrases that sink"""
    from human import said_word, SAID
    n = N(T)
    sh, env, hiss, t = [(0, 'm', 1)], [(0, 0)], np.zeros(n), .04
    pit = [(0, 1.)]
    lim = dict(s=(3000, 8200, .5, .09), z=(1700, 4600, .55, .10), t=(1900, 6000, .8, .025), k=(1100, 3000, .8, .03),
        h=(500, 2400, .25, .06), f=(1200, 6500, .22, .07), x=(800, 2400, .5, .08))
    def phrase(stress):
        me = []
        for st in stress:
            c = r.choice(list('sztkhfxmmii'), p=[.09, .08, .13, .12, .04, .05, .09, .13, .09, .09, .09])
            v = r.choice(list('aoeuix'), p=[.24, .2, .18, .12, .13, .13])
            u = v if r.random() < .6 else 'x'
            me.append(next(((q, a, b) for q in (c, 'x', 'm', 'k', 'i', 'f')
                for a, b in ((v, u), ('x', v), ('e', 'x'), ('o', 'e')) if not said_word(me[-3:]+[(q, a, b)])),
                (c, v, u)))
        return list(zip(me, stress))
    one, two = phrase(first), phrase(second)
    for q, (p, drop) in enumerate(((one, .0), (two, .03), (one, .09))):
        for j, ((c, v, u), st) in enumerate(p):
            SAID.append((c, v, u))
            last = j == len(p)-1
            d = r.uniform(.85, 1.15)/rate*(1.3 if st else .8)*(1.35 if last else 1)
            g = (1. if st else .6)*r.uniform(.88, 1.08)*(1-.15*last)
            shut = c in 'mi'
            if not shut:
                lo, hi, a, dc = lim[c]
                m = N(dc*r.uniform(.8, 1.2)+.01)
                z = k1(bp(white(m, r), lo, hi, 2)*(np.hanning(m) if c not in 'tk'
                    else np.exp(-np.arange(m)/(SR*.008))))
                put(hiss, z, t, a*g)
                env += [(t, .03)]
                sh.append((t/T, 'x', .35))
                t += dc*.9
            else:
                env += [(t, .30*g)]
                sh.append((t/T, c, .4))
                t += .05
            sh += [((t+d*.22)/T, v, r.uniform(.8, 1.15)), ((t+d*.62)/T, u, r.uniform(.6, .95))]
            env += [(t+d*.16, g), (t+d*.6, g*.8), (t+d*.8, g*.25)]
            sink = 1.08-.20*j/len(p)-drop
            pit += [(t+d*.3, sink*(1.17 if st else 1.)*r.uniform(.97, 1.03)), (t+d*.75, sink*(.86 if last else .96))]
            t += d*.8
        SAID.append((' ', '', ''))
        env += [(t, .02), (t+.05, 0)]
        sh.append((t/T, 'm', 1))
        t += r.uniform(.36, .52) if q < 2 else 0
        env.append((t, 0))
    end = t
    a = lp(np.interp(np.arange(n)/SR, *np.array(sorted(env)).T), 22, 1)
    f = f0*np.interp(np.arange(n)/SR, *np.array(pit).T)*np.exp(.025*wander(n, 2, r))
    f = lp(f-f0, 14, 1)+f0
    v = voice(f, a, mouth(sh, 900), L, r, rd=.95+.5*tired, rough=np.clip(.10+tired*.9+.25*wander(n, 2.2, r)*tired, 0,
        .8), breath=.07+.25*tired, jit=.010, shim=.06, per=.25, hiss=.02)
    return kr(v)*.2+hiss*.55, end


RV = {1: dict(f0=104, first=(0, 1, 0, 1, 0), second=(1, 0, 1, 1), rate=4.7, tired=.30, seed=5801),
    2: dict(f0=126, first=(1, 0, 1), second=(1, 0, 0, 1, 1), rate=5.1, tired=.15, seed=5802),
    3: dict(f0=92, first=(0, 0, 1, 0), second=(1, 0, 1, 1), rate=4.0, tired=.45, seed=5803)}


def radio_voice(i, **o):
    """one man, very far away. The set holds him, loses him, and gets him back"""
    p = dict(RV[i])
    p.update(o)
    r = rng(p['seed'])
    v, end = speech(7., r, p['f0'], p['first'], p['second'], tired=p['tired'], rate=p['rate'])
    T = end+.45
    n = N(T+.55)
    t = np.arange(n)/SR
    v = np.concatenate([zeros(.30), v, zeros(1.)])[:n]
    end += .30
    gone = np.ones(n)
    k = r.integers(4, 7)
    for c in np.sort(r.uniform(.7, end-.3, k)):
        w = r.uniform(.04, .17)
        gone[(t > c) & (t < c+w)] = r.uniform(.0, .18)
    gone = lp(gone, 160, 1)
    fad = np.clip(.95+.33*wander(n, 1.2, r), .30, 1.4)*gone
    v = drive(bp(v, 330, 2900, 2)*4.2*fad, 2.2, .12)
    q = follow(np.abs(v), .02, .12)
    hiss = shaped(n, r, [(60, -40), (260, -7), (700, -1), (1700, 0), (3000, -5), (4400, -20), (9000, -44)])*(1
        -.45*q/(q.max()+1e-9))*np.exp(.18*wander(n, 2, r)+.10*wander(n, 13, r))
    lost = np.clip(1-gone, 0, 1)
    k = r.poisson(46*T)
    cr = pings(n, r.random(k)*(T+.5), r.uniform(500, 3000, k), r.uniform(.0004, .003, k),
        r.pareto(1.5, k).clip(0, 12)*.35)
    beat = np.sin(2*np.pi*np.cumsum(curve([(0, 1900), (.35, 760), (1.4, 610), (T*.6, 690), (T, 1200), (T+.5, 2400)],
        n)*np.exp(.02*wander(n, 6, r)))/SR)*curve([(0, .30), (.35, .10), (.8, .035), (T*.8, .03), (T, .12),
        (T+.5, .02)], n)
    x = v*.95+hiss*(.20+.30*lost)+cr*.22+beat*.35
    x = peq(peq(bp(drive(x, 1.5, .1), 300, 3300, 2), 1050, 5, 1.5), 2200, 4, 2.2)
    for tt, g in ((.0, 1.), (end+.10, .9)):
        put(x, modes(np.r_[1, -.8, np.zeros(N(.05))], [900, 2300, 3900], [.02, .012, .008], [1, .8, .4]), tt, g*.55)
        m = N(.10)
        put(x, k1(bp(white(m, r), 500, 3300, 1)*np.exp(-np.arange(m)/(SR*.03))), tt+.004, .5*g)
    x *= np.interp(t, [0, end+.16, end+.30, T+.55], [1, 1, .22, .12])
    x += .014*np.sin(2*np.pi*100*t)*np.abs(np.sin(2*np.pi*50*t))
    return fade(wet(x, room(r, .22, .14), .12)[:N(min(T+.5, end+.55))], .002, .16)


def ether(T, r, breaths, wrap):
    """headphones on: the sky, and in it, very slowly, something that breathes. breaths: the seconds at which it draws in"""
    n = N(T)
    t = np.arange(n)/SR
    br = np.zeros(n)
    low_ = np.zeros(n)
    for s in breaths:
        d = 1.75
        m = N(d)
        e = curve([(0, 0), (.55, .7), (1.25, 1), (1.6, .45), (d, 0)], m)
        put(br, puff(d, r, True, .14, shape=e), s, .62, wrap)
        d = 2.5
        m = N(d)
        e = curve([(0, 0), (.30, 1), (1.1, .62), (1.9, .25), (d, 0)], m)
        put(br, puff(d, r, False, .18, shape=e), s+2.05, 1., wrap)
        g = growl(d, curve([(0, 44), (.6, 50), (d, 33)], m), r, .6, .08, .55, e, .22, .3, 14, wetness=.2)
        put(low_, g/np.abs(g).max(), s+2.05, .8, wrap)
    b = bp(br, 260, 2300, 1, wrap)+.55*bp(low_, 120, 900, 1, wrap)
    b = b/np.abs(b).max()
    e = follow(np.concatenate([np.abs(b)]*2), .03, .25)[n:] if wrap else follow(np.abs(b), .03, .25)
    e = e/e.max()
    fad = np.exp(.22*wander(n, .5, r, wrap)+.10*wander(n, 2.3, r, wrap))
    y = np.zeros((n, 2))
    for c in (0, 1):
        y[:, c] = shaped(n, r, [(60, -36), (250, -9), (600, -2), (1500, 0), (3200, -4), (5200, -16),
            (10000, -40)])*fad*(1-.38*e)*.115
    k = r.poisson(26*T)
    at = r.random(k)*T
    z = pings(n, at, r.uniform(700, 3600, k), r.uniform(.0003, .0026, k), r.pareto(1.6, k).clip(0, 10)*.045,
        wrap=wrap)
    far_ = np.sin(2*np.pi*np.cumsum(1130+26*np.sin(2*np.pi*t*2/T)+9*np.sin(2*np.pi*t*7/T))/SR)
    far_ = far_*(.5+.5*np.sin(2*np.pi*t/T+1))**2*.010
    w = round(100*T)/T
    y += (b*.52+z+.0045*np.sin(2*np.pi*w*t))[:, None]
    y[:, 0] += far_
    y[:, 1] += .6*far_
    return np.stack([bp(drive(y[:, c], 1.2), 90, 4600, 1, wrap) for c in (0, 1)], 1)


def listen_loop():
    r = rng(5810)
    return ether(10., r, [.35+r.uniform(0, .12), 5.35+r.uniform(0, .12)], True)


def listen(i):
    """seven seconds: the first and the last are the bridge to the next piece"""
    r = rng(5810+i)
    x = ether(7., r, [(.55, .72)[i-1]], False).mean(1)
    n = len(x)
    t = np.arange(n)/SR
    return x*np.sin(np.pi/2*np.clip(t/1.6, 0, 1))*np.cos(np.pi/2*np.clip((t-5.)/1.95, 0, 1))


# --- what the radio plays, and what it pays --------------------------------------------------------
def bar(m, r, T=1.6, v=.6):
    """a tuned steel bar over a pipe, the kind that radio stations used for their call"""
    from music import hz
    f = float(hz(m))
    n = N(T)
    x = np.zeros(n)
    k = N(.0016)
    x[:k] = np.hanning(k)
    y = modes(x, [f, f*3.984, f*9.8, f*1.004], [1.5, .42, .10, 1.4], [1, .20*v, .07*v, .5])
    y = y*(1+.10*np.sin(2*np.pi*4.6*np.arange(n)/SR))
    y = k1(y)
    put(y, k1(modes(x[:N(.1)], [310, 720, 1530], [.03, .02, .01], [1, .7, .4])), 0, .10)
    return fade(y, 0, T*.3)


def set_(x, r, hiss=.05, lo=330, hi=3300, wow=.0022):
    """a palm-sized loudspeaker in a tin box"""
    n = len(x)
    x = read_at(x, np.arange(n)+wow*SR*np.sin(2*np.pi*.9*np.arange(n)/SR+1)*.35)
    x = bp(drive(k1(x)*.8, 1.7, .08), lo, hi, 2)
    x = peq(peq(x, 980, 4, 1.4), 2150, 3, 2)
    return k1(x)+hiss*bp(white(n, r), lo, hi, 1)


def work_new(i):
    """the station calls: the first notes of the forest's tune, on steel bars, through the receiver on the table"""
    r = rng(5900+i)
    y = zeros(2.6)
    b = .165
    tune_ = {1: ((0, 69), (1, 77), (2, 76), (3, 74)), 2: ((0, 69), (1, 77), (2, 76), (3, 81))}[i]
    for q, m in tune_:
        put(y, bar(m, r, 1.7), .22+q*b, r.uniform(.8, 1.)*(1. if q < 3 else 1.15))
        put(y, bar(m-12, r, 1.7), .22+q*b, .25)
    n = len(y)
    t = np.arange(n)/SR
    x = set_(y, r, 0)
    h = bp(white(n, r), 380, 3200, 1)
    h = h/h.std()*.055*np.interp(t, [0, .03, .16, .25, 1.55, 1.75, 2.0], [0, 2.8, 2.2, .7, .7, 1.6, 0])
    x = x+h
    sw = np.sin(2*np.pi*np.cumsum(curve([(0, 2700), (.14, 700), (.2, 300), (2.6, 200)], n))/SR)*np.interp(t,
        [0, .02, .14, .2], [0, .16, .10, 0])
    x += sw
    for tt in (.004, 1.86):
        put(x, modes(np.r_[1, -.8, np.zeros(N(.05))], [900, 2300, 3900], [.02, .012, .008], [1, .8, .4]), tt, .22)
    return done(x, r, 2.15, room(r, .3, .18), .13, .001, .25)


def work_done(i):
    """two warm tones upwards, and somewhere a hand counts coins"""
    from music import piano, gusli
    r = rng(5910+i)
    y = zeros(4.)
    lo, hi = ((62, 69), (65, 69))[i-1]
    for t, m, g in ((.01, lo, .8), (.27, hi, 1.)):
        put(y, piano(m, r, .46, 2.6, .35), t, g)
        put(y, piano(m-12, r, .36, 2.6, .35), t+.006, .42*g)
        put(y, gusli(m+12, r, .42, 1.8, .3), t+.004, .14*g)
    c = zeros(1.6)
    t = .0
    for j in range(7):
        put(c, coin(r, r.uniform(.3, .8), r.uniform(.8, 1.6)), t)
        t += r.gamma(1.7, .04)+.02
    put(y, lp(k1(c), 5200, 1), .62, .13)
    return fade(wet(y, hall(r, 1.8, 1.5, -2), .30)[:N(2.7)], .0006, 1.1)


def work_failed(i):
    """one low string is struck, and the next is lower"""
    from music import piano, cello
    r = rng(5920+i)
    y = zeros(3.2)
    a, b = ((45, 44), (46, 41))[i-1]
    for t, m, g in ((.01, a, .8), (.34, b, 1.)):
        put(y, piano(m, r, .34, 2.4, .8), t, g)
        put(y, piano(m-12, r, .30, 2.4, .8), t+.004, .55*g)
    put(y, kr(cello(b, 1.3, r, .08, .45, .25, .8, .1, .16))*.14, .32, .9)
    put(y, thud(r, 62, .16), .335, .30)
    return fade(wet(lp(y, 3200, 1), hall(r, 1.6, 1.3, -4), .24)[:N(1.95)], .0008, .9)


# --- things in the forest --------------------------------------------------------------------------
def strap(i):
    """a buckle, a strap pulled through it, a hand in somebody else's things"""
    r = rng(5950+i)
    T = (1.95, 1.65, 2.2)[i-1]
    y = zeros(T+1.)
    K = board(r, 1500, 8200, 9, .02, -.08, .06)
    t = .02
    for q, g in ((0, .5), (.052, .30), (.105, .62)):
        put(y, blow(r, K, .0004, .2, .2, 50), t+q, .55*g)
    d = .24
    m = N(d)
    e = np.hanning(m)**.6*np.clip(1+.6*wander(m, 22, r), .1, 2.4)
    put(y, k1(bp(white(m, r), 700, 5200, 1)*e), t+.13, .40)
    put(y, k1(creak(d, curve([(0, 90), (.1, 210), (d, 120)], m), r, [430, 760, 1180, 1900], [.03, .025, .02, .012],
        [1, 1, .7, .4], e, .16)), t+.13, .12)
    put(y, blow(r, K, .0004, .2, .2, 50), t+.40, .30)
    d = .30
    m = N(d)
    put(y, k1(bp(white(m, r), 260, 3600, 1)*curve([(0, 0), (.06, 1), (.16, .5), (d, 0)], m)), t+.48, .52)
    put(y, thud(r, 120, .06), t+.50, .22)
    q = t+.74
    while q < T-.35:
        d = r.uniform(.20, .34)
        put(y, cloth(d, r, lo=320, hi=4300), q, r.uniform(.32, .58))
        m = N(.06)
        put(y, k1(bp(white(m, r), 220, 1500, 1)*np.hanning(m)), q+d*.4, .25)
        if r.random() < .75:
            b = [board(r, 420, 5200, 9, .035, -.2, .06), rod(r, 760, 6, .09),
                board(r, 900, 6800, 8, .02, -.1, .07)][r.integers(3)]
            put(y, blow(r, b, .0009, .2), q+d*r.uniform(.3, .8), r.uniform(.14, .30))
        q += d*r.uniform(.7, 1.)
    return done(y, r, T, forest(r, .0, .5), .05, .002, .16)


def ravens_up(i):
    """three heavy birds that had no reason to be here leave together"""
    from human import caw1, croak
    r = rng(5960+i)
    T = 4.4
    n = N(T)
    y = np.zeros(n)
    for j in range(3):
        t = .02+(0, .11, .26)[j]+r.uniform(0, .07)
        away = r.uniform(.55, .8)
        rate = r.uniform(6.2, 7.0)
        g0 = (1., .85, .7)[j]
        q = 0
        while t < T-.3:
            d = r.uniform(.105, .14)
            m = N(d)
            e = np.hanning(m)**1.3
            whish = bp(white(m, r), 95, 760, 1)*e+.42*bp(white(m, r), 1100, 4300, 1)*np.roll(e,
                N(.012))**1.6*np.clip(1+.5*wander(m, 90, r), .1, 2)
            c = np.exp(-away*t)
            put(y, lp(k1(whish), 700+5200*c, 1), t, .62*g0*c*r.uniform(.8, 1.1))
            u = np.exp(-max(0, t-.5)*1.6)
            t += 1/(rate*u+4.4*(1-u))*r.uniform(.95, 1.05)
            q += 1
    put(y, leaves(1.1, r, 520, 700, 6500, curve([(0, .6), (.10, 1), (.4, .35), (1.1, 0)], N(1.1))), 0, .34)
    put(y, crack(r, 700, 6000, .15, .006, 5, .06), .05, .16)
    calls = {1: ((.16, 0, 1.), (.62, 0, .8), (1.75, 1, .55), (2.7, 0, .35)),
        2: ((.30, 0, 1.), (1.05, 1, .75), (1.42, 1, .6), (2.5, 0, .34)),
        3: ((.10, 0, .9), (.48, 0, 1.), (.88, 0, .8), (2.1, 1, .45))}[i]
    for t, kind, g in calls:
        near_ = np.exp(-.42*t)
        x = caw1(r, r.uniform(372, 440), r.uniform(.30, .40), r.uniform(.104, .115), r.uniform(.30, .5),
            .74) if kind == 0 else croak(r, r.uniform(880, 1040), 700, .30)
        put(y, lp(x, 1500+4600*near_, 1), t, .78*g)
    return fade(wet(y, forest(r, .3, 2), .26)[:N(T)], .002, 1.2)


TABLE = {
    **many('trap_snap', trap_snap, (1, 2, 3), -12),
    **many('stalk', stalk, (1, 2, 3), -17),
    **many('bell', bell, (1, 2, 3), -12.5),
    **many('whistle', whistle, (1, 2, 3), -15.5),
    **many('tins', tins, (1, 2, 3), -16.5),
    **many('trap_set', trap_set, (1, 2), -20.5),
    **many('trap_rattle', trap_rattle, (1, 2), -17),
    **many('safe_dial', safe_dial, (1, 2, 3), -23),
    'safe_open': lambda: save('safe_open', safe_open(), -16),
    **many('safe_locked', safe_locked, (1, 2, 3), -20),
    **many('saw_jam', saw_jam, (1, 2), -14),
    **many('saw_free', saw_free, (1, 2), -16.5),
    **many('choke', choke, (1, 2), -17.5),
    **many('scratch', scratch, (1, 2, 3), -15),
    **many('radio_voice', radio_voice, (1, 2, 3), -18.5),
    **many('listen', listen, (1, 2), -23.5),
    'listen_loop': lambda: save('listen_loop', listen_loop(), -25, True),
    **many('work_new', work_new, (1, 2), -23),
    **many('work_done', work_done, (1, 2), -21),
    **many('work_failed', work_failed, (1, 2), -21),
    **many('strap', strap, (1, 2, 3), -22),
    **many('ravens_up', ravens_up, (1, 2, 3), -16)
}
