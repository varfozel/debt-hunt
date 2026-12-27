# islands of all clothes in one texture: packing, baking, saving
import numpy as np, cv2
from scipy.ndimage import distance_transform_edt
from geo import raster, BVH
import paint
def pack(rects,W,H):
    """rects (n,2) px incl. padding -> positions and rotated flags, or None (max rects, best short side fit)"""
    free=[(0,0,W,H)]; out=[None]*len(rects)
    for i in sorted(range(len(rects)),key=lambda i:-max(rects[i])*1e4-min(rects[i])):
        w,h=rects[i]; best=None
        for x,y,fw,fh in free:
            for r,(a,b) in enumerate(((w,h),(h,w))):
                if a<=fw and b<=fh: q=(min(fw-a,fh-b),max(fw-a,fh-b)); best=min(best,(q,x,y,a,b,r)) if best else (q,x,y,a,b,r)
        if best is None: return None
        _,x,y,a,b,r=best; out[i]=(x,y,r); nf=[]
        for fx,fy,fw,fh in free:
            if x>=fx+fw or x+a<=fx or y>=fy+fh or y+b<=fy: nf.append((fx,fy,fw,fh)); continue
            if x>fx: nf.append((fx,fy,x-fx,fh))
            if x+a<fx+fw: nf.append((x+a,fy,fx+fw-x-a,fh))
            if y>fy: nf.append((fx,fy,fw,y-fy))
            if y+b<fy+fh: nf.append((fx,y+b,fw,fy+fh-y-b))
        nf=[f for f in nf if f[2]>6 and f[3]>6]; free=[f for i_,f in enumerate(nf) if not any(j!=i_ and g[0]<=f[0] and g[1]<=f[1] and g[0]+g[2]>=f[0]+f[2] and g[1]+g[3]>=f[1]+f[3] and (g!=f or j<i_) for j,g in enumerate(nf))]
    return out
class Island:
    """a flat piece of texture: lo/hi in metres (panel coordinates), k = importance (texture density factor)"""
    def __init__(s,key,lo,hi,k=1.): s.key=key; s.lo=np.asarray(lo,float); s.hi=np.asarray(hi,float); s.k=k
    def size(s,ppm,pad): return tuple(np.ceil((s.hi-s.lo)*ppm*s.k).astype(int)+2*pad)
    def place(s,x,y,r,ppm,pad): s.x,s.y,s.r,s.ppm,s.pad=x,y,r,ppm*s.k,pad; w,h=s.size(ppm,pad); s.w,s.h=(h,w) if r else (w,h)
    def px(s,R):  # panel metres -> texture pixels inside the island
        R=np.asarray(R,float); p=(R-s.lo)*s.ppm; return (np.stack([p[...,1],(s.hi[0]-s.lo[0])*s.ppm-p[...,0]],-1) if s.r else p)+s.pad
    def uv(s,R,S): return (s.px(R)+[s.x,s.y])/S
    def inv(s,p): q=(p-s.pad)/s.ppm; return np.stack([(s.hi[0]-s.lo[0])-q[...,1],q[...,0]],-1)+s.lo if s.r else q+s.lo
def layout(isl,S,pad=3):
    lo,hi=100.,6000.
    for _ in range(18):
        m=(lo*hi)**.5; r=pack([i.size(m,pad) for i in isl],*np.broadcast_to(S,2).tolist())
        if r: lo=m; best=r
        else: hi=m
    for i,b in zip(isl,best): i.place(*b,lo,pad)
    a=sum(np.prod(i.size(lo,0)) for i in isl)/np.prod(np.broadcast_to(S,2)); print(f'  atlas {S}: {len(isl)} islands, {lo:.0f} px per metre, {a*100:.0f}% filled'); return lo
def mikk(V,F,N,UV):
    """tangents per corner the way MikkTSpace does it: V,N per vertex, F (n,3), UV (n,3,2); corners with equal vertex, uv and handedness share"""
    e1,e2=V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]; d1,d2=UV[:,1]-UV[:,0],UV[:,2]-UV[:,0]; a=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]; sg=np.where(a<0,-1.,1.); T=(e1*d2[:,1:2]-e2*d1[:,1:2])*sg[:,None]; T/=np.maximum(np.linalg.norm(T,axis=1,keepdims=True),1e-20)
    C=F.reshape(-1); n=N[C]; t=np.repeat(T,3,0); t=t-n*(n*t).sum(1,keepdims=True); t/=np.maximum(np.linalg.norm(t,axis=1,keepdims=True),1e-20)
    A=[]
    for k in range(3):
        p=V[F[:,k]]; m=N[F[:,k]]; x=V[F[:,(k+1)%3]]-p; y=V[F[:,(k+2)%3]]-p; x=x-m*(m*x).sum(1,keepdims=True); y=y-m*(m*y).sum(1,keepdims=True); A.append(np.arccos(np.clip((x*y).sum(1)/np.maximum(np.linalg.norm(x,axis=1)*np.linalg.norm(y,axis=1),1e-20),-1,1)))
    w=np.stack(A,1).reshape(-1); key=np.c_[C,np.round(UV.reshape(-1,2)*1e6).astype(np.int64),np.repeat(sg,3).astype(int)]; _,g=np.unique(key,axis=0,return_inverse=True); g=g.ravel(); S=np.stack([np.bincount(g,t[:,k]*w) for k in range(3)],1); S/=np.maximum(np.linalg.norm(S,axis=1,keepdims=True),1e-20); return S[g].reshape(-1,3,3),np.repeat(sg,3).reshape(-1,3)
def norm(a): return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-20)
class Sheet:
    """accumulates baked islands"""
    def __init__(s,S): s.S=S; W,H=np.broadcast_to(S,2).tolist(); s.c=np.zeros((H,W,3),np.float32); s.n=np.zeros((H,W,3),np.float32); s.m=np.zeros((H,W,3),np.float32); s.a=np.zeros((H,W),np.float32); s.op=np.ones((H,W),np.float32)     # S: side of a square, or width and height
    def put(s,i,cov,alb,nrm,mask,alpha=None,ss=2):
        def dn(A): A=A.astype(np.float32); return cv2.resize(A,(i.w,i.h),interpolation=cv2.INTER_AREA)
        w=dn(cov.astype(np.float32)); q=np.maximum(w,1e-6)[...,None]; y,x=slice(i.y,i.y+i.h),slice(i.x,i.x+i.w); on=w>.01
        for T,A in ((s.c,alb),(s.n,nrm),(s.m,mask)): T[y,x][on]=(dn(A*cov[...,None])/q)[on]
        s.a[y,x]=np.maximum(s.a[y,x],w)
        if alpha is not None: s.op[y,x]=dn(alpha.astype(np.float32))
    def fill(s):
        _,(iy,ix)=distance_transform_edt(s.a<=.01,return_indices=True); s.c,s.n,s.m=s.c[iy,ix],norm(s.n[iy,ix]),s.m[iy,ix]
    def save(s,path,alpha=False):
        f=lambda a: np.clip(a*255+.5,0,255).astype(np.uint8)[::-1]; c=f(paint.srgb(s.c)); c=np.dstack([c[...,::-1],f(s.op)]) if alpha else c[...,::-1]; cv2.imwrite(path+'_albedo.png',c); cv2.imwrite(path+'_normal.png',f(s.n*.5+.5)[...,::-1]); m=s.m; M=np.dstack([f(0*m[...,0]),f(m[...,1]),f(m[...,0]),f(1-m[...,2])]); cv2.imwrite(path+'_mask.png',M)   # B,G,R,A = 0, occlusion, metallic, smoothness
SS=int(__import__('os').environ.get('SS','2'))      # SS=1: four times faster
def bake(sheet,isl,mesh,fine,painter,seed=0,ss=SS,sx=1,extra=None):
    """mesh: V,N,F(tri),T(corner),sg(corner),R(corner flat),st(corner); fine: grids P,N,ao,curv,edge R at N nodes per cell"""
    W,H=isl.w*ss,isl.h*ss; uvp=isl.px(mesh['R'])*ss/np.array([W,H]); t,b=raster(uvp,W,H); cov=t>=0
    if not cov.any(): return
    y,x=np.nonzero(cov); tt=t[y,x]; bb=b[y,x].astype(float); I=lambda A: np.einsum('nk,nkd->nd',bb,A[tt])
    st=np.zeros((H,W,2),np.float32); g=isl.inv((np.stack(np.meshgrid(np.arange(W)+.5,np.arange(H)+.5),-1))/ss); st[y,x]=I(mesh['st'])
    N=fine['n']; mx=np.where(cov,st[...,1]*N,-1).astype(np.float32); my=np.where(cov,st[...,0]*N,-1).astype(np.float32); rm=lambda A: cv2.remap(np.asarray(A,np.float32),mx,my,cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE)
    P,Nf=rm(fine['P']),norm(rm(fine['N'])).astype(np.float32); c=paint.Ctx(u=g[...,0].astype(np.float32),v=g[...,1].astype(np.float32),s=st[...,0],t=st[...,1],P=P,N=Nf,ao=np.clip(rm(fine['ao']),0,1),curv=rm(fine['curv']),ppm=isl.ppm*ss,R=fine['R'],seed=seed,sx=sx,cov=cov); c.__dict__.update(extra or {})
    painter(c)
    n0=I(mesh['N']); T=I(mesh['T']); w=mesh['sg'][tt,0][:,None]; B=np.cross(n0,T)*w; nf=c.N[y,x].astype(float); c1,c2,c3=np.cross(B,n0),np.cross(n0,T),np.cross(T,B); d=(T*c1).sum(1,keepdims=True); d=np.where(np.abs(d)<1e-6,1e-6,d); q=np.stack([(c1*nf).sum(1),(c2*nf).sum(1),(c3*nf).sum(1)],1)/d; z=np.maximum(q[:,2],.15); a=np.zeros((H,W,2),np.float32); a[y,x]=q[:,:2]/z[:,None]
    h=c.h.copy(); 
    if (~cov).any(): _,(iy,ix)=distance_transform_edt(~cov,return_indices=True); h=h[iy,ix]
    gy,gx=np.gradient(h); k=isl.ppm*ss; sl=c.slope if not isl.r else np.stack([c.slope[...,1],-c.slope[...,0]],-1); a[...,0]-=gx*k+sl[...,0]; a[...,1]-=gy*k+sl[...,1]; a=np.clip(a,-2.2,2.2); nt=norm(np.dstack([a,np.ones((H,W),np.float32)])); occ=np.clip(c.ao*(.45+.55*c.cav),0,1); sheet.put(isl,cov,c.alb,nt,np.dstack([c.metal,occ,c.rough]),ss=ss)
