"""blink.py ID...: closed eyelids for LOD0 and LOD1 of a figure -> data/<id>_blink.npz with B0, B1 (metres to move, one row for every vertex of the game mesh).
The way of the lids comes from the closure of the free MakeHuman kit (CC0); then they are laid on this eyeball, with the bulge of its iris, until no line of sight reaches the eye any more."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import sys; sys.path[:0]=[(DH_WORK + '/people'),(DH_WORK + '/people/lib')]
import numpy as np, gzip, os
import body, head
from geo import BVH, vnormals
D=(DH_LIBRARY + '/makehuman_cc0/mpfb2/mpfb2-2.0.18/src/mpfb/data/targets/expression/units/caucasian/')
def target(n,k):
    d=np.zeros((k,3))
    for l in gzip.open(D+n+'.target.gz','rt'):
        a=l.split()
        if l[0]!='#' and len(a)==4: d[int(a[0])]=(float(a[1])*.1,-float(a[3])*.1,float(a[2])*.1)
    return d
class Ball:
    """an eye of the game mesh: middle, and how far its surface is from there in every direction"""
    def __init__(s,V,sd):
        L=V[V[:,0]*sd>0]; s.sd=sd; s.r=(L[:,2].max()-L[:,2].min())/2; s.c=np.array([(L[:,0].min()+L[:,0].max())/2,0,(L[:,2].min()+L[:,2].max())/2]); q=L[np.argmin(np.hypot(L[:,0]-s.c[0],L[:,2]-s.c[2]))]
        w=np.hypot(L[:,0]-s.c[0],L[:,2]-s.c[2])/s.r; m=(w>.70)&(w<.93)&(L[:,1]<np.median(L[:,1])+s.r); s.c[1]=float(np.median(L[m,1]+np.sqrt(np.maximum(s.r**2-(w[m]*s.r)**2,0)))) if m.any() else q[1]+s.r; s.top=s.c[1]-q[1]
    def wide(s,v,side=28.,high=12.):
        """the same while the eye looks to all sides (CampaignEyes.cs: 25 degrees and 6 more for somebody near, 11 up and down): the iris bulge may be anywhere in there"""
        n=v/np.maximum(np.linalg.norm(v,axis=1,keepdims=True),1e-9); x=np.degrees(np.arctan2(n[:,0],-n[:,1])); y=np.degrees(np.arcsin(np.clip(n[:,2],-1,1))); k=np.minimum(1,1/np.maximum(np.hypot(x/side,y/high),1e-9)); a=np.hypot((x-x*k)*np.cos(np.radians(y)),y-y*k); return s.r+(s.top-s.r)*np.maximum(0,1-(a/31.)**2)**.8
    def rad(s,v):
        """distance of the surface from the middle in the direction v"""
        n=v/np.maximum(np.linalg.norm(v,axis=1,keepdims=True),1e-9); a=np.degrees(np.arccos(np.clip(-n[:,1],-1,1))); return s.r+(s.top-s.r)*np.maximum(0,1-(a/31.)**2)**.8
def grid(e,n=70,w=1.25): x=np.linspace(-w,w,2*n)*e.r; z=np.linspace(-.75,.75,n)*e.r; X,Z=np.meshgrid(x,z); return np.stack([X.ravel()+e.c[0],np.full(X.size,e.c[1]-.05),Z.ravel()+e.c[2]],1)
def seen(V,F,VE,FE,e,way=(0,1,0),n=70):
    """lines of sight from the front that reach the eyeball before the skin: share of the opening, and the places"""
    O=grid(e,n); d=np.tile(np.asarray(way,float)/np.linalg.norm(way),(len(O),1)); O=O-d*0; t0,i0,_=BVH(V,F).ray(O,d,0,.12); t1,i1,_=BVH(VE,FE).ray(O,d,0,.12); hit=(i1>=0)&((i0<0)|(t1<t0-1e-6)); return hit,O+d*t1[:,None],t0-t1
def turn(V,c,yaw,pitch):
    a,b=np.radians(yaw),np.radians(pitch); Rz=np.array([[np.cos(a),-np.sin(a),0],[np.sin(a),np.cos(a),0],[0,0,1]]); Rx=np.array([[1,0,0],[0,np.cos(b),-np.sin(b)],[0,np.sin(b),np.cos(b)]]); return (V-c)@(Rz@Rx).T+c
class Sight:
    """lines of sight from the front to an eye that looks to all sides; asks a skin whether it hides the eye in every one of these positions"""
    def __init__(s,V,FE,e,J,n=70,only=False):
        s.O=grid(e,n); s.d=np.tile([0,1.,0],(len(s.O),1)); s.t=np.full(len(s.O),9.)
        for y,p in [(0,0)]+([] if only else [(28*np.cos(a),12*np.sin(a)) for a in np.arange(8)*np.pi/4]+[(14*np.cos(a),6*np.sin(a)) for a in np.arange(4)*np.pi/2]): t,i,_=BVH(turn(V,J,y,p),FE).ray(s.O,s.d,0,.12); s.t=np.where(i>=0,np.minimum(s.t,t),s.t)
    def __call__(s,V,F): t,i,_=BVH(V,F).ray(s.O,s.d,0,.12); hit=(s.t<9)&((i<0)|(s.t<t-1e-6)); return hit,s.O+s.d*np.minimum(s.t,1)[:,None]
def lay(P,Q,e,gap,soft=.0012):
    """whatever would lie in the ball goes onto it. P before, Q after"""
    v=Q-e.c; l=np.linalg.norm(v,axis=1); R=e.wide(v)+gap; f=R-l; k=np.where(f>0,f,0.); return Q+v/np.maximum(l,1e-9)[:,None]*k[:,None]
def through(V,F,ok,sight,near=.0030):
    """lines of sight on which the eye, looking to all sides, comes through the skin of a lid (triangles ok: those that lie before the eye when it is open). The places and how far"""
    t,i,_=BVH(V,F).ray(sight.O,sight.d,0,.12); d=t-sight.t; hit=(sight.t<9)&(i>=0)&(d>1e-6)&(d<near); hit[hit]&=ok[i[hit]]; return hit,sight.O+sight.d*np.minimum(t,1)[:,None],d
def arc(V,B,F,eyes,sight,L):
    """a lid that goes straight from open to shut cuts through the ball half way. The second shape, BlinkArc, lifts it round the ball: when Blink stands at w (0 to 1), BlinkArc gets 4 w (1 - w)"""
    n=lambda x: np.linalg.norm(x,axis=1); iv=np.unique(F); O=np.zeros(len(V)); D=np.zeros_like(V); ws=(.15,.3,.45,.6,.75,.9); front=np.zeros(len(V),bool); part=[]
    for e in eyes:
        q=iv[(n(V[iv]-e.c)<.034)&(n(B[iv])>2e-5)]; v0=V[q]-e.c; l0,l1=n(v0),n(v0+B[q]); o0=l0>e.rad(v0)-.0003; front[q[o0]]=1; up=np.zeros(len(q)); part.append(q)
        for w in ws:
            x=v0+w*B[q]; l=n(x); k=4*w*(1-w); up=np.maximum(up,((1-w)*l0+w*l1-l)/k)
            if w>.2: up=np.maximum(up,np.where(o0&(x[:,1]<0),(e.wide(x)+.0004-l)/k,0))
        m=v0+.5*B[q]; D[q]=m/np.maximum(n(m),1e-9)[:,None]; O[q]=np.clip(up,0,.0035)
    ok=front[F].all(1); line=[]
    for it in range(16):
        A=D*O[:,None]; left=0
        for e,sg_,q in zip(eyes,sight,part):
            for w in ws[1:]:
                k=4*w*(1-w); X=V+w*B+k*A; h,P,d=through(X,F,ok,sg_)
                if h.sum()<3: continue
                left+=int(h.sum()); a=q[front[q]]; dd=np.linalg.norm(X[a][:,None]-P[h][None],axis=2); O[a]=np.minimum(O[a]+(np.exp(-(dd/.0030)**2)*np.minimum(d[h]+.0002,.0008)[None]).max(1)/k,.0045)
        line.append(left)
        if not left: break
    A=D*O[:,None]; S=L@(L@A); return np.where((n(S)>n(A))[:,None],S,A),line
def lids(cid):
    b=body.Body(cid); P=b.P; F,UV,I=head.topo(b); z=np.load(f'{DH_WORK}/people/data/{cid}_game.npz'); names=[str(x) for x in z['names']]; ie,ih=names.index('eyes'),names.index('head'); C=head.ref()['C']; m=(I==7)|(I==1)|(I==3); c=P[F].mean(1); out={}
    V0,F0,G0=z['V0'].astype(float),z['F0'],z['G0']; FE=F0[G0==ie]; FH=F0[G0==ih]; eyes=[Ball(V0[np.unique(FE)],sd) for sd in (1,-1)]; joint=[np.asarray(b.J['LeftEye' if np.asarray(b.J['LeftEye'])[0]*e.sd>0 else 'RightEye'],float) for e in eyes]; side=[FE[V0[FE].mean(1)[:,0]*e.sd>0] for e in eyes]; sight=[Sight(V0,f_,e,j_) for e,f_,j_ in zip(eyes,side,joint)]; Bd=np.zeros_like(P); T=np.concatenate([F[m]]); line=[]
    for e,n,sg_ in zip(eyes,('left','right'),sight):
        d=target(f'eye-{n}-closure',len(P)); near=np.linalg.norm(P-e.c,axis=1)<.034; face=np.zeros(len(P),bool); face[np.unique(F[I==7])]=1; tri=F[m&(np.linalg.norm(c-e.c,axis=1)<.036)]; best=None
        out0=np.linalg.norm(P-e.c,axis=1)>e.rad(P-e.c)-.0012         # skin that is seen today, everything else lies hidden behind the eye
        for k in (1.,1.08,1.16,1.25,1.35,1.5):
            Q=P+d*k; mv=(np.abs(d).sum(1)>1e-6)&out0&near; Q[mv]=lay(P[mv],Q[mv],e,.0009); h,_=sg_(Q,tri); h0,_,_=seen(P,tri,V0,FE,e); s=h.sum()/max(h0.sum(),1); best=(k,s,Q)
            if s<.002: break
        line.append('%s: factor %.2f, eye seen %.1f %% of the open one (%d lines), %d corners, ball %.1f mm, iris %.1f'%(n,best[0],100*best[1],h0.sum(),mv.sum(),e.r*1000,e.top*1000)); Bd+=best[2]-P
    print(cid,' | '.join(line)); bv=BVH(P,F[m])
    for li in (0,1):
        V,Fa,G=z[f'V{li}'].astype(float),z[f'F{li}'],z[f'G{li}']; iv=np.unique(Fa[G==ih]); B=np.zeros_like(V); fh=Fa[G==ih]; fe=Fa[G==ie]; t,w,dist=bv.near(V[iv]); nn=np.cross(V[fh[:,1]]-V[fh[:,0]],V[fh[:,2]]-V[fh[:,0]]); sg=1. if (nn*z[f'N{li}'][fh[:,0]]).sum()>0 else -1.; B[iv]=np.einsum('nk,nkd->nd',w,Bd[F[m][t]]); txt=[]
        A=head.lap(V,fh)
        for e,sg_ in zip(eyes,sight):
            q=iv[np.linalg.norm(V[iv]-e.c,axis=1)<.034]; v0=V[q]-e.c; deep=np.linalg.norm(v0,axis=1)-e.rad(v0); o0=deep>-.0012; frt=v0[:,1]<-.002; h0=seen(V,fh,V,fe,e)[0].sum()
            # some corners of the fold under the brow would turn over: they follow their neighbours
            for it in range(12):
                O=grid(e,70); O=O[np.abs(O[:,2]-e.c[2])<.7*e.r]; Q=V+B; t_,i_,_=BVH(Q,fh).ray(O,np.tile([0,1.,0],(len(O),1)),0,.12); i_=np.unique(i_[i_>=0]); f_=fh[i_]; n_=np.cross(Q[f_[:,1]]-Q[f_[:,0]],Q[f_[:,2]]-Q[f_[:,0]]); n0=np.cross(V[f_[:,1]]-V[f_[:,0]],V[f_[:,2]]-V[f_[:,0]]); bad=(n_[:,1]*sg>0)
                if not bad.any(): break
                w_=np.unique(f_[bad]); B2=A@B; B[w_]=.35*B[w_]+.65*B2[w_]; v=lay(V[w_],V[w_]+B[w_],e,.0009); u=np.linalg.norm(V[w_]-e.c,axis=1)>e.rad(V[w_]-e.c)-.0012; B[w_[u]]=(v-V[w_])[u]
            turned='%d turned over after %d rounds'%(bad.sum(),it)
            # the mesh of the game has fewer corners than the kit: wherever the ball still comes through, the lid stands off a little more, then both rims go on towards each other
            for it in range(45):
                Q=V+B; h,X=sg_(Q,fh)
                if not h.any(): break
                p=X[h]; a=q[o0&frt]; dd=np.linalg.norm(Q[a][:,None]-p[None],axis=2); k=np.exp(-(dd.min(1)/.0032)**2); v=Q[a]-e.c
                if it<4: B[a]+=v/np.linalg.norm(v,axis=1,keepdims=True)*(.00025*k)[:,None]
                else:
                    j=dd.argmin(1); s_=np.where(Q[a][:,2]>p[j][:,2],-1.,.45); B[a,2]+=s_*.00040*k; B[a]=lay(V[a],V[a]+B[a],e,.0010)-V[a]
            txt.append('%d of %d lines in %d rounds, most %.1f mm, %s'%(h.sum(),h0,it,1000*np.linalg.norm(B[q],axis=1).max(),turned))
        R,line2=arc(V,B,fh,eyes,sight,A); out[f'A{li}']=R.astype(np.float32); print('  LOD',li,'BlinkArc: %d corners, most %.1f mm, lines through a lid on the way, round after round:'%((np.linalg.norm(R,axis=1)>1e-5).sum(),1000*np.linalg.norm(R,axis=1).max()),*line2)
        out[f'B{li}']=B.astype(np.float32); print('  LOD',li,len(iv),'corners of the head,',(np.linalg.norm(B,axis=1)>1e-5).sum(),'move |',' | '.join(txt))
    np.savez(f'{DH_WORK}/people/data/{cid}_blink.npz',**out)
if __name__=='__main__': [lids(c) for c in (sys.argv[1:] or ('d1','d2','d3','d4','col'))]
