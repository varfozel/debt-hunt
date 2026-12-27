# Surface detail laid over the finished anatomy: tight skin, muscle fibres, veins, scars, creases. Curves live on the raw sculpt surface.
from surf import *; import body as B, head as H
from body import UA,FA,TH,SH,MT,torso,J,W0,HT,HD,HS
def mirror(p): return np.asarray(p,float)*[-1,1,1]
def walk(S,P,Dr,steps,step=.0085,wob=.30,seed=0):       # many crawlers at once over the sculpt; Dr(p,side) gives the wanted direction
    rng=np.random.default_rng(seed); P=S.snap(np.array(P,np.float32),0,10).astype(float); n=len(P); D0=np.array(Dr,float); a=rng.normal(0,.25,n); o=[P.copy()]
    for s in range(steps):
        a=a*.78+rng.normal(0,wob,n); g=S.grad(P); d=D0-g*(D0*g).sum(1,keepdims=True); d/=np.linalg.norm(d,axis=1,keepdims=True)+1e-9; t=np.cross(g,d); d=d*np.cos(a)[:,None]+t*np.sin(a)[:,None]; P=S.snap(P+d*step,0,3).astype(float); o.append(P.copy())
    return np.array(o).transpose(1,0,2)
def vein_net(S,seed=11):
    rng=np.random.default_rng(seed); P=[];Dr=[];R=[];N=[]
    def add(p,d,r,n,sg): P.append(np.array(p)*[sg,1,1]);Dr.append(np.array(d)*[sg,1,1]);R.append(r*1.45);N.append(n)
    for sg in(1,-1):
        q=lambda a,s=6:a+rng.normal(0,s)
        for u,a,r,n in ((.97,q(20),.0036,42),(.95,q(330),.0033,40),(.90,q(70),.0031,36),(.80,q(290),.0034,34),(.62,q(110),.0026,24),(.70,q(5),.0028,26)): add(FA(u,a,.05),-FA.t,r,n,sg)
        for u,a,r,n in ((.93,q(38),.0040,36),(.90,q(310),.0032,28),(.80,q(355),.0026,24)): add(UA(u,a,.06),-UA.t,r,n,sg)
        for o,r in ((.036,.0028),(.001,.0031),(-.036,.0028),(-.060,.0022)): add(W0+HT*.155+HS*(o+rng.normal(0,.004))+HD*.04,-HT+HS*rng.normal(0,.25),r,22,sg)
        for t,a,r,n in ((6.9,128,.0024,22),(6.4,118,.0020,18),(6.0,122,.0019,16)): p,_=torso(t,a+rng.normal(0,4),1.1); add(p,torso(t,172)[0]-p,r,n,sg)
        for t,a,r,n in ((1.0,150,.0027,24),(.9,138,.0024,22),(1.3,160,.0020,16)): p,_=torso(t,a,1.05); add(p,torso(t+1,a+4)[0]-p,r,n,sg)
        for u,a,r,n in ((.93,335,.0032,38),(.90,20,.0030,32),(.72,300,.0028,28),(.80,50,.0024,24)): add(TH(u,q(a),.09),-TH.t,r,n,sg)
        for u,a,r,n in ((.95,330,.0028,34),(.85,70,.0026,28),(.60,20,.0023,20)): add(SH(u,q(a),.05),-SH.t,r,n,sg)
        for u,a,r,n in ((.95,330,.0026,26),(.90,30,.0024,24)): add(MT(u,q(a),.05),-MT.t,r,n,sg)
        for t,a,r,n in ((7.6,100,.0038,20),(7.7,122,.0028,16)): p,_=torso(t,a,1.1); add(p,torso(t+1.6,a-6)[0]-p,r,n,sg)
        hp=lambda *p:B.h2w(np.array(p)); [add(hp(*a),hp(*b)-hp(*a),r,n,sg) for a,b,r,n in (((.096,.050,.060),(.072,-.040,.110),.0022,14),((.100,.036,.040),(.095,-.050,.085),.0018,12),((.062,.150,-.004),(.066,.110,.020),.0016,7))]
    P,Dr,R,N=np.array(P),np.array(Dr),np.array(R),np.array(N); W=walk(S,P,Dr,N.max(),seed=seed); C=[]; cp=[];cd=[];cr=[];cn=[]
    for i in range(len(P)):
        c=W[i,:N[i]+1]; w=np.linspace(1,.55,len(c)); w[0]*=.5; w[-3:]*=[.8,.5,.15]; C.append((c,R[i]*w*(1+.18*rng.normal(0,1,len(c)))))
        for _ in range(int(N[i]*.13)): k=rng.integers(2,max(3,len(c)-3)); t=unit(c[k+1]-c[k]); g=S.grad(c[k:k+1])[0]; s=np.cross(g,t)*rng.choice((-1,1)); cp.append(c[k]);cd.append(unit(t*.75+s*.75));cr.append(R[i]*rng.uniform(.45,.72));cn.append(rng.integers(7,17))
    W=walk(S,np.array(cp),np.array(cd),max(cn),wob=.36,seed=seed+1)
    for i in range(len(cp)): c=W[i,:cn[i]+1]; w=np.linspace(1,.25,len(c)); C.append((c,cr[i]*w))
    return C
def scars(S):
    L=[]; m=mirror; T=lambda t,a,o=1.06:torso(t,a,o)[0]; hp=lambda *p:B.h2w(np.array(p,float))
    for k,(o,l) in enumerate((((0,0,0),1.0),((.012,-.004,-.052),1.12),((.026,-.012,-.104),.82))): o=vec(*o); L.append(([vec(-.335,.345,1.835)+o,vec(-.250,.420,1.775)+o,vec(-.250,.420,1.775)*(1-.62*l)+vec(-.040,.430,1.600)*.62*l+o,vec(-.250,.420,1.775)*(1-l)+vec(-.040,.430,1.600)*l+o],.0062-.0006*k,.0021))
    L+=[([T(4.1,176),T(3.45,156),T(2.9,130),T(2.6,106)],.0056,.0019),([TH(.34,42,.12),TH(.48,8,.12),TH(.62,335,.11),TH(.70,312,.10)],.0058,.0019),([m(TH(.55,20,.12)),m(TH(.66,350,.11)),m(TH(.74,330,.10))],.0046,.0016),
        ([m(FA(.22,70,.08)),m(FA(.34,30,.08)),m(FA(.42,350,.08))],.0046,.0017),([m(FA(.32,74,.08)),m(FA(.44,34,.07)),m(FA(.50,2,.07))],.0040,.0015),([UA(.30,60,.11),UA(.42,24,.11),UA(.52,350,.10)],.0046,.0016),
        ([hp(.036,.112,.118),hp(.052,.132,.104),hp(.062,.140,.088)],.0036,.0016),([hp(.066,.130,.028),hp(.063,.145,.012),hp(.060,.160,-.002),hp(.062,.180,-.012)],.0038,.0017),([hp(.006,.232,.050),hp(-.022,.226,.042),hp(-.046,.214,.020),hp(-.058,.202,-.002)],.0034,.0015),([hp(-.074,.100,.006),hp(-.090,.066,-.012),hp(-.098,.040,-.034)],.0034,.0014)]
    o=[]; rng=np.random.default_rng(8)
    for p,w,a in L: c=crom(np.array(p),9); c=c+np.cumsum(rng.normal(0,.0010,c.shape),0)*.5; c=S.snap(c,0,14); o.append((c,w*1.25*np.interp(np.linspace(0,1,len(c)),[0,.12,.8,1],[.35,1,.9,.2]),a*1.7))
    return o
def creases(S):
    o=[]; T=lambda t,a,k=1.05:torso(t,a,k)[0]
    for sg in(1,-1):
        M=np.array([sg,1,1]); ad=lambda p,w,d:o.append((S.snap(crom(np.array(p),5)*M,0,8),w,d))
        for i,(F,r) in enumerate(B.FN):
            for j in range(1,len(F)-1):
                d0=unit(F[j]-F[j-1]); d1=unit(F[j+1]-F[j]); u=unit(unit(d0-d1)+HD*.35); s=unit(np.cross(d0,u)); [ad([F[j]+(d0+d1)*g*.0042-s*r*.85-u*r*.25,F[j]+(d0+d1)*g*.0046+u*r*1.05,F[j]+(d0+d1)*g*.0042+s*r*.85-u*r*.25],.0013,.0011) for g in(-1.5,-.5,.5,1.5)]; ad([F[j]-s*r*.8,F[j]-u*r*1.05,F[j]+s*r*.8],.0018,.0016)
        for i,(F,r) in enumerate(B.TS):
            for j in(1,2): [ad([F[j]+vec(-r*.85,g*.0065,r*.4),F[j]+vec(0,g*.0065+.002,r*1.1),F[j]+vec(r*.85,g*.0065,r*.4)],.0017,.0015) for g in(-1,0,1)]
        rg=np.random.default_rng(31+sg); jj=lambda a:rg.normal(0,a)
        for u in(.965,1.005): ad([FA(u+jj(.004),262+jj(8),.045),FA(u+.006,310,.045),FA(u+jj(.006),350+jj(12),.045)],.0017,.0008)
        for u in(.93,.985): ad([UA(u,316+jj(8),.06),UA(u+.02,0,.06),UA(u+jj(.01),44+jj(8),.06)],.0024,.0015)
        for u in(.955,1.0,1.045): ad([TH(u+jj(.004),306+jj(10),.07),TH(u+.012,0,.07),TH(u+jj(.006),54+jj(10),.07)],.0024,.0014)
        for u in(.96,1.01): ad([SH(u,322+jj(10),.05),SH(u+.01,0,.05),SH(u+jj(.006),36+jj(10),.05)],.0019,.0009)
        for t,a,b in((2.50,74+jj(5),112+jj(10)),(3.05,72+jj(5),120+jj(8)),(3.50,84,108+jj(8))): ad([T(t+jj(.05),a),T(t-.16,(a+b)/2),T(t+.10+jj(.08),b)],.0042,.0014)
        for k in range(5): ad([T(6.9-k*.28,104+k*3),T(6.8-k*.30,122+k*2),T(6.72-k*.28,138)],.0022,.0008)      # stretch lines out of the armpit
        for k in range(4): ad([T(7.5+k*.42,64),T(7.35+k*.44,100),T(7.45+k*.42,140)],.0032,.0012)
    return o
def apply(S,v0,q,F=None,lite=False):
    """v0 raw sculpt vertices -> detailed vertices and masks (vein, scar, crease)"""
    v0=np.asarray(v0,np.float32); ax=np.abs(v0[:,0]); hv=B.w2h(v0); hl=ss(-.12,-.02,hv[:,1])*(np.linalg.norm(hv*[1,.8,1],axis=1)<.36); hd=ss(-.02,.05,(v0*[0,1,1]+np.c_[ax,ax*0,ax*0]-W0)@HT)*(ax>.45)*(v0[:,2]<1.12); ft=ss(.15,.10,v0[:,2])*(ax<.45); v=v0.astype(np.float64)
    if F is not None: dep,G=fill_at(F,v0); w=.72*(1-hl)*(1-.75*hd)*(1-.6*ft); v=v+G*(np.minimum(dep,.040)*w)[:,None]
    v=v.astype(np.float32); n=vnorm(v,q); H_=np.zeros(len(v),np.float32); calm=1-hl
    m_=np.c_[ax,v0[:,1:]]                                       # more meat on the limbs than the raw skeleton gives
    for g_,r_,a_ in((UA,.115,.0165),(FA,.088,.0140),(SH,.082,.0100),(TH,.13,.0080)): t_=np.clip(((m_-g_.a)@(g_.b-g_.a))/((g_.b-g_.a)@(g_.b-g_.a)),0,1); d_=np.linalg.norm(m_-g_.a-t_[:,None]*(g_.b-g_.a),axis=1); H_+=(a_*np.exp(-(d_/r_)**2*1.2)*ss(.02,.25,t_)*ss(1.0,.80,t_)).astype(np.float32)
    if lite: return (v+n*H_[:,None]).astype(np.float32)
    # fibres
    nz=noise3(v0,24,3)*1.3+noise3(v0,70,4)*.6; h,st=fibres(v0,B.FIB,nz,.00072); H_+=h*calm*(1-.8*hd)*ss(-.55,.45,noise3(v0,13,6))*1.15
    # veins, scars, creases
    C=vein_net(S); d,r,s,k=curves(v0,C,.012); vm=np.clip(1-(d/(r*1.75))**2,0,1)**2; H_+=vm*r*.95*(.72+.38*noise3(v0,40,9)); vein=np.clip(1-(d/(r*2.2))**2,0,1)
    Q=scars(S); d,r,s,k=curves(v0,[(a,b) for a,b,_ in Q],.030); am=np.array([a for _,_,a in Q]+[0],np.float32)[k]; x=d/r; pin=1+.45*np.sin(s*140+k*2.1); H_+=am*(-1.05*np.exp(-(x/.42)**2)+.80*np.exp(-((x-1.05)/.42)**2)*pin+.12*np.exp(-((x-2.2)/.8)**2)*np.sin(s*170))*(d<.03); scar=np.exp(-(x/1.25)**2)*(d<.03)
    K=creases(S); d,r,s,k=curves(v0,[(a,b) for a,b,_ in K],.012); am=np.array([a for _,_,a in K]+[0],np.float32)[k]; x=d/r; H_+=am*(-np.exp(-x*x)+.40*np.exp(-((x-2.0)/.9)**2))*(d<.012); cr=np.exp(-x*x)*(d<.012)
    H_+=(noise3(v0,22,21)*.0011+noise3(v0,60,22)*.00055)*(1-.5*hl)
    v=v+n*H_[:,None]; return v.astype(np.float32),dict(vein=vein.astype(np.float32),scar=scar.astype(np.float32),crease=cr.astype(np.float32),fibre=st)
def keep():             # where the skin must not bridge: mouth, fingers, toes
    K=[(*B.h2w((0,.10,-.045)),.27,.37,0.)]
    for sg in(1,-1): K+=[(*((W0+HT*.115)*[sg,1,1]),.150,.215,.22),(*((J['ball']+[0,.030,-.02])*[sg,1,1]),.150,.215,.08)]
    return np.array(K,np.float32)
def base(lite=False):
    S=Sculpt(); B.body(S); S.push(B.HEADR,B.HEADP,B.HEADS); info=H.head(S,False,lite=lite); S.pop(); c,_,cq=S.mesh(.0060); F=filler(c,cq,vox=.0055); S.F=(np.ascontiguousarray(F[0],np.float32),F[1],F[2],keep(),.78); return S,info
def build(vox,hvox,out):
    import time,pickle; from teeth import hard; import skinpaint as SP; t=time.time(); S=Sculpt(); B.body(S); S.push(B.HEADR,B.HEADP,B.HEADS); info=H.head(S,False); S.pop(); c,_,cq=S.mesh(.0060); F=filler(c,cq,vox=.0055); S.F=(np.ascontiguousarray(F[0],np.float32),F[1],F[2],keep(),.78); F=None; print('fill %.1fs'%(time.time()-t),flush=True)
    a=B.h2w(np.array([(-.24,.02,-.32),(.24,.40,.32)])); parts=[('body',S.mesh(vox)),('head',S.mesh(hvox,lo=np.array([-.21,B.HEADP[1]+.030,B.HEADP[2]-.42]),hi=np.array([.21,B.HEADP[1]+.42,B.HEADP[2]+.36])))]
    for nm,(v,f,q) in parts:
        v,q=biggest(v,q)[:2] if nm=='body' else (v,q); w,M=apply(S,v,q,F); C,R,HL=SP.paint(v,w,q,M,info); np.savez(D+out+'_'+nm+'.npz',v=w,v0=v.astype(np.float32),f=q,col=C.astype(np.float32),rough=R.astype(np.float32),hairless=HL.astype(np.float32),ctr=np.array([0,.02,1.12]),rad=np.array(1.32),**M); print(nm,len(w),'%.1fs'%(time.time()-t),flush=True)
    pickle.dump([(a,b,m,B.h2w(vv),ff,uv) for a,b,m,vv,ff,uv in hard()]+SP.claws(),open(D+'hard.pkl','wb'))
if __name__=='__main__':
    import sys; build(float(sys.argv[1]),float(sys.argv[2]),sys.argv[3])
