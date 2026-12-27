# Do the closed lids (face shapes BS_Blink_L / _R) hide the eye? Rays towards the middle of the eye from every direction in which it can be seen, at rest and in every clip. blinkcheck.py
import os,sys,glob,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE,HERE+'../apex/']
import cw,shapes,rigkit; from fin import fin
R=rigkit.Rig(); g=np.load(HERE+'data/body3.npz'); T=g['tri'][:,:,0]; v=g['v'].astype(float); K=np.load(HERE+'data/skin.npz',allow_pickle=True); I=np.array([R.ix[str(n)] for n in K['names']])[K['I'].astype(int)]; W=K['W'].astype(float); W0=np.linalg.inv(R.fk(*R.zero()))
def seen(x,C,f,r,near):          # percent of the iris that no lid covers
    tr=cw.Tree(x[T[near]].reshape(-1,9)); u=np.cross(f,(0,0,1.)); u/=np.linalg.norm(u); w=np.cross(f,u); t=np.radians(np.linspace(0,33,18)); a=np.radians(np.arange(0,360,8)); t,a=(q.ravel() for q in np.meshgrid(t,a)); d=f*np.cos(t)[:,None]+(u*np.cos(a)[:,None]+w*np.sin(a)[:,None])*np.sin(t)[:,None]
    s,h=tr.rays(C+d*r*4,-d,1e-5,r*4); q=np.where(h>=0,4-s/r,0); A=np.sin(t); return 100*(A*(q<shapes.dome(t)+.001)).sum()/A.sum()
def side(sg,part=1.): s='R' if sg==1 else 'L'; C,f,r=shapes.eye(sg); F=fin(np.array([C,C+f*r])); D=F[1]-F[0]; r=np.linalg.norm(D); V=fin(v+part*shapes.over(g,s)); return V,F[0],D/r,r,np.linalg.norm(V[T].mean(1)-F[0],axis=1)<r*3.2,R.ix['Eye_'+s]
for sg in(1,-1): print('eye','RL'[sg<0],'at rest: open %.0f %%, half shut %.0f %%, shut %.0f %% of the iris is seen'%tuple(seen(*side(sg,p)[:5]) for p in(0,.5,1)))
for c in sorted(glob.glob(HERE+'clips/*.npz')):
    z=np.load(c,allow_pickle=True); o=[]
    if 'q' not in z.files: continue
    for sg in(1,-1):
        V,C,f,r,near,E=side(sg); ids=np.unique(T[near]); h=np.c_[V[ids],np.ones(len(ids))]
        for i in range(0,len(z['q']),9): S=R.fk(z['q'][i],z['p'][i])@W0; S=np.linalg.inv(S[E])@S; x=V.copy(); x[ids]=sum(np.einsum('nij,nj->ni',S[I[ids,k]][:,:3],h)*W[ids,k][:,None] for k in range(4)); o.append(seen(x,C,f,r,near))
    print(os.path.basename(c)[:-4].ljust(12),'shut: on average %.0f %%, at most %.0f %%'%(np.mean(o),np.max(o)))
