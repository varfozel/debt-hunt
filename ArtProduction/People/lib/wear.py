# garments: pattern drafting from body measures, first guess in 3D, draping in stages
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import numpy as np, time
from geo import Cloth, SDF, vnormals, fbm
from panels import Curve, bez, tfi, Grid, Garment
from body import unit
def ss(a,b,x): t=np.clip((np.asarray(x,float)-a)/(b-a),0,1); return t*t*(3-2*t)
class Meas:
    def __init__(s,b,sdf):
        s.b,s.s=b,sdf; J=b.J; s.J=J; S=J['LeftUpperArm']; s.sh=S
        t=sdf.march([[S[0]-.012,S[1],S[2]]],[[0,0,-1]],0,.4)[0]; s.zpit=S[2]-t
        s.yn=J['Neck'][1]; s.zn=J['Neck'][2]
    def yc(s,z): return float(np.interp(z,[s.J['Hips'][2]-.1,s.J['Hips'][2],s.J['Spine'][2],s.J['UpperChest'][2],s.J['Neck'][2]],[s.J['Hips'][1]+.015,s.J['Hips'][1]+.015,s.J['Spine'][1]-.01,s.J['UpperChest'][1]-.02,s.J['Neck'][1]]))
    def rad(s,z,ph,off=0.,mx=.6): # first exit from the trunk at height z, angle ph from the front towards +x
        ph=np.asarray(ph,float); O=np.tile([0,s.yc(z),z],(len(ph),1)); D=np.stack([np.sin(ph),-np.cos(ph),0*ph],1); r=s.s.march(O,D,off,mx); return np.where(np.isnan(r),mx,r)
    def ring(s,z,ph,off=0.,lim=True):
        r=s.rad(z,ph,off)
        if z<s.J['LeftUpperLeg'][2]-.06:   # below the crotch: last way out, so both legs are inside
            O=np.tile([0,s.yc(z),z],(len(ph),1)); q=s.s.march(O,np.stack([np.sin(ph),-np.cos(ph),0*np.asarray(ph)],1),off,s.legw(z),inward=True); r=np.where(np.isnan(q),r if q is None else np.nan,q); k=np.isfinite(r); r=np.interp(ph,np.asarray(ph)[k],r[k],period=2*np.pi) if k.any() else s.rad(z,ph,off)
        if lim and z>s.zpit-.13: r=np.minimum(r,s.rad(s.zpit-.13,ph,off)+.012+.10*np.clip(np.abs(np.cos(ph)),0,1)**2)   # stay between trunk and arm
        return np.stack([r*np.sin(ph),s.yc(z)-r*np.cos(ph),np.full(len(ph),z)],1)
    def legw(s,z): return min(.36,abs(s.J['LeftHand'][0])-.09)
    def girth(s,z,off=0.):
        from scipy.spatial import ConvexHull
        p=s.ring(z,np.linspace(0,2*np.pi,73)[:-1],off)[:,:2]; h=ConvexHull(p); return h.area
    def limb(s,a,b,t,off=0.,n=36): # girth of a limb at fraction t between joints
        A,B=s.J[a],s.J[b]; c=A+(B-A)*t; d=unit(B-A); u=unit(np.cross(d,[0,1,.1])); v=np.cross(d,u); an=np.linspace(0,2*np.pi,n+1)[:-1]; D=np.cos(an)[:,None]*u+np.sin(an)[:,None]*v; r=s.s.march(np.tile(c,(n,1)),D,off,.35); p=c+D*r[:,None]; return np.linalg.norm(np.roll(p,-1,0)-p,axis=1).sum()
def top(b,sdf,ease=.24,hem=.80,flare=.02,drop=.045,cap=.13,bic=.13,cuff=.30,sleeve=.05,open_=0.,neckw=.0,neckf=.085,neckb=.022,shw=.015,off=.02,nf=2,nsd=2,nb=3,na=3,ncv=4,hemf=None,slope=.32,frontlen=.012,backlen=.0,overlap=0.,waist=0.,armw=None,zipto=0):
    """jacket body: fronts, backs, sleeves. hem: height of the lower edge above the ground"""
    M=Meas(b,sdf); J=b.J; za=M.zpit-drop; zh=hem; Sx=abs(J['LeftUpperArm'][0])+shw; ch=M.girth(min(za,M.zpit-.05)); hip=max(M.girth(max(zh,J['LeftUpperLeg'][2]-.02)),M.girth(J['Hips'][2]-.03)) if zh<J['Hips'][2] else M.girth(zh)
    g=max(ch+ease,hip+ease*.55 if zh<J['Hips'][2] else 0); Wa=g/4; Wh=max(g,hip+ease*.6)/4+flare
    # neck: ring at the neck base
    nb0=J['Neck']; zs=nb0[2]+np.linspace(0,.075,26); rn=np.array([sdf.march([[0,nb0[1],q]],[[1,0,0]],0.,.25)[0] for q in zs]); kn=int(np.nanargmin(rn)); Nw=float(rn[kn])+.018+neckw   # narrowest place of the neck
    o=np.array([[Nw,nb0[1]+.004,zs[kn]-k*.002] for k in range(120)]); v=sdf(o); znp=o[np.argmax(v<off*.6)][2]
    tip=np.array([Sx,J['LeftUpperArm'][1]+.004,0]); o=np.array([[tip[0],tip[1],J['LeftUpperArm'][2]+.2-k*.002] for k in range(200)]); tip[2]=o[np.argmax(sdf(o)<off*.6)][2]
    # armhole: loop on the body around the shoulder joint, in the plane of shoulder point and armpit
    S_=J['LeftUpperArm']; pit0=np.array([S_[0]-.012,S_[1],M.zpit]); C_=.5*(tip+pit0); C_[2]=min(C_[2],S_[2]+.01); e1=unit(tip-C_); e1b=unit(pit0-C_)
    def half(sy,n=60):
        a=np.linspace(0,np.pi,n); D=np.stack([np.clip(np.cos(q),0,1)*e1+np.clip(-np.cos(q),0,1)*e1b+np.sin(q)*np.array([0,sy,0]) for q in a]); r=sdf.march(np.tile(C_,(n,1)),D,off+.004,.3); k=np.isfinite(r); r=np.interp(a,a[k],r[k]); r=np.convolve(np.pad(r,4,mode='edge'),np.ones(9)/9,'valid'); return (C_+unit_(D)*r[:,None])[::-1]
    unit_=lambda q: q/np.linalg.norm(q,axis=1,keepdims=True)
    AF,AB=half(-1),half(1); pit1=.5*(AF[0]+AB[0]); tip=.5*(AF[-1]+AB[-1]); AF[0]=AB[0]=pit1; AF[-1]=AB[-1]=tip
    def side(P,u,z): w=(ss(.62,1,np.asarray(u))*ss(za-.16,za,z))[:,None]; return P*(1-w)+pit1*w
    H1=za-zh; Hn=znp-zh; Dn=slope*(Sx-Nw); Hs=Hn-Dn; 
    def front(sgn):
        fl=frontlen; ov=overlap
        cf=Curve((nb,[[-ov,0],[-ov,H1+fl]]),(na,[[-ov,H1+fl],[-ov,Hn-neckf+fl]])); nk=bez([-ov,Hn-neckf+fl],[Nw*.62,Hn-neckf+fl],[Nw,Hn-neckf*.55+fl],[Nw,Hn+fl]); tp=Curve((nf,nk),(nsd,[[Nw,Hn+fl],[Sx,Hs+fl]])); D=Hs-H1
        rt=Curve((nb,[[Wh,0],[Wa,H1]] if not waist else bez([Wh,0],[Wh-waist*.5,H1*.35],[Wa-waist,H1*.62],[Wa,H1])),(na,bez([Wa,H1],[Wa-.055,H1+.002],[Sx-.022,H1+D*.36],[Sx,Hs+fl]))); bt=Curve((nf+nsd,[[-ov,0],[Wh,0]]))
        rest=lambda s,t: tfi(bt,tp,cf,rt,s,t)*np.array([sgn,1])
        def init(s,t):
            z=np.interp(t,[0,nb],[zh,za]); ph=s/(nf+nsd)*np.pi/2; P=np.zeros((len(s),len(t),3))
            for j,tt in enumerate(t):
                if tt<=nb+1e-9: P[:,j]=side(M.ring(z[j],ph,off+.004),ph/(np.pi/2),z[j])
            up=t>nb+1e-9
            if up.any():
                r0=side(M.ring(za,np.linspace(0,np.pi/2,60),off+.004),np.linspace(0,1,60),za); neck=bez([0,nb0[1]-.075,nb0[2]-.045],[Nw*.7,nb0[1]-.07,nb0[2]-.03],[Nw*1.1,nb0[1]-.035,znp-.02],[Nw,nb0[1]+.004,znp]); shd=np.array([[Nw,nb0[1]+.004,znp],tip]); pit=r0[-1]; arm=AF
                cfz=np.linspace(za,nb0[2]-.045,30); cfl=np.array([M.ring(q,np.array([0.]),off+.004)[0] for q in cfz]); cfl[-1]=neck[0]
                Q=tfi(Curve((nf+nsd,r0)),Curve((nf,neck),(nsd,shd)),Curve((na,cfl)),Curve((na,arm)),s,t[up]-nb); P[:,up]=Q
            P[...,0]*=sgn; return P
        return rest,init
    def back(sgn):
        bl=backlen; cb=Curve((nb,[[0,0],[0,H1+bl]]),(na,[[0,H1+bl],[0,Hn-neckb+bl]])); nk=bez([0,Hn-neckb+bl],[Nw*.6,Hn-neckb+bl],[Nw*.92,Hn-neckb*.6+bl],[Nw,Hn+bl]); tp=Curve((nf,nk),(nsd,[[Nw,Hn+bl],[Sx,Hs+bl]])); D=Hs-H1
        rt=Curve((nb,[[Wh,0],[Wa,H1]] if not waist else bez([Wh,0],[Wh-waist*.5,H1*.35],[Wa-waist,H1*.62],[Wa,H1])),(na,bez([Wa,H1],[Wa-.045,H1+.002],[Sx-.008,H1+D*.32],[Sx,Hs+bl]))); bt=Curve((nf+nsd,[[0,0],[Wh,0]]))
        rest=lambda s,t: tfi(bt,tp,cb,rt,s,t)*np.array([sgn,1])
        def init(s,t):
            z=np.interp(t,[0,nb],[zh,za]); ph=np.pi-s/(nf+nsd)*np.pi/2; P=np.zeros((len(s),len(t),3))
            for j,tt in enumerate(t):
                if tt<=nb+1e-9: P[:,j]=side(M.ring(z[j],ph,off+.004),(np.pi-ph)/(np.pi/2),z[j])
            up=t>nb+1e-9
            if up.any():
                r0=side(M.ring(za,np.linspace(np.pi,np.pi/2,60),off+.004),np.linspace(0,1,60),za); nbk=np.array([0,nb0[1]+.075,nb0[2]+.035]); neck=bez(nbk,nbk+[Nw*.6,0,0],[Nw*1.05,nb0[1]+.045,znp+.005],[Nw,nb0[1]+.004,znp]); shd=np.array([[Nw,nb0[1]+.004,znp],tip]); pit=r0[-1]; arm=AB
                cz=np.linspace(za,nbk[2],30); cl=np.array([M.ring(q,np.array([np.pi]),off+.004)[0] for q in cz]); cl[-1]=nbk
                P[:,up]=tfi(Curve((nf+nsd,r0)),Curve((nf,neck),(nsd,shd)),Curve((na,cl)),Curve((na,arm)),s,t[up]-nb)
            P[...,0]*=sgn; return P
        return rest,init
    G=Garment('top'); cu=nf+nsd; cv=nb+na; G.nb,G.cvb,G.cub=nb,cv,cu
    fl,fli=front(1); fr,fri=front(-1); bl,bli=back(1); br,bri=back(-1)
    FL=G.add(Grid('FL',cu,cv,fl,fli)); FR=G.add(Grid('FR',cu,cv,fr,fri,flip=1)); BL=G.add(Grid('BL',cu,cv,bl,bli,flip=1)); BR=G.add(Grid('BR',cu,cv,br,bri))
    # sleeves: cap fitted to the armhole length
    ah=[]; 
    for r in (bl,fl): q=r(np.array([cu*1.]),nb+np.linspace(0,na,200))[0]; ah.append(np.linalg.norm(np.diff(q,axis=0),axis=1).sum())
    A=sum(ah); bg=M.limb('LeftUpperArm','LeftLowerArm',.3); L=np.linalg.norm(J['LeftLowerArm']-J['LeftUpperArm'])+np.linalg.norm(J['LeftHand']-J['LeftLowerArm']); Ls=L+sleeve
    def capc(w,h):
        hw=w/2; bk=bez([-hw,-h],[-hw*.62,-h+.004],[-hw*.52,-.004],[0,0]); fr_=bez([0,0],[hw*.42,-.0],[hw*.50,-h+.002],[hw,-h]); return bk,fr_
    ln=lambda c: np.linalg.norm(np.diff(c,axis=0),axis=1).sum()
    lo,hi=.2,.9
    for _ in range(40):
        w=(lo+hi)/2; k=capc(w,cap); l=ln(k[0])+ln(k[1])
        if l<A*1.025: lo=w
        else: hi=w
    Wb=w; bk,fr_=capc(Wb,cap); bk=bk+[0,Ls]; fr_=fr_+[0,Ls]; 
    print(f'  top: chest {ch:.3f} hip {hip:.3f} jacket {g:.3f} pit {M.zpit:.3f} za {za:.3f} armhole {A:.3f} biceps {bg:.3f} sleeve width {Wb:.3f} length {Ls:.3f} Hn {Hn:.3f} Hs {Hs:.3f} H1 {H1:.3f}')
    G.meta=dict(Wb=Wb,Ls=Ls,Hn=Hn,H1=H1,Hs=Hs,Wa=Wa,Wh=Wh,Nw=Nw,Sx=Sx,cap=cap,zh=zh,za=za,znp=znp,tip=tip,cuff=cuff)
    def sleeve_(sgn):
        T=Curve((na,bk),(na,fr_)); cw=cuff/2; B=Curve((2*na,[[-cw,0],[cw,0]])); Lc=Curve((ncv,[[-cw,0],[-Wb/2,Ls-cap]])); Rc=Curve((ncv,[[cw,0],[Wb/2,Ls-cap]]))
        rest=lambda s,t: tfi(B,T,Lc,Rc,s,t)*np.array([sgn,1])
        S,E,H=[J['Left'+k].copy() for k in('UpperArm','LowerArm','Hand')]; 
        def init(s,t):
            v=t/ncv; path=np.array([H+(H-E)*.10,H,E,S]); d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(path,axis=0),axis=1))]; q=np.linspace(0,1,40); from scipy.interpolate import PchipInterpolator
            pc=PchipInterpolator(d/d[-1],path); P=np.zeros((len(s),len(t),3)); th=s/(2*na)*2*np.pi; r0=pit1
            a1=AB; a2=AF[::-1]; ar=Curve((na,a1),(na,a2))(s)
            for j,x in enumerate(v):
                c=pc(x); ax=unit(pc(min(1,x+.02))-pc(max(0,x-.02))); o=np.array([1.,0,.35]); o=unit(o-ax*(o@ax)); f=np.cross(ax,o); f=f if f[1]>0 else -f; w=cuff+(Wb-cuff)*min(1,x/.8); r=w/(2*np.pi)*1.02
                D=-np.cos(th)[:,None]*o+np.sin(th)[:,None]*f; P[:,j]=c+D*r; k=ss(.55,1,x); P[:,j]=P[:,j]*(1-k)+ar*k
            P[...,0]*=sgn; return P
        return rest,init
    sl,sli=sleeve_(1); sr,sri=sleeve_(-1); SL=G.add(Grid('SL',2*na,ncv,sl,sli,flip=1)); SR=G.add(Grid('SR',2*na,ncv,sr,sri))
    for a,q in (('L',SL),('R',SR)):
        F,Bk=(FL,BL) if a=='L' else (FR,BR); G.weld(F,'R',Bk,'R',(0,nb),(0,nb)); G.weld(F,'T',Bk,'T',(nf,cu),(nf,cu)); G.weld(q,'L',q,'R'); G.weld(q,'T',Bk,'R',(0,na),(nb,cv)); G.weld(q,'T',F,'R',(na,2*na),(nb,cv),rev=True)
    G.weld(BL,'L',BR,'L')
    if open_ is not None and not overlap: G.weld(FL,'L',FR,'L',(0,None),(0,None)) if open_==0 else None
    if open_ and zipto: G.weld(FL,'L',FR,'L',(0,zipto),(0,zipto))
    return G
def pitthin(th,G,k=.3,r=.10):
    # cloth lies closer to the body in the armpit, where trunk and arm leave little room
    nb,cv,cu=G.nb,G.cvb,G.cub
    def f(g,s,t):
        S,T=np.meshgrid(s,t,indexing='ij'); d=np.ones_like(S)*9
        if g.name in('FL','FR','BL','BR'): d=np.hypot((S-cu)/cu*1.1,(T-nb)/cv*1.6)
        elif g.name in('SL','SR'): d=np.hypot(np.minimum(S,g.cu-S)/g.cu*2.2,(T-g.cv)/g.cv*1.3)
        return th*(k+(1-k)*ss(.12,.62,d))
    return f
def foldrest(G,m,c,names,keep=.92):
    """parts that are pressed into their first shape (turned collars, cuffs): the bend of the first guess becomes the rest shape"""
    if not names: return
    x=c.x; c.x=np.asarray(G.first(m),np.float32); c.crease(keep); k=G.field(m,lambda g,s,t: np.full((len(s),len(t)),float(g.name.startswith(tuple(names)))))>.4; ok=k[c.b[:,:4]].all(1); c.b0=np.where(ok,c.b0,0).astype(np.float32); c.x=x
def drape(G,sdfs,levels=(2,3,4),fab=None,frames=(60,50,50),sub=(14,14,16),thick=.02,band=None,mu=.35,kbfield=None,ksfield=None,seed=1,noise=.004,hook=None,dself=None,damp=(3,2.5,3),verbose=True,start=None,tgt=None,gz=None,l2=None,track=None,pin=None,fold=()):
    fab=fab or dict(rho=.55,ks=8e3,kd=5e2,kb=3e-4); X=start; m0=None
    for i,l in enumerate(levels):
        t=time.time(); m=G.mesh(l); X=G.first(m) if m0 is None and X is None else (G.refine(m0,X,m) if m0 is not None else X)
        kbv=None if kbfield is None else G.field(m,kbfield); ksv=None if ksfield is None else G.field(m,ksfield)
        fb=dict(fab); fb['kb']=fab['kb']*(1 if gz is None else gz[i]/-9.81)   # weaker gravity with equally weaker bending: same folds, less false stretch
        c=Cloth(m['nv'],m['F'],m['R'],m['D'],kbv=kbv,ksv=ksv,**fb); th=thick if np.isscalar(thick) else G.field(m,thick); X=sdfs[0].push(X,np.broadcast_to(th,(len(X),))*1.02,10)
        if i==0 and noise: X=X+np.stack([fbm(X+k*7.1,9,3,.5,seed+k) for k in range(3)],1)*noise
        c.x=X; ds=0; foldrest(G,m,c,fold)
        if dself is not None: ds=dself[i]
        e=np.linalg.norm(X[c.E0[:,0]]-X[c.E0[:,1]],axis=1)/c.L0; n0=(e.min(),np.median(e),e.max()); bd=None if band is None else G.field(m,band); kw={}
        if tgt is not None: kw=tgt(G,m,X)
        if track is not None and track[i]>0 and 'tgt' not in kw: kw=dict(tgt=X.copy(),tk=track[i])
        if hook is not None: hook(G,m,c,i)
        if pin is not None: kw['pin']=np.nonzero(G.field(m,pin)>.5)[0]
        r=c.run(sdfs,frames=frames[i],sub=sub[i],thick=th,band=bd,mu=mu,dself=ds,damp=damp[i],g=-9.81 if gz is None else gz[i],mus=.1 if ds else 0,**kw); X=c.x.astype(float); e=np.linalg.norm(X[c.E0[:,0]]-X[c.E0[:,1]],axis=1)/c.L0; m0=m
        if verbose: print(f'  {G.name} L{l} nv {m["nv"]} tri {len(m["F"])} colours {len(c.eco)-1}/{len(c.bco)-1} start stretch {n0[0]:.2f}/{n0[1]:.2f}/{n0[2]:.2f} end {np.percentile(e,1):.3f}/{np.median(e):.3f}/{np.percentile(e,99):.3f} rms v {r:.3f}  inside {(sdfs[0](X)<0).sum()}  {time.time()-t:.1f}s',flush=True)
    return m0,X

def bodyweights(b,m,X,smooth=12,only=None,bv={}):
    # skin weights of a garment: nearest body point, then smoothed over the cloth
    from geo import BVH, tri
    k=(b.id,only); 
    if k not in bv: F=tri(b.Fb); F=F if only is None else F[only(b)[F].all(1)]; bv[k]=(BVH(b.P,F),F)
    B,F=bv[k]; t,w,d=B.near(X); W=(b.W[F[t]]*w[...,None]).sum(1)
    from scipy.sparse import coo_matrix,diags
    e=np.concatenate([m['F'][:,[0,1]],m['F'][:,[1,2]],m['F'][:,[2,0]]]); n=m['nv']; A=coo_matrix((np.ones(len(e)*2),(np.r_[e[:,0],e[:,1]],np.r_[e[:,1],e[:,0]])),shape=(n,n)).tocsr(); A.data[:]=1; S=diags(1/np.maximum(np.asarray(A.sum(1)).ravel(),1))@A
    for _ in range(smooth): W=.5*W+.5*(S@W)
    return W/W.sum(1,keepdims=True)
def wearmove(G,m,X,b,sdfs,seq,fab,thick=.018,dself=.0055,sub=20,mu=.45,damp=2.,keep=(.35,),W=None,kbfield=None,band=None,verbose=True,gz=-9.81,settle=40,pin=None,fold=()):
    """seq: list of (frames, {bone: rotation}): the body moves through the poses, the cloth follows and keeps creases; ends in the rest pose"""
    import skel; t=time.time(); W=bodyweights(b,m,X,smooth=30) if W is None else W; idx=np.argsort(-W,1)[:,:4]; w=np.take_along_axis(W,idx,1); w/=w.sum(1,keepdims=True)
    kbv=None if kbfield is None else G.field(m,kbfield); fb=dict(fab); fb['kb']=fab['kb']*gz/-9.81; c=Cloth(m['nv'],m['F'],m['R'],m['D'],kbv=kbv,**fb); c.x=np.asarray(X); foldrest(G,m,c,fold); th=thick if np.isscalar(thick) else G.field(m,thick); bd=None if band is None else G.field(m,band)
    from scipy.spatial.transform import Rotation as Ro, Slerp
    def xf(L): g,q=skel.fk(b.J,L); I=skel.inverse(b.J,g,q).reshape(-1,12); return (I[idx]*w[...,None]).sum(1)
    cur={}; M0=xf({}); pn=None if pin is None else np.nonzero(G.field(m,pin)>.5)[0]; P0=c.x[pn].copy() if pn is not None else None
    def carry(M):
        A=M[pn].reshape(-1,3,4).astype(float); c.x=np.asarray(c.x,float); c.x[pn]=np.linalg.solve(A[:,:,:3],(P0-A[:,:,3])[...,None])[...,0]
    for fr,L in seq:
        ks=set(cur)|set(L); s0={k:Ro.from_matrix(np.stack([cur.get(k,np.eye(3)),L.get(k,np.eye(3))])) for k in ks}; sl={k:Slerp([0,1],r) for k,r in s0.items()}
        for i in range(fr):
            u=(i+1)/fr; u=u*u*(3-2*u); M1=xf({k:v(u).as_matrix() for k,v in sl.items()}); carry(M1) if pn is not None else None; c.run(sdfs,frames=1,sub=sub,thick=th,mu=mu,dself=dself,damp=damp,mus=.15,xf=(M0,M1),band=bd,g=gz,pin=pn); M0=M1
        cur=L; c.crease(keep[0])
    c.run(sdfs,frames=settle//2,sub=sub,thick=th,mu=.12,dself=dself,damp=damp,mus=.05,band=bd,g=gz,pin=pn)   # shake it loose
    r=c.run(sdfs,frames=settle,sub=sub,thick=th,mu=mu,dself=dself,damp=damp+1,mus=.15,band=bd,g=gz,pin=pn); e=np.linalg.norm(c.x[c.E0[:,0]]-c.x[c.E0[:,1]],axis=1)/c.L0
    if verbose: print(f'  {G.name} worn: stretch {np.percentile(e,1):.3f}/{np.median(e):.3f}/{np.percentile(e,99):.3f} rms v {r:.3f} inside {(sdfs[0](c.x)<0).sum()} {time.time()-t:.1f}s',flush=True)
    return c.x.astype(float),c
def poses(k=1.):
    # typical things an upper body does: reach, bend the elbows, hunch, twist
    from skel import rot
    X=[1,0,0]; Z=[0,0,1]; Y=[0,1,0]
    reach={'LeftUpperArm':rot(X,-62*k),'RightUpperArm':rot(X,-48*k),'LeftLowerArm':rot(X,-62*k),'RightLowerArm':rot(X,-82*k),'Spine':rot(X,8*k),'Chest':rot(X,8*k)}
    twist={'LeftUpperArm':rot(X,25*k),'RightUpperArm':rot(X,-40*k),'LeftLowerArm':rot(X,-35*k),'RightLowerArm':rot(X,-55*k),'Spine':rot(Z,14*k),'Chest':rot(Z,12*k)@rot(X,10*k)}
    lift={'LeftUpperArm':rot(Y,28*k)@rot(X,-20*k),'RightUpperArm':rot(Y,-26*k)@rot(X,-30*k),'LeftLowerArm':rot(X,-75*k),'RightLowerArm':rot(X,-70*k),'Spine':rot(X,10*k),'Chest':rot(X,8*k)}
    return reach,twist,lift

def trousers(b,sdf,waist=.07,hem=.05,ease=.07,knee=.46,cuff=.42,stack=.05,off=.010,nc=3,nl=4,nr=2,pleat=0.):
    """two legs, front and back panels. waist: height above the hip joint, hem: height of the lower edge, knee/cuff: finished girths"""
    M=Meas(b,sdf); J=b.J; H=J['LeftUpperLeg']; zw=J['Hips'][2]+waist; ci=min(M.girth(J['Hips'][2]-.04),2.2); wg=M.girth(zw)
    # crotch: first empty place between the legs
    q=np.array([[0,M.yc(J['Hips'][2]-.12),J['Hips'][2]-k*.003] for k in range(120)]); v=sdf(q); zc=q[np.argmax(v>.006)][2]-.012
    rise=zw-zc; L0=zc-hem; Ln=L0+stack; hp=(ci+ease)/4; cf_,cb_=(ci+ease)*.045,(ci+ease)*.095; Wt=M.limb('LeftUpperLeg','LeftLowerLeg',.12); print(f'  trousers: hip {ci:.3f} waist {wg:.3f} crotch {zc:.3f} rise {rise:.3f} thigh {Wt:.3f} pattern thigh {2*hp+cf_+cb_:.3f} inseam {Ln:.3f}')
    kn=(Ln*.52)
    def leg(sgn):
        def panel(back):
            ext=cb_ if back else cf_; r=rise+(.030 if back else 0); wt=(wg+.02)/4+(.012 if back else 0)
            ins=lambda w: hp*.5-w/4+ (0 if not back else 0)
            xk,xh=hp*.5-knee/4,hp*.5-cuff/4
            Lc=Curve((nl,np.concatenate([bez([xh,0],[xh+(xk-xh)*.4,kn*.5],[xk,kn*.8],[xk,kn]),bez([xk,kn],[xk-.01,kn+(Ln-kn)*.5],[-ext+.03,Ln-.10],[-ext,Ln])[1:]])),(nr,bez([-ext,Ln],[-ext*.35,Ln+.003],[0,Ln+r*.22],[0+(.022 if back else 0),Ln+r])))
            xo=hp*.5+knee/4; xo2=hp*.5+cuff/4; Rc=Curve((nl,np.concatenate([bez([xo2,0],[xo2+(xo-xo2)*.4,kn*.5],[xo,kn*.8],[xo,kn]),bez([xo,kn],[xo+.012,kn+(Ln-kn)*.5],[hp-.002,Ln-.10],[hp,Ln])[1:]])),(nr,bez([hp,Ln],[hp+.004,Ln+rise*.4],[wt+.012,Ln+rise*.7],[wt,Ln+rise])))
            B=Curve((nc,[[xh,0],[xo2,0]])); T=Curve((nc,[[.022 if back else 0,Ln+r],[wt,Ln+rise]]))
            return lambda s,t: tfi(B,T,Lc,Rc,s,t)*np.array([sgn,1])
        def init(back):
            def f(s,t):
                P=np.zeros((len(s),len(t),3)); u=np.asarray(s)/nc; an=(u-0)*np.pi; K,A=J['LeftLowerLeg'],J['LeftFoot']
                def ring(z):
                    c=np.array([np.interp(z,[A[2],K[2],H[2]-.10,H[2]],[A[0],K[0],H[0]*.98,H[0]*.98]),np.interp(z,[A[2],K[2],H[2]-.10],[A[1]-.0,K[1]+.004,H[1]-.0]),z]); D=np.stack([-np.cos(an),(1 if back else -1)*np.sin(an),0*an],1); r=sdf.march(np.tile(c,(len(an),1)),D,off,.22,.003); r=np.where(np.isnan(r),.12,r); q=c+D*r[:,None]; return q
                for j,x in enumerate(t):
                    if x<=nl: q=ring(hem+(zc-hem)*(x/nl)); q[:,0]=np.maximum(q[:,0],.004); P[:,j]=q
                up=np.asarray(t)>nl
                if up.any():
                    r0=ring(zc); r0[:,0]=np.maximum(r0[:,0],0); r0[0,0]=0; ph=np.linspace(0,np.pi/2,30) if not back else np.pi-np.linspace(0,np.pi/2,30); top=M.ring(zw,ph,off); zs=np.linspace(zc,zw,24); mid=[r0[0]]
                    for z in zs[1:]: mid.append(M.ring(z,np.array([0. if not back else np.pi]),off,lim=False)[0] if z>zc+.03 else np.array([0,np.interp(z,[zc,zc+.03],[r0[0,1],M.ring(zc+.03,np.array([0. if not back else np.pi]),off,lim=False)[0,1]]),z]))
                    sd=[r0[-1]]+[M.ring(z,np.array([np.pi/2]),off,lim=False)[0] for z in zs[1:]]
                    P[:,up]=tfi(Curve((nc,r0)),Curve((nc,top)),Curve((nr,np.array(mid))),Curve((nr,np.array(sd))),s,np.asarray(t)[up]-nl)
                P[...,0]*=sgn; return P
            return f
        return panel(False),panel(True),init(False),init(True)
    G=Garment('trousers'); cv=nl+nr
    for a,sg in (('L',1),('R',-1)):
        f,k,fi,bi=leg(sg); F=G.add(Grid('F'+a,nc,cv,f,fi,flip=sg<0)); B=G.add(Grid('B'+a,nc,cv,k,bi,flip=sg>0)); G.weld(F,'R',B,'R'); G.weld(F,'L',B,'L',(0,nl),(0,nl))
    g={x.name:x for x in G.g}; G.weld(g['FL'],'L',g['FR'],'L',(nl,cv),(nl,cv)); G.weld(g['BL'],'L',g['BR'],'L',(nl,cv),(nl,cv)); G.nl,G.nr=nl,nr; G.meta=dict(zw=zw,zc=zc,Ln=Ln,hp=hp); return G
def legposes(k=1.):
    from skel import rot
    X=[1,0,0]
    crouch={'LeftUpperLeg':rot(X,-62*k),'RightUpperLeg':rot(X,-50*k),'LeftLowerLeg':rot(X,88*k),'RightLowerLeg':rot(X,78*k)}
    stepl={'LeftUpperLeg':rot(X,-45*k),'RightUpperLeg':rot(X,18*k),'LeftLowerLeg':rot(X,40*k),'RightLowerLeg':rot(X,35*k)}
    stepr={'LeftUpperLeg':rot(X,14*k),'RightUpperLeg':rot(X,-48*k),'LeftLowerLeg':rot(X,40*k),'RightLowerLeg':rot(X,45*k)}
    return crouch,stepl,stepr

def seg(c,n): # lengths of the cells of an edge given as points of a rest grid
    return np.linalg.norm(np.diff(c,axis=0),axis=1).reshape(n,-1).sum(1)
def piecewise(ls,y,k=1.):   # straight line made of cells with given lengths, centred
    x=np.r_[0,np.cumsum(ls)]*k; x=x-x[-1]/2; return [(1,[[a,y],[b_,y]]) for a,b_ in zip(x[:-1],x[1:])]
def neckedge(G,nf):
    """points of the neckline from the wearer's right front over the back to the left front: flat cell lengths and a 3D sampler"""
    g={q.name:q for q in G.g}; cv=g['FL'].cv; s16=np.linspace(0,nf,nf*16+1); L=[seg(g[n].rest(s16,np.array([cv*1.]))[:,0],nf) for n in('FL','BL')]; ls=np.r_[L[0],L[1][::-1],L[1],L[0][::-1]]
    def p3(s):
        s=np.asarray(s,float); o=np.zeros((len(s),3))
        for a,n,f in ((0,'FR',0),(1,'BR',1),(2,'BL',0),(3,'FL',1)):
            m=(s>=a*nf-1e-9)&(s<=(a+1)*nf+1e-9)
            if not m.any(): continue
            u=s[m]-a*nf; u=np.clip(nf-u if f else u,0,nf); k=np.argsort(u); q=np.empty((m.sum(),3)); q[k]=g[n].init(u[k],np.array([cv*1.]))[:,0]; o[m]=q
        return o
    return ls,p3
def collar(G,nf,stand=.034,fall=.065,spread=1.10,point=.02,up=False,name='CO',cv=3,lean=.004,out=.012,kin=1.0):
    """turned down collar (stand + fall) or a standing one; one strip welded to the neckline"""
    ls,p3=neckedge(G,nf); n=len(ls); H=stand+(0 if up else fall); y=lambda t: np.interp(t,[0,1,cv],[0,stand,H]) if not up else np.asarray(t)/cv*H
    B=Curve(*piecewise(ls,0.)); T=Curve(*piecewise(ls,H,spread)); hw=sum(ls)/2; LL=Curve((1,[[-hw,0],[-hw*(1+(spread-1)*stand/H),stand]]),(cv-1,[[-hw*(1+(spread-1)*stand/H),stand],[-hw*spread-point,H]])) if not up else Curve((cv,[[-hw,0],[-hw*spread,H]])); RR=Curve(*[(a,np.asarray(q)*[-1,1]) for a,q in ((1,LL.pc[0][2]),(cv-1,LL.pc[1][2]))]) if not up else Curve((cv,[[hw,0],[hw*spread,H]]))
    if not up: T=Curve(*[(1,np.asarray(q[2])+[[-point*(1 if i==0 else 0),0],[point*(1 if i==n-1 else 0),0]]) for i,q in enumerate(T.pc)])
    rest=lambda s,t: tfi(B,T,LL,RR,s,t)
    def init(s,t):
        P=p3(s); c=np.array([0,P[:,1].mean()]); r=P[:,:2]-c; r/=np.maximum(np.linalg.norm(r,axis=1,keepdims=True),1e-6); r=np.c_[r,np.zeros(len(r))]; O=np.zeros((len(s),len(t),3)); h=y(t)
        for j,q in enumerate(h):
            if up: O[:,j]=P+[0,0,q]+r*(-lean*q/H)
            elif q<=stand+1e-9: O[:,j]=P+[0,0,q]-r*lean*q/stand
            else: a=(q-stand)/fall; O[:,j]=P+[0,0,stand-fall*a*.86]+r*(out*np.sin(min(1,a*3)*np.pi/2)+.028*a)-r*lean
        return O
    g=G.add(Grid(name,n,cv,rest,init,smooth=0)); W=G.weld; q={x.name:x for x in G.g}
    W(g,'B',q['FR'],'T',(0,nf),(0,nf)); W(g,'B',q['BR'],'T',(nf,2*nf),(0,nf),rev=True); W(g,'B',q['BL'],'T',(2*nf,3*nf),(0,nf)); W(g,'B',q['FL'],'T',(3*nf,4*nf),(0,nf),rev=True); return g
def cuffs(G,h=.06,girth=.23,cv=1,name='C'):
    """bands on the sleeve ends; a smaller girth gathers the sleeve"""
    g={x.name:x for x in G.g}
    for a in 'LR':
        S=g['S'+a]; n=S.cu; sg=1 if a=='L' else -1; w=girth/2; B=Curve((n,[[-w,0],[w,0]])); T=Curve((n,[[-w,h],[w,h]])); Lc=Curve((cv,[[-w,0],[-w,h]])); Rc=Curve((cv,[[w,0],[w,h]]))
        rest=lambda s,t,B=B,T=T,Lc=Lc,Rc=Rc,sg=sg: tfi(B,T,Lc,Rc,s,t)*np.array([sg,1])
        def init(s,t,S=S):
            E=S.init(s,np.array([0.,.5])); d=E[:,0]-E[:,1]; ax=d.mean(0); ax/=np.linalg.norm(ax); c=E[:,0].mean(0); r=E[:,0]-c; r=r*(girth/(np.linalg.norm(np.diff(E[:,0],axis=0),axis=1).sum()+1e-9)); return c+r[:,None]+ax*((1-np.asarray(t)/cv)*h)[None,:,None]
        q=G.add(Grid(name+a,n,cv,rest,init,smooth=0,flip=S.k.get('flip',0))); G.weld(q,'T',S,'B'); G.weld(q,'L',q,'R')
def hemband(G,b,sdf,h=.055,girth=None,cv=1,off=.02,name='H',open_=True):
    M=Meas(b,sdf); g={x.name:x for x in G.g}; cu=G.cub; zh=G.meta['zh']; gg=M.girth(zh-h*.5)+.04 if girth is None else girth; w=gg/4; W=G.weld
    for a,sg in (('L',1),('R',-1)):
        for k in 'FB':
            P=g[k+a]; B=Curve((cu,[[0,0],[w,0]])); T=Curve((cu,[[0,h],[w,h]])); Lc=Curve((cv,[[0,0],[0,h]])); Rc=Curve((cv,[[w,0],[w,h]])); rest=lambda s,t,B=B,T=T,Lc=Lc,Rc=Rc,sg=sg: tfi(B,T,Lc,Rc,s,t)*np.array([sg,1])
            def init(s,t,k=k,sg=sg):
                ph=np.asarray(s)/cu*np.pi/2; ph=ph if k=='F' else np.pi-ph; O=np.stack([M.ring(zh-h*(1-x/cv),ph,off+.004) for x in np.asarray(t,float)],1); O[...,0]*=sg; return O
            q=G.add(Grid(name+k+a,cu,cv,rest,init,smooth=0,flip=P.k.get('flip',0))); W(q,'T',P,'B')
        g={x.name:x for x in G.g}; W(g[name+'F'+a],'R',g[name+'B'+a],'R')
    W(g[name+'BL'],'L',g[name+'BR'],'L')
    if not open_: W(g[name+'FL'],'L',g[name+'FR'],'L')
    G.meta['hemgirth']=gg
def show(name,G,m,X): np.savez(f'{DH_WORK}/people/data/q_{name}.npz',V=X,F=m['ix'][m['Q']])

def loops(F):
    """boundary loops of a triangle mesh"""
    e=np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]); n=int(F.max())+1; k=e[:,0].astype(np.int64)*n+e[:,1]; r=e[:,1].astype(np.int64)*n+e[:,0]; b=e[~np.isin(k,r)]; nx={}
    for a,c in b: nx.setdefault(int(a),[]).append(int(c))
    o=[]
    while nx:
        a=next(iter(nx)); l=[a]; c=a
        while True:
            q=nx.get(c)
            if not q: break
            d=q.pop()
            if not q: del nx[c]
            if d==a: break
            l.append(d); c=d
        o.append(l)
    return o
def cap(m,X):
    F=[m['F']]; V=[np.asarray(X,float)]; n=len(X)
    for l in loops(m['F']):
        if len(l)<8: continue
        l=np.array(l); V.append(X[l].mean(0)[None]); F.append(np.stack([np.roll(l,-1),l,np.full(len(l),n)],1)); n+=1
    return np.concatenate(V),np.concatenate(F)
def layer(S,m,X,G=None,skip=()):
    """body field joined with a garment, so the next one lies on top of it; skip: grids that do not count (a soft collar)"""
    from geo import smin
    if skip:
        n4=4**m['level']; k=np.concatenate([np.full(2*g.cu*g.cv*n4,not g.name.startswith(tuple(skip))) for g in G.g]); m=dict(m,F=m['F'][k])
    V,F=cap(m,X); return smin(S,S.like(V,F))
def stiff(**k): return lambda g,s,t: np.full((len(s),len(t)),float(next((v for a,v in k.items() if g.name.startswith(a)),1.)))
def save(cid,name,G,m,X,**meta):
    import json; o={}; L=G.split(m,X); a,l=[],m['level']
    for i,g in enumerate(G.g): o[f'X{i}']=np.asarray(L[i],np.float32); o[f'R{i}']=np.asarray(g.rest(*g.nodes(l)),np.float32); a.append(dict(name=g.name,cu=g.cu,cv=g.cv,flip=int(bool(g.k.get('flip')))))
    np.savez(f'{DH_WORK}/people/data/{cid}_{name}.npz',info=json.dumps(dict(level=l,grids=a,welds=G.w,**meta)),**o); show(f'{cid}_{name}',G,m,X)

def dress(G,S,b,fab,thick,seq,kf=None,pin=None,band=None,keep=.45,fin=(4,),mu=.35,g3=-4.,sub3=36,frames=(80,60),noise=.004,track=.0025,self2=.016,show_=None,mum=.45,ftrack=None,fold=()):
    """whole treatment: rough drape, movement at 13 mm cells, then the fine level that keeps the shape and adds small folds"""
    m,X=drape(G,[S],levels=(2,3),frames=frames,sub=(16,sub3),damp=(3,2.5),thick=thick,dself=(self2,.010),fab=fab,kbfield=kf,pin=pin,band=band,gz=(-9.81,g3),mu=mu,noise=noise,fold=fold)
    if show_: show(show_,G,m,X)
    if seq: X,_=wearmove(G,m,X,b,[S],seq,fab,thick=thick,keep=(keep,),kbfield=kf,pin=pin,band=band,dself=.010,sub=sub3,gz=g3,mu=mum,fold=fold)
    for l in fin: m1=G.mesh(l); X=G.refine(m,X,m1); m,X=drape(G,[S],levels=(l,),frames=(30 if l==4 else 25,),sub=(26,),damp=(3,),thick=thick,dself=({4:.0056,5:.0032}[l],),fab=fab,kbfield=kf,pin=pin,band=band,gz=(-3.,),track=(track,),start=X,noise=0,mu=mu,fold=fold)
    return m,X
