"""mesh1.py: field -> fine half surface in a blown up space: head, feet and tail larger, without ears, so that the remesher lays its quads where they are needed -> half.npz"""
from shape import *
import time
from scipy.sparse import coo_matrix
K=1.95; C0=np.array([0,13.6,23.6]); CN=unit(np.array([0,.62,.785]))
# larger towards an end of the body: (how far along a direction it begins, over which length, how much)
ZONES=[(C0,CN,0.,6.5,K,lambda p:p[:,1]>5),(np.array([3.4,7.4,12.4]),np.array([0,0,-1.]),0.,4.0,1.75,lambda p:(p[:,1]>1)&(p[:,2]<12.4)),(np.array([4.1,-12.,12.4]),np.array([0,0,-1.]),0.,4.0,1.75,lambda p:(p[:,1]<=1)&(p[:,2]<12.4)),(np.array([0,-17.4,22.8]),unit(np.array([0,-1.,.2])),1.0,4.0,1.6,lambda p:p[:,1]<-16)]
def grow(p):
    p=p.copy()
    for c,n,a,b,k,where in ZONES: e=where(p); q=p[e]; p[e]=c+(q-c)*(1+smooth(a,b,(q-c)@n)*(k-1))[:,None]
    return p
def shrink(q):
    q=q.copy()
    for c,n,a,b,k,where in ZONES:
        e=((q-c)@n>-.01)&(q[:,1]>5 if n[1]>.5 else q[:,1]<-16 if n[1]<-.5 else (q[:,1]>1)==(c[1]>1)); t=q[e]; p=t.copy()
        for _ in range(60): p=.5*p+.5*(c+(t-c)/(1+smooth(a,b,(p-c)@n)*(k-1))[:,None])
        q[e]=p
    return q
def warp(p): return grow(p)
def unwarp(q): return shrink(q)
def tnormals(V,F):
    n=np.zeros_like(V); f=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,-1]]-V[F[:,0]]) if F.shape[1]==3 else np.cross(V[F[:,2]]-V[F[:,0]],V[F[:,3]]-V[F[:,1]])
    for k in range(F.shape[1]): np.add.at(n,F[:,k],f)
    return unit(n)
if __name__=='__main__':
    h=.25; V,F=tets(trunk,(0,-28,-.8),(9.5,30.5,44),h); mid=V[:,0]<1e-9; S=snap(trunk,V,5,.08); S[mid,0]=0; S[:,0]=np.maximum(S[:,0],0)
    # slivers would upset the remesher: let the corners drift apart a little along the surface, nothing is welded, so it stays free of pinched edges
    q=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); A=coo_matrix((np.ones(2*len(q)),(np.r_[q[:,0],q[:,1]],np.r_[q[:,1],q[:,0]])),shape=(len(S),)*2).tocsr(); A.data[:]=1; deg=np.asarray(A.sum(1)).ravel()
    for _ in range(6): m=A@S/deg[:,None]; N=unit(grad(trunk,S)); v=m-S; v-=N*(v*N).sum(1)[:,None]; v[mid]=0; S=S+.6*v; S[~mid,0]=np.maximum(S[~mid,0],1e-3)
    e=np.sort(np.stack([F,np.roll(F,-1,1)],-1).reshape(-1,2),1); u,c=np.unique(e,axis=0,return_counts=True); open_=u[c==1]
    W_=warp(S); er=np.linalg.norm(unwarp(W_)-S,axis=1); np.savez('half.npz',V=W_,F=F,P=S); print('half',len(S),'triangles',len(F),'edges by faces',dict(zip(*np.unique(c,return_counts=True))),'open away from the middle',(S[open_].max(1)[:,0]>1e-6).sum(),'unwarp error %.4f at'%er.max(),S[er.argmax()].round(1),'field %.3f'%np.abs(trunk(S)).max(),'%.0f s'%time.process_time())
