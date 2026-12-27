"""The leather work glove of the first person arms, made to be looked at from .4 m.
Shape: the hand of the kit under 2.4 mm of leather, cut into triangles of 1 mm, on which knuckles, folds, boxy fingers and flat tips are real shape (the palm side stays within 1 mm).
Seams are curves on that mesh, so every stitch has its true length. The game mesh is reduced from it, everything finer goes into the normal map. Left and right are painted one by one."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, cv2, os
from scipy.spatial import cKDTree
from scipy.interpolate import LinearNDInterpolator
from scipy.ndimage import distance_transform_edt, gaussian_filter
import head, body, skel, handmap, paint, gloveuv
from geo import BVH, vnormals, raster, fbm
from meshpart import MP, MCtx, bakemesh
from paint import rgb, mix, ss, srgb
from atlas import mikk, norm
from handmap import rig, unit
A3=lambda *x: np.asarray(x,np.float32); G=lambda x,w: np.exp(-(x/w)**2); RAD=np.pi/180; THICK=.0024
# ---------------------------------------------------------------- coordinates of a hand, in metres of the real hand
class GM:
    """f finger, t joints along it (0 first knuckle, 1 middle, 2 last joint, 3 tip), a metres along it, p,q across the bone (to the index finger, to the back); x,y,l in the hand (to the index finger, to the back, from the wrist)"""
    S=1.
    def __init__(s,C):
        r=rig(); NS=handmap.NS; L=np.asarray(C,float); s.left=L[:,0]>0; L=np.c_[np.abs(L[:,0]),L[:,1:]]; i=r['tree'].query(L,workers=4)[1]; f,k=i//NS,i%NS; g=lambda key: np.stack([q[key] for q in r['S']])[f,k]; d=L-g('P'); T,U,B=g('T'),g('U'),g('B'); e=(d*T).sum(1); a=g('a')+e; t=np.empty(len(L))
        for j,q in enumerate(r['S']): w=f==j; t[w]=np.interp(a[w],q['a'],q['t'])
        h=d-T*e[:,None]; s.f,s.t,s.T=f,t,T; s.a,s.p,s.q=a*GM.S,(h*B).sum(1)*GM.S,(h*U).sum(1)*GM.S; q=L-r['W']; s.x,s.y,s.l=[(q@r[k])*GM.S for k in 'LUA']; s.U=np.tile(r['U'],(len(L),1))
def joints(f): return np.asarray(rig()['S'][f]['joints'])*GM.S
def measure(m):
    """middle and half size of every finger across the bone, and the outermost line of the hand on both edges"""
    o=[]
    for f in range(5):
        T=np.linspace(1.25 if f==0 else .62,2.75,12); R=[]
        for t0 in T:
            w=(m.f==f)&(np.abs(m.t-t0)<.07)&m.left; q0,q1=np.quantile(m.q[w],[.01,.99]); p0,p1=np.quantile(m.p[w],[.01,.99]); R.append([(q0+q1)/2,(q1-q0)/2,(p0+p1)/2,(p1-p0)/2])
        R=np.array(R); R=np.stack([np.convolve(np.r_[R[0,k],R[:,k],R[-1,k]],[.25,.5,.25],'valid') for k in range(4)],1); o.append((T,R))
    e=[]
    for sg in (1,-1):      # y of the outermost points of the hand, by l
        L=np.linspace(.02,.125,15); Y=[]
        for l0 in L: w=(np.abs(m.l-l0)<.004)&m.left&((m.f>0)|(sg<0)); x=m.x[w]*sg; j=x>np.quantile(x,.965); Y.append(m.y[w][j].mean())
        e.append((L,np.convolve(np.r_[Y[0],Y,Y[-1]],[.25,.5,.25],'valid')))
    return o,e
def angle(m,ex):
    o,_=ex; v=np.zeros((len(m.t),4))
    for f in range(5): w=m.f==f; T,R=o[f]; v[w]=np.stack([np.interp(m.t[w],T,R[:,k]) for k in range(4)],1)
    dq,dp=m.q-v[:,0],m.p-v[:,2]; return np.arctan2(dp/v[:,3],dq/v[:,1]),np.hypot(dq,dp)+THICK
# ---------------------------------------------------------------- fine mesh
def fine(V,N,F,n=6,phong=.75):
    """every triangle into n*n, curved by the normals of its corners. Returns V, F, a function for values of triangle corners, the old triangle of every new one, a function for values of vertices, and the ids of corners and edge middles"""
    ij=[(i,j) for i in range(n+1) for j in range(n+1-i)]; at={q:k for k,q in enumerate(ij)}; B=np.array([[n-i-j,i,j] for i,j in ij]); sub=[]
    for i in range(n):
        for j in range(n-i):
            sub.append((at[i,j],at[i+1,j],at[i,j+1]))
            if i+j<n-1: sub.append((at[i+1,j],at[i+1,j+1],at[i,j+1]))
    sub=np.array(sub); m=len(B); v=np.repeat(F[:,None].astype(np.int64),m,1); w=np.broadcast_to(B,v.shape); key=np.sort(np.where(w>0,v*(n+1)+w,-1),axis=2).reshape(-1,3); _,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); inv=inv.ravel(); t=first//m; b=B[first%m]/n
    g=lambda A: np.einsum('nk,nkd->nd',b,np.asarray(A,float).reshape(len(V),-1)[F[t]]); q=g(V); P=np.zeros_like(q)
    for k in range(3): v0,n0=V[F[t,k]],N[F[t,k]]; P+=b[:,k:k+1]*(q-((q-v0)*n0).sum(1,keepdims=True)*n0)
    cor=lambda A: np.einsum('kc,tcd->tkd',B/n,np.asarray(A,float))[:,sub].reshape(-1,3,np.shape(A)[-1]); return q*(1-phong)+P*phong,inv.reshape(len(F),m)[:,sub].reshape(-1,3),cor,np.repeat(np.arange(len(F)),len(sub)),g,inv.reshape(len(F),m)[:,[at[q] for q in ((0,0),(n,0),(0,n),(n//2,0),(n//2,n//2),(0,n//2))]]
def coarse(h,ids,UV,I,target,more):
    """the game mesh: the loops of the old hand on the new surface, an edge is split where the new surface leaves it most. ids: corners and edge middles of every old triangle in the fine mesh"""
    c,m=ids[:,:3],ids[:,3:]; E=np.sort(np.stack([c,np.roll(c,-1,1)],-1),-1); u,inv=np.unique(E.reshape(-1,2),axis=0,return_inverse=True); inv=inv.reshape(-1,3); mid=np.zeros(len(u),int); mid[inv.ravel()]=m.ravel(); dev=np.linalg.norm(h.V[mid]-(h.V[u[:,0]]+h.V[u[:,1]])/2,axis=1)*(1+more[mid]); cnt=np.bincount(inv.ravel(),minlength=len(u)); o=np.argsort(-dev); k=np.searchsorted(np.cumsum(cnt[o]),target-len(c)); cut=np.zeros(len(u),bool); cut[o[:k]]=1; print('   split',k,'of',len(u),'edges, the last one %.2f mm off'%(1000*dev[o[k-1]]/(1+more[mid[o[k-1]]])))
    F=[];Q=[];J=[]; f=cut[inv]; um=(UV+np.roll(UV,-1,1))/2
    def add(w,a): 
        if w.any(): F.append(np.concatenate([c,m],1)[w][:,a]); Q.append(np.concatenate([UV,um],1)[w][:,a]); J.append(I[w])
    n=f.sum(1); add(n==0,[0,1,2]); [add(n==3,a) for a in ([0,3,5],[3,1,4],[5,4,2],[3,4,5])]
    for e in range(3):
        a,b,d=e,(e+1)%3,(e+2)%3; one=(n==1)&f[:,e]; add(one,[a,3+e,d]); add(one,[3+e,b,d]); two=(n==2)&~f[:,e]; x,y=3+b,3+d      # e is whole: b-d and d-a are split
        s1=np.linalg.norm(h.V[ids[:,a]]-h.V[ids[:,x]],axis=1)<np.linalg.norm(h.V[ids[:,b]]-h.V[ids[:,y]],axis=1); add(two,[y,x,d]); add(two&s1,[a,b,x]); add(two&s1,[a,x,y]); add(two&~s1,[a,b,y]); add(two&~s1,[b,x,y])
    F,Q,J=np.concatenate(F),np.concatenate(Q),np.concatenate(J); v,i=np.unique(F,return_inverse=True); return v,i.reshape(-1,3),Q,J
def smooth(S,X,it,lam=.5,mu=None):
    for _ in range(it):
        X=X+lam*(S@X-X)
        if mu: X=X+mu*(S@X-X)
    return X
class Curve:
    """zero line of a field on the mesh, as one or several chains: points, metres along them, direction"""
    def __init__(s,V,F,fld,mask,least=.006,step=.0004,iron=30):
        f=fld[F]; k=mask[F].all(1)&((f>0).any(1))&((f<=0).any(1)); T=F[k]; f=f[k]; n=len(V); E=[];P=[]
        for a,b in ((0,1),(1,2),(2,0)):
            c=(f[:,a]>0)!=(f[:,b]>0); u=np.where(c,f[:,a]/np.where(c,f[:,a]-f[:,b],1),0); E.append(np.where(c,np.minimum(T[:,a],T[:,b]).astype(np.int64)*n+np.maximum(T[:,a],T[:,b]),-1)); P.append(V[T[:,a]]*(1-u)[:,None]+V[T[:,b]]*u[:,None])
        E,P=np.stack(E,1),np.stack(P,1); nx={}; pos={}
        for e,p in zip(E,P):
            j=np.nonzero(e>=0)[0]
            if len(j)!=2: continue
            a,b=int(e[j[0]]),int(e[j[1]]); nx.setdefault(a,[]).append(b); nx.setdefault(b,[]).append(a); pos[a]=p[j[0]]; pos[b]=p[j[1]]
        left=set(nx); s.P,s.s,s.c=[],[],[]; base=0.
        while left:
            st=next((k for k in left if len(nx[k])==1),None); st=next(iter(left)) if st is None else st; ch=[st]; left.discard(st)
            while True:
                q=[j for j in nx[ch[-1]] if j in left]
                if not q: break
                ch.append(q[0]); left.discard(q[0])
            q=np.array([pos[j] for j in ch])
            if len(q)<4: continue
            loop=st in nx[ch[-1]] and len(ch)>10; q=np.concatenate([q,q[:1]]) if loop else q; d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(q,axis=0),axis=1))]
            if d[-1]<least: continue
            a=np.linspace(0,d[-1],max(8,int(d[-1]/step))); q=np.stack([np.interp(a,d,q[:,k]) for k in range(3)],1)
            for _ in range(iron): q[1:-1]+=.5*((q[:-2]+q[2:])/2-q[1:-1])
            s.P.append(q); s.s.append(a+base); s.c.append(np.minimum(a,a[-1]-a)); base+=d[-1]+.01
        s.len=sum(c.max()*2 for c in s.c) if s.c else 0.; s.fld=fld
        if s.P: s.P,s.s,s.c=np.concatenate(s.P),np.concatenate(s.s),np.concatenate(s.c); s.tree=cKDTree(s.P)
    def at(s,c,reach=.007,sd=None):
        """per texel: signed distance (sign of the field), metres along, metres to the nearest end"""
        d=np.full(c.cov.shape,9.,np.float32); a=np.zeros_like(d); e=np.zeros_like(d)
        if not len(s.P): return d,a,e
        P=c.P[c.cov]; lo,hi=s.P.min(0)-reach,s.P.max(0)+reach; q=((P>lo)&(P<hi)).all(1); r,i=s.tree.query(P[q],distance_upper_bound=reach,workers=4); ok=np.isfinite(r); r=np.where(ok,r,9.); i=np.where(ok,i,0); y,x=np.nonzero(c.cov); y,x=y[q],x[q]; g=(c.interp(s.fld)[...,0] if sd is None else sd)[y,x]; d[y,x]=r*np.where(g>=0,1,-1); a[y,x]=s.s[i]; e[y,x]=s.c[i]; return d,a,e
# ---------------------------------------------------------------- shape
def shape(m,ph,rad,Nc,ex,C,sd):
    """how far the leather stands off its smooth form, metres; the same for both hands except for the folds"""
    n=len(m.t); f,t,a=m.f,m.t,m.a; co,si=np.cos(ph),np.sin(ph); nz=lambda fr,seed,o=3: fbm(C.astype(np.float32),fr,o,.5,seed+40*sd); n0,n1,n2,n3=nz(30,3),nz(75,5),nz(170,7,2),nz(18,11,2); th=f==0; on=np.where(th,ss(1.05,1.40,t),ss(.34,.62,t)); d=np.zeros(n)
    up=(Nc*m.U).sum(1); b=np.clip(up*1.5,0,1)*(1-on); K=np.asarray(rig()['K'])*GM.S; tip=ss(2.45,2.95,t)
    # fingers of flat pieces of leather: back, sides and palm meet in soft corners; the tips are flat and blunt
    P=2.7; e=(np.abs(co)**P+np.abs(si)**P)**(-1/P); d+=on*rad*(e-1)*np.where(co>0,.66,.20)*ss(3.0,2.45,t); d+=on*tip*np.where(th,-.0013*np.clip(co,0,1)-.0014*si**2,-.0010*np.clip(co,0,1)-.0002*si**2); NT=(Nc*m.T).sum(1); d-=.0006*ss(.55,.98,NT)*on*(t>2.4)
    # joints: gathers on the back and the sides, creases on the inside
    for i in range(5):
        J=joints(i); w=f==i
        for j in (1,2):
            da=a-J[j]; k0=G(da,.0090)*w*np.where(th,ss(.85,1.05,t),ss(.40,.60,t)); r=da/.0050+.42*n1+.16*n2+.37*i+.21*j+.5*sd; k=np.cos(2*np.pi*r); k=np.where(k<0,-np.abs(k)**.7,.55*k**1.4 if False else .6*np.abs(k)**1.3); gate=ss(-.45,.15,n1+.5*n2+.25)*np.where(th,.7,1.)
            d+=k0*k*np.where(co>0,.00034+.00060*si**2,.00030*si**2)*gate
            for off,am in ((-.0047,.55),(0.,1.),(.0043,.7)): d-=.00085*am*G(da-off-.0013*n1-.0008*n2*np.sign(si),.00085)*w*ss(.25,-.35,co)*ss(-.6,-.1,n2+.3)
        if i:      # the first joint from outside: two short creases where the finger leaves the hand
            da=a-J[0]
            for off,am in ((.0095,.8),(.0150,1.),(.0205,.6)): d-=.00055*am*G(da-off-.0022*n1-.0016*si,.0011)*w*ss(.25,.75,up)*ss(-.5,.1,n2+.25)
    # knuckles under the leather, hollows between them, a crease across behind them
    for i in range(4): d+=(.0014,.0016,.0013,.0010)[i]*G(m.x-K[i,0],.0095)*G(m.l-K[i,1]-.001,.0125)*np.clip(up*1.6,0,1)*(1-ss(.35,.6,t)*(f>0))
    for i in range(3): xm,lm=(K[i]+K[i+1])/2; d-=.0009*G(m.x-xm,.0046)*ss(lm-.024,lm-.006,m.l)*ss(lm+.030,lm+.012,m.l)*np.clip(up*1.6,0,1)
    kl=np.interp(m.x,K[::-1,0],K[::-1,1]); hb=np.clip(up*1.6,0,1)*(1-ss(.1,.4,t)*(f>0))
    for off,am,wd in ((-.0125,1.,.0015),(-.0185,.6,.0012)): d-=.00080*am*G(m.l-kl-off-.0030*n1-.0016*n2,wd)*hb*ss(-.45,.05,n0+.5*n1+.2)*ss(.052,.040,np.abs(m.x))
    # broad folds where the hand bends back, others that run from the crotch of the thumb over the back
    q=(m.l+m.x*(.20 if sd else .30)+.0055*n0+.0022*n1)/.0118; w=ss(.056,.064,m.l)*ss(.100,.082,m.l)*hb*(1-th*ss(.55,.9,t)); k=np.cos(2*np.pi*q); d+=.00105*w*np.where(k<0,k*.9,.8*np.abs(k)**1.4)*ss(-.35,.25,n3+.6*n0+.15)
    r=rig(); web=np.array([.0520,.0880]); vx,vl=m.x-web[0],m.l-web[1]; rr=np.hypot(vx,vl); an=np.arctan2(-vl,-vx); k=np.cos(an*7.5+1.7*n1+.9*sd); d+=.00090*G(rr-.021,.0125)*np.clip(up*1.4+.2,0,1)*(vx<.004)*np.where(k<0,k,.7*k)*(~((f>0)&(t>.3)))*ss(-.5,.1,n1+.2)
    # the gathers beside the strap
    d+=.00055*np.cos(2*np.pi*(m.x/.0075+.5*n1))*hb*(G(m.l-.0565,.0055)+.6*G(m.l-.0290,.004))*(~th|(t<.5))
    # palm: the lines a fist folds
    pm=np.clip(-up*1.6,0,1)*(1-on); life=np.hypot(m.x-.050,m.l-.026)-.047; hd=m.l-(.080+.16*(m.x-.01)-3.2*(m.x-.01)**2*0); ht=m.l-(.100-.30*(m.x+.01)); 
    for dd,am in ((life,1.),(hd,.8),(ht,.8)): d-=.00080*am*G(dd-.003*n1-.0012*n2,.0013)*pm*ss(-.6,0,n0+.4)
    soft=.00065*n0*b+.00045*n1*np.where(up>0,1,.4)+.00016*n2; d+=soft*ss(3.1,2.6,t)
    lim=ss(.10,-.25,np.where(on>.5,co,up)); d=d*(1-lim)+.0010*np.tanh(d/.0010)*lim; return d
def pattern(p,C,ex):
    """twelve flat pieces for each hand: back and palm, two halves of every finger. The cuts between the fingers lie where the glove is dark"""
    F=p.F; m=GM(C); ph,rad=angle(m,ex); c=GM(C[F].mean(1)); pc,_=angle(c,ex); n=np.cross(C[F[:,1]]-C[F[:,0]],C[F[:,2]]-C[F[:,0]]); n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-20); n[:,0]*=np.where(p.left,1,-1); up=(n*c.U).sum(1); fin=((c.f>0)&(c.t>.52))|((c.f==0)&(c.t>1.20)); piece=np.where(fin,2+2*c.f+(np.cos(pc)<0),np.where(up>0,0,1))
    def guess(ids,k):
        if k<2: return np.c_[m.x[ids],m.l[ids]]
        a=(ph[ids]-np.pi*(k%2)+np.pi)%(2*np.pi)-np.pi; return np.c_[np.clip(a,-2.3,2.3)*rad[ids],m.a[ids]]
    return gloveuv.unwrap(p.V,F,p.left,piece,guess)
def build(cid,b,T,H):
    """fine hands of this person: MP with V,F,UV,I (0 left, 1 right),C,W and the values X that the painter wants"""
    p=head.hands(b,thick=H['thick'],smooth=H['smooth'],T=T,dens=1.); S=head.lap(p.V,p.F); C=smooth(S,p.C,max(H['smooth'],3),.5,-.51); J,Jc=b.J,head.ref()['J']; GM.S=float(np.linalg.norm(np.asarray(J['LeftMiddleProximal'],float)-np.asarray(J['LeftHand'],float))/np.linalg.norm(np.asarray(Jc['LeftMiddleProximal'],float)-np.asarray(Jc['LeftHand'],float)))
    V,F,cor,par,g,ids=fine(p.V,p.N,p.F); Cf=fine(C,vnormals(C,p.F),p.F)[0]; Sf=head.lap(V,F); V=smooth(Sf,V,3,.5,-.51); Cf=smooth(Sf,Cf,4,.5,-.51); N=vnormals(V,F); Nc=vnormals(Cf,F); Nc=np.c_[np.where(Cf[:,0]>0,1,-1)*Nc[:,0],Nc[:,1:]]; m=GM(Cf); ex=measure(m); ph,rad=angle(m,ex); d=np.zeros(len(V))
    if H.get('lims') is not None:      # a glove without fingers: bare skin beyond the edge
        z=head.hands(b,thick=0,smooth=0,T=T,dens=1.); V0=smooth(Sf,fine(z.V,z.N,z.F)[0],1,.5,-.51); e=H['hem'](m,H['lims'])+.0007*fbm(Cf.astype(np.float32),140,2,.5,5); w=ss(-.0003,.0005,e)[:,None]; thin=ss(.0,.7,-np.cos(ph))*np.where(m.f==0,.0012*ss(.2,.6,m.t),.0010*ss(.36,.52,m.t)); thin=np.maximum(thin,.0013*ss(-.05,-.45,(Nc*m.U).sum(1))*(m.f==0)*ss(.55,.80,m.t)*ss(1.35,1.10,m.t)); V=V0*(1-w)+(V-N*thin[:,None])*w; N=vnormals(V0,F)*(1-w)+N*w; N/=np.linalg.norm(N,axis=1,keepdims=True)
    for sd in (0,1): w=m.left==(sd==0); d0=H.get('shape',shape)(m,ph,rad,Nc,ex,Cf,sd); d[w]=d0[w]
    base=V.copy(); V=V+N*d[:,None]; V=smooth(Sf,V,1,.45 if H['smooth'] else .15); UV,I=pattern(p,C,ex); q=MP('hands',V,F,cor(UV),g(p.W),I=I[par],C=Cf); q.OUV=cor(p.UV).astype(np.float32); q.m,q.ph,q.rad,q.ex,q.Nc,q.d,q.S,q.base=m,ph,rad,ex,Nc,d,Sf,base; q.ids,q.UV0,q.I0,q.V0,q.F0=ids,UV,I,p.V,p.F; import person; q.nails=np.clip(g(person.group(b,p,'G_fingernails')[:,None]),0,1); q.gl=np.ones((len(V),1)); return q
# ---------------------------------------------------------------- seams
PH1,PH2,PHT=56*RAD,124*RAD,96*RAD
def fields(h):
    """what the painter wants to know at every corner of the fine mesh"""
    m,ph,rad,ex=h.m,h.ph,h.rad,h.ex; f,t=m.f,m.t; ap=np.abs(ph); up=(h.Nc*m.U).sum(1); e1,e4=ex[1]; tp=ss(2.45,2.92,t); f1=PH1+(np.pi/2-PH1)*tp; f2=PH2-(PH2-np.pi/2)*tp; K=np.asarray(rig()['K'])*GM.S; X={}
    outer=((f==1)&(ph>0))|((f==4)&(ph<0)); fin=(f>0)*ss(.30,.46,t); yq=np.where(m.x<.005,np.interp(m.l,*e4),np.interp(m.l,*e1)); hand=np.where(m.x<.005,m.y-yq,up*.030*(1-ss(.074,.088,m.l))+(m.y-yq)*ss(.074,.088,m.l))
    X['edge']=np.where(outer,1,0)*ss(.15,.55,t)*(np.pi/2-ap)*rad+(1-np.where(outer,1,0)*ss(.15,.55,t))*hand
    sf=np.where(outer,(np.pi/2-ap)*rad,(f2-ap)*rad); th=(f==0)*ss(.70,1.10,t); X['light']=np.where(f==0,th*(PHT-ap)*rad+(1-th)*up*.030,np.where(outer,X['edge'],fin*sf+(1-fin)*hand))
    X['s1']=(ap-f1)*rad; X['s2']=(ap-f2)*rad; X['on']=np.where(outer,0,(f>0)*ss(.40,.44,t)); X['t'],X['f'],X['up'],X['l'],X['x'],X['co']=t,f*1.,up,m.l,m.x,np.cos(ph)
    q=np.c_[m.x,m.y,m.l]; Pw,Pp,Pb=np.array([.0511,-.0210,.0880]),np.array([.0060,-.030,.0180]),np.array([.0360,.0100,.0335]); n=np.cross(Pp-Pw,Pb-Pw); n/=np.linalg.norm(n); n*=np.sign(n@(np.array([.084,-.050,.083])-Pw)); X['ring']=(q-Pw)@n
    A,B=np.array([.0523,-.0119,.1060]),np.array([.0640,-.0330,.0700]); u=np.clip(((q-A)@(B-A))/((B-A)@(B-A)),0,1); X['patch']=.0185-np.linalg.norm(q-A-u[:,None]*(B-A),axis=1)
    X['darts']=[]
    for i in range(3):
        a=(K[i]+K[i+1])/2+[0,.0085]; e=np.array([a[0]*.66-.0008,.0655+.004*(i==1)]); dr=(a-e)/np.linalg.norm(a-e); v=np.c_[m.x,m.l]-e; X['darts'].append(((v@np.array([dr[1],-dr[0]])),(v@dr),float(np.linalg.norm(a-e))))
    for j in (1,2): X[f'da{j}']=m.a-np.array([joints(i)[j] for i in range(5)])[f]
    kn=np.zeros(len(t))
    for i in range(4): kn=np.maximum(kn,G(m.x-K[i,0],.0085)*G(m.l-K[i,1]-.002,.0095)*np.clip(up*1.7,0,1)*(1-ss(.4,.7,t)*(f>0)))
    for i in range(5):
        for j,am in ((1,.95),(2,.62)): kn=np.maximum(kn,am*G(m.a-joints(i)[j],.0068)*(f==i)*ss(.30,.95,np.cos(ph)))
    X['kn']=kn; X['tip']=ss(2.35,2.95,t); X['gap']=(f>0)*np.where(outer,.25,1.)*G(ap-1.60,.62)*ss(.22,.42,t)*(1-.75*ss(1.7,2.9,t)); X['web']=(f>0)*np.where(outer,0,1)*G(t-.40,.16)*ss(-.35,.3,np.sin(ap)); X['d']=h.d
    Vs=smooth(h.S,h.V,14,.5); X['cv']=np.clip(((h.V-Vs)*h.N).sum(1)/.00042,-1.5,1.5); bv=BVH(h.V,h.F); X['ao']=.55*bv.ao(h.V+h.N*.0003,h.N,rays=64,dist=.009,bias=.0004)+.45*bv.ao(h.V+h.N*.0003,h.N,rays=64,dist=.030,bias=.0004); return X
def seams(h):
    X,m,ph=h.X,h.m,h.ph; f,t=m.f,m.t; V,F=h.V,h.F; o=({},{})
    for sd in (0,1):
        me=m.left==(sd==0); c=o[sd]
        for i in range(1,5):
            for sg in (1,-1):
                if (i,sg) in ((1,1),(4,-1)): continue
                w=me&(f==i)&(ph*sg>0)&(t>.41)&(t<3.3); c[f'back {i}{sg:+d}']=Curve(V,F,-X['s1'],w); c[f'palm {i}{sg:+d}']=Curve(V,F,-X['s2'],w)
        c['edge 4']=Curve(V,F,X['edge'],me&(m.x<-.008)&(m.l>.016)&(((f==4)&((ph<0)|(t<.2)))|(t<-.2))); c['edge 1']=Curve(V,F,X['edge'],me&(f==1)&((ph>0)|(t<.2))&(m.x>.026)&(m.l>.080)&(X['patch']<.001))
        for sg in (1,-1): c[f'thumb {sg:+d}']=Curve(V,F,X['light'],me&(X['patch']<.0005)&(((f==0)&(ph*sg>0)&(t>.80)&(t<3.3)) if sg<0 else ((f==0)&((ph>0)|(t<.8))|(f>0)&(t<-.1))&(t<3.3)&(m.x>.012)&(m.l>.012)))
        c['ring']=Curve(V,F,X['ring'],me&(X['patch']<.0005)&~((f>0)&(t>.2))&(m.l>.010)&(m.l<.115)); c['patch']=Curve(V,F,X['patch'],me&~((f>1)&(t>.1)))
        for i,(ds,al,ln) in enumerate(X['darts']): c[f'dart {i}']=Curve(V,F,ds,me&(X['up']>.15)&(al>-.002)&(al<ln+.002),iron=60)
    return o
# ---------------------------------------------------------------- painting
def rnd(k,s=0.): v=np.sin(k*12.9898+s*78.233+3.1)*43758.5453; return (v-np.floor(v)).astype(np.float32)
def stitches(c,T,d,a,on,pitch=.0036,duty=.70,w=.00036,high=.00030,seed=0.,slant=.10):
    """a row of thread along the line d=0: capsules of true length, pulled into the leather at both ends"""
    k=np.floor(a/pitch); x=(a/pitch-k-.5)*pitch; r=rnd(k,seed); L=duty*pitch*.5*(.92+.16*r); e=np.hypot(np.maximum(np.abs(x)-L+w,0),d-slant*x-(r-.5)*.00016); m=ss(w*1.30,w*.72,e)*on; c.h-=(.00030*G(d,.00085)+.00034*G(np.abs(x)-pitch/2,.00045)*G(d,.00050))*on; c.h+=high*np.sqrt(np.clip(1-(e/(w*1.25))**2,0,1))*on+.00010*np.cos(2*np.pi*a/pitch)*G(d,.0016)*on
    new=m>T['m']; T['r']=np.where(new,r,T['r']); T['m']=np.maximum(T['m'],m); T['pull']=np.maximum(T['pull'],G(d,.0011)*on)
def sew(c,K,X,T,g):
    """all seams of one hand"""
    near=np.full(c.cov.shape,9.,np.float32); patch=g('patch'); bare=ss(.0006,-.0006,patch)     # what lies under the patch of the thumb is not seen
    for j,(k,q) in enumerate(K.items()):
        d,a,e=q.at(c); kind=k.split()[0]; on=(d<8)*1.; 
        if not on.any(): continue
        if kind=='dart':      # a pinched welt, straight, that runs out towards the wrist
            i=int(k.split()[1]); al=g(f'dart{i}'); ln=X['darts'][i][2]; fd=ss(.000,.020,al)*ss(ln+.001,ln-.006,al)*on; hi=.55+.45*ss(.0,.045,al)
            c.h+=.00125*fd*hi*np.exp(-(np.abs(d)/.00105)**2.6); c.h-=.00026*fd*(G(d-.0024,.0013)+G(d+.0024,.0013)); T['ridge']=np.maximum(T['ridge'],fd*G(d,.0008)); stitches(c,T,d-.00200,a,fd*(al>.004),pitch=.0034,seed=j); near=np.minimum(near,np.abs(np.abs(d)-.0015)+(1-fd)*.004); continue
        if kind in ('back','palm'):     # turned seam: a furrow between two soft rolls, the thread shows as short bars
            en=ss(0,.003,e)*bare; c.h+=en*(.00050*G(np.abs(d)-.0017,.0011)-.00100*G(d,.00055)); stitches(c,T,d+(.00235 if kind=='back' else -.00235)*-1,a,en*on,pitch=.0034,w=.00032,high=.00024,seed=j)
        elif kind in ('edge','thumb'):  # flat seam: the light piece lies on the dark one
            en=ss(0,.003,e)*bare; c.h+=en*.00060*(ss(-.00025,.00025,d)-.5)*np.exp(-np.maximum(np.abs(d)-.0035,0)/.0022); T['cut']=np.maximum(T['cut'],en*on*ss(-.0001,.0002,d)*ss(.00085,.0005,d)); stitches(c,T,d-.0021,a,en*on,seed=j)
        elif kind=='ring': en=ss(0,.004,e)*bare; c.h+=en*(.00040*G(np.abs(d)-.0018,.0013)-.00055*G(d,.0006)); stitches(c,T,d-.0024,a,en*on,seed=j)
        elif kind=='patch': en=on; c.h+=.00085*ss(-.00022,.00022,d)*en*np.exp(-np.maximum(d-.004,0)/.006); T['cut']=np.maximum(T['cut'],en*ss(-.0001,.0002,d)*ss(.0009,.0005,d)); stitches(c,T,d-.0021,a,en,seed=j); stitches(c,T,d-.0047,a+.0018,en,seed=j+.5)
        near=np.where(en>.3,np.minimum(near,np.abs(d)),near)
    return near
def scratches(c,w,n,seed,lo=.005,hi=.026,wd=.00026):
    rg=np.random.default_rng(seed); y,x=np.nonzero(c.cov&(rg.random(c.cov.shape)<w)); im=np.zeros(c.cov.shape,np.uint8); a0=rg.uniform(0,np.pi); n=min(n,len(y))
    if not n: return im.astype(np.float32)
    for j in rg.integers(0,len(y),n):
        an=a0+rg.normal(0,.7); L=(lo+(hi-lo)*rg.random()**2.2)*c.ppm; b=rg.normal(0,.18); s=np.linspace(-.5,.5,9); p=np.stack([x[j]+L*(s*np.cos(an)-b*(s*s)*np.sin(an)),y[j]+L*(s*np.sin(an)+b*(s*s)*np.cos(an))],1); cv2.polylines(im,[np.round(p*16).astype(np.int32)],False,int(90+165*rg.random()),max(1,int(round(wd*c.ppm*(.6+1.1*rg.random())))),cv2.LINE_AA,4)
    return im.astype(np.float32)/255
def blob(c,P,R,n1,n2,soft=.0016): d=np.linalg.norm(c.C-np.asarray(P,np.float32),axis=-1)*GM.S-R*(1+.42*n1+.16*n2); return ss(soft,-soft,d),G(d,.0009)
COL=dict(back=(114,84,56),palm=(69,51,38),side=(86,63,44),patch=(60,45,34),worn=(166,139,107),dust=(146,130,106),thread=(43,34,27),mud=(112,96,76))
def WORN(o=[]):
    if not o: q=np.log(np.maximum(paint._load('Leather033C',512)[0].mean(-1),.04)); o.append((float(q.mean()),float(q.std())))
    return o[0]
def leather(h,K,sd,col=COL,seed=0):
    """one glove. sd 0 left (holds the torch: oil and soot), 1 right (works: knuckles worn to the raw leather, scratches, dried mud)"""
    X=h.X; cl={k:rgb(*v) for k,v in col.items()}
    def paint_(c):
        def g(k): return c.interp(X['darts'][int(k[4])][1] if k.startswith('dart') else X[k])[...,0]
        n1=c.noise(48,4,.55,1); n2=c.noise(230,4,.55,2); n3=c.noise(19,3,.5,3); n4=c.noise(900,3,.6,4); up,t,co,light,s1,s2,on,gap,web,kn,tip,cv,d,l=[g(k) for k in ('up','t','co','light','s1','s2','on','gap','web','kn','tip','cv','d','l')]; one=np.ones_like(c.alb)
        T=dict(m=np.zeros_like(c.h),r=np.zeros_like(c.h),pull=np.zeros_like(c.h),ridge=np.zeros_like(c.h),cut=np.zeros_like(c.h)); near=sew(c,K,X,T,g); pt=ss(-.0001,.0001,g('patch')); pm=ss(.0002,-.0002,light)*(1-pt); st=on*ss(-.0002,.0002,s1)*ss(.0002,-.0002,s2)*(1-pt); fi=np.clip(ss(.3,.5,t)*(g('f')>.5)+ss(1.,1.3,t)*(g('f')<.5),0,1); bk=np.clip(np.where(fi>.5,co,up)*1.4+.1,0,1); ins=np.clip(np.where(fi>.5,-co,-up)*1.5+.15,0,1)
        crs=np.zeros_like(c.h); wri=np.zeros_like(c.h)
        for j in (1,2):
            da=g(f'da{j}')-.0014*n1-.0006*n2; ip=ss(.30,-.30,co)*fi*(1-pt)
            for q_,(off,am) in enumerate(((-.0046,.6),(-.0002,1.),(.0044,.75),(.0086,.35),(-.0088,.30))): crs=np.maximum(crs,am*G(da-off,.00048+.00018*n2)*ip*ss(-.75,-.1,c.noise(60,2,.5,61+q_+7*j)+.25))
            wr_=np.cos(2*np.pi*(da/.0023+.55*n1+.25*n2))*G(da,.0068)*ss(.1,.7,co)*fi*ss(-.4,.3,n1+.4*n2+.2); wri=np.where(np.abs(wr_)>np.abs(wri),wr_,wri)
        c.h-=.00050*crs; c.h+=.00013*wri
        # leather: a worn scan for the pattern of the abrasion, a second one for the grain
        A=np.clip((np.log(np.maximum(c.fabric('Leather033C',1.,0.,scale=.45,off=3*sd).mean(-1),.04))-WORN()[0])/WORN()[1],-2.5,2.5); B=c.fabric('brown_leather',.55,.80,scale=.50,off=5*sd); c.slope*=(1-.55*np.maximum(pm,pt))[...,None]; po=c.cells(1500,71)[...,0]; c.h-=.00005*ss(.30,.05,po)*(.4+.6*np.maximum(pm,pt))
        alb=mix(mix(mix(cl['back']*one,cl['palm']*one,pm),cl['side']*one,st),cl['patch']*one,pt)*np.clip(B,.4,1.8); alb=alb*(1+.17*n3+.13*n1+.08*n2+.07*A)[...,None]
        # height as the light sees it: hollows and ridges out of folds and seams together
        hh=c.h+d; bad=~c.cov
        if bad.any(): iy,ix=c.fill; hh=hh[iy,ix]
        z=(hh-cv2.GaussianBlur(hh.astype(np.float32),(0,0),.0021*c.ppm))/.00030; z2=(hh-cv2.GaussianBlur(hh.astype(np.float32),(0,0),.00075*c.ppm))/.00012; hol=np.clip(-.34*z-.30*z2-.20*cv,0,1.)*(.55+.45*ins)+.55*crs; rid=np.clip(.55*z+.35*z2+.40*cv,0,1.2)
        # dry and dusty on the back, greasy inside
        du=np.clip(.30+.55*n1+.45*n3+.25*n2,0,1)*bk*(1-.5*tip); alb=mix(alb,cl['dust']*one*(1+.2*n2)[...,None],.27*du); gr=np.clip(ins*(.85+.45*n1)+.75*tip*fi*(co<.45)+.5*pt+.35*st,0,1); alb=alb*(1-.42*gr)[...,None]; ro=.80+.05*n1+.05*n2+.03*A; ro=ro-gr*(.20+.08*n1)+.05*du
        # worn to the raw leather where it bends and rubs
        ed=np.clip(rid*.75,0,1)*np.clip(.35+.65*bk,0,1); thu=(g('f')<.5)*ss(.2,.9,t)*bk; M=kn*(.86 if sd else .66)*(1-.35*thu)+.36*ed+.50*T['ridge']+.22*tip*bk*fi+.12*rid*ins; wr=ss(.58,1.02,M+.23*A+.24*n1+.12*n2)*(1-.8*gap); wr2=ss(.30,.75,M+.13*A+.18*n1)*(1-.8*gap); alb=mix(alb,alb*1.32,.75*wr2); alb=mix(alb,cl['worn']*one*(1+.10*n2+.06*n4)[...,None]*np.where(ins>.6,.62,1.)[...,None],.74*wr); ro=ro-.05*wr2+.02*wr; alb=alb*(1-.16*thu)[...,None]; ro=np.maximum(ro,.90*thu)
        # dirt in every hollow, soot between the fingers
        alb=mix(alb,A3(.016,.0115,.008)*one,np.clip(.66*hol*(.8+.5*n1),0,.72)); alb=alb*(1-np.clip(.46*G(near,.00075)+.20*G(near,.0030)*(1+.9*n1),0,.65))[...,None]; dk=np.clip(.80*gap+.85*web,0,.92); alb=alb*(1-.80*dk*(.92+.2*n2))[...,None]; alb=alb*(1-.55*ss(.036,.024,l))[...,None]; ro=ro+.07*np.clip(hol,0,1)
        # what happened to this one hand
        r=rig(); W0,X0,U0,L0=r['W'],r['L'],r['U'],r['A']; sx=np.array([1. if sd==0 else -1.,1,1]); at=lambda x,y,l_: (W0+(X0*x+U0*y+L0*l_)/GM.S)*sx
        spots=(((.020,.016,.088),.0115,.62),((-.020,.014,.066),.0065,.45),((.050,.004,.060),.0100,.60),((-.004,.012,.150),.0060,.55)) if sd==0 else (((-.022,.014,.090),.0085,.42),((.012,.016,.062),.0055,.38),((.030,.010,.140),.0065,.40))
        for i,(p,R,am) in enumerate(spots): s0,rim=blob(c,at(*p),R,c.noise(110,3,.55,20+i),n2); alb=alb*(1-am*(.72*s0+.38*rim))[...,None]; ro=ro-.17*am*s0
        q=c.cells(210,31); big=ss(.40,.05,q[...,0])*(rnd(np.floor(q[...,2]*997),sd)>(.86 if sd else .93))*ss(-.1,.35,n1+.3*n3); q=c.cells(520,37); sm=ss(.36,.10,q[...,0])*(rnd(np.floor(q[...,2]*997),sd+7)>.90)*ss(-.05,.4,c.noise(33,3,.5,44)); mu=np.clip(big+.8*sm,0,1)*(.25+.75*bk)*(1-dk); alb=mix(alb,cl['mud']*one*(1+.25*n2)[...,None],.62*mu); ro=ro+.10*mu; c.h+=.00016*mu
        sc=scratches(c,np.clip(.10*bk+.75*kn+.35*tip*bk,0,1),int((170 if sd else 100)*c.share),50+c.key+seed)*ss(-.5,.0,c.noise(420,2,.5,51)+.15); alb=mix(alb,cl['worn']*one*.92,.50*sc*(1-.65*np.maximum(pm,pt))); c.h-=.00009*sc; cut=scratches(c,np.clip(.25*ins+.10*bk,0,1),int((20 if sd else 13)*c.share+.5),90+c.key+seed,.004,.015,.00030); alb=alb*(1-.45*cut)[...,None]; c.h-=.00016*cut
        # cut edges and thread
        alb=mix(alb,cl['worn']*one*.80*(1+.25*n4)[...,None],.55*T['cut']*(1-dk)); th=cl['thread']*one*(.80+.55*T['r']+.18*n4)[...,None]; frayed=(T['r']>.90)*.55; th=mix(th,rgb(120,102,78)*one,frayed); alb=mix(alb,th*(1-.5*dk)[...,None],.94*T['m']); ro=mix(ro,.88*np.ones_like(ro),T['m'])
        c.alb=np.clip(alb,.004,.85); c.rough=np.clip(np.maximum(ro,.86*thu),.36,.95); c.cav*=np.clip(1-.50*np.clip(hol,0,1)-.45*G(near,.0009),.15,1)*(1-.80*dk); c.ao=np.clip(g('ao'),0,1)*(1-.45*ss(.036,.024,l)); c.metal[:]=0
    return paint_
# ---------------------------------------------------------------- bake: from the fine mesh onto the game mesh, both lie in the same flat pattern
def bakefine(sheet,q,h,k,painter,S,seed,ss_):
    isl=q.isl[k]; W,H=int(round(isl.w*ss_)),int(round(isl.h*ss_)); wh=np.array([W,H]); px=lambda U: isl.px(U)*(wh/np.array([isl.w,isl.h])); f=h.I==k; F=h.F[f]; U=px(h.UV[f]); t,b=raster(U/wh,W,H); cov=t>=0; y,x=np.nonzero(cov); tt=t[y,x]; bb=b[y,x].astype(np.float32); I=lambda A: np.einsum('nk,nkd->nd',bb,np.asarray(A,np.float32).reshape(len(h.V),-1)[F[tt]])
    def full(A): o=np.zeros((H,W,A.shape[1]),np.float32); o[y,x]=A; return o
    _,(iy,ix)=distance_transform_edt(~cov,return_indices=True); g=isl.inv((np.stack(np.meshgrid(np.arange(W)+.5,np.arange(H)+.5),-1))/(wh/np.array([isl.w,isl.h]))).astype(np.float32); pk=isl.ppm*ss_
    c=MCtx(u=g[...,0],v=g[...,1],P=full(I(h.V)),C=full(I(h.C)),N=full(norm(I(h.N))),ao=np.ones((H,W),np.float32),ppm=pk,R=None,seed=seed,sx=1,cov=cov,tri=t,bary=b,F=F); c.interp=lambda A: full(I(A)); c.fill=(iy,ix); c.key=int(k); c.share=cov.sum()/pk**2/.062; ou=h.OUV[f]; w=np.einsum('nk,nkd->nd',bb,ou[tt]); c.u=full(w[:,:1])[...,0]; c.v=full(w[:,1:])[...,0]; painter(c)
    hh=c.h[iy,ix]; gy,gx=np.gradient(hh); V3=h.V[F]; e1,e2=V3[:,1]-V3[:,0],V3[:,2]-V3[:,0]; d1,d2=U[:,1]-U[:,0],U[:,2]-U[:,0]; de=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]; de=np.where(np.abs(de)<1e-9,1e-9,de); Px=(e1*d2[:,1:2]-e2*d1[:,1:2])/de[:,None]; Py=(e2*d1[:,0:1]-e1*d2[:,0:1])/de[:,None]
    n0=c.N[y,x]; px_,py_=Px[tt],Py[tt]; r1=np.cross(py_,n0); r2=np.cross(n0,px_); det=(px_*r1).sum(1); det=np.where(np.abs(det)<1e-14,1e-14,det); gr=(gx[y,x][:,None]*r1+gy[y,x][:,None]*r2)/det[:,None]; d1,d2=ou[:,1]-ou[:,0],ou[:,2]-ou[:,0]; de=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0]; de=np.where(np.abs(de)<1e-13,1e-13,de); Px=(e1*d2[:,1:2]-e2*d1[:,1:2])/de[:,None]; Py=(e2*d1[:,0:1]-e1*d2[:,0:1])/de[:,None]; px_,py_=Px[tt],Py[tt]; r1=np.cross(py_,n0); r2=np.cross(n0,px_); det=(px_*r1).sum(1); det=np.where(np.abs(det)<1e-9,1e-9,det); g2=(c.slope[y,x][:,:1]*r1+c.slope[y,x][:,1:]*r2)/det[:,None]; ln=np.linalg.norm(g2,axis=1,keepdims=True); gr=gr+g2*np.minimum(1,.8/np.maximum(ln,1e-9)); ln=np.linalg.norm(gr,axis=1,keepdims=True); gr*=np.minimum(1,2.2/np.maximum(ln,1e-9)); nw=norm(n0-gr)
    m=q.I==k; FL=q.F[m]; tl,bl=raster(px(q.UV[m])/wh,W,H); low=tl>=0; _,(jy,jx)=distance_transform_edt(~low,return_indices=True); Y,X=jy[y,x],jx[y,x]; tq=tl[Y,X]; bq=bl[Y,X]; T,sg=mikk(q.V,FL,q.N,q.uv(q.UV[m],q.I[m],S)); Tt=np.einsum('nk,nkd->nd',bq,T[tq]); nn=np.einsum('nk,nkd->nd',bq,q.N[FL[tq]]); w=sg[tq,0][:,None]; B=np.cross(nn,Tt)*w; c1,c2,c3=np.cross(B,nn),np.cross(nn,Tt),np.cross(Tt,B); d=(Tt*c1).sum(1,keepdims=True); d=np.where(np.abs(d)<1e-6,1e-6,d); v=np.stack([(c1*nw).sum(1),(c2*nw).sum(1),(c3*nw).sum(1)],1)/d; v[:,2]=np.maximum(v[:,2],.12); nt=np.zeros((H,W,3),np.float32); nt[...,2]=1; nt[y,x]=norm(v)
    occ=np.clip(c.ao*(.40+.60*c.cav),0,1); sheet.put(isl,cov,c.alb,nt,np.dstack([c.metal,occ,c.rough]),ss=ss_); return c
# ---------------------------------------------------------------- strap with a small buckle
def ribbon(P,N,Q):
    """rows of points (along, across, 3) -> vertices, triangles that look along N"""
    a,b=P.shape[:2]; i=np.arange(a*b).reshape(a,b); q=np.stack([i[:-1,:-1],i[1:,:-1],i[1:,1:],i[:-1,1:]],-1).reshape(-1,4); F=np.concatenate([q[:,[0,1,2]],q[:,[0,2,3]]]); V=P.reshape(-1,3); n=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]).sum(0); return V,(F if n@N>0 else F[:,::-1]),Q.reshape(-1,2)
def strap(h,b,dens):
    m,up=h.m,(h.Nc*h.m.U).sum(1); names=skel.NAMES; VV,FF,UU,II,WW,NN=[],[],[],[],[],[]; n0=0; l0,w=.0440,.0072
    for sd in (0,1):
        me=(m.left==(sd==0))&(up>.12)&(m.l>.020)&(m.l<.070)&(m.t<.3); xy=np.c_[m.x,m.l][me]; f=LinearNDInterpolator(xy,np.c_[smooth(h.S,h.base,6),h.N][me]); mid=(np.abs(m.l-l0)<.004)&me&(up>.34); x0,x1=np.quantile(m.x[mid],[.004,.996]); q=me&(np.abs(m.l-l0)<.003)&(np.abs(h.X['ring'])<.0012)&(m.x>0); x1=float(np.median(m.x[q]))+.0012 if q.any() else x1+.004; xb=-.0045; a=.0094; bh=w+.0027
        def on(x,l,z):
            q=f(np.clip(x,x0,x1),l); bad=~np.isfinite(q).all(-1)
            if bad.any(): q=np.where(bad[...,None],np.c_[h.base,h.N][me][cKDTree(xy).query(np.stack([np.clip(x,x0,x1),l],-1))[1]],q)
            N=norm(q[...,3:]); return q[...,:3]+N*np.asarray(z)[...,None]
        up3=norm(h.N[mid].mean(0)); S_=[]
        def band(X_,Z,wd,isl,lift=.0016):
            v=np.array([-1,-1,-.86,.86,1,1.]); z=np.array([-1.6,.62,1.,1.,.62,-1.6]); x=np.repeat(X_[:,None],6,1); l=l0+v*wd[:,None]+.0010*(x/.03)**2; hgt=Z[:,None]+np.where(z<0,-.0022,z*lift); P=on(x,l,hgt); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P[:,2],axis=0),axis=1))]; c=np.cumsum(np.r_[0,.0022,.0011,wd.max()*1.72,.0011,.0022]); Q=np.stack([np.repeat(s[:,None],6,1),np.repeat(c[None],len(X_),0)],-1); S_.append((*ribbon(P,up3,Q),isl))
        xt=xb+a+.0150; X1=np.r_[np.linspace(x0,xb-a,7),np.linspace(xb-a+.004,xb+a,5),np.linspace(xb+a+.003,xt,5)]; Z=np.interp(X1,[x0,x0+.004,xb-a,xb+a-.003,xb+a+.002,xt-.003,xt],[-.0022,0,0,.0006,.0024,.0020,.0014]); wd=np.interp(X1,[x0,xt-.0052,xt-.0018,xt],[w,w,w*.62,w*.12]); band(X1,Z,wd,0)
        X2=np.linspace(xb+a-.002,x1,8); Z=np.interp(X2,[xb+a,x1-.004,x1],[0,0,-.0022]); band(X2,Z,np.full(8,w),1)
        # frame: a bent wire, its near bar lies on the strap, the far one under it
        th=np.linspace(0,2*np.pi,15)[:-1]; pp=3.4; r=(np.abs(np.cos(th))**pp+np.abs(np.sin(th))**pp)**(-1/pp); fx,fl=xb+a*np.cos(th)*r,l0+bh*np.sin(th)*r; fz=np.interp(fx,[xb-a,xb-a*.4,xb+a],[.0026,.0021,.0012]); C=on(fx,fl,fz); ta=norm(np.roll(C,-1,0)-np.roll(C,1,0)); nz=norm(on(fx,fl,fz+.001)-C); nz=norm(nz-ta*(nz*ta).sum(1,keepdims=True)); bi=np.cross(ta,nz); ps=np.linspace(0,2*np.pi,6); R=.00115; ring=C[:,None]+R*(np.cos(ps)[None,:,None]*nz[:,None]+1.15*np.sin(ps)[None,:,None]*bi[:,None]); ring=np.concatenate([ring,ring[:1]]); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(np.concatenate([C,C[:1]]),axis=0),axis=1))]; Q=np.stack([np.repeat(s[:,None],6,1),np.repeat((ps*R)[None],15,0)],-1); V,F,Q=ribbon(ring,up3,Q); fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); cc=np.repeat(np.concatenate([C,C[:1]]),6,0); F=F if ((V[F].mean(1)-cc[F].mean(1))*fn).sum()>0 else F[:,::-1]; S_.append((V,F,Q,2))
        # prong
        px=np.linspace(xb+a*.52,xb-a*1.06,5); pz=np.array([.0016,.0033,.0037,.0040,.0038]); C=on(px,np.full(5,l0),pz); ta=norm(np.gradient(C,axis=0)); nz=norm(on(px,np.full(5,l0),pz+.001)-C); bi=np.cross(ta,nz); ps=np.linspace(0,2*np.pi,6); R=np.array([.0008,.0009,.0009,.0008,.0005]); ring=C[:,None]+R[:,None,None]*(.8*np.cos(ps)[None,:,None]*nz[:,None]+np.sin(ps)[None,:,None]*bi[:,None]); Q=np.stack([np.repeat((px[0]-px)[:,None],6,1),np.repeat((ps*.0009)[None],5,0)],-1); V,F,Q=ribbon(ring,up3,Q); fn=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); cc=np.repeat(C,6,0); F=F if ((V[F].mean(1)-cc[F].mean(1))*fn).sum()>0 else F[:,::-1]; S_.append((V,F,Q,3))
        # keeper over both layers
        xk=xb+a+.0068; v=np.array([-1.16,-1.16,-1.02,0,1.02,1.16,1.16]); z=np.array([-.0020,.0030,.0043,.0046,.0043,.0030,-.0020]); x=np.stack([np.full(7,xk-.0025),np.full(7,xk-.0021),np.full(7,xk+.0021),np.full(7,xk+.0025)],0); zz=np.stack([z-.0011,z,z,z-.0011],0); P=on(x,l0+w*np.repeat(v[None],4,0),zz); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P[1],axis=0),axis=1))]; Q=np.stack([np.repeat(np.array([0,.0011,.0053,.0064])[:,None],7,1),np.repeat(s[None],4,0)],-1); S_.append((*ribbon(P,up3,Q),4))
        for V,F,Q,i in S_: VV.append(V); FF.append(F+n0); UU.append(Q[F]); II.append(np.full(len(F),i+5*sd)); o=np.zeros((len(V),len(names))); o[:,names.index(('Left','Right')[sd]+'Hand')]=1; WW.append(o); n0+=len(V)
    q=MP('strap',np.concatenate(VV),np.concatenate(FF),np.concatenate(UU),np.concatenate(WW),I=np.concatenate(II),dens=dens); return q
def strap_paint(c):
    k=c.key%5; sd=c.key//5; n1=c.noise(60,4,.55,1); n2=c.noise(420,3,.55,2); n4=c.noise(1500,2,.6,3); one=np.ones_like(c.alb); u,v=c.u,c.v; lo,hi=c.box; y0,y1=lo[1],hi[1]; x0,x1=lo[0],hi[0]
    if k in (0,1,4):
        B=c.fabric('brown_leather',.6,1.3,scale=.5,off=k+sd); col=rgb(58,40,28); c.alb=col*one*np.clip(B,.4,1.8)*(1+.22*n1+.12*n2)[...,None]; c.rough=.62+.10*n1+.06*n2; e=np.minimum(v-y0,y1-v)-.0033 if k<4 else np.minimum(v-y0,y1-v)
        if k<4:
            T=dict(m=np.zeros_like(c.h),r=np.zeros_like(c.h),pull=np.zeros_like(c.h)); stitches(c,T,e-.0017,u,np.ones_like(u)*(u<x1-.004 if k==0 else 1.),pitch=.0032,w=.00030); w=ss(.0009,.0002,np.abs(e))*ss(.35,.75,.62+.4*n1+.3*n2); c.alb=mix(c.alb,rgb(150,116,82)*one,.62*w); c.alb=mix(c.alb,rgb(104,84,60)*one*(.8+.4*T['r'])[...,None],.9*T['m']); c.h-=.00025*G(e-.0030,.0004)*0; mid=(y0+y1)/2
            if k==0:     # holes of the strap, worn dark around the one in use
                for i in range(4): xx=x1-.0085-.0068*i; d=np.hypot(u-xx,v-mid); c.alb=c.alb*(1-.9*ss(.0011,.0008,d))[...,None]; c.h-=.0009*ss(.0012,.0008,d); c.cav*=1-.8*ss(.0013,.0008,d); c.alb=c.alb*(1-.35*G(d,.0020))[...,None]
            fo=c.noise(130,2,.5,9); c.h+=.00016*fo; cr=G(c.noise(95,2,.5,12),.05)*ss(-.2,.4,n1); c.alb=c.alb*(1-.35*cr)[...,None]; c.h-=.00018*cr
        sc=scratches(c,np.full_like(u,.5),9,5+c.key,.002,.007); c.alb=mix(c.alb,rgb(150,116,82)*one,.35*sc)
    else:
        rust=ss(.30,.62,.36+.5*n1+.35*n2+.18*n4); c.alb=mix(A3(.40,.385,.36)*one*(1+.12*n2)[...,None],mix(rgb(96,56,32),rgb(58,36,24),.5+.5*n2)*one if False else rgb(84,51,31)*one*(1+.3*n2)[...,None],.85*rust); c.metal=1-.92*rust; c.rough=np.clip(.46+.10*n2+.32*rust+.05*n4,.3,.95); c.h-=.00006*rust+.00004*n4; c.alb=c.alb*(1-.25*ss(.2,.6,n1))[...,None]
# ---------------------------------------------------------------- the parts for make.py
TRI=8332
def parts(cid,b,T,H):
    """hands and strap of the first person arms, with their own way of baking"""
    from person import arm_weights; names=skel.NAMES
    h=build(cid,b,T,H); h.X=fields(h); h.K=None if 'fine' not in H else ({},{}); X=h.X; X['ph_']=h.ph; X['hem']=H['hem'](h.m,H['lims']) if H.get('lims') is not None else np.full(len(h.V),.03); H=dict(H,strap=H.get('strap',0 if 'fine' in H else 1)); keep=np.clip(.30+.45*X['kn']+.35*X['tip']+.40*np.clip(np.abs(X['cv']),0,1)*(X['up']>-.2)+.25*(h.m.f==0)*(h.m.t>.8)+(1.5*G(X['hem'],.0045) if H.get('lims') is not None else 0.),0,2)
    vi,F,UV,I=coarse(h,h.ids,h.UV0,h.I0,H.get('tri',TRI),keep*3); W=h.W[vi]; W=W if W.shape[1]==len(names) else W[:,:len(names)]; V=h.V[vi]; q=MP('hands',V,F,UV,arm_weights(b,V,W,names),I=I,N=h.N[vi],dens=H.get('dens',2.2)); q.fine=h; np.savez(f'{DH_WORK}/people/glab/coord_{cid}.npz',V=h.V.astype(np.float32),f=h.m.f,t=h.m.t,co=np.cos(h.ph),up=X['up'],l=h.m.l); print('  fine',len(h.F),'triangles, game',len(F),'scale %.3f'%GM.S)
    def bake(s,sheet,S,seed):
        h.K=h.K or seams(h); ssv=float(os.environ.get('SS','2'))
        for k in q.isl: sd=int(k)//12; bakefine(sheet,q,h,k,H['fine'](h,sd,H['look']) if 'fine' in H else leather(h,h.K[sd],sd,H.get('col',COL)),S,seed+17*sd,ssv)
    o=[(q,dict(bake=bake))]
    if H.get('strap',1):
        s=strap(h,b,2.0); s.W=arm_weights(b,s.V,s.W,names)
        def sbake(p,sheet,S,seed):
            ao=lambda P,N: p.bvh.ao(P+N*.0004,N,rays=48,dist=.012,bias=.0006)
            for k in s.isl: i=s.isl[k]; bakemesh(sheet,s,k,strap_paint,S,seed=seed+int(k),ao=ao,extra=dict(key=int(k),box=(i.lo,i.hi)))
        o.append((s,dict(bake=sbake)))
    return o
