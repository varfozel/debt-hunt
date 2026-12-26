# hats and hoods: grids shaped around the head of the person
import numpy as np
from panels import Grid, Garment
from boots import grid3
from geo import fbm
from paint import ss
import head
def unit(v): v=np.asarray(v,float); return v/np.linalg.norm(v,axis=-1,keepdims=True)
class HeadFrame:
    """landmarks: canonical point (cm) -> place on this person"""
    def __init__(s,b,sdf):
        from scipy.spatial import cKDTree
        s.b=b; s.sdf=sdf; R=head.ref(); g=np.nonzero(b.isbody)[0]; C=R['C'][g]; s.k=cKDTree(C); s.g=g; s.C=C
    def __call__(s,x,y,z): d,i=s.k.query(np.array([x,y,z])/100,k=4); w=1/(d+1e-4); return (s.b.P[s.g[i]]*w[:,None]).sum(0)/w.sum()
    def plane(s,front,back,side=None):
        """rim plane through a front and a back landmark: origin, up axis, forward and left"""
        f,k=s(*front),s(*back); f[0]=k[0]=0; o=(f+k)/2; fw=unit(f-k); lf=np.array([1.,0,0]); up=unit(np.cross(fw,lf)); up=up if up[2]>0 else -up; return o,up,fw,lf
def smooth_table(r,itu=2,itv=2):
    """r (nu periodic, nv)"""
    for _ in range(itu): r=(np.roll(r,1,0)+2*r+np.roll(r,-1,0))/4
    for _ in range(itv): p=np.pad(r,((0,0),(1,1)),mode='edge'); r=(p[:,:-2]+2*p[:,1:-1]+p[:,2:])/4
    return r
def shell(H,o,up,fw,lf,off,cu,cv,nu=97,nv=49,su=6,sv=4,ears=True,tmax=90.,t0=0.,warp=None):
    """pos(s,t): s around from the back (0) over the left side to the front and back again, t from the rim to the crown. off(phi,theta) -> distance from the head"""
    ph=np.linspace(0,2*np.pi,nu)[:-1]; th=np.radians(np.linspace(t0,tmax,nv)); rad=-np.cos(ph)[:,None]*fw+np.sin(ph)[:,None]*lf; D=(rad[:,None]*np.cos(th)[None,:,None]+up*np.sin(th)[None,:,None]).reshape(-1,3); r=H.sdf.march(np.tile(o,(len(D),1)),D,0.,.3,.003).reshape(len(ph),nv); r=np.where(np.isfinite(r),r,np.nanmedian(r)); r=smooth_table(r,su,sv)+off(ph[:,None],th[None,:]); r[:,-1]=r[:,-1].mean(); r=np.concatenate([r,r[:1]],0)
    from scipy.interpolate import RegularGridInterpolator as G
    I=G((np.linspace(0,2*np.pi,nu),np.linspace(0,1,nv)),r,method='linear')
    def pos(s,t):
        a=np.asarray(s,float)/cu*2*np.pi; v=np.asarray(t,float)/cv; A,V=np.meshgrid(a,v,indexing='ij'); R=I(np.stack([A,np.clip(V,0,1)],-1).reshape(-1,2)).reshape(A.shape); T=np.radians(t0+(tmax-t0)*V); rd=-np.cos(A)[...,None]*fw+np.sin(A)[...,None]*lf; P=o+(rd*np.cos(T)[...,None]+up*np.sin(T)[...,None])*R[...,None]; return P if warp is None else warp(P,A,V)
    return pos
def closetop(G,g):
    """the crown shrinks to one point"""
    n=g.cu; G.weld(g,'T',g,'T',(0,n//2),(n//2,n)); G.weld(g,'T',g,'T',(0,n//2),(n//2,n),rev=True)
def beanie(b,sdf,front=163.4,back=156.0,gap=.010,crown=.022,lean=.012,cuff=.062,fold=.0055,seed=1,cu=12,lump=.004,pom=0.):
    H=HeadFrame(b,sdf); o,up,fw,lf=H.plane((0,-14.8,front),(0,3.5,back)); G=Garment('hat')
    def warp(P,A,V):
        n=np.stack([fbm((P+k*3.1).reshape(-1,3).astype(np.float32),13,3,.5,seed+k).reshape(A.shape) for k in range(3)],-1); w=ss(.35,.9,V)[...,None]; d=np.abs(np.sin(A*3+1.1*n[...,0])); return P+n*lump*w*2.2-fw*lean*w-up*(d**3*.004)[...,None]*w
    pos=shell(H,o,up,fw,lf,lambda p,t: gap+crown*np.sin(t)**3,cu,5,warp=warp); g=G.add(grid3('HS',cu,5,pos,flip=True)); G.weld(g,'L',g,'R'); closetop(G,g)
    # turned up band
    ang=lambda s: np.asarray(s,float)/cu*2*np.pi
    def band(s,t):
        t=np.asarray(t,float); base=pos(np.asarray(s,float),np.array([0.,.02])); x0=base[:,0]; L=pos(np.asarray(s,float),np.linspace(0,2.2,45)); l=np.concatenate([np.zeros((len(L),1)),np.cumsum(np.linalg.norm(np.diff(L,axis=1),axis=-1),1)],1); O=np.zeros((len(s),len(t),3)); c=o
        for j,q in enumerate(t/2.): 
            h=cuff*q; p=np.stack([[np.interp(h,l[i],L[i,:,k]) for k in range(3)] for i in range(len(s))]); n=unit(p-c-up*((p-c)@up)[:,None]); O[:,j]=p+n*fold*(ss(0,.16,q)*(1.0+.55*q))
        return O
    k=G.add(grid3('HC',cu,2,band,flip=True)); G.weld(k,'L',k,'R'); G.weld(k,'B',g,'B'); G.meta=dict(o=o,up=up,fw=fw)
    if pom:   # woollen bobble
        import bags; q=pos(np.array([0.]),np.array([5.]))[0,0]+up*pom*.70
        def ball(s,t):
            th=np.asarray(t,float)/4*np.pi; an=np.asarray(s,float)/8*2*np.pi; D=(np.sin(th)[None,:,None]*(np.cos(an)[:,None,None]*fw+np.sin(an)[:,None,None]*lf))-np.cos(th)[None,:,None]*up; n=fbm((D*1.).reshape(-1,3).astype(np.float32),2.2,3,.55,seed+20).reshape(D.shape[:2]); return q+D*(pom*(1+.13*n))[...,None]*np.array([1.,1.,.94])
        h=G.add(grid3('HP',8,4,ball,shape3=1)); bags.closed(G,h)
    return G
def brimhat(b,sdf,front=164.6,back=157.6,gap=.010,crown=.030,brim=.085,droop=.35,seed=2,cu=12,dent=.012):
    """bush hat: soft crown, wide brim that hangs a little"""
    H=HeadFrame(b,sdf); o,up,fw,lf=H.plane((0,-14.6,front),(0,4.0,back)); G=Garment('hat')
    def off(p,t): return gap+crown*np.sin(t)**2*1.0+.030*np.sin(2*t)**2
    def warp(P,A,V): n=np.stack([fbm((P+k*2.3).reshape(-1,3).astype(np.float32),11,3,.5,seed+k).reshape(A.shape) for k in range(3)],-1); w=ss(.25,.8,V)[...,None]; q=ss(.8,1,V)*dent; return P+n*.007*w-up*q[...,None]
    pos=shell(H,o,up,fw,lf,off,cu,5,warp=warp); g=G.add(grid3('HS',cu,5,pos,flip=True)); G.weld(g,'L',g,'R'); closetop(G,g)
    def br(s,t):
        a=np.asarray(s,float)/cu*2*np.pi; base=pos(np.asarray(s,float),np.array([0.]))[:,0]; r=-np.cos(a)[:,None]*fw+np.sin(a)[:,None]*lf; O=np.zeros((len(s),len(t),3)); n=fbm(np.stack([np.cos(a)*1.4,np.sin(a)*1.4,0*a+seed],-1).astype(np.float32),1.,3,.5,seed); sd=np.abs(np.sin(a))
        for j,x in enumerate(np.asarray(t,float)/3): w=brim*(1+.06*n); O[:,j]=base+r*(w*x)[:,None]-up*(w*x*(droop*(.55+.6*(1-sd))+.0)*x**.6)[:,None]+up*((.020*sd+.016*n)*x*x)[:,None]
        return O
    k=G.add(grid3('HB',cu,3,br)); G.weld(k,'L',k,'R'); G.weld(k,'B',g,'B'); G.meta=dict(o=o,up=up,fw=fw); return G
def flatcap(b,sdf,front=163.2,back=157.0,seed=3,cu=12,over=.038,height=.020):
    H=HeadFrame(b,sdf); o,up,fw,lf=H.plane((0,-14.9,front),(0,3.6,back)); G=Garment('hat')
    # crown: rises a little over the skull and is pulled forward over the visor
    def off(p,t): f=np.clip(-np.cos(p),0,1); return .007+(.012+.020*f)*np.sin(2*t)**1.0*1.0+(height*.55)*np.sin(t)**2
    def warp(P,A,V): f=np.clip(-np.cos(A),-1,1); w=np.sin(np.clip(V,0,1)*np.pi)**.8; n=np.stack([fbm((P+k*2.9).reshape(-1,3).astype(np.float32),12,3,.5,seed+k).reshape(A.shape) for k in range(3)],-1); return P+fw*(over*np.clip(f,0,1)**1.3*w*(1-V)**.35)[...,None]-up*(.012*np.clip(f,0,1)*w)[...,None]+n*(.006*ss(.12,.5,V))[...,None]
    pos=shell(H,o,up,fw,lf,off,cu,5,warp=warp); g=G.add(grid3('HS',cu,5,pos,flip=True)); G.weld(g,'L',g,'R'); closetop(G,g)
    # visor: a stiff crescent under the front
    def vis(s,t):
        a=np.pi+(np.asarray(s,float)/6-.5)*np.radians(142); base=pos(a/(2*np.pi)*cu,np.array([.0]))[:,0]; r=-np.cos(a)[:,None]*fw+np.sin(a)[:,None]*lf; e=np.cos((np.asarray(s,float)/6-.5)*np.pi)**.62; O=np.zeros((len(s),len(t),3)); tt=np.asarray(t,float)/2
        for j,x in enumerate(tt): O[:,j]=base-r*.004+up*.003+fw*(.058*e*x)[:,None]+r*(.006*e*x)[:,None]-up*((.026*x+.010*x*x)*e+.010*x*np.abs(np.sin((np.asarray(s,float)/6-.5)*np.pi))**2)[:,None]
        return O
    G.add(grid3('HV',6,2,vis)); G.meta=dict(o=o,up=up,fw=fw); return G
def hood(G,b,sdf,nf=3,off=.022,name='HD',front=(167.6,-17.2),lift=0.,grow=1.0,seed=5):
    """hood sewn to the neckline of a garment: s from the wearer's right over the head to the left, t from the face opening to the nape"""
    from wear import neckedge
    from scipy.interpolate import CubicSpline
    H=HeadFrame(b,sdf); ls,p3=neckedge(G,nf); n=4*nf; cu,cv=2*nf,nf; T=np.linspace(0,1,9)
    ap=[H(0,front[1],front[0])+[0,-.010,.012],H(0,-6,170.6)+[0,0,.024],H(0,3.2,165.5)+[0,.026,.014],None]; ap[3]=p3(np.array([2.*nf]))[0]
    sd=[H(8.2,-9.2,157.0)+[.015,-.046,0],H(8.6,-4.5,160)+[.020,.002,0],H(7.4,.5,158)+[.014,.024,-.004],None]; sd[3]=p3(np.array([2.5*nf]))[0]
    for q in (ap,):
        for x in q: x[0]=0
    fa=CubicSpline([0,.36,.70,1],np.array(ap)); fs=CubicSpline([0,.36,.70,1],np.array(sd))
    def pos(s,t):
        s=np.asarray(s,float); t=np.asarray(t,float); O=np.zeros((len(s),len(t),3))
        for j,x in enumerate(t):
            u=x/cv; A=p3(np.array([x]))[0]; B=p3(np.array([n-x]))[0]; S=fs(u); K=fa(u)
            if u>.999: O[:,j]=p3(nf+s); continue
            pts=np.array([A,S*[-1,1,1],K,S,B]); d=np.linalg.norm(np.diff(pts,axis=0),axis=1)**.5; k=np.r_[0,np.cumsum(d)]; c=CubicSpline(k,pts); q=np.linspace(0,k[-1],400); C=c(q); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C,axis=0),axis=1))]; a=np.interp(s/cu*l[-1],l,q); O[:,j]=c(a)
        P=O.reshape(-1,3); w=np.repeat((np.minimum(np.minimum(s,cu-s)[:,None],cv-t[None])/.7).clip(0,1).reshape(-1),1); P2=sdf.push(P,off,8); O=(P+(P2-P)*w[:,None]).reshape(O.shape); return O
    g=G.add(grid3(name,cu,cv,pos,shape3=1,grow=grow)); q={x.name:x for x in G.g}; W=G.weld; W(g,'L',q['FR'],'T',(0,nf),(0,nf)); W(g,'T',q['BR'],'T',(0,nf),(0,nf),rev=True); W(g,'T',q['BL'],'T',(nf,2*nf),(0,nf)); W(g,'R',q['FL'],'T',(0,nf),(0,nf)); return g
def calm(q):
    """a ring of distances (angle, height) without the spikes where the ray runs on into the tip of a collar"""
    from scipy.ndimage import median_filter,gaussian_filter
    n=len(q); w=max(2,int(n*.11)); wrap=lambda x: np.concatenate([x[-2*w-1:-1],x,x[1:2*w+1]]); p=wrap(q); p=np.minimum(p,median_filter(p,size=(2*w+1,1),mode='nearest')*1.10+.003); p=gaussian_filter(p,(n/70,q.shape[1]/24),mode='nearest'); return p[2*w:2*w+n]
def scarf(b,S,name='SC',r=.030,wide=.105,turns=1,seed=4,cu=14,cv=3,drop=.02,gap=.012):
    """thick knitted loop around the neck: a wide band that has slipped into folds"""
    J=b.J; n=J['Neck']; hd=J['Head']; c=np.array([0,(n[1]+hd[1])/2-.004,0]); zb,zt=n[2]+.012,hd[2]-.008
    def pos(s,t):
        a=np.asarray(s,float)/cu*2*np.pi; v=np.asarray(t,float)/cv; A,V=np.meshgrid(a,v,indexing='ij'); fr=.5+.5*np.cos(A); z0=zb-.030*fr**1.5-drop*fr; z1=zt-.034*fr**1.3; Z=z0+(z1-z0)*V; D=np.stack([np.sin(A),-np.cos(A),0*A],-1); O=np.stack([0*A,0*A+c[1],Z],-1); q=S.march(O.reshape(-1,3),D.reshape(-1,3),0.,.35,.004).reshape(A.shape); q=np.where(np.isfinite(q),q,.09); q=calm(q); N=fbm(np.stack([np.cos(A)*1.2+seed,np.sin(A)*1.2,V*1.6],-1).reshape(-1,3).astype(np.float32),1.6,3,.5,seed).reshape(A.shape); bul=np.sin(np.clip(V,0,1)*np.pi)**.6; R=q*.55+q.mean(1,keepdims=True)*.45+gap+r*bul*(1+.35*N); R=R+.010*np.sin(V*3*np.pi+2.2*N+1.5*np.sin(A*2))*bul; return O+D*R[...,None]
    g=grid3(name,cu,cv,pos,flip=False); return g
