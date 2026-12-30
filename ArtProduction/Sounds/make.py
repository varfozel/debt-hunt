"""Makes the sounds of the game. README.md says what is where.

  python make.py --list                  every cue with its clips and the program that makes them
  python make.py bell                    all clips of one cue
  python make.py bell_2 "step_*"         single clips, or a pattern
  python make.py --all                   everything
  python make.py bell --install          and puts the new clips into the project

New clips go to out/. The project is not touched without --install."""
import argparse
import fnmatch
import glob
import os
import re
import shutil
import sys
import time
import uuid

import numpy as np

import dsp

# archive comes last, it takes clips of the others
MODULES = 'ui foley machines human wolf mechanics nature places toil bench music archive'.split()


def everything():
    """clip name -> (program, path under Assets/Audio, maker)"""
    out = {}
    for m in MODULES:
        for key, make in __import__(m).TABLE.items():
            path = key if '/' in key else 'Campaign/'+key
            out[path.split('/')[1]] = (m, path+'.wav', make)
    return out


def cue_of(clip):
    """bell_2 is a clip of the cue bell"""
    return re.sub(r'_\d+$', '', clip)


def seam(x):
    """A loop is played twice and the join is compared with the rest: the step from sample to sample, and the change of
    the spectrum. Gives (step, change at the seam, largest usual change inside)"""
    m = x.mean(1)
    step = abs(m[0]-m[-1])/(np.percentile(np.abs(np.diff(m)), 99.9)+1e-9)

    def change(s):
        w = np.lib.stride_tricks.sliding_window_view(s, 1024)[::512]*np.hanning(1024)
        return np.abs(np.diff(np.log10(np.abs(np.fft.rfft(w, axis=1))**2+1e-7), axis=0)).mean(1)
    inside = change(m[:44100*20])
    at = change(np.concatenate([m[-22050:], m[:22050]]))
    k = len(at)//2
    z = (inside-inside.mean())/(inside.std()+1e-9)
    return step, (at[k-2:k+3].max()-inside.mean())/(inside.std()+1e-9), np.percentile(z, 99.5)


def remarks(path, loop):
    """what is wrong with a finished clip"""
    x, sr = dsp.read_wav(path)
    out = []
    peak = 20*np.log10(np.abs(x).max()+1e-9)
    if peak > -.9:
        out.append(f'peak {peak:.1f} dB, want -1 or less')
    if np.abs(x.mean(0)).max() > 1e-3:
        out.append('the wave is not centred on zero')
    if loop:
        step, at, inside = seam(x)
        if step > 1.5:
            out.append(f'the seam clicks ({step:.1f})')
        if at > max(4, inside*1.15):
            out.append(f'the sound changes at the seam ({at:.1f}, usual {inside:.1f}); fine if the loop begins on a beat')
    elif np.abs(x[0]).max() > .004 or np.abs(x[-1]).max() > .004:
        out.append('it does not begin or end in silence')
    return out


META = '''fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: {form}
    quality: {quality}
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData: 
  assetBundleName: 
  assetBundleVariant: 
'''


def meta(target, loop):
    """The .meta of a clip the project does not have yet: the settings of another clip of its cue, or by length"""
    guid = uuid.uuid4().hex
    folder, name = os.path.split(target)
    for other in sorted(glob.glob(os.path.join(folder, cue_of(name[:-4])+'_*.wav.meta'))):
        if cue_of(os.path.basename(other)[:-9]) == cue_of(name[:-4]):
            return re.sub(r'(?m)^guid: \w+', 'guid: '+guid, open(other, encoding='utf8').read())
    x, sr = dsp.read_wav(target)
    # long ones and loops stay compressed in memory, the others are unpacked when the game loads
    load, form, quality = (1, 1, .8) if loop or len(x)/sr > 6 else (0, 2, 1)
    return META.format(guid=guid, load=load, form=form, quality=quality)


def install(path, loop):
    """Puts a clip into the project. The .meta of an old clip stays, so every reference to it stays too"""
    rel = os.path.relpath(path, dsp.OUT)
    target = os.path.join(dsp.AUDIO, rel)
    known = os.path.exists(target+'.meta')
    os.makedirs(os.path.dirname(target), exist_ok=True)
    shutil.copyfile(path, target)
    if not known:
        open(target+'.meta', 'w', encoding='utf8', newline='\n').write(meta(target, loop))
    print('   ', 'replaced' if known else 'NEW, add it to cues.json and run kit.py:', 'Assets/Audio/'+rel.replace(os.sep, '/'))


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument('names', nargs='*', help='cues, clips or patterns')
    a.add_argument('--all', action='store_true')
    a.add_argument('--list', action='store_true')
    a.add_argument('--install', action='store_true')
    o = a.parse_args()
    clips = everything()
    want = []
    for name in o.names or (['*'] if o.all or o.list else []):
        hit = [c for c in clips if fnmatch.fnmatchcase(c, name) or cue_of(c) == name]
        if not hit:
            sys.exit(f'Nothing is called {name}. "python make.py --list" shows all names.')
        want += [c for c in hit if c not in want]
    want = [c for c in clips if c in want]
    if not want:
        a.print_help()
    elif o.list:
        for cue in dict.fromkeys(map(cue_of, want)):
            mine = [c for c in want if cue_of(c) == cue]
            print(f'{cue:32s} {clips[mine[0]][0]+".py":14s} {os.path.dirname(clips[mine[0]][1]):9s} {" ".join(mine)}')
        print(len(want), 'clips')
    else:
        start = time.time()
        for c in want:
            before = set(dsp.MADE)
            clips[c][2]()
            for path in set(dsp.MADE)-before:
                for r in remarks(path, dsp.MADE[path]):
                    print('    CHECK:', r)
                if o.install:
                    install(path, dsp.MADE[path])
        print(f'{len(want)} clips in {time.time()-start:.0f} s, in {dsp.OUT}')


if __name__ == '__main__':
    main()
