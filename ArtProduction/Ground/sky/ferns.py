"""Ferns and vetches: every leaf had the same bluish green, in the shade they looked like plastic. Late autumn: olive, some yellow, some rust, brown stems.
Changes the colours in Cover3.asset and Cover4.asset only. Shapes, order and the wind in the fourth number stay."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re,struct,numpy as np
R=(DH_WORK + '/'); D='Assets/Art/VisualPrototype/Canopy/'; lum=np.array((.2126,.7152,.0722))
#          tones of the leaves with their share                                                                      stems
PLANTS={3:([((.074,.084,.023),.62),((.052,.066,.020),.16),((.128,.104,.030),.15),((.088,.054,.024),.07)],(.062,.050,.024)),
        4:([((.080,.080,.023),.44),((.056,.064,.020),.16),((.122,.086,.027),.24),((.096,.050,.022),.16)],(.070,.048,.022))}
def parts(P,I):
    up=list(range(len(P)))
    def top(x):
        while up[x]!=x: up[x]=up[up[x]]; x=up[x]
        return x
    at={}
    for i,p in enumerate(P):
        k=tuple(np.round(p,4))
        if k in at: up[top(i)]=top(at[k])
        else: at[k]=i
    for a,b,c in I: up[top(a)]=top(b); up[top(b)]=top(c)
    out={}
    for i in range(len(P)): out.setdefault(top(i),[]).append(i)
    return list(out.values())
for n,(tones,stem) in PLANTS.items():
    f=D+f'Cover{n}.asset'; t=open((DH_PROJECT + '/')+f,encoding='utf-8',newline='').read(); rng=np.random.default_rng(40+n)
    count=int(re.search(r'm_VertexCount: (\d+)',t)[1]); raw=bytes.fromhex(re.search(r'_typelessdata: (\w+)',t)[1]); assert len(raw)==count*28
    d=np.frombuffer(raw,'<f4').reshape(count,7).copy(); I=np.frombuffer(bytes.fromhex(re.search(r'm_IndexBuffer: (\w+)',t)[1]),np.uint16).reshape(-1,3); assert I.max()<count
    old=d.copy(); names={'stem':0}; share=np.cumsum([p for _,p in tones]); share/=share[-1]; turn=rng.uniform(0,1); lot=rng.permutation(7)/7
    for ids in parts(d[:,:3],I):
        c=old[ids,3:6]; shade=(c@lum)/max((c@lum).mean(),1e-6)
        # A leaf is small and broad. Stems and leaf stalks are about 1 cm wide, the shoots that grow together have 60 corners.
        q=d[ids,:3]; m=q.mean(0); broad=np.linalg.svd(q-m,compute_uv=False)[1]/np.sqrt(len(q))*2
        if len(ids)>12 or broad<.025: tone=np.array(stem); names['stem']+=1
        else:
            # A shoot turns as a whole: the leaves on one side of the plant have nearly the same tone, some are ahead of the others.
            side=int((np.arctan2(m[2],m[0])/(2*np.pi)+turn)%1*7); u=(lot[side]+rng.uniform(0,.3))%1
            k=int(np.searchsorted(share,u,side='right')); k=min(k,len(tones)-1); tone=np.array(tones[k][0])*rng.uniform(.88,1.12); names[k]=names.get(k,0)+1
        d[ids,3:6]=tone*np.clip(shade,.6,1.5)[:,None]
    assert (d[:,:3]==old[:,:3]).all() and (d[:,6]==old[:,6]).all()
    m=lambda a: a[:,3:6].mean(0).round(3); print(f'Cover{n}: {count} corners, parts {names}, mean colour {m(old)} -> {m(d)}, brightness {(m(old)@lum):.3f} -> {(m(d)@lum):.3f}')
    new,k=re.subn(r'_typelessdata: \w+','_typelessdata: '+d.astype('<f4').tobytes().hex(),t); assert k==1 and len(new)==len(t)
    open(R+'work/forest_fern/'+f,'w',encoding='utf-8',newline='').write(new); d.astype('<f4').tofile(R+f'work/forest_lab/raw/Cover{n}.bin')
