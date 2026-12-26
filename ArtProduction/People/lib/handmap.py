# smooth coordinates on a hand for everything that is painted on it: knitted rows, seams, creases, veins, lines of the palm
import numpy as np, head, skel
from geo import vnormals
from scipy.spatial import cKDTree
from scipy.interpolate import PchipInterpolator
unit=lambda v: v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-12)
_R=None; NS=260
START=(.80,.12,.12,.12,.15)          # where a finger of a glove is sewn on, in joints: 0 first knuckle, 1 middle joint, 2 last joint, 3 tip (thumb: 1 is its knuckle)
AROUND=(.064,.060,.062,.058,.050)    # girth of the fingers, metres
def rig():
    """a smooth line through the bones of every finger of the canonical left hand, with the direction of its nail"""
    global _R
    if _R is not None: return _R
    R=head.ref(); J,E,z,C=R['J'],R['E'],R['z'],R['C']; F=np.asarray(z['F']); g=np.asarray(z['G_fingernails']); N=vnormals(C,head.tri(F)); g=g[C[g][:,0]>0]; fc=head.fingers(C[g]); S=[]; W=np.asarray(J['LeftHand'],float)
    for i,f in enumerate(skel.FING):
        q=[np.asarray(J['Left'+f+k],float) for k in skel.SEG]+[np.asarray(E['Left'+f],float)]; q=[W+(q[0]-W)*.45]+q+[q[3]+(q[3]-q[2])*.6]; q=np.array(q); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(q,axis=0),axis=1))]; s-=s[1]; a=np.linspace(s[0],s[-1],NS); P=PchipInterpolator(s,q)(a); T=unit(np.gradient(P,a,axis=0)); m=fc[:,0]==i; n=unit(N[g][m].mean(0)); U=unit(n-T*(T@n)[:,None]); t=np.interp(a,s[1:5],[0,1,2,3]); t=np.where(a<0,a/(s[2]-s[1]),np.where(a>s[4],3+(a-s[4])/(s[4]-s[3]),t)); k=C[g][m]; j=np.linalg.norm(k[:,None]-P[None],axis=2).argmin(1); an=a[j]+((k-P[j])*T[j]).sum(1); S.append(dict(P=P,T=T,U=U,B=np.cross(T,U),a=a,t=t,joints=s[1:5],nail=(an.min(),an.max())))
    K=[np.asarray(J['Left'+f+'Proximal'],float) for f in skel.FING[1:]]; M=np.mean(K,0); A=unit(M-W); up=np.cross(K[1]-W,K[3]-K[0]); up=up if up[0]>0 else -up; U=unit(up-A*(up@A)); L=unit(np.cross(U,A)); L=L if L@(K[0]-K[3])>0 else -L      # L points to the index finger
    psi=np.linspace(-np.pi,np.pi,721); hw,ht=.042,.015; d=np.sqrt((hw*np.cos(psi))**2+(ht*np.sin(psi))**2); arc=np.r_[0,np.cumsum((d[1:]+d[:-1])/2*np.diff(psi))]; _R=dict(S=S,W=W,M=M,A=A,U=U,L=L,len=float((M-W)@A),psi=psi,arc=arc/arc[-1]-.5,girth=arc[-1],hw=hw,ht=ht,K=[((k-W)@L,(k-W)@A) for k in K]); _R['tree']=cKDTree(np.concatenate([s['P'] for s in S])); return _R
class Hand:
    """per texel: fi finger, t joints, a metres along the finger from its first knuckle, phi angle round it (0 at the nail), palm coordinates x (to the index finger), y (to the back), l (from the wrist), all metres"""
    def __init__(s,c):
        r=rig(); s.c=c; m=c.cov; L=c.C[m].astype(float); L=np.c_[np.abs(L[:,0]),L[:,1:]]; _,i=r['tree'].query(L,workers=4); f,k=i//NS,i%NS; g=lambda key: np.stack([q[key] for q in r['S']])[f,k]; d=L-g('P'); T,U,B=g('T'),g('U'),g('B'); e=(d*T).sum(1); a=g('a')+e; st=np.array([(q['joints'][-1])/3 for q in r['S']])[f]; t=np.empty(len(L))
        for j,q in enumerate(r['S']): w=f==j; t[w]=np.interp(a[w],q['a'],q['t'])
        h=d-T*e[:,None]; full=lambda v,fill=0.: c_full(m,v,fill); s.fi=full(f,-1).astype(np.int8); s.t=full(t,-9.); s.a=full(a,-1.); s.phi=full(np.arctan2((h*B).sum(1),(h*U).sum(1))); s.r=full(np.linalg.norm(h,axis=1)); q=L-r['W']; l=q@r['A']; y=q@r['U']; x=q@r['L']; s.x,s.y,s.l=full(x),full(y),full(l)
        psi=np.arctan2(x/r['hw'],(y+.004)/r['ht']); s.arc=full(np.interp(psi,r['psi'],r['arc'])); s.psi=full(psi); s.back=full(np.clip(y/.010,-1,1)); st=np.array(START)[f]; s.fing=full((t>st)&(np.linalg.norm(h,axis=1)<.019)).astype(bool); s.edge=full(np.where(np.linalg.norm(h,axis=1)<.021,t-st,-9),-9.); s.len=r['len']; s.K=r['K']
def c_full(m,v,fill=0.): o=np.full(m.shape,fill,np.float32); o[m]=v; return o
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def knit(c,H,gauge=.0048,row=.0037,depth=.0007,seed=3,rib=None):
    """stocking stitch: columns of V running from the wrist to the finger tips. Adds height; returns light and dark of the yarn. rib(l): share of a two by two rib"""
    r=rig(); Np=2*round(r['girth']/gauge/2); Nf=np.array([round(g/gauge) for g in AROUND]); n1=c.noise(70,3,.5,seed); n2=c.noise(210,2,.5,seed+1); u=np.where(H.fing,H.phi/(2*np.pi)*Nf[np.clip(H.fi,0,4)],H.arc*Np)+.16*n1+.05*n2; v=np.where(H.fing,H.a,H.l)/row+.35*n1+.10*n2
    k=np.floor(u); x=np.abs(u-k-.5)*2; q=v-.85*x; j=np.floor(q); p=q-j; yarn=np.sqrt(np.clip(1-(2*p-1)**2,0,1))**.7; leg=np.clip(np.sin(np.pi*np.clip(.06+.90*x,0,1)),0,1)**.45; h=yarn*(.35+.65*leg); gap=np.maximum(np.exp(-((1-x)/.10)**2),.55*np.exp(-(x/.09)**2)); h=h*(1-.55*gap); ppm=c.ppm*gauge; fade=ss(3.,9.,ppm)            # too small for the sheet: only a hint is left
    c.h+=depth*h*(.25+.75*fade); hs=np.sin(k*12.9898+j*78.233+seed)*43758.5453; hs=(hs-np.floor(hs)).astype(np.float32); dark=np.clip(1-h,0,1)
    if rib is not None: w=rib(H.l)*(~H.fing); z=np.sin(u*np.pi/2)*.5+.5; c.h+=.0016*w*ss(.25,.75,z); dark=np.maximum(dark,w*(1-ss(.1,.5,z)));
    st=np.exp(-(H.edge/.05)**2); c.h-=.0008*st; dark=np.maximum(dark,.8*st); c.cav*=1-.55*dark**1.5; return hs,dark*(.45+.55*fade)
