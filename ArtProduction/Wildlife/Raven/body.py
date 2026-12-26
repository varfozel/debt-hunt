"""Raven: body with neck and head as one closed tube, bill, mouth, eyes, legs. All measures from a 64 cm Corvus corax."""
from base import *
DZ=-2.0                                 # the whole bird above the legs sits this much lower than first drawn
SH=1.5                                  # everything below is drawn with the toes' joint at f=.9; the pivot sits between toe tip and hind claw
# --- body tube: dorsal line (f,z), ventral line (f,z), half width, height of the widest place, squareness above and below ---
ST=np.array([
 # Df    Dz     Vf    Vz    hw   m    nu   nl
 [14.70,37.10, 14.15,33.85,1.24,.46, 2.0, 2.0],
 [13.75,37.62, 13.75,32.70,1.90,.47, 2.0, 2.0],
 [12.25,38.22, 13.40,31.45,2.42,.49, 2.05,2.0],
 [10.55,38.62, 13.30,30.10,2.82,.48, 2.1, 2.0],
 [8.70, 38.40, 13.25,28.65,3.12,.47, 2.1, 1.95],
 [6.90, 37.15, 13.10,27.15,3.45,.47, 2.1, 1.95],
 [5.35, 35.10, 12.75,25.65,4.12,.47, 2.1, 2.0],
 [3.80, 32.75, 12.25,23.80,5.00,.47, 2.05,2.0],
 [1.95, 30.55, 11.45,21.75,5.66,.46, 2.05,2.05],
 [-.40, 28.70, 10.25,19.45,5.88,.44, 2.0, 2.1],
 [-3.10,26.85, 8.30, 17.20,5.72,.43, 1.95,2.1],
 [-5.95,24.75, 5.55, 15.30,5.32,.43, 1.95,2.1],
 [-8.75,22.35, 2.10, 14.05,4.82,.44, 1.95,2.1],
 [-11.3,19.85, -1.9, 13.30,4.22,.46, 2.0, 2.1],
 [-13.5,17.70, -6.1, 12.85,3.62,.48, 2.05,2.1],
 [-15.7,15.62, -10.2,12.35,3.10,.52, 2.1, 2.1],
 [-18.6,13.42, -14.4,11.40,2.68,.56, 2.2, 2.2],
 [-22.8,10.32, -20.0,9.95,2.25,.60, 2.2, 2.2]])
ST[:,[0,2]]-=SH; ST[:,[1,3]]+=DZ
BUMPS=[ # centre x,f,z ; radii along (f,z,x) ; height, cm ; both sides
 ((2.35,12.15,36.42),(.70,.60,1.0),-.24),      # eye socket
 ((2.2,12.75,37.16),(1.25,.30,1.0),.26),      # brow, the stern look
 ((1.75,13.35,36.15),(.55,.50,1.0),-.09),     # lore
 ((2.7,10.4,35.4),(1.4,1.2,1.5),.13),         # ear coverts
 ((2.3,11.9,33.9),(1.2,.9,1.6),.10)]          # cheek below the gape
def _tab(nv=700,nu=720):
    D,V=ST[:,0:2],ST[:,2:4]; mid=(D+V)/2; s=np.r_[0,np.cumsum((np.linalg.norm(np.diff(D,axis=0),axis=1)+np.linalg.norm(np.diff(V,axis=0),axis=1)+2*np.linalg.norm(np.diff(mid,axis=0),axis=1))/4)]
    I=ak(s,ST); L=s[-1]; f=np.linspace(0,L,4000); C=I(f); side=(C[:,0:2]+C[:,2:4])/2
    ds=np.r_[0,(np.linalg.norm(np.diff(C[:,0:2],axis=0),axis=1)+np.linalg.norm(np.diff(C[:,2:4],axis=0),axis=1)+2*np.linalg.norm(np.diff(side,axis=0),axis=1))/4]
    dens=lerp(2.1,1.0,smooth(4.5,13,f)); v=np.cumsum(ds*dens); v/=v[-1]; t=np.interp(np.linspace(0,1,nv),v,f); C=I(t); T=np.zeros((nv,nu,3)); th=np.linspace(-np.pi/2,np.pi/2,400)
    for j in range(nv):
        Df,Dz,Vf,Vz,hw,m,nU,nL=C[j]; d=np.array([Df-Vf,Dz-Vz]); H=np.linalg.norm(d); d/=H; c=np.array([Vf,Vz])+d*H*m; n=np.where(th>0,nU,nL); x=hw*np.cos(th).clip(0)**(2/n); y=np.sign(np.sin(th))*np.abs(np.sin(th))**(2/n)*np.where(th>0,H*(1-m),H*m)
        a=np.r_[0,np.cumsum(np.hypot(np.diff(x),np.diff(y)))]; q=np.linspace(0,a[-1],nu//2+1); x,y=np.interp(q,a,x),np.interp(q,a,y); L_=np.stack([x,c[0]+d[0]*y,c[1]+d[1]*y],1); R_=L_[1:-1][::-1]*[-1,1,1]; T[j]=np.concatenate([L_,R_])
    N=unit(np.cross(np.roll(T,-1,1)-np.roll(T,1,1),np.gradient(T,axis=0)))      # outward
    disp=np.zeros((nv,nu))
    for c,r,h in BUMPS:
        for sg in (1,-1):
            q=((T[...,1]-(c[1]-SH))/r[0])**2+((T[...,2]-c[2]-DZ)/r[1])**2+((T[...,0]-sg*c[0])/r[2])**2; disp+=h*np.exp(-q)
    return T+N*disp[...,None],t,s
TAB,TT,SS=_tab(); BODY=Surface(TAB)
def v_at_station(k): return float(np.interp(np.interp(k,np.arange(len(SS)),SS),TT,np.linspace(0,1,len(TT))))
def uv_near(p,side=1):
    """(u,v) of the body point nearest to p"""
    H=TAB.shape[1]//2+1; S=TAB[:,:H] if side>0 else np.concatenate([TAB[:,H-1:],TAB[:,:1]],1); k=np.argmin(((S-p)**2).sum(-1)); j,i=np.unravel_index(k,S.shape[:2]); u=(i if side>0 else H-1+i)/TAB.shape[1]; return u%1,j/(TAB.shape[0]-1)
# --- bill, in its own frame: a along the cutting edge, h above it -------------------------------------------------
B0=np.array([14.0-SH,35.3+DZ]); BA=np.array([.9877,-.1564]); BH=np.array([.1564,.9877])
def bill(a,h): return np.stack([B0[0]+BA[0]*a+BH[0]*h,B0[1]+BA[1]*a+BH[1]*h],-1)
CUL=ak([-2.2,-1.5,0,1.5,3.0,4.4,5.6,6.5,6.95,7.27],[1.15,1.40,1.64,1.75,1.72,1.49,1.08,.56,.18,-.34])
TOM=ak([-2.2,-1.5,0,1.5,3.0,4.4,5.6,6.35,6.85,7.27],[-.40,-.33,-.17,-.02,.05,.01,-.11,-.31,-.56,-.76])
UW=ak([-2.2,-1.5,0,1.5,3.0,4.4,5.6,6.5,6.95,7.27],[1.27,1.24,1.15,1.03,.88,.70,.53,.37,.29,.17])
GON=ak([-2.2,-1.5,0,1.5,3.0,4.1,5.2,6.1,6.6],[-1.02,-1.10,-1.19,-1.22,-1.17,-1.05,-.83,-.60,-.48])
LW=ak([-2.2,-1.5,0,1.5,3.0,4.1,5.2,6.1,6.6],[1.20,1.17,1.07,.94,.77,.60,.40,.20,.04])
def mandible(a,q,upper):
    """a along, q -1..1 from the left cutting edge over the ridge to the right one -> x,f,z"""
    a,q=np.broadcast_arrays(np.asarray(a,float),np.asarray(q,float)); s=1-np.abs(q); s=np.sin(s*np.pi/2)
    if upper: x=UW(a)*(.55*np.sqrt(np.clip(1-s*s,0,1))+.45*(1-s**2.3)); h=TOM(a)+(CUL(a)-TOM(a))*s
    else: x=LW(a)*(.7*np.sqrt(np.clip(1-s*s,0,1))+.3*(1-s**2)); top=TOM(np.minimum(a,5.9))+.035-.17*smooth(5.2,6.6,a); h=top+(GON(a)-top)*s
    p=bill(a,h); return np.stack([-np.sign(q)*x,p[...,0],p[...,1]],-1)
