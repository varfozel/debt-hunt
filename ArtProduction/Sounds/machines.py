"""Engines, blades, current, horns. Everything turns: events are placed by the angle of a shaft, not by a clock."""
from dsp import *
from wolf import thud


# steady state of a loop
def twice(fn, x):
    return fn(np.concatenate([x, x]))[len(x):]


def ring(x, f, t60, amp, wrap):
    return twice(lambda v: modes(v, f, t60, amp), x) if wrap else modes(x, f, t60, amp)


def cv(x, h, wrap):
    return convw(x, h) if wrap else conv(x, h)[:len(x)]


def train(n, at, amp, wrap):
    y = np.zeros(n+2)
    p = np.asarray(at)*SR
    i = np.floor(p).astype(int)
    f = p-i
    if wrap:
        np.add.at(y, i % n, amp*(1-f))
        np.add.at(y, (i+1) % n, amp*f)
    else:
        ok = (i >= 0) & (i < n)
        np.add.at(y, i[ok], (amp*(1-f))[ok])
        np.add.at(y, i[ok]+1, (amp*f)[ok])
    return y[:n]


def motor(T, rpm, r, cyl=6, wrap=False, load=1., swing=.12, miss=.01, L=3., muffle=420, g=-.62, knock=.5, hissy=.25,
    tick=.12, fan=.15, blades=6, block=(410, 760, 1130, 1640, 2280, 3150, 4300), ringt=.035, gains=None, slack=.012):
    n = N(T)
    rv = arr(rpm, n)/60
    rev = np.cumsum(rv)/SR
    if wrap:
        rev *= max(2, round(rev[-1]/2)*2)/rev[-1]
    t = np.arange(n)/SR
    iv = 2./cyl
    k = np.arange(int(rev[-1]/iv+.5 if wrap else rev[-1]/iv))
    m = len(k)
    gains = np.asarray(gains if gains is not None else 1+.16*r.standard_normal(cyl))
    off = slack*r.standard_normal(cyl)
    at = np.interp(np.maximum((k+off[k % cyl]+slack*.6*r.standard_normal(m))*iv, 0), rev, t)
    ld = np.interp(at, t, arr(load, n))
    a = gains[k % cyl]*(1+swing*r.standard_normal(m))*(r.random(m) > miss)*ld
    th = np.arange(N(.06))/SR
    pulse = (1-np.exp(-th/.0011))*np.exp(-th/.0065)-.33*np.exp(-((th-.0135)/.0045)**2)
    imp = train(n, at, a, wrap)
    push = cv(imp, pulse, wrap)
    gas = white(n, r)*cv(imp, np.exp(-th/.011), wrap)
    gas = bp(gas, 260, 2600, 1, wrap)
    ex = push+hissy*gas
    d = 2*L/480*SR
    ex = twice(lambda v: pipe(v, d, g, 950), ex) if wrap else pipe(ex, d, g, 950)
    ex = kr(lp(ex, muffle, 2, wrap)+.12*lp(ex, muffle*3.5, 1, wrap))*np.sqrt((push**2).mean()
        +1e-12)/np.sqrt((push**2).mean()+1e-9)
    b = np.asarray(block)*(1+.02*r.standard_normal(len(block)))
    hit = train(n, at+.0012, a*(1+.35*r.standard_normal(m))*(ld > .3), wrap)
    kn = ring(hit, b, ringt*(400/b)**.45, (b/b[0])**-.35*r.uniform(.6, 1.2, len(b)), wrap)
    kn = kn*.7+.3*bp(white(n, r)*cv(hit, np.exp(-th/.004), wrap), 700, 5200, 1, wrap)
    kv = np.arange(int(rev[-1]*cyl+.5 if wrap else rev[-1]*cyl))
    vo = .16*r.standard_normal(2*cyl)
    va = r.uniform(.3, 1, 2*cyl)
    vt = np.interp((kv+.5+vo[kv % (2*cyl)])/cyl, rev, t)
    tk = ring(train(n, vt, va[kv % (2*cyl)]*(1+.3*r.standard_normal(len(kv))), wrap), [2450, 3700, 5300, 7400],
        [.012, .009, .006, .004], [1, .8, .5, .25], wrap)
    wind = shaped(n, r, [(40, -30), (160, -3), (420, 0), (1300, -9), (5000, -30)])*(1
        +.3*np.sin(2*np.pi*rev*blades))*(rv/rv.max())**1.5
    return ex+knock*kr(kn)*np.sqrt(ld.mean() if m else 0)+tick*kr(tk)*(rv/rv.max())+fan*wind, rev, at, a


def engine():
    r = rng(800)
    T = 14.4
    n = N(T)
    rpm = 636*(1+.011*wander(n, .55, r, True)+.004*wander(n, 2.4, r, True))
    x, rev, at, a = motor(T, rpm, r, 6, True, knock=.42, tick=.13, fan=.16, L=3.1, muffle=360,
        gains=[1.05, .8, 1.12, .92, 1.0, .74], swing=.14, miss=.015)
    lf = lp(x, 90, 2, True)
    lf /= lf.std()
    rat = np.clip(lf-1.25, 0, 2)*white(n, r)
    rat = ring(rat, [318, 505, 742, 1180, 1790], [.05, .04, .03, .02, .015], [1, .9, .7, .4, .25], True)
    x = x+.10*kr(rat)*np.clip(1+.6*wander(n, .5, r, True), .1, 2)
    x = peq(x, 64, 3, .9, True)
    x = shelf(x, 3000, -4, wrap=True)
    ir = np.r_[1, np.zeros(N(.45)-1)]+.16*room(r, .45, .2)
    return convw(drive(kr(x)*.24, 1.5, .1), ir)


def engine_start(hummy=.06, chuff=.75):
    r = rng(801)
    T = 6.
    n = N(T)
    t = np.arange(n)/SR
    rpm = curve([(0, 1), (.14, 5), (.3, 175), (.8, 205), (1.5, 196), (2.02, 230), (2.16, 520), (2.55, 1120),
        (3.0, 960), (3.6, 700), (4.2, 625), (T, 640)], n)*np.exp(.055*wander(n, 1.7, r)+.03*wander(n, 6, r))
    ld = curve([(0, .07), (1.98, .07), (2.06, 1.1), (2.5, 1.45), (3.2, 1.1), (T, .95)], n, kind='lin')
    for c in (1.18, 1.52, 1.78, 1.86):
        ld += 1.0*np.exp(-((t-c)/.028)**2)
    x, rev, at, a = motor(T, rpm, r, 6, load=ld, knock=.42, tick=.1, fan=.12, L=3.1, muffle=400,
        gains=[1.05, .8, 1.12, .92, 1.0, .74], swing=.18, miss=.05)
    x = kr(x)
    comp = np.clip(np.sin(2*np.pi*rev*3), 0, 1)
    sp = curve([(0, 0), (.12, 0), (.3, .9), (.7, 1), (2.03, 1.02), (2.12, 1.35), (2.2, 1.4), (2.75, .25), (3.2, 0),
        (T, 0)], n)*np.exp(.05*wander(n, 3, r)+.03*wander(n, 11, r))*(1-.27*comp**1.5*(t < 2.1))
    ga = curve([(0, 0), (.13, 0), (.2, 1), (2.05, .9), (2.16, .42), (2.6, .10), (3.1, 0), (T, 0)],
        n)*(1-.76*comp*(t < 2.1))
    # tooth on tooth, no two alike, inside an iron bell
    ph = np.cumsum(sp*418)/SR
    kk = np.arange(1, int(ph[-1]))
    at = np.interp(kk+.10*r.standard_normal(len(kk)), ph, t)
    mesh = train(n, at, (1+.55*r.standard_normal(len(kk)))*(1+.5*(kk % 11 == 0)), False)
    from foley import dense, board
    w = kr(modes(mesh, *dense(board(r, 390, 3600, 11, .05, -.15, .022), r, 60, .4)))*(1
        -hummy)+hummy*kr(sum(np.sin(2*np.pi*ph*h+h)*g for h, g in ((.5, .35), (1, 1), (2, .8), (3, .55), (4.03, .4),
        (5, .25)))*np.exp(.5*lp(white(n, r), 160, 1)*4))
    w = w*ga+.45*kr(bp(white(n, r), 380, 3600, 1))*ga*np.exp(.3*wander(n, 30, r))
    w = drive(kr(w)*.4, 2., .15)
    w = peq(lp(w, 3800, 1), 760, 3, 1.)
    y = x*.72*np.interp(t, [0, .1, .3, 2.0, 2.1, T], [0, 0, chuff, chuff, 1, .9])+kr(w)*.40
    c = np.zeros(N(.3))
    c[0] = 1
    clunk = modes(c, [190, 420, 980, 1850, 3100], [.09, .06, .05, .03, .02], [1, .9, .7, .5, .3])
    put(y, k1(clunk), .10, .55)
    put(y, k1(clunk), 2.17, .25)
    y = drive(y*.3, 1.4, .08)
    y = shelf(peq(y, 64, 3, .9), 3200, -3)
    q = engine()[:n]
    q = q/np.sqrt((q**2).mean())*np.sqrt((y[N(3.4):N(4.6)]**2).mean())
    m = np.clip((t-2.9)/1.1, 0, 1)
    y = y*np.cos(m*np.pi/2)+q*np.sin(m*np.pi/2)
    return fade(wet(y, forest(r, .1, 1.4), .06)[:N(T)], .001, 1.6)


def small(T, rpm, r, **k):
    return motor(T, rpm, r, 1, L=.42, muffle=780, g=-.5, block=(620, 1040, 1580, 2350, 3400, 4800), ringt=.022,
        hissy=.35, blades=11, **k)


def generator():
    r = rng(810)
    T = 12.8
    n = N(T)
    rpm = 3000*(1+.007*wander(n, .8, r, True)+.004*wander(n, 3, r, True))
    x, rev, at, a = small(T, rpm, r, wrap=True, knock=.36, tick=.16, fan=.22, swing=.17, miss=.004, slack=.01)
    hum = sum(np.sin(2*np.pi*rev*h+h*h)*g for h, g in ((1, .5), (2, 1), (4, .35), (6, .3), (12, .12)))
    lf = kr(lp(x, 120, 2, True))
    rat = ring(np.clip(lf-1.1, 0, 2)*white(n, r), [840, 1330, 2120, 3260], [.03, .025, .018, .012], [1, .8, .6, .3],
        True)
    x = kr(x)+.10*hum+.16*kr(rat)*np.clip(1+.5*wander(n, .7, r, True), .2, 2)
    x = shelf(peq(x, 105, 2.5, .9, True), 3500, -3, wrap=True)
    return convw(drive(x*.26, 1.5, .1), np.r_[1, np.zeros(N(.35)-1)]+.14*room(r, .35, .16))


_G = {}


def running():
    if 'g' not in _G:
        _G['g'] = generator()
    return _G['g']


def generator_start():
    """two pulls that catch nothing, a third that does. The end is the running loop, so the two join without a step"""
    r = rng(811)
    T = 6.4
    n = N(T)
    t = np.arange(n)/SR
    rpm = curve([(0, 1), (.10, 30), (.24, 620), (.40, 430), (.62, 40), (.95, 10), (1.05, 40), (1.18, 700),
        (1.36, 520), (1.6, 90), (1.95, 20), (2.03, 60), (2.15, 820), (2.3, 1150), (2.62, 2500), (2.95, 3380),
        (3.3, 2850), (3.7, 3060), (T, 3000)], n)
    ld = np.interp(t, [0, 2.12, 2.16, 2.3, 2.6, 3.0, 3.4, T], [0, 0, .7, .7, 1.2, 1.3, 1, 1])*(1
        -.75*((t > 2.32) & (t < 2.38)))
    x, rev, at, a = small(T, rpm, r, load=ld, knock=.36, tick=.26, fan=.30, swing=.25, miss=.05)
    y = x/(np.sqrt((x[N(3):]**2).mean())+1e-9)*.8
    # the piston pushes air through a cold muffler
    piston = np.clip(np.sin(2*np.pi*rev), 0, 1)**4*(t < 2.2)*np.clip(rpm/600, 0, 1)
    y += .24*bp(white(n, r), 130, 700, 1)*np.minimum(lp(piston, 22, 1)*2, 1.)
    for s, g in ((.06, .8), (1.02, .9), (1.99, 1.)):  # the cord: ratchet speeds up and stops
        d = .36
        m = N(d)
        f = curve([(0, 40), (.09, 260), (.22, 330), (d, 60)], m)
        ph = np.cumsum(f)/SR
        e = curve([(0, 0), (.09, 1), (.24, .8), (d, 0)], m)
        z = bp(white(m, r), 900, 4800, 1)*(.25+np.clip(np.cos(2*np.pi*ph), 0, 1)**3)*e
        put(y, k1(z), s, .60*g)
        from foley import blow, rod
        put(y, blow(r, rod(r, 520, 6, .06), .003, .15), s+d+.02, .07*g)
    y = shelf(peq(drive(y*.27, 1.5, .1), 105, 2.5, .9), 3500, -3)
    q = running()[:n]
    q = q/(np.sqrt((q**2).mean()))*np.sqrt((y[N(3.4):N(4.6)]**2).mean())
    m = np.clip((t-2.9)/.8, 0, 1)
    y = y*np.cos(m*np.pi/2)+q*np.sin(m*np.pi/2)
    return fade(wet(y, forest(r, .05, 1.2), .05)[:n], .001, 1.5)


def generator_stop():
    """fuel tap shut: it runs on what is left, coughs once and winds down"""
    r = rng(812)
    T = 3.3
    n = N(T)
    t = np.arange(n)/SR
    rpm = curve([(0, 3000), (.55, 2950), (.95, 1900), (1.45, 850), (1.85, 340), (2.1, 90), (2.3, 2), (T, 1)], n)
    ld = np.interp(t, [0, .5, .6, 1.3, 2.0, 2.2, T], [1, 1, .14, .04, .0, 0, 0])
    x, rev, at, a = small(T, rpm, r, load=ld, knock=.36, tick=.32, fan=.45, swing=.2, miss=.02)
    y = x/(np.sqrt((x[:N(.5)]**2).mean())+1e-9)*.8
    whir = bp(white(n, r), 350, 2600, 1)*(.4+np.clip(np.sin(2*np.pi*rev*2), 0, 1)**2)*(rpm/3000)**1.2*np.clip((t
        -.5)/.2, 0, 1)
    y += .55*whir
    from foley import blow, rod
    put(y, blow(r, rod(r, 480, 6, .1), .002, .2), .30, .10)
    # hot tin settles
    for k in range(7):
        c = np.zeros(N(.1))
        c[0] = 1
        put(y, k1(modes(c, [r.uniform(2600, 5200), r.uniform(5400, 7800)], [.03, .02], [1, .4])),
            2.3+r.uniform(0, .8), r.uniform(.03, .08))
    y = shelf(peq(drive(y*.27, 1.5, .1), 105, 2.5, .9), 3500, -3)
    q = running()[N(5):N(5)+n]
    q = q/np.sqrt((q**2).mean())*np.sqrt((y[:N(.5)]**2).mean())
    m = np.clip((t-.25)/.3, 0, 1)
    y = q*np.cos(m*np.pi/2)+y*np.sin(m*np.pi/2)
    return fade(wet(y, forest(r, .05, 1.2), .07)[:N(T)], .001, .4)


def horn(i):
    """two steel membranes that hit their stops: a flat, hard spectrum, a third that was never tuned, a tired battery"""
    r = rng(820+i)
    f1, f2 = ((318, 396), (311, 389))[i-1]
    blasts = (((.02, .8), (1.15, 1.6)), ((.02, .45), (.72, .85)))[i-1]
    T = blasts[-1][0]+blasts[-1][1]+.05
    n = N(T)
    y = np.zeros(n)
    for s, d in blasts:
        m = N(d+.05)
        t = np.arange(m)/SR
        sag = 1-.012*(1-np.exp(-t/.5))
        e = np.clip(t/.012, 0, 1)**.5*np.where(t < d, 1, np.exp(-(t-d)/.012))*(1+.03*wander(m, 9, r))
        z = np.zeros(m)
        for f, g in ((f1, 1.), (f2, .9)):
            c = f*sag*(1-.10*np.exp(-t/.02))*np.exp(.0016*wander(m, 7, r))
            ph = np.cumsum(c)/SR+r.random()
            w = np.sin(2*np.pi*ph)+.28*np.sin(4*np.pi*ph+.7)
            hit = np.diff(np.clip(6*(w-.35), -.2, 1), prepend=0)*6+.25*np.tanh(3*w)
            z += g*hit*(1+.05*r.standard_normal(m))
        z = .30*z+sum(g*svf(z, f, q, 'bp') for f, q, g in ((760, 2.5, .5), (1650, 3, .9), (2450, 4, 1.2),
            (3300, 4, .8)))
        put(y, drive(k1(z)*e, 2.4, .1), s)
    y = lp(hp(y, 260, 2), 5200, 2)
    y = np.concatenate([y, np.zeros(N(2.6))])
    y = wet(y, forest(r, .35, 2.4), .20)[:len(y)]
    return fade(echo(y, [(.47, .10, 1500), (.98, .06, 1000), (1.72, .03, 700)])[:N(T+2.4)], .002, .9)


def saw():
    r = rng(830)
    T = 17.6
    n = N(T)
    t = np.arange(n)/SR
    cut = np.zeros(n)
    for s, d in ((.9, 6.3), (9.7, 6.7)):
        m = N(d)
        e = curve([(0, 0), (.18, .8), (.5, 1), (d-.5, .95), (d-.08, .7), (d, 0)], m)
        kn = np.ones(m)
        [np.multiply(kn, 1+r.uniform(.2, .5)*np.exp(-((np.arange(m)/SR-c)/.12)**2), kn)
            for c in r.uniform(.8, d-.8, 3)]
        put(cut, e*kn, s)
    sp = lp(12.4*(1-.17*np.minimum(cut, 1.4)), 2.2, 1, True)*(1+.004*wander(n, 1.5, r, True))
    rev = np.cumsum(sp)/SR
    rev *= round(rev[-1])/rev[-1]
    teeth = 54
    ph = 2*np.pi*rev*teeth
    wob = 1+.32*np.cos(2*np.pi*rev)+.14*np.cos(4*np.pi*rev+1)
    shank = np.clip(np.cos(ph), 0, 1)**2
    idle = .12*np.sin(ph)+.08*np.sin(2*ph+.6)+.03*np.sin(3*ph)
    idle = idle*(.6+.25*wander(n, 2, r, True)*.4)+.6*shaped(n, r, [(200, -25), (700, -6), (1500, 0), (3200, -5),
        (9000, -24)])*(1+.3*np.cos(2*np.pi*rev))
    bite = shaped(n, r, [(90, -26), (300, -12), (900, -3), (2400, 0), (5200, -1), (12000, -14)])*(.30+1.5*shank)*wob
    ex = train(n, np.interp(np.arange(int(rev[-1]*teeth))/teeth, rev, t), 1+.7*r.standard_normal(int(rev[-1]*teeth)),
        True)*cut
    b = np.array([318, 662, 1140, 1735, 2460, 3290, 4210])
    sing = ring(ex, b, .035+0*b, [.4, .6, .9, 1, .9, .6, .35], True)
    tone = drive((.9*np.sin(ph)+.6*np.sin(2*ph+.4)+.4*np.sin(3*ph+1))*cut*wob*.5, 1.6)
    eng, *_ = motor(T, 1480*(1-.05*np.minimum(cut, 1.2)), r, 4, True, load=.8+.5*cut, knock=.25, tick=.08, fan=.1,
        L=2.2, muffle=420)
    tz = np.diff(np.clip(np.sin(ph), -.2, 1)**3, prepend=0)*22
    tear = np.exp(.55*lp(white(n, r), 90, 1)*5)*np.exp(.25*wander(n, 7, r, True))
    chips = kr(train(n, np.sort(r.random(int(420*T)))*T, r.pareto(1.8, int(420*T)).clip(0, 8), True))
    chips = kr(ring(chips, np.array([900, 1500, 2400, 3600, 5200]), [.012, .009, .006, .004, .003],
        [1, 1, .8, .6, .4], True))
    x = .36*idle*(1-.5*np.minimum(cut, 1))+1.5*bite*cut*tear+.05*tone+.10*tz*(.35
        +cut)*wob+.20*kr(sing)*np.minimum(cut, 1.3)+.42*chips*cut+.24*kr(eng)
    for s in (7.35, 16.6):  # board drops on the rollers
        for q, g in ((0, 1), (.21, .5), (.36, .28)):
            c = np.zeros(N(.4))
            c[:N(.002)] = 1
            put(x, k1(modes(c, [205, 420, 690, 1130, 1700], [.12, .09, .07, .05, .03], [1, .9, .8, .5, .3])), s+q,
                .9*g, True)
    car = shaped(n, r, [(30, -10), (90, 0), (260, -8), (900, -26)])*np.clip(np.interp(t,
        [0, .5, .9, 7.2, 8.8, 9.7, 16.4, 17.2, T], [1, 1, .4, .4, 1.2, .4, .4, 1, 1]), 0,
        2)*(1+.4*wander(n, 6, r, True))
    x += .13*car
    return convw(drive(x*.3, 1.3, .06), np.r_[1, np.zeros(N(.9)-1)]+.3*forest(r, .2, .9))


def creak(T, rate, r, f, t60, amp, env=None, jit=.09, soft=0., crowd=60):
    """wood or iron that sticks and slips: the slower it moves the more single ticks are heard"""
    n = N(T)
    rv = arr(rate, n)
    ph = np.cumsum(rv)/SR
    k = np.arange(1, int(ph[-1]))
    at = np.interp(k+jit*r.standard_normal(len(k)), ph, np.arange(n)/SR)
    gap = 1/np.interp(at, np.arange(n)/SR, rv)
    a = (gap/gap.mean())**.35*np.exp(.45*r.standard_normal(len(k)))
    if env is not None:
        a = a*np.interp(at, np.arange(n)/SR, env)
    x = train(n, at, a, False)
    x = x-.55*np.concatenate([[0], x[:-1]])
    x = lp(x, soft, 1) if soft else x
    from foley import dense
    y = modes(x, *dense((f, np.broadcast_to(t60, np.shape(f)), amp), r, crowd))
    e = conv(np.abs(x), np.exp(-np.arange(N(.012))/(SR*.0016)))[:n]
    return y/(y.std()+1e-9)+.35*kr(bp(white(n, r), 700, 6500, 1)*e)


def leavesw(n, r, rate, lo, hi, env):
    T = n/SR
    k = r.poisson(rate*T)
    at = r.random(k)*T
    return pings(n, at, lo*(hi/lo)**r.random(k), r.uniform(.0004, .0025, k),
        env[np.minimum((at*SR).astype(int), n-1)]*r.pareto(2.2, k).clip(0, 5), ph=r.random(k)*6.28, wrap=True)


def cart():
    r = rng(840)
    P = 1.72
    T = P*7
    n = N(T)
    y = np.zeros(n)
    dirt = shaped(n, r, [(28, -12), (70, 0), (190, -4), (600, -16), (2500, -30), (8000, -44)])*np.exp(.35*wander(n, 5,
        r, True))
    y += .035*dirt+.07*kr(leavesw(n, r, 260, 500, 3600, np.exp(.5*wander(n, 4, r, True))))
    for q in range(7):
        for ph, f0, g in ((.10, 1., 1.), (.63, 1.32, .7)):
            from foley import squeal
            d = r.uniform(.42, .62)
            s = (q+ph+r.uniform(-.02, .02))*P
            m = N(d)
            f = f0*curve([(0, 105), (d*.45, r.uniform(215, 265)), (d*.8, 190), (d, 120)], m)
            e = np.hanning(m)**.6*np.clip(1+.35*wander(m, 8, r), .1, 2)
            c = squeal(d, r, f, e, .55)
            put(y, c, s, 1.15*g*r.uniform(.6, 1.1), True)
        for j in range(5):  # loose boards and the hub
            from foley import blow, board
            put(y, blow(r, board(r, 150*r.uniform(.8, 1.3), 2600, 12, .06, -.35, .16), .0025, .25), (q+r.random())*P,
                r.uniform(.12, .5), True)
    k = r.poisson(34*T)
    y += pings(n, r.random(k)*T, r.uniform(700, 4200, k), r.uniform(.0004, .003, k), r.pareto(1.9, k).clip(0, 6)*.10,
        wrap=True)
    return convw(y, np.r_[1, np.zeros(N(.5)-1)]+.15*forest(r, .0, .5))


# --- current ---------------------------------------------------------------------------------------
def spark(r, g=1., dur=.0012):
    """an electric snap: air torn open, a click with a short hot tail"""
    n = N(.02)
    x = np.zeros(n)
    x[0] = 1
    x[1] = -.7
    return g*k1(x*.8+hp(white(n, r), 1500, 1)*np.exp(-np.arange(n)/(dur*SR))+lp(white(n, r), 1100,
        1)*np.exp(-np.arange(n)/(.0022*SR))*.4)


def arc(T, r, env, rate=100., rag=.35, loose=1.):
    """a burning arc strikes anew on every half wave of the mains: a hundred torn bursts a second, never twice the same"""
    n = N(T)
    e = arr(env, n)*np.exp(.35*wander(n, 26, r))
    ph = np.cumsum(rate*np.exp(.004*wander(n, 9, r)))/SR
    k = np.floor(ph).astype(int)
    q = ph-k
    m = k[-1]+2
    on = np.clip(r.normal(.30, .14*loose, m), .02, .8)[k]
    big = np.exp(.5*loose*r.standard_normal(m))[k]*(r.random(m) > .06*loose)[k]
    u = q-on
    b = np.where(u > 0, np.exp(-u/.16)*(1-np.exp(-u/.012)), 0)*big
    hot = hp(white(n, r), 900, 1)
    mid = bp(white(n, r), 350, 2600, 1)
    y = (hot+.8*mid)*b*e
    st = np.zeros(n)
    j = np.where((u[1:] > 0) & (u[:-1] <= 0))[0]
    st[j] = (big*e)[j]*r.choice([-1, 1], len(j))
    return k1(kr(y)+.45*kr(st)*loose**.5+(.25+.5*(1-loose))*kr(drive(np.sin(2*np.pi*ph), 5)*e))


def wire(r, f, T=1.4, g=1.):
    n = N(T)
    x = np.zeros(n)
    x[:N(.004)] = np.hanning(N(.004))
    h = np.arange(1, 15)
    fr = f*h*np.sqrt(1+.0006*h*h)
    return g*k1(modes(x, fr, 1.3/h**.6, 1/h**.55*r.uniform(.5, 1.2, 14)))


def zap(i, loose=.4):
    r = rng(850+i)
    T = 2.0
    n = N(T)
    y = np.zeros(n)
    d = (.62, .45, .85)[i-1]
    e = curve([(0, 1), (d*.5, .8), (d, .45), (d+.10, 0), (T, 0)], n)
    put(y, arc(T, r, e, loose=loose), .006, 1.)
    c = np.zeros(N(.2))
    c[0] = 1
    put(y, spark(r, 1.5, .004), 0)
    put(y, lp(k1(modes(c, [58, 97, 160], [.14, .1, .06], [1, .8, .5])), 400, 1), 0, .45)
    for f, s in ((82, 0), (109, .012), (146, .02)):
        put(y, wire(r, f*r.uniform(.97, 1.03), 1.6), s, .05)
    k = 60
    at = .1+r.gamma(1.4, .28, k)
    y += pings(n, at, r.uniform(2500, 9000, k), r.uniform(.0003, .0016, k), .22*r.random(k)**2*np.exp(-at*1.2))
    return fade(wet(drive(k1(y), 5.), forest(r, .1, 1.4), .15)[:N(T+.3)], .0004, .5)


def crackle_short(i):
    r = rng(860+i)
    n = N(.42)
    y = np.zeros(n)
    t = .002
    for j in range((1, 3, 2, 5, 4)[i-1]):
        put(y, spark(r, r.uniform(.35, 1), r.uniform(.0004, .0018)), t)
        t += r.choice([.01, .01, .02, .03, .05])*r.uniform(.95, 1.05)
    e = np.exp(-np.arange(n)/(SR*.05))
    b = np.arange(n)/SR
    y += .55*arc(.42, r, curve([(0, 1), ((.05, .12, .08, .2, .15)[i-1], .8), ((.05, .12, .08, .2, .15)[i-1]+.03, 0),
        (.42, 0)], n))
    return fade(hp(y, 160, 1), .0003, .12)


def crackle():
    """a live fence at rest: the hum has edges, wet insulators hiss with it, now and then one snaps"""
    r = rng(870)
    T = 9.
    n = N(T)
    t = np.arange(n)/SR
    w = np.sin(2*np.pi*50*t)
    buzz = np.diff(np.clip(np.abs(w), .12, .9), prepend=.12)
    hum = sum(np.sin(2*np.pi*100*h*t+h*h)*g for h, g in enumerate((1, .8, .7, .45, .5, .3, .28, .2, .15), 1))
    cor = bp(white(n, r), 1800, 9000, 1, True)*np.clip(np.abs(w)-.55, 0, 1)*np.exp(.5*wander(n, 2, r, True))
    y = .032*kr(hum)*(1+.12*wander(n, 6, r, True))+.05*kr(buzz)+.16*kr(cor)
    for k in range(30):
        s = r.random()*T
        for j in range(r.integers(1, 7)):
            put(y, spark(r, r.pareto(2)*.22+.06, r.uniform(.0004, .0014)), s+j*.01, 1, True)
    return y


def spear(i, loose=.4):
    r = rng(880+i)
    T = 1.35
    n = N(T)
    d = (.48, .38, .60)[i-1]
    e = curve([(0, 1.), (.05, .9), (d*.6, .55), (d, .18), (d+.2, .03), (T, 0)], n)
    y = 1.*arc(T, r, e, (118, 132, 104)[i-1], .8, loose)
    put(y, spark(r, 1.8, .005), 0)
    c = np.zeros(N(.3))
    c[0] = 1
    put(y, k1(modes(c, [72, 128, 214], [.12, .08, .05], [1, .7, .4])), 0, .5)
    f = curve([(0, 3100), (.25, 1700), (.8, 620), (T, 380)], n)
    y += .012*np.sin(2*np.pi*np.cumsum(f)/SR)*curve([(0, 0), (.05, 1), (.5, .35), (1.1, 0), (T, 0)], n)
    k = 45
    at = d*.6+r.gamma(1.3, .16, k)
    y += pings(n, at, r.uniform(2500, 8800, k), r.uniform(.0003, .0014, k), .25*r.random(k)**2)
    return fade(wet(drive(k1(y), 5.), forest(r, .1, 1.2), .13)[:N(T+.25)], .0004, .4)


def defib():
    r = rng(890)
    T = 2.0
    n = N(T)
    t = np.arange(n)/SR
    f = curve([(0, 520), (.2, 1100), (.5, 2150), (.62, 2350), (T, 2400)], n)*np.exp(.004*wander(n, 9, r))
    ph = 2*np.pi*np.cumsum(f)/SR
    a = curve([(0, 0), (.08, .5), (.45, 1), (.60, .9), (.63, 0), (T, 0)], n)
    y = .10*a*(np.sin(ph)+.35*np.sin(2*ph)+.2*np.sin(3.01*ph))*(1+.25*np.sin(2*np.pi*100*t))
    y += .03*a*hp(white(n, r), 3000, 1)
    c = np.zeros(N(.35))
    c[0] = 1
    put(y, k1(modes(c, [1350, 2700, 4300], [.014, .01, .007], [1, .8, .5])), .60, .35)
    put(y, spark(r, 1.2, .006), .66)
    put(y, k1(modes(c, [48, 83, 141, 230], [.24, .15, .09, .06], [1, .9, .55, .3])), .66, 1.25)
    m = N(.5)
    jolt = bp(white(m, r), 220, 3200, 1)*curve([(0, 0), (.02, 1), (.09, .4), (.2, .12), (.5, 0)], m)
    put(y, k1(jolt), .668, .42)
    put(y, arc(.12, r, np.linspace(1, .1, N(.12)), 100), .66, .35)
    put(y, thud(r, 66, .14), .92, .32)
    return fade(wet(drive(y*.8, 1.5), room(r, .4, .25), .10)[:n], .002, .4)


def flare():
    r = rng(895)
    T = 8.3
    n = N(T)
    e = curve([(0, 0), (.12, 0), (.17, .7), (.3, 1.25), (.75, .85), (1.4, .68), (6.2, .62), (7.4, .35), (T, 0)],
        n)*np.exp(.30*wander(n, 31, r)+.22*wander(n, 9, r)+.1*wander(n, 2.2, r))
    h = shaped(n, r, [(120, -30), (450, -14), (1500, -6), (3600, 0), (7000, 0), (14000, -8)])
    lowr = shaped(n, r, [(30, -10), (75, 0), (240, -4), (700, -22)])*np.exp(.5*wander(n, 17, r))
    y = e*(h*.62+.26*lowr)
    k = r.poisson(70*T)
    at = .2+r.random(k)*(T-.6)
    y += pings(n, at, r.uniform(900, 5200, k), r.uniform(.0006, .004, k),
        r.pareto(1.7, k).clip(0, 8)*.22*np.interp(at, np.arange(n)/SR, e))
    m = N(.13)
    put(y, k1(bp(white(m, r), 1400, 7500, 1)*np.linspace(.3, 1, m)*(1+.8*np.clip(wander(m, 120, r), -1, 2))), .01, .6)
    c = np.zeros(N(.3))
    c[0] = 1
    put(y, k1(modes(c, [90, 150], [.12, .08], [1, .6])), .17, .7)
    return fade(drive(y*.35, 1.4), .001, .8)


def pour(fizz=.30, gulp=1.):
    """a canister tipped into a tank: air climbs in through the neck in gulps, the tank sings higher while it fills"""
    r = rng(898)
    T = 4.6
    n = N(T)
    t = np.arange(n)/SR
    flow = curve([(0, 0), (.32, 0), (.52, 1), (3.6, .9), (3.95, .3), (4.25, 0), (T, 0)], n)
    at = [.42]
    while at[-1] < 3.75:
        at.append(at[-1]+r.uniform(.23, .36)*(1+.10*at[-1]/3))
    at = np.array(at[:-1])
    m = len(at)
    surge = np.zeros(n)
    for a in at:
        put(surge, curve([(0, 0), (.07, 1), (.17, .5), (.36, 0)], N(.36)), a, r.uniform(.6, 1.)*.8)
    lvl = flow*(.45+.55*np.minimum(surge, 1.3))*np.exp(.12*wander(n, 9, r))
    y = gulp*pings(n, at, r.uniform(118, 172, m), r.uniform(.022, .036, m), r.uniform(.5, 1., m)*.42,
        r.uniform(350, 900, m), rise=.010)+gulp*pings(n, at+.045, r.uniform(210, 320, m), r.uniform(.014, .024, m),
        r.uniform(.4, 1., m)*.30, r.uniform(700, 1800, m), rise=.006)
    # big bubbles sing low and long, small ones hiss
    for rate, lo, span, g in ((520, 380, 3.2, .34), (1500, 850, 4.2, .15)):
        k = r.poisson(rate*T)
        b = r.random(k)*T
        fb = lo*span**(r.random(k)**1.3)
        y += pings(n, b, fb, 1/fb*r.uniform(2.5, 7, k), g*r.pareto(2.1, k).clip(0, 4)*np.interp(b, t, lvl),
            fb*r.uniform(1.5, 7, k), r.random(k)*6.28, rise=.0014)
    y += fizz*lvl*shaped(n, r, [(180, -20), (600, -3), (1400, 0), (3600, -8), (9000, -24)])
    full = np.interp(t, [.4, 3.9], [240, 610])
    y = y+.55*svf(y, full, 3.2, 'bp')+.2*svf(y, full*2.7, 3, 'bp')
    c = np.zeros(N(.3))
    c[:N(.004)] = np.hanning(N(.004))
    tin = lambda s, g: put(y, k1(modes(c, r.uniform(.95, 1.05)*np.array([165, 285, 510, 870]), [.05, .04, .03, .02],
        [1, .8, .5, .3])), s, g)
    q = np.abs(y).max()
    tin(.10, .16*q)
    tin(4.30, .13*q)
    return fade(wet(y, room(r, .4, .22), .14)[:n], .001, .15)


def lamp(i):
    r = rng(900+i)
    T = 2.1
    n = N(T)
    y = np.zeros(n)
    m = N(.2)
    put(y, k1(bp(white(m, r), 1700, 8000, 1)*curve([(0, .1), (.05, .5), (.13, 1), (.2, .2)],
        m)*np.clip(1+.7*wander(m, 150, r), .1, 3)), .02, .5)
    q = N(.75)
    e = curve([(0, 0), (.04, 1), (.14, .55), (.4, .22), (.75, 0)], q)
    put(y, k1(shaped(q, r, [(60, -14), (180, -2), (700, 0), (2600, -4), (9000, -16)])*e*np.exp(.25*wander(q, 22, r))),
        .15, .75)
    w = N(.6)
    put(y, k1(lp(white(w, r), 170, 2)*curve([(0, 0), (.05, 1), (.2, .35), (.6, 0)], w)), .92+.05*i, .5)
    c = np.zeros(N(.5))
    c[0] = 1
    for s, g in ((1.22, 1), (1.29+.02*i, .35)):
        put(y, k1(modes(c, r.uniform(.97, 1.03)*np.array([1720, 2890, 4380, 6120]), [.16, .13, .09, .06],
            [1, .7, .45, .2])), s, .16*g)
        put(y, k1(modes(c, [640, 1370, 2210], [.04, .03, .02], [1, .7, .4])), s, .13*g)
    y += .05*shaped(n, r, [(60, 0), (300, -8), (2000, -24)])*curve([(0, 0), (.9, 0), (1.2, 1), (1.7, .5), (T, 0)],
        n)*np.exp(.4*wander(n, 12, r))
    return fade(wet(y, room(r, .3, .2), .1)[:n], .001, .3)


TABLE = {
    **many('horn', horn, (1, 2), -13),
    'engine': lambda: save('engine', engine(), -19, True),
    'engine_start': lambda: save('engine_start', engine_start(), -16.5),
    'generator': lambda: save('generator', generator(), -20, True),
    'generator_start': lambda: save('generator_start', generator_start(), -17.5),
    'generator_stop': lambda: save('generator_stop', generator_stop(), -18.5),
    'saw': lambda: save('saw', saw(), -17, True),
    'cart': lambda: save('cart', cart(), -22, True),
    **many('zap', zap, (1, 2, 3), -12),
    **many('crackle_short', crackle_short, (1, 2, 3, 4, 5), -21),
    'crackle': lambda: save('crackle', crackle(), -30, True),
    **many('spear', spear, (1, 2, 3), -12),
    'defib': lambda: save('defib', defib(), -13),
    'flare': lambda: save('flare', flare(), -16),
    'pour': lambda: save('pour', pour(), -21),
    **many('lamp', lamp, (1, 2), -23)
}
