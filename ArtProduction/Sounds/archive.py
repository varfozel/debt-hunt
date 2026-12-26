"""The files of the older scenes in Assets/Scenes/Archive, under their old names: Assets/Audio/Music, SFX, and the clips we made in Field.
The build of the campaign needs four of them, SFX_Werewolf_*, through Prefabs/Werewolf.prefab."""
from dsp import *
from wolf import leaves, thud
from music import Mix, cello, chase
from nature import gusts, crown, grain


def chase_all():
    a, b = chase()
    f = lambda x: x/dB(integ(x))
    return f(a)+.72*f(b)


# --- beds
def day_wind(T=60., seed=3100, wide=True):
    """a mild day in the pines. Seven crowns, each with a clock of its own, and nothing in it that anybody could wait for:
    no creak, no whistle, no gust that is larger than the others"""
    r = rng(seed)
    n = N(T)
    y = np.zeros((n, 2))
    K = 7
    for j in range(K):
        p = -1+2*j/(K-1)
        g = gusts(n, r, .06+.05*r.random(), .42)*gusts(n, r, .21, .20)
        g = g/g.mean()
        fl = np.exp(.17*wander(n, 1.3, r, True)+.10*wander(n, 3.7, r, True))
        far = r.random()
        x = crown(n, r, g*fl, 160+80*r.random(), 520+260*r.random(), .95)+.055*(1-far*.6)*crown(n, r, (g*fl)**1.4,
            1700, 3000, .6)
        a = (p*.9+1)*np.pi/4
        y += x[:, None]*np.array([np.cos(a), np.sin(a)])*(1-.4*far)
    # the largest gust is held down, so no moment of the loop stands out
    low = np.stack([shaped(n, r, [(28, -12), (70, 0), (160, -5), (420, -24)])*gusts(n, r, .07, .3) for _ in range(2)],
        1)
    y = y/y.std()+.62*low
    e = np.sqrt(np.stack([lp(np.concatenate([(y**2).mean(1)]*2), .12, 1)[n:]], 1).clip(1e-9))
    y = y/(e/e.mean())**.30
    y = shelf(y, 1500, -6, wrap=True)
    return y if wide else y.mean(1)


def night_bed(T=64.):
    """cold air and two strings far below the voice. Between 500 Hz and 4 kHz there is nothing: that is where the forest speaks"""
    r = rng(3200)
    n = N(T)
    t = np.arange(n)/SR
    w = lambda f: round(f*T)/T
    M = Mix(T, True)
    G = [gusts(n, r, .05, .30) for _ in range(2)]
    air = np.stack([shaped(n, r, [(35, -14), (90, -1), (200, 0), (380, -9), (700, -30), (2000, -58)])*g for g in G],
        1)
    y = .30*air
    slow = lambda f, p: .5+.5*np.sin(2*np.pi*w(f)*t+p)
    y += (.17*np.sin(2*np.pi*w(36.7)*t)*slow(.031, 0)+.15*np.sin(2*np.pi*w(36.93)*t+1)*slow(.031, 0)
        +.13*np.sin(2*np.pi*w(55.)*t+2)*slow(.047, 2)+.10*np.sin(2*np.pi*w(77.8)*t)*slow(.016, 4)**2)[:, None]
    for s, m, d, g, p in ((3., 38, 13., .30, -.4), (13.5, 45, 11., .16, .4), (22., 39, 12.5, .26, .3),
        (33., 38, 14., .30, -.2), (45., 34, 11.5, .28, .3), (54.5, 38, 12., .28, 0)):
        M.add(lp(cello(np.array([m, m+.15, m]), d, r, .055, .42, shape=np.hanning(N(d))**.9, vib=.12, beta=.17,
            players=2, bright=2600), 420, 2), s, g, p, .5)
    x = M.out(r, 4.6, -6, 6.)
    y = y+x*1.1
    hiss = np.stack([shaped(n, r, [(3500, -34), (6500, -5), (9500, 0), (13000, -12)])*g for g in G], 1)
    return lp(y, 480, 2, True)+.004*hiss


# --- single sounds: our own cues in the place and at the level of the old files
SFX = dict(Breath_Tired='breath_3', Defib_Zap='defib', ElectroSpear_Shot='spear_1', Fence_Crackle='crackle',
    Flare_Hiss='flare', Flashlight_Click='click_1', Generator_Hum='generator', Pickup_Forage='forage_1',
    Pickup_Loot='pickup_1', Player_Hurt='hurt_1', Sell_Coins='coins_1', Step_Ground='step_dirt_1',
    Step_Swamp='step_mud_1', Step_Wood='step_wood_1', Werewolf_Growl='growl_wolf_2', Werewolf_Roar='roar_2',
    Werewolf_Step='step_wolf_1', Werewolf_Stun='stun_2')
LEVEL = dict(Breath_Tired=-18, Defib_Zap=-12, ElectroSpear_Shot=-12.5, Fence_Crackle=-22, Flare_Hiss=-15,
    Flashlight_Click=-26, Generator_Hum=-20.5, Pickup_Forage=-19, Pickup_Loot=-18, Player_Hurt=-14, Sell_Coins=-17,
    Step_Ground=-20, Step_Swamp=-20, Step_Wood=-20.5, Werewolf_Growl=-14, Werewolf_Roar=-11, Werewolf_Step=-17,
    Werewolf_Stun=-11.5)
LOOPS = ('Fence_Crackle', 'Generator_Hum')


def write(path, x, sr):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    r = rng(1)
    y = np.asarray(x)*32767
    y = y+(r.random(y.shape)-r.random(y.shape))*(np.abs(y) > .02)
    q = np.clip(np.round(y), -32767, 32767).astype('<i2')
    with wave.open(path, 'wb') as w:
        w.setnchannels(1 if q.ndim == 1 else q.shape[1])
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(q.tobytes())


def rate(x, sr, loop):
    """to another sampling rate; a loop is taken round itself, so its seam stays a seam nobody hears"""
    if sr == SR:
        return x
    if loop:
        n = len(x)
        m = int(round(n*sr/SR))
        X = np.fft.rfft(x, axis=0)
        k = m//2+1
        w = np.ones(min(k, len(X)))
        c = int(len(w)*.94)
        w[c:] = np.cos(np.linspace(0, np.pi/2, len(w)-c))**2
        Y = np.zeros((k,)+X.shape[1:], complex)
        Y[:len(w)] = X[:len(w)]*(w if x.ndim == 1 else w[:, None])
        return np.fft.irfft(Y, m, axis=0)*m/n
    return signal.resample_poly(x, sr//100, SR//100, axis=0)


def put_file(rel, x, level, loop, sr=SR, by=None, ceiling=.89):
    """level, limiter, rate, file"""
    by = by or ('I' if loop else 'L')
    x = np.asarray(x, float)
    x = hp(x, 25, 2, wrap=loop)
    x = x-x.mean(0) if loop else x
    for _ in range(4):
        x = x*dB(level-(integ(x) if by == 'I' else l200(x)))
        if loop:
            n = len(x)
            x = limit(np.concatenate([x]*3, 0), ceiling)[n:2*n]
        else:
            x = limit(x, ceiling)
    got = integ(x) if by == 'I' else l200(x)
    y = rate(x, sr, loop)
    y = y*min(1, .891/np.abs(y).max())
    if not loop:
        y = level0(fade(y, .001, .02)) if sr == SR else y
        y[:1] = 0
        y[-2:] = 0
    p = os.path.join(OUT, rel+'.wav')
    MADE[p] = loop
    write(p, y, sr)
    print(f'{rel:38s} {len(y)/sr:7.3f} s {sr} {1 if y.ndim == 1 else y.shape[1]}ch  {by} {got:6.1f} (want {level})  peak {20*np.log10(np.abs(y).max()):5.1f}',
        flush=True)


def cue(name):
    """a clip of the campaign: the new one if it was just made, else the one in the project"""
    p = os.path.join(OUT, 'Campaign', name+'.wav')
    x, sr = read_wav(p if os.path.exists(p) else os.path.join(AUDIO, 'Campaign', name+'.wav'))
    assert sr == SR
    x = x.mean(1)
    # the old controller asks for the next breath after 2.2 s
    return fade(x[:N(2.15)], 0, .4) if name.startswith('breath') else x


def field(kind, j):
    """six boots for the archive scene, dry, 32 kHz, as the old mixes were"""
    r = rng(3300+20*(kind == 'wood')+j)
    x = grain(kind, j+1, r)
    y = zeros(.6)
    put(y, x, .004, 1.)
    put(y, thud(r, 74 if kind == 'dirt' else 98, .07), .006, .45)
    n = N(.36)
    e = curve([(0, .3), (.02, 1), (.10, .5), (.36, 0)], n)
    if kind == 'dirt':
        put(y, k1(leaves(.36, r, 260, 700, 4200, e)), .004, .16)
    return fade(y[:N((.46, .37, .34, .42, .35, .35)[j])], .001, .10)


def entry(rel, make, level, loop=False, sr=SR):
    return {rel: lambda: put_file(rel, make(), level, loop, sr)}


TABLE = {
    **entry('Music/Music_ChaseTension_Loop', chase_all, -19.3, True),
    **entry('Music/Music_DayWind_Loop', day_wind, -31.7, True, 32000),
    **entry('Music/Music_NightAmbient_Loop', night_bed, -25.2, True, 32000),
    **entry('Field/Breeze', lambda: day_wind(28., 3110, False), -26.6, True, 32000)
}
for q, c in SFX.items():
    TABLE.update(entry('SFX/SFX_'+q, lambda c=c: cue(c), LEVEL[q], q in LOOPS))
for k, level in (('dirt', -19.5), ('wood', -17.8)):
    for j in range(6):
        TABLE.update(entry(f'Field/{k.capitalize()}{j}', lambda k=k, j=j: field(k, j), level, False, 32000))
