# Triangulate the game mesh once and for all (the same triangles are baked and exported) and give it smooth normals.
import sys,numpy as np
from kit import D
g=np.load(D+sys.argv[1]); v,ls,lt,vi,uv=g['v'].astype(float),g['ls'],g['lt'],g['vi'],g['uv']; q=np.nonzero(lt==4)[0]; t=np.nonzero(lt==3)[0]; a=ls[q][:,None]+np.arange(4); p=v[vi[a]]; d0=np.linalg.norm(p[:,0]-p[:,2],axis=1); d1=np.linalg.norm(p[:,1]-p[:,3],axis=1); sw=d1<d0; A=np.where(sw[:,None],a[:,[0,1,3]],a[:,[0,1,2]]); B_=np.where(sw[:,None],a[:,[1,2,3]],a[:,[0,2,3]]); c=np.concatenate([A,B_,ls[t][:,None]+np.arange(3)]); face=np.concatenate([q,q,t]); o=np.argsort(face,kind='stable'); c,face=c[o],face[o]; tri=np.stack([vi[c],c],2)
e1=v[tri[:,1,0]]-v[tri[:,0,0]]; e2=v[tri[:,2,0]]-v[tri[:,0,0]]; fn=np.cross(e1,e2); n=np.zeros_like(v)
for k in range(3):
    x=v[tri[:,(k+1)%3,0]]-v[tri[:,k,0]]; y=v[tri[:,(k+2)%3,0]]-v[tri[:,k,0]]; an=np.arccos(np.clip((x*y).sum(1)/(np.linalg.norm(x,axis=1)*np.linalg.norm(y,axis=1)+1e-12),-1,1)); np.add.at(n,tri[:,k,0],fn/(np.linalg.norm(fn,axis=1,keepdims=True)+1e-15)*an[:,None])
n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12; np.savez(D+sys.argv[2],v=g['v'],n=n.astype(np.float32),uv=uv,tri=tri.astype(np.int32),tpart=g['part'][face],tlabel=g['label'][face],tbone=g['bone'][face],part=g['part']); print('GAME triangles',len(tri),'vertices',len(v),{k:int((g['part'][face]==k).sum()) for k in np.unique(g['part'])})
