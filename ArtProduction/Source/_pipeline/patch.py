# Applies literal replacements: blender -b --factory-startup --python patch.py -- patchfile
# Patch file format (repeatable):
# @@@ assets/dh_x.py
# <<<
# old text
# ===
# new text
# >>>
import sys, os
HERE = os.path.dirname(os.path.abspath(__file__))
pf = sys.argv[sys.argv.index('--') + 1]
txt = open(pf, encoding='utf-8').read().replace('\r\n', '\n')
cur = None
blocks = []
lines = txt.split('\n')
i = 0
while i < len(lines):
    ln = lines[i]
    if ln.startswith('@@@ '):
        cur = ln[4:].strip()
        i += 1
        continue
    if ln == '<<<':
        j = lines.index('===', i)
        k = lines.index('>>>', j)
        blocks.append((cur, '\n'.join(lines[i + 1:j]), '\n'.join(lines[j + 1:k])))
        i = k + 1
        continue
    i += 1
for f, old, new in blocks:
    p = os.path.join(HERE, f)
    t = open(p, encoding='utf-8').read().replace('\r\n', '\n')
    if old not in t:
        print('PATCH MISSING', f, '::', old[:80].replace('\n', ' | '))
        continue
    t = t.replace(old, new)
    open(p, 'w', encoding='utf-8', newline='\n').write(t)
    print('patched', f)
