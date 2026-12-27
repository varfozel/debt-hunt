# Final sculpt for baking, one part per process. args: body|head|hands|feet
from detail import *
import skinpaint as SP, sys, time
def boxes():
    fp=np.concatenate([F for F,r in B.FN]); hl=np.minimum(fp.min(0),B.W0+B.HT*.02)-.045; hh=np.maximum(fp.max(0),B.W0+B.HT*.02)+.045; tp=np.concatenate([T for T,r in B.TS]); fl=np.minimum(tp.min(0),J['ball']-[.05,.10,.10])-.045; fh=np.maximum(tp.max(0),J['ball']+[.05,0,.03])+.045; fl[2]=-.01
    m=lambda l,h:(np.array([-h[0],l[1],l[2]]),np.array([-l[0],h[1],h[2]])); return dict(head=[(np.array([-.235,B.HEADP[1]-.085,B.HEADP[2]-.44]),np.array([.235,B.HEADP[1]+.44,B.HEADP[2]+.40]))],hands=[(hl,hh),m(hl,hh)],feet=[(fl,fh),m(fl,fh)])
if __name__=='__main__':
    part=sys.argv[1]; t=time.time(); S,info=base(); BX=boxes(); out=[]
    if part=='body':
        sk=lambda c:np.any([np.all((c>l+.052)&(c<h-.052),1) for q in BX.values() for l,h in q],0); jobs=[(.0024,None,None,sk)]
    else: jobs=[({'head':.00125,'hands':.0014,'feet':.0015}[part],l,h,None) for l,h in BX[part]]
    for i,(vox,l,h,sk) in enumerate(jobs):
        v,_,q=S.mesh(vox,lo=l,hi=h,skip=sk); w,M=apply(S,v,q); C,R,HL=SP.paint(v,w,q,M,info); n=vnorm(w,q); cv=np.clip(((w-smooth(w,q,6))*n).sum(1)*420,-1,1); np.savez(D+f'hi_{part}{i}.npz',v=w,v0=v.astype(np.float32),f=q,col=C.astype(np.float32),rough=R.astype(np.float32),hairless=HL.astype(np.float32),curv=cv.astype(np.float32),**M); print(part,i,len(w),'%.1fs'%(time.time()-t),flush=True)
