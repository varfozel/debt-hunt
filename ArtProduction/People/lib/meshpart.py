# parts that are ordinary meshes (head, hands, eyes, hair cards): islands, baking, painting helpers
import numpy as np, cv2
from scipy.ndimage import distance_transform_edt
from scipy.spatial import cKDTree
import geo, paint
from geo import raster, vnormals, BVH, fbm, cells
from atlas import Island, mikk, norm
from paint import ss, mix
class MP:
    """V posed vertices, F triangles, UV (nt,3,2) flat coordinates in metres, I island number per triangle, W weights, C canonical positions, lods: list of (V,F,UV,W,N) for the coarser levels"""
    def __init__(s,name,V,F,UV,W,I=None,C=None,N=None,dens=1.,gutter=True):
        s.name=name; s.V=np.asarray(V,float); s.F=np.asarray(F); s.UV=np.asarray(UV,float); s.W=np.asarray(W,float); s.I=np.zeros(len(F),int) if I is None else np.asarray(I); s.C=s.V if C is None else np.asarray(C,float); s.N=vnormals(s.V,s.F) if N is None else np.asarray(N,float); s.dens=dens if isinstance(dens,dict) else {k:dens for k in np.unique(s.I)}; s.sheet='head'; s.lods=[None,None]; s.isl={}; s.bake=None
    def islands(s):
        for k in np.unique(s.I): q=s.UV[s.I==k].reshape(-1,2); s.isl[k]=Island((s.name,k),q.min(0),q.max(0),s.dens[k])
        return list(s.isl.values())
    def uv(s,UV,I,S):
        o=np.zeros_like(UV)
        for k,q in s.isl.items(): m=I==k; o[m]=q.uv(UV[m],S)
        return o
    def level(s,li,S):
        """V,N,UV,W,F with one vertex per texture corner"""
        V,F,UV,W,N,I=(s.V,s.F,s.UV,s.W,s.N,s.I) if li==0 or s.lods[li-1] is None else s.lods[li-1]
        if not len(F): return np.zeros((0,3)),np.zeros((0,3)),np.zeros((0,2)),np.zeros((0,W.shape[1])),np.zeros((0,3),int)
        uv=s.uv(UV,I,S); k=np.c_[F.reshape(-1),np.round(uv.reshape(-1,2)*S*64).astype(np.int64)]; u,i,inv=np.unique(k,axis=0,return_index=True,return_inverse=True); v=F.reshape(-1)[i]; return V[v],N[v],uv.reshape(-1,2)[i],W[v],inv.reshape(-1,3)
class MCtx(paint.Ctx):
    """like Ctx for grids, but noise and distances live in the canonical body C (metres)"""
    def noise(s,f,o=4,g=.5,seed=1,sp='C',an=(1,1,1)): p=(s.C if sp=='C' else s.P)*np.asarray(an,np.float32); return fbm(p.reshape(-1,3),f,o,g,seed+s.seed).reshape(s.H,s.W)
    def cells(s,f,seed=1,jit=.9,sp='C'): return cells((s.C if sp=='C' else s.P).reshape(-1,3),f,seed+s.seed,jit).reshape(s.H,s.W,3)
    def dist(s,pts,mx=.02,m=None):
        """distance of every texel to a cloud of points in canonical space, and the index"""
        d=np.full(s.u.shape,9.,np.float32); i=np.zeros(s.u.shape,int); q=s.cov if m is None else (s.cov&m)
        if len(pts): lo,hi=np.min(pts,0)-mx,np.max(pts,0)+mx; q=q&(s.C[...,0]>lo[0])&(s.C[...,0]<hi[0])&(s.C[...,1]>lo[1])&(s.C[...,1]<hi[1])&(s.C[...,2]>lo[2])&(s.C[...,2]<hi[2])
        if q.any() and len(pts): a,b=cKDTree(pts).query(s.C[q],distance_upper_bound=mx,workers=4); a[~np.isfinite(a)]=9.; b[b>=len(pts)]=0; d[q]=a; i[q]=b
        return d,i
def dense(p,step=.0006):
    p=np.asarray(p,float); d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; n=max(2,int(d[-1]/step)); a=np.linspace(0,d[-1],n); return np.stack([np.interp(a,d,p[:,k]) for k in range(p.shape[1])],1)
SS=int(__import__('os').environ.get('SS','2'))      # SS=1: four times faster, for trying
def bakemesh(sheet,mp,k,painter,S,ss_=SS,seed=0,ao=None,extra=None,alpha=False,aores=4,mirror=False):
    isl=mp.isl[k]; m=mp.I==k; m=m if mp.bake is None else m&mp.bake; F=mp.F[m]; UV=mp.UV[m]; W,H=isl.w*ss_,isl.h*ss_; uvp=isl.px(UV)*ss_; t,b=raster(uvp/np.array([W,H]),W,H); cov=t>=0
    if not cov.any(): return
    y,x=np.nonzero(cov); tt=t[y,x]; bb=b[y,x].astype(np.float32); I=lambda A: np.einsum('nk,nkd->nd',bb,np.asarray(A,np.float32)[F[tt]])
    def full(A,fill=0.): o=np.full((H,W,A.shape[1]),fill,np.float32); o[y,x]=A; return o
    n0=norm(I(mp.N)); g=isl.inv((np.stack(np.meshgrid(np.arange(W)+.5,np.arange(H)+.5),-1))/ss_).astype(np.float32); aot=np.ones((H,W),np.float32)
    if ao is not None:   # occlusion on a coarser raster, then enlarged
        w,h=max(8,W//aores),max(8,H//aores); t2,b2=raster(uvp/np.array([W,H]),w,h); y2,x2=np.nonzero(t2>=0); f2=F[t2[y2,x2]]; q=b2[y2,x2]; P2=np.einsum('nk,nkd->nd',q,mp.V[f2]); N2=norm(np.einsum('nk,nkd->nd',q,mp.N[f2])); a=np.ones((h,w),np.float32); a[y2,x2]=ao(P2,N2); _,(iy,ix)=distance_transform_edt(t2<0,return_indices=True); aot=cv2.resize(cv2.GaussianBlur(a[iy,ix],(0,0),1.),(W,H),interpolation=cv2.INTER_LINEAR)
    c=MCtx(u=g[...,0],v=g[...,1],P=full(I(mp.V)),C=full(I(mp.C)),N=full(n0),ao=aot,ppm=isl.ppm*ss_,R=None,seed=seed,sx=1,cov=cov,tri=t,bary=b,F=F); c.near_v=lambda A: _near(A,F,t,b,cov); c.op=np.ones((H,W),np.float32); c.interp=lambda A: full(I(np.asarray(A,np.float32).reshape(len(mp.V),-1))); c.__dict__.update(extra or {})
    painter(c)
    # height -> world normal by the surface gradient, then into the tangent space of the mesh
    h=c.h; 
    if (~cov).any(): _,(iy,ix)=distance_transform_edt(~cov,return_indices=True); h=h[iy,ix]
    gy,gx=np.gradient(h); pk=isl.ppm*ss_; sl=c.slope/pk; gx=gx+(sl[...,1] if isl.r else sl[...,0]); gy=gy+(-sl[...,0] if isl.r else sl[...,1]); V3=mp.V[F]; uvq=uvp; e1,e2=V3[:,1]-V3[:,0],V3[:,2]-V3[:,0]; d1,d2=uvq[:,1]-uvq[:,0],uvq[:,2]-uvq[:,0]; de=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]; de=np.where(np.abs(de)<1e-9,1e-9,de); Px=(e1*d2[:,1:2]-e2*d1[:,1:2])/de[:,None]; Py=(e2*d1[:,0:1]-e1*d2[:,0:1])/de[:,None]
    px,py=Px[tt],Py[tt]; r1=np.cross(py,n0); r2=np.cross(n0,px); det=(px*r1).sum(1); det=np.where(np.abs(det)<1e-14,1e-14,det); gr=(gx[y,x][:,None]*r1+gy[y,x][:,None]*r2)/det[:,None]; l=np.linalg.norm(gr,axis=1,keepdims=True); gr*=np.minimum(1,2.2/np.maximum(l,1e-9)); nw=c.N[y,x]-gr
    f2=mp.F[m]; uv1=mp.uv(mp.UV[m],mp.I[m],S); T,sg=mikk(mp.V,f2,mp.N,uv1); Tt=np.einsum('nk,nkd->nd',bb,T[tt]); nn=np.einsum('nk,nkd->nd',bb,mp.N[f2[tt]]); w=sg[tt,0][:,None]; B=np.cross(nn,Tt)*w; c1,c2,c3=np.cross(B,nn),np.cross(nn,Tt),np.cross(Tt,B); d=(Tt*c1).sum(1,keepdims=True); d=np.where(np.abs(d)<1e-6,1e-6,d); q=np.stack([(c1*nw).sum(1),(c2*nw).sum(1),(c3*nw).sum(1)],1)/d; q[:,2]=np.maximum(q[:,2],.12); nt=np.zeros((H,W,3),np.float32); nt[...,2]=1; nt[y,x]=norm(q)
    occ=np.clip(c.ao*(.45+.55*c.cav),0,1); sheet.put(isl,cov,c.alb,nt,np.dstack([c.metal,occ,c.rough]),alpha=c.op*cov if alpha else None,ss=ss_)
def sampler(V,F,C,seed=0):
    """random points on a mesh, area weighted: returns fn(n,mask fn on canonical points) -> dict of canonical, posed, normals, weights index"""
    rg=np.random.default_rng(seed); a=np.linalg.norm(np.cross(C[F[:,1]]-C[F[:,0]],C[F[:,2]]-C[F[:,0]]),axis=1); nC=vnormals(C,F); nV=vnormals(V,F)
    def f(n,mask,over=1.):
        o=[]; tot=0
        for _ in range(60):
            t=rg.choice(len(F),size=max(2000,n*4),p=a/a.sum()); r=rg.random((len(t),2)); r=np.where(r.sum(1,keepdims=True)>1,1-r,r); w=np.c_[1-r.sum(1),r]; c=np.einsum('nk,nkd->nd',w,C[F[t]]); p=mask(c); k=rg.random(len(t))<p; o.append((t[k],w[k])); tot+=k.sum()
            if tot>=n: break
        t=np.concatenate([q[0] for q in o])[:n]; w=np.concatenate([q[1] for q in o])[:n]; g=lambda A: np.einsum('nk,nkd->nd',w,A[F[t]]); return dict(t=t,w=w,C=g(C),P=g(V),NC=norm(g(nC)),N=norm(g(nV)),g=g)
    return f

def _near(A,F,t,b,cov):
    """value of the nearest corner (for numbers that must not be blended)"""
    o=np.full(t.shape,-1.,np.float32); y,x=np.nonzero(cov); k=b[y,x].argmax(1); o[y,x]=np.asarray(A)[F[t[y,x],k]]; return o
