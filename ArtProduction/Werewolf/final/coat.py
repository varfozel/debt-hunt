# The coat as a continuous function of the body: direction, thickness, density, length scale. Built on groom.field, with short fur over the whole face.
import os,sys,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__)).replace(chr(92),'/')+'/'; sys.path[:0]=[HERE+'../apex/']
import groom,head as H_,body as B_; from groom import ss,un
from skel import J,Seg as Seg_,UA as UA_,FA as FA_,TH as TH_,SH as SH_,MT as MT_
RUN=.062                                                   # length of a hair's lying part in the strand tile at scale 1
_LB=None; _RIM=None
def bare(P):               # 0 on naked parts named in the mesh (mouth, palms, soles, inside of the ears), 1 a little away from them
    global _LB
    if _LB is None:
        from scipy.spatial import cKDTree
        f_=HERE+'data/body3.npz'; ok_=os.path.exists(f_) and 'vr' in np.load(f_).files; g=np.load(f_ if ok_ else HERE+'../apex/game1.npz'); t=g['tri'][:,:,0]; v=g['vr'] if ok_ else g['v']; lb=g['tlabel'].astype(str); pt=g['tpart']; w=np.array([[.2,.2,.6],[.2,.6,.2],[.6,.2,.2],[1/3]*3]); C=np.einsum('kj,tjd->tkd',w,v[t]); m=np.char.startswith(lb,'mouth')|np.char.startswith(lb,'palm')|np.char.startswith(lb,'sole'); e=np.char.startswith(lb,'earin'); s=pt=='skin'
        _LB=[cKDTree(C[s&m].reshape(-1,3)),cKDTree(C[s&e].reshape(-1,3)),cKDTree(C[s&~m&~e].reshape(-1,3))]
    a,b,c=(x.query(P)[0] for x in _LB); global _RIM; _RIM=np.abs(b-c); return ss(-.0010,.0060,a-np.minimum(c,.012)*1.0+.000)*np.where(a<c,0,1),np.where(b<c,1,0)
_EA=None
def earaxis():
    global _EA
    if _EA is None: g=np.load(HERE+'../apex/game1.npz'); lb=g['tlabel'].astype(str); m=np.char.startswith(lb,'earout')|np.char.startswith(lb,'earin'); p=g['v'][np.unique(g['tri'][:,:,0][m])].astype(float); p=p[p[:,0]>0]; t=p[p[:,2].argmax()]; d=np.linalg.norm(p-t,axis=1); b=p[d>np.percentile(d,75)].mean(0); _EA=(t,b,un((t-b)[None])[0])
    return _EA
def fullness(P,N,T,ang,hw):      # P,N mirrored to the right side -> 1 full coat .. 0 thin belly hair; density where it is thinnest; chest ruff
    x,y,z=P.T; n=len(P); sg=lambda S:(lambda t:(np.linalg.norm(P-S.a-np.clip(t,0,1)[:,None]*(S.b-S.a),axis=1),t))(((P-S.a)@(S.b-S.a))/((S.b-S.a)@(S.b-S.a))); an=lambda S:np.radians(np.degrees(np.arctan2(N@S.o,N@S.f))); W=np.full(n,1e-6); F=np.zeros(n); E=np.zeros(n)
    def add(w,f,e): nonlocal W,F,E; W=W+w; F=F+w*f; E=E+w*e
    ruff=ss(.17,.04,x)*ss(2.7,5.5,T)*ss(112,150,ang); nk=ss(6.2,7.3,T); f=ss(172,96,ang)**1.0; f=np.maximum(f,ss(158,118,ang)*ss(4.6,5.8,T)*ss(.10,.24,x)); f=np.maximum.reduce([f,nk,ruff*ss(2.7,5.6,T)]); lw=ss(1.5,.4,T); f=np.maximum(f,lw*.75); d=np.min([groom.seg(P,np.array(p,float),np.array(q_,float))[0] for p,q_ in(((0,-.09,1.05),(0,.05,1.55)),((0,.05,1.55),(0,.29,1.85)),((0,.29,1.85),(0,.56,1.94)))],0); add(np.exp(-(d/.27)**2*1.6)*ss(.46,.31,x)*ss(.93,1.06,z)+1e-5,f,.70)
    r,t=sg(UA_); c=np.cos(an(UA_)-np.radians(118)); f=ss(-1.02,-.10,c); f=np.maximum(f,ss(.42,.02,t)*ss(-.75,-.10,np.cos(an(UA_)-np.radians(70)))); add(np.exp(-(r/.155)**2*1.9)*ss(.24,.33,x),f,.70)
    r,t=sg(FA_); c=np.cos(an(FA_)-np.radians(150)); add(np.exp(-(r/.125)**2*1.9)*(x>.40),ss(-1.05,-.12,c),.68)
    r,t=sg(TH_); c=np.cos(an(TH_)-np.radians(92)); add(np.exp(-(r/.18)**2*1.9)*ss(1.32,1.10,z)*(x<.47),ss(-1.02,-.20,c),.70)
    r,t=sg(SH_); c=np.cos(an(SH_)-np.radians(110)); add(np.exp(-(r/.12)**2*1.9)*(x<.47)*(z<.95),ss(-1.35,-.30,c),.78); r,t=sg(MT_); add(np.exp(-(r/.10)**2*1.9)*(x<.47)*(z<.6),np.ones(n)*.95,.7)
    return F/W,E/W,ruff*(1-hw)
def padd(x,z):              # distance to the outline of the nose leather, + inside (same outline as shape.PAD)
    A=np.array([(0,28.5),(9,28.5),(17,26.5),(23.5,21.5),(27,13.5),(25.5,5),(19.5,-1.5),(12.5,-7.5),(6.5,-12.5),(0,-14.5)])/1000; p=np.stack([np.abs(x),z],1); d=np.full(len(p),9.); ins=np.zeros(len(p),bool)
    for a,b in zip(A[:-1],A[1:]): e=b-a; t=np.clip(((p-a)@e)/(e@e),0,1); d=np.minimum(d,np.linalg.norm(p-a-t[:,None]*e,axis=1)); ins^=((a[1]>p[:,1])!=(b[1]>p[:,1]))&(p[:,0]<a[0]+(p[:,1]-a[1])/((b[1]-a[1]) if b[1]!=a[1] else 1e-9)*(b[0]-a[0]))
    return np.where(ins,d,-d)
_LD=None
def lidd(P):                # distance in front of the face to the opening of the eye, minus inside it; right side, before form.py
    global _LD
    import mesh2
    if _LD is None: D=un(mesh2.ED[None])[0]; u=np.array((0,-.10,1.)); up=un((u-D*(D@u))[None])[0]; X=np.cross(up,D); X=X*np.sign(X[0]); a=np.linspace(0,2*np.pi,121)[:-1]; cx,cy=mesh2.lidcurve(a); _LD=(mesh2.EY,mesh2.ER,X,up,D,np.stack([cx,cy],1))
    C,R,X,up,D,cu=_LD; d=P-C; q=np.stack([d@X,d@up],1)/R; z=(d@D)/R; o=np.full(len(P),9.); m=(z>-1.2)&(np.abs(q)<3.5).all(1)
    if m.any():
        p=q[m]; a,b=cu,np.roll(cu,-1,0); e=b-a; t=np.clip(((p[:,None]-a)*e).sum(2)/(e*e).sum(1),0,1); dd=np.linalg.norm(p[:,None]-a-t[...,None]*e,axis=2).min(1); i=np.zeros(len(p),bool)
        for k in range(len(a)): i^=((a[k,1]>p[:,1])!=(b[k,1]>p[:,1]))&(p[:,0]<a[k,0]+(p[:,1]-a[k,1])/((b[k,1]-a[k,1]) if b[k,1]!=a[k,1] else 1e-9)*(b[k,0]-a[k,0]))
        o[m]=np.where(i,-dd,dd)*R
    return o
ZRIDGE=([100,115,130,145,160,175,190,205,220,235,250,265,280,295,310,325,340],[100,94,87,81,73,64,58,55,52,49,46,43,40,36,32,29,18])
def zones(P,N,q,lipd,ld):   # colour plan of a wolf: 0 nearly black (spine, bridge of the nose, tips of tail and ears) .. 1 pale undercoat (belly, throat, cheeks, inner limbs). Right side, before form.py
    x,y,z=P.T; n=len(P); T,ang,hw=q['Tt'],q['ang'],q['head']; h=q['h']; hx,hy,hz=np.abs(h[:,0]),h[:,1],h[:,2]; W=np.full(n,1e-6); Z=np.zeros(n)
    def add(w,f): nonlocal W,Z; W=W+w; Z=Z+w*f
    sg=lambda S:(lambda t:(np.linalg.norm(P-S.a-np.clip(t,0,1)[:,None]*(S.b-S.a),axis=1),t))(((P-S.a)@(S.b-S.a))/((S.b-S.a)@(S.b-S.a))); an=lambda S:np.arctan2(N@S.o,N@S.f); co=lambda S,a:np.cos(an(S)-np.radians(a))
    tr=np.interp(ang,[0,22,50,78,105,130,155,180],[.02,.05,.22,.42,.56,.72,.86,.92]); tr=tr-.20*np.exp(-((T-5.8)/.9)**2)*ss(125,70,ang)+.18*np.exp(-((T-4.2)/.65)**2)*ss(42,75,ang)*ss(142,108,ang); nk=ss(6.4,7.6,T); tr=tr*(1-nk)+nk*np.interp(ang,[0,40,80,110,140,180],[.02,.12,.36,.55,.84,.95])
    d=np.min([groom.seg(P,np.array(p,float),np.array(q_,float))[0] for p,q_ in(((0,-.09,1.05),(0,.05,1.55)),((0,.05,1.55),(0,.29,1.85)),((0,.29,1.85),(0,.56,1.94)))],0); add(np.exp(-(d/.27)**2*1.6)*ss(.46,.31,x)*ss(.93,1.06,z)+1e-5,tr)
    r,t=sg(UA_); add(np.exp(-(r/.155)**2*1.9)*ss(.24,.33,x),.22+.10*ss(.1,.9,t)+.55*ss(.15,-.85,co(UA_,118))); r,t=sg(FA_); add(np.exp(-(r/.125)**2*1.9)*(x>.40),.28+.16*ss(.35,1.,t)+.42*ss(.1,-.85,co(FA_,150)))
    r,t=sg(TH_); add(np.exp(-(r/.18)**2*1.9)*ss(1.32,1.10,z)*(x<.47),.34+.48*ss(.05,-.8,co(TH_,92))+.26*ss(.55,.95,co(TH_,180))*ss(1.1,.2,t)); r,t=sg(SH_); add(np.exp(-(r/.12)**2*1.9)*(x<.47)*(z<.95),.40+.40*ss(.1,-.8,co(SH_,110))); r,t=sg(MT_); add(np.exp(-(r/.10)**2*1.9)*(x<.47)*(z<.6),.54-.28*ss(.4,.95,co(MT_,0)))
    Z=Z/W; from skel import W0,HT; hd=(P-W0)@HT; o=ss(-.03,.05,hd)*(x>.45)*(z<1.22); Z=Z*(1-o)+.36*o; o=ss(.17,.12,z)*(x<.48)*(y>-.16); Z=Z*(1-o)+.46*o
    tl=q['tail']; tu=np.clip((1.235-z)/1.02,0,1.1); tz=(.10+.55*ss(.25,-.75,N@np.array((0,-.75,.66))))*(1-ss(.70,.86,tu))+.02; Z=Z*(1-tl)+tz*tl
    dz=np.interp(hy*1000,*ZRIDGE)/1000-hz; f=np.full(n,.27)-.14*np.exp(-(hx/.015)**2)*ss(-.02,.03,hy); mix=lambda f,w,v:f*(1-w)+v*w
    f=mix(f,ss(.052,.084,hx)*ss(.062,.012,hz)*ss(-.16,-.04,hy)*ss(.155,.10,hy),.74); mu=ss(.135,.175,hy); f=mix(f,mu*ss(.010,.030,dz),.60); f=mix(f,mu*ss(.016,.006,dz),.10); jq=H_.jawi(h); lo=(hz<np.interp(hy,(-.05,.07,.30),(-.10,-.075,-.075))); f=mix(f,lo*ss(-.074,-.092,jq[:,2]),.88)
    f=f+.24*np.exp(-(((hx-.046)/.013)**2+((hy-.131)/.015)**2+((hz-.084)/.013)**2)); f=f*(1-.86*ss(.021,.007,ld)); f=f*ss(.004,.017,lipd); e=q['ear']>.05; f=np.where(e,np.where(q['ei']>0,.34,.20)*(1-.8*np.clip(q['rim'],0,1)),f); Z=Z*(1-hw)+f*hw
    return np.clip(Z+.09*groom.patch(P,24.,.4)*(1-.5*hw),0,1)
def coat_ref(P,N):
    P=np.asarray(P,float); N=np.asarray(N,float); F,L,Li,K,I=groom.field(P,N); s=np.sign(P[:,0]); s[s==0]=1; h=B_.w2h(P*np.c_[s,np.ones((len(P),2))]); hN=(N*np.c_[s,np.ones((len(P),2))])@B_.HEADR; hx,hy,hz=np.abs(h[:,0]),h[:,1],h[:,2]; hw=I['head']; ear=I['ear']
    x,y,z=np.abs(P[:,0]),P[:,1],P[:,2]; mane,Tt,ang=I['mane'],I['T'],I['ang']; trunk=(1-hw)*ss(.46,.34,x)*(z>1.0)
    # volume plan: a heavy ruff and hackles, full shoulders, ragged elbows and haunches, lean waist, dry shanks
    T=np.clip(L*np.sin(np.radians(np.clip(Li,6,24)))*.86,.003,.034); S=np.clip(L/.150,.30,1.75)
    hack=np.exp(-(x/.115)**2)*ss(3.6,5.6,Tt)*trunk*ss(120,70,ang); T=T+.012*hack+.010*mane*trunk; el=np.exp(-(np.linalg.norm(np.c_[x,y,z]-(J['elbow']+[.012,-.045,-.03]),axis=1)/.085)**2); T=T+.012*el*ss(.1,.6,K); hk=np.exp(-(np.linalg.norm(np.c_[x,y,z]-(J['hock']+[0,-.03,.05]),axis=1)/.085)**2); T=T+.007*hk; T=np.clip(T,.003,.046)
    # face: short velvet from the nose back, longer over the brow, cheeks and under the jaw; bare are nose leather, lips, gums, eyelids, the inside of the ear
    q=H_.jawi(h); face=hw*(1-ear)*ss(-.02,.06,hy); sd_=padd(hx,hz); nose=ss(-.0045,.0010,sd_)*ss(.300,.313,hy); lipd=np.full(len(P),9.)
    for C,X in((H_.LIPU,h),(H_.LIPL,q)):
        A=np.array(C,float)
        for a,b in zip(A[:-1],A[1:]): d,_=groom.seg(np.c_[hx,X[:,1],X[:,2]],a,b); lipd=np.minimum(lipd,d)
    inside=(hz<np.interp(hy,[c[1] for c in H_.LIPU][::-1],[c[2] for c in H_.LIPU][::-1])-.004)&(q[:,2]>np.interp(q[:,1],[c[1] for c in H_.LIPL][::-1],[c[2] for c in H_.LIPL][::-1])+.002)&(hy>.02)&(hx<.075)
    ld=lidd(P*np.c_[s,np.ones((len(P),2))]); kf=(1-nose)*ss(.0045,.0085,lipd)*ss(.0014,.0046,ld)*(1-inside); Pf=P*np.c_[s,np.ones((len(P),2))]; na,nb=groom.patch(Pf,62.,.9),groom.patch(Pf,150.,2.6); lw_=hz<np.interp(hy,(-.05,.07,.30),(-.10,-.075,-.075)); yy=np.where(lw_,q[:,1]+.012,hy)+.013*na+.008*nb; gf=ss(.146,.048,yy); fold=ss(.142,.186,hy+.008*nb)*ss(.296,.262,hy+.006*na)*ss(-.018,.010,hz+.006*na)*ss(.070,.044,hz+.006*nb)*ss(.007,.024,hx); tf=(.42+.58*ss(.002,.018,ld))*(.0026+.0110*gf)
    Fh=np.zeros((len(P),3)); Fh[:,1]=-1; Fh[:,0]=.30*ss(.02,.07,hx)*ss(.22,.02,hy); Fh[:,2]=.30*ss(.02,.07,hz)-.35*ss(.0,-.06,hz); fd=(un(Fh)@B_.HEADR.T)*np.c_[s,np.ones((len(P),2))]; w=face*(1-np.clip(K,0,1)*ss(.10,.05,hy)); F=un(F*(1-w)[:,None]+fd*w[:,None]); F=un(F-N*(F*N).sum(1,keepdims=True)); T=T*(1-w)+tf*w; S=S*(1-w)+(.40+.42*gf)*w; K=np.where(hy>-.02,np.maximum(K*(1-face),0)+face*kf,K); br,ei=bare(P); rim=np.where(ear>.05,ss(.010,.003,_RIM),0.); K=K*np.where(inside,0,1)*br
    # outer side of the ear: short dense fur that runs to the tip, longer at the root and a loose fringe on the rim
    et,eb,ax=earaxis(); Pe=P*np.c_[s,np.ones((len(P),2))]; Ne=N*np.c_[s,np.ones((len(P),2))]; al=(Pe-eb)@ax/np.linalg.norm(et-eb); inn=(ei>0)&(ear>.05); ea_=np.where(ear>.05,1.,0)*ss(.02,.22,al); fe=(ax-Ne*(Ne@ax)[:,None])*np.c_[s,np.ones((len(P),2))]; fe=un(fe); F=np.where((ea_>.5)[:,None],fe,F); ea_=np.where(inn,1.,ea_); K=K*(1-ea_)+ea_*np.where(inn,.80,.96); T=T*(1-ea_)+ea_*np.where(inn,.0044-.0012*al,.0046-.0012*al); S=S*(1-ea_)+.40*ea_
    # hands and paws: the coat runs on over the back of the hand and the top of the paw, no cuffs
    from skel import W0,HT,HD,FN,TS; M=np.c_[s,np.ones((len(P),2))]; Pm=P*M; Nm=N*M; hd=(Pm-W0)@HT; r=np.linalg.norm(Pm-W0-hd[:,None]*HT,axis=1); on=ss(-.075,-.010,hd)*(r<.16)*(x>.45)*(z<1.22); nz=groom.patch(Pm,46); kh=ss(.235,.125,hd+.018*nz)*ss(-.30,.22,Nm@HD+.10*nz); th=np.interp(hd,[-.08,.03,.10,.24],[.014,.0085,.0060,.0035]); K=K*(1-on)+np.maximum(kh,.0)*on; T=T*(1-on)+th*on; S=S*(1-on)+np.interp(hd,[-.08,.03,.24],[.70,.55,.42])*on
    on=ss(.235,.150,z)*(x<.48)*(y>-.16); dc=np.min([np.linalg.norm(Pm-t[-1],axis=1) for t,_ in TS],0); kf=ss(-.62,-.12,Nm[:,2]+.12*nz)*ss(.016,.034,dc)*ss(.006,.024,z); tf=np.interp(z,[.02,.06,.12,.24],[.0045,.0060,.0085,.0125]); K=K*(1-on)+kf*on; T=T*(1-on)+tf*on; S=S*(1-on)+.52*on
    # one coat over the whole beast: full on back, sides, shoulders, outer arms and thighs; it shortens and thins slowly (15 to 25 cm) towards belly and inner limbs, where thin short hair remains
    f,ke,ruff=fullness(Pm,Nm,I['T'],I['ang'],hw); bo=(1-hw)*(1-ss(-.10,-.02,hd)*(x>.45)*(z<1.22))*ss(.185,.255,np.where(x<.48,z,9.))*(1-I['tail']); nz1=groom.patch(Pm,15.,.7); nz2=groom.patch(Pm,38.,2.1); f=np.clip(f+(.10*nz1+.07*nz2)*4*f*(1-f),0,1); kn=np.clip(ke+(1-ke)*ss(.0,.72,f),0,1); cap=.050-.022*ss(88,128,I['ang'])*trunk; tn=.0112+(np.minimum(np.maximum(T,.0172)+.006*ruff,cap)-.0112)*f**1.1; sn=.68+(np.maximum(S,.88)-.68)*f; K=K*(1-bo)+kn*bo; T=T*(1-bo)+tn*bo; S=S*(1-bo)+sn*bo
    # bushy tail, fullest in its middle third
    tu=np.clip((1.235-z)/1.02,0,1); tt=.018+.040*ss(.02,.40,tu)*ss(1.22,.72,tu); tl=I['tail']; T=T*(1-tl)+tt*tl; S=S*(1-tl)+1.05*tl; K=K*(1-tl)+tl
    # between the snarl folds the layers thin out hair by hair and the short hair painted on the skin (headmaps.py) goes on, so the folds stay sharp and no edge shows
    velvet=np.clip(K*hw*(1-ear),0,1); paint=fold*hw*(1-ear); fk=ss(.05,.95,paint+.26*nb+.18*na*(paint>.02)); K=K*(1-fk*(paint>.02)); T=T*(1-.66*ss(.0,.7,paint))
    # the coat thins out softly instead of ending
    bald=(1-ss(.10,.62,K)); T=T*(.22+.78*ss(.06,.85,K)); zq=dict(Tt=I['T'],ang=I['ang'],head=hw,h=h,tail=I['tail'],ear=ear,ei=ei,rim=rim); return dict(velvet=velvet,paint=paint,Z=zones(Pm,Nm,zq,lipd,ld),ld=ld,F=F,T=T,K=np.clip(K,0,1),S=S,rim=rim,ei=ei,mane=I['mane'],crest=I['crest'],ear=ear,head=hw,tail=I['tail'],face=face,amp=ss(.30,1.0,S),hack=hack,Tt=I['T'],ang=I['ang'],h=h,L=L)
_MAP=None
def back(P,N=None,k=10):    # place and normal on the body before form.py that belong to a point on (or near) the finished skin; also the triangle and its shares
    global _MAP
    if _MAP is None:
        from scipy.spatial import cKDTree
        g=np.load(HERE+'data/body3.npz'); s=np.isin(g['tpart'],['skin','lid']); T=g['tri'][:,:,0][s].astype(int); v=g['v'].astype(float); w=np.array([[1/3]*3,[.66,.17,.17],[.17,.66,.17],[.17,.17,.66]]); C=np.einsum('kj,tjd->tkd',w,v[T]).reshape(-1,3); f=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); _MAP=(cKDTree(C),v,T,g['vr'].astype(float),g['nr'].astype(float),un(f))
    kd,v,T,vr,nr,fn=_MAP; P=np.asarray(P,float); d,i=kd.query(P,k=k); i=i//4; n,m=i.shape; t=T[i].reshape(-1,3); p=np.repeat(P,m,0); a,b,c=v[t[:,0]],v[t[:,1]],v[t[:,2]]; W=closest(p,a,b,c); q=a*W[:,:1]+b*W[:,1:2]+c*W[:,2:]; e=np.linalg.norm(q-p,axis=1).reshape(n,m)
    if N is not None: e=e+.02*((fn[i]*np.asarray(N,float)[:,None]).sum(2)<.05)          # the other side of a thin part does not count
    j=e.argmin(1); r=np.arange(n)*m+j; t,W=t[r],W[r]; return (vr[t]*W[...,None]).sum(1),un((nr[t]*W[...,None]).sum(1)),t,W
def closest(p,a,b,c):       # shares of the nearest point of a triangle
    ab,ac,ap=b-a,c-a,p-a; d1,d2=(ab*ap).sum(1),(ac*ap).sum(1); bp=p-b; d3,d4=(ab*bp).sum(1),(ac*bp).sum(1); cp=p-c; d5,d6=(ab*cp).sum(1),(ac*cp).sum(1); vc=d1*d4-d3*d2; vb=d5*d2-d1*d6; va=d3*d6-d5*d4; s=np.maximum(va+vb+vc,1e-30); W=np.stack([va/s,vb/s,vc/s],1); D=lambda x:np.where(np.abs(x)<1e-20,1e-20,x)
    m=(va<=0)&(d4-d3>=0)&(d5-d6>=0); w=(d4-d3)/D((d4-d3)+(d5-d6)); W[m]=np.stack([0*w,1-w,w],1)[m]; m=(vb<=0)&(d2>=0)&(d6<=0); w=d2/D(d2-d6); W[m]=np.stack([1-w,0*w,w],1)[m]; m=(vc<=0)&(d1>=0)&(d3<=0); w=d1/D(d1-d3); W[m]=np.stack([1-w,w,0*w],1)[m]
    W[(d1<=0)&(d2<=0)]=(1,0,0); W[(d3>=0)&(d4<=d3)]=(0,1,0); W[(d6>=0)&(d5<=d6)]=(0,0,1); return np.clip(W,0,1)
def coat(P,N):              # the coat on the finished body: looked up where the point was before form.py, the hair direction laid onto the new skin
    N=un(np.asarray(N,float)); Pr,Nr,_,_=back(P,N); q=coat_ref(Pr,Nr); F=q['F']; q['F']=un(F-N*(F*N).sum(1,keepdims=True)); q['Pr']=Pr; q['Nr']=Nr; return q
