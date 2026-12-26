"""The werewolf. Main voice: vocal tract of a large canine; under it a second, lower throat that is not quite an animal."""
from dsp import *


def body(x, low=3., mid=0., air=0.):
    """size: chest below, less boxiness, a little edge"""
    x = peq(x, 95, low, .7)
    x = peq(x, 520, mid, .8)
    return shelf(x, 3800, air)


def growl(T, f, r, rough=.7, jaw=.2, tongue=.45, amp=1., breath=.12, flutter=.35, rate=23, L=.36, rd=.8, wetness=1.,
    top=2600):
    """slow irregular pulses through a long throat, tongue and lips flutter on top"""
    n = N(T)
    w = np.exp(.05*wander(n, 2.5, r)+.03*wander(n, 9, r))
    ar = muzzle(mov(jaw, T, r, .22, 3.5), .0, throat=5.5*np.exp(.12*wander(400, 3, r, sr=400/T)),
        tongue=mov(tongue, T, r, .18, 5), tpos=np.clip(.63+.045*wander(400, 2.5, r, sr=400/T), .5, .78))
    x = voice(arr(f, n)*w, amp, ar, L, r, rd=rd, rough=rough, breath=breath, jit=.03, shim=.1, per=.45, mod=1.7)
    ph = np.cumsum(rate*np.exp(.22*wander(n, 4, r)))/SR
    fl = 1-flutter*(.5+.5*np.sin(2*np.pi*ph+1.2*np.sin(2*np.pi*ph)))**1.5
    x = lp(x*fl, top, 1)
    x = lp(x, top*2.2, 2)
    e = follow(x, .004, .03)
    return x+spit(n, e, 26*wetness, r)*np.abs(x).max()*.16


def throat(f, a, r, L=.32, jaw=(.12, .25, .18), tongue=.35, rough=.8, breath=.3, airlp=4500, low=.3, grit=.45,
    rate=24, top=6000, rd=.6, gain=1.8, th=7.):
    """the animal: folds that never settle, air that tears with every pulse, and an octave below it a second voice that comes and goes"""
    n = len(f)
    T = n/SR
    F = 400
    ro = np.clip(rough+.3*wander(n, 4, r), .1, .98)
    sh = lambda: muzzle(mov(jaw, T, r, .16, 5), 0, throat=th*np.exp(.15*wander(F, 4, r, sr=F/T)),
        tongue=mov(tongue, T, r, .5, 4), tpos=np.clip(.62+.08*wander(F, 3, r, sr=F/T), .45, .8), tube=2.2)
    f = f*np.exp(.05*wander(n, 7, r))
    x = voice(f, a, sh(), L, r, rd=rd, rough=ro, breath=breath, jit=.03, shim=.14, per=.4, mod=1.7, airlp=airlp,
        hiss=.05*breath)
    y = voice(f*.5*np.exp(.03*wander(n, 6, r)), a, sh(), L*1.08, r, rd=rd*1.3, rough=np.clip(ro+.1, 0, .98),
        breath=breath, jit=.05, shim=.2, per=.45, mod=1.7, airlp=airlp) if low else 0
    ph = np.cumsum(rate*np.exp(.35*wander(n, 7, r)))/SR
    am = 1-grit*(.5+.5*np.cos(2*np.pi*ph+.9*np.sin(2*np.pi*ph)))**1.3
    z = (kr(x)+(low*kr(y) if low else 0))*am
    return lp(lp(drive(z*.2, gain, .12), top, 1), 11000, 2)


def pant(a, r, jaw=(.3, .8, .6, .3), L=.34, low=180, top=3600):
    """the breath that leaves with a roar"""
    return lp(air(a, muzzle(list(jaw), 0, tongue=.25, throat=5.5), L, r, low), top, 1)


def level(x, want, k=.8, win=.06):
    """a singer keeps the volume he wants while the pitch crosses his resonances"""
    e = np.sqrt(np.maximum(lp(x*x, 1/win/3, 1), 1e-12))
    w = np.asarray(want)+1e-3
    g = (w/w.max())/(e/e.max()+.02)
    return x*np.clip(g/np.median(g), .15, 5)**k


# --- the howl --------------------------------------------------------------------------------------
# pitch as a share of the highest note. The voice breaks upward once, holds nothing for long, and falls into the trees
FORM = dict(y=lambda T: [(0, .42), (.25, .60), (.6, .66), (.65, .98), (1.1, 1.), (1.9, .93), (2.6, .87), (3.1, .89),
    (.66*T, .76), (.8*T, .60), (T, .36)], d=lambda T: [(0, .44), (.08, .58), (.22, .86), (.38, .99), (.55, 1.),
    (1.1, .93), (1.8, .89), (2.3, .91), (2.9, .845), (.60*T, .80), (.72*T, .70), (.84*T, .56), (.94*T, .44),
    (T, .36)], z=lambda T: [(0, .40), (.30, .52), (.9, .58), (1.02, .63), (1.07, .93), (1.4, 1.), (2.1, .95),
    (2.8, .90), (3.5, .93), (.62*T, .84), (.74*T, .70), (.86*T, .54), (T, .36)])
HOWL = {1: dict(form='y', f=500, T=5.2, rd=1.6, L=.23, under=0, rev=.3, dr=1, seed=9601),
    2: dict(form='d', f=455, T=6.6, rd=2.2, L=.265, under=0, rev=.60, dr=.3, seed=9602),
    3: dict(form='y', f=580, T=5.2, rd=1.6, L=.23, under=.16, rev=.3, dr=1, seed=9601)}


def drift(n, r, k=1.):
    """pitch that lives: slow and large, fast and tiny, no single rate a machine could have"""
    return np.exp(k*(.011*wander(n, .7, r)+.006*wander(n, 1.7, r)+.0035*wander(n, 4, r)+.0022*wander(n, 9, r)
        +.0013*wander(n, 21, r)))


def howl(i, dry=False, **o):
    p = dict(dict(lips=(.5, .7, .85, .8, .9), br=.09, am=.12, end=.6), **HOWL[i])
    p.update(o)
    r = rng(p['seed'])
    T, rd, am = p['T'], p['rd'], p['am']
    n = N(T)
    t = np.arange(n)/SR
    fr = p['f']*curve(FORM[p['form']](T), n, log=True)*drift(n, r, p['dr'])
    a = curve([(0, .12), (.10, .6), (.35, 1), (1.2, .92), (T*.5, .82), (T*.72, .58), (T*.88, .28), (T, 0)],
        n)*np.exp(am*wander(n, 3, r)+.5*am*wander(n, 9, r))
    ro = np.clip(.05+.5*np.exp(-t/.10)+p['end']*np.clip((t-T+1.4)/1.4, 0, 1)**1.5+.10*np.clip(wander(n, 1.2, r)-.8, 0,
        1), 0, .85)
    x = voice(fr, a, muzzle(mov(.22, T, r, .2, 1.5), list(p['lips']), throat=6), p['L'], r,
        rd=curve([(0, rd*.8), (T*.3, rd), (T, rd*1.35)], n), rough=ro, breath=p['br']+.10*(1-np.clip(a, 0, 1)),
        jit=.006, shim=.06, per=.2, mod=1.2, hiss=.01, airlp=2600)
    y = kr(level(x, a, .5))
    if p['under']:  # the other throat: an octave below, human in its vowels
        u = voice(fr/2*np.exp(.010*wander(n, 1.7, r)), a,
            mouth([(0, 'u', 1), (.15, 'o', 1.2), (.5, 'a', .8), (1, 'u', 1)]), .23, r, rd=1.2,
            rough=np.clip(ro+.12, 0, 1), breath=.05, jit=.012, shim=.09)
        y = y+p['under']*kr(lp(u, 1300, 2))
    y = fade(y, .02, .1)
    if dry:
        return y
    y = wet(np.concatenate([y, zeros(2.8)]), forest(r, .5, 2.6), p['rev'])[:N(T+2.8)]
    y = echo(y, [(.62, .10, 1300), (1.38, .07, 850), (2.12, .04, 600)])[:N(T+2.8)]
    return fade(y, 0, 1.2)


# --- roars and growls ------------------------------------------------------------------------------
# The settings that a sound classifier took for a big dog. pace: the same throat, only larger and slower or smaller and quicker
OPEN = dict(L=.29, jaw=(.15, .7, 1, .9, .5, .2), tongue=.12, rough=.15, breath=.12, airlp=2600, low=0, grit=.15,
    rate=33, top=2600, rd=.7, gain=1.5)
ROAR = {1: dict(k=dict(rough=.15, low=.5)),
    2: dict(k=dict(rough=.4), pace=1.13, surge=[(0, 1), (.72, 1), (.86, .42), (1.02, 1.), (9, 1)]),
    3: dict(k=dict(rough=.4, low=.5, L=.22), pace=.86, surge=[(0, .55), (.5, .75), (1.0, 1.), (9, 1)])}


def roar(i, **o):
    """it opens the jaw slowly, holds it, and lets go"""
    p = dict(dict(lo=110, hi=175, T=2.4, seed=9601, pace=1., surge=None, k={}), **ROAR[i])
    p.update(o)
    r = rng(p['seed'])
    T, lo, hi = p['T'], p['lo'], p['hi']
    n = N(T)
    f = curve([(0, lo), (.25, hi*.86), (.6, hi), (1.1, hi*.95), (1.7, (lo+hi)/2), (T, lo*.8)], n, log=True)
    a = curve([(0, 0), (.18, .55), (.5, 1), (1.2, .92), (1.8, .5), (T, 0)], n)*np.exp(.10*wander(n, 5, r))
    y = kr(throat(f, a, r, **{**OPEN, **p['k']}))
    if p['pace'] != 1:
        y = speed(y, p['pace'])
    if p['surge']:
        y = y*np.interp(np.arange(len(y))/SR, *zip(*p['surge']))
    return fade(wet(np.concatenate([body(y, 3, 0, 0), zeros(1.4)]), forest(r, .15, 1.8), .16)[:N(T/p['pace']+1.4)],
        .004, .8)


GROWL = {1: dict(), 2: dict(k=dict(L=.37), pace=1.16, shape=[(0, 1), (.9, 1), (1.45, .45), (2.0, 0)]),
    3: dict(weight=.25, pace=.87, shape=[(0, .5), (.9, .6), (1.7, 1), (3, 1)]),
    4: dict(hi=105, k=dict(breath=.1, rough=.6), shape=[(0, 1), (.75, .95), (1.0, .25), (1.2, .9), (3, 1)])}


def growl_wolf(i, **o):
    """behind closed teeth, from the chest. One throat, four moods"""
    p = dict(dict(hi=160, T=2.4, seed=9201, weight=.0, k={}, pace=1., shape=None), **GROWL[i])
    p.update(o)
    r = rng(p['seed'])
    T = p['T']
    n = N(T)
    f = p['hi']*np.exp(.12*wander(n, 1.2, r))
    a = curve([(0, 0), (.25, .8), (1.2, 1), (1.9, .7), (T, 0)], n)*np.exp(.16*wander(n, 4, r))
    y = kr(throat(f, a, r, **{**dict(jaw=(.12, .25, .18)), **p['k']}))
    if p['weight']:
        y = y+p['weight']*kr(lp(growl(T, 52*np.exp(.1*wander(n, 2, r)), r, .8, .15, .5, a, .2, .4, 19, wetness=0),
            260, 2))
    y = body(y, 2.5, 0, 0)+spit(n, a, 14, r)*.25
    if p['pace'] != 1:
        y = speed(y, p['pace'])
    if p['shape']:
        y = y*np.interp(np.arange(len(y))/SR, *zip(*p['shape']))
    return fade(wet(y, room(r, .35, .16), .1)[:int(len(y)+N(.2))], .01, .12)


SNARL = {1: dict(T=.92, hi=300, f=[(0, .62), (.10, .74), (.30, .96), (.42, 1.), (.62, .74), (.92, .45)],
    a=[(0, .1), (.05, .7), (.3, .85), (.42, 1), (.6, .7), (.75, .25), (.92, 0)], shut=.60, seed=9681, kind='B'),
    2: dict(T=.74, hi=340, f=[(0, .7), (.05, .95), (.2, 1.), (.42, .8), (.74, .5)],
    a=[(0, .15), (.03, 1), (.25, .95), (.45, .6), (.6, .2), (.74, 0)], shut=.44, seed=9682, k=dict(rough=.55)),
    3: dict(T=.92, hi=300, f=[(0, .62), (.10, .74), (.30, .96), (.42, 1.), (.62, .74), (.92, .45)],
    a=[(0, .1), (.05, .7), (.3, .85), (.42, 1), (.6, .7), (.75, .25), (.92, 0)], shut=.60, seed=9686, kind='B',
    pace=.84)}


def teeth(r, g=1.):
    n = N(.09)
    x = np.zeros(n)
    x[:3] = [1, -.6, .2]
    y = modes(x, r.normal([1450, 2350, 3700, 5200, 7100], 90), [.018, .014, .01, .007, .005], [1, .9, .7, .5, .3])
    return g*y/np.abs(y).max()


def snarl(i, **o):
    """a growl that lunges, and the teeth meet"""
    p = dict(dict(k={}, tee=.55, kind='A', pace=1.), **SNARL[i])
    p.update(o)
    kind = p['kind']
    r = rng(p['seed'])
    T = p['T']
    n = N(T)
    s = p['shut']
    f = p['hi']*curve(p['f'], n, log=True)*np.exp(.04*wander(n, 9, r))
    a = curve(p['a'], n)*np.exp(.16*wander(n, 12, r))
    y = 0
    open_ = dict(jaw=[.12, .3, .55, .25, .1])
    if kind in 'AC':
        y = y+kr(throat(f, a, r, **{**dict(jaw=(.12, .22, .34, .16, .1)), **p['k']}))
    if kind in 'BC':
        y = y+.8*kr(throat(f, a, r, **{**OPEN, **open_, **(p['k'] if kind == 'B' else {})}))
    y = body(k1(y+.2*kr(pant(a**1.5, r))), 2, 0, 0)+spit(n, a, 60, r, 1200, 5200)*.06
    y = speed(y, p['pace']) if p['pace'] != 1 else y
    T, s = T/p['pace'], s/p['pace']
    y = np.concatenate([y, zeros(.5)])
    for d, g in ((0, 1.), (.013+.01*r.random(), .6)):
        put(y, teeth(r), s+d, g*p['tee'])
    return fade(wet(y, forest(r, .1, 1.), .10)[:N(T+.45)], .003, .3)


def yelp(r, peak, end, d, jaw=.9, rd=.8, L=.2, rough=.12):
    n = N(d)
    f = curve([(0, peak*.66), (d*.14, peak*.97), (d*.34, peak), (d*.62, peak*.8), (d, end)], n,
        log=True)*np.exp(.014*wander(n, 9, r))
    a = curve([(0, 0), (d*.08, 1), (d*.5, .8), (d*.8, .3), (d, 0)], n)
    return k1(voice(f, a, muzzle([jaw*.6, jaw, jaw*.4], .05, throat=5), L, r, rd=rd, rough=rough, breath=.07,
        jit=.012, shim=.07, airlp=5000))


STUN = {1: dict(cry=[(1100, 540, .17), (980, 520, .15), (900, 470, .19)], gap=.05, g0=172, G=1.3, seed=9691,
    k=dict(jaw=(.12, .25, .18), breath=.4)), 2: dict(cry=[(1180, 560, .24), (930, 430, .20)], gap=.06, g0=185, G=1.1,
    seed=9692, gl=.42, wait=.16), 3: dict(cry=[(960, 520, .14), (1080, 560, .15), (1000, 500, .14), (860, 420, .22)],
    gap=.045, g0=150, G=1.5, seed=9693)}


def stun(i, **o):
    """it hurts, and then it is angry about it"""
    p = dict(dict(gl=.85, L=.2, rd=.8, k={}, wait=0.), **STUN[i])
    p.update(o)
    r = rng(p['seed'])
    y = zeros(4.)
    t = .01
    for j, (pk, e, d) in enumerate(p['cry']):
        put(y, yelp(r, pk, e, d, L=p['L'], rd=p['rd']), t, .9**j)
        t += d+p['gap']*r.uniform(.7, 1.4)
    t += p['wait']-.06
    T = p['G']
    n = N(T)
    f = p['g0']*curve([(0, .86), (.25, 1.08), (T*.7, .92), (T, .7)], n, log=True)*np.exp(.09*wander(n, 1.5, r))
    a = curve([(0, 0), (.14, .9), (.4, 1), (T*.65, .7), (T, 0)], n)*np.exp(.16*wander(n, 4, r))
    put(y, k1(body(throat(f, a, r, **{**dict(jaw=(.12, .3, .24, .15)), **p['k']}), 2.5, 0, 0)), t, p['gl'])
    t += T
    return fade(wet(y, forest(r, .12, 1.4), .15)[:N(t+.8)], .002, .5)


def puff(T, r, up, jaw=.35, tone=0., L=.34, shape=None, sharp=.35):
    """one breath through the same throat. up: drawn in (thinner, higher) or let out"""
    n = N(T)
    e = shape if shape is not None else curve([(0, 0), (T*sharp, 1), (T*.72, .62), (T, 0)], n)
    e = e**1.3*np.exp(.12*wander(n, 14, r))
    y = air(e, muzzle([jaw*.6, jaw, jaw*.7], 0, tongue=.6 if up else .3, tpos=.72 if up else .55, throat=4.5),
        L*(.93 if up else 1), r, 260 if up else 130)
    y = lp(lp(y, 3300 if up else 2300, 1), 7000, 2)
    y /= np.abs(y).max()+1e-9
    if tone:
        g = growl(T, curve([(0, 40), (T*.4, 52), (T, 36)], n), r, .85, .15, .5, e, .1, .3, 19)
        y = y+tone*g/np.abs(g).max()
    return y


def wolf_breath():
    r = rng(610)
    T = 8.4
    y = zeros(T)
    t = 0.
    for k in range(6):
        a, b = r.uniform(.42, .52), r.uniform(.58, .72)
        put(y, puff(a, r, True, .4), t, r.uniform(.42, .55), True)
        put(y, puff(b, r, False, .5, tone=r.uniform(.55, .95)), t+a+.03, r.uniform(.85, 1.05), True)
        t += T/6*(1+.04*(r.random()-.5)) if k < 5 else 0
    y += spit(len(y), follow(y, .01, .1), 7, r)*.12
    return convw(y, room(r, .3, .12)*.12+np.r_[1, np.zeros(N(.3)-1)])


def wolf_sniff(i):
    r = rng(620+i)
    y = zeros(2.)
    t = .02
    k = [5, 3, 6][i-1]
    for j in range(k):
        d = r.uniform(.10, .17)
        n = N(d)
        e = curve([(0, 0), (d*.25, 1), (d*.7, .7), (d, 0)], n)*np.exp(.2*wander(n, 30, r))
        z = white(n, r)*e
        s = 1+.12*r.normal()
        z = svf(z, 1050*s, 2.2, 'bp')*.7+svf(z, 2900*s, 3, 'bp')*.8+svf(z, 5200*s, 2.5, 'bp')*.35+hp(z, 3000)*.06
        put(y, z, t, r.uniform(.6, 1))
        put(y, modes(np.r_[1., np.zeros(N(.05))], [140, 230], [.03, .02], [.05, .03]), t, 1)
        t += d+r.uniform(.05, .11)
    out = puff(.5, r, False, .1, tone=.5, sharp=.12)
    put(y, lp(out, 1900, 1), t+.08, .5*np.abs(y).max())
    return fade(y[:N(t+.62)], .002, .05)


def wolf_sleep():
    r = rng(630)
    T = 13.2
    y = zeros(T)
    for k in range(3):
        t = k*T/3+r.uniform(0, .1)
        n = N(1.55)
        e = curve([(0, 0), (.5, .7), (1.1, 1), (1.4, .5), (1.55, 0)], n)
        inn = puff(1.55, r, True, .12, shape=e)
        ph = np.cumsum(24*np.exp(.12*wander(n, 3, r)))/SR
        rat = (.5+.5*np.cos(2*np.pi*ph))**4
        put(y, lp(inn*(.45+.8*rat*e), 2300, 1), t, .5, True)
        d = 1.95
        m = N(d)
        e = curve([(0, 0), (.25, 1), (.9, .6), (d, 0)], m)
        g = growl(d, curve([(0, 41), (.5, 46), (d, 33)], m), r, .6, .08, .55, e, .22, .3, 14, wetness=.15)
        put(y, lp(puff(d, r, False, .15, shape=e), 1300, 1), t+1.72, .55, True)
        put(y, g/np.abs(g).max(), t+1.72, .5, True)
    y = peq(y, 110, 4, .8, wrap=True)
    return convw(y, room(r, .4, .2)*.16+np.r_[1, np.zeros(N(.4)-1)])


def leaves(T, r, rate, lo=1800, hi=8000, env=None):
    """dry litter: hundreds of tiny snaps"""
    n = N(T)
    e = env if env is not None else np.ones(n)
    k = r.poisson(rate*T)
    at = np.sort(r.random(k))*T
    w = e[np.minimum((at*SR).astype(int), n-1)]
    return pings(n, at, lo*(hi/lo)**r.random(k), r.uniform(.0002, .0016, k), w*r.pareto(1.8, k).clip(0, 6)*.3,
        ph=r.random(k)*6.28)


def step_wolf(i, slow=.66, claws=1.):
    """pads first, then the toes: a dull push into the litter. The grain of the ground is the CC0 boot, slowed to the weight of a bear"""
    from nature import record
    r = rng(640+i)
    y = zeros(.75)
    roll = r.uniform(.045, .07)
    for t, g, src in ((.004, 1., 'Stone'), (.004+roll, .75, 'Grass')):
        x = fade(record(src+str(int(r.integers(0, 6)))), 0, .09)
        x = lp(x, 1100, 1) if src == 'Stone' else x
        x = speed(x/np.abs(x).max(), slow*r.uniform(.94, 1.06))
        put(y, lp(x, 4200, 1), t, g*.75)
    put(y, thud(r, r.uniform(47, 55), .13), .006, .85)
    put(y, thud(r, r.uniform(66, 80), .09), .006+roll, .5)
    n = N(.5)
    e = curve([(0, .2), (.015, 1), (.08, .5), (.2, .18), (.5, 0)], n)
    put(y, k1(lp(white(n, r)*e*np.clip(1+.5*wander(n, 30, r), .1, 2), 900, 1)), .003, .28)
    put(y, k1(leaves(.5, r, 150, 700, 4200, e)), .01, .16)
    for t in np.sort(r.uniform(.0, .04, 3)):
        put(y, modes(np.r_[1., -.5, np.zeros(N(.03))], r.normal([2300, 3500, 5100], 250), [.007, .005, .003],
            [1, .6, .3]), roll+t, r.uniform(.03, .07)*claws)
    m = N(.12)
    put(y, k1(bp(white(m, r), 900, 3800, 1)*np.hanning(m)*np.clip(1+.7*wander(m, 60, r), 0, 3)),
        roll+.10+.04*r.random(), .06*claws)
    return fade(y[:N(.62)], .001, .18)


def thud(r, f=48, d=.35, g=1.):
    n = N(d+.4)
    x = np.zeros(n)
    k = N(.03)
    x[:k] = np.hanning(k)
    y = modes(x, [f, f*1.63, f*2.4, f*3.7], [d, d*.6, d*.4, d*.25], [1, .7, .4, .25])
    y /= np.abs(y).max()
    y += lp(white(n, r), 500, 2)*expdec(n, .14)*.9
    return g*y/np.abs(y).max()


def wolf_death(seed=9661, hi=600, g0=165):
    """it cries once like a dog, tries to rise, and the breath goes out of it"""
    r = rng(seed)
    T = 7.2
    y = zeros(T+.8)
    d = 1.55
    n = N(d)
    f = hi*curve([(0, .62), (.09, .93), (.22, 1.), (.5, .92), (.85, .84), (1.2, .62), (d, .40)], n, log=True)*drift(n,
        r, .8)
    a = curve([(0, 0), (.06, 1), (.5, .9), (1., .6), (d, 0)], n)*np.exp(.10*wander(n, 6, r))
    x = voice(f, a, muzzle([.5, .8, .5, .25], [.1, .3, .6], throat=6), .24, r, rd=curve([(0, 1.), (d, 2.2)], n),
        rough=np.clip(.12+.5*np.clip((np.arange(n)/SR-.7)/.8, 0, 1), 0, .8), breath=.10, jit=.01, shim=.07, per=.25,
        airlp=3000)
    put(y, k1(x), .01, .85)
    d = 2.1
    n = N(d)
    f = g0*curve([(0, .92), (.4, 1.12), (.95, .8), (1.3, .92), (d, .46)], n, log=True)*np.exp(.10*wander(n, 1.5, r))
    a = curve([(0, 0), (.22, 1), (.7, .75), (.95, .25), (1.25, .7), (1.7, .3), (d, 0)], n)*np.exp(.18*wander(n, 4, r))
    put(y, k1(body(throat(f, a, r, jaw=(.2, .35, .2, .25, .1), breath=.4), 3, 0, 0)), 1.42, .72)
    put(y, thud(r, 44, .4), 3.72, .80)
    put(y, thud(r, 60, .25), 4.0, .42)
    put(y, k1(leaves(1.1, r, 500, 900, 6500, curve([(0, 1), (.2, .5), (.5, .25), (1.1, 0)], N(1.1)))), 3.71, .22)
    d = 1.9
    n = N(d)
    e = curve([(0, 0), (.45, .9), (.8, .7), (1.3, .25), (d, 0)], n)**1.3
    out = pant(e, r, (.3, .35, .3), low=120, top=1500)
    g = growl(d, curve([(0, 48), (.5, 40), (d, 24)], n), r, .9, .2, .5, e, .25, .3, 12, wetness=3)
    put(y, k1(out)*.8+k1(lp(g, 900, 1))*.7, 4.75, .24)
    return fade(wet(y, forest(r, .2, 1.8), .18)[:N(T+.6)], .004, .7)


TABLE = {
    **many('howl', howl, (1, 2, 3), -14),
    **many('roar', roar, (1, 2, 3), -10.5),
    **many('growl_wolf', growl_wolf, (1, 2, 3, 4), -16),
    **many('snarl', snarl, (1, 2, 3), -11),
    **many('stun', stun, (1, 2, 3), -11.5),
    'wolf_breath': lambda: save('wolf_breath', wolf_breath(), -24, True),
    **many('wolf_sniff', wolf_sniff, (1, 2, 3), -23),
    'wolf_sleep': lambda: save('wolf_sleep', wolf_sleep(), -25, True),
    **many('step_wolf', step_wolf, (1, 2, 3, 4), -17),
    'wolf_death': lambda: save('wolf_death', wolf_death(), -13)
}
