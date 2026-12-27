import numpy as np, ctypes, os
from kit import *
_L=ctypes.CDLL(os.path.dirname(os.path.abspath(__file__))+'/disp.dylib'); _f=ctypes.c_float
SG=np.dtype([('a',np.float32,3),('b',np.float32,3),('ra',np.float32),('rb',np.float32),('s0',np.float32),('s1',np.float32),('id',np.int32)])
ss=lambda a,b,v:(lambda t:t*t*(3-2*t))(np.clip((v-a)/(b-a),0,1))
def smooth(p,q,it,lam=.6): p=np.ascontiguousarray(p,np.float32).copy(); k=1 if p.ndim==1 else p.shape[1]; q=np.ascontiguousarray(q,np.int32); _L.smooth(ptr(p),len(p),k,ptr(q),len(q),it,_f(lam)); return p
def vnorm(v,q): v=np.ascontiguousarray(v,np.float32); q=np.ascontiguousarray(q,np.int32); n=np.empty_like(v); _L.vnormals(ptr(v),len(v),ptr(q),len(q),ptr(n)); return n
def curves(v,C,R):       # C: list of (points, radii); distance, radius, arc position 0..1, curve id for every vertex
    o=[]
    for i,(p,r) in enumerate(C): p=np.asarray(p,np.float32); r=np.broadcast_to(np.asarray(r,np.float32),len(p)); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; l=l/max(l[-1],1e-9); a=np.zeros(len(p)-1,SG); a['a'],a['b'],a['ra'],a['rb'],a['s0'],a['s1'],a['id']=p[:-1],p[1:],r[:-1],r[1:],l[:-1],l[1:],i; o.append(a)
    s=np.concatenate(o); v=np.ascontiguousarray(v,np.float32); n=len(v); d,r,t,sd=(np.empty(n,np.float32) for _ in range(4)); k=np.empty(n,np.int32); _L.curve_dist(ptr(v),n,ptr(s),len(s),_f(R),ptr(d),ptr(r),ptr(t),ptr(k),ptr(sd)); return d,r,t,k
MN=np.dtype([('c',np.float32,3),('up',np.float32,3),('w',np.float32),('th',np.float32),('l',np.float32)])
def fibres(v,FIB,nz,amp):
    N=[];off=[0];fr=[]
    for p,u,w,th in FIB:
        for sg in(1,-1): c=crom(p*[sg,1,1],3); a=np.zeros(len(c),MN); a['c']=c; a['up']=crom(u*[sg,1,1],3); a['w']=np.clip(crom(w,3)[:,0],.004,None); a['th']=np.clip(crom(th,3)[:,0],.004,None); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(c,axis=0),axis=1))]; a['l']=l/l[-1]; N.append(a); off.append(off[-1]+len(a)); fr.append(max(3,a['w'].max()*2/.0105))
    N=np.concatenate(N); off=np.array(off,np.int32); fr=np.array(fr,np.float32); v=np.ascontiguousarray(v,np.float32); nz=np.ascontiguousarray(nz,np.float32); H=np.zeros(len(v),np.float32); st=H.copy(); _L.fibres(ptr(v),len(v),ptr(N),ptr(off),ptr(fr),len(fr),ptr(nz),_f(amp),ptr(H),ptr(st)); return H,st
def noise3(p,f,seed=0):   # smooth value noise in -1..1
    rng=np.random.default_rng(seed); T=rng.uniform(-1,1,(32,32,32)).astype(np.float32); g=np.asarray(p,np.float32)*f; i=np.floor(g).astype(np.int32); t=g-i; t=t*t*(3-2*t); i&=31; j=(i+1)&31; X,Y,Z=t.T; a=lambda x,y,z:T[x,y,z]
    c0=(a(i[:,0],i[:,1],i[:,2])*(1-X)+a(j[:,0],i[:,1],i[:,2])*X)*(1-Y)+(a(i[:,0],j[:,1],i[:,2])*(1-X)+a(j[:,0],j[:,1],i[:,2])*X)*Y; c1=(a(i[:,0],i[:,1],j[:,2])*(1-X)+a(j[:,0],i[:,1],j[:,2])*X)*(1-Y)+(a(i[:,0],j[:,1],j[:,2])*(1-X)+a(j[:,0],j[:,1],j[:,2])*X)*Y; return c0*(1-Z)+c1*Z
def fbm(p,f,o=4,seed=0): return sum(noise3(p,f*2**k,seed+k)*.5**k for k in range(o))/1.6
def sample(A,lo,vox,p):
    g=(p-lo)/vox; i=np.clip(np.floor(g).astype(int),0,np.array(A.shape)-2); t=(g-i).astype(np.float32); o=0
    for a in(0,1):
        for b in(0,1):
            for c in(0,1): o=o+A[i[:,0]+a,i[:,1]+b,i[:,2]+c]*(t[:,0] if a else 1-t[:,0])*(t[:,1] if b else 1-t[:,1])*(t[:,2] if c else 1-t[:,2])
    return o
def filler(v,q,r=.018,vox=.005):     # the body with every narrow groove rounded off, as a sampled distance field
    import openvdb as vdb
    T=vdb.createLinearTransform(vox); g=vdb.FloatGrid.createLevelSetFromPolygons(v.astype(np.float32),quads=q.astype(np.uint32),transform=T,halfWidth=r/vox+3); p,tr,qu=g.convertToPolygons(isovalue=r); g=vdb.FloatGrid.createLevelSetFromPolygons(p.astype(np.float32),triangles=tr.astype(np.uint32),quads=qu.astype(np.uint32),transform=T,halfWidth=2*r/vox+3); lo=np.floor(v.min(0)/vox).astype(int)-4; n=np.ceil(v.max(0)/vox).astype(int)+4-lo; A=np.empty(tuple(int(x) for x in n),np.float32); g.copyToArray(A,ijk=tuple(int(x) for x in lo)); A+=r; return A,lo*vox,vox
def fill_at(F,v):
    A,o,vox=F; d=np.minimum(sample(A,o,vox,v),0); G=np.stack([sample(A,o,vox,v+np.eye(3)[k]*vox)-sample(A,o,vox,v-np.eye(3)[k]*vox) for k in range(3)],1); return -d,G/(np.linalg.norm(G,axis=1,keepdims=True)+1e-9)

def biggest(v,f):              # drop the stray bubbles, keep the main shell
    a=np.concatenate([f[:,k] for k in range(f.shape[1])]); b=np.concatenate([f[:,(k+1)%f.shape[1]] for k in range(f.shape[1])]); p=np.arange(len(v))
    while True:
        m=np.minimum(p[a],p[b]); r=p.copy(); np.minimum.at(r,p[a],m); np.minimum.at(r,p[b],m); r=r[r]
        if (r==p).all(): break
        p=r
    u,c=np.unique(p,return_counts=True); k=p==u[c.argmax()]; n=np.cumsum(k)-1; return v[k],n[f[k[f[:,0]]]].astype(np.int32),k
