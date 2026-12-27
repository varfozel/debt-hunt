"""strapin.py d3|col [as=d3x]: the shoulder strap goes under the collar of the jacket instead of through it.
The strap is made of rings of four points (left inside, left outside, right outside, right inside). In front, where it climbed over the tip of the collar with a twist, it lies flat on the
jacket with the weights of the jacket there, and its last ring is tucked in under the collar. Behind, under.py brings what lay over the collar under it, and the strap begins at the last ring that is
wholly covered. The rings between nobody can see, they are taken out. Source is data/<id>_game_strap0.npz, the model before (made at the first run)."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil; sys.path[:0]=[(DH_WORK + '/people/lib'),(DH_WORK + '/people')]
import numpy as np
from under import under,pieces,on_cover,norm
D=(DH_WORK + '/people/data/'); A=dict(a.split('=') for a in sys.argv[1:] if '=' in a); i=sys.argv[1]; s0=D+i+'_game_strap0.npz'
if not os.path.exists(s0): shutil.copyfile(D+i+'_game.npz',s0)
z=dict(np.load(s0)); names=[str(n) for n in z['names']]; j,c=names.index('straps'),names.index('jacket'); FRONT=-.03
END,LOW,TOP,TAUT=dict(d3=(1.35,1.2,1.28,0),col=(1.68,1.55,1.57,1))[i]      # the last ring in front lies below END; the pieces of the jacket that lie wholly above TOP are its collar; TAUT: the strap keeps its own line over the folds of the jacket
old={l:z['V'+l].astype(float).copy() for l in '012'}
z=under(z,'straps','jacket',LOW,.004,front=FRONT,top=TOP)
for l in '012':
    V,N,W,F,G=z['V'+l].astype(float),z['N'+l].astype(float),z['W'+l].astype(float),z['F'+l],z['G'+l]; Fc=F[G==c]; k=pieces(Fc,np.arange(len(V))); zl=np.full(k.max()+1,9.); np.minimum.at(zl,k,V[Fc][:,:,2].min(1)); isc=zl[k]>TOP
    mid=V[Fc].mean(1); fn=np.cross(V[Fc[:,1]]-V[Fc[:,0]],V[Fc[:,2]]-V[Fc[:,0]]); ay=np.median(V[np.unique(F[G==names.index('head')])][:,1]); aw=mid-np.array([0,ay,0]); aw[:,2]=0; out=(fn*aw).sum(1)>0; col,body=Fc[isc&out],Fc[~isc&out&(mid[:,2]>END-.25)]
    o=np.unique(F[G==j]); assert (np.diff(o)==1).all() and len(o)%4==0; R=o.reshape(-1,4); P=old[l][R]; rz,ry=P[:,:,2].mean(1),P[:,:,1].mean(1); half=len(R)//2; last=max(r for r in range(half) if rz[r]<=END and ry[r]<FRONT)
    # in front: across the jacket the strap keeps its line, its height over the cloth becomes even and flatter towards the collar
    q=R[[r for r in range(last+1) if rz[r]>END-.115]].ravel(); way=(q-o[0])%4; hi=np.isin(way,(1,2)); X=old[l][q].copy(); t=np.clip((X[:,2]-(END-.1))/.05,0,1); t=t*t*(3-2*t); h=np.where(hi,.009-.0035*t,.003-.0025*t); w=np.clip((X[:,2]-(END-.115))/.02,0,1)[:,None]
    for _ in range(5): Y,Nb,Wb,_=on_cover(X,V,N,W,body); X=X+(h-((X-Y)*Nb).sum(1))[:,None]*Nb
    if TAUT: X,w,Wb=old[l][q],w*0,W[q]
    V[q]=old[l][q]*(1-w)+X*w; W[q]=W[q]*(1-w)+Wb*w; W[q]/=W[q].sum(1,keepdims=True); N[q]=norm(N[q]*(1-w)+np.where((way==1)[:,None],norm(Nb-.4*np.roll(np.eye(3),0,0)[0]),np.where((way==2)[:,None],norm(Nb+.4*np.eye(3)[0]),N[q]))*w)
    # the last ring goes in under the rim of the collar, 6 mm behind it
    e=R[last]; Y,Nc,Wc,_=on_cover(V[e],V,N,W,col); way_=Y-V[e]; way_-=(way_*Nc).sum(1,keepdims=True)*Nc; dist=np.linalg.norm(way_,axis=1); go=np.where(dist>5e-4,1.,0.)[:,None]*way_/np.maximum(dist,1e-9)[:,None]; V[e]=Y+go*.006-Nc*.006
    def lie(q):                                             # what the collar hides lies pressed flat on the jacket, so nothing of it can look through
        h=np.where(np.isin((q-o[0])%4,(1,2)),.001,-.003)
        for _ in range(4): Y,Nb,_,_=on_cover(V[q],V,N,W,body); V[q]+=(h-((V[q]-Y)*Nb).sum(1))[:,None]*Nb
    lie(e) if not TAUT else None
    # every other point in front that lies over the collar goes under it as well
    q=q[~np.isin(q,e)]
    Y,Nc,_,_=on_cover(V[q],V,N,W,col); d=((V[q]-Y)*Nc).sum(1); aside=np.linalg.norm(V[q]-Y-d[:,None]*Nc,axis=1); hid=q[(aside<.004)&(np.abs(d)<.05)&(V[q][:,2]>END-.06)]; lie(hid) if len(hid) and not TAUT else None
    if TAUT and len(hid):
        for _ in range(3): Y,Nc,_,_=on_cover(V[hid],V,N,W,col); V[hid]-=np.maximum(((V[hid]-Y)*Nc).sum(1)+.006,0)[:,None]*Nc
    # behind: the last ring that is wholly covered is the first one that stays
    Y,Nc,_,_=on_cover(V[o],V,N,W,col); d=((V[o]-Y)*Nc).sum(1); aside=np.linalg.norm(V[o]-Y-d[:,None]*Nc,axis=1); inside=((aside<.004)&(np.abs(d)<.06)).reshape(-1,4); full=[r for r in range(last+1,len(R)) if inside[r].all() and rz[r]>END-.05]; first=max(full)
    q=R[first]; Y,Nc,_,_=on_cover(V[q],V,N,W,col); d=((V[q]-Y)*Nc).sum(1); V[q]-=np.maximum(d+.004,0)[:,None]*Nc
    w4=W[o]; k4=np.argsort(-w4,1)[:,4:]; np.put_along_axis(w4,k4,0,1); W[o]=w4/w4.sum(1,keepdims=True)      # four bones a point, as everywhere
    gone=np.zeros(len(V),bool); gone[R[last+1:first].ravel()]=True; f=(G==j); away=f&gone[F].any(1); print('LOD',l,'rings',len(R),'front ends at',last,np.round(rz[last],3),'; behind begins at',first,np.round(P[first].mean(0),3),'covered ones',full[:3],'..',full[-2:],'; faces',int(f.sum()),'-',int(away.sum()))
    z['V'+l],z['N'+l],z['W'+l]=V.astype(z['V'+l].dtype),N.astype(z['N'+l].dtype),W.astype(z['W'+l].dtype); z['F'+l],z['G'+l],z['M'+l]=F[~away],G[~away],z['M'+l][~away]
np.savez(D+A.get('as',i)+'_game.npz',**z); print('written',A.get('as',i))
