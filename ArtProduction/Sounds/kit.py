"""Compares the sounds in CampaignKit.asset with cues.json, or writes them there.

  python kit.py            says what is different
  python kit.py --write    makes the list in the asset the same as cues.json. Save and close Unity first"""
import json
import os
import re
import sys

from dsp import HERE, PROJECT

ASSET = os.path.join(PROJECT, 'Assets', 'Campaign', 'Resources', 'CampaignKit.asset')
BLOCK = re.compile(r'^  sounds:.*?(?=^  \w+:)', re.M | re.S)


def guid(clip):
    """the name Unity knows the file by"""
    p = os.path.join(PROJECT, clip+'.meta')
    if not os.path.exists(os.path.join(PROJECT, clip)) or not os.path.exists(p):
        sys.exit(f'{clip} or its .meta is not in the project. Nothing was written.')
    return re.search(r'^guid: ([0-9a-f]{32})', open(p, encoding='utf8').read(), re.M)[1]


def main():
    cues = json.load(open(os.path.join(HERE, 'cues.json'), encoding='utf8'))
    text = open(ASSET, encoding='utf8', newline='').read()
    old = BLOCK.search(text)[0]
    new = '  sounds:\n'
    for cue, clips in sorted(cues.items()):
        new += f'  - name: {cue}\n    clips:\n'
        new += ''.join(f'    - {{fileID: 8300000, guid: {guid(c)}, type: 3}}\n' for c in clips)

    def parts(block):
        return {m[1]: m[2] for m in re.finditer(r'  - name: (\S+)\s+clips:(.*?)(?=^  - name: |\Z)', block, re.M | re.S)}
    a, b = parts(old.replace('\r\n', '\n')), parts(new)
    lost = sorted(set(a)-set(b))
    changed = sorted(c for c in b if a.get(c) != b[c])
    print(f'cues.json has {len(b)} cues, the asset has {len(a)}.', 'They are the same.' if not lost and not changed else '')
    if changed:
        print('new or different in cues.json:', ' '.join(changed))
    if lost:
        print('only in the asset:', ' '.join(lost))
    if '--write' in sys.argv and (changed or lost):
        if lost:
            sys.exit('Nothing was written: these cues would be lost. Add them to cues.json first.')
        if '\r\n' in text:
            new = new.replace('\n', '\r\n')
        open(ASSET, 'w', encoding='utf8', newline='').write(text.replace(old, new))
        print('CampaignKit.asset is written.')


if __name__ == '__main__':
    main()
