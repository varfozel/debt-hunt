"""writes <work>/deliver/people/README.md: fixed text plus measured numbers (triangles, textures, clips, licences)"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import json,glob,os,numpy as np,cv2
D=(DH_WORK + '/people/data/'); SRC=(DH_WORK + '/work/people/Assets/Art/Production/People/'); OUT=(DH_WORK + '/deliver/people/README.md')
NAME=dict(d1='Debtor_1',d2='Debtor_2',d3='Debtor_3',d4='Debtor_4',col='Collector')
WHO=dict(d1='heavy man of about 56, 1.91 m, faded rust work jacket, grey beard, watch cap, olive rucksack with a bedroll',d2='tall lean man of about 27, 1.87 m, long moss green parka with the hood up, jeans, rubber boots, small daypack',d3='short sturdy woman of about 48, 1.65 m, mustard oilskin coat, wide-brimmed hat, satchel on the right hip',d4='young woman of about 26, 1.74 m, short faded blue denim jacket, scarf, bobble hat, braid, small backpack',col='very tall thin man of about 62, 1.97 m, dark wool coat to the knee, flat cap, leather gloves, ledger on a strap at the left hip')
def tris():
    r=['| Model | LOD0 | LOD1 | LOD2 | What he or she is |','|---|---|---|---|---|']
    for i,n in NAME.items():
        f=f'{D}{i}_game.npz'
        if not os.path.exists(SRC+f'Source/{n}.fbx'): continue
        z=np.load(f); r.append(f"| {n} | "+' | '.join(f"{len(z[f'F{k}'])}" for k in range(3))+f' | {WHO[i]} |')
    for i,n in NAME.items():
        a=n.replace('Debtor','Arms')
        if a!=n and os.path.exists(SRC+f'Source/{a}.fbx'): z=np.load(f'{D}{i}_arms.npz'); r.append(f"| {a} | {len(z['F0'])} | | | sleeves and hands of {n} for the first person view |")
    return '\n'.join(r)
def clips():
    f=SRC+'Source/clips.json'
    if not os.path.exists(f): return 'No movements delivered yet.'
    J=json.load(open(f,encoding='utf-8-sig')); r=['| Clip | Frames (30 per second) | Loop | Speed m/s | Part of the body |','|---|---|---|---|---|']; seen=set()
    for who,v in J.items():
        if not isinstance(v,dict) or 'clips' not in v: continue
        for c in v['clips']:
            if c['name'] in seen: continue
            seen.add(c['name']); r.append(f"| {c['name']} | {c['last']-c['first']} | {'yes' if c.get('loop') else 'no'} | {c.get('speed') or ''} | {c.get('mask','full')} |")
    return 'People with movements: '+', '.join(k for k,v in J.items() if isinstance(v,dict) and 'clips' in v)+'. Frames and speeds below are those of the first one who has the clip; every person has own takes with the same names.\n\n'+'\n'.join(r)
def licences():
    used={}
    for f in glob.glob(D+'*_used.json'):
        who=os.path.basename(f).split('_')[0]
        for i in json.load(open(f)): used.setdefault(i,set()).add(NAME.get(who,who))
    idx={}
    for lib in ('polyhaven','ambientcg'):
        for l in open(f'{DH_LIBRARY}/{lib}/index.jsonl',encoding='utf-8'):
            try: d=json.loads(l)
            except Exception: continue
            idx.setdefault(str(d.get('id')),(lib,d))
    r=['| Material | From | Licence | Page | Used by |','|---|---|---|---|---|']
    for i in sorted(used):
        lib,d=idx.get(i,('?',{})); r.append(f"| {d.get('name',i)} | {dict(polyhaven='Poly Haven',ambientcg='ambientCG').get(lib,lib)} | {d.get('license','?')} | {d.get('page','')} | {', '.join(sorted(used[i]))} |")
    return '\n'.join(r)
def maps():
    r=[]
    for f in sorted(glob.glob(SRC+'Source/*.png')):
        a=cv2.imread(f,cv2.IMREAD_UNCHANGED); r.append(f'`{os.path.basename(f)}` {a.shape[1]}x{a.shape[0]}, {a.shape[2] if a.ndim==3 else 1} channels')
    return '\n'.join('- '+q for q in r)
t=open((DH_WORK + '/people/README.in.md'),encoding='utf-8').read()
for k,f in dict(TRIANGLES=tris,CLIPS=clips,LICENCES=licences,MAPS=maps).items(): t=t.replace('{{'+k+'}}',f())
open(OUT,'w',encoding='utf-8',newline='\n').write(t); print('README',len(t),'characters')
