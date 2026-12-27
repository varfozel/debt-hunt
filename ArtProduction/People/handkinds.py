"""The other hands of the first person arms on the same fine mesh as the leather glove (glove.py): knitted wool, fingerless wool over bare fingers, bare hands."""
import numpy as np, cv2
import glove, handmap, handpaint, paint
from glove import A3, G, joints, rig, scratches, blob, rnd, fbm
from paint import rgb, mix, ss
GM=glove.GM
# ---------------------------------------------------------------- shapes, metres along the normal
def _pre(m,ph,Nc,C,sd):
    nz=lambda fr,seed,o=3: fbm(C.astype(np.float32),fr,o,.5,seed+40*sd); th=m.f==0; on=np.where(th,ss(1.05,1.40,m.t),ss(.34,.62,m.t)); up=(Nc*m.U).sum(1); return nz,th,on,up,np.cos(ph),np.sin(ph),np.asarray(rig()['K'])*GM.S
def _limit(d,on,co,up,most=.0010): lim=ss(.10,-.25,np.where(on>.5,co,up)); return d*(1-lim)+most*np.tanh(d/most)*lim
def wool(m,ph,rad,Nc,ex,C,sd):
    """a knitted glove: soft gathers at every joint, slack over the back, broad folds before the wrist"""
    nz,th,on,up,co,si,K=_pre(m,ph,Nc,C,sd); n0,n1,n2,n3=nz(30,3),nz(75,5),nz(170,7,2),nz(18,11,2); f,t,a=m.f,m.t,m.a; d=np.zeros(len(t)); tip=ss(2.45,3.0,t)
    for i in range(5):
        J=joints(i); w=f==i
        for j in (1,2):
            da=a-J[j]; k0=G(da,.0100)*w*np.where(th,ss(.85,1.05,t),ss(.40,.60,t)); r=da/.0066+.50*n1+.18*n2+.31*i+.27*j+.5*sd; k=np.cos(2*np.pi*r); k=np.where(k<0,-np.abs(k)**.8,.7*np.abs(k)**1.2); d+=k0*k*np.where(co>0,.00042+.00062*si**2,.00035*si**2)*ss(-.45,.15,n1+.5*n2+.25)
            for off,am in ((-.0042,.6),(.0012,1.)): d-=.00095*am*G(da-off-.0015*n1-.0008*n2*np.sign(si),.0013)*w*ss(.25,-.35,co)*ss(-.6,-.1,n2+.3)
    kb=np.clip(up*1.6,0,1)
    for i in range(4): d+=(.0016,.0018,.0015,.0011)[i]*G(m.x-K[i,0],.0100)*G(m.l-K[i,1]-.001,.0130)*kb*(1-ss(.35,.6,t)*(f>0))
    for i in range(3): xm,lm=(K[i]+K[i+1])/2; d-=.0011*G(m.x-xm,.0050)*ss(lm-.024,lm-.006,m.l)*ss(lm+.030,lm+.012,m.l)*kb
    kl=np.interp(m.x,K[::-1,0],K[::-1,1]); hb=kb*(1-ss(.1,.4,t)*(f>0))
    for off,am in ((-.0145,1.),(-.0230,.6)): d-=.00085*am*G(m.l-kl-off-.0040*n1-.0020*n2,.0021)*hb*ss(-.45,.05,n0+.5*n1+.2)*ss(.052,.040,np.abs(m.x))
    q=(m.l+m.x*(.15 if sd else .34)+.0070*n0+.0030*n1)/.0150; k=np.cos(2*np.pi*q); d+=.00125*ss(.022,.034,m.l)*ss(.098,.080,m.l)*hb*(1-th*ss(.55,.9,t))*np.where(k<0,k*.8,.9*np.abs(k)**1.3)*ss(-.35,.25,n3+.6*n0+.10)
    vx,vl=m.x-.0520,m.l-.0880; k=np.cos(np.arctan2(-vl,-vx)*6.5+1.7*n1+.9*sd); d+=.00100*G(np.hypot(vx,vl)-.021,.0130)*np.clip(up*1.4+.2,0,1)*(vx<.004)*np.where(k<0,k,.7*k)*(~((f>0)&(t>.3)))*ss(-.5,.1,n1+.2)
    pm=np.clip(-up*1.6,0,1)*(1-on)
    for dd,am in ((np.hypot(m.x-.050,m.l-.026)-.047,1.),(m.l-(.080+.16*(m.x-.01)),.8),(m.l-(.100-.30*(m.x+.01)),.8)): d-=.00085*am*G(dd-.003*n1-.0012*n2,.0018)*pm*ss(-.6,0,n0+.4)
    d+=(.00085*n0+.00060*n1+.00022*n2)*np.where(up>0,1,.55)*ss(3.1,2.6,t)-.0006*tip*np.clip(co,0,1)*on; return _limit(d,on,co,up)
def skin(m,ph,rad,Nc,ex,C,sd,old=.7,vein=.7):
    """a bare hand that has worked: sinews, veins, knuckles of bone, wrinkles over them, pads between the creases"""
    nz,th,on,up,co,si,K=_pre(m,ph,Nc,C,sd); n0,n1,n2=nz(30,3),nz(75,5),nz(190,7,2); f,t,a=m.f,m.t,m.a; d=np.zeros(len(t)); kb=np.clip(up*1.6,0,1); hand=kb*(1-ss(.1,.45,t)*(f>0))*(1-th*ss(.35,.7,t))
    class P: x,l=m.x/GM.S,m.l/GM.S
    k_=[k/GM.S for k in K]; on_=hand>.02; e,s,_=handpaint.lines2(P,[[(x*.30,.004),(x*.62,l*.5),(x,l*.97)] for x,l in k_],on_); d+=.00075*G(e,.0021)*hand*ss(.05,.35,s)*(1-ss(.84,1,s))
    e=handpaint.lines2(P,veins([k[0] for k in k_],[k[1] for k in k_],sd),on_)[0]+.0008*n1; d+=(.00030+.00060*vein)*G(e,.0014)*hand*ss(-.75,.1,n0+.2)
    for i in range(4): d+=(.0011,.0013,.0010,.0008)[i]*G(m.x-K[i,0],.0072)*G(m.l-K[i,1]-.001,.0085)*kb*(1-ss(.35,.6,t)*(f>0))
    for i in range(3): xm,lm=(K[i]+K[i+1])/2; d-=.0011*G(m.x-xm,.0042)*ss(lm-.024,lm-.006,m.l)*ss(lm+.026,lm+.012,m.l)*kb
    for i in range(5):
        J=joints(i); w=f==i
        for j in (1,2):
            da=a-J[j]; am=(1.,.6)[j-1]; g=G(da,.0062)*w*np.where(th,ss(.85,1.05,t),ss(.40,.60,t)); d+=am*g*(.00042*np.clip(co,0,1)+.00050*si**2); q=da*(1+.25*np.cos(ph*1.4))+.0010*n1; d+=(.00014+.00022*old)*am*np.cos(2*np.pi*q/.0031)*G(da,.0066)*w*ss(.15,.75,co)*np.where(th,ss(.85,1.05,t),1.)
            for off,wd in ((-.0006,.0009),(.0024,.0008)): d-=.00040*G(da-off-.0012*n1,wd*1.3)*w*ss(.05,-.50,co)*(1. if off<0 else .55)
        mid=(J[1]+J[2])/2; d+=w*ss(.1,-.6,co)*.00040*(G(a-mid,.0075)+(G(a-(J[2]+J[3])/2,.0085)))
    hb=hand; kl=np.interp(m.x,K[::-1,0],K[::-1,1]); d+=(.00010+.00016*old)*np.cos(2*np.pi*(m.l-kl+.0030*n1)/.0036)*G(m.l-kl+.004,.010)*hb*ss(-.4,.3,n0+.2)
    d+=(.00030*n1+.00012*n2)*np.where(up>0,1,.5)*ss(3.1,2.6,t); return _limit(d,on,co,up,.0009)
def veins(xk,lk,sd=0):
    g=np.random.default_rng(4+7*sd); V=[]
    for i in range(3): x0=(xk[i]+xk[i+1])/2; l0=(lk[i]+lk[i+1])/2; V.append([(x0*1.02,l0*.93),(x0*.92+g.normal()*.0022,l0*.74),(x0*.86+g.normal()*.0026,l0*.52),(x0*.62+g.normal()*.0022,l0*.27),(x0*.45,.002),(x0*.40,-.02)])
    V.append([V[0][1],(xk[1]*.95,lk[1]*.64),V[1][2]]); V.append([V[1][1],(xk[2]*1.05,lk[2]*.60),V[2][2]]); V.append([(xk[3]-.010,lk[3]*.55),(xk[3]-.006,lk[3]*.30),V[2][3]]); return V
def hem(m,lims):
    """metres from the edge of a fingerless glove, positive under the wool"""
    J=np.array([joints(i)[:4] for i in range(5)]); at=np.array([np.interp(lims[i],[0,1,2,3],J[i]) for i in range(5)]); e=at[m.f]-m.a; return np.where((m.f>0)&(m.t<-.05)|(m.f==0)&(m.t<.2),.03,np.clip(e,-.09,.03))
LIMS=np.array([1.62,.74,.76,.76,.78])      # where the wool ends on every finger: thumb before the last joint, the others behind the middle joint
def half(lims,old,vein):
    """wool on the palm, bare fingers; the edge is a rolled rib"""
    def f(m,ph,rad,Nc,ex,C,sd):
        e=hem(m,lims)+.0007*fbm(C.astype(np.float32),140,2,.5,5+sd); w=ss(-.0004,.0008,e); ins=ss(.0,.6,-np.cos(ph))*np.where(m.f==0,ss(.2,.6,m.t),ss(.36,.52,m.t)); ins=np.maximum(ins,ss(-.05,-.45,(Nc*m.U).sum(1))*(m.f==0)*ss(.55,.80,m.t)*ss(1.35,1.10,m.t)); d=wool(m,ph,rad,Nc,ex,C,sd)
        d=d*(1-ins)+.0004*np.tanh(d/.0004)*ins          # pressed flat where he grips
        return d*w+skin(m,ph,rad,Nc,ex,C,sd,old,vein)*(1-w)+w*(1-.75*ins)*(.0007*G(e-.0020,.0016)-.0004*G(e-.0050,.0012)-.0003*ss(.0010,-.0002,e))
    return f
# ---------------------------------------------------------------- what happened to one hand
def marks(c,g,sd,bk,ins,dk,mud,spots,n1,n2,n3,wool=0.):
    """grease spots and dried mud, on every hand somewhere else"""
    r=rig(); W0,X0,U0,L0=r['W'],r['L'],r['U'],r['A']; sx=np.array([1. if sd==0 else -1.,1,1]); one=np.ones_like(c.alb)
    for i,(p,R,am) in enumerate(spots): s0,rim=blob(c,(W0+(X0*p[0]+U0*p[1]+L0*p[2])/GM.S)*sx,R,c.noise(110,3,.55,20+i),n2); c.alb=c.alb*(1-am*(.75*s0+.35*rim))[...,None]; c.rough=c.rough-.12*am*s0*(1-wool)
    q=c.cells(210,31); big=ss(.40,.05,q[...,0])*(rnd(np.floor(q[...,2]*997),sd)>(.88 if sd else .93))*ss(-.1,.35,n1+.3*n3); q=c.cells(520,37); sm=ss(.36,.10,q[...,0])*(rnd(np.floor(q[...,2]*997),sd+7)>.90)*ss(-.05,.4,c.noise(33,3,.5,44)); mu=np.clip(big+.8*sm,0,1)*(.25+.75*bk)*(1-dk); c.alb=mix(c.alb,rgb(*mud)*one*(1+.25*n2)[...,None],.60*mu); c.rough=np.clip(c.rough+.10*mu,.3,.98); c.h+=.00018*mu; return mu
SPOTS=((((.020,.016,.088),.0115,.55),((-.020,.014,.066),.0065,.40),((.050,.004,.060),.0100,.50)),(((-.022,.014,.090),.0085,.42),((.012,.016,.062),.0055,.38),((.030,.010,.140),.0065,.40)))
def hollows(c,d,cv):
    hh=c.h+d
    if (~c.cov).any(): iy,ix=c.fill; hh=hh[iy,ix]
    z=(hh-cv2.GaussianBlur(hh.astype(np.float32),(0,0),.0030*c.ppm))/.00042; return np.clip(-.6*z-.5*cv,0,1.2),np.clip(.6*z+.5*cv,0,1.2)
# ---------------------------------------------------------------- wool
def paint_wool(h,sd,o):
    """o: col, gauge, row, depth, darn (finger, joints, colour) for one hand"""
    X=h.X; col=rgb(*o['col']); pale=rgb(*o['pale'])
    def f(c,dirty=1.):
        g=lambda k: c.interp(X[k])[...,0]; H=handmap.Hand(c); n1=c.noise(48,4,.55,1); n2=c.noise(230,4,.55,2); n3=c.noise(19,3,.5,3); fz=c.noise(1500,3,.6,4); fb=c.noise(620,3,.6,8); up,t,co,gap,web,kn,tip,cv,d,l,fi0,on=[g(k) for k in ('up','t','co','gap','web','kn','tip','cv','d','l','f','on')]; one=np.ones_like(c.alb)
        fi=np.clip(ss(.3,.5,t)*(fi0>.5)+ss(1.,1.3,t)*(fi0<.5),0,1); bk=np.clip(np.where(fi>.5,co,up)*1.4+.1,0,1); ins=np.clip(np.where(fi>.5,-co,-up)*1.5+.15,0,1); felt=ss(.35,.95,.62*ins+.60*tip+.55*kn*bk+.30*n1+.12*n2)
        hs,dark=handmap.knit(c,H,o['gauge'],o['row'],o['depth']*(1-.62*felt),rib=(lambda l_: ss(.0,-.01,l_-o.get('rib',.0))) if o.get('rib') else None); dark=dark*(1-.55*felt)
        c.h+=.00010*fz+.00008*fb; pl=c.cells(300,51); pill=ss(.34,.12,pl[...,0])*(rnd(np.floor(pl[...,2]*991),sd+3)>.72)*felt*ss(-.2,.3,n2+.2); c.h+=.00045*pill
        k=.55*hs-.27+.55*n2+.35*n1; al=mix(col*one,pale*one,np.clip(.10+.30*k+.36*felt+.25*pill,0,1)); al=al*(1+.20*n1+.10*n2+.16*fz+.12*fb+.10*n3)[...,None]*(1-.66*dark)[...,None]; c.alb=al; c.rough=np.clip(.94+.03*n2,.88,.99); hol,rid=hollows(c,d,cv)
        # grease and dirt of the hands: palm and finger tips; dark between the fingers
        gr=np.clip(ins*(.50+.55*n1)+.70*tip*fi*(co<.6)*(.8+.4*n2),0,1)*dirty; c.alb=c.alb*(1-.44*gr)[...,None]; c.alb=mix(c.alb,A3(.030,.022,.015)*one,np.clip(.42*hol*(.8+.4*n1)+.25*gr*dark,0,.6)); dk=np.clip(.80*gap+.80*web,0,.92); c.alb=c.alb*(1-.74*dk*(.92+.2*n2))[...,None]
        r=o['darn'][sd] if o.get('darn') else None
        if r:     # darned with another wool: threads over and under each other
            i,t0,co0,R,dc=r; J=joints(i); m=H.fi==i; u=(g('t')-t0)*float(J[2]-J[1]); w=np.arctan2(np.sin(H.phi-co0),np.cos(H.phi-co0))*.0098; e=np.hypot(u/R[0],w/R[1])+.16*n1+.10*n2; k=ss(1.02,.94,e)*m; p=.00155; a,b=np.floor(u/p),np.floor(w/p); x,y=(u/p-a-.5)*2,(w/p-b-.5)*2; ov=((a+b)%2)<.5; hh=np.where(ov,np.sqrt(np.clip(1-y*y,0,1))*(.65+.35*np.cos(x*np.pi/2)),np.sqrt(np.clip(1-x*x,0,1))*(.65+.35*np.cos(y*np.pi/2))); c.h=c.h*(1-k)+k*(.00055*hh+.00050); dc=rgb(*dc); c.alb=mix(c.alb,dc*one*(.72+.40*hh+.22*(rnd(np.where(ov,b,a+91))-.5)+.14*fz)[...,None],.96*k); c.cav=c.cav*(1-k)+k*(.45+.55*hh); q=G(e-1.03,.06)*m; c.h-=.0004*q; c.alb=c.alb*(1-.45*q)[...,None]
        marks(c,g,sd,bk,ins,dk,(112,96,76),SPOTS[sd],n1,n2,n3,1.); c.cav=np.clip(c.cav*(1-.45*np.clip(hol,0,1))*(1-.80*dk),.1,1); c.ao=np.clip(g('ao'),0,1); c.metal[:]=0; c.alb=np.clip(c.alb,.004,.85)
    return f
# ---------------------------------------------------------------- skin
def paint_skin(h,sd,o):
    X=h.X; base=handpaint.hand_skin(o['who'],o['dirt'],deep=.42)
    def f(c):
        c.nails,c.gl=h.nails,h.gl; base(c); g=lambda k: c.interp(X[k])[...,0]; n1=c.noise(48,4,.55,101); n2=c.noise(230,4,.55,102); n3=c.noise(19,3,.5,103); up,t,co,gap,web,kn,tip,cv,d,l,x,fi0=[g(k) for k in ('up','t','co','gap','web','kn','tip','cv','d','l','x','f')]; one=np.ones_like(c.alb); fi=np.clip(ss(.3,.5,t)*(fi0>.5)+ss(1.,1.3,t)*(fi0<.5),0,1); bk=np.clip(np.where(fi>.5,co,up)*1.4+.1,0,1); ins=np.clip(np.where(fi>.5,-co,-up)*1.5+.15,0,1); nail=ss(.45,.58,c.interp(c.nails)[...,0])
        # pores and fine lines that cross each other, stronger on the back
        p1=np.abs(c.noise(330,2,.5,61)); p2=np.abs(c.noise(520,2,.5,62)); ln=np.maximum(G(p1,.05),.8*G(p2,.05))*(.35+.65*bk)*(1-nail); c.h-=.00007*ln; c.alb=c.alb*(1-.07*ln)[...,None]; hol,rid=hollows(c,d,cv)
        # cold: knuckles and tips red, the back a little blue and pale
        cold=np.clip(.62*kn+.55*tip*ins+.25*np.clip(n1,0,1),0,1)*(1-nail); c.alb=c.alb*(1-cold[...,None]*A3(.02,.17,.19)); c.alb=c.alb*(1-(bk*np.clip(-n3+.1,0,1)*.6*(1-nail))[...,None]*A3(.12,.05,.0)); c.alb=c.alb*(1+.05*rid*(1-nail))[...,None]
        # dirt: in lines and folds, ground into the finger tips and the palm, a grey film on the back
        k=np.clip(o['dirt']*(.62*hol*(.8+.5*n1)+.36*ss(-.1,.6,n1+.5*n2)*(.45+.55*ins)+.45*tip*ss(-.35,.4,n1+.3*n2)+.30*np.clip(ln,0,1)*ins),0,.75)*(1-.6*nail); c.alb=mix(c.alb,A3(.052,.037,.026)*one,k); c.rough=np.clip(c.rough+.08*k-.05*cold,.33,.9); dk=np.clip(.62*gap+.65*web,0,.85); c.alb=c.alb*(1-dk[...,None]*A3(.50,.62,.66))
        if o.get('hair',0):      # thin hair on the back, lies towards the little finger and the wrist
            w=np.clip(up*1.5,0,1)*(1-fi)*ss(.012,.03,l)*ss(.110,.085,l)*ss(-.040,.0,x+.02)+.55*fi*(co>.55)*ss(.55,.7,t)*ss(.98,.85,t)*(fi0>.5); hr=strokes(c,g,w*(1-nail),int(o['hair']*c.share),11+c.key); c.alb=mix(c.alb,rgb(*o['haircol'])*one,.55*hr)
        sc=scratches(c,np.clip(.35*bk+.4*kn,0,1)*(1-nail),int(o.get('cuts',14)*c.share+.6),30+c.key,.004,.016,.00030); c.alb=mix(c.alb,rgb(120,52,42)*one,.55*sc); c.h+=.00006*sc
        marks(c,g,sd,bk,ins,dk,(96,80,62),[(p,R,a*.55) for p,R,a in SPOTS[sd]],n1,n2,n3); c.cav=np.clip(c.cav*(1-.40*np.clip(hol,0,1))*(1-.70*dk),.1,1); c.ao=np.clip(g('ao'),0,1); c.metal[:]=0; c.alb=np.clip(c.alb,.004,.85)
    return f
def strokes(c,g,w,n,seed):
    """short thin hairs that follow the hand"""
    rg=np.random.default_rng(seed); y,x=np.nonzero(c.cov&(rg.random(c.cov.shape)<w)); im=np.zeros(c.cov.shape,np.uint8); n=min(n,len(y))
    if not n: return im.astype(np.float32)
    lx=cv2.GaussianBlur(g('x').astype(np.float32),(0,0),6); ll=cv2.GaussianBlur(g('l').astype(np.float32),(0,0),6); gy,gx=np.gradient(-.75*lx-.65*ll)
    for j in rg.integers(0,len(y),n):
        dx,dy=gx[y[j],x[j]],gy[y[j],x[j]]; q=np.hypot(dx,dy)
        if q<1e-9: continue
        a=np.arctan2(dy,dx)+rg.normal(0,.28); L=(.0035+.0050*rg.random())*c.ppm; b=rg.normal(0,.35); s=np.linspace(0,1,7); p=np.stack([x[j]+L*(s*np.cos(a)-b*s*s*np.sin(a)),y[j]+L*(s*np.sin(a)+b*s*s*np.cos(a))],1); cv2.polylines(im,[np.round(p*16).astype(np.int32)],False,int(70+120*rg.random()),1,cv2.LINE_AA,4)
    return cv2.GaussianBlur(im.astype(np.float32)/255,(0,0),max(.3,.00006*c.ppm))
def paint_half(h,sd,o):
    """bare fingers out of a knitted glove without fingers: rolled edge with whip stitches, a few loose ends of yarn"""
    ws,sk=paint_wool(h,sd,o),paint_skin(h,sd,o); X=h.X
    def f(c):
        keep=lambda: {k:getattr(c,k).copy() for k in ('alb','rough','h','slope','cav','ao','metal')}; zero=keep(); sk(c); a=keep()
        for k,v in zero.items(): setattr(c,k,v)
        ws(c); e=c.interp(X['hem'])[...,0]; n=c.noise(260,3,.5,81); e=e+.0005*n; fz=c.noise(1500,3,.6,82); ph=c.interp(X['ph_'])[...,0]; m=ss(-.0002,.0003,e+.00012*fz)
        roll=ss(.0042,.0030,e)*m; k=np.floor(ph*.0098/.0032); q=(ph*.0098/.0032-k-.5)*2; tw=np.clip(np.cos(np.pi*(q+(e-.002)/.0045)),0,1)**.6; c.h+=roll*(.00055*np.sqrt(np.clip(1-((e-.0020)/.0021)**2,0,1))*(.55+.45*tw)); c.alb=c.alb*(1-roll*.45*(1-tw))[...,None]; c.cav*=1-.35*roll*(1-tw)
        for k_ in ('alb','rough','h','slope','cav','ao','metal'): b=getattr(c,k_); mm=m[...,None] if b.ndim==3 else m; setattr(c,k_,a[k_]*(1-mm)+b*mm)
        c.h+=.0013*m; sh=ss(-.0060,-.0002,e)*(1-m); c.alb=c.alb*(1-.62*sh**1.5)[...,None]; c.cav*=1-.6*sh**1.5
        # loose ends
        rg=np.random.default_rng(9+c.key); y,x=np.nonzero(c.cov&(np.abs(e-.0005)<.0004)&(c.interp(X['co'])[...,0]>-.3)); im=np.zeros(c.cov.shape,np.uint8); gy,gx=np.gradient(cv2.GaussianBlur(-c.interp(X['hem'])[...,0],(0,0),4)); N=min(int(16*c.share+rg.random()),len(y))
        for j in (rg.integers(0,len(y),N) if N>0 else ()):
            a0=np.arctan2(gy[y[j],x[j]],gx[y[j],x[j]])+rg.normal(0,.5); L=(.003+.007*rg.random())*c.ppm; b=rg.normal(0,.8); s=np.linspace(0,1,12); p=np.stack([x[j]+L*(s*np.cos(a0)-b*s*s*np.sin(a0)),y[j]+L*(s*np.sin(a0)+b*s*s*np.cos(a0))],1); cv2.polylines(im,[np.round(p*16).astype(np.int32)],False,255,max(1,int(round(.00055*c.ppm))),cv2.LINE_AA,4)
        y_=im.astype(np.float32)/255; c.alb=mix(c.alb,rgb(*o['pale'])*np.ones_like(c.alb)*(.85+.3*fz)[...,None],.85*y_); c.h+=.0004*y_; c.rough=mix(c.rough,.95*np.ones_like(c.rough),y_)
    return f
# ---------------------------------------------------------------- who wears what
KINDS=dict(
 d2=dict(shape=half(LIMS,.34,.45),hem=hem,lims=LIMS,fine=paint_half,tri=9240,look=dict(who='d2',dirt=.82,hair=0,cuts=10,col=(80,83,77),pale=(132,132,122),gauge=.0044,row=.0034,depth=.0010)),
 d3=dict(shape=lambda *a: skin(*a,.72,.75),fine=paint_skin,tri=8940,look=dict(who='d3',dirt=.75,hair=900,haircol=(150,122,88),cuts=26)),
 d4=dict(shape=wool,fine=paint_wool,tri=9200,look=dict(col=(100,44,41),pale=(158,96,88),gauge=.0038,row=.0030,depth=.0008)))
