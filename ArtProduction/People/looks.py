# what every person wears looks like: colours, fabrics, seams, pockets, dirt
import numpy as np
from paint import rgb,mix,ss,lin
LOOK={}; PAINT={}
def painter(cid,p,g):
    t=PAINT[(cid,p.name)]
    for k in sorted(t,key=len,reverse=True):
        if g.startswith(k): return t[k]
    return t['']
def dims(c):  # of a jacket panel, from its flat shape
    R=np.abs(c.R); N=c.piece.N; g=c.grid; nf=2; nb=3; return dict(Sx=R[-1,-1,0],Hs=R[-1,-1,1],Nw=R[nf*N,-1,0],Hn=R[nf*N,-1,1],H1=R[-1,nb*N,1],Wa=R[-1,nb*N,0],Wh=R[-1,0,0],cf=R[0,0,0],Hf=R[0,-1,1])
def panel_seams(c,edges,thread=None,amp=1.):
    for e,k in edges.items():
        d,a=c.border(e); c.seam(d,a,k,thread,amp,seed=ord(e)+len(k))
# ---- fabrics
def canvas(c,col,id='book_pattern',col2=None,bump=.55,mottle=.12):
    q=c.fabric(id,.55,bump,off=c.seed,colour=False); n=c.noise(5,4,.55,3); m=c.noise(60,3,.6,4,an=(1,.35)); c.alb=np.asarray(col,np.float32)*q*(1+mottle*n+.05*m)[...,None]; c.rough=np.full_like(c.u,.86)+.05*m; c.h+=.00022*c.noise(240,2,.5,8,an=(1,.5))
    if col2 is not None: c.alb=mix(c.alb,np.asarray(col2,np.float32)*q,ss(.05,.6,n+.3*m)*.5)
def wrinkles(c,amp=.0007,f=26,an=(.45,1.5),seed=9,where=1.):
    """small pressed creases the simulation does not resolve"""
    n=c.noise(f,3,.55,seed,an=an); w=c.noise(4,2,.5,seed+1); c.h+=amp*where*(1-np.abs(n)*2.2)*ss(-.25,.45,w)
# ---- Debtor 1: rust orange work jacket, brown work trousers, dark sweater, leather boots
RUST=rgb(111,69,50); RUST2=rgb(87,58,45); CORD=rgb(54,38,28); TWINE=rgb(128,98,70)
def d1_front(c):
    canvas(c,RUST,col2=RUST2); wrinkles(c,.0008); D=dims(c); x=c.u*c.sx; c.folds(.0042,8.,(.40,1.5),61,np.exp(-(c.v/.15)**2)); c.folds(.0036,6.,(1.1,.55),65,.35+.65*ss(.45,1.,x/D['Wa'])); panel_seams(c,dict(R='felled',T='felled'),TWINE); c.bleach(ss(D['H1']+.02,D['Hs'],c.v),.55)
    c.h+=.0016*(1-ss(.036,.038,x)); c.stitch(x,c.v,.034); c.stitch(x,c.v,.0045); c.pucker(np.abs(x-.036),c.v,.0007,.014); c.cav*=1-.5*np.exp(-(np.maximum(x-.037,0)/.0025)**2)*(x>.0365)
    c.zipper(0,.0,3.,w=.006,tape=.0045,metal=(.30,.26,.18))
    y1=D['H1']+.085; x0,x1=.062,.062+.135; c.patch(x0,x1,y1-.155,y1,thread=TWINE,h=.0020,bulge=.0045); c.flap(x0-.004,x1+.004,y1-.045,y1+.012,thread=TWINE); c.button((x0+x1)/2,y1-.030,col=rgb(120,95,60)*.6,metal=1.,rough=.42,holes=False,r=.0075)
    lx0,lx1=.055,min(.245,D['Wh']-.05); c.patch(lx0,lx1,.012,.20,thread=TWINE,h=.0020,bulge=.008,seed=15)
    e=np.abs(c.v-.198); on=(x>lx0)&(x<lx1); c.cav*=1-.6*np.exp(-(e/.004)**2)*on; c.alb*=(1-.35*np.exp(-(np.maximum(.198-c.v,0)/.05)**1.2)*on*(c.v<.198)*(.6+.8*c.noise(20,3,.5,77)))[...,None]
    c.grease(np.clip(np.exp(-((c.v-.190)/.036)**2)*ss(lx0-.02,lx0+.02,x)*(1-ss(lx1-.01,lx1+.03,x))+.9*np.exp(-((c.v-(y1-.045))/.022)**2)*ss(x0-.02,x0+.01,x)*(1-ss(x1-.01,x1+.02,x))+.65*np.exp(-(x/.045)**2)+.45*np.exp(-((c.v-.13)/.10)**2-((x-.10)/.16)**2),0,1),.80)
    c.finish(wrough=.62,film=.08,hem=.55,hemz=(.84,1.12),wet=.75,grime=.60,wearamt=.75)
def d1_back(c):
    canvas(c,RUST,col2=RUST2); wrinkles(c,.0008); D=dims(c); x=c.u*c.sx; c.folds(.0042,8.,(.40,1.5),62,np.exp(-(c.v/.16)**2)); c.folds(.0032,6.,(1.1,.55),66,.5); panel_seams(c,dict(R='felled',T='felled'),TWINE); c.bleach(ss(D['H1']+.06,D['Hs'],c.v),.6); y=D['Hs']-.115; d=np.abs(c.v-y-.012*np.cos(x*9)); s=c.v-y-.012*np.cos(x*9); c.h+=.0012*(s>0); c.pucker(d,x,.0007,.014); c.stitch(np.maximum(s,-9),x,.0018); c.stitch(s,x,.0078); c.cav*=1-.4*np.exp(-(np.maximum(-s,0)/.0018)**2)*(s<.0002); c.grease(.5*np.exp(-(c.v/.06)**2),.6); c.finish(wrough=.62,film=.08,hem=.6,hemz=(.84,1.12),wet=.9,grime=.55,wearamt=.7)
def d1_sleeve(c):
    canvas(c,RUST,col2=RUST2); wrinkles(c,.0011,an=(.5,1.6)); L=c.R[...,1].max(); W=np.abs(c.R[...,0]).max(); el=(c.v/L-.46)/.13; c.folds(.0040,9.,(.45,1.5),63,np.exp(-el**2)*.9+.6*np.exp(-(c.v/.09)**2)+.25); panel_seams(c,dict(T='felled',L='felled',R='felled'),TWINE); c.bleach(ss(.75,1.,c.v/L),.55)
    c.grease(np.clip(np.exp(-(c.v/.075)**2)+.8*np.exp(-el**2)*np.clip(1.25-np.abs(np.abs(c.u)/W-.55)*2.6,0,1)+.35*np.exp(-((c.v/L-.25)/.16)**2),0,1),.80); c.finish(wrough=.62,film=.08,hem=.15,hemz=(.9,1.1),wet=.65,grime=.65,wearamt=.75)
def d1_cord(c):
    q=c.fabric('ribbed_corduroy',.8,1.1,rot=1,scale=1.5,colour=False); n=c.noise(7,4,.55,3); c.alb=CORD*q*(1+.2*n)[...,None]; c.rough=.93+0*c.u; panel_seams(c,dict(T='edge',L='edge',R='edge'),CORD*1.6); d,a=c.border('T'); c.grease(np.exp(-(d/.022)**2)+.5*np.exp(-((c.t-1.)/.35)**2),.6,.6); c.finish(wet=.45,grime=.45,worn=(1.55,1.45,1.35),wrough=.68,film=.05)
def d1_band(c):
    canvas(c,RUST2); wrinkles(c,.0010,40,(1.6,.5)); panel_seams(c,dict(T='top',B='edge'),TWINE); C=c.grid['name'][0]=='C'
    if C: c.button(.055,.028,col=rgb(120,95,60)*.6,metal=1.,rough=.42,holes=False,r=.0075)
    c.grease(np.full_like(c.u,.95 if C else .70)); c.finish(wrough=.62,film=.08,hem=.35 if not C else .2,hemz=(.80,.98),wet=.45,grime=.95,wearamt=.8)
def lining(col): 
    def f(c): q=c.fabric('rough_linen',.5,.5); c.alb=np.asarray(col,np.float32)*q; c.rough=.9+0*c.u; c.finish(wet=0,grime=.5,wearamt=0)
    return f
def work_trousers(col,knee=True):
    def f(c):
        canvas(c,col,'rough_linen',np.asarray(col)*.8,bump=.45); wrinkles(c,.0008,24,(.5,1.6)); th=np.asarray(col)*1.7; panel_seams(c,dict(R='felled',L='plain',B='edge'),th); g=c.grid['name'][0]; R=np.abs(c.R); cv=c.grid['cv']; Ln=R[0,4*c.piece.N,1]; x=c.u*c.sx
        if g=='F' and knee:
            y=Ln*.52; d=c.box(R[...,0].min()+.05,R[...,0].min()+.215,y-.13,y+.11,.02); a=c.around(R[...,0].min()+.05,R[...,0].min()+.215,y-.13,y+.11); c.h+=.0011*ss(-.0006,.0006,-d); c.stitch(-d,a,.0025); c.stitch(-d,a,.0085); c.pucker(np.abs(d),a,.0006,.014); c.cav*=1-.4*np.exp(-(np.maximum(d,0)/.002)**2)*(d>-.0004); c.alb*=(1+.22*np.exp(-((c.v-y)/.07)**2)*(d<0)*(.7+.6*c.noise(16,3,.5,61)))[...,None]
        c.finish(hem=.95,hemz=(.06,.52),wet=.45,grime=.45,wetz=.5,wrough=0.62,film=0.08)
    return f
def boot_upper(col,sole=(.018,.016,.014)):
    def f(c):
        q=c.fabric('brown_leather',.8,.8,off=c.seed); n=c.noise(9,4,.55,3); c.alb=np.asarray(col,np.float32)*q*(1+.22*n)[...,None]; c.rough=.55+.12*n; t=c.t/c.grid['cv']; s=c.s/c.grid['cu']; top=np.abs(s-.5)*c.grid['cu']   # s=.5 is the upper side
        w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum(); x=(s-.5)*w; y=c.v
        k=c.noise(48,3,.55,21,an=(1,2.2)); flex=np.exp(-((t-.36)/.075)**2)+.8*np.exp(-((t-.70)/.07)**2); c.h+=.0011*flex*(1-2.2*np.abs(k))
        # toe cap, facing with laces, heel counter
        for e,b in ((.30-.05*(np.abs(x)/.06)**2,1),): dd=(t-e)*.42; c.h+=.0011*(dd<0); c.stitch(np.abs(dd-.0+.002),x,.0); c.stitch(np.abs(dd+.0055),x,.0); c.cav*=1-.4*np.exp(-(dd/.0018)**2)
        fx=.017+.010*ss(.45,1,t); on=ss(.42,.44,t); dd=np.abs(x)-fx; c.h+=.0012*(dd>0)*(dd<.03)*on-.0016*(dd<0)*on; c.stitch(np.abs(dd-.003),y,.0)*on; c.cav*=1-.55*np.exp(-(dd/.0025)**2)*on*(dd<.001); c.alb=mix(c.alb,c.alb*.55,(dd<0)*on)
        pit=.0205; ph=((y/pit)%1)-.5; yy=ph*pit; for_=on*(t<.985)
        for sg in (1,-1):
            q2=np.hypot(x-sg*(fx+.0085),yy); m=(1-ss(.0032,.0036,q2))*for_; ring=np.exp(-((q2-.0035)/.0008)**2)*for_; c.metal=np.maximum(c.metal,ring); c.alb=mix(c.alb,np.array([.35,.30,.2],np.float32),ring); c.h+=ring*.0008; c.alb*=(1-.7*m*(1-ring))[...,None]
        lx=np.clip(np.abs(x)/(fx+.0085),0,1); 
        for sg in (1,-1): ly=yy-sg*(x/(fx+.0085))*pit*.5*1.0; dl=np.abs((ly+pit/2)%pit-pit/2); m=(1-ss(.0016,.0022,dl))*(np.abs(x)<fx+.0085)*for_; c.h=np.maximum(c.h,m*(.0028-.0010*(dl/.0022)**2)); c.alb=mix(c.alb,rgb(58,46,34)*(1+.4*np.sin((x+ly*sg)*2600))[...,None],m*.95); c.rough=mix(c.rough,.85,m)
        dt,at=c.border('T'); c.h+=.0022*(1-ss(.011,.014,dt)); c.stitch(dt,at,.015); c.alb*=(1-.25*(1-ss(.011,.014,dt)))[...,None]
        sc=np.clip(np.exp(-((t-.06)/.13)**2)*ss(-.10,.35,c.noise(36,4,.6,23))+.55*np.exp(-((t-.12)/.2)**2)*ss(.12,.4,c.noise(90,3,.6,24,an=(1,.35))),0,1); c.alb=mix(c.alb,np.asarray(col,np.float32)*np.array([2.1,2.0,1.9],np.float32)+.02,sc*.75); c.rough=mix(c.rough,.90,sc*.8); c.h-=.00025*sc
        c.finish(hem=.8,hemz=(.02,.20),wet=.5,grime=.5,worn=(1.9,1.75,1.6),wearamt=.9,wrough=.30)
    return f
def boot_sole(c):
    n=c.noise(20,4,.6,3); c.alb=rgb(38,33,29)*(1+.25*n)[...,None]; c.rough=.75+.1*n; t=c.t; k=(c.u/.0125)%1; c.h+=.0016*ss(.15,.25,k)*ss(.95,.85,k)*ss(2.1,2.3,t)*ss(3.95,3.8,t); c.stitch(np.abs(t-.6)*.01,c.u,.0,w=.0014,pitch=.005); tr=ss(4.6,4.9,t); a=((c.u*0+c.P[...,1])/.018)%1; b=((c.P[...,0])/.024+.5*np.floor(c.P[...,1]/.018))%1; c.h+=tr*.003*ss(.1,.25,a)*ss(.95,.8,a)*ss(.05,.2,b)*ss(.95,.8,b); c.finish(hem=1.,hemz=(.0,.12),wet=.4,grime=.8)
def knit(col,id='Fabric068',scale=1.,wet=.2):
    def f(c): q=c.fabric(id,.9,1.,off=c.seed,scale=scale,colour=False); n=c.noise(8,4,.55,3); c.alb=np.asarray(col,np.float32)*q*(1+.15*n)[...,None]; c.rough=.95+0*c.u; c.finish(wet=wet,grime=.3,wearamt=.2,wrough=0.82,film=0.03)
    return f
LOOK['d1']=dict(
 boots=dict(kind='boots',lod=(3,2,1),mv={'S':2},keep=.25,dens={'S':.6}),
 trousers=dict(kind='legs',lod=(6,4,2),keep=.13,rims=[(f'rm{a}{s}',a+s,'B',0,None,.0022,.5) for a in 'FB' for s in 'LR']),
 sweater=dict(kind='top',lod=(4,2,2),keep=.035,mv={'CO':3}),
 jacket=dict(kind='top',lod=(6,4,2),keep=.05,mv={'C':2,'H':2,'CO':2},rims=[('rcT','CO','T',0,None,.004,.9),('rcL','CO','L',0,None,.004,.7),('rcR','CO','R',0,None,.004,.7)]+[(f'rh{a}{s}',f'H{a}{s}','B',0,None,.003,.9) for a in 'FB' for s in 'LR']+[(f'rs{s}','C'+s,'B',0,None,.003,.9) for s in 'LR']))
PAINT[('d1','jacket')]={'F':d1_front,'B':d1_back,'S':d1_sleeve,'CO':d1_cord,'C':d1_band,'H':d1_band,'r':lining(RUST2*.55),'rc':d1_cord}
PAINT[('d1','trousers')]={'':work_trousers(rgb(74,62,50)),'r':lining(rgb(60,50,40))}
PAINT[('d1','sweater')]={'':knit(rgb(38,42,46))}
PAINT[('d1','boots')]={'U':boot_upper(rgb(78,50,31)),'S':boot_sole}
# ---- hats, bags, straps
def beanie(col,rib=.0075,id='Fabric068',wet=.55):
    def f(c):
        q=c.fabric(id,.8,.7,off=c.seed,scale=.8,colour=False); p=np.abs(np.sin(np.pi*c.u/rib)); n=c.noise(9,4,.55,3); c.h+=.0017*p**.7; c.alb=np.asarray(col,np.float32)*q*(.62+.42*p)[...,None]*(1+.16*n)[...,None]; c.rough=.95+0*c.u; fz=c.noise(420,3,.6,14); c.h+=.0002*fz; c.alb*=(1+.10*fz)[...,None]
        if c.grid['name']=='HC': d,a=c.border('T'); c.h+=.0012*(1-ss(.006,.012,d)); c.cav*=1-.3*np.exp(-(d/.002)**2)
        c.finish(wet=wet,grime=.35,wearamt=.35,worn=(1.35,1.32,1.28),wetz=.45,wrough=0.8,film=0.04)
    return f
def leather(c,col,m=1.,scale=.8,rough=.5):
    q=c.fabric('brown_leather',.8,.7*m,off=c.seed,scale=scale); n=c.noise(11,4,.55,33); return np.asarray(col,np.float32)*q*(1+.25*n)[...,None],np.full_like(c.u,rough)+.1*n
def strap(c,d,a,w,col=rgb(74,46,28),h=.0026,thread=(.28,.22,.14)):
    """leather strap painted on a surface: d signed distance to its middle line, a position along it"""
    q=np.abs(d); m=1-ss(w*.96,w*1.03,q); al,ro=leather(c,col); c.alb=mix(c.alb,al,m); c.rough=mix(c.rough,ro,m); c.h=c.h*(1-m*.7)+m*h*(1-.35*(q/w)**4); c.cav*=1-.6*np.exp(-(np.maximum(q-w,0)/.004)**2)*(q>w*.98); th=c.stitch(np.abs(q-w+.0035),a,.0)*m; c.alb=mix(c.alb,np.asarray(thread,np.float32),np.clip(th*.8,0,1)); c.wear=np.maximum(getattr(c,'wear',0*c.u),np.exp(-((q-w)/.003)**2)*m); return m
def buckle(c,x,y,w,h=.030,col=(.42,.36,.26)):
    u,v=c.u*c.sx-x,c.v-y; b=np.maximum(np.abs(u)-(w+.004),np.abs(v)-h/2); r=np.abs(b+.0022); m=1-ss(.0020,.0030,r); pin=(1-ss(.0012,.0020,np.abs(u)))*(np.abs(v+.002)<h/2); m=np.maximum(m,pin); c.metal=np.maximum(c.metal,m); c.alb=mix(c.alb,np.asarray(col,np.float32)*np.ones_like(c.alb),m); c.rough=mix(c.rough,.38,m); c.h=np.maximum(c.h,m*.0050); c.cav*=1-.5*np.exp(-(np.maximum(b,0)/.003)**2)*(b>0)
def pack_body(col,leath=rgb(70,44,28),base=1.75,corner=True):
    def f(c):
        canvas(c,col,'rough_linen',np.asarray(col)*.78,bump=.7); wrinkles(c,.0011,20,(1,1)); cu=c.grid['cu']; s=(c.s/cu*8-1)%2; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum()/8; d=np.minimum(s,2-s)*w
        if corner: c.seam(d,c.v,'plain',None,1.2,7); c.h+=.0018*np.exp(-(d/.0028)**2); c.alb*=(1-.18*np.exp(-(d/.003)**2))[...,None]
        if base: m=1-ss(base-.02,base+.02,c.t); al,ro=leather(c,leath); c.alb=mix(c.alb,al,m); c.rough=mix(c.rough,ro,m); c.h+=.0014*m; e=np.abs(c.t-base)*.06; c.stitch(e,c.u,.003); c.stitch(e,c.u,.0075); c.cav*=1-.4*np.exp(-(e/.002)**2)*(c.t>base)
        c.finish(hem=.35,hemz=(.95,1.2),wet=.75,grime=.6,wrough=0.6,film=0.1)
    return f
def pack_flap(col,xs=(.085,),y=.07,leath=rgb(70,44,28),w=.013):
    def f(c):
        canvas(c,col,'rough_linen',np.asarray(col)*.78,bump=.7); wrinkles(c,.0010,20,(1,1)); panel_seams(c,dict(T='edge',L='edge',R='edge'),np.asarray(col)*1.7); top=c.R[...,1].max()
        for x in xs:
            for sg in (1,-1) if x else (1,): m=(c.v>top*.30); d=(c.u-sg*x); q=np.where(m,d,9.); strap(c,q,c.v,w,leath); c2=c.sx; c.sx=1; buckle(c,sg*x,top-.045,w); c.sx=c2
        c.finish(wet=.95,grime=.5,wrough=0.58,film=0.1)
    return f
def pack_pocket(col):
    def f(c): canvas(c,col,'rough_linen',np.asarray(col)*.78,bump=.7); wrinkles(c,.0010,26,(1,1)); e=np.abs(c.t-3.6)*.05; c.stitch(e,c.u,.003); c.stitch(e,c.u,.008); c.h+=.0010*(c.t>3.6); c.cav*=1-.4*np.exp(-(e/.002)**2); c.finish(hem=.2,hemz=(.95,1.2),wet=.7,grime=.65,wrough=0.6,film=0.1)
    return f
def blanket(col,stripe,xs=.125,r=.0085,leath=rgb(70,44,28)):
    def f(c):
        q=c.fabric('knitted_fleece',.7,1.1,off=c.seed,colour=False); n=c.noise(9,4,.55,3); c.alb=np.asarray(col,np.float32)*q*(1+.18*n)[...,None]; c.rough=.96+0*c.u; x=c.P[...,0]; ax=np.abs(x-x[c.cov].mean() if c.cov.any() else x); half=ax[c.cov].max(); end=(c.t<1.02)|(c.t>5.98); th=c.s/c.grid['cu']
        for a,b in ((.045,.012),(.068,.004)): m=np.exp(-((half-ax-a)/b)**4); c.alb=mix(c.alb,np.asarray(stripe,np.float32)*q,m*(~end))
        rr=np.minimum(c.t,7-c.t)*.9*.066; k=(rr/r-th)%1; g=np.exp(-((k-.5)/.16)**2)*end; c.h-=.0045*g; c.cav*=1-.75*g; c.alb*=(1-.35*g)[...,None]; c.h+=.0008*c.noise(30,3,.55,8)
        k=(~end); strap(c,np.where(k,ax-xs,9.),c.u,.013,leath); c.finish(wet=.9,grime=.5,wetz=.25,wrough=0.76,film=0.05)
    return f
def strap_leather(col=rgb(70,44,28),pad=True):
    def f(c):
        al,ro=leather(c,col); c.alb=al; c.rough=ro; e=np.minimum(np.abs(c.t-1),np.abs(c.t-2)); w=np.abs(c.R[0,-1,1]-c.R[0,0,1]); d=np.where((c.t>1)&(c.t<2),np.minimum(c.t-1,2-c.t)*w*.9,0); th=c.stitch(d,c.u,.0045)*((c.t>1)&(c.t<2)); c.alb=mix(c.alb,np.array([.26,.20,.13],np.float32),np.clip(th*.8,0,1)); c.wear=np.exp(-(e/.10)**2)
        c.h*=.35; k=np.abs(c.noise(26,3,.55,5,an=(1.,.3))); c.h-=.00035*np.exp(-(k/.05)**2); c.rough=np.clip(c.rough+.12,0,1); c.finish(wet=.45,grime=.6,worn=(1.8,1.65,1.5),wrough=.42)
    return f
OD=rgb(84,80,54); NECK=[('rn','CO','T',0,None,.0045,1.2,2)]
LOOK['d1']['jacket'].update(keep=.16,skirt=dict(front=(.80,0.),back=(.35,0.),z=(.05,-.08)),lod=(5,3,2),arms=('S','C','rs'),armlod=(7,4,0)); LOOK['d1']['trousers'].update(lod=(5,3,2),open=.05); LOOK['d1']['sweater'].update(zmin=lambda b: b.J['Neck'][2]-.075,open=.02,lod=(3,2,1),rims=NECK)
LOOK['d1']['trousers'].update(lod=(4,3,2))
LOOK['d1'].update(
 hat=dict(kind='rigid',bone='Head',sheet='head',lod=(3,2,1),keep=.02,low=(1,3,5),dens={'*':.8},rims=[('rk','HC','T',0,None,.0045,.6)]),
 pack=dict(kind='rigid',bone='Pack',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.04,dens={'*':.62}),
 packpocket=dict(kind='rigid',bone='Pack',sheet='head',lod=(2,2,1),low=(1,3,8),keep=.03,dens={'*':.62}),
 packflap=dict(kind='rigid',bone='Pack',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.05,dens={'*':.62},rims=[('rfT','PF','T',0,None,.004,.5),('rfL','PF','L',0,None,.004,.4),('rfR','PF','R',0,None,.004,.4)]),
 roll=dict(kind='rigid',bone='Pack',sheet='head',lod=(2,2,1),low=(1,2,4),keep=.04,dens={'*':.62}),
 straps=dict(kind='chest',sheet='head',lod=(5,3,1),low=(1,2,3),keep=.05,mv={'T':1},dens={'*':.62},wsmooth=6))
PAINT[('d1','hat')]={'':beanie(rgb(62,60,58)),'r':beanie(rgb(48,46,44))}
PAINT[('d1','pack')]={'':pack_body(OD)}; PAINT[('d1','packpocket')]={'':pack_pocket(OD)}; PAINT[('d1','packflap')]={'':pack_flap(OD),'r':lining(OD*.6)}
PAINT[('d1','roll')]={'':blanket(rgb(88,86,80),rgb(120,52,40))}; PAINT[('d1','straps')]={'':strap_leather()}
# ================================================================ shared pieces of outer clothes
def placket(c,x0,x1,snaps,side=1,thread=None,y0=.02,y1=9.,snap=dict(col=(.30,.27,.20),metal=1.,rough=.38,holes=False,r=.0070),h=.0026,only=None):
    """flap over the front closure, from x0 to x1 of the wearer's left panel, with fasteners"""
    x=c.u*c.sx; L=c.grid['name']=='FL'
    if L: on=(x<x1)*1.; c.h+=h*(1-ss(x1-.0008,x1+.0008,x)); c.cav*=1-.5*np.exp(-(np.maximum(x-x1,0)/.003)**2)*(x>x1-.0005); th=np.maximum(c.stitch(np.abs(x-x1),c.v,.0045),c.stitch(np.abs(x-x0),c.v,.0045)); c.pucker(np.abs(x-x1),c.v,.0006,.012)
    else: d,a=c.border('L'); c.h-=.0010*np.exp(-(d/.002)**2); c.cav*=1-.55*np.exp(-(d/.0035)**2); th=0*x
    if thread is not None: c.alb=mix(c.alb,np.asarray(thread,np.float32),np.clip(th*.85,0,1))
    c.wear=np.maximum(getattr(c,'wear',0*x),np.exp(-((x-x1)/.003)**2)*.8*L)
    if L:
        for y in snaps: c.button((x0+x1)/2,y,**snap)
def belt(c,y,h=.030,thread=None,amp=1.):
    """drawcord casing around the waist: two rows of stitches and gathers"""
    for s in (0,h): d=np.abs(c.v-y-s); c.pucker(d,c.u,.0011*amp,.035,.016,seed=31); th=c.stitch(d,c.u,.0); c.cav*=1-.25*np.exp(-(d/.003)**2); c.alb=c.alb if thread is None else mix(c.alb,np.asarray(thread,np.float32),np.clip(th*.8,0,1))
    c.h+=.0010*ss(0,.004,c.v-y)*ss(0,.004,y+h-c.v)
def yoke(c,y,curve=0.,thread=None,raise_=.0012,cape=False):
    x=c.u*c.sx; s=c.v-y-curve*np.cos(np.abs(x)*9); c.h+=raise_*(s>0); c.pucker(np.abs(s),x,.0006,.014,seed=33); th=np.maximum(c.stitch(s,x,.0018),c.stitch(s,x,.0078)); c.cav*=1-(.65 if cape else .4)*np.exp(-(np.maximum(-s,0)/(.006 if cape else .0018))**2)*(s<.0002); c.wear=np.maximum(getattr(c,'wear',0*x),np.exp(-(s/.003)**2)*.8)
    if thread is not None: c.alb=mix(c.alb,np.asarray(thread,np.float32),np.clip(th*.8,0,1))
def hip_pocket(c,D,thread,x0=.055,w=.165,y0=.10,h=.19,flap=True,snap=True,seed=15,bulge=.006,hf=.055):
    x1=min(x0+w,D['Wa']-.03); c.patch(x0,x1,y0,y0+h,thread=thread,h=.0015,bulge=bulge,seed=seed)
    if flap: c.flap(x0-.004,x1+.004,y0+h-.045,y0+h-.045+hf,thread=thread,seed=seed+1); 
    if snap: c.button((x0+x1)/2,y0+h-.030,col=(.30,.27,.20),metal=1.,rough=.4,holes=False,r=.0068)
def fade(c,mask,k,to=(1.5,1.45,1.4)): c.alb*=1+(np.asarray(to,np.float32)-1)*np.clip(mask*k,0,1)[...,None]
# ---- Debtor 2: moss green parka, dark jeans, rubber boots
MOSS=rgb(68,75,47); MOSS2=rgb(54,60,40); MT=rgb(48,52,32)
def parka(c):
    canvas(c,MOSS,'stretch_poplin',MOSS2,bump=.5); wrinkles(c,.0009,24,(.6,1.4)); n=c.grid['name']; g=n[0]
    if n[:2]=='HD': return
    D=dims(c); x=c.u*c.sx; wy=D['H1']*.52
    if g=='F': panel_seams(c,dict(R='felled',T='felled'),MT); yoke(c,D['H1']+.13,0,MT,.0012,True); placket(c,-.02,.045,[.05,.17,.29,.41,.53,.65,.77],thread=MT); belt(c,wy,thread=MT); hip_pocket(c,D,MT,.060,.17,.07,.20)
    elif g=='B': panel_seams(c,dict(R='felled',T='felled'),MT); yoke(c,D['Hs']-.13,.0,MT,.0012,True); belt(c,wy,thread=MT); d=np.abs(x)+9*(c.v>.20); c.h-=.0012*np.exp(-(d/.002)**2); c.cav*=1-.5*np.exp(-(d/.004)**2)
    else: panel_seams(c,dict(T='felled',L='felled',R='felled',B='edge'),MT); y=.055; m=(np.abs(c.v-y)<.017)*(np.abs(c.u-.02)<.055); c.h+=.0022*m; c.cav*=1-.4*np.exp(-(np.abs(np.abs(c.v-y)-.017)/.0025)**2)*(np.abs(c.u-.02)<.055); c.button(.055*c.sx,y,col=(.30,.27,.20),metal=1.,rough=.4,holes=False,r=.0068); L=c.R[...,1].max(); d=c.box(-.075,.075,L*.36,L*.62,.02); c.h+=.0011*ss(-.0006,.0006,-d); c.stitch(-d,c.v+c.u,.0025); c.cav*=1-.35*np.exp(-(np.maximum(d,0)/.002)**2)*(d>-.0004)
    if g=='F': c.grease(np.clip(.9*np.exp(-((c.v-.225)/.035)**2)*ss(.04,.08,x)*(1-ss(.22,.26,x))+.6*np.exp(-((x-.02)/.05)**2),0,1),.7)
    elif g=='S': L=c.R[...,1].max(); c.folds(.0036,9.,(.45,1.5),63,np.exp(-((c.v/L-.46)/.13)**2)+.25); c.grease(np.exp(-(c.v/.065)**2)+.5*np.exp(-((c.v/L-.46)/.12)**2),.75)
    if g in 'FB': c.folds(.0040,6.,(1.2,.45),64,.35+.65*np.exp(-((c.v-wy)/.10)**2)); c.bleach(ss(D['H1']+.05,D['Hs'],c.v),.5)
    c.finish(hem=.55,hemz=(.60,1.0),wet=.85,grime=.55,wrough=0.56,film=0.12)
def parka_hood(c):
    canvas(c,MOSS,'stretch_poplin',MOSS2,bump=.5); wrinkles(c,.0010,26,(1.2,.8)); cu=c.grid['cu']; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum()/cu
    for s0 in (cu*.36,cu*.64): d=np.abs(c.s-s0)*w; c.seam(d,c.v,'felled',MT,1.2,int(s0*10))
    d,a=c.border('B'); c.seam(d,a,'plain',None,1.4,3); c.stitch(d,a,.026); c.h+=.0012*(1-ss(.024,.027,d)); c.pucker(np.abs(d-.026),a,.0012,.02,.014); c.cav*=1-.3*np.exp(-((d-.027)/.002)**2); c.seam(*c.border('T'),'felled',MT); c.finish(wet=1.,grime=.35,wetz=.25,wrough=0.56,film=0.12)
def jeans(col=rgb(44,52,66),thread=rgb(134,96,50),fa=.55,boot=None,hem=(.06,.5),hk=.8):
    def f(c):
        q=c.fabric('denim_fabric_04',.55,.8,off=c.seed,colour=False); n=c.noise(6,4,.55,3); c.alb=np.asarray(col,np.float32)*q*(1+.15*n)[...,None]; c.rough=.88+0*c.u; wrinkles(c,.0009,26,(.5,1.6)); panel_seams(c,dict(R='felled',L='plain',B='edge'),thread); g=c.grid['name'][0]; R=np.abs(c.R); Ln=R[0,4*c.piece.N,1]; xm=(R[...,0].min()+R[...,0].max())/2; x=c.u*c.sx
        if g=='F': k=np.exp(-((c.v-Ln*.55)/.10)**2-((x-xm)/.055)**2)+.8*np.exp(-((c.v-Ln*.86)/.14)**2-((x-xm)/.05)**2); fade(c,k*(1+.5*n),fa,(2.0,1.95,1.85))
        else: fade(c,np.exp(-((c.v-Ln*.55)/.16)**2-((x-xm)/.07)**2),fa*.4,(1.7,1.65,1.6))
        c.finish(hem=hk,hemz=hem,wet=.4,grime=.4,worn=(1.9,1.85,1.75),wearamt=.8,wetz=.5,wrough=0.62,film=0.08)
    return f
def rubber(col,band=(.02,.02,.02),gloss=.30):
    def f(c):
        n=c.noise(12,4,.55,3); n2=c.noise(160,3,.55,4); c.alb=np.asarray(col,np.float32)*(1+.14*n)[...,None]*np.ones_like(c.alb); c.rough=np.full_like(c.u,gloss)+.08*n+.04*n2; t=c.t/c.grid['cv']; s=c.s/c.grid['cu']; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum(); x=(s-.5)*w; k=c.noise(40,3,.55,21,an=(1,2.4)); flex=np.exp(-((t-.42)/.10)**2)+.7*np.exp(-((t-.72)/.09)**2); c.h+=.0016*flex*(.5-2.0*np.abs(k)); c.h+=.00006*n2
        e=np.minimum(s,1-s)*w; c.h+=.0010*np.exp(-(e/.004)**2); dt,at=c.border('T'); c.h+=.0020*(1-ss(.016,.018,dt)); c.cav*=1-.4*np.exp(-((dt-.018)/.002)**2); c.alb=mix(c.alb,np.asarray(band,np.float32)*np.ones_like(c.alb),(1-ss(.016,.018,dt))*.6)
        z=(t-.30)*.42; c.h+=.0011*(z<0); c.cav*=1-.3*np.exp(-(z/.002)**2); c.h+=.0008*(np.abs(((c.v/.012)%1)-.5)<.3)*(t<.10)
        c.finish(hem=.95,hemz=(.03,.27),wet=.55,grime=.35,worn=(1.4,1.4,1.4),wearamt=.4,wrough=.18)
    return f
GREY=rgb(58,60,62)
def daypack(c):
    canvas(c,GREY,'rough_linen',GREY*.8,bump=.6); wrinkles(c,.0010,22,(1,1)); cu=c.grid['cu']; s=(c.s/cu*8-1)%2; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum()/8; d=np.minimum(s,2-s)*w; c.seam(d,c.v,'plain',None,1.1,7); c.h+=.0018*np.exp(-(d/.0028)**2)
    fr=np.clip(np.sin(c.s/cu*2*np.pi-np.pi/2),0,1); q=np.abs(c.t-4.55)*.09; m=(1-ss(.0085,.0095,q))*(fr>.05); c.alb=mix(c.alb,rgb(16,16,17)*np.ones_like(c.alb),m); ph=(c.u/.0034)%1; k=(1-ss(.0022,.0030,q))*(.4+.6*(np.abs(ph-.5)<.28))*(fr>.05); c.h+=.0016*k-.0006*m; c.rough=mix(c.rough,.45,k); c.alb=mix(c.alb,rgb(52,52,54)*np.ones_like(c.alb),k*.8)
    for sg in (1,-1): x=np.abs(c.P[...,0]-sg*.095); on=(fr>.5)*(c.t<4.3); mm=(1-ss(.0095,.0105,x))*on; c.h+=.0018*mm; c.alb=mix(c.alb,rgb(24,24,25)*np.ones_like(c.alb),mm); c.cav*=1-.4*np.exp(-((x-.011)/.002)**2)*on
    c.finish(hem=.3,hemz=(.95,1.2),wet=.9,grime=.5,wrough=0.52,film=0.15)
def webbing(col=rgb(30,31,33),pad=rgb(52,54,56)):
    def f(c): q=c.fabric('rough_linen',.5,.9,scale=.6); al=np.where((c.u<c.R[...,0].min()+.58*(c.R[...,0].max()-c.R[...,0].min()))[...,None],np.asarray(pad,np.float32),np.asarray(col,np.float32)); c.alb=al*q; c.rough=.85+0*c.u; w=np.abs(c.R[0,-1,1]-c.R[0,0,1]); d=np.where((c.t>1)&(c.t<2),np.minimum(c.t-1,2-c.t)*w*.9,0); c.stitch(d,c.u,.0045); c.h+=.0010*ss(.002,.010,d); c.finish(wet=.7,grime=.5,wrough=0.55,film=0.12)
    return f
LOOK['d2']=dict(
 boots=dict(kind='boots',lod=(3,2,1),mv={'S':2},keep=.25,dens={'S':.6,'*':.8},rims=[('rbL','UL','T',0,None,.004,.35),('rbR','UR','T',0,None,.004,.35)]),
 trousers=dict(kind='legs',lod=(5,3,2),keep=.12,open=.05),
 sweater=dict(kind='top',lod=(3,2,1),keep=.035,mv={'CO':3},zmin=lambda b: b.J['Neck'][2]-.075,open=.02,rims=NECK),
 jacket=dict(kind='top',legs=.75,skirt=1,hood=1,lod=(5,3,2),keep=.05,arms=('S','rs'),armlod=(8,4,0),rims=[('rhT','HD','B',0,None,.006,2.6,2)]+[(f'rh{a}{s}',f'{a}{s}','B',0,None,.003,.4) for a in 'FB' for s in 'LR']+[(f'rs{s}','S'+s,'B',0,None,.003,.4) for s in 'LR'],dens={'H':.8}),
 pack=dict(kind='rigid',bone='Pack',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.04,dens={'*':.62}),
 packpocket=dict(kind='rigid',bone='Pack',sheet='head',lod=(2,2,1),low=(1,3,8),keep=.03,dens={'*':.62}),
 straps=dict(kind='chest',sheet='head',lod=(5,3,1),low=(1,2,3),keep=.05,mv={'T':1},dens={'*':.62},wsmooth=6))
PAINT[('d2','jacket')]={'':parka,'HD':parka_hood,'r':lining(MOSS2*.7),'rh':lining(rgb(44,42,36))}; PAINT[('d2','trousers')]={'':jeans(hem=(.30,.75),hk=.7)}; PAINT[('d2','sweater')]={'':knit(rgb(58,52,46))}
PAINT[('d2','boots')]={'U':rubber(rgb(38,44,34)),'S':boot_sole,'r':rubber(rgb(24,26,22))}; PAINT[('d2','pack')]={'':daypack}; PAINT[('d2','packpocket')]={'':pack_pocket(GREY)}; PAINT[('d2','straps')]={'':webbing()}
# ---- Debtor 3: mustard oilskin coat, brimmed hat, satchel
MUST=rgb(132,99,44); MUST2=rgb(108,78,36); MTH=rgb(80,58,28); BR=rgb(62,42,28)
FIRST=False        # True while the first person arms are painted: there the cloth is seen from 40 cm
def waxed(c):
    """oilskin from 40 cm: dull cloth, the wax has gathered in patches, soft light ridges where it is rubbed, dust and mud in the weave"""
    n0=c.noise(9,4,.55,81); n1=c.noise(31,4,.55,82); n2=c.noise(120,3,.6,83); n3=c.noise(520,3,.6,84); r=np.clip(1-np.abs(c.noise(12,3,.45,67,an=(.4,1.7)))*2.6,0,1); r=r*r*ss(-.35,.30,c.noise(5,2,.5,85))
    c.alb*=(1+.10*n1+.10*n2+.12*n3)[...,None]; w=ss(.05,.55,n0+.45*n1); c.alb*=(1-.30*w)[...,None]; c.alb=mix(c.alb,(c.alb*.55+c.alb.mean(-1,keepdims=True)*.45)*1.42,np.clip(r*(.55+.6*n2)*(1-.6*w),0,.75)); c.rough=np.clip(.74+.07*n1+.06*n2-.13*w+.08*r,.45,.95)
    c.h+=.00010*n3+.00022*n2; m=ss(.30,.75,c.noise(16,4,.6,86)+.35*n2)*.45; c.alb=mix(c.alb,np.array([.090,.072,.050],np.float32)*(1+.3*n2)[...,None],m); c.rough=np.maximum(c.rough,.9*m)
def oilskin(c):
    q=c.fabric('stretch_poplin',.6 if FIRST else .35,.9 if FIRST else .35,off=c.seed,colour=False); n=c.noise(5,4,.55,3); c.alb=MUST*q*(1+.12*n)[...,None]; c.alb=mix(c.alb,MUST2*q,ss(.0,.6,n+.4*c.noise(14,3,.55,4))*.55); c.rough=.52+.08*n; wrinkles(c,.0010,17,(.7,1.2)); k=np.abs(c.noise(55,3,.55,71)); cr=np.exp(-(k/.035)**2)*ss(0,.5,c.noise(6,3,.5,72)); cr=cr*0 if FIRST else cr; c.h-=.0003*cr; c.alb*=1-(.25*cr)[...,None]
    g=c.grid['name'][0]; D=dims(c)
    if g=='F': panel_seams(c,dict(R='felled',T='felled'),MTH); yoke(c,D['H1']+.045,0,MTH,.0018,True); placket(c,-.022,.042,[.10,.24,.38,.52,.66,.80,.92],thread=MTH); hip_pocket(c,D,MTH,.065,.17,.24,.19)
    elif g=='B': panel_seams(c,dict(R='felled',T='felled'),MTH); yoke(c,D['H1']+.03,.010,MTH,.0018,True); x=np.abs(c.u)+9*(c.v>.34); c.h-=.0015*np.exp(-(x/.002)**2); c.cav*=1-.55*np.exp(-(x/.004)**2); c.stitch(x,c.v,.006)
    else: panel_seams(c,dict(T='felled',L='felled',R='felled'),MTH)
    if g=='F': c.grease(np.clip(.9*np.exp(-((c.v-.40)/.04)**2)*ss(.045,.085,c.u*c.sx)*(1-ss(.22,.26,c.u*c.sx))+.5*np.exp(-(c.u/.05)**2),0,1),.6,.42)
    if g in 'FB': c.folds(.0045,5.,(1.3,.35),64,.30+.70*(1-ss(.0,.5,c.v)))
    if g=='S': L=c.R[...,1].max(); c.folds(.0042,9.,(.45,1.5),63,np.exp(-((c.v/L-.46)/.13)**2)+.25)
    if g=='S' and FIRST: c.folds(.0052,11.,(.4,1.7),67,.25+.75*np.exp(-(c.v/.16)**2)); c.folds(.0026,27.,(.35,1.3),73,.30+.70*np.exp(-(c.v/.13)**2)); c.folds(.0011,60.,(.6,1.2),74,.8); waxed(c)
    c.finish(hem=.62,hemz=(.42,.90),wet=.25 if FIRST else .9,grime=.75 if FIRST else .50,worn=(1.35,1.3,1.2),wrough=0.60 if FIRST else 0.33,film=0.25)
def oil_band(c):
    q=c.fabric('stretch_poplin',.6 if FIRST else .35,.9 if FIRST else .35,off=c.seed,colour=False); c.alb=MUST*q*(1+.1*c.noise(6,3,.5,3))[...,None]; c.rough=.52+0*c.u; wrinkles(c,.0008,30,(1.4,.6)); panel_seams(c,dict(T='top',B='edge'),MTH)
    if FIRST: waxed(c); d,a=c.border('B'); n=c.noise(45,3,.55,88); c.alb*=1+np.array([.55,.50,.42],np.float32)*(np.exp(-(d/.0022)**2)*ss(-.35,.3,n))[...,None]; c.grease(.8*np.exp(-(d/.016)**2)*(.7+.6*n),.6,.55)
    c.finish(hem=.1,wet=.25 if FIRST else .6,grime=.85 if FIRST else .7,wrough=0.60 if FIRST else 0.36,film=0.25)
def cord_collar(col):
    def f(c): q=c.fabric('ribbed_corduroy',.8,.9,rot=1,colour=False); n=c.noise(7,4,.55,3); c.alb=np.asarray(col,np.float32)*q*(1+.2*n)[...,None]; c.rough=.9+0*c.u; panel_seams(c,dict(T='edge',L='edge',R='edge'),np.asarray(col)*1.6); c.finish(wet=.7,grime=.35,worn=(1.35,1.3,1.25),wrough=0.7,film=0.05)
    return f
def felt_hat(col,band=rgb(40,28,20)):
    def f(c):
        q=c.fabric('fabric_leather_01',.6,.55,off=c.seed,colour=False); n=c.noise(9,4,.55,3); c.alb=np.asarray(col,np.float32)*q*(1+.2*n)[...,None]; c.rough=.62+.1*n; wrinkles(c,.0008,20,(1,1))
        if c.grid['name']=='HS': d,a=c.border('B'); al,ro=leather(c,band); m=1-ss(.0165,.0178,np.abs(d-.020)); c.alb=mix(c.alb,al,m); c.rough=mix(c.rough,ro,m); c.h+=.0022*m; c.cav*=1-.45*np.exp(-(np.maximum(np.abs(d-.020)-.018,0)/.003)**2)*(1-m); cu=c.grid['cu']; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum()/cu; s=c.s%(cu/2); c.seam(np.minimum(s,cu/2-s)*w,c.v,'plain',None,1.2,5); t=np.abs(c.t-3.3)*.06; c.seam(t,c.u,'plain',None,1.2,6)
        else:
            d,a=c.border('T'); 
            for k in range(6): c.stitch(d,a,.006+.011*k,w=.0010)
            c.seam(d,a,'edge',None,1.,8)
        c.finish(wet=1.,grime=.45,wetz=.3,worn=(1.5,1.42,1.35),wrough=0.58,film=0.06)
    return f
def satchel_body(col):
    def f(c): c.alb,c.rough=leather(c,col); wrinkles(c,.0009,18,(1,1)); cu=c.grid['cu']; s=(c.s/cu*8-1)%2; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum()/8; d=np.minimum(s,2-s)*w; c.seam(d,c.v,'plain',None,1.2,7); c.h+=.0020*np.exp(-(d/.003)**2); c.stitch(d,c.v,.006); c.finish(hem=.25,hemz=(.6,.9),wet=.6,grime=.5,worn=(1.8,1.65,1.5),wrough=.30)
    return f
def satchel_flap(col):
    def f(c):
        c.alb,c.rough=leather(c,col); wrinkles(c,.0009,18,(1,1)); panel_seams(c,dict(T='edge',L='edge',R='edge'),rgb(150,120,84)); top=c.R[...,1].max(); sx=c.sx; c.sx=1
        for x in (-.075,.075): strap(c,np.where(c.v>top*.45,c.u-x,9.),c.v,.011,np.asarray(col)*.75); buckle(c,x,top-.035,.011,.026)
        c.sx=sx; c.finish(wet=.8,grime=.5,worn=(1.8,1.65,1.5),wrough=.28)
    return f
LEA=rgb(92,56,32)
LOOK['d3']=dict(
 boots=dict(kind='boots',lod=(3,2,1),mv={'S':2},keep=.25,dens={'S':.6,'*':.8},rims=[('rbL','UL','T',0,None,.004,.35),('rbR','UR','T',0,None,.004,.35)]),
 trousers=dict(kind='legs',lod=(4,3,2),keep=.12,open=.05),
 sweater=dict(kind='top',lod=(3,2,1),keep=.035,mv={'CO':3},zmin=lambda b: b.J['Neck'][2]-.075,open=.02,rims=NECK),
 jacket=dict(kind='top',legs=.85,skirt=1,lod=(5,3,2),keep=.05,arms=('S','C','rs'),armlod=(7,4,0),mv={'C':2,'CO':2},rims=[('rcT','CO','T',0,None,.004,.9),('rcL','CO','L',0,None,.004,.7),('rcR','CO','R',0,None,.004,.7)]+[(f'rh{a}{s}',f'{a}{s}','B',0,None,.003,.5) for a in 'FB' for s in 'LR']+[(f'rs{s}','C'+s,'B',0,None,.003,.9) for s in 'LR']),
 hat=dict(kind='rigid',bone='Head',sheet='head',lod=(3,2,1),low=(1,3,6),keep=.02,dens={'*':.75},rims=[('rk','HB','T',0,None,.0035,3,2)]),
 pack=dict(kind='rigid',bone='Bag',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.04,dens={'*':.62}),
 packflap=dict(kind='rigid',bone='Bag',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.05,dens={'*':.62},rims=[('rfT','PF','T',0,None,.004,.5),('rfL','PF','L',0,None,.004,.4),('rfR','PF','R',0,None,.004,.4)]),
 straps=dict(kind='chest',bag=1,sheet='head',lod=(5,3,1),low=(1,2,3),keep=.05,mv={'T':1},dens={'*':.62},wsmooth=10))
PAINT[('d3','jacket')]={'':oilskin,'CO':cord_collar(BR),'C':oil_band,'r':lining(rgb(60,52,40)),'rc':cord_collar(BR)}; PAINT[('d3','trousers')]={'':work_trousers(rgb(56,52,48),False)}; PAINT[('d3','sweater')]={'':knit(rgb(78,70,60))}
PAINT[('d3','boots')]={'U':rubber(rgb(30,30,28)),'S':boot_sole,'r':rubber(rgb(22,22,20))}; PAINT[('d3','hat')]={'':felt_hat(rgb(78,64,44)),'r':felt_hat(rgb(66,54,38))}; PAINT[('d3','pack')]={'':satchel_body(LEA)}; PAINT[('d3','packflap')]={'':satchel_flap(LEA),'r':lining(LEA*.6)}; PAINT[('d3','straps')]={'':strap_leather(LEA)}
# ---- Debtor 4: faded blue denim jacket with a sherpa collar, scarf, cargo trousers
DEN=rgb(80,97,114); DEN2=rgb(60,75,94); DTH=rgb(138,100,60); CREAM=rgb(126,115,97)
def denim(c,col=DEN): q=c.fabric('denim_fabric_04',.5,.9,off=c.seed,colour=False); n=c.noise(6,4,.55,3); m=c.noise(20,3,.55,4); c.alb=np.asarray(col,np.float32)*q*(1+.10*n)[...,None]; c.alb=mix(c.alb,DEN2*q,ss(-.05,.55,n+.35*m)*.6); c.rough=.88+0*c.u; wrinkles(c,.0008,26,(.6,1.4))
SNAP=dict(col=(.42,.32,.20),metal=1.,rough=.36,holes=False,r=.0082)
def denim_front(c):
    denim(c); D=dims(c); x=c.u*c.sx; panel_seams(c,dict(R='felled',T='felled'),DTH); L=c.grid['name']=='FL'; e=.040; c.h+=.0016*(1-ss(e-.001,e+.001,x)); th=np.maximum(c.stitch(np.abs(x-e),c.v,.0035),c.stitch(np.abs(x),c.v,.0045)); c.alb=mix(c.alb,DTH*np.ones_like(c.alb),np.clip(th*.85,0,1)); c.cav*=1-.4*np.exp(-(np.maximum(x-e,0)/.002)**2)*(x>e-.0003)
    if not L: c.cav*=1-.4*np.exp(-(x/.004)**2)
    for y in np.arange(.035,D['Hf']-.01,.088):
        if L: c.button(.020,y,**SNAP)
    yk=D['H1']+.050; s=c.v-yk; c.h+=.0011*(s>0); th=np.maximum(c.stitch(s,x,.0018),c.stitch(s,x,.0075)); c.alb=mix(c.alb,DTH*np.ones_like(c.alb),np.clip(th*.85,0,1)); c.cav*=1-.35*np.exp(-(np.maximum(-s,0)/.002)**2)*(s<.0003)
    x0,x1=.072,.072+.115; 
    for xa,xb in ((x0+.012,.052),(x1-.012,.105)):   # V seams to the waist
        d=np.abs((x-xa)-(xb-xa)*np.clip((yk-c.v)/yk,0,1)*1.)+9*(c.v>yk-.03); th=np.maximum(c.stitch(d,c.v,.0016),c.stitch(d,c.v,.0068)); c.h-=.0005*np.exp(-(d/.0014)**2); c.alb=mix(c.alb,DTH*np.ones_like(c.alb),np.clip(th*.85,0,1)); c.wear=np.maximum(getattr(c,'wear',0*x),np.exp(-(d/.004)**2)*.6)
    xx=np.abs(x-(x0+x1)/2)/((x1-x0)/2); yb=yk-.045-.022*(1-xx); m=(xx<1)&(c.v>yb)&(c.v<yk+.004); d=np.where(c.v<yk,np.maximum((xx-1)*.0575,yb-c.v),9.); c.h+=.0026*ss(-.0006,.0008,-d)*(c.v<yk+.004); th=c.stitch(-d,x+c.v,.0045)*(d<0); c.alb=mix(c.alb,DTH*np.ones_like(c.alb),np.clip(th*.85,0,1)); c.cav*=1-.55*np.exp(-(np.maximum(d,0)/.004)**2)*(d>-.0003)*(d<1); c.wear=np.maximum(c.wear,np.exp(-(d/.0035)**2)); c.button((x0+x1)/2,yk-.050,**SNAP)
    c.finish(hem=.25,hemz=(.88,1.1),wet=.7,grime=.35,worn=(1.75,1.7,1.6),wearamt=.85,wrough=0.62,film=0.08)
def denim_back(c):
    denim(c); D=dims(c); x=c.u*c.sx; panel_seams(c,dict(R='felled',T='felled'),DTH); yoke(c,D['Hs']-.115,0,DTH)
    d=np.abs(x-(.085+.055*np.clip(1-c.v/(D['Hs']-.115),0,1)*-1.))+9*(c.v>D['Hs']-.115); th=np.maximum(c.stitch(d,c.v,.0016),c.stitch(d,c.v,.0068)); c.h-=.0005*np.exp(-(d/.0014)**2); c.alb=mix(c.alb,DTH*np.ones_like(c.alb),np.clip(th*.85,0,1)); c.finish(hem=.25,hemz=(.88,1.1),wet=.85,grime=.35,worn=(1.75,1.7,1.6),wearamt=.85,wrough=0.62,film=0.08)
def denim_sleeve(c): denim(c); panel_seams(c,dict(T='felled',L='felled',R='felled'),DTH); L=c.R[...,1].max(); fade(c,np.exp(-((c.v-L*.45)/.07)**2)*ss(-.02,.05,np.abs(c.u)-.02),.5,(1.6,1.55,1.5)); c.finish(hem=.1,hemz=(.9,1.1),wet=.6,grime=.45,worn=(1.75,1.7,1.6),wearamt=.8,wrough=0.62,film=0.08)
def denim_band(c):
    denim(c); panel_seams(c,dict(T='top',B='edge'),DTH)
    if c.grid['name'][0]=='C' or c.grid['name'][:3]=='HFL': c.button(.045 if c.grid['name'][0]=='C' else .020,.025,**SNAP)
    c.finish(hem=.2,hemz=(.85,1.),wet=.5,grime=.7,worn=(1.75,1.7,1.6),wearamt=.9,wrough=0.62,film=0.08)
def sherpa(col=CREAM):
    def f(c): q=c.fabric('curly_teddy_natural',.8,1.3,off=c.seed,colour=False); n=c.noise(9,4,.55,3); k=c.cells(150,4); c.alb=np.asarray(col,np.float32)*q*(1+.15*n)[...,None]*(.75+.35*ss(.1,.5,k[...,1]-k[...,0]))[...,None]; c.h+=.0035*(1-np.clip(k[...,0]*1.5,0,1)**2)+.0012*c.noise(420,3,.6,9); c.cav*=.55+.45*ss(.0,.35,k[...,1]-k[...,0]); c.rough=.97+0*c.u; c.finish(wet=.5,grime=.55,wearamt=.1,wrough=0.85,film=0.03)
    return f
def cargo(col,thread=None):
    base=work_trousers(col,False); th=np.asarray(col)*1.6
    def f(c):
        g=c.grid['name'][0]; R=np.abs(c.R); Ln=R[0,4*c.piece.N,1]; fin=c.finish; c.finish=lambda **k: None; base(c); c.finish=fin
        if g=='F': x1=np.interp(Ln*.62,R[-1,:,1],R[-1,:,0]); c.patch(x1-.105,x1-.002,Ln*.50,Ln*.50+.20,h=.0020,bulge=.009,thread=th,seed=44); c.flap(x1-.110,x1+.002,Ln*.50+.160,Ln*.50+.215,thread=th,seed=45); c.button(x1-.055,Ln*.50+.175,col=(.05,.045,.04),metal=0.,rough=.5,r=.0075); d=np.abs(c.v-Ln*.44); c.stitch(d,c.u,.0); c.pucker(d,c.u,.0006,.02)
        c.finish(hem=.9,hemz=(.05,.45),wet=.4,grime=.45,wetz=.5,wrough=0.62,film=0.08)
    return f
def chunky(col,p=.0125,row=.0085):
    """thick hand knitted wool: rows of V shaped stitches"""
    def f(c): 
        x=(c.u/p); i=np.floor(x); a=(x-i)-.5; v=c.v/row+1.1*np.abs(a); b=(v%1)-.5; r=np.sqrt((np.abs(a)*2-.5)**2*2.2+(b*1.15)**2); m=np.clip(1-r*1.35,0,1)**.6; n=c.noise(12,4,.55,3); f2=c.noise(700,3,.6,5); c.h+=.0032*m+.0004*f2; c.cav*=.45+.55*np.clip(m*1.6,0,1); c.alb=np.asarray(col,np.float32)*(.70+.40*m+.10*f2)[...,None]*(1+.14*n)[...,None]*np.ones_like(c.alb); c.rough=.96+0*c.u; c.finish(wet=.5,grime=.35,wearamt=.1,wrough=0.85,film=0.03)
    return f
LOOK['d4']=dict(
 boots=dict(kind='boots',lod=(3,2,1),mv={'S':2},keep=.25,dens={'S':.6}),
 trousers=dict(kind='legs',lod=(4,2,2),keep=.13,open=.05,rims=[(f'rm{a}{s}',a+s,'B',0,None,.0022,.5) for a in 'FB' for s in 'LR']),
 sweater=dict(kind='top',lod=(3,2,1),keep=.035,mv={'CO':3},zmin=lambda b: b.J['Neck'][2]-.16,open=.02,rims=NECK),
 jacket=dict(kind='top',lod=(4,3,2),keep=.05,arms=('S','C','rs'),armlod=(7,4,0),mv={'C':2,'H':2,'CO':2},rims=[('rcT','CO','T',0,None,.010,.9),('rcL','CO','L',0,None,.010,.7),('rcR','CO','R',0,None,.010,.7)]+[(f'rh{a}{s}',f'H{a}{s}','B',0,None,.003,.9) for a in 'FB' for s in 'LR']+[(f'rs{s}','C'+s,'B',0,None,.003,.9) for s in 'LR']),
 scarf=dict(kind='chest',neck=1,sheet='head',lod=(3,2,1),low=(1,3,6),keep=.03,dens={'*':.8},wsmooth=10,rims=[('rq','SC','T',0,None,.010,.8)]),
 hat=dict(kind='rigid',bone='Head',sheet='head',lod=(3,2,1),keep=.02,low=(1,3,8),dens={'*':.8},rims=[('rk','HC','T',0,None,.0055,.6)]),
 pack=dict(kind='rigid',bone='Pack',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.04,dens={'*':.62}),
 packpocket=dict(kind='rigid',bone='Pack',sheet='head',lod=(2,2,1),low=(1,3,8),keep=.03,dens={'*':.62}),
 packflap=dict(kind='rigid',bone='Pack',sheet='head',lod=(3,2,1),low=(1,3,8),keep=.05,dens={'*':.62},rims=[('rfT','PF','T',0,None,.004,.5),('rfL','PF','L',0,None,.004,.4),('rfR','PF','R',0,None,.004,.4)]),
 straps=dict(kind='chest',sheet='head',lod=(5,3,1),low=(1,2,3),keep=.05,mv={'T':1},dens={'*':.62},wsmooth=6))
PAINT[('d4','jacket')]={'F':denim_front,'B':denim_back,'S':denim_sleeve,'C':denim_band,'H':denim_band,'CO':sherpa(),'r':lining(DEN2*.6),'rc':sherpa()}; PAINT[('d4','trousers')]={'':cargo(rgb(84,72,56)),'r':lining(rgb(60,52,42))}; PAINT[('d4','sweater')]={'':knit(rgb(70,66,64))}
PK4=rgb(74,60,50); PAINT[('d4','boots')]={'U':boot_upper(rgb(98,72,46)),'S':boot_sole}; PAINT[('d4','hat')]={'':beanie(rgb(84,38,36)),'r':beanie(rgb(64,30,28))}; PAINT[('d4','scarf')]={'':chunky(rgb(112,102,88)),'r':chunky(rgb(88,80,70))}; PAINT[('d4','pack')]={'':pack_body(PK4,rgb(58,36,26))}; PAINT[('d4','packpocket')]={'':pack_pocket(PK4)}; PAINT[('d4','packflap')]={'':pack_flap(PK4,(0,),leath=rgb(58,36,26)),'r':lining(PK4*.6)}; PAINT[('d4','straps')]={'':strap_leather(rgb(58,36,26))}
# ---- the collector: long dark wool coat, flat cap
COAT=rgb(52,49,49); COAT2=rgb(40,38,39); HORN=dict(col=(.030,.022,.018),metal=0.,rough=.32,r=.0125)
def wool(c,col=COAT,col2=COAT2,id='poly_wool_herringbone',bump=.45): q=c.fabric(id,.6,bump,off=c.seed,colour=False); n=c.noise(5,4,.55,3); f2=c.noise(520,3,.6,5); c.alb=np.asarray(col,np.float32)*q*(1+.12*n+.10*f2)[...,None]; c.alb=mix(c.alb,np.asarray(col2,np.float32)*q,ss(-.1,.6,n)*.5); c.rough=.97+0*c.u; c.h+=.00005*f2; wrinkles(c,.0006,5,(.8,1.1))
def coat(c):
    wool(c); D=dims(c); x=c.u*c.sx; g=c.grid['name'][0]; L=c.grid['name']=='FL'
    if g=='F':
        panel_seams(c,dict(R='plain',T='plain')); e=.105
        if L: c.h+=.0030*(1-ss(e-.001,e+.001,x)); c.cav*=1-.6*np.exp(-(np.maximum(x-e,0)/.005)**2)*(x>e-.0003); c.stitch(np.abs(x-e),c.v,.007,w=.0009,h=.0001)
        else: c.cav*=1-.5*np.exp(-(x/.005)**2)
        for y in (.46,.60,.74,.88): c.button(.072 if L else .052,y,**HORN)
        x0,x1=.115,min(.115+.17,D['Wa']-.02); c.flap(x0,x1,.36,.42,h=.0036,seed=61); s=np.abs(c.v-.42)+9*((x<x0)|(x>x1)); c.cav*=1-.4*np.exp(-(s/.002)**2)
    elif g=='B':
        panel_seams(c,dict(R='plain',T='plain')); d=np.abs(x); k=(c.v<.36); c.seam(d+9*k,c.v,'plain',None,.8,9); c.h+=.0026*((x>0)&k&(x<.05))*(1 if c.grid['name']=='BL' else 0); c.cav*=1-.6*np.exp(-(d/.006)**2)*k; y=D['H1']*.60; m=(1-ss(.0215,.0228,np.abs(c.v-y)))*(d<.13); c.h+=.0030*m; c.cav*=1-.5*np.exp(-(np.maximum(np.abs(c.v-y)-.0225,0)/.004)**2)*(d<.13)*(1-m); c.button(.100,y,**HORN)
    else:
        panel_seams(c,dict(T='plain',L='plain',R='plain'))
        for i in range(3): c.button(-.080,.045+.026*i,**{**HORN,'r':.0085})
        y=np.abs(c.v-.004); c.h+=.0010*np.exp(-(y/.004)**2)
    c.finish(hem=.45,hemz=(.50,.78),wet=.45,grime=.18,worn=(1.35,1.33,1.3),wearamt=.35,mud=(.060,.046,.032),wrough=0.90,film=0.02)
def coat_collar(c): wool(c,COAT*.9); panel_seams(c,dict(T='edge',L='edge',R='edge')); c.finish(wet=.45,grime=.15,wearamt=.3,wrough=0.84,film=0.02)
def shirt(col): 
    def f(c): q=c.fabric('rough_linen',.4,.35); n=c.noise(9,3,.5,3); c.alb=np.asarray(col,np.float32)*q*(1+.08*n)[...,None]; c.rough=.85+0*c.u; k=c.noise(22,3,.5,8,an=(.3,1.6)); c.h+=.0022*k; c.finish(wet=0,grime=.25,wearamt=0)
    return f
def cap_wool(c):
    wool(c,rgb(66,64,60),rgb(50,48,46),bump=.6); n=c.grid['name']
    if n=='HS': cu=c.grid['cu']; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum()/cu; s=np.abs(c.s-cu/2)*w; c.seam(s,c.v,'plain',None,1.2,5); d,a=c.border('B'); c.seam(np.abs(d-.022),a,'plain',None,1.,6)
    else: d,a=c.border('T'); c.seam(d,a,'edge',None,1.,8)
    c.finish(wet=.5,grime=.3,wetz=.3,wrough=0.84,film=0.02)
def smooth_trousers(col):
    def f(c): wool(c,col,np.asarray(col)*.8,'caban',.4); panel_seams(c,dict(R='plain',L='plain',B='edge')); R=np.abs(c.R); xm=(R[...,0].min()+R[...,0].max())/2; d=np.abs(c.u*c.sx-xm); c.h+=.0016*np.exp(-(d/.004)**2)*(c.t<4.5); c.finish(hem=.55,hemz=(.05,.35),wet=.35,grime=.2,wearamt=.3,wrough=0.68,film=0.06)
    return f
def dress_shoe(col):
    def f(c):
        c.alb,c.rough=leather(c,col,.4,rough=.32); t=c.t/c.grid['cv']; s=c.s/c.grid['cu']; w=np.linalg.norm(np.diff(c.R[:,c.R.shape[1]//2],axis=0),axis=1).sum(); x=(s-.5)*w; k=c.noise(48,3,.55,21,an=(1,2.2)); c.h+=.0007*np.exp(-((t-.36)/.07)**2)*(1-2.2*np.abs(k)); dd=(t-.27)*.40; c.h+=.0009*(dd<0); c.stitch(np.abs(dd+.003),x,.0); fx=.010+.012*ss(.45,1,t); on=ss(.42,.44,t); d2=np.abs(x)-fx; c.h-=.0012*(d2<0)*on; c.cav*=1-.55*np.exp(-(d2/.0025)**2)*on*(d2<.001); ph=((c.v/.012)%1)-.5
        m=(1-ss(.0014,.0020,np.abs(ph*.012)))*(np.abs(x)<fx+.006)*on*(t<.97); c.h=np.maximum(c.h,m*.0020); c.alb=mix(c.alb,rgb(16,14,13)*np.ones_like(c.alb),m); c.finish(hem=.55,hemz=(.0,.10),wet=.45,grime=.3,wrough=.16)
    return f
LOOK['col']=dict(
 boots=dict(kind='boots',lod=(3,2,1),mv={'S':2},keep=.25,dens={'S':.6}),
 trousers=dict(kind='legs',lod=(5,3,2),keep=.10,open=.05,rims=[(f'rm{a}{s}',a+s,'B',0,None,.0022,.5) for a in 'FB' for s in 'LR']),
 sweater=dict(kind='top',lod=(3,2,1),keep=.035,mv={'CO':3},zmin=lambda b: b.J['Neck'][2]-.075,open=.02,rims=NECK),
 jacket=dict(kind='top',legs=.85,skirt=1,lod=(5,3,2),keep=.05,iron=14,mv={'CO':2},rims=[('rcT','CO','T',0,None,.005,.9),('rcL','CO','L',0,None,.005,.7),('rcR','CO','R',0,None,.005,.7)]+[(f'rh{a}{s}',f'{a}{s}','B',0,None,.004,.5) for a in 'FB' for s in 'LR']+[(f'rs{s}','S'+s,'B',0,None,.004,.4) for s in 'LR']),
 hat=dict(kind='rigid',bone='Head',sheet='head',lod=(4,3,2),low=(1,2,4),keep=.02,dens={'*':.8},rims=[('rk','HV','T',0,None,.0045,2,2)]),
 straps=dict(kind='chest',sheet='head',lod=(5,3,1),low=(1,2,3),keep=.05,mv={'T':1},dens={'*':.62},wsmooth=10))
PAINT[('col','jacket')]={'':coat,'CO':coat_collar,'r':lining(rgb(28,26,28)),'rc':coat_collar}; PAINT[('col','trousers')]={'':smooth_trousers(rgb(42,42,44)),'r':lining(rgb(30,30,32))}; PAINT[('col','sweater')]={'':shirt(rgb(118,112,102))}; PAINT[('col','boots')]={'U':dress_shoe(rgb(26,22,20)),'S':boot_sole}; PAINT[('col','hat')]={'':cap_wool}; PAINT[('col','straps')]={'':strap_leather(rgb(48,32,25))}

# ---- knitted cuffs of the gloves, the bobble
def ribknit(col,rib=.0062,id='Fabric068'):
    def f(c): q=c.fabric(id,.8,.7,scale=.8,off=c.seed,colour=False); p=np.abs(np.sin(np.pi*c.u/rib)); n=c.noise(14,4,.55,3); f2=c.noise(420,3,.6,14); c.h+=.0015*p**.7+.00015*f2; c.cav*=.60+.40*p; c.alb=np.asarray(col,np.float32)*q*(.62+.42*p)[...,None]*(1+.18*n+.10*f2)[...,None]; c.rough=.96+0*c.u; c.grease(np.full_like(c.u,.55),.6,.75); c.finish(wet=.15,grime=.6,wearamt=.25,wrough=0.85,film=0.03)
    return f
def pompom(col):
    def f(c): n=c.noise(60,4,.65,3,'P'); q=c.noise(420,3,.65,5,'P'); c.h+=.0035*n+.0022*q; c.cav*=np.clip(.75+.55*n+.35*q,.25,1); c.alb=np.asarray(col,np.float32)*(1+.35*n+.30*q)[...,None]*np.ones_like(c.alb); c.rough=.97+0*c.u; c.finish(wet=.45,grime=.3,wearamt=.1,wrough=0.85,film=0.03)
    return f
GC=dict(kind='top',sheet='head',lod=(3,2,1),low=(1,2,3),keep=.03,open=.02,dens={'*':.9},arms=('C','rg'),armlod=(6,3,0),rims=[(f'rg{a}','C'+a,'B',0,None,.0032,.5) for a in 'LR'])
for q,col in (('d1',rgb(60,54,48)),('d2',rgb(58,60,57)),('d4',rgb(78,36,35))): LOOK[q]['gcuff']=dict(GC); PAINT[(q,'gcuff')]={'':ribknit(col)}
PAINT[('d4','hat')]['HP']=pompom(rgb(96,46,43))
