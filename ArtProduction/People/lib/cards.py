# hair and beard made of cards: geometry and painted strands
import numpy as np, cv2
from meshpart import MP, norm
from paint import mix
def cards(name,P,N,D,L,w,strip,sw,sl,W,segs=3,lift=.35,drop=1.2,curl=.25,spin=35,taper=.75,centre=None,seed=0,embed=.0025,surf=None,tear=.012,Nw=.8,dens=1.,frac=1.,bend=None):
    """P roots, N skin normals, D directions, L lengths, w widths, strip numbers, sw/sl width and length of one painted strip (m). frac<1 keeps part of the cards, wider"""
    rg=np.random.default_rng(seed); n=len(P); k=np.sort(rg.permutation(n)[:max(1,int(n*frac))]) if frac<1 else np.arange(n); P,N,D,L,w,strip,W=[np.asarray(a)[k] for a in (P,N,D,L,w,strip,W)]; w=w/np.sqrt(frac)*(1 if frac==1 else 1.12); n=len(P); d=norm(norm(D)+N*lift+(rg.random((n,3))-.5)*curl); Q=[P-N*embed]; st=(L/segs)[:,None]; bad=np.zeros(n,bool)
    for i in range(segs):
        d=norm(d+np.array([0,0,-1.])*drop/segs+(rg.random((n,3))-.5)*curl*.6+(0 if bend is None else bend(Q[-1])/segs)); q=Q[-1]+d*st
        if surf is not None: q0=q; q=surf(q); bad|=np.linalg.norm(q-q0,axis=1)>tear
        Q.append(q)
    g=~bad; Q=np.stack(Q,1)[g]; N,L,w,strip,W=N[g],L[g],w[g],strip[g],W[g]; n=len(Q); T=np.gradient(Q,axis=1); T/=np.linalg.norm(T,axis=-1,keepdims=True); an=np.radians((rg.random(n)*2-1)*spin); s0=np.cross(T,N[:,None]); s0/=np.maximum(np.linalg.norm(s0,axis=-1,keepdims=True),1e-9); b=np.cross(s0,T); S=s0*np.cos(an)[:,None,None]+b*np.sin(an)[:,None,None]
    f=np.linspace(0,1,segs+1); ww=w[:,None]*np.where(f<.35,.75+.25*f/.35,1-(1-taper)*(f-.35)/.65)[None]; A,B=Q-S*ww[...,None]/2,Q+S*ww[...,None]/2; V=np.stack([A,B],2).reshape(-1,3); c=np.asarray(centre,float) if centre is not None else None
    n0=np.repeat(N[:,None],segs+1,1) if c is None else norm(norm(Q-c)*.6+N[:,None]*.4); nn=norm(n0*Nw+b*(1-Nw)); NN=np.stack([norm(nn-S*.45),norm(nn+S*.45)],2).reshape(-1,3); I=np.arange(n*(segs+1)*2).reshape(n,segs+1,2); a,bq,cq,dq=I[:,:-1,0],I[:,:-1,1],I[:,1:,1],I[:,1:,0]; F=np.concatenate([np.stack([a,bq,cq],-1).reshape(-1,3),np.stack([a,cq,dq],-1).reshape(-1,3)])
    v0=np.maximum(sl-L,0); vv=v0[:,None]+(sl-v0)[:,None]*f[None]; e=sw*.04; U=np.stack([np.stack([np.repeat((strip*sw+e)[:,None],segs+1,1),vv],-1),np.stack([np.repeat((strip*sw+sw-e)[:,None],segs+1,1),vv],-1)],2).reshape(-1,2); ff=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); flip=(ff*NN[F].mean(1)).sum(1)<0; F=np.where(flip[:,None],F[:,[0,2,1]],F)
    return MP(name,V,F,U[F],np.repeat(W,(segs+1)*2,0),N=NN,dens=dens)
def strands(sheet,isl,ns,sw,sl,cols,seed=0,n=70,ss=4,wid=.00042,clump=.55,wave=.0016,short=.45,rough=.55,root=.45,fuzz=0,pw=1.6,ragged=0.):
    """paints ns strips of hair, root at the bottom; cols: (dark,light) linear"""
    H,W=isl.h*ss,isl.w*ss; k=isl.ppm*ss; rg=np.random.default_rng(seed); ID=np.zeros((H,W),np.int32); AT=[[0,.5,0]]; VV=np.linspace(0,1,24)
    for j in range(ns):
        o=rg.random(n); order=np.argsort(o)
        for q in range(n):
            x0=(rg.random()*.86+.07)*sw; tip=sw*(.5+(rg.random()-.5)*.5); l=1-short*rg.random()**pw; g=rg.random()*6.28; am=wave*(.4+rg.random()); cl=clump*(.6+.8*rg.random()); x=x0+(tip-x0)*cl*VV**1.7+am*np.sin(VV*(4+5*rg.random())+g)*VV+rg.standard_normal()*fuzz*VV**2*sw; y0=ragged*rg.random()*sl; y=y0+VV*max(l*sl-y0,.12*sl); R=np.c_[np.clip(x,.0004,sw-.0004)+j*sw,y]; p=isl.px(R)*ss; AT.append([rg.random(),rg.random(),(rg.random()-.5)*1.3]); i=len(AT)-1; a=int(.72*len(p)); w1=max(1,int(round(wid*k*(.7+.7*rg.random())))); cv2.polylines(ID,[np.round(p[:a+1]*8).astype(np.int32)],False,i,w1,cv2.LINE_8,3); cv2.polylines(ID,[np.round(p[a:]*8).astype(np.int32)],False,i,max(1,w1*2//3),cv2.LINE_8,3)
    AT=np.array(AT,np.float32); R=isl.inv((np.stack(np.meshgrid(np.arange(W)+.5,np.arange(H)+.5),-1))/ss); v=np.clip(R[...,1]/sl,0,1).astype(np.float32); t=AT[ID,0]; c=np.asarray(cols[0],np.float32)*(1-t[...,None])+np.asarray(cols[1],np.float32)*t[...,None]; c=c*(.75+.5*AT[ID,1])[...,None]*(root+(1-root)*np.minimum(1,v*1.6))[...,None]; m=np.asarray(cols[0],np.float32)*.6+np.asarray(cols[1],np.float32)*.3; c=np.where((ID>0)[...,None],c,m*(root+(1-root)*v)[...,None]); nx=AT[ID,2]*(ID>0); nt=np.dstack([nx if not isl.r else 0*nx,0*nx if not isl.r else nx,np.ones_like(nx)]); nt/=np.linalg.norm(nt,axis=-1,keepdims=True)
    al=np.clip(cv2.GaussianBlur((ID>0).astype(np.float32),(0,0),.6*ss)*1.75,0,1); sheet.put(isl,np.ones((H,W),bool),c.astype(np.float32),nt.astype(np.float32),np.dstack([0*v,.55+.45*v,np.full_like(v,rough)]).astype(np.float32),alpha=al,ss=ss)
def sweep(Q,N,r,sides,flat=.72,cap=True):
    """tube along Q with radii r: vertices, triangles, flat coordinates (around, along) and normals"""
    n=len(Q); T=np.gradient(Q,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); S=norm(np.cross(T,N)); M=np.cross(S,T); a=np.arange(sides+1)/sides*2*np.pi; d=S[:,None]*np.cos(a)[None,:,None]+M[:,None]*(flat*np.sin(a))[None,:,None]; V=Q[:,None]+d*np.asarray(r)[:,None,None]; NN=norm(S[:,None]*np.cos(a)[None,:,None]*flat+M[:,None]*np.sin(a)[None,:,None]); l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))]; U=np.stack([np.repeat((a/(2*np.pi))[None],n,0),np.repeat(l[:,None],sides+1,1)],-1); I=np.arange(n*(sides+1)).reshape(n,sides+1); A,B,C,D=I[:-1,:-1],I[:-1,1:],I[1:,1:],I[1:,:-1]; F=np.concatenate([np.stack([A,B,C],-1).reshape(-1,3),np.stack([A,C,D],-1).reshape(-1,3)]); V,NN,U=V.reshape(-1,3),NN.reshape(-1,3),U.reshape(-1,2); f=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); s=(f*NN[F].mean(1)).sum()<0; return V,(F[:,[0,2,1]] if s else F),U,NN
def braid(name,Q,N,W,rad=.0085,wide=.0105,deep=.0062,pitch=.052,sides=(5,4,3),step=(.0095,.016,.032),dens=1.2,taper=(.92,.62),tie=.010):
    """three strands along Q (dense points, N outward, W weights per point); all strands share one painted island; the last ring is the tie"""
    l=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))]; L=l[-1]; I=lambda A,x: np.stack([np.interp(x,l,A[:,k]) for k in range(A.shape[1])],1); lv=[]
    for sd,st in zip(sides,step):
        x=np.linspace(0,L,max(6,int(L/st))); q,n,w=I(Q,x),norm(I(N,x)),I(W,x); T=norm(np.gradient(q,axis=0)); S=norm(np.cross(T,n)); n=np.cross(S,T); g=np.interp(x,[0,L*.12,L],[.85,taper[0]*1.05,taper[1]]); V=[];F=[];U=[];M=[];X=[]; k=0
        for j in range(3):
            a=x/pitch*2*np.pi+j*2*np.pi/3; c=q+S*(wide*g*np.sin(a))[:,None]+n*(deep*g*np.sin(2*a))[:,None]; v,f,u,m=sweep(c,n,rad*g,sd); V.append(v); F.append(f+k); U.append(u*[2*np.pi*rad,1]); M.append(m); X.append(np.repeat(w,sd+1,0)); k+=len(v)
        V,F,U,M,X=[np.concatenate(a) for a in (V,F,U,M,X)]; lv.append((V,F,U[F],X,M,np.zeros(len(F),int)))
    p=MP(name,*lv[0][:3],lv[0][3],N=lv[0][4],dens=dens); p.bake=np.arange(len(p.F))<len(p.F)//3; p.lods=[lv[1],lv[2]]; return p
def braidpaint(cols,seed=1,rough=.5):
    from geo import fbm
    def f(c):
        w=c.u.max()+1e-6; a=c.u/w*2*np.pi; X=lambda k,q,s: fbm(np.stack([np.cos(a)*k,np.sin(a)*k,c.v*q],-1).reshape(-1,3).astype(np.float32),1.,4,.62,seed+s).reshape(c.u.shape)
        h1=X(9,14,1); h2=X(30,22,2); t=np.clip(.45+.8*h1+.55*h2,0,1); c.alb=(np.asarray(cols[0],np.float32)*(1-t[...,None])+np.asarray(cols[1],np.float32)*t[...,None])*(.8+.5*np.clip(.5+h2,0,1))[...,None]; c.h+=.0009*h1+.0005*h2; c.cav*=np.clip(.72+.6*h1+.35*h2,.3,1); c.rough=np.full_like(c.u,rough)-.06*h1
    return f
