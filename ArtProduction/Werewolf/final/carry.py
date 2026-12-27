# Skin weights for the coat: layers from the nearest skin under their root, guard-hair locks from the skin at their root (each lock stays whole). -> data/shellw.npz, locksw.npz
import os,sys,numpy as np
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE]
def sample(g,k,P,N,tri,seed=2,num=600000):      # blended weights at free points, facing the same way
    v=g['v'].astype(float); T=g['tri'][:,:,0][tri]; r=np.random.default_rng(seed); a,b,c=(v[T[:,i]] for i in range(3)); fn=np.cross(b-a,c-a); ar=np.linalg.norm(fn,axis=1); q=r.choice(len(T),num,p=ar/ar.sum()); s1,s2=np.sqrt(r.random(num)),r.random(num); w=np.c_[1-s1,s1*(1-s2),s1*s2]; C=(v[T[q]]*w[...,None]).sum(1); nn=fn[q]/ar[q][:,None]; kd=cKDTree(C); d,i=kd.query(P,k=6); ok=(nn[i]*N[:,None]).sum(2)>.2; d=np.where(ok,d,d+1); j=i[np.arange(len(P)),d.argmin(1)]; return bary(k,T[q[j]],w[j])
def bary(k,t,w): 
    I=k['I'][t].astype(int); W=k['W'][t]*w[...,None]; n=len(t); B=len(k['names']); D=np.zeros((n,B)); r=np.arange(n)
    for a in range(3):
        for b in range(4): np.add.at(D,(r,I[:,a,b]),W[:,a,b])
    J=np.argsort(-D,1)[:,:4]; X=np.take_along_axis(D,J,1); X=np.where(X<.004,0,X); X/=X.sum(1,keepdims=True); return J.astype(np.int16),X.astype(np.float32)
if __name__=='__main__':
    g=np.load(HERE+'data/body3.npz'); k=np.load(HERE+'data/skin.npz'); sk=np.isin(g['tpart'],['skin','lid']); z=np.load(HERE+'data/lite.npz'); I,W=sample(g,k,z['v'].astype(float),z['n'].astype(float),sk); s=np.load(HERE+'data/shell0.npz')['src']; np.savez(HERE+'data/shellw.npz',I=I[s],W=W[s]); l=np.load(HERE+'data/locks0.npz'); T=g['tri'][:,:,0][sk]; src=l['src']; J,X=bary(k,T[src],np.full((len(src),3),1/3)); np.savez(HERE+'data/locksw.npz',I=J,W=X); print('coat weights',len(s),'locks',len(src))
