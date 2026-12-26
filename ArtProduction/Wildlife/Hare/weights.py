"""weights.py: which bone carries which part of the skin. Warmth spreads over the closed hide from the nearest bones that a corner can see from inside; ears, nose, jaw and tail are shared out by hand."""
import time
from skel import *
from scipy.sparse import coo_matrix,diags
from scipy.sparse.linalg import splu
def four(W,low=.012):
    """four bones a corner, as Unity takes them; the fifth fades out instead of being cut off"""
    W=W.copy(); f=np.sort(W,1)[:,-5:-4]; X=np.maximum(W-f,0); X[X<low]=0; e=X.sum(1)<1e-6; X[e]=np.where(np.argsort(np.argsort(-W[e],1),1)<4,W[e],0); return X/X.sum(1,keepdims=True)
if __name__=='__main__':
    z=np.load('l0.npz'); V,T=z['V'],z['T']; n=len(V); lone=['Ear1','Ear2','Jaw','Nose','Tail']; warm=[i for i,b in enumerate(ORDER) if b.split('_')[0] not in lone]; D=np.full((n,NB),1e3)
    from mesh1 import tnormals
    N=tnormals(V,T); I=V-N*.25
    for i in warm:
        a,b=J[i],JT[i]; t=b-a; s=np.clip((V-a)@t/(t@t),0,1); q=a+s[:,None]*t; d=np.linalg.norm(V-q,axis=1); near=np.where(d<11)[0]; ok=np.ones(len(near),bool)
        for f in (.15,.35,.55,.75,.92): ok&=hide(I[near]*(1-f)+q[near]*f)<.12
        D[near,i]=np.where(ok,d[near],d[near]*2.2+3)
    # left bones do not reach over to the right leg and the other way round
    for i in warm:
        if ORDER[i][-2:]=='_L': D[V[:,0]<-.3,i]+=20
        if ORDER[i][-2:]=='_R': D[V[:,0]>.3,i]+=20
    # a limb carries its own flesh only: where the trunk lies nearer to the skin, limb bones count as far away
    Q=V.copy(); Q[:,0]=np.abs(Q[:,0]); tq=TORSO.at(Q); hq=np.minimum(haunch(Q),CALF.at(Q)); sq=np.minimum(shoulder(Q),FOREARM.at(Q)); lh=np.maximum(smooth(-.9,1.1,tq-hq)*smooth(.6,2.6,Q[:,0]),smooth(12.4,11.0,Q[:,2])); ls=np.maximum(smooth(-.9,1.1,tq-sq)*smooth(1.4,3.4,Q[:,0]),smooth(12.4,11.0,Q[:,2]))
    for i in warm:
        b=ORDER[i].split('_')[0]
        if b in ('Thigh','Shin','Foot','Toes'): D[:,i]+=9*(1-lh)+(b=='Thigh')*7*smooth(3.4,-1.6,(Q-HIP)@FEM)                # what lies above the hip joint stays with the pelvis
        elif b in ('Scapula','Arm','Forearm','Paw'): D[:,i]+=9*smooth(2.6,.8,Q[:,0])*smooth(9.5,11.5,Q[:,2])+9*(1-ls)*(b!='Scapula')+2.5*(1-ls)*(b=='Scapula')+(b=='Arm')*5*smooth(2.6,-1.4,(Q-SHO)@unit(ELB-SHO))
        elif b=='Hips': D[:,i]+=5*lh*smooth(-1.6,3.4,(Q-HIP)@FEM)
        else: D[:,i]+=5*np.maximum(lh,ls*.6)
    dm=D.min(1); P=(D<=dm[:,None]*1.06).astype(float); P/=P.sum(1,keepdims=True)
    # cotangent laplacian
    r,c,w=[],[],[]; A=np.zeros(n)
    for k in range(3):
        i,j,o=T[:,k],T[:,(k+1)%3],T[:,(k+2)%3]; u,v=V[i]-V[o],V[j]-V[o]; ar=np.linalg.norm(np.cross(u,v),axis=1); ct=np.clip((u*v).sum(1)/np.maximum(ar,1e-6),.02,20)*.5; r+=[i,j]; c+=[j,i]; w+=[ct,ct]; np.add.at(A,o,ar/6)
    L=coo_matrix((np.concatenate(w),(np.concatenate(r),np.concatenate(c))),shape=(n,n)).tocsr(); L=diags(np.asarray(L.sum(1)).ravel())-L; dt=np.minimum(dm,5.5); H=.45/np.maximum(dt,.45)**2; S=splu((L+diags(A*H)).tocsc()); W=np.stack([S.solve(A*H*P[:,i]) for i in range(NB)],1); W=np.clip(W,0,None); W/=W.sum(1,keepdims=True)
    q=np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]); Ad=coo_matrix((np.ones(2*len(q)),(np.r_[q[:,0],q[:,1]],np.r_[q[:,1],q[:,0]])),shape=(n,n)).tocsr(); Ad.data[:]=1; dg=np.asarray(Ad.sum(1)); soft=.6*smooth(9,14,V[:,2])[:,None]+.12
    for _ in range(6): W=W+soft*(Ad@W/dg-W)                                                                       # trunk, shoulder and haunch give way softly
    # the breast bone in the middle belongs to the chest, whatever the shoulders do
    k=smooth(3.2,1.2,Q[:,0])*smooth(9.6,11.6,Q[:,2])*smooth(-3.,1.,V[:,1]); f=smooth(11.5,15.5,V[:,1]); lb=[IDX[b+s] for b in ('Scapula','Arm','Forearm','Paw') for s in ('_L','_R')]; mv=(W[:,lb]*k[:,None]).sum(1); W[:,lb]*=(1-k)[:,None]; W[:,IDX['Chest']]+=mv*(1-f); W[:,IDX['Neck1']]+=mv*f
    br=(smooth(-4.,1.,V[:,1])*smooth(9.,11.,V[:,2])*smooth(27.,24.,V[:,2]))[:,None]
    for _ in range(9): W=W+.55*br*(Ad@W/dg-W)
    # head: rigid, the neck gives way behind the ears
    hs=(Q-OCC)@HD; hu=(Q-OCC)@HU; ih=IDX['Head']; k=smooth(.3,2.8,hs)*smooth(24.0,26.5,Q[:,2]); W*=(1-k)[:,None]; W[:,ih]+=k
    def give(name,w): i=IDX[name]; W[:]=W*(1-w)[:,None]; W[:,i]+=w
    t,u,_=ear_uv(Q); e=(t>-.03)&(Q[:,2]>29.5)&(np.abs(ear(Q))<.6)&(np.abs(u)<2.6)
    for s,g in (('L',1),('R',-1)):
        m=e&(V[:,0]*g>0); give('Ear1_'+s,m*smooth(.0,.12,t)); w2=m*smooth(.24,.62,t); W[:,IDX['Ear2_'+s]]+=W[:,IDX['Ear1_'+s]]*w2; W[:,IDX['Ear1_'+s]]*=(1-w2)
    give('Nose',smooth(1.7,.35,np.linalg.norm((Q-hp(9.35,.35))*[1,1,1],axis=1))*.9); give('Jaw',smooth(2.6,4.2,hs)*smooth(8.7,7.6,hs)*smooth(-1.75,-2.35,hu)*smooth(-4.3,-3.5,hu)*smooth(1.9,1.0,Q[:,0])); ta=TAIL.at(Q); give('Tail',smooth(-17.4,-19.8,V[:,1])*smooth(1.0,-.4,ta-np.minimum(tq,1.2)))
    # the same on both sides
    tr=cKDTree(V); d,i=tr.query(V*[-1,1,1]); W=.5*(W+W[i][:,MIR]); W=four(W); print('mirror off %.4f'%d.max(),'bones',{b:int((W[:,k]>.5).sum()) for k,b in enumerate(ORDER) if b[-2:]!='_R'})
    np.savez('w0.npz',W=W)
    for l in range(3):
        q=dict(np.load(f'lod{l}.npz')); vv=np.load(f'l{l}.npz')['V']; d,i=tr.query(vv,k=4); k=1/(d+1e-4)**2; k/=k.sum(1,keepdims=True); w=(W[i]*k[...,None]).sum(1) if l else W; w=four(w,.02); X=np.zeros((len(q['V']),NB)); m=q['src']>=0; X[m]=w[q['src'][m]]; X[~m,ih]=1; q['W']=X; np.savez(f'lod{l}.npz',**q); print(f'lod{l}','most bones a corner',(X>0).sum(1).max(),'sum',X.sum(1).min().round(4),X.sum(1).max().round(4))
