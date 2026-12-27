"""flat patterns of a hand without much stretching: twelve pieces for each hand (back and palm, back and front half of every finger), cut where a glove is dark anyway. Every piece is relaxed as rigidly as possible, so a centimetre of leather gets the same number of texels everywhere"""
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.linalg import factorized
from scipy.sparse.csgraph import connected_components
def neighbours(F):
    e=np.sort(np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1).astype(np.int64); t=np.tile(np.arange(len(F)),3); k=e[:,0]*(int(F.max())+1)+e[:,1]; o=np.argsort(k,kind='stable'); k,t=k[o],t[o]; m=k[1:]==k[:-1]; return t[:-1][m],t[1:][m]
def clean(F,I,rounds=8):
    """no crumbs and no teeth: a triangle that hangs on its piece by one side only goes over, only the largest part of a piece stays"""
    a,b=neighbours(F); n=len(F); I=I.copy(); N=np.full((n,3),-1); c=np.zeros(n,int)
    for x,y in ((a,b),(b,a)):
        for i,j in zip(x,y): N[i,c[i]]=j; c[i]+=1
    for r in range(rounds):
        moved=0
        for i in range(n):
            q=[I[j] for j in N[i] if j>=0]; same=q.count(I[i])
            if same<=1 and len(q)==3:
                o=[x for x in q if x!=I[i]]
                if len(o)==2 and o[0]==o[1]: I[i]=o[0]; moved+=1
        s=I[a]==I[b]; _,lab=connected_components(coo_matrix((np.ones(s.sum()),(a[s],b[s])),shape=(n,n)),directed=False)
        for k in np.unique(I):
            l,m=np.unique(lab[I==k],return_counts=True)
            for x in l[np.argsort(-m)[1:]]:
                for i in np.nonzero(lab==x)[0]:
                    q=[I[j] for j in N[i] if j>=0 and I[j]!=k]
                    if q: I[i]=max(set(q),key=q.count); moved+=1
        if not moved: break
    return I
def arap(V,F,U,it=60):
    """V 3D corners, F triangles of one piece, U first guess: flat coordinates with the lengths of the surface"""
    v,f=np.unique(F,return_inverse=True); f=f.reshape(-1,3); P=V[v]; U=U[v].astype(float).copy(); n=len(v); e1,e2=P[f[:,1]]-P[f[:,0]],P[f[:,2]]-P[f[:,0]]; l1=np.linalg.norm(e1,axis=1); X=e1/l1[:,None]; N=np.cross(e1,e2); N/=np.linalg.norm(N,axis=1,keepdims=True); Y=np.cross(N,X); x=np.zeros((len(f),3,2)); x[:,1,0]=l1; x[:,2]=np.stack([(e2*X).sum(1),(e2*Y).sum(1)],1)
    a=U[f[:,1]]-U[f[:,0]]; b=U[f[:,2]]-U[f[:,0]]
    if (a[:,0]*b[:,1]-a[:,1]*b[:,0]).sum()<0: U[:,0]*=-1
    cot=np.zeros((len(f),3))      # weight of the edge from corner k to k+1, by the angle at the third
    for k in range(3): p,q=x[:,k]-x[:,(k+2)%3],x[:,(k+1)%3]-x[:,(k+2)%3]; cot[:,k]=np.clip((p*q).sum(1)/np.maximum(np.abs(p[:,0]*q[:,1]-p[:,1]*q[:,0]),1e-14),.05,20)/2
    R,C,W=[],[],[]
    for k in range(3): i,j=f[:,k],f[:,(k+1)%3]; w=cot[:,k]; R+=[i,j,i,j]; C+=[i,j,j,i]; W+=[w,w,-w,-w]
    L=coo_matrix((np.concatenate(W),(np.concatenate(R),np.concatenate(C))),shape=(n,n)).tolil(); L[0]=0; L[0,0]=1; so=factorized(L.tocsc())
    for _ in range(it):
        S=np.zeros((len(f),2,2))
        for k in range(3): du=U[f[:,k]]-U[f[:,(k+1)%3]]; dx=x[:,k]-x[:,(k+1)%3]; S+=cot[:,k,None,None]*np.einsum('ni,nj->nij',du,dx)
        t=np.arctan2(S[:,1,0]-S[:,0,1],S[:,0,0]+S[:,1,1]); c,s=np.cos(t),np.sin(t); Q=np.stack([np.stack([c,-s],-1),np.stack([s,c],-1)],1); B=np.zeros((n,2))
        for k in range(3): i,j=f[:,k],f[:,(k+1)%3]; d=cot[:,k,None]*np.einsum('nij,nj->ni',Q,x[:,k]-x[:,(k+1)%3]); np.add.at(B,i,d); np.add.at(B,j,-d)
        B[0]=U[0]; U=np.stack([so(B[:,0]),so(B[:,1])],1)
    # lie straight: the longest side along v
    U-=U.mean(0); return v,f,U
def stretch(V,F,UV):
    """sizes of the two directions of every triangle in the flat pattern against the surface"""
    e1,e2=V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]; l=np.linalg.norm(e1,axis=1); X=e1/l[:,None]; N=np.cross(e1,e2); A=np.linalg.norm(N,axis=1); Y=np.cross(N/A[:,None],X); M=np.zeros((len(F),2,2)); M[:,0,0]=l; M[:,0,1]=(e2*X).sum(1); M[:,1,1]=(e2*Y).sum(1); D=np.stack([UV[:,1]-UV[:,0],UV[:,2]-UV[:,0]],2); return np.linalg.svd(D@np.linalg.inv(M),compute_uv=False),A/2
def straight(U):
    """turned so that its box is as small as possible"""
    best=None
    for t in np.linspace(0,np.pi/2,46)[:-1]:
        c,s=np.cos(t),np.sin(t); q=U@np.array([[c,s],[-s,c]]); w=np.ptp(q,axis=0); a=w[0]*w[1]
        if best is None or a<best[0]: best=(a,q)
    return best[1]
def unwrap(V,F,left,piece,guess):
    """piece: number of the piece for every triangle (0..11, both hands), guess(corner ids, piece) first flat coordinates. Returns UV per triangle corner (metres) and the piece (right hand +12)"""
    I=piece+12*(~left); UV=np.zeros((len(F),3,2)); 
    for sd in (0,1):
        m=left==(sd==0); I[m]=clean(F[m],I[m])
    for k in np.unique(I): m=I==k; g=np.zeros((len(V),2)); ids=np.unique(F[m]); g[ids]=guess(ids,k%12); v,f,U=arap(V,F[m],g); UV[m]=straight(U)[f]
    s,a=stretch(V,F,UV); w=a/a.sum(); o=np.argsort(s[:,1]); c=np.cumsum(w[o]); p=np.argsort(s[:,0]); d=np.cumsum(w[p]); print('   flat pattern:',len(np.unique(I)),'pieces, smallest scale 1%% %.2f 5%% %.2f middle %.2f, largest 95%% %.2f 99%% %.2f'%(s[o,1][np.searchsorted(c,.01)],s[o,1][np.searchsorted(c,.05)],s[o,1][np.searchsorted(c,.5)],s[p,0][np.searchsorted(d,.95)],s[p,0][np.searchsorted(d,.99)])); return UV,I
