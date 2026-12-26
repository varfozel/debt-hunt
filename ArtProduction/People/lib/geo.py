# numpy front of geo.dll
import ctypes as C, numpy as np, os
# the PC is shared with renders: threads sleep at barriers instead of spinning
for _k,_v in (('KMP_BLOCKTIME','0'),('OMP_WAIT_POLICY','PASSIVE'),('OMP_NUM_THREADS','10')): os.environ.setdefault(_k,_v)
_d=C.CDLL(os.path.join(os.path.dirname(os.path.abspath(__file__)),'geo.dll'))
f32=np.float32; i32=np.int32
def _f(a): return np.ascontiguousarray(a,f32)
def _i(a): return np.ascontiguousarray(a,i32)
def _p(a): return a.ctypes.data_as(C.c_void_p) if a is not None else None
_d.bvh_new.restype=C.c_void_p
class BVH:
    def __init__(s,V,F): s.V,s.F=_f(V),_i(F); s.h=C.c_void_p(_d.bvh_new(_p(s.V),_p(s.F),len(s.F)))
    def __del__(s):
        try: _d.bvh_del(s.h)
        except Exception: pass
    def near(s,P,maxd=1e3):
        P=_f(P); n=len(P); t=np.empty(n,i32); b=np.zeros((n,3),f32); d=np.empty(n,f32); _d.bvh_near(s.h,_p(P),n,C.c_float(maxd),_p(t),_p(b),_p(d)); return t,b,d
    def ray(s,O,D,tmin=0,tmax=1e3):
        O,D=_f(O),_f(D); n=len(O); t=np.empty(n,f32); i=np.empty(n,i32); b=np.zeros((n,3),f32); _d.bvh_ray(s.h,_p(O),_p(D),n,C.c_float(tmin),C.c_float(tmax),_p(t),_p(i),_p(b)); return t,i,b
    def ao(s,P,N,rays=64,dist=.3,bias=.002):
        P,N=_f(P),_f(N); o=np.empty(len(P),f32); _d.bvh_ao(s.h,_p(P),_p(N),len(P),rays,C.c_float(dist),C.c_float(bias),_p(o)); return o
def tri(F):
    F=np.asarray(F)
    if F.shape[1]==3: return F
    a=F[:,[0,1,2]]; b=F[:,[0,2,3]]; b=b[F[:,3]>=0]; return np.concatenate([a,b])
class SDF:
    def __init__(s,a,org,h): s.a=_f(a); s.org=np.asarray(org,float); s.h=float(h)      # a[z,y,x]
    @staticmethod
    def mesh(V,F,h=.005,pad=.12,lo=None,hi=None):
        V=np.asarray(V,float); F=tri(F); u=np.unique(F); lo=V[u].min(0)-pad if lo is None else np.asarray(lo,float); hi=V[u].max(0)+pad if hi is None else np.asarray(hi,float)
        n=np.ceil((hi-lo)/h).astype(int)+1; a=np.empty((n[2],n[1],n[0]),f32); v=_f(V); f=_i(F); d=_i(n); _d.mesh_sdf(_p(v),len(v),_p(f),len(f),_p(_f(lo)),C.c_float(h),_p(d),_p(a)); return SDF(a,lo,h)
    def like(s,V,F): return SDF.mesh(V,F,s.h,lo=s.org,hi=s.org+(np.array(s.a.shape[::-1])-1)*s.h)
    def __call__(s,P):
        P=(np.asarray(P,float)-s.org)/s.h; n=np.array(s.a.shape[::-1]); q=np.clip(P,0,n-1.001); i=q.astype(int); f=q-i; a=s.a; x,y,z=i.T; fx,fy,fz=f.T
        def g(k,j,l): return a[z+k,y+j,x+l]
        c0=(g(0,0,0)*(1-fx)+g(0,0,1)*fx)*(1-fy)+(g(0,1,0)*(1-fx)+g(0,1,1)*fx)*fy; c1=(g(1,0,0)*(1-fx)+g(1,0,1)*fx)*(1-fy)+(g(1,1,0)*(1-fx)+g(1,1,1)*fx)*fy; return c0*(1-fz)+c1*fz
    def grad(s,P,e=None):
        e=e or s.h; P=np.asarray(P,float); g=np.stack([s(P+np.eye(3)[k]*e)-s(P-np.eye(3)[k]*e) for k in range(3)],1); return g/np.maximum(np.linalg.norm(g,axis=1,keepdims=True),1e-9)
    def push(s,P,off,it=6):
        P=np.array(P,float)
        for _ in range(it):
            d=s(P); m=d<off
            if not m.any(): break
            P[m]+=s.grad(P[m])*(np.broadcast_to(off,d.shape)[m]-d[m])[:,None]
        return P
    def onto(s,P,off=.004,it=40):
        """nearest place on the surface, from either side"""
        P=np.array(np.atleast_2d(P),float)
        for _ in range(it): P-=s.grad(P,.006)*((s(P)-off)*.7)[:,None]
        return P
    def march(s,O,D,off=0.,tmax=.8,step=.004,inward=False):
        # distance along rays where the field first reaches off from inside (or the last place, coming from outside)
        O,D=np.asarray(O,float),np.asarray(D,float); D=D/np.linalg.norm(D,axis=-1,keepdims=True); t=np.arange(0,tmax,step); v=np.stack([s(O+D*x) for x in t],1)-off; r=np.full(len(O),np.nan)
        if inward:
            m=v<0; k=v.shape[1]-1-np.argmax(m[:,::-1],1); ok=m.any(1)&(k<v.shape[1]-1); i=np.nonzero(ok)[0]; a,b=v[i,k[i]],v[i,k[i]+1]; r[i]=t[k[i]]+step*a/(a-b)
        else:
            m=(v[:,1:]>=0)&(v[:,:-1]<0); k=np.argmax(m,1); ok=m.any(1); i=np.nonzero(ok)[0]; a,b=v[i,k[i]],v[i,k[i]+1]; r[i]=t[k[i]]+step*a/(a-b)
        return r
def smin(a,b): return SDF(np.minimum(a.a,b.a),a.org,a.h)
def fbm(P,f,o=4,g=.5,seed=1):
    P=_f(P); r=np.empty(len(P),f32); _d.fbm(_p(P),len(P),C.c_float(f),o,C.c_float(g),seed,_p(r)); return r
def cells(P,f,seed=1,jit=.9):
    P=_f(P); r=np.empty((len(P),3),f32); _d.cells(_p(P),len(P),C.c_float(f),seed,C.c_float(jit),_p(r)); return r
def raster(uv,W,H):
    W,H=int(W),int(H); uv=_f(uv).reshape(-1,6); t=np.full((H,W),-1,i32); b=np.zeros((H,W,3),f32); _d.raster(_p(uv),len(uv),W,H,_p(t),_p(b)); return t,b
def colour(ix,nv):
    ix=_i(ix); c=np.empty(len(ix),i32); n=_d.colour(len(ix),ix.shape[1],_p(ix),nv,_p(c)); return c,n
class _Cl(C.Structure):
    _fields_=[('nv',C.c_int),('x',C.c_void_p),('v',C.c_void_p),('w',C.c_void_p),('ne',C.c_int),('e',C.c_void_p),('el',C.c_void_p),('ec',C.c_void_p),('nec',C.c_int),('eco',C.c_void_p),('nb',C.c_int),('b',C.c_void_p),('bk',C.c_void_p),('bc',C.c_void_p),('b0',C.c_void_p),('nbc',C.c_int),('bco',C.c_void_p),
     ('ns',C.c_int),('sd',C.c_void_p*4),('sdim',C.c_int*12),('sorg',C.c_float*12),('sh',C.c_float*4),('thick',C.c_void_p),('band',C.c_void_p),('mu',C.c_float),('blend',C.c_int),
     ('dself',C.c_float),('exs',C.c_void_p),('ex',C.c_void_p),('every',C.c_int),('gz',C.c_float),('damp',C.c_float),('dt',C.c_float),('sub',C.c_int),('frames',C.c_int),('tgt',C.c_void_p),('tk',C.c_void_p),('press',C.c_void_p),('nf',C.c_int),('f',C.c_void_p),('vmax',C.c_float),('el2',C.c_void_p),('mus',C.c_float),('xf0',C.c_void_p),('xf1',C.c_void_p)]
assert _d.cloth_size()==C.sizeof(_Cl),(_d.cloth_size(),C.sizeof(_Cl))
_d.cloth.restype=C.c_float
class Cloth:
    """V rest triangles given in the flat pattern: F (nt,3) vertex ids, R (nt,3,2) flat corner positions, diag (nt,3) true where the edge k->k+1 is a diagonal"""
    def __init__(s,nv,F,R,diag,rho=.5,ks=6e3,kd=6e2,kb=2e-4,kbv=None,ksv=None,seam=None):
        s.nv=nv; s.F=_i(F); R=np.asarray(R,float); e1,e2=R[:,1]-R[:,0],R[:,2]-R[:,0]; A=np.abs(e1[:,0]*e2[:,1]-e1[:,1]*e2[:,0])/2; m=np.zeros(nv); np.add.at(m,s.F.ravel(),np.repeat(A*rho/3,3)); s.m=np.maximum(m,1e-7); s.w=_f(1/s.m); s.area=A
        # edges
        a=np.concatenate([s.F[:,k] for k in range(3)]); b=np.concatenate([s.F[:,(k+1)%3] for k in range(3)]); L=np.concatenate([np.linalg.norm(R[:,(k+1)%3]-R[:,k],axis=1) for k in range(3)]); dg=np.concatenate([diag[:,k] for k in range(3)]); op=np.concatenate([s.F[:,(k+2)%3] for k in range(3)]); T=np.tile(np.arange(len(F)),3)
        # cotangents at both ends of every directed edge
        def cot(p,q,r): u,v=q-p,r-p; return (u*v).sum(1)/np.maximum(np.abs(u[:,0]*v[:,1]-u[:,1]*v[:,0]),1e-12)
        ca=np.concatenate([cot(R[:,k],R[:,(k+1)%3],R[:,(k+2)%3]) for k in range(3)]); cb=np.concatenate([cot(R[:,(k+1)%3],R[:,k],R[:,(k+2)%3]) for k in range(3)])
        lo,hi=np.minimum(a,b),np.maximum(a,b); sw=a>b; ca,cb=np.where(sw,cb,ca),np.where(sw,ca,cb); key=lo.astype(np.int64)*nv+hi; o=np.argsort(key,kind='stable'); ku,st,cn=np.unique(key[o],return_index=True,return_counts=True)
        E=np.stack([lo[o][st],hi[o][st]],1); l=np.add.reduceat(L[o],st)/cn; d=dg[o][st]; k=np.where(d,kd,ks).astype(float)
        if ksv is not None: k*=(ksv[E[:,0]]+ksv[E[:,1]])/2
        s.E0=E; s.L0=l; s.K0=k; s.bnd=E[cn==1]
        i=o[st[cn==2]]; j=o[st[cn==2]+1]; B=np.stack([lo[i],hi[i],op[i],op[j]],1); K=np.stack([cb[i]+cb[j],ca[i]+ca[j],-ca[i]-cb[i],-ca[j]-cb[j]],1); ar=A[T[i]]+A[T[j]]; bk=np.full(len(B),float(kb))
        if kbv is not None: bk*=np.sqrt(kbv[B[:,0]]*kbv[B[:,1]])
        ok=np.isfinite(K).all(1)&(ar>1e-12)&(B[:,2]!=B[:,3]); B,K,ar,bk=B[ok],K[ok],ar[ok],bk[ok]; s.B0=B; s.BK0=K; s.BC0=ar/(3*bk)
        s._sort()
        # neighbours closer than two rings are not collided
        from scipy.sparse import coo_matrix
        G=coo_matrix((np.ones(2*len(E),np.int8),(np.r_[E[:,0],E[:,1]],np.r_[E[:,1],E[:,0]])),shape=(nv,nv)).tocsr(); G2=(G@G+G).tocsr(); s.exs=_i(G2.indptr); s.ex=_i(G2.indices); s.G=G
        s.x=None; s.v=np.zeros((nv,3),f32); s.b0=None
    def _sort(s):
        c,n=colour(s.E0,s.nv); o=np.lexsort((s.E0[:,0],c)); s.eo=o; s.e=_i(s.E0[o]); s.el=_f(s.L0[o]); s.ec=_f(1/s.K0[o]); s.eco=_i(np.r_[0,np.cumsum(np.bincount(c,minlength=n))])
        c,n=colour(s.B0,s.nv); o=np.lexsort((s.B0[:,0],c)); s.bo=o; s.b=_i(s.B0[o]); s.bk=_f(s.BK0[o]); s.bc=_f(s.BC0[o]); s.bco=_i(np.r_[0,np.cumsum(np.bincount(c,minlength=n))])
    def crease(s,keep=.5,lim=.25):
        # plastic memory: part of the present bending becomes the rest shape
        x=s.x; b=s.b; B=(s.bk[:,:,None]*x[b]).sum(1); A,Bb,Cc,E=x[b[:,0]],x[b[:,1]],x[b[:,2]],x[b[:,3]]; n=np.cross(Bb-A,Cc-A)+np.cross(E-A,Bb-A); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12); v=(B*n).sum(1); o=s.b0 if s.b0 is not None else 0*v; s.b0=_f(o+(v-o)*keep)
    def scale_edges(s,fn): s.el=_f(s.L0[s.eo]*fn(s.E0[s.eo]))
    def run(s,sdfs,frames=60,sub=12,dt=1/60,thick=.004,band=None,mu=.4,dself=0,every=6,g=-9.81,damp=2.,tgt=None,tk=None,press=None,blend=False,vmax=3.,mus=0.,pin=None,l2=None,xf=None):
        c=_Cl(); w=s.w.copy()
        if pin is not None: w[pin]=0
        th=_f(np.broadcast_to(thick,(s.nv,))); bd=None if band is None else _f(np.broadcast_to(band,(s.nv,))); s.x=_f(s.x); s.v=_f(s.v); T=None if tgt is None else _f(tgt); TK=None if tk is None else _f(np.broadcast_to(tk,(s.nv,))); pr=None if press is None else _f(np.broadcast_to(press,(s.nv,))); L2=None if l2 is None else _f(l2)
        c.nv=s.nv;c.x=_p(s.x);c.v=_p(s.v);c.w=_p(w);c.ne=len(s.e);c.e=_p(s.e);c.el=_p(s.el);c.ec=_p(s.ec);c.nec=len(s.eco)-1;c.eco=_p(s.eco);c.nb=len(s.b);c.b=_p(s.b);c.bk=_p(s.bk);c.bc=_p(s.bc);c.b0=_p(s.b0);c.nbc=len(s.bco)-1;c.bco=_p(s.bco)
        c.ns=len(sdfs)
        for i,q in enumerate(sdfs):
            c.sd[i]=_p(q.a)
            for k in range(3): c.sdim[3*i+k]=q.a.shape[2-k]; c.sorg[3*i+k]=q.org[k]
            c.sh[i]=q.h
        c.thick=_p(th);c.band=_p(bd);c.mu=mu;c.blend=int(blend);c.dself=dself;c.exs=_p(s.exs);c.ex=_p(s.ex);c.every=every;c.gz=g;c.damp=damp;c.dt=dt/sub;c.sub=sub;c.frames=frames;c.tgt=_p(T);c.tk=_p(TK);c.press=_p(pr);c.nf=len(s.F);c.f=_p(s.F);c.vmax=vmax;c.el2=_p(L2);c.mus=mus; X0=None if xf is None else _f(xf[0]); X1=None if xf is None else _f(xf[1]); c.xf0=_p(X0); c.xf1=_p(X1)
        r=_d.cloth(C.byref(c)); return r
def vnormals(V,F):
    F=tri(F); n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); N=np.stack([np.bincount(F.ravel(),np.repeat(n[:,k],3),len(V)) for k in range(3)],1); return N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-20)
