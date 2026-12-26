"""The hare as a distance field, standing, cm. Only x>=0 is described, the other side is its mirror. One closed surface: every part is melted into the
next one (smooth minimum), nothing is stuck in or laid on. European hare (Lepus europaeus): 55 cm from nose to rump, ears 12 cm, legs long and thin."""
from base import *
from scipy.spatial import cKDTree
# joints of the left side, also used by the skeleton ---------------------------------------------------------------------------------
HIP=np.array([3.0,-13.8,19.6]); KNEE=np.array([4.5,-7.2,12.9]); HOCK=np.array([4.0,-16.9,6.4]); BALL=np.array([4.1,-9.3,1.45]); HTOE=np.array([4.25,-5.5,.95])
SHO=np.array([3.3,11.6,17.4]); ELB=np.array([3.6,6.4,12.3]); WRI=np.array([3.0,8.9,3.7]); PAW=np.array([3.0,10.4,1.35]); FTOE=np.array([3.05,12.9,.8])
OCC=np.array([0,17.3,29.4]); NOSE=np.array([0,26.6,25.2]); HD=unit(NOSE-OCC); HU=np.array([0,-HD[2],HD[1]])       # skull axis and its upper side
def hp(s,h,x=0): p=OCC+HD*s+HU*h; return np.array([x,p[1],p[2]])                                                 # place on the head: cm from the occiput, above the axis, to the side
EYE=hp(4.9,.80,1.70); EYE_R=.98; EYE_D=unit(np.array([.93,.30,.20]))                                             # eyeball and where it looks
EAR=hp(1.3,1.9,1.15); EARL=12.2; EART=unit(np.array([.20,-.46,.87])); EARN=unit(np.array([.55,.80,.30])-EART*(np.array([.55,.80,.30])@EART)); EARS=np.cross(EARN,EART)   # ear: root, way up, where the opening looks, across
class Tube:
    """a limb along a curve: half width a (along `side`), above bu and below bl, all of them smooth functions of the length"""
    def __init__(s,P,a,bu,bl=None,side=(1,0,0),n=160):
        P=np.asarray(P,float); L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; t=np.linspace(0,L[-1],n); s.C=ak(L,P)(t) if len(P)>2 else lerp(P[0],P[1],(t/L[-1])[:,None]); s.T=unit(np.gradient(s.C,axis=0))
        f=lambda q:np.interp(t,L,np.full(len(L),float(q)) if np.isscalar(q) else q) if len(P)<3 else pc(L,np.full(len(L),float(q)) if np.isscalar(q) else q)(t)
        s.a,s.bu,s.bl=f(a),f(bu),f(bu if bl is None else bl); S=np.asarray(side,float); S=S-s.T*(s.T@S)[:,None]; s.S=unit(S); s.N=np.cross(s.S,s.T); s.N*=np.sign(s.N[:,2:].sum()+1e-9*s.N[:,1:2].sum()); s.k=cKDTree(s.C); s.ds=t[1]; m=max(s.a.max(),s.bu.max(),s.bl.max())+3.5; s.lo=s.C.min(0)-m; s.hi=s.C.max(0)+m; s.len=L[-1]
    def at(s,p):
        d=np.full(len(p),9.); q=np.where(((p>s.lo)&(p<s.hi)).all(1))[0]
        if not len(q): return d
        p=p[q]; i=s.k.query(p,workers=4)[1]; r=p-s.C[i]; t=np.clip((r*s.T[i]).sum(1),-.5*s.ds,.5*s.ds); r=r-s.T[i]*t[:,None]; w=t/s.ds; j=np.clip(i+np.sign(w).astype(int),0,len(s.C)-1); w=np.abs(w); m=lambda x:x[i]*(1-w)+x[j]*w
        u=(r*s.S[i]).sum(1); v=(r*s.N[i]).sum(1); e=(r*s.T[i]).sum(1); a=m(s.a); b=np.where(v>0,m(s.bu),m(s.bl)); rho=np.sqrt((u/a)**2+(v/b)**2+(e/np.minimum(a,b))**2); l=np.linalg.norm(r,axis=1); d[q]=l*(1-1/np.maximum(rho,1e-6)); return d
def ball(p,c,r,axis=None,k=1.):
    """sphere, or an ellipsoid whose radius along `axis` is k times as long"""
    v=p-np.asarray(c,float)
    if axis is None: return np.linalg.norm(v,axis=1)-r
    a=unit(np.asarray(axis,float)); h=v@a; q=np.sqrt(np.maximum((v**2).sum(1)-h*h,0)+(h/k)**2); return (q-r)*np.where(np.abs(h)>1e-6,1,1)
def egg(p,c,r,y=(0,1,0),z=(0,0,1)):
    """ellipsoid with half axes r=(across, along y, along z); y and z give its turn"""
    y=unit(np.asarray(y,float)); z=np.asarray(z,float); z=unit(z-y*(z@y)); R=np.stack([np.cross(y,z),y,z]); v=(p-np.asarray(c,float))@R.T; r=np.asarray(r,float); k0=np.linalg.norm(v/r,axis=1); k1=np.linalg.norm(v/r**2,axis=1); return k0*(k0-1)/np.maximum(k1,1e-6)
def smin(a,b,k): h=np.maximum(k-np.abs(a-b),0)/k; return np.minimum(a,b)-h*h*k*.25
def smax(a,b,k): return -smin(-a,-b,k)
# --- parts -----------------------------------------------------------------------------------------------------------------------------
Y=lambda *q:[(0,y,z) for y,z in q]
TORSO=Tube(Y((-19.4,20.6),(-17.6,20.9),(-14,21.1),(-9,21.4),(-3,21.0),(3,20.2),(8,19.8),(12.2,20.2),(15,21.6)),a=[2.3,3.7,4.6,4.35,4.5,4.9,4.7,3.9,3.1],bu=[2.2,3.8,5.2,5.6,5.6,5.5,5.3,4.9,4.0],bl=[2.4,3.6,4.8,4.9,5.4,6.2,6.3,4.9,3.7])
NECK=Tube(Y((9.5,20.6),(13.4,22.9),(16.2,25.8),(18.2,28.0)),a=[4.1,3.65,3.1,2.5],bu=[4.6,3.9,3.1,2.4],bl=[5.0,4.4,3.7,2.7])
HEAD=Tube([hp(s,h) for s,h in ((.6,0),(2.0,.05),(3.6,.05),(5.2,.02),(6.8,-.06),(8.1,-.16),(8.95,-.20),(9.45,-.20))],a=[1.9,2.25,2.42,2.24,1.90,1.68,1.42,.98],bu=[2.0,2.50,2.72,2.66,2.34,1.96,1.60,1.10],bl=[1.8,2.45,2.90,2.84,2.50,2.12,1.72,1.12])
FEM=unit(KNEE-HIP)                          # thigh bone: the muscles lie along it
def haunch(q):
    d=egg(q,[3.0,-13.3,19.0],(3.0,5.4,5.0),(0,.55,-.83)); d=smin(d,egg(q,lerp(HIP,KNEE,.52)+[.35,-.5,-.3],(2.55,5.6,4.2),FEM),1.6); return smin(d,egg(q,KNEE+[-.1,-.5,.5],(1.75,2.5,2.1),FEM),1.4)
def shoulder(q):
    d=egg(q,[2.7,9.2,18.2],(2.4,3.6,5.2),(0,.93,-.36)); d=smin(d,egg(q,lerp(SHO,ELB,.45)+[-.1,-.1,.2],(1.95,4.0,2.8),ELB-SHO),1.6); return smin(d,egg(q,ELB+[-.1,.1,.1],(1.45,1.9,1.7),ELB-SHO),1.0)
CALF=Tube([KNEE+[0,.2,.1],lerp(KNEE,HOCK,.35),lerp(KNEE,HOCK,.72),HOCK],a=[1.7,1.55,1.0,.82],bu=[2.0,1.85,1.15,.95],bl=[2.0,2.0,1.15,.95])
HFOOT=Tube([HOCK+[0,-.35,-.1],lerp(HOCK,BALL,.4),BALL,lerp(BALL,HTOE,.6),HTOE],a=[.85,1.0,1.28,1.32,.85],bu=[1.0,.95,.95,.88,.62],bl=[1.0,.95,.85,.72,.55])
FOREARM=Tube([ELB+[0,-.2,.2],lerp(ELB,WRI,.35),lerp(ELB,WRI,.8),WRI],a=[1.35,1.15,.82,.80],bu=[1.55,1.30,.86,.84],bl=[1.55,1.35,.86,.84])
FPAW=Tube([WRI,PAW,lerp(PAW,FTOE,.6),FTOE],a=[.80,.98,1.02,.68],bu=[.84,.84,.80,.55],bl=[.84,.82,.66,.50])
TAIL=Tube(Y((-17.6,22.7),(-19.6,22.9),(-21.8,23.3),(-24.0,24.1),(-25.3,24.8)),a=[1.1,1.45,1.90,1.75,1.05],bu=[1.0,1.2,1.5,1.4,.9],bl=[1.2,1.55,2.0,1.8,1.05])
EW=lambda t:np.interp(t,[0,.06,.18,.36,.55,.75,.88,.95,.985,1.0],[.95,1.12,1.45,1.78,1.80,1.50,1.03,.66,.36,.12]); EC=lambda t:np.interp(t,[0,.12,.35,.7,1],[1.55,1.25,.70,.45,.35])       # ear: half width and how deep it is cupped
def ear_uv(p):
    v=p-EAR; h=v@EART; t=h/EARL; bend=1.1*t*t; return t,v@EARS,v@EARN+bend                                     # it leans back a little towards the tip
def ear(p,thick=.27):
    t,u,v=ear_uv(p); q=np.clip(t,0,1); w=EW(q); c=EC(q)*w; x=np.clip(u/w,-1.4,1.4); m=c*(x*x-.35); sl=2*c*x/w; co=1/np.sqrt(1+sl*sl); th=thick*np.interp(q,[0,.15,.9,1],[1.5,1.1,.78,.40]); b=(v-m)*co; o=np.maximum(np.abs(u)-(w-th),0); e=np.maximum(np.maximum(t-1,-t),0)*EARL; return np.sqrt(b*b+o*o+e*e)-th
def body(p,ears=True):
    p=np.asarray(p,float); q=p.copy(); q[:,0]=np.abs(q[:,0]); d=smin(TORSO.at(q),NECK.at(q),2.6)
    h=HEAD.at(q); h=smin(h,egg(q,hp(3.5,-.95,1.12),(1.55,2.2,1.75),HD,HU),1.3)                                  # cheek
    h=smin(h,egg(q,hp(5.0,1.50,1.18),(.78,1.30,.72),HD,HU),1.0)                                                 # brow over the eye
    h=smin(h,egg(q,hp(8.35,-.62,.76),(1.02,1.22,1.05),HD,HU),.7)                                                # pad of the whiskers
    h=smin(h,egg(q,hp(7.7,-1.95,.0),(.90,1.20,.60),HD,HU),.8)                                                   # chin
    h=smin(h,egg(q,hp(9.42,.52,.0),(.62,.42,.40),HD,HU),.55)                                                    # nose
    d=smin(d,h,2.0); d=smin(d,smin(haunch(q),CALF.at(q),1.0),2.4); d=smin(d,HFOOT.at(q),.8); d=smin(d,smin(shoulder(q),FOREARM.at(q),.9),2.4); d=smin(d,FPAW.at(q),.5); d=smin(d,TAIL.at(q),1.5); return smin(d,ear(q),.55) if ears else d
def hide(p,ears=True):
    """body with the soft swelling of the skin round the eye; the ball itself is a part of its own, the lids are laid round it by the mesh"""
    p=np.asarray(p,float); d=body(p,ears); q=p.copy(); q[:,0]=np.abs(q[:,0]); n=np.where(np.linalg.norm(q-EYE,axis=1)<2.6)[0]
    if len(n): d[n]=smin(d[n],ball(q[n],EYE-EYE_D*.10,EYE_R+.06),.55)
    return d
def trunk(p): return hide(p,False)                                                                                    # without ears
def grad(f,p,e=.02):
    g=np.stack([f(p+np.eye(3)[k]*e)-f(p-np.eye(3)[k]*e) for k in range(3)],1); return g/(2*e)
def snap(f,p,n=6,most=.35):
    """onto the surface along the gradient"""
    p=np.asarray(p,float).copy()
    for _ in range(n): d=f(p); g=grad(f,p); p-=g*np.clip(d/np.maximum((g*g).sum(1),.05),-most,most)[:,None]
    return p
def nets(f,lo,hi,h):
    """naive surface nets: vertices and quads of the zero surface on a grid"""
    ax=[np.arange(a,b+h*.5,h) for a,b in zip(lo,hi)]; n=[len(a) for a in ax]; G=np.stack(np.meshgrid(*ax,indexing='ij'),-1).reshape(-1,3); D=np.empty(len(G))
    for i in range(0,len(G),400000): D[i:i+400000]=f(G[i:i+400000])
    D=D.reshape(n); I=D<0; S=np.zeros([k-1 for k in n]+[3]); C=np.zeros([k-1 for k in n]); cut=[slice(None,-1),slice(1,None)]
    for a in range(3):
        for b in (0,1):
            for c in (0,1):
                s0=[None]*3; o=[q for q in range(3) if q!=a]; s0[a]=cut[0]; s0[o[0]]=cut[b]; s0[o[1]]=cut[c]; s1=list(s0); s1[a]=cut[1]; d0,d1=D[tuple(s0)],D[tuple(s1)]; x=(d0<0)!=(d1<0); t=np.where(x,d0/np.where(d0==d1,1,d0-d1),0); C+=x; S[...,a]+=t*x; S[...,o[0]]+=b*x; S[...,o[1]]+=c*x
    act=C>0; idx=-np.ones(C.shape,int); idx[act]=np.arange(act.sum()); V=(np.argwhere(act)+S[act]/C[act][:,None])*h+np.array([a[0] for a in ax]); Q=[]
    for a in range(3):
        o=[(a+1)%3,(a+2)%3]; s0=[slice(None)]*3; s1=[slice(None)]*3; s0[a]=cut[0]; s1[a]=cut[1]; x=I[tuple(s0)]!=I[tuple(s1)]; x[tuple(slice(1,-1) if k in o else slice(None) for k in range(3))]&=True; e=np.argwhere(x); e=e[(e[:,o[0]]>0)&(e[:,o[1]]>0)&(e[:,o[0]]<n[o[0]]-1)&(e[:,o[1]]<n[o[1]]-1)]; w=I[tuple(s0)][tuple(e.T)]; q=[]
        for b,c in ((-1,-1),(0,-1),(0,0),(-1,0)): k=e.copy(); k[:,o[0]]+=b; k[:,o[1]]+=c; q.append(idx[tuple(k.T)])
        q=np.stack(q,1); q[~w]=q[~w][:,::-1]; Q.append(q)
    return V,np.concatenate(Q)

# --- charts: where the hide is cut for the texture. 0 body half with head, 1 inside of the ear, 2 its back, 3 fore leg, 4 hind leg; +5 on the right side ------
def _round(q,C):
    """angle round the limb that runs along the points C: 0 outside, +-180 on the inner side, where the cut is"""
    C=np.asarray(C); best=np.full(len(q),1e9); th=np.zeros(len(q))
    for a,b in zip(C[:-1],C[1:]):
        t=unit(b-a); s=np.clip((q-a)@t,0,np.linalg.norm(b-a)); r=q-a-s[:,None]*t; d=np.linalg.norm(r,axis=1); x=unit(np.array([1.,0,0])-t*t[0]); y=np.cross(t,x); y=y*(1 if abs(y[1])<.5 or y[1]>0 else -1); k=d<best; best[k]=d[k]; th[k]=np.degrees(np.arctan2(r[k]@y,r[k]@x))
    return th
def chart(P,N):
    """for points of the left half: chart and angle round the leg"""
    c=np.zeros(len(P),int); th=np.zeros(len(P)); t,u,v=ear_uv(P); e=(t>.045)&(P[:,2]>30)&(np.abs(ear(P))<.35); c[e]=np.where(N[e]@EARN>0,1,2)
    f=(P[:,2]<11.4)&(P[:,1]>1); h=(P[:,2]<11.6)&(P[:,1]<=1); c[f]=3; c[h]=4; th[f]=_round(P[f],[ELB,WRI,PAW,FTOE]); th[h]=_round(P[h],[KNEE,HOCK,BALL,HTOE]); return c,th

TETS=np.array([[0,1,3,7],[0,3,2,7],[0,2,6,7],[0,6,4,7],[0,4,5,7],[0,5,1,7]])                                        # corners of a cube as bits x y z
def tets(f,lo,hi,h):
    """marching tetrahedra: a surface without pinched edges; cells that begin at x=0 give a clean open edge in that plane"""
    ax=[np.arange(a,b+h*.5,h) for a,b in zip(lo,hi)]; n=np.array([len(a) for a in ax]); G=np.stack(np.meshgrid(*ax,indexing='ij'),-1).reshape(-1,3); D=np.empty(len(G))
    for i in range(0,len(G),400000): D[i:i+400000]=f(G[i:i+400000])
    D=np.where(np.abs(D)<1e-7,1e-7,D); st=np.array([n[1]*n[2],n[2],1]); I=(D<0).reshape(n); c=np.zeros(n-1,int)
    for b in range(8): c+=I[b&1:n[0]-1+(b&1),(b>>1)&1:n[1]-1+((b>>1)&1),(b>>2)&1:n[2]-1+((b>>2)&1)]
    o=np.argwhere((c>0)&(c<8))@st; cor=np.array([(b&1)*st[0]+((b>>1)&1)*st[1]+((b>>2)&1)*st[2] for b in range(8)]); T=(o[:,None]+cor[None,:])[:,TETS].reshape(-1,4); s=D[T]<0; k=s.sum(1); E=[]
    for m in (1,3):                                                                                                  # one corner on its own side
        q=T[k==m]; z=s[k==m]==(m==1); i=np.argmax(z,1); r=np.arange(len(q)); a=q[r,i]; w=np.array([[1,2,3],[0,3,2],[0,1,3],[0,2,1]])[i]; b=np.take_along_axis(q,w,1); e=np.stack([np.stack([a,b[:,j]],1) for j in range(3)],1); E.append(e)
    q=T[k==2]; z=s[k==2]; i=np.argsort(~z,1,kind='stable'); q=np.take_along_axis(q,i,1); a,b,c_,d=q.T; p=lambda x,y:np.stack([x,y],1); E+= [np.stack([p(a,c_),p(a,d),p(b,d)],1),np.stack([p(a,c_),p(b,d),p(b,c_)],1)]
    E=np.sort(np.concatenate(E),2); u,inv=np.unique(E.reshape(-1,2),axis=0,return_inverse=True); t=D[u[:,0]]/(D[u[:,0]]-D[u[:,1]]); V=G[u[:,0]]*(1-t)[:,None]+G[u[:,1]]*t[:,None]; F=inv.reshape(-1,3); g=grad(f,V[F].mean(1)); w=(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])*g).sum(1)<0; F[w]=F[w][:,::-1]; return V,F
