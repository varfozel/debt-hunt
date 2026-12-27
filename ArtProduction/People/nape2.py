"""nape2.py [rings=3]: person 2: neck.py takes away what of the sweater is hidden under the hood, and left a ragged edge: small triangles, through which one saw the neck and the inside of the hood beside the jaw.
The next rings of these faces come back, their points 5 mm under the hood with its weights (like in under.py). Everything else stays.
Last step for person 2 (after neck.py, hide.py, slim.py and alive.py). Source: data/d2_game_nape0.npz (made from the present file at the first run, again with new); result: data/d2_game.npz"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np, under as U
LOW=float(next((a[4:] for a in sys.argv[1:] if a.startswith("low=")),1.605)); D=U.D; s=D+'d2_game_nape0.npz'; R=int(next((a[6:] for a in sys.argv[1:] if a.startswith('rings=')),3))
if not os.path.exists(s) or 'new' in sys.argv: shutil.copyfile(D+'d2_game.npz',s)
z=dict(np.load(s)); q=dict(np.load(D+'d2_game_under0.npz')); names=[str(n) for n in z['names']]; j=names.index('sweater')
back={}; t=dict(z)
for l in '012':
    F,G,M,V=z['F'+l],z['G'+l],z['M'+l],z['V'+l]; F0,G0,M0=q['F'+l],q['G'+l],q['M'+l]; assert len(V)==len(q['V'+l])
    key=lambda f: np.sort(f,1)@np.array([1,1<<20,1<<40],dtype=np.int64); gone=(G0==j)&~np.isin(key(F0.astype(np.int64)),key(F[G==j].astype(np.int64))); ix,n=U.weld(q['V'+l]); on=np.zeros(n,bool); on[ix[F[G==j]].ravel()]=1; c=q['V'+l][F0].mean(1)
    neck=gone&(c[:,2]>LOW)&(c[:,1]<.02); take=np.zeros(len(F0),bool)
    for r in range(max(1,R-int(l))): new=neck&~take&on[ix[F0]].any(1); take|=new; on[ix[F0[new]].ravel()]=1
    t['F'+l],t['G'+l],t['M'+l]=np.concatenate([F,F0[take]]),np.concatenate([G,G0[take]]),np.concatenate([M,M0[take]]); mine=np.setdiff1d(np.unique(F0[take]),np.unique(F)); back[l]=mine; print('  LOD',l,'faces gone',int(gone.sum()),'come back',int(take.sum()),'points only they have',len(mine))
u=U.under(dict(t),'sweater','jacket',1.5,.005,reach=.03,rounds=5)
for l in '012':
    for k in 'VNW': a=t[k+l].copy(); a[back[l]]=u[k+l][back[l]]; t[k+l]=a
np.savez(D+'d2_game.npz',**t)
