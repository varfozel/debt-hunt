# rucksacks, satchel, bedroll and straps: stuffed cloth bags draped over an implicit filling, straps relaxed on the clothes
import numpy as np
from scipy.interpolate import PchipInterpolator as Pc
from geo import SDF, fbm, smin
from panels import Grid, Garment
from boots import grid3
from paint import ss
from body import unit
import wear
def sg(a,p): return np.sign(a)*np.abs(a)**p
class Frame:
    """box axes: x to the wearer's left, y away from the back, z up; tilt leans the bag along the back"""
    def __init__(s,o,back=(0,1,0),up=(0,0,1)): s.o=np.asarray(o,float); s.z=unit(up); y=np.asarray(back,float); y=y-s.z*(y@s.z); s.y=unit(y); s.x=np.cross(s.y,s.z)
    def __call__(s,p): p=np.asarray(p,float); return s.o+p[...,0:1]*s.x+p[...,1:2]*s.y+p[...,2:3]*s.z
def backplane(S,z0,z1,w,yc=0.,off=.0):
    """plane that touches the back between two heights: returns the lower contact point and the up direction"""
    def hit(z): x=np.linspace(-w*.4,w*.4,7); O=np.c_[x,np.full(7,yc),np.full(7,z)]; r=S.march(O,np.tile([0,1.,0],(7,1)),off,.45); return yc+np.nanmax(r)
    zs=np.linspace(z0,z1,9); ys=np.array([hit(z) for z in zs]); a,b=np.polyfit(zs,ys,1); r=(ys-(a*zs+b)).max(); return np.array([0,a*z0+b+r,z0]),unit([0,a,1.])
def sack(name,f,w,d,h,prof,n=3.6,cu=12,bulge=.012,seed=1,cv=None,grow=1.0,front=1.,**k):
    """closed bag: prof = [(t, scale of the section, height 0..1, depth scale)], section is a rounded box; y=0 is the side at the back"""
    P=np.array(prof,float); T=P[:,0]; fs,fz,fd=Pc(T,P[:,1]),Pc(T,P[:,2]),Pc(T,P[:,3]); cv=int(T[-1]) if cv is None else cv
    def pos(s,t):
        a=np.asarray(s,float)/cu*2*np.pi-np.pi/2; A,V=np.meshgrid(a,np.asarray(t,float),indexing='ij'); r=fs(V); x=w/2*sg(np.cos(A),2/n)*r; dd=d*fd(V); y=dd/2+dd/2*sg(np.sin(A),2/n)*np.minimum(1,r*1.02); z=h*fz(V); q=np.stack([x,y,z],-1); nn=np.stack([np.cos(A),np.sin(A),0*A],-1); b=fbm((q+seed*3.7).reshape(-1,3).astype(np.float32),7,2,.5,seed).reshape(A.shape); q=q+nn*((bulge*b+bulge*.8*np.sin(np.clip(fz(V),0,1)*np.pi))*np.clip(np.sin(A)+.35,0,1)*r)[...,None]; return f(q)
    return grid3(name,cu,cv,pos,shape3=1,grow=grow,**k)
def closed(G,g,bottom=True,top=True):
    G.weld(g,'L',g,'R'); n=g.cu
    for e,on in (('B',bottom),('T',top)):
        if on: G.weld(g,e,g,e,(0,n//2),(n//2,n)); G.weld(g,e,g,e,(0,n//2),(n//2,n),rev=True)
def field(G,like=None,h=.004,level=4,shrink=0.):
    """distance field of the starting shape of a closed garment"""
    m=G.mesh(level); X=G.first(m); V,F=wear.cap(m,X); S=SDF.mesh(V,F,h,pad=.05) if like is None else like.like(V,F); S.a=S.a+np.float32(shrink); return S,m,X
def stuff(G,b,fab,shrink=.006,ease=1.,frames=(50,),levels=(3,4),gz=-6.,mu=.5,S=None,pin=None,thick=.002,noise=.003,seed=1):
    """drape a bag over its own slightly smaller filling: slack gathers in folds"""
    if S is None: S,_,_=field(G,shrink=shrink)
    m,X=wear.drape(G,[S],levels=levels,frames=(60,40)[:len(levels)],sub=(30,30)[:len(levels)],damp=(3,3),thick=thick,dself=(.009,.0052)[:len(levels)],fab=fab,gz=(gz,gz)[:len(levels)],mu=mu,noise=noise,seed=seed,pin=pin); return m,X,S
def tape(S,P,off=.004,it=400,fix=(0,-1),n=65,pull=.5):
    """shortest way over a surface between fixed points: P rough path"""
    P=np.asarray(P,float); d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; a=np.linspace(0,d[-1],n); Q=np.stack([np.interp(a,d,P[:,k]) for k in range(3)],1); A=Q.copy()
    for k in range(it):
        M=.5*(Q[:-2]+Q[2:]); Q[1:-1]+=(M-Q[1:-1])*pull*1.6 if False else (M-Q[1:-1])*.9; Q[1:-1]=S.push(Q[1:-1],off,1)
        if k%20==19: d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))]; Q=np.stack([np.interp(np.linspace(0,d[-1],n),d,Q[:,i]) for i in range(3)],1)
    return S.push(Q,off,6)
def ribbon(name,S,Q,w=.045,th=.005,cu=8,off=.002,wf=None,nrm=None,flip=False,twist=None):
    """flat strap along Q: across = edge, top face, edge (3 cells)"""
    d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))]; L=d[-1]; u=d/L; from scipy.ndimage import gaussian_filter1d as gf; Q=np.stack([gf(Q[:,k],1.2,mode='nearest') for k in range(3)],1)
    T=np.gradient(Q,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); N=S.grad(Q,.008) if nrm is None else np.broadcast_to(nrm,Q.shape).copy(); N=np.stack([gf(N[:,k],3,mode='nearest') for k in range(3)],1); N-=T*(N*T).sum(1,keepdims=True); N/=np.linalg.norm(N,axis=1,keepdims=True); B=np.cross(T,N)
    I=lambda A,x: np.stack([np.interp(x,u,A[:,k]) for k in range(3)],1)
    def pos(s,t):
        x=np.asarray(s,float)/cu; q,n,bb=I(Q,x),unit2(I(N,x)),unit2(I(B,x)); ww=w*(np.ones(len(x)) if wf is None else wf(x)); O=np.zeros((len(x),len(t),3))
        for j,v in enumerate(np.asarray(t,float)):
            a=np.interp(v,[0,1,2,3],[-.5,-.47,.47,.5]); hgt=np.interp(v,[0,.8,1,2,2.2,3],[0,.9,1,1,.9,0]); O[:,j]=q+bb*(ww*a)[:,None]+n*(off-.002+(th+.002)*hgt)
        return O
    return grid3(name,cu,3,pos,flip=not flip)
def unit2(v): return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
def roll(name,f,r=.065,L=.42,cu=12,cv=7,seed=3,sag=.008):
    """rolled blanket along x: side with soft dents under the straps, spiral ends are painted"""
    tt=np.array([0,1,1.35,2,3.5,5,5.65,6,7.]); xx=np.array([-.5,-.5,-.493,-.42,0,.42,.493,.5,.5])*L; rr=np.array([0,.90,.985,1,1,1,.985,.90,0])
    def pos(s,t):
        a=np.asarray(s,float)/cu*2*np.pi; A,V=np.meshgrid(a,np.asarray(t,float),indexing='ij'); x=np.interp(V,tt,xx); q=np.interp(V,tt,rr); st=np.exp(-((np.abs(x)-.125)/.020)**2); n=fbm(np.stack([np.cos(A)*.6+seed,np.sin(A)*.6,x*9],-1).reshape(-1,3).astype(np.float32),1.6,3,.5,seed).reshape(A.shape); R=r*q*(1-.13*st+.05*n); return f(np.stack([x,R*np.cos(A)*1.02,R*np.sin(A)*.96-sag*np.cos(x/L*np.pi)*0-.0*x],-1))
    return grid3(name,cu,cv,pos)
