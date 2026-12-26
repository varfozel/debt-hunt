"""Tools shared by every sound of the game: curves, noise, filters, rooms, voices, saving."""
import ctypes, os, sys, wave
import numpy as np
from scipy import signal, interpolate

SR = 44100
# what this run has made: path of the clip, and whether it is a loop
MADE = {}
HERE = os.path.dirname(os.path.abspath(__file__))
# the project this folder lies in. The environment variable DEBT_HUNT can name another place
PROJECT = os.environ.get('DEBT_HUNT') or os.path.abspath(os.path.join(HERE, '..', '..'))
AUDIO = os.path.join(PROJECT, 'Assets', 'Audio')
# new clips go here first
OUT = os.path.join(HERE, 'out')


def kernel():
    """the inner loops of kern.c, compiled by build.py"""
    p = os.path.join(HERE, 'bin', {'win32': 'kern.dll', 'darwin': 'kern.dylib'}.get(sys.platform, 'kern.so'))
    if not os.path.exists(p):
        sys.exit(p+' is missing. Run "python build.py" first.')
    return ctypes.CDLL(p)


_K = kernel()
_A = np.ctypeslib.ndpointer(np.float64, flags='C_CONTIGUOUS')
_d, _i = ctypes.c_double, ctypes.c_int


def _sig(name, *t):
    f = getattr(_K, name)
    f.argtypes = t
    f.restype = None
    return f


_svf = _sig('svf', _A, _A, _i, _A, _A, _d, _i)
_modes = _sig('modes', _A, _A, _i, _A, _A, _A, _i, _d)
_pings = _sig('pings', _A, _i, _A, _A, _A, _A, _A, _A, _A, _i, _d, _i)
_tract = _sig('tract', _A, _A, _A, _A, _A, _i, _A, _i, _i, _d, _d, _d, _i)
_bow = _sig('bow', _A, _i, _A, _A, _A, _A, _d, _d, _d)
_pipe = _sig('pipe', _A, _A, _i, _A, _d, _d, _d)
_hold = _sig('hold', _A, _A, _i, _d, _d)
_follow = _sig('follow', _A, _A, _i, _d, _d)


def arr(v, n):
    v = np.asarray(v, np.float64)
    return np.full(n, float(v)) if v.ndim == 0 else np.ascontiguousarray(v[:n] if len(v) >= n
        else np.pad(v, (0, n-len(v)), mode='edge'))


def N(t, sr=SR):
    return int(round(t*sr))


def zeros(t):
    return np.zeros(N(t))


def rng(seed):
    return np.random.default_rng(seed)


def dB(v):
    return 10**(np.asarray(v, float)/20)


def k1(v):
    """to a peak of 1"""
    return v/(np.abs(v).max()+1e-9)


def kr(v):
    """to an rms of 1"""
    return v/(np.sqrt((v**2).mean())+1e-9)


# --- curves ----------------------------------------------------------------------------------------
def curve(pts, n, log=False, kind='smooth', sr=SR):
    """values through (seconds, value) points"""
    t, v = np.array(pts, float).T
    v = np.log(np.maximum(v, 1e-9)) if log else v
    x = np.arange(n)/sr
    if kind == 'smooth' and len(t) > 2:
        y = interpolate.PchipInterpolator(t, v, extrapolate=False)(np.clip(x, t[0], t[-1]))
    else:
        y = np.interp(x, t, v)
    return np.exp(y) if log else y


def wander(n, rate, r, wrap=False, sr=SR):
    """slow random movement, about unit size, `rate` turns per second"""
    m = max(4, int(np.ceil(n/sr*rate*2))+(0 if wrap else 3))
    p = r.standard_normal(m)
    if wrap:
        x = np.arange(n)/n*m
        f = interpolate.CubicSpline(np.arange(m+1), np.append(p, p[0]), bc_type='periodic')
    else:
        x = np.arange(n)/n*(m-1)
        f = interpolate.CubicSpline(np.arange(m), p)
    return f(x)


def expdec(n, t60, sr=SR):
    return np.exp(-6.9078*np.arange(n)/(t60*sr))


def fade(x, a=0., b=0.):
    x = np.array(x, float)
    i, j = N(a), N(b)
    sh = (slice(None),)+(None,)*(x.ndim-1)
    if i:
        x[:i] *= (.5-.5*np.cos(np.pi*np.arange(i)/i))[sh]
    if j:
        x[-j:] *= (.5+.5*np.cos(np.pi*np.arange(1, j+1)/j))[sh]
    return x


# --- noise -----------------------------------------------------------------------------------------
def shaped(n, r, pts, sr=SR):
    """noise with a spectrum through (Hz, dB) points. Periodic over n, so a loop of it has no seam. Unit rms."""
    f = np.fft.rfftfreq(n, 1/sr)
    p, g = np.array(pts, float).T
    m = dB(np.interp(np.log(np.maximum(f, 1)), np.log(p), g))
    m[0] = 0
    x = np.fft.irfft((r.standard_normal(len(f))+1j*r.standard_normal(len(f)))*m, n)
    return x/(x.std()+1e-12)


def white(n, r):
    return r.standard_normal(n)


# --- filters ---------------------------------------------------------------------------------------
def _sos(x, sos, wrap):
    if wrap:
        return signal.sosfilt(sos, np.concatenate([x, x], 0), axis=0)[len(x):]
    return signal.sosfilt(sos, x, axis=0)


def lp(x, f, o=2, wrap=False, sr=SR):
    return _sos(x, signal.butter(o, min(f, sr*.49), 'low', fs=sr, output='sos'), wrap)


def hp(x, f, o=2, wrap=False, sr=SR):
    return _sos(x, signal.butter(o, f, 'high', fs=sr, output='sos'), wrap)


def bp(x, a, b, o=2, wrap=False, sr=SR):
    return _sos(x, signal.butter(o, [a, min(b, sr*.49)], 'band', fs=sr, output='sos'), wrap)


def _bq(b, a):
    return np.array([[b[0]/a[0], b[1]/a[0], b[2]/a[0], 1, a[1]/a[0], a[2]/a[0]]])


def peq(x, f, g, q=1., wrap=False, sr=SR):
    A = 10**(g/40)
    w = 2*np.pi*f/sr
    al = np.sin(w)/(2*q)
    c = np.cos(w)
    return _sos(x, _bq([1+al*A, -2*c, 1-al*A], [1+al/A, -2*c, 1-al/A]), wrap)


def shelf(x, f, g, high=True, wrap=False, sr=SR):
    A = 10**(g/40)
    w = 2*np.pi*f/sr
    c = np.cos(w)
    al = np.sin(w)/2*np.sqrt(2)
    s = 2*np.sqrt(A)*al
    k = 1 if high else -1
    b = [A*((A+1)+k*(A-1)*c+s), -2*k*A*((A-1)+k*(A+1)*c), A*((A+1)+k*(A-1)*c-s)]
    a = [(A+1)-k*(A-1)*c+s, 2*k*((A-1)-k*(A+1)*c), (A+1)-k*(A-1)*c-s]
    return _sos(x, _bq(b, a), wrap)


def svf(x, fc, q=.707, mode='lp', sr=SR):
    n = len(x)
    y = np.empty(n)
    _svf(np.ascontiguousarray(x, np.float64), y, n, arr(fc, n), arr(q, n), sr,
        {'lp': 0, 'bp': 1, 'hp': 2, 'notch': 3}[mode])
    return y


def modes(x, f, t60, amp, sr=SR):
    f = np.atleast_1d(np.asarray(f, np.float64))
    y = np.zeros(len(x))
    m = len(f)
    _modes(np.ascontiguousarray(x, np.float64), y, len(x), np.ascontiguousarray(f), arr(t60, m), arr(amp, m), m, sr)
    return y


def pings(n, at, f, tau, amp, chirp=0, ph=0, rise=0, wrap=False, sr=SR):
    """short decaying sines: at in seconds, tau in seconds, chirp in Hz/s, rise in seconds"""
    at = np.atleast_1d(np.asarray(at, np.float64))*sr
    m = len(at)
    y = np.zeros(n)
    if m:
        _pings(y, n, np.ascontiguousarray(at), arr(f, m), arr(chirp, m),
            np.ascontiguousarray(np.maximum(arr(tau, m), 2e-5)), arr(amp, m), arr(ph, m),
            arr(np.asarray(rise)*sr, m), m, sr, int(wrap))
    return y


def pipe(x, delay, g, cut, sr=SR):
    n = len(x)
    y = np.empty(n)
    _pipe(np.ascontiguousarray(x, np.float64), y, n, arr(delay, n), g, cut, sr)
    return y


def follow(x, up, down, sr=SR):
    y = np.empty(len(x))
    _follow(np.ascontiguousarray(x, np.float64), y, len(x), 1-np.exp(-1/(up*sr)), 1-np.exp(-1/(down*sr)))
    return y


def bow(f0, vel, force, beta=.12, gain=.995, bright=5500, sr=SR):
    n = len(f0)
    y = np.empty(n)
    _bow(y, n, arr(f0, n), arr(vel, n), arr(force, n), arr(beta, n), sr, gain, bright)
    return y


def drive(x, g=2., bias=0., os=4):
    """soft clipping without folding: louder parts get rougher"""
    y = signal.resample_poly(x, os, 1)
    y = np.tanh(g*y+bias)-np.tanh(bias)
    return signal.resample_poly(y, 1, os)[:len(x)]/np.tanh(g)


def read_at(x, pos):
    """x at moving fractional positions: speed changes, Doppler"""
    pos = np.clip(pos, 1, len(x)-3)
    i = pos.astype(int)
    f = pos-i
    a, b, c, d = x[i-1], x[i], x[i+1], x[i+2]
    return b+.5*f*(c-a+f*(2*a-5*b+4*c-d+f*(3*(b-c)+d-a)))


def speed(x, k):
    n = int(len(x)/k)
    return read_at(np.concatenate([[0], x, [0, 0, 0]]), 1+np.arange(n)*k)


def put(y, x, t, g=1., wrap=False):
    """add x into y at t seconds"""
    i = N(t)
    if wrap:
        np.add.at(y, (np.arange(len(x))+i) % len(y), x*g if np.ndim(x) == 1 else x*g)
        return y
    a, b = max(0, -i), min(len(x), len(y)-i)
    if b > a:
        y[i+a:i+b] += x[a:b]*g
    return y


def join(*parts):
    n = max(len(p) for p in parts)
    y = np.zeros((n,)+parts[0].shape[1:])
    for p in parts:
        y[:len(p)] += p
    return y


# --- places ----------------------------------------------------------------------------------------
def tail(T, t60, gain, r, dense=(300, 60), build=.012, bands=(125, 250, 500, 1000, 2000, 4000, 8000)):
    """impulse response from scattered arrivals. t60 and gain (dB) per octave band. Unit energy."""
    n = N(T)
    t = np.arange(n)/SR
    p = np.minimum(1, dense[0]*(1+(t*dense[1])**2)/SR)
    hit = r.random(n) < p
    base = np.where(hit, r.standard_normal(n)/np.sqrt(p), 0)
    y = np.zeros(n)
    for f, d, g in zip(bands, t60, gain):
        z = signal.sosfiltfilt(signal.butter(2, [f/1.414, min(f*1.414, SR*.49)], 'band', fs=SR, output='sos'), base)
        y += z*np.exp(-6.9078*t/d)*(1-np.exp(-t/build))*dB(g)
    y = fade(y, 0, T*.12)
    return y/np.sqrt((y**2).sum())


def forest(r, far=0., T=2.2):
    """trunks scatter the middle, needles eat the top. far 0..1 moves the source away"""
    k = 1+.5*far
    return tail(T, np.array([.5, .75, 1.2, 1.45, 1.2, .7, .33])*k, [-9, -5, 0, 0, -3-3*far, -8-7*far, -16-12*far], r,
        (260, 45), .012+.03*far)


def room(r, T=.5, t=.32, bright=0.):
    return tail(T, np.array([.9, 1.1, 1, .85, .7, .5, .35])*t, [-3, 0, 0, -1, -3+bright, -6+bright, -11+bright], r,
        (900, 300), .002)


def hall(r, T=5., t=4., bright=0.):
    return tail(T, np.array([1.1, 1.15, 1, .85, .62, .42, .25])*t, [-2, 0, 0, -2, -5+bright, -10+bright, -18+bright],
        r, (1800, 90), .03)


def conv(x, ir):
    if x.ndim == 1 and ir.ndim == 1:
        return signal.oaconvolve(x, ir)
    x2, i2 = (a if a.ndim == 2 else np.stack([a, a], 1) for a in (x, ir))
    return signal.oaconvolve(x2, i2, axes=0)


def convw(x, ir):
    """convolution round a loop"""
    n = len(x)
    y = conv(x, ir)
    z = np.zeros((n,)+y.shape[1:])
    for i in range(0, len(y), n):
        s = y[i:i+n]
        z[:len(s)] += s
    return z


def wet(x, ir, g, dry=1.):
    y = conv(x, ir)*g
    y[:len(x)] += (x if y.ndim == x.ndim else x[:, None])*dry
    return y


def echo(x, taps):
    """single far reflections: (seconds, gain, low pass Hz)"""
    m = N(max(t for t, _, _ in taps))
    y = np.zeros(len(x)+m)
    y[:len(x)] = x
    for t, g, f in taps:
        put(y, lp(x, f, 1), t, g)
    return y


# --- voices ----------------------------------------------------------------------------------------
_LF = None


def _lf():
    """glottal pulses (Liljencrants-Fant) for a grid of Rd: flow derivative and flow"""
    global _LF
    if _LF:
        return _LF
    g = np.linspace(.3, 2.7, 49)
    P = 4096
    t = np.arange(P+1)/P
    E, U = np.zeros((49, P+1)), np.zeros((49, P+1))
    for i, Rd in enumerate(g):
        a, k = (-1+4.8*Rd)/100, (22.4+11.8*Rd)/100
        rg = 1/(4*((.11*Rd/(.5+1.2*k))-a)/k)
        tp = 1/(2*rg)
        te = tp*(1+k)
        ta = max(a, 1e-3)
        w = np.pi/tp
        lo, hi = 1e-3, 5/ta
        for _ in range(80):
            e = (lo+hi)/2
            lo, hi = (e, hi) if 1-np.exp(-e*(1-te))-e*ta > 0 else (lo, e)
        q = np.exp(-e*(1-te))
        back = -((1-q)/e-(1-te)*q)/(e*ta)
        def area(al):
            return -(np.exp(al*te)*(al*np.sin(w*te)-w*np.cos(w*te))+w)/((al*al+w*w)*np.exp(al*te)*np.sin(w*te))+back
        lo, hi = -60., 300.
        for _ in range(80):
            al = (lo+hi)/2
            lo, hi = (al, hi) if area(al) > 0 else (lo, al)
        o = t < te
        E[i, o] = -np.exp(al*(t[o]-te))*np.sin(w*t[o])/np.sin(w*te)
        E[i, ~o] = -(np.exp(-e*(t[~o]-te))-q)/(e*ta)
        E[i] -= E[i].mean()
        u = np.cumsum(E[i])
        u -= u.min()
        U[i] = u/u.max()
    _LF = g, E, U
    return _LF


def folds(n, sr, f0, amp, rd, rough, r, jit=.006, shim=.04, per=.35, mod=1.5):
    """glottis, cycle by cycle. rough 0..1 drives a logistic map: steady, then period two (a tone an octave below),
    then period four, then chaos, the way real vocal folds leave the regular voice."""
    f0, amp, rd, rough = (arr(v, n) for v in (f0, amp, rd, rough))
    s, T, A = [], [], []
    t, m, z = -r.random()*sr/f0[0], .52, 0.
    while t < n:
        i = min(max(int(t), 0), n-1)
        q = 2.82+1.17*min(rough[i], 1)
        m = min(max(q*m*(1-m)+r.normal(0, .004), .02), .98)
        d = m-(1-1/q)
        z = .97*z+r.normal(0, .25)
        p = sr/f0[i]*max(.3, 1+jit*(r.normal()+.6*z)+per*d*min(1, rough[i]*2))
        s.append(t)
        T.append(p)
        A.append(max(0., 1+shim*(r.normal()+.4*z)+mod*d*min(1, rough[i]*2.5)))
        t += p
    s, T, A = map(np.array, (s, T, A))
    x = np.arange(n)
    c = np.clip(np.searchsorted(s, x, 'right')-1, 0, len(s)-1)
    ph = np.clip((x-s[c])/T[c], 0, 1)
    g, E, U = _lf()
    k = np.clip((rd-.3)/.05, 0, 47.999)
    ki = k.astype(int)
    kf = k-ki
    p = ph*4095.999
    pi = p.astype(int)
    pf = p-pi
    def look(M):
        return ((M[ki, pi]*(1-pf)+M[ki, pi+1]*pf)*(1-kf)+(M[ki+1, pi]*(1-pf)+M[ki+1, pi+1]*pf)*kf)
    a = amp*A[c]
    return look(E)*a, look(U)*a


def voice(f0, amp, area, L, r, rd=1., rough=0., breath=.03, jit=.006, shim=.04, per=.35, mod=1.5, hiss=0., place=.8,
    gl=.9, loss=.9976, os=2, c=353., airlp=1900):
    """f0 and the rest at SR (scalars or arrays of len(f0)); area(xs) -> frames x sections (cm2), see muzzle() and mouth()"""
    n = len(f0)
    sr = SR*os
    m = n*os
    up = lambda v: np.interp(np.arange(m)/os, np.arange(n), arr(v, n)) if np.ndim(v) else np.full(m, float(v))
    f, a, rdu, ru, br = map(up, (f0, amp, rd, rough, breath))
    e, u = folds(m, sr, f, a, rdu, ru, r, jit, shim, per, mod)
    air = lp(r.standard_normal(m), airlp, 1, sr=sr)*3.2
    src = e*.5+air*br*(.25*a+.9*u)
    refl = gl-.28*np.clip(u, 0, 1.4)
    secs = max(8, int(round(L*sr/c)))
    ar = np.ascontiguousarray(area(((np.arange(secs)+.5)/secs)), np.float64)
    ar = ar if ar.ndim == 2 else ar[None]
    out = np.empty(m)
    h = up(hiss)*(.3*a+.7*u)
    _tract(np.ascontiguousarray(src), np.ascontiguousarray(refl), r.standard_normal(m), np.ascontiguousarray(h), out,
        m, np.ascontiguousarray(ar), len(ar), secs, c, sr, loss, int(place*secs))
    return signal.resample_poly(out, 1, os)[:n]


def air(e, area, L, r, low=130, teeth=.35, gl=.55, os=2, c=353.):
    """breath without voice: turbulence at the glottis and behind the teeth, same tract"""
    n = len(e)
    m = n*os
    sr = SR*os
    up = np.interp(np.arange(m)/os, np.arange(n), e)
    src = hp(r.standard_normal(m), low, 1, sr=sr)*up
    secs = max(8, int(round(L*sr/c)))
    a = np.ascontiguousarray(area((np.arange(secs)+.5)/secs), np.float64)
    o = np.empty(m)
    _tract(np.ascontiguousarray(src), np.full(m, gl), r.standard_normal(m), np.ascontiguousarray(up*teeth), o, m, a,
        len(a), secs, c, sr, .9985, int(.86*secs))
    return signal.resample_poly(o, 1, os)[:n]


def _fr(v, F):
    v = np.atleast_1d(np.asarray(v, float))
    return np.interp(np.linspace(0, 1, F), np.linspace(0, 1, len(v)), v)[:, None]


def muzzle(jaw=.3, lips=0., throat=5., tongue=0., tpos=.6, tube=1.6, F=400):
    """tract of a big canine, larynx to lips. jaw 0..1 opens the horn, lips 0..1 rounds them, tongue 0..1 narrows at tpos"""
    def area(x):
        j, l, th, tg, tp, tb = (_fr(v, F) for v in (jaw, lips, throat, tongue, tpos, tube))
        x = x[None]
        s = lambda e, w: 1/(1+np.exp(-(x-e)/w))
        a = tb+(th-tb)*s(.085, .012)+(6.5-th)*s(.42, .05)+j*34*np.clip((x-.45)/.55, 0, 1)**1.3
        a = a*(1-.88*tg*np.exp(-((x-tp)/.09)**2))
        end = np.clip((x-.86)/.14, 0, 1)**1.5
        return np.maximum(a*(1-l*end)+l*end*1.5, .35)
    return area


VOWELS = dict(a=(1.3, 8.5, 6.5, 0, .5), o=(3.0, 7.5, 1.3, 0, .5), u=(6.0, 7.5, .28, .8, .6),
    e=(5.5, 3.6, 4.2, .35, .62), i=(7.5, 2.4, 2.4, .85, .72), x=(4.0, 4.2, 3.0, 0, .5), m=(4.0, 4.0, .08, 0, .5))


def mouth(shape, F=400):
    """human tract. shape: list of (time 0..1, vowel, openness) or one vowel"""
    if isinstance(shape, str):
        shape = [(0, shape, 1), (1, shape, 1)]
    ts = np.array([s[0] for s in shape], float)
    P = np.array([[*VOWELS[s[1]]] for s in shape], float)
    P[:, 2] *= [s[2] for s in shape]
    def area(x):
        q = [np.interp(np.linspace(0, 1, F), ts, P[:, i])[:, None] for i in range(5)]
        x = x[None]
        s = lambda e, w: 1/(1+np.exp(-(x-e)/w))
        a = .6+(q[0]-.6)*s(.12, .02)+(q[1]-q[0])*s(.5, .05)
        a = a*(1-.92*q[3]*np.exp(-((x-q[4])/.1)**2))
        e = np.clip((x-.88)/.12, 0, 1)
        return np.maximum(a*(1-e)+q[2]*e, .06)
    return area


def mov(v, T, r, d=.1, rate=4., F=400):
    """a jaw or tongue that is never quite still: values spread evenly over T, or (second, value) points"""
    v = np.asarray(v, float)
    x = np.linspace(0, T, F)
    b = np.interp(x, v[:, 0], v[:, 1]) if v.ndim == 2 else np.interp(x, np.linspace(0, T, len(np.atleast_1d(v))),
        np.atleast_1d(v))
    return np.clip(b*np.exp(d*wander(F, rate, r, sr=F/T)), 0, 1.2)


def spit(n, env, rate, r, lo=900, hi=4200, g=1.):
    """wet clicks of a mouth: tiny rising bubbles where env is high"""
    k = r.poisson(rate*n/SR)
    at = r.random(k)*n/SR
    w = env[np.minimum((at*SR).astype(int), n-1)]/(env.max()+1e-9)
    f = lo*(hi/lo)**r.random(k)
    return pings(n, at, f, r.uniform(.0008, .004, k), g*w*r.pareto(2.2, k).clip(0, 4)*.4, f*r.uniform(5, 40, k),
        r.random(k)*6.28, .0002)


# --- loudness and files ----------------------------------------------------------------------------
def kweight(x, sr):
    """how the ear weighs it: shelf and high pass of ITU-R BS.1770, for any rate"""
    f0, G, Q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    K = np.tan(np.pi*f0/sr)
    Vh = 10**(G/20)
    Vb = Vh**0.4996667741545416
    a0 = 1+K/Q+K*K
    b = [(Vh+Vb*K/Q+K*K)/a0, 2*(K*K-Vh)/a0, (Vh-Vb*K/Q+K*K)/a0]
    a = [1, 2*(K*K-1)/a0, (1-K/Q+K*K)/a0]
    y = signal.lfilter(b, a, x, axis=0)
    f0, Q = 38.13547087602444, 0.5003270373238773
    K = np.tan(np.pi*f0/sr)
    a0 = 1+K/Q+K*K
    return signal.lfilter([1, -2, 1], [1, 2*(K*K-1)/a0, (1-K/Q+K*K)/a0], y, axis=0)


def blocks(x, sr, win, hop):
    """weighted mean power in windows of win seconds, one every hop seconds"""
    y = kweight(x, sr)
    p = (y**2).sum(axis=1)
    n = int(win*sr)
    h = max(1, int(hop*sr))
    if len(p) < n:
        p = np.concatenate([p, np.zeros(n-len(p))])
    c = np.concatenate([[0], np.cumsum(p)])
    i = np.arange(0, len(p)-n+1, h)
    return (c[i+n]-c[i])/n


def pdb(p):
    """power in dB"""
    return 10*np.log10(np.maximum(p, 1e-12))


def l200(x):
    """loudness of the loudest 200 ms, in LUFS: how loud a single sound seems"""
    x = x if x.ndim == 2 else x[:, None]
    return pdb(blocks(x, SR, .2, .02).max())-.691


def integ(x):
    """integrated loudness in LUFS, silence left out: for loops and music"""
    x = x if x.ndim == 2 else x[:, None]
    m = blocks(x, SR, .4, .1)
    L = pdb(m)-.691
    g = m[L > -70]
    if len(g):
        g = g[pdb(g)-.691 > pdb(g.mean())-.691-10]
    return pdb(g.mean())-.691 if len(g) else -99


def limit(x, ceiling=.89, look=.0025, release=.06):
    """look-ahead limiter: only the highest peaks give way"""
    y = x if x.ndim == 2 else x[:, None]
    m = np.abs(y).max(1)
    if m.max() <= ceiling:
        return x
    k = N(look)
    m2 = np.concatenate([m[k:], np.zeros(k)])
    from_max = np.maximum.reduce([np.concatenate([m[j:], np.zeros(j)]) for j in range(0, k+1, 8)]+[m2])
    g = np.empty(len(m))
    _hold(np.ascontiguousarray(from_max), g, len(m), ceiling, 1-np.exp(-1/(release*SR)))
    w = np.hanning(k|1)
    w /= w.sum()
    g = np.minimum(np.convolve(np.pad(g, k//2, mode='edge'), w, 'valid')[:len(g)], ceiling/np.maximum(m, ceiling))
    y = y*g[:, None]
    return y if x.ndim == 2 else y[:, 0]


def level0(x):
    """a short hit is lopsided: take its mean away under a window, so no step appears at the ends"""
    w = np.hanning(len(x)+2)[1:-1]
    w = w/w.mean()
    return x-(x.mean(0)*w if x.ndim == 1 else x.mean(0)[None]*w[:, None])


def save(name, x, level, loop=False, ins=.002, outs=.02, low=25, ceiling=.89, trim=True, by=None):
    """level in LUFS: loudest 200 ms for single sounds, integrated for loops and music (by='I')"""
    x = np.asarray(x, float)
    by = by or ('I' if loop else 'L')
    if loop:
        x = hp(x, low, 2, wrap=True)
        x = x-x.mean(0)
    else:
        x = hp(x, low, 2)
        if trim:
            m = np.abs(x) if x.ndim == 1 else np.abs(x).max(1)
            g = np.where(m > m.max()*.0012)[0]
            a, b = max(0, g[0]-N(.002)), min(len(x), g[-1]+N(.01))
            x = x[a:b]
        x = level0(fade(x, ins, outs))
    for _ in range(4):
        x = x*dB(level-(integ(x) if by == 'I' else l200(x)))
        if loop:
            n = len(x)
            x = limit(np.concatenate([x, x, x], 0), ceiling)[n:2*n]
        else:
            x = limit(x, ceiling)
    x = x if loop else level0(x)
    got = integ(x) if by == 'I' else l200(x)
    y = x*32767
    r = rng(1)
    y = y+(r.random(y.shape)-r.random(y.shape))*(np.abs(y) > .02)
    if not loop:
        y[:2] = 0
        y[-2:] = 0
    q = np.clip(np.round(y), -32767, 32767).astype('<i2')
    p = os.path.join(OUT, 'Campaign', name+'.wav')
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with wave.open(p, 'wb') as w:
        w.setnchannels(1 if x.ndim == 1 else x.shape[1])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(q.tobytes())
    MADE[p] = loop
    print(f'{name:18s} {len(x)/SR:6.2f}s  {by} {got:6.1f} (want {level})  peak {20*np.log10(np.abs(x).max()+1e-9):5.1f}',
        flush=True)
    return x


def many(cue, fn, ids, level, **k):
    """the entries of a TABLE for the variants of one cue"""
    return {f'{cue}_{i}': (lambda i=i: save(f'{cue}_{i}', fn(i), level, **k)) for i in ids}


def read_wav(path):
    """samples (one column per channel, -1 to 1) and sampling rate of a 16-bit file"""
    if not os.path.exists(path):
        sys.exit(path
            +' is missing. This folder has to lie in ArtProduction of the project, or DEBT_HUNT has to name the project.')
    with wave.open(path) as w:
        assert w.getsampwidth() == 2, path+' is not 16 bit'
        return np.frombuffer(w.readframes(w.getnframes()), '<i2').astype(float).reshape(-1,
            w.getnchannels())/32768, w.getframerate()
