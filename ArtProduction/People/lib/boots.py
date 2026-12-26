# leather boots grown around the foot: implicit last -> rings from the toe over the instep up the shaft
import numpy as np
from geo import SDF, smin
from panels import Grid, Garment
from body import unit
from wear import ss
from scipy.ndimage import gaussian_filter
def smax(a,b,k): h=np.clip(.5-.5*(b-a)/k,0,1); return b*(1-h)+a*h+k*h*(1-h)
def sminf(a,b,k): h=np.clip(.5+.5*(b-a)/k,0,1); return b*(1-h)+a*h-k*h*(1-h)
def last(b,sdf,side='Left',top=.20,wall=.0065,shaft=.012,toe=.010,round_=.012,h=.003,bulk=0.):
    """implicit field of the closed boot upper (outside of the leather), local box around one foot"""
    J=b.J; A,T=J[side+'Foot'],J[side+'Toes']; E=b.E[side+'Toes']; lo=np.array([A[0]-.11,min(E[1],T[1])-.085,-.01]); hi=np.array([A[0]+.11,A[1]+.13,top+.09]); n=np.ceil((hi-lo)/h).astype(int)+1
    X,Y,Z=np.meshgrid(*[lo[k]+h*np.arange(n[k]) for k in range(3)],indexing='ij'); P=np.stack([X,Y,Z],-1).reshape(-1,3); d=sdf(P).reshape(X.shape); d=gaussian_filter(d,round_/h*.55)-wall
    fw=unit([E[0]-A[0],E[1]-A[1],0]); sd=np.array([-fw[1],fw[0],0]); q=P-[A[0],A[1],0]; f=(q@fw).reshape(X.shape); s_=(q@sd).reshape(X.shape); L=np.linalg.norm((E-A)[:2]); lift=b.lift
    # toe box: a rounded, slightly squarish volume over the toes
    c=L-.040; w=.047+bulk; r=np.sqrt(((f-c)/(.052+toe))**2+np.abs(s_/w)**2.4+((Z-lift-.013)/(.036))**2)-1; tb=r*.036; d=sminf(d,tb-.002,.02)
    # shaft: grows out of the ankle, wide enough for a sock and the trouser fold
    zz=np.clip((Z-A[2])/(top-A[2]),0,1); cx=f+.006+.004*zz; R1,R2=.050+shaft*(.35+.65*zz)+bulk,.040+shaft*(.35+.65*zz)+bulk; t=(np.sqrt((cx/R1)**2+(s_/R2)**2)-1)*.046; t=np.maximum(t,A[2]-.004-Z); d=sminf(d,t,.045)
    # heel counter
    hc=np.sqrt(((f+.030)/.043)**2+(s_/.036)**2+((Z-lift-.030)/.046)**2)-1; d=sminf(d,hc*.036,.012)
    d=smax(d,(lift-.004)-Z,.004)
    return SDF(np.transpose(d,(2,1,0)),lo,h),dict(A=A,T=T,E=E,fw=fw,sd=sd,L=L,top=top,lift=lift)
def upper(b,sdf,side='Left',top=.20,cu=6,cv=5,**k):
    """rings of the upper: s around (0 under the sole, then inside/outside), t from the toe to the shaft edge"""
    F,m=last(b,sdf,side,top,**k); A,fw,sd,L,lift=m['A'],m['fw'],m['sd'],m['L'],m['lift']; sg=1 if side=='Left' else -1
    import scipy.interpolate as si
    o=np.array([A[0],A[1],0.]); up=np.array([0,0,1.])
    # centre line and plane turn: plane normal goes from forward to up
    tip=float(F.march([o+fw*(L-.05)+[0,0,lift+.018]],[fw],0.,.2,.001)[0])+L-.05
    t0=np.array([0,.045,.14,.29,.46,.60,.72,.84,1.]); cf=np.array([tip-.0015,tip-.008,tip-.030,tip-.075,tip-.125,.055,.020,.006,.0]); cz=np.array([lift+.017,lift+.018,lift+.021,lift+.026,lift+.034,lift+.047,lift+.066,lift+.105,top]); an=np.radians([0,0,2,8,18,40,66,86,90.])
    pf,pz,pa=[si.PchipInterpolator(t0,v) for v in (cf,cz,an)]
    def pos(s,t):
        th=(s/cu)*2*np.pi; P=np.zeros((len(s),len(t),3))
        for j,x in enumerate(np.asarray(t)/cv):
            c=o+fw*pf(x)+up*pz(x); a=pa(x); n=fw*-np.cos(a)+up*np.sin(a); e2=unit(up*np.cos(a)+fw*np.sin(a)) # in-plane "top/front" direction
            D=-np.cos(th)[:,None]*e2+np.sin(th)[:,None]*sd*1.
            r=F.march(np.tile(c,(len(th),1)),D,0.,.2,.002); r=np.where(np.isnan(r),np.nanmedian(r),r)
            if x<=1e-9: r=r*.14
            P[:,j]=c+D*r[:,None]
        if top: P[...,2]=np.minimum(P[...,2],top+.0*P[...,2]) if False else P[...,2]
        return P
    m.update(F=F,pos=pos,pf=pf,pz=pz,o=o); return pos,m
def grid3(name,cu,cv,pos,flip=False,LM=5,**k):
    """grid whose rest shape is its 3D shape; the flat layout comes from arc lengths"""
    l=LM; a,b=np.arange(cu*2**l+1)/2**l,np.arange(cv*2**l+1)/2**l; P=pos(a,b); du=np.linalg.norm(np.diff(P,axis=0),axis=-1); dv=np.linalg.norm(np.diff(P,axis=1),axis=-1); w=np.concatenate([[0*du[0]],np.cumsum(du,0)]); W=w[-1]; h=np.concatenate([0*dv[:,:1],np.cumsum(dv,1)],1); hm=h.mean(0)
    U=np.stack([w-W/2,np.broadcast_to(.5*h+.5*hm,h.shape)],-1)
    def pick(A): return lambda s,t: A[np.round(np.asarray(s)*2**l).astype(int)][:,np.round(np.asarray(t)*2**l).astype(int)]
    g=Grid(name,cu,cv,pick(U),pick(P),smooth=0,flip=flip,**k); g.rest=pick(U); g.P=P; return g
def sole(b,m,name='SO',cu=8,thick=.028,out=.005,heel=.010,flip=False):
    """welt, outsole with a raised arch and a heel: rows from the inner welt edge down and under"""
    F=m['F']; o,fw,sd,L,lift=m['o'],m['fw'],m['sd'],m['L'],m['lift']; z=lift+.010
    def outline(th,zz,off):
        c=np.array([.42*L,.0]); c=o+fw*(.40*L)+np.array([0,0,zz]); D=np.cos(th)[:,None]*fw+np.sin(th)[:,None]*sd; r=F.march(np.tile(c,(len(th),1)),D,0,.24,.002); r=np.where(np.isnan(r),.05,r); return c+D*(r+off)[:,None]
    def ang(s): return s/cu*2*np.pi
    def pos(s,t):
        th=ang(np.asarray(s,float)); base=outline(th,z,0.); d=base-(o+fw*(.40*L)+[0,0,z]); u=d/np.linalg.norm(d,axis=1,keepdims=True); f=(base-o)@fw
        arch=ss(.0,.022,f-.012)*(1-ss(.055,.085,f)); hl=1-ss(.004,.012,f)   # behind the arch is the heel block
        zb=np.where(True,.0+arch*.011,0); rows=[(-.004,lift+.004),(out,lift+.0035),(out+.0015,lift-.004),(out-.001,lift*.45),(out-.0005,None),(-.012,None),(-9,None)]; lat=(base-o)@sd; cen=o+fw*np.clip(f,f.min()+.035,f.max()-.040)[:,None]+sd*(.004*0)
        prof=np.stack([np.stack([base[:,0]+u[:,0]*q,base[:,1]+u[:,1]*q,(np.full(len(th),zz) if zz is not None else zb)],1) if q>-1 else np.stack([cen[:,0],cen[:,1],zb],1) for q,zz in rows],1); t=np.asarray(t,float); i=np.clip(t.astype(int),0,len(rows)-2); w=(t-i)[None,:,None]; return prof[:,i]*(1-w)+prof[:,i+1]*w
    g=grid3(name,cu,6,pos,flip); g.outline=outline; return g

def flat3(X,F):
    """rest corners of every triangle laid flat from a 3D rest shape (for things that are not cut from flat cloth)"""
    a,b,c=X[F[:,0]],X[F[:,1]],X[F[:,2]]; e=b-a; l=np.linalg.norm(e,axis=1); u=e/np.maximum(l,1e-12)[:,None]; d=c-a; x=(d*u).sum(1); y=np.linalg.norm(d-u*x[:,None],axis=1); z=0*l; return np.stack([np.stack([z,z],1),np.stack([l,z],1),np.stack([x,y],1)],1)

def join(S,F,top):
    """union of a body field with a boot field (local box) below the shaft edge"""
    lo=np.maximum(np.ceil((F.org+.004-S.org)/S.h).astype(int),0); hi=np.floor((F.org+(np.array(F.a.shape[::-1])-2)*F.h-S.org)/S.h).astype(int); I=np.stack(np.meshgrid(*[np.arange(lo[k],hi[k]) for k in range(3)],indexing='ij'),-1).reshape(-1,3); P=S.org+I*S.h; v=np.maximum(F(P),P[:,2]-top); A=S.a.copy(); A[I[:,2],I[:,1],I[:,0]]=np.minimum(A[I[:,2],I[:,1],I[:,0]],v); return SDF(A,S.org,S.h)
