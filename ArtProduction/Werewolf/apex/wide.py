# Smooth fur mask that reaches a few centimetres past the cards: a grid over the body, used for stubble and for the fade of the fur.
import numpy as np
from surf import ss; from kit import D
LO=np.array((-.90,-1.0,-.05)); H=.02; SH=np.array((90,104,120))
def build():
    import groom; g=np.load(D+'game1.npz'); t=g['tri'][g['tpart']=='skin'][:,:,0]; v,n=g['v'].astype(float),g['n'].astype(float); r=np.random.default_rng(1); a,b,c=(v[t[:,i]] for i in range(3)); ar=np.linalg.norm(np.cross(b-a,c-a),axis=1); q=r.choice(len(t),260000,p=ar/ar.sum()); r1,r2=np.sqrt(r.random(len(q))),r.random(len(q)); w=np.c_[1-r1,r1*(1-r2),r1*r2][...,None]; P=(v[t[q]]*w).sum(1); N=(n[t[q]]*w).sum(1); N/=np.linalg.norm(N,axis=1,keepdims=True); K=groom.field(P,N)[3]; i=np.clip(((P-LO)/H).astype(int),0,SH-1); ix=np.ravel_multi_index(i.T,SH); A=np.bincount(ix,K,SH.prod()).reshape(SH); W=np.bincount(ix,None,SH.prod()).reshape(SH).astype(float)
    for _ in range(3):
        for ax in range(3): A=(np.roll(A,1,ax)+A*1.0+np.roll(A,-1,ax))/3; W=(np.roll(W,1,ax)+W*1.0+np.roll(W,-1,ax))/3
    G=np.where(W>1e-4,A/np.maximum(W,1e-4),0); np.save(D+'wide.npy',G.astype(np.float32)); print('wide mask',G[W>1e-4].mean().round(3))
G_=None
def wide(P):
    global G_
    if G_ is None: G_=np.load(D+'wide.npy')
    x=np.clip((np.asarray(P,float)-LO)/H-.5,0,SH-1.001); i=x.astype(int); t=x-i; o=0
    for a in(0,1):
        for b in(0,1):
            for c in(0,1): o=o+G_[i[:,0]+a,i[:,1]+b,i[:,2]+c]*np.where(a,t[:,0],1-t[:,0])*np.where(b,t[:,1],1-t[:,1])*np.where(c,t[:,2],1-t[:,2])
    return o
if __name__=='__main__': build()
