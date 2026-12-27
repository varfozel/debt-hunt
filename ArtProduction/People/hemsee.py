"""hemsee.py ID...: does anything but the lining go when fbx.py leaves it out? Rays from outside: where the figure was hit before, how far behind lies the next surface now, and through where does one look now"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,re; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np
from geo import BVH
src=open((DH_WORK + '/people/fbx.py')).read(); code=src[src.index('def lining('):src.index("BL=f'E:")]
for cid in sys.argv[1:]:
    z=np.load(f'{DH_WORK}/people/data/{cid}_game.npz'); bones=[str(x) for x in z['bones']]; ns=dict(np=np,z=z,bones=bones); exec(code,ns)
    for li in (0,1,2):
        V,F,W,G=[z[k+str(li)] for k in 'VFWG']; V=V.astype(float); out=ns['lining'](V,F,W,G)
        if not out.any(): print(cid,'LOD',li,'nothing left out'); continue
        c=V[F[out]].reshape(-1,3); lo,hi=c.min(0)-.06,c.max(0)+.06; mid=(lo+hi)/2; r=np.linalg.norm(hi-lo)/2; A,B=BVH(V,F),BVH(V,F[~out]); tot=deep=thru=0; far=[]
        for el in (-15,0,20,45):
            for az in range(0,360,30):
                a,e=np.radians(az),np.radians(el); d=-np.array([np.sin(a)*np.cos(e),-np.cos(a)*np.cos(e),np.sin(e)]); u=np.array([np.cos(a),np.sin(a),0]); v=np.cross(d,u); s=np.linspace(-r,r,110); X,Y=np.meshgrid(s,s); O=mid-d*(r+.5)+X.reshape(-1,1)*u+Y.reshape(-1,1)*v; D=np.tile(d,(len(O),1)); t0,i0,_=A.ray(O,D,0,4); t1,i1,_=B.ray(O,D,0,4); hit=(i0>=0); own=hit&out[np.maximum(i0,0)]; tot+=hit.sum(); g=own&(i1>=0); q=t1[g]-t0[g]; deep+=(q>.02).sum(); thru+=(own&(i1<0)).sum(); far+=list(q)
        f=np.array(far) if far else np.zeros(1); print(cid,'LOD',li,'left out',int(out.sum()),'faces, height %.2f to %.2f'%(c[:,2].min(),c[:,2].max()),'| lines',int(tot),', first hit was the lining',len(far)+int(thru),'| now the next surface lies behind it by: middle %.0f mm, 90 %% %.0f mm; more than 2 cm: %d; nothing behind: %d'%(np.median(f)*1000,np.quantile(f,.9)*1000,deep,thru),flush=True)
