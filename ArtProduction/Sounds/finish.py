"""finish.py FROM TO   evens out finished clips of the project: what stood more than 6 dB apart from its group, and what began later than 60 ms.
Writes only the clips that change. A second run changes nothing. Run it after make.py when one of these clips was made again."""
import sys, os, wave
import numpy as np
from dsp import SR, integ, l200, limit, dB

LEVEL = {f'wolf_sniff_{i}': -21 for i in (1, 2, 3)} | dict(night=-30.5, ui_message=-28.5, goal_new=-28.5)
GAIN = dict(chase=(-18.1, -.6), chase_near=(-19.1, -.6), last_hunt=(-18.1, -.6))     # chase and chase_near belong together
LOOP = {'night', 'chase', 'chase_near', 'last_hunt'}
LATE = '''bird_2 bird_3 bird_6 distant_2 thunder_3 generator_start swing_2 swing_3 whisper_1 whisper_2 whisper_3 listen_2 noon relic_far stinger_dusk ending_bad'''.split()


def onset(x):
    e = np.sqrt(np.convolve((x**2).mean(1), np.ones(220)/220, 'same'))
    return int(np.argmax(e > e.max()*10**(-30/20)))


def main(a, b):
    for n in sorted({*LEVEL, *GAIN, *LATE}):
        with wave.open(f'{a}/{n}.wav') as w:
            p = w.getparams(); raw = w.readframes(p.nframes)
        assert p.sampwidth == 2 and p.framerate == SR, n
        x = (np.frombuffer(raw, '<i2')/32768.).reshape(-1, p.nchannels); y = x
        ear = integ if n in LOOP else l200
        if n in LATE and onset(x) > .06*SR:
            y = x[onset(x)-int(.035*SR):].copy(); m = int(.02*SR)
            y[:m] *= (.5-.5*np.cos(np.pi*np.arange(m)/m))[:, None]
        want = LEVEL.get(n, GAIN.get(n, (None,))[0])
        if want is not None and abs(ear(x)-want) > .15:
            y = y*dB(want-ear(x))
            if np.abs(y).max() > .89: y = limit(np.concatenate([y]*3), .89)[len(y):2*len(y)] if n in LOOP else limit(y, .89)
        if y is x: continue
        q = np.clip(np.round(y*32767), -32767, 32767).astype('<i2')
        with wave.open(f'{b}/{n}.wav', 'wb') as w: w.setparams(p._replace(nframes=len(q))); w.writeframes(q.tobytes())
        print(f'{n:16s} {ear(x):6.1f} -> {ear(y):6.1f}   begins {onset(x)/44.1:4.0f} -> {onset(y)/44.1:4.0f} ms   {len(x)/SR:6.2f} -> {len(y)/SR:6.2f} s   peak {20*np.log10(np.abs(y).max()):5.1f}')


if __name__ == '__main__': main(*sys.argv[1:3])
