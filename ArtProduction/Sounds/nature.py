"""Fire, water, wind, thunder, the night, what breaks in it, and boots on six kinds of ground."""
from dsp import *
from wolf import thud, leaves
from machines import creak
from foley import board, blow, crack, plank, dense


def record(name):
    """a CC0 recording from Assets/Audio/Field, one channel, at our rate"""
    x, sr = read_wav(os.path.join(AUDIO, 'Field', name+'.wav'))
    x = x.mean(1)
    return signal.resample_poly(x, 441, sr//100) if sr != SR else x


def stereo(a, b):
    return np.stack([a, b], 1)


def loopf(fn, x, *a):
    return fn(np.concatenate([x, x]), *[np.concatenate([v, v]) if np.ndim(v) else v for v in a])[len(x):]


def pan(x, p):
    """-1 left, 1 right, with the tiny delay of a head"""
    a = (p+1)*np.pi/4
    d = int(abs(p)*.0006*SR)
    y = np.zeros((len(x)+d, 2))
    l, q = (d, 0) if p > 0 else (0, d)
    y[l:l+len(x), 0] = x*np.cos(a)
    y[q:q+len(x), 1] = x*np.sin(a)
    return y*1.2


# --- fire ------------------------------------------------------------------------------------------
def flames(n, r, puff_, roar, hiss):
    """flicker: a pool of hot gas sheds two vortices a second, everything above it follows"""
    fl = np.exp(np.clip(.27*wander(n, puff_, r, True)+.20*wander(n, puff_*3.1, r, True), -1, .75))
    lo = shaped(n, r, [(22, -20), (48, -3), (95, 0), (230, -7), (600, -19), (1500, -34)])
    mid = shaped(n, r, [(200, -24), (520, -4), (1100, 0), (2600, -6), (7000, -18), (14000, -34)])
    return roar*lo*fl*(1+.35*wander(n, 11, r, True))+hiss*mid*fl**1.6*np.exp(.3*wander(n, 17, r, True))


def snaps(n, r, rate, lo=700, hi=9500, power=1.55, wrap=True):
    """sap boils and bursts: rare and loud, or many and small, never in time"""
    T = n/SR
    burst = np.exp(1.1*wander(n, .7, r, wrap))
    k = r.poisson(rate*T*3)
    at = r.random(k)*T
    keep = r.random(k) < burst[np.minimum((at*SR).astype(int), n-1)]/(3*burst.mean())
    at = at[keep]
    k = len(at)
    a = r.pareto(power, k).clip(0, 24)
    f = lo*(hi/lo)**r.random(k)
    y = pings(n, at, f, r.uniform(.00025, .0022, k), a*.3, ph=r.random(k)*6.28, wrap=wrap)
    return y+pings(n, at+r.uniform(0, .0012, k), f*r.uniform(.3, .6, k), r.uniform(.001, .004, k), a*.13,
        ph=r.random(k)*6.28, wrap=wrap)


def fire():
    r = rng(1200)
    T = 19.
    n = N(T)
    real = np.concatenate([record('Hearth')]*2)[N(3):]
    m = N(1.)
    w = np.linspace(0, 1, m)
    q = real[:n].copy()
    q[:m] = q[:m]*np.sqrt(w)+real[n:n+m]*np.sqrt(1-w)
    q = shelf(hp(q, 170, 2, True), 1500, 7, wrap=True)
    y = .13*kr(q)+.17*k1(flames(n, r, 1.9, 1., .30))+.85*k1(snaps(n, r, 15, 600, 7500, 1.35))
    for j in range(8):
        put(y, crack(r, r.uniform(420, 900), 6500, .25, r.uniform(.003, .012), r.integers(3, 8), .06, .5),
            r.random()*T, r.uniform(.25, .7), True)
    # a log settles, sparks
    for s in (6.1, 14.8):
        put(y, blow(r, board(r, 150, 1800, 10, .08), .006, .4), s, .20, True)
        put(y, k1(leaves(1.2, r, 160, 900, 8000, np.exp(-np.arange(N(1.2))/SR*3))), s+.02, .30, True)
    return convw(y, np.r_[1, np.zeros(N(.5)-1)]+.10*forest(r, 0, .5))


def hearth():
    r = rng(1210)
    x = record('Hearth')
    n = len(x)
    x = hp(x, 95, 2, True)
    x = peq(x, 150, -9, .8, True)
    x = shelf(x, 1200, 8, wrap=True)
    t = np.arange(n)/SR
    dr = shaped(n, r, [(35, -16), (62, 0), (92, -3), (180, -14), (500, -34)])*np.exp(.4*wander(n, .5, r, True))
    iron = board(r, 175, 2600, 11, .035, -.3, .12)
    s = snaps(n, r, 8, 500, 5200)
    y = kr(x)+.32*dr+1.6*k1(s)*4+.5*k1(modes(np.concatenate([s, s]), *iron)[n:])*4
    return convw(y, np.r_[1, np.zeros(N(.4)-1)]+.2*room(r, .4, .22))


# --- water -----------------------------------------------------------------------------------------
def drops(n, r, rate, lo, hi, tau, power, gust=None, chirp=0.):
    T = n/SR
    k = r.poisson(rate*T)
    at = r.random(k)*T
    a = r.pareto(power, k).clip(0, 9)*.3
    if gust is not None:
        a = a*gust[(at*SR).astype(int) % n]
    f = lo*(hi/lo)**r.random(k)
    return pings(n, at, f, r.uniform(*tau, k), a, f*chirp*r.random(k), r.random(k)*6.28, wrap=True)


def rain():
    r = rng(1220)
    T = 23.
    n = N(T)
    g = np.exp(.16*wander(n, .22, r, True)+.06*wander(n, 1.1, r, True))
    com = drops(n, r, 500, 1800, 9000, (.0001, .0006), 2.2, g)
    out = []
    for c in range(2):
        gc = g*np.exp(.10*wander(n, .3, r, True))
        y = drops(n, r, 2600, 1500, 11000, (.00008, .0005), 2.4, gc)+.5*com
        y = kr(y)+.75*gc*shaped(n, r, [(90, -26), (260, -14), (700, -5), (1800, 0), (5200, -3), (9500, -9),
            (16000, -20)])
        near = kr(drops(n, r, 46, 420, 1900, (.0008, .0035), 1.8, gc))*.30+kr(drops(n, r, 7, 900, 3300, (.003, .010),
            1.9, None, 6.))*.10
        low = shaped(n, r, [(50, -10), (140, 0), (420, -7), (1200, -26)])*gc*.17
        out.append(y+near+low)
    return shelf(np.stack(out, 1), 6000, -4, wrap=True)


def rain_roof(bed=.62, planks=1., drip=1.):
    """from under the planks: the rain outside comes through dull, and every heavy drop knocks on a board of its own"""
    r = rng(1230)
    x = rain()
    n = len(x)
    T = n/SR
    g = np.exp(.22*wander(n, .2, r, True)+.10*wander(n, .9, r, True))
    x = x/x.std()
    x = shelf(lp(x, 2300, 1, True), 260, 4, False, True)*g[:, None]
    out = x*bed
    hits = np.zeros((n, 2))
    for q in range(7):  # seven boards overhead, each with its place, its size and its own count of drops
        k = r.poisson(13*T)
        im = np.zeros(n)
        at = r.integers(0, n, k)
        np.add.at(im, at, (r.pareto(1.7, k).clip(0, 7)+.15)*g[at])
        im = conv(im, np.hanning(N(r.uniform(.0009, .0022))))[:n]
        d = modes(np.concatenate([im, im]), *dense(board(r, r.uniform(230, 520), 4200, 13, .11, -.25, .05), r, 55,
            .4))[n:]
        a = (r.uniform(-.9, .9)+1)*np.pi/4
        hits += (d/d.std()*r.uniform(.6, 1.1))[:, None]*np.array([np.cos(a), np.sin(a)])
    # the edge of the roof drips into a puddle
    out += planks*.50*hits/hits.std()
    k = r.poisson(5.5*T)
    at = r.random(k)*T
    fb = 420*4.2**r.random(k)
    for c in range(2):
        out[:, c] += drip*pings(n, at+c*.0004, fb, r.uniform(.006, .018, k),
            r.pareto(1.7, k).clip(0, 5)*.55*(1-.35*c), fb*r.uniform(3, 9, k), rise=.0012, wrap=True)
    ir = room(r, .5, .28)
    return np.stack([convw(out[:, c], np.r_[1, np.zeros(len(ir)-1)]+.25*ir) for c in range(2)], 1)


def thunder(i, seed=0):
    """A bent channel five kilometres long. Every piece of it cracks at the same moment, but the pieces are not equally far:
    the far ear hears them one after another, and the hills repeat it."""
    r = rng(1240+i+seed)
    away, T = ((1500, 14.), (2900, 15.), (4600, 14.))[i-1]
    p = np.array([away, 0., 0.])
    d = np.array([0, 0, 1.])
    pts = []
    loud_ = 1.
    big, left = d.copy(), 0.
    while p[2] < 4600:  # bends of a few hundred metres make the claps, small ones the rattle
        if left <= 0:
            left = r.uniform(120, 620)
            big = .9*r.standard_normal(3)+np.array([0, 0, .75])
            big[2] = abs(big[2])*.8+.12
            big /= np.linalg.norm(big)
            loud_ = np.exp(.8*r.standard_normal())
        st = r.uniform(7, 24)
        left -= st
        d = big+.42*r.standard_normal(3)
        d /= np.linalg.norm(d)
        p = p+d*st
        pts.append((*p, st*loud_, *d))
    flat = r.standard_normal(2)
    flat /= np.linalg.norm(flat)
    gone = 0.
    # inside the cloud the channel runs flat for kilometres: that is the long roll
    while gone < (3600, 4600, 4200)[i-1]:
        if left <= 0:
            left = r.uniform(150, 700)
            big = np.r_[flat+.9*r.standard_normal(2), .25*r.standard_normal()]
            big /= np.linalg.norm(big)
            loud_ = .75*np.exp(.9*r.standard_normal())
        st = r.uniform(9, 28)
        left -= st
        gone += st
        d = big+.45*r.standard_normal(3)
        d /= np.linalg.norm(d)
        p = p+d*st
        pts.append((*p, st*loud_, *d))
    for b in range(5):  # side branches
        q = np.array(pts[r.integers(20, len(pts)//2)][:3])
        d = r.standard_normal(3)*np.array([1, 1, .3])
        d /= np.linalg.norm(d)
        for _ in range(r.integers(15, 45)):
            st = r.uniform(8, 22)
            d = d+.5*r.standard_normal(3)
            d /= np.linalg.norm(d)
            q = q+d*st
            pts.append((*q, st*.5, *d))
    P = np.array(pts)
    D = np.linalg.norm(P[:, :3], axis=1)
    t = D/335
    side = np.maximum(1-((P[:, :3]*P[:, 4:7]).sum(1)/D)**2, .04)**1.5
    a = P[:, 3]*side/D**1.1
    a *= np.exp(.5*r.standard_normal(len(a)))
    t0 = t.min()
    n = N(T)
    y = np.zeros(n)
    # N waves of 3 to 40 ms, short ones from thin channel, long ones from the trunk
    cls = r.integers(0, 14, len(a))
    Ls = .003*(13**(np.arange(14)/13))
    for c in range(14):
        sel = cls == c
        im = np.zeros(n)
        q = ((t[sel]-t0+.02+np.abs(r.normal(0, (.02, .06, .11)[i-1], sel.sum())))*SR).astype(int)
        ok = q < n
        np.add.at(im, q[ok], a[sel][ok]*r.uniform(.5, 1.5, ok.sum()))
        L = N(Ls[c])
        w = np.linspace(1, -1, L)*np.hanning(L+2)[1:-1]**.3
        y += conv(im, w)[:n]*L**-.35
    air = np.abs(lp(np.abs(y), 14, 1))
    y = kr(y)+.55*kr(shaped(n, r, [(18, -10), (45, 0), (120, -2), (300, -7), (900, -15), (3000, -28)])*air)
    cut = (1900, 900, 520)[i-1]
    y = lp(lp(y, cut, 1), cut*2.2, 2)
    ir = tail(5., [3.2, 3.0, 2.4, 1.6, 1.0, .5, .3], [1, 1, 0, -5, -14, -26, -40], r, (120, 14), .15)
    y = kr(y)+(.62, .8, 1.)[i-1]*kr(conv(y, ir)[:n])
    y = y*np.exp(.38*wander(n, 2.3, r)+.22*wander(n, 6, r))
    y = drive(y*(.42, .36, .32)[i-1], 1.5)
    y = peq(y, 60, 2, .5)
    e = curve([(0, 1), (T-5, 1), (T, 0)], n)
    return fade(y*e, (.004, .10, .35)[i-1], 1.2)


# --- air -------------------------------------------------------------------------------------------
def gusts(n, r, rate=.12, depth=.62):
    g = wander(n, rate, r, True)+.45*wander(n, rate*2.7, r, True)
    return np.exp(depth*g)


def crown(n, r, g, lo=240, hi=900, q=.75):
    """one tree: the stronger the gust, the higher it sings"""
    z = white(n, r)
    c = np.clip(lo+(hi-lo)*(g/2.2), 120, 4200)
    return loopf(lambda x, k: svf(x, k, q, 'bp'), z, c)*g


def breeze():
    """pines: a low sea of air, needles hiss when a gust comes through, from left to right"""
    r = rng(1250)
    T = 36.
    n = N(T)
    G = gusts(n, r, .085, .72)
    y = np.zeros((n, 2))
    for j in range(7):
        lag = r.uniform(0, 2.6)
        p = -1+2*j/6
        g = np.roll(G, N(lag+1.1*(p+1)))*gusts(n, r, .25, .22)
        far = r.random()
        fl = np.exp(.22*wander(n, 1.4, r, True)+.12*wander(n, 4., r, True))
        x = crown(n, r, g*fl, 150+90*r.random(), 560+330*r.random(), 1.15)+.055*(1-far*.6)*crown(n, r, (g*fl)**1.6,
            1500, 3000, .7)
        a = (p+1)*np.pi/4
        y += x[:, None]*np.array([np.cos(a), np.sin(a)])*(1-.45*far)
    low = shaped(n, r, [(24, -8), (60, 0), (150, -5), (420, -24)])*np.roll(G, N(.6))**1.3
    y = y/y.std()+.55*low[:, None]*1.
    k = []
    for s in r.uniform(1, T-1, 5):
        d = r.uniform(.5, 1.3)
        m = N(d)
        k.append((s,
            k1(creak(d, curve([(0, 26), (d*.5, r.uniform(38, 60)), (d, 20)], m), r,
            np.array([190, 330, 510, 760, 1130])*r.uniform(.8, 1.2), [.07, .06, .05, .03, .02], [.7, 1, .8, .5, .3],
            np.hanning(m), .12)), r.uniform(-.8, .8)))
    for s, x, p in k:
        put(y, pan(lp(conv(x, forest(r, .6, 1.5)*.6), 1500, 1), p), s, 1.1, True)
    return shelf(y, 2500, -6, wrap=True)


def quiet_hum(x, n=8192, hop=1024):
    """a far machine whistles through the recording. What stands still for a second and a half and is thinner than its
    neighbours is taken down to them; birds move, so they stay. The recording is a loop and stays one"""
    from scipy.ndimage import median_filter, minimum_filter1d
    m = len(x)
    k = int(np.ceil(m/hop))
    y = np.concatenate([x[-n:], x, x[:2*n]])
    w = np.hanning(n+1)[:n]
    i = np.arange(k+n//hop+8)*hop
    i = i[i+n <= len(y)]
    F = np.fft.rfft(np.stack([y[a:a+n]*w for a in i]), axis=1)
    A = np.abs(F)
    t = median_filter(A, (65, 1), mode='reflect')
    f = median_filter(t, (1, 81), mode='reflect')
    g = np.clip(1.15*f/(t+1e-12), 0, 1)**1.35
    g = np.where(t > 1.5*f, g, 1.)
    g = minimum_filter1d(g, 5, axis=1)
    F = np.fft.irfft(F*g, n, axis=1)*w
    o, z = np.zeros(len(y)), np.zeros(len(y))
    for a, v in zip(i, F):
        o[a:a+n] += v
        z[a:a+n] += w*w
    return (o/np.maximum(z, 1e-3))[n:n+m]


def canopy():
    """the CC0 recording that was here before, made wide: the same forest seventeen seconds later in the other ear"""
    x = quiet_hum(record('Canopy'))
    n = len(x)
    x = hp(x, 120, 2, True)
    m = bp(x, 650, 3200, 2, True)
    e = follow(np.concatenate([np.abs(m)]*2), .03, .6)[n:]
    q = np.quantile(e, .85)
    g = np.minimum(1, (q/np.maximum(e, 1e-9))**.4)
    x = x-m*(1-g)
    a, b = x, np.roll(x, -N(17.3))
    r = rng(1260)
    air = [shaped(n, r, [(100, -14), (300, -2), (800, 0), (2500, -9), (7000, -26)])*gusts(n, r, .09, .3)*x.std()*.45
        for _ in range(2)]
    return stereo(a+.30*b+air[0], b+.30*a+air[1])


def night():
    """almost nothing: cold air, a far slope, something in the ground, a needle now and then"""
    r = rng(1270)
    T = 42.
    n = N(T)
    G = gusts(n, r, .05, .55)
    t = np.arange(n)/SR
    y = np.stack([.80*lp(crown(n, r, np.roll(G, N(d)), 170, 430, .9), 900, 1, True)*8+.55*G**.5*shaped(n, r,
        [(30, -16), (80, -2), (190, 0), (420, -9), (1200, -30), (5000, -52)]) for d in (0, 1.7)], 1)
    y /= y.std()
    y += .055*np.stack([shaped(n, r, [(1500, -30), (4500, -6), (9000, 0), (14000, -12)]) for _ in range(2)], 1)
    # two tones under hearing that rub against each other
    w = lambda c: round(c*T)/T
    slow = .5+.5*np.sin(2*np.pi*t*w(.024))
    y += .8*(.34*np.sin(2*np.pi*w(48.5)*t)*slow+.30*np.sin(2*np.pi*w(48.72)*t+1)*slow
        +.12*np.sin(2*np.pi*w(73.1)*t)*(1-slow))[:, None]
    for s in r.uniform(0, T, 26):
        x = k1(leaves(.05, r, 160, 1600, 7000)+1e-9*white(N(.05), r))
        put(y, pan(conv(x, forest(r, .2, .9)*.5+0)[:N(.9)], r.uniform(-1, 1)), s, r.uniform(.15, .6), True)
    return y


# --- what breaks and calls -------------------------------------------------------------------------
def branch(i):
    r = rng(1280+i)
    y = zeros(2.)
    far = (.15, .2, .15, .3, .25)[i-1]
    s = .004
    if i == 1:
        put(y, crack(r, 620, 7200, .2, .004, 6, .05), s, 1.)
        put(y, leaves(.5, r, 130, 1200, 7000, np.exp(-np.arange(N(.5))/SR*7)), s+.03, .5)
    if i == 2:
        for t, g in ((0, .6), (.16, 1.), (.21, .5)):
            put(y, crack(r, 520, 6200, .2, .006, 8, .05), s+t, g)
        put(y, leaves(.8, r, 260, 1100, 7500, np.hanning(N(.8))), .1, .7)
    if i == 3:  # as thick as an arm, and it falls
        put(y, crack(r, 260, 5200, .35, .03, 18, .035), s, 1.)
        put(y, crack(r, 300, 4200, .3, .05, 16, .04), s+.07, .75)
        for t, g in ((.55, .5), (.72, .3), (.95, .55)):
            put(y, blow(r, board(r, 170, 2400, 9, .05), .003, .3), t, g*.5)
            put(y, leaves(.35, r, 420, 900, 6000, np.exp(-np.arange(N(.35))/SR*9)), t, g)
    if i == 4:  # weight on a dry twig, twice, then nothing
        for t, g in ((0, .8), (.74, 1.)):
            put(y, crack(r, 700, 6500, .2, .012, 9, .06), s+t, g)
            put(y, leaves(.25, r, 700, 900, 6500, np.exp(-np.arange(N(.25))/SR*13)), s+t, .6*g)
            put(y, thud(r, 72, .1), s+t, .30*g)
    if i == 5:
        d = .8
        m = N(d)
        put(y, k1(creak(d, curve([(0, 22), (.6, 85), (d, 160)], m, log=True), r, [240, 410, 640, 980, 1500],
            [.05, .045, .035, .025, .015], [.8, 1, .8, .5, .3], np.linspace(.2, 1, m), .12)), s, .4)
        put(y, crack(r, 380, 5800, .3, .02, 13, .04), s+.82, 1.)
        put(y, leaves(.6, r, 300, 1000, 7000, np.exp(-np.arange(N(.6))/SR*5)), .86, .6)
    y = lp(y, 7500-5200*far, 1)
    T = (1.9, 2.1, 2.9, 2.4, 2.8)[i-1]
    return fade(wet(np.concatenate([y, zeros(1.4)]), forest(r, far, 1.6), .17)[:N(T)], .0008, .6)


def hoot(f, d, r, rise=.12, end=.62, breath=.12):
    """an owl: soft folds, a long round throat, the note swells and sinks. f is its highest point"""
    from wolf import muzzle
    n = N(d)
    g = f*curve([(0, .72), (d*rise, .96), (d*.32, 1), (d*.6, .88), (d, end)], n,
        log=True)*np.exp(.010*wander(n, 9, r))
    a = curve([(0, 0), (d*.12, 1), (d*.5, .8), (d*.8, .3), (d, 0)], n)
    return k1(voice(g, a, muzzle([.25, .5, .15], .2, throat=5), .23, r, rd=2.4, rough=.08, breath=breath, jit=.012,
        shim=.06, airlp=4000))


def distant(i):
    """heard once, far away, and never explained"""
    r = rng(1290+i)
    y = zeros(7.5)
    T = 6.5
    far = .9
    if i == 1:  # three knocks, wood on wood, too even for a branch
        b = board(r, 260, 2600, 11, .03, -.3, .22)
        for t, g in ((0, .9), (.62, 1.), (1.25, .8)):
            put(y, blow(r, b, .0014, .6), .01+t, g)
        T = 5.
    # a trunk leans on another
    if i == 2:
        d = 2.6
        m = N(d)
        f = curve([(0, 24), (.7, 62), (1.3, 38), (1.9, 88), (d, 30)], m, log=True)*np.exp(.08*wander(m, 4, r))
        put(y, k1(creak(d, f, r, [128, 233, 348, 520, 745, 1060, 1500], [.13, .12, .1, .08, .06, .04, .025],
            [.6, 1, 1, .8, .55, .35, .2], np.hanning(m)**.6*np.clip(1+.5*wander(m, 3, r), .1, 2), .06)), .02, 1.)
        T = 5.2
    if i == 3:  # tawny owl: one long, silence, then the broken answer
        for t, f, d, g, e in ((0, 740, .62, 1., .70), (3.0, 660, .16, .5, .8), (3.34, 720, .20, .75, .8),
            (3.62, 745, .20, .8, .85), (3.88, 760, .85, 1., .66)):
            put(y, hoot(f, d, r, .12, e), .02+t, g)
        T = 6.6
    if i == 4:  # another owl, small and patient: three soft notes, and once more after a while
        for q, g0 in ((0, 1.), (3.4, .7)):
            t = .02+q
            for j in range(3):
                d = .26*r.uniform(.85, 1.25)
                put(y, hoot(750*.95**j, d, r, .12, .51), t, g0*.88**j)
                t += d+.14*r.uniform(.6, 1.6)
        T = 6.4
    if i == 5:  # somebody chops wood where nobody lives
        for t, g in ((0, .9), (1.18, 1.), (2.41, .85), (3.55, .7)):
            put(y, blow(r, board(r, 190, 2200, 14, .07, -.35, .2), .0012, .5), .02+t, g)
            if t > 3:
                put(y, crack(r, 300, 3600, .3, .03, 12, .05), .04+t, .8)
                put(y, plank(r, .8), .35+t, .5)
        T = 6.2
    if i == 6:  # vixen: people have called the police over this
        for t, d, g in ((0, .72, 1.), (1.9, .62, .8)):
            n = N(d)
            f = curve([(0, 520), (d*.18, 860), (d*.5, 910), (d*.8, 760), (d, 520)], n,
                log=True)*np.exp(.015*wander(n, 12, r))
            a = curve([(0, 0), (d*.12, .9), (d*.6, 1), (d*.9, .5), (d, 0)], n)
            x = voice(f, a, mouth([(0, 'e', .5), (.3, 'a', .9), (1, 'e', .6)]), .115, r, rd=.6,
                rough=np.clip(.38+.25*wander(n, 7, r), 0, .9), breath=.06, jit=.02, shim=.1, per=.25, mod=1.4,
                airlp=3500)
            put(y, k1(x), .02+t, g)
        T = 5.4
    y = lp(y, 4200, 1) if i == 4 else lp(lp(y, 2600, 1), 5200, 2)
    return fade(echo(wet(y, forest(r, .7, 2.2), .22 if i == 4 else .34),
        [(.71, .11, 1100), (1.52, .06, 750), (2.4, .03, 500)])[:N(T)], .003, 1.4)


def heart():
    r = rng(1300)
    n = N(.49)
    y = np.zeros(n)
    for t, f, d, g in ((.004, 46, .10, 1.), (.052, 64, .05, .42), (.262, 62, .062, .72), (.284, 82, .04, .30)):
        m = N(.2)
        x = np.zeros(m)
        k = N(.016 if t < .2 else .011)
        x[:k] = np.hanning(k)
        z = modes(x, [f, f*1.7, f*2.9, f*4.6], [d*1.6, d, d*.6, d*.4], [1, .55, .22, .08])
        put(y, k1(z), t, g)
    y += .035*lp(white(n, r), 260, 2)*curve([(0, 0), (.02, 1), (.12, .2), (.27, 1), (.36, .1), (.49, 0)], n)*8
    return fade(drive(lp(y, 420, 1), 1.9, .12), .002, .06)


# --- boots -----------------------------------------------------------------------------------------
def grain(kind, i, r):
    """the recorded part of a boot, from the CC0 steps on sand, stone and gravel. Earth and planks are made here,
    from sand, stone and our own boards"""
    unit = lambda n: (lambda x: fade(x/np.abs(x).max(), 0, .12))(record(n))
    if kind == 'dirt':
        y = zeros(.6)
        put(y, lp(speed(unit(f'Grass{(i+1) % 6}'), r.uniform(.80, .90)), 2300, 1), .004, 1.)
        put(y, lp(speed(unit(f'Stone{(i+3) % 6}'), r.uniform(.78, .88)), 700, 1), 0, .75)
        return y/np.abs(y).max()
    if kind == 'wood':
        y = zeros(.6)
        put(y, lp(speed(unit(f'Stone{(i+2) % 6}'), r.uniform(.84, .95)), 2400, 1), 0, .42)
        q = r.uniform(.92, 1.10)
        for t, g in ((.003, 1.), (.003+r.uniform(.085, .125), .40)):
            put(y, blow(r, board(r, 205*q, 3000, 13, .05, -.30, .10), .0030, .35, .3, 80, .8), t, .62*g)
            put(y, blow(r, board(r, 118*q, 900, 7, .06, -.35, .16), .0075, .5), t, .55*g)
        return y/np.abs(y).max()
    x = record(kind.capitalize()+str(i-1))
    return x/np.abs(x).max()


def step(kind, i, seed=0):
    """the recorded grain of a boot (CC0, already here) with the weight and the ground it was missing"""
    r = rng(1400+50*'dirt grass gravel stone wood'.split().index(kind)+i+seed)
    x = grain(kind, i, r)
    x = speed(x, r.uniform(.94, 1.05))
    y = zeros(.62)
    put(y, x, .003, 1)
    roll = r.uniform(.09, .13)
    heel = dict(dirt=(70, .07, .55), grass=(62, .06, .42), gravel=(84, .05, .40), stone=(118, .04, .42),
        wood=(96, .10, .62))[kind]
    put(y, thud(r, heel[0]*r.uniform(.93, 1.08), heel[1]), .006, heel[2])
    put(y, thud(r, heel[0]*1.3, heel[1]*.8), .006+roll, heel[2]*.38)
    n = N(.4)
    e = curve([(0, .3), (.02, 1), (.09, .45), (roll+.02, .8), (.24, .15), (.4, 0)], n)
    if kind == 'grass':
        y = lp(y, 3000, 1)*.42
        e = lp(np.r_[e, np.zeros(N(.1))], 22, 1)[:n]
        put(y,
            k1(shaped(n, r, [(300, -24), (900, -7), (2400, 0), (5200, -4), (11000, -16)])*e**1.2*np.clip(1
            +.35*wander(n, 13, r), .2, 2)), 0, .55)
        put(y, k1(leaves(.4, r, 500, 1200, 5000, e)), 0, .05)
    if kind == 'dirt':
        put(y, k1(lp(bp(white(n, r), 260, 1900, 1), 1500, 1)*e**1.6*np.clip(1+.5*wander(n, 40, r), .1, 2)), 0, .20)
        put(y, k1(leaves(.4, r, 200, 700, 3600, e)), 0, .14)
    if kind == 'gravel':
        y = lp(y, 5000, 1)*.6
        g_ = leaves(.4, r, 1500, 1400, 6200, e**1.2)
        put(y, k1(g_), 0, .5)
        put(y,
            k1(sum(modes(lp(leaves(.4, r, 700, 900, 5200, e**1.4), 6000, 1), *board(r, q, q*5, 14, .16, -.1, .05))
            for q in (700, 1300))), 0, .55)
        put(y, k1(bp(white(n, r), 700, 4200, 1)*e**1.5*np.clip(1+.8*wander(n, 75, r), 0, 3)), 0, .42)
    if kind == 'stone':
        y = lp(y, 5200, 1)
        put(y, blow(r, board(r, 240, 2600, 9, .12, -.35, .05), .0022, .2), .004, .40)
        put(y, k1(bp(white(n, r), 600, 3800, 1)*e**2), 0, .20)
    if kind == 'wood':
        put(y, blow(r, board(r, r.uniform(92, 125), 1500, 12, .05, -.4, .24), .008, .5), .004, .55)
        if i % 3 == 0:
            d = .2
            m = N(d)
            put(y, k1(creak(d, curve([(0, 70), (.1, 130), (d, 60)], m), r, [230, 390, 600, 930], [.05, .04, .03, .02],
                [1, .9, .6, .3], np.hanning(m), .1)), .09, .12)
    return fade(y[:N(.52)], .0008, .14)


def step_mud(i):
    """the boot goes in, the ground does not want to give it back"""
    r = rng(1390+i)
    y = zeros(.8)
    n = N(.3)
    e = curve([(0, 0), (.012, 1), (.07, .4), (.3, 0)], n)
    put(y, thud(r, r.uniform(58, 74), .09), .004, .75)
    put(y, k1(svf(white(n, r)*e, curve([(0, 1500), (.06, 520), (.3, 260)], n), 1.1, 'bp')), .004, .62)
    put(y, k1(spit(n, e, 260, r, 380, 2600)), .01, .34)
    d = r.uniform(.17, .25)
    m = N(d)
    u = curve([(0, 0), (d*.55, .6), (d*.9, 1), (d, 0)], m)
    f = curve([(0, 300), (d*.6, 520), (d, 1500)], m, log=True)*r.uniform(.85, 1.2)
    s = svf(white(m, r)*u*np.clip(1+.8*wander(m, 55, r), 0, 3), f, 3.2, 'bp')+.5*svf(white(m, r)*u, f*2.4, 4, 'bp')
    t = r.uniform(.19, .25)
    put(y, k1(s), t, .50)
    put(y, k1(spit(m, u, 420, r, 420, 3600)), t, .40)
    pop = pings(N(.06), [.001, .014], [r.uniform(420, 640), 880], [.010, .006], [1, .5], [9000, 16000], rise=.001)
    put(y, k1(pop), t+d*.93, .42)
    return fade(y[:N(t+d+.10)], .001, .06)


KINDS = 'dirt grass gravel stone wood'.split()


def bird(name):
    """the CC0 calls stay as they are; only their level and their distance become equal"""
    r = rng(1500+int(name))
    x = record('Bird'+name)
    x = hp(x, 600 if name != '9' else 250, 2)
    y = np.concatenate([x, zeros(1.2)])
    return fade(wet(y, forest(r, .45, 1.8), .30)[:len(y)], .01, .6)


TABLE = {
    'fire': lambda: save('fire', fire(), -24, True),
    'hearth': lambda: save('hearth', hearth(), -26, True),
    'rain': lambda: save('rain', rain(), -25, True),
    'rain_roof': lambda: save('rain_roof', rain_roof(), -23, True),
    **{f'thunder_{i}': (lambda i=i: save(f'thunder_{i}', thunder(i, 10*(i == 2)), -16)) for i in (1, 2, 3)},
    'breeze': lambda: save('breeze', breeze(), -27, True),
    'canopy': lambda: save('canopy', canopy(), -27, True),
    'night': lambda: save('night', night(), -33, True),
    **many('branch', branch, (1, 2, 3, 4, 5), -20),
    **many('distant', distant, (1, 2, 3, 4, 5, 6), -22),
    'heart': lambda: save('heart', heart(), -17),
    **many('step_mud', step_mud, (1, 2, 3, 4, 5, 6), -21),
    **{f'step_{k}_{i}': (lambda k=k, i=i: save(f'step_{k}_{i}', step(k, i), -21)) for k in KINDS for i in range(1,
        7)},
    **{f'bird_{j}': (lambda j=j, b=b: save(f'bird_{j}', bird(b), -22)) for j,
        b in enumerate('1 2 4 6 7 8 9 10'.split(), 1)}
}
