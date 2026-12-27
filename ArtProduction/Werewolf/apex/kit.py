import numpy as np, ctypes, math, os, time
D=os.path.dirname(os.path.abspath(__file__))+'/'; L=ctypes.CDLL(D+'sdf.dylib'); f32=np.float32
ND=np.dtype([('p',f32,3),('a',f32,3),('b',f32,3),('ra',f32),('ru',f32),('rd',f32)]); PD=np.dtype([('kind',np.int32),('op',np.int32),('grp',np.int32),('n',np.int32),('off',np.int32),('k',f32),('e',f32),('lo',f32,3),('hi',f32,3)]); GD=np.dtype([('op',np.int32),('first',np.int32),('count',np.int32),('k',f32)])
ptr=lambda a:a.ctypes.data_as(ctypes.c_void_p)
def vec(*a): return np.array(a,float)
def unit(v): v=np.asarray(v,float); return v/max(np.linalg.norm(v),1e-9)
def rot(ax,deg): a=math.radians(deg); c,s=math.cos(a),math.sin(a); return np.array({'x':[[1,0,0],[0,c,-s],[0,s,c]],'y':[[c,0,s],[0,1,0],[-s,0,c]],'z':[[c,-s,0],[s,c,0],[0,0,1]]}[ax])
def crom(p,sub):
    p=np.asarray(p,float); p=p[:,None] if p.ndim==1 else p; q=np.vstack([2*p[0]-p[1],p,2*p[-1]-p[-2]]); o=[]
    for i in range(1,len(q)-2):
        for t in np.linspace(0,1,sub,endpoint=False): a,b,c,d=q[i-1:i+3]; o.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    o.append(p[-1]); return np.array(o)
OP=dict(u=0,s=1,i=2)
class Sculpt:
    def __init__(s): s.N=[];s.P=[];s.G=[];s.T=[(np.eye(3),np.zeros(3),1.0)]; s.nn=0; s.warp=None; s.F=None
    def push(s,R,t,sc=1.0): R0,t0,s0=s.T[-1]; s.T.append((R0@R,R0@(np.asarray(t,float)*s0)+t0,s0*sc))
    def pop(s): s.T.pop()
    def w(s,p): R,t,sc=s.T[-1]; p=np.asarray(p,float); p=s.warp(p) if s.warp else p; return (p*sc)@R.T+t
    def group(s,k=.02,op='u'): s.G.append([OP[op],len(s.P),0,k*s.T[-1][2]])
    def _add(s,kind,op,k,e,rows):
        a=np.zeros(len(rows),ND)
        for i,r in enumerate(rows): a[i]=tuple(r)
        R=np.max([a['ra'],a['ru'],a['rd']],0)[:,None]; p=np.zeros((),PD); p['kind'],p['op'],p['grp'],p['n'],p['off'],p['k'],p['e']=kind,OP[op],len(s.G)-1,len(a),s.nn,k,e; p['lo']=(a['p']-R).min(0); p['hi']=(a['p']+R).max(0); s.N.append(a); s.nn+=len(a); s.P.append(p); s.G[-1][2]+=1
    def tube(s,pts,ra,rb=None,up=(0,0,1),k=.01,op='u',e=2.0,rd=None,sub=4,mir=True,jit=0,seed=0,raw=False):
        pts=np.asarray(pts,float); m=len(pts); rng=np.random.default_rng(seed+int(abs(pts).sum()*1e4)%99991); full=lambda r:np.full(m,r,float) if np.ndim(r)==0 else np.asarray(r,float); ra=full(ra); rb=ra if rb is None else full(rb); rd=rb if rd is None else full(rd); up=np.tile(np.asarray(up,float),(m,1)) if np.ndim(up)==1 else np.asarray(up,float); R,t0,sc=s.T[-1]
        for sg in ((1,-1) if mir else (1,)):
            q=pts+(rng.normal(0,jit,pts.shape) if jit else 0); q=q*[sg,1,1]; c=crom(q if raw else s.w(q),sub); u=crom((up*[sg,1,1])@R.T,sub); r=np.clip(crom(np.c_[ra,rb,rd],sub),1e-4,None)*sc; T=np.gradient(c,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True)+1e-12; b=u-(u*T).sum(1,keepdims=True)*T; b/=np.linalg.norm(b,axis=1,keepdims=True)+1e-12; a=np.cross(T,b); s._add(0,op,k*sc,e,[(c[i],a[i],b[i],*r[i]) for i in range(len(c))])
    def ell(s,c,r,R=None,k=.01,op='u',e=2.0,mir=True):
        R=np.eye(3) if R is None else np.asarray(R,float); R0,t0,sc=s.T[-1]; r=np.broadcast_to(np.asarray(r,float),3)
        for sg in ((1,-1) if mir and abs(c[0])>1e-6 else (1,)):
            M=np.diag([sg,1,1]); A=(M@R)@np.diag([1,1,1]); A=(R0@A); s._add(1,op,k*sc,e,[(s.w(np.asarray(c,float)*[sg,1,1]),A[:,0],A[:,2],r[0]*sc,r[2]*sc,r[1]*sc)])
    def fin(s):
        k=(len(s.P),s.nn,len(s.G))
        if getattr(s,'_k',None)!=k: s._k=k; s._f=(np.array(s.P,PD),np.concatenate(s.N),np.array([tuple(g) for g in s.G],GD))
        return s._f
    def points(s,q,band=.05):
        P,N,G=s.fin(); q=np.ascontiguousarray(q,f32); o=np.empty(len(q),f32); L.eval_points(ptr(P),len(P),ptr(N),ptr(G),len(G),ptr(q),len(q),ctypes.c_float(band),ptr(o)); return s._skin(o,q,len(q),0,0,band) if s.F else o
    def _skin(s,o,q,n,B,vox,band):          # lay the closed skin over the raw muscles
        import surf; A,lo,h,K,wm=s.F; dm=np.array(A.shape,np.int32); lo=np.asarray(lo,f32); K=np.ascontiguousarray(K,f32); c=ctypes.c_float; z=(ptr(A),ptr(dm),ptr(lo),c(h),ptr(K),len(K),c(wm))
        surf._L.blend_blocks(ptr(o),ptr(q),n,B,c(vox),c(band),*z) if B else surf._L.blend_points(ptr(o),ptr(q),n,c(band),*z); return o
    def grad(s,q,h=.0015): q=np.asarray(q,f32); e=np.eye(3,dtype=f32)*h; g=np.stack([s.points(q+e[i])-s.points(q-e[i]) for i in range(3)],1); return g/(np.linalg.norm(g,axis=1,keepdims=True)+1e-9)
    def snap(s,q,off=0,it=6):         # pull points onto the current surface, off = height above it
        q=np.asarray(q,f32).copy()
        for _ in range(it): q=q-s.grad(q)*(s.points(q)[:,None]-off)*.9
        return q
    def mesh(s,vox,lo=None,hi=None,B=16,skip=None):
        import openvdb as vdb
        t=time.time(); P,N,G=s.fin(); un=np.array([p['op']==0 and G[p['grp']]['op']==0 for p in P]); lo=np.asarray(lo if lo is not None else P['lo'][un].min(0)-.02,f32); hi=np.asarray(hi if hi is not None else P['hi'][un].max(0)+.02,f32); n=np.ceil((hi-lo)/vox/B).astype(int); band=3.5*vox; c=np.stack(np.meshgrid(*[np.arange(k) for k in n],indexing='ij'),-1).reshape(-1,3); R=B*vox*.866*1.25+band
        d=s.points((c*B+B/2)*vox+lo,R*1.2); act=c[np.abs(d)<R]; ins=c[d<=-R]; act=act if skip is None else act[~skip((act*B+B/2)*vox+lo)]; g=vdb.FloatGrid(band)
        for b in ins: a=tuple(int(v) for v in b*B); g.fill(a,tuple(v+B-1 for v in a),-band,False)
        for i in range(0,len(act),6000):
            a=act[i:i+6000]; org=np.ascontiguousarray(a*B*vox+lo,f32); out=np.empty((len(a),B,B,B),f32); L.eval_blocks(ptr(P),len(P),ptr(N),ptr(G),len(G),ptr(org),len(a),B,ctypes.c_float(vox),ctypes.c_float(band),ptr(out)); out=s._skin(out,org,len(a),B,vox,band) if s.F else out; o64=out.astype(np.float64)
            for b,x in zip(a,o64): g.copyFromArray(x,ijk=tuple(int(v)*B for v in b))
        v,tr,q=g.convertToPolygons(isovalue=0.0); print('mesh %.1f mm: %d prims, %d blocks, %d verts, %.1fs'%(vox*1000,len(P),len(act),len(v),time.time()-t)); return (v*vox+lo).astype(f32),np.concatenate([q[:,[0,1,2]],q[:,[0,2,3]],tr]).astype(np.int32),q.astype(np.int32)
