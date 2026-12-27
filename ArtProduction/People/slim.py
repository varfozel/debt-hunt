"""slim.py ID [most=.014] [as=d2x]: the trousers under a long coat a little slimmer, where the coat always hides them, so that a thigh does not come through the cloth
when its owner strafes, crouches or climbs. For every pose of the clips, with the coat hung as CampaignSteps.Coat does it: how far does a point of the trousers stand out of the coat?
It goes that far and 3 mm more towards the axis of the thigh, at most `most`, and the points round it follow. Nothing below the hem moves.
Source data/<id>_game.npz (the one before stays as data/<id>_game_slim0.npz and is always the source); points, triangles, weights stay."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people'),(DH_WORK + '/people/rig')]
import numpy as np
from geo import BVH
import posed as P_
from posed import posed,skeleton
from scipy.spatial import cKDTree
D=(DH_WORK + '/people/data/'); i=sys.argv[1]; A=dict(a.split('=') for a in sys.argv[2:] if '=' in a); MOST=float(A.get('most',.014)); cid='col' if i[0]=='c' else i[:2]
norm=lambda v: v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
CL='CollectorIdle,CollectorWalk,CollectorWait,CollectorKnock,CollectorLeave,CollectorTake,CollectorPoint,CollectorNod,CollectorTurn,CollectorTurnRight' if cid=='col' else 'Idle,Walk,WalkSlow,Run,WalkBack,StrafeLeft,StrafeRight,CrouchIdle,CrouchWalk,Climb,Vault,Warm,Swing,Thrust,Throw,Jump,PullCart'
NEW=dict(back=1.,l0=0.,l1=50.,outw=.03); s0=D+i+'_game_slim0.npz'
if not os.path.exists(s0): shutil.copyfile(D+i+'_game.npz',s0)
z=dict(np.load(s0)); names=[str(n) for n in z['names']]; bones=[str(b) for b in z['bones']]; j,k=names.index('trousers'),names.index('jacket'); J=skeleton()['people'][cid]['head']
V0,N0,W0,F,G=z['V0'].astype(float),z['N0'].astype(float),z['W0'].astype(float),z['F0'],z['G0']; a,c=F[G==j],F[G==k]; u=np.unique(np.concatenate([a.ravel(),c.ravel()])); at=np.zeros(len(V0),int); at[u]=np.arange(len(u)); V,N,W=V0[u],N0[u],W0[u]; a,c=at[a],at[c]; p=np.unique(a)
face=lambda X: norm(np.cross(X[c[:,1]]-X[c[:,0]],X[c[:,2]]-X[c[:,0]]))
b=BVH(V,c); fn=face(V); t,h,_=b.ray(V[p]-N[p]*.002,N[p],1e-5,.12); p=p[(h>=0)&((fn[np.maximum(h,0)]*N[p]).sum(1)>0)]      # under the coat at rest
hem=V[np.unique(c)][:,2]; hem=float(np.percentile(hem,1)); need=np.zeros(len(p)); std=dict(P_.COAT); worst={}
for code in ({},NEW):
    P_.COAT.update(std); P_.COAT.update(code)
    for cl in CL.split(','):
        for f in np.arange(0,1,.1):
            try: X,M=posed(cid,f'{cl}@{f:.2f}',True)(V,N,W,bones)[:2]
            except Exception as e: print('no pose',cl,str(e)[:60]); break
            M=norm(M); b=BVH(X,c); fn=face(X); t,h,_=b.ray(X[p]+M[p]*.002,-M[p],1e-5,.05); h2=b.ray(X[p]+M[p]*.002,M[p],1e-5,.05)[1]      # 2 mm of air count as well
            out=(h>=0)&((fn[np.maximum(h,0)]*M[p]).sum(1)>.2)&~((h2>=0)&((fn[np.maximum(h2,0)]*M[p]).sum(1)>.2)); need[out]=np.maximum(need[out],t[out]); n=int(out.sum()); key=('now' if not code else 'new',cl)
            if n: worst[key]=max(worst.get(key,(0,0)),(n,round(float(t[out].max()*1000),1)))
P_.COAT.update(std); print(i,'hem',round(hem,3),len(p),'points under the coat; outside or closer than 2 mm (points, mm):',{f'{a} {b}':w for (a,b),w in sorted(worst.items(),key=lambda q:-q[1][0])[:10]})
w=np.clip((V[p,2]-hem-.02)/.10,0,1); w=w*w*(3-2*w); need=np.minimum(np.where(need>0,need+.003,0),MOST)*w
ix=np.unique(np.round(V[p]*1e5).astype(np.int64),axis=0,return_inverse=True)[1].reshape(-1); n=ix.max()+1; full=np.zeros(n); np.maximum.at(full,ix,need); pos=np.full(len(V),-1); pos[p]=ix; E=np.concatenate([a[:,[0,1]],a[:,[1,2]],a[:,[2,0]]]); E=pos[E]; E=E[(E>=0).all(1)]; E=np.concatenate([E,E[:,::-1]]); s=full.copy()
for _ in range(12): q=np.zeros(n); m=np.zeros(n); np.add.at(q,E[:,0],s[E[:,1]]); np.add.at(m,E[:,0],1); s=np.maximum(full,.94*q/np.maximum(m,1))
for _ in range(3): q=np.zeros(n); m=np.zeros(n); np.add.at(q,E[:,0],s[E[:,1]]); np.add.at(m,E[:,0],1); s=.5*s+.5*q/np.maximum(m,1)
def inward(P):
    o=np.zeros_like(P)
    for sd,sg in (('Left',1),('Right',-1)):
        A0,B0=np.array(J[sd+'UpperLeg']),np.array(J[sd+'LowerLeg']); t=norm(B0-A0); d=P-A0; r=d-(d@t)[:,None]*t; m=P[:,0]*sg>=0; o[m]=-norm(r[m])
    return o
S0=V[p].copy(); amount=s[ix]*w; tree=cKDTree(S0)
for l in '012':
    if 'V'+l not in z: continue
    Vl=z['V'+l].astype(float); q=np.unique(z['F'+l][z['G'+l]==j]); d,near=tree.query(Vl[q],k=4); g=1/np.maximum(d,1e-5)**2; m=(amount[near]*g).sum(1)/g.sum(1)*np.clip(1-(d[:,0]-.012)/.02,0,1); Vl[q]+=inward(Vl[q])*m[:,None]; z['V'+l]=Vl.astype(z['V'+l].dtype)
    print(f'  LOD{l}: {int((m>5e-4).sum())} of {len(q)} points moved, on average {1000*m[m>5e-4].mean() if (m>5e-4).any() else 0:.1f} mm, at most {1000*m.max():.1f} mm, lowest at height {Vl[q][m>5e-4][:,2].min() if (m>5e-4).any() else 0:.2f}')
np.savez(D+A.get('as',i)+'_game.npz',**z); print('written',A.get('as',i))
