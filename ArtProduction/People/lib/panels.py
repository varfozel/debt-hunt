# flat sewing patterns as structured grids: rest shape in 2D metres, first guess in 3D, welded seams, nested levels
import numpy as np
from geo import Cloth, SDF, vnormals
class Curve:
    """pieces: list of (cells, polyline points). Parameter runs over the cells, every piece spaced by arc length"""
    def __init__(s,*pieces):
        s.pc=[]; a=0
        for n,p in pieces:
            p=np.asarray(p,float); d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; s.pc.append((a,n,p,d)); a+=n
        s.n=a
    def __call__(s,t):
        t=np.asarray(t,float); o=np.zeros((len(t),s.pc[0][2].shape[1]))
        for k,(a,n,p,d) in enumerate(s.pc):
            m=(t>=a-1e-9)&((t<=a+n+1e-9) if k==len(s.pc)-1 else (t<a+n-1e-9)); u=(t[m]-a)/n*d[-1]
            for j in range(p.shape[1]): o[m,j]=np.interp(u,d,p[:,j])
        return o
    def length(s): return sum(p[3][-1] for p in s.pc)
def bez(*c,n=60):
    c=np.asarray(c,float); t=np.linspace(0,1,n)[:,None]
    if len(c)==4: return (1-t)**3*c[0]+3*(1-t)**2*t*c[1]+3*(1-t)*t*t*c[2]+t**3*c[3]
    if len(c)==3: return (1-t)**2*c[0]+2*(1-t)*t*c[1]+t*t*c[2]
    return c[0]+(c[-1]-c[0])*t
def tfi(B,T,L,R,s,t):
    # s along B/T (cells cu), t along L/R (cells cv); returns (len(s),len(t),d)
    cu,cv=B.n,L.n; b,tt,l,r=B(s),T(s),L(t),R(t); u=(s/cu)[:,None,None]; v=(t/cv)[None,:,None]
    return (1-v)*b[:,None]+v*tt[:,None]+(1-u)*l[None]+u*r[None]-((1-u)*(1-v)*b[0]+u*(1-v)*b[-1]+(1-u)*v*tt[0]+u*v*tt[-1])
LMAX=5
def winslow(P,it=600):
    # elliptic smoothing of the inside of a flat grid, borders stay: even cells also around the armpit corner
    P=P.copy(); sg=1
    for k in range(it):
        a=(P[2:,1:-1]-P[:-2,1:-1])/2; b=(P[1:-1,2:]-P[1:-1,:-2])/2; al=(b**2).sum(-1,keepdims=True); ga=(a**2).sum(-1,keepdims=True); be=(a*b).sum(-1,keepdims=True)
        x=(al*(P[2:,1:-1]+P[:-2,1:-1])+ga*(P[1:-1,2:]+P[1:-1,:-2])-be/2*(P[2:,2:]-P[2:,:-2]-P[:-2,2:]+P[:-2,:-2]))/(2*(al+ga)+1e-12); P[1:-1,1:-1]+=(x-P[1:-1,1:-1])*.9
    return P
class Grid:
    def __init__(s,name,cu,cv,rest,init,smooth=.6,**k):
        s.name,s.cu,s.cv,s.init=name,cu,cv,init; s.k=k   # rest/init: f(s,t)-> (ns,nt,2|3)
        # smooth on a coarse level, then refine: the nested levels share the same nodes
        l0=2; a,b=np.arange(cu*2**l0+1)/2**l0,np.arange(cv*2**l0+1)/2**l0; R=rest(a,b); W=R+(winslow(R)-R)*smooth if smooth else R; D=W-R
        from scipy.ndimage import zoom
        def rs(x,y):
            from scipy.interpolate import RectBivariateSpline as S
            d=np.stack([S(a,b,D[...,k],kx=min(3,len(a)-1),ky=min(3,len(b)-1))(x,y) for k in range(2)],-1); return rest(x,y)+d
        s.rest=rs
    def nodes(s,l): return np.arange(s.cu*2**l+1)/2**l,np.arange(s.cv*2**l+1)/2**l
    def edge(s,e,l,a=0,b=None):
        nu,nv=s.cu*2**l+1,s.cv*2**l+1; I=np.arange(nu*nv).reshape(nu,nv); q={'B':I[:,0],'T':I[:,-1],'L':I[0,:],'R':I[-1,:]}[e]; n=len(q)-1; b=(n>>l) if b is None else b; return q[a*2**l:b*2**l+1]
class Garment:
    def __init__(s,name): s.name=name; s.g=[]; s.w=[]
    def add(s,g): s.g.append(g); return g
    def weld(s,a,ea,b,eb,ra=(0,None),rb=(0,None),rev=False): s.w.append((a.name,ea,ra,b.name,eb,rb,rev))
    def index(s,l):
        off={}; n=0
        for g in s.g: off[g.name]=n; n+=(g.cu*2**l+1)*(g.cv*2**l+1)
        p=np.arange(n)
        def find(i):
            while p[i]!=i: p[i]=p[p[i]]; i=p[i]
            return i
        G={g.name:g for g in s.g}
        for a,ea,ra,b,eb,rb,rev in s.w:
            x=off[a]+G[a].edge(ea,l,*ra); y=off[b]+G[b].edge(eb,l,*rb); y=y[::-1] if rev else y; assert len(x)==len(y),(a,ea,ra,b,eb,rb,len(x),len(y))
            for i,j in zip(x,y):
                i,j=find(i),find(j)
                if i!=j: p[max(i,j)]=min(i,j)
        r=np.array([find(i) for i in range(n)]); u,inv=np.unique(r,return_inverse=True); return off,inv,len(u)
    def mesh(s,l):
        off,ix,nv=s.index(l); F=[];R=[];D=[];Q=[];gid=[]; UV=[]
        for k,g in enumerate(s.g):
            a,b=g.nodes(l); r=g.rest(a,b); nu,n2=len(a),len(b); I=np.arange(nu*n2).reshape(nu,n2); r=r.reshape(-1,2); UV.append(r)
            q=np.stack([I[:-1,:-1],I[1:,:-1],I[1:,1:],I[:-1,1:]],-1).reshape(-1,4); ii,jj=np.meshgrid(np.arange(nu-1),np.arange(n2-1),indexing='ij'); al=((ii+jj)%2==0).ravel()
            t1=np.where(al[:,None],q[:,[0,1,2]],q[:,[0,1,3]]); t2=np.where(al[:,None],q[:,[2,3,0]],q[:,[2,3,1]]); d1=np.where(al[:,None],[False,False,True],[False,True,False]); d2=np.where(al[:,None],[False,False,True],[False,True,False])
            t=np.concatenate([t1,t2]); d1,d2=d1.copy(),d2.copy()
            if g.k.get('flip'): t=t[:,[0,2,1]]; d1=d1[:,[2,1,0]]; d2=d2[:,[2,1,0]]; q=q[:,[0,3,2,1]]
            rr=r[t]
            if g.k.get('shape3'):   # rest shape is the first 3D shape, laid flat triangle by triangle
                p3=g.init(a,b).reshape(-1,3); q3=p3[t]; e=q3[:,1]-q3[:,0]; L=np.linalg.norm(e,axis=1); u=e/np.maximum(L,1e-12)[:,None]; d=q3[:,2]-q3[:,0]; x=(d*u).sum(1); y=np.linalg.norm(d-u*x[:,None],axis=1); z=0*L; rr=np.stack([np.stack([z,z],1),np.stack([L,z],1),np.stack([x,np.maximum(y,1e-6)],1)],1)*g.k.get('grow',1.)
            F.append(ix[off[g.name]+t]); R.append(rr); D.append(np.concatenate([d1,d2])); Q.append(off[g.name]+q); gid.append(np.full(len(q),k))
        s.l=l; F,R,D=np.concatenate(F),np.concatenate(R),np.concatenate(D); ok=(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,2]!=F[:,0]); F,R,D=(F,R,D) if ok.all() else (F[ok],R[ok],D[ok])   # poles of closed bags
        return dict(nv=nv,ix=ix,off=off,F=F,R=R,D=D,Q=np.concatenate(Q),gid=np.concatenate(gid),uv=np.concatenate(UV),level=l)
    def merge(s,m,A): # per grid vertex values -> welded average
        A=np.asarray(A,float); n=np.bincount(m['ix'],minlength=m['nv']); return np.stack([np.bincount(m['ix'],A[:,k],m['nv'])/n for k in range(A.shape[1])],1)
    def first(s,m):
        l=m['level']; return s.merge(m,np.concatenate([g.init(*g.nodes(l)).reshape(-1,3) for g in s.g]))
    def split(s,m,X):  # welded -> list of grids
        l=m['level']; o=[]
        for g in s.g: a=m['off'][g.name]; nu,nv=g.cu*2**l+1,g.cv*2**l+1; o.append(np.asarray(X)[m['ix'][a:a+nu*nv]].reshape(nu,nv,-1))
        return o
    def refine(s,m0,X,m1):
        def up(A):
            for ax in (0,1):
                A=np.moveaxis(A,ax,0); P=np.concatenate([2*A[:1]-A[1:2],A,2*A[-1:]-A[-2:-1]]); mid=(-P[:-3]+9*P[1:-2]+9*P[2:-1]-P[3:])/16; o=np.empty((2*len(A)-1,)+A.shape[1:]); o[::2]=A; o[1::2]=mid; A=np.moveaxis(o,0,ax)
            return A
        L=s.split(m0,X)
        for _ in range(m1['level']-m0['level']): L=[up(a) for a in L]
        return s.merge(m1,np.concatenate([a.reshape(-1,a.shape[-1]) for a in L]))
    def field(s,m,fn):  # per welded vertex value from fn(grid,s,t)-> (ns,nt)
        l=m['level']; return s.merge(m,np.concatenate([np.broadcast_to(fn(g,*g.nodes(l)),(g.cu*2**l+1,g.cv*2**l+1)).reshape(-1,1) for g in s.g]))[:,0]
def mirror(f): return lambda s,t: f(s,t)*np.array([-1.,1.,1.])
