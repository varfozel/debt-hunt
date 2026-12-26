"""what the Animator will do: an upper body clip over a full body clip through a mask"""
from core import *; import store
KIDS={n:[m for m in NAMES if PAR[m]==n] for n in NAMES}
def under(b): o=[b]; [o.extend(under(c)) for c in KIDS[b]]; return o
MASK=dict(leftarm=under('LeftShoulder'),rightarm=under('RightShoulder')); MASK['arms']=MASK['leftarm']+MASK['rightarm']; MASK['upper']=['Chest','UpperChest','Neck','Head']+MASK['arms']      # neck and head too: when the chest turns for a throw or the spear the eyes stay on the target
def layer(who,base,*over,frames=None):
    """over: (clip, mask or None = its own, first frame)"""
    A=store.load(who,base); n=frames or A.n; i=np.arange(n)%A.n if A.meta['loop'] else np.minimum(np.arange(n),A.n-1); A=pick(A,i); A.meta=store.load(who,base).meta; L=A.L(); L={b:np.array(np.broadcast_to(L[b],(n,3,3))) for b in NAMES}
    for o in over:
        c,m,f0=(o+(None,0))[:3] if isinstance(o,tuple) else (o,None,0); O=store.load(who,c); m=m or O.meta['mask']; j=(np.arange(n)-f0); ok=(j>=0) if O.meta['loop'] else (j>=0)&(j<O.n); j=j%O.n if O.meta['loop'] else np.clip(j,0,O.n-1); Lo=O.L()
        for b in MASK[m]:
            x=np.broadcast_to(Lo[b],(O.n,3,3))[j]; L[b]=np.where(ok[:,None,None],x,L[b])
    t=Track(A.P,n); t.hips(A.root,L['Hips'])
    for b in NAMES:
        if b!='Hips': t.turn(b,L[b])
    t.loc=A.loc; t.meta=A.meta; return t
