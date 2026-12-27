"""How the two plants are built: size of the connected parts, their length, how thin they are, their old colour."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re,sys,numpy as np
sys.argv=['x']; src=open((DH_WORK + '/work/forest_lab/ferns.py'),encoding='utf-8').read(); ns={}
exec(src[src.index('def parts'):src.index('for n,(tones')],{'np':np},ns); parts=ns['parts']
for n in (3,4):
    t=open(f'{DH_PROJECT}/Assets/Art/VisualPrototype/Canopy/Cover{n}.asset',encoding='utf-8',newline='').read()
    c=int(re.search(r'm_VertexCount: (\d+)',t)[1]); d=np.frombuffer(bytes.fromhex(re.search(r'_typelessdata: (\w+)',t)[1]),'<f4').reshape(c,7)
    I=np.frombuffer(bytes.fromhex(re.search(r'm_IndexBuffer: (\w+)',t)[1]),np.uint16).reshape(-1,3)
    print(f'Cover{n}: {c} corners, {len(I)} triangles, size {np.ptp(d[:,:3],0).round(2)}'); kinds={}
    for ids in parts(d[:,:3],I):
        p=d[ids,:3]; q=p-p.mean(0); s=np.linalg.svd(q,compute_uv=False)/np.sqrt(len(p))*2; col=tuple(d[ids,3:6].mean(0).round(3)); g=d[ids,4]/np.maximum(d[ids,3],1e-6)
        kinds.setdefault(len(ids),[]).append((*s.round(3),p[:,1].min().round(2),p[:,1].max().round(2),g.mean().round(2),*col))
    for k,v in sorted(kinds.items()):
        a=np.array(v,float); print(f'  {k:3d} corners x {len(v):3d}: length {a[:,0].mean():.3f} width {a[:,1].mean():.3f} thick {a[:,2].mean():.3f} low {a[:,3].mean():.2f} high {a[:,4].mean():.2f} green/red {a[:,5].min():.2f}..{a[:,5].max():.2f} colour {a[:,6:].mean(0).round(3)}')
