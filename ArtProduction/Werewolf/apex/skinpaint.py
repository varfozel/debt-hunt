# Ash-slate skin with charcoal melanin, bruised scars, wet mouth. Colours are linear, given here as sRGB numbers.
from surf import *; import body as B, head as H, groom
def C3(*c): c=np.array(c,float)/255; return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def mix(C,c,w): w=np.clip(w,0,1)[:,None]; return C*(1-w)+np.asarray(c)*w
def paint(v0,v,q,M,info):
    v0=np.asarray(v0,np.float64); x,y,z=v0.T; ax=np.abs(x); n=vnorm(v,q).astype(np.float64); m=np.c_[ax,y,z]; mn=n*np.c_[np.where(x<0,-1,1),np.ones((len(x),2))]; N=len(v)
    f1=fbm(v0,9,4,31); f2=fbm(v0,26,4,37); f3=fbm(v0,70,3,43); C=np.tile(C3(92,82,77),(N,1)); R=np.full(N,.60)
    C=mix(C,C3(52,46,45),ss(-.10,.55,f1+.35*f2)*.75); C=mix(C,C3(124,112,104),ss(.10,.65,-f1+.4*f3)*.35); C=mix(C,C3(98,60,54),ss(.15,.7,f2-.3*f1)*.24)
    back=ss(-.05,.65,-n[:,1]*.62+n[:,2]*.48); C=mix(C,C3(40,36,36),back*.88)                                                                  # dark hide where the fur grows
    hd=ss(-.03,.09,(m-B.W0)@B.HT)*(ax>.45)*(z<1.12); C=mix(C,C3(54,46,44),hd*.78); fo=ss(.34,.08,z)*(ax<.45); C=mix(C,C3(58,51,49),fo*.80)
    for F,r in B.FN:
        for p in F[:-1]: d=np.linalg.norm(m-p,axis=1); C=mix(C,C3(118,82,74),ss(.030,.010,d)*ss(0,.7,mn@B.HD)*.42*hd)
        C=mix(C,C3(38,34,34),ss(.050,.012,np.linalg.norm(m-F[-1],axis=1))*.92)
    for T,r in B.TS: C=mix(C,C3(36,33,33),ss(.055,.016,np.linalg.norm(m-T[-1],axis=1))*.92)
    pad=ss(.034,.014,z)*ss(-.2,-.7,n[:,2]); palm=hd*ss(.15,.65,-(mn@B.HD)); C=mix(C,C3(44,38,38),np.maximum(pad,palm*.85)); R=R+.14*np.maximum(pad,palm)
    for p,w in ((B.J['elbow'],.085),(B.J['knee'],.085),(B.J['hock'],.060)): C=mix(C,C3(70,57,54),ss(w,w*.35,np.linalg.norm(m-p,axis=1))*.55)
    C=mix(C,C3(78,66,74),M['vein']*.42); s=M['scar']; C=mix(C,C3(112,62,60),ss(.02,.45,s)*(1-ss(.5,.95,s))*.70); C=mix(C,C3(150,116,106),ss(.45,.95,s)*.72); R=R-.10*s
    HL=np.maximum.reduce([pad,palm,hd*ss(.02,.10,(m-B.W0)@B.HT-.02)*.90,s*.98])
    # ---- head
    hv=B.w2h(v0); hn=n@B.HEADR; hx,hy,hz=hv.T; hax=np.abs(hx); w=ss(-.14,-.03,hy)*(np.linalg.norm(hv*[1,.8,1],axis=1)<.42); I=np.nonzero(w>0)[0]
    if len(I):
        p=hv[I]; k=w[I]; c=C[I]; r=R[I]; a=np.abs(p[:,0]); y_=p[:,1]; z_=p[:,2]; q_=H.jawi(p); c=mix(c,C3(66,57,55),k*.85); c=mix(c,C3(42,37,37),k*ss(.02,.09,z_)*.55); c=mix(c,C3(98,64,58),k*ss(.16,.24,y_)*ss(-.03,.01,z_)*.35); c=mix(c,C3(62,53,53),k*ss(.20,.29,y_)*ss(.0,.03,z_)*.55)
        def field(fn,op=None): s_=Sculpt(); s_.group(.004); fn(s_); return s_.points(p.astype(np.float32))
        cav=field(H.cavity); gum=field(H.gums); ton=field(H.tongue); dl=curves(p,[(l,.01) for l in info['lu']+info['ll']],.05)[0]; lx=np.interp(q_[:,1],H.LIPL[::-1,1],H.LIPL[::-1,0]); lz=np.interp(q_[:,1],H.LIPL[::-1,1],H.LIPL[::-1,2]); ux=np.interp(y_,H.LIPU[::-1,1],H.LIPU[::-1,0]); uz=np.interp(y_,H.LIPU[::-1,1],H.LIPU[::-1,2]); out=((q_[:,2]<lz-.001)&((np.abs(q_[:,0])>lx-.007)|(q_[:,1]>.2775)))|((z_>uz+.0005)&((a>ux-.004)|(y_>.306))); mouth=np.maximum(ss(.0030,.0012,cav),ss(.0032,.0014,gum))*(1-out*(ton>.002)); f=fbm(p,60,3,5); deep=ss(.15,.02,y_)
        c=mix(c,C3(82,36,37),mouth); c=mix(c,C3(40,29,31),mouth*ss(-.10,.25,f)*.88); c=mix(c,C3(60,20,22),mouth*deep*.85); r=r*(1-mouth)+.15*mouth; t_=ss(.0028,.0010,ton); c=mix(c,C3(108,56,56),t_*.95); c=mix(c,C3(72,36,38),t_*ss(.0,.5,fbm(p,150,2,8))*.6); r=r*(1-t_)+.18*t_
        lip=ss(.0165,.0105,dl)*(1-t_); c=mix(c,C3(38,32,33),lip*.95); r=r*(1-lip)+.21*lip; nose=ss(.288,.301,y_)*ss(-.032,-.022,z_)*ss(.050,.036,a); c=mix(c,C3(33,30,31),nose); r=r*(1-nose)+.20*nose
        de=np.linalg.norm(np.c_[a,y_,z_]-(H.EYE+H.EDIR*.008),axis=1); rim=ss(.034,.021,de); c=mix(c,C3(36,30,31),rim*.92); c=mix(c,C3(88,36,33),ss(.0200,.0176,de)*.60); r=r*(1-rim*.55)+.24*rim*.55
        ear=ss(.120,.145,z_)*ss(-.03,-.06,y_)*ss(.070,.085,a); inn=ear*ss(.1,.5,hn[I][:,1]); c=mix(c,C3(56,43,41),inn*.92); c=mix(c,C3(38,34,34),ear*(1-inn)*.92); C[I]=c; R[I]=r; HL[I]=np.maximum(HL[I],np.clip(np.maximum.reduce([mouth,ss(.0190,.0110,dl),ss(.278,.292,y_)*ss(-.040,-.028,z_)*ss(.056,.040,a),ss(.0290,.0225,de)]),0,1))
    # short dark stubble everywhere the cards grow, so there is never a bare edge
    _,_,_,K_,I_=groom.field(v0,n); st=fbm(v0*np.array([1,1,.35]),210,3,71); kk=np.clip(ss(.03,.60,K_+.16*f2),0,1)*(1-np.minimum(HL,1)); C=mix(C,C3(33,30,30),kk*.90); C=C*(1+kk*np.clip(st,-.8,.9)*.55)[:,None]; R=R+kk*.10*(R>.4)
    a=((v-smooth(v,q,2))*n).sum(1); b=((v-smooth(v,q,14))*n).sum(1); C=C*np.clip(1+a[:,None]*520,.50,1.30)*np.clip(1+b[:,None]*95,.52,1.28); C=C*np.clip(1-.35*M['crease'][:,None],0,1); R=np.where(R>.4,np.clip(R-.10*ss(.1,.6,f3)+.08*ss(.0,.5,-f2),.42,.86),R); return np.clip(C,C3(30,30,30)*.75,1),R,HL
def claws(seg=9,n=10):
    from teeth import horn; o=[]
    for s,S_ in((1,'R'),(-1,'L')):
        m=vec(s,1,1)
        for k,(F,r) in enumerate(B.FN): d=unit(F[-1]-F[-2]); pal=unit(-B.HD-d*(-B.HD@d)); o.append(('Claw',f'Finger{k}.{S_}','claw',*horn((F[-1]-d*.016+B.HD*r*.14)*m,(d+B.HD*.30)*m,pal*m,.108 if k else .090,r*.66,.52,seg,n,.64,.9)))
        for k,(T,r) in enumerate(B.TS): d=unit(T[-1]-T[-2]); o.append(('Claw',f'Toe{k+1}.{S_}','claw',*horn((T[-1]+vec(0,-.006,.008))*m,vec(d[0]*.6,1,-.05)*m,vec(0,0,-1),.072,r*.60,.46,seg,n,.68,.9)))
    return o
