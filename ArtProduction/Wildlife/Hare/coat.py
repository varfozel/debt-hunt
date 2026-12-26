"""coat.py: the three levels as one list of corners each (split only where the texture is cut), eyeballs added -> lod0..2.npz (V cm, N, UV, T, src: corner of the closed hide or -1 for the eye)"""
import cv2
from shape import *
from mesh1 import tnormals
def merge(V,N,T,TUV):
    k=np.round(TUV.reshape(-1,2)*32768).astype(np.int64); key=np.c_[T.ravel(),k]; u,i,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); return V[u[:,0]],N[u[:,0]],TUV.reshape(-1,2)[i],inv.reshape(-1,3),u[:,0]
def frame(d,up): d=unit(d); u=unit(up-d*(up@d)); return np.stack([np.cross(u,d),u,d],1)                       # x to the side, y up, z where the eye looks
def spot(l0,r):
    """a free round place on the sheet for the eye"""
    n=1024; I=np.zeros((n,n),np.uint8)
    for p in l0['TUV']: cv2.fillPoly(I,[np.round(p*n).astype(int)],255)
    I[:4]=I[-4:]=255; I[:,:4]=I[:,-4:]=255
    d=cv2.distanceTransform(255-I,cv2.DIST_L2,5); d[:8]=d[-8:]=0; d[:,:8]=d[:,-8:]=0; y,x=np.unravel_index(d.argmax(),d.shape); print('free place for the eye: radius %.3f of the sheet at'%(d.max()/n),(x/n,y/n)); return np.array([x/n,y/n]),min(r,d.max()/n-.006)
if __name__=='__main__':
    l0=np.load('l0.npz'); ctr,rad=spot(l0,.034); np.savez('eyespot.npz',c=ctr,r=rad); D0=None
    for i in range(3):
        z=np.load(f'l{i}.npz'); V,T,U=z['V'],z['T'],z['TUV']; N=tnormals(V,np.c_[T])
        if i==0: D0=(V,N)
        else: N=D0[1][cKDTree(D0[0]).query(V)[1]]
        P,NN,UV,F,src=merge(V,N,T,U); part=np.zeros(len(P),int); e=np.load(f'eye{i}.npz'); Q=e['Q']; q=np.concatenate([Q[:,[0,1,2]],Q[Q[:,2]!=Q[:,3]][:,[0,2,3]]]); an=np.arccos(np.clip(e['P'][:,2],-1,1)); cap=an.max(); az=np.arctan2(e['P'][:,1],e['P'][:,0])
        for sg in (1,-1):
            m=np.array([sg,1,1.]); R=frame(EYE_D,HU); p=(e['P']@R.T); r=EYE_R*(1-.02*(i>0)); X=(EYE+p*r)*m; f=q if np.linalg.det(R)*sg>0 else q[:,::-1]; k=len(P); P=np.r_[P,X]; NN=np.r_[NN,p*m]; UV=np.r_[UV,ctr+np.stack([np.cos(az),np.sin(az)],1)*(an/cap*rad)[:,None]]; F=np.r_[F,f+k]; src=np.r_[src,np.full(len(X),-1)]; part=np.r_[part,np.full(len(X),1 if sg>0 else 2)]
        g=np.cross(P[F[:,1]]-P[F[:,0]],P[F[:,2]]-P[F[:,0]]); w=(g*NN[F].mean(1)).sum(1)<0; F[w]=F[w][:,::-1]; np.savez(f'lod{i}.npz',V=P,N=NN,UV=UV,T=F,src=src,part=part); print(f'lod{i}: corners',len(P),'of the hide',len(V),'triangles',len(F),'turned',int(w.sum()),'size cm',(P.max(0)-P.min(0)).round(1))
