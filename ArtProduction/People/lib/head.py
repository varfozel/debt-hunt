# head, neck, eyes, hands or gloves: geometry from the MakeHuman body and procedural painting in canonical space
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, cv2
from scipy.interpolate import LinearNDInterpolator
from scipy.sparse import coo_matrix, diags
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
import geo, skel, paint, body
from geo import BVH, tri, vnormals, fbm
from paint import rgb, mix, ss
from meshpart import MP, dense, sampler, norm
REF={}
def ref():
    if not REF:
        z=dict(np.load((DH_WORK + '/people/data/ref_mh.npz'))); REF['C']=z['P'].astype(float); REF['J'],REF['E']=skel.heads(z); REF['z']=z
    return REF
def topo(b):
    """body triangles with texture corners and island numbers (0 body, 1/3 eye sockets, 2/4 feet, 5/6 hands, 7 face, 8 mouth)"""
    F=b.Fb; u=b.uvb; k=np.round(u.reshape(-1,2)*1e5).astype(np.int64); k=k[:,0]*200000+k[:,1]; _,i=np.unique(k,return_inverse=True); i=i.reshape(-1,4); e=np.concatenate([i[:,[0,1]],i[:,[1,2]],i[:,[2,3]]]); n=i.max()+1; _,l=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),shape=(n,n)),directed=False); li=l[i[:,0]]; return np.concatenate([F[:,[0,1,2]],F[:,[0,2,3]]]),np.concatenate([u[:,[0,1,2]],u[:,[0,2,3]]]),np.r_[li,li]
def compact(V,F,*A):
    u,i=np.unique(F,return_inverse=True); return (V[u],i.reshape(-1,3))+tuple(a[u] for a in A)
def metric(V,F,UV):
    a=np.linalg.norm(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]),axis=1).sum(); q=UV; t=np.abs((q[:,1,0]-q[:,0,0])*(q[:,2,1]-q[:,0,1])-(q[:,1,1]-q[:,0,1])*(q[:,2,0]-q[:,0,0])).sum(); return np.sqrt(a/t)
# ---------------------------------------------------------------- parts
def headpart(b,T=None,low=1.428):
    F,UV,I=T or topo(b); R=ref(); C=R['C']; c=C[F].mean(1); lid=[]
    f7=set(np.unique(F[I==7])); near={}
    for k in (1,3,8):
        r=np.array(sorted(f7&set(np.unique(F[I==k])))); d,_=cKDTree(C[r]).query(c); near[k]=(I==k)&(d<(.0042 if k!=8 else .007)); lid.append(r)
    m=(I==7)|((I==0)&(c[:,2]>low)&(np.abs(c[:,0])<.115)&(c[:,2]>low+.55*np.maximum(np.abs(c[:,0])-.06,0)))|near[1]|near[3]|near[8]; F,UV,I=F[m],UV[m],I[m]; U=UV.copy()
    for k in np.unique(I): U[I==k]*=metric(C,F[I==k],UV[I==k])
    V,F,CC,W=compact(b.P,F,C,b.W); p=MP('head',V,F,U,W,I=I,C=CC,dens={0:.62,1:.35,3:.35,7:1.35,8:.3}); p.lids=np.concatenate([C[lid[0]],C[lid[1]]]); p.lips=C[lid[2]]; shut(p); return p
def shut(p,r=.0045):
    """closes the lips: both rims of the slit move to their common middle line"""
    t,i=cKDTree(p.C).query(p.lips); V=p.V; L=V[i]; o=np.argsort(L[:,0]); x=L[:,0]; c=np.polyval(np.polyfit(x,L[:,2],4),x); up=L[:,2]>c; g=lambda m,k: np.interp(x,np.sort(x[m]),L[m][np.argsort(x[m])][:,k]); M=np.stack([x,.5*g(up,1)+.5*g(~up,1),.45*g(up,2)+.55*g(~up,2)],1); D=(M-L)*np.where(up,.93,1.0)[:,None]; d,j=cKDTree(L).query(V); w=np.exp(-(d/r)**2); p.V=V+D[j]*w[:,None]; p.N=vnormals(p.V,p.F)
def eyes(b,seg=18,rings=(0,10,20,27,33,46,64,86,104)):
    z=b.z; Vs=[];Fs=[];Us=[];Ws=[]; n=0
    for sd,g in (('Left','G_helper-l-eye'),('Right','G_helper-r-eye')):
        p=b.P[z[g]]; A=np.c_[2*p,np.ones(len(p))]; s=np.linalg.lstsq(A,(p**2).sum(1),rcond=None)[0]; c=s[:3]; r=np.sqrt(s[3]+c@c); c=c+np.array([0,.0002,0]); V=[];U=[]
        for a in rings:
            t=np.radians(a); k=max(0,1-(a/31.)**2); rr=r*.995+.0011*k**.8*(r/.0125)
            for j in range(seg if a else 1): q=2*np.pi*j/seg; V.append(c+rr*np.array([np.sin(t)*np.cos(q),-np.cos(t),np.sin(t)*np.sin(q)])); U.append([t*r*np.cos(q),t*r*np.sin(q)])
        V,U=np.array(V),np.array(U); F=[[0,1+(j+1)%seg,1+j] for j in range(seg)]
        for i in range(len(rings)-2):
            for j in range(seg): a,bb=1+i*seg+j,1+i*seg+(j+1)%seg; F+= [[a,bb,bb+seg],[a,bb+seg,a+seg]]
        F=np.array(F); nn=vnormals(V,F); F=F if (nn*(V-c)).sum()>0 else F[:,[0,2,1]]; w=np.zeros((len(V),b.W.shape[1])); w[:,skel.IX[sd+'Eye']]=1; Vs.append(V); Fs.append(F+n); Us.append(U[F]); Ws.append(w); n+=len(V)
    p=MP('eyes',np.concatenate(Vs),np.concatenate(Fs),np.concatenate(Us),np.concatenate(Ws),dens=2.6); p.bake=np.arange(len(p.F))<len(Fs[0]); return p
def lap(V,F):
    e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); n=len(V); A=coo_matrix((np.ones(2*len(e)),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),shape=(n,n)).tocsr(); A.data[:]=1; d=np.asarray(A.sum(1)).ravel(); return diags(1/np.maximum(d,1))@A
def hands(b,thick=.0,smooth=0,T=None,limit=None,dens=.62):
    """both hands share one island. thick: glove thickness, smooth: iterations that remove nails and knuckle lines, limit: finger coordinate where the glove ends (fingerless)"""
    F,UV,I=T or topo(b); R=ref(); m=(I==5)|(I==6); F,UV,I=F[m],UV[m].copy(),I[m]; V,F,C,W=compact(b.P,F,R['C'],b.W); left=C[F].mean(1)[:,0]>0; kl=I[left][0]; ul=UV[left].reshape(-1,2); ur=UV[~left].reshape(-1,2); s=ul[:,0].min()+ur[:,0].max(); UV[~left,:,0]=s-UV[~left][:,:,0]; ur=UV[~left].reshape(-1,2); UV[~left]+=[ul[:,0].mean()-ur[:,0].mean(),ul[:,1].min()-ur[:,1].min()]; UV*=metric(V,F[left],UV[left]); fc=fingers(C); p=MP('hands',V,F,UV,W,C=C,dens=dens); p.left=left; p.fc=fc; p.glove=np.zeros(len(V))
    if thick>0:
        on=np.ones(len(V)) if limit is None else 1-ss(limit-.10,limit+.02,np.where(fc[:,0]>=0,fc[:,1],-1)); S=lap(V,F); X=V.copy(); N=vnormals(V,F); bd=np.unique(border(F))
        for _ in range(smooth):
            for l in (.5,-.51): Y=X+l*(S@X-X); Y[bd]=X[bd]; X=Y
        N=vnormals(X,F); p.V=X*on[:,None]+V*(1-on[:,None])+N*(thick*on)[:,None]; p.N=vnormals(p.V,F); p.glove=on
    return p
def border(F):
    e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); n=int(F.max())+1; k=e[:,0].astype(np.int64)*n+e[:,1]; r=e[:,1].astype(np.int64)*n+e[:,0]; return e[~np.isin(k,r)]
def fingers(C):
    """per canonical point: finger number (-1 palm) and coordinate along it: 0 first knuckle, 1 middle joint, 2 last joint, 3 tip; and the side (-1 palm side .. 1 back)"""
    J,E=ref()['J'],ref()['E']; o=np.full((len(C),3),-1.); o[:,1]=0; best=np.full(len(C),1e9); L=C*np.array([1.,1,1]); L=np.c_[np.abs(L[:,0]),L[:,1:]]
    k=J['LeftMiddleProximal']-J['LeftHand']; w=J['LeftLittleProximal']-J['LeftIndexProximal']; up=body.unit(np.cross(k,w)); up=up if up[0]>0 else -up   # back of the hand looks outwards
    for i,f in enumerate(skel.FING):
        q=[J['Left'+f+g] for g in skel.SEG]+[E['Left'+f]]; q=[np.asarray(x) for x in q]; q.insert(0,q[0]-(q[1]-q[0])*.8)
        for j in range(4):
            a,d=q[j],q[j+1]-q[j]; l2=d@d; t=((L-a)@d)/l2; tc=np.clip(t,0,1.4 if j==3 else 1); r=L-a-tc[:,None]*d; e=np.linalg.norm(r,axis=1); m=(e<best)&(e<.016 if i else e<.019); best=np.where(m,e,best); o[m,0]=i if j else i; o[m,1]=(j-1+np.minimum(t,1.2))[m]; dn=d/np.sqrt(l2); u2=up-dn*(up@dn); u2/=np.linalg.norm(u2); o[m,2]=((r@u2)/np.maximum(e,1e-6))[m]
    o[:,0]=np.where((o[:,0]>=0)&(o[:,1]<-.35),-1,o[:,0]); return o
# ---------------------------------------------------------------- painting
class Face:
    """landmarks on the canonical head; everything is given in centimetres of the reference picture (x,z) and dropped on the surface"""
    def __init__(s):
        R=ref(); C=R['C']; z=R['z']; s.C=C; F=np.asarray(z['F']); b=np.zeros(len(C),bool); b[z['G_body']]=1; F=tri(F[b[np.maximum(F,0)].all(1)]); s.F=F; s.N=vnormals(C,F); m=(C[:,2]>1.42)&(s.N[:,1]<-.05)&b&(np.abs(C[:,0])<.085); k=C[:,1]<-.02; m&=k; s.y=LinearNDInterpolator(C[m][:,[0,2]],C[m][:,1]); s.bvh=BVH(C,F)
    def pts(s,p,step=.0008):
        """polyline of (x,z) centimetres -> dense canonical 3D points and arc parameter 0..1"""
        q=dense(np.asarray(p,float)/100*[1,1],step); y=s.y(q); k=np.isfinite(y); q,y=q[k],y[k]; P=np.stack([q[:,0],y,q[:,1]],1); t,w,d=s.bvh.near(P); P=np.einsum('nk,nkd->nd',w,s.C[s.F[t]]); u=np.linspace(0,1,len(P)); return P,u
def curve(c,f,p,depth,w,col=None,k=.5,both=True,taper=(.18,.25),shoulder=.35):
    """a wrinkle: groove with soft shoulders"""
    for sg in ((1,-1) if both else (1,)):
        P,u=f.pts([[x*sg,z] for x,z in p]); 
        if len(P)<3: continue
        d,i=c.dist(P,w*5); t=u[i]; e=ss(0,taper[0],t)*(1-ss(1-taper[1],1,t))*(d<w*5); n=1+.5*c.noise(90,2,.5,7); g=np.exp(-(d/w)**2)*e*n; c.h-=depth*g; c.h+=depth*shoulder*np.exp(-((d-w*2.1)/(w*1.1))**2)*e
        if col is not None: c.alb*=1-(1-np.asarray(col,np.float32))*(np.exp(-(d/(w*1.5))**2)*e*k)[...,None]
def blob(c,x,y,z,r,both=True,soft=1.):
    o=0
    for sg in ((1,-1) if both else (1,)): d=np.linalg.norm((c.C-np.array([x*sg,y,z],np.float32)/100)/(np.asarray(r,np.float32)/100),axis=-1); o=np.maximum(o,np.exp(-d**2*soft))
    return o
def strokes(c,P,width,colour,h=.00012,taper=.6,vary=.35,seed=0,op=1.,shade=.35):
    """P (n,k,3) hairs as canonical points; paints them on the skin"""
    n,k,_=P.shape
    if not n: return 0*c.u
    st=max(1,int(np.ceil(np.linalg.norm(P[:,1]-P[:,0],axis=1).mean()/.00035))); a=np.linspace(0,k-1,(k-1)*st+1); i=np.minimum(a.astype(int),k-2); f=(a-i)[None,:,None]; Q=P[:,i]*(1-f)+P[:,i+1]*f; m=Q.shape[1]; d,j=c.dist(Q.reshape(-1,3),width*2.5); hid=j//m; t=(j%m)/(m-1); w=width*(1-taper*t); g=np.clip(1.5-d/w,0,1)*(d<8); rg=np.random.default_rng(seed); v=1+vary*(rg.random(n)*2-1); q=rg.random(n); c.h+=h*g*np.clip(1-(d/w)**2*.5,0,1); col=np.asarray(colour,np.float32); C=(col[0]*(1-q[:,None])+col[1]*q[:,None] if col.ndim==2 else np.repeat(col[None],n,0))*v[:,None]; a=np.clip(g*op,0,1); c.alb=mix(c.alb*(1-shade*np.exp(-(d/(width*2))**2)*(d<8))[...,None],C[hid],a); c.rough=mix(c.rough,.55,a*.7); return a
def grow(f,S,dirs,L,n=6,curl=0.,drop=0.,seed=0):
    """hairs lying on the skin: roots S['C'], direction (n,3), length; follows the surface"""
    P=[S['C']]; d=norm(dirs); rg=np.random.default_rng(seed); st=np.asarray(L)[:,None]/(n-1); w=(rg.random((len(d),3))-.5)*curl
    for k in range(n-1):
        q=P[-1]+d*st; t,b,_=f.bvh.near(q); q2=np.einsum('nk,nkd->nd',b,f.C[f.F[t]]); N=norm(np.einsum('nk,nkd->nd',b,f.N[f.F[t]])); q=q2+N*.00012*k; d=norm(q-P[-1]+w*st*2+np.array([0,0,-drop])*st); d=norm(d-N*(d*N).sum(1,keepdims=True)*.8); P.append(q)
    return np.stack(P,1)
