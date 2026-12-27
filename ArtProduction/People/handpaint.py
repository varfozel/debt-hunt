# what is painted on hands: knitted gloves, sewn leather, bare skin.   Every painter runs on the smooth hand coordinates of lib/handmap.py
import numpy as np, faces
from paint import rgb, mix, ss
from handmap import Hand, knit, rig
from scipy.spatial import cKDTree
A3=lambda *x: np.asarray(x,np.float32)
PIT=np.array([.022,.017,.012],np.float32)
def bump(x,w): return np.exp(-(x/w)**2)
def grime(c,n1,n2,k,col=PIT,top=.6): g=np.clip(k,0,1)*top; c.alb=mix(c.alb,col*np.ones_like(c.alb),g); return g
def dorsal(H): return np.where(H.fing,np.cos(H.phi),H.back)
# ---------------------------------------------------------------- wool
def glove_knit(col,gauge=.0046,row=.0036,depth=.0008,rib=None,palm=.75):
    """hand knitted: stitches one can count, felted and dirty on the palm"""
    def f(c):
        H=Hand(c); hs,dark=knit(c,H,gauge,row,depth,rib=rib); n1=c.noise(48,4,.55,1); n2=c.noise(300,3,.55,2); fz=c.noise(1300,2,.6,4); up=dorsal(H); pm=ss(.25,-.45,up+.25*n1)
        c.alb=np.asarray(col,np.float32)*(1+.20*(hs-.5)+.14*n1+.08*n2+.10*fz)[...,None]*(1-.58*dark)[...,None]; c.rough=np.full_like(c.u,.95); c.alb*=(1-(1-palm)*pm)[...,None]; tip=ss(1.9,2.8,H.t)*H.fing
        c.h-=.00030*pm*ss(-.2,.5,n1)*dark; grime(c,n1,n2,.16+.45*n1+.3*n2+.35*pm*ss(-.3,.4,n2+n1)+.35*tip+.55*dark*pm+(1-c.ao)*.5,top=.50)
    return f
# ---------------------------------------------------------------- leather
def folds(c,H,n1,n4,amp=.0006,lam=.0047,palmamp=1.,j0=0):
    """creases across the fingers at the joints: fine on the back, deep on the inside. Returns the depth 0..1"""
    r=rig(); out=np.zeros_like(c.h); up=dorsal(H)
    for i,q in enumerate(r['S']):
        m=H.fi==i
        if not m.any(): continue
        for j in ((1,2) if i else (1,2)):
            d=H.a-q['joints'][j]; w=bump(d,.0080)*m*(H.t>.30); k=np.cos(2*np.pi*(d/lam+.30*n1+.12*n4)); a=np.where(up>0,.55,1.*palmamp)*(.55+.45*np.abs(up)); g=w*a*np.clip(k,-.55,.75); c.h+=amp*g; out=np.maximum(out,np.clip(-k,0,1)*w*a)
    return out
def glove_leather(col,thread=(.25,.2,.13),worn=1.,rough=.72,seam=1.,palm=None):
    """work glove: light back, dark palm, sewn along both sides of every finger, three darts on the back, creased at the joints"""
    pc=np.asarray(col,np.float32)*.45 if palm is None else np.asarray(palm,np.float32); r=rig()
    def f(c):
        H=Hand(c); n1=c.noise(55,4,.55,1); n2=c.noise(260,4,.55,2); n3=c.noise(22,3,.5,3); n4=c.noise(120,3,.5,6); q=c.cells(1100,3); up=dorsal(H); fing=H.fing
        ds=np.where(fing,(np.abs(H.phi)-1.42)*.0092,np.where(H.x<0,(np.abs(H.psi)-1.50)*.020,.05)); pm=ss(-.0008,.0008,ds)*fing+(~fing)*ss(.12,-.16,H.back+.06*n1)
        c.alb=mix(np.asarray(col,np.float32)*np.ones_like(c.alb),pc,pm*.9)*(1+.20*n1+.12*n2+.12*n3)[...,None]; c.rough=np.full_like(c.u,rough)+.09*n1+.04*n2; c.h-=.00014*np.exp(-(q[...,0]/.30)**2); c.h+=.00012*n2
        cr=folds(c,H,n1,n4,.0008)
        # the hand itself: soft folds that run out from between the knuckles, crossed by finer ones in the palm
        lon=np.sin(2*np.pi*(H.x/.0085+.45*n3+.18*n1)); k=(~fing)*ss(.50,.95,H.l/H.len)*ss(.15,.6,np.abs(up)); c.h+=.0007*lon*k; cr=np.maximum(cr,np.clip(-lon,0,1)*k*.55); k2=np.abs(c.noise(42,2,.5,41)); g=bump(k2,.07)*(~fing)*ss(.05,-.5,up)*ss(-.3,.4,n1); c.h-=.0005*g; cr=np.maximum(cr,.6*g)
        c.alb*=(1-.40*np.clip(cr,0,1))[...,None]; c.cav*=1-.45*np.clip(cr,0,1)
        kn=np.zeros_like(c.h)
        for i,s in enumerate(r['S']):
            for j,a in ((0,.7),(1,1.),(2,.7)):
                if i or j: kn=np.maximum(kn,a*bump(H.a-s['joints'][j],.0065)*(H.fi==i)*ss(.2,.9,np.cos(H.phi)))
        c.alb*=1+(A3(1.42,1.36,1.28)-1)*(kn*.55*worn*ss(-.3,.3,n1+.4*n2))[...,None]
        if seam:
            on=((fing&(H.t<2.75))|((~fing)&(H.x<0)&(H.l<H.len)))*1.; c.h-=.0010*seam*bump(ds,.0009)*on; c.h+=.0007*seam*bump(np.abs(ds)-.0019,.0010)*on; along=np.where(fing,H.a,H.l); ph=(along/.0036)%1; st=bump(np.abs(ds)-.0033,.00055)*ss(.12,.25,ph)*ss(.88,.75,ph)*on; c.alb=mix(c.alb,A3(*thread)*np.ones_like(c.alb),np.clip(st,0,1)*.8*seam); c.h+=.00025*st; c.cav*=1-.55*bump(ds,.0012)*on; c.alb*=(1-.35*bump(ds,.0010)*on)[...,None]
            e=H.edge*.030; on2=(H.edge>-.5)*(H.fi==0); c.h-=.0009*seam*bump(e,.0009)*on2; c.h+=.0006*seam*bump(np.abs(e)-.0019,.0010)*on2; c.cav*=1-.5*bump(e,.0012)*on2
            for a,b_ in c.backs: P=np.linspace(a,b_,120); d,i=c.dist(P,.010); u=i/119.; l=1-ss(.9,1,u); c.h+=.0013*bump(d,.0013)*l; c.cav*=1-.45*bump(d-.0026,.0014)*l; c.alb*=(1-.32*bump(d-.0026,.0012)*l)[...,None]
        tip=ss(2.2,2.9,H.t)*fing; gr=np.clip(.55*pm+.7*tip+.35*n1*pm+.3*n3,0,1)*worn; c.alb=mix(c.alb,c.alb*.45+A3(.008,.006,.0045),gr*.7); c.rough=np.clip(c.rough-.09*gr*(rough<.8)+.05*n2,.40,.95); grime(c,n1,n2,.2+.5*n1+.4*n2+(1-c.ao)*.6,A3(.022,.016,.011),.36)
    return f
# ---------------------------------------------------------------- skin
def polyline(P,step=.0005):
    """smooth curve through a few points of the palm plane"""
    P=np.asarray(P,float); s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))]; from scipy.interpolate import PchipInterpolator; a=np.linspace(0,s[-1],max(8,int(s[-1]/step))); return PchipInterpolator(s,P)(a),a/s[-1]
def lines2(H,curves,m,mx=.012):
    """distance to the nearest of several curves given in palm coordinates (x,l), how far along, and which"""
    Q=[polyline(p) for p in curves]; X=np.concatenate([q[0] for q in Q]); u=np.concatenate([q[1] for q in Q]); w=np.concatenate([np.full(len(q[0]),i) for i,q in enumerate(Q)]); d=np.full(H.x.shape,9.,np.float32); t=np.zeros_like(d); k=np.full(H.x.shape,-1); p=np.stack([H.x[m],H.l[m]],1)
    if len(p): e,i=cKDTree(X).query(p,distance_upper_bound=mx,workers=4); ok=np.isfinite(e); i=np.where(ok,i,0); d[m]=np.where(ok,e,9.); t[m]=u[i]; k[m]=np.where(ok,w[i],-1)
    return d,t,k
def hand_skin(cid,dirt=.5,f0=None,deep=1.):
    p=faces.SKIN[cid]; old=float(np.clip(p['age'],0,1.2)); r=rig(); Ln=r['len']; K=r['K']
    def f(c):
        H=Hand(c); fing=H.fing; pal=~fing; up=dorsal(H); T=np.asarray(p['tone'],np.float32)*A3(.93,.88,.86); n0=c.noise(24,3,.55,7); n1=c.noise(60,4,.55,1); n2=c.noise(240,4,.55,2); n3=c.noise(900,3,.6,3); inside=ss(.10,-.45,up+.12*n1); c.alb=T*(1+.05*n1+.07*n2+.05*n3)[...,None]; c.rough=np.full_like(c.u,.60)+.05*n2+.03*n1
        c.alb*=mix(np.ones_like(c.alb),A3(1.07,1.00,.97)*np.ones_like(c.alb),inside); b=np.clip(.5+.9*n0+.5*n1,0,1); c.alb*=1-b[...,None]*A3(.02,.085,.075)*(.65+.5*inside)[...,None]; c.alb*=1-np.clip(-n0-.1,0,1)[...,None]*A3(.03,.03,.09)*(1-inside)[...,None]
        red=np.zeros_like(c.h); dark=np.zeros_like(c.h)
        for i,s in enumerate(r['S']):
            m=H.fi==i
            if not m.any(): continue
            for j,a in ((1,1.),(2,.6)):
                d=H.a-s['joints'][j]; q=np.abs(H.phi); dor=ss(1.35,.35,q)*m; red=np.maximum(red,a*bump(d,.0075)*dor)
                for o,w in ((-.0050,.5),(-.0027,.9),(-.0004,1.),(.0021,.9),(.0044,.45)):
                    e=d-o*(1+.35*np.cos(q*1.6))-.0010*n1-.0004*n2; g=bump(e,.00042)*dor*w*a*(.65+.6*n2); c.h-=(.00016+.00016*old)*g; dark=np.maximum(dark,g*.55)
                pin=ss(1.55,2.35,q)*m; g=np.maximum(bump(d+.0004-.0006*n1,.00050),.7*bump(d-.0026-.0006*n1,.00045)*(j==1))*pin; c.h-=.00048*g*deep; dark=np.maximum(dark,g*.8*deep); red=np.maximum(red,.35*bump(d,.005)*pin)
            if i: e=H.a-s['joints'][0]-.0045-.0006*n1; g=bump(e,.0006)*ss(1.5,2.3,np.abs(H.phi))*m*(H.t<.6); c.h-=.00050*g*deep; dark=np.maximum(dark,g*.8*deep)
            kn=bump(H.a-s['joints'][0]+.004,.0095)*m*ss(.3,.9,np.cos(H.phi))*(i>0); red=np.maximum(red,.8*kn); g=np.clip(np.sin((H.a+.0030*n1+.0008*n2)*2*np.pi/.0034),0,1)**3; c.h-=.00007*g*kn*ss(-.4,.4,n0)
        # back of the hand: tendons to the knuckles, veins between them, an arch that joins them
        on=pal&(up>-.1); w=ss(.05,.55,up)*pal; lk=[k[1] for k in K]; xk=[k[0] for k in K]
        d,t,_=lines2(H,[[(x*.30,.004),(x*.62,l*.5),(x,l*.97)] for x,l in K],on); c.h+=.00040*bump(d,.0021)*w*ss(.05,.35,t)*(1-ss(.80,1,t))
        g_=np.random.default_rng(4); V=[]
        for i in range(3): x0=(xk[i]+xk[i+1])/2; l0=(lk[i]+lk[i+1])/2; V.append([(x0*1.02,l0*.93),(x0*.92+g_.normal()*.0022,l0*.74),(x0*.86+g_.normal()*.0026,l0*.52),(x0*.62+g_.normal()*.0022,l0*.27),(x0*.45,.002),(x0*.40,-.02)])
        V.append([(V[0][1][0],V[0][1][1]),(xk[1]*.95,lk[1]*.64),(V[1][2][0],V[1][2][1])]); V.append([(V[1][1][0],V[1][1][1]),(xk[2]*1.05,lk[2]*.60),(V[2][2][0],V[2][2][1])]); V.append([(xk[3]-.010,lk[3]*.55),(xk[3]-.006,lk[3]*.30),(V[2][3][0],V[2][3][1])])
        X=lines2(H,V,on); d=X[0]+.0007*n1; g=bump(d,.0017)*w*(.5+.5*ss(-.5,.4,n0))*(.35+.75*np.clip(p['veins'],0,1)); c.h+=(.00022+.00022*old)*g; c.alb*=1-g[...,None]*A3(.15,.05,.0)
        # inside of the hand
        I=pal&(up<.2); wi=ss(.05,-.45,up)*pal; x1,x4=xk[0]+.012,xk[3]-.010; P=[[(x1,Ln*.80),(x1*.45,Ln*.72),(x1*.12,Ln*.50),(x1*.10,Ln*.24),(x1*.22,Ln*.05)],[(x1,Ln*.82),(x1*.35,Ln*.70),(x4*.45,Ln*.52),(x4*.80,Ln*.42)],[(x4*1.02,Ln*.72),(x4*.45,Ln*.80),(x1*.18,Ln*.88),(x1*.55,Ln*1.02)],[(-.024,-.001),(0,.002),(.024,-.001)],[(-.022,-.0075),(0,-.005),(.022,-.0075)]]
        d,t,k=lines2(H,P,I); g=bump(d+.0002*n2,.00058)*wi*ss(0,.12,t)*(1-ss(.85,1,t))*np.where(k>2,.6,1.); c.h-=.00052*g*(.4+.6*deep); dark=np.maximum(dark,g*.75*deep); q2=np.abs(c.noise(95,2,.5,61)); g=bump(q2,.055)*wi*ss(-.2,.4,n1); c.h-=.00014*g*deep*deep; dark=np.maximum(dark,.25*g*deep*deep)
        tip=ss(2.35,2.95,H.t)*fing*ss(.4,-.4,np.cos(H.phi)); red=np.maximum(red,.55*tip); c.alb*=1-(np.clip(red,0,1)*(.85+.5*n1))[...,None]*A3(.05,.26,.28); c.alb*=1-dark[...,None]*A3(.24,.36,.38); c.cav*=1-.45*dark
        r1=np.abs(c.noise(420,2,.5,14)); c.h-=.00006*bump(r1,.09)*(1-inside)*(.6+old); q=c.cells(900,11); c.h-=.00006*np.exp(-(q[...,0]/.3)**2)*(1-.6*inside); ridg=np.sin((H.a*1.0+np.abs(H.phi)*.0016)*2*np.pi/.00075); c.h+=.00002*ridg*tip
        if old>.5: s1=c.noise(150,2,.5,71); sp=ss(.42,.60,s1)*(1-inside); c.alb*=1-sp[...,None]*A3(.10,.20,.26)*(old-.3)
        # nails: plate, white edge, cuticle, dirt under the edge
        nl=c.interp(c.nails)[...,0]; m=ss(.45,.58,nl); fi=np.clip(H.fi,0,4); end=np.array([q['nail'][1] for q in r['S']])[fi]; q=end-H.a+.0012*(1-np.cos(H.phi)); free=ss(.0024,.0015,q)*m; moon=ss(.0072,.0088,q)*m
        c.alb=mix(c.alb,T*A3(1.16,1.00,.98)*(1+.06*n1)[...,None],m*.85); c.alb*=1+(moon*.10)[...,None]; c.alb=mix(c.alb,rgb(196,182,158)*np.ones_like(c.alb),free*.75); c.rough=mix(c.rough,.36,m); e=bump(nl-.40,.11); c.h-=.00032*e; c.alb*=1-(e*.42)[...,None]*A3(.7,1.,1.); c.h+=.00028*m; c.h+=.00003*np.sin(H.phi*60)*m
        u=bump(q-.0022,.00035)*m; c.alb*=(1-.35*u*dirt)[...,None]; u=bump(q+.0004,.0007)*ss(1.3,.7,np.abs(H.phi))*fing*(1-m); c.alb=mix(c.alb,A3(.030,.022,.016)*np.ones_like(c.alb),np.clip(u*(.45+dirt),0,.85))
        g=np.clip(dirt*(.22+.7*n1+.5*n2+.30*red+.8*dark+.30*inside*n0)+.6*e*dirt+(1-c.ao)*.4,0,.85); c.alb=mix(c.alb,A3(.050,.036,.025)*np.ones_like(c.alb),g*.52)
        if f0 is not None:   # fingerless glove over it: cut by the finger coordinate
            sk=dict(alb=c.alb.copy(),rough=c.rough.copy(),h=c.h.copy(),slope=c.slope.copy(),cav=c.cav.copy()); c.alb[:]=.2; c.h=np.zeros_like(c.h); c.slope=np.zeros_like(c.slope); c.cav=np.ones_like(c.cav); f0(c); e=c.interp(c.gl)[...,0]; m=ss(.42,.50,e); rim=bump(e-.62,.10); c.h+=.0012*rim
            for k in ('alb','rough','h','slope','cav'): setattr(c,k,mix(sk[k],getattr(c,k),m if k!='slope' else m[...,None]))
            c.cav*=1-.4*bump(e-.36,.08); c.alb*=(1-.40*bump(e-.36,.08))[...,None]
    return f
