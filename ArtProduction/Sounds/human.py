"""People, and things that sound like people: pain, breath, the growl after a bite, the radio, the swamp, ravens."""
from dsp import *
from wolf import thud, leaves

MAN = .176


def cloth(T, r, g=1., lo=500, hi=5200):
    n = N(T)
    e = np.clip(wander(n, 9, r)*.7+.4, 0, 2)*np.hanning(n)
    return k1(bp(white(n, r), lo, hi, 1)*e*(1+.5*np.clip(wander(n, 60, r), -1, 2)))*g


def rip(r, T=.16):
    """torn cloth: threads give way one after another, faster and faster"""
    t, at = 0., []
    while t < T:
        at.append(t)
        t += r.uniform(.0008, .0035)
    m = len(at)
    return hp(pings(N(T+.05), at, r.uniform(1500, 6500, m), r.uniform(.0003, .0012, m), r.uniform(.3, 1, m)), 700, 1)


HURT = {1: dict(T=.52, f=[(0, 150), (.05, 232), (.16, 246), (.34, 168), (.52, 118)],
    a=[(0, 0), (.03, 1), (.18, .85), (.36, .35), (.52, 0)], v=[(0, 'x', .5), (.1, 'a', 1), (.5, 'a', .9),
    (1, 'x', .5)], ro=.36), 2: dict(T=.62, f=[(0, 122), (.08, 158), (.25, 176), (.4, 150), (.62, 105)],
    a=[(0, 0), (.05, .9), (.25, 1), (.45, .5), (.62, 0)], v=[(0, 'm', 1), (.15, 'e', .25), (.6, 'e', .35),
    (1, 'm', 1)], ro=.5), 3: dict(T=.74, f=[(0, 108), (.1, 140), (.22, 196), (.4, 158), (.74, 88)],
    a=[(0, 0), (.08, .6), (.2, 1), (.42, .6), (.74, 0)], v=[(0, 'u', 1), (.25, 'a', .8), (.55, 'a', 1),
    (1, 'x', .4)], ro=.45), 4: dict(T=.46, f=[(0, 190), (.04, 292), (.12, 270), (.3, 190), (.46, 140)],
    a=[(0, 0), (.02, 1), (.14, .8), (.3, .3), (.46, 0)], v=[(0, 'e', .8), (.2, 'a', 1), (1, 'e', .6)], ro=.3)}


def hurt(i):
    p = HURT[i]
    r = rng(700+i)
    T = p['T']
    n = N(T)
    a = curve(p['a'], n)*np.exp(.1*wander(n, 12, r))
    f = curve(p['f'], n, log=True)*np.exp(.018*wander(n, 9, r))
    q = np.clip(p['ro']+.25*wander(n, 7, r), 0, .85)
    x = voice(f, a, mouth(p['v']), MAN, r, rd=.48+.5*(1-a), rough=q, breath=.035, jit=.012, shim=.07, per=.2, mod=1.2,
        hiss=.005, airlp=3500)
    x = k1(lp(drive(k1(x), 1.5, .05), 5500, 1))
    y = np.zeros(N(T+.75))
    put(y, x, .045)
    out = air(curve([(0, 0), (.06, .8), (.2, .5), (.42, 0)], N(.42)), mouth([(0, 'x', .7), (1, 'e', .6)]), MAN, r)
    put(y, k1(lp(out, 3800, 1)), .045+T*.8, .07)
    put(y, thud(r, 78, .12), 0, .42)
    put(y, cloth(.2, r), .004, .16)
    put(y, k1(rip(r)), .012, .16 if i != 3 else 0)
    return fade(wet(y, room(r, .25, .18), .07)[:len(y)], .001, .12)


def breath(i):
    """three heavy gasps after a sprint"""
    r = rng(710+i)
    y = zeros(3.1)
    t = .02
    g = 1.
    for j in range(3):
        a, b = r.uniform(.34, .42), r.uniform(.42, .54)
        e = curve([(0, 0), (a*.4, 1), (a*.8, .8), (a, 0)], N(a))
        x = air(e, mouth([(0, 'e', .8), (.5, 'a', .8), (1, 'x', .6)]), MAN, r, 420, .3)
        put(y, k1(lp(x, 4200, 1)), t, .62*g)
        e = curve([(0, 0), (b*.16, 1), (b*.55, .55), (b, 0)], N(b))
        x = air(e, mouth([(0, 'a', .7), (.5, 'x', .7), (1, 'o', .8)]), MAN, r, 180, .15)
        put(y, k1(lp(x, 2600, 1)), t+a+.02, .85*g)
        v = voice(curve([(0, 128), (b, 96)], N(b))*np.exp(.02*wander(N(b), 6, r)), e**1.5,
            mouth([(0, 'a', .7), (1, 'x', .5)]), MAN, r, rd=2.4, rough=.25, breath=.35, jit=.02, shim=.12)
        put(y, k1(v), t+a+.02, (.26, .16, .09)[j]*g)
        t += a+b+r.uniform(.03, .1)
        g *= .88
    return fade(y[:N(t+.05)], .005, .1)


GR = {1: dict(T=2.0, f=[(0, 104), (.5, 148), (1.2, 140), (2.0, 92)], v=[(0, 'm', 1), (.2, 'x', .7), (.5, 'a', .8),
    (.8, 'a', .6), (1, 'x', .3)]), 2: dict(T=2.6, f=[(0, 92), (.8, 118), (1.6, 166), (2.1, 138), (2.6, 84)],
    v=[(0, 'm', 1), (.3, 'e', .4), (.6, 'a', 1.), (.85, 'a', .5), (1, 'm', 2)]),
    3: dict(T=1.6, f=[(0, 150), (.25, 172), (.9, 128), (1.6, 88)], v=[(0, 'a', .5), (.3, 'a', .9), (.7, 'o', 1),
    (1, 'm', 1)])}


def growl_man(i, rough=.22, under=.45, am=.40, throat_=.35, seed=0):
    """a man's throat doing what it should not. His own voice is still in it, he tries to hold the other one back"""
    from wolf import throat
    p = GR[i]
    r = rng(720+i+seed)
    T = p['T']
    n = N(T)
    hold = 1-.45*np.clip(wander(n, 3.2, r)-.4, 0, 1)
    a = curve([(0, 0), (T*.12, .6), (T*.5, 1), (T*.8, .7), (T, 0)], n)*hold*np.exp(.1*wander(n, 9, r))
    f = curve(p['f'], n, log=True)*np.exp(.03*wander(n, 4, r))
    turn = curve([(0, .2), (T*.35, .5), (T*.6, 1), (T, .7)], n)
    x = voice(f, a, mouth(p['v']), MAN, r, rd=.6, rough=np.clip(rough+.2*wander(n, 4, r)+.2*turn, .05, .95),
        breath=.10, jit=.02, shim=.1, per=.3, mod=1.4, airlp=3000)
    y = voice(f*.5, a*turn, mouth(p['v']), MAN*1.08, r, rd=.9, rough=np.clip(.6+.2*wander(n, 3, r), .3, 1),
        breath=.08, jit=.04, shim=.15, per=.45, mod=1.7)
    w = throat(f*1.05, a*turn, r, L=.21, jaw=(.1, .25, .2, .1), tongue=.3, breath=.25, top=3600)
    ph = np.cumsum(29*np.exp(.25*wander(n, 5, r)))/SR
    z = (k1(x)+under*k1(y))*(1-am*(.5+.5*np.cos(2*np.pi*ph))*turn)+throat_*k1(w)
    z = lp(drive(k1(z), 1.6, .1), 3800, 1)
    z += spit(n, a, 30, r)*.04
    o = np.zeros(N(T+.75))
    put(o, z, 0)
    g = air(curve([(0, 0), (.13, 1), (.3, .6), (.42, 0)], N(.42)), mouth([(0, 'e', .8), (1, 'a', .6)]), MAN, r, 400)
    put(o, k1(lp(g, 3600, 1)), T+.08, .16)
    o = peq(o, 130, 2, .8)
    return fade(wet(o, room(r, .3, .2), .08)[:len(o)], .01, .1)


# No language is spoken in this game. The mouths below draw their syllables by chance, and chance can say a word:
# so every new syllable is tried against the short words these sounds could make, and a consonant that completes one is swapped.
WORDS = set("""так така таке таки такі таку тата тато тату тати тит тета тест тес тік тіка тіки тікай тікати тітка тіто тихо тиха тихе тихі тиху тик тут тута туга туго тугу тугі туш туша тушу туші туче тахта хто хата хату хати хаті хат хай хаки хек хеку хіт хіти хук хука хутко хуе хуі хуя хуй хує хуїк хаха хихи хіхі ахи аха ага ого угу еге ухо уха оха ох
кат ката кату кати кіт кота коту коти кит кита кути кут кута куту куті куш куша кіш киш каша кашу каші каса касу каси касі коса косу коси косі кос кіс коха кока кака каку каки кеша кеш кето саша сашу саші саго сага сагу саги сак сік сіка соки соку сок сука суку суки суко сук суки сука суто сут суті сут сита сито ситу ситі сите сіті сітка сіто суха сухо сухе сухі суху суша сушу суші соха соху сохи сіси сиси сос соса соси сот сота соте соти сто стек
шах шахи шаха шаху шита шити шито шиті шок шоку шоки шик шика шут шути шука шуха шукай шукати гак гака гаки гаку гас гасу гаси гасі гік гук гука гуки гуку гоша гоше гуса гуси гусі гута гату гаті фата фату фати фак факт факти фіг фіга фігу фіги фіксу фото фуга феса оса осу оси осі ота оте ото оту оті отак отут отож око ока оку ату атас атака атаку ікс іти ішак ішов ука утік утіка етика ешафот
мама маму мами мамо мамі мам мій мої моє мое мою моя моєї має мае маю мае мию миє мию мию маємо маєм мемо мем мумі мему мимо мими міміка мима міми йому його йой їм їй їі яма яму ями ємо їми йме уйма йти йшов уйми айма амі ума уму уми емо ім іма іму оми ому аму хам хама хами хаму хома хому тама там тому""" .split())
SAID = []  # what the mouths did, for the check
CYR = dict(s='с', z='ш', t='т', k='к', h='х', f='ф', x='х', m='м', i='й')
VOW = dict(a='а', o='о', e='е', u='у', i='і', x='и')


def spoken(said, near=None):
    """every way an ear could write down the last syllables: with the first, the second or both parts of a gliding vowel; h as a soft or a hard one"""
    out = []
    for pick in ((0,), (1,), (0, 1)):
        t = ''.join(' ' if c == ' ' else (CYR[c] if near is None else near.get(c, CYR[c]))
            +''.join(VOW[q] for q in ([v, w][j] for j in pick) if q)[:1 if v == w else 2] for c, v, w in said)
        out += [t, t.replace('х', 'г')]
    return out


def said_word(said, near=None, back=False):
    return any(w in (t[::-1] if back else t) for t in spoken(said, near) for w in WORDS if len(w) > 2)


SOFT = dict(x='', m='м', i='й')  # a murmur has no friction: its closures are lips, tongue or nothing


def babble(T, r, rate=4.6, open_=1., mumble=.35):
    """a mouth that moves as if it spoke: vowels and closures, no language"""
    sh, env, t = [(0, 'm', 1)], [(0, 0)], .03
    me = []
    SAID.append((' ', '', ''))
    while t < T-.2:
        d = r.uniform(.7, 1.35)/rate
        v = r.choice(list('aoeuix'), p=[.2, .2, .2, .12, .12, .16])
        c = r.choice(['m', 'x', 'i'])
        c = next((q for q in (c, 'x', 'i', 'm') if not said_word(me[-3:]+[(q, v, v)], SOFT)), 'x')
        me.append((c, v, v))
        SAID.append(me[-1])
        sh += [(t/T, c, r.uniform(.1, .5)), ((t+d*.45)/T, v, open_*r.uniform(.5, 1.1))]
        s = r.uniform(.5, 1)
        env += [(t, s*mumble), (t+d*.35, s), (t+d*.8, s*.7)]
        t += d
        if r.random() < .16:
            env += [(t, .02), (t+.12, .02)]
            sh.append((t/T, 'm', 1))
            t += r.uniform(.12, .3)
    return sh+[(1, 'm', 1)], env+[(T, 0)]


def talk(T, r, f0, L=MAN, rate=4.6):
    n = N(T)
    sh, env = babble(T, r, rate)
    a = np.interp(np.arange(n)/SR, *np.array(env).T)
    a = lp(a, 18, 1)
    f = f0*np.exp(.09*wander(n, 1.1, r)+.05*wander(n, 3.5, r)-.12*np.arange(n)/n)
    return voice(f, a, mouth(sh, 800), L, r, rd=1.1, rough=.12, breath=.08, jit=.01, shim=.05, hiss=.03)


def radio():
    r = rng(730)
    T = 6.6
    n = N(T)
    lvl = curve([(0, 1), (.7, .8), (1.3, .42), (3.9, .34), (4.5, .75), (5.6, .9), (T, .8)], n)
    hiss = shaped(n, r, [(60, -40), (260, -6), (700, 0), (2600, -3), (4200, -16),
        (8000, -40)])*lvl*np.exp(.25*wander(n, 1.6, r)+.12*wander(n, 11, r))
    k = r.poisson(70*T)
    cr = pings(n, r.random(k)*T, r.uniform(500, 3200, k), r.uniform(.0004, .003, k), r.pareto(1.5, k).clip(0, 12)*.35)
    t = np.arange(n)/SR
    f = curve([(0, 2900), (.45, 900), (.75, 180), (.95, 640), (1.25, 90), (1.6, 60), (4.0, 70), (4.4, 420),
        (4.75, 1500), (5.2, 2600), (T, 3300)], n)*np.exp(.02*wander(n, 7, r))
    w = np.sin(2*np.pi*np.cumsum(f)/SR+.6*np.sin(2*np.pi*50*t))
    w = w+.35*w*w*np.sign(w)
    wa = curve([(0, .12), (.4, .3), (.9, .24), (1.3, .05), (3.9, .04), (4.5, .22), (5.1, .1), (T, .02)], n)
    v = np.zeros(n)
    put(v, k1(talk(2.9, r, 118)), 1.1, 1)
    put(v, k1(talk(1.3, r, 196, .15, 5.4)), 3.55, .55)
    fad = np.clip(.62+.4*wander(n, 1.9, r), .06, 1.2)*curve([(0, 0), (1.0, 0), (1.35, 1), (3.9, .9), (4.6, .15),
        (5.2, 0)], n)
    v = v*(1+.55*np.sin(2*np.pi*np.cumsum(curve([(0, 31), (2.2, 9), (3.3, 38), (T, 21)], n))/SR))
    v = drive(bp(v, 420, 2300, 2)*3.2*fad, 2.4, .2)
    x = hiss*.34+cr*.3+w*wa*.42+v*.8
    x = bp(drive(x, 1.5, .1), 280, 3400, 2)
    x = peq(peq(x, 950, 5, 1.6), 2100, 4, 2.2)
    for tt, g in ((.0, .9), (T-.12, .8)):
        put(x, modes(np.r_[1, -.8, np.zeros(N(.05))], [900, 2300, 3900], [.02, .012, .008], [1, .8, .4]), tt, g*.6)
    x += .02*np.sin(2*np.pi*100*t)*np.abs(np.sin(2*np.pi*50*t))
    return fade(wet(x, room(r, .22, .14), .12)[:n], .002, .09)


def lisp(T, r, rate=5.4, L=.17, soft=1., back=False):
    """whispered syllables of no language: hiss, stop or breath in front of an open mouth without voice"""
    n = N(T)
    y = np.zeros(n)
    t = .04
    run = 0
    stop = r.integers(4, 8)
    me = []
    while t < T-.3:
        c = r.choice(list('sztkhfx'), p=[.24, .16, .16, .12, .16, .06, .10])
        c = next((q for q in (c, *'fhszx') if not said_word(me[-3:]+[(q, '', '')], None, back)), c)
        dv = r.uniform(.085, .17)
        dc = dict(s=.10, z=.11, t=.03, k=.035, h=.05, f=.07, x=.09)[c]*r.uniform(.8, 1.3)
        m = N(dc+.02)
        e = np.hanning(m) if c not in 'tk' else np.exp(-np.arange(m)/(SR*.009))
        lo, hi, g = dict(s=(4600, 9000, .55), z=(2300, 5200, .62), t=(3000, 7800, .7), k=(1400, 3600, .75),
            h=(500, 2600, .3), f=(1500, 8000, .25), x=(900, 2600, .55))[c]
        put(y, k1(bp(white(m, r), lo, hi, 2)*e), t, g*r.uniform(.6, 1))
        v = r.choice(list('aoeuix'))
        w = r.choice(list('aoeuix'))
        v, w = next((p for p in ((v, w), (w, v), ('x', w), (v, 'x'), ('o', 'o'), ('u', 'u'), ('e', 'e'), ('i', 'i'),
            ('a', 'a'), ('x', 'x'), ('e', 'u'), ('u', 'o'), ('o', 'e')) if not said_word(me[-3:]+[(c, *p)], None,
            back)), ('x', 'x'))
        me.append((c, v, w))
        SAID.append(me[-1])
        q = N(dv)
        ev = curve([(0, .2), (dv*.3, 1), (dv*.75, .6), (dv, 0)], q)
        x = air(ev, mouth([(0, v, .5), (.35, v, 1), (1, w, .5)]), L, r, 300, .8)
        put(y, k1(hp(lp(x, 6500, 1), 450, 1)), t+dc*.8, .6*soft*r.uniform(.6, 1))
        t += dc*.8+dv*r.uniform(.85, 1.1)
        run += 1
        if run >= stop:
            SAID.append((' ', '', ''))
            me = []
            t += r.uniform(.18, .4)
            run = 0
            stop = r.integers(3, 8)
    return y


def whisper(i, seed=0, back_=.38, wet_=.10):
    """many mouths close to the ear, one of them breathes backwards; water and wood under it"""
    r = rng(740+i+seed)
    T = (3.2, 2.7, 3.7)[i-1]
    n = N(T)
    y = lisp(T, r, L=.172)
    SAID.append(('|', '', ''))
    put(y, lisp(T-.4, r, L=.15), .3, .55)
    SAID.append(('|', '', ''))
    b = lisp(T-.5, r, L=.185, back=True)[::-1]
    put(y, b, .15, back_)
    f = curve([(0, 96), (T*.5, 104), (T, 82)], n)*np.exp(.02*wander(n, 2, r))
    g = voice(f, np.clip(wander(n, 2.2, r)*.6+.4, 0, 1.5), mouth([(0, 'm', 1), (.5, 'o', .6), (1, 'm', 1)]), .2, r,
        rd=2.6, rough=.35, breath=.5, jit=.02, shim=.1)
    y = k1(y)+.10*k1(lp(g, 700, 2))*np.hanning(n)**.5
    ir = hall(r, 1.9, 1.5)
    back = conv(y[::-1], ir)[:n+N(.5)][::-1]
    z = np.zeros(n+N(1.5))
    put(z, k1(back)*.16, 0)
    put(z, k1(y), .5, 1.)
    k = r.poisson(6*T)
    at = np.sort(r.random(k))*T
    fb = 260*3.2**r.random(k)
    z += pings(len(z), at+.3, fb, r.uniform(.012, .035, k), r.uniform(.1, 1, k)*.05, fb*r.uniform(1.5, 5, k),
        rise=.003)
    return fade(wet(z, ir, wet_)[:len(z)], .2, .8)


def beak(r, F=200):
    """short throat, the beak opens and shuts within one call"""
    o = np.clip(np.sin(np.pi*np.linspace(.06, .97, F))**.7*r.uniform(.85, 1.15), .05, 1.2)[:, None]
    w = np.exp(.10*wander(F, 5, r))[:, None]
    return lambda x: np.clip((.5+.45*x[None])*w+o*3.4*np.clip((x[None]-.55)/.45, 0, 1)**1.3, .18, 9)


def caw1(r, f0=430, d=.38, L=.105, rough=.34, drop=.72, os=2):
    """raven: slack membranes, almost a rattle, strong band at one to two kHz"""
    n = N(d)
    f = curve([(0, f0*.66), (d*.14, f0*1.02), (d*.4, f0*1.08), (d*.75, f0*.95), (d, f0*drop)], n,
        log=True)*np.exp(.02*wander(n, 14, r))
    a = curve([(0, 0), (d*.07, 1), (d*.6, .85), (d*.86, .5), (d, 0)], n)*np.exp(.14*wander(n, 25, r))
    ph = np.cumsum(66*np.exp(.12*wander(n, 9, r)))/SR
    am = 1-.38*(.5+.5*np.cos(2*np.pi*ph))**1.4
    q = np.clip(rough+.3*wander(n, 8, r)*(np.arange(n)/n), .05, .95)
    x = voice(f, a, beak(r), L, r, rd=.42, rough=q, breath=.03, jit=.012, shim=.09, per=.25, mod=1.4, airlp=4000,
        gl=.8, loss=.994)
    x = k1(drive(k1(x*am), 1.7, .1))
    return lp(hp(x, 330, 1), 5600, 2)


def croak(r, peak, end, d):
    """the hollow raven: folds pulled long, throat round, the beak nearly shut. No rattle in it"""
    n = N(d)
    f = curve([(0, peak*.7), (d*.12, peak*.96), (d*.32, peak), (d*.6, peak*.82), (d, end)], n,
        log=True)*np.exp(.012*wander(n, 9, r))
    a = curve([(0, 0), (d*.12, 1), (d*.5, .8), (d*.8, .3), (d, 0)], n)
    return k1(voice(f, a, muzzle([.075, .15, .045], .7, throat=5), .19, r, rd=2., rough=.08, breath=.12, jit=.012,
        shim=.06, airlp=4000))


def caw(i, seed=0):
    r = rng(750+i+seed)
    y = zeros(2.8)
    t = .01
    f0 = (415, 388, 450)[i-1]
    if i == 2:
        for d, g in ((.40, 1.), (.34, .8)):
            put(y, croak(r, 1100*r.uniform(.96, 1.04), 800, d), t, g)
            t += d+r.uniform(.16, .26)
    else:
        for j in range((2, 0, 3)[i-1]):
            d = r.uniform(.3, .36)
            put(y, caw1(r, f0*r.uniform(.96, 1.04), d, r.uniform(.1, .11), r.uniform(.28, .5), .74), t,
                r.uniform(.8, 1))
            t += d+r.uniform(.14, .24)
    return fade(wet(y[:N(t+.9)], forest(r, .35, 1.6), .42)[:N(t+.9)], .001, .5)


def wings(T, r, rate, g0, away):
    """one bird leaving: every stroke is a dull push of air with feathers on top"""
    n = N(T)
    y = np.zeros(n)
    t = r.uniform(0, .5)
    j = 0
    while t < T-.2:
        d = r.uniform(.08, .115)
        m = N(d)
        e = np.hanning(m)**1.3
        x = bp(white(m, r), 120, 900, 1)*e+.35*bp(white(m, r), 1500, 5200, 1)*e**2
        c = np.exp(-away*t)
        put(y, lp(k1(x), 900+4500*c, 1), t, g0*c*r.uniform(.7, 1.1))
        t += (1+.25*min(1, t/1.5))/rate*r.uniform(.92, 1.08)
        j += 1
    return y


def crows(i):
    r = rng(760+i)
    T = 6.2
    n = N(T)
    y = np.zeros(n)
    for j in range(17):
        put(y, wings(T-r.uniform(0, .7), r, r.uniform(6.2, 8.6), r.uniform(.35, 1), r.uniform(.45, .95)),
            r.uniform(0, .75), .5)
    for j in range(26):
        t = .05+r.gamma(1.7, .95)
        near = np.exp(-.38*t)
        d = r.uniform(.2, .34)
        x = caw1(r, r.uniform(430, 640), d, r.uniform(.08, .1), r.uniform(.2, .55), r.uniform(.7, .9))
        put(y, lp(x, 1500+4500*near, 1), min(t, T-1), r.uniform(.25, .9)*near*.8)
    b = leaves(1.6, r, 260, 900, 6000, curve([(0, .3), (.15, 1), (.6, .4), (1.6, 0)], N(1.6)))
    put(y, b, 0, .35)
    return fade(wet(y, forest(r, .3, 2), .3)[:N(T+.6)], .002, 1.)


TABLE = {
    **many('hurt', hurt, (1, 2, 3, 4), -15),
    **many('breath', breath, (1, 2, 3), -20),
    **many('growl', growl_man, (1, 2, 3), -16),
    'radio': lambda: save('radio', radio(), -19),
    **{f'whisper_{j}': (lambda j=j, a=a: save(f'whisper_{j}', whisper(*a), -21)) for j,
        a in enumerate(((1, 70), (1, 10), (3, 150)), 1)},
    **{f'caw_{j}': (lambda j=j, a=a: save(f'caw_{j}', caw(*a), -15)) for j, a in enumerate(((1, 0), (1, 30), (3, 30)),
        1)},
    **many('crows', crows, (1, 2), -14)
}
